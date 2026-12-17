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
            StoryUiStyle.Place(rt, new Vector2(1f, 0.5f), new Vector2(-52f, 40f), new Vector2(190f, 420f));

            // ikon tas
            GameObject iconGo = new GameObject("BackpackIcon", typeof(RectTransform));
            iconGo.transform.SetParent(_root.transform, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            StoryUiStyle.Place(irt, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(96f, 96f));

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
            StoryUiStyle.Place(_slotsRoot, new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(190f, 300f));

            // LATAR GELAP untuk isi tas: sebelumnya transparan penuh sehingga
            // item tidak terbaca di atas dunia 3D. Warna & kepekatan disamakan
            // dengan panel menu pause.
            GameObject bg = new GameObject("SlotsBackground", typeof(RectTransform));
            bg.transform.SetParent(slots.transform, false);
            RectTransform brt = bg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.offsetMin = new Vector2(-16f, -16f);
            brt.offsetMax = new Vector2(16f, 16f);

            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.02f, 0.02f, 0.03f, 0.88f);   // hampir pekat
            bgImg.raycastTarget = false;

            Outline bgOutline = bg.AddComponent<Outline>();
            bgOutline.effectColor = new Color(0.62f, 0.18f, 0.16f, 0.75f);   // garis merah tipis
            bgOutline.effectDistance = new Vector2(1f, -1f);

            // isi tas TERSEMBUNYI sampai logonya dipencet
            slots.SetActive(false);
        }

        /// <summary>Buka/tutup isi tas (dipanggil dari klik logo tas).</summary>
        public void ToggleSlots()
        {
            if (_slotsRoot == null) return;
            PlayClick();

            bool open = !_slotsRoot.gameObject.activeSelf;
            _slotsRoot.gameObject.SetActive(open);
            if (open) ReflowSlots();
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

            if (!_items.Contains(item))
            {
                _items.Add(item);
                BuildSlot(item);
            }
            else
            {
                // slot sudah ada: cukup perbarui angka di label
                GameObject go;
                if (_slotObjects.TryGetValue(item, out go) && go != null) UpdateSlotLabel(item, go);
            }
        }

        /// <summary>Mengurangi satu item. Slot hilang kalau jumlahnya habis.</summary>
        public bool Remove(MissionItem item)
        {
            int n;
            if (!_counts.TryGetValue(item, out n) || n <= 0) return false;

            n--;
            _counts[item] = n;

            GameObject go;
            bool hasSlot = _slotObjects.TryGetValue(item, out go) && go != null;

            if (n <= 0)
            {
                _items.Remove(item);
                if (hasSlot)
                {
                    Destroy(go);
                    _slotObjects.Remove(item);
                }
                ReflowSlots();
                return true;
            }

            if (hasSlot) UpdateSlotLabel(item, go);
            return true;
        }

        /// <summary>Label slot: nama item + jumlah ("Healing Potion  x3").</summary>
        private void UpdateSlotLabel(MissionItem item, GameObject slot)
        {
            if (slot == null) return;

            Transform t = slot.transform.Find("Label");
            Text label = t != null ? t.GetComponent<Text>() : null;
            if (label == null) return;

            int n = Count(item);
            label.text = n > 1 ? NameFor(item) + "  x" + n : NameFor(item);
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

        private void BuildSlot(MissionItem item)
        {
            GameObject slot = new GameObject("Slot_" + item, typeof(RectTransform));
            slot.transform.SetParent(_slotsRoot, false);

            RectTransform rt = slot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(96f, 108f);

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(slot.transform, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.5f, 1f);
            irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(80f, 80f);

            Image img = iconGo.AddComponent<Image>();
            img.sprite = IconFor(item);
            img.preserveAspect = true;
            img.raycastTarget = false;

            Text label = StoryUiStyle.MakeText(slot.transform, "Label", NameFor(item), 17,
                                               StoryUiStyle.CreamDim, TextAnchor.UpperCenter);
            StoryUiStyle.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                               new Vector2(190f, 26f));

            // ---- area klik: klik slot = pakai item ----
            GameObject hit = new GameObject("Hit", typeof(RectTransform));
            hit.transform.SetParent(slot.transform, false);
            StoryUiStyle.Stretch(hit.GetComponent<RectTransform>());

            Image hitImg = hit.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.001f);
            hitImg.raycastTarget = true;

            Button btn = hit.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hitImg;

            MissionItem captured = item;
            btn.onClick.AddListener(delegate
            {
                PlayClick();
                if (onUseItem != null) onUseItem(captured);
            });

            _slotObjects[item] = slot;
            UpdateSlotLabel(item, slot);
            ReflowSlots();
        }

        private void ReflowSlots()
        {
            if (_slotsRoot == null) return;
            float y = 0f;
            for (int i = 0; i < _items.Count; i++)
            {
                GameObject go;
                if (!_slotObjects.TryGetValue(_items[i], out go) || go == null) continue;
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, y);
                y -= 112f;
            }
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
