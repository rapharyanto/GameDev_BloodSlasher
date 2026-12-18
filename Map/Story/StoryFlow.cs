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

        [Header("Gameplay")]
        [Tooltip("Kalau true: setelah narasi bab Mission I, pemain benar-benar bermain " +
                 "(berjalan, bertempur, dialog NPC, bos, ending).")]
        public bool enableGameplay = true;

        [System.NonSerialized] public BloodSlasher.Mission.MissionDirector missionDirector;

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

        /// <summary>
        /// Menambah satu "klik" secara programatik. Dipakai untuk pengujian
        /// otomatis alur cerita tanpa benar-benar menekan SPASI.
        /// </summary>
        public void AdvanceOnce()
        {
            _advanceCount++;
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
            // Hanya prologue yang tampil di layar hitam. Mission 1 TIDAK lagi
            // dinarasikan di sini: pemain baru tahu ada misi ketika sudah
            // melewati gerbang desa (HUD mission muncul di scene gameplay).
            if (!skipToMission)
            {
                yield return PlayChapter(StoryText.PrologueChapter, StoryText.PrologueTitle,
                                         null, StoryText.Prologue, 0.55f, 0.93f);
            }

            bool gameplay = enableGameplay && missionDirector != null;

            // ==============================================================
            // JALUR LAMA (teks saja) — tetap dipakai kalau gameplay dimatikan
            // ==============================================================
            if (!gameplay)
            {
                if (!skipToMission || startMission <= 1)
                    yield return PlayDialogue(StoryText.Mission1Speaker, StoryText.Mission1Reward);

                if (!skipToMission || startMission <= 2)
                {
                    yield return PlayChapter(StoryText.Mission2Chapter, StoryText.Mission2Title,
                                             null, new[] { StoryText.Mission2Intro }, 0.55f, 0.25f);
                    yield return PlayDialogue(StoryText.Mission2Speaker, StoryText.Mission2Reward);
                }

                if (!skipToMission || startMission <= 3)
                {
                    yield return PlayChapter(StoryText.Mission3Chapter, StoryText.Mission3Title,
                                             null, new[] { StoryText.Mission3Intro }, 0.55f, 0.25f);
                }

                StoryEnding textEnding = forceEnding ? forcedEnding : StoryEnding.Happy;
                yield return PlayEnding(textEnding);
                yield return ReturnToMainMenu();
                yield break;
            }

            // ==============================================================
            // JALUR GAMEPLAY
            //   narasi bab -> pemain bermain misi 1..3 -> ending
            // ==============================================================
            if (view != null)
            {
                if (view.fadeImage != null) yield return view.FadeTo(1f, 0.5f);
                view.ClearText();
                if (view.hintLabel != null) view.hintLabel.text = string.Empty;
            }

            ClearAdvance();

            if (view != null) view.SetVisible(false);

            yield return missionDirector.BeginGameplay();

            yield return missionDirector.RunMissions();

            StoryEnding ending = missionDirector.Ending;
            if (forceEnding) ending = forcedEnding;

            // Layar hitam + naskah ending (yang sudah ada), lalu animasi desa.
            yield return PlayEnding(ending);
            yield return missionDirector.FinishEnding(ending);

            yield return ReturnToMainMenu();
        }

        // ------------------------------------------------------------------
        // Blok-blok cerita
        // ------------------------------------------------------------------

        /// <summary>Judul bab + beberapa paragraf narasi.</summary>
        private IEnumerator PlayChapter(string chapter, string title, string speaker,
                                        string[] paragraphs, float fadeFromBlack, float dimAfter = 0.86f)
        {
            // dari hitam pekat -> sesuai kebutuhan bab:
            //   prologue  : hampir hitam (0.93) — memang layar gelap
            //   misi 1-3  : tipis (0.25) supaya desa tetap terlihat di belakang teks
            if (view.fadeImage != null)
                yield return view.FadeTo(dimAfter, fadeFromBlack);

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
                if (view != null)
                {
                    view.StopTypingSfx();      // klik yang masih berbunyi ikut dimatikan
                    view.ShowImmediate(body);
                }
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
            // narasi ending butuh canvas narasi yang sempat disembunyikan saat gameplay
            if (view != null)
            {
                view.SetVisible(true);
                view.ClearText();
            }

            // Layar hitam lagi sebagai transisi
            if (view.fadeImage != null)
                yield return view.FadeTo(1f, fadeOutDuration);

            // Layar sudah hitam total lewat fade narasi. Sekarang turunkan tabir hitam
            // milik gameplay (MissionFadeCanvas) yang sempat dinaikkan ke urutan 5000
            // saat blackout ending. Kalau dibiarkan di urutan 5000, canvas narasi
            // (StoryCanvas, urutan 200) tertutup total: pemain hanya melihat LAYAR
            // HITAM KOSONG padahal teks ending sedang diketik di bawahnya.
            if (missionDirector != null) missionDirector.LowerEndingFade();

            // Kursor dimunculkan supaya pemain bisa klik untuk lanjut membaca ending
            // (selama gameplay kursor dikunci & disembunyikan oleh MissionDirector).
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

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

            if (missionDirector != null) missionDirector.Shutdown();

            _storyRunning = false;

            // Muat ulang scene: main menu kembali seperti semula (loading screen
            // -> menu), dan achievement baru sudah tersimpan di PlayerPrefs.
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(scene.name);
        }

        /// <summary>
        /// Dipakai tombol "BACK TO MAIN MENU" di menu pause: hentikan cerita di
        /// tengah jalan, bersihkan dunia gameplay, lalu muat ulang scene menu.
        /// </summary>
        public void AbortAndReturnToMenu()
        {
            StopAllCoroutines();
            _storyRunning = false;
            _advanceCount = 0;
            _typingDone = false;
            _skipTypingRequested = false;

            if (view != null)
            {
                view.ClearText();
                view.SetStormActive(false);
                view.SetVisible(false);
            }

            if (missionDirector != null) missionDirector.Shutdown();

            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
