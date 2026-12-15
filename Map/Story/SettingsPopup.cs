using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Popup SETTINGS yang dibuat dari kode, dengan format yang sama seperti
    /// menu Settings asli:
    ///
    ///   SETTINGS                 (judul merah)
    ///   Volume                   (label merah, rata kiri)
    ///     [==== slider ====]
    ///   Brightness               (label merah, rata kiri)
    ///     [==== slider ====]
    ///   BACK                     (teks merah, tengah)
    ///
    /// Slider dibuat dari kode dengan bentuk yang sama seperti slider scene:
    /// track gelap, isi merah, knob merah.
    ///
    /// Panel Settings bawaan scene disembunyikan saat popup dibuka, lalu
    /// ditampilkan lagi kalau pemain menekan BACK. File scene tidak diubah.
    /// </summary>
    public class SettingsPopup : MonoBehaviour
    {
        private const int SortingOrder = 230;

        private Canvas _canvas;
        private GameObject _panel;
        private CanvasGroup _group;
        private bool _open;

        private Slider _volumeSlider;
        private Slider _brightnessSlider;
        private Image _brightnessOverlay;

        /// <summary>Dipanggil saat popup ditutup (untuk mengembalikan menu).</summary>
        public System.Action onClosed;

        /// <summary>Overlay gelap milik scene; dipakai untuk mengatur brightness.</summary>
        public Image brightnessOverlay;

        public AudioSource uiSource;

        public bool IsOpen { get { return _open; } }

        // Tata letak (relatif ke tengah layar).
        //
        // Aturan: label dan slider memakai SATU kolom yang sama.
        //   - label rata kiri pada x = -450
        //   - slider juga mulai (ujung kiri) di x = -450
        //   - lebar slider 900, jadi berakhir di x = +450
        // Dengan begitu label dan slider benar-benar sejajar, tidak
        // menggantung ke kiri/kanan.
        private const float ColumnLeftX = -450f;
        private const float SliderWidth = 900f;

        private const float Label1Y = 190f;
        private const float Slider1Y = 115f;
        private const float Label2Y = -5f;
        private const float Slider2Y = -80f;

        // ------------------------------------------------------------------

        private void Awake()
        {
            Build();
        }

        private void Update()
        {
            if (_open && StoryInput.CancelPressed()) Close();
        }

        private void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("SettingsCanvas", transform, SortingOrder);

            Text subtitle;
            Transform content = StoryUiStyle.BuildPopupFrame(
                _canvas.transform, "SettingsPanel", "SETTINGS", Close,
                out _panel, out _group, out subtitle);

            if (subtitle != null) subtitle.text = string.Empty;

            // --- Volume ---
            MakeLabel(content, "VolumeLabel", "Volume", Label1Y);
            _volumeSlider = MakeSlider(content, "VolumeSlider", Slider1Y);
            _volumeSlider.onValueChanged.AddListener(SetVolume);

            // --- Brightness ---
            MakeLabel(content, "BrightnessLabel", "Brightness", Label2Y);
            _brightnessSlider = MakeSlider(content, "BrightnessSlider", Slider2Y);
            _brightnessSlider.onValueChanged.AddListener(SetBrightness);
        }

        private void MakeLabel(Transform parent, string name, string text, float y)
        {
            // Rata kiri pada kolom yang sama dengan slider: pivot kiri, x = ColumnLeftX.
            Text t = StoryUiStyle.MakeText(parent, name, text, 70, StoryUiStyle.Red,
                                           TextAnchor.MiddleLeft);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);          // titik acuan KIRI
            rt.anchoredPosition = new Vector2(ColumnLeftX, y);
            rt.sizeDelta = new Vector2(SliderWidth, 90f);
        }

        // ------------------------------------------------------------------
        // Slider dari kode
        // ------------------------------------------------------------------

        /// <summary>
        /// Membuat slider dengan bentuk yang sama seperti slider di scene:
        /// track gelap setinggi 24 px, isi merah, knob merah 28x28.
        /// Semua dibuat dari Image biasa (tanpa sprite), jadi tidak butuh aset.
        /// </summary>
        private Slider MakeSlider(Transform parent, string name, float y)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            StoryUiStyle.Center(rt, new Vector2(0f, y), new Vector2(SliderWidth, 64f));

            Slider slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.direction = Slider.Direction.LeftToRight;

            // --- track ---
            GameObject bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(go.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.anchoredPosition = Vector2.zero;
            bgRt.sizeDelta = new Vector2(0f, 24f);

            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.85f);
            bgImg.raycastTarget = false;

            // --- area isi ---
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.5f);
            faRt.anchorMax = new Vector2(1f, 0.5f);
            faRt.pivot = new Vector2(0.5f, 0.5f);
            faRt.anchoredPosition = Vector2.zero;
            faRt.sizeDelta = new Vector2(-20f, 24f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = StoryUiStyle.Red;
            fillImg.raycastTarget = false;

            // --- area knob ---
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = new Vector2(0f, 0f);
            haRt.anchorMax = new Vector2(1f, 1f);
            haRt.pivot = new Vector2(0.5f, 0.5f);
            haRt.anchoredPosition = Vector2.zero;
            haRt.sizeDelta = new Vector2(-20f, 0f);

            GameObject handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(28f, 28f);

            Image handleImg = handleGo.AddComponent<Image>();
            handleImg.color = StoryUiStyle.Red;
            handleImg.raycastTarget = true;

            // --- sambungkan ---
            slider.fillRect = fillRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;

            return slider;
        }

        // ------------------------------------------------------------------
        // Nilai
        // ------------------------------------------------------------------

        private void SetVolume(float value)
        {
            AudioListener.volume = value;
        }

        private void SetBrightness(float value)
        {
            if (_brightnessOverlay == null) return;
            Color c = _brightnessOverlay.color;
            c.a = 1f - value;
            _brightnessOverlay.color = c;
        }

        /// <summary>Menyamakan posisi slider dengan kondisi game saat ini.</summary>
        private void SyncValues()
        {
            if (_brightnessOverlay == null) _brightnessOverlay = brightnessOverlay;

            if (_volumeSlider != null)
                _volumeSlider.SetValueWithoutNotify(AudioListener.volume);

            if (_brightnessSlider != null && _brightnessOverlay != null)
                _brightnessSlider.SetValueWithoutNotify(1f - _brightnessOverlay.color.a);
        }

        // ------------------------------------------------------------------

        public void Open()
        {
            if (_panel == null) return;
            _open = true;
            PlayClick();
            SyncValues();
            _panel.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Fade(0f, 1f, 0.22f));
        }

        public void Close()
        {
            if (_panel == null || !_open) return;
            _open = false;
            PlayClick();
            StopAllCoroutines();
            StartCoroutine(Fade(1f, 0f, 0.18f, true));
            if (onClosed != null) onClosed();
        }

        private void PlayClick()
        {
            if (uiSource != null && uiSource.clip != null) uiSource.Play();
        }

        private IEnumerator Fade(float from, float to, float duration, bool deactivateAfter = false)
        {
            if (_group == null) yield break;
            _group.alpha = from;
            _group.blocksRaycasts = to > 0.5f;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            _group.alpha = to;
            _group.blocksRaycasts = to > 0.5f;

            if (deactivateAfter && _panel != null) _panel.SetActive(false);
        }
    }
}
