using UnityEngine;
using UnityEngine.UI;

namespace EPCombat
{
    /// <summary>
    /// HUD hero di pojok kiri bawah Canvas:
    ///  - Bar MERAH  = Health hero (animasi turun halus + kedip putih saat kena hit)
    ///  - Bar BIRU   = Cooldown dash (penuh = siap dash, kosong = baru dipakai)
    ///
    /// Script ini menggantikan komponen Healthbar dari paket Ilumisoft (yang butuh
    /// HealthComponent, sedangkan hero pakai EPCombat.Health).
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

        [Header("Animasi Health")]
        [Tooltip("Kecepatan bar merah menyusul nilai HP asli (poin/detik).")]
        public float healthChangeSpeed = 120f;

        [Tooltip("Kedip putih di bar merah tiap kena hit.")]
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
        private Color _healthBaseColor = Color.white;
        private float _flashUntil;

        private void Awake()
        {
            if (healthFill != null) _healthBaseColor = healthFill.color;

            if (health != null) _displayedHealth = health.CurrentHealth;
            else if (healthFill != null) _displayedHealth = healthFill.fillAmount;

            if (health == null) Debug.LogWarning("[HUD] 'health' belum di-assign, bar merah tidak akan jalan.");
            if (dash == null) Debug.LogWarning("[HUD] 'dash' belum di-assign, bar biru tidak akan jalan.");
        }

        private void OnEnable()
        {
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

            if (flashOnDamage && healthFill != null)
            {
                healthFill.color = Time.time < _flashUntil ? damageFlashColor : _healthBaseColor;
            }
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
