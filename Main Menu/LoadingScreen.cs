using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mengatur fase LOADING sebelum main menu muncul.
///
/// Masalah yang diselesaikan:
///  1. Animator kamera (camera_loop_001) bergerak sejak Awake, jadi pergerakan
///     kamera main menu sudah jalan di balik panel loading. Sekarang animator
///     ditahan (speed = 0) sampai loading selesai, lalu baru dilepas.
///  2. MainMenu_UI.Start() memaksa ShowMainMenu() sehingga balapan dengan
///     LoadingScreen dan menu bisa muncul lebih awal. Sekarang MainMenu_UI
///     menunggu izin dari script ini.
///  3. Hujan tetap aktif selama loading. Karena Canvas memakai
///     ScreenSpaceCamera dengan planeDistance kecil, tetes hujan yang lebih
///     dekat dari panel ikut ter-render di atas gambar loading. Sekarang hujan
///     (dan suaranya) dimatikan selama loading, lalu dinyalakan saat selesai.
///
/// Urutan fase:
///   LOADING (progress bar) -> fade ke Main Menu -> kamera mulai bergerak
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    [Header("Panel")]
    public GameObject initialLoadingPanel;
    public GameObject mainMenuPanel;
    public Slider loadingBar;

    [Header("Durasi")]
    [Tooltip("Lama tahap loading (progress bar berjalan 0 -> 1).")]
    public float loadingDuration = 3f;
    [Tooltip("Lama fade dari gambar loading ke main menu.")]
    public float fadeDuration = 0.3f;
    [Tooltip("Jeda singkat setelah fade sebelum kamera mulai bergerak.")]
    public float cameraStartDelay = 0f;

    [Header("Kamera main menu")]
    [Tooltip("Animator yang menggerakkan kamera. Ditahan selama loading. Kosong = dicari otomatis.")]
    public Animator cameraAnimator;
    [Tooltip("Kecepatan animator setelah loading selesai.")]
    public float cameraPlaybackSpeed = 1f;

    [Header("Hujan saat loading")]
    [Tooltip("Particle system hujan. Dimatikan selama loading agar tidak tembus panel.")]
    public ParticleSystem rainParticles;
    [Tooltip("Particle system riak air. Dimatikan selama loading.")]
    public ParticleSystem rainSplashParticles;
    [Tooltip("Audio hujan. Dibisukan selama loading.")]
    public AudioSource rainAudio;
    [Tooltip("Objek cuaca. Kalau kosong, dicari otomatis lewat komponen StormNightWeather.")]
    public GameObject weatherRoot;

    [Header("Fade")]
    [Tooltip("CanvasGroup untuk fade panel loading. Kalau kosong, dibuat otomatis.")]
    public CanvasGroup loadingCanvasGroup;
    [Tooltip("CanvasGroup untuk fade main menu. Kalau kosong, dibuat otomatis.")]
    public CanvasGroup mainMenuCanvasGroup;

    /// <summary>True kalau fase loading sudah selesai dan main menu sudah boleh tampil.</summary>
    public bool IsFinished { get; private set; }

    private float timer;
    private bool started;

    // ------------------------------------------------------------------

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        BeginLoading();
    }

    private void Update()
    {
        if (!started || IsFinished) return;

        timer += Time.deltaTime;
        float progress = Mathf.Clamp01(timer / Mathf.Max(0.01f, loadingDuration));
        if (loadingBar != null) loadingBar.value = progress;

        if (timer >= loadingDuration) StartCoroutine(FinishLoading());
    }

    // ------------------------------------------------------------------
    // Fase loading
    // ------------------------------------------------------------------

    private void BeginLoading()
    {
        started = true;
        timer = 0f;
        IsFinished = false;

        // 1. Panel loading tampil, main menu disembunyikan.
        if (initialLoadingPanel != null) initialLoadingPanel.SetActive(true);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);

        if (loadingBar != null)
        {
            loadingBar.minValue = 0f;
            loadingBar.maxValue = 1f;
            loadingBar.value = 0f;
        }

        if (loadingCanvasGroup != null)
        {
            loadingCanvasGroup.alpha = 1f;
            loadingCanvasGroup.blocksRaycasts = true;
        }

        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.alpha = 0f;
            mainMenuCanvasGroup.blocksRaycasts = false;
            mainMenuCanvasGroup.interactable = false;
        }

        // 2. Kamera DITAHAN: animator tidak boleh jalan selama loading.
        HoldCamera();

        // 3. Hujan dimatikan supaya tidak terlihat menembus panel loading.
        SetRainActive(false);

        // 4. MainMenu_UI diberi tahu bahwa menu belum boleh tampil.
        MainMenu_UI[] menus = GetComponentsInChildren<MainMenu_UI>(true);
        for (int i = 0; i < menus.Length; i++) menus[i].SetReady(false);
    }

    private IEnumerator FinishLoading()
    {
        IsFinished = true;

        // 1. Fade panel loading keluar.
        if (loadingCanvasGroup != null && fadeDuration > 0.01f)
        {
            float t = 0f;
            float startAlpha = loadingCanvasGroup.alpha;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                loadingCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t / fadeDuration);
                yield return null;
            }
            loadingCanvasGroup.alpha = 0f;
        }

        // 2. Tukar panel: loading hilang, main menu muncul.
        if (initialLoadingPanel != null) initialLoadingPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);

        if (loadingCanvasGroup != null)
        {
            loadingCanvasGroup.blocksRaycasts = false;
            loadingCanvasGroup.alpha = 1f; // siap dipakai lagi kalau perlu
        }

        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.alpha = 1f;
            mainMenuCanvasGroup.blocksRaycasts = true;
            mainMenuCanvasGroup.interactable = true;
        }

        // 3. Izinkan MainMenu_UI menampilkan menunya.
        MainMenu_UI[] menus = GetComponentsInChildren<MainMenu_UI>(true);
        for (int i = 0; i < menus.Length; i++) menus[i].SetReady(true);

        // 4. Hujan baru dinyalakan setelah panel hilang, jadi tidak ada tetes
        //    yang sempat ter-render di atas gambar loading.
        SetRainActive(true);
        PrimeRain();

        // 5. Terakhir: lepaskan kamera supaya pergerakannya baru mulai sekarang.
        if (cameraStartDelay > 0f) yield return new WaitForSecondsRealtime(cameraStartDelay);
        ReleaseCamera();

        if (loadingBar != null) loadingBar.value = 1f;
    }

    /// <summary>
    /// Setelah hujan dihidupkan, isi langsung volume partikelnya supaya terlihat
    /// lebat sejak frame pertama (tidak "menetes" pelan dari kosong).
    /// </summary>
    private void PrimeRain()
    {
        if (rainParticles == null) return;
        BloodSlasher.Weather.StormNightWeather w =
            weatherRoot != null ? weatherRoot.GetComponent<BloodSlasher.Weather.StormNightWeather>() : null;
        if (w != null) w.PrimeRainVolume();
        else rainParticles.Play();
    }

    // ------------------------------------------------------------------
    // Kamera
    // ------------------------------------------------------------------

    /// <summary>Bekukan animator kamera di frame awalnya.</summary>
    private void HoldCamera()
    {
        if (cameraAnimator == null) return;
        cameraAnimator.speed = 0f;
        // Pastikan animator benar-benar evaluasi frame 0 (bukan posisi lama).
        cameraAnimator.Play(0, 0, 0f);
        cameraAnimator.Update(0f);
    }

    /// <summary>Mulai gerakkan kamera.</summary>
    private void ReleaseCamera()
    {
        if (cameraAnimator == null) return;
        cameraAnimator.speed = Mathf.Max(0.01f, cameraPlaybackSpeed);
    }

    // ------------------------------------------------------------------
    // Hujan
    // ------------------------------------------------------------------

    private void SetRainActive(bool active)
    {
        if (rainParticles != null)
        {
            rainParticles.gameObject.SetActive(active);
            if (active) rainParticles.Play();
        }

        if (rainSplashParticles != null)
        {
            rainSplashParticles.gameObject.SetActive(active);
            if (active) rainSplashParticles.Play();
        }

        if (rainAudio != null)
        {
            if (active)
            {
                rainAudio.mute = false;
                if (!rainAudio.isPlaying) rainAudio.Play();
            }
            else
            {
                rainAudio.mute = true;
            }
        }
    }

    // ------------------------------------------------------------------
    // Referensi otomatis
    // ------------------------------------------------------------------

    private void ResolveReferences()
    {
        if (cameraAnimator == null)
        {
            Camera cam = Camera.main;
            if (cam != null) cameraAnimator = cam.GetComponent<Animator>();
            if (cameraAnimator == null)
            {
                Animator[] all = FindObjectsByType<Animator>(FindObjectsSortMode.None);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].gameObject.name.ToLower().Contains("camera"))
                    {
                        cameraAnimator = all[i];
                        break;
                    }
                }
            }
        }

        if (weatherRoot == null)
        {
            BloodSlasher.Weather.StormNightWeather w =
                FindFirstObjectByType<BloodSlasher.Weather.StormNightWeather>(FindObjectsInactive.Include);
            if (w != null)
            {
                weatherRoot = w.gameObject;
                if (rainParticles == null) rainParticles = w.rain;
                if (rainSplashParticles == null) rainSplashParticles = w.rainSplash;
                if (rainAudio == null) rainAudio = w.rainAudio;
            }
        }

        if (loadingCanvasGroup == null && initialLoadingPanel != null)
            loadingCanvasGroup = EnsureCanvasGroup(initialLoadingPanel);

        if (mainMenuCanvasGroup == null && mainMenuPanel != null)
            mainMenuCanvasGroup = EnsureCanvasGroup(mainMenuPanel);
    }

    /// <summary>
    /// Ambil CanvasGroup; tambahkan kalau belum ada. Saat edit mode penambahan
    /// komponen ke prefab bisa membuat prefab "dirty" tanpa sengaja, jadi di
    /// edit mode kita hanya membaca dan membiarkan Awake saat Play yang menambah.
    /// </summary>
    private static CanvasGroup EnsureCanvasGroup(GameObject go)
    {
        if (go == null) return null;
        CanvasGroup cg = go.GetComponent<CanvasGroup>();
        if (cg != null) return cg;
        if (!Application.isPlaying) return null;
        return go.AddComponent<CanvasGroup>();
    }
}
