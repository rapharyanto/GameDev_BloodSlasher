using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// SUARA ZOMBIE / MONSTER (3D positional, nempel di MULUT).
    ///
    /// AudioSource-nya dibuat sebagai anak dari tulang kepala/rahang monster,
    /// jadi suara benar-benar keluar dari mulut si monster dan ikut bergerak
    /// saat kepalanya menoleh. Didengar dari arah monster berada (kiri/kanan).
    ///
    /// Groan diputar acak dengan jeda acak, bukan terus-menerus, supaya dunia
    /// terasa hidup tanpa jadi bising.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class MonsterVoiceSfx : MonoBehaviour
    {
        [Header("Clip Suara")]
        [Tooltip("Suara growl/groan. Boleh beberapa buat variasi.")]
        public AudioClip[] voiceClips;

        [Header("Mulut (posisi suara)")]
        [Tooltip("Kosongkan = otomatis cari tulang kepala/rahang di bawah monster ini.")]
        public Transform mouth;

        [Tooltip("Kata kunci nama tulang yang dicari kalau Mouth kosong.")]
        public string[] mouthBoneKeywords = { "head", "jaw", "mouth", "neck" };

        [Tooltip("Geser sedikit ke depan dari tulang kepala supaya keluar dari mulut (meter).")]
        public float mouthForwardOffset = 0.18f;

        [Header("Jeda Antar Suara")]
        public float minInterval = 4.5f;
        public float maxInterval = 9f;

        [Tooltip("Jeda pertama setelah monster muncul (detik).")]
        public float firstDelay = 1.5f;

        [Header("Suara")]
        [Range(0f, 1f)] public float volume = 0.8f;

        [Tooltip("Pitch dasar. Monster besar: 0.75 - 0.9.")]
        [Range(0.3f, 2f)] public float basePitch = 0.85f;

        [Tooltip("Geser pitch acak tiap suara, 0.08 = +/-8%.")]
        [Range(0f, 0.4f)] public float pitchJitter = 0.08f;

        [Header("3D (Posisional)")]
        public float minDistance = 3f;
        public float maxDistance = 30f;

        [Tooltip("Hanya bersuara kalau ada target (hero) dalam jarak ini. 0 = selalu.")]
        public float audibleRange = 35f;

        [Header("Debug")]
        public bool debugLogs = false;

        private AudioSource _src;
        private Health _health;
        private EnemyAI _enemyAi;
        private float _nextTime;
        private bool _warned;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _enemyAi = GetComponent<EnemyAI>();

            ResolveMouth();
            BuildSource();

            _nextTime = Time.time + Mathf.Max(0f, firstDelay);
        }

        private void Start()
        {
            // kalau Awake belum nemu (misal prefab belum lengkap), coba sekali lagi
            if (_src == null)
            {
                ResolveMouth();
                BuildSource();
            }
        }

        /// <summary>Cari tulang mulut/kepala secara otomatis.</summary>
        private void ResolveMouth()
        {
            if (mouth != null) return;

            Transform best = null;
            int bestScore = -1;

            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == transform) continue;

                string n = t.name.ToLowerInvariant();
                for (int k = 0; k < mouthBoneKeywords.Length; k++)
                {
                    string kw = mouthBoneKeywords[k];
                    if (string.IsNullOrEmpty(kw)) continue;
                    if (n.Contains(kw.ToLowerInvariant()))
                    {
                        // prioritas: rahang/mulut > kepala > leher.
                        // tanpa ini "neck" bisa menang duluan karena urutan hierarchy.
                        string low = kw.ToLowerInvariant();
                        int score = 1;
                        if (low == "jaw" || low == "mouth") score = 10;
                        else if (low == "head") score = 8;
                        else if (low == "neck") score = 3;

                        if (score > bestScore) { bestScore = score; best = t; }
                    }
                }
            }

            mouth = best;
        }

        private void BuildSource()
        {
            if (mouth == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("[SFX] MonsterVoiceSfx: tulang mulut tidak ketemu di " + name +
                                     ". Suara dipasang di pivot monster.");
                }
                _src = CombatSfx.EnsureSource(gameObject, "SFX_Voice", 1.4f, minDistance, maxDistance, volume);
                return;
            }

            // AudioSource jadi anak tulang mulut -> posisinya ikut kepala
            Transform existing = mouth.Find("SFX_Voice");
            if (existing == null)
            {
                GameObject go = new GameObject("SFX_Voice");
                go.transform.SetParent(mouth, false);
                existing = go.transform;
            }

            // sedikit ke depan dari tulang kepala, searah hadap monster
            Vector3 localFwd = mouth.InverseTransformDirection(transform.forward);
            existing.localPosition = localFwd.normalized * mouthForwardOffset;

            AudioSource src = existing.GetComponent<AudioSource>();
            if (src == null) src = existing.gameObject.AddComponent<AudioSource>();

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = Mathf.Max(0.1f, minDistance);
            src.maxDistance = Mathf.Max(src.minDistance + 0.1f, maxDistance);
            src.volume = Mathf.Clamp01(volume);
            src.dopplerLevel = 0f;
            src.spread = 0f;
            src.priority = 128;

            _src = src;
        }

        private void Update()
        {
            if (_health != null && _health.IsDead) return;
            if (_src == null) return;
            if (Time.time < _nextTime) return;

            _nextTime = Time.time + Random.Range(Mathf.Min(minInterval, maxInterval), Mathf.Max(minInterval, maxInterval));

            if (!TargetInRange()) return;

            AudioClip clip = CombatSfx.Pick(voiceClips);
            if (clip == null) return;

            float jitter = Mathf.Max(0f, pitchJitter);
            _src.pitch = Mathf.Max(0.2f, basePitch * (1f + Random.Range(-jitter, jitter)));
            _src.PlayOneShot(clip, Mathf.Clamp01(volume));

            if (debugLogs) Debug.Log("[SFX] " + name + " bersuara (" + clip.name + ")");
        }

        private bool TargetInRange()
        {
            if (audibleRange <= 0f) return true;

            Transform target = _enemyAi != null ? _enemyAi.target : null;
            if (target == null)
            {
                GameObject hero = GameObject.FindGameObjectWithTag("Player");
                if (hero == null) return true;
                target = hero.transform;
            }

            return (target.position - transform.position).sqrMagnitude <= audibleRange * audibleRange;
        }

        /// <summary>Paksa bersuara sekarang (misal saat mulai menyerang).</summary>
        public void SpeakNow()
        {
            _nextTime = Time.time;
        }
    }
}
