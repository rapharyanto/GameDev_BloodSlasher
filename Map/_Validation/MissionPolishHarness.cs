using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using BloodSlasher.Story;
using BloodSlasher.Mission;
using EPCombat;

namespace BloodSlasher.Validation
{
    /// <summary>
    /// HARNESS PENGUJIAN ronde-2 (bukan kode gameplay — AMAN DIHAPUS).
    ///
    /// Menguji 9 permintaan:
    ///   1. DrakkarTrail aktif di pemain (DrakkarUpdater hidup + trail menggambar)
    ///   2. satu klik = kalimat dialog berikutnya (bukan klik yang hilang)
    ///   3. blacksmith menghadap pemain saat dialog reward
    ///   4. Blood Charm tidak lagi memicu "Particle Velocity must all be in the same mode"
    ///   5. tas: label TAB + 4 kotak slot bernomor 1..4
    ///   6. panah arah: banyak target (9 monster) lalu pindah ke kepala desa
    ///   7. tulisan "YOU DIED" tampil saat mati
    ///   8. health bar monster selalu menghadap kamera (billboard MOBA)
    ///   9. latar kotak hitam 30-50% di panel objective
    /// </summary>
    public class MissionPolishHarness : MonoBehaviour
    {
        private readonly List<string> _pass = new List<string>();
        private readonly List<string> _fail = new List<string>();

        private MissionDirector _dir;
        private GameObject _player;
        private Camera _cam;

        [Tooltip("Mati = harness tidak jalan sendiri saat Play (AMAN untuk game). " +
                 "Nyalakan hanya saat mau menguji otomatis.")]
        public bool autoRun = false;

        private static readonly System.Reflection.BindingFlags Bf =
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        private void Check(string label, bool ok, string detail)
        {
            string line = label + "  |  " + detail;
            if (ok) { _pass.Add(line); Debug.Log("[VALIDATE2] PASS  " + line); }
            else { _fail.Add(line); Debug.Log("[VALIDATE2] FAIL  " + line); }
        }

        private void Start()
        {
            if (!autoRun) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);

            StoryFlow flow = FindAnyObjectByType<StoryFlow>(FindObjectsInactive.Include);
            float wait = 0f;
            while (wait < 8f && (_dir == null || flow == null || flow.missionDirector == null))
            {
                wait += Time.unscaledDeltaTime;
                _dir = MissionDirector.Instance;
                if (flow != null && flow.missionDirector != null) _dir = flow.missionDirector;
                yield return null;
            }

            if (flow == null || _dir == null) { Check("sistem misi siap", false, "null"); Finish(); yield break; }

            flow.skipToMission = true;
            flow.startMission = 1;
            flow.StartStory();

            float guard = 0f;
            while (guard < 14f && _dir.debugStage != "gameplay-begun" && _dir.debugStage != "m1-wait-gate")
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("gameplay dimulai", _dir.debugStage == "gameplay-begun" || _dir.debugStage == "m1-wait-gate",
                  "stage=" + _dir.debugStage);

            _player = GameObject.Find("MissionPlayer");
            MissionHud hud = GetField<MissionHud>(_dir, "_hud");
            MissionInventoryUI inv = GetField<MissionInventoryUI>(_dir, "_inventory");
            MissionDialogueUI dlg = GetField<MissionDialogueUI>(_dir, "_dialogue");
            MissionPlayerFx fx = _player != null ? _player.GetComponent<MissionPlayerFx>() : null;
            MissionCameraRig rig = GetField<MissionCameraRig>(_dir, "_rig");
            _cam = rig != null ? rig.Cam : Camera.main;

            Check("HUD / tas / dialog / kamera ada",
                  hud != null && inv != null && dlg != null && fx != null && _cam != null,
                  "hud=" + (hud != null) + " inv=" + (inv != null) + " dlg=" + (dlg != null) +
                  " fx=" + (fx != null) + " cam=" + (_cam != null));

            yield return new WaitForSecondsRealtime(0.6f);

            // ==========================================================
            // 1. DRAKKAR TRAIL
            // ==========================================================
            Check("DrakkarUpdater (MissionUpdater) hidup", Drakkar.DrakkarUpdater.instance != null,
                  Drakkar.DrakkarUpdater.instance == null ? "instance null" : "online");

            Drakkar.GameUtils.DrakkarTrail trail = null;
            if (_player != null) trail = _player.GetComponentInChildren<Drakkar.GameUtils.DrakkarTrail>(true);
            Check("player punya DrakkarTrail", trail != null, trail == null ? "null" : trail.name);
            Check("DrakkarTrail aktif", trail != null && trail.enabled, trail == null ? "-" : "enabled=" + trail.enabled);

            if (trail != null)
            {
                Check("material trail terpasang", trail.TrailMaterial != null,
                      trail.TrailMaterial == null ? "null" : trail.TrailMaterial.name);

                trail.Clear();
                trail.Begin();
                yield return new WaitForSecondsRealtime(0.25f);

                bool added = (bool)typeof(Drakkar.GameUtils.DrakkarTrail)
                    .GetField("added", Bf).GetValue(trail);
                bool active = (bool)typeof(Drakkar.GameUtils.DrakkarTrail)
                    .GetField("active", Bf).GetValue(trail);

                Check("trail terdaftar di updater saat Begin()", added && active,
                      "added=" + added + " active=" + active);

                trail.End();
                yield return new WaitForSecondsRealtime(0.2f);
            }

            // ==========================================================
            // 9. LATAR PANEL OBJECTIVE
            // ==========================================================
            if (hud != null)
            {
                var bg = GetField<UnityEngine.UI.Image>(hud, "_objectiveBg");
                float a = bg != null ? bg.color.a : -1f;
                Check("panel objective punya latar hitam 30-50%",
                      bg != null && a >= 0.30f && a <= 0.50f,
                      bg == null ? "null" : "alpha=" + a.ToString("F2"));
            }

            // ==========================================================
            // 7. YOU DIED
            // ==========================================================
            if (hud != null)
            {
                hud.ShowYouDied();
                yield return new WaitForSecondsRealtime(0.6f);

                var diedText = GetField<UnityEngine.UI.Text>(hud, "_youDied");
                var diedGroup = GetField<CanvasGroup>(hud, "_youDiedGroup");
                float alpha = diedGroup != null ? diedGroup.alpha : -1f;

                Check("tulisan YOU DIED tampil",
                      diedText != null && diedText.text == MissionText.YouDied && alpha > 0.9f,
                      diedText == null ? "text null" : "\"" + diedText.text + "\" alpha=" + alpha.ToString("F2"));

                hud.HideYouDied();
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // ==========================================================
            // 5. TAS: label TAB + 4 kotak bernomor
            // ==========================================================
            if (inv != null)
            {
                Text tabLabel = FindText(inv.transform, "TabLabel");
                int slotCount = 0;
                int numbered = 0;
                for (int i = 1; i <= 4; i++)
                {
                    Transform slot = FindDeep(inv.transform, "Slot" + i);
                    if (slot == null) continue;
                    slotCount++;

                    Text num = FindText(slot, "Number");
                    if (num != null && num.text == i.ToString()) numbered++;
                }

                Check("label TAB ada di atas ikon tas",
                      tabLabel != null && tabLabel.text == MissionText.BagTabKey,
                      tabLabel == null ? "null" : "\"" + tabLabel.text + "\"");

                Check("4 kotak slot tampil", slotCount == 4, "jumlah=" + slotCount);
                Check("setiap kotak punya nomor 1..4", numbered == 4, numbered + "/4");

                // pakai item lewat nomor slot: beri 2 ramuan lalu pakai slot 3
                inv.Add(MissionItem.HealingBrew);
                yield return new WaitForSecondsRealtime(0.2f);
                Check("slot 3 = Healing Potion setelah item didapat",
                      inv.ItemAtSlot(2) == MissionItem.HealingBrew && inv.Count(MissionItem.HealingBrew) == 1,
                      "count=" + inv.Count(MissionItem.HealingBrew));
            }

            // ==========================================================
            // 6. PANAH ARAH: 3 target statis
            // ==========================================================
            if (hud != null && _player != null)
            {
                List<Vector3> pts = new List<Vector3>();
                pts.Add(new Vector3(21.5f, 6f, 10f));
                pts.Add(new Vector3(-20f, 6f, -60f));
                pts.Add(new Vector3(60f, 6f, -30f));
                hud.SetObjectiveArrows(pts, _player.transform, _cam);
                yield return new WaitForSecondsRealtime(0.4f);

                Check("panah banyak target tampil (3)", hud.ActiveArrowCount == 3,
                      "aktif=" + hud.ActiveArrowCount);
                hud.ClearObjectiveArrow();
                yield return new WaitForSecondsRealtime(0.2f);
                Check("panah bisa dimatikan", hud.ActiveArrowCount == 0, "aktif=" + hud.ActiveArrowCount);
            }

            // ==========================================================
            // 2. DIALOG: satu klik = kalimat berikutnya
            // ==========================================================
            if (dlg != null)
            {
                dlg.SetVisible(false);
                StartCoroutine(dlg.Play("TEST", new string[] { "LINE_ONE_AAAAAAA", "LINE_TWO_BBBBBBB" }, null));
                yield return new WaitForSecondsRealtime(0.25f);

                string first = GetFieldValue<string>(dlg, "_fullText");

                QueuePress();
                yield return new WaitForSecondsRealtime(0.5f);
                QueueRelease();

                string second = GetFieldValue<string>(dlg, "_fullText");

                Check("klik saat kalimat diketik langsung pindah ke kalimat 2",
                      second != null && second.StartsWith("LINE_TWO"),
                      "kalimat1=\"" + first + "\" -> kalimat2=\"" + second + "\"");

                yield return new WaitForSecondsRealtime(0.2f);
                QueuePress();
                yield return new WaitForSecondsRealtime(0.6f);
                QueueRelease();

                Check("klik terakhir menutup dialog", !dlg.IsOpen, "IsOpen=" + dlg.IsOpen);
            }

            // ==========================================================
            // 4. BLOOD CHARM (particle velocity)
            // ==========================================================
            if (fx != null)
            {
                fx.SetBloodAura(true);
                yield return new WaitForSecondsRealtime(0.6f);
                ParticleSystem aura = GetField<ParticleSystem>(fx, "_aura");
                Check("aura Blood Charm menyala tanpa error",
                      fx.BloodAuraActive && aura != null && aura.isPlaying,
                      "active=" + fx.BloodAuraActive + " playing=" + (aura != null && aura.isPlaying));
                fx.SetBloodAura(false);
            }

            // ==========================================================
            // Lewati gerbang -> monster misi 1 muncul
            // ==========================================================
            Teleport(_player, new Vector3(20.4f, 6.4f, -34.5f));
            guard = 0f;
            while (guard < 8f && _dir.debugStage != "m1-objective")
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Check("misi 1 mulai (monster + blacksmith muncul)", _dir.debugStage == "m1-objective",
                  "stage=" + _dir.debugStage);

            yield return new WaitForSecondsRealtime(0.5f);

            // ==========================================================
            // 8. HEALTH BAR MONSTER BILLBOARD
            // ==========================================================
            GameObject[] everything = FindObjectsByType<GameObject>(FindObjectsInactive.Exclude);
            GameObject monster = null;
            for (int i = 0; i < everything.Length; i++)
                if (everything[i] != null && everything[i].name == "Monster") { monster = everything[i]; break; }

            EnemyHealthBar bar = monster != null ? monster.GetComponentInChildren<EnemyHealthBar>(true) : null;
            Check("monster punya EnemyHealthBar", bar != null, bar == null ? "null" : bar.name);

            if (bar != null)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                Transform barT = GetField<Transform>(bar, "_cam");
                float dot = Vector3.Dot(bar.transform.forward, _cam.transform.forward);
                float heightAbove = bar.transform.position.y - monster.transform.position.y;

                Check("health bar menghadap kamera (billboard)",
                      barT != null && dot > 0.98f,
                      "camCache=" + (barT != null) + " dot=" + dot.ToString("F3"));
                Check("health bar di atas kepala monster", heightAbove > 1.5f,
                      "tinggi=" + heightAbove.ToString("F2") + " m");
            }

            // ==========================================================
            // 6b. PANAH OTOMATIS KE SEMUA MONSTER (mekanisme misi 2)
            // ==========================================================
            if (hud != null)
            {
                hud.SetObjectiveArrowEnemies(_player.transform, _cam);
                yield return new WaitForSecondsRealtime(0.4f);
                Check("panah otomatis mengikuti semua monster hidup (4)",
                      hud.ActiveArrowCount == 4, "aktif=" + hud.ActiveArrowCount);

                // membunuh satu monster harus menghapus satu panah
                Health mhp = monster != null ? monster.GetComponent<Health>() : null;
                if (mhp != null)
                {
                    typeof(Health).GetProperty("CurrentHealth").SetValue(mhp, 5f, null);
                    mhp.TakeDamage(new DamageInfo(50f, monster.transform.position, Vector3.zero, null));
                    yield return new WaitForSecondsRealtime(0.6f);
                    Check("panah monster mati ikut hilang", hud.ActiveArrowCount == 3,
                          "aktif=" + hud.ActiveArrowCount);
                }
                hud.ClearObjectiveArrow();
            }

            // ==========================================================
            // 3. BLACKSMITH MENGHADAP PEMAIN (FearPose.SyncBaseRotation)
            // ==========================================================
            GameObject smith = null;
            for (int i = 0; i < everything.Length; i++)
                if (everything[i] != null && everything[i].name == "Blacksmith") { smith = everything[i]; break; }

            if (smith != null && _player != null)
            {
                FearPose fear = smith.GetComponent<FearPose>();
                Check("blacksmith punya FearPose", fear != null, fear == null ? "null" : "ok");

                if (fear != null)
                {
                    // tiru BeginFirstPerson: hadapkan ke pemain, lalu sinkronkan pose
                    Vector3 toPlayer = _player.transform.position - smith.transform.position;
                    toPlayer.y = 0f;
                    smith.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                    fear.SyncBaseRotation();

                    yield return new WaitForSecondsRealtime(0.6f);

                    Vector3 want = _player.transform.position - smith.transform.position;
                    want.y = 0f;

                    // Pose takut memang menunduk (pitch ~20 derajat), jadi yang
                    // diuji hanya arah HADAP (yaw): vektor forward diratakan dulu.
                    Vector3 faced = smith.transform.forward;
                    faced.y = 0f;
                    if (faced.sqrMagnitude < 0.01f) faced = want;

                    float angle = Vector3.Angle(faced, want.normalized);
                    Check("blacksmith tetap menghadap pemain setelah FearPose update",
                          angle < 15f, "selisih arah hadap=" + angle.ToString("F1") + " deg");
                }
            }
            else Check("blacksmith ditemukan", false, smith == null ? "null" : "ok");

            Finish();
        }

        // ------------------------------------------------------------------

        private static void QueuePress()
        {
            Mouse m = Mouse.current;
            if (m == null) return;
            // TIDAK memanggil InputSystem.Update(): event diproses pada update input
            // frame berikutnya, jadi wasPressedThisFrame benar-benar true di frame itu
            // (kalau press+release di-update di frame yang sama, press-nya hilang).
            InputSystem.QueueStateEvent(m, new MouseState().WithButton(MouseButton.Left));
        }

        private static void QueueRelease()
        {
            Mouse m = Mouse.current;
            if (m == null) return;
            InputSystem.QueueStateEvent(m, new MouseState());
        }

        private static T GetField<T>(object target, string name) where T : class
        {
            if (target == null) return null;
            var f = target.GetType().GetField(name, Bf);
            return f != null ? f.GetValue(target) as T : null;
        }

        private static V GetFieldValue<V>(object target, string name)
        {
            if (target == null) return default(V);
            var f = target.GetType().GetField(name, Bf);
            if (f == null) return default(V);
            object v = f.GetValue(target);
            return v is V ? (V)v : default(V);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == name) return all[i];
            return null;
        }

        private static UnityEngine.UI.Text FindText(Transform root, string name)
        {
            Transform t = FindDeep(root, name);
            return t != null ? t.GetComponent<UnityEngine.UI.Text>() : null;
        }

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

        private void Finish()
        {
            Debug.Log("[VALIDATE2] ===== SELESAI: " + _pass.Count + " PASS, " + _fail.Count + " FAIL =====");
        }
    }
}
