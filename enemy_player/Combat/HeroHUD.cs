using UnityEngine;
using UnityEngine.UI;

namespace EPCombat
{
    /// <summary>
    /// HUD hero di pojok kiri bawah Canvas:
    ///  - Bar MERAH  = Health hero (animasi turun halus + kedip saat kena hit)
    ///  - Bar BIRU   = Cooldown dash (penuh = siap dash, kosong = baru dipakai)
    ///
    /// Script ini menggantikan komponen Healthbar dari paket Ilumisoft (yang butuh
    /// HealthComponent, sedangkan hero pakai EPCombat.Health).
    ///
    /// CATATAN PERBAIKAN:
    ///  Dulu referensi 'health' bisa kosong -> fillAmount selalu dihitung dari 0,
    ///  jadi bar merah kelihatan "bug"/kosong. Sekarang referensi di-auto-cari
    ///  (tag Player) dan warna bar dipaksa MERAH lewat field <see cref="healthBarColor"/>.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class HeroHUD : MonoBehaviour
    {
        [Header("Sumber Data")]
        public Health health;
        public HeroDash dash;

        [Header("Bar")]
        [Tooltip("Image 'Fill' milik bar merah (health).")]
        public Image healthFill;

        [Tooltip("Image 'Fill' milik bar biru (cooldown dash).")]
        public Image dashFill;

        [Header("Warna Bar Health")]
        [Tooltip("Warna bar nyawa hero. HARUS MERAH.")]
        public Color healthBarColor = new Color(0.86f, 0.09f, 0.09f, 1f);

        [Header("Animasi Health")]
        [Tooltip("Kecepatan bar merah menyusul nilai HP asli (poin/detik).")]
        public float healthChangeSpeed = 120f;

        [Tooltip("Kedip di bar merah tiap kena hit.")]
        public bool flashOnDamage = true;

        [Tooltip("Warna kedip saat kena hit.")]
        public Color damageFlashColor = new Color(1f, 1f, 1f, 1f);

        [Tooltip("Lama kedip (detik).")]
        public float flashDuration = 0.12f;

        [Header("Warna Bar Dash")]
        [Tooltip("Warna saat dash siap dipakai (penuh).")]
        public Color dashReadyColor = new Color(0.30f, 0.72f, 1f, 1f);

        [Tooltip("Warna saat cooldown masih jalan.")]
        public Color dashCooldownColor = new Color(0.18f, 0.35f, 0.55f, 1f);

        [Header("Debug")]
        public bool debugLogs = false;

        private float _displayedHealth;
        private float _flashUntil;

        private void Awake()
        {
            AutoWire();

            if (health != null) _displayedHealth = health.CurrentHealth;
            else if (healthFill != null) _displayedHealth = healthFill.fillAmount;

            // Warna dasar bar health dipaksa MERAH.
            if (healthFill != null) healthFill.color = healthBarColor;

            if (health == null) Debug.LogWarning("[HUD] HeroHUD: 'health' belum di-assign dan auto-cari gagal.");
            if (dash == null) Debug.LogWarning("[HUD] HeroHUD: 'dash' belum di-assign, bar biru tidak akan jalan.");
            if (healthFill == null) Debug.LogWarning("[HUD] HeroHUD: 'healthFill' belum di-assign, bar merah tidak akan jalan.");
        }

        /// <summary>
        /// Cari otomatis referensi yang kosong: Health & HeroDash dari GameObject tag "Player",
        /// lalu Image Fill berdasarkan nama hierarchy (healthBar_Red/Fill & healthBar_Blue/Fill).
        /// </summary>
        private void AutoWire()
        {
            if (health == null || dash == null)
            {
                GameObject player = null;
                try { player = GameObject.FindGameObjectWithTag("Player"); } catch { player = null; }

                if (player != null)
                {
                    if (health == null) health = player.GetComponent<Health>();
                    if (dash == null) dash = player.GetComponent<HeroDash>();
                }
            }

            if (healthFill == null)
            {
                Transform t = transform.Find("healthBar_Red/Fill");
                if (t != null) healthFill = t.GetComponent<Image>();
            }

            if (dashFill == null)
            {
                Transform t = transform.Find("healthBar_Blue/Fill");
                if (t != null) dashFill = t.GetComponent<Image>();
            }
        }

        private void OnEnable()
        {
            if (health == null) AutoWire();
            if (health != null) health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (flashOnDamage) _flashUntil = Time.time + flashDuration;
        }

        private void Update()
        {
            UpdateHealthBar();
            UpdateDashBar();
        }

        private void UpdateHealthBar()
        {
            if (healthFill == null) return;

            float target = health != null ? health.CurrentHealth : 0f;

            // bar menyusul nilai HP (biar kelihatan "kehilangan darah")
            if (healthChangeSpeed <= 0f) _displayedHealth = target;
            else _displayedHealth = Mathf.MoveTowards(_displayedHealth, target, healthChangeSpeed * Time.deltaTime);

            float max = health != null ? Mathf.Max(1f, health.MaxHealth) : 1f;
            healthFill.fillAmount = Mathf.Clamp01(_displayedHealth / max);

            healthFill.color = Time.time < _flashUntil ? damageFlashColor : healthBarColor;
        }

        private void UpdateDashBar()
        {
            if (dashFill == null) return;

            float value = dash != null ? dash.CooldownNormalized : 1f;
            dashFill.fillAmount = Mathf.Clamp01(value);
            dashFill.color = value >= 0.999f ? dashReadyColor : dashCooldownColor;
        }
    }
}
