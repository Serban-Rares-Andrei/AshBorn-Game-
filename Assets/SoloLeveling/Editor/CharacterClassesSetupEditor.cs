using System;
using System.Collections.Generic;
using System.IO;
using SoloLeveling.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Configures Medieval_Archer.fbx, Shadow_Ninja.fbx, Medieval_Bow.fbx, and Ninja_Shuriken.fbx:
    ///   - Rig = Generic, Animation Loop Time flags
    ///   - URP Lit Materials (including HDR Emission for eyes, chakra glow, and shuriken runes)
    ///   - ArcherAnimator.controller & NinjaAnimator.controller (preserving GUIDs)
    ///   - Prefabs in Assets/SoloLeveling/Prefabs/Blender/
    ///   - Auto-wires prefabs onto any HunterController in the active scene.
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterClassesSetupEditor
    {
        public const string ExportsFolder = "Assets/SoloLeveling/Models/Exports";
        public const string MatFolder = "Assets/SoloLeveling/Materials/Characters";
        public const string AnimFolder = "Assets/SoloLeveling/Animations";
        public const string PrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";

        public const string ArcherFbxPath = ExportsFolder + "/Medieval_Archer.fbx";
        public const string NinjaFbxPath = ExportsFolder + "/Shadow_Ninja.fbx";
        public const string BowFbxPath = ExportsFolder + "/Medieval_Bow.fbx";
        public const string ShurikenFbxPath = ExportsFolder + "/Ninja_Shuriken.fbx";
        public const string GiantShurikenFbxPath = ExportsFolder + "/Ninja_Giant_Shuriken.fbx";
        public const string WizardFbxPath = ExportsFolder + "/Wizard_NPC.fbx";

        public const string ArcherControllerPath = AnimFolder + "/ArcherAnimator.controller";
        public const string ArcherMaskPath = AnimFolder + "/ArcherUpperBodyMask.mask";
        public const string NinjaControllerPath = AnimFolder + "/NinjaAnimator.controller";
        public const string WizardControllerPath = AnimFolder + "/WizardAnimator.controller";

        public const string ArcherPrefabPath = PrefabFolder + "/Medieval_Archer.prefab";
        public const string NinjaPrefabPath = PrefabFolder + "/Shadow_Ninja.prefab";
        public const string BowPrefabPath = PrefabFolder + "/Medieval_Bow.prefab";
        public const string ShurikenPrefabPath = PrefabFolder + "/Ninja_Shuriken.prefab";
        public const string GiantShurikenPrefabPath = PrefabFolder + "/Ninja_Giant_Shuriken.prefab";
        public const string WizardPrefabPath = PrefabFolder + "/Wizard_NPC.prefab";

        static CharacterClassesSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoInitializeIfNeeded;
                return;
            }

            var archerCtrlAsset = AssetDatabase.LoadAssetAtPath<AnimatorController>(ArcherControllerPath);
            bool archerHasUpperBodyAim = archerCtrlAsset != null
                && Array.Exists(archerCtrlAsset.parameters, p => p.name == "IsAiming")
                && Array.Exists(archerCtrlAsset.parameters, p => p.name == "SkillQ")
                && archerCtrlAsset.layers != null
                && archerCtrlAsset.layers.Length >= 2
                && archerCtrlAsset.layers[1].avatarMask != null;
            bool needArcher = AssetDatabase.LoadAssetAtPath<GameObject>(ArcherPrefabPath) == null
                              || archerCtrlAsset == null
                              || !archerHasUpperBodyAim;
            var ninjaCtrlAsset = AssetDatabase.LoadAssetAtPath<AnimatorController>(NinjaControllerPath);
            bool ninjaHasSkillR = ninjaCtrlAsset != null
                && Array.Exists(ninjaCtrlAsset.parameters, p => p.name == "SkillR");
            bool needNinja = AssetDatabase.LoadAssetAtPath<GameObject>(NinjaPrefabPath) == null
                             || ninjaCtrlAsset == null
                             || !ninjaHasSkillR
                             || (AssetDatabase.LoadAssetAtPath<GameObject>(GiantShurikenPrefabPath) == null && File.Exists(GiantShurikenFbxPath));
            bool needShuriken = AssetDatabase.LoadAssetAtPath<GameObject>(ShurikenPrefabPath) == null;
            bool needWizard = AssetDatabase.LoadAssetAtPath<GameObject>(WizardPrefabPath) == null
                              || AssetDatabase.LoadAssetAtPath<AnimatorController>(WizardControllerPath) == null
                              || GameObject.Find("NPC_GrandMagician") == null;

            if ((needArcher && File.Exists(ArcherFbxPath)) ||
                (needNinja && File.Exists(NinjaFbxPath)) ||
                (needShuriken && File.Exists(ShurikenFbxPath)) ||
                (needWizard && File.Exists(WizardFbxPath)))
            {
                SetupAllCharacterClasses();
            }
        }

        [MenuItem("Tools/Setup Character Classes (Archer + Ninja + Weapons)")]
        [MenuItem("Solo Leveling/Setup Character Classes")]
        public static void SetupAllCharacterClasses()
        {
            EnsureFolders();
            Dictionary<string, Material> mats = BuildOrUpdateCharacterMaterials();

            // 1. Archer (slice Archer_Aim_Shoot into Draw / Hold / Release for hold-to-aim shooting)
            if (File.Exists(ArcherFbxPath))
            {
                ConfigureModelImporter(ArcherFbxPath, mats, new[]
                {
                    new ClipSpec("Archer_Idle", "Archer_Idle", true),
                    new ClipSpec("Archer_Walk", "Archer_Walk", true),
                    new ClipSpec("Archer_Run", "Archer_Run", true),
                    new ClipSpec("Archer_Draw", "Archer_Aim_Shoot", false, 0f, 18f),
                    new ClipSpec("Archer_Hold", "Archer_Aim_Shoot", true, 18f, 28f),
                    new ClipSpec("Archer_Release", "Archer_Aim_Shoot", false, 28f, 48f),
                    new ClipSpec("Archer_Dash_Roll", "Archer_Dash_Roll", false),
                    new ClipSpec("Archer_Rain_Q", "Archer_Rain_Q", false),
                });
                var archerClips = LoadClips(ArcherFbxPath);
                var archerCtrl = BuildArcherAnimatorController(ArcherControllerPath, archerClips);
                BuildCharacterPrefab(ArcherFbxPath, ArcherPrefabPath, "Medieval_Archer", mats, archerCtrl);
            }

            // 2. Ninja
            if (File.Exists(NinjaFbxPath))
            {
                ConfigureModelImporter(NinjaFbxPath, mats, new[]
                {
                    new ClipSpec("Ninja_Idle", "Ninja_Idle", true),
                    new ClipSpec("Ninja_Walk", "Ninja_Walk", true),
                    new ClipSpec("Ninja_Run", "Ninja_Run", true),
                    new ClipSpec("Ninja_Throw_Shuriken", "Ninja_Throw_Shuriken", false),
                    new ClipSpec("Ninja_Dash_Teleport_Unity", "Ninja_Dash_Teleport_Unity", false),
                    new ClipSpec("Ninja_Jump_Flip", "Ninja_Jump_Flip", false),
                    new ClipSpec("Ninja_Reload_Shuriken", "Ninja_Reload_Shuriken", false),
                    new ClipSpec("Ninja_GiantShuriken_R", "Ninja_GiantShuriken_R", false),
                });
                var ninjaClips = LoadClips(NinjaFbxPath);
                var ninjaCtrl = BuildCharacterAnimatorController(
                    NinjaControllerPath,
                    ninjaClips,
                    idleName: "Ninja_Idle",
                    walkName: "Ninja_Walk",
                    runName: "Ninja_Run",
                    attackName: "Ninja_Throw_Shuriken",
                    dashName: "Ninja_Dash_Teleport_Unity");
                BuildCharacterPrefab(NinjaFbxPath, NinjaPrefabPath, "Shadow_Ninja", mats, ninjaCtrl);
            }

            // 3. Weapons (Bow & Shuriken)
            if (File.Exists(BowFbxPath))
            {
                ConfigureModelImporter(BowFbxPath, mats, new[]
                {
                    new ClipSpec("Bow_Idle", "Bow_Idle", true),
                    new ClipSpec("Bow_Draw", "Bow_Draw", false),
                    new ClipSpec("Bow_Hold_Aim", "Bow_Hold_Aim", true),
                    new ClipSpec("Bow_Release_Shoot", "Bow_Release_Shoot", false),
                });
                BuildSimplePrefab(BowFbxPath, BowPrefabPath, "Medieval_Bow", mats);
            }

            if (File.Exists(ShurikenFbxPath))
            {
                ConfigureModelImporter(ShurikenFbxPath, mats, new[]
                {
                    new ClipSpec("Shuriken_Idle_Pickup", "Shuriken_Idle_Pickup", true),
                    new ClipSpec("Shuriken_Spin_Flight", "Shuriken_Spin_Flight", true),
                    new ClipSpec("Shuriken_Impact_Embed", "Shuriken_Impact_Embed", false),
                });
                BuildSimplePrefab(ShurikenFbxPath, ShurikenPrefabPath, "Ninja_Shuriken", mats);
            }

            if (File.Exists(GiantShurikenFbxPath))
            {
                ConfigureModelImporter(GiantShurikenFbxPath, mats, Array.Empty<ClipSpec>());
                BuildSimplePrefab(GiantShurikenFbxPath, GiantShurikenPrefabPath, "Ninja_Giant_Shuriken", mats);
            }

            // 4. Grand Magician NPC
            if (File.Exists(WizardFbxPath))
            {
                ConfigureModelImporter(WizardFbxPath, mats, new[]
                {
                    new ClipSpec("Wizard_NPC_Idle", "Wizard_NPC_Idle", true),
                    new ClipSpec("Wizard_Give_Quest", "Wizard_Give_Quest", false),
                    new ClipSpec("Wizard_Quest_Talk", "Wizard_Quest_Talk", true),
                    new ClipSpec("Wizard_Secret_Villain_Reveal", "Wizard_Secret_Villain_Reveal", false),
                });
                var wizardClips = LoadClips(WizardFbxPath);
                var wizardCtrl = BuildWizardAnimatorController(WizardControllerPath, wizardClips);
                BuildCharacterPrefab(WizardFbxPath, WizardPrefabPath, "Wizard_NPC", mats, wizardCtrl, addNpcCapsuleCollider: true);
                PlaceWizardNpcBesideMageTower();
            }

            WireActiveSceneHunterControllers();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CharacterClassesSetup] Configured Archer, Ninja, Bow & Shuriken prefabs + Animators!");
        }

        public static void WireActiveSceneHunterControllers()
        {
            GameObject archerPref = AssetDatabase.LoadAssetAtPath<GameObject>(ArcherPrefabPath);
            GameObject ninjaPref = AssetDatabase.LoadAssetAtPath<GameObject>(NinjaPrefabPath);
            GameObject shurikenPref = AssetDatabase.LoadAssetAtPath<GameObject>(ShurikenPrefabPath);
            GameObject giantShurikenPref = AssetDatabase.LoadAssetAtPath<GameObject>(GiantShurikenPrefabPath);

            foreach (var hc in UnityEngine.Object.FindObjectsByType<HunterController>())
            {
                if (archerPref != null) hc.archerPrefab = archerPref;
                if (ninjaPref != null) hc.ninjaPrefab = ninjaPref;
                if (shurikenPref != null) hc.ninjaShurikenPrefab = shurikenPref;
                if (giantShurikenPref != null) hc.ninjaGiantShurikenPrefab = giantShurikenPref;
                EditorUtility.SetDirty(hc);
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Characters");
            if (!AssetDatabase.IsValidFolder(AnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
        }

        private struct MatSpec
        {
            public string name;
            public Color color;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public Color emissionHdr;

            public MatSpec(string n, Color c, float m = 0f, float s = 0.35f, bool em = false, Color? eh = null)
            {
                name = n; color = c; metallic = m; smoothness = s; emissive = em; emissionHdr = eh ?? Color.black;
            }
        }

        private static Dictionary<string, Material> BuildOrUpdateCharacterMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var specs = new[]
            {
                // Archer
                new MatSpec("Archer_ArrowShaft_Mat", new Color(0.30f, 0.18f, 0.085f), 0f, 0.50f),
                new MatSpec("Archer_BowString_Mat",  new Color(0.78f, 0.72f, 0.58f), 0f, 0.28f),
                new MatSpec("Archer_BronzeGold_Mat", new Color(0.76f, 0.56f, 0.22f), 0.88f, 0.70f),
                new MatSpec("Archer_CloakGreen_Mat", new Color(0.065f, 0.19f, 0.085f), 0f, 0.22f),
                new MatSpec("Archer_DarkLeather_Mat",new Color(0.095f, 0.055f, 0.032f), 0f, 0.36f),
                new MatSpec("Archer_DarkTunic_Mat",  new Color(0.09f, 0.10f, 0.095f), 0f, 0.20f),
                new MatSpec("Archer_EyeGlow_Mat",    new Color(1.00f, 0.78f, 0.25f), 0f, 0.85f, true, new Color(1.0f, 0.72f, 0.18f) * 3.2f),
                new MatSpec("Archer_FaceMask_Mat",   new Color(0.055f, 0.058f, 0.065f), 0f, 0.15f),
                new MatSpec("Archer_Feather_Mat",    new Color(0.09f, 0.40f, 0.16f), 0f, 0.35f),
                new MatSpec("Archer_Leather_Mat",    new Color(0.22f, 0.115f, 0.055f), 0f, 0.42f),
                new MatSpec("Archer_OakWood_Mat",    new Color(0.18f, 0.095f, 0.045f), 0f, 0.55f),
                new MatSpec("Archer_ShadowFace_Mat", new Color(0.012f, 0.012f, 0.015f), 0f, 0.05f),
                new MatSpec("Archer_Steel_Mat",      new Color(0.56f, 0.59f, 0.64f), 0.90f, 0.72f),
                new MatSpec("Archer_Trousers_Mat",   new Color(0.11f, 0.105f, 0.095f), 0f, 0.18f),

                // Bow
                new MatSpec("Arrow_FeatherGreen_Mat",new Color(0.08f, 0.36f, 0.14f), 0f, 0.38f),
                new MatSpec("Arrow_Shaft_Mat",       new Color(0.28f, 0.17f, 0.08f), 0f, 0.52f),
                new MatSpec("Bow_BronzeGold_Mat",    new Color(0.76f, 0.56f, 0.22f), 0.88f, 0.72f),
                new MatSpec("Bow_DarkOak_Mat",       new Color(0.16f, 0.085f, 0.04f), 0f, 0.58f),
                new MatSpec("Bow_KnightSteel_Mat",   new Color(0.58f, 0.61f, 0.66f), 0.92f, 0.74f),
                new MatSpec("Bow_LeatherGrip_Mat",   new Color(0.09f, 0.055f, 0.032f), 0f, 0.32f),
                new MatSpec("Bow_String_Mat",        new Color(0.78f, 0.72f, 0.58f), 0f, 0.28f),

                // Ninja
                new MatSpec("Ninja_BronzeGold_Mat",  new Color(0.78f, 0.58f, 0.22f), 0.90f, 0.72f),
                new MatSpec("Ninja_ChakraGlow_Mat",  new Color(1.00f, 0.22f, 0.18f), 0f, 0.80f, true, new Color(1.0f, 0.18f, 0.14f) * 5.0f),
                new MatSpec("Ninja_CrimsonEye_Mat",  new Color(1.00f, 0.16f, 0.14f), 0f, 0.85f, true, new Color(1.0f, 0.14f, 0.10f) * 4.2f),
                new MatSpec("Ninja_CrimsonScarf_Mat",new Color(0.58f, 0.065f, 0.075f), 0f, 0.28f),
                new MatSpec("Ninja_DarkLeather_Mat", new Color(0.11f, 0.068f, 0.042f), 0f, 0.40f),
                new MatSpec("Ninja_DarkVoid_Mat",    new Color(0.01f, 0.01f, 0.012f), 0f, 0.05f),
                new MatSpec("Ninja_Gunmetal_Mat",    new Color(0.20f, 0.22f, 0.26f), 0.92f, 0.70f),
                new MatSpec("Ninja_MidnightVest_Mat",new Color(0.075f, 0.088f, 0.125f), 0f, 0.32f),
                new MatSpec("Ninja_RazorSilver_Mat", new Color(0.76f, 0.80f, 0.86f), 0.96f, 0.82f),
                new MatSpec("Ninja_ShadowFace_Mat",  new Color(0.015f, 0.015f, 0.02f), 0f, 0.05f),
                new MatSpec("Ninja_ShinobiDark_Mat", new Color(0.045f, 0.05f, 0.068f), 0f, 0.20f),
                new MatSpec("Ninja_SmokeDark_Mat",   new Color(0.32f, 0.35f, 0.42f), 0f, 0.05f),
                new MatSpec("Ninja_SmokeLight_Mat",  new Color(0.78f, 0.81f, 0.86f), 0f, 0.08f),

                // Shuriken
                new MatSpec("Shuriken_BlurSteel_Mat",   new Color(0.85f, 0.88f, 0.95f), 0f, 0.78f, true, new Color(0.65f, 0.72f, 0.85f) * 2.2f),
                new MatSpec("Shuriken_BronzeGold_Mat",  new Color(0.78f, 0.58f, 0.22f), 0.90f, 0.74f),
                new MatSpec("Shuriken_CrimsonRune_Mat", new Color(1.00f, 0.16f, 0.14f), 0f, 0.82f, true, new Color(1.0f, 0.14f, 0.10f) * 4.5f),
                new MatSpec("Shuriken_Gunmetal_Mat",    new Color(0.18f, 0.20f, 0.24f), 0.92f, 0.72f),
                new MatSpec("Shuriken_RazorSilver_Mat", new Color(0.80f, 0.84f, 0.90f), 0.98f, 0.86f),
                new MatSpec("Shuriken_SlashFX_Mat",     new Color(1.00f, 0.24f, 0.20f), 0f, 0.80f, true, new Color(1.0f, 0.20f, 0.15f) * 5.0f),

                // Wizard NPC
                new MatSpec("Wizard_ArcaneGold_Mat",    new Color(0.82f, 0.62f, 0.22f), 0.92f, 0.74f),
                new MatSpec("Wizard_ArcaneViolet_Mat",  new Color(0.78f, 0.30f, 1.00f), 0f, 0.86f, true, new Color(0.72f, 0.24f, 1.00f) * 4.8f),
                new MatSpec("Wizard_DarkIron_Mat",      new Color(0.18f, 0.19f, 0.22f), 0.90f, 0.66f),
                new MatSpec("Wizard_DarkLeather_Mat",   new Color(0.14f, 0.075f, 0.04f), 0f, 0.38f),
                new MatSpec("Wizard_ElderSkin_Mat",     new Color(0.62f, 0.50f, 0.42f), 0f, 0.35f),
                new MatSpec("Wizard_GnarledOak_Mat",    new Color(0.13f, 0.07f, 0.035f), 0f, 0.48f),
                new MatSpec("Wizard_ObsidianCloth_Mat", new Color(0.032f, 0.035f, 0.058f), 0f, 0.16f),
                new MatSpec("Wizard_ObsidianShard_Mat", new Color(0.06f, 0.04f, 0.10f), 0.65f, 0.82f),
                new MatSpec("Wizard_Parchment_Mat",     new Color(0.78f, 0.71f, 0.54f), 0f, 0.15f),
                new MatSpec("Wizard_RoyalMidnight_Mat", new Color(0.055f, 0.075f, 0.185f), 0f, 0.24f),
                new MatSpec("Wizard_RoyalPlum_Mat",     new Color(0.19f, 0.045f, 0.22f), 0f, 0.28f),
                new MatSpec("Wizard_ShadowFace_Mat",    new Color(0.015f, 0.014f, 0.022f), 0f, 0.05f),
                new MatSpec("Wizard_SilverBeard_Mat",   new Color(0.76f, 0.78f, 0.82f), 0f, 0.32f),
            };

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in specs)
            {
                string path = $"{MatFolder}/{s.name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, path);
                }
                else
                {
                    mat.shader = urpLit;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", s.color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", s.color);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", s.metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", s.smoothness);

                if (s.emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", s.emissionHdr);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                }

                EditorUtility.SetDirty(mat);
                map[s.name] = mat;
            }
            return map;
        }

        private struct ClipSpec
        {
            public string clip;
            public string take;
            public bool loop;
            public float firstFrame;
            public float lastFrame;

            public ClipSpec(string clipName, string takeName, bool loopClip, float first = -1f, float last = -1f)
            {
                clip = clipName;
                take = takeName;
                loop = loopClip;
                firstFrame = first;
                lastFrame = last;
            }
        }

        private static void ConfigureModelImporter(string fbxPath, Dictionary<string, Material> mats, ClipSpec[] clipSpecs)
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

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            ModelImporterClipAnimation[] src = importer.defaultClipAnimations;
            if (src == null || src.Length == 0) src = importer.clipAnimations;

            var list = new List<ModelImporterClipAnimation>();
            foreach (var spec in clipSpecs)
            {
                ModelImporterClipAnimation matched = null;
                if (src != null)
                {
                    foreach (var c in src)
                    {
                        if (c == null) continue;
                        string n = c.name ?? "";
                        string t = c.takeName ?? "";
                        if (n.Equals(spec.take, StringComparison.OrdinalIgnoreCase) ||
                            n.EndsWith("|" + spec.take, StringComparison.OrdinalIgnoreCase) ||
                            t.Equals(spec.take, StringComparison.OrdinalIgnoreCase) ||
                            t.EndsWith("|" + spec.take, StringComparison.OrdinalIgnoreCase))
                        {
                            matched = c;
                            break;
                        }
                    }
                }
                if (matched != null)
                {
                    var clipAnim = new ModelImporterClipAnimation
                    {
                        takeName = matched.takeName,
                        name = spec.clip,
                        firstFrame = spec.firstFrame >= 0f ? spec.firstFrame : matched.firstFrame,
                        lastFrame = spec.lastFrame >= 0f ? spec.lastFrame : matched.lastFrame,
                        loopTime = spec.loop,
                        loopPose = spec.loop,
                        keepOriginalOrientation = matched.keepOriginalOrientation,
                        keepOriginalPositionY = matched.keepOriginalPositionY,
                        keepOriginalPositionXZ = matched.keepOriginalPositionXZ,
                        lockRootRotation = matched.lockRootRotation,
                        lockRootHeightY = matched.lockRootHeightY,
                        lockRootPositionXZ = matched.lockRootPositionXZ,
                        maskType = matched.maskType,
                    };
                    list.Add(clipAnim);
                }
            }

            if (list.Count > 0) importer.clipAnimations = list.ToArray();
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static Dictionary<string, AnimationClip> LoadClips(string fbxPath)
        {
            var dict = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    string clean = clip.name;
                    int idx = clean.LastIndexOf('|');
                    if (idx >= 0 && idx < clean.Length - 1) clean = clean.Substring(idx + 1);
                    dict[clean] = clip;
                }
            }
            return dict;
        }

        private static AvatarMask BuildOrUpdateArcherUpperBodyMask()
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ArcherFbxPath);
            if (fbx == null) return AssetDatabase.LoadAssetAtPath<AvatarMask>(ArcherMaskPath);

            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(ArcherMaskPath);
            bool isNew = mask == null;
            if (isNew) mask = new AvatarMask();

            mask.AddTransformPath(fbx.transform, true);
            for (int i = 0; i < mask.transformCount; i++)
            {
                string path = mask.GetTransformPath(i);
                bool isUpper = path.Contains("/Spine") || path == "Archer_Bow" || path.StartsWith("Archer_Bow/");
                mask.SetTransformActive(i, isUpper);
            }

            if (isNew) AssetDatabase.CreateAsset(mask, ArcherMaskPath);
            else EditorUtility.SetDirty(mask);

            return mask;
        }

        private static AnimatorController BuildArcherAnimatorController(
            string ctrlPath,
            Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsReloading", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("SkillQ", AnimatorControllerParameterType.Trigger);

            // Base Layer: Lower-body & full-body locomotion (Idle / Walk small aiming steps / Run / Dash Roll / SkillQ)
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Archer_Idle", new Vector3(260, 120, 0));
            AnimatorState stWalk = sm.AddState("Archer_Walk", new Vector3(520, 40, 0));
            AnimatorState stRun = sm.AddState("Archer_Run", new Vector3(760, 40, 0));
            AnimatorState stDash = sm.AddState("Archer_Dash_Roll", new Vector3(520, 260, 0));
            AnimatorState stRainQ = sm.AddState("Archer_Rain_Q", new Vector3(260, 260, 0));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Archer_Idle", out var cI)) stIdle.motion = cI;
            if (clips.TryGetValue("Archer_Walk", out var cW)) stWalk.motion = cW;
            if (clips.TryGetValue("Archer_Run", out var cR)) stRun.motion = cR;
            if (clips.TryGetValue("Archer_Dash_Roll", out var cD)) stDash.motion = cD;
            if (clips.TryGetValue("Archer_Rain_Q", out var cQ)) stRainQ.motion = cQ;

            stIdle.speed = 1.20f;
            stWalk.speed = 1.50f;     // brisk, natural small steps while walking or strafe-aiming
            stRun.speed = 1.75f;
            stDash.speed = 2.05f;     // ~0.50s smooth acrobatic evasive roll
            stRainQ.speed = 1.35f;    // ~1.04s skyward raise, full draw & overhead volley release

            AddInstant(stIdle, stWalk, 0.10f).AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            AddInstant(stWalk, stIdle, 0.12f).AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");

            var walkToRun = AddInstant(stWalk, stRun, 0.10f);
            walkToRun.AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");
            walkToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            var idleToRun = AddInstant(stIdle, stRun, 0.08f);
            idleToRun.AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");
            idleToRun.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            AddInstant(stRun, stWalk, 0.10f).AddCondition(AnimatorConditionMode.Less, 3.8f, "Speed");
            var runToWalkAim = AddInstant(stRun, stWalk, 0.10f);
            runToWalkAim.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");
            runToWalkAim.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            AddInstant(stRun, stIdle, 0.12f).AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");

            var anyDash = sm.AddAnyStateTransition(stDash);
            anyDash.hasExitTime = false;
            anyDash.duration = 0.05f;
            anyDash.canTransitionToSelf = false;
            anyDash.AddCondition(AnimatorConditionMode.If, 0f, "Dash");
            var dashToWalk = stDash.AddTransition(stWalk);
            dashToWalk.hasExitTime = true;
            dashToWalk.exitTime = 0.85f;
            dashToWalk.duration = 0.08f;
            dashToWalk.hasFixedDuration = true;
            dashToWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            AddExit(stDash, stIdle, 0.88f, 0.10f);

            var anyRainQ = sm.AddAnyStateTransition(stRainQ);
            anyRainQ.hasExitTime = false;
            anyRainQ.duration = 0.06f;
            anyRainQ.canTransitionToSelf = false;
            anyRainQ.AddCondition(AnimatorConditionMode.If, 0f, "SkillQ");
            var rainQToWalk = stRainQ.AddTransition(stWalk);
            rainQToWalk.hasExitTime = true;
            rainQToWalk.exitTime = 0.88f;
            rainQToWalk.duration = 0.10f;
            rainQToWalk.hasFixedDuration = true;
            rainQToWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            AddExit(stRainQ, stIdle, 0.90f, 0.12f);

            // Layer 1: UpperBody Override (Spine/Chest/Arms/Bow draw-hold-release) so legs keep taking small steps!
            AvatarMask upperMask = BuildOrUpdateArcherUpperBodyMask();
            controller.AddLayer("UpperBody");
            var layers = controller.layers;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            if (upperMask != null) layers[1].avatarMask = upperMask;
            controller.layers = layers;

            var ubSm = controller.layers[1].stateMachine;
            AnimatorState stEmpty = ubSm.AddState("Empty", new Vector3(220, 120, 0));
            AnimatorState stDraw = ubSm.AddState("Archer_Draw", new Vector3(460, 40, 0));
            AnimatorState stHold = ubSm.AddState("Archer_Hold", new Vector3(700, 40, 0));
            AnimatorState stRelease = ubSm.AddState("Archer_Release", new Vector3(460, 200, 0));
            ubSm.defaultState = stEmpty;

            if (clips.TryGetValue("Archer_Draw", out var cDr)) stDraw.motion = cDr;
            if (clips.TryGetValue("Archer_Hold", out var cH)) stHold.motion = cH;
            if (clips.TryGetValue("Archer_Release", out var cRel)) stRelease.motion = cRel;

            stDraw.speed = 2.60f;     // ~0.29s snappy bow draw
            stHold.speed = 0.75f;     // steady breathing hold while LMB is held
            stRelease.speed = 2.40f;  // ~0.35s snappy release & follow-through

            AddInstant(stEmpty, stDraw, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            var drawToHold = stDraw.AddTransition(stHold);
            drawToHold.hasExitTime = true;
            drawToHold.exitTime = 0.92f;
            drawToHold.duration = 0.05f;
            drawToHold.hasFixedDuration = true;
            drawToHold.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            var drawToRelease = stDraw.AddTransition(stRelease);
            drawToRelease.hasExitTime = true;
            drawToRelease.exitTime = 0.55f;
            drawToRelease.duration = 0.05f;
            drawToRelease.hasFixedDuration = true;
            drawToRelease.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            AddInstant(stHold, stRelease, 0.04f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");

            var relToDraw = stRelease.AddTransition(stDraw);
            relToDraw.hasExitTime = true;
            relToDraw.exitTime = 0.45f;
            relToDraw.duration = 0.05f;
            relToDraw.hasFixedDuration = true;
            relToDraw.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

            AddExit(stRelease, stEmpty, 0.88f, 0.12f);

            // Instant upper-body release for Q multi-arrow volley
            var anyAtk = ubSm.AddAnyStateTransition(stRelease);
            anyAtk.hasExitTime = false;
            anyAtk.duration = 0.04f;
            anyAtk.canTransitionToSelf = true;
            anyAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            // Cancel upper-body aim cleanly when dodge-rolling or casting SkillQ
            var ubDash = ubSm.AddAnyStateTransition(stEmpty);
            ubDash.hasExitTime = false;
            ubDash.duration = 0.04f;
            ubDash.canTransitionToSelf = false;
            ubDash.AddCondition(AnimatorConditionMode.If, 0f, "Dash");

            var ubSkillQ = ubSm.AddAnyStateTransition(stEmpty);
            ubSkillQ.hasExitTime = false;
            ubSkillQ.duration = 0.04f;
            ubSkillQ.canTransitionToSelf = false;
            ubSkillQ.AddCondition(AnimatorConditionMode.If, 0f, "SkillQ");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorController BuildCharacterAnimatorController(
            string ctrlPath,
            Dictionary<string, AnimationClip> clips,
            string idleName,
            string walkName,
            string runName,
            string attackName,
            string dashName)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsReloading", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState(idleName, new Vector3(260, 120, 0));
            AnimatorState stWalk = sm.AddState(walkName, new Vector3(520, 40, 0));
            AnimatorState stRun = sm.AddState(runName, new Vector3(760, 40, 0));
            AnimatorState stAtk = sm.AddState(attackName, new Vector3(260, 260, 0));
            AnimatorState stDash = sm.AddState(dashName, new Vector3(520, 260, 0));

            sm.defaultState = stIdle;

            if (clips.TryGetValue(idleName, out var cI)) stIdle.motion = cI;
            if (clips.TryGetValue(walkName, out var cW)) stWalk.motion = cW;
            if (clips.TryGetValue(runName, out var cR)) stRun.motion = cR;
            if (clips.TryGetValue(attackName, out var cA))
            {
                stAtk.motion = cA;
                stAtk.speed = 1.85f;
            }
            if (clips.TryGetValue(dashName, out var cD)) stDash.motion = cD;

            AddInstant(stIdle, stWalk, 0.12f).AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            AddInstant(stWalk, stIdle, 0.14f).AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");
            AddInstant(stWalk, stRun, 0.12f).AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");
            AddInstant(stRun, stWalk, 0.12f).AddCondition(AnimatorConditionMode.Less, 3.8f, "Speed");
            AddInstant(stIdle, stRun, 0.10f).AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");

            var anyAtk = sm.AddAnyStateTransition(stAtk);
            anyAtk.hasExitTime = false;
            anyAtk.duration = 0.06f;
            anyAtk.canTransitionToSelf = true;
            anyAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            AddExit(stAtk, stIdle, 0.88f, 0.12f);

            var anyDash = sm.AddAnyStateTransition(stDash);
            anyDash.hasExitTime = false;
            anyDash.duration = 0.05f;
            anyDash.canTransitionToSelf = false;
            anyDash.AddCondition(AnimatorConditionMode.If, 0f, "Dash");
            stDash.speed = 2.2f;
            var dashToRun = stDash.AddTransition(stRun);
            dashToRun.hasExitTime = true;
            dashToRun.exitTime = 0.66f;
            dashToRun.duration = 0.07f;
            dashToRun.hasFixedDuration = true;
            dashToRun.AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");
            var dashToWalk = stDash.AddTransition(stWalk);
            dashToWalk.hasExitTime = true;
            dashToWalk.exitTime = 0.66f;
            dashToWalk.duration = 0.07f;
            dashToWalk.hasFixedDuration = true;
            dashToWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            AddExit(stDash, stIdle, 0.70f, 0.08f);

            if (clips.TryGetValue("Ninja_Jump_Flip", out var cJump))
            {
                AnimatorState stJump = sm.AddState("Ninja_Jump_Flip", new Vector3(760, 260, 0));
                stJump.motion = cJump;
                stJump.speed = 1.25f;
                var anyJump = sm.AddAnyStateTransition(stJump);
                anyJump.hasExitTime = false;
                anyJump.duration = 0.05f;
                anyJump.canTransitionToSelf = false;
                anyJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
                var jumpToRun = stJump.AddTransition(stRun);
                jumpToRun.hasExitTime = true;
                jumpToRun.exitTime = 0.85f;
                jumpToRun.duration = 0.08f;
                jumpToRun.hasFixedDuration = true;
                jumpToRun.AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");
                var jumpToWalk = stJump.AddTransition(stWalk);
                jumpToWalk.hasExitTime = true;
                jumpToWalk.exitTime = 0.85f;
                jumpToWalk.duration = 0.08f;
                jumpToWalk.hasFixedDuration = true;
                jumpToWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
                AddExit(stJump, stIdle, 0.85f, 0.10f);
            }

            if (clips.TryGetValue("Ninja_GiantShuriken_R", out var cSkillR))
            {
                controller.AddParameter("SkillR", AnimatorControllerParameterType.Trigger);
                AnimatorState stSkillR = sm.AddState("Ninja_GiantShuriken_R", new Vector3(260, 360, 0));
                stSkillR.motion = cSkillR;
                stSkillR.speed = 1.35f;
                var anySkillR = sm.AddAnyStateTransition(stSkillR);
                anySkillR.hasExitTime = false;
                anySkillR.duration = 0.05f;
                anySkillR.canTransitionToSelf = false;
                anySkillR.AddCondition(AnimatorConditionMode.If, 0f, "SkillR");

                var skillRToRun = stSkillR.AddTransition(stRun);
                skillRToRun.hasExitTime = true;
                skillRToRun.exitTime = 0.88f;
                skillRToRun.duration = 0.08f;
                skillRToRun.hasFixedDuration = true;
                skillRToRun.AddCondition(AnimatorConditionMode.Greater, 4.2f, "Speed");

                var skillRToWalk = stSkillR.AddTransition(stWalk);
                skillRToWalk.hasExitTime = true;
                skillRToWalk.exitTime = 0.88f;
                skillRToWalk.duration = 0.08f;
                skillRToWalk.hasFixedDuration = true;
                skillRToWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

                AddExit(stSkillR, stIdle, 0.90f, 0.10f);
            }

            if (clips.TryGetValue("Ninja_Reload_Shuriken", out var cReload))
            {
                var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/SoloLeveling/Animations/NinjaUpperBodyMask.mask");
                controller.AddLayer("UpperBody");
                var layers = controller.layers;
                layers[1].defaultWeight = 1f;
                layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
                if (mask != null) layers[1].avatarMask = mask;
                controller.layers = layers;
                var ubSm = controller.layers[1].stateMachine;
                var stEmpty = ubSm.AddState("Empty", new Vector3(260, 120, 0));
                var stReload = ubSm.AddState("Ninja_Reload_Shuriken", new Vector3(520, 120, 0));
                stReload.motion = cReload;
                ubSm.defaultState = stEmpty;
                AddInstant(stEmpty, stReload, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "IsReloading");
                AddInstant(stReload, stEmpty, 0.10f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsReloading");
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorStateTransition AddInstant(AnimatorState from, AnimatorState to, float dur)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = dur;
            t.hasFixedDuration = true;
            return t;
        }

        private static void AddExit(AnimatorState from, AnimatorState to, float exitTime, float dur)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = dur;
            t.hasFixedDuration = true;
        }

        private static void BuildCharacterPrefab(
            string fbxPath,
            string prefabPath,
            string rootName,
            Dictionary<string, Material> mats,
            AnimatorController ctrl,
            bool addNpcCapsuleCollider = false)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return;

            GameObject root = new GameObject(rootName);
            if (addNpcCapsuleCollider)
            {
                var cap = root.AddComponent<CapsuleCollider>();
                cap.radius = 0.48f;
                cap.height = 2.15f;
                cap.center = new Vector3(0f, 1.075f, 0f);
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            inst.name = rootName + "_Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            ApplyMaterials(inst, mats);
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;

            Animator anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static AnimatorController BuildWizardAnimatorController(
            string ctrlPath,
            Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            while (controller.layers.Length > 0) controller.RemoveLayer(0);
            for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
            controller.AddLayer("Base Layer");

            controller.AddParameter("GiveQuest", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsTalking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("RevealVillain", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Wizard_NPC_Idle", new Vector3(260, 120, 0));
            AnimatorState stTalk = sm.AddState("Wizard_Quest_Talk", new Vector3(520, 120, 0));
            AnimatorState stGive = sm.AddState("Wizard_Give_Quest", new Vector3(260, 240, 0));
            AnimatorState stReveal = sm.AddState("Wizard_Secret_Villain_Reveal", new Vector3(520, 240, 0));
            sm.defaultState = stIdle;

            if (clips.TryGetValue("Wizard_NPC_Idle", out var cI)) stIdle.motion = cI;
            if (clips.TryGetValue("Wizard_Quest_Talk", out var cT)) stTalk.motion = cT;
            if (clips.TryGetValue("Wizard_Give_Quest", out var cG)) stGive.motion = cG;
            if (clips.TryGetValue("Wizard_Secret_Villain_Reveal", out var cR)) stReveal.motion = cR;

            stIdle.speed = 1.0f;
            stTalk.speed = 1.0f;
            stGive.speed = 1.0f;
            stReveal.speed = 1.0f;

            AddInstant(stIdle, stTalk, 0.14f).AddCondition(AnimatorConditionMode.If, 0f, "IsTalking");
            AddInstant(stTalk, stIdle, 0.16f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsTalking");

            var tGive = sm.AddAnyStateTransition(stGive);
            tGive.hasExitTime = false; tGive.duration = 0.10f; tGive.hasFixedDuration = true; tGive.canTransitionToSelf = false;
            tGive.AddCondition(AnimatorConditionMode.If, 0f, "GiveQuest");
            AddExit(stGive, stIdle, 0.94f, 0.16f);

            var tRev = sm.AddAnyStateTransition(stReveal);
            tRev.hasExitTime = false; tRev.duration = 0.12f; tRev.hasFixedDuration = true; tRev.canTransitionToSelf = false;
            tRev.AddCondition(AnimatorConditionMode.If, 0f, "RevealVillain");
            AddExit(stReveal, stIdle, 0.96f, 0.20f);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        [MenuItem("Tools/Place Wizard NPC Beside Mage Tower")]
        public static void PlaceWizardNpcBesideMageTower()
        {
            GameObject wizardPref = AssetDatabase.LoadAssetAtPath<GameObject>(WizardPrefabPath);
            if (wizardPref == null) return;

            Transform towerTf = SoloLeveling.World.DragonBridgeColliderHelper.FindUprightObject("Hero_Mage_Tower");
            GameObject tower = towerTf != null ? towerTf.gameObject : null;
            Vector3 towerPos = tower != null ? tower.transform.position : new Vector3(60.8f, 5.55f, -22.2f);
            Vector3 towerFwd = tower != null ? Vector3.ProjectOnPlane(tower.transform.forward, Vector3.up).normalized : new Vector3(-0.787f, 0f, 0.617f);
            Vector3 towerRight = Vector3.Cross(Vector3.up, towerFwd).normalized;

            // Stand clearly beside the tower entrance on the plateau, facing the staircase arrival
            Vector3 pos = towerPos + towerFwd * 5.6f + towerRight * 2.4f;
            pos.y = SoloLeveling.World.WorldHeightField.GetHeight(pos.x, pos.z);

            GameObject stair = GameObject.Find("Hero_MageHill_Staircase");
            Vector3 lookTarget = stair != null ? stair.transform.position : (pos + towerFwd * 6f);
            Vector3 lookDir = Vector3.ProjectOnPlane(lookTarget - pos, Vector3.up).normalized;
            if (lookDir.sqrMagnitude < 0.01f) lookDir = towerFwd;

            Transform parent = tower != null ? tower.transform.parent : null;
            GameObject existing = GameObject.Find("NPC_GrandMagician");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject npc = (GameObject)PrefabUtility.InstantiatePrefab(wizardPref, parent);
            npc.name = "NPC_GrandMagician";
            npc.transform.position = pos;
            npc.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            EditorUtility.SetDirty(npc);

            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);
            }
            Debug.Log($"[CharacterClassesSetup] Placed NPC_GrandMagician beside Hero_Mage_Tower at {pos}");
        }

        private static void BuildSimplePrefab(string fbxPath, string prefabPath, string rootName, Dictionary<string, Material> mats)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return;

            GameObject root = new GameObject(rootName);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            inst.name = rootName + "_Model";
            ApplyMaterials(inst, mats);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void ApplyMaterials(GameObject root, Dictionary<string, Material> mats)
        {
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
                    if (mats.TryGetValue(clean, out Material m) && m != null)
                    {
                        shared[i] = m;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }
    }
}
