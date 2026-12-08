using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Ikon trofi + popup achievement.
    ///
    /// Aturan tampil ikon:
    ///  - HANYA di main menu, dan HANYA kalau pemain sudah menyelesaikan
    ///    minimal satu ending (happy atau bad). Pemain baru tidak melihat ikon.
    ///  - Selama loading screen dan selama cerita berjalan ikon disembunyikan.
    ///    Izinnya default TERSEMBUNYI dan baru dinyalakan bootstrap saat menu siap.
    ///
    /// Popup memakai kerangka yang sama dengan Credits dan Settings:
    /// satu font (bloodcrow), judul merah, teks krem, tanpa kotak.
    /// </summary>
    public class AchievementPanel : MonoBehaviour
    {
        [Header("Aset")]
        public Sprite trophyGold;
        public Sprite trophyLocked;

        [Header("Penempatan ikon")]
        public Vector2 iconAnchor = new Vector2(1f, 0f);   // kanan bawah
        public Vector2 iconOffset = new Vector2(-70f, 70f);
        public float iconSize = 104f;

        [Header("Audio")]
        public AudioSource uiSource;

        private Canvas _canvas;
        private GameObject _iconRoot;
        private GameObject _panel;
        private CanvasGroup _panelGroup;
        private Text _counterLabel;
        private Text _subLabel;

        // Baris dibuat sekali, isinya diperbarui lewat Refresh().
        private Text[] _nameLabels = new Text[2];
        private Text[] _descLabels = new Text[2];
        private Image[] _icons = new Image[2];

        private bool _open;
        private bool _iconAllowed = false;   // default TERSEMBUNYI

        private const int SortingOrder = 210;

        // Tata letak baris (relatif ke area isi popup)
        //   baris 1: nama 644-698, deskripsi 604-668
        //   baris 2: nama 454-508, deskripsi 414-478
        // Jarak antar elemen dijaga >= 20 px supaya tidak bertabrakan.
        private const float Row1Y = 115f;
        private const float Row2Y = -75f;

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
        }

        // ------------------------------------------------------------------
        // Ikon trofi di pojok
        // ------------------------------------------------------------------

        private void BuildIcon()
        {
            if (_canvas == null) _canvas = StoryUiStyle.CreateCanvas("AchievementCanvas", transform, SortingOrder);

            _iconRoot = new GameObject("TrophyButton", typeof(RectTransform));
            _iconRoot.transform.SetParent(_canvas.transform, false);

            RectTransform rt = _iconRoot.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, iconAnchor, iconOffset, new Vector2(iconSize, iconSize));

            Image img = _iconRoot.AddComponent<Image>();
            img.sprite = trophyGold;
            img.preserveAspect = true;
            img.raycastTarget = true;

            Button btn = _iconRoot.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(Toggle);

            _counterLabel = StoryUiStyle.MakeText(_iconRoot.transform, "Counter", "0/2",
                                                  StoryUiStyle.SizeIconCounter, StoryUiStyle.Gold,
                                                  TextAnchor.MiddleCenter);
            StoryUiStyle.Place(_counterLabel.rectTransform, new Vector2(0.5f, 0f),
                               new Vector2(0f, -6f), new Vector2(160f, 34f));
        }

        // ------------------------------------------------------------------
        // Popup
        // ------------------------------------------------------------------

        private void BuildPanel()
        {
            if (_canvas == null) _canvas = StoryUiStyle.CreateCanvas("AchievementCanvas", transform, SortingOrder);

            Transform content = StoryUiStyle.BuildPopupFrame(
                _canvas.transform, "AchievementPanel", "ACHIEVEMENTS", Close,
                out _panel, out _panelGroup, out _subLabel);

            BuildRow(content, 0, Row1Y);
            BuildRow(content, 1, Row2Y);
        }

        /// <summary>
        /// Satu baris achievement.
        ///
        /// Tata letak (dari kiri ke kanan):
        ///   ikon 104x104  |  nama achievement  |  deskripsi di bawah nama
        ///
        /// Nama dan deskripsi diberi kotak sendiri-sendiri dengan pivot berbeda
        /// (nama bawah-kiri, deskripsi atas-kiri) supaya TIDAK saling menimpa.
        /// </summary>
        private void BuildRow(Transform content, int index, float y)
        {
            // --- ikon ---
            GameObject iconGo = new GameObject("Icon" + index, typeof(RectTransform));
            iconGo.transform.SetParent(content, false);

            RectTransform irt = iconGo.GetComponent<RectTransform>();
            StoryUiStyle.Center(irt, new Vector2(-560f, y + 14f), new Vector2(96f, 96f));

            Image iimg = iconGo.AddComponent<Image>();
            iimg.preserveAspect = true;
            iimg.raycastTarget = false;
            _icons[index] = iimg;

            // --- nama: rata kiri, titik acuan bawah ---
            Text nameText = StoryUiStyle.MakeText(content, "Name" + index, "",
                                                  StoryUiStyle.SizeEntryName,
                                                  StoryUiStyle.Gold, TextAnchor.LowerLeft);
            RectTransform nrt = nameText.rectTransform;
            nrt.anchorMin = new Vector2(0.5f, 0.5f);
            nrt.anchorMax = new Vector2(0.5f, 0.5f);
            nrt.pivot = new Vector2(0f, 0f);            // bawah-kiri
            nrt.anchoredPosition = new Vector2(-470f, y + 8f);
            nrt.sizeDelta = new Vector2(1050f, 54f);
            _nameLabels[index] = nameText;

            // --- deskripsi: rata kiri, titik acuan atas (di BAWAH nama) ---
            Text descText = StoryUiStyle.MakeText(content, "Desc" + index, "",
                                                  StoryUiStyle.SizeEntryDesc,
                                                  StoryUiStyle.Cream, TextAnchor.UpperLeft);
            RectTransform drt = descText.rectTransform;
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.pivot = new Vector2(0f, 1f);            // atas-kiri
            drt.anchoredPosition = new Vector2(-470f, y - 12f);
            drt.sizeDelta = new Vector2(1050f, 58f);
            _descLabels[index] = descText;
        }

        // ------------------------------------------------------------------
        // Isi data
        // ------------------------------------------------------------------

        private void ApplyRow(int index, string name, string desc, string id)
        {
            bool unlocked = AchievementStore.IsUnlocked(id);

            if (_nameLabels[index] != null)
            {
                _nameLabels[index].text = unlocked ? name : "???";
                _nameLabels[index].color = unlocked ? StoryUiStyle.Gold : StoryUiStyle.LockedGrey;
            }

            if (_descLabels[index] != null)
            {
                _descLabels[index].text = unlocked ? desc : "Finish another ending to unlock this trophy.";
                _descLabels[index].color = unlocked ? StoryUiStyle.Cream : StoryUiStyle.LockedGrey;
            }

            if (_icons[index] != null)
            {
                _icons[index].sprite = unlocked ? trophyGold : trophyLocked;
                _icons[index].color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.40f);
            }
        }

        // ------------------------------------------------------------------
        // Tampil / sembunyi
        // ------------------------------------------------------------------

        /// <summary>
        /// Mengizinkan atau melarang ikon trofi tampil. Dipakai bootstrap:
        /// true hanya saat main menu benar-benar siap dipakai pemain.
        /// </summary>
        public void SetIconVisible(bool allowed)
        {
            _iconAllowed = allowed;
            ApplyIconVisibility();
        }

        private void ApplyIconVisibility()
        {
            if (_iconRoot == null) return;
            bool show = _iconAllowed && AchievementStore.HasAnyEnding;
            _iconRoot.SetActive(show);
        }

        public void Refresh()
        {
            if (_counterLabel != null)
                _counterLabel.text = AchievementStore.UnlockedCount + "/" + AchievementStore.TotalAchievements;

            if (_subLabel != null)
                _subLabel.text = "COMPLETED  " + AchievementStore.UnlockedCount + " / " +
                                 AchievementStore.TotalAchievements;

            ApplyRow(0, AchievementStore.SaviorName, AchievementStore.SaviorDesc,
                     AchievementStore.SaviorId);
            ApplyRow(1, AchievementStore.EternalName, AchievementStore.EternalDesc,
                     AchievementStore.EternalId);

            ApplyIconVisibility();
        }

        public void Toggle()
        {
            if (_open) Close(); else Open();
        }

        /// <summary>Dipanggil saat popup dibuka (bootstrap menyembunyikan menu).</summary>
        public System.Action onOpened;

        /// <summary>Dipanggil saat popup ditutup (bootstrap mengembalikan menu).</summary>
        public System.Action onClosed;

        public void Open()
        {
            if (_panel == null) return;
            _open = true;
            PlayClick();
            Refresh();
            if (onOpened != null) onOpened();

            // Latar popup transparan, jadi ikon trofi di pojok akan terlihat
            // menembus popup. Sembunyikan selama popup terbuka.
            if (_iconRoot != null) _iconRoot.SetActive(false);

            _panel.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(FadeGroup(_panelGroup, 0f, 1f, 0.22f));
        }

        public void Close()
        {
            if (_panel == null || !_open) return;
            _open = false;
            PlayClick();
            StopAllCoroutines();
            StartCoroutine(FadeGroup(_panelGroup, 1f, 0f, 0.18f, true));
            ApplyIconVisibility();     // tampilkan lagi ikon trofi di menu
            if (onClosed != null) onClosed();
        }

        private void PlayClick()
        {
            if (uiSource != null && uiSource.clip != null) uiSource.Play();
        }

        private IEnumerator FadeGroup(CanvasGroup group, float from, float to, float duration,
                                     bool deactivateAfter = false)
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
