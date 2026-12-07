using System.Collections;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Otak ENEMY (Monster05).
    /// Idle -> Chase (kejar pelan-pelan) -> Attack (kalau sudah dekat) -> balik lagi.
    /// Kena hit  -> animasi GetHit + stagger + knockback.
    /// HP habis  -> animasi Die.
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

        private int _speedHash;
        private int _attackHash;
        private int _hitHash;
        private int _dieHash;

        private float _lastAttackTime = -999f;
        private float _staggerUntil;
        private bool _attacking;
        private Coroutine _attackRoutine;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _animator = GetComponentInChildren<Animator>();
            _health = GetComponent<Health>();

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
            if (_health != null && _health.IsDead) return;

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
                _animator.SetTrigger(_hitHash);
            }

            if (_rb != null && knockbackForce > 0f)
            {
                Vector3 dir = info.hitDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = -transform.forward;
                dir.Normalize();

                _rb.linearVelocity = Vector3.zero;
                _rb.AddForce(dir * knockbackForce + Vector3.up * (knockbackForce * 0.2f), ForceMode.Impulse);
            }

            if (debugLogs) Debug.Log("[COMBAT] " + name + " kena hit -> animasi GetHit");
        }

        private void OnDied()
        {
            CurrentState = State.Dead;

            if (_attackRoutine != null)
            {
                StopCoroutine(_attackRoutine);
                _attackRoutine = null;
            }
            _attacking = false;

            if (_animator != null)
            {
                _animator.SetFloat(_speedHash, 0f);
                _animator.SetTrigger(_dieHash);
            }

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.constraints = RigidbodyConstraints.FreezeAll;
            }

            if (debugLogs) Debug.Log("[COMBAT] " + name + " mati -> animasi Die");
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
