using System;
using System.Collections.Generic;
using System.IO;
using SoloLeveling.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Complete Unity URP Setup Pipeline for Wild_Rabbit.fbx:
    ///   1. Configures ModelImporter: Rig = Generic, 6 Animation Clips with exact Loop Time settings.
    ///   2. Creates & maps all 6 URP Lit Rabbit materials (with subtle HDR emission on Rabbit_Eye_Mat).
    ///   3. Builds WildRabbitAnimator.controller with Parameters (IsHiding, IsWalking, IsCharging,
    ///      AmbushJump, QuickAttack, ChargeAttack, TakeHit, Death), default state Rabbit_Hide.
    ///   4. Creates ready-to-spawn Assets/SoloLeveling/Prefabs/Blender/Wild_Rabbit.prefab.
    /// </summary>
    [InitializeOnLoad]
    public static class WildRabbitSetupEditor
    {
        public const string RabbitFbxPath = "Assets/SoloLeveling/Models/Exports/Wild_Rabbit.fbx";
        public const string RabbitMatFolder = "Assets/SoloLeveling/Materials/Rabbit";
        public const string RabbitAnimFolder = "Assets/SoloLeveling/Animations";
        public const string RabbitControllerPath = "Assets/SoloLeveling/Animations/WildRabbitAnimator.controller";
        public const string RabbitPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        public const string RabbitPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Wild_Rabbit.prefab";

        static WildRabbitSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            bool hasController = AssetDatabase.LoadAssetAtPath<AnimatorController>(RabbitControllerPath) != null;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RabbitPrefabPath);
            bool hasPrefab = prefab != null;
            ModelImporter imp = AssetImporter.GetAtPath(RabbitFbxPath) as ModelImporter;
            bool clipsConfigured = imp != null && imp.clipAnimations != null && imp.clipAnimations.Length >= 6;

            bool prefabNeedsTuning = false;
            if (hasPrefab)
            {
                var ai = prefab.GetComponent<WildRabbitEnemy>();
                if (ai != null && ai.ambushTriggerRange < 9.0f)
                    prefabNeedsTuning = true;
            }

            if (!hasController || !hasPrefab || !clipsConfigured || prefabNeedsTuning)
            {
                EnsureRabbitConfiguredAndPrefabBuilt();
            }
        }

        private struct ClipSpec
        {
            public string cleanName;
            public bool loopTime;
        }

        private static readonly ClipSpec[] RequiredClips =
        {
            new ClipSpec { cleanName = "Rabbit_Hide",         loopTime = true  },
            new ClipSpec { cleanName = "Rabbit_Hop",          loopTime = true  },
            new ClipSpec { cleanName = "Rabbit_Ambush_Jump",  loopTime = false },
            new ClipSpec { cleanName = "Rabbit_Quick_Attack", loopTime = false },
            new ClipSpec { cleanName = "Rabbit_TakeHit",      loopTime = false },
            new ClipSpec { cleanName = "Rabbit_Death",        loopTime = false },
        };

        private struct RabbitMatSpec
        {
            public string name;
            public Color baseColor;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public Color emissionHdrColor;
        }

        private static readonly RabbitMatSpec[] RabbitMaterialSpecs =
        {
            new RabbitMatSpec { name = "Rabbit_Fur_Main_Mat",  baseColor = new Color(0.24f, 0.21f, 0.15f, 1f), metallic = 0.00f, smoothness = 0.14f },
            new RabbitMatSpec { name = "Rabbit_Fur_Belly_Mat", baseColor = new Color(0.50f, 0.44f, 0.35f, 1f), metallic = 0.00f, smoothness = 0.12f },
            new RabbitMatSpec { name = "Rabbit_EarTip_Mat",    baseColor = new Color(0.10f, 0.09f, 0.07f, 1f), metallic = 0.00f, smoothness = 0.18f },
            new RabbitMatSpec { name = "Rabbit_Nose_Mat",      baseColor = new Color(0.42f, 0.24f, 0.22f, 1f), metallic = 0.00f, smoothness = 0.45f },
            new RabbitMatSpec
            {
                name = "Rabbit_Eye_Mat",
                baseColor = new Color(0.95f, 0.32f, 0.08f, 1f),
                metallic = 0.00f,
                smoothness = 0.80f,
                emissive = true,
                emissionHdrColor = new Color(1.00f, 0.30f, 0.06f, 1f) * 2.4f,
            },
            new RabbitMatSpec { name = "Rabbit_Claw_Mat",      baseColor = new Color(0.68f, 0.63f, 0.53f, 1f), metallic = 0.05f, smoothness = 0.62f },
        };

        [MenuItem("Solo Leveling/Setup Wild Rabbit")]
        [MenuItem("Tools/Setup Wild Rabbit (FBX + Materials + Animator + Prefab)")]
        public static void SetupWildRabbitMenu()
        {
            GameObject prefab = EnsureRabbitConfiguredAndPrefabBuilt();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        [MenuItem("Solo Leveling/Spawn Test Wild Rabbit Near Player")]
        public static void SpawnTestRabbitInActiveScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RabbitPrefabPath);
            if (prefab == null) prefab = EnsureRabbitConfiguredAndPrefabBuilt();
            if (prefab == null) return;

            GameObject old = GameObject.Find("[E-RANK] Wild Storm Rabbit (Test)");
            if (old != null) Undo.DestroyObjectImmediate(old);

            Vector3 spawnPos = new Vector3(0f, 0f, 6f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                spawnPos = player.transform.position + fwd.normalized * 9.0f;
            }
            spawnPos.y = WorldHeightField.GetHeight(spawnPos.x, spawnPos.z);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "[E-RANK] Wild Storm Rabbit (Test)";
            inst.transform.position = spawnPos;
            var ai = inst.GetComponent<WildRabbitEnemy>();
            if (ai != null) ai.ConfigureLevel(1, "Wild Storm Rabbit");

            Undo.RegisterCreatedObjectUndo(inst, "Spawn Wild Rabbit");
            Selection.activeGameObject = inst;
        }

        public static GameObject EnsureRabbitConfiguredAndPrefabBuilt()
        {
            if (!File.Exists(RabbitFbxPath))
            {
                Debug.LogError($"[WildRabbitSetup] Could not find Wild_Rabbit.fbx at {RabbitFbxPath}");
                return null;
            }

            EnsureFolders();
            Dictionary<string, Material> mats = BuildOrUpdateRabbitMaterials();
            ConfigureRabbitFbxImporter(RabbitFbxPath, mats);

            Dictionary<string, AnimationClip> clips = LoadImportedRabbitClips(RabbitFbxPath);
            AnimatorController controller = BuildRabbitAnimatorController(clips);
            GameObject prefab = BuildRabbitPrefab(RabbitFbxPath, mats, controller);

            if (prefab != null)
            {
                foreach (ZoneEnemySpawner spawner in UnityEngine.Object.FindObjectsByType<ZoneEnemySpawner>(FindObjectsSortMode.None))
                {
                    if (spawner.rabbitPrefab == null)
                    {
                        spawner.rabbitPrefab = prefab;
                        EditorUtility.SetDirty(spawner);
                        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
                    }
                }
                foreach (WorldMonsterSpawner wSpawner in UnityEngine.Object.FindObjectsByType<WorldMonsterSpawner>(FindObjectsSortMode.None))
                {
                    if (wSpawner.wildRabbitPrefab == null)
                    {
                        wSpawner.wildRabbitPrefab = prefab;
                        EditorUtility.SetDirty(wSpawner);
                        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(wSpawner.gameObject.scene);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WildRabbitSetup] Configured '{RabbitFbxPath}' ({clips.Count}/6 clips) and Prefab '{RabbitPrefabPath}'.");
            return prefab;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(RabbitMatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Rabbit");
            if (!AssetDatabase.IsValidFolder(RabbitAnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(RabbitPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
        }

        public static Dictionary<string, Material> BuildOrUpdateRabbitMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (RabbitMatSpec spec in RabbitMaterialSpecs)
            {
                string matPath = $"{RabbitMatFolder}/{spec.name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", spec.baseColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", spec.baseColor);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", spec.metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", spec.smoothness);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", spec.smoothness);

                if (spec.emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", spec.emissionHdrColor);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                }

                EditorUtility.SetDirty(mat);
                map[spec.name] = mat;
            }

            AssetDatabase.SaveAssets();
            return map;
        }

        private static void ConfigureRabbitFbxImporter(string fbxPath, Dictionary<string, Material> mats)
        {
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.preserveHierarchy = true;
            importer.removeConstantScaleCurves = false;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            foreach (var kv in mats)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            ModelImporterClipAnimation[] sourceClips = importer.defaultClipAnimations;
            if (sourceClips == null || sourceClips.Length == 0) sourceClips = importer.clipAnimations;

            var configured = new List<ModelImporterClipAnimation>();
            foreach (ClipSpec spec in RequiredClips)
            {
                ModelImporterClipAnimation matched = FindMatchingClip(sourceClips, spec.cleanName);
                if (matched != null)
                {
                    matched.name = spec.cleanName;
                    matched.loopTime = spec.loopTime;
                    matched.loopPose = spec.loopTime;
                    configured.Add(matched);
                }
            }

            if (configured.Count > 0) importer.clipAnimations = configured.ToArray();
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static ModelImporterClipAnimation FindMatchingClip(ModelImporterClipAnimation[] clips, string targetName)
        {
            if (clips == null) return null;
            foreach (var c in clips)
            {
                if (c == null) continue;
                string n = c.name ?? string.Empty;
                string t = c.takeName ?? string.Empty;
                if (n.Equals(targetName, StringComparison.OrdinalIgnoreCase) ||
                    n.EndsWith("|" + targetName, StringComparison.OrdinalIgnoreCase) ||
                    t.Equals(targetName, StringComparison.OrdinalIgnoreCase) ||
                    t.EndsWith("|" + targetName, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }

        private static Dictionary<string, AnimationClip> LoadImportedRabbitClips(string fbxPath)
        {
            var dict = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    string clean = clip.name;
                    int pipeIdx = clean.LastIndexOf('|');
                    if (pipeIdx >= 0 && pipeIdx < clean.Length - 1) clean = clean.Substring(pipeIdx + 1);
                    dict[clean] = clip;
                }
            }
            return dict;
        }

        private static AnimatorController BuildRabbitAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RabbitControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(RabbitControllerPath);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("IsHiding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsCharging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("AmbushJump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("QuickAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ChargeAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stHide = sm.AddState("Rabbit_Hide", new Vector3(260f, 120f, 0f));
            AnimatorState stHop = sm.AddState("Rabbit_Hop", new Vector3(540f, 120f, 0f));
            AnimatorState stAmbush = sm.AddState("Rabbit_Ambush_Jump", new Vector3(400f, 240f, 0f));
            AnimatorState stAttack = sm.AddState("Rabbit_Quick_Attack", new Vector3(540f, 240f, 0f));
            AnimatorState stHit = sm.AddState("Rabbit_TakeHit", new Vector3(260f, -20f, 0f));
            AnimatorState stDeath = sm.AddState("Rabbit_Death", new Vector3(40f, -100f, 0f));

            sm.defaultState = stHide;

            if (clips.TryGetValue("Rabbit_Hide", out var cHide)) stHide.motion = cHide;
            if (clips.TryGetValue("Rabbit_Hop", out var cHop)) stHop.motion = cHop;
            if (clips.TryGetValue("Rabbit_Ambush_Jump", out var cAmbush)) stAmbush.motion = cAmbush;
            if (clips.TryGetValue("Rabbit_Quick_Attack", out var cAtk)) stAttack.motion = cAtk;
            if (clips.TryGetValue("Rabbit_TakeHit", out var cHit)) stHit.motion = cHit;
            if (clips.TryGetValue("Rabbit_Death", out var cDeath)) stDeath.motion = cDeath;

            AddInstantTransition(stHide, stHop, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");
            AddInstantTransition(stHide, stHop, 0.08f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsHiding");
            var hopToHide = AddInstantTransition(stHop, stHide, 0.14f);
            hopToHide.AddCondition(AnimatorConditionMode.If, 0f, "IsHiding");

            AddAnyStateTrigger(sm, stAmbush, "AmbushJump", 0.04f);
            AddExitToState(stAmbush, stHop, 0.90f, 0.08f);

            AddAnyStateTrigger(sm, stAttack, "QuickAttack", 0.04f);
            AddExitToState(stAttack, stHop, 0.88f, 0.08f);

            AddAnyStateTrigger(sm, stHit, "TakeHit", 0.04f);
            AddExitToState(stHit, stHop, 0.85f, 0.08f);

            var deathTr = sm.AddAnyStateTransition(stDeath);
            deathTr.hasExitTime = false;
            deathTr.duration = 0.06f;
            deathTr.canTransitionToSelf = false;
            deathTr.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorStateTransition AddInstantTransition(AnimatorState from, AnimatorState to, float duration)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.exitTime = 0f;
            return tr;
        }

        private static void AddAnyStateTrigger(AnimatorStateMachine sm, AnimatorState target, string trigger, float duration)
        {
            var tr = sm.AddAnyStateTransition(target);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.canTransitionToSelf = false;
            tr.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static void AddExitToState(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.duration = duration;
        }

        private static GameObject BuildRabbitPrefab(string fbxPath, Dictionary<string, Material> mats, AnimatorController controller)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "Wild_Rabbit";

            Animator anim = instance.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] != null && mats.TryGetValue(shared[i].name, out Material mapped))
                    {
                        shared[i] = mapped;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }

            CapsuleCollider col = instance.GetComponent<CapsuleCollider>();
            if (col == null) col = instance.AddComponent<CapsuleCollider>();
            col.direction = 2; // Z-axis forward
            col.center = new Vector3(0f, 0.28f, 0.04f);
            col.radius = 0.28f;
            col.height = 0.78f;

            BoarHealthAndXP health = instance.GetComponent<BoarHealthAndXP>();
            if (health == null) health = instance.AddComponent<BoarHealthAndXP>();
            health.boarDisplayName = "Wild Storm Rabbit";
            health.rankLabel = "[E-RANK]";
            health.maxHealth = 28f;
            health.currentHealth = 28f;
            health.totalXpReward = 28;
            health.xpOrbCount = 6;
            health.dissolveDelay = 0.85f;
            health.essenceReward = 11;
            health.animator = anim;

            WildRabbitEnemy ai = instance.GetComponent<WildRabbitEnemy>();
            if (ai == null) ai = instance.AddComponent<WildRabbitEnemy>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, RabbitPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }
    }
}
