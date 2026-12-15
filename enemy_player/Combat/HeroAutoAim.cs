using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// AUTO-AIM HERO berbasis SphereCollider (isTrigger).
    ///
    /// Cara kerja:
    ///  - SphereCollider (isTrigger) di hero dipakai sebagai RADIUS DETEKSI.
    ///    Semua musuh yang masuk ke dalam sphere dicatat lewat OnTriggerEnter / OnTriggerExit.
    ///  - Saat pemain menekan Attack (klik kiri), script ini:
    ///      1. Ambil musuh TERDEKAT yang ada DI DALAM sphere,
    ///      2. Putar hero supaya menghadap musuh itu (hanya sumbu Y / horizontal),
    ///      3. Kalau tidak ada musuh di dalam sphere -> hero menebas ke arah semula (tidak berubah).
    ///
    /// Catatan:
    ///  - Hanya musuh DI DALAM lingkaran yang dipertimbangkan. Yang di luar diabaikan.
    ///  - Pemicu hanya saat attack, bukan tiap frame (jadi kamera/kontrol tetap bebas).
    ///  - MID_Player.cs tidak diubah sama sekali.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class HeroAutoAim : MonoBehaviour
    {
        [Header("Area Deteksi")]
        [Tooltip("Kosongkan = otomatis pakai SphereCollider (isTrigger) di GameObject ini.")]
        public SphereCollider detectionSphere;

        [Tooltip("Layer musuh yang dianggap target. Default: semua layer.")]
        public LayerMask enemyLayers = ~0;

        [Tooltip("Tag musuh. Dipakai buat nyaring target.")]
        public string enemyTag = "Enemy";

        [Tooltip("Kalau SphereCollider tidak ketemu, pakai radius cadangan ini.")]
        public float fallbackRadius = 3f;

        [Header("Putaran")]
        [Tooltip("true = langsung snap menghadap musuh (paling responsif). false = diputar halus.")]
        public bool instantSnap = true;

        [Tooltip("Kecepatan putar (derajat/detik) kalau Instant Snap dimatikan.")]
        public float turnSpeed = 900f;

        [Header("Kunci Arah Saat Attack")]
        [Tooltip("Tahan arah hadap ke musuh selama animasi tebasan, supaya tidak dibalikin oleh root motion animasi.")]
        public bool holdAimDuringAttack = true;

        [Tooltip("Berapa lama (detik) arah hadap dikunci sejak attack dimulai.")]
        public float holdDuration = 0.5f;

        [Header("Debug")]
        public bool debugLogs = true;
        public bool drawGizmos = true;

        // musuh yang saat ini berada di dalam sphere
        private readonly List<Health> _inside = new List<Health>();
        private readonly List<Health> _scratch = new List<Health>();

        private Rigidbody _rb;
        private Animator _animator;
        private Health _selfHealth;
        private int _isAttackHash;
        private int _lastAttackValue;

        private Health _currentTarget;
        private Coroutine _turnRoutine;

        private bool _hasHold;
        private float _holdUntil;
        private Quaternion _holdRotation;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _animator = GetComponent<Animator>();
            _selfHealth = GetComponent<Health>();
            _isAttackHash = Animator.StringToHash("IsAttack");

            if (detectionSphere == null)
                detectionSphere = GetComponent<SphereCollider>();

            if (detectionSphere == null)
                Debug.LogWarning("[AUTOAIM] SphereCollider tidak ditemukan di " + name + ". Pakai fallbackRadius = " + fallbackRadius);
            else if (!detectionSphere.isTrigger)
                Debug.LogWarning("[AUTOAIM] SphereCollider di " + name + " tidak isTrigger. Trigger event tetap jalan selama ada Rigidbody, tapi sebaiknya dicentang isTrigger.");
        }

        // ------------------------------------------------------------ area deteksi

        private void OnTriggerEnter(Collider other)
        {
            Health h = ResolveEnemy(other);
            if (h != null && !_inside.Contains(h)) _inside.Add(h);
        }

        private void OnTriggerExit(Collider other)
        {
            Health h = ResolveEnemy(other);
            if (h != null) _inside.Remove(h);
        }

        private Health ResolveEnemy(Collider other)
        {
            if (other == null) return null;

            Health h = other.GetComponentInParent<Health>();
            if (h == null) return null;
            if (h == _selfHealth) return null;
            if (!h.CompareTag(enemyTag)) return null;

            return h;
        }

        // ------------------------------------------------------------ pemicu attack

        private void Update()
        {
            if (_animator == null) return;

            int attackValue = _animator.GetInteger(_isAttackHash);

            // Attack baru terdeteksi kalau nilai IsAttack berubah jadi > 0
            bool newAttack = attackValue > 0 && attackValue != _lastAttackValue;
            _lastAttackValue = attackValue;

            if (newAttack) AimAtNearestEnemy();
        }

        /// <summary>
        /// Putar hero menghadap musuh terdekat yang berada di dalam sphere.
        /// Bisa dipanggil manual / dari Animation Event kalau mau.
        /// </summary>
        public void AimAtNearestEnemy()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();   // jaga-jaga kalau Awake belum jalan
            if (_rb == null) return;

            Health target = FindNearestEnemyInsideSphere();
            _currentTarget = target;

            if (target == null)
            {
                if (debugLogs) Debug.Log("[AUTOAIM] Attack ditekan, tapi tidak ada musuh di dalam radius -> tebasan lurus ke depan.");
                return;
            }

            Vector3 dir = target.transform.position - transform.position;
            dir.y = 0f;

            if (dir.sqrMagnitude < 0.0001f) return;

            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);

            if (debugLogs)
                Debug.Log("[AUTOAIM] Auto-aim ke " + target.name + " (jarak " + dir.magnitude.ToString("F2") + "m)");

            if (instantSnap)
            {
                if (_turnRoutine != null) { StopCoroutine(_turnRoutine); _turnRoutine = null; }
                _rb.rotation = look;
            }
            else
            {
                if (_turnRoutine != null) StopCoroutine(_turnRoutine);
                _turnRoutine = StartCoroutine(TurnRoutine(look));
            }

            // Kunci arah sebentar supaya root motion animasi tebasan tidak membalik hadap
            if (holdAimDuringAttack)
            {
                _holdRotation = look;
                _holdUntil = Time.time + Mathf.Max(0.05f, holdDuration);
                _hasHold = true;
            }
        }

        /// <summary>
        /// Ditulis di LateUpdate supaya menang dari root motion Animator
        /// (Animator menulis transform lebih dulu, LateUpdate jalan setelahnya).
        /// </summary>
        private void LateUpdate()
        {
            if (!_hasHold) return;

            if (Time.time >= _holdUntil || _rb == null)
            {
                _hasHold = false;
                return;
            }

            _rb.rotation = _holdRotation;
        }

        private System.Collections.IEnumerator TurnRoutine(Quaternion targetRot)
        {
            while (Quaternion.Angle(_rb.rotation, targetRot) > 1f)
            {
                _rb.rotation = Quaternion.RotateTowards(_rb.rotation, targetRot, turnSpeed * Time.deltaTime);
                yield return null;
            }

            _rb.rotation = targetRot;
            _turnRoutine = null;
        }

        // ------------------------------------------------------------ cari target

        /// <summary>
        /// Musuh terdekat yang posisinya masih di dalam sphere.
        /// Sumber utama: list trigger. Kalau list kosong (misal musuh sudah di dalam
        /// sejak awal sebelum trigger sempat jalan), fallback pakai OverlapSphere
        /// dengan geometri SphereCollider yang sama.
        /// </summary>
        public Health FindNearestEnemyInsideSphere()
        {
            Vector3 center = GetSphereCenter();
            float radius = GetSphereRadius();

            // 1. bersihkan list dari musuh mati / hancur / keluar radius
            for (int i = _inside.Count - 1; i >= 0; i--)
            {
                Health h = _inside[i];
                if (h == null || h.IsDead || !h.gameObject.activeInHierarchy || !IsInside(h.transform.position, center, radius))
                    _inside.RemoveAt(i);
            }

            // 2. kumpulkan kandidat
            _scratch.Clear();
            _scratch.AddRange(_inside);

            // 3. fallback / pengecekan ulang pakai physics query (geometri sama)
            Collider[] hits = Physics.OverlapSphere(center, radius, enemyLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                Health h = ResolveEnemy(c);
                if (h == null || h.IsDead) continue;
                if (!IsInside(h.transform.position, center, radius)) continue;
                if (!_scratch.Contains(h)) _scratch.Add(h);
            }

            // 4. ambil yang terdekat dari posisi hero
            Health best = null;
            float bestDist = float.MaxValue;
            Vector3 selfPos = transform.position;

            foreach (Health h in _scratch)
            {
                if (h == null || h.IsDead) continue;
                float d = (h.transform.position - selfPos).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = h; }
            }

            return best;
        }

        private bool IsInside(Vector3 worldPos, Vector3 center, float radius)
        {
            Vector3 a = worldPos; a.y = 0f;
            Vector3 b = center; b.y = 0f;
            return (a - b).sqrMagnitude <= radius * radius;
        }

        private Vector3 GetSphereCenter()
        {
            if (detectionSphere == null) return transform.position;
            return detectionSphere.bounds.center;
        }

        private float GetSphereRadius()
        {
            if (detectionSphere == null) return fallbackRadius;

            Vector3 e = detectionSphere.bounds.extents;
            return Mathf.Max(e.x, e.z);
        }

        // ------------------------------------------------------------ gizmo

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;

            Vector3 center = detectionSphere != null ? detectionSphere.bounds.center : transform.position;
            float radius = detectionSphere != null ? Mathf.Max(detectionSphere.bounds.extents.x, detectionSphere.bounds.extents.z) : fallbackRadius;

            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireSphere(center, radius);

            Gizmos.color = Color.cyan;
            Vector3 flatCenter = center; flatCenter.y = transform.position.y;
            Gizmos.DrawWireSphere(flatCenter, radius);

            if (Application.isPlaying && _currentTarget != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position + Vector3.up, _currentTarget.transform.position + Vector3.up);
            }
        }
    }
}
