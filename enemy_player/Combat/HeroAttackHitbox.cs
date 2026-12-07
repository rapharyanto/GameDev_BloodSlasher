using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Pembuat damage milik HERO (pedang).
    /// TIDAK mengubah MID_Player sama sekali: script ini cuma "nebeng" baca state Animator.
    /// Begitu Animator masuk state slash1..slash9 dan normalizedTime lewat windowStart,
    /// dia nyalakan OverlapSphere di depan hero dan nge-damage semua enemy di dalamnya
    /// (1x per tebasan, jadi 1 ayunan nggak bisa nge-damage berkali-kali).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class HeroAttackHitbox : MonoBehaviour
    {
        [Header("Area Tebasan")]
        [Tooltip("Jarak jangkauan dari posisi hero ke depan (meter).")]
        public float reach = 1.9f;
        [Tooltip("Radius bola deteksi damage (meter).")]
        public float radius = 1.15f;
        [Tooltip("Tinggi titik tengah deteksi dari kaki hero.")]
        public float heightOffset = 1.0f;
        public LayerMask hitLayers = ~0;

        [Header("Damage")]
        public float damage = 25f;

        [Header("Timing (normalized time animasi)")]
        [Tooltip("Kapan damage mulai aktif, 0 = awal animasi, 1 = akhir animasi.")]
        [Range(0f, 1f)] public float windowStart = 0.18f;

        [Header("Nama State Animasi Serangan")]
        public string[] attackStateNames = { "slash1", "slash2", "slash3", "slash4", "slash5", "slash6", "slash7", "slash8", "slash9" };

        [Header("Debug")]
        public bool debugLogs = true;
        public bool drawGizmos = true;

        private Animator _animator;
        private Health _selfHealth;
        private readonly HashSet<int> _attackHashes = new HashSet<int>();
        private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();

        private int _lastStateHash;
        private float _prevNormalized;
        private bool _swungThisSwing;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _selfHealth = GetComponent<Health>();

            foreach (string n in attackStateNames)
            {
                if (!string.IsNullOrEmpty(n))
                    _attackHashes.Add(Animator.StringToHash(n));
            }
        }

        private void LateUpdate()
        {
            if (_animator == null || _attackHashes.Count == 0) return;

            AnimatorStateInfo st = _animator.GetCurrentAnimatorStateInfo(0);

            // Bukan state serangan -> reset, nggak ada damage
            if (!_attackHashes.Contains(st.shortNameHash))
            {
                _lastStateHash = 0;
                _prevNormalized = 0f;
                _swungThisSwing = false;
                return;
            }

            float nt = Mathf.Repeat(st.normalizedTime, 1f);

            // Deteksi tebasan baru: state ganti, atau animasi balik ke awal (combo berulang, misal slash1 -> slash1)
            if (st.shortNameHash != _lastStateHash || nt + 0.05f < _prevNormalized)
            {
                _swungThisSwing = false;
                _hitThisSwing.Clear();
            }

            _lastStateHash = st.shortNameHash;
            _prevNormalized = nt;

            if (!_swungThisSwing && nt >= windowStart)
            {
                _swungThisSwing = true;
                DoHit();
            }
        }

        private void DoHit()
        {
            Vector3 origin = transform.position
                             + Vector3.up * heightOffset
                             + transform.forward * (reach * 0.5f);

            Collider[] hits = Physics.OverlapSphere(origin, radius, hitLayers, QueryTriggerInteraction.Ignore);

            if (debugLogs && hits.Length > 0)
                Debug.Log("[COMBAT] Hero menebas, " + hits.Length + " collider kena area.");

            foreach (Collider c in hits)
            {
                if (c == null) continue;

                IDamageable target = c.GetComponentInParent<IDamageable>();
                if (target == null) continue;
                if (_selfHealth != null && target == (IDamageable)_selfHealth) continue;  // jangan mukul diri sendiri
                if (!target.IsAlive) continue;
                if (_hitThisSwing.Contains(target)) continue;  // 1 tebasan = 1 damage per target

                _hitThisSwing.Add(target);

                Vector3 dir = (c.transform.position - transform.position);
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;

                Vector3 point = c.ClosestPoint(origin);

                target.TakeDamage(new DamageInfo(damage, point, dir.normalized, gameObject, "HeroSword"));

                if (debugLogs)
                    Debug.Log("[COMBAT] Hero HIT -> " + c.transform.root.name);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.35f);
            Vector3 origin = transform.position + Vector3.up * heightOffset + transform.forward * (reach * 0.5f);
            Gizmos.DrawSphere(origin, radius);
        }
    }
}
