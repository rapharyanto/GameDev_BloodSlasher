using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// MEMPERBAIKI HERO YANG NGAMBANG SAAT MATI.
    ///
    /// Masalah aslinya:
    ///  - Klip Fire_Death menurunkan pinggul lewat ROOT MOTION (RootT.y turun ~0.75 m).
    ///  - HeroDeath memanggil Rigidbody.FreezeAll, jadi root motion itu DIBUANG.
    ///    Akibatnya badan tetap di ketinggian berdiri sementara pose-nya sudah
    ///    ambruk -> kelihatan melayang di udara.
    ///  - Kalau root motion dibiarkan jalan (tanpa FreezeAll), badannya justru
    ///    TENGGELAM ~0.62 m ke dalam tanah, karena pivot karakter ada di kaki
    ///    sedangkan kurva root-nya dihitung dari pinggul.
    ///
    /// Solusi di script ini (dua langkah):
    ///  1. Saat mati, Rigidbody dijadikan KINEMATIC (bukan FreezeAll) supaya
    ///     root motion animasi boleh jalan dan pose jatuhnya utuh.
    ///  2. Tiap frame setelah animasi selesai dievaluasi, badan "ditempel" ke
    ///     tanah: titik terendah dari mesh badan diukur, lalu transform digeser
    ///     naik/turun supaya titik itu persis menyentuh permukaan tanah.
    ///
    /// Jadi badan boleh dianimasikan sesuka hati -- hasil akhirnya selalu
    /// rebah pas di tanah, tidak melayang dan tidak tenggelam.
    ///
    /// CATATAN: penukaran collider (Capsule OFF -> Box ON) sekarang diurus oleh
    /// HeroDeath. Kalau HeroDeath ada di GameObject ini, opsi swap di sini
    /// otomatis dimatikan supaya tidak dobel.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [DefaultExecutionOrder(100)]
    public class HeroDeathSettle : MonoBehaviour
    {
        [Header("Aktif")]
        public bool enableFix = true;

        [Header("Deteksi Tanah")]
        [Tooltip("Layer yang dianggap tanah.")]
        public LayerMask groundLayers = ~0;

        [Tooltip("Raycast dimulai dari setinggi ini di atas pivot (meter).")]
        public float rayStartHeight = 2f;

        [Tooltip("Panjang raycast ke bawah (meter).")]
        public float rayDistance = 8f;

        [Tooltip("Kalau raycast meleset, pakai ketinggian tanah cadangan ini (Y dunia).")]
        public float fallbackGroundY = -0.475f;

        [Header("Penempelan Ke Tanah")]
        [Tooltip("Hanya hitung mesh badan (SkinnedMeshRenderer), bukan pedang/trail.")]
        public bool useBodyMeshOnly = true;

        [Tooltip("Jeda sebelum penempelan mulai (detik), biar animasi sempat mulai jatuh.")]
        public float settleGrace = 0.1f;

        [Tooltip("Batas koreksi maksimum per frame (meter). Kecil = halus, besar = nempel langsung.")]
        public float maxLiftPerFrame = 0.25f;

        [Tooltip("Kalau selisih ke tanah lebih besar dari ini (meter), koreksi dilewati. Pengaman biar badan nggak terbang kalau pengukuran salah.")]
        public float maxCorrectionRange = 3f;

        [Tooltip("Toleransi dianggap sudah menempel (meter).")]
        public float contactTolerance = 0.02f;

        [Header("Collider Mayat (fallback)")]
        [Tooltip("Hanya dipakai kalau TIDAK ada komponen HeroDeath. Kalau HeroDeath ada, collider diurus di sana.")]
        public bool swapColliderWhenDead = false;

        [Tooltip("Ukuran box mayat (lebar, tinggi, panjang) dalam meter.")]
        public Vector3 corpseBoxSize = new Vector3(0.75f, 0.45f, 1.7f);

        [Tooltip("Tinggi titik tengah box mayat dari pivot.")]
        public float corpseBoxHeight = 0.22f;

        [Header("Suara")]
        [Tooltip("Bunyi badan menghantam tanah saat rebah.")]
        public AudioClip landClip;

        [Range(0f, 1f)] public float landVolume = 0.8f;

        [Header("Debug")]
        public bool debugLogs = true;

        private Health _health;
        private Rigidbody _rb;
        private Animator _animator;
        private CapsuleCollider _standingCapsule;
        private BoxCollider _corpseBox;
        private AudioSource _src;

        // Dipakai untuk mengukur badan dengan jujur (lihat LowestBakedVertexY).
        private Mesh _bakeMesh;
        private readonly System.Collections.Generic.List<Vector3> _vertBuf =
            new System.Collections.Generic.List<Vector3>(16384);

        private bool _dead;
        private bool _landed;
        private float _deadAt;

        private bool _captured;
        private Vector3 _originalPosition;
        private Quaternion _originalRotation;
        private RigidbodyConstraints _originalConstraints;
        private bool _originalKinematic;
        private bool _originalGravity;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _rb = GetComponent<Rigidbody>();
            _animator = GetComponent<Animator>();
            _standingCapsule = GetComponent<CapsuleCollider>();
            _src = CombatSfx.EnsureSource(gameObject, "SFX_BodyFall", 0.6f, 3f, 25f, landVolume);

            // Kalau HeroDeath sudah mengurus collider, jangan dobel di sini.
            if (GetComponent<HeroDeath>() != null) swapColliderWhenDead = false;

            CaptureOriginals();
        }

        private void OnEnable()
        {
            if (_health == null) _health = GetComponent<Health>();
            if (_health != null) _health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
        }

        private void CaptureOriginals()
        {
            if (_rb == null || _captured) return;
            _originalPosition = transform.position;
            _originalRotation = transform.rotation;
            _originalConstraints = _rb.constraints;
            _originalKinematic = _rb.isKinematic;
            _originalGravity = _rb.useGravity;
            _captured = true;
        }

        // ------------------------------------------------------------ mulai mati

        private void OnDied()
        {
            if (!enableFix) return;

            CaptureOriginals();

            _dead = true;
            _landed = false;
            _deadAt = Time.time;

            // 1. Jangan FreezeAll -- biarkan root motion Fire_Death jalan.
            //    Kinematic = fisika tidak melawan animasi.
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.constraints = RigidbodyConstraints.None;
                _rb.useGravity = false;
                _rb.isKinematic = true;
            }

            // 2. Fallback: capsule berdiri diganti box rebah (kalau HeroDeath tidak ada)
            if (swapColliderWhenDead)
            {
                if (_standingCapsule != null) _standingCapsule.enabled = false;

                if (_corpseBox == null)
                {
                    // Pakai BoxCollider yang sudah ada dulu, baru bikin kalau belum ada.
                    _corpseBox = GetComponent<BoxCollider>();
                    if (_corpseBox == null)
                    {
                        _corpseBox = gameObject.AddComponent<BoxCollider>();
                        _corpseBox.isTrigger = false;
                    }
                }
                _corpseBox.size = corpseBoxSize;
                _corpseBox.center = new Vector3(0f, corpseBoxHeight, 0f);
                _corpseBox.enabled = true;
            }

            if (debugLogs)
                Debug.Log("[DEATH] " + name + " mulai rebah: root motion dibiarkan, badan akan ditempel ke tanah.");
        }

        // ------------------------------------------------------------ tiap frame

        private void Update()
        {
            if (!_dead) return;

            // Health di-revive oleh siapa pun -> balikin semuanya
            if (_health != null && !_health.IsDead) EndDeath();
        }

        private void LateUpdate()
        {
            if (!_dead || !enableFix) return;
            if (Time.time - _deadAt < settleGrace) return;

            // Jaga-jaga kalau ada script lain yang men-FreezeAll / mematikan kinematic
            if (_rb != null)
            {
                if (_rb.constraints != RigidbodyConstraints.None)
                    _rb.constraints = RigidbodyConstraints.None;
                if (!_rb.isKinematic)
                    _rb.isKinematic = true;
            }

            float groundY = FindGroundY();
            if (float.IsNaN(groundY)) return;

            float lowestY = FindLowestPointY();
            if (float.IsNaN(lowestY)) return;

            float gap = lowestY - groundY;   // > 0 = melayang, < 0 = tenggelam

            // pengaman: kalau angkanya ngawur (badan kejauhan dari tanah), jangan digeser.
            if (Mathf.Abs(gap) > Mathf.Max(0.1f, maxCorrectionRange)) return;

            if (Mathf.Abs(gap) > contactTolerance)
            {
                float lift = Mathf.Clamp(-gap, -maxLiftPerFrame, maxLiftPerFrame);
                Vector3 p = transform.position;
                p.y += lift;
                transform.position = p;
            }
            else if (!_landed)
            {
                _landed = true;
                PlayLandSound();
                if (debugLogs) Debug.Log("[DEATH] " + name + " sudah rebah di tanah (gap " + gap.ToString("F3") + " m).");
            }
        }

        private void PlayLandSound()
        {
            if (landClip == null) return;
            if (_src == null)
                _src = CombatSfx.EnsureSource(gameObject, "SFX_BodyFall", 0.6f, 3f, 25f, landVolume);
            CombatSfx.Play(_src, landClip, landVolume, 0.06f);
        }

        // ------------------------------------------------------------ ukur

        private float FindGroundY()
        {
            Vector3 origin = transform.position + Vector3.up * Mathf.Max(0.5f, rayStartHeight);

            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, rayDistance, groundLayers, QueryTriggerInteraction.Ignore);

            float best = float.NaN;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                if (c.transform.root == transform.root) continue;   // punya sendiri? lewati

                float y = hits[i].point.y;
                if (y > transform.position.y + 0.1f) continue;      // cuma permukaan di bawah pivot

                if (float.IsNaN(best) || y > best) best = y;
            }

            if (float.IsNaN(best)) return fallbackGroundY;
            return best;
        }

        /// <summary>Titik Y terendah dari badan karakter di dunia.</summary>
        private float FindLowestPointY()
        {
            float lowest = float.MaxValue;

            // PENTING: SkinnedMeshRenderer.bounds TIDAK mengikuti pose animasi.
            // Itu cuma bounding box statis dari mesh asli yang digeser oleh transform.
            // Jadi ketika hero "meleleh"/ambruk lewat TULANG (bukan root motion),
            // bounds-nya tetap di ketinggian berdiri, script ini mengira badannya
            // sudah menyentuh tanah (gap ~0), dan hero pun melayang ~0.4 m.
            //
            // Solusinya: panggang dulu pose saat ini ke mesh (BakeMesh), baru ukur
            // vertex aslinya. Ini satu-satunya angka yang jujur soal posisi badan.
            if (useBodyMeshOnly)
            {
                SkinnedMeshRenderer body = PickBodyRenderer();
                if (body != null)
                {
                    float baked = LowestBakedVertexY(body);
                    if (!float.IsNaN(baked)) lowest = baked;
                }
            }

            if (lowest == float.MaxValue)
            {
                SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skins.Length; i++)
                {
                    SkinnedMeshRenderer smr = skins[i];
                    if (smr == null || !smr.enabled) continue;
                    if (smr.sharedMesh == null || !smr.gameObject.activeInHierarchy) continue;

                    float baked = LowestBakedVertexY(smr);
                    if (!float.IsNaN(baked) && baked < lowest) lowest = baked;
                }
            }

            if (lowest == float.MaxValue)
            {
                Renderer[] all = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Renderer r = all[i];
                    if (r == null || !r.enabled) continue;
                    if (r is TrailRenderer || r is LineRenderer) continue;
                    Bounds b = r.bounds;
                    if (b.size.sqrMagnitude < 0.000001f) continue;
                    if (b.min.y < lowest) lowest = b.min.y;
                }
            }

            return lowest == float.MaxValue ? float.NaN : lowest;
        }

        /// <summary>
        /// Renderer badan = SkinnedMeshRenderer dengan bounds terbesar.
        /// Dipakai supaya pedang/trail yang ikut beranimasi tidak dianggap bagian badan.
        /// </summary>
        private SkinnedMeshRenderer PickBodyRenderer()
        {
            SkinnedMeshRenderer best = null;
            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer smr = skins[i];
                if (smr == null || !smr.enabled) continue;
                if (smr.sharedMesh == null || !smr.gameObject.activeInHierarchy) continue;
                if (best == null || smr.bounds.size.sqrMagnitude > best.bounds.size.sqrMagnitude) best = smr;
            }
            return best;
        }

        /// <summary>Y terendah dari vertex mesh SETELAH pose animasi dipanggang (meter dunia).</summary>
        private float LowestBakedVertexY(SkinnedMeshRenderer smr)
        {
            if (_bakeMesh == null) _bakeMesh = new Mesh { name = "DeathSettleBake" };

            try
            {
                smr.BakeMesh(_bakeMesh, true);
            }
            catch (System.Exception)
            {
                return float.NaN;
            }

            // GetVertices(List) dipakai supaya tidak bikin array baru tiap frame (hemat GC).
            _bakeMesh.GetVertices(_vertBuf);
            if (_vertBuf.Count == 0) return float.NaN;

            Transform t = smr.transform;
            float lowest = float.MaxValue;
            for (int i = 0; i < _vertBuf.Count; i++)
            {
                float y = t.TransformPoint(_vertBuf[i]).y;
                if (y < lowest) lowest = y;
            }
            return lowest == float.MaxValue ? float.NaN : lowest;
        }

        // ------------------------------------------------------------ bangkit

        private void EndDeath()
        {
            _dead = false;
            _landed = false;

            if (swapColliderWhenDead)
            {
                if (_corpseBox != null) _corpseBox.enabled = false;
                if (_standingCapsule != null) _standingCapsule.enabled = true;
            }

            if (_rb != null && _captured)
            {
                transform.position = _originalPosition;
                transform.rotation = _originalRotation;
                _rb.isKinematic = _originalKinematic;
                _rb.useGravity = _originalGravity;
                _rb.constraints = _originalConstraints;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            if (debugLogs) Debug.Log("[DEATH] " + name + " bangkit: posisi & collider dikembalikan.");
        }
    }
}
