using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Menjalankan urutan cerita: PROLOGUE -> MISSION 1 -> 2 -> 3 -> ENDING,
    /// lalu kembali ke main menu.
    ///
    /// Semua teks ada di StoryText; semua tampilan ada di StoryNarrationView.
    /// Script ini hanya mengatur URUTAN dan INPUT.
    ///
    /// Catatan penting: tombol PLAY di main menu memanggil StartStory(), jadi
    /// desain menu tidak perlu diubah sama sekali.
    /// </summary>
    public class StoryFlow : MonoBehaviour
    {
        [Header("Referensi")]
        public StoryNarrationView view;

        [Header("Durasi transisi")]
        public float fadeInDuration = 0.7f;
        public float fadeOutDuration = 0.6f;
        [Tooltip("Jeda sebelum hint 'click to continue' muncul setelah teks selesai.")]
        public float hintDelay = 0.25f;

        [Header("Debug / testing")]
        [Tooltip("Kalau true, ending yang dipakai bisa dipilih manual di bawah.")]
        public bool forceEnding = false;
        public StoryEnding forcedEnding = StoryEnding.Happy;

        [Tooltip("Kalau true, cerita mulai langsung dari mission yang dipilih (untuk testing).")]
        public bool skipToMission = false;
        [Range(1, 3)] public int startMission = 1;

        [Header("Integrasi gameplay")]
        [Tooltip("Setelah paragraf pembuka MISSION I selesai, serahkan kontrol ke gameplay: " +
                 "POV pindah ke Main Camera yang mengikuti hero, lalu alur narasi berhenti. " +
                 "Matikan kalau mau menjalankan narasi Mission 1 -> 2 -> 3 -> ending penuh.")]
        public bool handoffAfterMission1 = true;

        private bool _typingDone;
        private bool _storyRunning;
        private bool _skipTypingRequested;
        private int _advanceCount;   // jumlah klik yang belum dipakai

        public bool IsRunning { get { return _storyRunning; } }

        // ------------------------------------------------------------------

        private void Update()
        {
            if (!_storyRunning) return;

            // ESC = lewati animasi ketik (bukan lompat cerita), berguna saat testing.
            if (StoryInput.SkipTypingPressed())
            {
                _skipTypingRequested = true;
            }

            if (StoryInput.AdvancePressed() || StoryInput.ClickPressed())
            {
                // Dihitung, bukan flag: supaya klik tidak pernah hilang walau
                // coroutine sedang berada di tengah transisi/fade.
                _advanceCount++;
            }
        }

        /// <summary>Ambil satu klik kalau ada.</summary>
        private bool ConsumeAdvance()
        {
            if (_advanceCount <= 0) return false;
            _advanceCount--;
            return true;
        }

        private void ClearAdvance()
        {
            _advanceCount = 0;
        }

        // ------------------------------------------------------------------
        // Titik masuk utama (dipanggil tombol PLAY)
        // ------------------------------------------------------------------

        public void StartStory()
        {
            if (_storyRunning) return;
            StartCoroutine(StoryRoutine());
        }

        private IEnumerator StoryRoutine()
        {
            _storyRunning = true;

            if (view == null) view = GetComponent<StoryNarrationView>();

            // Pastikan layar hitam dan hujan/guntur menyala sejak awal.
            if (view != null)
            {
                view.SetVisible(true);
                view.ClearText();
                if (view.fadeImage != null)
                {
                    Color c = view.fadeImage.color;
                    c.a = 1f;
                    view.fadeImage.color = c;
                }
                view.SetStormActive(true);
            }

            yield return null;

            // ---------------- PROLOGUE ----------------
            if (!skipToMission)
            {
                yield return PlayChapter(StoryText.PrologueChapter, StoryText.PrologueTitle,
                                         null, StoryText.Prologue, 0.55f);
            }

            // ---------------- MISSION 1 ----------------
            if (!skipToMission || startMission <= 1)
            {
                yield return PlayChapter(StoryText.Mission1Chapter, StoryText.Mission1Title,
                                         null, new[] { StoryText.Mission1Intro }, 0.55f);

                // Di sini narasi berhenti dan gameplay mengambil alih:
                // POV pindah dari kamera prolog ke Main Camera yang mengikuti hero.
                if (handoffAfterMission1)
                {
                    yield return HandoffToGameplay();
                    yield break;
                }

                yield return PlayDialogue(StoryText.Mission1Speaker, StoryText.Mission1Reward);
            }

            // ---------------- MISSION 2 ----------------
            if (!skipToMission || startMission <= 2)
            {
                yield return PlayChapter(StoryText.Mission2Chapter, StoryText.Mission2Title,
                                         null, new[] { StoryText.Mission2Intro }, 0.55f);

                yield return PlayDialogue(StoryText.Mission2Speaker, StoryText.Mission2Reward);
            }

            // ---------------- MISSION 3 ----------------
            if (!skipToMission || startMission <= 3)
            {
                yield return PlayChapter(StoryText.Mission3Chapter, StoryText.Mission3Title,
                                         null, new[] { StoryText.Mission3Intro }, 0.55f);
            }

            // ---------------- ENDING ----------------
            StoryEnding ending = forceEnding ? forcedEnding : StoryEnding.Happy;
            yield return PlayEnding(ending);

            // ---------------- KEMBALI KE MAIN MENU ----------------
            yield return ReturnToMainMenu();
        }

        // ------------------------------------------------------------------
        // Blok-blok cerita
        // ------------------------------------------------------------------

        /// <summary>Judul bab + beberapa paragraf narasi.</summary>
        private IEnumerator PlayChapter(string chapter, string title, string speaker,
                                        string[] paragraphs, float fadeFromBlack)
        {
            // dari hitam pekat -> sedikit lebih terang supaya teks terbaca
            if (view.fadeImage != null)
                yield return view.FadeTo(0.86f, fadeFromBlack);

            for (int p = 0; p < paragraphs.Length; p++)
            {
                yield return ShowAndWait(chapter, title, speaker, paragraphs[p]);
            }
        }

        private IEnumerator PlayDialogue(string speaker, string line)
        {
            yield return ShowAndWait(null, null, speaker, line);
        }

        /// <summary>
        /// Serahkan kendali dari narasi ke gameplay: nyalakan hero, Main Camera,
        /// spawner, dan HUD; matikan kamera sinematik + canvas menu; lalu buka
        /// layar hitam. Setelah ini alur narasi berhenti (yield break di pemanggil)
        /// dan pemain memegang kontrol penuh.
        /// </summary>
        private IEnumerator HandoffToGameplay()
        {
            Mission1Handoff handoff = FindAnyObjectByType<Mission1Handoff>(FindObjectsInactive.Include);
            if (handoff == null) handoff = gameObject.AddComponent<Mission1Handoff>();

            // Klik yang dipakai untuk menutup narasi terakhir jangan sampai
            // terbaca sebagai input gameplay (mis. langsung menebas).
            ClearAdvance();

            yield return handoff.Run(view);

            _storyRunning = false;
            ClearAdvance();
        }

        /// <summary>
        /// Tampilkan satu blok teks, tunggu sampai selesai diketik, lalu tunggu
        /// pemain klik/space. Klik saat masih mengetik = percepat.
        /// </summary>
        private IEnumerator ShowAndWait(string chapter, string title, string speaker, string body)
        {
            _typingDone = false;
            _skipTypingRequested = false;

            // Jalankan pengetikan
            Coroutine typing = StartCoroutine(TypingRoutine(chapter, title, speaker, body));

            // Tunggu sampai selesai diketik ATAU pemain minta lewati
            while (!_typingDone && _advanceCount <= 0 && !_skipTypingRequested)
                yield return null;

            bool skipped = !_typingDone;
            if (skipped)
            {
                StopCoroutine(typing);
                if (view != null) view.ShowImmediate(body);
                _typingDone = true;
                // Klik yang dipakai mempercepat ketikan bukan klik "lanjut".
                ClearAdvance();
            }
            _skipTypingRequested = false;

            if (view != null && view.hintLabel != null)
            {
                // Tunggu sebentar sambil TETAP memantau klik. Kalau pemain sudah
                // klik saat jeda ini, jangan buang kliknya — langsung lanjut.
                float waited = 0f;
                while (waited < hintDelay && _advanceCount <= 0)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                view.hintLabel.text = StoryText.ContinueHint;
            }

            // Tunggu klik berikutnya untuk lanjut
            while (_advanceCount <= 0)
                yield return null;
            ConsumeAdvance();

            if (view != null)
            {
                view.PlayUiClick();
                if (view.hintLabel != null) view.hintLabel.text = string.Empty;
            }
        }

        private IEnumerator TypingRoutine(string chapter, string title, string speaker, string body)
        {
            yield return view.PlayBlock(chapter, title, speaker, body, false);
            _typingDone = true;
        }

        // ------------------------------------------------------------------
        // Ending
        // ------------------------------------------------------------------

        private IEnumerator PlayEnding(StoryEnding ending)
        {
            // Layar hitam lagi sebagai transisi
            if (view.fadeImage != null)
                yield return view.FadeTo(1f, fadeOutDuration);

            // Suasana badai tetap hidup sepanjang ending (hujan + guntur).
            if (view != null)
            {
                view.ClearText();
                if (view.hintLabel != null) view.hintLabel.text = string.Empty;
                view.SetStormActive(true);
                view.PlayEndingStinger(ending == StoryEnding.Happy);
            }

            if (ending == StoryEnding.Happy)
            {
                yield return PlayChapter(StoryText.HappyChapter, StoryText.HappyTitle,
                                         null, StoryText.HappyEnding, 0.9f);
                AchievementStore.Unlock(AchievementStore.SaviorId);
                AchievementStore.MarkEndingSeen(StoryEnding.Happy);
            }
            else
            {
                yield return PlayChapter(StoryText.BadChapter, StoryText.BadTitle,
                                         null, StoryText.BadEnding, 0.9f);
                AchievementStore.Unlock(AchievementStore.EternalId);
                AchievementStore.MarkEndingSeen(StoryEnding.Bad);
            }

            AchievementStore.MarkStorySeen();
        }

        private IEnumerator ReturnToMainMenu()
        {
            if (view.fadeImage != null)
                yield return view.FadeTo(1f, fadeOutDuration);

            if (view != null)
            {
                view.ClearText();
                view.SetStormActive(false);
                view.SetVisible(false);
            }

            _storyRunning = false;

            // Muat ulang scene: main menu kembali seperti semula (loading screen
            // -> menu), dan achievement baru sudah tersimpan di PlayerPrefs.
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(scene.name);
        }
    }
}
