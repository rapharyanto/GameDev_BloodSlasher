using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Percikan darah yang dipasang di prefab BloodSplatter.
    /// Begitu prefab di-instantiate, dia langsung menyemburkan partikel
    /// lalu menghapus dirinya sendiri.
    ///
    /// Prefab-nya dibuat otomatis oleh menu
    /// Tools > Enemy Player Combat > 2. Setup HUD + Dash + Blood FX
    /// </summary>
    public class BloodSplatter : MonoBehaviour
    {
        [Header("Particle (diisi otomatis oleh setup)")]
        [Tooltip("Partikel tetesan darah (mesh sphere kecil).")]
        public ParticleSystem droplets;

        [Tooltip("Partikel kabut/percikan halus (billboard).")]
        public ParticleSystem mist;

        [Header("Jumlah")]
        public int dropletCount = 16;
        public int mistCount = 8;

        [Header("Umur")]
        [Tooltip("Prefab dihapus setelah sekian detik.")]
        public float lifeTime = 2.5f;

        /// <summary>Total percikan yang pernah di-spawn (dipakai buat validasi/statistik).</summary>
        public static int TotalSpawned { get; private set; }

        /// <summary>Instance terakhir yang di-spawn (buat debug/validasi).</summary>
        public static BloodSplatter LastSpawned { get; private set; }

        private void Awake()
        {
            TotalSpawned++;
            LastSpawned = this;
        }

        private void Start()
        {
            if (droplets != null)
            {
                var em = droplets.emission;
                em.enabled = false;
                droplets.Play();
                droplets.Emit(dropletCount);
            }

            if (mist != null)
            {
                var em = mist.emission;
                em.enabled = false;
                mist.Play();
                mist.Emit(mistCount);
            }

            Destroy(gameObject, lifeTime);
        }

        /// <summary>
        /// Spawn percikan darah di sebuah titik.
        /// Arah semburan mengikuti 'hitDirection' (arah dorongan dari penyerang ke korban),
        /// jadi darah menyembur menjauhi arah pukulan.
        /// </summary>
        public static BloodSplatter Spawn(GameObject prefab, Vector3 position, Vector3 hitDirection, float scale = 1f)
        {
            if (prefab == null) return null;

            Vector3 dir = hitDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            // semburan mengikuti arah pukulan (dari penyerang ke korban):
            // sumbu Z prefab = arah kerucut partikel
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            GameObject go = Instantiate(prefab, position, rot);
            go.transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);

            return go.GetComponent<BloodSplatter>();
        }
    }
}
