using System;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Nyawa / HP generik. Bisa dipasang di Hero maupun Enemy.
    /// - Menyimpan HP, ngasih i-frame (invulnerability) biar nggak kena 2x dalam 1 frame,
    /// - Memancarkan event Damaged / Died supaya script lain (animasi hit, spawner, UI) tinggal dengerin.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        public float maxHealth = 100f;

        [Header("Death")]
        [Tooltip("Kalau dicentang, GameObject dihapus otomatis setelah mati (cocok buat enemy).")]
        public bool destroyOnDeath = false;
        public float destroyDelay = 5f;

        [Header("Invulnerability")]
        [Tooltip("Jeda minimal (detik) sebelum bisa kena damage lagi. 0 = bisa kena tiap frame.")]
        public float invulnerabilityDuration = 0.2f;

        [Header("Debug")]
        public bool debugLogs = true;

        /// <summary>Batas waktu (Time.time) sampai kapan entitas ini kebal damage.</summary>
        private float _invulnerableUntil = -1f;

        /// <summary>True kalau sedang kebal damage (dipakai saat dash / i-frame).</summary>
        public bool IsInvulnerable { get { return Time.time < _invulnerableUntil; } }

        /// <summary>Bikin kebal damage selama beberapa detik (contoh: saat dash).</summary>
        public void GrantInvulnerability(float seconds)
        {
            if (seconds <= 0f) return;
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);
        }

        public float MaxHealth { get { return maxHealth; } }
        public float CurrentHealth { get; private set; }
        public float HealthPercent { get { return maxHealth <= 0f ? 0f : Mathf.Clamp01(CurrentHealth / maxHealth); } }
        public bool IsDead { get; private set; }
        public bool IsAlive { get { return !IsDead; } }
        public float LastDamageTime { get; private set; }

        /// <summary>Dipanggil setiap kali kena damage yang valid.</summary>
        public event Action<DamageInfo> Damaged;
        /// <summary>Dipanggil sekali saat HP habis.</summary>
        public event Action Died;
        /// <summary>Dipanggil saat heal.</summary>
        public event Action<float> Healed;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            LastDamageTime = -999f;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (IsDead) return false;
            if (info.amount <= 0f) return false;

            // i-frame (misal saat hero dash)
            if (IsInvulnerable)
            {
                if (debugLogs) Debug.Log("[COMBAT] " + name + " kebal (i-frame), damage diabaikan.");
                return false;
            }

            // i-frame: cegah kena damage berkali-kali dalam satu tebasan
            if (invulnerabilityDuration > 0f && Time.time - LastDamageTime < invulnerabilityDuration)
                return false;

            LastDamageTime = Time.time;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - info.amount);

            if (debugLogs)
                Debug.Log("[COMBAT] " + name + " kena " + info.amount.ToString("F0") + " dmg dari " +
                          (info.attacker != null ? info.attacker.name : info.source) +
                          " -> HP " + CurrentHealth.ToString("F0") + "/" + maxHealth.ToString("F0"));

            if (Damaged != null) Damaged(info);

            if (CurrentHealth <= 0f)
                Die();

            return true;
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            if (Healed != null) Healed(amount);
        }

        public void ResetHealth()
        {
            IsDead = false;
            CurrentHealth = maxHealth;
            LastDamageTime = -999f;
        }

        private void Die()
        {
            if (IsDead) return;
            IsDead = true;

            if (debugLogs) Debug.Log("[COMBAT] " + name + " MATI.");

            if (Died != null) Died();

            if (destroyOnDeath)
                Destroy(gameObject, Mathf.Max(0f, destroyDelay));
        }
    }
}
