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
    ///  - Menambahkan listener ke tombol PLAY, SETTINGS, dan CREDITS. Listener
    ///    bawaan diganti di memori saja, jadi file menu tidak tersentuh.
    ///
    /// Semua teks memakai SATU font: bloodcrow.
    /// </summary>
    public class StoryBootstrap : MonoBehaviour
    {
        private const int NarrationSortingOrder = 200;

        private GameObject _menuRoot;
        private LoadingScreen _loading;
        private MainMenu_UI _menuUi;
        private Button _playButton;
        private Button _settingsButton;
        private Button _creditsButton;
        private AudioSource _menuMusic;

        private StoryNarrationView _view;
        private StoryFlow _flow;
        private AchievementPanel _achievements;
        private CreditsPanel _credits;
        private SettingsPopup _settings;

        private GameObject _audioRoot;
        private AudioSource _rainSource, _thunderSource, _typeSource, _uiSource, _musicSource;

        private bool _ready;

        // ------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            TryCreate();
        }

        /// <summary>
        /// Dipanggil SEKALI setiap kali game dijalankan (sebelum scene pertama
        /// dimuat). Semua data ending/achievement dari sesi atau versi lama
        /// dibuang, jadi pemain selalu mulai sebagai pemain baru: tidak ada
        /// trofi terbuka dan cuaca mulai dari hujan.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSession()
        {
            AchievementStore.ResetForNewSession();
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
            StartCoroutine(RebuildForScene());
        }

        private IEnumerator RebuildForScene()
        {
            if (_buildInProgress) yield break;
            _buildInProgress = true;

            yield return null;   // beri satu frame supaya objek scene siap

            _menuRoot = GameObject.Find("Menu");
            if (_menuRoot == null)
            {
                _buildInProgress = false;
                yield break;     // bukan scene menu
            }

            // Bersihkan objek lama (dari scene sebelumnya) supaya tidak menumpuk.
            // Destroy() baru berlaku di akhir frame, jadi tunggu satu frame sebelum
            // membuat yang baru — kalau tidak, akan ada dua panel sekaligus.
            DestroyChildrenByName("StoryCanvas");
            DestroyChildrenByName("AchievementCanvas");
            DestroyChildrenByName("CreditsCanvas");
            DestroyChildrenByName("SettingsCanvas");
            DestroyChildrenByName("AchievementSystem");
            DestroyChildrenByName("CreditsSystem");
            DestroyChildrenByName("SettingsSystem");
            yield return null;

            _loading = _menuRoot.GetComponent<LoadingScreen>();
            _menuUi = _menuRoot.GetComponentInChildren<MainMenu_UI>(true);
            _menuMusic = FindMenuMusic();

            BuildNarrationUI();
            BuildAchievements();
            BuildCredits();
            BuildSettings();

            // Selama loading screen masih berjalan, trofi TIDAK boleh terlihat.
            // Ikon baru diizinkan setelah menu benar-benar siap (HookButtonsWhenReady).
            if (_achievements != null) _achievements.SetIconVisible(false);

            yield return HookButtonsWhenReady();
            _buildInProgress = false;
        }

        private bool _buildInProgress;

        /// <summary>
        /// Penjaga: kalau objek scene berubah (mis. scene dimuat ulang setelah
        /// ending) dan _menuRoot sudah hilang, rakit ulang sistem menu.
        /// Ini yang membuat main menu tetap bisa dipencet setelah ending.
        /// </summary>
        private void Update()
        {
            if (_buildInProgress) return;
            if (_menuRoot != null) return;                 // masih terikat

            // Saat gameplay objek "Menu" hanya dinonaktifkan, bukan dihancurkan,
            // jadi Find() sesaat mengembalikan null dan kita tidak merebuild.
            GameObject menu = GameObject.Find("Menu");
            if (menu == null) return;

            StartCoroutine(RebuildForScene());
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
            GameObject canvasGo = new GameObject("StoryCanvas", typeof(RectTransform));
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
            StoryUiStyle.Stretch(fadeGo.GetComponent<RectTransform>());

            Image fade = fadeGo.AddComponent<Image>();
            fade.color = new Color(0f, 0f, 0f, 1f);
            fade.raycastTarget = false;

            // ------------------------------------------------------------------
            // Tata letak teks narasi.
            //
            // Jarak antar blok dibuat longgar supaya tidak terlihat penuh:
            //   chapter  -> y = 310
            //   title    -> y = 225  (bawah judul ~175)
            //   speaker  -> y = 130
            //   body     -> puncak ~105 (jadi ada ~70 px ruang dari judul)
            // ------------------------------------------------------------------

            Text chapter = StoryUiStyle.MakeText(canvasGo.transform, "Chapter", "",
                                                 34, StoryUiStyle.Red, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(chapter.rectTransform, new Vector2(0f, 310f), new Vector2(1400f, 50f));

            Text title = StoryUiStyle.MakeText(canvasGo.transform, "Title", "",
                                               68, StoryUiStyle.Cream, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(title.rectTransform, new Vector2(0f, 225f), new Vector2(1600f, 100f));

            Text speaker = StoryUiStyle.MakeText(canvasGo.transform, "Speaker", "",
                                                 40, StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(speaker.rectTransform, new Vector2(0f, 130f), new Vector2(1300f, 50f));

            Text body = StoryUiStyle.MakeText(canvasGo.transform, "Body", "",
                                              44, StoryUiStyle.Cream, TextAnchor.UpperCenter);
            body.lineSpacing = 1.38f;
            StoryUiStyle.Center(body.rectTransform, new Vector2(0f, -110f), new Vector2(1420f, 430f));

            Text hint = StoryUiStyle.MakeText(canvasGo.transform, "Hint", "",
                                              26, StoryUiStyle.CreamDim, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(hint.rectTransform, new Vector2(0.5f, 0f),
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
                _rainSource = MakeAudio(_audioRoot, "RainAudio", "Mission/rain_bgm_sound", true, 0.50f);
                _thunderSource = MakeAudio(_audioRoot, "ThunderAudio", "Story/thunder", false, 0.80f);
                // Klik pendek (0.075 s). Klip keyboard_typing lama panjangnya 28 s:
                // dipanggil per huruf -> ratusan voice menumpuk dan suaranya baru
                // berhenti jauh setelah narasi (bahkan sampai masuk gameplay).
                _typeSource = MakeAudio(_audioRoot, "TypeAudio", "Story/type_click", false, 0.80f);
                _uiSource = MakeAudio(_audioRoot, "UiAudio", "Story/ui_click", false, 0.60f);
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

        // ------------------------------------------------------------------
        // Popup-popup
        // ------------------------------------------------------------------

        private void BuildAchievements()
        {
            GameObject go = new GameObject("AchievementSystem");
            go.transform.SetParent(transform, false);
            _achievements = go.AddComponent<AchievementPanel>();
            _achievements.uiSource = _uiSource;

            // Ikon trofi bisa diklik langsung, jadi popup-nya juga harus
            // menyembunyikan panel menu dan mengembalikannya saat ditutup.
            _achievements.onOpened = HideMenuPanels;
            _achievements.onClosed = () =>
            {
                if (_menuUi != null) _menuUi.ShowMainMenu();
            };
        }

        private void BuildCredits()
        {
            GameObject go = new GameObject("CreditsSystem");
            go.transform.SetParent(transform, false);
            _credits = go.AddComponent<CreditsPanel>();
            _credits.uiSource = _uiSource;

            // Teks credit dibaca langsung dari panel CreditsMenu milik scene,
            // supaya perubahan daftar nama di scene otomatis ikut terpakai.
            if (_menuUi != null && _menuUi.creditsPanel != null)
                _credits.creditsSource = _menuUi.creditsPanel;

            _credits.onClosed = () =>
            {
                if (_menuUi != null) _menuUi.ShowMainMenu();
            };
        }

        private void BuildSettings()
        {
            GameObject go = new GameObject("SettingsSystem");
            go.transform.SetParent(transform, false);
            _settings = go.AddComponent<SettingsPopup>();
            _settings.uiSource = _uiSource;

            // Overlay gelap milik scene dipakai untuk mengatur brightness, sama
            // seperti SettingsMenu asli.
            Transform black = _menuRoot.transform.Find("Black");
            if (black != null)
                _settings.brightnessOverlay = black.GetComponent<Image>();

            _settings.onClosed = () =>
            {
                if (_menuUi != null) _menuUi.ShowMainMenu();
            };
        }

        // ------------------------------------------------------------------
        // Hook tombol menu
        // ------------------------------------------------------------------

        private IEnumerator HookButtonsWhenReady()
        {
            // --- PULIHKAN MENU DULU ---
            // Setelah ending, scene dimuat ulang tetapi objek ~StorySystem hidup
            // terus (DontDestroyOnLoad). Tanpa blok ini canvas Menu masih
            // blocksRaycasts = false dan panel MainMenu masih non-aktif dari
            // sesi sebelumnya, jadi seluruh tombol menu mati ("main menu ngebug,
            // gabisa dipencet samsek").
            if (_menuRoot != null)
            {
                CanvasGroup menuGroup = _menuRoot.GetComponent<CanvasGroup>();
                if (menuGroup != null)
                {
                    menuGroup.blocksRaycasts = true;
                    menuGroup.interactable = true;
                }

                Transform mm = _menuRoot.transform.Find("MainMenu");
                if (mm != null) mm.gameObject.SetActive(true);
            }

            if (_menuMusic != null) _menuMusic.mute = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            // Tunggu loading screen selesai supaya tombol menu sudah aktif.
            float guard = 0f;
            while (_loading != null && !_loading.IsFinished && guard < 30f)
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }

            Transform mainMenu = _menuRoot.transform.Find("MainMenu");
            if (mainMenu != null)
            {
                Transform play = mainMenu.Find("Play");
                if (play != null) _playButton = play.GetComponent<Button>();

                Transform settings = mainMenu.Find("Settings");
                if (settings != null) _settingsButton = settings.GetComponent<Button>();

                Transform credits = mainMenu.Find("Credits");
                if (credits != null) _creditsButton = credits.GetComponent<Button>();
            }

            if (_playButton != null)
            {
                // Ganti event di memori: listener bawaan (yang memuat scene lain)
                // dibuang supaya tidak menabrak alur cerita. File menu tetap utuh.
                _playButton.onClick = new Button.ButtonClickedEvent();
                _playButton.onClick.AddListener(OnPlayPressed);
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick = new Button.ButtonClickedEvent();
                _settingsButton.onClick.AddListener(OnSettingsPressed);
            }

            if (_creditsButton != null)
            {
                _creditsButton.onClick = new Button.ButtonClickedEvent();
                _creditsButton.onClick.AddListener(OnCreditsPressed);
            }

            // Menu sudah benar-benar siap: baru sekarang trofi boleh tampil.
            if (_achievements != null)
            {
                _achievements.Refresh();
                _achievements.SetIconVisible(true);
            }

            _ready = true;
        }

        /// <summary>
        /// Menyembunyikan seluruh panel menu bawaan supaya popup baru tampil
        /// bersih. Panel asli tidak diubah, hanya di-hide saat popup dibuka.
        /// </summary>
        private void HideMenuPanels()
        {
            if (_menuUi == null) return;
            if (_menuUi.mainMenuPanel != null) _menuUi.mainMenuPanel.SetActive(false);
            if (_menuUi.settingsPanel != null) _menuUi.settingsPanel.SetActive(false);
            if (_menuUi.creditsPanel != null) _menuUi.creditsPanel.SetActive(false);
        }

        private void OnPlayPressed()
        {
            if (!_ready) return;
            if (_flow == null || _flow.IsRunning) return;

            // Musik menu dimatikan: selama cerita hanya hujan + guntur.
            if (_menuMusic != null) _menuMusic.mute = true;

            // Trofi TIDAK boleh menempel di layar saat cerita berjalan.
            if (_achievements != null) _achievements.SetIconVisible(false);

            // Menu utama disembunyikan (bukan canvas-nya) supaya panel menu
            // tidak terlihat di belakang narasi, tapi sistem tetap hidup.
            if (_menuRoot != null)
            {
                Transform mainMenu = _menuRoot.transform.Find("MainMenu");
                if (mainMenu != null) mainMenu.gameObject.SetActive(false);
            }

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

        private void OnSettingsPressed()
        {
            if (!_ready) return;
            HideMenuPanels();
            if (_settings != null) _settings.Open();
        }

        private void OnCreditsPressed()
        {
            if (!_ready) return;
            HideMenuPanels();
            if (_credits != null) _credits.Open();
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
    }
}
