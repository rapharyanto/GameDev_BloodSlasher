using UnityEngine;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Pembatas wilayah main.
    ///
    /// Peta Valdris dibangun dari mesh, bukan Terrain component, jadi batasnya
    /// ditentukan dari objek yang diinjak pemain:
    ///   * "Baseplate"  -> permukaan danau/air. Pemain TIDAK boleh masuk air.
    ///   * "terrain_far_01" -> gunung jauh tanpa rumput. Dilarang didaki.
    ///   * ketinggian tanah di atas <see cref="maxGroundHeight"/> -> lereng
    ///     gunung dekat spawn, juga dilarang.
    ///   * jarak mendatar dari pusat desa di atas <see cref="maxRadius"/>.
    ///
    /// Cara kerja: posisi terakhir yang sah diingat. Begitu pemain melangkah ke
    /// area terlarang, dia dikembalikan ke posisi sah terakhir (bukan dinding
    /// tak terlihat yang bisa ditembus), lalu diberi tahu sekali.
    /// </summary>
    public class MissionBounds : MonoBehaviour
    {
        [Tooltip("Pusat wilayah yang boleh dijelajahi (tengah desa).")]
        public Vector3 center = new Vector3(-20f, 0f, 0f);

        [Tooltip("Radius maksimum dari pusat (meter).")]
        public float maxRadius = 120f;

        [Tooltip("Ketinggian tanah maksimum yang boleh diinjak (meter). Di atas ini = lereng gunung.")]
        public float maxGroundHeight = 11.5f;

        [Tooltip("Nama collider air (dicocokkan huruf kecil, 'contains').")]
        public string[] waterNames = { "baseplate", "water", "lake", "river", "sea" };

        [Tooltip("Nama collider gunung terlarang ('starts with').")]
        public string[] mountainNames = { "terrain_far" };

        [Tooltip("Jarak aman dari air: pemain dipaksa mundur kalau lebih dekat dari ini (meter).")]
        public float waterMargin = 1.6f;

        private Rigidbody _rb;
        private Vector3 _lastValid;
        private bool _hasLastValid;
        private float _nextNotice;

        /// <summary>Dipanggil saat pemain menabrak batas (untuk pesan di HUD).</summary>
        public System.Action<string> onBlocked;

        /// <summary>Jumlah berapa kali batas menahan pemain (untuk pengujian).</summary>
        public int BlockedCount { get; private set; }

        public Vector3 LastValid { get { return _lastValid; } }

        public void Init(Transform player)
        {
            _rb = player.GetComponent<Rigidbody>();
            _lastValid = player.position;
            _hasLastValid = true;
        }

        private void LateUpdate()
        {
            if (_rb == null) return;
            if (_rb.isKinematic) return;                 // cutscene: jangan ganggu

            Vector3 pos = _rb.position;

            // 1. batas radius
            Vector3 flat = new Vector3(pos.x, 0f, pos.z);
            Vector3 centre = new Vector3(center.x, 0f, center.z);
            bool outOfRange = Vector3.Distance(flat, centre) > maxRadius;

            // 2. jenis permukaan di bawah pemain
            //    RaycastAll dipakai dan collider MILIK PEMAIN sendiri dilewati:
            //    kalau tidak, ray mengenai tubuh pemain sendiri dan nama
            //    "MissionPlayer" dianggap tanah biasa -> batas tidak pernah aktif.
            bool onWater = false, onMountain = false, tooHigh = false, noGround = false;

            Vector3 probe = new Vector3(pos.x, pos.y + 3.0f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(probe, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);

            float bestDist = float.MaxValue;
            Collider ground = null;
            Vector3 groundPoint = pos;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                if (c.transform == transform || c.transform.IsChildOf(transform)) continue;   // tubuh sendiri
                if (hits[i].distance >= bestDist) continue;

                bestDist = hits[i].distance;
                ground = c;
                groundPoint = hits[i].point;
            }

            if (ground == null)
            {
                noGround = true;
            }
            else
            {
                string n = ground.gameObject.name.ToLowerInvariant();

                for (int i = 0; i < waterNames.Length; i++)
                {
                    string w = waterNames[i];
                    if (!string.IsNullOrEmpty(w) && n.Contains(w)) { onWater = true; break; }
                }

                for (int i = 0; i < mountainNames.Length; i++)
                {
                    string m = mountainNames[i];
                    if (!string.IsNullOrEmpty(m) && n.StartsWith(m)) { onMountain = true; break; }
                }

                if (groundPoint.y > maxGroundHeight) tooHigh = true;
            }

            bool blocked = outOfRange || onWater || onMountain || tooHigh || noGround;

            if (!blocked)
            {
                _lastValid = pos;
                _hasLastValid = true;
                return;
            }

            if (!_hasLastValid) return;

            // kembalikan ke posisi sah terakhir (tetap di tanah)
            Vector3 back = _lastValid;

            // kalau air: mundur sedikit menjauhi air
            if (onWater)
            {
                Vector3 away = new Vector3(back.x - pos.x, 0f, back.z - pos.z);
                if (away.sqrMagnitude > 0.0001f)
                    back += away.normalized * waterMargin;
            }

            _rb.position = back;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.position = back;
            Physics.SyncTransforms();

            BlockedCount++;

            if (Time.unscaledTime >= _nextNotice)
            {
                _nextNotice = Time.unscaledTime + 4f;
                if (onBlocked != null)
                    onBlocked(onWater ? "The lake is death. Stay on dry ground."
                                      : "The mountain path is lost. Stay near the village.");
            }
        }
    }
}
