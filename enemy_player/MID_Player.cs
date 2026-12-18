using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInput))]
public class MID_Player : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float rotationSpeed = 15f;
    public float movementSmoothTime = 0.08f;

    [Header("Jump Settings")]
    public float jumpForce = 5f;
    public float groundCheckDistance = 0.4f;
    public LayerMask groundLayer;

    [Header("Attack Settings")]
    public float baseAttackDuration = 0.5f; // Durasi asli klip animasi tebasan pedang (detik)

    [Tooltip("Attack Speed dalam persen. 100 = NORMAL (kecepatan asli klip). " +
             "125 = 25% lebih cepat, 200 = 2x lipat. Nilai ini dikirim ke parameter " +
             "Animator 'AttackSpeed' dan dipakai state slash untuk mempercepat klip — " +
             "jadi menaikkan angka ini BENAR-BENAR mempercepat ayunan pedang.")]
    public float attackSpeedPercent = 100f;

    [Header("Air Attack Settings")]
    public float airAttackHoverForce = 2f;  // Gaya tahanan/dorongan ringan saat menebas di udara
    private bool _hasAirAttacked = false;   // Mencegah spam tebasan udara berturut-turut sebelum mendarat
    private bool _isAirAttacking = false; // Mengunci seluruh input klik sampai slash5 benar-benar selesai & kembali ke Idle
    
    [Header("References")]
    public Transform cameraTransform;

    [Header("Combo Settings")]
    public int attackValue = 0;           // Menyimpan urutan combo saat ini
    public int maxCombo = 4;              // Maksimal combo (slash1, slash4, slash6, slash2)
    public float comboResetDelay = 1.2f;  // Toleransi jeda waktu untuk lanjut combo sebelum balik ke 0

    // [Header("VFX Settings")]
    // [Tooltip("Array prefab efek tebasan. Urutan: 0=slash1, 1=slash4, 2=slash6, 3=slash2, 4=slash5(Udara)")]
    // public GaaameObject[] slashVFXPrefabs; 
    
    // [Tooltip("Titik awal munculnya VFX (biasanya ditaruh di depan karakter atau di gagang/ujung pedang)")]
    // public Transform vfxSpawnPoint;aa

    private Coroutine _comboResetCoroutine;

    private Rigidbody _rb;
    private Animator _animator;
    private Vector2 _moveInput;
    private Vector3 _moveDirection;
    private Vector3 _currentVelocity;
    private bool _isGrounded;
    private bool _isAttacking;

    // Property Konversi: Mengubah angka persen (misal 150%) menjadi Multiplier Animator (1.5f)
    public float AnimatorAttackSpeed => Mathf.Max(0.1f, attackSpeedPercent / 100f);

    // Hash ID untuk Animator (Efisiensi performa)
    private static readonly int IsRunHash = Animator.StringToHash("IsRun");
    private static readonly int IsJumpHash = Animator.StringToHash("IsJump");
    private static readonly int IsAttackHash = Animator.StringToHash("IsAttack");
    private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");

    void Start()
    {
        // 1. Matikan VSync agar framerate tidak dikunci sesuai Hz monitor
        QualitySettings.vSyncCount = 0;

        // 2. Set target framerate ke -1 agar FPS tidak dibatasi (Unlimited / Uncapped)
        Application.targetFrameRate = -1;

        _rb = GetComponent<Rigidbody>();
        _animator = GetComponent<Animator>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    public void OnMove(InputValue value)
    {
        _moveInput = value.Get<Vector2>();
    }

    public void OnJump(InputValue value)
    {
        if (value.isPressed && _isGrounded && !_isAttacking)
        {
            _rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    public void OnAttack(InputValue value)
    {
        if (value.isPressed)
        {
            // [KUNCI TOTAL] Jika sedang dalam proses slash5 / recovery ke Idle, TOLAK semua input klik!
            if (_isAirAttacking) return;

            // 1. Jika player di udara (lompat), jalankan serangan udara (slash5)
            if (!_isGrounded)
            {
                if (_hasAirAttacked) return;
                PerformAirAttack();
                return;
            }

            // 2. Serangan darat (Ground Combo)
            PerformGroundCombo();
        }
    }

    private void PerformGroundCombo()
    {
        // Hentikan timer reset combo jika player pencet tombol lagi tepat waktu
        if (_comboResetCoroutine != null)
        {
            StopCoroutine(_comboResetCoroutine);
        }

        _isAttacking = true;

        // Increment nilai combo: 0 -> 1 -> 2 -> 3 -> 4
        attackValue++;

        // Jika sudah lewat dari 4 tebasan, reset balik ke tebasan pertama (1)
        if (attackValue > maxCombo)
        {
            attackValue = 1;
        }

        if (_animator != null)
        {
            // Kirim persentase speed & nilai integer combo ke Animator
            _animator.SetFloat(AttackSpeedHash, AnimatorAttackSpeed);
            _animator.SetInteger(IsAttackHash, attackValue);
        }

        // Jalankan coroutine untuk nge-reset combo jika player berhenti pencet attack
        _comboResetCoroutine = StartCoroutine(ResetComboRoutine());
    }

    private void PerformAirAttack()
    {
        if (_hasAirAttacked) return;

        _isAttacking = true;
        _hasAirAttacked = true;
        _isAirAttacking = true; // LOCK: Matikan input klik kiri!

        if (_animator != null)
        {
            _animator.SetFloat(AttackSpeedHash, AnimatorAttackSpeed);
            _animator.SetInteger(IsAttackHash, 5);
        }

        if (_rb != null)
        {
            Vector3 vel = _rb.linearVelocity;
            vel.y = airAttackHoverForce;
            _rb.linearVelocity = vel;
        }

        if (_comboResetCoroutine != null) StopCoroutine(_comboResetCoroutine);
        _comboResetCoroutine = StartCoroutine(ResetAirAttackRoutine());
    }

    private IEnumerator ResetComboRoutine()
    {
        // Hitung durasi toleransi jeda combo berdasar kecepatan animasi
        float actualDelay = comboResetDelay / AnimatorAttackSpeed;
        yield return new WaitForSeconds(actualDelay);

        // Reset nilai ke 0 agar karakter kembali ke Pose Normal / Idle
        attackValue = 0;
        _isAttacking = false;

        if (_animator != null)
        {
            _animator.SetInteger(IsAttackHash, 0);
        }
    }

    private IEnumerator ResetAirAttackRoutine()
    {
        // 1. Tunggu durasi animasi slash5 selesai
        float actualDelay = comboResetDelay / AnimatorAttackSpeed;
        yield return new WaitForSeconds(actualDelay);

        // 2. Jika saat animasi selesai karakter masih melayang di udara, tunggu sampai mendarat di tanah
        //    (dibatasi 3 detik: kalau deteksi tanah gagal, input TIDAK boleh terkunci selamanya —
        //    dulu di sinilah pemain melaporkan "game seperti pause setiap kali klik")
        float airWait = 0f;
        while (!_isGrounded && airWait < 3f)
        {
            airWait += Time.unscaledDeltaTime;
            yield return null;
        }

        // 3. Berikan sedikit jeda buffer (0.1 detik) agar Animator sempat transisi penuh ke Fire_Idle
        yield return new WaitForSeconds(0.1f);

        _isAttacking = false;

        if (_animator != null)
        {
            _animator.SetInteger(IsAttackHash, 0); // Kembalikan ke Idle
        }

        // 4. UNLOCK: Buka kembali izin klik kiri setelah karakter resmi berdiri di Idle!
        _isAirAttacking = false; 
    }

    // --- FUNGSI BUFF / DEBUFF ITEM ---

    /// <summary>
    /// Menambah attack speed secara PERSENTASE dari nilai sekarang.
    /// AddAttackSpeed(25) = +25% lebih cepat (100 -> 125 -> 156.25 -> ...).
    ///
    /// Kenapa perkalian, bukan penjumlahan: dulu fungsinya cuma
    /// `attackSpeedPercent += 25`, jadi di atas angka besar (mis. 400)
    /// tambahan 25 itu cuma ~6% dan pemain tidak merasakan apa-apa.
    /// </summary>
    public void AddAttackSpeed(float percentAmount)
    {
        float factor = 1f + (percentAmount / 100f);
        if (factor <= 0f) factor = 0.01f;
        attackSpeedPercent = Mathf.Clamp(attackSpeedPercent * factor, MinAttackSpeedPercent, MaxAttackSpeedPercent);
        PushAttackSpeedToAnimator();
    }

    /// <summary>Mengurangi attack speed secara persentase (mis. RemoveAttackSpeed(10) = -10%).</summary>
    public void RemoveAttackSpeed(float percentAmount)
    {
        float factor = 1f - (percentAmount / 100f);
        if (factor <= 0f) factor = 0.01f;
        attackSpeedPercent = Mathf.Clamp(attackSpeedPercent * factor, MinAttackSpeedPercent, MaxAttackSpeedPercent);
        PushAttackSpeedToAnimator();
    }

    [Tooltip("Batas bawah attack speed (100 = tidak boleh lebih lambat dari normal).")]
    public float MinAttackSpeedPercent = 100f;

    [Tooltip("Batas atas attack speed supaya animasi tidak pecah (400 = maksimal 4x).")]
    public float MaxAttackSpeedPercent = 400f;

    /// <summary>
    /// Kirim nilai attack speed sekarang ke parameter Animator "AttackSpeed".
    /// Tanpa ini, mengubah attackSpeedPercent tidak berpengaruh apa pun.
    /// </summary>
    public void PushAttackSpeedToAnimator()
    {
        if (_animator == null) _animator = GetComponent<Animator>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>();

        // Animator di objek non-aktif (mis. MissionPlayer disembunyikan di menu)
        // menuliskan "Animator is not playing an AnimatorController" ke Console.
        // Nilainya tetap dikirim ulang saat pemain aktif dan menyerang.
        if (_animator != null && _animator.isActiveAndEnabled)
            _animator.SetFloat(AttackSpeedHash, AnimatorAttackSpeed);
    }

    void Update()
    {
        CheckGrounded();
        CalculateMovementDirection();
        UpdateAnimation();
    }

    void FixedUpdate()
    {
        MovePlayer();
        RotatePlayer();
    }

    private void CheckGrounded()
    {
        Vector3 origin = transform.position + Vector3.up * 0.1f;

        // groundLayer kosong (Nothing) akan membuat raycast tidak pernah kena
        // apa pun -> karakter dianggap selalu di udara -> setiap klik menjadi
        // serangan udara dan input terkunci. Pakai "semua layer" sebagai
        // cadangan, dan jangan hitung trigger.
        int mask = groundLayer == 0 ? ~0 : groundLayer.value;
        _isGrounded = Physics.Raycast(origin, Vector3.down, groundCheckDistance, mask,
                                      QueryTriggerInteraction.Ignore);

        // Buka kunci air attack HANYA ketika kaki karakter sudah menyentuh tanah kembali
        if (_isGrounded)
        {
            _hasAirAttacked = false;
        }
    }

    private void CalculateMovementDirection()
    {
        if (cameraTransform == null) return;

        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;

        camForward.y = 0f;
        camRight.y = 0f;

        camForward.Normalize();
        camRight.Normalize();

        Vector3 targetDirection = (camForward * _moveInput.y) + (camRight * _moveInput.x);

        // Menghaluskan transisi input dari diam ke gerak / ubah arah serong
        _moveDirection = Vector3.SmoothDamp(_moveDirection, targetDirection, ref _currentVelocity, movementSmoothTime);
    }

    private void MovePlayer()
    {
        // Cegah posisi bergeser meluncur saat sedang ngayun pedang
        if (_isAttacking) return;

        if (_moveDirection.sqrMagnitude > 0.01f)
        {
            Vector3 targetPosition = _rb.position + _moveDirection * (moveSpeed * Time.fixedDeltaTime);
            _rb.MovePosition(targetPosition);
        }
    }

    private void RotatePlayer()
    {
        // 1. Naikkan threshold dari 0.01f ke 0.1f agar kebal dari input drift/mikro input WASD
        if (!_isAttacking && _moveInput.sqrMagnitude > 0.1f && _moveDirection.sqrMagnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_moveDirection);
            // Slerp memberikan transisi putaran yang lembut saat belok/serong
            _rb.rotation = Quaternion.Slerp(_rb.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime);
        }
        else
        {
            // 2. Matikan sisa gaya putar fisika Rigidbody saat karakter sedang diam
            if (_rb != null)
            {
                _rb.angularVelocity = Vector3.zero;
            }
        }
    }

    private void UpdateAnimation()
    {
        if (_animator == null) return;

        bool isMoving = _moveInput.sqrMagnitude > 0.01f;
        _animator.SetBool(IsRunHash, isMoving);
        _animator.SetBool(IsJumpHash, !_isGrounded);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 origin = transform.position + Vector3.up * 0.1f;
        Gizmos.DrawLine(origin, origin + Vector3.down * groundCheckDistance);
    }
    // --- FUNGSI SPAWN VFX TEBASAN ---

    // Fungsi ini paling bagus dipanggil via ANIMATION EVENT tepat di frame pedang menebas
    // public void PlaySlashVFX(int vfxIndex)
    // {
    //     if (slashVFXPrefabs == null || slashVFXPrefabs.Length == 0) return;

    //     // Pastikan index VFX valid
    //     if (vfxIndex >= 0 && vfxIndex < slashVFXPrefabs.Length && slashVFXPrefabs[vfxIndex] != null)
    //     {
    //         // Tentukan posisi spawn (Gunakan vfxSpawnPoint jika ada, atau posisi player)
    //         Vector3 spawnPos = vfxSpawnPoint != null ? vfxSpawnPoint.position : transform.position + transform.forward * 1f + Vector3.up * 1f;
    //         Quaternion spawnRot = vfxSpawnPoint != null ? vfxSpawnPoint.rotation : transform.rotation;

    //         // Instantiate VFX
    //         GameObject vfxInstance = Instantiate(slashVFXPrefabs[vfxIndex], spawnPos, spawnRot);

    //         // [Opsional] Jika VFX ingin nempel terus di rotasi karakter saat bergerak:
    //         // vfxInstance.transform.SetParent(transform);

    //         // Hapus VFX otomatis setelah 1.5 detik agar tidak menumpuk di Hierarchy
    //         Destroy(vfxInstance, 1.5f);
    //     }
    // }
}