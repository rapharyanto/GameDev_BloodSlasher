using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using BloodSlasher.Story;
using BloodSlasher.Mission;
using EPCombat;

namespace BloodSlasher.Validation
{
    /// <summary>
    /// HARNESS PENGUJIAN (bukan kode gameplay — aman dihapus).
    ///
    /// Menguji 6 permintaan langsung di Play Mode:
    ///   1. suara ketikan narasi berhenti (klip pendek + semua voice dimatikan)
    ///   2. 4 monster spawn di marker "Mission1..."
    ///   3. blacksmith spawn di marker "BSmith"
    ///   4. blacksmith punya Rigidbody + pose nunduk ketakutan
    ///   5. panah penunjuk arah objective aktif & mengarah ke blacksmith
    ///   6. kursor tersembunyi saat main, muncul saat pause (ESC)
    ///
    /// Hasil ditulis ke Console dengan tag [VALIDATE] PASS/FAIL.
    /// </summary>
    public class MissionValidationHarness : MonoBehaviour
    {
        private readonly List<string> _pass = new List<string>();
        private readonly List<string> _fail = new List<string>();

        private MissionDirector _dir;
        private StoryFlow _flow;
        private GameObject _player;

        private static readonly System.Reflection.BindingFlags Bf =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        private void Check(string label, bool ok, string detail)
        {
            string line = label + "  |  " + detail;
            if (ok)
            {
                _pass.Add(line);
                // sengaja pakai Log (bukan LogError): Console "Error Pause" akan
                // membekukan game pada LogError pertama, dan itu mematikan harness.
                Debug.Log("[VALIDATE] PASS  " + line);
            }
            else
            {
                _fail.Add(line);
                Debug.Log("[VALIDATE] FAIL  " + line);
            }
        }

        // ------------------------------------------------------------------
        // KUNCI KEAMANAN
        // ------------------------------------------------------------------
        // Harness ini dulu OTOMATIS jalan setiap kali scene di-Play: ia mengetik
        // teks uji (terdengar seperti suara ketikan di loading screen) lalu
        // memanggil StoryFlow.StartStory(), sehingga pemain yang cuma diam di
        // main menu tiba-tiba terlempar ke gameplay.
        //
        // Sekarang default MATI. Centang autoRun di Inspector hanya kalau mau
        // menjalankan pengujian otomatis.
        [Tooltip("Mati = harness tidak jalan sendiri saat Play (AMAN untuk game). " +
                 "Nyalakan hanya saat mau menguji otomatis.")]
        public bool autoRun = false;

        private void Start()
        {
            if (!autoRun) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);

            _flow = FindAnyObjectByType<StoryFlow>(FindObjectsInactive.Include);
            Check("StoryFlow ditemukan", _flow != null, _flow == null ? "null" : "ok");

            // MissionDirector dibuat MissionBootstrap beberapa frame setelah scene siap
            float wait = 0f;
            while (wait < 8f && (_dir == null || _flow == null || _flow.missionDirector == null))
            {
                wait += Time.unscaledDeltaTime;
                _dir = MissionDirector.Instance;
                if (_flow != null && _flow.missionDirector != null) _dir = _flow.missionDirector;
                yield return null;
            }

            Check("MissionDirector tersambung ke StoryFlow",
                  _flow != null && _flow.missionDirector != null && _dir != null,
                  _dir == null ? "MissionDirector.Instance null" : "ok");

            if (_flow == null || _dir == null) { Finish(); yield break; }

            // ==========================================================
            // 1. SUARA KETIKAN
            // ==========================================================
            StoryNarrationView view = FindAnyObjectByType<StoryNarrationView>(FindObjectsInactive.Include);
            Check("StoryNarrationView ada", view != null, view == null ? "null" : "ok");

            if (view != null && view.typeSource != null)
            {
                AudioClip clip = view.typeSource.clip;
                Check("klip SFX ketikan pendek (<= 0.5 s)",
                      clip != null && clip.length <= 0.5f,
                      clip == null ? "clip null" : clip.name + " len=" + clip.length.ToString("F3") + "s");

                // ketik satu blok panjang, lalu pastikan tidak ada voice tersisa
                StartCoroutine(view.TypeText("Testing the keyboard clicks of the prologue narration block, " +
                                             "this line is long enough to fire many clicks."));
                yield return new WaitForSecondsRealtime(0.35f);
                bool during = view.typeSource.isPlaying;

                // teks di atas ~110 karakter -> ~3.0 s mengetik; beri ruang 6 s
                yield return new WaitForSecondsRealtime(6f);
                bool after = view.typeSource.isPlaying;
                Check("SFX ketikan berbunyi saat mengetik", during, "isPlaying=" + during);
                Check("SFX ketikan BERHENTI setelah teks selesai", !after, "isPlaying=" + after);
            }

            // ==========================================================
            // Mulai cerita (prologue dilewati supaya langsung gameplay)
            // ==========================================================
            _flow.skipToMission = true;
            _flow.startMission = 1;
            _flow.StartStory();

            float guard = 0f;
            while (guard < 14f && _dir.debugStage != "gameplay-begun" && _dir.debugStage != "m1-wait-gate")
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("gameplay mulai (BeginGameplay selesai)",
                  _dir.debugStage == "gameplay-begun" || _dir.debugStage == "m1-wait-gate",
                  "stage=" + _dir.debugStage);

            _player = GameObject.Find("MissionPlayer");
            Check("MissionPlayer aktif", _player != null && _player.activeInHierarchy,
                  _player == null ? "null" : "active=" + _player.activeInHierarchy);

            // ==========================================================
            // 6. KURSOR saat gameplay
            // ==========================================================
            Check("kursor tersembunyi saat bermain",
                  !Cursor.visible && Cursor.lockState == CursorLockMode.Locked,
                  "visible=" + Cursor.visible + " lock=" + Cursor.lockState);

            MissionPauseMenu pause = GetField<MissionPauseMenu>(_dir, "_pause");
            if (pause != null)
            {
                pause.Open();
                yield return new WaitForSecondsRealtime(0.3f);
                Check("kursor muncul saat pause (ESC)",
                      Cursor.visible && Cursor.lockState == CursorLockMode.None,
                      "visible=" + Cursor.visible + " lock=" + Cursor.lockState);

                pause.Close();
                yield return new WaitForSecondsRealtime(0.3f);
                Check("kursor tersembunyi lagi setelah resume",
                      !Cursor.visible && Cursor.lockState == CursorLockMode.Locked,
                      "visible=" + Cursor.visible + " lock=" + Cursor.lockState);
            }
            else Check("MissionPauseMenu ditemukan", false, "null");

            // ==========================================================
            // Lewati gerbang -> misi 1 muncul (smith + monster spawn)
            // ==========================================================
            Teleport(_player, new Vector3(20.4f, 6.4f, -33f));

            guard = 0f;
            while (guard < 8f && _dir.debugStage != "m1-objective")
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("misi 1 mulai setelah melewati gerbang", _dir.debugStage == "m1-objective",
                  "stage=" + _dir.debugStage);

            // ----------------------------------------------------------
            // SNAPSHOT: diambil SEKARANG, selagi monster masih berdiri di
            // markernya (AI belum menyala) dan panah objective masih aktif.
            // Beberapa detik kemudian monster sudah menyerang & panah mati —
            // itu perilaku yang benar, jadi datanya harus dicatat lebih dulu.
            // ----------------------------------------------------------
            yield return new WaitForSecondsRealtime(0.25f);

            GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Exclude);

            List<Vector3> markers = new List<Vector3>();
            GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                string rn = roots[i].name;
                if (rn == "Mission1" || rn.StartsWith("Mission1 (")) markers.Add(roots[i].transform.position);
            }

            List<GameObject> monsters = new List<GameObject>();
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == "Monster") monsters.Add(all[i]);

            List<Vector3> monsterPos = new List<Vector3>();
            int aiOnAtSpawn = 0;
            for (int i = 0; i < monsters.Count; i++)
            {
                monsterPos.Add(monsters[i].transform.position);
                EnemyAI eai = monsters[i].GetComponent<EnemyAI>();
                if (eai != null && eai.enabled) aiOnAtSpawn++;
            }

            MissionHud hud = GetField<MissionHud>(_dir, "_hud");
            bool arrowFlag = false;
            bool arrowShown = false;
            float arrowAlpha = -1f;
            float arrowAngle = 0f;
            RectTransform arrowRoot = null;
            if (hud != null)
            {
                arrowFlag = GetBool(hud, "_arrowActive");
                // panah sekarang berupa POOL (bisa >1 target) -> dipakai root pertama
                System.Collections.IList arrowPool = GetField<System.Collections.IList>(hud, "_arrowRoots");
                if (arrowPool != null && arrowPool.Count > 0) arrowRoot = arrowPool[0] as RectTransform;
                if (arrowRoot != null)
                {
                    arrowShown = arrowRoot.gameObject.activeSelf;
                    CanvasGroup g = arrowRoot.GetComponent<CanvasGroup>();
                    if (g != null) arrowAlpha = g.alpha;
                    arrowAngle = arrowRoot.localRotation.eulerAngles.z;
                }
            }

            yield return new WaitForSecondsRealtime(0.15f);

            // ---------- 3 & 4. BLACKSMITH ----------
            GameObject smith = null;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == "Blacksmith") { smith = all[i]; break; }

            Check("blacksmith muncul", smith != null, smith == null ? "null" : "ok");

            if (smith != null)
            {
                GameObject bsmith = null;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].name == "BSmith") { bsmith = all[i]; break; }

                Check("empty 'BSmith' ada di scene", bsmith != null,
                      bsmith == null ? "null" : "pos=" + bsmith.transform.position.ToString("F2"));

                if (bsmith != null)
                {
                    Vector3 a = smith.transform.position;
                    Vector3 b = bsmith.transform.position;
                    a.y = 0f; b.y = 0f;
                    float d = Vector3.Distance(a, b);
                    Check("blacksmith berdiri di marker BSmith", d < 1.0f, "jarak=" + d.ToString("F2") + " m");
                }

                Rigidbody rb = smith.GetComponent<Rigidbody>();
                CapsuleCollider cap = smith.GetComponent<CapsuleCollider>();
                Check("blacksmith punya Rigidbody", rb != null,
                      rb == null ? "null" : "mass=" + rb.mass + " constraints=" + rb.constraints);
                Check("blacksmith punya CapsuleCollider", cap != null,
                      cap == null ? "null" : "h=" + cap.height.ToString("F2") + " r=" + cap.radius.ToString("F2"));

                FearPose fear = smith.GetComponent<FearPose>();
                Check("blacksmith memakai pose takut (FearPose)", fear != null && fear.crouching,
                      fear == null ? "null" : "crouching=" + fear.crouching);

                // ukur numerik: kepala harus LEBIH RENDAH saat menunduk
                Animator anim = smith.GetComponentInChildren<Animator>();
                Transform head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                Transform lf = anim != null ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;

                if (head != null && fear != null)
                {
                    yield return new WaitForSecondsRealtime(1.6f);   // blend mencapai 1
                    float headCrouch = head.position.y;
                    float footCrouch = lf != null ? lf.position.y : 0f;

                    fear.crouching = false;
                    yield return new WaitForSecondsRealtime(2.0f);
                    float headStand = head.position.y;
                    float footStand = lf != null ? lf.position.y : 0f;

                    fear.crouching = true;
                    yield return new WaitForSecondsRealtime(1.2f);

                    Check("kepala turun saat menunduk (> 0.10 m)",
                          headStand - headCrouch > 0.10f,
                          "kepala menunduk=" + headCrouch.ToString("F2") + " berdiri=" + headStand.ToString("F2") +
                          " selisih=" + (headStand - headCrouch).ToString("F3") + " m");
                    Check("kaki tetap menempel tanah (auto-grounding)",
                          Mathf.Abs(footCrouch - footStand) < 0.20f,
                          "kaki menunduk=" + footCrouch.ToString("F2") + " berdiri=" + footStand.ToString("F2"));
                }
            }

            // ---------- 2. MONSTER DI MARKER (dari snapshot) ----------
            Check("4 marker 'Mission1...' terdeteksi", markers.Count == 4, "jumlah=" + markers.Count);
            Check("4 monster spawn", monsters.Count == 4, "jumlah=" + monsters.Count);

            int matched = 0;
            string detail = string.Empty;
            for (int i = 0; i < monsterPos.Count; i++)
            {
                float best = 999f;
                for (int m = 0; m < markers.Count; m++)
                {
                    Vector3 a = monsterPos[i];
                    Vector3 b = markers[m];
                    a.y = 0f; b.y = 0f;
                    float d = Vector3.Distance(a, b);
                    if (d < best) best = d;
                }
                if (best < 1.0f) matched++;
                detail += "m" + i + "=" + best.ToString("F2") + "m ";
            }
            Check("semua monster berdiri TEPAT di marker (<= 1.0 m)", matched == monsters.Count,
                  matched + "/" + monsters.Count + "  " + detail);

            // AI belum menyerang selama pemain masih jauh
            Check("AI monster menunggu sebelum pemain dekat", aiOnAtSpawn == 0,
                  aiOnAtSpawn + " aktif dari " + monsters.Count);

            // ---------- 5. PANAH ARAH OBJECTIVE ----------
            Check("panah objective diaktifkan saat misi 1 muncul", arrowFlag && arrowShown,
                  "flag=" + arrowFlag + " aktif=" + arrowShown);

            // ==========================================================
            // Dekat -> AI monster harus menyala
            // ==========================================================
            Teleport(_player, new Vector3(21.53f, 6.4f, -24.5f));

            guard = 0f;
            while (guard < 8f && _dir.debugStage != "m1-fight")
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("misi 1 masuk fase bertarung", _dir.debugStage == "m1-fight", "stage=" + _dir.debugStage);

            yield return new WaitForSecondsRealtime(0.6f);

            int awake = 0;
            for (int i = 0; i < monsters.Count; i++)
            {
                if (monsters[i] == null) continue;
                EnemyAI ai = monsters[i].GetComponent<EnemyAI>();
                if (ai != null && ai.enabled) awake++;
            }
            Check("monster menyerang setelah pemain dekat", awake > 0, awake + "/" + monsters.Count + " aktif");

            // ---------- 5b. PANAH: ukur saat pemain JAUH dari objective ----------
            // (dalam jarak 3 m panah memang sengaja disembunyikan)
            Teleport(_player, new Vector3(20.4f, 6.4f, -45f));
            yield return new WaitForSecondsRealtime(0.8f);

            if (hud != null && arrowRoot != null)
            {
                float alpha2 = -1f;
                CanvasGroup g2 = arrowRoot.GetComponent<CanvasGroup>();
                if (g2 != null) alpha2 = g2.alpha;

                Camera cam2 = Camera.main;
                if (cam2 == null)
                {
                    MissionCameraRig rig2 = GetField<MissionCameraRig>(_dir, "_rig");
                    cam2 = rig2 != null ? rig2.Cam : null;
                }

                if (cam2 != null)
                {
                    Vector3 sp = cam2.WorldToScreenPoint(new Vector3(21.53f, 5.72f + 1.35f, -29.52f));
                    float cx = Screen.width * 0.5f;
                    float cy = Screen.height * 0.5f;
                    Vector2 d2 = new Vector2(sp.x - cx, sp.y - cy);
                    if (sp.z < 0f) d2 = -d2;
                    float want = Mathf.Atan2(d2.y, d2.x) * Mathf.Rad2Deg - 90f;
                    float got = arrowRoot.localRotation.eulerAngles.z;
                    float diff = Mathf.Abs(Mathf.DeltaAngle(want, got));

                    Check("panah menunjuk ke arah blacksmith (<= 12 derajat)", diff <= 12f,
                          "ingin=" + want.ToString("F1") + " deg, dapat=" + got.ToString("F1") +
                          " deg, selisih=" + diff.ToString("F1") + " deg");
                    Check("panah terlihat saat objective jauh (alpha > 0.3)", alpha2 > 0.3f,
                          "alpha=" + alpha2.ToString("F2"));
                }

                Check("panah masih aktif selama fase bertarung", GetBool(hud, "_arrowActive"),
                      "flag=" + GetBool(hud, "_arrowActive"));
            }

            Finish();
        }

        // ------------------------------------------------------------------

        private static void Teleport(GameObject go, Vector3 pos)
        {
            if (go == null) return;
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.position = pos;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            else go.transform.position = pos;
            Physics.SyncTransforms();
        }

        private static T GetField<T>(object target, string name) where T : class
        {
            if (target == null) return null;
            var f = target.GetType().GetField(name, Bf);
            return f != null ? f.GetValue(target) as T : null;
        }

        private static bool GetBool(object target, string name)
        {
            if (target == null) return false;
            var f = target.GetType().GetField(name, Bf);
            if (f == null) return false;
            object v = f.GetValue(target);
            return v is bool && (bool)v;
        }

        private void Finish()
        {
            Debug.Log("[VALIDATE] ===== SELESAI: " + _pass.Count + " PASS, " + _fail.Count + " FAIL =====");
        }
    }
}
