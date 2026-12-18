using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Panel STATUS BUFF di sisi KIRI-TENGAH layar.
    ///
    /// Gunanya: pemain langsung tahu efek apa yang sedang dia bawa setelah
    /// memakai item, misalnya:
    ///     +25% ATTACK SPEED    (Runic Flintstone)
    ///     DAMAGE x2            (Ancestral Blood Charm)
    ///
    /// Selain daftar yang menetap, setiap kali item dipakai muncul teks besar
    /// sebentar di tengah layar ("+25% ATTACK SPEED") supaya efeknya terasa
    /// saat itu juga — termasuk ramuan (+60 HEALTH) yang tidak menetap.
    ///
    /// Semua dibuat dari kode (tanpa prefab) dan memakai gaya UI misi:
    /// font bloodcrow, emas untuk angka, krem untuk keterangan.
    /// </summary>
    public class MissionBuffHud : MonoBehaviour
    {
        private const int SortingOrder = 149;     // di bawah dialog (160) & tas (155)
        private const float RowHeight = 46f;
        private const float RowGap = 6f;
        private const float PanelWidth = 380f;

        private Canvas _canvas;
        private CanvasGroup _group;

        private GameObject _root;
        private RectTransform _rows;
        private Text _header;

        private readonly List<Row> _rowList = new List<Row>();
        private readonly Dictionary<string, Row> _byKey = new Dictionary<string, Row>();

        // teks besar "+25% ATTACK SPEED" yang muncul sebentar
        private Text _flash;
        private CanvasGroup _flashGroup;
        private Coroutine _flashRoutine;
        private Vector2 _flashBase;

        private class Row
        {
            public string key;
            public GameObject root;
            public CanvasGroup group;
            public RectTransform rect;
        }

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("BuffCanvas", transform, SortingOrder);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            BuildList();
            BuildFlash();

            SetVisible(false);
        }

        private void BuildList()
        {
            _root = new GameObject("BuffRoot", typeof(RectTransform));
            _root.transform.SetParent(_canvas.transform, false);

            // KIRI-TENGAH layar (bukan pojok atas, itu milik panel misi)
            RectTransform rt = _root.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, new Vector2(0f, 0.5f), new Vector2(44f, 0f),
                               new Vector2(PanelWidth, 340f));

            _header = StoryUiStyle.MakeText(_root.transform, "Header", MissionText.BuffHeader,
                                            22, StoryUiStyle.Gold, TextAnchor.UpperLeft);
            StoryUiStyle.Place(_header.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f),
                               new Vector2(PanelWidth, 26f));
            _header.text = string.Empty;    // baru tampil kalau sudah ada buff

            GameObject rowsGo = new GameObject("Rows", typeof(RectTransform));
            rowsGo.transform.SetParent(_root.transform, false);
            _rows = rowsGo.GetComponent<RectTransform>();
            StoryUiStyle.Place(_rows, new Vector2(0f, 1f), new Vector2(0f, -30f),
                               new Vector2(PanelWidth, 300f));
        }

        private void BuildFlash()
        {
            // Teks besar di tengah layar, sedikit di atas garis tengah.
            _flash = StoryUiStyle.MakeText(_canvas.transform, "BuffFlash", string.Empty, 46,
                                           StoryUiStyle.Gold, TextAnchor.MiddleCenter);
            _flash.fontStyle = FontStyle.Bold;
            StoryUiStyle.Center(_flash.rectTransform, new Vector2(0f, 120f), new Vector2(1400f, 70f));
            _flashBase = _flash.rectTransform.anchoredPosition;

            Shadow sh = _flash.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(2f, -2f);

            _flashGroup = _flash.gameObject.AddComponent<CanvasGroup>();
            _flashGroup.alpha = 0f;
        }

        // ==================================================================
        // API
        // ==================================================================

        public void SetVisible(bool visible)
        {
            if (_group != null) _group.alpha = visible ? 1f : 0f;
            if (!visible) HideFlashInstant();
        }

        /// <summary>
        /// Tambahkan/ perbarui satu buff menetap.
        /// key dipakai untuk mencegah baris dobel (mis. "flint").
        /// </summary>
        public void AddBuff(string key, string value, string source)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_canvas == null) return;

            Row row;
            if (_byKey.TryGetValue(key, out row))
            {
                // sudah ada: cukup perbarui teksnya, tidak menambah baris baru
                Text[] texts = row.root.GetComponentsInChildren<Text>(true);
                if (texts.Length > 0) texts[0].text = value;
                if (texts.Length > 1) texts[1].text = source;
                return;
            }

            GameObject go = new GameObject("Buff_" + key, typeof(RectTransform));
            go.transform.SetParent(_rows, false);

            RectTransform rr = go.GetComponent<RectTransform>();
            StoryUiStyle.Place(rr, new Vector2(0f, 1f),
                               new Vector2(0f, -(_rowList.Count * (RowHeight + RowGap))),
                               new Vector2(PanelWidth, RowHeight));

            CanvasGroup cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;

            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.45f);
            bg.raycastTarget = false;

            // garis aksen merah di kiri, sama seperti panel misi
            GameObject acc = new GameObject("Accent", typeof(RectTransform));
            acc.transform.SetParent(go.transform, false);
            RectTransform art = acc.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(0f, 1f);
            art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = new Vector2(0f, 0f);
            art.sizeDelta = new Vector2(4f, 0f);
            Image ai = acc.AddComponent<Image>();
            ai.color = new Color(0.78f, 0.24f, 0.20f, 0.95f);
            ai.raycastTarget = false;

            Text val = StoryUiStyle.MakeText(go.transform, "Value", value, 25,
                                             StoryUiStyle.Gold, TextAnchor.MiddleLeft);
            StoryUiStyle.Place(val.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 6f),
                               new Vector2(PanelWidth - 24f, 26f));

            Text src = StoryUiStyle.MakeText(go.transform, "Source", source, 17,
                                             StoryUiStyle.CreamDim, TextAnchor.MiddleLeft);
            StoryUiStyle.Place(src.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, -12f),
                               new Vector2(PanelWidth - 24f, 20f));

            Row newRow = new Row();
            newRow.key = key;
            newRow.root = go;
            newRow.group = cg;
            newRow.rect = rr;

            _rowList.Add(newRow);
            _byKey[key] = newRow;

            if (_header != null) _header.text = MissionText.BuffHeader;
            StartCoroutine(PopIn(cg, rr));
        }

        /// <summary>Sebutkan efek item sebentar di tengah layar (mis. "+60 HEALTH").</summary>
        public void FlashGain(string text, float hold = 1.5f)
        {
            if (_canvas == null || _flash == null) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine(text, hold));
        }

        /// <summary>Hapus semua baris buff (dipakai saat menyiapkan layar ending).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < _rowList.Count; i++)
                if (_rowList[i].root != null) Destroy(_rowList[i].root);

            _rowList.Clear();
            _byKey.Clear();
            if (_header != null) _header.text = string.Empty;
            HideFlashInstant();
        }

        public int BuffCount { get { return _rowList.Count; } }

        /// <summary>Teks baris buff ke-index (untuk validasi / debug).</summary>
        public string DebugRowText(int index)
        {
            if (index < 0 || index >= _rowList.Count) return string.Empty;
            Text[] texts = _rowList[index].root.GetComponentsInChildren<Text>(true);
            string s = string.Empty;
            for (int i = 0; i < texts.Length; i++) s += texts[i].text + " | ";
            return s;
        }

        // ------------------------------------------------------------------

        private IEnumerator PopIn(CanvasGroup cg, RectTransform rt)
        {
            const float dur = 0.26f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - k, 3f);      // ease-out
                cg.alpha = ease;
                rt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);
                yield return null;
            }
            cg.alpha = 1f;
            rt.localScale = Vector3.one;
        }

        private IEnumerator FlashRoutine(string text, float hold)
        {
            if (_flash != null) _flash.text = text;

            // ease-in-out untuk masuk
            float t = 0f;
            const float inTime = 0.22f;
            while (t < inTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / inTime);
                _flashGroup.alpha = Mathf.SmoothStep(0f, 1f, k);
                _flash.rectTransform.anchoredPosition =
                    _flashBase + new Vector2(0f, Mathf.Lerp(-18f, 0f, Mathf.SmoothStep(0f, 1f, k)));
                yield return null;
            }
            _flashGroup.alpha = 1f;

            yield return new WaitForSecondsRealtime(hold);

            t = 0f;
            const float outTime = 0.5f;
            while (t < outTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / outTime);
                _flashGroup.alpha = Mathf.SmoothStep(1f, 0f, k);
                _flash.rectTransform.anchoredPosition =
                    _flashBase + new Vector2(0f, Mathf.Lerp(0f, 16f, Mathf.SmoothStep(0f, 1f, k)));
                yield return null;
            }
            _flashGroup.alpha = 0f;
            _flashRoutine = null;
        }

        private void HideFlashInstant()
        {
            if (_flashRoutine != null) { StopCoroutine(_flashRoutine); _flashRoutine = null; }
            if (_flashGroup != null) _flashGroup.alpha = 0f;
        }
    }
}
