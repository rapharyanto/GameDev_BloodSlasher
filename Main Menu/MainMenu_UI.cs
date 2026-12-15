using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Mengatur panel-panel menu (Main / Settings / Credits) dan tombolnya.
///
/// Penting: script ini TIDAK langsung menampilkan menu di Start().
/// LoadingScreen yang memberi izin lewat SetReady(true) setelah fase loading
/// selesai. Tanpa gerbang ini, Start() MainMenu_UI dan Start() LoadingScreen
/// saling menimpa dan menu bisa muncul di balik panel loading.
/// </summary>
public class MainMenu_UI : MonoBehaviour
{
    public GameObject mainMenuPanel;
    public GameObject settingsPanel;
    public GameObject creditsPanel;

    [Tooltip("Kalau true, menu langsung tampil tanpa menunggu LoadingScreen. " +
             "Biarkan mati supaya loading screen yang mengatur urutannya.")]
    public bool showImmediately = false;

    private bool _ready;

    private void Start()
    {
        if (showImmediately) SetReady(true);
    }

    /// <summary>
    /// Dipanggil LoadingScreen. false = menu belum boleh tampil (masih loading),
    /// true = loading selesai, tampilkan menu utama.
    /// </summary>
    public void SetReady(bool ready)
    {
        _ready = ready;
        if (ready) ShowMainMenu();
    }

    public bool IsReady { get { return _ready; } }

    public void ShowMainMenu()
    {
        if (!_ready) return;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
    }

    public void OpenSettings()
    {
        if (!_ready) return;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        if (creditsPanel != null) creditsPanel.SetActive(false);
    }

    public void OpenCredits()
    {
        if (!_ready) return;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(true);
    }

    public void PlayGame()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public void QuitGame()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #else
        Application.Quit();
        #endif
    }
}