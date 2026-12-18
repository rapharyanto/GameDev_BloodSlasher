using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BloodSlasher.Weather
{
    /// <summary>
    /// Map Viking Village dikunci ke satu kondisi: MALAM BADAI (hujan deras + petir),
    /// obor padam semua. Tidak ada pergantian cuaca, tidak ada hotkey.
    ///
    /// SATU script ini menangani semuanya:
    ///   1. Pencahayaan malam badai (moon, ambient, fog, skybox, post exposure)
    ///   2. Petir (kilat berkedip + kilau pada hujan)
    ///   3. Hujan 3D (partikel streak + riak air di permukaan)
    ///
    /// HUJAN STATIS DI DUNIA - TIDAK MENGIKUTI KAMERA.
    /// Volume hujan ditaruh sekali di posisi tetap dan menutupi seluruh area yang
    /// dilewati kamera. Kamera bebas bergerak tanpa mengubah posisi atau arah hujan,
    /// persis seperti hujan sungguhan: airnya turun di tempat yang sama sementara
    /// orang berjalan menembusnya.
    ///
    /// Nilai diterapkan saat scene dibuka (edit mode) maupun saat Play.
    /// Partikel hanya bergerak di Play mode — itu perilaku normal Unity;
    /// di Scene view partikel tidak disimulasikan.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("BloodSlasher/Storm Night Weather")]
    public class StormNightWeather : MonoBehaviour
    {
        [Header("Referensi scene")]
        public Light sun;
        public Material skyboxMaterial;
        public Light lightningLight;
        public AudioSource rainAudio;
        public Camera cam;
        [Tooltip("Cahaya lembut di sekitar kamera yang memberi kesan udara basah/kabut hujan.")]
        public Light rainHazeLight;

        [Header("Obor (dipaksa mati)")]
        public Transform torchRoot;
        public bool disableAllTorches = true;

        [Header("Malam badai - kegelapan")]
        [Tooltip("Intensitas cahaya bulan. 0 = gelap total.")]
        public float moonIntensity = 0.06f;
        public Color moonColor = new Color(0.30f, 0.38f, 0.68f);
        [Tooltip("Ambient dikunci flat & gelap supaya skybox terang tidak menerangi scene.")]
        public Color ambientColor = new Color(0.045f, 0.055f, 0.095f);
        public float ambientIntensity = 1f;
        public Color fogColor = new Color(0.085f, 0.10f, 0.145f);
        public float fogDensity = 0.0015f;
        public Color skyTint = new Color(0.05f, 0.07f, 0.14f);
        public float skyExposure = 0.14f;

        [Header("Post-processing (kunci kecerahan akhir)")]
        [Tooltip("Volume yang dipakai untuk menaikkan exposure supaya map tetap terbaca.")]
        public UnityEngine.Rendering.Volume globalVolume;
        [Tooltip("Nilai postExposure pada ColorAdjustments. 0 = gelap total, 0.9 = malam badai yang masih terbaca.")]
        public float postExposure = 0.9f;

        // ------------------------------------------------------------------
        // HUJAN
        // ------------------------------------------------------------------

        [Header("Hujan - partikel")]
        [Tooltip("Particle system tetes hujan (streak). Posisinya statis di dunia.")]
        public ParticleSystem rain;
        [Tooltip("Particle system riak/cipratan air di permukaan tanah.")]
        public ParticleSystem rainSplash;
        [Tooltip("Material streak hujan (shader BloodSlasher/RainStreak).")]
        public Material rainMaterial;
        [Tooltip("Material riak air (shader BloodSlasher/RainRipple).")]
        public Material rainRippleMaterial;

        [Header("Hujan - area (statis di dunia)")]
        [Tooltip("Titik pusat volume hujan. Taruh di tengah area yang dilewati kamera.")]
        public Vector3 rainAreaCenter = new Vector3(-20f, 0f, 10f);
        [Tooltip("Lebar area hujan (meter, sumbu X dan Z). Harus menutupi seluruh jalur kamera.")]
        public float rainAreaSize = 260f;
        [Tooltip("Tinggi bidang spawn hujan, diukur dari rainAreaCenter.")]
        public float rainSpawnHeight = 26f;
        [Tooltip("Kedalaman volume di bawah rainAreaCenter. Tetes yang lewat sini sudah habis umurnya.")]
        public float rainBottomOffset = -14f;

        [Header("Hujan - intensitas")]
        [Range(0f, 1f)] public float rainIntensity = 1f;
        [Tooltip("Jumlah tetes baru per detik (saat intensitas = 1).")]
        public float rainDropsPerSecond = 9000f;
        public int rainMaxDrops = 40000;

        [Header("Hujan - fisika tetes")]
        [Tooltip("Kecepatan jatuh (m/s). Hujan lebat nyata ~9 m/s; 15-18 terlihat lebih dramatis.")]
        public float rainFallSpeed = 16f;
        [Tooltip("Percepatan gravitasi tambahan (0 = kecepatan konstan).")]
        public float rainGravity = 0.10f;
        [Tooltip("Lebar streak (meter).")]
        public float rainDropWidth = 0.030f;
        [Tooltip("Panjang streak = kecepatan x nilai ini. 0.09 = garis sekitar 1.5 m.")]
        public float rainStreakScale = 0.09f;

        [Header("Hujan - angin")]
        [Tooltip("Arah dan kekuatan angin dasar (m/s). Ini yang membuat hujan miring.")]
        public Vector2 rainWindDirection = new Vector2(4.5f, 2.0f);
        [Tooltip("Kekuatan hembusan tambahan (m/s). Bikin hujan bergoyang seperti di dunia nyata.")]
        public float rainGustStrength = 3.5f;
        [Tooltip("Kecepatan perubahan hembusan.")]
        public float rainGustSpeed = 0.16f;
        [Tooltip("Getaran halus per tetes supaya tidak semua jatuh sejajar sempurna.")]
        public float rainWobble = 0.10f;
        [Tooltip("Batas kemiringan hujan (faktor x kecepatan jatuh). 0.16 ~ 9 derajat dari vertikal.")]
        public float maxWindTiltFactor = 0.16f;

        [Header("Hujan - riak air di tanah")]
        public bool rainSplashEnabled = true;
        public float rainSplashPerSecond = 3000f;
        public float rainSplashRadius = 52f;
        public int rainSplashMaxParticles = 3200;
        public float rainSplashSize = 0.45f;
        public float rainSplashLifetime = 0.48f;
        [Tooltip("Seberapa tinggi raycast dimulai untuk mencari permukaan (tanah/atap).")]
        public float rainSplashProbeHeight = 26f;
        public LayerMask rainSplashMask = ~0;

        [Header("Hujan - overlay layar (opsional)")]
        [Tooltip("Overlay quad di depan kamera. Partikel 3D sudah cukup; biarkan mati agar tidak dobel.")]
        public bool useRainScreenOverlay = false;
        public MeshRenderer rainScreen;
        public float rainDensity = 850f;
        public float rainAlpha = 0.42f;
        public float rainSpeed = 2.0f;
        public float rainWidth = 0.010f;
        public float rainVolume = 0.85f;

        [Header("Kabut hujan")]
        [Tooltip("Kabut hujan tipis di sekitar kamera (bukan kabut scene).")]
        public bool rainHaze = true;
        [Range(0f, 0.25f)]
        public float rainHazeDensity = 0.035f;
        public Color rainHazeColor = new Color(0.28f, 0.32f, 0.40f);
        public float rainHazeRange = 42f;

        [Header("Petir")]
        public bool lightningEnabled = true;
        public float lightningMinDelay = 1.2f;
        public float lightningMaxDelay = 4.5f;
        public float lightningMinIntensity = 7f;
        public float lightningMaxIntensity = 16f;
        [Tooltip("Kilau hujan saat petir menyambar.")]
        public float lightningRainBoost = 1.4f;
        public float lightningRainBoostSmooth = 22f;

        private readonly List<Light> _torchLights = new List<Light>();
        private readonly List<ParticleSystem> _torchParticles = new List<ParticleSystem>();
        private readonly List<twinkle> _torchTwinkles = new List<twinkle>();
        private readonly List<float> _torchLightIntensity = new List<float>();

        // ------------------------------------------------------------------
        // LANGIT CERAH (happy ending / main menu setelah happy ending)
        // ------------------------------------------------------------------

        [Header("Langit cerah - happy ending")]
        [Tooltip("ON = badai berhenti, hujan mati, desa disinari matahari pagi.")]
        public bool clearSky = false;
        public Color daySunColor = new Color(1f, 0.94f, 0.82f);
        public float daySunIntensity = 1.25f;
        public Color dayAmbient = new Color(0.52f, 0.58f, 0.68f);
        public Color dayFogColor = new Color(0.74f, 0.79f, 0.86f);
        public float dayFogDensity = 0.0005f;
        public Color daySkyTint = new Color(1f, 1f, 1f);
        public float daySkyExposure = 1.05f;
        public float dayPostExposure = 0.12f;

        private bool _torchesCollected;
        private float _nextFlash;
        private Coroutine _flashRoutine;

        private float _rainBoost;
        private float _splashBudget;
        private Material _runtimeRainMat;
        private Material _runtimeRippleMat;

        // ------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------

        private void OnEnable()
        {
            ApplyStormNight();
            CollectTorches();
            DisableTorches();
            ConfigureRain();
            if (!Application.isPlaying) PrimeRainVolume();
        }

        private void Awake()
        {
            CollectTorches();

            // Tampilan hujan dipaksa "realistis" di sini (lihat komentar di
            // ApplyRealisticRainSettings) karena nilai yang tersimpan di scene
            // masih versi lama: garis panjang, tipis, dan jarang.
            ApplyRealisticRainSettings();

            // Cuaca menu SELALU ditentukan data permainan, bukan nilai serialized:
            //   happy ending tercapai -> cerah, selain itu -> malam hujan badai.
            clearSky = BloodSlasher.Story.AchievementStore.MenuBright;

            if (!clearSky) DisableTorches();
            EnsureAudio();
            ApplyStormNight();
            ConfigureRain();
            _nextFlash = Random.Range(0.8f, 2.5f);
        }

        /// <summary>
        /// Menyetel parameter hujan supaya terlihat seperti air, bukan garis.
        ///
        ///   * tetes lebih pendek (streak 0.035) tapi lebih lebar & lebih banyak
        ///   * cipratan (ripple) di tanah dirapatkan dan diperbesar
        ///
        /// Nilai di scene bisa berbeda, jadi di-clamp di sini supaya hasilnya
        /// konsisten di semua build.
        /// </summary>
        private void ApplyRealisticRainSettings()
        {
            rainDropWidth = Mathf.Clamp(rainDropWidth, 0.040f, 0.070f);
            rainStreakScale = Mathf.Clamp(rainStreakScale, 0.018f, 0.040f);
            rainDropsPerSecond = Mathf.Max(rainDropsPerSecond, 12000f);
            rainMaxDrops = Mathf.Max(rainMaxDrops, 45000);

            rainSplashEnabled = true;
            rainSplashPerSecond = Mathf.Max(rainSplashPerSecond, 5200f);
            rainSplashSize = Mathf.Clamp(rainSplashSize, 0.20f, 0.34f);
            rainSplashRadius = Mathf.Clamp(rainSplashRadius, 26f, 46f);
            rainSplashMaxParticles = Mathf.Max(rainSplashMaxParticles, 4200);

            // kabut basah tipis di sekitar kamera menambah kesan hujan nyata
            rainHaze = true;
            rainHazeDensity = Mathf.Clamp(rainHazeDensity, 0.02f, 0.06f);
        }

        private void Start()
        {
            // Volume hujan statis, tapi isi ulang di Start supaya frame pertama
            // langsung penuh (tidak terlihat seperti hujan baru mulai turun).
            // Saat loading screen aktif, hujan dimatikan oleh LoadingScreen;
            // jangan dihidupkan paksa di sini.
            if (IsSuppressedByLoading()) return;
            PrimeRainVolume();
        }

        /// <summary>
        /// True kalau ada LoadingScreen yang masih berjalan di scene.
        /// Dipakai supaya StormNightWeather tidak menyalakan hujan di balik
        /// panel loading (partikel bisa tembus panel karena Canvas memakai
        /// ScreenSpaceCamera dengan planeDistance kecil).
        /// </summary>
        private bool IsSuppressedByLoading()
        {
            LoadingScreen ls = FindFirstObjectByType<LoadingScreen>(FindObjectsInactive.Include);
            return ls != null && !ls.IsFinished;
        }

        private void Update()
        {
            UpdateRainLightningBoost(Time.deltaTime);

            if (!Application.isPlaying) return;

            // Langit cerah: tidak ada obor padam, tidak ada hujan, tidak ada petir.
            if (clearSky)
            {
                SuppressStorm();
                return;
            }

            // Obor tetap mati walaupun ada script lain yang mencoba menyalakannya.
            DisableTorches();

            UpdateRainWind(Time.deltaTime);

            if (rainSplashEnabled) EmitRainSplashes(Time.deltaTime);
            else if (rainSplash != null && rainSplash.isPlaying)
                rainSplash.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (lightningEnabled && lightningLight != null)
            {
                _nextFlash -= Time.deltaTime;
                if (_nextFlash <= 0f)
                {
                    _nextFlash = Random.Range(lightningMinDelay, lightningMaxDelay);
                    if (_flashRoutine != null) StopCoroutine(_flashRoutine);
                    _flashRoutine = StartCoroutine(FlashRoutine());
                }
            }
        }

        private void LateUpdate()
        {
            if (!useRainScreenOverlay || rainScreen == null) return;
            Camera c = cam != null ? cam : Camera.main;
            if (c == null) return;
            rainScreen.transform.position = c.transform.position + c.transform.forward * 0.55f;
            rainScreen.transform.rotation = c.transform.rotation;
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            ConfigureRain();
        }

        // ------------------------------------------------------------------
        // Terapkan kondisi malam badai
        // ------------------------------------------------------------------

        public void ApplyStormNight()
        {
            if (clearSky)
            {
                ApplyClearSky();
                return;
            }

            if (sun != null)
            {
                sun.color = moonColor;
                sun.intensity = moonIntensity;
                sun.transform.rotation = Quaternion.Euler(52f, 208f, 0f);
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }

            // Ambient FLAT + gelap: skybox tidak lagi menerangi scene.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.ambientIntensity = ambientIntensity;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            if (skyboxMaterial != null)
            {
                if (skyboxMaterial.HasProperty("_Tint")) skyboxMaterial.SetColor("_Tint", skyTint);
                if (skyboxMaterial.HasProperty("_Exposure")) skyboxMaterial.SetFloat("_Exposure", skyExposure);
                RenderSettings.skybox = skyboxMaterial;
            }

            // Overlay quad layar: hanya kalau memang diinginkan. Partikel 3D sudah
            // memberi kedalaman, jadi default-nya dimatikan agar tidak dobel.
            if (rainScreen != null)
            {
                rainScreen.gameObject.SetActive(useRainScreenOverlay);

                if (useRainScreenOverlay)
                {
                    Material m = rainScreen.sharedMaterial;
                    if (m != null)
                    {
                        if (m.HasProperty("_Density")) m.SetFloat("_Density", rainDensity);
                        if (m.HasProperty("_Width")) m.SetFloat("_Width", rainWidth);
                        if (m.HasProperty("_Speed")) m.SetFloat("_Speed", rainSpeed);
                        if (m.HasProperty("_Slant")) m.SetFloat("_Slant", 0f);
                        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.82f, 0.88f, 1f, rainAlpha));
                    }

                    Camera c = cam != null ? cam : Camera.main;
                    if (c != null)
                    {
                        if (rainScreen.transform.parent != c.transform)
                            rainScreen.transform.SetParent(c.transform, false);
                        rainScreen.transform.localPosition = new Vector3(0f, 0f, 0.55f);
                        rainScreen.transform.localRotation = Quaternion.identity;
                        rainScreen.transform.localScale = new Vector3(2.6f, 1.6f, 1f);
                    }
                }
            }

            if (rainHazeLight != null)
            {
                rainHazeLight.enabled = rainHaze;
                rainHazeLight.type = LightType.Point;
                rainHazeLight.color = rainHazeColor;
                rainHazeLight.intensity = rainHaze ? rainHazeDensity : 0f;
                rainHazeLight.range = rainHazeRange;
                rainHazeLight.shadows = LightShadows.None;
            }

            if (rainAudio != null)
            {
                // Suara hujan versi LAMA dimatikan permanen. Yang dipakai sekarang
                // aset baru: Assets/Mission_Asset/Sound Effect/rain_bgm_sound.ogg
                // (dimuat lewat Resources/Mission/rain_bgm_sound oleh MissionDirector
                // dan StoryBootstrap), bukan klip bawaan scene ini.
                rainAudio.volume = 0f;
                rainAudio.mute = true;
                rainAudio.Stop();
            }

            if (lightningLight != null)
            {
                lightningLight.intensity = 0f;
                lightningLight.color = new Color(0.86f, 0.91f, 1f);
            }

            ApplyPostExposure();
        }

        /// <summary>
        /// Badai <-> cerah. Dipakai director misi: badai saat bermain, cerah saat
        /// happy ending (dan tetap badai untuk bad ending).
        /// </summary>
        public void SetClearSky(bool clear)
        {
            clearSky = clear;

            if (clear)
            {
                SuppressStorm();
                ApplyClearSky();
            }
            else
            {
                ApplyStormNight();
                ConfigureRain();
                if (!IsSuppressedByLoading()) PrimeRainVolume();
                if (rainAudio != null) rainAudio.mute = false;
            }
        }

        /// <summary>Matikan hujan, petir, dan kabut hujan (tanpa menyentuh lighting).</summary>
        private void SuppressStorm()
        {
            if (rain != null && rain.isPlaying)
                rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (rainSplash != null && rainSplash.isPlaying)
                rainSplash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (rainAudio != null) rainAudio.mute = true;
            if (lightningLight != null) lightningLight.intensity = 0f;
            if (rainHazeLight != null) rainHazeLight.enabled = false;
            if (rainScreen != null) rainScreen.gameObject.SetActive(false);

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }
        }

        /// <summary>Pencahayaan siang yang bersih: matahari pagi, kabut tipis, langit terang.</summary>
        private void ApplyClearSky()
        {
            if (sun != null)
            {
                sun.color = daySunColor;
                sun.intensity = daySunIntensity;
                sun.transform.rotation = Quaternion.Euler(38f, 28f, 0f);
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = dayAmbient;
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = dayFogColor;
            RenderSettings.fogDensity = dayFogDensity;

            if (skyboxMaterial != null)
            {
                if (skyboxMaterial.HasProperty("_Tint")) skyboxMaterial.SetColor("_Tint", daySkyTint);
                if (skyboxMaterial.HasProperty("_Exposure")) skyboxMaterial.SetFloat("_Exposure", daySkyExposure);
                RenderSettings.skybox = skyboxMaterial;
            }

            if (rainScreen != null) rainScreen.gameObject.SetActive(false);
            if (rainHazeLight != null) rainHazeLight.enabled = false;
            if (rainAudio != null) rainAudio.mute = true;
            if (lightningLight != null) lightningLight.intensity = 0f;

            postExposure = dayPostExposure;
            ApplyPostExposure();

            // Pagi yang cerah: obor dinyalakan kembali (di malam badai obor mati
            // karena hujan; saat terang tidak perlu dimatikan).
            RestoreTorches();

            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Naikkan postExposure pada Global Volume. Tanpa ini, scene malam badai
        /// jadi terlalu gelap untuk dimainkan (hampir 100% piksel hitam).
        /// </summary>
        private void ApplyPostExposure()
        {
            UnityEngine.Rendering.Volume vol = globalVolume;
            if (vol == null)
            {
                GameObject go = GameObject.Find("Global Volume");
                if (go != null) vol = go.GetComponent<UnityEngine.Rendering.Volume>();
                if (vol == null)
                {
                    UnityEngine.Rendering.Volume[] all = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None);
                    if (all.Length > 0) vol = all[0];
                }
                globalVolume = vol;
            }
            if (vol == null || vol.profile == null) return;

            foreach (var comp in vol.profile.components)
            {
                if (comp == null) continue;
                if (comp.GetType().Name == "ColorAdjustments")
                {
                    UnityEngine.Rendering.Universal.ColorAdjustments ca =
                        comp as UnityEngine.Rendering.Universal.ColorAdjustments;
                    if (ca != null) ca.postExposure.value = postExposure;
                }
            }
        }

        // ------------------------------------------------------------------
        // HUJAN - konfigurasi partikel
        // ------------------------------------------------------------------

        public void ConfigureRain()
        {
            ResolveRainMaterials();
            ConfigureRainParticles();
            ConfigureRainSplash();
        }

        private void ResolveRainMaterials()
        {
            if (rainMaterial == null)
            {
                Shader s = Shader.Find("BloodSlasher/RainStreak");
                if (s != null)
                {
                    if (_runtimeRainMat == null)
                    {
                        _runtimeRainMat = new Material(s) { name = "RainStreak (runtime)" };
                        _runtimeRainMat.hideFlags = HideFlags.DontSave;
                    }
                    rainMaterial = _runtimeRainMat;
                }
            }

            if (rainRippleMaterial == null)
            {
                Shader s = Shader.Find("BloodSlasher/RainRipple");
                if (s != null)
                {
                    if (_runtimeRippleMat == null)
                    {
                        _runtimeRippleMat = new Material(s) { name = "RainRipple (runtime)" };
                        _runtimeRippleMat.hideFlags = HideFlags.DontSave;
                    }
                    rainRippleMaterial = _runtimeRippleMat;
                }
            }
        }

        private void ConfigureRainParticles()
        {
            if (rain == null) return;

            rain.transform.localScale = Vector3.one;

            // POSISI STATIS DI DUNIA. Tidak pernah di-update mengikuti kamera,
            // jadi arah dan lokasi hujan selalu tetap sementara kamera bergerak.
            rain.transform.position = rainAreaCenter + Vector3.up * rainSpawnHeight;

            // Arah jatuh sudah termasuk kemiringan angin. Transform diputar supaya
            // sumbu +Z lokal menunjuk ke arah jatuh:
            //   * shape Box yang tipis di sumbu Z menjadi bidang datar tegak lurus
            //     arah jatuh, jadi tetes spawn merata di seluruh area.
            //   * startSpeed (yang keluar searah +Z lokal) otomatis jadi arah jatuh.
            //
            // Kenapa tidak pakai velocityOverLifetime? Di Unity 6 modul itu hanya
            // menggeser posisi tanpa mengisi particle.velocity. Render mode Stretch
            // butuh particle.velocity untuk memanjangkan streak, jadi hasilnya
            // hujan akan tampak seperti titik-titik, bukan garis.
            ApplyRainFallDirection(0f, 0f);

            ParticleSystem.MainModule main = rain.main;
            main.loop = true;
            // Duration hanya boleh diubah saat sistem berhenti total, kalau tidak
            // Unity mengabaikannya dan meninggalkan sistem dalam state aneh.
            if (rain.isPlaying || rain.isPaused) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main.duration = 5f;
            // Prewarm dimatikan: dengan World simulation space, partikel hasil prewarm
            // tertinggal di posisi lama. Volume diisi lewat Simulate() di PrimeRainVolume.
            main.prewarm = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(64, rainMaxDrops);

            // Umur tetes = waktu tempuh dari bidang spawn sampai dasar volume.
            float travelDistance = Mathf.Max(1f, rainSpawnHeight - rainBottomOffset);
            float life = travelDistance / Mathf.Max(1f, rainFallSpeed);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.88f, life * 1.12f);

            // startSpeed = kecepatan jatuh searah +Z lokal (yang sudah diarahkan ke bawah).
            main.startSpeed = new ParticleSystem.MinMaxCurve(rainFallSpeed * 0.94f, rainFallSpeed * 1.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(rainDropWidth * 0.75f, rainDropWidth * 1.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 0f);
            main.gravityModifier = rainGravity;

            // Variasi alpha per tetes supaya tidak seragam.
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 1f, 1f, 0.55f),
                new Color(1f, 1f, 1f, 1.00f));

            // --- emission ---
            ParticleSystem.EmissionModule em = rain.emission;
            em.enabled = true;
            em.rateOverTime = Mathf.Max(0f, rainDropsPerSecond * Mathf.Clamp01(rainIntensity));

            // --- shape: slab tipis seluas area village, tegak lurus arah jatuh ---
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainAreaSize, rainAreaSize, 0.5f);
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.randomDirectionAmount = 0f;

            // Pastikan tidak ada modul lama yang mengganggu arah jatuh.
            ParticleSystem.VelocityOverLifetimeModule vel = rain.velocityOverLifetime;
            vel.enabled = false;
            ParticleSystem.ForceOverLifetimeModule force = rain.forceOverLifetime;
            force.enabled = false;

            // --- goyangan halus per tetes ---
            // Noise hanya dipakai untuk getaran kecil. Kalau strength terlalu besar,
            // tetes melenceng jauh dari volume dan hujan terlihat "berkeliaran".
            ParticleSystem.NoiseModule noise = rain.noise;
            noise.enabled = rainWobble > 0.001f;
            if (noise.enabled)
            {
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.strength = new ParticleSystem.MinMaxCurve(rainWobble * 0.5f, rainWobble);
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.25f;
                noise.damping = true;
                noise.octaveCount = 1;
            }

            // --- fade masuk/keluar ---
            ParticleSystem.ColorOverLifetimeModule col = rain.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(BuildRainFadeGradient());

            // --- sedikit mengecil saat memudar ---
            ParticleSystem.SizeOverLifetimeModule sol = rain.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.75f, 0.95f),
                new Keyframe(1f, 0.7f)));

            // --- renderer: stretched billboard = garis mengikuti arah jatuh ---
            ParticleSystemRenderer rd = rain.GetComponent<ParticleSystemRenderer>();
            if (rd != null)
            {
                rd.renderMode = ParticleSystemRenderMode.Stretch;
                rd.alignment = ParticleSystemRenderSpace.View;
                rd.velocityScale = rainStreakScale;
                rd.lengthScale = 1f;
                rd.sortMode = ParticleSystemSortMode.None;
                rd.minParticleSize = 0f;
                rd.maxParticleSize = 0f;
                rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rd.receiveShadows = false;
                rd.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                rd.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                // GPU instancing mematikan stretch bawaan Unity untuk shader custom:
                // quad harus dibuat di CPU supaya benar-benar memanjang mengikuti kecepatan.
                rd.enableGPUInstancing = false;
                rd.trailMaterial = null;
                // sharedMaterial hanya mengisi slot 0. Kalau renderer punya lebih dari
                // satu slot material (sisa konfigurasi sebelumnya), slot sisanya tetap
                // NULL dan Unity memakai Hidden/InternalErrorShader untuk slot itu —
                // hasilnya partikel hujan berwarna PINK. Jadi seluruh array diisi.
                if (rainMaterial != null) FillAllMaterialSlots(rd, rainMaterial);
            }

            if (!rain.gameObject.activeSelf) rain.gameObject.SetActive(true);
            if (!rain.isPlaying) rain.Play();
        }

        /// <summary>
        /// Arahkan sumbu +Z lokal particle system ke arah jatuh hujan.
        /// startSpeed keluar searah +Z lokal, jadi memutar transform = mengubah
        /// arah jatuh. Dipakai juga untuk kemiringan akibat angin, sehingga
        /// streak (yang mengikuti particle.velocity) ikut miring dengan benar.
        /// </summary>
        private void ApplyRainFallDirection(float windX, float windZ)
        {
            if (rain == null) return;

            Vector3 fall = new Vector3(windX, -Mathf.Max(1f, rainFallSpeed), windZ).normalized;
            // LookRotation membuat +Z lokal menunjuk ke arah jatuh.
            rain.transform.rotation = Quaternion.LookRotation(fall, Vector3.up);
        }

        private void ConfigureRainSplash()
        {
            if (rainSplash == null) return;

            rainSplash.transform.rotation = Quaternion.identity;
            rainSplash.transform.localScale = Vector3.one;

            ParticleSystem.MainModule main = rainSplash.main;
            main.loop = true;
            if (rainSplash.isPlaying || rainSplash.isPaused) rainSplash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main.duration = 5f;
            main.prewarm = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(64, rainSplashMaxParticles);
            main.startLifetime = new ParticleSystem.MinMaxCurve(rainSplashLifetime * 0.8f, rainSplashLifetime * 1.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(rainSplashSize * 0.7f, rainSplashSize * 1.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 1f, 1f, 0.55f),
                new Color(1f, 1f, 1f, 0.95f));
            main.gravityModifier = 0f;

            // Tidak emit otomatis: posisi riak ditentukan raycast ke permukaan.
            ParticleSystem.EmissionModule em = rainSplash.emission;
            em.enabled = true;
            em.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = rainSplash.shape;
            shape.enabled = false;

            ParticleSystem.ColorOverLifetimeModule col = rainSplash.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(BuildRippleGradient());

            // riak membesar sambil memudar
            ParticleSystem.SizeOverLifetimeModule sol = rainSplash.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.35f, 1f),
                new Keyframe(1f, 1.25f)));

            ParticleSystemRenderer rd = rainSplash.GetComponent<ParticleSystemRenderer>();
            if (rd != null)
            {
                // Horizontal billboard: riak rebah di permukaan, bukan menghadap kamera.
                rd.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                rd.alignment = ParticleSystemRenderSpace.World;
                rd.sortMode = ParticleSystemSortMode.None;
                rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rd.receiveShadows = false;
                rd.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                rd.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (rainRippleMaterial != null) FillAllMaterialSlots(rd, rainRippleMaterial);
            }

            if (!rainSplash.gameObject.activeSelf) rainSplash.gameObject.SetActive(true);
            if (!rainSplash.isPlaying) rainSplash.Play();
        }

        /// <summary>
        /// Isi SEMUA slot material pada renderer dengan material yang sama.
        ///
        /// Kenapa perlu: <c>renderer.sharedMaterial = m</c> hanya menulis slot 0.
        /// Kalau renderer punya slot lain (mis. sisa dari prefab atau dari
        /// perubahan render mode), slot itu tetap NULL dan Unity menggambar
        /// permukaan tersebut dengan Hidden/InternalErrorShader — tampil sebagai
        /// warna PINK terang. Ini penyebab hujan terlihat pink.
        /// </summary>
        private static void FillAllMaterialSlots(Renderer rd, Material mat)
        {
            if (rd == null || mat == null) return;

            int count = rd.sharedMaterials.Length;
            if (count <= 1)
            {
                // Jalur normal: satu slot, cukup sharedMaterial.
                rd.sharedMaterial = mat;
                return;
            }

            Material[] mats = new Material[count];
            for (int i = 0; i < count; i++) mats[i] = mat;
            rd.sharedMaterials = mats;
        }

        /// <summary>
        /// Isi volume hujan dengan partikel penuh (dari atas sampai bawah), supaya
        /// saat scene dibuka / Play dimulai hujan langsung terlihat lebat.
        /// </summary>
        public void PrimeRainVolume()
        {
            if (rain == null) return;

            if (rain.isPlaying) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rain.Clear();
            rain.Play();

            float travelDistance = Mathf.Max(1f, rainSpawnHeight - rainBottomOffset);
            float life = travelDistance / Mathf.Max(1f, rainFallSpeed);
            rain.Simulate(Mathf.Max(0.5f, life * 1.45f), true, true);

            // Simulate() meninggalkan sistem dalam keadaan PAUSED. Tanpa Play() lagi,
            // hujan akan membeku di udara dan tidak pernah bergerak.
            rain.Play();

            if (rainSplash != null) rainSplash.Clear();
        }

        private static Gradient BuildRainFadeGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.78f, 0.86f, 1f), 0f),
                    new GradientColorKey(new Color(0.86f, 0.92f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.92f, 0.96f, 1f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),   // muncul halus, tidak "pop"
                    new GradientAlphaKey(0.90f, 0.07f),
                    new GradientAlphaKey(1.00f, 0.55f),
                    new GradientAlphaKey(0.65f, 0.88f),
                    new GradientAlphaKey(0.00f, 1.00f),   // hilang sebelum menyentuh tanah
                });
            return g;
        }

        private static Gradient BuildRippleGradient()
        {
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.92f, 1f), 1f) },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.12f),
                    new GradientAlphaKey(0.55f, 0.55f),
                    new GradientAlphaKey(0.00f, 1.00f),
                });
            return g;
        }

        // ------------------------------------------------------------------
        // HUJAN - angin bergelombang (gust)
        // ------------------------------------------------------------------

        private void UpdateRainWind(float dt)
        {
            if (rain == null) return;

            // Dua lapis noise: satu lambat (hembusan besar), satu cepat (riak kecil).
            float t = Time.time * rainGustSpeed;
            float gx = Mathf.PerlinNoise(t, 0.13f) * 2f - 1f;
            float gz = Mathf.PerlinNoise(0.71f, t) * 2f - 1f;
            float fast = (Mathf.PerlinNoise(Time.time * rainGustSpeed * 3.7f, 5.3f) * 2f - 1f) * 0.35f;

            // Hembusan ditambahkan ke angin dasar, lalu dibatasi. Tanpa batas, gust
            // bisa membalik arah hujan dan membuatnya bergoyang seperti bendera.
            float wx = rainWindDirection.x + (gx + fast) * rainGustStrength;
            float wz = rainWindDirection.y + (gz - fast) * rainGustStrength;

            // Kemiringan hujan = arah angin dibanding kecepatan jatuh.
            // Karena yang diputar hanya transform (bukan posisi), volume hujan
            // tetap di tempat yang sama; hanya sudut jatuhnya yang berubah.
            //
            // Batas kemiringan dibuat kecil (default 16% dari kecepatan jatuh
            // ~ 9 derajat) supaya hujan terlihat jatuh hampir tegak. Sebelumnya
            // batasnya 42% sehingga streak terlihat miring seperti garis diagonal.
            float maxWind = rainFallSpeed * Mathf.Clamp(maxWindTiltFactor, 0.02f, 0.35f);
            Vector2 clamped = new Vector2(wx, wz);
            if (clamped.magnitude > maxWind) clamped = clamped.normalized * maxWind;

            ApplyRainFallDirection(clamped.x, clamped.y);
        }

        // ------------------------------------------------------------------
        // HUJAN - riak/cipratan air di permukaan
        // ------------------------------------------------------------------

        private void EmitRainSplashes(float dt)
        {
            if (rainSplash == null) return;
            if (!rainSplash.isPlaying) rainSplash.Play();

            _splashBudget += rainSplashPerSecond * dt * Mathf.Clamp01(rainIntensity);
            int count = Mathf.FloorToInt(_splashBudget);
            if (count <= 0) return;
            _splashBudget -= count;

            // Batasi per frame supaya tidak ada spike saat frame lambat.
            count = Mathf.Min(count, 90);

            // Riak disebar di sekitar area hujan (statis), bukan di sekitar kamera.
            Vector3 center = rainAreaCenter;

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.applyShapeToPosition = false;
            ep.velocity = Vector3.zero;

            for (int i = 0; i < count; i++)
            {
                Vector2 disc = Random.insideUnitCircle * rainSplashRadius;
                Vector3 origin = new Vector3(center.x + disc.x, center.y + rainSplashProbeHeight, center.z + disc.y);

                RaycastHit hit;
                if (!Physics.Raycast(origin, Vector3.down, out hit, rainSplashProbeHeight + 30f, rainSplashMask, QueryTriggerInteraction.Ignore))
                    continue;

                // Hanya permukaan yang menghadap ke atas (tanah, jalan, atap, air).
                if (hit.normal.y < 0.5f) continue;

                ep.position = hit.point + hit.normal * 0.015f;
                ep.startSize = rainSplashSize * Random.Range(0.55f, 1.2f);
                ep.startLifetime = rainSplashLifetime * Random.Range(0.75f, 1.25f);
                ep.rotation3D = Vector3.zero;
                rainSplash.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------
        // Petir -> kilau hujan
        // ------------------------------------------------------------------

        private void UpdateRainLightningBoost(float dt)
        {
            float target = 0f;
            if (lightningLight != null && lightningLight.enabled)
                target = Mathf.Clamp01(lightningLight.intensity / 10f);

            if (!Application.isPlaying)
            {
                _rainBoost = target;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, lightningRainBoostSmooth) * dt);
                _rainBoost = Mathf.Lerp(_rainBoost, target, k);
            }

            Shader.SetGlobalFloat("_RainLightningBoost", _rainBoost * lightningRainBoost);
        }

        // ------------------------------------------------------------------
        // API
        // ------------------------------------------------------------------

        public void SetRainIntensity(float value)
        {
            rainIntensity = Mathf.Clamp01(value);
            if (rain != null)
            {
                ParticleSystem.EmissionModule em = rain.emission;
                em.rateOverTime = rainDropsPerSecond * rainIntensity;
            }
        }

        // ------------------------------------------------------------------
        // Obor
        // ------------------------------------------------------------------

        public void CollectTorches()
        {
            if (_torchesCollected) return;

            Transform root = torchRoot;
            if (root == null)
            {
                GameObject found = GameObject.Find("Content/Props/TorchesFires");
                if (found != null) root = found.transform;
                else
                {
                    foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    {
                        if (t.name == "TorchesFires") { root = t; break; }
                    }
                }
            }
            if (root == null) { _torchesCollected = true; return; }

            _torchLights.Clear();
            _torchParticles.Clear();
            _torchTwinkles.Clear();

            foreach (Light l in root.GetComponentsInChildren<Light>(true)) _torchLights.Add(l);
            foreach (ParticleSystem p in root.GetComponentsInChildren<ParticleSystem>(true)) _torchParticles.Add(p);
            foreach (twinkle t in root.GetComponentsInChildren<twinkle>(true)) _torchTwinkles.Add(t);

            // simpan intensitas asli supaya bisa dinyalakan lagi saat cuaca cerah
            _torchLightIntensity.Clear();
            for (int i = 0; i < _torchLights.Count; i++)
                _torchLightIntensity.Add(_torchLights[i] != null ? _torchLights[i].intensity : 1f);

            _torchesCollected = true;
        }

        /// <summary>
        /// Nyalakan kembali semua obor (dipakai saat langit cerah: pagi setelah
        /// happy ending / main menu cerah). Sebelumnya obor mati permanen karena
        /// hanya ada DisableTorches tanpa kebalikannya.
        /// </summary>
        public void RestoreTorches()
        {
            if (!disableAllTorches) return;
            if (!_torchesCollected) CollectTorches();

            for (int i = 0; i < _torchTwinkles.Count; i++)
            {
                if (_torchTwinkles[i] != null && !_torchTwinkles[i].enabled) _torchTwinkles[i].enabled = true;
            }

            for (int i = 0; i < _torchLights.Count; i++)
            {
                Light l = _torchLights[i];
                if (l == null) continue;
                l.enabled = true;
                if (_torchLightIntensity.Count > i && _torchLightIntensity[i] > 0.01f)
                    l.intensity = _torchLightIntensity[i];
                else if (l.intensity < 0.01f)
                    l.intensity = 1.2f;      // nilai wajar kalau dulu ikut dimatikan
            }

            for (int i = 0; i < _torchParticles.Count; i++)
            {
                ParticleSystem ps = _torchParticles[i];
                if (ps == null) continue;
                if (!ps.gameObject.activeSelf) ps.gameObject.SetActive(true);
                if (!ps.isPlaying) ps.Play();
            }
        }

        public void DisableTorches()
        {
            if (!disableAllTorches) return;
            if (!_torchesCollected) CollectTorches();

            // twinkle menulis light.intensity tiap frame -> harus dimatikan.
            for (int i = 0; i < _torchTwinkles.Count; i++)
            {
                if (_torchTwinkles[i] != null && _torchTwinkles[i].enabled) _torchTwinkles[i].enabled = false;
            }

            for (int i = 0; i < _torchLights.Count; i++)
            {
                Light l = _torchLights[i];
                if (l == null) continue;
                l.intensity = 0f;
                l.enabled = false;
            }

            for (int i = 0; i < _torchParticles.Count; i++)
            {
                ParticleSystem ps = _torchParticles[i];
                if (ps == null) continue;
                if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Clear();
            }
        }

        public int TorchLightCount { get { return _torchLights.Count; } }
        public int TorchParticleCount { get { return _torchParticles.Count; } }
        public int TorchTwinkleCount { get { return _torchTwinkles.Count; } }

        // ------------------------------------------------------------------
        // Petir
        // ------------------------------------------------------------------

        private IEnumerator FlashRoutine()
        {
            int strikes = Random.Range(1, 4);
            for (int i = 0; i < strikes; i++)
            {
                if (lightningLight == null) yield break;
                lightningLight.intensity = Random.Range(lightningMinIntensity, lightningMaxIntensity);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                lightningLight.intensity = 0f;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.20f));
            }
            _flashRoutine = null;
        }

        // ------------------------------------------------------------------
        // Audio hujan
        // ------------------------------------------------------------------

        private void EnsureAudio()
        {
            if (rainAudio == null) return;
            if (rainAudio.clip == null) rainAudio.clip = MakeRainClip();
            rainAudio.loop = true;
            rainAudio.playOnAwake = true;
            rainAudio.spatialBlend = 0f;
            rainAudio.volume = rainVolume;
            if (!rainAudio.isPlaying) rainAudio.Play();
        }

        private static AudioClip MakeRainClip()
        {
            const int sr = 44100;
            const int seconds = 4;
            int len = sr * seconds;
            float[] data = new float[len];
            System.Random rnd = new System.Random(20261207);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp1 = Mathf.Lerp(lp1, n, 0.28f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.10f);
                data[i] = (lp2 * 0.85f + n * 0.10f) * 0.55f;
            }

            int fade = sr / 4;
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                data[i] = Mathf.Lerp(data[len - fade + i], data[i], w);
            }

            AudioClip clip = AudioClip.Create("RainLoop", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
