using UnityEngine;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Seluruh teks narasi game. Dipisah dari logika alur supaya penulis bisa
    /// mengubah cerita tanpa menyentuh kode StoryFlow.
    /// </summary>
    public static class StoryText
    {
        // ------------------------------------------------------------------
        // 1. PROLOGUE
        // ------------------------------------------------------------------

        public const string PrologueChapter = "PROLOGUE";
        public const string PrologueTitle = "THE NIGHT VALDRIS FELL";

        public static readonly string[] Prologue =
        {
            "Along the frigid shores of the northern lake lies Valdris Village, a Viking settlement that was once peaceful and prosperous. Yet tonight, the sky splits open with an unnatural, pitch-black storm.",
            "An ancient curse slumbering at the bottom of the lake has awakened, spewing hordes of bloodthirsty monsters onto the shore. The village torches are extinguished by the downpour, and the screams of the villagers echo behind crumbling wooden walls.",
            "Amid this despair, a red-masked warrior wielding a blazing blade arrives at the village gates. He is the Blood Slasher, a curse hunter who makes the rain and darkness witness to his strikes. Tonight, the fate of all Valdris rests upon the edge of his sword."
        };

        // ------------------------------------------------------------------
        // 2. MISSION 1
        // ------------------------------------------------------------------

        public const string Mission1Chapter = "MISSION I";
        public const string Mission1Title = "SCREAMS BEHIND THE WOODEN WALLS";

        public const string Mission1Intro =
            "Loud banging and desperate screams echo from a large wooden house near the western gate. " +
            "A pack of monsters is trying to break in. Clear the area quickly before they breach the doors!";

        public const string Mission1Speaker = "BLACKSMITH";
        public const string Mission1Reward =
            "Thank you, Warrior! Had you arrived a second later, my family would surely be dead. " +
            "Take this Runic Flintstone. This storm weakens ordinary fire, but this stone will keep the embers of your blade burning " +
            "and grant you the power to shatter the hardened armor of the monsters in the village center!";

        // ------------------------------------------------------------------
        // 3. MISSION 2
        // ------------------------------------------------------------------

        public const string Mission2Chapter = "MISSION II";
        public const string Mission2Title = "PLAGUE AT THE DOCKS & WATCHTOWERS";

        public const string Mission2Intro =
            "The danger is far from over. Monsters from the lake have torn down the watchtowers and taken the remaining villagers hostage " +
            "at the docks. Worse still, some of these beasts are shielded by dark barriers immune to ordinary attacks. " +
            "Use the power of the Runic Flintstone to break through their defenses!";

        public const string Mission2Speaker = "VILLAGE CHIEF";
        public const string Mission2Reward =
            "Your blade truly brings hope in this cursed night. However, the source of all this chaos lies at the ancient stone altar " +
            "at the northern edge of the village, where the Cursed King is opening the gates of darkness. " +
            "Take this Ancestral Blood Charm. It is the only ward capable of sealing the curse once the King is weakened!";

        // ------------------------------------------------------------------
        // 4. MISSION 3
        // ------------------------------------------------------------------

        public const string Mission3Chapter = "MISSION III";
        public const string Mission3Title = "THE FATE OF VALDRIS";

        public const string Mission3Intro =
            "The eye of the storm lies right before you. The Dark Overlord stands there, absorbing the energy of the cursed rain " +
            "to destroy Valdris Village forever. Defeat him, and decide the fate of this village!";

        // ------------------------------------------------------------------
        // 5. ENDINGS
        // ------------------------------------------------------------------

        public const string HappyChapter = "HAPPY ENDING";
        public const string HappyTitle = "DAWN OVER VALDRIS";

        public static readonly string[] HappyEnding =
        {
            "With the light of the Runic Flintstone and the sacred seal of the Ancestral Blood Charm, the Blood Slasher drives his sword straight into the heart of the curse. A golden radiance erupts, piercing the night sky and burning away the remnants of darkness.",
            "The storm slowly subsides, replaced by the first rays of dawn touching the wooden roofs of Valdris Village. The villagers emerge from their hiding places, cheering for their savior. The curse is completely vanquished, and the Blood Slasher walks away from the now-peaceful village, leaving behind the legend of the red-masked warrior who cleaved through the dark."
        };

        public const string BadChapter = "BAD ENDING";
        public const string BadTitle = "THE RAIN THAT NEVER ENDS";

        public static readonly string[] BadEnding =
        {
            "Without a complete sealing ward, the destruction of the Dark Overlord's body triggers an uncontrollable explosion of cursed energy. A black mist blankets every corner of Valdris Village in the blink of an eye.",
            "The rain falls harder and colder, drowning out the last remaining torches. Amid the silent, lifeless ruins of the village, the Blood Slasher stands alone—his blade dimming as the curse slowly creeps into his own body. Valdris Village is lost, swallowed by eternal night."
        };

        // ------------------------------------------------------------------
        // Petunjuk di layar
        // ------------------------------------------------------------------

        public const string ContinueHint = "CLICK  OR  PRESS  SPACE  TO  CONTINUE";
        public const string SkipHint = "ESC  SKIPS  THE  TYPING";
    }

    /// <summary>Identitas ending yang bisa dicapai pemain.</summary>
    public enum StoryEnding
    {
        None = 0,
        Happy = 1,
        Bad = 2
    }

    /// <summary>
    /// Achievement MILIK SATU SESI (tidak ditulis ke disk).
    ///
    /// Aturan desain dari pemain: setiap kali game dibuka dari loading screen,
    /// pemain harus merasa seperti pemain baru — tidak ada trofi yang sudah
    /// terbuka, dan cuaca selalu mulai dari hujan. Karena itu data ending
    /// TIDAK disimpan permanen; begitu game ditutup, semuanya hilang.
    ///
    /// Sisa data lama di PlayerPrefs (dari versi game sebelumnya) dihapus sekali
    /// di <see cref="ResetForNewSession"/> supaya save lama tidak "membocorkan"
    /// trofi ke sesi baru.
    /// </summary>
    public static class AchievementStore
    {
        public const string SaviorId = "savior_of_valdris";
        public const string EternalId = "eternal_rain";

        public const string SaviorName = "SAVIOR OF VALDRIS";
        public const string SaviorDesc = "Saved Valdris Village and sealed the curse forever.";

        public const string EternalName = "ETERNAL RAIN";
        public const string EternalDesc = "Darkness swallowed Valdris Village in an endless storm.";

        // kunci lama (versi yang masih menyimpan ke disk) — hanya untuk dibersihkan
        private const string Prefix = "bloodslasher.achievement.";
        private const string EndingPrefix = "bloodslasher.ending.";
        private const string StorySeenKey = "bloodslasher.story.seen";
        private const string MenuBrightKey = "bloodslasher.menu.bright";

        // ---- state sesi (in-memory, tidak pernah di-Save) ----
        private static bool _savior;
        private static bool _eternal;
        private static bool _endingHappy;
        private static bool _endingBad;
        private static bool _storySeen;
        private static bool _menuBright;

        /// <summary>
        /// Dipanggil sekali saat game baru dibuka: kosongkan achievement dan
        /// bersihkan sisa PlayerPrefs dari versi lama.
        /// </summary>
        public static void ResetForNewSession()
        {
            _savior = false;
            _eternal = false;
            _endingHappy = false;
            _endingBad = false;
            _storySeen = false;
            _menuBright = false;

            // buang jejak versi lama supaya benar-benar mulai dari nol
            PlayerPrefs.DeleteKey(Prefix + SaviorId);
            PlayerPrefs.DeleteKey(Prefix + EternalId);
            PlayerPrefs.DeleteKey(EndingPrefix + (int)StoryEnding.Happy);
            PlayerPrefs.DeleteKey(EndingPrefix + (int)StoryEnding.Bad);
            PlayerPrefs.DeleteKey(StorySeenKey);
            PlayerPrefs.DeleteKey(MenuBrightKey);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// True kalau main menu harus tampil CERAH (ending terakhir yang dicapai
        /// adalah happy ending). Bad ending memaksa menu tetap gelap & hujan.
        /// Hanya berlaku dalam sesi yang sama — buka game lagi = hujan.
        /// </summary>
        public static bool MenuBright
        {
            get { return _menuBright; }
        }

        public static void SetMenuBright(bool bright)
        {
            _menuBright = bright;
        }

        public static bool IsUnlocked(string id)
        {
            if (id == SaviorId) return _savior;
            if (id == EternalId) return _eternal;
            return false;
        }

        /// <summary>Membuka achievement. Mengembalikan true kalau BARU terbuka.</summary>
        public static bool Unlock(string id)
        {
            if (id == SaviorId)
            {
                if (_savior) return false;
                _savior = true;
                return true;
            }
            if (id == EternalId)
            {
                if (_eternal) return false;
                _eternal = true;
                return true;
            }
            return false;
        }

        public static bool HasAnyEnding
        {
            get { return _savior || _eternal; }
        }

        public static int UnlockedCount
        {
            get
            {
                int n = 0;
                if (_savior) n++;
                if (_eternal) n++;
                return n;
            }
        }

        public const int TotalAchievements = 2;

        /// <summary>Menandai ending tertentu sudah pernah dilihat pada sesi ini.</summary>
        public static void MarkEndingSeen(StoryEnding ending)
        {
            if (ending == StoryEnding.Happy) _endingHappy = true;
            else if (ending == StoryEnding.Bad) _endingBad = true;
        }

        public static bool HasSeenEnding(StoryEnding ending)
        {
            if (ending == StoryEnding.Happy) return _endingHappy;
            if (ending == StoryEnding.Bad) return _endingBad;
            return false;
        }

        /// <summary>True kalau prolog sudah dimainkan (dipakai untuk skip intro).</summary>
        public static bool StorySeen
        {
            get { return _storySeen; }
        }

        public static void MarkStorySeen()
        {
            _storySeen = true;
        }

        /// <summary>Hapus semua data achievement sesi ini (untuk testing).</summary>
        public static void ResetAll()
        {
            ResetForNewSession();
        }
    }
}
