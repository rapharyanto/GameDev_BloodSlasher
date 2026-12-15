using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// HARNESS VALIDASI (dev tool, bukan bagian gameplay).
    /// Tambahkan komponen ini ke GameObject mana pun saat Play Mode untuk menjalankan
    /// skenario tes otomatis:
    ///   1. Hero menebas monster  -> monster kena damage + animasi GetHit + percikan darah
    ///   2. Monster memukul hero  -> hero kena damage + animasi Hero_Hit + percikan darah
    ///   3. Aim assist            -> hero menghadap monster terdekat di dalam radius
    ///   4. Dash                  -> hero maju ~dashDistance, cooldown jalan, bar biru ikut
    ///
    /// Hasilnya keluar di Console dengan prefix [VALIDATE].
    /// </summary>
    public class CombatValidator : MonoBehaviour
    {
        public GameObject hero;
        public GameObject enemy;

        private Health _heroHp;
        private Health _enemyHp;
        private Animator _heroAnim;
        private Animator _enemyAnim;
        private MID_Player _player;
        private HeroDash _dash;
        private HeroHUD _hud;
        private HeroAutoAim _aim;
        private EnemyAI _enemyAi;
        private Rigidbody _heroRb;
        private Rigidbody _enemyRb;

        private readonly List<string> _pass = new List<string>();
        private readonly List<string> _fail = new List<string>();

        private void Start()
        {
            if (hero == null) hero = GameObject.Find("Hero_Fire_Body");
            if (enemy == null) enemy = GameObject.Find("Enemy_Monster05");

            _heroHp = hero.GetComponent<Health>();
            _enemyHp = enemy.GetComponent<Health>();
            _heroAnim = hero.GetComponent<Animator>();
            _enemyAnim = enemy.GetComponent<Animator>();
            _player = hero.GetComponent<MID_Player>();
            _dash = hero.GetComponent<HeroDash>();
            _aim = hero.GetComponent<HeroAutoAim>();
            _enemyAi = enemy.GetComponent<EnemyAI>();
            _heroRb = hero.GetComponent<Rigidbody>();
            _enemyRb = enemy.GetComponent<Rigidbody>();
            _hud = Object.FindFirstObjectByType<HeroHUD>();

            StartCoroutine(RunAll());
        }

        private void Check(string label, bool ok, string detail)
        {
            string line = label + " | " + detail;
            if (ok) { _pass.Add(line); Debug.Log("[VALIDATE] PASS  " + line); }
            else { _fail.Add(line); Debug.LogError("[VALIDATE] FAIL  " + line); }
        }

        private IEnumerator RunAll()
        {
            yield return new WaitForSeconds(0.5f);

            // ---------------------------------------------------------- 0. komponen
            Debug.Log("[VALIDATE] ===== CEK KOMPONEN =====");
            Check("Hero.Health", _heroHp != null, _heroHp != null ? "max=" + _heroHp.MaxHealth : "TIDAK ADA");
            Check("Hero.HeroAttackHitbox", hero.GetComponent<HeroAttackHitbox>() != null, "");
            Check("Hero.HeroAutoAim", _aim != null, _aim != null ? "sphere=" + (_aim.detectionSphere != null ? _aim.detectionSphere.radius.ToString("F2") : "-") : "");
            Check("Hero.HeroHitReaction", hero.GetComponent<HeroHitReaction>() != null, "");
            Check("Hero.HeroDash", _dash != null, _dash != null ? "cooldown=" + _dash.cooldown + "s" : "");
            Check("Hero.BloodHitEffect", hero.GetComponent<BloodHitEffect>() != null, "");
            Check("Enemy.Health", _enemyHp != null, _enemyHp != null ? "max=" + _enemyHp.MaxHealth : "");
            Check("Enemy.EnemyAI", _enemyAi != null, "");
            Check("Enemy.BloodHitEffect", enemy.GetComponent<BloodHitEffect>() != null, "");
            Check("HUD wired", _hud != null && _hud.healthFill != null && _hud.dashFill != null,
                  _hud != null ? "health=" + _hud.healthFill.fillAmount.ToString("F2") + " dash=" + _hud.dashFill.fillAmount.ToString("F2") : "TIDAK ADA");

            // ---------------------------------------------------------- 1. HERO -> ENEMY
            Debug.Log("[VALIDATE] ===== TES 1: HERO MENEBAS MONSTER =====");

            if (_enemyAi != null)
            {
                _enemyAi.enabled = false;      // isolasi: monster diam dulu
                _enemyAi.StopAllCoroutines();  // hentikan attack yang sedang jalan
            }
            if (_enemyRb != null) _enemyRb.linearVelocity = Vector3.zero;

            // tunggu sampai hero tidak sedang stun (Hero_Hit / MID_Player dimatikan)
            float waitStun = 0f;
            while (waitStun < 3f && (_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Hit") || !_player.enabled))
            {
                waitStun += Time.deltaTime;
                yield return null;
            }

            // taruh monster tepat di depan hero
            Vector3 inFront = hero.transform.position + hero.transform.forward * 1.4f;
            inFront.y = enemy.transform.position.y;
            Teleport(enemy, inFront);
            FaceHeroToEnemy();
            yield return new WaitForSeconds(0.35f);
            Teleport(enemy, hero.transform.position + hero.transform.forward * 1.4f + Vector3.up * (enemy.transform.position.y - hero.transform.position.y));
            FaceHeroToEnemy();
            yield return new WaitForSeconds(0.15f);

            Debug.Log("[VALIDATE] posisi: hero=" + hero.transform.position.ToString("F2") + " fwd=" + hero.transform.forward.ToString("F2") +
                      " enemy=" + enemy.transform.position.ToString("F2") +
                      " jarak=" + Vector3.Distance(hero.transform.position, enemy.transform.position).ToString("F2") + "m");

            float enemyHpBefore = _enemyHp.CurrentHealth;
            int bloodBefore = CountBlood();
            _player.attackValue = 0;

            AttackOnce();
            yield return new WaitForSeconds(0.05f);
            Debug.Log("[VALIDATE] animasi hero setelah attack = " + _heroAnim.GetCurrentAnimatorStateInfo(0).shortNameHash +
                      " IsAttack=" + _heroAnim.GetInteger(Animator.StringToHash("IsAttack")));

            bool gotHitState = false;
            float poll = 0f;
            while (poll < 0.9f)
            {
                if (_enemyAnim.GetCurrentAnimatorStateInfo(0).IsName("GetHit")) { gotHitState = true; break; }
                poll += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.2f);

            float enemyHpAfter = _enemyHp.CurrentHealth;
            int bloodAfter = CountBlood();

            Check("Enemy kena damage dari hero", enemyHpAfter < enemyHpBefore,
                  "HP " + enemyHpBefore.ToString("F0") + " -> " + enemyHpAfter.ToString("F0"));
            Check("Animasi GetHit monster main", gotHitState, "state=" + StateLabel(_enemyAnim));
            Check("Percikan darah muncul (hero->enemy)", bloodAfter > bloodBefore,
                  "instance darah " + bloodBefore + " -> " + bloodAfter);

            // ---------------------------------------------------------- 2. ENEMY -> HERO
            Debug.Log("[VALIDATE] ===== TES 2: MONSTER MEMUKUL HERO =====");

            _heroHp.ResetHealth();
            _enemyHp.ResetHealth();
            _heroAnim.SetInteger(Animator.StringToHash("IsAttack"), 0);

            Vector3 near = hero.transform.position + hero.transform.forward * 1.3f;
            near.y = enemy.transform.position.y;
            Teleport(enemy, near);
            if (_enemyAi != null) _enemyAi.enabled = true;       // biarkan AI jalan sendiri

            float heroHpBefore = _heroHp.CurrentHealth;
            int bloodBefore2 = CountBlood();
            bool sawHeroHitState = false;

            float t = 0f;
            while (t < 9f && _heroHp.CurrentHealth >= heroHpBefore)
            {
                if (_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Hit")) sawHeroHitState = true;
                t += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(0.2f);
            if (_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Hit")) sawHeroHitState = true;

            float heroHpAfter = _heroHp.CurrentHealth;
            int bloodAfter2 = CountBlood();

            Check("Hero kena damage dari monster", heroHpAfter < heroHpBefore,
                  "HP " + heroHpBefore.ToString("F0") + " -> " + heroHpAfter.ToString("F0") + " (" + t.ToString("F1") + "s)");
            Check("Animasi Hero_Hit main", sawHeroHitState, "state=" + StateLabel(_heroAnim));
            Check("Percikan darah muncul (enemy->hero)", bloodAfter2 > bloodBefore2,
                  "instance darah " + bloodBefore2 + " -> " + bloodAfter2);

            // ---------------------------------------------------------- 3. AIM ASSIST
            Debug.Log("[VALIDATE] ===== TES 3: AIM ASSIST =====");

            if (_enemyAi != null) _enemyAi.enabled = false;

            // monster kedua: lebih jauh, di sisi lain
            GameObject enemy2 = Instantiate(enemy, enemy.transform.position, enemy.transform.rotation);
            enemy2.name = "Enemy_Monster05_AimTest";
            var ai2 = enemy2.GetComponent<EnemyAI>();
            if (ai2 != null) ai2.enabled = false;
            var hp2 = enemy2.GetComponent<Health>();

            // hero di titik asal uji
            Vector3 basePos = hero.transform.position;
            Vector3 farPos = basePos + Quaternion.Euler(0f, 35f, 0f) * hero.transform.forward * 2.3f;    // lebih jauh
            Vector3 nearPos = basePos + Quaternion.Euler(0f, -40f, 0f) * hero.transform.forward * 1.1f;  // terdekat
            farPos.y = enemy.transform.position.y;
            nearPos.y = enemy.transform.position.y;
            Teleport(enemy, farPos);
            Teleport(enemy2, nearPos);

            // hadapkan hero ke arah yang salah dulu
            _heroRb.rotation = Quaternion.LookRotation(-hero.transform.forward, Vector3.up);
            yield return new WaitForSeconds(0.2f);

            _player.attackValue = 0;
            AttackOnce();
            yield return new WaitForSeconds(0.1f);

            Vector3 toNearest = enemy2.transform.position - hero.transform.position;
            toNearest.y = 0f;
            float angle = Vector3.Angle(hero.transform.forward, toNearest.normalized);

            Check("Aim assist menghadap monster TERDEKAT", angle < 20f,
                  "sudut sisa " + angle.ToString("F1") + " derajat (target " + enemy2.name + ")");

            // bersihkan monster uji
            if (hp2 != null) hp2.enabled = false;
            Destroy(enemy2);

            // ---------------------------------------------------------- 4. DASH
            Debug.Log("[VALIDATE] ===== TES 4: DASH + BAR COOLDOWN =====");

            _heroHp.ResetHealth();
            if (_enemyAi != null) { _enemyAi.enabled = false; _enemyAi.StopAllCoroutines(); }
            Teleport(enemy, hero.transform.position + hero.transform.forward * 6f);   // jauhkan

            // pastikan hero balik ke idle dulu (biar tes dash bersih)
            _heroAnim.SetInteger(Animator.StringToHash("IsAttack"), 0);
            _player.attackValue = 0;
            float waitIdle = 0f;
            while (waitIdle < 2.5f && !_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Fire_Idle"))
            {
                waitIdle += Time.deltaTime;
                yield return null;
            }
            Debug.Log("[VALIDATE] state hero sebelum dash = " + StateLabel(_heroAnim) + " (tunggu " + waitIdle.ToString("F2") + "s)");

            yield return new WaitForSeconds(1.6f);   // pastikan cooldown penuh

            float dashFillBefore = _hud != null && _hud.dashFill != null ? _hud.dashFill.fillAmount : -1f;
            Vector3 posBefore = hero.transform.position;
            float dist0 = _dash.dashDistance;

            // TEKAN TOMBOL LEFT SHIFT lewat Input System (persis seperti pemain)
            var kb = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb,
                new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.LeftShift));
            UnityEngine.InputSystem.InputSystem.Update();
            bool started = _dash.IsDashing;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb,
                new UnityEngine.InputSystem.LowLevel.KeyboardState());
            UnityEngine.InputSystem.InputSystem.Update();

            bool dashStatePlayed = false;
            float pollDash = 0f;
            while (pollDash < 0.3f)
            {
                if (_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Dash")) { dashStatePlayed = true; break; }
                pollDash += Time.deltaTime;
                yield return null;
            }
            Debug.Log("[VALIDATE] state hero saat dash = " + StateLabel(_heroAnim));
            float fillDuringDash = _hud != null && _hud.dashFill != null ? _hud.dashFill.fillAmount : -1f;

            yield return new WaitForSeconds(_dash.dashDuration + 0.15f);
            Vector3 posAfter = hero.transform.position;
            float travelled = Vector3.Distance(posBefore, posAfter);

            Check("Dash jalan saat tombol Left Shift ditekan", started, "isDashing=" + started);
            Check("Animasi Hero_Dash main", dashStatePlayed, "state=" + StateLabel(_heroAnim));
            Check("Jarak dash mendekati dashDistance", Mathf.Abs(travelled - dist0) < 1.2f,
                  "tempuh " + travelled.ToString("F2") + "m (target " + dist0 + "m)");
            Check("Bar dash kosong setelah dash", fillDuringDash >= 0f && fillDuringDash < 0.5f,
                  "fillAmount " + fillDuringDash.ToString("F2") + " (sebelum " + dashFillBefore.ToString("F2") + ")");

            yield return new WaitForSeconds(_dash.cooldown + 0.2f);
            float fillAfterCooldown = _hud != null && _hud.dashFill != null ? _hud.dashFill.fillAmount : -1f;
            Check("Bar dash penuh lagi setelah cooldown", fillAfterCooldown > 0.95f,
                  "fillAmount " + fillAfterCooldown.ToString("F2") + " setelah " + _dash.cooldown + "s");

            // ---------------------------------------------------------- 5. VFX + HUD
            Debug.Log("[VALIDATE] ===== TES 5: PARTIKEL DARAH + BAR HEALTH HUD =====");

            _heroHp.ResetHealth();
            _enemyHp.ResetHealth();
            if (_enemyAi != null) { _enemyAi.enabled = false; _enemyAi.StopAllCoroutines(); }

            Teleport(enemy, hero.transform.position + hero.transform.forward * 1.5f);
            FaceHeroToEnemy();
            yield return new WaitForSeconds(0.3f);

            // --- hero menebas: cek partikel darah hidup + screenshot ---
            _heroAnim.SetInteger(Animator.StringToHash("IsAttack"), 0);
            _player.attackValue = 0;
            AttackOnce();

            int bloodSeen = BloodSplatter.TotalSpawned;
            float waitBlood = 0f;
            while (waitBlood < 1.2f && BloodSplatter.TotalSpawned <= bloodSeen)
            {
                waitBlood += Time.deltaTime;
                yield return null;
            }
            BloodSplatter found = BloodSplatter.LastSpawned;

            yield return new WaitForSeconds(0.05f);
            int liveParticles = 0;
            if (found != null)
            {
                if (found.droplets != null) liveParticles += found.droplets.particleCount;
                if (found.mist != null) liveParticles += found.mist.particleCount;
            }
            Debug.Log("[VALIDATE] cek partikel pada instance terakhir: " + (found != null ? found.name : "null"));
            Check("Partikel darah benar-benar hidup", liveParticles > 0,
                  "partikel aktif = " + liveParticles + " (droplet+mist)");
            Capture("combat_hero_attack_blood.png");

            // --- monster memukul hero: bar merah harus turun ---
            float hudBefore = _hud != null && _hud.healthFill != null ? _hud.healthFill.fillAmount : -1f;
            if (_enemyAi != null) _enemyAi.enabled = true;

            float waitHit = 0f;
            while (waitHit < 9f && _heroHp.CurrentHealth >= _heroHp.MaxHealth)
            {
                waitHit += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);

            float hudAfter = _hud != null && _hud.healthFill != null ? _hud.healthFill.fillAmount : -1f;
            Check("Bar health HUD turun saat hero kena hit", hudAfter < hudBefore,
                  "fillAmount " + hudBefore.ToString("F2") + " -> " + hudAfter.ToString("F2") +
                  " (HP " + _heroHp.CurrentHealth.ToString("F0") + "/" + _heroHp.MaxHealth.ToString("F0") + ")");
            Capture("combat_enemy_attack_hero.png");

            // ---------------------------------------------------------- 6. MONSTER MATI
            Debug.Log("[VALIDATE] ===== TES 6: MONSTER MATI (ANIMASI DIE) =====");

            _heroHp.ResetHealth();
            if (_enemyAi != null) { _enemyAi.enabled = false; _enemyAi.StopAllCoroutines(); }
            _enemyHp.ResetHealth();

            // turunkan HP monster sampai hampir mati (pakai reflection ke private setter)
            var hpProp = typeof(Health).GetProperty("CurrentHealth");
            hpProp.SetValue(_enemyHp, 10f, null);

            Teleport(enemy, hero.transform.position + hero.transform.forward * 1.4f);
            FaceHeroToEnemy();
            yield return new WaitForSeconds(0.35f);

            _heroAnim.SetInteger(Animator.StringToHash("IsAttack"), 0);
            _player.attackValue = 0;
            AttackOnce();

            bool sawDie = false;
            float pollDie = 0f;
            while (pollDie < 1.5f)
            {
                if (_enemyAnim.GetCurrentAnimatorStateInfo(0).IsName("Die")) { sawDie = true; break; }
                pollDie += Time.deltaTime;
                yield return null;
            }

            Check("Monster mati setelah HP habis", _enemyHp.IsDead,
                  "HP " + _enemyHp.CurrentHealth.ToString("F1") + " IsDead=" + _enemyHp.IsDead);
            Check("Animasi Die monster main", sawDie, "state=" + StateLabel(_enemyAnim));

            // ---------------------------------------------------------- 7. HERO MATI
            Debug.Log("[VALIDATE] ===== TES 7: HERO MATI (Fire_Death) + REVIVE =====");

            if (_enemyAi != null) { _enemyAi.enabled = false; _enemyAi.StopAllCoroutines(); }
            _heroHp.ResetHealth();
            yield return new WaitForSeconds(0.3f);

            HeroDeath heroDeath = hero.GetComponent<HeroDeath>();
            Check("Komponen HeroDeath ada di hero", heroDeath != null,
                  heroDeath != null ? "autoRespawn=" + heroDeath.autoRespawn + " dieTrigger=" + heroDeath.dieTriggerName : "-");

            // pukulan terakhir yang membunuh hero
            _heroHp.TakeDamage(new DamageInfo(_heroHp.MaxHealth + 10f, hero.transform.position + Vector3.up * 1.0f,
                                              hero.transform.forward, enemy, "Validator"));

            bool sawDeath = false;
            float pollDeath = 0f;
            while (pollDeath < 1.5f)
            {
                if (_heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Death")) { sawDeath = true; break; }
                pollDeath += Time.deltaTime;
                yield return null;
            }

            Check("Hero mati setelah HP habis", _heroHp.IsDead,
                  "HP " + _heroHp.CurrentHealth.ToString("F0") + " IsDead=" + _heroHp.IsDead);
            Check("Animasi Fire_Death main (state Hero_Death)", sawDeath, "state=" + StateLabel(_heroAnim));
            Check("Kontrol hero mati saat mati", _player != null && !_player.enabled,
                  "MID_Player.enabled=" + (_player != null ? _player.enabled.ToString() : "null"));
            Check("Dash ikut mati saat hero mati", _dash != null && !_dash.enabled,
                  "HeroDash.enabled=" + (_dash != null ? _dash.enabled.ToString() : "null"));
            Check("Rigidbody hero dibekukan", _heroRb != null && _heroRb.constraints == RigidbodyConstraints.FreezeAll,
                  _heroRb != null ? "constraints=" + _heroRb.constraints : "rb null");

            yield return new WaitForSeconds(1.2f);
            Capture("combat_hero_death.png");
            Check("Animasi mati masih diputar setelah 1.2s", _heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Hero_Death"),
                  "state=" + StateLabel(_heroAnim));

            // ---- revive ----
            if (heroDeath != null) heroDeath.Revive();
            yield return new WaitForSeconds(0.5f);

            Check("Hero hidup lagi setelah Revive", !_heroHp.IsDead && _heroHp.CurrentHealth > 0f,
                  "HP " + _heroHp.CurrentHealth.ToString("F0") + "/" + _heroHp.MaxHealth.ToString("F0"));
            Check("Kontrol hero nyala lagi", _player != null && _player.enabled,
                  "MID_Player.enabled=" + (_player != null ? _player.enabled.ToString() : "null"));
            Check("Animasi balik ke Fire_Idle", _heroAnim.GetCurrentAnimatorStateInfo(0).IsName("Fire_Idle"),
                  "state=" + StateLabel(_heroAnim));
            Check("Rigidbody hero normal lagi", _heroRb != null && _heroRb.constraints != RigidbodyConstraints.FreezeAll,
                  _heroRb != null ? "constraints=" + _heroRb.constraints : "rb null");

            // ---------------------------------------------------------- ringkasan
            Debug.Log("[VALIDATE] ==================================================");
            Debug.Log("[VALIDATE] RINGKASAN: " + _pass.Count + " PASS, " + _fail.Count + " FAIL");
            foreach (string s in _fail) Debug.LogError("[VALIDATE]   FAIL -> " + s);
            Debug.Log("[VALIDATE] ==================================================");
        }

        // ------------------------------------------------------------ helper

        private void FaceHeroToEnemy()
        {
            Vector3 dir = enemy.transform.position - hero.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                _heroRb.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>
        /// Teleport yang benar untuk object ber-Rigidbody: set rb.position (bukan cuma transform),
        /// kalau tidak akan ditimpa lagi oleh interpolasi fisika.
        /// </summary>
        private void Teleport(GameObject go, Vector3 pos)
        {
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = pos;
            }
            go.transform.position = pos;
            Physics.SyncTransforms();
        }

        private void AttackOnce()
        {
            MethodInfo mi = typeof(MID_Player).GetMethod("PerformGroundCombo", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi != null) mi.Invoke(_player, null);
            else Debug.LogError("[VALIDATE] PerformGroundCombo tidak ketemu (reflection gagal).");
        }

        private void Capture(string fileName)
        {
            string dir = "C:/Users/Rap/AppData/Local/hermes/workspace/shots";
            try
            {
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                string path = dir + "/" + fileName;
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("[VALIDATE] screenshot -> " + path);
            }
            catch (System.Exception e) { Debug.LogWarning("[VALIDATE] screenshot gagal: " + e.Message); }
        }

        private int CountBlood()
        {
            // counter statis: tidak terpengaruh object yang keburu ke-destroy
            return BloodSplatter.TotalSpawned;
        }

        private string CurrentStateName(Animator a)
        {
            if (a == null) return "-";
            var st = a.GetCurrentAnimatorStateInfo(0);
            return st.shortNameHash + " (nt=" + st.normalizedTime.ToString("F2") + ")";
        }

        private string StateLabel(Animator a)
        {
            if (a == null) return "-";
            var st = a.GetCurrentAnimatorStateInfo(0);
            string[] names = { "Fire_Idle", "Fire_Running", "Fire_Jump", "slash1", "slash2", "slash4", "slash5", "slash6", "Hero_Hit", "Hero_Dash" };
            foreach (string n in names)
                if (st.IsName(n)) return n + " (nt=" + st.normalizedTime.ToString("F2") + ")";
            return "hash=" + st.shortNameHash + " (nt=" + st.normalizedTime.ToString("F2") + ")";
        }
    }
}
