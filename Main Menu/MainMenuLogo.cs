using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Logo UMN di pojok KIRI-ATAS layar menu utama.
///
/// Logo ini menumpang di Canvas "Menu" (bukan di dalam panel MainMenu), karena
/// panel MainMenu itu kotaknya cuma selebar 900 px di tengah layar — kalau logo
/// ditaruh di dalamnya, dia tidak akan berada di pojok layar yang sebenarnya.
///
/// Supaya tetap "hanya di main menu", komponen ini menyembunyikan logonya
/// setiap kali panel MainMenu tidak aktif (mis. saat SETTINGS atau CREDITS
/// dibuka). Update() sengaja dipakai — bukan SetActive(false) pada objeknya
/// sendiri — karena objek yang dimatikan tidak bisa menghidupkan dirinya lagi.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class MainMenuLogo : MonoBehaviour
{
    [Tooltip("Panel menu utama. Logo hanya tampil saat panel ini aktif. " +
             "Kalau kosong, logo selalu tampil.")]
    public GameObject panel;

    [Tooltip("Gambar logo yang di-hide/show. Kosongkan = ambil Image di objek ini.")]
    public Graphic target;

    [Tooltip("Geser halus saat menu dibuka (opsional, 0 = matikan).")]
    public float fadeSpeed = 0f;

    private CanvasGroup _group;

    private void Awake()
    {
        if (target == null) target = GetComponent<Graphic>();
        _group = GetComponent<CanvasGroup>();
    }

    private void Update()
    {
        bool show = panel == null || panel.activeInHierarchy;

        if (target != null && target.enabled != show) target.enabled = show;

        if (_group != null && fadeSpeed > 0f)
        {
            float want = show ? 1f : 0f;
            if (!Mathf.Approximately(_group.alpha, want))
                _group.alpha = Mathf.MoveTowards(_group.alpha, want, Time.unscaledDeltaTime * fadeSpeed);
        }
    }
}
