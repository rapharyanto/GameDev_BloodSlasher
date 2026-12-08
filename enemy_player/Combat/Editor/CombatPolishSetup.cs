using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EPCombat.EditorTools
{
    /// <summary>
    /// Setup otomatis untuk: HUD hero (bar health + bar dash), dash hero (animasi + cooldown),
    /// dan efek percikan darah dua arah.
    ///
    /// Menu: Tools > Enemy Player Combat > 2. Setup HUD + Dash + Blood FX
    ///
    /// Aman dijalankan ulang (idempotent): komponen/asset yang sudah ada dipakai lagi,
    /// cuma nilainya yang di-set ulang.
    /// </summary>
    public static class CombatPolishSetup
    {
        private const string VfxFolder = "Assets/enemy_player/Combat/VFX";
        private const string BloodTexPath = VfxFolder + "/Textures/BloodDot.png";
        private const string BloodMatDropletPath = VfxFolder + "/BloodDroplet.mat";
        private const string BloodMatMistPath = VfxFolder + "/BloodMist.mat";
        private const string BloodPrefabPath = VfxFolder + "/BloodSplatter.prefab";
        private const string TrailMatPath = VfxFolder + "/DashTrail.mat";

        private const string DashFbxPath = "Assets/enemy_player/Hero_Asset/Animations/Fire/Dash/Dash_Roll.fbx";
        private const string HeroFbxPath = "Assets/enemy_player/Hero_Asset/Models/Fire/Hero_Fire_Body.fbx";
        private const string HeroDeathClipPath = "Assets/enemy_player/Hero_Asset/Animations/Fire/Fire_Death.anim";

        private const string HeroCtrlPath = "Assets/enemy_player/fire_AnimatorController.controller";
        private const string BlueBarSpritePath = "Assets/enemy_player/bar/Health System/Textures/Healthbar-Filled-Blue.png";

        private const float DashDuration = 0.38f;

        [MenuItem("Tools/Enemy Player Combat/2. Setup HUD + Dash + Blood FX", false, 1)]
        public static void SetupAll()
        {
            try
            {
                EnsureFolder(VfxFolder);
                EnsureFolder(VfxFolder + "/Textures");

                AnimationClip dashClip = ConfigureDashImport();
                Sprite blueSprite = ConfigureBlueBarSprite();
                GameObject bloodPrefab = BuildBloodPrefab();
                PatchEnemyPrefab(bloodPrefab);
                PatchHeroAnimator(dashClip);
                WireScene(bloodPrefab, blueSprite);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[POLISH] ===============================================");
                Debug.Log("[POLISH] SELESAI: HUD hero + dash + blood FX sudah terpasang.");
                Debug.Log("[POLISH] Dash clip : " + (dashClip != null ? dashClip.name + " (" + dashClip.length.ToString("F2") + "s)" : "TIDAK ADA"));
                Debug.Log("[POLISH] Blood FX  : " + BloodPrefabPath);
                Debug.Log("[POLISH] ===============================================");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[POLISH] GAGAL: " + e.Message + "\n" + e.StackTrace);
            }
        }

        // ============================================================ 1. DASH CLIP

        /// <summary>
        /// Import Dash_Roll.fbx sebagai animasi Humanoid yang menumpang Avatar hero,
        /// jadi klipnya bisa langsung dipakai di rig Hero_Fire_Body.
        /// </summary>
        private static AnimationClip ConfigureDashImport()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(DashFbxPath) == null)
            {
                Debug.LogWarning("[POLISH] FBX dash tidak ada: " + DashFbxPath);
                return null;
            }

            Avatar heroAvatar = GetAvatar(HeroFbxPath);

            ModelImporter imp = AssetImporter.GetAtPath(DashFbxPath) as ModelImporter;
            if (imp != null)
            {
                // Humanoid dengan Avatar buatan sendiri: Unity akan me-retarget klip ini
                // ke rig hero saat diputar (bone-nya beda nama, jadi tidak bisa CopyFromOther).
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.animationCompression = ModelImporterAnimationCompression.Optimal;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importBlendShapes = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
                Debug.Log("[POLISH] Import dash di-set Humanoid (avatar sendiri, retarget otomatis ke rig hero).");
            }

            Avatar dashAvatar = GetAvatar(DashFbxPath);
            if (dashAvatar != null && !dashAvatar.isValid)
                Debug.LogWarning("[POLISH] Avatar dash belum valid. Cek import setting Dash_Roll.fbx (Rig = Humanoid).");
            if (heroAvatar == null)
                Debug.LogWarning("[POLISH] Avatar hero tidak ketemu: " + HeroFbxPath);

            AnimationClip best = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(DashFbxPath))
            {
                AnimationClip c = o as AnimationClip;
                if (c == null) continue;
                if (c.name.StartsWith("__preview__")) continue;
                if (best == null || c.length > best.length) best = c;
            }

            if (best != null)
            {
                AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(best);
                if (s.loopTime)
                {
                    s.loopTime = false;
                    AnimationUtility.SetAnimationClipSettings(best, s);
                    EditorUtility.SetDirty(best);
                }
            }

            return best;
        }

        private static Avatar GetAvatar(string fbxPath)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                Avatar a = o as Avatar;
                if (a != null) return a;
            }
            return null;
        }

        // ============================================================ 2. SPRITE BAR BIRU

        private static Sprite ConfigureBlueBarSprite()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(BlueBarSpritePath) == null)
            {
                Debug.LogWarning("[POLISH] Sprite bar biru tidak ada: " + BlueBarSpritePath);
                return null;
            }

            TextureImporter ti = AssetImporter.GetAtPath(BlueBarSpritePath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
                Debug.Log("[POLISH] Sprite bar biru di-import sebagai Sprite.");
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(BlueBarSpritePath);
        }

        // ============================================================ 3. BLOOD VFX

        private static GameObject BuildBloodPrefab()
        {
            Texture2D dot = EnsureBloodTexture();
            Material dropletMat = EnsureMaterial(BloodMatDropletPath, "Universal Render Pipeline/Unlit",
                                                 new Color(0.62f, 0.03f, 0.03f, 1f), null);
            Material mistMat = EnsureMaterial(BloodMatMistPath, "Sprites/Default",
                                             new Color(0.75f, 0.05f, 0.05f, 1f), dot);

            // ---------- root ----------
            GameObject root = new GameObject("BloodSplatter");

            // ---------- droplets (mesh sphere, kena gravitasi) ----------
            GameObject dropGo = new GameObject("Droplets");
            dropGo.transform.SetParent(root.transform, false);
            ParticleSystem drops = dropGo.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule dm = drops.main;
            dm.duration = 1f;
            dm.loop = false;
            dm.playOnAwake = false;
            dm.simulationSpace = ParticleSystemSimulationSpace.World;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.5f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            dm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.02f, 0.02f, 1f),
                                                              new Color(0.85f, 0.09f, 0.05f, 1f));
            dm.gravityModifier = 1.7f;
            dm.maxParticles = 200;
            dm.startSizeMultiplier = 1f;

            ParticleSystem.EmissionModule de = drops.emission;
            de.enabled = false;

            ParticleSystem.ShapeModule ds = drops.shape;
            ds.enabled = true;
            ds.shapeType = ParticleSystemShapeType.Cone;
            ds.angle = 32f;
            ds.radius = 0.03f;
            ds.rotation = Vector3.zero;   // kerucut menyembur ke +Z lokal

            ParticleSystem.ColorOverLifetimeModule dcol = drops.colorOverLifetime;
            dcol.enabled = true;
            Gradient dg = new Gradient();
            dg.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.85f, 0.06f, 0.04f), 0f),
                    new GradientColorKey(new Color(0.35f, 0.01f, 0.01f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            dcol.color = new ParticleSystem.MinMaxGradient(dg);

            ParticleSystem.SizeOverLifetimeModule dsz = drops.sizeOverLifetime;
            dsz.enabled = true;
            dsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));

            ParticleSystemRenderer dr = dropGo.GetComponent<ParticleSystemRenderer>();
            dr.renderMode = ParticleSystemRenderMode.Mesh;
            dr.mesh = GetBuiltinSphereMesh();
            dr.material = dropletMat;
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dr.receiveShadows = false;
            dr.maxParticleSize = 0.3f;

            // ---------- mist (billboard halus) ----------
            GameObject mistGo = new GameObject("Mist");
            mistGo.transform.SetParent(root.transform, false);
            ParticleSystem mist = mistGo.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule mm = mist.main;
            mm.duration = 1f;
            mm.loop = false;
            mm.playOnAwake = false;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.1f, 0.08f, 0.9f),
                                                              new Color(0.5f, 0.02f, 0.02f, 0.8f));
            mm.gravityModifier = 0.3f;
            mm.maxParticles = 60;

            ParticleSystem.EmissionModule me = mist.emission;
            me.enabled = false;

            ParticleSystem.ShapeModule ms = mist.shape;
            ms.enabled = true;
            ms.shapeType = ParticleSystemShapeType.Cone;
            ms.angle = 45f;
            ms.radius = 0.02f;
            ms.rotation = Vector3.zero;

            ParticleSystem.SizeOverLifetimeModule msz = mist.sizeOverLifetime;
            msz.enabled = true;
            msz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));

            ParticleSystem.ColorOverLifetimeModule mcol = mist.colorOverLifetime;
            mcol.enabled = true;
            Gradient mg = new Gradient();
            mg.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.75f, 0.05f, 0.05f), 0f),
                    new GradientColorKey(new Color(0.35f, 0.02f, 0.02f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.9f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            mcol.color = new ParticleSystem.MinMaxGradient(mg);

            ParticleSystemRenderer mr = mistGo.GetComponent<ParticleSystemRenderer>();
            mr.renderMode = ParticleSystemRenderMode.Billboard;
            mr.material = mistMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // ---------- komponen penggerak ----------
            BloodSplatter bs = root.AddComponent<BloodSplatter>();
            bs.droplets = drops;
            bs.mist = mist;
            bs.dropletCount = 16;
            bs.mistCount = 8;
            bs.lifeTime = 2.5f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BloodPrefabPath);
            Object.DestroyImmediate(root);

            Debug.Log("[POLISH] Prefab darah dibuat: " + BloodPrefabPath);
            return prefab;
        }

        private static Mesh GetBuiltinSphereMesh()
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            return m;
        }

        private static Texture2D EnsureBloodTexture()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(BloodTexPath) != null)
                return AssetDatabase.LoadAssetAtPath<Texture2D>(BloodTexPath);

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxR = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / maxR;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;                      // falloff lembut
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            File.WriteAllBytes(BloodTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(BloodTexPath);

            TextureImporter ti = AssetImporter.GetAtPath(BloodTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            Debug.Log("[POLISH] Tekstur darah dibuat: " + BloodTexPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BloodTexPath);
        }

        private static Material EnsureMaterial(string path, string shaderName, Color color, Texture2D tex)
        {
            Shader sh = Shader.Find(shaderName);
            if (sh == null)
            {
                sh = Shader.Find("Sprites/Default");
                Debug.LogWarning("[POLISH] Shader '" + shaderName + "' tidak ketemu, pakai Sprites/Default.");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = sh;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex") && tex != null) mat.SetTexture("_MainTex", tex);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ============================================================ 3b. PREFAB ENEMY

        /// <summary>
        /// Prefab enemy yang dipakai spawner juga harus punya BloodHitEffect,
        /// kalau tidak enemy hasil spawn tidak mengeluarkan percikan darah.
        /// </summary>
        private static void PatchEnemyPrefab(GameObject bloodPrefab)
        {
            const string enemyPrefabPath = "Assets/enemy_player/Enemy_Asset/Monster05/Prefab/Enemy_Monster05.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefabPath) == null)
            {
                Debug.LogWarning("[POLISH] Prefab enemy tidak ketemu: " + enemyPrefabPath);
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(enemyPrefabPath);
            BloodHitEffect bs = root.GetComponent<BloodHitEffect>();
            if (bs == null) bs = root.AddComponent<BloodHitEffect>();
            bs.bloodPrefab = bloodPrefab;
            bs.debugLogs = true;

            PrefabUtility.SaveAsPrefabAsset(root, enemyPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);

            Debug.Log("[POLISH] Prefab enemy dipatch: BloodHitEffect.");
        }

        // ============================================================ 4. ANIMATOR HERO
        private static void PatchHeroAnimator(AnimationClip dashClip)
        {
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroCtrlPath);
            if (ctrl == null) throw new System.Exception("Hero controller tidak ketemu: " + HeroCtrlPath);

            bool hasParam = false;
            foreach (AnimatorControllerParameter p in ctrl.parameters)
                if (p.name == "Dash") hasParam = true;
            if (!hasParam) ctrl.AddParameter("Dash", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = FindState(sm, "Fire_Idle");
            AnimatorState run = FindState(sm, "Fire_Running");

            AnimatorState dash = FindState(sm, "Hero_Dash");

            if (dash == null)
            {
                dash = sm.AddState("Hero_Dash", new Vector3(700f, 460f, 0f));
                dash.motion = dashClip;

                AnimatorStateTransition anyToDash = sm.AddAnyStateTransition(dash);
                anyToDash.hasExitTime = false;
                anyToDash.duration = 0.06f;
                anyToDash.canTransitionToSelf = false;
                anyToDash.AddCondition(AnimatorConditionMode.If, 0f, "Dash");

                if (run != null)
                {
                    AnimatorStateTransition backRun = dash.AddTransition(run);
                    backRun.hasExitTime = true;
                    backRun.exitTime = 0.92f;
                    backRun.duration = 0.1f;
                    backRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRun");
                }

                if (idle != null)
                {
                    AnimatorStateTransition backIdle = dash.AddTransition(idle);
                    backIdle.hasExitTime = true;
                    backIdle.exitTime = 0.92f;
                    backIdle.duration = 0.1f;
                }

                Debug.Log("[POLISH] State 'Hero_Dash' ditambahkan ke hero animator.");
            }
            else
            {
                dash.motion = dashClip;
            }

            // Klip roll diputar lebih cepat supaya 1 roll selesai pas 1 dash
            if (dashClip != null && dashClip.length > 0.01f)
                dash.speed = Mathf.Clamp(dashClip.length / DashDuration, 0.3f, 6f);

            // ---------- state MATI: Fire_Death ----------
            PatchHeroDeathState(ctrl, sm, idle);

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// State Hero_Death memakai klip Fire_Death (3.63s, non-loop).
        /// Dipicu trigger "Die"; balik ke Fire_Idle lewat trigger "Revive".
        /// </summary>
        private static void PatchHeroDeathState(AnimatorController ctrl, AnimatorStateMachine sm, AnimatorState idle)
        {
            bool hasDie = false, hasRevive = false;
            foreach (AnimatorControllerParameter p in ctrl.parameters)
            {
                if (p.name == "Die") hasDie = true;
                if (p.name == "Revive") hasRevive = true;
            }
            if (!hasDie) ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            if (!hasRevive) ctrl.AddParameter("Revive", AnimatorControllerParameterType.Trigger);

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HeroDeathClipPath);
            if (clip == null)
            {
                Debug.LogWarning("[POLISH] Klip Fire_Death tidak ketemu: " + HeroDeathClipPath);
                return;
            }

            AnimatorState death = FindState(sm, "Hero_Death");
            if (death == null)
            {
                death = sm.AddState("Hero_Death", new Vector3(700f, 640f, 0f));
                death.motion = clip;
                death.speed = 1f;

                AnimatorStateTransition anyToDeath = sm.AddAnyStateTransition(death);
                anyToDeath.hasExitTime = false;
                anyToDeath.duration = 0.08f;
                anyToDeath.canTransitionToSelf = false;
                anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "Die");

                if (idle != null)
                {
                    AnimatorStateTransition backIdle = death.AddTransition(idle);
                    backIdle.hasExitTime = false;
                    backIdle.duration = 0.25f;
                    backIdle.AddCondition(AnimatorConditionMode.If, 0f, "Revive");
                }

                Debug.Log("[POLISH] State 'Hero_Death' (Fire_Death, " + clip.length.ToString("F2") + "s) ditambahkan.");
            }
            else
            {
                death.motion = clip;
            }
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            foreach (ChildAnimatorState s in sm.states)
                if (s.state.name == name) return s.state;
            return null;
        }

        // ============================================================ 5. SCENE

        private static void WireScene(GameObject bloodPrefab, Sprite blueSprite)
        {
            Scene scene = SceneManager.GetActiveScene();

            GameObject hero = GameObject.Find("Hero_Fire_Body");
            if (hero == null) throw new System.Exception("Hero_Fire_Body tidak ada di scene aktif.");

            Health heroHealth = hero.GetComponent<Health>();
            if (heroHealth == null) throw new System.Exception("Hero belum punya komponen EPCombat.Health.");

            // ---------- aim assist: sphere deteksi dirapikan (tengah badan, radius jangkauan) ----------
            SphereCollider detect = hero.GetComponent<SphereCollider>();
            if (detect != null)
            {
                detect.isTrigger = true;
                detect.center = new Vector3(0f, 0.9f, 0f);
                detect.radius = 2.6f;
                EditorUtility.SetDirty(detect);
            }
            else
            {
                Debug.LogWarning("[POLISH] Hero tidak punya SphereCollider untuk aim assist.");
            }

            // ---------- dash ----------
            HeroDash dash = hero.GetComponent<HeroDash>();
            if (dash == null) dash = hero.AddComponent<HeroDash>();
            dash.dashDistance = 4.5f;
            dash.dashDuration = DashDuration;
            dash.cooldown = 1.5f;
            dash.dashTowardsInput = true;
            dash.invulnerableDuringDash = true;
            dash.dashTriggerName = "Dash";
            dash.debugLogs = true;

            // trail api saat dash
            TrailRenderer trail = hero.GetComponentInChildren<TrailRenderer>();
            if (trail == null)
            {
                GameObject trailGo = new GameObject("DashTrail");
                trailGo.transform.SetParent(hero.transform, false);
                trailGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                trail = trailGo.AddComponent<TrailRenderer>();
            }

            trail.time = 0.28f;
            trail.startWidth = 0.55f;
            trail.endWidth = 0.03f;
            trail.minVertexDistance = 0.05f;
            trail.emitting = false;
            trail.autodestruct = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCapVertices = 2;
            trail.material = EnsureMaterial(TrailMatPath, "Sprites/Default", new Color(1f, 0.55f, 0.12f, 1f), null);

            Gradient tg = new Gradient();
            tg.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.45f),
                    new GradientColorKey(new Color(0.65f, 0.12f, 0.02f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.5f, 0.5f),
                    new GradientAlphaKey(0f, 1f)
                });
            trail.colorGradient = tg;

            dash.dashTrail = trail;

            // ---------- percikan darah di hero ----------
            BloodHitEffect heroBlood = hero.GetComponent<BloodHitEffect>();
            if (heroBlood == null) heroBlood = hero.AddComponent<BloodHitEffect>();
            heroBlood.bloodPrefab = bloodPrefab;
            heroBlood.heightOffset = 0f;
            heroBlood.debugLogs = true;

            // ---------- percikan darah di enemy (semua enemy di scene) ----------
            GameObject enemyRoot = GameObject.Find("Enemy_Monster05");
            if (enemyRoot != null)
            {
                BloodHitEffect eb = enemyRoot.GetComponent<BloodHitEffect>();
                if (eb == null) eb = enemyRoot.AddComponent<BloodHitEffect>();
                eb.bloodPrefab = bloodPrefab;
                eb.debugLogs = true;
                Debug.Log("[POLISH] Blood FX dipasang di enemy: " + enemyRoot.name);
            }

            // kalau ada enemy lain di scene
            foreach (EnemyAI ai in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            {
                if (ai.GetComponent<BloodHitEffect>() == null)
                {
                    BloodHitEffect eb = ai.gameObject.AddComponent<BloodHitEffect>();
                    eb.bloodPrefab = bloodPrefab;
                }
            }

            // ---------- kematian hero (Fire_Death) ----------
            HeroDeath heroDeath = hero.GetComponent<HeroDeath>();
            if (heroDeath == null) heroDeath = hero.AddComponent<HeroDeath>();
            heroDeath.dieTriggerName = "Die";
            heroDeath.reviveTriggerName = "Revive";
            heroDeath.disableControls = true;
            heroDeath.freezeRigidbody = true;
            heroDeath.swapCollidersOnDeath = true;
            heroDeath.debugLogs = true;

            // ---------- HUD ----------
            BuildHeroHUD(hero, heroHealth, dash, blueSprite);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[POLISH] Scene di-wire: dash + trail + blood FX + HUD hero.");
        }

        private static void BuildHeroHUD(GameObject hero, Health heroHealth, HeroDash dash, Sprite blueSprite)
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) throw new System.Exception("Canvas tidak ada di scene.");

            // ---- container HUD ----
            GameObject hudGo = GameObject.Find("HeroHUD");
            if (hudGo == null)
            {
                hudGo = new GameObject("HeroHUD", typeof(RectTransform));
                hudGo.transform.SetParent(canvas.transform, false);
            }

            RectTransform hudRt = hudGo.GetComponent<RectTransform>();
            hudRt.anchorMin = Vector2.zero;
            hudRt.anchorMax = Vector2.one;
            hudRt.offsetMin = Vector2.zero;
            hudRt.offsetMax = Vector2.zero;

            // ---- ambil 2 bar yang sudah dibuat user ----
            GameObject redGo = GameObject.Find("healthBar_Red");
            GameObject blueGo = GameObject.Find("healthBar_Blue");

            if (redGo == null || blueGo == null)
                throw new System.Exception("healthBar_Red / healthBar_Blue tidak ketemu di scene.");

            // 'Healthbar' adalah prefab instance (paket Ilumisoft) -> unpack dulu biar anaknya bisa dipindah
            GameObject oldBar = GameObject.Find("Healthbar");
            if (oldBar != null && PrefabUtility.GetPrefabInstanceStatus(oldBar) == PrefabInstanceStatus.Connected)
            {
                PrefabUtility.UnpackPrefabInstance(oldBar, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Debug.Log("[POLISH] Prefab instance 'Healthbar' di-unpack supaya bar bisa dipindah.");

                // unpack bikin object lama dihapus & dibuat ulang -> ambil referensi baru
                redGo = GameObject.Find("healthBar_Red");
                blueGo = GameObject.Find("healthBar_Blue");
                oldBar = GameObject.Find("Healthbar");
            }

            if (redGo == null || blueGo == null)
                throw new System.Exception("healthBar_Red / healthBar_Blue hilang setelah unpack prefab.");

            redGo.transform.SetParent(hudGo.transform, false);
            blueGo.transform.SetParent(hudGo.transform, false);

            // buang Canvas/CanvasScaler/GraphicRaycaster bawaan tiap bar (bikin layout aneh)
            foreach (GameObject go in new GameObject[] { redGo, blueGo })
            {
                GraphicRaycaster gr = go.GetComponent<GraphicRaycaster>();
                if (gr != null) Object.DestroyImmediate(gr, true);
                CanvasScaler cs = go.GetComponent<CanvasScaler>();
                if (cs != null) Object.DestroyImmediate(cs, true);
                Canvas c = go.GetComponent<Canvas>();
                if (c != null) Object.DestroyImmediate(c, true);
            }

            // object 'Healthbar' lama (script Ilumisoft butuh HealthComponent) sudah kosong -> hapus
            if (oldBar != null)
            {
                Debug.Log("[POLISH] Hapus object 'Healthbar' lama (script Ilumisoft tidak dipakai, hero pakai EPCombat.Health).");
                Object.DestroyImmediate(oldBar, true);
            }

            // ---- background HUD (RawImage) dirapikan ke pojok kiri bawah ----
            GameObject rawGo = GameObject.Find("RawImage");
            if (rawGo != null)
            {
                RectTransform rawRt = rawGo.GetComponent<RectTransform>();
                rawRt.anchorMin = Vector2.zero;
                rawRt.anchorMax = Vector2.zero;
                rawRt.pivot = Vector2.zero;
                rawRt.anchoredPosition = new Vector2(8f, 8f);
                rawRt.sizeDelta = new Vector2(960f, 480f);
                EditorUtility.SetDirty(rawRt);
            }

            // ---- layout bar: pas di slot HUD (bar merah) + bar biru di bawahnya ----
            RectTransform redRt = redGo.GetComponent<RectTransform>();
            redRt.anchorMin = Vector2.zero;
            redRt.anchorMax = Vector2.zero;
            redRt.pivot = Vector2.zero;
            redRt.anchoredPosition = new Vector2(458f, 185f);
            redRt.sizeDelta = new Vector2(502f, 22f);

            RectTransform blueRt = blueGo.GetComponent<RectTransform>();
            blueRt.anchorMin = Vector2.zero;
            blueRt.anchorMax = Vector2.zero;
            blueRt.pivot = Vector2.zero;
            blueRt.anchoredPosition = new Vector2(458f, 157f);
            blueRt.sizeDelta = new Vector2(360f, 16f);

            // ---- fill images ----
            Image redFill = FindChildImage(redGo, "Fill");
            Image blueFill = FindChildImage(blueGo, "Fill");

            ConfigureFill(redFill, null, Color.white);
            ConfigureFill(blueFill, blueSprite, Color.white);

            // ---- komponen HUD ----
            HeroHUD hud = hudGo.GetComponent<HeroHUD>();
            if (hud == null) hud = hudGo.AddComponent<HeroHUD>();
            hud.health = heroHealth;
            hud.dash = dash;
            hud.healthFill = redFill;
            hud.dashFill = blueFill;
            hud.healthBarColor = new Color(0.86f, 0.09f, 0.09f, 1f);   // bar nyawa hero = MERAH
            if (redFill != null) redFill.color = hud.healthBarColor;

            EditorUtility.SetDirty(hud);

            Debug.Log("[POLISH] HUD hero dibangun: bar merah (health) + bar biru (cooldown dash).");
        }

        private static Image FindChildImage(GameObject parent, string childName)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == childName) return t.GetComponent<Image>();
            return null;
        }

        private static void ConfigureFill(Image img, Sprite sprite, Color color)
        {
            if (img == null) return;

            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
            if (sprite != null) img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;

            EditorUtility.SetDirty(img);
        }

        // ============================================================ helper

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = Path.GetFileName(path);

            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
