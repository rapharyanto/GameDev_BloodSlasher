using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// SUARA DASH / DODGE milik HERO.
    ///
    /// Dipicu oleh ANIMASI, bukan oleh tombol: tiap kali Animator masuk ke state
    /// dash (default "Hero_Dash"), satu clip whoosh dibunyikan. Jadi kalau dash
    /// sedang cooldown dan animasinya tidak diputar, suaranya juga tidak keluar.
    ///
    /// Tidak mengubah HeroDash maupun MID_Player.
    /// </summary>
    public class HeroDashSfx : MonoBehaviour
    {
        [Header("Clip Dash")]
        [Tooltip("Boleh 1 clip, atau beberapa buat variasi.")]
        public AudioClip[] dashClips;

        [Header("Animasi")]
        [Tooltip("Nama state Animator untuk dash (case-sensitive).")]
        public string dashStateName = "Hero_Dash";

        [Tooltip("Kapan suara berbunyi di dalam animasi (0 = awal, 1 = akhir).")]
        [Range(0f, 0.9f)] public float playAtNormalizedTime = 0f;

        [Tooltip("Jeda minimum antar suara (detik).")]
        public float minInterval = 0.2f;

        [Header("Suara")]
        [Range(0f, 1f)] public float volume = 0.8f;

        [Range(0f, 0.4f)] public float pitchJitter = 0.06f;

        [Header("3D (Posisional)")]
        public float heightOffset = 1f;
        public float minDistance = 3f;
        public float maxDistance = 22f;

        [Header("Debug")]
        public bool debugLogs = false;

        private AudioSource _src;
        private Animator _animator;
        private int _dashHash;
        private int _lastStateHash;
        private bool _playedThisDash;
        private float _lastPlayTime = -999f;

        /// <summary>Jumlah dash yang sudah dibunyikan (buat debug / validasi).</summary>
        public int DashCount { get; private set; }

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _dashHash = Animator.StringToHash(dashStateName);
            _src = CombatSfx.EnsureSource(gameObject, "SFX_Dash", heightOffset, minDistance, maxDistance, 1f);

            if (_animator == null)
                Debug.LogWarning("[SFX] HeroDashSfx butuh komponen Animator di GameObject yang sama.");
        }

        private void LateUpdate()
        {
            if (_animator == null) return;

            AnimatorStateInfo st = _animator.GetCurrentAnimatorStateInfo(0);

            if (st.shortNameHash != _dashHash)
            {
                _lastStateHash = 0;
                _playedThisDash = false;
                return;
            }

            float nt = Mathf.Repeat(st.normalizedTime, 1f);

            if (st.shortNameHash != _lastStateHash) _playedThisDash = false;
            _lastStateHash = st.shortNameHash;

            if (!_playedThisDash && nt >= playAtNormalizedTime)
            {
                _playedThisDash = true;
                PlayDash();
            }
        }

        private void PlayDash()
        {
            AudioClip clip = CombatSfx.Pick(dashClips);
            if (clip == null) return;

            if (Time.time - _lastPlayTime < minInterval) return;

            _lastPlayTime = Time.time;
            DashCount++;

            CombatSfx.Play(_src, clip, volume, pitchJitter);

            if (debugLogs) Debug.Log("[SFX] dash #" + DashCount + " (" + clip.name + ")");
        }
    }
}
