using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Gaya visual bersama untuk SEMUA popup (Achievement, Credits, Settings).
    ///
    /// Diselaraskan dengan menu asli yang sudah ada:
    ///  - satu font saja: bloodcrow
    ///  - judul merah #6F2828
    ///  - teks isi krem #EBD4BE
    ///  - tanpa kotak / panel per-baris / border
    ///
    /// Semua ukuran mengacu pada resolusi referensi 1920x1080, sama seperti
    /// CanvasScaler milik menu.
    /// </summary>
    public static class StoryUiStyle
    {
        // --- Palet (diambil dari Menu.prefab / scene) ---
        public static readonly Color Red = new Color(0.435f, 0.157f, 0.157f, 1f);        // #6F2828
        public static readonly Color RedDim = new Color(0.435f, 0.157f, 0.157f, 0.45f);
        public static readonly Color Cream = new Color(0.922f, 0.831f, 0.745f, 1f);      // #EBD4BE
        public static readonly Color CreamDim = new Color(0.922f, 0.831f, 0.745f, 0.55f);
        public static readonly Color Gold = new Color(0.98f, 0.84f, 0.45f, 1f);
        public static readonly Color LockedGrey = new Color(0.52f, 0.50f, 0.47f, 1f);
        public static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.88f);
        /// <summary>Latar hitam pekat: tidak ada yang tembus sama sekali.</summary>
        public static readonly Color BackdropOpaque = new Color(0f, 0f, 0f, 1f);
        /// <summary>
        /// Latar popup TRANSPARAN. Panel menu (PLAY/SETTINGS/CREDITS/QUIT)
        /// disembunyikan saat popup dibuka, jadi yang terlihat di belakang hanya
        /// pergerakan kamera scene. Tetap raycastTarget supaya klik tidak
        /// menembus ke tombol di belakangnya.
        /// </summary>
        public static readonly Color BackdropClear = new Color(0f, 0f, 0f, 0f);

        // --- Ukuran teks (konsisten di semua popup) ---
        public const int SizePopupTitle = 84;
        public const int SizeSectionHeader = 40;
        public const int SizeEntryName = 46;
        public const int SizeEntryDesc = 30;
        public const int SizeListItem = 32;
        public const int SizeBackButton = 64;
        public const int SizeIconCounter = 26;

        // --- Kerangka popup bersama (dipakai ketiga popup) ---
        // Jarak vertikal diatur supaya judul, sub-judul, garis, dan isi tidak
        // saling bertabrakan. Angka dalam koordinat layar 1080.
        public const float TitleY = 415f;          // glif judul  ~97-161
        public const float SubtitleY = 340f;       // glif sub    ~192-208
        public const float DividerTopY = 292f;     // garis atas  ~248
        public const float ContentTopY = 240f;     // isi mulai   ~310
        public const float DividerBottomY = -230f; // garis bawah ~770
        public const float BackY = -310f;          // glif BACK   ~830-878
        public const float DividerWidth = 1500f;

        private static Font _mainFont;

        /// <summary>Font tunggal untuk seluruh UI: bloodcrow.</summary>
        public static Font MainFont
        {
            get
            {
                if (_mainFont == null)
                    _mainFont = Resources.Load<Font>("Story/bloodcrow");
                return _mainFont;
            }
        }

        // ------------------------------------------------------------------
        // Canvas
        // ------------------------------------------------------------------

        public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        // ------------------------------------------------------------------
        // Teks
        // ------------------------------------------------------------------

        public static Text MakeText(Transform parent, string name, string content, int size,
                                    Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Text t = go.AddComponent<Text>();
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;          // teks apa adanya, tanpa tag
            if (MainFont != null) t.font = MainFont;

            return t;
        }

        /// <summary>Teks yang bisa diklik (tombol BACK) — tanpa kotak latar.</summary>
        public static Text MakeTextButton(Transform parent, string name, string content, int size,
                                          Color normal, Color pressed, System.Action onClick)
        {
            Text t = MakeText(parent, name, content, size, normal, TextAnchor.MiddleCenter);
            t.raycastTarget = true;

            Button btn = t.gameObject.AddComponent<Button>();
            btn.targetGraphic = t;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            cb.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (onClick != null) btn.onClick.AddListener(() => onClick());

            return t;
        }

        /// <summary>Garis pemisah tipis — pengganti kotak, sesuai gaya menu asli.</summary>
        public static Image MakeDivider(Transform parent, float width, float y)
        {
            GameObject go = new GameObject("Divider", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(width, 3f);

            Image img = go.AddComponent<Image>();
            img.color = RedDim;
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------------
        // Kerangka popup: satu bentuk untuk Achievement, Credits, Settings
        // ------------------------------------------------------------------

        /// <summary>
        /// Membuat panel popup standar: latar gelap penuh, judul merah di atas,
        /// garis pemisah, area isi, dan tombol BACK berupa teks.
        ///
        /// Mengembalikan Transform area isi — popup tinggal menaruh baris-barisnya
        /// di dalamnya, sehingga tata letaknya otomatis seragam.
        /// </summary>
        public static Transform BuildPopupFrame(Transform canvasTransform, string panelName,
                                                string title, System.Action onBack,
                                                out GameObject panel, out CanvasGroup group,
                                                out Text subtitle)
        {
            panel = new GameObject(panelName, typeof(RectTransform));
            panel.transform.SetParent(canvasTransform, false);
            Stretch(panel.GetComponent<RectTransform>());

            group = panel.AddComponent<CanvasGroup>();

            // Latar TRANSPARAN: panel menu (PLAY/SETTINGS/CREDITS/QUIT) sudah
            // disembunyikan oleh bootstrap, jadi yang terlihat di belakang hanya
            // pergerakan kamera scene. Image tetap dipasang (alpha 0) supaya
            // klik tidak menembus ke objek di belakangnya.
            Image bg = panel.AddComponent<Image>();
            bg.color = BackdropClear;
            bg.raycastTarget = true;

            Text titleText = MakeText(panel.transform, "Title", title,
                                      SizePopupTitle, Red, TextAnchor.MiddleCenter);
            Center(titleText.rectTransform, new Vector2(0f, TitleY), new Vector2(1500f, 110f));

            subtitle = MakeText(panel.transform, "Sub", "", 32, CreamDim, TextAnchor.MiddleCenter);
            Center(subtitle.rectTransform, new Vector2(0f, SubtitleY), new Vector2(1500f, 44f));

            MakeDivider(panel.transform, DividerWidth, DividerTopY);
            MakeDivider(panel.transform, DividerWidth, DividerBottomY);

            Text back = MakeTextButton(panel.transform, "BackButton", "BACK",
                                       SizeBackButton, Red, new Color(0.65f, 0.25f, 0.25f), onBack);
            Center(back.rectTransform, new Vector2(0f, BackY), new Vector2(500f, 100f));

            panel.SetActive(false);

            // area isi: tempat baris-baris diletakkan
            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(panel.transform, false);
            RectTransform crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(DividerWidth, 520f);

            return content.transform;
        }

        // ------------------------------------------------------------------
        // Penempatan
        // ------------------------------------------------------------------

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Center(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>
        /// Menaruh teks dengan titik acuan kiri-atas, supaya baris-baris isi
        /// selalu rata kiri pada kolom yang sama.
        /// </summary>
        public static RectTransform TopLeft(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
