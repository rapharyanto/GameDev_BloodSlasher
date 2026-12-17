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
        private GameObject _settingsRows;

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
            StoryUiStyle.Place(rt, new Vector2(1f, 0.5f), new Vector2(-52f, 292f), new Vector2(96f, 96f));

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

            Text title = StoryUiStyle.MakeText(_panel.transform, "Title", MissionText.PauseTitle, 84,
                                               StoryUiStyle.Red, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(title.rectTransform, new Vector2(0f, 330f), new Vector2(900f, 110f));

            // RESUME
            Text resume = StoryUiStyle.MakeTextButton(_panel.transform, "Resume", MissionText.PauseResume, 52,
                                                      StoryUiStyle.Cream, new Color(0.75f, 0.24f, 0.20f), Close);
            StoryUiStyle.Center(resume.rectTransform, new Vector2(0f, 230f), new Vector2(700f, 80f));

            // ---- SETTINGS (teks saja, seperti di main menu) ----
            // Saat dipencet, bar Volume + Brightness muncul di bawahnya.
            Text settingsBtn = StoryUiStyle.MakeTextButton(_panel.transform, "SettingsBtn", MissionText.PauseSettings, 44,
                                                           StoryUiStyle.Cream, new Color(0.75f, 0.24f, 0.20f), ToggleSettings);
            StoryUiStyle.Center(settingsBtn.rectTransform, new Vector2(0f, 135f), new Vector2(700f, 66f));

            // wadah bar setting: disembunyikan sampai SETTINGS dipencet
            _settingsRows = new GameObject("SettingsRows", typeof(RectTransform));
            _settingsRows.transform.SetParent(_panel.transform, false);
            RectTransform srt = _settingsRows.GetComponent<RectTransform>();
            StoryUiStyle.Center(srt, Vector2.zero, new Vector2(960f, 260f));

            // ---- VOLUME ----
            Text volLabel = StoryUiStyle.MakeText(_settingsRows.transform, "VolumeLabel", MissionText.PauseVolume, 34,
                                                  StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(volLabel.rectTransform, new Vector2(0f, 60f), new Vector2(700f, 46f));

            _volumeSlider = MakeSlider(_settingsRows.transform, new Vector2(0f, 12f), "VolumeSlider");
            _volumeSlider.value = AudioListener.volume;
            _volumeSlider.onValueChanged.AddListener(SetVolume);

            // ---- BRIGHTNESS ----
            Text brightLabel = StoryUiStyle.MakeText(_settingsRows.transform, "BrightnessLabel", MissionText.PauseBrightness, 34,
                                                     StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(brightLabel.rectTransform, new Vector2(0f, -50f), new Vector2(700f, 46f));

            _brightnessSlider = MakeSlider(_settingsRows.transform, new Vector2(0f, -98f), "BrightnessSlider");
            _brightnessSlider.value = savedBright;
            _brightnessSlider.onValueChanged.AddListener(SetBrightness);

            _settingsRows.SetActive(false);

            // BACK TO MAIN MENU
            Text back = StoryUiStyle.MakeTextButton(_panel.transform, "BackToMenu", MissionText.PauseBack, 42,
                                                    StoryUiStyle.Cream, new Color(0.75f, 0.24f, 0.20f), BackToMainMenu);
            StoryUiStyle.Center(back.rectTransform, new Vector2(0f, -230f), new Vector2(900f, 70f));

            Text hint = StoryUiStyle.MakeText(_panel.transform, "Hint", "ESC  TO  RESUME", 24,
                                              StoryUiStyle.CreamDim, TextAnchor.MiddleCenter);
            StoryUiStyle.Center(hint.rectTransform, new Vector2(0f, -330f), new Vector2(700f, 40f));

            _panel.SetActive(false);
            _panelGroup.alpha = 0f;
        }

        private Slider MakeSlider(Transform parent, Vector2 pos, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            StoryUiStyle.Center(rt, pos, new Vector2(640f, 56f));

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
            handleGo.GetComponent<RectTransform>().sizeDelta = new Vector2(26f, 26f);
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

        /// <summary>Buka/tutup bar Volume + Brightness di dalam menu pause.</summary>
        public void ToggleSettings()
        {
            if (_settingsRows == null) return;
            PlayClick();
            _settingsRows.SetActive(!_settingsRows.activeSelf);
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
            if (uiSource != null && uiSource.clip != null) uiSource.Play();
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
