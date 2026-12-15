using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Paket data satu kali kena pukul.
    /// Dipakai supaya sistem damage bisa bawa info posisi/arah/penyerang
    /// (berguna buat knockback, VFX, damage number, dsb).
    /// </summary>
    public struct DamageInfo
    {
        public float amount;          // jumlah damage
        public Vector3 hitPoint;      // titik kontak
        public Vector3 hitDirection;  // arah dorongan (dari penyerang ke korban)
        public GameObject attacker;   // siapa yang mukul
        public string source;         // label sumber damage (buat debug)

        public DamageInfo(float amount, Vector3 hitPoint, Vector3 hitDirection, GameObject attacker = null, string source = null)
        {
            this.amount = amount;
            this.hitPoint = hitPoint;
            this.hitDirection = hitDirection;
            this.attacker = attacker;
            this.source = source;
        }
    }

    /// <summary>
    /// Kontrak dasar "sesuatu yang bisa kena damage".
    /// Implementasi: Health.cs
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        bool TakeDamage(DamageInfo info);
    }
}
