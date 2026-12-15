using UnityEngine;

public class MID_Camera : MonoBehaviour
{
    [Header("Target & Offset")]
    public Transform target;          
    public Vector3 offset = new Vector3(0f, 1.5f, -3.5f); 

    [Header("Sensitivitas Mouse")]
    public float mouseSensitivity = 3.0f;
    public float pitchMin = -20f;     
    public float pitchMax = 60f;      

    [Header("Damping Filter (Anti-Jitter)")]
    [Tooltip("Waktu peredam getaran target. Makin besar makin halus/lambat (0.05f - 0.15f ideal).")]
    public float targetSmoothTime = 0.08f; 

    [Header("FPS Counter Settings")]
    public bool showFPS = true;
    public float updateInterval = 0.5f;
    
    private Vector3 _currentFollowVelocity;
    private Vector3 _smoothedTargetPosition;

    private float currentYaw = 0f;    
    private float currentPitch = 0f;  

    // Variabel kalkulasi FPS
    private float _accum = 0f;
    private int _frames = 0;
    private float _timeLeft;
    private float _fps;
    private GUIStyle _fpsStyle;

    void Start()
    {
        // Kursor dibiarkan TERLIHAT dan hanya dikurung di dalam jendela:
        // dengan Locked (kode lama) kursor hilang dan semua klik UI
        // (menu, tas, tombol) tidak pernah kena tombolnya.
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        Vector3 angles = transform.eulerAngles;
        currentYaw = angles.y;
        currentPitch = angles.x;

        if (target != null)
        {
            _smoothedTargetPosition = target.position;
        }

        // Setup tampilan FPS Counter
        _timeLeft = updateInterval;
        _fpsStyle = new GUIStyle();
        _fpsStyle.alignment = TextAnchor.UpperRight; // Pojok kanan atas
        _fpsStyle.fontSize = 20;                     // Ukuran font
        _fpsStyle.normal.textColor = Color.green;
        _fpsStyle.fontStyle = FontStyle.Bold;
    }

    void Update()
    {
        // Hitung nilai FPS per frame
        if (showFPS)
        {
            _timeLeft -= Time.unscaledDeltaTime;
            _accum += Time.unscaledDeltaTime * Time.timeScale;
            _frames++;

            if (_timeLeft <= 0.0f)
            {
                _fps = _frames / _accum;
                _timeLeft = updateInterval;
                _accum = 0.0f;
                _frames = 0;

                // Indikator warna dinamis
                if (_fps >= 50) _fpsStyle.normal.textColor = Color.green;
                else if (_fps >= 30) _fpsStyle.normal.textColor = Color.yellow;
                else _fpsStyle.normal.textColor = Color.red;
            }
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        // 1. TEORI FILTERING: Haluskan posisi target menggunakan SmoothDamp
        // Getaran mikro/jitter dari Rigidbody karakter disaring di sini
        _smoothedTargetPosition = Vector3.SmoothDamp(
            _smoothedTargetPosition, 
            target.position, 
            ref _currentFollowVelocity, 
            targetSmoothTime
        );

        // 2. Ambil input mouse
        currentYaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        currentPitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
        currentPitch = Mathf.Clamp(currentPitch, pitchMin, pitchMax);

        // 3. Hitung rotasi kamera
        Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

        // 4. Hitung posisi kamera berdasarkan target yang SUDAH DISARING getarannya
        Vector3 targetPosition = _smoothedTargetPosition + rotation * offset;

        // Terapkan posisi dan rotasi secara independen
        transform.position = targetPosition;
        transform.rotation = rotation;
    }

    void OnGUI()
    {
        if (!showFPS) return;

        // Layout teks FPS di pojok kanan atas
        float width = 200f;
        float height = 50f;
        float paddingRight = 15f;
        float paddingTop = 15f;

        Rect rect = new Rect(Screen.width - width - paddingRight, paddingTop, width, height);
        GUI.Label(rect, $"{_fps:F0} FPS", _fpsStyle);
    }
}