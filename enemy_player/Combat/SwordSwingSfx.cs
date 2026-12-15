using System.Collections.Generic;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// SUARA SABETAN PEDANG milik HERO -- dipicu oleh ANIMASI, bukan oleh klik kiri.
    ///
    /// Cara kerja:
    ///  - Script ini memantau state Animator di layer 0.
    ///  - Tiap kali Animator MASUK ke salah satu state serangan (slash1..slash6),
    ///    satu suara whoosh dibunyikan. Jadi kalau klik kiri di-spam tapi animasi
    ///    tidak sampai memutar tebasan, TIDAK ada suara. Sebaliknya kalau satu
    ///    tebasan benar-benar diputar, pasti ada suaranya.
    ///  - Kalau animasi yang sama diputar ulang (combo berulang, misal slash1 -> slash1),
    ///    suara juga ikut berbunyi lagi karena normalizedTime kembali ke awal.
    ///
    /// Tidak mengubah MID_Player sama sekali.
    /// </summary>
    public class SwordSwingSfx : MonoBehaviour
    {
        [Header("Clip Sabetan")]
        [Tooltip("Boleh 1 clip (mis. SWORD_09), atau beberapa buat variasi antar tebasan.")]
        public AudioClip[] swingClips;

        [Header("Nama State Animasi Serangan")]
        [Tooltip("Harus sama persis dengan nama state di Animator (case-sensitive).")]
        public string[] attackStateNames = { "slash1", "slash2", "slash3", "slash4", "slash5", "slash6", "slash7", "slash8", "slash9" };

        [Header("Timing")]
        [Tooltip("Kapan suara berbunyi di dalam animasi. 0 = pas state mulai, 0.2 = 20% animasi.")]
        [Range(0f, 0.9f)] public float playAtNormalizedTime = 0.02f;

        [Tooltip("Jeda minimum antar suara (detik). Pengaman kalau animasi berganti sangat cepat.")]
        public float minInterval = 0.12f;

        [Header("Suara")]
        [Range(0f, 1f)] public float volume = 0.8f;

        [Tooltip("Geser pitch acak tiap sabetan, 0.08 = +/-8%.")]
        [Range(0f, 0.4f)] public float pitchJitter = 0.08f;

        [Header("3D (Posisional)")]
        public float heightOffset = 1.1f;
        public float minDistance = 3f;
        public float maxDistance = 20f;

        [Header("Debug")]
        public bool debugLogs = false;

        private AudioSource _src;
        private Animator _animator;
        private readonly HashSet<int> _attackHashes = new HashSet<int>();

        private int _lastStateHash;
        private float _prevNormalized;
        private bool _playedThisSwing;
        private float _lastPlayTime = -999f;

        /// <summary>Jumlah sabetan yang sudah dibunyikan (buat debug / validasi).</summary>
        public int SwingCount { get; private set; }

        private void Awake()
        {
            _animator = GetComponent<Animator>();

            foreach (string n in attackStateNames)
                if (!string.IsNullOrEmpty(n)) _attackHashes.Add(Animator.StringToHash(n));

            _src = CombatSfx.EnsureSource(gameObject, "SFX_SwordSwing", heightOffset, minDistance, maxDistance, 1f);

            if (_animator == null)
                Debug.LogWarning("[SFX] SwordSwingSfx butuh komponen Animator di GameObject yang sama.");
        }

        private void LateUpdate()
        {
            if (_animator == null || _attackHashes.Count == 0) return;

            AnimatorStateInfo st = _animator.GetCurrentAnimatorStateInfo(0);

            // Bukan state serangan -> reset
            if (!_attackHashes.Contains(st.shortNameHash))
            {
                _lastStateHash = 0;
                _prevNormalized = 0f;
                _playedThisSwing = false;
                return;
            }

            float nt = Mathf.Repeat(st.normalizedTime, 1f);

            // tebasan baru: ganti state, atau animasi yang sama diputar dari awal lagi
            if (st.shortNameHash != _lastStateHash || nt + 0.05f < _prevNormalized)
                _playedThisSwing = false;

            _lastStateHash = st.shortNameHash;
            _prevNormalized = nt;

            if (!_playedThisSwing && nt >= playAtNormalizedTime)
            {
                _playedThisSwing = true;
                PlaySwing();
            }
        }

        private void PlaySwing()
        {
            AudioClip clip = CombatSfx.Pick(swingClips);
            if (clip == null) return;

            if (Time.time - _lastPlayTime < minInterval) return;

            _lastPlayTime = Time.time;
            SwingCount++;

            CombatSfx.Play(_src, clip, volume, pitchJitter);

            if (debugLogs) Debug.Log("[SFX] sabetan hero #" + SwingCount + " (" + clip.name + ")");
        }

        /// <summary>Bisa dipanggil manual dari Animation Event kalau mau lebih presisi.</summary>
        public void PlaySwingManual()
        {
            _lastPlayTime = -999f;
            PlaySwing();
        }
    }
}
