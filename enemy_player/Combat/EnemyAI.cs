using System.Collections;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Otak ENEMY (Monster05).
    /// Idle -> Chase (kejar pelan-pelan) -> Attack (kalau sudah dekat) -> balik lagi.
    /// Kena hit  -> animasi GetHit + stagger + knockback.
    /// HP habis  -> animasi Die (dijamin diputar) + mayat ditempel ke tanah (tidak melayang).
    ///
    /// Semua angka penting (speed, jarak, damage, cooldown) bisa diatur dari Inspector.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class EnemyAI : MonoBehaviour
    {
        public enum State { Idle, Chase, Attack, Stagger, Dead }

        [Header("Target")]
        [Tooltip("Kosongkan = auto cari GameObject bertag 'Player'.")]
        public Transform target;
        public string targetTag = "Player";
        [Tooltip("Jarak (meter) enemy mulai memperhatikan target.")]
        public float detectRange = 40f;

        [Header("Gerak (Chase)")]
        [Tooltip("Kecepatan kejar dalam meter/detik. Kecilin buat 'jalan pelan'.")]
        public float moveSpeed = 1.5f;
        public float rotationSpeed = 8f;
        [Tooltip("Berhenti mendekat kalau jarak sudah <= nilai ini.")]
        public float stoppingDistance = 1.7f;

        [Header("Attack")]
        [Tooltip("Jarak maksimal untuk mulai menyerang.")]
        public float attackRange = 2.3f;
        [Tooltip("Jeda antar serangan (detik).")]
        public float attackCooldown = 2.2f;
        public float attackDamage = 12f;
        [Tooltip("Detik ke-berapa setelah animasi attack mulai, damage diberikan (harus pas dengan frame pukulan).")]
        public float attackHitDelay = 0.85f;
        [Tooltip("Total panjang animasi attack (detik). Monster05_Attack01 = 2.33s.")]
        public float attackDuration = 2.33f;
        [Tooltip("Sudut kerucut serangan (derajat). Target di luar sudut ini = meleset.")]
        [Range(30f, 360f)] public float attackAngle = 140f;

        [Header("Area Pukulan (berbasis Collider)")]
        [Tooltip("ON = damage hanya keluar kalau area pukulan benar-benar MENYENTUH collider target (CapsuleCollider hero). OFF = balik ke cek jarak + sudut lama.")]
        public bool useColliderHitCheck = true;
        [Tooltip("Radius area pukulan (meter).")]
        public float hitRadius = 1.0f;
        [Tooltip("Area pukulan digeser ke depan dari pivot enemy (meter).")]
        public float hitReach = 1.1f;
        [Tooltip("Tinggi area pukulan dari pivot enemy (meter).")]
        public float hitHeight = 0.9f;
        [Tooltip("Layer yang dihitung sebagai target pukulan.")]
        public LayerMask hitLayers = ~0;

        [Header("Reaksi Kena Hit")]
        [Tooltip("Lama enemy 'kaku' setelah kena hit (detik).")]
        public float staggerDuration = 0.5f;
        [Tooltip("Kekuatan dorongan saat kena hit.")]
        public float knockbackForce = 3f;
        [Tooltip("Dorongan ke atas saat kena hit. Kecilkan kalau mayat suka melayang.")]
        public float knockbackUpForce = 0.6f;

        [Header("Kematian")]
        [Tooltip("Matikan collider begitu mati, biar mayat tidak mendorong hero.")]
        public bool disableColliderOnDeath = true;

        [Tooltip("Tempelkan mayat ke permukaan tanah saat mati (biar tidak mati di udara).")]
        public bool snapCorpseToGround = true;

        [Tooltip("Layer yang dianggap tanah saat menempelkan mayat.")]
        public LayerMask groundLayers = ~0;

        [Tooltip("Seberapa jauh raycast ke bawah mencari tanah (meter).")]
        public float groundRayDistance = 12f;

        [Tooltip("Jeda sebelum mayat dihapus (detik). 0 = tidak dihapus (diurus Health.destroyOnDeath).")]
        public float corpseLifetime = 0f;

        [Tooltip("Setelah animasi Die selesai, tempelkan lagi mayat ke tanah berdasarkan mesh badan " +
                 "(biar tidak setengah tenggelam karena pose rebahnya menurunkan pinggul).")]
        public bool settleCorpseToMesh = true;

        [Tooltip("Jeda setelah mati sebelum koreksi mesh dimulai (detik). Harus lebih lama dari durasi animasi Die (1.1s).")]
        public float corpseSettleDelay = 1.3f;

        [Tooltip("Toleransi dianggap sudah menempel (meter).")]
        public float corpseSettleTolerance = 0.03f;

        [Header("Animator Parameter")]
        public string speedParam = "Speed";
        public string attackTrigger = "Attack";
        public string hitTrigger = "GetHit";
        public string dieTrigger = "Die";

        [Header("Debug")]
        public bool debugLogs = true;

        public State CurrentState { get; private set; }

        public float CurrentPlanarSpeed
        {
            get
            {
                if (_rb == null) return 0f;
                return new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.z).magnitude;
            }
        }

        private Rigidbody _rb;
        private Animator _animator;
        private Health _health;
        private Collider _mainCollider;

        private int _speedHash;
        private int _attackHash;
        private int _hitHash;
        private int _dieHash;

        private float _lastAttackTime = -999f;
        private float _staggerUntil;
        private bool _attacking;
        private Coroutine _attackRoutine;
        private bool _deathHandled;
        private float _diedAt;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _animator = GetComponentInChildren<Animator>();
            _health = GetComponent<Health>();
            _mainCollider = GetComponent<Collider>();

            _speedHash = Animator.StringToHash(speedParam);
            _attackHash = Animator.StringToHash(attackTrigger);
            _hitHash = Animator.StringToHash(hitTrigger);
            _dieHash = Animator.StringToHash(dieTrigger);

            CurrentState = State.Idle;

            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Died += OnDied;
            }
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
            }
        }

        private void Start()
        {
            AcquireTarget();
        }

        private void Update()
        {
            if (CurrentState == State.Dead) return;

            if (target == null) AcquireTarget();

            if (target == null)
            {
                CurrentState = State.Idle;
                UpdateAnimatorSpeed();
                return;
            }

            // Kalau hero sudah mati, berhenti menyerang mayat.
            if (IsTargetDead())
            {
                if (_attackRoutine != null)
                {
                    StopCoroutine(_attackRoutine);
                    _attackRoutine = null;
                }
                _attacking = false;
                CurrentState = State.Idle;
                UpdateAnimatorSpeed();
                return;
            }

            if (Time.time < _staggerUntil)
            {
                CurrentState = State.Stagger;
                UpdateAnimatorSpeed();
                return;
            }

            if (_attacking)
            {
                CurrentState = State.Attack;
                UpdateAnimatorSpeed();
                return;
            }

            Vector3 flatToTarget = Flat(target.position - transform.position);
            float dist = flatToTarget.magnitude;

            if (dist > detectRange)
            {
                CurrentState = State.Idle;
            }
            else if (dist <= attackRange)
            {
                CurrentState = State.Attack;
                if (Time.time - _lastAttackTime >= attackCooldown)
                    StartAttack();
                else
                    CurrentState = State.Idle;
            }
            else
            {
                CurrentState = State.Chase;
            }

            UpdateAnimatorSpeed();
        }

        private void FixedUpdate()
        {
            if (CurrentState == State.Dead) return;
            if (target == null) { SlowDown(); return; }
            if (IsTargetDead()) { SlowDown(); return; }

            // Biarkan knockback fisika bekerja saat stagger
            if (Time.time < _staggerUntil) return;

            Vector3 flatToTarget = Flat(target.position - transform.position);
            float dist = flatToTarget.magnitude;
            Vector3 dir = dist > 0.001f ? flatToTarget / dist : transform.forward;

            RotateTowards(dir);

            if (_attacking)
            {
                SlowDown();
                return;
            }

            if (CurrentState == State.Chase && dist > stoppingDistance)
            {
                Vector3 v = dir * moveSpeed;
                _rb.linearVelocity = new Vector3(v.x, _rb.linearVelocity.y, v.z);
            }
            else
            {
                SlowDown();
            }
        }

        // ---------------------------------------------------------------- gerak

        /// <summary>True kalau target (hero) sudah mati -> AI berhenti nyerang.</summary>
        private bool IsTargetDead()
        {
            if (target == null) return false;
            Health hp = target.GetComponentInParent<Health>();
            return hp != null && hp.IsDead;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private void RotateTowards(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            _rb.rotation = Quaternion.Slerp(_rb.rotation, look, rotationSpeed * Time.fixedDeltaTime);
        }

        private void SlowDown()
        {
            if (_rb == null) return;
            _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
        }

        private void UpdateAnimatorSpeed()
        {
            if (_animator == null) return;
            _animator.SetFloat(_speedHash, CurrentPlanarSpeed);
        }

        // ---------------------------------------------------------------- target

        private void AcquireTarget()
        {
            if (target != null) return;
            if (string.IsNullOrEmpty(targetTag)) return;

            GameObject go = null;
            try { go = GameObject.FindGameObjectWithTag(targetTag); }
            catch { go = null; }

            if (go != null)
            {
                target = go.transform;
                if (debugLogs) Debug.Log("[COMBAT] " + name + " menemukan target: " + go.name);
            }
        }

        // ---------------------------------------------------------------- attack

        private void StartAttack()
        {
            if (_attackRoutine != null) StopCoroutine(_attackRoutine);
            _attackRoutine = StartCoroutine(AttackRoutine());
        }

        private IEnumerator AttackRoutine()
        {
            _attacking = true;
            _lastAttackTime = Time.time;

            if (_animator != null) _animator.SetTrigger(_attackHash);
            if (debugLogs) Debug.Log("[COMBAT] " + name + " MULAI ATTACK");

            if (attackHitDelay > 0f) yield return new WaitForSeconds(attackHitDelay);

            TryDealDamage();

            float sisa = Mathf.Max(0f, attackDuration - attackHitDelay);
            if (sisa > 0f) yield return new WaitForSeconds(sisa);

            _attacking = false;
            _attackRoutine = null;
        }

        private void TryDealDamage()
        {
            if (_health != null && _health.IsDead) return;

            if (useColliderHitCheck) { DealDamageByCollider(); return; }

            // ---- mode lama: cek jarak + sudut (fallback) ----
            if (target == null) return;

            Vector3 toTarget = target.position - transform.position;
            Vector3 flat = Flat(toTarget);
            float dist = flat.magnitude;
            float angle = Vector3.Angle(transform.forward, flat.sqrMagnitude > 0.0001f ? flat : transform.forward);

            if (dist > attackRange * 1.5f)
            {
                if (debugLogs) Debug.Log("[COMBAT] " + name + " attack MELESET (target terlalu jauh: " + dist.ToString("F2") + "m)");
                return;
            }

            if (angle > attackAngle * 0.5f)
            {
                if (debugLogs) Debug.Log("[COMBAT] " + name + " attack MELESET (target di luar sudut: " + angle.ToString("F0") + " deg)");
                return;
            }

            Health hp = target.GetComponentInParent<Health>();
            if (hp == null)
            {
                if (debugLogs) Debug.LogWarning("[COMBAT] Target tidak punya komponen Health!");
                return;
            }

            hp.TakeDamage(new DamageInfo(attackDamage, target.position + Vector3.up, flat.normalized, gameObject, "EnemyAttack"));
        }

        /// <summary>
        /// Damage hanya keluar kalau area pukulan benar-benar menyentuh collider target.
        /// Trigger diabaikan (QueryTriggerInteraction.Ignore) jadi yang dihitung cuma
        /// collider solid -- yaitu CapsuleCollider hero, bukan SphereCollider trigger-nya.
        /// </summary>
        private void DealDamageByCollider()
        {
            Vector3 origin = transform.position + Vector3.up * hitHeight + transform.forward * hitReach;

            Collider[] hits = Physics.OverlapSphere(origin, hitRadius, hitLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null) continue;

                // jangan memukul diri sendiri
                if (c.transform.root == transform.root) continue;

                Health hp = c.GetComponentInParent<Health>();
                if (hp == null || hp.IsDead) continue;

                // hanya target (default tag Player)
                if (!string.IsNullOrEmpty(targetTag) && !hp.CompareTag(targetTag)) continue;

                Vector3 flat = Flat(hp.transform.position - transform.position);
                Vector3 arah = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;

                hp.TakeDamage(new DamageInfo(attackDamage, c.ClosestPoint(origin), arah, gameObject, "EnemyAttack"));

                if (debugLogs)
                    Debug.Log("[COMBAT] " + name + " PUKULAN KENA COLLIDER '" + c.name + "' (" + c.GetType().Name +
                              ") -> " + hp.name + " -" + attackDamage + " HP");
                return;
            }

            if (debugLogs)
                Debug.Log("[COMBAT] " + name + " PUKULAN MELESET (tidak ada collider target di area pukulan)");
        }

        // ---------------------------------------------------------------- reaksi

        private void OnDamaged(DamageInfo info)
        {
            if (_health == null || _health.IsDead) return;

            // Pukulan terakhir (HP sudah 0) JANGAN memicu animasi GetHit.
            // Kalau dipicu, trigger GetHit balapan dengan trigger Die dan animasi
            // mati bisa kalah (inilah penyebab monster kadang tidak memutar animasi mati).
            bool lethal = _health.CurrentHealth <= 0f;
            if (lethal) return;

            _staggerUntil = Time.time + staggerDuration;

            if (_attackRoutine != null)
            {
                StopCoroutine(_attackRoutine);
                _attackRoutine = null;
            }
            _attacking = false;

            if (_animator != null)
            {
                _animator.ResetTrigger(_attackHash);
                _animator.ResetTrigger(_dieHash);
                _animator.SetTrigger(_hitHash);
            }

            if (_rb != null && knockbackForce > 0f && !_rb.isKinematic)
            {
                Vector3 dir = info.hitDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = -transform.forward;
                dir.Normalize();

                _rb.linearVelocity = Vector3.zero;
                _rb.AddForce(dir * knockbackForce + Vector3.up * Mathf.Max(0f, knockbackUpForce), ForceMode.Impulse);
            }

            if (debugLogs) Debug.Log("[COMBAT] " + name + " kena hit -> animasi GetHit");
        }

        private void OnDied()
        {
            if (_deathHandled) return;
            _deathHandled = true;
            _diedAt = Time.time;

            CurrentState = State.Dead;

            if (_attackRoutine != null)
            {
                StopCoroutine(_attackRoutine);
                _attackRoutine = null;
            }
            _attacking = false;

            // ---- 1. ANIMASI MATI DIJAMIN DIPUTAR ----
            // GetHit / Attack dimatikan dulu supaya trigger Die tidak kalah prioritas
            // di daftar transisi AnyState.
            if (_animator != null)
            {
                _animator.ResetTrigger(_hitHash);
                _animator.ResetTrigger(_attackHash);
                _animator.SetFloat(_speedHash, 0f);
                _animator.SetTrigger(_dieHash);
            }

            // ---- 2. JANGAN MATI DI UDARA ----
            // Sebelum fisika dimatikan, ukur dulu jarak kaki ke tanah, lalu tempelkan.
            if (snapCorpseToGround) SnapCorpseToGround();

            if (_rb != null)
            {
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
                _rb.useGravity = false;
                _rb.isKinematic = true;
                _rb.constraints = RigidbodyConstraints.FreezeAll;
            }

            if (disableColliderOnDeath)
            {
                if (_mainCollider != null) _mainCollider.enabled = false;
                Collider[] all = GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null) all[i].enabled = false;
            }

            if (corpseLifetime > 0f) Destroy(gameObject, corpseLifetime);

            if (debugLogs) Debug.Log("[COMBAT] " + name + " mati -> animasi Die (mayat ditempel ke tanah)");
        }

        /// <summary>
        /// Menempelkan mayat ke permukaan tanah: kaki (titik terendah collider) diletakkan
        /// persis di atas tanah. Kalau monster mati saat terlempar ke udara, badannya
        /// langsung diturunkan ke tanah, jadi tidak ada mayat melayang.
        /// </summary>
        private void SnapCorpseToGround()
        {
            // Jarak dari pivot ke telapak kaki.
            // PENTING: jangan pakai collider.bounds di sini. Kalau monster baru saja
            // terlempar/dipindah, bounds fisikanya masih BASI (belum di-sync), sehingga
            // offset yang didapat bisa sama dengan tinggi badannya dan penempelan
            // justru tidak menggeser apa-apa. Jadi hitung dari geometri collider lokal.
            float feetOffset = ComputeFeetOffset();

            float groundY = FindGroundY();
            if (float.IsNaN(groundY))
            {
                if (debugLogs) Debug.Log("[COMBAT] " + name + ": tanah tidak ketemu, mayat dibiarkan di posisinya.");
                return;
            }

            Vector3 p = transform.position;
            p.y = groundY + feetOffset;
            transform.position = p;

            // Segarkan data fisika supaya collider mayat langsung ikut pindah.
            Physics.SyncTransforms();

            if (debugLogs)
                Debug.Log("[COMBAT] " + name + " mayat ditempel ke tanah (groundY " + groundY.ToString("F2") +
                          ", feetOffset " + feetOffset.ToString("F2") + ", pivot " + p.y.ToString("F2") + ")");
        }

        /// <summary>
        /// Koreksi terakhir setelah animasi Die selesai: mayat ditempel ke tanah
        /// berdasarkan mesh badan, supaya pose rebah tidak setengah tenggelam.
        /// </summary>
        private void LateUpdate()
        {
            if (!_deathHandled || !settleCorpseToMesh) return;
            if (Time.time - _diedAt < Mathf.Max(0f, corpseSettleDelay)) return;

            float groundY = FindGroundY();
            if (float.IsNaN(groundY)) return;

            float lowest = float.MaxValue;
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] == null || !skins[i].enabled) continue;
                Bounds b = skins[i].bounds;
                if (b.size.sqrMagnitude < 0.000001f) continue;
                if (b.min.y < lowest) lowest = b.min.y;
            }
            if (lowest == float.MaxValue) return;

            float gap = lowest - groundY;                 // > 0 = melayang, < 0 = tenggelam
            if (Mathf.Abs(gap) <= Mathf.Max(0.001f, corpseSettleTolerance)) return;
            if (Mathf.Abs(gap) > 2f) return;              // pengaman kalau pengukuran ngawur

            Vector3 p = transform.position;
            p.y -= gap;
            transform.position = p;

            if (debugLogs && Mathf.Abs(gap) > 0.05f)
                Debug.Log("[COMBAT] " + name + " mayat dirapikan ke tanah (koreksi " + gap.ToString("F2") + " m)");
        }

        /// <summary>Y permukaan tanah di bawah monster (NaN kalau tidak ketemu).</summary>
        private float FindGroundY()
        {
            Vector3 origin = transform.position + Vector3.up * 2f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, Mathf.Max(1f, groundRayDistance), groundLayers, QueryTriggerInteraction.Ignore);

            float groundY = float.NaN;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                if (c.transform.root == transform.root) continue;   // jangan pakai collider sendiri
                float y = hits[i].point.y;
                if (y > transform.position.y + 0.05f) continue;     // hanya permukaan di bawah pivot
                if (float.IsNaN(groundY) || y > groundY) groundY = y;
            }
            return groundY;
        }

        /// <summary>Jarak pivot ke titik terendah collider utama (meter), dihitung dari geometri lokal.</summary>
        private float ComputeFeetOffset()
        {
            float scaleY = Mathf.Abs(transform.lossyScale.y);
            if (scaleY < 0.0001f) scaleY = 1f;

            if (_mainCollider != null)
            {
                CapsuleCollider cap = _mainCollider as CapsuleCollider;
                if (cap != null)
                    return -(cap.center.y - cap.height * 0.5f) * scaleY;

                BoxCollider box = _mainCollider as BoxCollider;
                if (box != null)
                    return -(box.center.y - box.size.y * 0.5f) * scaleY;

                SphereCollider sph = _mainCollider as SphereCollider;
                if (sph != null)
                    return -(sph.center.y - sph.radius) * scaleY;

                // tipe collider lain: pakai bounds sebagai perkiraan terakhir
                return transform.position.y - _mainCollider.bounds.min.y;
            }

            // tidak ada collider sama sekali -> anggap pivot ada di kaki
            return 0f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, attackRange);
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, stoppingDistance);

            // area pukulan (yang harus menyentuh CapsuleCollider hero)
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * hitHeight + transform.forward * hitReach, hitRadius);
        }
    }
}
