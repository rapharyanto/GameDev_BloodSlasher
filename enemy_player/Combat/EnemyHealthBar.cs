using UnityEngine;
using UnityEngine.UI;

namespace EPCombat
{
    /// <summary>
    /// HEALTH BAR MUSUH yang mengambang DI ATAS KEPALA dan SELALU MENGHADAP PLAYER
    /// (gaya Mobile Legends / game mobile pada umumnya).
    ///
    /// Kenapa butuh script ini:
    ///  - Health bar-nya berupa Canvas World Space, jadi tanpa script ini dia akan
    ///    ikut berputar bersama badan monster dan akhirnya menghadap ke samping/belakang.
    ///  - Script ini tiap frame memaksa rotasinya sama dengan kamera (billboard 2D),
    ///    jadi dari sudut mana pun bar-nya selalu terbaca lurus menghadap pemain.
    ///
    /// Sekaligus mengurus:
    ///  - isi bar (fillAmount) dari Health milik monster,
    ///  - warna bar merah,
    ///  - sembunyi saat monster mati / saat HP penuh (opsional),
    ///  - tinggi bar di atas kepala.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class EnemyHealthBar : MonoBehaviour
    {
        [Header("Sumber Data")]
        [Tooltip("Kosongkan = otomatis ambil Health di parent (monster).")]
        public Health health;

        [Header("Bar")]
        [Tooltip("Image 'Fill' yang diisi dari kiri ke kanan.")]
        public Image fill;

        [Tooltip("Warna bar nyawa musuh. Default MERAH.")]
        public Color barColor = new Color(0.86f, 0.09f, 0.09f, 1f);

        [Tooltip("Warna bar saat monster sedang kena hit (kedip).")]
        public Color damageFlashColor = new Color(1f, 0.55f, 0.45f, 1f);

        public float flashDuration = 0.1f;

        [Tooltip("Kecepatan bar menyusul nilai HP (poin per detik). 0 = langsung.")]
        public float fillSpeed = 3f;

        [Header("Posisi & Orientasi")]
        [Tooltip("Tinggi bar dari pivot monster (meter). Naikkan kalau bar menutupi badan.")]
        public float heightOffset = 2.15f;

        [Tooltip("Geser ke samping (meter), biasanya 0.")]
        public float sidewaysOffset = 0f;

        [Tooltip("Skala Canvas world space. 0.01 = bar selebar 1.6 meter.")]
        public float worldScale = 0.01f;

        [Tooltip("Selalu menghadap kamera/player (billboard 2D).")]
        public bool faceCamera = true;

        [Tooltip("Kalau diisi, bar menghadap transform ini (mis. badan player). Kosong = pakai Camera.main.")]
        public Transform faceTarget;

        [Header("Visibilitas")]
        [Tooltip("Sembunyikan bar saat monster sudah mati.")]
        public bool hideWhenDead = true;

        [Tooltip("Sembunyikan bar saat HP masih penuh (bar baru muncul setelah kena hit).")]
        public bool hideWhenFull = false;

        [Header("Debug")]
        public bool debugLogs = false;

        private Canvas _canvas;
        private Transform _cam;
        private float _displayed01 = 1f;
        private float _flashUntil;

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();

            if (health == null) health = GetComponentInParent<Health>();
            if (fill == null) fill = FindFillImage();
            if (faceTarget == null)
            {
                GameObject player = null;
                try { player = GameObject.FindGameObjectWithTag("Player"); } catch { player = null; }
                if (player != null) faceTarget = player.transform;
            }

            if (fill != null) fill.color = barColor;
            if (health != null) _displayed01 = health.HealthPercent;

            if (health == null) Debug.LogWarning("[HUD] EnemyHealthBar: Health tidak ketemu di parent.");
            if (fill == null) Debug.LogWarning("[HUD] EnemyHealthBar: Image 'Fill' belum di-assign.");
        }

        private void OnEnable()
        {
            if (health != null) health.Damaged += OnDamaged;
            if (health != null) _displayed01 = health.HealthPercent;
        }

        private void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            _flashUntil = Time.time + Mathf.Max(0f, flashDuration);
        }

        private Image FindFillImage()
        {
            Image[] imgs = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
                if (imgs[i] != null && imgs[i].name == "Fill") return imgs[i];
            return imgs.Length > 0 ? imgs[imgs.Length - 1] : null;
        }

        private void LateUpdate()
        {
            // ---- posisi: selalu di atas kepala ----
            transform.localPosition = new Vector3(sidewaysOffset, heightOffset, 0f);
            transform.localScale = Vector3.one * Mathf.Max(0.0001f, worldScale);

            // ---- orientasi: billboard 2D menghadap player/kamera ----
            if (faceCamera)
            {
                // Utamakan kamera: bar jadi selalu sejajar layar (gaya Mobile Legends),
                // jadi terbaca lurus dari sudut pandang pemain. Kalau tidak ada kamera,
                // baru pakai transform player.
                if (_cam == null && Camera.main != null) _cam = Camera.main.transform;

                Transform t = _cam != null ? _cam : faceTarget;

                if (t != null)
                {
                    // Samakan rotasi dengan kamera -> bidang UI selalu tegak lurus
                    // ke arah pandang, jadi selalu terbaca dari depan.
                    transform.rotation = t.rotation;
                }
            }

            // ---- isi bar ----
            if (fill == null || health == null) return;

            float target = health.HealthPercent;

            if (fillSpeed <= 0f) _displayed01 = target;
            else _displayed01 = Mathf.MoveTowards(_displayed01, target, Mathf.Max(0.01f, fillSpeed) * Time.deltaTime);

            fill.fillAmount = Mathf.Clamp01(_displayed01);
            fill.color = Time.time < _flashUntil ? damageFlashColor : barColor;

            bool visible = true;
            if (hideWhenDead && health.IsDead) visible = false;
            if (hideWhenFull && target >= 0.999f) visible = false;

            if (_canvas != null && _canvas.enabled != visible) _canvas.enabled = visible;
        }

        /// <summary>Paksa tampil/sembunyi (mis. dipanggil dari script lain).</summary>
        public void SetVisible(bool visible)
        {
            if (_canvas != null) _canvas.enabled = visible;
        }
    }
}
