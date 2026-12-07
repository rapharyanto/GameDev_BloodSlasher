using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Ikon trofi + panel achievement di main menu.
    ///
    /// Semua UI dibuat lewat kode di canvas terpisah (sortingOrder tinggi),
    /// jadi tata letak menu yang sudah ada TIDAK tersentuh sama sekali.
    ///
    /// Ikon trofi hanya muncul kalau pemain sudah menyelesaikan minimal satu
    /// ending. Pemain baru melihat menu persis seperti sebelumnya.
    /// </summary>
    public class AchievementPanel : MonoBehaviour
    {
        [Header("Aset (otomatis dari Resources kalau kosong)")]
        public Sprite trophyGold;
        public Sprite trophyLocked;
        public Font titleFont;   // bloodcrow
        public Font bodyFont;    // LegacyRuntime

        [Header("Penempatan ikon")]
        public Vector2 iconAnchor = new Vector2(1f, 0f);   // kanan bawah
        public Vector2 iconOffset = new Vector2(-56f, 56f);
        public float iconSize = 96f;

        private Canvas _canvas;
        private GameObject _iconButton;
        private GameObject _panel;
        private CanvasGroup _panelGroup;
        private Text _counterLabel;
        private bool _open;

        // ------------------------------------------------------------------

        private void Start()
        {
            LoadAssets();
            BuildIcon();
            BuildPanel();
            Refresh();
        }

        private void Update()
        {
            if (_open && StoryInput.CancelPressed()) Close();
        }

        private void LoadAssets()
        {
            if (trophyGold == null) trophyGold = Resources.Load<Sprite>("Story/trophy_gold");
            if (trophyLocked == null) trophyLocked = Resources.Load<Sprite>("Story/trophy_locked");
            if (titleFont == null) titleFont = Resources.Load<Font>("Story/bloodcrow");
            if (bodyFont == null)
            {
                try { bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch { bodyFont = null; }
            }
        }

        // ------------------------------------------------------------------
        // Membangun UI
        // ------------------------------------------------------------------

        private Canvas EnsureCanvas()
        {
            if (_canvas != null) return _canvas;

            GameObject go = new GameObject("AchievementCanvas");
            go.transform.SetParent(transform, false);

            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;   // di atas canvas menu

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return _canvas;
        }

        private void BuildIcon()
        {
            EnsureCanvas();

            _iconButton = new GameObject("TrophyButton", typeof(RectTransform));
            _iconButton.transform.SetParent(_canvas.transform, false);

            RectTransform rt = _iconButton.GetComponent<RectTransform>();
            rt.anchorMin = iconAnchor;
            rt.anchorMax = iconAnchor;
            rt.pivot = iconAnchor;
            rt.anchoredPosition = iconOffset;
            rt.sizeDelta = new Vector2(iconSize, iconSize);

            Image img = _iconButton.AddComponent<Image>();
            img.sprite = trophyGold;
            img.preserveAspect = true;
            img.raycastTarget = true;

            Button btn = _iconButton.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(Toggle);

            // angka kecil "1/2" di bawah ikon
            _counterLabel = MakeText(_iconButton.transform, "Counter", "1/2",
                                     22, TextAnchor.MiddleCenter, bodyFont, new Color(0.95f, 0.85f, 0.55f));
            RectTransform crt = _counterLabel.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -4f);
            crt.sizeDelta = new Vector2(120f, 30f);
        }

        private void BuildPanel()
        {
            EnsureCanvas();

            _panel = new GameObject("AchievementPanel", typeof(RectTransform));
            _panel.transform.SetParent(_canvas.transform, false);

            RectTransform prt = _panel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;

            _panelGroup = _panel.AddComponent<CanvasGroup>();

            // latar gelap
            Image bg = _panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.94f);
            bg.raycastTarget = true;

            // judul
            Text title = MakeText(_panel.transform, "Title", "ACHIEVEMENTS",
                                  64, TextAnchor.MiddleCenter, titleFont, new Color(0.93f, 0.88f, 0.78f));
            RectTransform trt = title.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -110f);
            trt.sizeDelta = new Vector2(1400f, 100f);

            Text sub = MakeText(_panel.transform, "Sub",
                                "COMPLETED  " + AchievementStore.UnlockedCount + " / " + AchievementStore.TotalAchievements,
                                28, TextAnchor.MiddleCenter, bodyFont, new Color(0.62f, 0.62f, 0.66f));
            RectTransform srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0.5f, 1f);
            srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.anchoredPosition = new Vector2(0f, -215f);
            srt.sizeDelta = new Vector2(1400f, 40f);

            // dua baris achievement
            BuildRow(_panel.transform, 0, AchievementStore.SaviorName, AchievementStore.SaviorDesc,
                     AchievementStore.IsUnlocked(AchievementStore.SaviorId), -300f);
            BuildRow(_panel.transform, 1, AchievementStore.EternalName, AchievementStore.EternalDesc,
                     AchievementStore.IsUnlocked(AchievementStore.EternalId), -470f);

            // tombol kembali
            GameObject backGo = new GameObject("BackButton", typeof(RectTransform));
            backGo.transform.SetParent(_panel.transform, false);
            RectTransform brt = backGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 80f);
            brt.sizeDelta = new Vector2(420f, 84f);

            Image bimg = backGo.AddComponent<Image>();
            bimg.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);

            Button bbtn = backGo.AddComponent<Button>();
            bbtn.targetGraphic = bimg;
            bbtn.onClick.AddListener(Close);

            Text btxt = MakeText(backGo.transform, "Label", "BACK", 36,
                                 TextAnchor.MiddleCenter, titleFont, new Color(0.90f, 0.86f, 0.78f));
            Stretch(btxt.rectTransform);

            _panel.SetActive(false);
        }

        private void BuildRow(Transform parent, int index, string name, string desc, bool unlocked, float y)
        {
            GameObject row = new GameObject("Row" + index, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 1f);
            rrt.anchorMax = new Vector2(0.5f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0f, y);
            rrt.sizeDelta = new Vector2(1200f, 140f);

            // panel baris
            Image rowBg = row.AddComponent<Image>();
            rowBg.color = unlocked ? new Color(0.16f, 0.14f, 0.10f, 0.95f)
                                   : new Color(0.10f, 0.10f, 0.11f, 0.90f);

            // ikon trofi
            GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(row.transform, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(24f, 0f);
            irt.sizeDelta = new Vector2(96f, 96f);

            Image iimg = iconGo.AddComponent<Image>();
            iimg.sprite = unlocked ? trophyGold : trophyLocked;
            iimg.preserveAspect = true;
            iimg.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.45f);

            // nama
            Text nameText = MakeText(row.transform, "Name",
                                     unlocked ? name : "???",
                                     38, TextAnchor.MiddleLeft, titleFont,
                                     unlocked ? new Color(0.98f, 0.88f, 0.55f) : new Color(0.45f, 0.45f, 0.48f));
            RectTransform nrt = nameText.rectTransform;
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.anchoredPosition = new Vector2(140f, -22f);
            nrt.sizeDelta = new Vector2(-170f, 48f);

            // deskripsi
            Text descText = MakeText(row.transform, "Desc",
                                     unlocked ? desc : "Not yet achieved. Finish another ending to unlock.",
                                     24, TextAnchor.UpperLeft, bodyFont,
                                     unlocked ? new Color(0.82f, 0.82f, 0.85f) : new Color(0.42f, 0.42f, 0.46f));
            RectTransform drt = descText.rectTransform;
            drt.anchorMin = new Vector2(0f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(140f, -74f);
            drt.sizeDelta = new Vector2(-170f, 56f);
        }

        // ------------------------------------------------------------------
        // Utilitas UI
        // ------------------------------------------------------------------

        private static Text MakeText(Transform parent, string name, string content, int size,
                                     TextAnchor anchor, Font font, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Text t = go.AddComponent<Text>();
            t.text = content;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (font != null) t.font = font;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------
        // Buka / tutup
        // ------------------------------------------------------------------

        public void Refresh()
        {
            bool has = AchievementStore.HasAnyEnding;
            if (_iconButton != null) _iconButton.SetActive(has);
            if (_counterLabel != null)
                _counterLabel.text = AchievementStore.UnlockedCount + "/" + AchievementStore.TotalAchievements;
        }

        public void Toggle()
        {
            if (_open) Close(); else Open();
        }

        public void Open()
        {
            if (_panel == null) return;
            _open = true;
            _panel.SetActive(true);
            StartCoroutine(FadeGroup(_panelGroup, 0f, 1f, 0.25f));
        }

        public void Close()
        {
            if (_panel == null) return;
            _open = false;
            StartCoroutine(FadeGroup(_panelGroup, 1f, 0f, 0.2f, true));
        }

        private IEnumerator FadeGroup(CanvasGroup group, float from, float to, float duration, bool deactivateAfter = false)
        {
            if (group == null) yield break;
            group.alpha = from;
            group.blocksRaycasts = to > 0.5f;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            group.alpha = to;
            group.blocksRaycasts = to > 0.5f;

            if (deactivateAfter && _panel != null) _panel.SetActive(false);
        }
    }
}
