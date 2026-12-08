using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using EPCombat;

namespace EPCombat.EditorTools
{
    /// <summary>
    /// Wizard setup otomatis untuk sistem combat Enemy vs Hero.
    /// Menu: Tools > Enemy Player Combat
    ///
    /// Yang dikerjakan:
    ///  1. Bikin AnimatorController enemy (Idle / Run / Attack / GetHit / Die)
    ///  2. Nambah state "Hero_Hit" + parameter trigger "Hit" ke fire_AnimatorController
    ///  3. Bikin prefab enemy (Animator + Rigidbody + CapsuleCollider + Health + EnemyAI)
    ///  4. Wiring scene: tag Hero = Player, pasang Health/HitReaction/AttackHitbox, pasang EnemySpawner di titik "spawn"
    /// </summary>
    public static class CombatSetupWizard
    {
        private const string EnemyAnimFolder = "Assets/enemy_player/Enemy_Asset/Monster05/Anim";
        private const string EnemyCtrlPath = EnemyAnimFolder + "/Enemy_Monster05_AC.controller";
        private const string EnemyFbxPath = "Assets/enemy_player/Enemy_Asset/Monster05/Monster05_AllAnim.fbx";
        private const string EnemyPrefabPath = "Assets/enemy_player/Enemy_Asset/Monster05/Prefab/Enemy_Monster05.prefab";
        private const string HeroCtrlPath = "Assets/enemy_player/fire_AnimatorController.controller";
        private const string HeroHitFbx = "Assets/enemy_player/Hero_Asset/Animations/Fire/Hit_F_1.fbx";

        [MenuItem("Tools/Enemy Player Combat/1. Setup Lengkap (Semua Langkah)", false, 0)]
        public static void SetupAll()
        {
            try
            {
                Step1_SetupEnemyAnimator();
                Step2_PatchHeroAnimator();
                GameObject prefab = Step3_BuildEnemyPrefab();
                Step4_WireScene(prefab);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[SETUP] ===============================================");
                Debug.Log("[SETUP] SELESAI. Semua langkah berhasil.");
                Debug.Log("[SETUP] Enemy controller : " + EnemyCtrlPath);
                Debug.Log("[SETUP] Enemy prefab     : " + EnemyPrefabPath);
                Debug.Log("[SETUP] ===============================================");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[SETUP] GAGAL: " + e.Message + "\n" + e.StackTrace);
            }
        }

        [MenuItem("Tools/Enemy Player Combat/1a. Bikin Enemy Animator Controller", false, 20)]
        public static void Step1_SetupEnemyAnimator()
        {
            SetClipLoop("Monster05_Idle", true);
            SetClipLoop("Monster05_Idle_v02", true);
            SetClipLoop("Monster05_Run", true);
            SetClipLoop("Monster05_Walk", true);

            AnimationClip idle = LoadClip("Monster05_Idle");
            AnimationClip run = LoadClip("Monster05_Run");
            AnimationClip attack = LoadClip("Monster05_Attack01");
            AnimationClip getHit = LoadClip("Monster05_GetHit");
            AnimationClip die = LoadClip("Monster05_Die");

            if (idle == null || run == null || attack == null || getHit == null || die == null)
                throw new System.Exception("Ada clip enemy yang tidak ketemu di " + EnemyAnimFolder);

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyCtrlPath) != null)
                AssetDatabase.DeleteAsset(EnemyCtrlPath);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(EnemyCtrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("GetHit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState("Idle", new Vector3(300f, 0f, 0f));
            idleState.motion = idle;

            AnimatorState runState = sm.AddState("Run", new Vector3(300f, 80f, 0f));
            runState.motion = run;

            AnimatorState attackState = sm.AddState("Attack01", new Vector3(300f, 160f, 0f));
            attackState.motion = attack;

            AnimatorState hitState = sm.AddState("GetHit", new Vector3(300f, 240f, 0f));
            hitState.motion = getHit;

            AnimatorState dieState = sm.AddState("Die", new Vector3(300f, 320f, 0f));
            dieState.motion = die;

            sm.defaultState = idleState;

            // Idle -> Run
            AnimatorStateTransition t = idleState.AddTransition(runState);
            t.hasExitTime = false;
            t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            // Run -> Idle
            t = runState.AddTransition(idleState);
            t.hasExitTime = false;
            t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

            // AnyState -> Attack
            t = sm.AddAnyStateTransition(attackState);
            t.hasExitTime = false;
            t.duration = 0.08f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            // Attack -> Idle (selesai animasi)
            t = attackState.AddTransition(idleState);
            t.hasExitTime = true;
            t.exitTime = 0.92f;
            t.duration = 0.15f;

            // AnyState -> GetHit (interupsi apa pun)
            t = sm.AddAnyStateTransition(hitState);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "GetHit");

            // GetHit -> Idle
            t = hitState.AddTransition(idleState);
            t.hasExitTime = true;
            t.exitTime = 0.9f;
            t.duration = 0.1f;

            // AnyState -> Die
            t = sm.AddAnyStateTransition(dieState);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            Debug.Log("[SETUP] Enemy AnimatorController dibuat: " + EnemyCtrlPath);
        }

        [MenuItem("Tools/Enemy Player Combat/1b. Patch Hero Animator (State Hit)", false, 21)]
        public static void Step2_PatchHeroAnimator()
        {
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HeroCtrlPath);
            if (ctrl == null) throw new System.Exception("fire_AnimatorController tidak ketemu di " + HeroCtrlPath);

            AnimationClip hitClip = LoadClipFromFbx(HeroHitFbx, "Hit_F_1");
            if (hitClip == null) throw new System.Exception("Clip Hit_F_1 tidak ketemu di " + HeroHitFbx);

            bool hasParam = false;
            foreach (AnimatorControllerParameter p in ctrl.parameters)
                if (p.name == "Hit") hasParam = true;
            if (!hasParam) ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            AnimatorState hitState = FindState(sm, "Hero_Hit");
            if (hitState == null)
            {
                AnimatorState idleState = FindState(sm, "Fire_Idle");
                AnimatorState runState = FindState(sm, "Fire_Running");
                if (idleState == null) throw new System.Exception("State Fire_Idle tidak ketemu di hero controller");

                hitState = sm.AddState("Hero_Hit", new Vector3(700f, 300f, 0f));
                hitState.motion = hitClip;
                hitState.speed = 1f;

                // AnyState -> Hero_Hit
                AnimatorStateTransition anyToHit = sm.AddAnyStateTransition(hitState);
                anyToHit.hasExitTime = false;
                anyToHit.duration = 0.08f;
                anyToHit.canTransitionToSelf = false;
                anyToHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");

                // Hero_Hit -> Fire_Running (kalau pemain masih nahan gerak) HARUS didahulukan
                if (runState != null)
                {
                    AnimatorStateTransition backRun = hitState.AddTransition(runState);
                    backRun.hasExitTime = true;
                    backRun.exitTime = 0.55f;
                    backRun.duration = 0.15f;
                    backRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRun");
                }

                // Hero_Hit -> Fire_Idle
                AnimatorStateTransition backIdle = hitState.AddTransition(idleState);
                backIdle.hasExitTime = true;
                backIdle.exitTime = 0.55f;
                backIdle.duration = 0.15f;
            }

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            Debug.Log("[SETUP] Hero controller dipatch: parameter 'Hit' + state 'Hero_Hit'.");
        }

        [MenuItem("Tools/Enemy Player Combat/1c. Bikin Prefab Enemy", false, 22)]
        public static void Step3_BuildEnemyPrefabMenu()
        {
            Step3_BuildEnemyPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static GameObject Step3_BuildEnemyPrefab()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFbxPath);
            if (fbx == null) throw new System.Exception("FBX enemy tidak ketemu: " + EnemyFbxPath);

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyCtrlPath);
            if (ctrl == null) throw new System.Exception("Enemy controller belum ada. Jalankan langkah 1a dulu.");

            // Pastikan FBX punya Avatar (kalau belum, minta Unity generate dari model ini)
            Avatar avatar = GetAvatar(EnemyFbxPath);
            if (avatar == null) avatar = CreateAvatarFromModel(EnemyFbxPath);

            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            root.name = "Enemy_Monster05";
            root.tag = "Enemy";

            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.avatar = avatar;                       // boleh null: clip generic tetap jalan by path
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Rigidbody rb = root.GetComponent<Rigidbody>();
            if (rb == null) rb = root.AddComponent<Rigidbody>();
            rb.mass = 6f;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            CapsuleCollider cap = root.GetComponent<CapsuleCollider>();
            if (cap == null) cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.85f, 0f);
            cap.height = 2.2f;
            cap.radius = 0.5f;
            cap.direction = 1;

            Health hp = root.GetComponent<Health>();
            if (hp == null) hp = root.AddComponent<Health>();
            hp.maxHealth = 60f;
            hp.destroyOnDeath = true;
            hp.destroyDelay = 5f;
            hp.invulnerabilityDuration = 0.15f;
            hp.debugLogs = true;

            EnemyAI ai = root.GetComponent<EnemyAI>();
            if (ai == null) ai = root.AddComponent<EnemyAI>();
            ai.target = null;
            ai.targetTag = "Player";
            ai.moveSpeed = 1.5f;
            ai.rotationSpeed = 8f;
            ai.stoppingDistance = 1.7f;
            ai.attackRange = 2.3f;
            ai.attackCooldown = 2.2f;
            ai.attackDamage = 12f;
            ai.attackHitDelay = 0.85f;
            ai.attackDuration = 2.33f;
            ai.staggerDuration = 0.5f;
            ai.knockbackForce = 3f;
            ai.debugLogs = true;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            Object.DestroyImmediate(root);

            Debug.Log("[SETUP] Prefab enemy dibuat: " + EnemyPrefabPath);
            return prefab;
        }

        [MenuItem("Tools/Enemy Player Combat/1d. Wiring Scene", false, 23)]
        public static void Step4_WireSceneMenu()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            Step4_WireScene(prefab);
            AssetDatabase.SaveAssets();
        }

        public static void Step4_WireScene(GameObject enemyPrefab)
        {
            Scene scene = SceneManager.GetActiveScene();

            // ---------- HERO ----------
            GameObject hero = GameObject.Find("Hero_Fire_Body");
            if (hero == null) throw new System.Exception("Hero_Fire_Body tidak ada di scene aktif");

            hero.tag = "Player";

            Health heroHp = hero.GetComponent<Health>();
            if (heroHp == null) heroHp = hero.AddComponent<Health>();
            heroHp.maxHealth = 100f;
            heroHp.destroyOnDeath = false;
            heroHp.invulnerabilityDuration = 0.35f;
            heroHp.debugLogs = true;

            if (hero.GetComponent<HeroHitReaction>() == null) hero.AddComponent<HeroHitReaction>();

            HeroAttackHitbox hitbox = hero.GetComponent<HeroAttackHitbox>();
            if (hitbox == null) hitbox = hero.AddComponent<HeroAttackHitbox>();
            hitbox.damage = 25f;
            hitbox.reach = 1.9f;
            hitbox.radius = 1.15f;
            hitbox.debugLogs = true;

            // ---------- AUTO AIM (pakai SphereCollider isTrigger sebagai radius deteksi) ----------
            HeroAutoAim autoAim = hero.GetComponent<HeroAutoAim>();
            if (autoAim == null) autoAim = hero.AddComponent<HeroAutoAim>();
            autoAim.detectionSphere = hero.GetComponent<SphereCollider>();
            autoAim.enemyTag = "Enemy";
            autoAim.enemyLayers = ~0;
            autoAim.instantSnap = true;
            autoAim.holdAimDuringAttack = true;
            autoAim.holdDuration = 0.5f;
            autoAim.debugLogs = true;

            if (autoAim.detectionSphere == null)
                Debug.LogWarning("[SETUP] Hero belum punya SphereCollider (isTrigger) untuk auto-aim.");

            // ---------- BERSIHKAN INSTANCE FBX MENTAH ----------
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject go in roots)
            {
                if (go.name == "Monster05_AllAnim" && go.GetComponent<EnemyAI>() == null)
                {
                    Debug.Log("[SETUP] Hapus instance FBX mentah '" + go.name + "' dari scene.");
                    Object.DestroyImmediate(go);
                }
            }

            // ---------- SPAWNER ----------
            GameObject spawnGo = GameObject.Find("spawn");
            if (spawnGo == null)
            {
                spawnGo = new GameObject("spawn");
                spawnGo.transform.position = new Vector3(6.37f, -0.06f, 7.01f);
                Debug.Log("[SETUP] Object 'spawn' tidak ada, dibuat baru.");
            }

            EnemySpawner spawner = spawnGo.GetComponent<EnemySpawner>();
            if (spawner == null) spawner = spawnGo.AddComponent<EnemySpawner>();
            spawner.enemyPrefab = enemyPrefab;
            spawner.spawnPoints = new Transform[] { spawnGo.transform };
            spawner.spawnRadius = 0.6f;
            spawner.spawnOnStart = true;    // looping: spawn 1 per 1 terus-menerus
            spawner.startDelay = 1.5f;
            spawner.delayAfterDeath = 1.2f;
            spawner.spawnInterval = 1.5f;
            spawner.maxAlive = 1;
            spawner.maxTotal = 0;           // 0 = tanpa batas (looping selamanya)
            spawner.facePlayerOnSpawn = true;
            spawner.debugLogs = true;

            // ---------- TARUH 1 ENEMY LANGSUNG DI SCENE (biar kelihatan di Hierarchy) ----------
            if (enemyPrefab != null && GameObject.Find("Enemy_Monster05") == null)
            {
                GameObject placed = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, scene);
                placed.name = "Enemy_Monster05";
                placed.transform.position = spawnGo.transform.position + new Vector3(0f, 0.2f, 0f);
                placed.transform.rotation = spawnGo.transform.rotation;
                Debug.Log("[SETUP] 1 enemy ditaruh langsung di scene: " + placed.name);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[SETUP] Scene di-wiring: hero tag=Player + Health + HeroHitReaction + HeroAttackHitbox, spawner di '" + spawnGo.name + "'.");
        }

        // ------------------------------------------------------------ helper

        private static AnimationClip LoadClip(string clipName)
        {
            string path = EnemyAnimFolder + "/" + clipName + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) Debug.LogWarning("[SETUP] Clip tidak ketemu: " + path);
            return clip;
        }

        private static void SetClipLoop(string clipName, bool loop)
        {
            AnimationClip clip = LoadClip(clipName);
            if (clip == null) return;

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime == loop) return;

            settings.loopTime = loop;
            settings.loopBlend = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        private static AnimationClip LoadClipFromFbx(string fbxPath, string clipName)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object o in assets)
            {
                AnimationClip c = o as AnimationClip;
                if (c != null && c.name == clipName) return c;
            }
            return null;
        }

        private static Avatar GetAvatar(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object o in assets)
            {
                Avatar a = o as Avatar;
                if (a != null) return a;
            }
            return null;
        }

        private static Avatar CreateAvatarFromModel(string fbxPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return null;

            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
                Debug.Log("[SETUP] Avatar dibuat dari model: " + fbxPath);
            }

            return GetAvatar(fbxPath);
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            foreach (ChildAnimatorState s in sm.states)
                if (s.state.name == name) return s.state;
            return null;
        }
    }
}
