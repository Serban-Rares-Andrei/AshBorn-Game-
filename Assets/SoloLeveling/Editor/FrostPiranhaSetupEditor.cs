using System;
using System.Collections.Generic;
using System.IO;
using SoloLeveling.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Complete Unity URP Setup Pipeline for Frost_Piranha.fbx:
    ///   1. Imports Piranha_Scale_Albedo.png & Piranha_Scale_Normal.png.
    ///   2. Configures ModelImporter: Rig = Generic, 5 Animation Clips with exact Loop Time settings.
    ///   3. Creates & maps all 7 URP Lit Piranha materials (textured scales + HDR cyan eyes & ice fins).
    ///   4. Builds FrostPiranhaAnimator.controller (Swim_Idle, Swim_Chase, Bite_Attack, TakeHit, Death).
    ///   5. Creates Assets/SoloLeveling/Prefabs/Blender/Frost_Piranha.prefab and spawns 2 schools
    ///      (8 piranhas) swimming in Zone 2's Great Frost Lake in StarterVillage.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class FrostPiranhaSetupEditor
    {
        public const string PiranhaFbxPath = "Assets/SoloLeveling/Models/Exports/Frost_Piranha.fbx";
        public const string PiranhaTexFolder = "Assets/SoloLeveling/Textures/Piranha";
        public const string PiranhaMatFolder = "Assets/SoloLeveling/Materials/Piranha";
        public const string PiranhaAnimFolder = "Assets/SoloLeveling/Animations";
        public const string PiranhaControllerPath = "Assets/SoloLeveling/Animations/FrostPiranhaAnimator.controller";
        public const string PiranhaPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        public const string PiranhaPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Frost_Piranha.prefab";
        public const string LakeSchoolRootName = "FrostPiranha_GreatLake_Schools";
        public const string SchoolVersionMarker = "FrostPiranha_School_v4";

        static FrostPiranhaSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += AutoInitializeIfNeeded;
            };
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (!File.Exists(PiranhaFbxPath))
                return;

            bool hasController = AssetDatabase.LoadAssetAtPath<AnimatorController>(PiranhaControllerPath) != null;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiranhaPrefabPath);
            ModelImporter imp = AssetImporter.GetAtPath(PiranhaFbxPath) as ModelImporter;
            bool clipsConfigured = imp != null && imp.clipAnimations != null && imp.clipAnimations.Length >= 5;

            bool prefabHasOldHealth = prefab != null && prefab.GetComponent<BoarHealthAndXP>() != null;
            bool prefabMissingWake = prefab != null && prefab.transform.Find("WaterWakeTrail") == null;
            if (!hasController || prefab == null || !clipsConfigured || prefabHasOldHealth || prefabMissingWake)
            {
                prefab = EnsurePiranhaConfiguredAndPrefabBuilt();
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == "StarterVillage" && prefab != null)
            {
                EnsureGreatLakeSchoolPlaced(active, prefab, forceRebuild: false);
            }
        }

        private struct ClipSpec
        {
            public string cleanName;
            public bool loopTime;
        }

        private static readonly ClipSpec[] RequiredClips =
        {
            new ClipSpec { cleanName = "Piranha_Swim_Idle",   loopTime = true  },
            new ClipSpec { cleanName = "Piranha_Swim_Chase",  loopTime = true  },
            new ClipSpec { cleanName = "Piranha_Bite_Attack", loopTime = false },
            new ClipSpec { cleanName = "Piranha_TakeHit",     loopTime = false },
            new ClipSpec { cleanName = "Piranha_Death",       loopTime = false },
        };

        private struct PiranhaMatSpec
        {
            public string name;
            public Color baseColor;
            public float metallic;
            public float smoothness;
            public bool usesScaleTextures;
            public bool emissive;
            public Color emissionHdrColor;
        }

        private static readonly PiranhaMatSpec[] PiranhaMaterialSpecs =
        {
            new PiranhaMatSpec { name = "Piranha_BodyScale_Mat",     baseColor = Color.white,                          metallic = 0.24f, smoothness = 0.64f, usesScaleTextures = true },
            new PiranhaMatSpec { name = "Piranha_Belly_Mat",         baseColor = new Color(0.68f, 0.79f, 0.86f, 1f), metallic = 0.05f, smoothness = 0.50f },
            new PiranhaMatSpec { name = "Piranha_DorsalDark_Mat",    baseColor = new Color(0.11f, 0.19f, 0.27f, 1f), metallic = 0.18f, smoothness = 0.58f },
            new PiranhaMatSpec
            {
                name = "Piranha_IceCrystalFin_Mat",
                baseColor = new Color(0.58f, 0.86f, 0.98f, 1f),
                metallic = 0.08f,
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(0.18f, 0.56f, 0.78f, 1f) * 0.75f,
            },
            new PiranhaMatSpec { name = "Piranha_Fang_Mat",          baseColor = new Color(0.88f, 0.94f, 0.99f, 1f), metallic = 0.05f, smoothness = 0.76f },
            new PiranhaMatSpec { name = "Piranha_MouthInterior_Mat", baseColor = new Color(0.14f, 0.05f, 0.08f, 1f), metallic = 0.00f, smoothness = 0.25f },
            new PiranhaMatSpec
            {
                name = "Piranha_Eye_Mat",
                baseColor = new Color(0.35f, 0.95f, 1.00f, 1f),
                metallic = 0.00f,
                smoothness = 0.85f,
                emissive = true,
                emissionHdrColor = new Color(0.35f, 0.95f, 1.00f, 1f) * 2.6f,
            },
        };

        [MenuItem("Solo Leveling/Setup Frost Piranha")]
        [MenuItem("Tools/Setup Frost Piranha (FBX + Materials + Animator + Prefab)")]
        public static void SetupFrostPiranhaMenu()
        {
            GameObject prefab = EnsurePiranhaConfiguredAndPrefabBuilt();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        [MenuItem("Solo Leveling/Spawn Frost Piranha School In Great Lake")]
        public static void SpawnFrostPiranhaSchoolMenu()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiranhaPrefabPath)
                             ?? EnsurePiranhaConfiguredAndPrefabBuilt();
            if (prefab == null) return;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == "StarterVillage")
            {
                EnsureGreatLakeSchoolPlaced(active, prefab, forceRebuild: true);
            }
        }

        public static GameObject EnsurePiranhaConfiguredAndPrefabBuilt()
        {
            if (!File.Exists(PiranhaFbxPath))
            {
                Debug.LogError($"[FrostPiranhaSetup] Could not find Frost_Piranha.fbx at {PiranhaFbxPath}");
                return null;
            }

            EnsureFolders();
            ConfigureScaleTextureImporters(out Texture2D scaleAlbedo, out Texture2D scaleNormal);
            Dictionary<string, Material> mats = BuildOrUpdatePiranhaMaterials(scaleAlbedo, scaleNormal);
            ConfigurePiranhaFbxImporter(PiranhaFbxPath, mats);

            Dictionary<string, AnimationClip> clips = LoadImportedClips(PiranhaFbxPath);
            AnimatorController controller = BuildPiranhaAnimatorController(clips);
            GameObject prefab = BuildPiranhaPrefab(PiranhaFbxPath, mats, controller);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[FrostPiranhaSetup] Configured '{PiranhaFbxPath}' ({clips.Count}/5 clips) and Prefab '{PiranhaPrefabPath}'.");
            return prefab;
        }

        private static void EnsureGreatLakeSchoolPlaced(Scene active, GameObject prefab, bool forceRebuild)
        {
            GameObject zone2 = GameObject.Find(Zone2FrostlandsBuilderEditor.RootName);
            if (zone2 == null) return;

            Transform lakeGroup = zone2.transform.Find("03_GreatLake_JumpableLilypads_And_Drakkar") ?? zone2.transform;
            Transform existing = lakeGroup.Find(LakeSchoolRootName);
            if (existing != null)
            {
                if (!forceRebuild && existing.Find(SchoolVersionMarker) != null)
                    return;
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            var schoolRoot = new GameObject(LakeSchoolRootName);
            schoolRoot.transform.SetParent(lakeGroup, false);

            var marker = new GameObject(SchoolVersionMarker);
            marker.transform.SetParent(schoolRoot.transform, false);

            // 14 Frost Piranhas distributed around open water channels of the Great Lake (immortal, swarm ~5m around player)
            Vector2[] spawns =
            {
                new Vector2(-196.0f, -153.5f),
                new Vector2(-194.2f, -155.0f),
                new Vector2(-197.5f, -155.5f),
                new Vector2(-195.8f, -157.2f),
                new Vector2(-193.0f, -159.0f),
                new Vector2(-198.2f, -152.0f),
                new Vector2(-199.8f, -158.0f),
                new Vector2(-238.5f, -194.5f),
                new Vector2(-240.2f, -196.0f),
                new Vector2(-236.8f, -196.5f),
                new Vector2(-238.8f, -198.2f),
                new Vector2(-235.5f, -199.5f),
                new Vector2(-241.5f, -193.0f),
                new Vector2(-234.0f, -192.5f),
            };

            float swimY = Zone2FrostlandsHeightField.LakeWaterLevelY - 0.43f;
            for (int i = 0; i < spawns.Length; i++)
            {
                Vector2 xz = spawns[i];
                GameObject fish = (GameObject)PrefabUtility.InstantiatePrefab(prefab, schoolRoot.transform);
                fish.name = $"FrostPiranha_{i + 1:D2}";
                fish.transform.position = new Vector3(xz.x, swimY, xz.y);
                fish.transform.rotation = Quaternion.Euler(0f, (i * 25.7f) % 360f, 0f);

                var ai = fish.GetComponent<FrostPiranhaEnemy>();
                if (ai != null)
                {
                    ai.ConfigureSchoolMember(i, spawns.Length);
                }
            }

            EditorUtility.SetDirty(schoolRoot);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            RenderGreatLakePiranhaPreview();
            Debug.Log($"[FrostPiranhaSetup] Placed {spawns.Length} immortal Frost Piranhas in Zone 2 Great Lake and saved StarterVillage.unity.");
        }

        private static void RenderGreatLakePiranhaPreview()
        {
            Directory.CreateDirectory("Temp/piranha_renders");
            var camGo = new GameObject("__Piranha_TempVerifyCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 48f;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                Vector3 camPos = new Vector3(-200.5f, 10.2f, -149.8f);
                Vector3 target = new Vector3(-195.8f, 7.35f, -155.4f);
                camGo.transform.position = camPos;
                camGo.transform.rotation = Quaternion.LookRotation((target - camPos).normalized, Vector3.up);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes("Temp/piranha_renders/unity_great_lake_school.png", tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(PiranhaMatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Piranha");
            if (!AssetDatabase.IsValidFolder(PiranhaAnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PiranhaPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
        }

        private static void ConfigureScaleTextureImporters(out Texture2D albedo, out Texture2D normal)
        {
            string albPath = $"{PiranhaTexFolder}/Piranha_Scale_Albedo.png";
            string nrmPath = $"{PiranhaTexFolder}/Piranha_Scale_Normal.png";

            if (File.Exists(albPath))
            {
                AssetDatabase.ImportAsset(albPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(albPath) is TextureImporter ai)
                {
                    ai.sRGBTexture = true;
                    ai.wrapMode = TextureWrapMode.Repeat;
                    ai.filterMode = FilterMode.Bilinear;
                    ai.SaveAndReimport();
                }
            }
            if (File.Exists(nrmPath))
            {
                AssetDatabase.ImportAsset(nrmPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(nrmPath) is TextureImporter ni)
                {
                    ni.textureType = TextureImporterType.NormalMap;
                    ni.convertToNormalmap = false;
                    ni.wrapMode = TextureWrapMode.Repeat;
                    ni.filterMode = FilterMode.Bilinear;
                    ni.SaveAndReimport();
                }
            }

            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
        }

        public static Dictionary<string, Material> BuildOrUpdatePiranhaMaterials(Texture2D scaleAlbedo, Texture2D scaleNormal)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (PiranhaMatSpec spec in PiranhaMaterialSpecs)
            {
                string matPath = $"{PiranhaMatFolder}/{spec.name}.mat";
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

                if (spec.usesScaleTextures)
                {
                    if (scaleAlbedo != null && mat.HasProperty("_BaseMap"))
                        mat.SetTexture("_BaseMap", scaleAlbedo);
                    if (scaleNormal != null && mat.HasProperty("_BumpMap"))
                    {
                        mat.SetTexture("_BumpMap", scaleNormal);
                        mat.SetFloat("_BumpScale", 1.0f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                }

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

        private static void ConfigurePiranhaFbxImporter(string fbxPath, Dictionary<string, Material> mats)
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

        private static AnimatorController BuildPiranhaAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PiranhaControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(PiranhaControllerPath);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("IsSwimming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsChasing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("BiteAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Piranha_Swim_Idle", new Vector3(260f, 120f, 0f));
            AnimatorState stChase = sm.AddState("Piranha_Swim_Chase", new Vector3(540f, 120f, 0f));
            AnimatorState stBite = sm.AddState("Piranha_Bite_Attack", new Vector3(400f, 240f, 0f));
            AnimatorState stHit = sm.AddState("Piranha_TakeHit", new Vector3(260f, -20f, 0f));
            AnimatorState stDeath = sm.AddState("Piranha_Death", new Vector3(40f, -100f, 0f));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Piranha_Swim_Idle", out var cIdle)) stIdle.motion = cIdle;
            if (clips.TryGetValue("Piranha_Swim_Chase", out var cChase)) stChase.motion = cChase;
            if (clips.TryGetValue("Piranha_Bite_Attack", out var cBite)) stBite.motion = cBite;
            if (clips.TryGetValue("Piranha_TakeHit", out var cHit)) stHit.motion = cHit;
            if (clips.TryGetValue("Piranha_Death", out var cDeath)) stDeath.motion = cDeath;

            AddInstantTransition(stIdle, stChase, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "IsChasing");
            AddInstantTransition(stChase, stIdle, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsChasing");

            AddAnyStateTrigger(sm, stBite, "BiteAttack", 0.04f);
            AddExitToState(stBite, stIdle, 0.88f, 0.08f);

            AddAnyStateTrigger(sm, stHit, "TakeHit", 0.04f);
            AddExitToState(stHit, stIdle, 0.85f, 0.08f);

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

        private static GameObject BuildPiranhaPrefab(string fbxPath, Dictionary<string, Material> mats, AnimatorController controller)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "Frost_Piranha";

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

            // Immortal hazard: remove any solid collider or health component so piranhas cannot be killed or block movement
            foreach (Collider existingCol in instance.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(existingCol);
            foreach (BoarHealthAndXP existingHp in instance.GetComponentsInChildren<BoarHealthAndXP>(true))
                UnityEngine.Object.DestroyImmediate(existingHp);

            FrostPiranhaEnemy ai = instance.GetComponent<FrostPiranhaEnemy>();
            if (ai == null) ai = instance.AddComponent<FrostPiranhaEnemy>();
            ai.swimSubmergeDepth = 0.43f;

            // Attach water-surface foam wake trail + subtle bow-wave ripple ring at waterline (localY = +0.466 -> worldY = 7.436)
            Material wakeMat = BuildOrUpdateWaterWakeMaterial();
            var wakeGo = new GameObject("WaterWakeTrail");
            wakeGo.transform.SetParent(instance.transform, false);
            wakeGo.transform.localPosition = new Vector3(0f, 0.466f, -0.02f);
            wakeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Local Z points +Y so TrailRenderer lies flat on water!

            var trail = wakeGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = wakeMat;
            trail.alignment = LineAlignment.TransformZ;
            trail.textureMode = LineTextureMode.Stretch;
            trail.time = 1.45f;
            trail.minVertexDistance = 0.10f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.18f),
                new Keyframe(0.35f, 0.56f),
                new Keyframe(1.0f, 0.92f));
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.88f, 0.96f, 1.00f), 0.0f),
                    new GradientColorKey(new Color(0.54f, 0.88f, 0.98f), 0.5f),
                    new GradientColorKey(new Color(0.35f, 0.78f, 0.92f), 1.0f),
                },
                new[]
                {
                    new GradientAlphaKey(0.80f, 0.0f),
                    new GradientAlphaKey(0.45f, 0.45f),
                    new GradientAlphaKey(0.00f, 1.0f),
                });
            trail.colorGradient = grad;

            // Static waterline V-wake collar around dorsal fin so surface ripples show even on frame 0
            Mesh bowWakeMesh = SaveOrReplaceWakeMeshAsset();
            var bowGo = new GameObject("BowWaveFoamCollar");
            bowGo.transform.SetParent(instance.transform, false);
            bowGo.transform.localPosition = new Vector3(0f, 0.462f, 0.02f);
            bowGo.AddComponent<MeshFilter>().sharedMesh = bowWakeMesh;
            var bmr = bowGo.AddComponent<MeshRenderer>();
            bmr.sharedMaterial = wakeMat;
            bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bmr.receiveShadows = false;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, PiranhaPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static Material BuildOrUpdateWaterWakeMaterial()
        {
            string texPath = $"{PiranhaTexFolder}/Piranha_WaterWakeTex.png";
            Directory.CreateDirectory(PiranhaTexFolder);
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, true);
            var pixels = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                float v = y / 127f; // along trail / wake length
                for (int x = 0; x < 128; x++)
                {
                    float u = x / 127f; // across wake width (0.5 = center)
                    float edge = Mathf.Abs(u - 0.5f) * 2f;
                    // Twin V-wake foam chevrons + soft frothy center mist
                    float chevron = Mathf.Exp(-Mathf.Pow((edge - 0.58f) * 4.5f, 2f));
                    float centerMist = Mathf.Exp(-edge * edge * 3.8f) * 0.55f;
                    float noise = 0.72f + 0.28f * Mathf.PerlinNoise(u * 11f + 1.4f, v * 9f + 3.2f);
                    float alpha = Mathf.Clamp01((chevron + centerMist) * noise * Mathf.SmoothStep(0f, 0.14f, v) * (1f - Mathf.SmoothStep(0.65f, 1.0f, v)));
                    pixels[y * 128 + x] = new Color(0.90f, 0.97f, 1.00f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
            {
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            Texture2D wakeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = $"{PiranhaMatFolder}/Piranha_WaterWake_Mat.mat";
            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(partShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = partShader;
            }
            if (wakeTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", wakeTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.86f, 0.96f, 1.00f, 0.88f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveOrReplaceWakeMeshAsset()
        {
            string meshPath = $"{PiranhaMatFolder}/Piranha_BowWakeMesh.asset";
            // Narrow V-wake ribbon spanning local Z from +0.26 (front bow) back to -0.95 (trailing wake)
            var verts = new Vector3[]
            {
                new Vector3(-0.14f, 0f,  0.26f),
                new Vector3( 0.14f, 0f,  0.26f),
                new Vector3(-0.34f, 0f, -0.35f),
                new Vector3( 0.34f, 0f, -0.35f),
                new Vector3(-0.52f, 0f, -1.05f),
                new Vector3( 0.52f, 0f, -1.05f),
            };
            var uvs = new Vector2[]
            {
                new Vector2(0f, 0.12f), new Vector2(1f, 0.12f),
                new Vector2(0f, 0.50f), new Vector2(1f, 0.50f),
                new Vector2(0f, 0.98f), new Vector2(1f, 0.98f),
            };
            var tris = new int[] { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4 };
            var norms = new Vector3[6];
            for (int i = 0; i < 6; i++) norms[i] = Vector3.up;

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                var m = new Mesh { name = "Piranha_BowWakeMesh", vertices = verts, normals = norms, uv = uvs, triangles = tris };
                m.RecalculateBounds();
                AssetDatabase.CreateAsset(m, meshPath);
                return m;
            }
            existing.Clear();
            existing.vertices = verts;
            existing.normals = norms;
            existing.uv = uvs;
            existing.triangles = tris;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
