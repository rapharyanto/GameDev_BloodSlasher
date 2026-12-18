using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BloodSlasher.Story;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Kotak dialog saat kamera first-person menghadap NPC / bos.
    ///
    /// Posisi: tengah agak bawah layar (tidak menutupi wajah lawan bicara),
    /// lebar 1200 px, dengan efek ketik. Klik kiri / SPASI mempercepat lalu
    /// lanjut ke baris berikutnya.
    /// </summary>
    public class MissionDialogueUI : MonoBehaviour
    {
        private Canvas _canvas;
        private CanvasGroup _group;
        private GameObject _panel;
        private Text _speaker;
        private Text _body;
        private Text _hint;
        private Image _backdrop;

        private bool _advanceRequested;
        private bool _typing;
        private string _fullText = string.Empty;

        /// <summary>True selama baris sekarang masih diketik karakter per karakter.</summary>
        public bool IsTyping { get { return _typing; } }

        public float charsPerSecond = 52f;

        [Tooltip("Kalau > 0, baris dialog lanjut otomatis setelah sekian detik " +
                 "(0 = harus klik, perilaku normal).")]
        public float autoAdvanceAfter = 0f;

        public bool IsOpen { get; private set; }

        [Tooltip("Klik yang datang di N detik pertama setelah dialog dibuka diabaikan. " +
                 "Mencegah klik yang barusan membuka/menutup UI langsung melompati baris.")]
        public float inputGuardSeconds = 0.18f;

        private float _ignoreInputUntil;

        /// <summary>
        /// Frame tempat sebuah klik sudah dipakai untuk pindah baris. Dipakai
        /// supaya satu klik tidak "dimakan" dua kali dalam frame yang sama
        /// (ketikan baris baru + fase suara baris lama).
        /// </summary>
        private int _advanceConsumedFrame = -1;

        // ------------------------------------------------------------------

        public void Build()
        {
            _canvas = StoryUiStyle.CreateCanvas("DialogueCanvas", transform, 160);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _panel = new GameObject("DialoguePanel", typeof(RectTransform));
            _panel.transform.SetParent(_canvas.transform, false);
            RectTransform rt = _panel.GetComponent<RectTransform>();
            StoryUiStyle.Place(rt, new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(1200f, 240f));

            _backdrop = _panel.AddComponent<Image>();
            _backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0.62f);
            _backdrop.raycastTarget = false;

            // CATATAN: garis merah vertikal di sisi kiri kotak dialog DIHAPUS.
            // Dulu garis ini di-anchor 0..1 dengan tinggi tambahan 196 px, jadi
            // menjulur keluar panel dan memotong healthbar pemain.

            _speaker = StoryUiStyle.MakeText(_panel.transform, "Speaker", string.Empty, 28,
                                             StoryUiStyle.Gold, TextAnchor.UpperLeft);
            StoryUiStyle.Place(_speaker.rectTransform, new Vector2(0f, 1f),
                               new Vector2(34f, -22f), new Vector2(1040f, 34f));

            _body = StoryUiStyle.MakeText(_panel.transform, "Body", string.Empty, 31,
                                          StoryUiStyle.Cream, TextAnchor.UpperLeft);
            _body.lineSpacing = 1.18f;
            StoryUiStyle.Place(_body.rectTransform, new Vector2(0f, 1f),
                               new Vector2(34f, -62f), new Vector2(1130f, 140f));

            _hint = StoryUiStyle.MakeText(_panel.transform, "Hint", string.Empty, 20,
                                          StoryUiStyle.CreamDim, TextAnchor.LowerRight);
            StoryUiStyle.Place(_hint.rectTransform, new Vector2(1f, 0f),
                               new Vector2(-24f, 12f), new Vector2(520f, 26f));
            _hint.text = MissionText.ClickToContinue;

            _panel.SetActive(false);
        }

        // ------------------------------------------------------------------

        public void SetVisible(bool visible)
        {
            IsOpen = visible;
            if (_panel != null) _panel.SetActive(visible);
            if (_group != null)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = false;
            }
        }

        /// <summary>Diminta pemain (klik / spasi) atau UI lain.</summary>
        public void RequestAdvance()
        {
            if (!IsOpen) return;
            _advanceRequested = true;
        }

        /// <summary>
        /// Klik / SPASI yang SAH untuk memajukan dialog. Dua filter:
        ///  1. detik-detik pertama setelah dialog dibuka (inputGuardSeconds),
        ///  2. klik yang mendarat di tombol UI lain (ikon tas / kotak item),
        ///     supaya satu klik hanya melakukan satu hal.
        /// </summary>
        private bool AdvancePressedThisFrame()
        {
            // SATU KLIK = SATU BARIS, walaupun beberapa tempat memeriksa input
            // di frame yang sama (ketikan & fase suara). Begitu sebuah klik
            // dipakai untuk pindah baris, frame itu ditandai "sudah terpakai"
            // sehingga baris berikutnya tidak ikut menyelesaikan ketikannya.
            if (Time.frameCount == _advanceConsumedFrame) return false;

            if (Time.unscaledTime < _ignoreInputUntil) return false;

            // Filter tombol UI hanya berlaku kalau kursor MEMANG bebas dilihat.
            // Di gameplay normal kursor dikunci di tengah (CursorLockMode.Locked),
            // artinya pemain sedang membidik — kliknya pasti untuk dialog, jadi
            // tidak boleh disaring. Kalau kursor bebas (lockCursorDuringPlay =
            // false / di menu), klik di atas tombol tas tidak ikut melompati baris.
            if (Cursor.lockState != CursorLockMode.Locked && PointerOverClickableUi()) return false;

            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }

        // Dipakai ulang tiap frame supaya tidak bikin garbage.
        private static readonly System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> _uiHits =
            new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();

        /// <summary>
        /// True kalau kursor sedang di atas tombol yang memang bisa diklik
        /// (ikon tas, kotak item, tombol pause). Panel dialog & HUD misi
        /// semuanya raycastTarget = false, jadi tidak ikut tertangkap.
        /// </summary>
        private static bool PointerOverClickableUi()
        {
            if (Mouse.current == null) return false;

            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return false;

            UnityEngine.EventSystems.PointerEventData data =
                new UnityEngine.EventSystems.PointerEventData(es);
            data.position = Mouse.current.position.ReadValue();
            data.delta = Vector2.zero;

            _uiHits.Clear();
            es.RaycastAll(data, _uiHits);

            for (int i = 0; i < _uiHits.Count; i++)
            {
                GameObject go = _uiHits[i].gameObject;
                if (go == null) continue;

                UnityEngine.UI.Selectable sel = go.GetComponentInParent<UnityEngine.UI.Selectable>();
                if (sel != null && sel.IsInteractable()) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------

        public IEnumerator Play(string speaker, string[] lines)
        {
            yield return Play(speaker, lines, null);
        }

        private bool _queueAdvance;

        /// <summary>
        /// Menampilkan dialog sekaligus memutar suara pembicara.
        /// voices[i] diputar bersamaan dengan baris ke-i; kalau klipnya null,
        /// baris itu hanya teks (tidak ada suara).
        ///
        /// INPUT: satu klik / SPASI = langsung pindah ke kalimat berikutnya.
        /// Klik yang datang saat kalimat masih diketik TIDAK dibuang (dulu hilang,
        /// jadi pemain harus klik dua kali dan terasa "click to continue"-nya mati).
        /// </summary>
        public IEnumerator Play(string speaker, string[] lines, AudioClip[] voices)
        {
            if (lines == null || lines.Length == 0) yield break;

            if (_voice == null)
            {
                _voice = gameObject.GetComponent<AudioSource>();
                if (_voice == null) _voice = gameObject.AddComponent<AudioSource>();
                _voice.playOnAwake = false;
                _voice.spatialBlend = 0f;
                _voice.volume = 1f;
                _voice.loop = false;
            }

            SetVisible(true);
            if (_speaker != null) _speaker.text = speaker ?? string.Empty;

            // Klik yang barusan membuka dialog ini tidak boleh langsung
            // melompati baris pertama.
            _ignoreInputUntil = Time.unscaledTime + Mathf.Max(0f, inputGuardSeconds);
            _queueAdvance = false;
            _advanceRequested = false;

            for (int i = 0; i < lines.Length; i++)
            {
                AudioClip clip = (voices != null && i < voices.Length) ? voices[i] : null;
                float voiceStart = Time.unscaledTime;

                // SATU BARIS = SATU SUARA.
                // Hentikan dulu sisa suara baris sebelumnya, baru pasang klip
                // baris ini. Tanpa ini dua narator bisa berbunyi bersamaan saat
                // pemain klik di tengah baris yang masih diketik.
                StopVoice();

                if (clip != null)
                {
                    // clip + Play() (bukan PlayOneShot) supaya AudioSource hanya
                    // bisa memutar SATU klip: baris baru menggantikan baris lama,
                    // dan Stop() benar-benar membungkam suaranya.
                    _voice.clip = clip;
                    _voice.Play();
                    CurrentVoiceClip = clip;
                }

                yield return TypeLine(lines[i]);

                // SATU KLIK = SATU BARIS.
                // Kalau klik tadi sudah dipakai untuk menyelesaikan ketikan,
                // langsung pindah baris dan JANGAN memeriksa input lagi di fase
                // suara di bawah. Dulu urutannya terbalik, jadi satu klik bisa
                // "dimakan" dua kali dalam frame yang sama dan satu baris
                // terlewat (terasa seperti dialognya ke-skip).
                if (_queueAdvance)
                {
                    StopVoice();          // potong suara baris ini SEKARANG
                    _queueAdvance = false;
                    _advanceRequested = false;
                    continue;
                }

                // tunggu narasi suara selesai supaya baris tidak terpotong
                // (dihitung dari waktu, bukan dari isPlaying)
                if (clip != null)
                {
                    float target = clip.length;
                    while (Time.unscaledTime - voiceStart < target)
                    {
                        // Klik saat suara baris ini masih berbunyi: potong
                        // suaranya lalu LANJUT ke baris berikutnya.
                        if (_queueAdvance || _advanceRequested || AdvancePressedThisFrame())
                        {
                            _advanceConsumedFrame = Time.frameCount;   // klik ini terpakai di frame ini
                            StopVoice();
                            _queueAdvance = true;
                            _advanceRequested = false;
                            break;
                        }
                        yield return null;
                    }
                }

                // Klik saat kalimat ini sedang diketik = boleh langsung lanjut.
                if (_queueAdvance)
                {
                    StopVoice();
                    _queueAdvance = false;
                    _advanceRequested = false;
                    continue;
                }

                yield return WaitForAdvance();

                // pemain klik untuk lanjut: sisa suara baris ini langsung dimatikan
                StopVoice();
            }

            StopVoice();
            _queueAdvance = false;
            SetVisible(false);
        }

        private AudioSource _voice;

        /// <summary>Klip suara yang sedang diputar (null = tidak ada). Dipakai untuk validasi.</summary>
        public AudioClip CurrentVoiceClip { get; private set; }

        /// <summary>True kalau AudioSource dialog masih berbunyi.</summary>
        public bool VoicePlaying { get { return _voice != null && _voice.isPlaying; } }

        /// <summary>
        /// Membungkam suara dialog SEKARANG juga. Dipanggil setiap kali pindah
        /// baris supaya suara baris sebelumnya tidak menumpuk dengan baris
        /// berikutnya (dua narator berbunyi bersamaan).
        /// </summary>
        private void StopVoice()
        {
            CurrentVoiceClip = null;
            if (_voice == null) return;

            _voice.Stop();
            _voice.clip = null;      // tidak ada sisa klip yang bisa diputar ulang
        }

        private IEnumerator TypeLine(string line)
        {
            _fullText = line ?? string.Empty;
            _typing = true;
            _advanceRequested = false;
            _queueAdvance = false;

            if (_body != null) _body.text = string.Empty;
            if (_hint != null) _hint.text = string.Empty;

            float perChar = 1f / Mathf.Max(10f, charsPerSecond);
            bool clicked = false;

            for (int i = 0; i < _fullText.Length; i++)
            {
                // klik / spasi SAAT baris masih diketik: selesaikan baris ini dan
                // simpan kliknya supaya langsung lanjut ke kalimat berikutnya.
                if (_advanceRequested || AdvancePressedThisFrame())
                {
                    clicked = true;
                    _advanceConsumedFrame = Time.frameCount;   // klik ini terpakai di frame ini
                    _advanceRequested = false;
                    break;
                }

                if (_body != null) _body.text = _fullText.Substring(0, i + 1);

                float wait = perChar;
                char c = _fullText[i];
                if (c == '.' || c == '!' || c == '?' || c == ',') wait += 0.10f;
                yield return new WaitForSecondsRealtime(wait);
            }

            if (_body != null) _body.text = _fullText;
            _typing = false;
            _advanceRequested = false;
            _queueAdvance = clicked;
            if (_hint != null) _hint.text = MissionText.ClickToContinue;
        }

        private IEnumerator WaitForAdvance()
        {
            // klik pertama setelah baris selesai langsung lanjut; kalau pemain
            // diam, tunggu sampai dia klik (atau lanjut otomatis kalau diatur).
            yield return null;
            float t = 0f;
            while (true)
            {
                if (_advanceRequested || AdvancePressedThisFrame())
                {
                    _advanceConsumedFrame = Time.frameCount;   // klik ini terpakai di frame ini
                    _advanceRequested = false;
                    yield break;
                }

                if (autoAdvanceAfter > 0f)
                {
                    t += Time.unscaledDeltaTime;
                    if (t >= autoAdvanceAfter) yield break;
                }

                yield return null;
            }
        }
    }
}
