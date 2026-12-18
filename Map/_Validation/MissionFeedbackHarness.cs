using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using BloodSlasher.Mission;

/// <summary>
/// HARNESS VALIDASI (bukan kode gameplay — aman dihapus kapan saja).
///
/// Menguji fitur yang baru ditambahkan TANPA perlu memainkan misi 1..3:
///   1. Attack speed: 100 -> +25% -> 125 dan parameter Animator "AttackSpeed".
///   2. Panel buff kiri-tengah: baris, teks, tidak dobel.
///   3. Bar nyawa bos: tampil, mengikuti HP, ujung kiri tidak menabrak panel misi.
///   4. Panah penunjuk arah aktif.
///   5. Warga berbalik menghadap pemain.
///   6. Popup tutorial: tampil, menunggu, selesai setelah CONTINUE.
///
/// Hasil ditulis ke Console sebagai "[FB] PASS/FAIL ...".
/// autoRun sengaja FALSE: harness ini tidak pernah jalan sendiri.
/// </summary>
public class MissionFeedbackHarness : MonoBehaviour
{
    public bool autoRun = false;

    private int _pass;
    private int _fail;

    private void Start()
    {
        if (!autoRun) return;
        StartCoroutine(RunDefault());
    }

    private IEnumerator RunDefault()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        MissionDirector dir = FindAnyObjectByType<MissionDirector>();
        yield return RunAll(dir);
    }

    private void Check(string what, bool ok, string detail)
    {
        if (ok)
        {
            _pass++;
            Debug.Log("[FB] PASS " + what + " :: " + detail);
        }
        else
        {
            _fail++;
            // sengaja warning, bukan error: "Error Pause" di Unity akan membekukan
            // Play Mode di error pertama dan seluruh harness berhenti di tengah.
            Debug.LogWarning("[FB] FAIL " + what + " :: " + detail);
        }
    }

    public IEnumerator RunAll(MissionDirector dir)
    {
        _pass = 0;
        _fail = 0;
        Debug.Log("[FB] === MULAI VALIDASI ===");

        StartCoroutine(KeepAlive());

        EnsureUi(dir);
        yield return null;

        yield return TestAttackSpeed();
        yield return TestBuffHud();
        yield return TestBossBar();
        yield return TestArrow();
        yield return TestVillagerFacing();
        yield return TestTutorial();
        yield return TestClickToContinue();
        yield return TestNoVoiceOverlap();
        yield return TestEndingBridge(dir);
        yield return TestMenuClean(dir);

        Debug.Log("[FB] === SELESAI: " + _pass + " PASS, " + _fail + " FAIL ===");
    }

    // ------------------------------------------------------------------
    // KEMBALI KE MENU: seluruh UI gameplay (termasuk panel BLESSING) hilang
    // ------------------------------------------------------------------

    private IEnumerator TestMenuClean(MissionDirector dir)
    {
        if (dir == null) { Check("menu/director", false, "MissionDirector tidak ada"); yield break; }

        System.Reflection.MethodInfo mi = typeof(MissionDirector).GetMethod(
            "HideMissionUi", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if (mi == null) { Check("menu/method", false, "method HideMissionUi tidak ditemukan"); yield break; }
        Check("menu/method", true, "HideMissionUi ditemukan");

        // nyalakan lagi panel blessing + HUD, lalu panggil jalur "kembali ke menu"
        MissionBuffHud buff = FindAnyObjectByType<MissionBuffHud>();
        MissionHud hud = FindAnyObjectByType<MissionHud>();
        if (hud != null) hud.SetVisible(true);
        if (buff != null)
        {
            buff.SetVisible(true);
            buff.AddBuff("charm", MissionText.BuffCharmValue, MissionText.BuffCharmSource);
        }
        yield return new WaitForSecondsRealtime(0.3f);

        Check("menu/ui-masih-tampil-sebelum", HighestMissionUiAlpha() > 0.5f,
              "alpha tertinggi sebelum = " + HighestMissionUiAlpha().ToString("F2"));

        mi.Invoke(dir, null);
        yield return new WaitForSecondsRealtime(0.3f);

        float after = HighestMissionUiAlpha();
        Check("menu/ui-gameplay-tersembunyi", after < 0.02f,
              "alpha UI misi tertinggi sesudah = " + after.ToString("F2") +
              " (panel BLESSING tidak boleh ikut tampil di menu)");
    }

    // ------------------------------------------------------------------
    // SUARA DIALOG TIDAK BOLEH BERTABRAKAN (1 baris = 1 suara)
    // ------------------------------------------------------------------

    private IEnumerator TestNoVoiceOverlap()
    {
        MissionDialogueUI dlg = FindAnyObjectByType<MissionDialogueUI>();
        if (dlg == null) { Check("voice/ada", false, "MissionDialogueUI tidak ada"); yield break; }

        AudioClip a = Resources.Load<AudioClip>("Mission/Voice/smith_1");
        AudioClip b = Resources.Load<AudioClip>("Mission/Voice/chief_1");
        if (a == null || b == null) { Check("voice/klip", false, "klip uji tidak ada di Resources"); yield break; }
        Check("voice/klip", true, "klip A=" + a.name + " (" + a.length.ToString("F1") + "s), B=" + b.name + " (" + b.length.ToString("F1") + "s)");

        AudioClip c = Resources.Load<AudioClip>("Mission/Voice/boss_1");
        if (c == null) c = b;

        // 3 baris: satu klik harus maju TEPAT satu baris (tidak melompat ke baris 3)
        string[] lines = new string[] { "Baris satu dengan suara A.", "Baris dua dengan suara B.", "Baris tiga dengan suara C." };
        AudioClip[] voices = new AudioClip[] { a, b, c };

        bool done = false;
        StartCoroutine(DriveDialogue(dlg, lines, voices, () => done = true));

        // tunggu baris pertama benar-benar mulai berbunyi
        float t = 0f;
        while (t < 2.5f && dlg.CurrentVoiceClip != a) { t += Time.unscaledDeltaTime; yield return null; }
        Check("voice/baris1-bunyi", dlg.CurrentVoiceClip == a,
              "klip aktif = " + (dlg.CurrentVoiceClip != null ? dlg.CurrentVoiceClip.name : "null"));

        // KLIK saat baris 1 MASIH DIKETIK / masih berbunyi.
        // Beri jeda > inputGuardSeconds (0.18s) dulu, karena klik yang datang
        // di frame-frame pertama memang sengaja diabaikan.
        yield return new WaitForSecondsRealtime(0.45f);
        yield return SimulateLeftClick();

        float w = 0f;
        while (w < 2f && dlg.CurrentVoiceClip != b) { w += Time.unscaledDeltaTime; yield return null; }

        Check("voice/baris2-menggantikan", dlg.CurrentVoiceClip == b,
              "klip aktif sekarang = " + (dlg.CurrentVoiceClip != null ? dlg.CurrentVoiceClip.name : "null") +
              " (harus " + b.name + ")");
        // satu AudioSource = satu klip aktif -> suara A tidak mungkin masih bunyi
        Check("voice/tidak-bertabrakan", dlg.CurrentVoiceClip != a && dlg.VoicePlaying,
              "AudioSource memutar 1 klip saja = " + (dlg.CurrentVoiceClip != null ? dlg.CurrentVoiceClip.name : "null") +
              ", VoicePlaying = " + dlg.VoicePlaying);
        // 1 klik TIDAK boleh melompat 2 baris (tidak boleh langsung ke suara C)
        Check("voice/satu-klik-satu-baris", dlg.CurrentVoiceClip != c && dlg.IsOpen,
              "setelah 1 klik: klip = " + (dlg.CurrentVoiceClip != null ? dlg.CurrentVoiceClip.name : "null") +
              ", dialog masih terbuka = " + dlg.IsOpen);

        // selesaikan dialog, lalu pastikan suara benar-benar mati
        int guard = 0;
        while (!done && guard < 40) { guard++; yield return new WaitForSecondsRealtime(0.25f); if (dlg.IsOpen) yield return SimulateLeftClick(); }

        Check("voice/mati-setelah-dialog", !dlg.VoicePlaying,
              "VoicePlaying setelah dialog tutup = " + dlg.VoicePlaying +
              ", klip = " + (dlg.CurrentVoiceClip != null ? dlg.CurrentVoiceClip.name : "null"));
    }

    private IEnumerator TestEndingBridge(MissionDirector dir)
    {
        if (dir == null) { Check("ending/director", false, "MissionDirector tidak ada"); yield break; }

        System.Reflection.MethodInfo mi = typeof(MissionDirector).GetMethod(
            "BridgeToEnding",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if (mi == null) { Check("ending/method", false, "method BridgeToEnding tidak ditemukan"); yield break; }
        Check("ending/method", true, "BridgeToEnding ditemukan");

        // tampilkan dulu semua UI gameplay, supaya terbukti benar-benar dibersihkan
        MissionHud hud = FindAnyObjectByType<MissionHud>();
        MissionBuffHud buff = FindAnyObjectByType<MissionBuffHud>();
        if (hud != null) hud.SetVisible(true);
        if (buff != null)
        {
            buff.SetVisible(true);
            buff.AddBuff("flint", MissionText.BuffFlintValue, MissionText.BuffFlintSource);
        }
        yield return new WaitForSecondsRealtime(0.35f);

        float before = HighestMissionUiAlpha();
        Check("ending/ui-terlihat-sebelum", before > 0.5f, "alpha UI tertinggi sebelum = " + before.ToString("F2"));

        IEnumerator co = mi.Invoke(dir, new object[] { 0.1f }) as IEnumerator;
        if (co == null) { Check("ending/run", false, "coroutine BridgeToEnding null"); yield break; }

        yield return dir.StartCoroutine(co);
        yield return new WaitForSecondsRealtime(0.3f);

        float after = HighestMissionUiAlpha();
        Check("ending/ui-bersih", after < 0.02f, "alpha UI tertinggi sesudah = " + after.ToString("F2"));
        Check("ending/layar-hitam-penuh", FadeAlpha() > 0.99f,
              "tabir hitam alpha = " + FadeAlpha().ToString("F2"));
    }

    /// <summary>Alpha CanvasGroup tertinggi di antara seluruh canvas UI misi.</summary>
    private float HighestMissionUiAlpha()
    {
        Transform root = null;
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].name == "MissionUI") { root = all[i]; break; }
        if (root == null) return 0f;

        float best = 0f;
        Canvas[] cs = root.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < cs.Length; i++)
        {
            if (cs[i] == null) continue;
            CanvasGroup g = cs[i].GetComponent<CanvasGroup>();
            if (g != null && g.alpha > best) best = g.alpha;
        }
        return best;
    }

    /// <summary>Alpha tabir hitam misi (CanvasGroup pada child bernama "Fade").</summary>
    private float FadeAlpha()
    {
        MissionDirector dir = FindAnyObjectByType<MissionDirector>();
        if (dir == null) return 0f;

        CanvasGroup[] gs = dir.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < gs.Length; i++)
            if (gs[i] != null && gs[i].gameObject.name == "Fade") return gs[i].alpha;
        return 0f;
    }

    // ------------------------------------------------------------------
    // CLICK TO CONTINUE
    // ------------------------------------------------------------------

    private IEnumerator TestClickToContinue()
    {
        MissionDialogueUI dlg = FindAnyObjectByType<MissionDialogueUI>();
        if (dlg == null) { Check("click-continue/ada", false, "MissionDialogueUI tidak ada"); yield break; }
        Check("click-continue/ada", true, "komponen ditemukan");

        // pakai klip suara dialog yang asli kalau ada: bug lamanya justru
        // terjadi SAAT suara baris masih berbunyi (kliknya dibuang)
        AudioClip clip = Resources.Load<AudioClip>("Mission/Voice/smith_1");
        Check("click-continue/klip-suara", clip != null,
              "contoh klip dialog =" + (clip != null ? clip.name + " (" + clip.length.ToString("F1") + "s)" : "tidak ada"));

        AudioClip[] voices = new AudioClip[] { clip, clip, clip };
        string[] lines = new string[]
        {
            "This is line one for the click test.",
            "This is line two for the click test.",
            "This is line three for the click test."
        };

        bool done = false;
        StartCoroutine(DriveDialogue(dlg, lines, voices, () => done = true));

        // klik kiri sungguhan (Input System) tiap 0.5 detik
        float t = 0f;
        int clicks = 0;
        while (!done && t < 12f && clicks < 10)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            t += 0.5f;
            if (!dlg.IsOpen && !done) break;

            yield return SimulateLeftClick();
            clicks++;
        }

        // beri waktu untuk baris terakhir selesai
        float extra = 0f;
        while (!done && extra < 3f)
        {
            extra += Time.unscaledDeltaTime;
            yield return null;
        }

        Check("click-continue/3-baris-selesai", done,
              clicks + " klik untuk 3 baris (dialog tertutup = " + done + ")");
        Check("click-continue/tidak-nyangkut", !dlg.IsOpen,
              "dialog tertutup rapi (IsOpen = " + dlg.IsOpen + ")");
        Check("click-continue/tidak-geser-baris", clicks <= 5,
              "klik yang dipakai = " + clicks + " (target <= 5 untuk 3 baris; 1 klik = 1 baris)");
    }

    private IEnumerator DriveDialogue(MissionDialogueUI dlg, string[] lines, AudioClip[] voices, System.Action done)
    {
        Coroutine co = dlg.StartCoroutine(dlg.Play("TEST SPEAKER", lines, voices));
        while (dlg.IsOpen) yield return null;      // tunggu sampai baris pertama tampil
        yield return co;
        if (done != null) done();
    }

    /// <summary>
    /// Klik kiri satu kali lewat Input System, DIPISAH antar frame: tekan di
    /// frame ini, lepas di frame berikutnya. Kalau press dan release di-queue
    /// dalam frame yang sama, state akhirnya "tidak ditekan" dan
    /// wasPressedThisFrame tidak pernah terlihat true.
    /// </summary>
    private IEnumerator SimulateLeftClick()
    {
        if (Mouse.current == null) yield break;

        UnityEngine.InputSystem.LowLevel.MouseState st = new UnityEngine.InputSystem.LowLevel.MouseState();
        st.position = new Vector2(40f, 40f);   // pojok kiri-bawah: jauh dari tombol UI mana pun

        st = st.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, true);
        InputSystem.QueueStateEvent(Mouse.current, st);
        yield return null;

        st = st.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, false);
        InputSystem.QueueStateEvent(Mouse.current, st);
        yield return null;
    }

    /// <summary>
    /// Mengawal Error Pause: satu Debug.LogError (mis. AnimationEvent tanpa
    /// penerima) membuat Unity membekukan Play Mode dan seluruh harness
    /// berhenti di tengah. Loop ini membatalkan pause tiap frame.
    /// </summary>
    private IEnumerator KeepAlive()
    {
        for (int guard = 0; guard < 1000000; guard++)
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorApplication.isPaused) UnityEditor.EditorApplication.isPaused = false;
#endif
            yield return null;
        }
    }

    /// <summary>Bangun UI misi kalau belum dibangun (di menu belum ada).</summary>
    private void EnsureUi(MissionDirector dir)
    {
        if (dir == null) return;

        if (FindAnyObjectByType<MissionBuffHud>() == null ||
            FindAnyObjectByType<MissionBossBar>() == null ||
            FindAnyObjectByType<MissionTutorialPopup>() == null)
        {
            dir.Build();
        }
    }

    // ------------------------------------------------------------------

    private IEnumerator TestAttackSpeed()
    {
        MID_Player mid = FindAnyObjectByType<MID_Player>(FindObjectsInactive.Include);
        if (mid == null) { Check("attack-speed", false, "MID_Player tidak ada"); yield break; }

        float before = mid.attackSpeedPercent;
        mid.attackSpeedPercent = 100f;                  // normalikan dulu
        mid.PushAttackSpeedToAnimator();
        yield return null;

        Animator anim = mid.GetComponent<Animator>();
        if (anim == null) anim = mid.GetComponentInChildren<Animator>(true);

        float animBefore = -1f;
        bool hasParam = false;
        bool slashDriven = false;

#if UNITY_EDITOR
        // Dicek di ASET animator (bukan dengan Animator runtime): Animator di
        // objek non-aktif tidak bisa dibaca parameternya, dan membuat probe
        // Animator memicu AnimationEvent 'StopTrail' tanpa penerima yang
        // membuat Unity Error Pause membekukan seluruh Play Mode.
        UnityEditor.Animations.AnimatorController ac = null;
        if (anim != null)
            ac = anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;

        if (ac != null)
        {
            AnimatorControllerParameter[] ps = ac.parameters;
            for (int i = 0; i < ps.Length; i++)
                if (ps[i].name == "AttackSpeed") { hasParam = true; break; }

            int slashTotal = 0;
            int slashWithParam = 0;
            for (int l = 0; l < ac.layers.Length; l++)
            {
                UnityEditor.Animations.ChildAnimatorState[] states = ac.layers[l].stateMachine.states;
                for (int i = 0; i < states.Length; i++)
                {
                    UnityEditor.Animations.AnimatorState st = states[i].state;
                    if (st == null || !st.name.ToLowerInvariant().StartsWith("slash")) continue;
                    slashTotal++;
                    if (st.speedParameterActive && st.speedParameter == "AttackSpeed") slashWithParam++;
                }
            }

            slashDriven = slashTotal > 0 && slashWithParam == slashTotal;
            Check("attack-speed/slash-pakai-parameter", slashDriven,
                  slashWithParam + "/" + slashTotal + " state slash memakai parameter AttackSpeed");
        }
#endif

        // nilai yang akan dikirim ke animator pada serangan berikutnya
        animBefore = mid.AnimatorAttackSpeed;

        Check("attack-speed/base", Mathf.Approximately(mid.attackSpeedPercent, 100f),
              "base=" + before.ToString("F0") + " dinormalkan ke 100");
        Check("attack-speed/parameter-ada", hasParam,
              "controller punya parameter 'AttackSpeed' = " + hasParam);
        Check("attack-speed/animator-param", Mathf.Approximately(animBefore, 1f),
              "nilai AttackSpeed untuk animator = " + animBefore.ToString("F2") + " (harus 1.00 = normal)");

        mid.AddAttackSpeed(25f);
        yield return null;

        float after = mid.attackSpeedPercent;
        float animAfter = mid.AnimatorAttackSpeed;

        Check("attack-speed/+25%", Mathf.Approximately(after, 125f),
              "100 -> " + after.ToString("F0") + " (harus 125 = +25%)");
        Check("attack-speed/animator-naik", Mathf.Approximately(animAfter, 1.25f),
              "nilai AttackSpeed untuk animator = " + animAfter.ToString("F2") + " (harus 1.25)");

        // +25% lagi harus jadi 156.25 (perkalian, bukan penjumlahan)
        mid.AddAttackSpeed(25f);
        yield return null;
        Check("attack-speed/berlipat", Mathf.Approximately(mid.attackSpeedPercent, 156.25f),
              "125 + 25% = " + mid.attackSpeedPercent.ToString("F2") + " (harus 156.25)");

        mid.attackSpeedPercent = before;
        mid.PushAttackSpeedToAnimator();
    }

    private IEnumerator TestBuffHud()
    {
        MissionBuffHud buff = FindAnyObjectByType<MissionBuffHud>();
        if (buff == null) { Check("buff-hud/ada", false, "komponen MissionBuffHud tidak ada"); yield break; }

        Check("buff-hud/ada", true, "komponen ditemukan");

        buff.SetVisible(true);
        buff.ClearAll();
        buff.AddBuff("flint", MissionText.BuffFlintValue, MissionText.BuffFlintSource);
        yield return new WaitForSecondsRealtime(0.4f);

        Check("buff-hud/baris", buff.BuffCount == 1, "jumlah baris = " + buff.BuffCount);
        string row = buff.DebugRowText(0);
        Check("buff-hud/teks", row.Contains("+25%"), "isi baris: " + row);

        buff.AddBuff("flint", MissionText.BuffFlintValue, MissionText.BuffFlintSource);
        yield return null;
        Check("buff-hud/tidak-dobel", buff.BuffCount == 1,
              "key yang sama tidak menambah baris (= " + buff.BuffCount + ")");

        buff.AddBuff("charm", MissionText.BuffCharmValue, MissionText.BuffCharmSource);
        yield return new WaitForSecondsRealtime(0.35f);
        Check("buff-hud/dua-buff", buff.BuffCount == 2, "jumlah baris = " + buff.BuffCount);
        Check("buff-hud/charm-teks", buff.DebugRowText(1).Contains("DAMAGE"),
              "baris ke-2: " + buff.DebugRowText(1));
    }

    private IEnumerator TestBossBar()
    {
        MissionBossBar bar = FindAnyObjectByType<MissionBossBar>();
        if (bar == null) { Check("boss-bar/ada", false, "komponen MissionBossBar tidak ada"); yield break; }
        Check("boss-bar/ada", true, "komponen ditemukan");

        float left = MissionBossBar.LeftEdgeInReference;
        float right = MissionBossBar.RightEdgeInReference;
        const float ObjectiveRightEdge = 602f;      // panel misi: x -2..602

        Check("boss-bar/tidak-menabrak-objective", left > ObjectiveRightEdge + 20f,
              "tepi kiri bar = " + left.ToString("F0") + " px; panel misi berakhir di " +
              ObjectiveRightEdge.ToString("F0") + " px");
        Check("boss-bar/memanjang", (right - left) >= 800f,
              "lebar bar = " + (right - left).ToString("F0") + " px (target >= 800)");

        GameObject dummy = new GameObject("FB_BossDummy");
        EPCombat.Health hp = dummy.AddComponent<EPCombat.Health>();
        hp.maxHealth = 340f;
        hp.invulnerabilityDuration = 0f;
        hp.debugLogs = false;
        hp.ResetHealth();
        yield return null;

        bar.Show(hp, "THE CURSED KING");
        yield return new WaitForSecondsRealtime(0.25f);
        Check("boss-bar/tampil", bar.IsVisible, "IsVisible = " + bar.IsVisible);
        Check("boss-bar/penuh", bar.Displayed01 > 0.97f, "isi bar = " + bar.Displayed01.ToString("F2"));

        EPCombat.DamageInfo info = new EPCombat.DamageInfo();
        info.amount = 170f;
        hp.TakeDamage(info);
        yield return new WaitForSecondsRealtime(0.9f);

        Check("boss-bar/mengikuti-hp", Mathf.Abs(bar.Displayed01 - hp.HealthPercent) < 0.08f,
              "bar = " + bar.Displayed01.ToString("F2") + " vs HP = " + hp.HealthPercent.ToString("F2"));

        bar.Hide();
        yield return null;
        Check("boss-bar/hide", !bar.IsVisible, "IsVisible = " + bar.IsVisible);

        Destroy(dummy);
    }

    private IEnumerator TestArrow()
    {
        MissionHud hud = FindAnyObjectByType<MissionHud>();
        MID_Player mid = FindAnyObjectByType<MID_Player>(FindObjectsInactive.Include);
        if (hud == null || mid == null) { Check("arrow", false, "hud/player tidak ada"); yield break; }

        Transform player = mid.transform;
        Camera cam = null;
        Camera[] cams = Camera.allCameras;
        if (cams != null && cams.Length > 0) cam = cams[0];

        hud.SetVisible(true);
        hud.SetObjectiveArrow(player.position + player.forward * 60f, player, cam);
        yield return new WaitForSecondsRealtime(0.35f);

        Check("arrow/aktif", hud.ActiveArrowCount >= 1, "panah aktif = " + hud.ActiveArrowCount);
        hud.ClearObjectiveArrow();
    }

    private IEnumerator TestVillagerFacing()
    {
        MID_Player mid = FindAnyObjectByType<MID_Player>(FindObjectsInactive.Include);
        if (mid == null) { Check("villager-facing", false, "player tidak ada"); yield break; }

        Vector3 center = mid.transform.position;

        GameObject a = MissionActorFactory.BuildNpc(NpcKind.Villager, 0);
        GameObject b = MissionActorFactory.BuildNpc(NpcKind.Villager, 1);
        a.transform.position = center + new Vector3(-6f, 0f, 3f);
        b.transform.position = center + new Vector3(6f, 0f, -2f);
        yield return null;

        // warga hasil BuildNpc punya NpcActor yang dimatikan -> diurus MissionNpcFacing
        NpcActor na = a.GetComponent<NpcActor>();
        if (na != null) na.enabled = false;
        NpcActor nb = b.GetComponent<NpcActor>();
        if (nb != null) nb.enabled = false;

        MissionNpcFacing fa = a.AddComponent<MissionNpcFacing>();
        fa.target = mid.transform;
        fa.FaceNow();
        MissionNpcFacing fb = b.AddComponent<MissionNpcFacing>();
        fb.target = mid.transform;
        fb.FaceNow();

        yield return new WaitForSecondsRealtime(0.25f);

        float da = Vector3.Dot(a.transform.forward, (center - a.transform.position).normalized);
        float db = Vector3.Dot(b.transform.forward, (center - b.transform.position).normalized);

        Check("villager-facing/A", da > 0.9f, "dot hadap pemain = " + da.ToString("F2") + " (harus > 0.90)");
        Check("villager-facing/B", db > 0.9f, "dot hadap pemain = " + db.ToString("F2") + " (harus > 0.90)");

        if (na != null)
        {
            na.enabled = true;
            na.lookTarget = mid.transform;
            yield return new WaitForSecondsRealtime(1.0f);
            float d = Vector3.Dot(a.transform.forward, (center - a.transform.position).normalized);
            Check("villager-facing/lookTarget", d > 0.85f, "dot = " + d.ToString("F2") + " (harus > 0.85)");
        }

        Destroy(a);
        Destroy(b);
    }

    private IEnumerator TestTutorial()
    {
        MissionTutorialPopup tut = FindAnyObjectByType<MissionTutorialPopup>();
        if (tut == null) { Check("tutorial/ada", false, "komponen MissionTutorialPopup tidak ada"); yield break; }
        Check("tutorial/ada", true, "komponen ditemukan");

        bool finished = false;
        StartCoroutine(DriveTutorial(tut, () => finished = true));

        float waited = 0f;
        while (!finished && waited < 5f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        Check("tutorial/continue", finished,
              "ShowAndWait selesai setelah CONTINUE (" + waited.ToString("F1") + " detik)");
        Check("tutorial/tertutup", !tut.IsOpen, "IsOpen = " + tut.IsOpen);
    }

    private IEnumerator DriveTutorial(MissionTutorialPopup tut, System.Action done)
    {
        Coroutine co = tut.StartCoroutine(tut.ShowAndWait());
        yield return new WaitForSecondsRealtime(0.4f);

        bool openDuringWait = tut.IsOpen;
        Check("tutorial/tampil", openDuringWait, "IsOpen selama menunggu = " + openDuringWait);

        tut.Confirm();
        yield return co;

        if (done != null) done();
    }
}
