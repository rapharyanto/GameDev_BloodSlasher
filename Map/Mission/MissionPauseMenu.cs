using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Menu PAUSE (tombol ESC) di pojok kanan tengah, TEPAT di atas logo tas.
    ///
    /// Isinya: RESUME, Volume (slider dengan tampilan yang sama seperti di main
    /// menu), dan BACK TO MAIN MENU. Selama menu terbuka waktu berhenti
    /// (Time.timeScale = 0) dan kursor dibebaskan.
    /// </summary>
    public class MissionPauseMenu : MonoBehaviour
    {
        private const int SortingOrder = 260;

        private Canvas _canvas;
        private GameObject _panel;
        private CanvasGroup _panelGroup;
        private Slider _volumeSlider;
        private GameObject _button;
        private GameObject _settingsRows;      // halaman SETTINGS (bar volume + brightness)
        private GameObject _menuPage;          // halaman utama pause (resume/settings/back)

        private bool _open;
        private bool _built;
        private float _savedTimeScale = 1f;

        /// <summary>Kalau false, tombol ESC diabaikan (mis. saat dialog berjalan).</summary>
        public bool allowToggle = true;

        /// <summary>Dipanggil saat pause dibuka / ditutup.</summary>
        public System.Action<bool> onPauseChanged;

        /// <summary>Dipanggil kalau pemain memilih kembali ke main menu.</summary>
        public System.Action onBackToMainMenu;

        public AudioSource uiSource;

        private Slider _brightnessSlider;
        private Image _brightnessOverlay;

        public bool IsOpen { get { return _open; } }

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("PauseCanvas", transform, SortingOrder);

            BuildButton();
            BuildPanel();
            _built = true;
        }

        private void BuildButton()
        {
            GameObject go = new GameObject("PauseButton", typeof(RectTransform));
            go.transform.SetParent(_canvas.transform, false);
            _button = go;
            // Tombol ini HANYA milik gameplay: di main menu ikon tiga garis
            // (yang dikira "logo menu") tidak boleh muncul.
            go.SetActive(false);

            // Disamakan dengan logo tas: kolom kanan yang sama, ukuran 96 px,
            // latar gelap tipis + outline senada supaya terlihat satu set.
            RectTransform rt = go.GetComponent<RectTransform>();
            // Disejajarkan dengan logo tas: keduanya 96 px dan pusatnya di kolom
            // yang sama (x = -99 dari tepi kanan), dengan jarak 16 px.
            StoryUiStyle.Place(rt, new Vector2(1f, 0.5f), new Vector2(-99f, 314f), new Vector2(96f, 96f));

            GameObject btnBg = new GameObject("Bg", typeof(RectTransform));
            btnBg.transform.SetParent(go.transform, false);
            StoryUiStyle.Stretch(btnBg.GetComponent<RectTransform>());
            Image bgImg = btnBg.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.35f);
            bgImg.raycastTarget = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(go.transform, false);
            StoryUiStyle.Place(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                               Vector2.zero, new Vector2(60f, 60f));

            Image img = iconGo.AddComponent<Image>();
            img.sprite = MissionIcons.PauseIcon;
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, 0.92f);
            img.raycastTarget = false;

            // area klik tetap seluruh kotak 96 px
            Image hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.83f, 0.74f, 0.18f);
            ol.effectDistance = new Vector2(1f, -1f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.onClick.AddListener(Toggle);
        }

        private void BuildPanel()
        {
            _panel = new GameObject("PausePanel", typeof(RectTransform));
            _panel.transform.SetParent(_canvas.transform, false);
            RectTransform prt = _panel.GetComponent<RectTransform>();
            StoryUiStyle.Stretch(prt);

            _panelGroup = _panel.AddComponent<CanvasGroup>();

            Image bg = _panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.88f);
            bg.raycastTarget = true;

            // overlay brightness (di belakang panel): makin tinggi nilainya,
            // makin tipis lapisan gelapnya.
            Canvas brightCanvas = StoryUiStyle.CreateCanvas("BrightnessCanvas", transform, SortingOrder - 10);
            GameObject ovGo = new GameObject("BrightnessOverlay", typeof(RectTransform));
            ovGo.transform.SetParent(brightCanvas.transform, false);
            StoryUiStyle.Stretch(ovGo.GetComponent<RectTransform>());
            _brightnessOverlay = ovGo.AddComponent<Image>();
            _brightnessOverlay.raycastTarget = false;
            float savedBright = PlayerPrefs.GetFloat("mission_brightness", 0.85f);
            _brightnessOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.75f, 0f, savedBright));

            // ==========================================================
            // HALAMAN 1 — sama persis gaya MAIN MENU:
            // tiga pilihan teks merah bertumpuk, tanpa judul/divider.
            // (PLAY/SETTINGS/CREDITS/QUIT di menu  ->  RESUME/SETTINGS/BACK TO MAIN MENU)
            // ==========================================================
            _menuPage = new GameObject("MenuPage", typeof(RectTransform));
            _menuPage.transform.SetParent(_panel.transform, false);
            StoryUiStyle.Stretch(_menuPage.GetComponent<RectTransform>());

            Text resume = StoryUiStyle.MakeTextButton(_menuPage.transform, "Resume", MissionText.PauseResume, 62,
                                                      StoryUiStyle.Red, new Color(0.95f, 0.45f, 0.40f), Close);
            StoryUiStyle.Center(resume.rectTransform, new Vector2(0f, 150f), new Vector2(900f, 96f));

            Text settingsBtn = StoryUiStyle.MakeTextButton(_menuPage.transform, "SettingsBtn", MissionText.PauseSettings, 62,
                                                           StoryUiStyle.Red, new Color(0.95f, 0.45f, 0.40f), ShowSettings);
            StoryUiStyle.Center(settingsBtn.rectTransform, new Vector2(0f, 10f), new Vector2(900f, 96f));

            Text back = StoryUiStyle.MakeTextButton(_menuPage.transform, "BackToMenu", MissionText.PauseBack, 62,
                                                    StoryUiStyle.Red, new Color(0.95f, 0.45f, 0.40f), BackToMainMenu);
            StoryUiStyle.Center(back.rectTransform, new Vector2(0f, -130f), new Vector2(1200f, 96f));

            // ==========================================================
            // HALAMAN 2 — SETTINGS dengan format yang sama seperti
            // menu Settings di main menu: judul, divider merah, label merah
            // rata kiri + slider tipis, divider, lalu BACK.
            // ==========================================================
            _settingsRows = new GameObject("SettingsPage", typeof(RectTransform));
            _settingsRows.transform.SetParent(_panel.transform, false);
            StoryUiStyle.Stretch(_settingsRows.GetComponent<RectTransform>());

            Text settingsTitle = StoryUiStyle.MakeText(_settingsRows.transform, "SettingsTitle",
                                                       MissionText.PauseSettings, 84,
                                                       StoryUiStyle.Red, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(settingsTitle.rectTransform, new Vector2(0f, 350f), new Vector2(900f, 110f));

            MakeDivider(_settingsRows.transform, "DividerTop", 250f);

            // ---- VOLUME (label merah rata kiri, sejajar slider) ----
            MakeSettingsLabel(_settingsRows.transform, "VolumeLabel", MissionText.PauseVolume, 155f);
            _volumeSlider = MakeSlider(_settingsRows.transform, new Vector2(0f, 90f), "VolumeSlider");
            _volumeSlider.value = AudioListener.volume;
            _volumeSlider.onValueChanged.AddListener(SetVolume);

            // ---- BRIGHTNESS ----
            MakeSettingsLabel(_settingsRows.transform, "BrightnessLabel", MissionText.PauseBrightness, -10f);
            _brightnessSlider = MakeSlider(_settingsRows.transform, new Vector2(0f, -75f), "BrightnessSlider");
            _brightnessSlider.value = savedBright;
            _brightnessSlider.onValueChanged.AddListener(SetBrightness);

            MakeDivider(_settingsRows.transform, "DividerBottom", -165f);

            Text settingsBack = StoryUiStyle.MakeTextButton(_settingsRows.transform, "SettingsBack", "BACK", 46,
                                                           StoryUiStyle.Red, new Color(0.95f, 0.45f, 0.40f), HideSettings);
            StoryUiStyle.Center(settingsBack.rectTransform, new Vector2(0f, -250f), new Vector2(600f, 70f));

            _settingsRows.SetActive(false);

            _panel.SetActive(false);
            _panelGroup.alpha = 0f;
        }

        /// <summary>Garis pemisah merah tipis (sama seperti di menu Settings main menu).</summary>
        private void MakeDivider(Transform parent, string name, float y)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StoryUiStyle.Center(go.GetComponent<RectTransform>(), new Vector2(0f, y), new Vector2(1500f, 3f));

            Image img = go.AddComponent<Image>();
            img.color = new Color(0.62f, 0.18f, 0.16f, 0.95f);
            img.raycastTarget = false;
        }

        /// <summary>Label setting: merah, rata KIRI, satu kolom dengan slider.</summary>
        private void MakeSettingsLabel(Transform parent, string name, string text, float y)
        {
            Text t = StoryUiStyle.MakeText(parent, name, text, 60, StoryUiStyle.Red, TextAnchor.MiddleLeft);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);               // titik acuan kiri
            rt.anchoredPosition = new Vector2(-450f, y);    // sama dengan ujung kiri slider
            rt.sizeDelta = new Vector2(900f, 80f);
        }

        private Slider MakeSlider(Transform parent, Vector2 pos, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            StoryUiStyle.Center(rt, pos, new Vector2(900f, 56f));

            Slider slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.direction = Slider.Direction.LeftToRight;

            GameObject bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(go.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.sizeDelta = new Vector2(0f, 16f);
            bgRt.anchoredPosition = Vector2.zero;
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.85f);
            bgImg.raycastTarget = false;

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.sizeDelta = new Vector2(-24f, 16f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = StoryUiStyle.Red;
            fillImg.raycastTarget = false;

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.sizeDelta = new Vector2(-24f, 0f);

            GameObject handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(handleArea.transform, false);
            // knob seperti di main menu: balok merah vertikal, lebih tinggi dari track
            handleGo.GetComponent<RectTransform>().sizeDelta = new Vector2(16f, 46f);

            Image handleImg = handleGo.AddComponent<Image>();
            handleImg.color = StoryUiStyle.Red;
            handleImg.raycastTarget = true;

            slider.fillRect = fillRt;
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleImg;

            return slider;
        }

        // ------------------------------------------------------------------

        private void Update()
        {
            if (!_built) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_open) { Close(); return; }
                if (allowToggle) Open();
            }
        }

        public void Toggle()
        {
            if (_open) Close(); else Open();
        }

        /// <summary>
        /// SETTINGS: langsung pindah ke halaman bar Volume + Brightness
        /// (bukan membuka bar kecil di bawah tombol seperti sebelumnya).
        /// </summary>
        public void ToggleSettings()
        {
            if (_settingsRows == null) return;
            if (_settingsRows.activeSelf) HideSettings();
            else ShowSettings();
        }

        public void ShowSettings()
        {
            PlayClick();
            if (_menuPage != null) _menuPage.SetActive(false);
            if (_settingsRows != null) _settingsRows.SetActive(true);
        }

        public void HideSettings()
        {
            PlayClick();
            if (_settingsRows != null) _settingsRows.SetActive(false);
            if (_menuPage != null) _menuPage.SetActive(true);
        }

        /// <summary>
        /// Tampilkan / sembunyikan ikon pause (tiga garis) di kolom kanan.
        /// Di main menu ikon ini tidak boleh muncul.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (_button != null) _button.SetActive(visible);
            if (!visible && _open) Close();
        }

        public void Open()
        {
            if (_open || _panel == null) return;
            _open = true;
            PlayClick();

            if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(AudioListener.volume);

            // selalu mulai dari halaman utama (RESUME / SETTINGS / BACK)
            if (_settingsRows != null) _settingsRows.SetActive(false);
            if (_menuPage != null) _menuPage.SetActive(true);

            _panel.SetActive(true);
            _savedTimeScale = Time.timeScale > 0.0001f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            // Kursor TIDAK dikunci: dengan Locked kursor hilang dan tombol menu
            // tidak bisa diklik sama sekali (gejala "game-nya seperti pause").
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            StopAllCoroutines();
            StartCoroutine(Fade(0f, 1f, 0.16f));
            if (onPauseChanged != null) onPauseChanged(true);
        }

        public void Close()
        {
            if (!_open || _panel == null) return;
            _open = false;
            PlayClick();

            Time.timeScale = _savedTimeScale > 0.0001f ? _savedTimeScale : 1f;
            // kursor tetap terlihat & bebas: mouse-look memakai delta, bukan lock
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            StopAllCoroutines();
            StartCoroutine(Fade(1f, 0f, 0.14f, true));
            if (onPauseChanged != null) onPauseChanged(false);
        }

        private void BackToMainMenu()
        {
            PlayClick();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (onBackToMainMenu != null) onBackToMainMenu();
        }

        private void SetVolume(float value)
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat("mission_volume", value);
        }

        /// <summary>Brightness = kepekatan overlay gelap di atas layar.</summary>
        private void SetBrightness(float value)
        {
            PlayerPrefs.SetFloat("mission_brightness", value);
            if (_brightnessOverlay == null) return;
            Color c = _brightnessOverlay.color;
            c.a = Mathf.Lerp(0.75f, 0f, Mathf.Clamp01(value));
            _brightnessOverlay.color = c;
        }

        private void PlayClick()
        {
            EnsureClickAudio();
            if (uiSource != null && uiSource.clip != null) uiSource.PlayOneShot(uiSource.clip, 0.8f);
        }

        /// <summary>
        /// Semua klik UI memakai SATU suara yang sama:
        /// Assets/Map/Story/Resources/Story/ui_click.wav
        /// </summary>
        private void EnsureClickAudio()
        {
            if (uiSource == null) uiSource = gameObject.GetComponent<AudioSource>();
            if (uiSource == null) uiSource = gameObject.AddComponent<AudioSource>();

            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;
            uiSource.loop = false;
            if (uiSource.clip == null)
                uiSource.clip = Resources.Load<AudioClip>("Story/ui_click");
        }

        private IEnumerator Fade(float from, float to, float duration, bool deactivateAfter = false)
        {
            if (_panelGroup == null) yield break;
            _panelGroup.alpha = from;
            _panelGroup.blocksRaycasts = to > 0.5f;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _panelGroup.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            _panelGroup.alpha = to;
            _panelGroup.blocksRaycasts = to > 0.5f;

            if (deactivateAfter && _panel != null) _panel.SetActive(false);
        }

        /// <summary>Hapus menu pause (dipakai saat keluar ke main menu).</summary>
        public void Shutdown()
        {
            Time.timeScale = 1f;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
