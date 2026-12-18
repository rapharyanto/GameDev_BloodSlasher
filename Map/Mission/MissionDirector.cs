using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using BloodSlasher.Story;
using BloodSlasher.Weather;
using EPCombat;

namespace BloodSlasher.Mission
{
    /// <summary>
    /// Mengatur seluruh gameplay di dalam scene Viking Village:
    ///   MISSION 1 -> MISSION 2 -> MISSION 3 -> ENDING.
    ///
    /// Cerita bab (prologue, judul misi, ending text) tetap dijalankan StoryFlow;
    /// director ini mengambil alih di antara bab-bab itu: memunculkan pemain,
    /// kamera orang ketiga, monster, NPC, dialog, item, dan menentukan ending.
    /// </summary>
    public class MissionDirector : MonoBehaviour
    {
        public static MissionDirector Instance { get; private set; }

        /// <summary>Daftar monster hidup (dipakai warga untuk tahu harus lari ke mana).</summary>
        public static readonly System.Collections.Generic.List<Transform> EnemyTransforms =
            new System.Collections.Generic.List<Transform>();

        // ------------------------------------------------------------------
        // Referensi UI / kamera
        // ------------------------------------------------------------------

        private MissionHud _hud;
        private MissionInventoryUI _inventory;
        private MissionDialogueUI _dialogue;
        private MissionPauseMenu _pause;
        private MissionCameraRig _rig;
        private CanvasGroup _fade;

        // panel buff kiri-tengah, bar nyawa bos, dan popup tutorial
        private MissionBuffHud _buffHud;
        private MissionBossBar _bossBar;
        private MissionTutorialPopup _tutorial;
        private bool _tutorialOpen;

        /// <summary>
        /// Urutan render normal tabir hitam misi. SENGAJA di bawah StoryCanvas (200)
        /// milik narasi, supaya teks ending tetap terbaca di atasnya.
        /// </summary>
        private const int MissionFadeSortingOrder = 140;

        /// <summary>
        /// Urutan render tabir hitam saat blackout ending: paling atas, supaya
        /// tidak ada crosshair/HUD gameplay yang tembus di atas layar hitam.
        /// </summary>
        private const int EndingBlackoutSortingOrder = 5000;
        // ------------------------------------------------------------------
        // Referensi dunia
        // ------------------------------------------------------------------

        private GameObject _player;
        private GameObject _enemyTemplate;
        private MID_Player _midPlayer;
        private MissionPlayerFx _playerFx;
        private MissionBounds _bounds;
        private EPCombat.HeroAttackHitbox _hitbox;
        private PlayerInput _playerInput;
        private Health _playerHealth;
        private HeroDeath _heroDeath;
        private Rigidbody _playerRb;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Health> _enemyHealths = new List<Health>();

        private GameObject _marker;
        private bool _showDistance;
        private int _lastMetres = -1;

        // template prefab yang dipasang di scene (bukan Resources)
        public GameObject _blacksmithTemplate;
        public GameObject _stoneTemplate;
        public GameObject[] villagerTemplates;   // 4 prefab peasant (Mission_Asset)
        public GameObject bottleTemplate;        // botol ramuan healing
        public GameObject charmTemplate;         // botol Ancestral Blood Charm
        public GameObject _updaterPrefab;
        private GameObject _hudCanvas;

        private bool _gameplayActive;
        private bool _endingPhase;
        private bool _lastAllowPause;

        [Tooltip("Kalau true (default), kursor DISEMBUNYIKAN & dikunci selama bermain " +
                 "(mouse look klasik). Kursor baru muncul saat pause (ESC). " +
                 "Kalau false, kursor selalu terlihat seperti sebelumnya.")]
        public bool lockCursorDuringPlay = true;

        private int _aliveEnemies;
        private bool _playerDead;
        private bool _built;

        public StoryEnding Ending { get; private set; }

        /// <summary>Tahap terakhir yang dijalankan (untuk debug / cek cepat).</summary>
        public string debugStage = "idle";

        /// <summary>Rata-rata FPS 1 detik terakhir (debug performa).</summary>
        public float fpsAverage;

        private float _fpsAccum;
        private int _fpsFrames;

        // ------------------------------------------------------------------
        // Posisi dunia — diukur langsung di scene Viking Village
        // ------------------------------------------------------------------

        // Pemain spawn DI LUAR gerbang yang diapit dua menara pf_build_tower_02
        // (menara 15.5,-39.3 dan 25.3,-38.2; gerbang pf_build_gate_01 di
        // 20.4,-38.8). Pemain berdiri di luar, lalu berjalan masuk.
        private static readonly Vector3 SpawnPoint = new Vector3(20.4f, 5.6f, -47f);

        // begitu pemain melewati garis gerbang ini, misi 1 baru muncul
        private const float GateInnerZ = -36f;

        // Mission 1: rumah blacksmith = pf_build_barracks_01 (28.1, -19.8)
        private static readonly Vector3 BlacksmithHouse = new Vector3(28.1f, 5.9f, -19.8f);
        private static readonly Vector3 BlacksmithFront = new Vector3(28.1f, 5.7f, -31f);

        // Mission 2: dermaga, di antara dua jembatan prop_boardwalk_01
        // (jembatan di -21.2,34.8 dan 9.6,28.2), di depan pf_build_boat_03
        // (-14.8,30.7) dan pf_shed_10 (-7.8,28.9).
        private static readonly Vector3 DocksCenter = new Vector3(-6.5f, 2.3f, 24.5f);
        private static readonly Vector3 ChiefSpot = new Vector3(-6.5f, 2.3f, 22.2f);

        // Mission 3: lahan kosong luas di barat, antara build_boat_01 (-73.8,33.5)
        // dan pf_build_crane_02 (-57.6,30.3).
        private static readonly Vector3 AltarCenter = new Vector3(-68f, 3.8f, 29f);

        private const int Mission1Enemies = 4;
        private const int Mission2Enemies = 9;
        private const int VillagerCount = 12;

        // ------------------------------------------------------------------
        // Audio
        // ------------------------------------------------------------------

        private AudioSource _uiSfx;
        private AudioSource _audioRoot;
        private AudioSource _ambience;      // hujan / pagi cerah (loop)
        private AudioSource _panicSource;   // teriakan warga Mission 2

        // efek dari Assets/Mission_Asset/Sound Effect (sudah dikonversi ke .ogg
        // dan disalin ke Resources/Mission supaya bisa dimuat runtime)
        private AudioClip _knock, _help, _crowd, _chime, _sting, _tick, _bossVoice;
        private AudioClip _doorSlam, _smithScream, _bossRoar, _rainBgm, _sunnyDay, _villagerPanic;

        // suara dialog (TTS) per baris
        private AudioClip[] _smithVoice, _chiefVoice, _bossLinesVoice;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ==================================================================
        // Build
        // ==================================================================

        public void Build()
        {
            if (_built) return;
            _built = true;

            // Semua UI misi dikumpulkan di satu child supaya bisa dibuang utuh
            // saat kembali ke main menu (tanpa menumpuk komponen).
            GameObject uiRoot = new GameObject("MissionUI");
            uiRoot.transform.SetParent(transform, false);
            _uiRoot = uiRoot;

            _hud = uiRoot.AddComponent<MissionHud>();
            _hud.Build();

            _inventory = uiRoot.AddComponent<MissionInventoryUI>();
            _inventory.Build();

            _dialogue = uiRoot.AddComponent<MissionDialogueUI>();
            _dialogue.Build();

            // panel status buff di kiri-tengah (isi item yang dipakai)
            _buffHud = uiRoot.AddComponent<MissionBuffHud>();
            _buffHud.Build();

            // bar nyawa bos: satu bar memanjang di tengah atas
            _bossBar = uiRoot.AddComponent<MissionBossBar>();
            _bossBar.Build();

            // popup tutorial yang muncul sekali di awal gameplay
            _tutorial = uiRoot.AddComponent<MissionTutorialPopup>();
            _tutorial.Build();

            _pause = uiRoot.AddComponent<MissionPauseMenu>();
            _pause.Build();
            _pause.onBackToMainMenu = BackToMainMenu;
            _pause.onPauseChanged = OnPauseChanged;
            _pause.allowToggle = false;

            BuildAudio();
            BuildFadeCanvas();
        }

        private GameObject _uiRoot;

        private void BuildAudio()
        {
            GameObject go = new GameObject("MissionAudio");
            go.transform.SetParent(transform, false);
            _audioRoot = go.AddComponent<AudioSource>();
            _audioRoot.playOnAwake = false;
            _audioRoot.spatialBlend = 0f;

            _uiSfx = go.AddComponent<AudioSource>();
            _uiSfx.playOnAwake = false;
            _uiSfx.spatialBlend = 0f;
            _uiSfx.volume = 0.85f;

            _knock = Resources.Load<AudioClip>("Mission/knock_door");
            _help = Resources.Load<AudioClip>("Mission/help_call_male");     // suara laki-laki, sekali
            if (_help == null) _help = Resources.Load<AudioClip>("Mission/help_call");
            _crowd = Resources.Load<AudioClip>("Mission/crowd_scream");
            _chime = Resources.Load<AudioClip>("Mission/item_chime");
            _sting = Resources.Load<AudioClip>("Mission/popup_sting");
            _tick = Resources.Load<AudioClip>("Mission/quest_tick");
            _bossVoice = Resources.Load<AudioClip>("Mission/boss_voice");

            // --- Sound Effect yang diminta (Assets/Mission_Asset/Sound Effect) ---
            _doorSlam = Resources.Load<AudioClip>("Mission/door_slam");
            _smithScream = Resources.Load<AudioClip>("Mission/blacksmith_scream");
            _bossRoar = Resources.Load<AudioClip>("Mission/final_boss_roar");
            _rainBgm = Resources.Load<AudioClip>("Mission/rain_bgm_sound");
            _sunnyDay = Resources.Load<AudioClip>("Mission/sunny_day");
            _villagerPanic = Resources.Load<AudioClip>("Mission/villager_panic");

            // --- suara dialog (dibuat dengan TTS, satu klip per baris) ---
            _smithVoice = LoadVoices("smith_", MissionText.BlacksmithLines.Length);
            _chiefVoice = LoadVoices("chief_", MissionText.ChiefLines.Length);
            _bossLinesVoice = LoadVoices("boss_", MissionText.BossLines.Length);

            // ambience desa: hujan badai yang sama dengan prologue
            GameObject amb = new GameObject("MissionAmbience");
            amb.transform.SetParent(transform, false);
            _ambience = amb.AddComponent<AudioSource>();
            _ambience.playOnAwake = false;
            _ambience.loop = true;
            _ambience.spatialBlend = 0f;
            _ambience.volume = 0.45f;
            _ambience.clip = _rainBgm;

            if (_knock == null) Debug.LogWarning("[Mission] knock_door tidak ditemukan di Resources/Mission");
            if (_help == null) Debug.LogWarning("[Mission] help_call tidak ditemukan di Resources/Mission");
            if (_doorSlam == null) Debug.LogWarning("[Mission] door_slam tidak ditemukan di Resources/Mission");
            if (_smithScream == null) Debug.LogWarning("[Mission] blacksmith_scream tidak ditemukan di Resources/Mission");
        }

        /// <summary>Memuat klip suara dialog: Resources/Mission/Voice/&lt;prefix&gt;1..N.</summary>
        private static AudioClip[] LoadVoices(string prefix, int count)
        {
            AudioClip[] clips = new AudioClip[count];
            for (int i = 0; i < count; i++)
            {
                clips[i] = Resources.Load<AudioClip>("Mission/Voice/" + prefix + (i + 1));
                if (clips[i] == null)
                    Debug.LogWarning("[Mission] suara dialog hilang: " + "Mission/Voice/" + prefix + (i + 1));
            }
            return clips;
        }

        /// <summary>Layar hitam milik gameplay (di bawah narasi cerita).</summary>
        private void BuildFadeCanvas()
        {
            Canvas old = null;
            Canvas[] canvases = GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i].name == "MissionFadeCanvas") old = canvases[i];
            if (old != null) Destroy(old.gameObject);

            Canvas canvas = StoryUiStyle.CreateCanvas("MissionFadeCanvas", transform, MissionFadeSortingOrder);
            GameObject img = new GameObject("Fade", typeof(RectTransform));
            img.transform.SetParent(canvas.transform, false);
            StoryUiStyle.Stretch(img.GetComponent<RectTransform>());

            UnityEngine.UI.Image image = img.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0f, 0f, 0f, 1f);
            image.raycastTarget = false;

            _fade = img.AddComponent<CanvasGroup>();
            _fade.alpha = 0f;
            _fade.blocksRaycasts = false;
        }

        // ==================================================================
        // Persiapan dunia
        // ==================================================================

        /// <summary>
        /// Cari objek scene berdasarkan nama, TERMASUK yang sedang non-aktif
        /// (MissionPlayer & MissionEnemyTemplate sengaja dimatikan di menu).
        /// GameObject.Find tidak bisa menemukan objek non-aktif.
        /// </summary>
        private static GameObject FindSceneObject(string name)
        {
            GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name) return all[i];
            }
            return null;
        }

        private bool PrepareWorld()
        {
            if (_player == null)
            {
                _player = FindSceneObject("MissionPlayer");
                if (_player == null)
                {
                    Debug.LogError("[Mission] GameObject 'MissionPlayer' tidak ditemukan di scene.");
                    return false;
                }
            }

            if (_enemyTemplate == null) _enemyTemplate = FindSceneObject("MissionEnemyTemplate");
            if (_blacksmithTemplate == null) _blacksmithTemplate = FindSceneObject("MissionBlacksmithTemplate");
            if (_stoneTemplate == null) _stoneTemplate = FindSceneObject("MissionStoneTemplate");
            if (bottleTemplate == null) bottleTemplate = FindSceneObject("MissionBottleTemplate");
            if (charmTemplate == null) charmTemplate = FindSceneObject("MissionCharmTemplate");

            if (villagerTemplates == null || villagerTemplates.Length == 0)
            {
                List<GameObject> vs = new List<GameObject>();
                for (int i = 1; i <= 4; i++)
                {
                    GameObject t = FindSceneObject("MissionVillagerTemplate" + i);
                    if (t != null) vs.Add(t);
                }
                if (vs.Count > 0) villagerTemplates = vs.ToArray();
            }
            if (_updaterPrefab == null) _updaterPrefab = FindSceneObject("MissionUpdater");
            if (_hudCanvas == null) _hudCanvas = FindSceneObject("MissionHudCanvas");

            // DrakkarUpdater HARUS hidup sebelum trail pedang dipakai: DrakkarTrail
            // menumpang di LateUpdate-nya untuk menggambar. Dulu objek ini sengaja
            // dimatikan karena trail pemain dibuang (StripDemoTrail); sekarang
            // trail pedang memang dipakai, jadi updater-nya dinyalakan.
            if (_updaterPrefab != null && !_updaterPrefab.activeSelf)
            {
                _updaterPrefab.SetActive(true);
                Debug.Log("[Mission] DrakkarUpdater (MissionUpdater) dinyalakan untuk trail pedang.");
            }

            _midPlayer = _player.GetComponent<MID_Player>();
            _playerInput = _player.GetComponent<PlayerInput>();
            _playerHealth = _player.GetComponent<Health>();
            _heroDeath = _player.GetComponent<HeroDeath>();
            _playerRb = _player.GetComponent<Rigidbody>();
            _hitbox = _player.GetComponent<EPCombat.HeroAttackHitbox>();

            // efek pedang menyala / aura merah (dipakai saat pusaka dipakai)
            if (_playerFx == null) _playerFx = _player.GetComponent<MissionPlayerFx>();
            if (_playerFx == null) _playerFx = _player.AddComponent<MissionPlayerFx>();

            // pembatas map: tidak boleh masuk air / mendaki gunung
            if (_bounds == null) _bounds = _player.GetComponent<MissionBounds>();
            if (_bounds == null) _bounds = _player.AddComponent<MissionBounds>();
            if (_bounds != null)
            {
                _bounds.Init(_player.transform);
                _bounds.onBlocked = OnBoundaryBlocked;
            }

            if (_rig == null && _player != null)
            {
                GameObject camGo = new GameObject("MissionCamera");
                camGo.transform.SetParent(transform, false);
                _rig = camGo.AddComponent<MissionCameraRig>();
                _rig.Init(_player.transform);

                if (_midPlayer != null) _midPlayer.cameraTransform = _rig.transform;
                if (_playerInput != null) _playerInput.camera = _rig.Cam;
            }

            if (_playerHealth != null)
            {
                // seimbangkan dengan 4-9 monster (12 dmg / 2.4s)
                _playerHealth.maxHealth = 150f;
                _playerHealth.ResetHealth();

                _playerHealth.Died -= OnPlayerDied;
                _playerHealth.Died += OnPlayerDied;
                _playerHealth.Damaged -= OnPlayerDamaged;
                _playerHealth.Damaged += OnPlayerDamaged;
            }

            // MissionUpdater (DrakkarUpdater) sengaja TIDAK dinyalakan: pemain
            // memakai DashTrail biasa, bukan DrakkarTrail, sehingga updater itu
            // hanya memunculkan NullReferenceException tiap frame.
            return true;
        }

        /// <summary>Matikan kamera menu, sembunyikan canvas menu, nyalakan kamera gameplay.</summary>
        private void EnterWorldView()
        {
            // kamera menu (CameraLoop) dimatikan supaya kamera misi yang dipakai
            Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                Camera c = cams[i];
                if (c == null) continue;
                if (_rig != null && c.gameObject == _rig.gameObject) continue;
                c.enabled = false;
                AudioListener al = c.GetComponent<AudioListener>();
                if (al != null) al.enabled = false;
            }

            GameObject menu = GameObject.Find("Menu");
            if (menu != null) menu.SetActive(false);

            // Rig kamera menu (CameraLoop + ControlSwitch) dimatikan total:
            // ControlSwitch bisa menyalakan kembali kameranya setiap frame.
            GameObject menuCams = GameObject.Find("Cameras");
            if (menuCams != null) menuCams.SetActive(false);

            Cursor.lockState = lockCursorDuringPlay ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursorDuringPlay;
        }

        /// <summary>
        /// Optimasi saat masuk kamera pemain: scene Viking Village berat
        /// (hujan puluhan ribu partikel + ripple raycast 3000/detik + planar
        /// reflection + shadow jarak jauh). Saat bermain kamera berada DI DALAM
        /// volume hujan, jadi overdraw dan beban GPU naik drastis.
        /// </summary>
        private void ApplyGameplayPerformance(bool gameplay)
        {
            // 1. Batasi FPS. MID_Player mematikan vsync dan membiarkan FPS tanpa
            //    batas; di laptop itu memicu throttling dan terasa patah-patah.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = gameplay ? 120 : -1;

            // 2. Jarak bayangan 150 m -> 70 m saat bermain.
            QualitySettings.shadowDistance = gameplay ? 70f : 150f;

            StormNightWeather weather = FindFirstObjectByType<StormNightWeather>(FindObjectsInactive.Include);
            if (weather != null)
            {
                // 3. Ripple hujan = ribuan raycast per detik. Dimatikan saat
                //    bermain; hujan tetap terlihat.
                weather.rainSplashEnabled = !gameplay;

                // 4. Kepadatan tetes diturunkan sedikit di dalam area bermain.
                weather.SetRainIntensity(gameplay ? 0.55f : 1f);
            }
        }

        private void ExitWorldView()
        {
            GameObject menu = GameObject.Find("Menu");
            if (menu != null) menu.SetActive(true);

            // kembalikan AudioListener ke kamera menu, kalau tidak menu jadi bisu
            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                AudioListener l = listeners[i];
                if (l == null) continue;
                if (_rig != null && l.gameObject == _rig.gameObject) { l.enabled = false; continue; }
                l.enabled = true;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ActivatePlayer(Vector3 position, float yaw)
        {
            if (_player == null) return;

            // buang sisa trail demo Drakkar (penyebab NullReferenceException
            // setiap kali pemain menyerang -> game seperti ter-pause)
            // Catatan: sekarang trail pedang pemain DIPAKAI (DrakkarTrail asli),
            // jadi jangan dibuang — cukup dirapikan & disambungkan.
            MissionTrailCleanup.EnablePlayerTrail(_player);

            _player.transform.position = Grounded(position) + Vector3.up * 0.05f;
            _player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _player.SetActive(true);

            if (_playerRb != null)
            {
                _playerRb.linearVelocity = Vector3.zero;
                _playerRb.angularVelocity = Vector3.zero;
            }

            if (_rig != null)
            {
                _rig.SetTarget(_player.transform);
                _rig.ExitToThirdPerson();
            }
        }

        // ==================================================================
        // Titik masuk yang dipanggil StoryFlow
        // ==================================================================

        /// <summary>Fade dari layar hitam ke gameplay (dipakai setelah bab Mission 1).</summary>
        public IEnumerator BeginGameplay()
        {
            // layar langsung hitam (narasi bab baru saja selesai) supaya tidak
            // ada satu frame dunia yang terlihat sebelum fade-in dimulai.
            if (_fade != null) _fade.alpha = 1f;

            if (!PrepareWorld())
            {
                Ending = StoryEnding.Happy;
                yield break;
            }

            SetWeather(storm: true);
            EnterWorldView();
            ActivatePlayer(SpawnPoint, 0f);   // menghadap gerbang (+Z)

            ApplyGameplayPerformance(true);
            _gameplayActive = true;
            _endingPhase = false;

            // HUD nyawa milik project (Canvas.prefab: healthBar_Red/Blue + HeroHUD)
            if (_hudCanvas != null) _hudCanvas.SetActive(true);

            _hud.SetVisible(true);
            _hud.ClearObjective();               // belum ada kata "misi" sebelum lewat gerbang
            _inventory.SetVisible(true);
            _inventory.onUseItem = UseItem;      // klik slot = pakai item
            if (_buffHud != null) _buffHud.SetVisible(true);

            _pause.SetVisible(true);             // ikon pause hanya di dalam gameplay
            _pause.allowToggle = true;

            // hujan badai ikut terdengar di dalam gameplay (bukan cuma di prologue)
            if (_ambience != null && _rainBgm != null)
            {
                _ambience.clip = _rainBgm;
                _ambience.volume = 0.55f;      // cukup jelas, tidak menenggelamkan dialog
                _ambience.loop = true;
                if (!_ambience.isPlaying) _ambience.Play();
            }

            yield return FadeScreen(1f, 0f, 1.2f);
            yield return new WaitForSecondsRealtime(0.4f);

            // ---- TUTORIAL ----
            // Muncul SEKALI di sini: pemain sudah spawn di peta, tapi misi 1
            // belum berjalan (gerbang belum dilewati). Setelah CONTINUE ditekan,
            // gameplay langsung jalan: silakan ke blacksmith & bunuh 4 monster.
            yield return ShowTutorial();

            debugStage = "gameplay-begun";
        }

        /// <summary>
        /// Menampilkan popup tutorial kontrol, lalu menunggu tombol CONTINUE.
        /// Selama popup terbuka: pemain dibekukan (tidak bisa jalan/nyerang),
        /// kursor ditampilkan supaya tombolnya bisa diklik, dan ESC-pause
        /// dimatikan. Setelah ditutup semuanya dikembalikan seperti semula.
        /// </summary>
        private IEnumerator ShowTutorial()
        {
            if (_tutorial == null) yield break;

            _tutorialOpen = true;
            FreezePlayer(true);
            if (_pause != null) _pause.allowToggle = false;

            // kursor harus kelihatan: tombol CONTINUE butuh klik mouse
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_tutorial.Sounds == null) _tutorial.Sounds = new MissionTutorialPopup.SoundRefs();
            _tutorial.Sounds.Source = _uiSfx;
            _tutorial.Sounds.Click = _tick;

            yield return _tutorial.ShowAndWait();

            _tutorialOpen = false;
            FreezePlayer(false);
            if (_pause != null) _pause.allowToggle = true;
            ApplyGameplayCursor(false);
            debugStage = "tutorial-done";
        }

        /// <summary>Menjalankan misi 1..3 lalu menyimpan hasilnya di Ending.</summary>
        public IEnumerator RunMissions()
        {
            yield return Mission1();
            yield return Mission2();
            yield return Mission3();
        }

        // ==================================================================
        // MISSION 1
        // ==================================================================

        private IEnumerator Mission1()
        {
            // --- Misi BARU muncul setelah pemain masuk melewati gerbang ---
            // Sebelum lewat gerbang layar benar-benar bersih dari kata "misi".
            _lastCheckpoint = SpawnPoint;
            debugStage = "m1-wait-gate";

            yield return WaitUntil(() => playerPos.z > GateInnerZ, 240f);

            // --- titik dunia diambil dari EMPTY OBJECT milik desainer ---
            //   "BSmith"     -> tempat blacksmith (hijau)
            //   "Mission1".. -> 4 titik monster (merah)
            // Kalau empty-nya tidak ada, dipakai posisi lama di kode.
            Vector3 smithSpot = AnchorPos("BSmith", BlacksmithFront);
            Vector3[] monsterSpots = MissionMarkers(BlacksmithFront, Mission1Enemies);

            // begitu melewati gerbang: teks misi muncul BERSAMAAN dengan gedoran pintu
            _hud.SetObjective(MissionText.M1Chapter, MissionText.M1Title, MissionText.M1ObjectiveGo);
            _hud.PulseObjective();
            _hud.SetHint(MissionText.M1Hint);
            _showDistance = true;
            SetMarker(smithSpot);
            // panah penunjuk arah: selalu mengarah ke blacksmith selama misi 1
            _hud.SetObjectiveArrow(smithSpot, _player != null ? _player.transform : null,
                                   _rig != null ? _rig.Cam : null);
            debugStage = "m1-objective";

            // --- blacksmith SUDAH ADA di titik BSmith, menunduk ketakutan ---
            GameObject smith = MissionActorFactory.BuildNpcFromPrefab(
                _blacksmithTemplate, MissionActorFactory.NpcLook.Blacksmith, null,
                smithSpot + Vector3.up * 0.1f);

            if (smith == null)
            {
                smith = MissionActorFactory.BuildNpc(NpcKind.Blacksmith, 0);
                smith.transform.position = smithSpot;
            }

            Vector3 toGate = (SpawnPoint - smith.transform.position);
            toGate.y = 0f;
            if (toGate.sqrMagnitude > 0.01f)
                smith.transform.rotation = Quaternion.LookRotation(toGate.normalized, Vector3.up);

            // tubuh fisik (Rigidbody + CapsuleCollider) + pose nunduk ketakutan
            SetupCoweringBlacksmith(smith);
            _spawned.Add(smith);

            // --- 4 monster berdiri TEPAT di marker "Mission1..." ---
            // AI-nya belum dinyalakan: mereka mengurung blacksmith dulu, baru
            // menyerang setelah pemain sampai di dekat rumah.
            SpawnWaveAt(monsterSpots, 1f, 12f, 1f, false);
            _hud.SetCounter(0, monsterSpots.Length);

            // --- gedoran pintu 2x + teriakan blacksmith menyusul ---
            // alur suara: GEDOR-GEDOR -> JERITAN (bukan 3x seperti sebelumnya)
            for (int i = 0; i < 2; i++)
            {
                PlayWorld(_doorSlam != null ? _doorSlam : _knock,
                          BlacksmithHouse + Vector3.up * 1.6f, 1f, 55f);
                yield return new WaitForSecondsRealtime(0.65f);
            }

            yield return new WaitForSecondsRealtime(0.25f);
            PlayWorld(_smithScream, BlacksmithHouse + Vector3.up * 1.7f, 0.95f, 50f);
            yield return new WaitForSecondsRealtime(1.2f);
            debugStage = "m1-knock-done";

            // --- pemain berjalan ke rumah; monster mulai menyerang ---
            yield return WaitUntil(() => Horiz(playerPos, smithSpot) < 13f, 180f);

            debugStage = "m1-arrived";

            ClearMarker();
            _showDistance = false;

            _hud.SetObjectiveText(MissionText.M1ObjectiveFight);
            _hud.PulseObjective();
            _hud.SetHint(string.Empty);

            WakeWave();
            // ramuan healing berserakan di sekitar rumah blacksmith
            SpawnPotions(4, smithSpot, 6f, 20f);
            debugStage = "m1-fight";

            // blacksmith menjerit ketakutan selama monster masih hidup
            Coroutine scream = StartCoroutine(ScreamWhileUnderAttack(smith));
            yield return WaitUntil(() => _aliveEnemies <= 0, 420f);
            if (scream != null) StopCoroutine(scream);

            debugStage = "m1-cleared";

            // blacksmith sudah aman: panah penunjuk arah ke dia tidak diperlukan lagi
            _hud.ClearObjectiveArrow();

            // --- blacksmith BERDIRI TEGAK, lalu kamera ke arahnya ---
            FearPose fear = smith != null ? smith.GetComponent<FearPose>() : null;
            if (fear != null) fear.crouching = false;
            yield return new WaitForSecondsRealtime(1.4f);

            NpcActor smithActorLook = smith.GetComponent<NpcActor>();
            if (smithActorLook != null) smithActorLook.FacePoint(playerPos);

            // item melayang di depan blacksmith (batu LowlyPoly + api)
            GameObject stone = MissionActorFactory.BuildFlintstoneFromStone(_stoneTemplate, null, Vector3.zero);
            if (stone == null) stone = MissionActorFactory.BuildFlintstone(null, Vector3.zero);

            stone.transform.SetParent(null, true);
            stone.transform.position = smith.transform.position + smith.transform.up * 1.25f + smith.transform.forward * 0.75f;
            stone.transform.localScale = Vector3.zero;
            _spawned.Add(stone);

            // --- dialog + popup "You receive Runic Flintstone" (tetap first person) ---
            NpcActor smithActor = BeginFirstPerson(smith);

            // BeginFirstPerson sudah memutar badan NPC menghadap pemain, tapi
            // FearPose menulis transform.localRotation tiap frame -> tanpa
            // sinkronisasi ini blacksmith balik menghadap gerbang saat bicara.
            FearPose smithFear = smith != null ? smith.GetComponent<FearPose>() : null;
            if (smithFear != null) smithFear.SyncBaseRotation();

            yield return new WaitForSecondsRealtime(0.7f);
            yield return _dialogue.Play(MissionText.BlacksmithSpeaker, MissionText.BlacksmithLines, _smithVoice);
            yield return GiveItem(MissionItem.Flintstone, stone);
            if (smithActor != null) { smithActor.speaking = false; smithActor.lookTarget = null; }
            EndFirstPerson();

            yield return new WaitForSecondsRealtime(0.4f);

            _hud.SetObjective(MissionText.M2Chapter, MissionText.M2Title, MissionText.M2ObjectiveGo);
            _hud.ShowSubtitle(StoryText.Mission2Intro, 6.5f);
            yield return new WaitForSecondsRealtime(2.2f);
        }

        /// <summary>Teriakan blacksmith berulang selama monster masih menyerang.</summary>
        private IEnumerator ScreamWhileUnderAttack(GameObject smith)
        {
            float first = 0.6f;
            yield return new WaitForSecondsRealtime(first);

            int plays = 0;
            while (_aliveEnemies > 0 && plays < 6 && smith != null)
            {
                PlayWorld(_smithScream, smith.transform.position + Vector3.up * 1.6f, 0.9f, 45f);
                plays++;
                yield return new WaitForSecondsRealtime(3.4f);
            }
        }

        // ==================================================================
        // MISSION 2
        // ==================================================================

        private IEnumerator Mission2()
        {
            _hud.SetObjective(MissionText.M2Chapter, MissionText.M2Title, MissionText.M2ObjectiveGo);
            _hud.SetHint(MissionText.M2Hint);
            _hud.PulseObjective();
            _lastCheckpoint = DocksCenter + new Vector3(0f, 0f, -8f);

            _showDistance = true;
            SetMarker(DocksCenter);
            _hud.SetObjectiveArrow(DocksCenter, _player != null ? _player.transform : null,
                                   _rig != null ? _rig.Cam : null);

            // teriakan warga yang berlarian ketakutan (loop, makin keras saat mendekat)
            AudioClip panicClip = _villagerPanic != null ? _villagerPanic : _crowd;
            _panicSource = PlayWorldLoop(panicClip, DocksCenter + Vector3.up * 2f, 0.60f, 10f, 75f);

            yield return WaitUntil(() => Horiz(playerPos, DocksCenter) < 22f, 240f);

            ClearMarker();
            _showDistance = false;

            // warga sudah berlarian sebelum pemain tiba
            SpawnVillagers(DocksCenter, VillagerCount);

            _hud.SetObjectiveText(MissionText.M2ObjectiveFight);
            _hud.PulseObjective();
            // petunjuk memakai Runic Flintstone (attack speed) — sesuai permintaan
            _hud.SetHint(MissionText.M2UseFlint);
            _hud.ShowSubtitle(MissionText.M2FlintToast, 9f);

            SpawnWave(Mission2Enemies, DocksCenter, 6f, 15f, 1f, 12f, 1.05f);
            _hud.SetCounter(0, Mission2Enemies);

            // PENUNJUK ARAH: satu panah untuk SETIAP monster yang masih hidup.
            // Panah dibaca ulang tiap frame dari MissionDirector.EnemyTransforms,
            // jadi monster yang mati otomatis hilang panahnya.
            _hud.SetObjectiveArrowEnemies(_player != null ? _player.transform : null,
                                         _rig != null ? _rig.Cam : null);
            debugStage = "m2-fight";

            // ramuan healing berserakan di area dermaga
            SpawnPotions(5, DocksCenter, 8f, 24f);

            yield return WaitUntil(() => _aliveEnemies <= 0, 600f);
            debugStage = "m2-cleared";

            yield return new WaitForSecondsRealtime(1f);

            // --- warga dan kepala desa berkumpul di TENGAH DUA JEMBATAN ---
            yield return GatherVillage();

            yield return new WaitForSecondsRealtime(0.8f);

            _hud.SetObjective(MissionText.M3Chapter, MissionText.M3Title, MissionText.M3ObjectiveGo);
            _hud.ShowSubtitle(StoryText.Mission3Intro, 7f);

            // ---- PENUNJUK ARAH KE MISI 3 ----
            // Misi 2 selesai -> langsung ada panah + tiang cahaya ke batu altar
            // di barat. Sebelumnya setelah misi 2 tidak ada petunjuk arah sama
            // sekali, jadi pemain harus menebak ke mana harus pergi.
            _showDistance = true;
            SetMarker(AltarCenter);
            _hud.SetObjectiveArrow(AltarCenter, _player != null ? _player.transform : null,
                                   _rig != null ? _rig.Cam : null);
            _hud.PulseObjective();

            yield return new WaitForSecondsRealtime(2f);
        }

        // ==================================================================
        // MISSION 3
        // ==================================================================

        private IEnumerator Mission3()
        {
            _hud.SetObjective(MissionText.M3Chapter, MissionText.M3Title, MissionText.M3ObjectiveGo);
            _hud.SetHint(MissionText.M3Hint);
            _hud.PulseObjective();
            _lastCheckpoint = AltarCenter + new Vector3(0f, 0f, 14f);

            GameObject altar = MissionActorFactory.BuildAltar(null, Grounded(AltarCenter), 7f);
            _spawned.Add(altar);

            _showDistance = true;
            SetMarker(AltarCenter);

            // panah ke altar juga dipasang di sini, supaya misi 3 tetap punya
            // penunjuk arah walau dimasuki langsung (skipToMission)
            _hud.SetObjectiveArrow(AltarCenter, _player != null ? _player.transform : null,
                                   _rig != null ? _rig.Cam : null);

            yield return WaitUntil(() => Horiz(playerPos, AltarCenter) < 18f, 300f);

            ClearMarker();
            _showDistance = false;
            _hud.ClearObjectiveArrow();

            // --- final boss muncul ---
            GameObject boss = SpawnBoss(AltarCenter + (playerPos - AltarCenter).normalized * 5f);

            // Bar nyawa bos: SATU bar memanjang di tengah atas layar (bukan bar
            // kecil di atas kepala). Langsung muncul saat bos hadir.
            if (_bossBar != null)
            {
                Health bossBarHealth = boss != null ? boss.GetComponent<Health>() : null;
                _bossBar.Show(bossBarHealth, MissionText.BossSpeaker);
            }

            // Hitungan misi 3 HANYA bos: 0/1 (bukan 0/2). Tidak ada monster
            // kecil lagi di arena, jadi totalnya 1.
            _currentWaveTotal = 1;
            _aliveEnemies = boss != null ? 1 : 0;
            _hud.SetCounter(0, 1);

            // banyak ramuan healing di arena bos (sebelumnya tidak ada sama sekali)
            SpawnPotions(7, AltarCenter, 4f, 16f);

            // Dialog: TIDAK boleh saling menyerang dulu.
            EnemyAI bossAI = boss != null ? boss.GetComponent<EnemyAI>() : null;
            if (bossAI != null) bossAI.enabled = false;
            Health bossHealth = boss != null ? boss.GetComponent<Health>() : null;
            if (bossHealth != null) bossHealth.invulnerabilityDuration = 900f;   // kebal selama dialog

            _hud.ShowTitleCard(MissionText.BossTitleCard, string.Empty, 2.4f);
            yield return new WaitForSecondsRealtime(1.2f);

            // --- dialog bos dalam first person (dengan suara) ---
            NpcActor bossActor = BeginFirstPerson(boss, 2.0f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return _dialogue.Play(MissionText.BossSpeaker, MissionText.BossLines, _bossLinesVoice);
            if (bossActor != null) { bossActor.speaking = false; bossActor.lookTarget = null; }

            // --- RAUNGAN BOS + KAMERA BERGETAR, masih dari kamera first person ---
            // Baru setelah ini kamera dikembalikan ke pemain untuk bertarung.
            if (boss != null) PlayWorld(_bossRoar, boss.transform.position + Vector3.up * 2.4f, 1f, 60f);
            if (_rig != null) _rig.Shake(0.42f, 2.0f);
            debugStage = "m3-boss-roar";
            yield return new WaitForSecondsRealtime(2.0f);

            EndFirstPerson();
            _bossFight = true;
            debugStage = "m3-dialogue-done";

            // --- notifikasi: darah boss kebal, harus pakai Ancestral Blood Charm ---
            _hud.SetObjectiveText(MissionText.M3ObjectiveFight);
            _hud.PulseObjective();
            _hud.SetHint(MissionText.M3UseCharm);
            _hud.ShowSubtitle(MissionText.M3CharmToast, 8f);

            if (bossAI != null) bossAI.enabled = true;

            // Cukup Blood Charm yang dipakai di misi 3 (sesuai petunjuk di layar).
            // Runic Flintstone sudah ditawarkan di misi 2 untuk attack speed.
            yield return WaitUntil(() => _bloodCharmUsed, 900f);

            if (bossHealth != null) bossHealth.invulnerabilityDuration = 0.12f;
            _hud.SetHint(string.Empty);
            _hud.ShowSubtitle(MissionText.RelicsDone, 5f);
            if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 1f);
            debugStage = "m3-relics";

            StartCoroutine(BossRegen(bossHealth));

            // CATATAN: tidak ada lagi gelombang monster kecil di arena bos —
            // pemain hanya melawan Cursed King (hitungan misi 0/1).

            yield return WaitUntil(() => _playerDead || (boss == null || boss.GetComponent<Health>() == null || boss.GetComponent<Health>().IsDead), 900f);

            if (_playerDead)
            {
                Ending = StoryEnding.Bad;
                yield return BridgeToEnding(0.8f);
            }
            else
            {
                Ending = StoryEnding.Happy;
                yield return BridgeToEnding(1.0f);
            }
        }

        // ==================================================================
        // BLACKOUT ENDING: layar hitam total, tanpa HUD/bar/aksi pemain
        // ==================================================================

        private readonly List<GameObject> _endingHiddenHud = new List<GameObject>();

        /// <summary>Lama transisi layar gameplay -> layar ending (detik).</summary>
        private const float EndingBridgeDuration = 2.0f;

        /// <summary>
        /// JEMBATAN ke layar ending (happy / bad).
        ///
        /// Urutannya SENGAJA seperti ini:
        ///   1. jeda singkat supaya pemain sempat melihat bos/monster tumbang,
        ///   2. aksi pemain dimatikan & tabir hitam dinaikkan ke urutan PALING
        ///      ATAS *sebelum* memudar,
        ///   3. SELURUH UI gameplay (panel misi, bar nyawa, tas, bar bos, panel
        ///      buff) ikut memudar bersamaan dengan layar menghitam, 2 detik,
        ///      dengan ease-in-out,
        ///   4. baru layar ending disiapkan (EnterEndingBlackout).
        ///
        /// Sebelumnya urutannya terbalik: layar sudah hitam dulu, HUD baru
        /// dimatikan setelahnya — dan karena tabir hitam ada di urutan 140
        /// (di bawah HUD), panel misi/bar nyawa masih tergambar di atas layar
        /// hitam selama transisi. Itu yang terlihat "nyangkut" di screenshot.
        /// </summary>
        private IEnumerator BridgeToEnding(float holdBeforeFade)
        {
            // 1) jeda: pemain melihat hasil pertarungannya
            if (holdBeforeFade > 0f) yield return new WaitForSecondsRealtime(holdBeforeFade);

            // 2) hentikan seluruh aksi pemain
            _gameplayActive = false;
            _endingPhase = true;

            // tabir hitam dinaikkan paling atas SEBELUM fade dimulai
            if (_fade != null)
            {
                Canvas fadeCanvas = _fade.GetComponentInParent<Canvas>();
                if (fadeCanvas != null) fadeCanvas.sortingOrder = EndingBlackoutSortingOrder;
            }

            // 3) UI memudar + layar menghitam bersamaan (ease-in-out, 2 detik)
            StartCoroutine(FadeOutGameplayHud(EndingBridgeDuration));
            yield return FadeScreen(0f, 1f, EndingBridgeDuration, true);

            // 4) pastikan benar-benar bersih
            EnterEndingBlackout();
        }

        /// <summary>
        /// Memudarkan SEMUA canvas UI misi (HUD, tas, dialog, panel buff, bar
        /// bos, tombol pause) dengan ease-in-out. Dipakai saat pindah ke ending
        /// supaya tidak ada elemen UI yang "tersisa" di atas layar hitam.
        /// Tabir hitamnya sendiri TIDAK ikut, karena canvas itu milik director,
        /// bukan child MissionUI.
        /// </summary>
        private IEnumerator FadeOutGameplayHud(float duration)
        {
            if (_uiRoot == null) yield break;

            Canvas[] canvases = _uiRoot.GetComponentsInChildren<Canvas>(true);
            List<CanvasGroup> groups = new List<CanvasGroup>();
            List<float> from = new List<float>();

            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                CanvasGroup g = canvases[i].GetComponent<CanvasGroup>();
                if (g == null) continue;
                groups.Add(g);
                from.Add(g.alpha);
            }

            if (groups.Count == 0) yield break;

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                for (int i = 0; i < groups.Count; i++)
                    if (groups[i] != null) groups[i].alpha = Mathf.Lerp(from[i], 0f, k);
                yield return null;
            }

            for (int i = 0; i < groups.Count; i++)
                if (groups[i] != null) groups[i].alpha = 0f;
        }

        /// <summary>
        /// Menyiapkan layar ending: hitam penuh, SEMUA HUD disembunyikan (panel
        /// misi, bar & potret hero, tas, tombol pause) dan pemain dilumpuhkan
        /// supaya tidak ada suara pedang ketika pemain menekan tombol "continue".
        /// </summary>
        public void EnterEndingBlackout()
        {
            _gameplayActive = false;
            _endingPhase = true;

            if (_hudCanvas != null) _hudCanvas.SetActive(false);
            if (_inventory != null) { _inventory.HidePopup(); _inventory.SetVisible(false); }
            if (_pause != null) { _pause.allowToggle = false; _pause.SetVisible(false); }
            if (_bossBar != null) _bossBar.Hide();
            if (_buffHud != null) { _buffHud.ClearAll(); _buffHud.SetVisible(false); }
            if (_dialogue != null) _dialogue.SetVisible(false);
            if (_tutorial != null) _tutorial.SetVisible(false);

            // --- sembunyikan bar/potret hero ---
            _endingHiddenHud.Clear();

            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                string n = all[i].GetType().Name;
                if (n == "HeroHUD" || n == "PlayerHealthbar" || n == "Healthbar")
                    HideEndingHudObject(all[i].gameObject);
            }

            // crosshair / reticle / penanda tengah layar juga harus hilang
            GameObject[] everything = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < everything.Length; i++)
            {
                GameObject g = everything[i];
                if (g == null) continue;
                string ln = g.name.ToLowerInvariant();
                if (ln.Contains("crosshair") || ln.Contains("reticle") || ln.Contains("cursor"))
                    HideEndingHudObject(g);
            }

            // canvas milik pemain (healthbar world-space dll)
            if (_player != null)
            {
                Canvas[] pcs = _player.GetComponentsInChildren<Canvas>(true);
                for (int i = 0; i < pcs.Length; i++)
                    if (pcs[i] != null) HideEndingHudObject(pcs[i].gameObject);
            }

            // --- pemain tidak bisa menyerang/bergerak ---
            if (_playerInput != null) _playerInput.enabled = false;
            if (_midPlayer != null) _midPlayer.enabled = false;
            if (_hitbox != null) _hitbox.enabled = false;
            if (_playerRb != null)
            {
                _playerRb.linearVelocity = Vector3.zero;
                _playerRb.angularVelocity = Vector3.zero;
                _playerRb.isKinematic = true;
            }

            // layar hitam penuh — canvas fade dinaikkan paling atas supaya tidak
            // ada elemen UI lain (crosshair/marker) yang tembus di atasnya
            if (_fade != null)
            {
                _fade.alpha = 1f;
                Canvas fadeCanvas = _fade.GetComponentInParent<Canvas>();
                if (fadeCanvas != null) fadeCanvas.sortingOrder = EndingBlackoutSortingOrder;
            }
        }

        /// <summary>
        /// Menurunkan tabir hitam misi kembali ke urutan render normal, dipanggil
        /// StoryFlow setelah layar benar-benar hitam dan SEBELUM teks ending ditulis.
        ///
        /// Tanpa ini tabir tetap di urutan 5000 (paling atas) sehingga StoryCanvas
        /// milik narasi (urutan 200) tertutup total: pemain hanya melihat layar
        /// hitam kosong tanpa tulisan ending, lalu scene dimuat ulang ke main menu.
        /// </summary>
        public void LowerEndingFade()
        {
            if (_fade == null) return;
            Canvas c = _fade.GetComponentInParent<Canvas>();
            if (c != null) c.sortingOrder = MissionFadeSortingOrder;
        }

        private void HideEndingHudObject(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            _endingHiddenHud.Add(go);
        }

        /// <summary>
        /// Happy ending: kamera menyusuri dermaga ke arah desa saat matahari
        /// terbit (cuaca sudah cerah lewat StormNightWeather.SetClearSky(true)).
        /// </summary>
        private IEnumerator SunnyMorningPan()
        {
            if (_rig == null) yield break;

            Vector3 fromPos = new Vector3(-56f, 9f, 62f);
            Vector3 toPos = new Vector3(-30f, 14f, 44f);
            Vector3 look = new Vector3(-8f, 7f, 18f);

            float duration = 9f;
            float t = 0f;
            while (t < duration && _rig != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                Vector3 pos = Vector3.Lerp(fromPos, toPos, k);
                Quaternion rot = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
                _rig.SetCinema(pos, rot);
                yield return null;
            }
        }

        /// <summary>
        /// Cutscene happy ending: pemain (bukan dimainkan) berjalan ke gerbang kiri
        /// dekat arena final boss, sementara kamera mengikuti dari belakang.
        /// </summary>
        private IEnumerator HappyWalkCutscene()
        {
            if (_player == null) yield break;

            Vector3 from = new Vector3(-14f, 5.4f, -30f);
            Vector3 gate = new Vector3(-45f, 5.4f, -41f);

            _player.SetActive(true);
            Rigidbody rb = _player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.position = from;
            }
            else
            {
                _player.transform.position = from;
            }
            Physics.SyncTransforms();

            Vector3 dir = gate - from;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                _player.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            // animasi lari milik player diputar, tanpa input pemain
            Animator anim = _player.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.SetBool("IsRun", true);
                // catatan: parameter "MoveSpeed" TIDAK ada di Animator Controller
                // ini. SetFloat ke parameter yang tidak ada memunculkan pesan
                // error di Console setiap kali dipanggil.
            }

            if (_rig != null) { _rig.SetTarget(_player.transform); _rig.ExitToThirdPerson(); }

            float duration = 7.5f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                Vector3 pos = Vector3.Lerp(from, gate, Mathf.Clamp01(t / duration));
                if (rb != null) rb.position = pos; else _player.transform.position = pos;
                Physics.SyncTransforms();
                yield return null;
            }

            if (anim != null) anim.SetBool("IsRun", false);
        }

        // ==================================================================
        // Ending: cuaca + fly-over desa
        // ==================================================================

        public IEnumerator FinishEnding(StoryEnding ending)
        {
            ClearEnemiesAndActors();

            // hitam total, tanpa HUD/bar hero, pemain tidak bisa menyerang
            EnterEndingBlackout();

            SetWeather(storm: ending == StoryEnding.Bad);
            AchievementStore.SetMenuBright(ending == StoryEnding.Happy);

            StoryNarrationView narration = FindFirstObjectByType<StoryNarrationView>(FindObjectsInactive.Include);
            if (narration != null) narration.SetStormActive(ending == StoryEnding.Bad);

            // teks ending (dibaca di layar hitam) dibersihkan sebelum cutscene
            if (narration != null)
            {
                narration.ClearText();
                if (narration.hintLabel != null) narration.hintLabel.text = string.Empty;
                narration.SetVisible(false);
                if (narration.fadeImage != null)
                {
                    Color fc = narration.fadeImage.color;
                    fc.a = 0f;
                    narration.fadeImage.color = fc;
                }
            }

            // ambience gameplay: hujan berhenti, pagi cerah berbunyi (happy ending)
            if (_ambience != null)
            {
                if (ending == StoryEnding.Happy && _sunnyDay != null)
                {
                    _ambience.clip = _sunnyDay;
                    _ambience.loop = true;
                    _ambience.volume = 0.55f;
                    _ambience.Play();
                }
                else
                {
                    _ambience.Stop();
                }
            }

            _hud.ClearObjective();
            _hud.SetCounter(0, 0);
            _hud.SetHint(string.Empty);
            _hud.SetVisible(false);

            // ==========================================================
            // CUTSCENE PENUTUP (setelah teks ending selesai)
            //   happy : kamera menyorot pegunungan dengan pagi cerah
            //   bad   : kamera menyorot desa yang tetap gelap & hujan
            // ==========================================================
            if (_rig != null)
            {
                Vector3 pos = ending == StoryEnding.Happy
                    ? new Vector3(-26f, 16f, 58f)
                    : new Vector3(-46f, 30f, 62f);
                Vector3 look = ending == StoryEnding.Happy
                    ? new Vector3(-300f, 34f, 150f)      // deretan gunung di barat-daya
                    : new Vector3(-12f, 5f, 8f);         // desa dalam kegelapan
                _rig.SetCinema(pos, Quaternion.LookRotation((look - pos).normalized, Vector3.up));
            }

            // buka tabir hitam: pemandangan mulai terlihat
            yield return FadeScreen(1f, 0f, 2.4f);

            if (ending == StoryEnding.Happy)
            {
                StartCoroutine(EndingPan(
                    new Vector3(-26f, 16f, 58f), new Vector3(-78f, 23f, 79f),
                    new Vector3(-300f, 34f, 150f), 11f));
            }
            else
            {
                StartCoroutine(EndingPan(
                    new Vector3(-46f, 30f, 62f), new Vector3(-24f, 20f, 44f),
                    new Vector3(-10f, 5f, 2f), 10f));
            }

            yield return new WaitForSecondsRealtime(11f);

            // tutup lagi: layar hitam, lalu kembali ke main menu
            yield return FadeScreen(0f, 1f, 2.0f);
        }

        /// <summary>
        /// Pan kamera sinematik penutup: bergerak pelan dari satu titik ke titik
        /// lain sambil terus memandang satu arah (gunung untuk happy ending,
        /// desa gelap untuk bad ending).
        /// </summary>
        private IEnumerator EndingPan(Vector3 fromPos, Vector3 toPos, Vector3 look, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                Vector3 pos = Vector3.Lerp(fromPos, toPos, k);
                if (_rig != null)
                    _rig.SetCinema(pos, Quaternion.LookRotation((look - pos).normalized, Vector3.up));
                yield return null;
            }
        }

        // ==================================================================
        // Spawn & tempur
        // ==================================================================

        private void SpawnWave(int count, Vector3 center, float minR, float maxR,
                               float healthMul, float damage, float scale)
        {
            _currentWaveTotal = count;
            _aliveEnemies = 0;

            for (int i = 0; i < count; i++)
            {
                Vector3 pos = FindFreeSpot(center, minR, maxR);
                SpawnEnemy(pos, healthMul, damage, scale);
            }
        }

        // monster yang menunggu di marker (AI dimatikan sampai pemain datang)
        private readonly List<GameObject> _waveEnemies = new List<GameObject>();

        /// <summary>
        /// Menaruh satu monster di SETIAP titik marker (mis. empty "Mission1...").
        /// aiActive=false -> monster hanya berdiri mengurung objective; WakeWave()
        /// yang menyalakan AI-nya saat pemain sudah dekat.
        /// </summary>
        private void SpawnWaveAt(Vector3[] spots, float healthMul, float damage, float scale, bool aiActive)
        {
            _currentWaveTotal = spots != null ? spots.Length : 0;
            _aliveEnemies = 0;
            _waveEnemies.Clear();

            if (spots == null) return;

            for (int i = 0; i < spots.Length; i++)
            {
                GameObject e = SpawnEnemy(spots[i], healthMul, damage, scale);
                if (e == null) continue;
                _waveEnemies.Add(e);

                EnemyAI ai = e.GetComponent<EnemyAI>();
                if (ai != null) ai.enabled = aiActive;
            }
        }

        /// <summary>Nyalakan AI semua monster gelombang terakhir (mereka menyerang).</summary>
        private void WakeWave()
        {
            for (int i = 0; i < _waveEnemies.Count; i++)
            {
                if (_waveEnemies[i] == null) continue;
                EnemyAI ai = _waveEnemies[i].GetComponent<EnemyAI>();
                if (ai != null) ai.enabled = true;
            }
        }

        /// <summary>
        /// Posisi sebuah empty object di scene (termasuk yang non-aktif), sudah
        /// ditempelkan ke tanah. Kalau objeknya tidak ada, dipakai fallback.
        /// </summary>
        private static Vector3 AnchorPos(string objectName, Vector3 fallback)
        {
            GameObject go = FindSceneObject(objectName);
            if (go == null)
            {
                Debug.LogWarning("[Mission] empty '" + objectName + "' tidak ada di scene; " +
                                 "dipakai posisi cadangan " + fallback.ToString("F1"));
                return Grounded(fallback);
            }
            return Grounded(go.transform.position);
        }

        /// <summary>
        /// Mengumpulkan semua empty object marker misi 1 ("Mission1", "Mission1 (1)", ...)
        /// sebagai titik spawn monster. Urutannya tidak penting.
        /// </summary>
        private static Vector3[] MissionMarkers(Vector3 fallbackCenter, int fallbackCount)
        {
            List<Vector3> pts = new List<Vector3>();
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == null) continue;

                string n = go.name;
                if (n != "Mission1" && !n.StartsWith("Mission1 (")) continue;
                if (go.transform.childCount > 0) continue;      // marker = empty object

                pts.Add(Grounded(go.transform.position));
            }

            if (pts.Count > 0) return pts.ToArray();

            Debug.LogWarning("[Mission] marker 'Mission1...' tidak ditemukan; " +
                             "monster disebar di sekitar rumah blacksmith.");
            Vector3[] fb = new Vector3[fallbackCount];
            for (int i = 0; i < fallbackCount; i++) fb[i] = FindFreeSpot(fallbackCenter, 3f, 8f);
            return fb;
        }

        /// <summary>
        /// Memberi blacksmith tubuh fisik (Rigidbody + CapsuleCollider) dan pose
        /// "menunduk ketakutan" (FearPose: badan membungkuk, tangan menutup kepala,
        /// lutut tertekuk, badan gemetar).
        ///
        /// CATATAN: project ini tidak punya klip animasi cower/takut (semua klip
        /// yang ada hanya attack/idle/run monster, slash hero, idle peasant, dan
        /// animasi busur), jadi pose takutnya dirakit prosedural di FearPose.
        /// </summary>
        private FearPose SetupCoweringBlacksmith(GameObject smith)
        {
            if (smith == null) return null;

            // tinggi asli model dipakai supaya collider-nya pas (model di-scale
            // oleh MissionActorFactory agar tingginya ~1.95 m)
            float height = MissionActorFactory.MeasureHeight(smith);
            if (height < 0.8f || height > 4f) height = 1.95f;

            CapsuleCollider cap = smith.GetComponent<CapsuleCollider>();
            if (cap == null) cap = smith.AddComponent<CapsuleCollider>();
            cap.direction = 1;                                   // sumbu Y
            cap.height = height * 0.92f;
            cap.radius = Mathf.Max(0.18f, height * 0.15f);
            cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

            Rigidbody rb = smith.GetComponent<Rigidbody>();
            if (rb == null) rb = smith.AddComponent<Rigidbody>();
            rb.mass = 75f;
            rb.useGravity = false;
            rb.isKinematic = false;
            // Pemain/monster tidak bisa mendorongnya dan tubuhnya tidak terguling.
            // Kalau ingin blacksmith bisa didorong, ubah ke FreezeRotation.
            rb.constraints = RigidbodyConstraints.FreezeAll;

            FearPose fear = smith.GetComponent<FearPose>();
            if (fear == null) fear = smith.AddComponent<FearPose>();
            fear.crouching = true;

            return fear;
        }

        private GameObject SpawnEnemy(Vector3 pos, float healthMul, float damage, float scale)
        {
            if (_enemyTemplate == null) return null;

            GameObject go = Instantiate(_enemyTemplate);
            go.name = "Monster";
            go.transform.SetParent(transform, true);
            go.transform.position = Grounded(pos);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * scale;

            Health hp = go.GetComponent<Health>();
            if (hp != null)
            {
                hp.maxHealth = Mathf.Round(hp.maxHealth * healthMul);
                hp.destroyOnDeath = true;
                hp.destroyDelay = 6f;
                hp.debugLogs = false;
                hp.ResetHealth();
            }

            EnemyAI ai = go.GetComponent<EnemyAI>();
            if (ai != null)
            {
                // target ditunjuk langsung supaya tidak bergantung pada tag "Player"
                ai.target = _player != null ? _player.transform : null;
                ai.targetTag = string.Empty;
                ai.attackDamage = damage;
                ai.debugLogs = false;
                ai.moveSpeed = 3.2f * Mathf.Max(0.9f, scale);
                ai.detectRange = 60f;
                ai.attackCooldown = 2.4f;
            }

            // jaga-jaga: prefab musuh juga bisa membawa trail demo Drakkar
            MissionTrailCleanup.StripDemoTrail(go);
            go.SetActive(true);

            if (hp != null)
            {
                hp.Died += OnEnemyDied;
                _enemyHealths.Add(hp);
            }

            EnemyTransforms.Add(go.transform);

            _aliveEnemies++;
            _spawned.Add(go);
            return go;
        }

        private GameObject SpawnBoss(Vector3 pos)
        {
            GameObject boss = SpawnEnemy(pos, 4.2f, 22f, 1.65f);
            if (boss == null) return null;

            boss.name = "CursedKing";

            // BAR NYAWA MELAYANG DI ATAS KEPALA BOS DIHAPUS.
            // Misi 3 sudah punya SATU bar besar di tengah atas layar
            // (MissionBossBar), jadi kalau bar melayang ini dibiarkan HP bos
            // tampil dua kali. Monster kecil di misi 1 & 2 tetap memakai bar
            // melayang seperti biasa — yang dihapus HANYA punya bos.
            EPCombat.EnemyHealthBar[] floatingBars =
                boss.GetComponentsInChildren<EPCombat.EnemyHealthBar>(true);
            for (int i = 0; i < floatingBars.Length; i++)
            {
                if (floatingBars[i] == null) continue;
                // objeknya yang dimatikan (bukan cuma komponennya), karena
                // bar itu berupa Canvas world-space yang menempel di kepala
                floatingBars[i].gameObject.SetActive(false);
            }
            if (floatingBars.Length > 0)
                Debug.Log("[Mission] bar nyawa di atas kepala bos dihapus (" +
                          floatingBars.Length + " canvas) — pakai bar HUD saja.");

            // urutan penting: set maxHealth DULU, baru isi ulang HP-nya
            Health hp = boss.GetComponent<Health>();
            if (hp != null)
            {
                hp.maxHealth = 340f;
                hp.ResetHealth();
            }

            EnemyAI ai = boss.GetComponent<EnemyAI>();
            if (ai != null)
            {
                ai.moveSpeed = 3.4f;
                ai.attackCooldown = 1.9f;
                ai.attackDamage = 22f;
                ai.stoppingDistance = 2.4f;
                ai.attackRange = 3.2f;
                ai.hitReach = 1.8f;
            }

            // warnai lebih gelap/merah supaya beda dari monster biasa
            Renderer[] rs = boss.GetComponentsInChildren<Renderer>(true);
            Material bossMat = MissionActorFactory.Mat(new Color(0.22f, 0.06f, 0.07f), true, 0.55f, 0.4f);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] is ParticleSystemRenderer) continue;
                rs[i].sharedMaterial = bossMat;
            }

            // siluet bos: lebih besar + mahkota + pauldron + jubah + aura merah
            BossDecor.Decorate(boss, 1.9f);

            // Final boss TIDAK memakai suara monster kecil (MonsterVoiceSfx dari
            // prefab musuh). Roar-nya hanya final_boss_roar saat kamera bergetar.
            MonoBehaviour[] voices = boss.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] == null) continue;
                string vn = voices[i].GetType().Name;
                if (vn.Contains("Voice") || vn.Contains("Roar") || vn.Contains("Growl"))
                    voices[i].enabled = false;
            }

            return boss;
        }

        /// <summary>Boss menyembuhkan 2,5% HP tiap 10 detik (mode hard).</summary>
        private IEnumerator BossRegen(Health boss)
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(10f);
                if (boss == null || boss.IsDead || _endingPhase) yield break;
                boss.Heal(boss.MaxHealth * 0.025f);
            }
        }

        private void OnEnemyDied()
        {
            _aliveEnemies = Mathf.Max(0, _aliveEnemies - 1);
            if (_hud != null && _showDistance == false)
            {
                int total = _currentWaveTotal > 0 ? _currentWaveTotal : _aliveEnemies;
                _hud.SetCounter(Mathf.Max(0, total - _aliveEnemies), total);
            }
            if (_uiSfx != null && _tick != null) _uiSfx.PlayOneShot(_tick, 0.4f);
        }

        private int _currentWaveTotal;
        private bool _bossFight;
        private bool _flintstoneUsed;
        private bool _bloodCharmUsed;
        private Vector3 _lastCheckpoint = SpawnPoint;

        private void OnPlayerDied()
        {
            _playerDead = true;
            if (_hud != null)
            {
                _hud.FlashDamage();
                _hud.ShowYouDied();          // tulisan besar "YOU DIED" di tengah atas
            }

            if (!_bossFight)
            {
                if (_hud != null) _hud.ShowSubtitle("You fell. The curse drags you back to your feet...", 2.2f);
                StartCoroutine(RespawnPlayer());
            }
        }

        /// <summary>
        /// Selama misi 1 & 2 kematian hanya menghukum (bangkit di checkpoint).
        /// Hanya di pertarungan bos kematian berarti BAD ENDING.
        /// </summary>
        private IEnumerator RespawnPlayer()
        {
            yield return new WaitForSecondsRealtime(2.8f);
            if (!_playerDead || _bossFight) yield break;

            if (_heroDeath != null) _heroDeath.Revive();
            if (_playerHealth != null) _playerHealth.ResetHealth();
            _playerDead = false;

            if (_hud != null)
            {
                _hud.HideYouDied();          // bangkit lagi -> tulisan hilang
                _hud.ShowSubtitle("You rise again. The curse is not done with you yet.", 2.4f);
            }

            ActivatePlayer(_lastCheckpoint, _player.transform.eulerAngles.y);
            if (_hud != null) _hud.SetHealth(_playerHealth != null ? _playerHealth.CurrentHealth : 100f,
                                            _playerHealth != null ? _playerHealth.MaxHealth : 100f);
        }

        private void OnPlayerDamaged(DamageInfo info)
        {
            if (_hud != null) _hud.FlashDamage();
        }

        // ==================================================================
        // NPC & item
        // ==================================================================

        private IEnumerator TalkFirstPerson(GameObject npc, string speaker, string[] lines, float lookOffset = 1.55f)
        {
            if (npc == null) yield break;

            NpcActor actor = BeginFirstPerson(npc, lookOffset);

            yield return new WaitForSecondsRealtime(0.75f);
            yield return _dialogue.Play(speaker, lines);

            if (actor != null)
            {
                actor.speaking = false;
                actor.lookTarget = null;
            }

            EndFirstPerson();

            yield return new WaitForSecondsRealtime(0.35f);
        }

        /// <summary>
        /// Masuk mode orang pertama menghadap NPC. Dipisah dari dialognya supaya
        /// popup "YOU RECEIVE" ikut tampil dalam mode first person (sesuai
        /// permintaan: first person hanya saat dialog dan saat menerima barang).
        /// </summary>
        private NpcActor BeginFirstPerson(GameObject npc, float lookOffset = 1.55f)
        {
            FreezePlayer(true);
            if (_pause != null) _pause.allowToggle = false;

            // FPS sejati: seluruh tubuh pemain disembunyikan supaya tidak ada
            // bagian karakter yang menutupi layar (dulu kameranya terasa seperti
            // "third person yang di-zoom", karena model pemain masih dirender).
            SetPlayerVisible(false);

            Vector3 lookAt = npc.transform.position + Vector3.up * lookOffset;

            Vector3 flat = npc.transform.position - playerPos;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                _player.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

            // NPC juga HARUS menghadap pemain. Dulu dia bisa membelakangi player
            // saat diajak bicara (mis. chief yang sedang menghadap altar).
            Vector3 toPlayer = playerPos - npc.transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                NpcActor facing = npc.GetComponent<NpcActor>();
                if (facing != null && facing.root != null)
                    facing.root.rotation = want;
                else
                    npc.transform.rotation = want;
            }

            if (_rig != null) _rig.EnterFirstPerson(lookAt);

            NpcActor actor = npc.GetComponent<NpcActor>();
            if (actor != null)
            {
                actor.speaking = true;
                actor.lookTarget = _player.transform;
            }
            return actor;
        }

        private void EndFirstPerson()
        {
            if (_rig != null) _rig.ExitToThirdPerson();
            if (_pause != null) _pause.allowToggle = true;
            FreezePlayer(false);
            SetPlayerVisible(true);
        }

        private readonly System.Collections.Generic.List<Renderer> _hiddenPlayerRenderers =
            new System.Collections.Generic.List<Renderer>();

        /// <summary>Sembunyikan/tampilkan semua mesh pemain (dipakai saat dialog FPS).</summary>
        private void SetPlayerVisible(bool visible)
        {
            if (_player == null) return;

            if (!visible)
            {
                _hiddenPlayerRenderers.Clear();
                Renderer[] rs = _player.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null || !rs[i].enabled) continue;
                    rs[i].enabled = false;
                    _hiddenPlayerRenderers.Add(rs[i]);
                }
            }
            else
            {
                for (int i = 0; i < _hiddenPlayerRenderers.Count; i++)
                    if (_hiddenPlayerRenderers[i] != null) _hiddenPlayerRenderers[i].enabled = true;
                _hiddenPlayerRenderers.Clear();
            }
        }

        private IEnumerator GiveItem(MissionItem item, GameObject worldProp)
        {
            _inventory.Add(item);
            _inventory.ShowReceive(item, 2.4f);

            if (_uiSfx != null && _sting != null) _uiSfx.PlayOneShot(_sting, 0.8f);
            yield return new WaitForSecondsRealtime(0.35f);
            if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 0.7f);

            // item terbang ke arah pemain lalu menghilang
            if (worldProp != null)
            {
                worldProp.transform.localScale = Vector3.zero;
                float t = 0f;
                Vector3 start = worldProp.transform.position;
                while (t < 0.5f)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / 0.5f);
                    worldProp.transform.localScale = Vector3.one * Mathf.Lerp(0.001f, 1f, k);
                    yield return null;
                }

                t = 0f;
                Vector3 target = _player.transform.position + Vector3.up * 1.2f;
                while (t < 0.7f)
                {
                    t += Time.deltaTime;
                    float k = Mathf.Clamp01(t / 0.7f);
                    worldProp.transform.position = Vector3.Lerp(start, target, k * k);
                    worldProp.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, k);
                    yield return null;
                }

                Destroy(worldProp);
            }

            yield return new WaitForSecondsRealtime(1.4f);
        }

        private IEnumerator GatherVillage()
        {
            // teriakan panik berhenti: warga berkumpul, bukan lari lagi
            if (_panicSource != null)
            {
                yield return StartCoroutine(FadeOutSource(_panicSource, 2.0f));
                _panicSource = null;
            }

            // titik kumpul: TENGAH DUA JEMBATAN DERMAGA
            // (prop_boardwalk_01 di -21.2,34.8 dan 9.6,28.2 -> titik tengahnya)
            Vector3 center = Grounded(ChiefSpot);

            // kepala desa berdiri tepat di titik kumpul (prefab sama dengan
            // blacksmith, tampilan polos pakai baju coklat)
            GameObject chief = MissionActorFactory.BuildNpcFromPrefab(
                _blacksmithTemplate, MissionActorFactory.NpcLook.Chief, null, center);
            if (chief == null) chief = MissionActorFactory.BuildNpc(NpcKind.Chief, 0);

            chief.transform.position = center;
            Vector3 faceDir = playerPos - center;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f)
                chief.transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);

            _spawned.Add(chief);
            yield return PopIn(chief.transform);

            // warga (yang tadi lari) berkumpul di sekeliling kepala desa
            List<GameObject> villagers = new List<GameObject>();
            for (int i = 0; i < _villagers.Count; i++)
            {
                if (_villagers[i] != null) villagers.Add(_villagers[i]);
            }

            while (villagers.Count < 8)
            {
                GameObject v = MissionActorFactory.BuildNpc(NpcKind.Villager, villagers.Count % 4);
                v.transform.position = Grounded(center + Random.insideUnitSphere * 5f);
                NpcActor idle = v.GetComponent<NpcActor>();
                if (idle != null) idle.enabled = false;
                VillagerRunner runner = v.GetComponent<VillagerRunner>();
                if (runner != null) runner.panic = false;
                _spawned.Add(v);
                villagers.Add(v);
            }

            float radius = 3.8f;
            for (int i = 0; i < villagers.Count; i++)
            {
                float ang = (Mathf.PI * 2f / villagers.Count) * i;
                Vector3 p = center + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
                StartCoroutine(WalkTo(villagers[i], Grounded(p), 4.2f));

                VillagerRunner runner = villagers[i].GetComponent<VillagerRunner>();
                if (runner != null) runner.panic = false;
            }

            // pemain diarahkan ke titik kumpul
            _hud.SetHint("Meet the village chief between the docks");
            _showDistance = true;
            SetMarker(center);
            // setelah 9 monster mati, panah pindah ke KEPALA DESA
            _hud.SetObjectiveArrow(chief.transform.position, _player != null ? _player.transform : null,
                                   _rig != null ? _rig.Cam : null);

            yield return WaitUntil(() => Horiz(playerPos, center) < 9f, 300f);

            ClearMarker();
            _hud.ClearObjectiveArrow();
            _showDistance = false;
            _hud.SetHint(string.Empty);

            yield return new WaitForSecondsRealtime(0.6f);

            // ---- SEMUA WARGA BERBALIK MENGHADAP PEMAIN ----
            // Dulu hanya kepala desa yang menghadap (lewat BeginFirstPerson),
            // warga lain tetap menghadap arah jalan terakhirnya sehingga
            // adegan hadiah terlihat acak. Sekarang semuanya menatap pemain.
            FaceVillagersAtPlayer(villagers, chief);
            yield return new WaitForSecondsRealtime(0.5f);

            // chief menghadap pemain DULU, baru jimat muncul — supaya jimatnya
            // benar-benar ada di depan tubuh chief, bukan melayang di samping batu.
            NpcActor chiefActor = BeginFirstPerson(chief);
            yield return new WaitForSecondsRealtime(0.4f);

            // barang jimat muncul (prefab botol) dan MENEMPEL ke tubuh chief
            GameObject charm = MissionActorFactory.BuildCharmFromPrefab(charmTemplate, null, Vector3.zero);
            if (charm == null) charm = MissionActorFactory.BuildBloodCharm(null, Vector3.zero);
            charm.transform.SetParent(chief.transform, false);
            charm.transform.localPosition = new Vector3(0f, 1.15f, 0.42f);   // depan dada
            charm.transform.localRotation = Quaternion.identity;
            charm.transform.localScale = Vector3.zero;
            _spawned.Add(charm);

            yield return new WaitForSecondsRealtime(0.3f);
            yield return _dialogue.Play(MissionText.ChiefSpeaker, MissionText.ChiefLines, _chiefVoice);
            yield return GiveItem(MissionItem.BloodCharm, charm);
            if (chiefActor != null) { chiefActor.speaking = false; chiefActor.lookTarget = null; }
            EndFirstPerson();
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>
        /// Membuat SEMUA warga (dan kepala desa) berbalik menghadap pemain.
        /// Dipakai tepat sebelum hadiah misi 2 diberikan, jadi adegan hadiahnya
        /// terasa seperti seluruh desa menatap pemain.
        ///
        /// NpcActor hanya memutar badan kalau lookTarget diisi; VillagerRunner
        /// (panic = false) tidak menyentuh rotasi sama sekali. Warga yang
        /// NpcActor-nya dimatikan (hasil BuildNpc) diberi MissionNpcFacing
        /// supaya tetap menghadap pemain tiap frame.
        /// </summary>
        private void FaceVillagersAtPlayer(List<GameObject> villagers, GameObject chief)
        {
            if (_player == null) return;

            int turned = 0;

            if (villagers != null)
            {
                for (int i = 0; i < villagers.Count; i++)
                {
                    GameObject v = villagers[i];
                    if (v == null) continue;

                    NpcActor actor = v.GetComponent<NpcActor>();
                    if (actor != null)
                    {
                        actor.speaking = false;
                        actor.lookTarget = _player.transform;   // kepala/anggukan ikut menatap
                    }

                    // MissionNpcFacing SELALU dipasang: dia menulis rotasi di
                    // LateUpdate, jadi tidak bisa dikalahkan VillagerRunner /
                    // NpcActor yang menulis rotasi di Update.
                    MissionNpcFacing facing = v.GetComponent<MissionNpcFacing>();
                    if (facing == null) facing = v.AddComponent<MissionNpcFacing>();
                    facing.target = _player.transform;
                    facing.FaceNow();
                    turned++;
                }
            }

            if (chief != null)
            {
                NpcActor chiefActor = chief.GetComponent<NpcActor>();
                if (chiefActor != null && chiefActor.enabled)
                {
                    chiefActor.speaking = false;
                    chiefActor.lookTarget = _player.transform;
                }

                MissionNpcFacing chiefFacing = chief.GetComponent<MissionNpcFacing>();
                if (chiefFacing == null) chiefFacing = chief.AddComponent<MissionNpcFacing>();
                chiefFacing.target = _player.transform;
                chiefFacing.FaceNow();

                turned++;
            }

            Debug.Log("[Mission] hadiah misi 2: " + turned + " warga menghadap pemain.");
        }

        private IEnumerator WalkTo(GameObject npc, Vector3 target, float speed)
        {
            if (npc == null) yield break;
            NpcActor actor = npc.GetComponent<NpcActor>();

            // waktu tunggu dihitung dari jarak: warga yang jauh tetap sampai
            float needed = Vector3.Distance(npc.transform.position, target) / Mathf.Max(0.5f, speed) + 4f;
            float t = 0f;
            while (t < needed && Vector3.Distance(npc.transform.position, target) > 0.35f)
            {
                t += Time.deltaTime;
                npc.transform.position = Vector3.MoveTowards(npc.transform.position, target, speed * Time.deltaTime);
                Vector3 dir = target - npc.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                    npc.transform.rotation = Quaternion.Slerp(npc.transform.rotation,
                        Quaternion.LookRotation(dir.normalized, Vector3.up), Time.deltaTime * 5f);
                yield return null;
            }
            if (actor != null) actor.FacePoint(playerPos);
        }

        private IEnumerator PopIn(Transform t)
        {
            Vector3 target = t.localScale;
            t.localScale = Vector3.zero;
            float k = 0f;
            while (k < 1f)
            {
                k += Time.deltaTime * 3.2f;
                t.localScale = target * Mathf.Clamp01(k);
                yield return null;
            }
            t.localScale = target;
        }

        // ------------------------------------------------------------------
        // Warga & potion
        // ------------------------------------------------------------------

        private readonly List<GameObject> _villagers = new List<GameObject>();
        private readonly List<GameObject> villagerTargets = new List<GameObject>();

        private void SpawnVillagers(Vector3 center, int count)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject v = BuildVillager(i, center);
                Vector3 pos = FindFreeSpot(center, 7f, 16f);
                v.transform.position = Grounded(pos);

                // NpcActor ikut mem-bob badan; untuk warga yang berlari, cukup
                // VillagerRunner yang mengatur gerak badannya.
                NpcActor idle = v.GetComponent<NpcActor>();
                if (idle != null) idle.enabled = false;

                VillagerRunner runner = v.GetComponent<VillagerRunner>();
                if (runner != null)
                {
                    runner.areaCenter = Grounded(center);
                    runner.areaRadius = 17f;
                }

                _villagers.Add(v);
                villagerTargets.Add(v);
                _spawned.Add(v);
            }
        }

        /// <summary>Warga: prefab peasant (4 model), fallback primitif kalau asset kosong.</summary>
        private GameObject BuildVillager(int index, Vector3 center)
        {
            EnsureVillagerTemplates();

            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            if (villagerTemplates != null && villagerTemplates.Length > 0)
            {
                GameObject prefab = villagerTemplates[index % villagerTemplates.Length];
                if (prefab != null)
                {
                    GameObject v = MissionActorFactory.BuildVillagerPrefab(prefab, null, center, rot);
                    if (v != null) return v;
                }
            }

            GameObject fallback = MissionActorFactory.BuildNpc(NpcKind.Villager, index);
            fallback.transform.rotation = rot;
            return fallback;
        }

        /// <summary>
        /// Memastikan daftar template warga masih VALID.
        ///
        /// Bug lama: array template diisi sekali di run pertama. Saat pemain
        /// mengulang game (main menu -> PLAY lagi), entri array bisa menunjuk
        /// objek yang sudah hancur sehingga BuildVillagerPrefab menerima null
        /// dan warganya jatuh ke fallback primitif (bukan aset peasant).
        /// Sekarang entri yang rusak dicari ulang dari scene.
        /// </summary>
        private void EnsureVillagerTemplates()
        {
            bool broken = villagerTemplates == null || villagerTemplates.Length == 0;
            if (!broken)
            {
                for (int i = 0; i < villagerTemplates.Length; i++)
                    if (villagerTemplates[i] == null) { broken = true; break; }
            }

            if (!broken) return;

            List<GameObject> vs = new List<GameObject>();
            for (int i = 1; i <= 4; i++)
            {
                GameObject t = FindSceneObject("MissionVillagerTemplate" + i);
                if (t != null) vs.Add(t);
            }
            if (vs.Count > 0) villagerTemplates = vs.ToArray();
        }

        private readonly List<GameObject> _potionProps = new List<GameObject>();

        /// <summary>Sebar ramuan healing acak di area (bisa diambil pemain).</summary>
        private void SpawnPotions(int count, Vector3 center, float minR, float maxR)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = FindFreeSpot(center, minR, maxR);
                GameObject p = MissionActorFactory.BuildPotionFromPrefab(bottleTemplate, null, Vector3.zero);
                if (p == null) continue;
                p.transform.position = Grounded(pos) + Vector3.up * 0.85f;
                _spawned.Add(p);
                _potionProps.Add(p);
            }
        }

        private void SpawnPotion(Vector3 pos)
        {
            GameObject p = MissionActorFactory.BuildPotionFromPrefab(bottleTemplate, null, Vector3.zero);
            if (p == null) return;
            p.transform.position = Grounded(pos) + Vector3.up * 0.85f;
            _spawned.Add(p);
            _potionProps.Add(p);
        }

        private void Update()
        {
            if (!_built) return;

            // jarak ke tujuan (teks kecil di panel misi)
            if (_showDistance && _marker != null && _hud != null && _player != null)
            {
                int metres = Mathf.RoundToInt(Horiz(playerPos, _marker.transform.position));
                if (metres != _lastMetres)          // hanya tulis kalau angka berubah
                {
                    _lastMetres = metres;
                    _hud.SetHint(metres + " m");
                }
            }

            // Tombol ESC pause harus selalu hidup selagi bermain (bukan saat dialog
            // atau adegan ending), jadi statusnya dipaksa tiap frame.
            if (_pause != null)
            {
                bool allow = _gameplayActive && !_endingPhase && !_tutorialOpen && (_dialogue == null || !_dialogue.IsOpen);
                if (allow != _lastAllowPause)
                {
                    _lastAllowPause = allow;
                    _pause.allowToggle = allow;
                }
            }

            // MID_Player.Start() menulis ulang targetFrameRate = -1 saat player
            // diaktifkan, jadi batas FPS ditegakkan lagi di sini.
            if (_gameplayActive && Application.targetFrameRate != 120)
                Application.targetFrameRate = 120;

            // Sampel FPS (rata-rata 1 detik) untuk mengukur optimasi.
            _fpsAccum += Time.unscaledDeltaTime;
            _fpsFrames++;
            if (_fpsAccum >= 1f)
            {
                fpsAverage = _fpsFrames / _fpsAccum;
                _fpsAccum = 0f;
                _fpsFrames = 0;
            }

            // potion pickup: cari ramuan terdekat
            if (_potionProps.Count > 0 && _player != null)
            {
                GameObject nearest = null;
                float nearestDist = 2.4f;
                for (int i = _potionProps.Count - 1; i >= 0; i--)
                {
                    if (_potionProps[i] == null) { _potionProps.RemoveAt(i); continue; }
                    float d = Vector3.Distance(playerPos, _potionProps[i].transform.position);
                    if (d < nearestDist) { nearestDist = d; nearest = _potionProps[i]; }
                }

                if (nearest != null)
                {
                    _hud.SetPrompt(MissionText.PotionPrompt);
                    if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        _hud.SetPrompt(string.Empty);
                        TakePotion(nearest);
                    }
                }
                else
                {
                    _hud.SetPrompt(string.Empty);
                }
            }

            // ---- pakai item: B buka tas, klik slot / angka 1-3, Q untuk ramuan ----
            if (_inventory != null && Keyboard.current != null && !_tutorialOpen)
            {
                if (Keyboard.current.bKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)
                {
                    _inventory.ToggleSlots();
                    if (_inventory.SlotsOpen) _hud.SetHint(MissionText.BagUseHint);
                    if (_uiSfx != null && _tick != null) _uiSfx.PlayOneShot(_tick, 0.5f);
                }

                if (Keyboard.current.digit1Key.wasPressedThisFrame) UseSlot(0);
                if (Keyboard.current.digit2Key.wasPressedThisFrame) UseSlot(1);
                if (Keyboard.current.digit3Key.wasPressedThisFrame) UseSlot(2);
                if (Keyboard.current.digit4Key.wasPressedThisFrame) UseSlot(3);

                if (Keyboard.current.qKey.wasPressedThisFrame) UseItem(MissionItem.HealingBrew);
            }
        }

        /// <summary>Pakai item ke-index dari kotak tas (tombol 1..4).</summary>
        private void UseSlot(int index)
        {
            if (_inventory == null) return;
            MissionItem item = _inventory.ItemAtSlot(index);
            if (!_inventory.Has(item)) return;
            UseItem(item);
        }

        private void TakePotion(GameObject prop)
        {
            _inventory.Add(MissionItem.HealingBrew);
            _inventory.ShowReceive(MissionItem.HealingBrew, 2.4f);   // popup "You Receive Healing Potion"
            if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 0.6f);

            if (prop != null)
            {
                _spawned.Remove(prop);
                _potionProps.Remove(prop);
                Destroy(prop);
            }
        }

        private void DrinkPotion()
        {
            UseItem(MissionItem.HealingBrew);
        }

        /// <summary>
        /// Pemakaian item dari tas (klik slot / tombol 1-3 / Q).
        ///   Runic Flintstone  -> bilah pedang menyala (attack speed +25%)
        ///   Ancestral Blood Charm -> melemahkan kutukan (syarat melukai bos)
        ///   Healing Potion    -> +60 HP, item habis terpakai
        /// </summary>
        public void UseItem(MissionItem item)
        {
            if (_inventory == null) return;
            if (!_inventory.Has(item)) return;

            if (item == MissionItem.HealingBrew)
            {
                if (_playerHealth == null) return;
                if (_playerHealth.CurrentHealth >= _playerHealth.MaxHealth)
                {
                    _hud.ShowSubtitle("Your health is already full.", 2.2f);
                    return;
                }

                // 1 klik = 1 ramuan. Punya 2 ramuan = klik 2x untuk memakai keduanya.
                float hpBefore = _playerHealth.CurrentHealth;
                _playerHealth.Heal(60f);
                float healed = _playerHealth.CurrentHealth - hpBefore;   // bisa < 60 kalau HP hampir penuh
                _inventory.Remove(MissionItem.HealingBrew);

                // tampilkan angka HP yang benar-benar didapat (bukan selalu 60)
                if (_buffHud != null)
                {
                    int shown = Mathf.Max(1, Mathf.RoundToInt(healed));
                    _buffHud.FlashGain("+" + shown + " HEALTH", 1.4f);
                }

                int left = _inventory.Count(MissionItem.HealingBrew);
                _hud.ShowSubtitle(MissionText.UsePotion + (left > 0 ? "  (" + left + " left)" : string.Empty), 2.6f);
                if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 0.6f);
                return;
            }

            if (item == MissionItem.Flintstone)
            {
                if (_flintstoneUsed) { _hud.ShowSubtitle("The Runic Flintstone is already burning.", 2.2f); return; }

                _flintstoneUsed = true;
                if (_midPlayer != null) _midPlayer.AddAttackSpeed(25f);   // bilah lebih panas
                if (_playerFx != null) _playerFx.SetFireBlade(true);      // pedang menyala + trail

                // panel buff kiri-tengah + angka besar sebentar di tengah layar
                if (_buffHud != null)
                {
                    _buffHud.AddBuff("flint", MissionText.BuffFlintValue, MissionText.BuffFlintSource);
                    _buffHud.FlashGain(MissionText.BuffFlintValue, 1.6f);
                }

                if (_midPlayer != null)
                    Debug.Log("[Mission] Runic Flintstone: attack speed sekarang " +
                              _midPlayer.attackSpeedPercent.ToString("F0") + "% (x" +
                              _midPlayer.AnimatorAttackSpeed.ToString("F2") + " animator)");

                _hud.ShowSubtitle(MissionText.UseFlintstone, 3.4f);

                if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 0.8f);
                return;
            }

            if (item == MissionItem.BloodCharm)
            {
                if (_bloodCharmUsed) { _hud.ShowSubtitle("The Ancestral Blood Charm is already invoked.", 2.2f); return; }

                _bloodCharmUsed = true;

                // aura merah menyala di seluruh tubuh karakter
                if (_playerFx != null) _playerFx.SetBloodAura(true);

                // damage naik 2x: cukup untuk menembus kebalannya
                float before = _hitbox != null ? _hitbox.damage : 0f;
                if (_hitbox != null) _hitbox.damage *= 2f;

                if (_buffHud != null)
                {
                    _buffHud.AddBuff("charm", MissionText.BuffCharmValue, MissionText.BuffCharmSource);
                    _buffHud.FlashGain("+100% ATTACK DAMAGE", 1.6f);
                }

                if (_hitbox != null)
                    Debug.Log("[Mission] Ancestral Blood Charm: damage " +
                              before.ToString("F0") + " -> " + _hitbox.damage.ToString("F0"));

                _hud.ShowSubtitle(MissionText.UseCharm, 3.4f);
                if (_uiSfx != null && _chime != null) _uiSfx.PlayOneShot(_chime, 0.8f);
                return;
            }
        }

        /// <summary>Pemain menabrak batas map (air / gunung): beri tahu sekali.</summary>
        private void OnBoundaryBlocked(string message)
        {
            if (_hud != null) _hud.ShowSubtitle(message, 2.6f);
        }

        // ==================================================================
        // Marker tujuan
        // ==================================================================

        private void SetMarker(Vector3 pos)
        {
            ClearMarker();

            GameObject root = new GameObject("ObjectiveMarker");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            Material m = MissionActorFactory.Mat(new Color(0.95f, 0.35f, 0.25f), true, 1.6f);
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Beam";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 18f, 0f);
            beam.transform.localScale = new Vector3(1.1f, 18f, 1.1f);
            Destroy(beam.GetComponent<Collider>());
            Renderer br = beam.GetComponent<Renderer>();
            br.sharedMaterial = m;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.transform.localScale = new Vector3(3.2f, 0.04f, 3.2f);
            Destroy(ring.GetComponent<Collider>());
            Renderer rr = ring.GetComponent<Renderer>();
            rr.sharedMaterial = m;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            root.AddComponent<MarkerPulse>();
            _marker = root;
        }

        private void ClearMarker()
        {
            if (_marker != null)
            {
                Destroy(_marker);
                _marker = null;
            }
        }

        // ==================================================================
        // Utilitas dunia
        // ==================================================================

        private Vector3 playerPos
        {
            get { return _player != null ? _player.transform.position : Vector3.zero; }
        }

        private static float Horiz(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>Y tanah sebenarnya (collider terrain), bukan atap.</summary>
        public static Vector3 Grounded(Vector3 p)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, p.y + 60f, p.z), Vector3.down, 160f,
                                                   ~0, QueryTriggerInteraction.Ignore);
            float best = float.NaN;
            for (int i = 0; i < hits.Length; i++)
            {
                string n = hits[i].collider.gameObject.name.ToLowerInvariant();
                if (n.IndexOf("terrain") < 0) continue;
                float y = hits[i].point.y;
                if (float.IsNaN(best) || y > best) best = y;
            }
            if (float.IsNaN(best)) return p;
            return new Vector3(p.x, best, p.z);
        }

        private static Vector3 FindFreeSpot(Vector3 center, float minR, float maxR)
        {
            for (int attempt = 0; attempt < 30; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(minR, maxR);
                Vector3 candidate = center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                Vector3 grounded = Grounded(candidate);

                if (Physics.CheckSphere(grounded + Vector3.up * 1.0f, 0.55f, ~0, QueryTriggerInteraction.Ignore))
                    continue;

                return grounded;
            }
            return Grounded(center);
        }

        private IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
        {
            float t = 0f;
            while (!condition() && t < timeout)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        // ==================================================================
        // Audio
        // ==================================================================

        private void PlayWorld(AudioClip clip, Vector3 pos, float volume, float maxDistance)
        {
            if (clip == null) return;

            GameObject go = new GameObject("Sfx_" + clip.name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 0.88f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.Play();

            Destroy(go, clip.length + 0.4f);
        }

        private AudioSource PlayWorldLoop(AudioClip clip, Vector3 pos, float volume, float minDist, float maxDist)
        {
            if (clip == null) return null;

            GameObject go = new GameObject("Loop_" + clip.name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 0.9f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.Play();

            return src;
        }

        private IEnumerator FadeOutSource(AudioSource src, float duration)
        {
            if (src == null) yield break;
            float start = src.volume;
            float t = 0f;
            while (t < duration && src != null)
            {
                t += Time.deltaTime;
                src.volume = Mathf.Lerp(start, 0f, t / duration);
                yield return null;
            }
            if (src != null) Destroy(src.gameObject);
        }

        // ==================================================================
        // Cuaca & fade
        // ==================================================================

        private void SetWeather(bool storm)
        {
            StormNightWeather weather = FindFirstObjectByType<StormNightWeather>(FindObjectsInactive.Include);
            if (weather != null) weather.SetClearSky(!storm);
        }

        /// <summary>
        /// Memudarkan tabir hitam misi.
        /// smoothEase = true memakai ease-in-out (dipakai untuk jembatan ke
        /// layar ending, supaya perpindahannya tidak "patah").
        /// </summary>
        private IEnumerator FadeScreen(float from, float to, float duration, bool smoothEase = false)
        {
            if (_fade == null) yield break;

            if (duration <= 0.0001f)
            {
                _fade.alpha = to;
                yield break;
            }

            _fade.alpha = from;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float e = smoothEase ? Mathf.SmoothStep(0f, 1f, k) : k;
                _fade.alpha = Mathf.Lerp(from, to, e);
                yield return null;
            }
            _fade.alpha = to;
        }

        // ==================================================================
        // Pemain
        // ==================================================================

        private void FreezePlayer(bool frozen)
        {
            if (_midPlayer != null) _midPlayer.enabled = !frozen;
            if (_playerInput != null) _playerInput.enabled = !frozen;

            if (frozen && _playerRb != null)
            {
                _playerRb.linearVelocity = Vector3.zero;
                _playerRb.angularVelocity = Vector3.zero;
            }
        }

        private void OnPauseChanged(bool paused)
        {
            if (_playerInput != null) _playerInput.enabled = !paused;
            if (_midPlayer != null) _midPlayer.enabled = !paused;
            ApplyGameplayCursor(paused);
        }

        /// <summary>
        /// Kursor selama gameplay: TIDAK terlihat di layar (terkunci di tengah),
        /// dan hanya muncul saat pemain menekan ESC (mode pause).
        /// Dipanggil setiap kali status pause berubah.
        /// </summary>
        private void ApplyGameplayCursor(bool paused)
        {
            if (!_gameplayActive || _endingPhase) return;

            if (paused || !lockCursorDuringPlay)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void BackToMainMenu()
        {
            ClearEnemiesAndActors();
            HideMissionUi();          // UI gameplay WAJIB dimatikan sebelum menu
            ExitWorldView();
            Time.timeScale = 1f;

            StoryFlow flow = FindFirstObjectByType<StoryFlow>(FindObjectsInactive.Include);
            if (flow != null) flow.AbortAndReturnToMenu();
            else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// Menyembunyikan SELURUH UI gameplay: panel misi, tas, dialog, panel
        /// blessing (buff), bar nyawa bos, popup tutorial, tombol pause, dan
        /// tabir hitamnya.
        ///
        /// Wajib dipanggil setiap kali keluar dari gameplay. Dulu UI ini
        /// dibiarkan hidup, jadi setelah pemain kembali ke menu utama panel
        /// blessing dan HUD misi masih tergambar di atas layar menu.
        /// </summary>
        private void HideMissionUi()
        {
            _gameplayActive = false;
            _tutorialOpen = false;

            if (_hud != null) _hud.SetVisible(false);
            if (_inventory != null) { _inventory.HidePopup(); _inventory.SetVisible(false); }
            if (_dialogue != null) _dialogue.SetVisible(false);
            if (_pause != null) { _pause.allowToggle = false; _pause.SetVisible(false); }
            if (_bossBar != null) _bossBar.Hide();
            if (_buffHud != null) { _buffHud.ClearAll(); _buffHud.SetVisible(false); }
            if (_tutorial != null) _tutorial.SetVisible(false);
            if (_fade != null) _fade.alpha = 0f;
        }

        // ==================================================================
        // Bersih-bersih
        // ==================================================================

        private void ClearEnemiesAndActors()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }
            _spawned.Clear();
            _villagers.Clear();
            villagerTargets.Clear();
            _enemyHealths.Clear();
            EnemyTransforms.Clear();
            _potionProps.Clear();
            ClearMarker();
        }

        /// <summary>Dipanggil saat cerita dibatalkan / scene dimuat ulang.</summary>
        public void Shutdown()
        {
            StopAllCoroutines();
            ClearEnemiesAndActors();

            _gameplayActive = false;
            _endingPhase = false;
            if (_hudCanvas != null) _hudCanvas.SetActive(false);
            if (_pause != null) _pause.SetVisible(false);
            if (_ambience != null) _ambience.Stop();
            ApplyGameplayPerformance(false);

            if (_uiRoot != null)
            {
                Destroy(_uiRoot);
                _uiRoot = null;
            }

            _hud = null;
            _dialogue = null;
            _inventory = null;
            _pause = null;

            if (_rig != null)
            {
                Destroy(_rig.gameObject);
                _rig = null;
            }

            if (_player != null) _player.SetActive(false);

            _audioRoot = null;
            _uiSfx = null;
            _built = false;
            _bossFight = false;
            _playerDead = false;
            _flintstoneUsed = false;
            _bloodCharmUsed = false;
            _potionProps.Clear();
            _showDistance = false;

            Time.timeScale = 1f;
        }
    }

    /// <summary>Denyut pelan untuk balok penanda tujuan.</summary>
    public class MarkerPulse : MonoBehaviour
    {
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private float _t;

        private void Start()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (_renderers == null || _block == null) return;

            _t += Time.deltaTime;
            float k = 0.55f + Mathf.Sin(_t * 2.4f) * 0.25f;
            Color c = new Color(0.95f * k, 0.35f * k, 0.25f * k, 1f);

            // MaterialPropertyBlock: tidak membuat instance material baru tiap
            // frame (dulu .material dipanggil per renderer per frame).
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer rd = _renderers[i];
                if (rd == null) continue;
                rd.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, c);
                _block.SetColor(EmissionId, c);
                rd.SetPropertyBlock(_block);
            }
        }
    }
}
