using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// SUARA LANGKAH KAKI (3D positional) -- dua mode:
    ///
    /// 1. MODE SATU LANGKAH (useLoopClip = false, default untuk monster)
    ///    Berbasis JARAK: tiap kali karakter sudah berpindah sejauh strideLength
    ///    meter di tanah, satu clip langkah dibunyikan. Clip harus potongan SATU
    ///    langkah pendek.
    ///
    /// 2. MODE LOOP (useLoopClip = true, dipakai hero dengan Running-2.wav)
    ///    Cocok untuk file rekaman langkah yang PANJANG (mis. 6 detik). Clip
    ///    diputar berulang selama karakter bergerak di tanah, lalu di-fade-out
    ///    begitu berhenti. Jadi tidak ada bunyi "satu langkah 6 detik".
    ///
    /// Dipakai di HERO dan di MONSTER (tinggal beda isi clip, volume, dan pitch).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FootstepSfx : MonoBehaviour
    {
        [Header("Clip Langkah")]
        [Tooltip("Mode satu langkah: potongan SATU langkah pendek. Mode loop: rekaman jalan/lari penuh.")]
        public AudioClip[] stepClips;

        [Header("Mode Loop (untuk clip panjang)")]
        [Tooltip("ON = clip diputar berulang selama karakter bergerak (cocok untuk Running-2.wav).")]
        public bool useLoopClip = false;

        [Tooltip("Kecepatan fade volume loop (per detik). 6 = halus, 20 = langsung.")]
        public float loopFadeSpeed = 7f;

        [Tooltip("Volume saat karakter bergerak penuh.")]
        [Range(0f, 1f)] public float loopVolume = 0.55f;

        [Tooltip("Kecepatan minimum (m/detik) supaya loop berbunyi.")]
        public float loopMinSpeed = 0.6f;

        [Tooltip("Jendela waktu (detik) untuk menghaluskan kecepatan. 0.12 = responsif tapi tidak berkedip.")]
        public float speedWindow = 0.12f;

        [Tooltip("Pitch dasar untuk sumber suara loop.")]
        [Range(0.3f, 2f)] public float loopPitch = 1f;

        [Header("Mode Satu Langkah")]
        [Tooltip("Jarak (meter) per satu langkah. Makin besar = langkah makin jarang.")]
        public float strideLength = 2.0f;

        [Tooltip("Kecepatan minimum (m/detik) supaya langkah dihitung. Di bawah ini dianggap diam.")]
        public float minSpeed = 0.5f;

        [Tooltip("Harus menyentuh tanah dulu baru berbunyi (biar nggak ada suara saat lompat).")]
        public bool requireGrounded = true;

        [Tooltip("Layer yang dianggap tanah.")]
        public LayerMask groundLayers = ~0;

        [Tooltip("Panjang raycast ke bawah buat cek tanah (meter).")]
        public float groundCheckDistance = 0.45f;

        [Header("Suara")]
        [Range(0f, 1f)] public float volume = 0.55f;

        [Tooltip("Geser pitch acak tiap langkah, 0.08 = +/-8%.")]
        [Range(0f, 0.4f)] public float pitchJitter = 0.08f;

        [Tooltip("Pitch dasar. Monster berat: 0.7 - 0.85. Hero: 1.0.")]
        [Range(0.3f, 2f)] public float basePitch = 1f;

        [Tooltip("Tinggi sumber suara dari pivot karakter (meter).")]
        public float heightOffset = 0.15f;

        [Header("3D (Posisional)")]
        [Tooltip("Jarak minimum: di dalam radius ini volumenya penuh.")]
        public float minDistance = 2.5f;

        [Tooltip("Jarak maksimum: di luar ini sudah tidak terdengar.")]
        public float maxDistance = 22f;

        [Header("Debug")]
        public bool debugLogs = false;

        [Tooltip("Jumlah langkah yang sudah dibunyikan (buat cek di Inspector saat Play).")]
        public int debugStepCount;

        [Tooltip("Kecepatan terhalus saat ini (m/detik).")]
        public float debugSpeed;

        [Tooltip("Volume loop saat ini (0 = senyap).")]
        public float debugLoopVolume;

        private AudioSource _src;
        private AudioSource _loopSrc;
        private Health _health;
        private Vector3 _lastPos;
        private float _distanceAccum;

        // Kecepatan yang sudah dihaluskan (lihat Update()).
        private float _speed;
        private float _speedAccum;
        private float _speedTime;

        /// <summary>True kalau loop langkah sedang terdengar.</summary>
        public bool IsLoopPlaying { get { return _loopSrc != null && _loopSrc.volume > 0.001f; } }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _src = CombatSfx.EnsureSource(gameObject, "SFX_Footstep", heightOffset, minDistance, maxDistance, 1f);
            _lastPos = transform.position;

            if (useLoopClip) BuildLoopSource();
        }

        private void OnEnable()
        {
            _lastPos = transform.position;
            _distanceAccum = 0f;
            _speed = 0f;
            _speedAccum = 0f;
            _speedTime = 0f;
            if (useLoopClip && _loopSrc == null) BuildLoopSource();
        }

        private void OnDisable()
        {
            if (_loopSrc != null)
            {
                _loopSrc.volume = 0f;
                if (_loopSrc.isPlaying) _loopSrc.Pause();
            }
        }

        private void BuildLoopSource()
        {
            AudioClip clip = CombatSfx.Pick(stepClips);
            if (clip == null) return;

            Transform child = transform.Find("SFX_FootstepLoop");
            if (child == null)
            {
                GameObject go = new GameObject("SFX_FootstepLoop");
                go.transform.SetParent(transform, false);
                child = go.transform;
            }
            child.localPosition = new Vector3(0f, heightOffset, 0f);

            _loopSrc = child.GetComponent<AudioSource>();
            if (_loopSrc == null) _loopSrc = child.gameObject.AddComponent<AudioSource>();

            _loopSrc.clip = clip;
            _loopSrc.loop = true;
            _loopSrc.playOnAwake = false;
            _loopSrc.spatialBlend = 1f;
            _loopSrc.rolloffMode = AudioRolloffMode.Linear;
            _loopSrc.minDistance = Mathf.Max(0.1f, minDistance);
            _loopSrc.maxDistance = Mathf.Max(_loopSrc.minDistance + 0.1f, maxDistance);
            _loopSrc.dopplerLevel = 0f;
            _loopSrc.spread = 0f;
            _loopSrc.pitch = Mathf.Clamp(loopPitch, 0.3f, 2f);
            _loopSrc.volume = 0f;
            _loopSrc.Stop();
        }

        private void Update()
        {
            Vector3 pos = transform.position;
            Vector3 delta = pos - _lastPos;
            _lastPos = pos;

            // hanya gerak horizontal yang dihitung (naik-turun / jatuh bukan langkah)
            delta.y = 0f;
            float moved = delta.magnitude;

            // Kecepatan dihaluskan lewat jendela waktu.
            //
            // PENTING: hero digerakkan lewat Rigidbody.MovePosition() di FixedUpdate,
            // jadi di sebagian besar frame Update perpindahannya NOL (physics cuma
            // jalan 50x/detik, Update bisa 150x/detik). Kalau kecepatan dihitung
            // per frame, nilainya berkedip 0 <-> tinggi, target volume loop ikut
            // berkedip, dan fade-nya saling meniadakan -> suara langkah hilang.
            // Dengan jendela waktu, kecepatan jadi angka stabil.
            _speedAccum += moved;
            _speedTime += Time.deltaTime;
            if (_speedTime >= Mathf.Max(0.02f, speedWindow))
            {
                _speed = _speedAccum / _speedTime;
                _speedAccum = 0f;
                _speedTime = 0f;
            }

            bool dead = _health != null && _health.IsDead;
            debugSpeed = _speed;

            if (useLoopClip)
            {
                UpdateLoop(dead);
                return;
            }

            if (dead)
            {
                _distanceAccum = 0f;
                return;
            }

            if (moved <= 0.0001f) return;

            // terlalu pelan (geser dikit / dorongan) -> bukan langkah
            if (_speed < minSpeed)
            {
                _distanceAccum = 0f;
                return;
            }

            if (requireGrounded && !IsGrounded())
            {
                _distanceAccum = 0f;
                return;
            }

            _distanceAccum += moved;

            if (_distanceAccum >= Mathf.Max(0.1f, strideLength))
            {
                _distanceAccum = 0f;
                PlayStep();
            }
        }

        private void UpdateLoop(bool dead)
        {
            if (_loopSrc == null) return;

            bool grounded = !requireGrounded || IsGrounded();
            bool shouldPlay = !dead && _speed >= loopMinSpeed && grounded;

            float target = shouldPlay ? Mathf.Clamp01(loopVolume) : 0f;
            _loopSrc.volume = Mathf.MoveTowards(_loopSrc.volume, target, Mathf.Max(0.5f, loopFadeSpeed) * Time.deltaTime);
            debugLoopVolume = _loopSrc.volume;

            if (_loopSrc.volume > 0.001f)
            {
                if (!_loopSrc.isPlaying) _loopSrc.Play();
            }
            else if (_loopSrc.isPlaying)
            {
                _loopSrc.Pause();
            }
        }

        private bool IsGrounded()
        {
            Vector3 origin = transform.position + Vector3.up * 0.15f;
            return Physics.Raycast(origin, Vector3.down, groundCheckDistance, groundLayers, QueryTriggerInteraction.Ignore);
        }

        private void PlayStep()
        {
            AudioClip clip = CombatSfx.Pick(stepClips);
            if (clip == null) return;

            if (_src == null)
                _src = CombatSfx.EnsureSource(gameObject, "SFX_Footstep", heightOffset, minDistance, maxDistance, 1f);

            float jitter = Mathf.Max(0f, pitchJitter);
            _src.pitch = Mathf.Max(0.2f, basePitch * (1f + Random.Range(-jitter, jitter)));
            _src.PlayOneShot(clip, Mathf.Clamp01(volume));
            debugStepCount++;

            if (debugLogs) Debug.Log("[SFX] " + name + " langkah (" + clip.name + ")");
        }
    }
}
