using UnityEngine;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Semua teks gameplay yang baru (tujuan misi, popup item, dialog bos,
    /// menu pause). Cerita bab tetap tinggal di StoryText supaya naskah asli
    /// tidak berubah.
    /// </summary>
    public static class MissionText
    {
        // ------------------------------------------------------------------
        // Tujuan misi (selalu tampil di pojok kiri atas)
        // ------------------------------------------------------------------

        public const string M1Chapter = "MISSION I";
        public const string M1Title = "SCREAMS BEHIND THE WOODEN WALLS";
        public const string M1ObjectiveGo = "Reach the blacksmith's house";
        public const string M1ObjectiveFight = "Slay the monsters at the blacksmith's house";
        public const string M1Hint = "Follow the screams";

        public const string M2Chapter = "MISSION II";
        public const string M2Title = "PLAGUE AT THE DOCKS";
        public const string M2ObjectiveGo = "Reach the docks — the villagers are being hunted";
        public const string M2ObjectiveFight = "Slay the monsters at the docks";
        public const string M2Hint = "Not one villager may die";

        /// <summary>Petunjuk memakai Runic Flintstone (mission 2: attack speed).</summary>
        public const string M2UseFlint = "Open the bag (B) — use the Runic Flintstone (+25% attack speed)";
        public const string M2FlintToast =
            "The storm has killed ordinary fire. Strike the Runic Flintstone from your bag (B) — your blade will burn hotter and swing faster.";

        public const string M3Chapter = "MISSION III";
        public const string M3Title = "THE FATE OF VALDRIS";
        public const string M3ObjectiveGo = "Go to the ancient stones on the western shore";
        public const string M3ObjectiveFight = "Defeat the Cursed King";
        public const string M3Hint = "End the endless rain";

        /// <summary>Petunjuk memakai Ancestral Blood Charm (mission 3: damage).</summary>
        public const string M3UseCharm = "Open the bag (B) — use the Ancestral Blood Charm (his ward repels steel)";
        public const string M3CharmToast =
            "Steel alone cannot wound him. Invoke the Ancestral Blood Charm from your bag (B) to break the curse on his flesh.";

        // ------------------------------------------------------------------
        // Nama item
        // ------------------------------------------------------------------

        public const string FlintstoneName = "Runic Flintstone";
        public const string FlintstoneDesc = "+25% ATTACK SPEED. The blade burns hotter and swings faster.";

        public const string CharmName = "Ancestral Blood Charm";
        public const string CharmDesc = "+100% ATTACK DAMAGE (x2). Breaks the King's curse on his flesh.";

        public const string PotionName = "Healing Potion";
        public const string PotionDesc = "Press Q to drink. Restores 60 health.";

        // ------------------------------------------------------------------
        // Label status buff (panel kiri-tengah + teks besar saat item dipakai)
        // ------------------------------------------------------------------

        public const string BuffFlintValue = "+25% ATTACK SPEED";
        public const string BuffFlintSource = "Runic Flintstone";

        public const string BuffCharmValue = "DAMAGE x2  (+100%)";
        public const string BuffCharmSource = "Ancestral Blood Charm";

        public const string BuffHeader = "BLESSINGS";

        public const string ReceiveHeader = "YOU RECEIVE";

        // ------------------------------------------------------------------
        // Dialog blacksmith (lanjutan naskah Mission1Reward, dipotong per baris)
        // ------------------------------------------------------------------

        public const string BlacksmithSpeaker = "BLACKSMITH";

        public static readonly string[] BlacksmithLines =
        {
            "Thank you, Warrior! Had you arrived a second later, my family would surely be dead.",
            "I saw you cut them down at my door. No one else came. No one else ever does.",
            "Take this Runic Flintstone. This storm weakens ordinary fire, but this stone will keep the embers of your blade burning.",
            "It will grant you the power to shatter the hardened armour of the monsters gathering at the docks. Go. My family is safe now."
        };

        // ------------------------------------------------------------------
        // Dialog village chief
        // ------------------------------------------------------------------

        public const string ChiefSpeaker = "VILLAGE CHIEF";

        public static readonly string[] ChiefLines =
        {
            "They came out of the water while we slept. We ran until our legs burned, and still they kept coming.",
            "You held the line alone, Blood Slasher. These people will tell that story until the roofs rot.",
            "But the source of all this chaos lies at the ancient stone altar on the western shore. There the Cursed King tears open the gates of darkness.",
            "Take this Ancestral Blood Charm. It is the only ward that can seal the curse once the King is weakened. End it. For Valdris."
        };

        // ------------------------------------------------------------------
        // Dialog final boss
        // ------------------------------------------------------------------

        public const string BossSpeaker = "THE CURSED KING";
        public const string BossTitleCard = "THE CURSED KING";

        public static readonly string[] BossLines =
        {
            "At last. The red-masked butcher crawls out of the mud to stand before me.",
            "I have watched you carve through my children all night. And still you come, sword smoking, eyes full of hope.",
            "Do you hear it? This rain is not weather. It is a hymn. Every drop, a soul that Valdris has already given me.",
            "And you brought me two more gifts. A flintstone, and a dead man's charm. Keep them. Wear them into the dark.",
            "I want the lake to remember the shape of the warrior who almost mattered."
        };

        // ------------------------------------------------------------------
        // Popup / HUD lain
        // ------------------------------------------------------------------

        public const string ClickToContinue = "CLICK  TO  CONTINUE";
        public const string SkipDialogue = "PRESS  ESC  TO  SKIP  THE  SCENE";
        public const string CounterFormat = "{0} / {1}";
        public const string MonstersLeft = "monsters remain";

        /// <summary>Tulisan besar di tengah atas layar saat pemain mati.</summary>
        public const string YouDied = "YOU DIED";

        // Pause menu
        public const string PauseTitle = "PAUSED";
        public const string PauseResume = "RESUME";
        public const string PauseSettings = "SETTINGS";
        public const string PauseVolume = "Volume";
        public const string PauseBrightness = "Brightness";
        public const string PauseBack = "BACK TO MAIN MENU";

        // Ending title cards shown over the village fly-over
        public const string HappyCard = "DAWN OVER VALDRIS";
        public const string BadCard = "THE RAIN THAT NEVER ENDS";
        public const string HappyCardSub = "The storm breaks. For the first time in a hundred years, the village wakes to sunlight.";
        public const string BadCardSub = "The rain never stops. Valdris belongs to the lake now.";

        // Hint untuk pick up potion
        public const string PotionPrompt = "Press  E  to take the Healing Potion";

        // ------------------------------------------------------------------
        // Pemakaian item (tas)
        // ------------------------------------------------------------------

        public const string BagPrompt = "Press  B  to open the backpack";
        public const string BagUseHint = "Click an item in the bag — or press 1 / 2 / 3 / 4 — to use it";

        // Tampilan tas (backpack) di kanan layar
        public const string BagTabKey = "TAB";
        public const string BagTitle = "BACKPACK";

        public const string UseFlintstone = "You strike the Runic Flintstone. Fire crawls along the blade (+25% attack speed).";
        public const string UseCharm = "You invoke the Ancestral Blood Charm. The curse loosens its grip on you.";
        public const string UsePotion = "You drink the Healing Potion. +60 health.";
        public const string UsePotionNone = "You have no Healing Potion left.";

        public const string NeedRelics = "The King's blood repels steel. Open the bag (B) and use the Runic Flintstone, then the Ancestral Blood Charm.";
        public const string RelicsDone = "The curse breaks — the Cursed King can be wounded now!";
    }
}
