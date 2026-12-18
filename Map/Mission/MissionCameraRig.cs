using UnityEngine;
using UnityEngine.InputSystem;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Kamera gameplay dengan dua mode:
    ///   THIRD  - kamera orang ketiga di belakang pemain (mode default).
    ///   FIRST  - kamera orang pertama, dipakai HANYA saat dialog dengan NPC
    ///            dan saat menerima item.
    ///   CINEMA - posisi/rotasi tetap, dipakai untuk fly-over desa di ending.
    ///
    /// Memakai Input System baru (Mouse.current), bukan Input.GetAxis, karena
    /// project ini diset "Input System Package (New)" saja.
    /// </summary>
    public class MissionCameraRig : MonoBehaviour
    {
        public enum Mode { Third, First, Cinema }

        [Header("Target")]
        public Transform target;

        [Header("Orang ketiga")]
        public float distance = 4.6f;
        public float pivotHeight = 1.45f;
        public float followSmooth = 0.06f;
        public float minPitch = -28f;
        public float maxPitch = 62f;

        [Header("Orang pertama")]
        public float eyeHeight = 1.62f;
        public float firstPersonSmooth = 0.16f;
        [Tooltip("FOV saat dialog first person: lebih sempit = kamera terasa dekat ke lawan bicara.")]
        public float firstPersonFieldOfView = 50f;

        [Header("Mouse")]
        public float sensitivity = 0.13f;

        [Header("Kamera")]
        public float fieldOfView = 62f;

        public Camera Cam { get { return _cam; } }
        public Mode CurrentMode { get { return _mode; } }
        public float Yaw { get { return _yaw; } }

        private Camera _cam;
        private Mode _mode = Mode.Third;

        private float _yaw;
        private float _pitch = 12f;

        private Vector3 _posVel;
        private Vector3 _smoothedPivot;
        private Quaternion _rotVel;

        private Vector3 _firstLookAt;
        private Vector3 _cinemaPos;
        private Quaternion _cinemaRot;

        private bool _initialised;
        private float _listenerCheck = 1.5f;

        // ------------------------------------------------------------------

        public void Init(Transform player)
        {
            target = player;

            if (_cam == null)
            {
                _cam = GetComponent<Camera>();
                if (_cam == null) _cam = gameObject.AddComponent<Camera>();
            }
            _cam.fieldOfView = fieldOfView;
            _cam.nearClipPlane = 0.08f;
            _cam.farClipPlane = 900f;
            // depth tinggi: kamera misi HARUS merender paling akhir, di atas
            // kamera menu yang mungkin masih hidup di scene.
            _cam.depth = 10f;

            // Tag MainCamera supaya Camera.main menunjuk kamera gameplay.
            // Diperlukan health bar musuh (billboard) & efek yang mencari kamera
            // utama; kamera menu dimatikan di EnterWorldView jadi tidak bentrok.
            _cam.tag = "MainCamera";

            if (_cam.GetComponent<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();

            // HANYA SATU AudioListener boleh hidup. Tanpa ini Unity menulis
            // "There are 2 audio listeners in the scene" tiap frame (log
            // membengkak + frame drop).
            MissionCameraRig.EnsureSingleAudioListener(gameObject);

            _yaw = player != null ? player.eulerAngles.y : 0f;
            _pitch = 12f;
            _mode = Mode.Third;
            _initialised = true;

            if (target != null)
            {
                _smoothedPivot = target.position + Vector3.up * pivotHeight;
                ApplyImmediate();
            }
        }

        public void SetTarget(Transform player)
        {
            target = player;
            if (player != null) _smoothedPivot = player.position + Vector3.up * pivotHeight;
        }

        /// <summary>Matikan semua AudioListener lain supaya hanya satu yang aktif.</summary>
        public static void EnsureSingleAudioListener(GameObject keep)
        {
            AudioListener[] all = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                AudioListener l = all[i];
                if (l == null) continue;
                if (l.gameObject == keep) { l.enabled = true; continue; }
                if (l.enabled) l.enabled = false;
            }
        }

        private void ApplyImmediate()
        {
            if (target == null) return;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = _smoothedPivot + rot * new Vector3(0f, 0f, -distance);
            transform.rotation = rot;
        }

        // ------------------------------------------------------------------

        public void ExitToThirdPerson()
        {
            _mode = Mode.Third;
            if (target != null)
            {
                // pertahankan arah hadap supaya transisi tidak melompat
                _yaw = target.eulerAngles.y;
            }
        }

        public void EnterFirstPerson(Vector3 lookAtWorldPoint)
        {
            _mode = Mode.First;
            _firstLookAt = lookAtWorldPoint;
        }

        public void SetFirstLookAt(Vector3 lookAtWorldPoint)
        {
            _firstLookAt = lookAtWorldPoint;
        }

        public void SetCinema(Vector3 position, Quaternion rotation)
        {
            _mode = Mode.Cinema;
            _cinemaPos = position;
            _cinemaRot = rotation;
        }

        // ------------------------------------------------------------------
        // Getaran kamera (dipakai saat final boss meraung)
        // ------------------------------------------------------------------

        private float _shakeAmplitude;
        private float _shakeDuration;
        private float _shakeTime;
        private float _shakeSeed;

        /// <summary>Getarkan kamera selama <paramref name="duration"/> detik.</summary>
        public void Shake(float amplitude = 0.22f, float duration = 1.1f)
        {
            _shakeAmplitude = amplitude;
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTime = 0f;
            _shakeSeed = UnityEngine.Random.Range(0f, 100f);
        }

        public bool IsShaking { get { return _shakeTime < _shakeDuration; } }

        private void ApplyShake()
        {
            if (_shakeTime >= _shakeDuration) return;

            _shakeTime += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(1f - _shakeTime / _shakeDuration);   // meluruh
            float amp = _shakeAmplitude * k * k;

            float t = Time.unscaledTime * 27f + _shakeSeed;
            Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f,
                                         Mathf.PerlinNoise(0.7f, t) - 0.5f,
                                         0f) * (amp * 2f);

            transform.position += transform.right * offset.x + transform.up * offset.y;
            transform.rotation = transform.rotation * Quaternion.Euler(offset.y * 18f, offset.x * 18f, offset.x * 22f);
        }

        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            if (!_initialised) return;

            _listenerCheck -= Time.unscaledDeltaTime;
            if (_listenerCheck <= 0f)
            {
                _listenerCheck = 1.5f;
                EnsureSingleAudioListener(gameObject);
            }

            if (_mode == Mode.Cinema)
            {
                transform.position = Vector3.Lerp(transform.position, _cinemaPos, 1f - Mathf.Exp(-2.2f * Time.unscaledDeltaTime));
                transform.rotation = Quaternion.Slerp(transform.rotation, _cinemaRot, 1f - Mathf.Exp(-2.2f * Time.unscaledDeltaTime));
                ApplyShake();
                return;
            }

            if (target == null) return;

            ReadMouse();

            if (_mode == Mode.Third) UpdateThird(Time.deltaTime);
            else UpdateFirst(Time.deltaTime);

            ApplyShake();
        }

        private void ReadMouse()
        {
            if (Time.timeScale <= 0f) return;               // pause: jangan putar kamera

            Vector2 delta = Vector2.zero;
            if (Mouse.current != null) delta = Mouse.current.delta.ReadValue();

            if (delta.sqrMagnitude > 0.0001f)
            {
                _yaw += delta.x * sensitivity;
                _pitch -= delta.y * sensitivity;
                _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            }
        }

        private void UpdateThird(float dt)
        {
            // kembalikan FOV normal setelah dialog
            if (_cam != null && Mathf.Abs(_cam.fieldOfView - fieldOfView) > 0.01f)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, fieldOfView, 1f - Mathf.Exp(-6f * dt));

            Vector3 pivot = target.position + Vector3.up * pivotHeight;

            _smoothedPivot = Vector3.SmoothDamp(_smoothedPivot, pivot, ref _posVel, followSmooth);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desired = _smoothedPivot + rot * new Vector3(0f, 0f, -distance);

            // jangan tembus dinding
            RaycastHit hit;
            Vector3 dir = desired - _smoothedPivot;
            float len = dir.magnitude;
            if (len > 0.01f &&
                Physics.SphereCast(_smoothedPivot, 0.28f, dir / len, out hit, len, ~0, QueryTriggerInteraction.Ignore))
            {
                desired = _smoothedPivot + dir / len * Mathf.Max(0.9f, hit.distance - 0.1f);
            }

            transform.position = desired;
            transform.rotation = rot;
        }

        private void UpdateFirst(float dt)
        {
            // FOV lebih sempit: kamera benar-benar "dekat" ke wajah yang berdialog
            if (_cam != null && Mathf.Abs(_cam.fieldOfView - firstPersonFieldOfView) > 0.01f)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, firstPersonFieldOfView, 1f - Mathf.Exp(-6f * dt));

            Vector3 eye = target.position + Vector3.up * eyeHeight;

            Vector3 lookDir = _firstLookAt - eye;
            if (lookDir.sqrMagnitude < 0.0001f) lookDir = target.forward;
            Quaternion look = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            float k = 1f - Mathf.Exp(-9f * dt);
            transform.position = Vector3.Lerp(transform.position, eye, Mathf.Clamp01(k * 1.6f));
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(k * 1.4f));
        }

        /// <summary>Arah pandang datar kamera — dipakai MID_Player untuk gerak.</summary>
        public Transform MovementReference { get { return transform; } }
    }
}
