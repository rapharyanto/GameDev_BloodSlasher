using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BloodSlasher.Mission.EditorTools
{
    /// <summary>
    /// Wizard SETUP yang boleh dijalankan ulang kapan saja (idempotent).
    ///
    /// Yang dikerjakan:
    ///   1. Mengubah import `Assets/Mission_Asset/umn.png` jadi Sprite supaya
    ///      bisa dipakai komponen Image (defaultnya Texture2D -> tidak muncul).
    ///   2. Menaruh logo UMN di pojok kiri-atas layar MENU UTAMA
    ///      (Canvas "Menu" di scene The_Viking_Village), ukuran sedang.
    ///   3. Menyalakan parameter Animator "AttackSpeed" pada state slash1..slash6
    ///      milik Hero. TANPA ini, menaikkan attack speed lewat item tidak
    ///      berpengaruh apa pun ke animasi (ini sebab "kok ga kerasa").
    ///   4. Menyamakan `attackSpeedPercent` pemain di scene ke 100 (= kecepatan
    ///      normal), karena nilai lamanya (200) tidak pernah dibaca animator.
    ///
    /// Cara pakai: Tools > Blood Slasher > Setup Feedback Misi
    /// (atau dari kode: MissionFeedbackSetup.SetupAll()).
    /// </summary>
    public static class MissionFeedbackSetup
    {
        private const string LogoPath = "Assets/Mission_Asset/umn.png";
        private const string ScenePath = "Assets/Map/The_Viking_Village.unity";

        private const float LogoSize = 240f;        // px (ref 1920x1080); isi logo ~110x214
        private const float LogoMarginX = 44f;
        private const float LogoMarginY = 40f;

        [MenuItem("Tools/Blood Slasher/Setup Feedback Misi")]
        public static void SetupAll()
        {
            try
            {
                EnsureLogoSprite();
                SetupAnimatorAttackSpeed();
                SetupScene();

                AssetDatabase.SaveAssets();
                Debug.Log("[MissionSetup] selesai: logo UMN, parameter AttackSpeed, dan attackSpeedPercent pemain.");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[MissionSetup] GAGAL: " + e);
            }
        }

        // ==================================================================
        // 1. Import umn.png sebagai Sprite
        // ==================================================================

        public static void EnsureLogoSprite()
        {
            TextureImporter ti = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
            if (ti == null)
            {
                Debug.LogError("[MissionSetup] " + LogoPath + " tidak ditemukan.");
                return;
            }

            bool changed = false;

            if (ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (ti.spriteImportMode != SpriteImportMode.Single)
            {
                ti.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (!ti.alphaIsTransparency)
            {
                ti.alphaIsTransparency = true;      // logo punya latar transparan
                changed = true;
            }

            if (ti.mipmapEnabled)
            {
                ti.mipmapEnabled = false;           // UI tidak butuh mipmap
                changed = true;
            }

            if (changed)
            {
                ti.SaveAndReimport();
                Debug.Log("[MissionSetup] umn.png sekarang diimpor sebagai Sprite.");
            }
        }

        // ==================================================================
        // 2. Animator: parameter AttackSpeed benar-benar dipakai state slash
        // ==================================================================

        public static void SetupAnimatorAttackSpeed()
        {
            UnityEditor.Animations.AnimatorController ac = FindPlayerAnimator();
            if (ac == null)
            {
                Debug.LogError("[MissionSetup] AnimatorController pemain tidak ditemukan.");
                return;
            }

            bool hasParam = false;
            AnimatorControllerParameter[] pars = ac.parameters;
            for (int i = 0; i < pars.Length; i++)
                if (pars[i].name == "AttackSpeed") { hasParam = true; break; }

            if (!hasParam) ac.AddParameter("AttackSpeed", AnimatorControllerParameterType.Float);

            int touched = 0;
            for (int l = 0; l < ac.layers.Length; l++)
            {
                UnityEditor.Animations.AnimatorStateMachine sm = ac.layers[l].stateMachine;
                UnityEditor.Animations.ChildAnimatorState[] states = sm.states;

                for (int i = 0; i < states.Length; i++)
                {
                    UnityEditor.Animations.AnimatorState st = states[i].state;
                    if (st == null) continue;
                    if (!st.name.ToLowerInvariant().StartsWith("slash")) continue;

                    if (!st.speedParameterActive || st.speedParameter != "AttackSpeed")
                    {
                        st.speedParameterActive = true;
                        st.speedParameter = "AttackSpeed";
                        st.speed = 1f;                 // pengali dasar; nilainya dari parameter
                        EditorUtility.SetDirty(st);
                        touched++;
                    }
                }
            }

            if (touched > 0)
            {
                EditorUtility.SetDirty(ac);
                AssetDatabase.SaveAssets();
                Debug.Log("[MissionSetup] " + touched +
                          " state slash sekarang mempercepat animasi dari parameter AttackSpeed.");
            }
            else
            {
                Debug.Log("[MissionSetup] state slash sudah memakai parameter AttackSpeed.");
            }
        }

        private static UnityEditor.Animations.AnimatorController FindPlayerAnimator()
        {
            // 1) controller yang benar-benar dipakai MissionPlayer di scene
            Scene scene = SceneManager.GetActiveScene();
            GameObject player = FindByName(scene, "MissionPlayer");
            if (player != null)
            {
                Animator anim = player.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    UnityEditor.Animations.AnimatorController direct =
                        anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
                    if (direct != null) return direct;
                }
            }

            // 2) cadangan: cari file controller yang namanya mengandung hero/fire
            string[] guids = AssetDatabase.FindAssets("t:AnimatorController");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string low = path.ToLowerInvariant();
                if (!low.Contains("hero") && !low.Contains("fire")) continue;

                UnityEditor.Animations.AnimatorController ac =
                    AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
                if (ac != null) return ac;
            }
            return null;
        }

        // ==================================================================
        // 3 & 4. Scene: logo UMN di menu + attackSpeedPercent pemain
        // ==================================================================

        public static void SetupScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                Debug.Log("[MissionSetup] membuka " + ScenePath);
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            SetupMenuLogo(scene);
            SetupPlayerAttackSpeed(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scene.path);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Logo UMN di pojok kiri-atas Canvas "Menu", hanya saat menu utama aktif.</summary>
        private static void SetupMenuLogo(Scene scene)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
            if (sprite == null)
            {
                Debug.LogError("[MissionSetup] Sprite logo belum siap. Jalankan EnsureLogoSprite() dulu.");
                return;
            }

            Canvas menuCanvas = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length && menuCanvas == null; i++)
            {
                Canvas[] cs = roots[i].GetComponentsInChildren<Canvas>(true);
                for (int k = 0; k < cs.Length; k++)
                    if (cs[k] != null && cs[k].gameObject.name == "Menu") { menuCanvas = cs[k]; break; }
            }

            if (menuCanvas == null)
            {
                Debug.LogError("[MissionSetup] Canvas 'Menu' tidak ditemukan di scene.");
                return;
            }

            // panel menu utama (syarat tampil logonya)
            GameObject mainMenuPanel = null;
            Transform[] all = menuCanvas.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == "MainMenu") { mainMenuPanel = all[i].gameObject; break; }

            // pakai ulang objek logo kalau sudah pernah dibuat (jangan dobel)
            GameObject logo = null;
            for (int i = 0; i < menuCanvas.transform.childCount; i++)
            {
                Transform c = menuCanvas.transform.GetChild(i);
                if (c != null && c.name == "UMNLogo") { logo = c.gameObject; break; }
            }

            if (logo == null)
            {
                logo = new GameObject("UMNLogo", typeof(RectTransform));
                logo.transform.SetParent(menuCanvas.transform, false);
            }

            RectTransform rt = logo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(LogoMarginX, -LogoMarginY);
            rt.sizeDelta = new Vector2(LogoSize, LogoSize);
            rt.localScale = Vector3.one;

            Image img = logo.GetComponent<Image>();
            if (img == null) img = logo.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;                 // jangan menghalangi klik tombol
            img.color = new Color(1f, 1f, 1f, 1f);

            MainMenuLogo behaviour = logo.GetComponent<MainMenuLogo>();
            if (behaviour == null) behaviour = logo.AddComponent<MainMenuLogo>();
            behaviour.panel = mainMenuPanel;
            behaviour.target = img;

            EditorUtility.SetDirty(logo);
            EditorUtility.SetDirty(img);
            EditorUtility.SetDirty(behaviour);
            Debug.Log("[MissionSetup] logo UMN dipasang di kiri-atas menu utama (" + LogoSize + " px).");
        }

        /// <summary>attackSpeedPercent pemain = 100 (normal).</summary>
        private static void SetupPlayerAttackSpeed(Scene scene)
        {
            GameObject player = FindByName(scene, "MissionPlayer");
            if (player == null)
            {
                Debug.LogWarning("[MissionSetup] MissionPlayer tidak ditemukan.");
                return;
            }

            MID_Player mid = player.GetComponentInChildren<MID_Player>(true);
            if (mid == null)
            {
                Debug.LogWarning("[MissionSetup] MID_Player tidak ditemukan.");
                return;
            }

            if (!Mathf.Approximately(mid.attackSpeedPercent, 100f))
            {
                Debug.Log("[MissionSetup] attackSpeedPercent " + mid.attackSpeedPercent +
                          " -> 100 (normal). Nilai lama tidak berpengaruh karena animator tidak membacanya.");
                mid.attackSpeedPercent = 100f;
                EditorUtility.SetDirty(mid);
            }
        }

        private static GameObject FindByName(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] ts = roots[i].GetComponentsInChildren<Transform>(true);
                for (int k = 0; k < ts.Length; k++)
                    if (ts[k] != null && ts[k].gameObject.name == name) return ts[k].gameObject;
            }
            return null;
        }
    }
}
