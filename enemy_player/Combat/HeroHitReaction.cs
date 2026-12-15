using System.Collections;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// Reaksi HERO saat kena hit enemy.
    /// - Memicu trigger "Hit" di fire_AnimatorController (state Hero_Hit / animasi Hit_F_1).
    /// - Mematikan MID_Player sebentar supaya animasi hit nggak "dilawan" oleh
    ///   SetBool IsRun / IsJump tiap frame dari MID_Player.
    /// - Ngasih knockback ringan.
    /// MID_Player.cs TIDAK diubah sama sekali.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class HeroHitReaction : MonoBehaviour
    {
        [Header("Animasi")]
        public string hitTriggerName = "Hit";
        [Tooltip("Lama hero nggak bisa gerak setelah kena hit (detik).")]
        public float stunDuration = 0.55f;

        [Header("Knockback")]
        public float knockbackForce = 1.5f;
        public float knockbackUpForce = 0.6f;

        [Header("Debug")]
        public bool debugLogs = true;

        private Animator _animator;
        private Health _health;
        private Rigidbody _rb;
        private MID_Player _player;

        private int _hitHash;
        private int _isRunHash;
        private int _isJumpHash;
        private int _isAttackHash;

        private bool _reacting;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _health = GetComponent<Health>();
            _rb = GetComponent<Rigidbody>();
            _player = GetComponent<MID_Player>();

            _hitHash = Animator.StringToHash(hitTriggerName);
            _isRunHash = Animator.StringToHash("IsRun");
            _isJumpHash = Animator.StringToHash("IsJump");
            _isAttackHash = Animator.StringToHash("IsAttack");
        }

        private void OnEnable()
        {
            if (_health != null) _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (_health != null && _health.IsDead) return;
            if (_reacting) return;

            StartCoroutine(ReactRoutine(info));
        }

        private IEnumerator ReactRoutine(DamageInfo info)
        {
            _reacting = true;

            // 1. Kunci kontrol pemain sementara
            if (_player != null) _player.enabled = false;

            // 2. Matikan parameter gerak & reset combo, lalu picu animasi hit
            if (_animator != null)
            {
                _animator.SetBool(_isRunHash, false);
                _animator.SetBool(_isJumpHash, false);
                _animator.SetInteger(_isAttackHash, 0);
                _animator.SetTrigger(_hitHash);
            }

            // 3. Knockback
            if (_rb != null && knockbackForce > 0f)
            {
                Vector3 dir = info.hitDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = -transform.forward;
                dir.Normalize();

                _rb.linearVelocity = Vector3.zero;
                _rb.AddForce(dir * knockbackForce + Vector3.up * knockbackUpForce, ForceMode.Impulse);
            }

            if (debugLogs)
                Debug.Log("[COMBAT] Hero kena hit -> animasi Hit diputar, stun " + stunDuration.ToString("F2") + "s");

            yield return new WaitForSeconds(stunDuration);

            // 4. Balikin kontrol
            if (_player != null) _player.enabled = true;

            _reacting = false;
        }
    }
}
