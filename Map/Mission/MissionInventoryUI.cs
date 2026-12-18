using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    public enum MissionItem
    {
        Flintstone = 0,
        BloodCharm = 1,
        HealingBrew = 2
    }

    /// <summary>
    /// Tas punggung di tengah kanan layar.
    ///
    /// Ikon tas sudah ada sejak game dimulai (isinya kosong), lalu setiap item
    /// yang didapat pemain muncul sebagai slot di bawahnya — persis seperti
    /// permintaan: "backpack dari awal sudah ada tetapi isinya kosong".
    ///
    /// Juga menampilkan popup "YOU RECEIVE ..." saat item pertama kali didapat.
    /// </summary>
    public class MissionInventoryUI : MonoBehaviour
    {
        private const int SortingOrder = 155;

        private Canvas _canvas;
        private CanvasGroup _group;
        private GameObject _root;
        private RectTransform _slotsRoot;

        private GameObject _popup;
        private CanvasGroup _popupGroup;
        private Image _popupIcon;
        private Text _popupName;
        private Text _popupDesc;
        private RectTransform _popupCard;

        private readonly List<MissionItem> _items = new List<MissionItem>();
        private readonly Dictionary<MissionItem, GameObject> _slotObjects = new Dictionary<MissionItem, GameObject>();
        private readonly Dictionary<MissionItem, int> _counts = new Dictionary<MissionItem, int>();

        private Coroutine _popupRoutine;

        /// <summary>Dipanggil saat pemain mengklik sebuah item di dalam tas.</summary>
        public System.Action<MissionItem> onUseItem;

        // ------------------------------------------------------------------

        public IReadOnlyList<MissionItem> Items { get { return _items; } }

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("InventoryCanvas", transform, SortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 1f;
            // Tombol tas + slot item HARUS bisa diklik, jadi raycast dibiarkan
            // hidup (isi canvas ini hanya ikon tas, bukan panel penuh layar).
            _group.blocksRaycasts = false;
            _group.interactable = false;

            BuildBackpack();
            BuildPopup();
            SetVisible(false);
        }

        private void BuildBackpack()
        {
            _root = new GameObject("BackpackRoot", typeof(RectTransform));
            _root.transform.SetParent(_canvas.transform, false);

            RectTransform rt = _root.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, new Vector2(1f, 0.5f), new Vector2(-52f, 40f), new Vector2(200f, 470f));

            // ---- label "TAB" di ATAS ikon tas ----
            // Supaya pemain tahu tombol mana yang membuka tas.
            Text tab = StoryUiStyle.MakeText(_root.transform, "TabLabel", MissionText.BagTabKey,
                                             34, StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(tab.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 2f),
                               new Vector2(160f, 40f));

            Shadow tabShadow = tab.gameObject.AddComponent<Shadow>();
            tabShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            tabShadow.effectDistance = new Vector2(2f, -2f);

            // ikon tas
            GameObject iconGo = new GameObject("BackpackIcon", typeof(RectTransform));
            iconGo.transform.SetParent(_root.transform, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            StoryUiStyle.Place(irt, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(92f, 92f));

            Image icon = iconGo.AddComponent<Image>();
            icon.sprite = MissionIcons.Backpack;
            icon.preserveAspect = true;
            icon.raycastTarget = true;      // bisa diklik

            // klik logo tas = buka/tutup isi tas
            UnityEngine.UI.Button bagButton = iconGo.AddComponent<UnityEngine.UI.Button>();
            bagButton.transition = UnityEngine.UI.Selectable.Transition.None;
            bagButton.onClick.AddListener(ToggleSlots);

            // bingkai tipis supaya terlihat seperti "slot"
            Outline ol = iconGo.AddComponent<Outline>();
            ol.effectColor = new Color(0.92f, 0.83f, 0.74f, 0.18f);
            ol.effectDistance = new Vector2(1f, -1f);

            GameObject slots = new GameObject("Slots", typeof(RectTransform));
            slots.transform.SetParent(_root.transform, false);
            _slotsRoot = slots.GetComponent<RectTransform>();
            StoryUiStyle.Place(_slotsRoot, new Vector2(0.5f, 1f), new Vector2(0f, -152f),
                               new Vector2(200f, 4 * SlotRowHeight + 24f));

            // LATAR GELAP untuk isi tas: sebelumnya transparan penuh sehingga
            // item tidak terbaca di atas dunia 3D. Warna & kepekatan disamakan
            // dengan panel menu pause.
            GameObject bg = new GameObject("SlotsBackground", typeof(RectTransform));
            bg.transform.SetParent(slots.transform, false);
            RectTransform brt = bg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.offsetMin = new Vector2(-10f, -10f);
            brt.offsetMax = new Vector2(10f, 10f);

            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.02f, 0.02f, 0.03f, 0.72f);
            bgImg.raycastTarget = false;

            Outline bgOutline = bg.AddComponent<Outline>();
            bgOutline.effectColor = new Color(0.62f, 0.18f, 0.16f, 0.75f);   // garis merah tipis
            bgOutline.effectDistance = new Vector2(1f, -1f);

            // 4 kotak slot (nomor 1..4) — TETAP ada walau masih kosong
            BuildSlots();

            // isi tas TERSEMBUNYI sampai logonya dipencet
            slots.SetActive(false);
        }

        // ==================================================================
        // 4 kotak slot dengan nomor 1..4
        // ==================================================================

        private const int SlotCount = 4;
        private const float SlotRowHeight = 82f;

        private class SlotVisual
        {
            public GameObject root;
            public Image icon;
            public Text count;
            public Image frame;
            public Text number;
        }

        private readonly List<SlotVisual> _slots = new List<SlotVisual>();

        private void BuildSlots()
        {
            Color frameIdle = new Color(0.10f, 0.09f, 0.10f, 0.85f);
            Color outline = new Color(0.62f, 0.18f, 0.16f, 0.85f);

            for (int i = 0; i < SlotCount; i++)
            {
                GameObject slot = new GameObject("Slot" + (i + 1), typeof(RectTransform));
                slot.transform.SetParent(_slotsRoot, false);

                RectTransform srt = slot.GetComponent<RectTransform>();
                StoryUiStyle.Place(srt, new Vector2(0.5f, 1f),
                                   new Vector2(0f, 12f - i * SlotRowHeight),
                                   new Vector2(190f, SlotRowHeight - 6f));

                // ---- nomor slot di SISI KIRI kotak ----
                Text number = StoryUiStyle.MakeText(slot.transform, "Number", (i + 1).ToString(),
                                                    30, StoryUiStyle.Gold, TextAnchor.MiddleCenter);
                StoryUiStyle.Center(number.rectTransform, new Vector2(-68f, 0f), new Vector2(40f, 40f));

                // ---- kotak slot ----
                GameObject frameGo = new GameObject("Frame", typeof(RectTransform));
                frameGo.transform.SetParent(slot.transform, false);
                StoryUiStyle.Center(frameGo.GetComponent<RectTransform>(), new Vector2(8f, 0f),
                                    new Vector2(74f, 74f));

                Image frame = frameGo.AddComponent<Image>();
                frame.color = frameIdle;
                frame.raycastTarget = true;

                Outline frameOutline = frameGo.AddComponent<Outline>();
                frameOutline.effectColor = outline;
                frameOutline.effectDistance = new Vector2(1f, -1f);

                // ---- ikon item di dalam kotak ----
                GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(frameGo.transform, false);
                StoryUiStyle.Center(iconGo.GetComponent<RectTransform>(), Vector2.zero,
                                    new Vector2(58f, 58f));

                Image icon = iconGo.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = false;                 // kosong = tanpa ikon

                // ---- jumlah item (x2) di pojok kanan bawah kotak ----
                Text count = StoryUiStyle.MakeText(frameGo.transform, "Count", string.Empty,
                                                   20, StoryUiStyle.Cream, TextAnchor.LowerRight);
                StoryUiStyle.Place(count.rectTransform, new Vector2(1f, 0f), new Vector2(-5f, 3f),
                                   new Vector2(50f, 24f));

                Shadow cs = count.gameObject.AddComponent<Shadow>();
                cs.effectColor = new Color(0f, 0f, 0f, 0.95f);
                cs.effectDistance = new Vector2(1.5f, -1.5f);

                // ---- klik kotak = pakai item di slot itu ----
                int slotIndex = i;
                UnityEngine.UI.Button btn = frameGo.AddComponent<UnityEngine.UI.Button>();
                btn.transition = UnityEngine.UI.Selectable.Transition.None;
                btn.targetGraphic = frame;
                btn.onClick.AddListener(delegate
                {
                    MissionItem item = ItemAtSlot(slotIndex);
                    if (Count(item) <= 0) return;      // slot kosong: tidak ada efek
                    PlayClick();
                    if (onUseItem != null) onUseItem(item);
                });

                SlotVisual v = new SlotVisual();
                v.root = slot;
                v.icon = icon;
                v.count = count;
                v.frame = frame;
                v.number = number;
                _slots.Add(v);
            }

            RefreshSlots();
        }

        /// <summary>Item yang menempati nomor slot (1..4). Slot 4 selalu kosong.</summary>
        public MissionItem ItemAtSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex > 2) return MissionItem.HealingBrew;   // slot 4 = cadangan
            return (MissionItem)slotIndex;
        }

        /// <summary>Perbarui ikon + jumlah di keempat kotak sesuai isi tas.</summary>
        private void RefreshSlots()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                SlotVisual v = _slots[i];
                if (v == null || v.icon == null) continue;

                int slotIndex = i;
                MissionItem item = ItemAtSlot(slotIndex);
                int n = (slotIndex <= 2) ? Count(item) : 0;

                bool owned = n > 0;
                v.icon.enabled = owned;
                if (owned) v.icon.sprite = IconFor(item);

                if (v.count != null) v.count.text = n > 1 ? "x" + n : string.Empty;

                if (v.frame != null)
                    v.frame.color = owned
                        ? new Color(0.16f, 0.10f, 0.10f, 0.92f)
                        : new Color(0.10f, 0.09f, 0.10f, 0.55f);
            }
        }

        /// <summary>Buka/tutup isi tas (dipanggil dari klik logo tas).</summary>
        public void ToggleSlots()
        {
            if (_slotsRoot == null) return;
            PlayClick();

            bool open = !_slotsRoot.gameObject.activeSelf;
            _slotsRoot.gameObject.SetActive(open);
            if (open) RefreshSlots();
        }

        // ------------------------------------------------------------------
        // Suara klik: SATU klip untuk semua UI (Story/ui_click)
        // ------------------------------------------------------------------
        private AudioSource _clickSource;

        public void PlayClick()
        {
            if (_clickSource == null)
            {
                _clickSource = gameObject.GetComponent<AudioSource>();
                if (_clickSource == null) _clickSource = gameObject.AddComponent<AudioSource>();
                _clickSource.playOnAwake = false;
                _clickSource.spatialBlend = 0f;
                _clickSource.loop = false;
            }
            if (_clickSource.clip == null)
                _clickSource.clip = Resources.Load<AudioClip>("Story/ui_click");
            if (_clickSource.clip != null)
                _clickSource.PlayOneShot(_clickSource.clip, 0.8f);
        }

        public bool SlotsOpen
        {
            get { return _slotsRoot != null && _slotsRoot.gameObject.activeSelf; }
        }

        private void BuildPopup()
        {
            _popup = new GameObject("ReceivePopup", typeof(RectTransform));
            _popup.transform.SetParent(_canvas.transform, false);
            StoryUiStyle.Stretch(_popup.GetComponent<RectTransform>());

            _popupGroup = _popup.AddComponent<CanvasGroup>();
            _popupGroup.alpha = 0f;
            _popupGroup.blocksRaycasts = false;

            GameObject card = new GameObject("Card", typeof(RectTransform));
            card.transform.SetParent(_popup.transform, false);
            _popupCard = card.GetComponent<RectTransform>();
            StoryUiStyle.Center(_popupCard, new Vector2(0f, 40f), new Vector2(560f, 340f));

            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.02f, 0.03f, 0.82f);
            bg.raycastTarget = false;

            GameObject acc = new GameObject("Accent", typeof(RectTransform));
            acc.transform.SetParent(card.transform, false);
            RectTransform art = acc.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(1f, 0f);
            art.pivot = new Vector2(0.5f, 0f);
            art.anchoredPosition = new Vector2(0f, 0f);
            art.sizeDelta = new Vector2(0f, 3f);
            Image ai = acc.AddComponent<Image>();
            ai.color = new Color(0.85f, 0.32f, 0.24f, 0.9f);
            ai.raycastTarget = false;

            Text header = StoryUiStyle.MakeText(card.transform, "Header", MissionText.ReceiveHeader,
                                                26, StoryUiStyle.Red, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f),
                               new Vector2(500f, 32f));

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(card.transform, false);
            StoryUiStyle.Center(iconGo.GetComponent<RectTransform>(), new Vector2(0f, 34f), new Vector2(150f, 150f));
            _popupIcon = iconGo.AddComponent<Image>();
            _popupIcon.preserveAspect = true;
            _popupIcon.raycastTarget = false;

            _popupName = StoryUiStyle.MakeText(card.transform, "Name", string.Empty, 36,
                                               StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(_popupName.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f),
                               new Vector2(520f, 44f));

            _popupDesc = StoryUiStyle.MakeText(card.transform, "Desc", string.Empty, 22,
                                               StoryUiStyle.CreamDim, TextAnchor.MiddleCenter);
            StoryUiStyle.Place(_popupDesc.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 22f),
                               new Vector2(480f, 44f));

            _popup.SetActive(false);
        }

        // ==================================================================

        public void SetVisible(bool visible)
        {
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                // hanya hidup saat bermain, supaya tidak menahan klik di menu
                _group.blocksRaycasts = visible;
                _group.interactable = visible;
            }
        }

        public bool Has(MissionItem item) { return Count(item) > 0; }

        /// <summary>Berapa banyak item ini di dalam tas (ramuan bisa ditumpuk).</summary>
        public int Count(MissionItem item)
        {
            int n;
            return _counts.TryGetValue(item, out n) ? n : 0;
        }

        public void Add(MissionItem item)
        {
            int n;
            _counts.TryGetValue(item, out n);
            _counts[item] = n + 1;

            if (!_items.Contains(item)) _items.Add(item);
            RefreshSlots();
        }

        /// <summary>Mengurangi satu item. Slot jadi kosong kalau jumlahnya habis.</summary>
        public bool Remove(MissionItem item)
        {
            int n;
            if (!_counts.TryGetValue(item, out n) || n <= 0) return false;

            n--;
            _counts[item] = n;
            if (n <= 0) _items.Remove(item);

            RefreshSlots();
            return true;
        }

        public static Sprite IconFor(MissionItem item)
        {
            if (item == MissionItem.Flintstone) return MissionIcons.Flintstone;
            if (item == MissionItem.BloodCharm) return MissionIcons.BloodCharm;
            return MissionIcons.Potion;
        }

        public static string NameFor(MissionItem item)
        {
            if (item == MissionItem.Flintstone) return MissionText.FlintstoneName;
            if (item == MissionItem.BloodCharm) return MissionText.CharmName;
            return MissionText.PotionName;
        }

        public static string DescFor(MissionItem item)
        {
            if (item == MissionItem.Flintstone) return MissionText.FlintstoneDesc;
            if (item == MissionItem.BloodCharm) return MissionText.CharmDesc;
            return MissionText.PotionDesc;
        }

        // ==================================================================
        // Popup "YOU RECEIVE ..."
        // ==================================================================

        public void ShowReceive(MissionItem item, float hold = 2.2f)
        {
            if (_popupRoutine != null) StopCoroutine(_popupRoutine);
            _popupRoutine = StartCoroutine(ReceiveRoutine(item, hold));
        }

        private IEnumerator ReceiveRoutine(MissionItem item, float hold)
        {
            if (_popupIcon != null) _popupIcon.sprite = IconFor(item);
            if (_popupName != null) _popupName.text = NameFor(item);
            if (_popupDesc != null) _popupDesc.text = DescFor(item);

            _popup.SetActive(true);

            // pop-in: skala + fade
            float t = 0f;
            const float inTime = 0.28f;
            while (t < inTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / inTime);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                _popupGroup.alpha = ease;
                _popupCard.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, ease);
                yield return null;
            }
            _popupGroup.alpha = 1f;
            _popupCard.localScale = Vector3.one;

            yield return new WaitForSecondsRealtime(hold);

            t = 0f;
            const float outTime = 0.45f;
            while (t < outTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / outTime);
                _popupGroup.alpha = 1f - k;
                yield return null;
            }
            _popupGroup.alpha = 0f;
            _popup.SetActive(false);
            _popupRoutine = null;
        }

        public void HidePopup()
        {
            if (_popupRoutine != null) { StopCoroutine(_popupRoutine); _popupRoutine = null; }
            if (_popupGroup != null) _popupGroup.alpha = 0f;
            if (_popup != null) _popup.SetActive(false);
        }
    }
}
