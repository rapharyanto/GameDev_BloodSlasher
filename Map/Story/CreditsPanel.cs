using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Popup CREDITS bergaya menu asli: satu font (bloodcrow), judul merah,
    /// teks krem, tanpa kotak / panel / border.
    ///
    /// Isi credit TIDAK ditulis di kode. Teksnya dibaca langsung dari panel
    /// CreditsMenu milik scene (AssetCredit & DeveloperCredit), lalu dipecah
    /// per baris. Jadi kalau daftar nama di scene diubah, popup ini otomatis
    /// ikut berubah tanpa perlu menyentuh kode.
    ///
    /// Panel Credits bawaan prefab disembunyikan saat popup dibuka, lalu
    /// ditampilkan lagi kalau pemain menekan BACK. File scene/prefab tidak diubah.
    /// </summary>
    public class CreditsPanel : MonoBehaviour
    {
        private const int SortingOrder = 220;

        private Canvas _canvas;
        private GameObject _panel;
        private CanvasGroup _group;
        private bool _open;

        private Transform _content;

        /// <summary>Dipanggil saat popup ditutup (untuk mengembalikan menu).</summary>
        public System.Action onClosed;

        /// <summary>Sumber teks credit dari scene. Diisi bootstrap.</summary>
        public GameObject creditsSource;

        public AudioSource uiSource;

        public bool IsOpen { get { return _open; } }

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
            _canvas = StoryUiStyle.CreateCanvas("CreditsCanvas", transform, SortingOrder);

            _content = StoryUiStyle.BuildPopupFrame(
                _canvas.transform, "CreditsPanel", "CREDITS", Close,
                out _panel, out _group, out _unusedSubtitle);

            RebuildContent();
        }

        private Text _unusedSubtitle;

        // ------------------------------------------------------------------
        // Membaca isi credit dari scene
        // ------------------------------------------------------------------

        private class Section
        {
            public string header;
            public List<string> lines = new List<string>();
        }

        /// <summary>
        /// Mengambil header + daftar baris dari sebuah Text milik scene.
        /// Format aslinya: "JUDUL:\n• Nama\n• Nama". Baris pertama jadi header,
        /// sisanya jadi daftar (tanpa bullet, karena popup ini tanpa hiasan).
        /// </summary>
        private static Section ParseSection(string raw)
        {
            Section s = new Section();
            if (string.IsNullOrEmpty(raw)) return s;

            string[] rows = raw.Replace("\r", "").Split('\n');
            for (int i = 0; i < rows.Length; i++)
            {
                string line = rows[i].Trim();
                if (line.Length == 0) continue;

                if (i == 0 || line.EndsWith(":"))
                {
                    // header: buang titik dua di akhir
                    s.header = line.TrimEnd(':').Trim();
                    continue;
                }

                // buang bullet di depan
                line = line.TrimStart('•', '-', ' ').Trim();
                if (line.Length > 0) s.lines.Add(line);
            }

            return s;
        }

        private List<Section> ReadSections()
        {
            List<Section> result = new List<Section>();

            if (creditsSource == null) return result;

            // Urutan kolom mengikuti urutan anak di scene: AssetCredit, DeveloperCredit.
            foreach (Transform child in creditsSource.transform)
            {
                Text t = child.GetComponent<Text>();
                if (t == null) continue;
                if (child.name == "Credit" || child.name == "Back") continue;

                Section s = ParseSection(t.text);
                if (s.lines.Count > 0 || !string.IsNullOrEmpty(s.header))
                    result.Add(s);
            }

            return result;
        }

        // ------------------------------------------------------------------
        // Menyusun tampilan
        // ------------------------------------------------------------------

        private void RebuildContent()
        {
            if (_content == null) return;

            List<Section> sections = ReadSections();

            // Kalau isi yang sudah terpasang sama dengan data di scene, jangan
            // dibangun ulang. Ini mencegah duplikasi saat popup dibuka berulang.
            if (_built && SectionsEqual(sections, _builtSections))
            {
                if (_emptyLabel != null) _emptyLabel.gameObject.SetActive(sections.Count == 0);
                return;
            }

            // bersihkan isi lama. Destroy() baru berlaku di akhir frame, jadi
            // objek lama juga dinonaktifkan segera supaya tidak ikut ter-render
            // satu frame lagi.
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Transform c = _content.GetChild(i);
                c.gameObject.SetActive(false);
                Destroy(c.gameObject);
            }
            _emptyLabel = null;

            if (sections.Count == 0)
            {
                _emptyLabel = StoryUiStyle.MakeText(_content, "Empty", "NO CREDITS DATA",
                                                    StoryUiStyle.SizeListItem,
                                                    StoryUiStyle.CreamDim, TextAnchor.MiddleCenter);
                StoryUiStyle.Center(_emptyLabel.rectTransform, Vector2.zero, new Vector2(1000f, 60f));
                Remember(sections);
                return;
            }

            // Dua kolom kalau ada dua bagian, satu kolom di tengah kalau cuma satu.
            float[] columnX = sections.Count >= 2
                ? new float[] { -430f, 430f }
                : new float[] { 0f };

            float top = StoryUiStyle.ContentTopY - 5f;
            const float lineHeight = 50f;

            for (int s = 0; s < sections.Count; s++)
            {
                float x = columnX[Mathf.Min(s, columnX.Length - 1)];

                Text h = StoryUiStyle.MakeText(_content, "Header" + s, sections[s].header,
                                               46, StoryUiStyle.Cream, TextAnchor.MiddleCenter);
                StoryUiStyle.Place(h.rectTransform, new Vector2(0.5f, 0.5f),
                                   new Vector2(x, top), new Vector2(780f, 50f));

                for (int i = 0; i < sections[s].lines.Count; i++)
                {
                    Text t = StoryUiStyle.MakeText(_content, "Line" + s + "_" + i, sections[s].lines[i],
                                                   40, StoryUiStyle.CreamDim, TextAnchor.MiddleCenter);
                    StoryUiStyle.Place(t.rectTransform, new Vector2(0.5f, 0.5f),
                                       new Vector2(x, top - 62f - (i * lineHeight)),
                                       new Vector2(780f, 48f));
                }
            }

            Remember(sections);
        }

        private Text _emptyLabel;

        private bool _built;
        private List<Section> _builtSections = new List<Section>();

        private void Remember(List<Section> sections)
        {
            _built = true;
            _builtSections = sections;
        }

        private static bool SectionsEqual(List<Section> a, List<Section> b)
        {
            if (a == null || b == null) return false;
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].header != b[i].header) return false;
                if (a[i].lines.Count != b[i].lines.Count) return false;
                for (int j = 0; j < a[i].lines.Count; j++)
                    if (a[i].lines[j] != b[i].lines[j]) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------

        public void Open()
        {
            if (_panel == null) return;
            _open = true;
            PlayClick();
            RebuildContent();          // baca ulang teks dari scene setiap kali dibuka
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
