using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BloodSlasher.Story
{
    /// <summary>
    /// Jembatan antara PROLOG narasi MISSION I dan gameplay sungguhan di map
    /// Viking Village.
    ///
    /// KENAPA SCRIPT INI ADA
    /// ---------------------
    /// Scene The_Viking_Village dipakai untuk DUA peran sekaligus:
    ///   1. Main menu + prolog  -> kamera sinematik "Cameras/CameraLoop" + Canvas "Menu"
    ///   2. Arena gameplay      -> Hero + "Main Camera" + spawner + Canvas HUD
    ///
    /// Supaya tidak ada dua kamera / dua AudioListener / dua EventSystem yang
    /// hidup bersamaan, semua objek gameplay disimpan NONAKTIF di scene dan
    /// baru dinyalakan di sini, tepat setelah narasi Mission I selesai.
    ///
    /// Semua referensi dicari lewat NAMA GameObject, jadi tidak perlu
    /// drag-and-drop apa pun di Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    public class Mission1Handoff : MonoBehaviour
    {
        [Header("Objek gameplay (dinyalakan)")]
        public string heroName = "Hero_Fire_Body";
        public string playerCameraName = "Main Camera";
        public string spawnerName = "spawn";
        public string hudCanvasName = "Canvas";

        [Header("Objek prolog (dimatikan)")]
        [Tooltip("Root 'Cameras' berisi CameraLoop + ControlSwitch. WAJIB dimatikan: " +
                 "ControlSwitch.Awake() memaksa CameraLoop aktif, dan tombol C bisa " +
                 "mengembalikan POV ke kamera prolog di tengah gameplay.")]
        public string cinematicCamerasName = "Cameras";
        public string menuCanvasName = "Menu";

        [Header("Transisi")]
        [Tooltip("Lama fade dari layar hitam narasi ke gameplay (detik).")]
        public float fadeDuration = 1.2f;

        [Tooltip("Jeda singkat di layar hitam sebelum fade dibuka (detik).")]
        public float holdBeforeFade = 0.15f;

        [Tooltip("Kurva fade: 0 = layar hitam pekat, 1 = gameplay terlihat penuh. " +
                 "Default ease-in-out (mulai pelan, cepat di tengah, melambat di akhir).")]
        public AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("Matikan suara hujan versi narasi; map punya hujan 3D sendiri.")]
        public bool muteStoryStorm = true;

        [Tooltip("Kunci kursor untuk kontrol kamera third-person.")]
        public bool lockCursor = true;

        public bool HasRun { get; private set; }

        // ------------------------------------------------------------------

        /// <summary>
        /// Jalankan peralihan POV. Dipanggil StoryFlow setelah paragraf
        /// pembuka MISSION I selesai diketik dan pemain menekan lanjut.
        /// </summary>
        public IEnumerator Run(StoryNarrationView view)
        {
            if (HasRun) yield break;
            HasRun = true;

            GameObject hero = FindInScene(heroName);
            GameObject cam = FindInScene(playerCameraName);
            GameObject spawner = FindInScene(spawnerName);
            GameObject hud = FindInScene(hudCanvasName);

            // 1) Hero dulu, supaya komponennya (Health, MID_Player, HeroHUD
            //    auto-wire) sudah siap sebelum kamera mengunci target.
            if (hero != null && !hero.activeSelf) hero.SetActive(true);

            // 2) Matikan kamera sinematik SEBELUM menyalakan kamera gameplay.
            //    Urutan ini penting supaya tidak ada dua AudioListener aktif
            //    dalam satu frame (Unity akan menampilkan warning dan suara
            //    bisa dobel).
            GameObject cinematic = FindInScene(cinematicCamerasName);
            if (cinematic != null && cinematic.activeSelf) cinematic.SetActive(false);

            // 3) Nyalakan kamera gameplay dan pastikan dia yang jadi Camera.main.
            if (cam != null)
            {
                cam.SetActive(true);
                cam.tag = "MainCamera";
                WireCamera(hero, cam);
            }

            // 4) Matikan canvas menu (panel loading, tombol, layar hitam menu).
            GameObject menu = FindInScene(menuCanvasName);
            if (menu != null && menu.activeSelf) menu.SetActive(false);

            // 5) HUD darah hero + spawner monster.
            if (hud != null && !hud.activeSelf) hud.SetActive(true);
            if (spawner != null && !spawner.activeSelf) spawner.SetActive(true);

            // 6) Cahaya kabut hujan ikut kamera baru.
            RepointWeatherCamera(cam);

            // 7) Suara hujan narasi dimatikan; map punya hujan 3D sendiri.
            if (muteStoryStorm && view != null) view.SetStormActive(false);

            // Satu frame: biar Start() kamera (cursor lock) & hero sudah jalan.
            yield return null;

            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            // 8) Buka layar hitam narasi -> gameplay terlihat, dengan easing
            //    ease-in-out supaya perpindahan POV terasa halus.
            if (view != null)
            {
                if (holdBeforeFade > 0f)
                    yield return new WaitForSecondsRealtime(holdBeforeFade);

                yield return FadeOutBlack(view, fadeDuration);

                view.ClearText();
                view.SetVisible(false);
            }
        }

        /// <summary>
        /// Fade dari layar hitam narasi (alpha ~0.86) ke gameplay (alpha 0)
        /// memakai kurva <see cref="fadeCurve"/> sehingga geraknya ease-in-out:
        /// mulai pelan, paling cepat di tengah, lalu melambat di akhir.
        /// </summary>
        private IEnumerator FadeOutBlack(StoryNarrationView view, float duration)
        {
            if (view == null || view.fadeImage == null) yield break;

            Color c = view.fadeImage.color;
            float startAlpha = c.a;

            if (duration <= 0.01f)
            {
                c.a = 0f;
                view.fadeImage.color = c;
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;

                float k = Mathf.Clamp01(t / duration);
                float eased = fadeCurve != null ? fadeCurve.Evaluate(k) : Mathf.SmoothStep(0f, 1f, k);

                c.a = Mathf.Lerp(startAlpha, 0f, eased);
                view.fadeImage.color = c;
                yield return null;
            }

            c.a = 0f;
            view.fadeImage.color = c;
        }

        // ------------------------------------------------------------------
        // Wiring pengaman
        //
        // Kalau nanti hero/kamera di-drag ulang dari prefab dan referensinya
        // kosong lagi, bagian ini yang memperbaikinya otomatis saat runtime.
        // ------------------------------------------------------------------

        private void WireCamera(GameObject hero, GameObject cam)
        {
            if (hero == null || cam == null) return;

            MID_Camera mc = cam.GetComponent<MID_Camera>();
            if (mc != null && mc.target == null) mc.target = hero.transform;

            MID_Player mp = hero.GetComponent<MID_Player>();
            if (mp != null)
            {
                if (mp.cameraTransform == null) mp.cameraTransform = cam.transform;

                // groundLayer kosong (Nothing) bikin Physics.Raycast tidak pernah
                // kena tanah -> _isGrounded selalu false -> lompat mati dan
                // semua serangan dianggap "air attack". Samakan dengan
                // CreatingPlayer yang memakai Everything.
                if (mp.groundLayer.value == 0) mp.groundLayer = ~0;
            }
        }

        private void RepointWeatherCamera(GameObject cam)
        {
            if (cam == null) return;

            Camera c = cam.GetComponent<Camera>();
            if (c == null) return;

            BloodSlasher.Weather.StormNightWeather[] all =
                FindObjectsByType<BloodSlasher.Weather.StormNightWeather>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (all[i].cam == null || !all[i].cam.gameObject.activeInHierarchy)
                    all[i].cam = c;
            }
        }

        // ------------------------------------------------------------------

        private static GameObject FindInScene(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                if (roots[i].name == name) return roots[i];

                Transform deep = FindDeep(roots[i].transform, name);
                if (deep != null) return deep.gameObject;
            }
            return null;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name) return child;

                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
