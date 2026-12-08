using System.Collections;
using UnityEngine;

namespace EPCombat
{
    /// <summary>
    /// KEMATIAN HERO.
    /// - Begitu HP habis (event Health.Died), animasi "Fire_Death" diputar lewat trigger "Die".
    /// - Semua kontrol pemain dimatikan (MID_Player, HeroDash, HeroAttackHitbox, HeroAutoAim,
    ///   HeroHitReaction) supaya animasi mati nggak ketimpa animasi lain.
    /// - COLLIDER DITUKAR: CapsuleCollider (berdiri) DIMATIKAN, BoxCollider (rebah) DINYALAKAN.
    ///   Ini yang bikin mayat punya bentuk collider yang benar dan tidak ada "tiang"
    ///   tak terlihat di sekitar mayat.
    /// - Rigidbody dibekukan biar mayat nggak geser.
    /// - Revive() buat bangkit lagi (trigger "Revive" -> balik ke Fire_Idle).
    ///   Kalau autoRespawn dicentang, hero bangkit sendiri setelah respawnDelay detik.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [DefaultExecutionOrder(-20)]
    public class HeroDeath : MonoBehaviour
    {
        [Header("Animasi")]
        [Tooltip("Nama parameter Trigger di Animator untuk animasi mati (Fire_Death).")]
        public string dieTriggerName = "Die";
        [Tooltip("Nama parameter Trigger untuk bangkit lagi.")]
        public string reviveTriggerName = "Revive";

        [Header("Saat Mati")]
        [Tooltip("Matikan semua input & script gerak/serang selama mati.")]
        public bool disableControls = true;
        [Tooltip("Bekukan posisi & rotasi mayat (Rigidbody FreezeAll).")]
        public bool freezeRigidbody = true;

        [Header("Tukar Collider Saat Mati")]
        [Tooltip("ON = CapsuleCollider dimatikan dan BoxCollider dinyalakan selama hero mati.")]
        public bool swapCollidersOnDeath = true;

        [Tooltip("Collider badan saat BERDIRI yang akan dimatikan. Kosong = auto ambil CapsuleCollider.")]
        public Collider standingCollider;

        [Tooltip("Collider mayat saat REBAH yang akan dinyalakan. Kosong = auto ambil BoxCollider.")]
        public Collider corpseCollider;

        [Tooltip("Ukuran BoxCollider mayat (lebar, tinggi, panjang) dalam meter.")]
        public Vector3 corpseBoxSize = new Vector3(0.75f, 0.45f, 1.7f);

        [Tooltip("Tinggi titik tengah BoxCollider mayat dari pivot (meter).")]
        public float corpseBoxHeight = 0.22f;

        [Tooltip("Matikan juga collider lain (mis. SphereCollider trigger) selama mati.")]
        public bool disableOtherColliders = false;

        [Header("Respawn (opsional)")]
        [Tooltip("ON = hero otomatis bangkit lagi setelah respawnDelay detik.")]
        public bool autoRespawn = false;
        [Tooltip("Jeda sebelum bangkit (detik).")]
        public float respawnDelay = 3f;

        [Header("Debug")]
        public bool debugLogs = true;

        public bool IsDead { get { return _health != null && _health.IsDead; } }

        private Health _health;
        private Animator _animator;
        private Rigidbody _rb;
        private MID_Player _player;
        private HeroDash _dash;
        private HeroAttackHitbox _hitbox;
        private HeroAutoAim _autoAim;
        private HeroHitReaction _hitReaction;
        private Collider[] _colliders;

        private RigidbodyConstraints _originalConstraints;
        private bool _capturedConstraints;
        private Coroutine _respawnRoutine;

        private bool _standingWasEnabled = true;
        private bool _corpseWasEnabled;
        private bool _capturedColliderState;

        private int _dieHash;
        private int _reviveHash;
        private int _hitHash;
        private int _isRunHash;
        private int _isJumpHash;
        private int _isAttackHash;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _animator = GetComponent<Animator>();
            _rb = GetComponent<Rigidbody>();
            _player = GetComponent<MID_Player>();
            _dash = GetComponent<HeroDash>();
            _hitbox = GetComponent<HeroAttackHitbox>();
            _autoAim = GetComponent<HeroAutoAim>();
            _hitReaction = GetComponent<HeroHitReaction>();
            _colliders = GetComponentsInChildren<Collider>(true);

            _dieHash = Animator.StringToHash(dieTriggerName);
            _reviveHash = Animator.StringToHash(reviveTriggerName);
            _hitHash = Animator.StringToHash("Hit");
            _isRunHash = Animator.StringToHash("IsRun");
            _isJumpHash = Animator.StringToHash("IsJump");
            _isAttackHash = Animator.StringToHash("IsAttack");

            if (_rb != null)
            {
                _originalConstraints = _rb.constraints;
                _capturedConstraints = true;
            }

            ResolveColliders();
        }

        /// <summary>Cari CapsuleCollider (berdiri) dan BoxCollider (mayat) kalau belum di-assign.</summary>
        private void ResolveColliders()
        {
            if (standingCollider == null) standingCollider = GetComponent<CapsuleCollider>();
            if (corpseCollider == null) corpseCollider = GetComponent<BoxCollider>();

            if (corpseCollider != null)
            {
                BoxCollider box = corpseCollider as BoxCollider;
                if (box != null)
                {
                    box.size = corpseBoxSize;
                    box.center = new Vector3(0f, corpseBoxHeight, 0f);
                    box.isTrigger = false;
                }
            }
        }

        private void OnEnable()
        {
            if (_health != null) _health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Died -= OnDied;
        }

        // ---------------------------------------------------------------- mati

        private void OnDied()
        {
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
                _respawnRoutine = null;
            }

            // 1. Reaksi hit yang mungkin baru saja jalan di frame yang sama harus dibatalkan,
            //    kalau tidak trigger "Hit" balapan dengan trigger "Die".
            if (_hitReaction != null)
            {
                _hitReaction.StopAllCoroutines();
                _hitReaction.enabled = false;
            }

            // 2. Matikan semua kontrol
            if (disableControls)
            {
                if (_player != null) _player.enabled = false;
                if (_dash != null) _dash.enabled = false;
                if (_hitbox != null) _hitbox.enabled = false;
                if (_autoAim != null) _autoAim.enabled = false;
            }

            // 3. Animasi mati
            if (_animator != null)
            {
                _animator.ResetTrigger(_hitHash);
                _animator.SetBool(_isRunHash, false);
                _animator.SetBool(_isJumpHash, false);
                _animator.SetInteger(_isAttackHash, 0);
                _animator.SetTrigger(_dieHash);
            }

            // 4. Tukar collider: capsule (berdiri) OFF -> box (rebah) ON
            ApplyCorpseColliders(true);

            // 5. Bekukan gerak
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                if (freezeRigidbody) _rb.constraints = RigidbodyConstraints.FreezeAll;
            }

            if (debugLogs) Debug.Log("[COMBAT] Hero MATI -> animasi " + dieTriggerName + " (Fire_Death), collider ditukar ke Box.");

            if (autoRespawn)
                _respawnRoutine = StartCoroutine(RespawnRoutine());
        }

        /// <summary>
        /// Matikan collider berdiri, nyalakan collider mayat.
        /// Dipanggil dengan true saat mati, false saat bangkit.
        /// </summary>
        private void ApplyCorpseColliders(bool dead)
        {
            if (!swapCollidersOnDeath) return;

            if (!_capturedColliderState)
            {
                if (standingCollider != null) _standingWasEnabled = standingCollider.enabled;
                if (corpseCollider != null) _corpseWasEnabled = corpseCollider.enabled;
                _capturedColliderState = true;
            }

            if (dead)
            {
                if (standingCollider != null) standingCollider.enabled = false;

                if (corpseCollider != null)
                {
                    BoxCollider box = corpseCollider as BoxCollider;
                    if (box != null)
                    {
                        box.size = corpseBoxSize;
                        box.center = new Vector3(0f, corpseBoxHeight, 0f);
                    }
                    corpseCollider.enabled = true;
                }
            }
            else
            {
                if (corpseCollider != null) corpseCollider.enabled = _corpseWasEnabled;
                if (standingCollider != null) standingCollider.enabled = _standingWasEnabled;
            }
        }

        // ---------------------------------------------------------------- bangkit

        /// <summary>Bangkitkan hero (HP penuh, kontrol nyala lagi, animasi balik ke Idle).</summary>
        public void Revive()
        {
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
                _respawnRoutine = null;
            }

            if (_health != null) _health.ResetHealth();

            if (_animator != null)
            {
                _animator.ResetTrigger(_dieHash);
                _animator.SetTrigger(_reviveHash);
                _animator.SetInteger(_isAttackHash, 0);
            }

            // Collider balik: box OFF -> capsule ON
            ApplyCorpseColliders(false);

            if (_rb != null)
            {
                if (_capturedConstraints) _rb.constraints = _originalConstraints;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            if (_hitReaction != null) _hitReaction.enabled = true;

            if (disableControls)
            {
                if (_player != null) _player.enabled = true;
                if (_dash != null) _dash.enabled = true;
                if (_hitbox != null) _hitbox.enabled = true;
                if (_autoAim != null) _autoAim.enabled = true;
            }

            if (debugLogs) Debug.Log("[COMBAT] Hero BANGKIT lagi (HP " + _health.CurrentHealth.ToString("F0") + ")");
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, respawnDelay));
            Revive();
            _respawnRoutine = null;
        }
    }
}
