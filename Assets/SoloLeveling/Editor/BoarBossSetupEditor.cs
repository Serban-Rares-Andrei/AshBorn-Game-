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
    /// Complete Unity URP Setup Pipeline for Boar_Boss.fbx:
    ///   1. Configures ModelImporter: Rig = Generic, 8 Animation Clips with exact Loop Time settings.
    ///   2. Creates & maps all 10 URP Lit Boss materials (with HDR emission on eyes & abyssal cracks).
    ///   3. Builds BoarBossAnimator.controller with Parameters (IsWalking, IsCharging, GoreAttack,
    ///      SeismicSlam, RoarEnrage, ChargeAttack, TakeHit, Death).
    ///   4. Creates ready-to-spawn Assets/SoloLeveling/Prefabs/Blender/Boar_Boss.prefab.
    /// </summary>
    [InitializeOnLoad]
    public static class BoarBossSetupEditor
    {
        public const string BossFbxPath = "Assets/SoloLeveling/Models/Exports/Boar_Boss.fbx";
        public const string BossMatFolder = "Assets/SoloLeveling/Materials/BoarBoss";
        public const string BossAnimFolder = "Assets/SoloLeveling/Animations";
        public const string BossControllerPath = "Assets/SoloLeveling/Animations/BoarBossAnimator.controller";
        public const string BossPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        public const string BossPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Boar_Boss.prefab";

        static BoarBossSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            bool hasController = AssetDatabase.LoadAssetAtPath<AnimatorController>(BossControllerPath) != null;
            bool hasPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath) != null;
            ModelImporter imp = AssetImporter.GetAtPath(BossFbxPath) as ModelImporter;
            bool clipsConfigured = imp != null && imp.clipAnimations != null && imp.clipAnimations.Length >= 8;

            if (!hasController || !hasPrefab || !clipsConfigured)
            {
                EnsureBossConfiguredAndPrefabBuilt();
            }
        }

        private struct ClipSpec
        {
            public string cleanName;
            public bool loopTime;
        }

        private static readonly ClipSpec[] RequiredClips =
        {
            new ClipSpec { cleanName = "Boss_Idle",         loopTime = true  },
            new ClipSpec { cleanName = "Boss_Walk",         loopTime = true  },
            new ClipSpec { cleanName = "Boss_Charge_Loop",  loopTime = true  },
            new ClipSpec { cleanName = "Boss_Gore_Attack",  loopTime = false },
            new ClipSpec { cleanName = "Boss_Seismic_Slam", loopTime = false },
            new ClipSpec { cleanName = "Boss_Roar_Enrage",  loopTime = false },
            new ClipSpec { cleanName = "Boss_TakeHit",      loopTime = false },
            new ClipSpec { cleanName = "Boss_Death",        loopTime = false },
        };

        private struct BossMatSpec
        {
            public string name;
            public Color baseColor;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public Color emissionHdrColor;
        }

        private static readonly BossMatSpec[] BossMaterialSpecs =
        {
            new BossMatSpec { name = "Boss_AbyssalHide_Mat",     baseColor = new Color(0.06f, 0.06f, 0.08f, 1f),  metallic = 0.00f, smoothness = 0.14f },
            new BossMatSpec { name = "Boss_ObsidianCarapace_Mat",baseColor = new Color(0.12f, 0.13f, 0.18f, 1f),  metallic = 0.45f, smoothness = 0.60f },
            new BossMatSpec { name = "Boss_AncientIvory_Mat",    baseColor = new Color(0.72f, 0.64f, 0.48f, 1f),  metallic = 0.00f, smoothness = 0.62f },
            new BossMatSpec { name = "Boss_TuskBandBronze_Mat",  baseColor = new Color(0.68f, 0.46f, 0.16f, 1f),  metallic = 0.88f, smoothness = 0.68f },
            new BossMatSpec { name = "Boss_ChainIron_Mat",       baseColor = new Color(0.36f, 0.39f, 0.46f, 1f),  metallic = 0.92f, smoothness = 0.72f },
            new BossMatSpec
            {
                name = "Boss_EyeMolten_Mat",
                baseColor = new Color(1.00f, 0.18f, 0.04f, 1f),
                metallic = 0.00f,
                smoothness = 0.84f,
                emissive = true,
                emissionHdrColor = new Color(1.00f, 0.16f, 0.03f, 1f) * 6.5f,
            },
            new BossMatSpec
            {
                name = "Boss_StormCrackGlow_Mat",
                baseColor = new Color(0.95f, 0.18f, 0.58f, 1f),
                metallic = 0.00f,
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(0.95f, 0.16f, 0.55f, 1f) * 7.5f,
            },
            new BossMatSpec { name = "Boss_BloodFresh_Mat",      baseColor = new Color(0.42f, 0.018f, 0.02f, 1f), metallic = 0.04f, smoothness = 0.85f },
            new BossMatSpec { name = "Boss_RawFlesh_Mat",        baseColor = new Color(0.14f, 0.018f, 0.022f, 1f),metallic = 0.00f, smoothness = 0.48f },
            new BossMatSpec { name = "Boss_ScarTissue_Mat",      baseColor = new Color(0.34f, 0.16f, 0.18f, 1f),  metallic = 0.00f, smoothness = 0.38f },
        };

        [MenuItem("Solo Leveling/Setup Boar Boss")]
        [MenuItem("Tools/Setup Boar Boss (FBX + Materials + Animator + Prefab)")]
        public static void SetupBoarBossMenu()
        {
            GameObject prefab = EnsureBossConfiguredAndPrefabBuilt();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        [MenuItem("Solo Leveling/Spawn Test Boar Boss Near Player")]
        public static void SpawnTestBossInActiveScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (prefab == null) prefab = EnsureBossConfiguredAndPrefabBuilt();
            if (prefab == null) return;

            GameObject old = GameObject.Find("[BOSS] Stormtusk Monarch (Test)");
            if (old != null) Undo.DestroyObjectImmediate(old);

            Vector3 spawnPos = new Vector3(0f, 0f, 9f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                spawnPos = player.transform.position + fwd.normalized * 10.5f;
            }
            spawnPos.y = WorldHeightField.GetHeight(spawnPos.x, spawnPos.z);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "[BOSS] Stormtusk Monarch (Test)";
            inst.transform.position = spawnPos;

            Undo.RegisterCreatedObjectUndo(inst, "Spawn Boar Boss");
            Selection.activeGameObject = inst;
        }

        public static GameObject EnsureBossConfiguredAndPrefabBuilt()
        {
            if (!File.Exists(BossFbxPath))
            {
                Debug.LogError($"[BoarBossSetup] Could not find Boar_Boss.fbx at {BossFbxPath}");
                return null;
            }

            EnsureFolders();
            Dictionary<string, Material> mats = BuildOrUpdateBossMaterials();
            ConfigureBossFbxImporter(BossFbxPath, mats);

            Dictionary<string, AnimationClip> clips = LoadImportedClips(BossFbxPath);
            AnimatorController controller = BuildBossAnimatorController(clips);
            GameObject prefab = BuildBossPrefab(BossFbxPath, mats, controller);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BoarBossSetup] Configured '{BossFbxPath}' ({clips.Count}/8 clips) and Prefab '{BossPrefabPath}'.");
            return prefab;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(BossMatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "BoarBoss");
            if (!AssetDatabase.IsValidFolder(BossAnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(BossPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
        }

        public static Dictionary<string, Material> BuildOrUpdateBossMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (BossMatSpec spec in BossMaterialSpecs)
            {
                string matPath = $"{BossMatFolder}/{spec.name}.mat";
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

        private static void ConfigureBossFbxImporter(string fbxPath, Dictionary<string, Material> mats)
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

        private static Dictionary<string, AnimationClip> LoadImportedClips(string fbxPath)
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

        private static AnimatorController BuildBossAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BossControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(BossControllerPath);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsCharging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("GoreAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("SeismicSlam", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("RoarEnrage", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ChargeAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Boss_Idle", new Vector3(260f, 120f, 0f));
            AnimatorState stWalk = sm.AddState("Boss_Walk", new Vector3(540f, 40f, 0f));
            AnimatorState stCharge = sm.AddState("Boss_Charge_Loop", new Vector3(540f, 190f, 0f));
            AnimatorState stGore = sm.AddState("Boss_Gore_Attack", new Vector3(260f, 270f, 0f));
            AnimatorState stSlam = sm.AddState("Boss_Seismic_Slam", new Vector3(520f, 300f, 0f));
            AnimatorState stRoar = sm.AddState("Boss_Roar_Enrage", new Vector3(40f, 240f, 0f));
            AnimatorState stHit = sm.AddState("Boss_TakeHit", new Vector3(260f, -20f, 0f));
            AnimatorState stDeath = sm.AddState("Boss_Death", new Vector3(40f, -100f, 0f));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Boss_Idle", out var cIdle)) stIdle.motion = cIdle;
            if (clips.TryGetValue("Boss_Walk", out var cWalk)) stWalk.motion = cWalk;
            if (clips.TryGetValue("Boss_Charge_Loop", out var cChg)) stCharge.motion = cChg;
            if (clips.TryGetValue("Boss_Gore_Attack", out var cGore)) stGore.motion = cGore;
            if (clips.TryGetValue("Boss_Seismic_Slam", out var cSlam)) stSlam.motion = cSlam;
            if (clips.TryGetValue("Boss_Roar_Enrage", out var cRoar)) stRoar.motion = cRoar;
            if (clips.TryGetValue("Boss_TakeHit", out var cHit)) stHit.motion = cHit;
            if (clips.TryGetValue("Boss_Death", out var cDeath)) stDeath.motion = cDeath;

            AddInstantTransition(stIdle, stWalk, 0.14f).AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");
            var walkToIdle = AddInstantTransition(stWalk, stIdle, 0.16f);
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");
            walkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");

            AddInstantTransition(stIdle, stCharge, 0.10f).AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");
            AddInstantTransition(stWalk, stCharge, 0.10f).AddCondition(AnimatorConditionMode.If, 0f, "IsCharging");
            var chgToIdle = AddInstantTransition(stCharge, stIdle, 0.12f);
            chgToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCharging");
            chgToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");

            AddAnyStateTrigger(sm, stGore, "GoreAttack", 0.06f);
            AddExitToState(stGore, stIdle, 0.90f, 0.12f);

            AddAnyStateTrigger(sm, stSlam, "SeismicSlam", 0.06f);
            AddExitToState(stSlam, stIdle, 0.92f, 0.14f);

            AddAnyStateTrigger(sm, stRoar, "RoarEnrage", 0.06f);
            AddExitToState(stRoar, stIdle, 0.92f, 0.14f);

            AddAnyStateTrigger(sm, stHit, "TakeHit", 0.05f);
            AddExitToState(stHit, stIdle, 0.85f, 0.10f);

            var deathTr = sm.AddAnyStateTransition(stDeath);
            deathTr.hasExitTime = false;
            deathTr.duration = 0.08f;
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

        private static GameObject BuildBossPrefab(string fbxPath, Dictionary<string, Material> mats, AnimatorController controller)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "Boar_Boss";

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
            col.direction = 2;
            col.center = new Vector3(0f, 1.65f, 0.1f);
            col.radius = 1.35f;
            col.height = 4.9f;

            BoarHealthAndXP health = instance.GetComponent<BoarHealthAndXP>();
            if (health == null) health = instance.AddComponent<BoarHealthAndXP>();
            health.isBoss = true;
            health.boarDisplayName = "Gorgoroth, Stormtusk Monarch";
            health.rankLabel = "[LV.6 · ZONE 1 BOSS]";
            health.maxHealth = 920f;
            health.currentHealth = 920f;
            health.totalXpReward = 420;
            health.xpOrbCount = 28;
            health.burstRadius = 2.4f;
            health.dissolveDelay = 1.65f;
            health.essenceReward = 180;
            health.animator = anim;

            BoarBossEnemy ai = instance.GetComponent<BoarBossEnemy>();
            if (ai == null) ai = instance.AddComponent<BoarBossEnemy>();
            ai.wildRabbitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WildRabbitSetupEditor.RabbitPrefabPath);

            // Start with Stage 1..3 wound meshes hidden cleanly in prefab preview
            SetChildActive(instance.transform, "Boar_Boss_Stage1_ArmorBroken", false);
            SetChildActive(instance.transform, "Boar_Boss_Stage2_SkullAndTuskBroken", false);
            SetChildActive(instance.transform, "Boar_Boss_Stage3_BlindedNoEyes", false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, BossPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static void SetChildActive(Transform root, string childName, bool active)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == childName)
                {
                    t.gameObject.SetActive(active);
                    return;
                }
            }
        }
    }
}
