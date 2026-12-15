using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// NemPel darah otomatis: begitu Health menerima damage, spawn prefab percikan darah
    /// di titik kontak (DamageInfo.hitPoint), menyembur menjauhi arah pukulan.
    ///
    /// Dipasang di HERO dan di ENEMY (dua arah), jadi:
    ///  - hero menebas monster  -> darah nyembur di monster
    ///  - monster memukul hero  -> darah nyembur di hero
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BloodHitEffect : MonoBehaviour
    {
        [Header("Prefab")]
        [Tooltip("Prefab BloodSplatter. Kalau kosong, cari otomatis di Resources/Combat/BloodSplatter.")]
        public GameObject bloodPrefab;

        [Header("Skala")]
        [Tooltip("Ukuran percikan per 10 poin damage (1 = default).")]
        public float scalePer10Damage = 1f;
        public float minScale = 0.6f;
        public float maxScale = 1.6f;

        [Tooltip("Tinggi tambahan biar percikan muncul di badan, bukan di kaki.")]
        public float heightOffset = 0f;

        [Header("Debug")]
        public bool debugLogs = false;

        private Health _health;

        private void Awake()
        {
            _health = GetComponent<Health>();

            if (bloodPrefab == null)
                bloodPrefab = Resources.Load<GameObject>("Combat/BloodSplatter");
        }

        private void OnEnable()
        {
            if (_health == null) _health = GetComponent<Health>();
            if (_health != null) _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (bloodPrefab == null)
            {
                if (debugLogs) Debug.LogWarning("[BLOOD] prefab percikan darah belum ada di " + name);
                return;
            }

            Vector3 pos = info.hitPoint + Vector3.up * heightOffset;

            // kalau hitPoint kosong (0,0,0), pakai posisi badan
            if (info.hitPoint.sqrMagnitude < 0.0001f)
                pos = transform.position + Vector3.up * 1f;

            float scale = Mathf.Clamp(info.amount / 10f * scalePer10Damage, minScale, maxScale);

            BloodSplatter.Spawn(bloodPrefab, pos, info.hitDirection, scale);

            if (debugLogs)
                Debug.Log("[BLOOD] percikan di " + pos + " (damage " + info.amount + ", scale " + scale.ToString("F2") + ")");
        }
    }
}
