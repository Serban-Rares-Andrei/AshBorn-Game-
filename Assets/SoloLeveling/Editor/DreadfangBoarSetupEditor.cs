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
    /// Complete Unity URP Setup Pipeline for Dreadfang_Boar.fbx:
    ///   1. Configures ModelImporter: Rig = Generic, 6 Animation Clips with exact Loop Time settings.
    ///   2. Creates & maps all 17 URP Lit Boar materials (with HDR Realtime Emission on
    ///      Boar_CorruptEmber_Mat, Boar_XP_BlueGlow_Mat, Boar_XP_CyanCore_Mat).
    ///   3. Builds DreadfangBoarAnimator.controller with Parameters (IsWalking, IsCharging,
    ///      ChargeAttack, TakeHit, Death), default state Boar_Idle, and clean transitions.
    ///   4. Creates ready-to-spawn Assets/SoloLeveling/Prefabs/Blender/Dreadfang_Boar.prefab
    ///      with Animator, CapsuleCollider, BoarHealthAndXP, and DreadfangBoarEnemy wired up.
    /// </summary>
    [InitializeOnLoad]
    public static class DreadfangBoarSetupEditor
    {
        public const string BoarFbxPath = "Assets/SoloLeveling/Models/Exports/Dreadfang_Boar.fbx";
        public const string BoarMatFolder = "Assets/SoloLeveling/Materials/Boar";
        public const string BoarAnimFolder = "Assets/SoloLeveling/Animations";
        public const string BoarControllerPath = "Assets/SoloLeveling/Animations/DreadfangBoarAnimator.controller";
        public const string BoarPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        public const string BoarPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Dreadfang_Boar.prefab";

        static DreadfangBoarSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            bool hasController = AssetDatabase.LoadAssetAtPath<AnimatorController>(BoarControllerPath) != null;
            bool hasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoarPrefabPath) != null;
            ModelImporter imp = AssetImporter.GetAtPath(BoarFbxPath) as ModelImporter;
            bool clipsConfigured = imp != null && imp.clipAnimations != null && imp.clipAnimations.Length >= 6;

            if (!hasController || !hasPrefab || !clipsConfigured)
            {
                EnsureBoarConfiguredAndPrefabBuilt();
            }
        }

        private struct ClipSpec
        {
            public string cleanName;
            public bool loopTime;
        }

        private static readonly ClipSpec[] RequiredClips =
        {
            new ClipSpec { cleanName = "Boar_Idle",          loopTime = true  },
            new ClipSpec { cleanName = "Boar_Walk_Prowl",    loopTime = true  },
            new ClipSpec { cleanName = "Boar_Charge_Loop",   loopTime = true  },
            new ClipSpec { cleanName = "Boar_Charge_Attack", loopTime = false },
            new ClipSpec { cleanName = "Boar_TakeHit",       loopTime = false },
            new ClipSpec { cleanName = "Boar_Death",         loopTime = false },
        };

        private struct BoarMatSpec
        {
            public string name;
            public Color baseColor;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public Color emissionHdrColor;
        }

        // Exact PBR & HDR Emission values matching Blender/Boar.blend
        private static readonly BoarMatSpec[] BoarMaterialSpecs =
        {
            new BoarMatSpec { name = "Boar_CharredHide_Mat",   baseColor = new Color(0.065f, 0.052f, 0.048f, 1f), metallic = 0.00f, smoothness = 0.16f },
            new BoarMatSpec { name = "Boar_ObsidianPlate_Mat", baseColor = new Color(0.032f, 0.030f, 0.036f, 1f), metallic = 0.35f, smoothness = 0.62f },
            new BoarMatSpec { name = "Boar_BristleMane_Mat",   baseColor = new Color(0.022f, 0.018f, 0.018f, 1f), metallic = 0.00f, smoothness = 0.08f },
            new BoarMatSpec { name = "Boar_IvoryTusk_Mat",     baseColor = new Color(0.760f, 0.690f, 0.540f, 1f), metallic = 0.00f, smoothness = 0.66f },
            new BoarMatSpec { name = "Boar_BloodFresh_Mat",    baseColor = new Color(0.450f, 0.025f, 0.022f, 1f), metallic = 0.05f, smoothness = 0.86f },
            new BoarMatSpec { name = "Boar_BloodTip_Mat",      baseColor = new Color(0.450f, 0.025f, 0.022f, 1f), metallic = 0.05f, smoothness = 0.86f },
            new BoarMatSpec { name = "Boar_WoundDeep_Mat",     baseColor = new Color(0.140f, 0.012f, 0.014f, 1f), metallic = 0.00f, smoothness = 0.60f },
            new BoarMatSpec
            {
                name = "Boar_CorruptEmber_Mat",
                baseColor = new Color(1.00f, 0.20f, 0.05f, 1f),
                metallic = 0.00f,
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(1.00f, 0.18f, 0.04f, 1f) * 4.8f,
            },
            new BoarMatSpec { name = "Boar_DarkSnout_Mat",     baseColor = new Color(0.120f, 0.075f, 0.072f, 1f), metallic = 0.00f, smoothness = 0.48f },
            new BoarMatSpec { name = "Boar_ObsidianHoof_Mat",  baseColor = new Color(0.025f, 0.024f, 0.028f, 1f), metallic = 0.25f, smoothness = 0.68f },
            new BoarMatSpec { name = "Boar_MouthDark_Mat",     baseColor = new Color(0.180f, 0.025f, 0.028f, 1f), metallic = 0.00f, smoothness = 0.55f },
            new BoarMatSpec { name = "Boar_BoneSpike_Mat",     baseColor = new Color(0.560f, 0.500f, 0.400f, 1f), metallic = 0.00f, smoothness = 0.52f },
            new BoarMatSpec { name = "Boar_SnortSteam_Mat",    baseColor = new Color(0.720f, 0.660f, 0.640f, 1f), metallic = 0.00f, smoothness = 0.10f },
            new BoarMatSpec { name = "Boar_ArrowWood_Mat",     baseColor = new Color(0.300f, 0.180f, 0.085f, 1f), metallic = 0.00f, smoothness = 0.45f },
            new BoarMatSpec { name = "Boar_ArrowFeather_Mat",  baseColor = new Color(0.090f, 0.400f, 0.160f, 1f), metallic = 0.00f, smoothness = 0.35f },
            new BoarMatSpec { name = "Boar_ShurikenSteel_Mat", baseColor = new Color(0.720f, 0.760f, 0.820f, 1f), metallic = 0.95f, smoothness = 0.80f },
            new BoarMatSpec
            {
                name = "Boar_XP_BlueGlow_Mat",
                baseColor = new Color(0.10f, 0.55f, 1.00f, 1f),
                metallic = 0.00f,
                smoothness = 0.88f,
                emissive = true,
                emissionHdrColor = new Color(0.12f, 0.62f, 1.00f, 1f) * 6.5f,
            },
            new BoarMatSpec
            {
                name = "Boar_XP_CyanCore_Mat",
                baseColor = new Color(0.65f, 0.94f, 1.00f, 1f),
                metallic = 0.00f,
                smoothness = 0.92f,
                emissive = true,
                emissionHdrColor = new Color(0.65f, 0.96f, 1.00f, 1f) * 9.0f,
            },
        };

        [MenuItem("Tools/Spawn Test Dreadfang Boar Near Player")]
        [MenuItem("Solo Leveling/Spawn Test Dreadfang Boar Near Player")]
        public static void SpawnTestBoarInActiveScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoarPrefabPath);
            if (prefab == null)
                prefab = EnsureBoarConfiguredAndPrefabBuilt();
            if (prefab == null) return;

            // Remove previous quick-test boar if re-clicked
            GameObject old = GameObject.Find("[E-RANK] Dreadfang Boar (Test)");
            if (old != null) Undo.DestroyObjectImmediate(old);

            Vector3 spawnPos = new Vector3(0f, 0f, 4f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                spawnPos = player.transform.position + fwd.normalized * 6.5f;
            }
            spawnPos.y = WorldHeightField.GetHeight(spawnPos.x, spawnPos.z);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "[E-RANK] Dreadfang Boar (Test)";
            inst.transform.position = spawnPos;
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - spawnPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                    inst.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
            }

            Undo.RegisterCreatedObjectUndo(inst, "Spawn Dreadfang Boar");
            Selection.activeGameObject = inst;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(inst.scene);
            Debug.Log($"[DreadfangBoarSetup] Spawned Dreadfang Boar at {spawnPos} facing the Player!");
        }

        [MenuItem("Solo Leveling/Clear Spawned Test Enemies")]
        [MenuItem("Tools/Clear Spawned Test Enemies")]
        public static void ClearSpawnedTestEnemiesInActiveScene()
        {
            string[] testNames =
            {
                "[E-RANK] Dreadfang Boar (Test)",
                "[E-RANK] Wild Storm Rabbit (Test)",
                "[BOSS] Stormtusk Monarch (Test)"
            };
            int removed = 0;
            foreach (string n in testNames)
            {
                GameObject found;
                while ((found = GameObject.Find(n)) != null)
                {
                    Undo.DestroyObjectImmediate(found);
                    removed++;
                }
            }
            if (removed > 0)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            }
            Debug.Log($"[SoloLeveling] Removed {removed} spawned (Test) enemy object(s) from the active scene.");
        }

        [MenuItem("Tools/Setup Dreadfang Boar (FBX + Materials + Animator + Prefab)")]
        [MenuItem("Solo Leveling/Setup Dreadfang Boar")]
        public static void SetupDreadfangBoarMenu()
        {
            GameObject prefab = EnsureBoarConfiguredAndPrefabBuilt();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        /// <summary>
        /// Batchmode entrypoint invoked via Unity.exe -batchmode -executeMethod SoloLeveling.Editor.DreadfangBoarSetupEditor.RunBatchSetup
        /// </summary>
        public static void RunBatchSetup()
        {
            GameObject prefab = EnsureBoarConfiguredAndPrefabBuilt();
            if (prefab == null)
            {
                Debug.LogError("[DreadfangBoarSetup] Batch setup failed to produce Dreadfang_Boar.prefab!");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[DreadfangBoarSetup] Batch setup completed cleanly: {BoarPrefabPath}");
        }

        public static GameObject EnsureBoarConfiguredAndPrefabBuilt()
        {
            EnsureFolders();

            string fbxPath = FindBoarFbxPath();
            if (string.IsNullOrEmpty(fbxPath))
            {
                Debug.LogError($"[DreadfangBoarSetup] Could not find Dreadfang_Boar.fbx in Assets/ (expected {BoarFbxPath}).");
                return null;
            }

            // 1. Create / update all URP Boar materials (including HDR emission materials)
            Dictionary<string, Material> boarMats = BuildOrUpdateBoarMaterials();

            // 2. Configure FBX Importer: Rig = Generic, 6 Animation Clips (Loop Time flags), and external Material remapping
            ConfigureBoarFbxImporter(fbxPath, boarMats);

            // 3. Load imported AnimationClips and build DreadfangBoarAnimator.controller
            Dictionary<string, AnimationClip> clips = LoadImportedBoarClips(fbxPath);
            AnimatorController controller = BuildBoarAnimatorController(clips);

            // 4. Build ready-to-use Dreadfang_Boar.prefab with Animator, BoarHealthAndXP, DreadfangBoarEnemy, and Collider
            GameObject prefab = BuildBoarPrefab(fbxPath, boarMats, controller);

            // Also ensure any DreadfangBoarEnemy already in the open scene has a valid controller & avatar
            foreach (DreadfangBoarEnemy sceneBoar in UnityEngine.Object.FindObjectsByType<DreadfangBoarEnemy>(FindObjectsSortMode.None))
            {
                Animator a = sceneBoar.GetComponentInChildren<Animator>(true);
                if (a != null && a.runtimeAnimatorController == null)
                {
                    a.runtimeAnimatorController = controller;
                    EditorUtility.SetDirty(a);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[DreadfangBoarSetup] Configured '{fbxPath}' (Generic Rig, {clips.Count}/6 clips, {boarMats.Count} URP materials), " +
                $"Animator '{BoarControllerPath}', and Prefab '{BoarPrefabPath}'.");
            return prefab;
        }

        private static string FindBoarFbxPath()
        {
            if (File.Exists(BoarFbxPath)) return BoarFbxPath;

            string[] guids = AssetDatabase.FindAssets("Dreadfang_Boar t:Model");
            if (guids.Length == 0) guids = AssetDatabase.FindAssets("Boar t:Model");

            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(BoarMatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Boar");
            if (!AssetDatabase.IsValidFolder(BoarAnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(BoarPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
        }

        public static Dictionary<string, Material> BuildOrUpdateBoarMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (BoarMatSpec spec in BoarMaterialSpecs)
            {
                string matPath = $"{BoarMatFolder}/{spec.name}.mat";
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
                    if (mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", spec.emissionHdrColor);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", Color.black);
                }

                EditorUtility.SetDirty(mat);
                map[spec.name] = mat;
            }

            AssetDatabase.SaveAssets();
            return map;
        }

        private static void ConfigureBoarFbxImporter(string fbxPath, Dictionary<string, Material> boarMats)
        {
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[DreadfangBoarSetup] ModelImporter is null at {fbxPath}");
                return;
            }

            // 1. Rig = Generic, preserve child mesh & bone hierarchy, do not strip scale curves (Boar_Snort_FX & Death dissolve animate bone scale!)
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.preserveHierarchy = true;
            importer.removeConstantScaleCurves = false;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;

            // Map embedded FBX materials directly to our URP assets
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            foreach (var kv in boarMats)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                importer.AddRemap(id, kv.Value);
            }

            // First reimport as Generic so defaultClipAnimations are populated cleanly
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            // 2. Configure the 6 Animation Clips (clean names + Loop Time flags)
            importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            ModelImporterClipAnimation[] sourceClips = importer.defaultClipAnimations;
            if (sourceClips == null || sourceClips.Length == 0)
                sourceClips = importer.clipAnimations;

            var configuredClips = new List<ModelImporterClipAnimation>();
            foreach (ClipSpec spec in RequiredClips)
            {
                ModelImporterClipAnimation matched = FindMatchingImporterClip(sourceClips, spec.cleanName);
                if (matched != null)
                {
                    matched.name = spec.cleanName;
                    matched.loopTime = spec.loopTime;
                    matched.loopPose = spec.loopTime;
                    configuredClips.Add(matched);
                }
                else
                {
                    Debug.LogWarning($"[DreadfangBoarSetup] Animation clip '{spec.cleanName}' was not found in FBX takes!");
                }
            }

            if (configuredClips.Count > 0)
            {
                importer.clipAnimations = configuredClips.ToArray();
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static ModelImporterClipAnimation FindMatchingImporterClip(ModelImporterClipAnimation[] clips, string targetName)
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
                {
                    return c;
                }
            }
            return null;
        }

        private static Dictionary<string, AnimationClip> LoadImportedBoarClips(string fbxPath)
        {
            var dict = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (UnityEngine.Object asset in allAssets)
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    string clean = clip.name;
                    int pipeIdx = clean.LastIndexOf('|');
                    if (pipeIdx >= 0 && pipeIdx < clean.Length - 1)
                        clean = clean.Substring(pipeIdx + 1);

                    dict[clean] = clip;
                }
            }
            return dict;
        }

        private static AnimatorController BuildBoarAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BoarControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(BoarControllerPath);
            }
            else
            {
                // Preserve asset GUID so existing prefabs & scene instances never lose their controller reference!
                while (controller.layers.Length > 0)
                    controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--)
                    controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            // Parameters: IsWalking (Bool), IsCharging (Bool), ChargeAttack (Trigger), TakeHit (Trigger), Death (Trigger)
            controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsCharging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("ChargeAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState stIdle = sm.AddState("Boar_Idle", new Vector3(280f, 120f, 0f));
            AnimatorState stWalk = sm.AddState("Boar_Walk_Prowl", new Vector3(560f, 40f, 0f));
            AnimatorState stChargeLoop = sm.AddState("Boar_Charge_Loop", new Vector3(560f, 200f, 0f));
            AnimatorState stChargeAttack = sm.AddState("Boar_Charge_Attack", new Vector3(280f, 280f, 0f));
            AnimatorState stTakeHit = sm.AddState("Boar_TakeHit", new Vector3(280f, -30f, 0f));
            AnimatorState stDeath = sm.AddState("Boar_Death", new Vector3(40f, -110f, 0f));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Boar_Idle", out var cIdle)) stIdle.motion = cIdle;
            if (clips.TryGetValue("Boar_Walk_Prowl", out var cWalk)) stWalk.motion = cWalk;
            if (clips.TryGetValue("Boar_Charge_Loop", out var cChgLoop)) stChargeLoop.motion = cChgLoop;
            if (clips.TryGetValue("Boar_Charge_Attack", out var cChgAtk)) stChargeAttack.motion = cChgAtk;
            if (clips.TryGetValue("Boar_TakeHit", out var cHit)) stTakeHit.motion = cHit;
            if (clips.TryGetValue("Boar_Death", out var cDeath)) stDeath.motion = cDeath;

            // Locomotion Transitions: Idle <-> Walk_Prowl
            AddInstantTransition(stIdle, stWalk, 0.14f)
                .AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");

            var walkToIdle = AddInstantTransition(stWalk, stIdle, 0.16f);
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            // Locomotion Transitions: Idle / Walk <-> Charge_Loop (IsCharging takes priority over IsWalking)
            AddInstantTransition(stIdle, stChargeLoop, 0.10f)
                .AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");

            AddInstantTransition(stWalk, stChargeLoop, 0.10f)
                .AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");

            var chargeToWalk = AddInstantTransition(stChargeLoop, stWalk, 0.14f);
            chargeToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");
            chargeToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");

            var chargeToIdle = AddInstantTransition(stChargeLoop, stIdle, 0.16f);
            chargeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");
            chargeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");

            // ChargeAttack Transitions from Idle, Walk_Prowl, Charge_Loop -> Boar_Charge_Attack -> back to Idle
            AddInstantTransition(stIdle, stChargeAttack, 0.08f)
                .AddCondition(AnimatorConditionMode.If, 0f, "ChargeAttack");
            AddInstantTransition(stWalk, stChargeAttack, 0.08f)
                .AddCondition(AnimatorConditionMode.If, 0f, "ChargeAttack");
            AddInstantTransition(stChargeLoop, stChargeAttack, 0.06f)
                .AddCondition(AnimatorConditionMode.If, 0f, "ChargeAttack");

            AddExitTimeTransition(stChargeAttack, stIdle, exitTime: 0.92f, duration: 0.14f);

            // Any State -> Boar_TakeHit -> back to Idle
            AnimatorStateTransition anyToHit = sm.AddAnyStateTransition(stTakeHit);
            anyToHit.hasExitTime = false;
            anyToHit.duration = 0.06f;
            anyToHit.canTransitionToSelf = false;
            anyToHit.AddCondition(AnimatorConditionMode.If, 0f, "TakeHit");

            AddExitTimeTransition(stTakeHit, stIdle, exitTime: 0.88f, duration: 0.12f);

            // Any State -> Boar_Death (terminal state — ZERO exit transitions!)
            AnimatorStateTransition anyToDeath = sm.AddAnyStateTransition(stDeath);
            anyToDeath.hasExitTime = false;
            anyToDeath.duration = 0.08f;
            anyToDeath.canTransitionToSelf = false;
            anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorStateTransition AddInstantTransition(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.hasFixedDuration = true;
            return t;
        }

        private static AnimatorStateTransition AddExitTimeTransition(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;
            return t;
        }

        private static GameObject BuildBoarPrefab(
            string fbxPath,
            Dictionary<string, Material> boarMats,
            AnimatorController controller)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[DreadfangBoarSetup] Failed to load FBX GameObject at {fbxPath}");
                return null;
            }

            // Upright root GameObject (Unity +Z forward, +Y up) containing the FBX child instance
            GameObject root = new GameObject("Dreadfang_Boar");
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            modelInst.name = "Dreadfang_Boar_Model";
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one;

            // Apply URP materials explicitly across all 5 child meshes
            ApplyBoarMaterialsToHierarchy(modelInst, boarMats);

            // Verify all 5 required child meshes exist and set initial active states
            string[] expectedMeshes =
            {
                "Dreadfang_Boar",
                "Boar_Wounds_Stage1",
                "Boar_Wounds_Stage2",
                "Boar_Snort_FX",
                "Boar_XP_Particles",
            };

            var foundMeshes = new Dictionary<string, GameObject>();
            foreach (string meshName in expectedMeshes)
            {
                GameObject child = FindChildExact(modelInst.transform, meshName);
                if (child == null)
                {
                    Debug.LogWarning($"[DreadfangBoarSetup] Expected child mesh '{meshName}' not found inside FBX!");
                }
                else
                {
                    foundMeshes[meshName] = child;
                }
            }

            if (foundMeshes.TryGetValue("Boar_Wounds_Stage1", out GameObject w1)) w1.SetActive(false);
            if (foundMeshes.TryGetValue("Boar_Wounds_Stage2", out GameObject w2)) w2.SetActive(false);
            if (foundMeshes.TryGetValue("Boar_XP_Particles", out GameObject xpMesh)) xpMesh.SetActive(false);

            // Prevent offscreen bounding-box popping during charge or death animations
            foreach (SkinnedMeshRenderer smr in modelInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
            }

            // Configure Animator on the imported FBX instance (which holds the Generic Avatar)
            Animator anim = modelInst.GetComponent<Animator>();
            if (anim == null) anim = modelInst.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Add combat CapsuleCollider along the boar's Z-axis body (~2.0m snout-to-tail, ~1.22m shoulder height)
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; // Z-Axis (Forward-Back)
            col.radius = 0.56f;
            col.height = 2.05f;
            col.center = new Vector3(0f, 0.68f, -0.10f);

            // Attach & wire BoarHealthAndXP
            var health = root.AddComponent<BoarHealthAndXP>();
            health.maxHealth = 100f;
            health.currentHealth = 100f;
            health.stage1WoundThreshold = 0.70f;
            health.stage2WoundThreshold = 0.35f;
            health.totalXpReward = 50;
            health.xpOrbCount = 12;
            health.animator = anim;
            if (foundMeshes.TryGetValue("Boar_Wounds_Stage1", out var w1Ref)) health.woundsStage1 = w1Ref;
            if (foundMeshes.TryGetValue("Boar_Wounds_Stage2", out var w2Ref)) health.woundsStage2 = w2Ref;
            if (foundMeshes.TryGetValue("Boar_XP_Particles", out var xpRef)) health.bakedXpParticlesMesh = xpRef;

            // Attach DreadfangBoarEnemy AI & overhead HP bar
            var boarAi = root.AddComponent<DreadfangBoarEnemy>();
            boarAi.nameplateHeight = 1.65f;

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, BoarPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static void ApplyBoarMaterialsToHierarchy(GameObject root, Dictionary<string, Material> matMap)
        {
            if (root == null || matMap == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string clean = shared[i].name.Replace(" (Instance)", "");
                    int dot = clean.IndexOf('.');
                    if (dot > 0) clean = clean.Substring(0, dot);

                    if (matMap.TryGetValue(clean, out Material m) && m != null)
                    {
                        shared[i] = m;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static GameObject FindChildExact(Transform parent, string targetName)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t.gameObject;
            }
            return null;
        }
    }
}
