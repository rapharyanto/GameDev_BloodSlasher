using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EPCombat
{
    /// <summary>
    /// DASH / DODGE milik HERO.
    ///
    /// - Input: aksi "Dash" di InputSystem_Actions (default: Left Shift / Gamepad Button East).
    ///   PlayerInput project ini pakai SendMessages, jadi method OnDash(InputValue) otomatis kepanggil.
    /// - Gerak: hero meluncur ke arah input (atau arah hadap kalau diam) sejauh dashDistance
    ///   dalam dashDuration detik dengan kurva ease-out (jadi terasa "nyembur" lalu melambat).
    /// - Animasi: trigger "Dash" -> state Hero_Dash (klip Dash_Roll).
    ///   Selama dash, MID_Player dimatikan supaya MovePosition-nya tidak melawan gerak dash.
    /// - Cooldown: cooldown detik. Nilai 0..1-nya dibaca HeroHUD untuk bar biru.
    /// - i-frame: opsional, hero kebal damage selama dash (default aktif).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class HeroDash : MonoBehaviour
    {
        [Header("Dash")]
        [Tooltip("Jarak tempuh dash (meter).")]
        public float dashDistance = 4.5f;

        [Tooltip("Lama dash (detik).")]
        public float dashDuration = 0.38f;

        [Tooltip("Jeda sebelum bisa dash lagi (detik). Ini yang ditampilkan di bar biru.")]
        public float cooldown = 1.5f;

        [Tooltip("Kalau true, dash mengikuti arah input WASD. Kalau false, selalu ke arah hadap hero.")]
        public bool dashTowardsInput = true;

        [Header("i-frame")]
        [Tooltip("Hero kebal damage selama dash (dash jadi bisa dipakai buat menghindar).")]
        public bool invulnerableDuringDash = true;

        [Tooltip("Tambahan kebal setelah dash selesai (detik).")]
        public float invulnerabilityGrace = 0.05f;

        [Header("Animasi")]
        [Tooltip("Nama trigger di Animator (state Hero_Dash).")]
        public string dashTriggerName = "Dash";

        [Header("VFX")]
        [Tooltip("TrailRenderer yang dinyalakan cuma selama dash (jejak api). Boleh kosong.")]
        public TrailRenderer dashTrail;

        [Header("Debug")]
        public bool debugLogs = true;

        // ---------------------------------------------------------------- state

        public bool IsDashing { get; private set; }
        public bool IsReady { get { return !IsDashing && Time.time >= _readyAt; } }

        /// <summary>0 = baru dipakai (kosong), 1 = siap dipakai (penuh). Dipakai bar biru di HUD.</summary>
        public float CooldownNormalized
        {
            get
            {
                if (cooldown <= 0f) return 1f;
                return Mathf.Clamp01((Time.time - _lastDashTime) / cooldown);
            }
        }

        /// <summary>Sisa waktu cooldown dalam detik (buat label kalau mau).</summary>
        public float CooldownRemaining
        {
            get { return Mathf.Max(0f, _readyAt - Time.time); }
        }

        private Rigidbody _rb;
        private Animator _animator;
        private MID_Player _player;
        private Health _health;
        private PlayerInput _playerInput;

        private int _dashHash;
        private int _isRunHash;
        private int _isJumpHash;
        private int _isAttackHash;

        private float _lastDashTime = -999f;
        private float _readyAt = -999f;
        private bool _rootMotionWasOn;
        private Coroutine _dashRoutine;

        // ---------------------------------------------------------------- setup

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _animator = GetComponent<Animator>();
            _player = GetComponent<MID_Player>();
            _health = GetComponent<Health>();
            _playerInput = GetComponent<PlayerInput>();

            _dashHash = Animator.StringToHash(dashTriggerName);
            _isRunHash = Animator.StringToHash("IsRun");
            _isJumpHash = Animator.StringToHash("IsJump");
            _isAttackHash = Animator.StringToHash("IsAttack");

            if (_playerInput != null && !HasDashAction())
                Debug.LogWarning("[DASH] Aksi '" + DashActionName + "' belum ada di InputSystem_Actions. " +
                                 "Jalankan menu Tools > Enemy Player Combat > 2. Setup HUD + Dash + Blood FX.");
        }

        private const string DashActionName = "Dash";

        private bool HasDashAction()
        {
            if (_playerInput == null || _playerInput.actions == null) return false;
            return _playerInput.actions.FindAction(DashActionName) != null;
        }

        // ---------------------------------------------------------------- input

        /// <summary>Dipanggil otomatis oleh PlayerInput (behavior = SendMessages).</summary>
        public void OnDash(InputValue value)
        {
            if (value.isPressed) TryDash();
        }

        /// <summary>Bisa dipanggil dari script lain / UI button.</summary>
        public bool TryDash()
        {
            if (IsDashing) return false;
            if (!IsReady)
            {
                if (debugLogs)
                    Debug.Log("[DASH] cooldown, sisa " + CooldownRemaining.ToString("F2") + "s");
                return false;
            }
            if (_health != null && _health.IsDead) return false;

            _dashRoutine = StartCoroutine(DashRoutine());
            return true;
        }

        // ---------------------------------------------------------------- dash

        private IEnumerator DashRoutine()
        {
            IsDashing = true;
            _lastDashTime = Time.time;
            _readyAt = _lastDashTime + cooldown;

            Vector3 dir = GetDashDirection();

            // --- kunci kontrol pemain & matikan root motion animasi (gerak diatur script) ---
            if (_player != null) _player.enabled = false;
            if (_animator != null)
            {
                _rootMotionWasOn = _animator.applyRootMotion;
                _animator.applyRootMotion = false;
                _animator.SetBool(_isRunHash, false);
                _animator.SetBool(_isJumpHash, false);
                _animator.SetInteger(_isAttackHash, 0);
                _animator.SetTrigger(_dashHash);
            }

            // --- i-frame ---
            if (invulnerableDuringDash && _health != null)
                _health.GrantInvulnerability(dashDuration + Mathf.Max(0f, invulnerabilityGrace));

            // --- jejak api ---
            if (dashTrail != null)
            {
                dashTrail.Clear();
                dashTrail.emitting = true;
            }

            if (debugLogs)
                Debug.Log("[DASH] mulai, arah " + dir + " jarak " + dashDistance + "m");

            // --- gerak: ease-out cubic supaya terasa nyembur di awal ---
            Vector3 start = _rb.position;
            float t = 0f;
            while (t < dashDuration)
            {
                t += Time.fixedDeltaTime;
                float k = Mathf.Clamp01(t / dashDuration);
                float eased = 1f - Mathf.Pow(1f - k, 3f);

                Vector3 target = start + dir * (dashDistance * eased);
                _rb.MovePosition(target);
                _rb.linearVelocity = Vector3.zero;

                yield return new WaitForFixedUpdate();
            }

            _rb.MovePosition(start + dir * dashDistance);

            if (dashTrail != null) dashTrail.emitting = false;

            // --- balikin kontrol ---
            if (_animator != null) _animator.applyRootMotion = _rootMotionWasOn;
            if (_player != null) _player.enabled = true;

            IsDashing = false;
            _dashRoutine = null;

            if (debugLogs)
                Debug.Log("[DASH] selesai, cooldown " + cooldown.ToString("F2") + "s");
        }

        private Vector3 GetDashDirection()
        {
            Vector3 dir = Vector3.zero;

            if (dashTowardsInput && _playerInput != null && _playerInput.actions != null)
            {
                var move = _playerInput.actions.FindAction("Move");
                if (move != null)
                {
                    Vector2 input = move.ReadValue<Vector2>();
                    if (input.sqrMagnitude > 0.04f)
                    {
                        Transform cam = Camera.main != null ? Camera.main.transform : null;
                        if (cam != null)
                        {
                            Vector3 f = cam.forward; f.y = 0f; f.Normalize();
                            Vector3 r = cam.right; r.y = 0f; r.Normalize();
                            dir = f * input.y + r * input.x;
                        }
                        else
                        {
                            dir = transform.forward * input.y + transform.right * input.x;
                        }
                    }
                }
            }

            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.y = 0f;
            return dir.normalized;
        }

        private void OnDisable()
        {
            // jaga-jaga kalau object dimatikan saat dash: balikin kontrol
            if (_dashRoutine != null)
            {
                StopCoroutine(_dashRoutine);
                _dashRoutine = null;
            }
            if (IsDashing)
            {
                if (_player != null) _player.enabled = true;
                if (_animator != null) _animator.applyRootMotion = _rootMotionWasOn;
                if (dashTrail != null) dashTrail.emitting = false;
                IsDashing = false;
            }
        }
    }
}
