using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// SUARA DARAH / DAGING KENAI TEBASAN (3D positional).
    ///
    /// Nempel di Health. Begitu Health menerima damage (event Damaged), clip
    /// "basah" diputar dari posisi badan si korban. Dipasang di HERO dan di
    /// MONSTER, jadi dua arah kebunyi:
    ///   - hero menebas monster -> suara darah dari monster
    ///   - monster memukul hero -> suara darah dari hero
    ///
    /// Volumenya ikut besar damage: pukulan ringan = pelan, tebasan penuh = kencang.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BloodHitSfx : MonoBehaviour
    {
        [Header("Clip")]
        [Tooltip("Suara basah/darah saat kena pukul. Boleh beberapa buat variasi.")]
        public AudioClip[] bloodClips;

        [Header("Suara")]
        [Range(0f, 1f)] public float volume = 0.85f;

        [Tooltip("Damage yang dianggap 'penuh' untuk volume maksimum.")]
        public float damageForFullVolume = 25f;

        [Tooltip("Volume minimum walau damage-nya kecil (biar tetap kedengaran).")]
        [Range(0f, 1f)] public float minVolumeScale = 0.45f;

        [Tooltip("Geser pitch acak tiap hit, 0.12 = +/-12%.")]
        [Range(0f, 0.5f)] public float pitchJitter = 0.12f;

        [Tooltip("Jeda minimum antar suara (detik) supaya tidak menumpuk saat combo cepat.")]
        public float minInterval = 0.06f;

        [Header("3D (Posisional)")]
        [Tooltip("Tinggi sumber suara dari pivot karakter (meter).")]
        public float heightOffset = 1.0f;

        public float minDistance = 2.5f;
        public float maxDistance = 25f;

        [Header("Debug")]
        public bool debugLogs = false;

        private AudioSource _src;
        private Health _health;
        private float _lastPlayTime = -999f;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _src = CombatSfx.EnsureSource(gameObject, "SFX_BloodHit", heightOffset, minDistance, maxDistance, volume);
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
            if (Time.time - _lastPlayTime < minInterval) return;

            AudioClip clip = CombatSfx.Pick(bloodClips);
            if (clip == null) return;

            _lastPlayTime = Time.time;

            float t = damageForFullVolume <= 0f ? 1f : Mathf.Clamp01(info.amount / damageForFullVolume);
            float scale = Mathf.Lerp(minVolumeScale, 1f, t);

            CombatSfx.Play(_src, clip, volume * scale, pitchJitter);

            if (debugLogs)
                Debug.Log("[SFX] darah di " + name + " (" + clip.name + ", dmg " + info.amount.ToString("F0") + ")");
        }
    }
}
