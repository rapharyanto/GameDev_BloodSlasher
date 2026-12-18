using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Pembuat damage milik HERO (pedang).
    ///
    /// PENTING: damage TIDAK lagi bergantung pada klik kiri.
    /// Script ini cuma "nebeng" baca state Animator. Damage baru keluar kalau:
    ///   1. Animator benar-benar sedang memutar salah satu state tebasan (slash1..slash9),
    ///   2. animasi sudah sampai titik <see cref="windowStart"/> (frame pedang menyabet),
    ///   3. state itu sudah berjalan minimal <see cref="minStateTime"/> detik
    ///      (mencegah state yang cuma "kelewat" 1 frame ikut menghasilkan damage),
    ///   4. sudah lewat <see cref="minSwingInterval"/> detik sejak tebasan terakhir
    ///      (mencegah spam klik bikin musuh mati dalam sekejap).
    ///
    /// Jadi kalau klik kiri di-spam tapi combo-nya belum jalan, musuh TIDAK kena
    /// damage tambahan. Satu tebasan = satu kali damage per target.
    /// </summary>
    [RequireComponent(typeof(Collider))]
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
        public float damage = 12f;

        [Header("Timing (normalized time animasi)")]
        [Tooltip("Kapan damage mulai aktif, 0 = awal animasi, 1 = akhir animasi.")]
        [Range(0f, 1f)] public float windowStart = 0.25f;

        [Header("Pengaman Anti-Spam")]
        [Tooltip("Jeda minimum antar tebasan yang menghasilkan damage (detik). " +
                 "Menaikkan nilai ini membuat combo terasa lebih 'berat' dan musuh tidak mati sekejap.")]
        public float minSwingInterval = 0.3f;

        [Tooltip("State tebasan harus sudah berjalan selama ini (detik) sebelum boleh damage. " +
                 "Mencegah state yang cuma lewat 1 frame ikut menghitung.")]
        public float minStateTime = 0.06f;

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
        private float _stateEnterTime;
        private bool _swungThisSwing;
        private float _lastHitTime = -999f;

        /// <summary>Jumlah tebasan yang benar-benar menghasilkan damage (buat debug / validasi).</summary>
        public int SwingCount { get; private set; }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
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

            // Deteksi tebasan baru: state ganti, atau animasi balik ke awal (combo berulang)
            bool newSwing = st.shortNameHash != _lastStateHash || nt + 0.05f < _prevNormalized;
            if (newSwing)
            {
                _swungThisSwing = false;
                _hitThisSwing.Clear();
                _stateEnterTime = Time.time;
            }

            _lastStateHash = st.shortNameHash;
            _prevNormalized = nt;

            if (_swungThisSwing) return;

            // 1. animasi harus sudah masuk frame sabetan
            if (nt < windowStart) return;

            // 2. state harus sudah "hidup" cukup lama (bukan state yang kelewat 1 frame)
            if (Time.time - _stateEnterTime < minStateTime) return;

            // 3. pengaman anti-spam: satu tebasan per minSwingInterval
            if (Time.time - _lastHitTime < minSwingInterval) return;

            _swungThisSwing = true;
            DoHit();
        }

        private void DoHit()
        {
            _lastHitTime = Time.time;
            SwingCount++;

            Vector3 origin = transform.position
                             + Vector3.up * heightOffset
                             + transform.forward * (reach * 0.5f);

            Collider[] hits = Physics.OverlapSphere(origin, radius, hitLayers, QueryTriggerInteraction.Ignore);

            int hitCount = 0;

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
                hitCount++;

                if (debugLogs)
                    Debug.Log("[COMBAT] Hero tebasan #" + SwingCount + " HIT -> " + c.transform.root.name);
            }

            if (debugLogs && hitCount == 0)
                Debug.Log("[COMBAT] Hero tebasan #" + SwingCount + " (tidak ada target di area).");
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
