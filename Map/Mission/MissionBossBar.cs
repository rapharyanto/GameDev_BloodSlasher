using UnityEngine;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// BAR NYAWA BOS: satu bar MEMANJANG di TENGAH ATAS layar, lengkap dengan
    /// nama bos dan angka HP — gaya boss fight (bukan bar kecil di atas kepala).
    ///
    /// Kenapa digeser sedikit ke kanan (BossBarOffsetX = 170):
    /// panel misi di kiri atas menempati x = 0..602 di layar 1920. Bar selebar
    /// 900 yang benar-benar di tengah akan mulai di x = 510 dan MENABRAK panel
    /// itu. Dengan offset +170 bar menempati 680..1580: tetap terbaca sebagai
    /// "tengah atas", tanpa menyentuh objective di kiri atas.
    ///
    /// Isi bar diperpendek lewat anchorMax.x (bukan Image.fillAmount) supaya
    /// tetap benar walau Image tidak memakai sprite.
    /// </summary>
    public class MissionBossBar : MonoBehaviour
    {
        private const int SortingOrder = 151;

        public const float BarWidth = 900f;
        public const float BarHeight = 30f;
        public const float BarOffsetX = 170f;
        public const float BarTopY = -30f;

        private Canvas _canvas;
        private CanvasGroup _group;
        private GameObject _root;
        private RectTransform _fillRect;
        private Image _fill;
        private Text _name;
        private Text _hpText;
        private Image _bg;

        private EPCombat.Health _health;
        private float _shown01 = 1f;
        private float _last01 = 1f;
        private float _flashUntil;
        private bool _built;

        // ------------------------------------------------------------------

        public void Build()
        {
            if (_built) return;
            _built = true;

            _canvas = StoryUiStyle.CreateCanvas("BossBarCanvas", transform, SortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _root = new GameObject("BossBar", typeof(RectTransform));
            _root.transform.SetParent(_canvas.transform, false);

            RectTransform rt = _root.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, new Vector2(0.5f, 1f),
                               new Vector2(BarOffsetX, BarTopY),
                               new Vector2(BarWidth, BarHeight + 58f));

            // ---- nama bos (kiri atas bar) ----
            _name = StoryUiStyle.MakeText(_root.transform, "Name", string.Empty, 24,
                                          StoryUiStyle.Gold, TextAnchor.LowerLeft);
            StoryUiStyle.Place(_name.rectTransform, new Vector2(0f, 1f),
                               new Vector2(2f, 0f), new Vector2(620f, 28f));

            Shadow nameShadow = _name.gameObject.AddComponent<Shadow>();
            nameShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            nameShadow.effectDistance = new Vector2(1.5f, -1.5f);

            // ---- angka HP (kanan atas bar) ----
            _hpText = StoryUiStyle.MakeText(_root.transform, "Hp", string.Empty, 20,
                                            StoryUiStyle.CreamDim, TextAnchor.LowerRight);
            StoryUiStyle.Place(_hpText.rectTransform, new Vector2(1f, 1f),
                               new Vector2(-2f, 0f), new Vector2(320f, 28f));

            // ---- latar bar ----
            GameObject bgGo = new GameObject("BG", typeof(RectTransform));
            bgGo.transform.SetParent(_root.transform, false);
            RectTransform bgr = bgGo.GetComponent<RectTransform>();
            bgr.anchorMin = new Vector2(0f, 1f);
            bgr.anchorMax = new Vector2(1f, 1f);
            bgr.pivot = new Vector2(0.5f, 1f);
            bgr.anchoredPosition = new Vector2(0f, -34f);
            bgr.sizeDelta = new Vector2(0f, BarHeight);

            _bg = bgGo.AddComponent<Image>();
            _bg.color = new Color(0f, 0f, 0f, 0.72f);
            _bg.raycastTarget = false;

            Outline outline = bgGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.78f, 0.24f, 0.20f, 0.75f);
            outline.effectDistance = new Vector2(1f, -1f);

            // ---- isi bar ----
            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(bgGo.transform, false);
            _fillRect = fillGo.GetComponent<RectTransform>();
            _fillRect.anchorMin = new Vector2(0f, 0f);
            _fillRect.anchorMax = new Vector2(1f, 1f);
            _fillRect.pivot = new Vector2(0f, 0.5f);
            _fillRect.offsetMin = new Vector2(2f, 2f);
            _fillRect.offsetMax = new Vector2(-2f, -2f);

            _fill = fillGo.AddComponent<Image>();
            _fill.color = new Color(0.82f, 0.10f, 0.10f, 1f);
            _fill.raycastTarget = false;

            SetVisible(false);
        }

        // ==================================================================
        // API
        // ==================================================================

        /// <summary>Tampilkan bar untuk Health target (bos) — diikuti tiap frame.</summary>
        public void Show(EPCombat.Health health, string bossName)
        {
            if (!_built) Build();

            _health = health;
            if (_name != null)
                _name.text = string.IsNullOrEmpty(bossName) ? string.Empty : bossName.ToUpperInvariant();

            if (health != null)
            {
                _shown01 = health.HealthPercent;
                _last01 = health.HealthPercent;
            }

            if (_hpText != null) _hpText.text = string.Empty;
            SetVisible(true);
            Apply();
        }

        public void Hide()
        {
            _health = null;
            SetVisible(false);
        }

        public bool IsVisible
        {
            get { return _group != null && _group.alpha > 0.5f; }
        }

        /// <summary>Batas kiri/kanan bar dalam koordinat layar 1920 (untuk cek tumpang tindih).</summary>
        public static float LeftEdgeInReference { get { return 960f + BarOffsetX - BarWidth * 0.5f; } }
        public static float RightEdgeInReference { get { return 960f + BarOffsetX + BarWidth * 0.5f; } }

        /// <summary>Nilai 0..1 yang sedang digambar (untuk validasi).</summary>
        public float Displayed01 { get { return _shown01; } }

        private void SetVisible(bool visible)
        {
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = false;
            }
            if (_root != null && _root.activeSelf != visible) _root.SetActive(visible);
        }

        // ------------------------------------------------------------------

        private void Update()
        {
            Apply();
        }

        private void Apply()
        {
            if (_fill == null) return;

            EPCombat.Health hp = _health;
            if (hp == null) return;

            float target = hp.HealthPercent;

            // kedip merah muda sebentar setiap kali HP turun (umpan balik hit)
            if (target < _last01 - 0.0001f) _flashUntil = Time.unscaledTime + 0.13f;
            _last01 = target;

            _shown01 = Mathf.MoveTowards(_shown01, target, Time.unscaledDeltaTime * 0.55f);

            float want = Mathf.Clamp01(_shown01);
            if (Mathf.Abs(_fillRect.anchorMax.x - want) > 0.0008f)
            {
                // hanya ditulis kalau berubah — menulis tiap frame memaksa canvas rebuild
                Vector2 am = _fillRect.anchorMax;
                am.x = want;
                _fillRect.anchorMax = am;
            }

            Color c = Time.unscaledTime < _flashUntil
                ? new Color(1f, 0.55f, 0.45f, 1f)
                : new Color(0.82f, 0.10f, 0.10f, 1f);
            if (_fill.color != c) _fill.color = c;

            if (_hpText != null)
            {
                string txt = Mathf.CeilToInt(hp.CurrentHealth) + " / " + Mathf.CeilToInt(hp.MaxHealth);
                if (_hpText.text != txt) _hpText.text = txt;
            }

            if (hp.IsDead) Hide();
        }
    }
}
