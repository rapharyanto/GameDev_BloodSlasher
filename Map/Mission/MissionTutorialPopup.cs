using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// POPUP TUTORIAL yang muncul sekali di awal gameplay (tepat setelah pemain
    /// spawn di peta, sebelum misi 1 benar-benar berjalan).
    ///
    /// Isinya daftar tombol penting + tombol CONTINUE. Selama popup ini terbuka
    /// pemain dibekukan (tidak bisa jalan/nyerang) dan kursor ditampilkan supaya
    /// tombolnya bisa diklik. Tekan CONTINUE (atau SPACE / ENTER) -> popup hilang
    /// dan misi 1 langsung dimulai.
    ///
    /// Teks dibiarkan dalam bahasa Inggris supaya seragam dengan dialog game.
    /// Kalau mau diubah, edit array TutorialRows di bawah.
    /// </summary>
    public class MissionTutorialPopup : MonoBehaviour
    {
        private const int SortingOrder = 170;      // di atas dialog (160) & tas (155)

        private static readonly string[][] TutorialRows =
        {
            new[] { "WASD",              "To Move The Character" },
            new[] { "LEFT CLICK",        "To Attack and Combos" },
            new[] { "JUMP + LEFT CLICK", "To Attack from air" },
            new[] { "WASD + LEFT SHIFT", "To do Direct Dash" }
        };

        private Canvas _canvas;
        private CanvasGroup _group;
        private GameObject _card;
        private CanvasGroup _cardGroup;
        private RectTransform _cardRect;
        private Text _continueLabel;
        private CanvasGroup _continueGroup;

        private Button _continueButton;
        private bool _done;
        private float _openedAt;

        public bool IsOpen { get; private set; }

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("TutorialCanvas", transform, SortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            // ---- latar gelap penuh (dunia tetap terlihat samar) ----
            GameObject dim = new GameObject("Dim", typeof(RectTransform));
            dim.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Stretch(dim.GetComponent<RectTransform>());
            Image dimImg = dim.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.72f);
            dimImg.raycastTarget = true;      // klik tidak menembus ke dunia

            // ---- kartu ----
            _card = new GameObject("Card", typeof(RectTransform));
            _card.transform.SetParent(_canvas.transform, false);
            _cardRect = _card.GetComponent<RectTransform>();
            StoryUiStyle.Center(_cardRect, new Vector2(0f, 0f), new Vector2(1040f, 560f));

            _cardGroup = _card.AddComponent<CanvasGroup>();
            _cardGroup.alpha = 0f;

            Image bg = _card.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.03f, 0.04f, 0.93f);
            bg.raycastTarget = true;

            // garis merah tipis di sisi atas, gaya yang sama dengan panel misi
            GameObject topLine = new GameObject("TopLine", typeof(RectTransform));
            topLine.transform.SetParent(_card.transform, false);
            RectTransform tlr = topLine.GetComponent<RectTransform>();
            tlr.anchorMin = new Vector2(0f, 1f);
            tlr.anchorMax = new Vector2(1f, 1f);
            tlr.pivot = new Vector2(0.5f, 1f);
            tlr.anchoredPosition = new Vector2(0f, 0f);
            tlr.sizeDelta = new Vector2(0f, 3f);
            Image tlImg = topLine.AddComponent<Image>();
            tlImg.color = new Color(0.78f, 0.24f, 0.20f, 0.95f);
            tlImg.raycastTarget = false;

            // ---- judul ----
            Text title = StoryUiStyle.MakeText(_card.transform, "Title", "TUTORIAL", 56,
                                               StoryUiStyle.Red, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -32f),
                               new Vector2(940f, 66f));
            title.fontStyle = FontStyle.Bold;

            GameObject divider = new GameObject("Divider", typeof(RectTransform));
            divider.transform.SetParent(_card.transform, false);
            RectTransform dr = divider.GetComponent<RectTransform>();
            StoryUiStyle.Place(dr, new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(880f, 2f));
            Image dImg = divider.AddComponent<Image>();
            dImg.color = new Color(0.78f, 0.24f, 0.20f, 0.45f);
            dImg.raycastTarget = false;

            // ---- baris-baris kontrol ----
            for (int i = 0; i < TutorialRows.Length; i++)
            {
                float y = -140f - i * 62f;

                Text key = StoryUiStyle.MakeText(_card.transform, "Key" + i, TutorialRows[i][0],
                                                 30, StoryUiStyle.Gold, TextAnchor.MiddleLeft);
                StoryUiStyle.Place(key.rectTransform, new Vector2(0f, 1f),
                                   new Vector2(92f, y), new Vector2(360f, 40f));

                Text desc = StoryUiStyle.MakeText(_card.transform, "Desc" + i, TutorialRows[i][1],
                                                 28, StoryUiStyle.Cream, TextAnchor.MiddleLeft);
                StoryUiStyle.Place(desc.rectTransform, new Vector2(0f, 1f),
                                   new Vector2(470f, y), new Vector2(500f, 40f));
            }

            // ---- tombol CONTINUE ----
            GameObject btnGo = new GameObject("ContinueButton", typeof(RectTransform));
            btnGo.transform.SetParent(_card.transform, false);
            RectTransform brt = btnGo.GetComponent<RectTransform>();
            StoryUiStyle.Place(brt, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(420f, 76f));

            Image btnBg = btnGo.AddComponent<Image>();
            btnBg.color = new Color(0.30f, 0.06f, 0.06f, 0.95f);
            btnBg.raycastTarget = true;

            Outline btnOutline = btnGo.AddComponent<Outline>();
            btnOutline.effectColor = new Color(0.85f, 0.32f, 0.24f, 0.85f);
            btnOutline.effectDistance = new Vector2(2f, -2f);

            _continueLabel = StoryUiStyle.MakeText(btnGo.transform, "Label", "CONTINUE", 40,
                                                   StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Stretch(_continueLabel.rectTransform);
            _continueGroup = _continueLabel.gameObject.AddComponent<CanvasGroup>();
            _continueGroup.alpha = 1f;

            _continueButton = btnGo.AddComponent<Button>();
            _continueButton.transition = Selectable.Transition.None;
            _continueButton.targetGraphic = btnBg;
            _continueButton.onClick.AddListener(Confirm);

            SetVisible(false);
        }

        // ------------------------------------------------------------------

        public void SetVisible(bool visible)
        {
            IsOpen = visible;
            if (_canvas != null) _canvas.gameObject.SetActive(visible);
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                // HANYA saat terbuka canvas ini menangkap klik (butuh CONTINUE)
                _group.blocksRaycasts = visible;
                _group.interactable = visible;
            }
        }

        /// <summary>Dipanggil tombol CONTINUE.</summary>
        public void Confirm()
        {
            if (!IsOpen) return;
            if (Time.unscaledTime - _openedAt < 0.25f) return;   // hindari klik nyasar

            if (Sounds != null && Sounds.Click != null && Sounds.Source != null)
                Sounds.Source.PlayOneShot(Sounds.Click, 0.8f);

            _done = true;
        }

        /// <summary>
        /// Tampilkan popup dan tunggu sampai pemain menekan CONTINUE.
        /// Pemanggil (MissionDirector) yang mengurus freeze pemain & kursor.
        /// </summary>
        public IEnumerator ShowAndWait()
        {
            _done = false;
            _openedAt = Time.unscaledTime;

            SetVisible(true);
            if (_continueGroup != null) _continueGroup.alpha = 1f;

            // fade-in + pop skala, ease-out
            float t = 0f;
            const float inTime = 0.28f;
            while (t < inTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / inTime);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                _group.alpha = ease;
                _cardGroup.alpha = ease;
                _cardRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, ease);
                yield return null;
            }
            _group.alpha = 1f;
            _cardGroup.alpha = 1f;
            _cardRect.localScale = Vector3.one;

            // tunggu klik CONTINUE / SPACE / ENTER — berkedip halus di labelnya
            float blink = 0f;
            for (int guard = 0; guard < 1000000 && !_done; guard++)
            {
                if (Keyboard.current != null &&
                    (Keyboard.current.spaceKey.wasPressedThisFrame ||
                     Keyboard.current.enterKey.wasPressedThisFrame ||
                     Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                {
                    if (Time.unscaledTime - _openedAt >= 0.25f) _done = true;
                }

                if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame &&
                    Time.unscaledTime - _openedAt >= 0.25f)
                    _done = true;

                if (_continueGroup != null)
                {
                    blink += Time.unscaledDeltaTime * 2.6f;
                    _continueGroup.alpha = Mathf.Lerp(0.55f, 1f, (Mathf.Sin(blink) + 1f) * 0.5f);
                }

                yield return null;
            }

            // fade-out
            t = 0f;
            const float outTime = 0.22f;
            while (t < outTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / outTime);
                _group.alpha = Mathf.SmoothStep(1f, 0f, k);
                _cardRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.97f, k);
                yield return null;
            }
            _group.alpha = 0f;
            SetVisible(false);
        }

        /// <summary>Sumber suara klik UI (diisi MissionDirector, boleh kosong).</summary>
        [System.Serializable]
        public class SoundRefs
        {
            public AudioSource Source;
            public AudioClip Click;
        }

        public SoundRefs Sounds;
    }
}
