using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Merakit seluruh sistem narasi saat runtime, tanpa mengubah scene,
    /// prefab, atau tata letak main menu sedikit pun.
    ///
    /// Cara kerja:
    ///  - Dipanggil otomatis setelah scene dimuat (RuntimeInitializeOnLoadMethod).
    ///  - Kalau scene ini bukan scene main menu (tidak ada objek "Menu"),
    ///    langsung berhenti.
    ///  - Membuat canvas narasi sendiri (ScreenSpaceOverlay, sortingOrder tinggi)
    ///    supaya menutupi semuanya termasuk hujan 3D.
    ///  - Menambahkan listener ke tombol PLAY. Listener bawaan (MainMenu_UI.PlayGame)
    ///    diganti di memori saja, jadi file menu tidak tersentuh.
    /// </summary>
    public class StoryBootstrap : MonoBehaviour
    {
        private const int NarrationSortingOrder = 200;
        private const int AchievementSortingOrder = 210;

        private GameObject _menuRoot;
        private LoadingScreen _loading;
        private Button _playButton;
        private AudioSource _menuMusic;

        private StoryNarrationView _view;
        private StoryFlow _flow;
        private AchievementPanel _achievements;

        private GameObject _audioRoot;
        private AudioSource _rainSource, _thunderSource, _typeSource, _uiSource, _musicSource;

        private bool _ready;

        // ------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            TryCreate();
        }

        private static void TryCreate()
        {
            // Hanya untuk scene yang punya main menu.
            if (GameObject.Find("Menu") == null) return;

            // Hindari dobel kalau scene di-reload.
            if (FindAnyObjectByType<StoryBootstrap>() != null) return;

            GameObject go = new GameObject("~StorySystem");
            go.AddComponent<StoryBootstrap>();
        }

        private void Awake()
        {
            // Sistem cerita harus bertahan melewati reload scene, supaya setelah
            // ending selesai dan scene dimuat ulang, hook tombol PLAY dan panel
            // achievement langsung terpasang lagi tanpa bergantung pada
            // RuntimeInitializeOnLoadMethod (yang tidak terpanggil saat reload).
            transform.SetParent(null, false);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Scene baru sudah dimuat: rakit ulang UI untuk scene tersebut.
            StartCoroutine(RebuildForScene());
        }

        private IEnumerator RebuildForScene()
        {
            yield return null;   // beri satu frame supaya objek scene siap

            _menuRoot = GameObject.Find("Menu");
            if (_menuRoot == null) yield break;   // bukan scene menu

            // Bersihkan canvas lama (dari scene sebelumnya) supaya tidak menumpuk.
            DestroyChildrenByName("StoryCanvas");
            DestroyChildrenByName("AchievementCanvas");

            _loading = _menuRoot.GetComponent<LoadingScreen>();
            _menuMusic = FindMenuMusic();

            BuildNarrationUI();
            BuildAchievements();
            yield return HookPlayWhenReady();
        }

        private void DestroyChildrenByName(string name)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform c = transform.GetChild(i);
                if (c != null && c.name == name) Destroy(c.gameObject);
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            // Inisialisasi awal. Saat scene di-reload, RebuildForScene() yang
            // mengambil alih, jadi di sini cukup untuk pemuatan pertama.
            StartCoroutine(RebuildForScene());
        }

        // ------------------------------------------------------------------
        // Audio musik menu
        // ------------------------------------------------------------------

        private AudioSource FindMenuMusic()
        {
            AudioSource[] all = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude);
            for (int i = 0; i < all.Length; i++)
            {
                AudioClip clip = all[i].clip;
                if (clip != null && clip.name.ToLower().Contains("eclipsed"))
                    return all[i];
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Canvas narasi
        // ------------------------------------------------------------------

        private void BuildNarrationUI()
        {
            GameObject canvasGo = new GameObject("StoryCanvas");
            canvasGo.transform.SetParent(transform, false);

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = NarrationSortingOrder;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            CanvasGroup group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // --- layar hitam (fade) ---
            GameObject fadeGo = new GameObject("Fade", typeof(RectTransform));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform frt = fadeGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;

            Image fade = fadeGo.AddComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 1f);
            fade.raycastTarget = false;

            // --- label-label ---
            Font titleFont = LoadFont();
            Font bodyFont = LoadBodyFont();

            Text chapter = MakeLabel(canvasGo.transform, "Chapter", "", 34, titleFont,
                                     new Color(0.78f, 0.22f, 0.20f), TextAnchor.MiddleCenter);
            SetRect(chapter.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 268f), new Vector2(1400f, 50f));

            Text title = MakeLabel(canvasGo.transform, "Title", "", 68, titleFont,
                                   new Color(0.95f, 0.91f, 0.82f), TextAnchor.MiddleCenter);
            SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 196f), new Vector2(1600f, 100f));

            Text speaker = MakeLabel(canvasGo.transform, "Speaker", "", 40, titleFont,
                                     new Color(0.90f, 0.72f, 0.30f), TextAnchor.MiddleCenter);
            SetRect(speaker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 104f), new Vector2(1300f, 50f));

            // Teks narasi dibuat lebih besar (44) dan lebih lebar supaya enak dibaca.
            Text body = MakeLabel(canvasGo.transform, "Body", "", 44, bodyFont,
                                  new Color(0.90f, 0.91f, 0.94f), TextAnchor.UpperCenter);
            body.lineSpacing = 1.32f;
            SetRect(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -40f), new Vector2(1420f, 400f));

            Text hint = MakeLabel(canvasGo.transform, "Hint", "", 26, bodyFont,
                                  new Color(0.62f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
            SetRect(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 70f), new Vector2(1200f, 36f));

            // --- komponen ---
            _view = GetComponent<StoryNarrationView>();
            if (_view == null) _view = gameObject.AddComponent<StoryNarrationView>();
            _view.chapterLabel = chapter;
            _view.titleLabel = title;
            _view.bodyLabel = body;
            _view.speakerLabel = speaker;
            _view.hintLabel = hint;

            // Audio dibuat SEKALI saja lalu dipakai ulang lintas reload scene,
            // supaya tidak menumpuk AudioSource setiap kali kembali ke menu.
            if (_audioRoot == null)
            {
                _audioRoot = new GameObject("StoryAudio");
                DontDestroyOnLoad(_audioRoot);
                _rainSource = MakeAudio(_audioRoot, "RainAudio", "Story/rain_loop", true, 0.55f);
                _thunderSource = MakeAudio(_audioRoot, "ThunderAudio", "Story/thunder", false, 0.8f);
                _typeSource = MakeAudio(_audioRoot, "TypeAudio", "Story/type_click", false, 0.5f);
                _uiSource = MakeAudio(_audioRoot, "UiAudio", "Story/ui_click", false, 0.6f);
                _musicSource = MakeAudio(_audioRoot, "EndingMusic", "Story/ending_hope", false, 0.45f);
            }

            _view.rainSource = _rainSource;
            _view.thunderSource = _thunderSource;
            _view.typeSource = _typeSource;
            _view.uiSource = _uiSource;
            _view.musicSource = _musicSource;
            _view.rootGroup = group;
            _view.fadeImage = fade;

            _flow = GetComponent<StoryFlow>();
            if (_flow == null) _flow = gameObject.AddComponent<StoryFlow>();
            _flow.view = _view;
        }

        private void BuildAchievements()
        {
            GameObject go = new GameObject("AchievementSystem");
            go.transform.SetParent(transform, false);
            _achievements = go.AddComponent<AchievementPanel>();
            _achievements.titleFont = LoadFont();
            _achievements.bodyFont = LoadBodyFont();
        }

        // ------------------------------------------------------------------
        // Hook tombol PLAY
        // ------------------------------------------------------------------

        private IEnumerator HookPlayWhenReady()
        {
            // Tunggu loading screen selesai supaya tombol PLAY sudah aktif.
            float guard = 0f;
            while (_loading != null && !_loading.IsFinished && guard < 30f)
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }

            // Cari tombol PLAY di dalam MainMenu.
            Transform mainMenu = _menuRoot.transform.Find("MainMenu");
            if (mainMenu != null)
            {
                Transform play = mainMenu.Find("Play");
                if (play != null) _playButton = play.GetComponent<Button>();
            }

            if (_playButton != null)
            {
                // Ganti event di memori: listener bawaan (yang memuat scene lain)
                // dibuang supaya tidak menabrak alur cerita. File menu tetap utuh.
                _playButton.onClick = new Button.ButtonClickedEvent();
                _playButton.onClick.AddListener(OnPlayPressed);
            }

            if (_achievements != null) _achievements.Refresh();
            _ready = true;
        }

        private void OnPlayPressed()
        {
            if (!_ready) return;
            if (_flow == null || _flow.IsRunning) return;

            // Musik menu dimatikan: selama cerita hanya hujan + guntur.
            if (_menuMusic != null) _menuMusic.mute = true;

            // Menu utama disembunyikan (bukan canvas-nya) supaya panel menu
            // tidak terlihat di belakang narasi, tapi sistem tetap hidup.
            if (_menuRoot != null)
            {
                Transform mainMenu = _menuRoot.transform.Find("MainMenu");
                if (mainMenu != null) mainMenu.gameObject.SetActive(false);
            }

            // Sembunyikan menu supaya tidak ada tombol yang ikut terlihat.
            if (_view != null)
            {
                _view.PlayUiClick();
                _view.SetVisible(true);
                _view.ClearText();
                if (_view.fadeImage != null)
                {
                    Color c = _view.fadeImage.color;
                    c.a = 1f;
                    _view.fadeImage.color = c;
                }
            }

            // Matikan interaksi menu selama cerita berjalan.
            CanvasGroup menuGroup = _menuRoot.GetComponent<CanvasGroup>();
            if (menuGroup == null) menuGroup = _menuRoot.AddComponent<CanvasGroup>();
            menuGroup.blocksRaycasts = false;
            menuGroup.interactable = false;

            _flow.StartStory();
        }

        // ------------------------------------------------------------------
        // Utilitas
        // ------------------------------------------------------------------

        private AudioSource MakeAudio(GameObject root, string name, string resourcePath, bool loop, float volume)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = Resources.Load<AudioClip>(resourcePath);
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;

            if (src.clip == null)
                Debug.LogWarning("[Story] Audio tidak ditemukan di Resources: " + resourcePath);

            return src;
        }

        private static Font LoadFont()
        {
            Font f = Resources.Load<Font>("Story/bloodcrow");
            if (f != null) return f;
            return LoadBodyFont();
        }

        private static Font LoadBodyFont()
        {
            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { return null; }
        }

        private static Text MakeLabel(Transform parent, string name, string content, int size,
                                      Font font, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Text t = go.AddComponent<Text>();
            t.text = content;
            t.fontSize = size;
            t.font = font;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
                                    Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }
    }
}
