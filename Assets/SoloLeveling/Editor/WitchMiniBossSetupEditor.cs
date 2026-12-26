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
    /// Complete Unity URP Setup Pipeline for the Cabin Witch Mini-Boss & Ambush Cutscene Assets:
    ///   1. Witch_MiniBoss.fbx         (9 clips incl. Witch_Appear_FromSmoke, 4 injury stages, balanced stats)
    ///   2. Witch_FlyingHat.fbx        (5 clips, Phase 2 sentient flying hat with shared HP)
    ///   3. Witch_Hut_Door.fbx         (4 clips: Door_Open_Idle, Door_Slam_Close, Door_Locked_Idle, Door_Unlock_Open)
    ///   4. Witch_Wind_Gust.fbx        (Wind_Blast_Surge supernatural emerald-teal wind vortex)
    ///   5. Witch_Mysterious_Smoke.fbx (Smoke_Apparition_Burst parting dark smoke curtain reveal)
    /// Builds all URP materials, AnimatorControllers, Prefabs (mirrored in Resources/Prefabs/),
    /// and wires them onto Witch_Hut in StarterVillage.unity (removing any pre-spawned exterior Witch
    /// so she only materializes after the player enters the cabin!).
    /// </summary>
    [InitializeOnLoad]
    public static class WitchMiniBossSetupEditor
    {
        public const string WitchFbxPath = "Assets/SoloLeveling/Models/Exports/Witch_MiniBoss.fbx";
        public const string HatFbxPath = "Assets/SoloLeveling/Models/Exports/Witch_FlyingHat.fbx";
        public const string DoorFbxPath = "Assets/SoloLeveling/Models/Exports/Witch_Hut_Door.fbx";
        public const string WindFbxPath = "Assets/SoloLeveling/Models/Exports/Witch_Wind_Gust.fbx";
        public const string SmokeFbxPath = "Assets/SoloLeveling/Models/Exports/Witch_Mysterious_Smoke.fbx";

        public const string MatFolder = "Assets/SoloLeveling/Materials/WitchMiniBoss";
        public const string AnimFolder = "Assets/SoloLeveling/Animations";
        public const string PrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        public const string ResourcesPrefabFolder = "Assets/SoloLeveling/Resources/Prefabs";

        public const string WitchControllerPath = "Assets/SoloLeveling/Animations/WitchMiniBossAnimator.controller";
        public const string HatControllerPath = "Assets/SoloLeveling/Animations/WitchFlyingHatAnimator.controller";
        public const string DoorControllerPath = "Assets/SoloLeveling/Animations/WitchHutDoorAnimator.controller";
        public const string WindControllerPath = "Assets/SoloLeveling/Animations/WitchWindGustAnimator.controller";
        public const string SmokeControllerPath = "Assets/SoloLeveling/Animations/WitchMysteriousSmokeAnimator.controller";

        public const string WitchPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Witch_MiniBoss.prefab";
        public const string WitchResPrefabPath = "Assets/SoloLeveling/Resources/Prefabs/Witch_MiniBoss.prefab";
        public const string HatPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Witch_FlyingHat.prefab";
        public const string HatResPrefabPath = "Assets/SoloLeveling/Resources/Prefabs/Witch_FlyingHat.prefab";
        public const string DoorPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Witch_Hut_Door.prefab";
        public const string DoorResPrefabPath = "Assets/SoloLeveling/Resources/Prefabs/Witch_Hut_Door.prefab";
        public const string WindPrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Witch_Wind_Gust.prefab";
        public const string WindResPrefabPath = "Assets/SoloLeveling/Resources/Prefabs/Witch_Wind_Gust.prefab";
        public const string SmokePrefabPath = "Assets/SoloLeveling/Prefabs/Blender/Witch_Mysterious_Smoke.prefab";
        public const string SmokeResPrefabPath = "Assets/SoloLeveling/Resources/Prefabs/Witch_Mysterious_Smoke.prefab";

        public const string SceneBossName = "[MINI-BOSS] Morwenna, Vrăjitoarea Cabanei";
        private const string SetupStampKey = "WitchAmbushSetup_v4";

        static WitchMiniBossSetupEditor()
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

            if (!File.Exists(WitchFbxPath) || !File.Exists(HatFbxPath) || !File.Exists(DoorFbxPath))
                return;

            bool hasWitchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WitchResPrefabPath) != null;
            bool hasDoorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorResPrefabPath) != null;
            bool hasWindPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindResPrefabPath) != null;
            bool hasSmokePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokeResPrefabPath) != null;

            ModelImporter wImp = AssetImporter.GetAtPath(WitchFbxPath) as ModelImporter;
            bool clipsReady = wImp != null && wImp.clipAnimations != null && wImp.clipAnimations.Length >= 9;

            GameObject hutGo = GameObject.Find("Witch_Hut");
            bool ambushStamped = hutGo == null || hutGo.transform.Find(SetupStampKey) != null;

            if (!hasWitchPrefab || !hasDoorPrefab || !hasWindPrefab || !hasSmokePrefab || !clipsReady || !ambushStamped)
            {
                EnsureAllWitchAssetsConfigured();
            }

            EnsurePlacedAtWitchHutIfStarterVillage();
        }

        private struct ClipSpec
        {
            public string cleanName;
            public bool loopTime;
        }

        private static readonly ClipSpec[] WitchClips =
        {
            new ClipSpec { cleanName = "Witch_Idle",             loopTime = true  },
            new ClipSpec { cleanName = "Witch_Walk",             loopTime = true  },
            new ClipSpec { cleanName = "Witch_Cast_GreenMagic",  loopTime = false },
            new ClipSpec { cleanName = "Witch_Throw_Hat",        loopTime = false },
            new ClipSpec { cleanName = "Witch_Command_Hat",      loopTime = false },
            new ClipSpec { cleanName = "Witch_Melee_Slash",      loopTime = false },
            new ClipSpec { cleanName = "Witch_TakeHit",          loopTime = false },
            new ClipSpec { cleanName = "Witch_Death",            loopTime = false },
            new ClipSpec { cleanName = "Witch_Appear_FromSmoke", loopTime = false },
        };

        private static readonly ClipSpec[] HatClips =
        {
            new ClipSpec { cleanName = "Hat_Fly_Idle",    loopTime = true  },
            new ClipSpec { cleanName = "Hat_Spin_Attack", loopTime = true  },
            new ClipSpec { cleanName = "Hat_Swoop_Bite",  loopTime = false },
            new ClipSpec { cleanName = "Hat_TakeHit",     loopTime = false },
            new ClipSpec { cleanName = "Hat_Death",       loopTime = false },
        };

        private static readonly ClipSpec[] DoorClips =
        {
            new ClipSpec { cleanName = "Door_Open_Idle",   loopTime = true  },
            new ClipSpec { cleanName = "Door_Slam_Close",  loopTime = false },
            new ClipSpec { cleanName = "Door_Locked_Idle", loopTime = true  },
            new ClipSpec { cleanName = "Door_Unlock_Open", loopTime = false },
        };

        private static readonly ClipSpec[] WindClips =
        {
            new ClipSpec { cleanName = "Wind_Blast_Surge", loopTime = false },
        };

        private static readonly ClipSpec[] SmokeClips =
        {
            new ClipSpec { cleanName = "Smoke_Apparition_Burst", loopTime = false },
        };

        private struct MatSpec
        {
            public string name;
            public Color baseColor;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public Color emissionHdrColor;
            public bool transparent;
        }

        private static readonly MatSpec[] AllMaterialSpecs =
        {
            // Witch & Flying Hat Palette
            new MatSpec { name = "Witch_ObsidianRobe_Mat", baseColor = new Color(0.055f, 0.052f, 0.082f, 1f), metallic = 0.08f, smoothness = 0.24f },
            new MatSpec { name = "Witch_CovenPlum_Mat",    baseColor = new Color(0.220f, 0.042f, 0.115f, 1f), metallic = 0.08f, smoothness = 0.30f },
            new MatSpec { name = "Witch_SlateLeather_Mat", baseColor = new Color(0.095f, 0.090f, 0.135f, 1f), metallic = 0.16f, smoothness = 0.46f },
            new MatSpec { name = "Witch_AgedBronze_Mat",   baseColor = new Color(0.680f, 0.470f, 0.180f, 1f), metallic = 0.88f, smoothness = 0.72f },
            new MatSpec { name = "Witch_PaleSkin_Mat",     baseColor = new Color(0.600f, 0.640f, 0.580f, 1f), metallic = 0.00f, smoothness = 0.44f },
            new MatSpec { name = "Witch_SilverHair_Mat",   baseColor = new Color(0.380f, 0.405f, 0.465f, 1f), metallic = 0.00f, smoothness = 0.28f },
            new MatSpec { name = "Witch_CharredWand_Mat",  baseColor = new Color(0.110f, 0.072f, 0.054f, 1f), metallic = 0.04f, smoothness = 0.26f },
            new MatSpec { name = "Witch_SkullBone_Mat",    baseColor = new Color(0.760f, 0.710f, 0.580f, 1f), metallic = 0.04f, smoothness = 0.54f },
            new MatSpec
            {
                name = "Witch_EmeraldMagic_Mat",
                baseColor = new Color(0.12f, 0.98f, 0.36f, 1f),
                smoothness = 0.84f,
                emissive = true,
                emissionHdrColor = new Color(0.14f, 1.00f, 0.38f, 1f) * 5.8f,
            },
            new MatSpec
            {
                name = "Witch_HexViolet_Mat",
                baseColor = new Color(0.58f, 0.20f, 0.98f, 1f),
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(0.64f, 0.22f, 1.00f, 1f) * 4.5f,
            },
            new MatSpec { name = "Witch_BloodWound_Mat",   baseColor = new Color(0.460f, 0.018f, 0.024f, 1f), metallic = 0.06f, smoothness = 0.86f },
            new MatSpec { name = "Witch_RawScar_Mat",      baseColor = new Color(0.170f, 0.028f, 0.038f, 1f), metallic = 0.00f, smoothness = 0.48f },

            // Animated Cabin Door Materials
            new MatSpec { name = "Door_DarkPlank_Mat",     baseColor = new Color(0.18f, 0.12f, 0.09f, 1f), metallic = 0.00f, smoothness = 0.22f },
            new MatSpec { name = "Door_CharredOak_Mat",    baseColor = new Color(0.10f, 0.075f, 0.07f, 1f), metallic = 0.00f, smoothness = 0.18f },
            new MatSpec { name = "Door_ForgedIron_Mat",    baseColor = new Color(0.15f, 0.16f, 0.19f, 1f), metallic = 0.84f, smoothness = 0.56f },
            new MatSpec { name = "Door_AgedBronze_Mat",    baseColor = new Color(0.66f, 0.45f, 0.18f, 1f), metallic = 0.88f, smoothness = 0.70f },
            new MatSpec { name = "Door_SkullBone_Mat",     baseColor = new Color(0.76f, 0.71f, 0.58f, 1f), metallic = 0.00f, smoothness = 0.34f },
            new MatSpec
            {
                name = "Door_ArcaneSeal_Mat",
                baseColor = new Color(0.14f, 0.98f, 0.40f, 1f),
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(0.16f, 1.00f, 0.44f, 1f) * 6.2f,
            },
            new MatSpec
            {
                name = "Door_HexRune_Mat",
                baseColor = new Color(0.58f, 0.20f, 0.98f, 1f),
                smoothness = 0.80f,
                emissive = true,
                emissionHdrColor = new Color(0.64f, 0.24f, 1.00f, 1f) * 4.8f,
            },

            // Supernatural Wind Gust Materials (Translucent glowing gale ribbons!)
            new MatSpec
            {
                name = "Wind_SpectralGale_Mat",
                baseColor = new Color(0.42f, 0.98f, 0.80f, 0.58f),
                smoothness = 0.80f,
                emissive = true,
                emissionHdrColor = new Color(0.32f, 0.95f, 0.74f, 1f) * 3.4f,
                transparent = true,
            },
            new MatSpec
            {
                name = "Wind_EmeraldStreak_Mat",
                baseColor = new Color(0.16f, 1.00f, 0.46f, 0.82f),
                smoothness = 0.85f,
                emissive = true,
                emissionHdrColor = new Color(0.18f, 1.00f, 0.48f, 1f) * 5.2f,
                transparent = true,
            },
            new MatSpec
            {
                name = "Wind_HexWisp_Mat",
                baseColor = new Color(0.62f, 0.28f, 1.00f, 0.75f),
                smoothness = 0.82f,
                emissive = true,
                emissionHdrColor = new Color(0.66f, 0.30f, 1.00f, 1f) * 4.2f,
                transparent = true,
            },

            // Mysterious Smoke Apparition Materials (Wispy translucent layered fog & glowing occult swirls)
            new MatSpec
            {
                name = "Smoke_AbyssalCloud_Mat",
                baseColor = new Color(0.035f, 0.030f, 0.055f, 0.50f),
                smoothness = 0.25f,
                emissive = true,
                emissionHdrColor = new Color(0.04f, 0.03f, 0.08f, 1f) * 0.45f,
                transparent = true,
            },
            new MatSpec
            {
                name = "Smoke_CovenPlumMist_Mat",
                baseColor = new Color(0.160f, 0.048f, 0.220f, 0.46f),
                smoothness = 0.30f,
                emissive = true,
                emissionHdrColor = new Color(0.24f, 0.06f, 0.36f, 1f) * 1.15f,
                transparent = true,
            },
            new MatSpec
            {
                name = "Smoke_EmeraldOccult_Mat",
                baseColor = new Color(0.14f, 0.98f, 0.42f, 0.78f),
                smoothness = 0.78f,
                emissive = true,
                emissionHdrColor = new Color(0.16f, 1.00f, 0.46f, 1f) * 4.6f,
                transparent = true,
            },
            new MatSpec
            {
                name = "Smoke_VioletWisp_Mat",
                baseColor = new Color(0.56f, 0.20f, 0.98f, 0.72f),
                smoothness = 0.78f,
                emissive = true,
                emissionHdrColor = new Color(0.64f, 0.24f, 1.00f, 1f) * 3.8f,
                transparent = true,
            },
        };

        [MenuItem("Solo Leveling/Setup Witch Mini-Boss & Cabin Ambush")]
        public static void SetupWitchMiniBossMenu()
        {
            GameObject prefab = EnsureAllWitchAssetsConfigured();
            EnsurePlacedAtWitchHutIfStarterVillage(forceReposition: true);
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        [MenuItem("Solo Leveling/Spawn Test Witch Mini-Boss Near Player")]
        public static void SpawnTestWitchNearPlayer()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WitchPrefabPath);
            if (prefab == null) prefab = EnsureAllWitchAssetsConfigured();
            if (prefab == null) return;

            GameObject old = GameObject.Find("[MINI-BOSS] Morwenna (Test)");
            if (old != null) Undo.DestroyObjectImmediate(old);

            Vector3 spawnPos = new Vector3(0f, 0f, 8.5f);
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                spawnPos = player.transform.position + fwd.normalized * 8.5f;
            }
            spawnPos.y = WorldHeightField.GetHeight(spawnPos.x, spawnPos.z);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "[MINI-BOSS] Morwenna (Test)";
            inst.transform.position = spawnPos;

            Undo.RegisterCreatedObjectUndo(inst, "Spawn Witch Mini-Boss");
            Selection.activeGameObject = inst;
        }

        public static GameObject EnsureAllWitchAssetsConfigured()
        {
            if (!File.Exists(WitchFbxPath) || !File.Exists(HatFbxPath))
            {
                Debug.LogWarning($"[WitchMiniBossSetup] Missing FBX exports at {WitchFbxPath} or {HatFbxPath}.");
                return null;
            }

            // Re-import updated Witch_Hut.fbx (with static OpenDoor removed) if present
            if (File.Exists("Assets/SoloLeveling/Resources/LootMeshes/Witch_Hut.fbx"))
                AssetDatabase.ImportAsset("Assets/SoloLeveling/Resources/LootMeshes/Witch_Hut.fbx", ImportAssetOptions.ForceUpdate);

            EnsureFolders();
            Dictionary<string, Material> mats = BuildOrUpdateMaterials();

            // 1. Sentient Flying Hat
            ConfigureFbxImporter(HatFbxPath, mats, HatClips);
            AnimatorController hatCtrl = BuildHatAnimatorController(LoadImportedClips(HatFbxPath));
            GameObject hatPrefab = BuildFlyingHatPrefab(HatFbxPath, mats, hatCtrl);

            // 2. Cabin Witch Mini-Boss (with balanced 460 HP & Witch_Appear_FromSmoke!)
            ConfigureFbxImporter(WitchFbxPath, mats, WitchClips);
            AnimatorController witchCtrl = BuildWitchAnimatorController(LoadImportedClips(WitchFbxPath));
            GameObject witchPrefab = BuildWitchPrefab(WitchFbxPath, mats, witchCtrl, hatPrefab);

            // 3. Animated Cabin Door
            if (File.Exists(DoorFbxPath))
            {
                ConfigureFbxImporter(DoorFbxPath, mats, DoorClips);
                AnimatorController doorCtrl = BuildDoorAnimatorController(LoadImportedClips(DoorFbxPath));
                BuildSimpleAnimatedPrefab(DoorFbxPath, "Witch_Hut_Door", mats, doorCtrl, DoorPrefabPath, DoorResPrefabPath, hideChild: "Door_ArcaneSeal");
            }

            // 4. Supernatural Wind Gust Vortex
            if (File.Exists(WindFbxPath))
            {
                ConfigureFbxImporter(WindFbxPath, mats, WindClips);
                AnimatorController windCtrl = BuildSingleClipController(WindControllerPath, "Wind_Blast_Surge", LoadImportedClips(WindFbxPath));
                BuildSimpleAnimatedPrefab(WindFbxPath, "Witch_Wind_Gust", mats, windCtrl, WindPrefabPath, WindResPrefabPath);
            }

            // 5. Mysterious Apparition Smoke
            if (File.Exists(SmokeFbxPath))
            {
                ConfigureFbxImporter(SmokeFbxPath, mats, SmokeClips);
                AnimatorController smokeCtrl = BuildSingleClipController(SmokeControllerPath, "Smoke_Apparition_Burst", LoadImportedClips(SmokeFbxPath));
                BuildSimpleAnimatedPrefab(SmokeFbxPath, "Witch_Mysterious_Smoke", mats, smokeCtrl, SmokePrefabPath, SmokeResPrefabPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WitchMiniBossSetup] Configured Witch (9 clips), Flying Hat (5 clips), Cabin Door (4 clips), Wind Gust, and Mysterious Smoke.");
            return witchPrefab;
        }

        public static void EnsurePlacedAtWitchHutIfStarterVillage(bool forceReposition = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
                return;

            bool sceneChanged = false;

            // Remove any pre-spawned standing exterior Witch so she ONLY appears out of the smoke after entering her cabin!
            GameObject preSpawnedWitch = GameObject.Find(SceneBossName);
            if (preSpawnedWitch != null)
            {
                UnityEngine.Object.DestroyImmediate(preSpawnedWitch);
                sceneChanged = true;
            }

            // Wire animated door, wind, smoke & witch prefabs directly onto Witch_Hut in the scene!
            GameObject hutGo = GameObject.Find("Witch_Hut");
            if (hutGo != null)
            {
                WitchHut hut = hutGo.GetComponent<WitchHut>();
                if (hut != null)
                {
                    bool needsSetup = forceReposition || hutGo.transform.Find(SetupStampKey) == null;
                    if (needsSetup)
                    {
                        hut.animatedDoorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorResPrefabPath);
                        hut.windGustPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindResPrefabPath);
                        hut.mysteriousSmokePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokeResPrefabPath);
                        hut.witchMiniBossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WitchResPrefabPath);

                        Material barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Zone1_StormHills/CharredLightningBarkMat.mat");
                        Material basaltMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Zone1_StormHills/StormBasaltSpireMat.mat");
                        Texture2D woodTex = barkMat != null ? barkMat.GetTexture("_BaseMap") as Texture2D : null;
                        Texture2D stoneTex = basaltMat != null ? basaltMat.GetTexture("_BaseMap") as Texture2D : null;
                        Texture2D stoneNrm = basaltMat != null ? basaltMat.GetTexture("_BumpMap") as Texture2D : null;

                        Transform oldDoor = hutGo.transform.Find("CabinAnimatedDoor");
                        if (oldDoor != null) UnityEngine.Object.DestroyImmediate(oldDoor.gameObject);

                        hut.InitializeInEditor(woodTex, stoneTex, stoneNrm);

                        if (hutGo.transform.Find(SetupStampKey) == null)
                        {
                            var stamp = new GameObject(SetupStampKey);
                            stamp.transform.SetParent(hutGo.transform, false);
                        }

                        EditorUtility.SetDirty(hut);
                        EditorUtility.SetDirty(hutGo);
                        sceneChanged = true;
                    }
                }
            }

            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "WitchMiniBoss");
            if (!AssetDatabase.IsValidFolder(AnimFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Animations");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "Blender");
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Resources"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Resources");
            if (!AssetDatabase.IsValidFolder(ResourcesPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Resources", "Prefabs");
        }

        private static Dictionary<string, Material> BuildOrUpdateMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D clothNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/FabricWeave_Normal.png");
            Material barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Zone1_StormHills/CharredLightningBarkMat.mat");
            Texture2D woodTex = barkMat != null ? barkMat.GetTexture("_BaseMap") as Texture2D : null;

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (MatSpec spec in AllMaterialSpecs)
            {
                string matPath = $"{MatFolder}/{spec.name}.mat";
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

                if (spec.transparent)
                {
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided wind ribbons & smoke!
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = 3000;
                }
                else
                {
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.renderQueue = -1;
                }

                if (woodTex != null && (spec.name.Contains("Plank") || spec.name.Contains("Oak")))
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", woodTex);
                }

                if (clothNormal != null &&
                    (spec.name.Contains("Robe") || spec.name.Contains("Plum") || spec.name.Contains("Leather")))
                {
                    if (mat.HasProperty("_BumpMap"))
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", clothNormal);
                        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.35f);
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

        private static void ConfigureFbxImporter(string fbxPath, Dictionary<string, Material> mats, ClipSpec[] requiredClips)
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
            foreach (ClipSpec spec in requiredClips)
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

        private static AnimatorController BuildWitchAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateOrResetController(WitchControllerPath);

            controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("CastGreenMagic", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ThrowHat", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("CommandHat", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("MeleeSlash", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AppearFromSmoke", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Witch_Idle", new Vector3(260f, 120f, 0f));
            AnimatorState stWalk = sm.AddState("Witch_Walk", new Vector3(540f, 120f, 0f));
            AnimatorState stGreen = sm.AddState("Witch_Cast_GreenMagic", new Vector3(260f, 250f, 0f));
            AnimatorState stThrow = sm.AddState("Witch_Throw_Hat", new Vector3(520f, 250f, 0f));
            AnimatorState stCmd = sm.AddState("Witch_Command_Hat", new Vector3(520f, 330f, 0f));
            AnimatorState stMelee = sm.AddState("Witch_Melee_Slash", new Vector3(260f, 330f, 0f));
            AnimatorState stAppear = sm.AddState("Witch_Appear_FromSmoke", new Vector3(30f, 220f, 0f));
            AnimatorState stHit = sm.AddState("Witch_TakeHit", new Vector3(260f, -10f, 0f));
            AnimatorState stDeath = sm.AddState("Witch_Death", new Vector3(40f, -90f, 0f));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Witch_Idle", out var cIdle)) stIdle.motion = cIdle;
            if (clips.TryGetValue("Witch_Walk", out var cWalk)) stWalk.motion = cWalk;
            if (clips.TryGetValue("Witch_Cast_GreenMagic", out var cGreen)) stGreen.motion = cGreen;
            if (clips.TryGetValue("Witch_Throw_Hat", out var cThrow)) stThrow.motion = cThrow;
            if (clips.TryGetValue("Witch_Command_Hat", out var cCmd)) stCmd.motion = cCmd;
            if (clips.TryGetValue("Witch_Melee_Slash", out var cMelee)) stMelee.motion = cMelee;
            if (clips.TryGetValue("Witch_Appear_FromSmoke", out var cApp)) stAppear.motion = cApp;
            if (clips.TryGetValue("Witch_TakeHit", out var cHit)) stHit.motion = cHit;
            if (clips.TryGetValue("Witch_Death", out var cDeath)) stDeath.motion = cDeath;

            AddInstantTransition(stIdle, stWalk, 0.14f).AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");
            AddInstantTransition(stWalk, stIdle, 0.16f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");

            AddAnyStateTrigger(sm, stAppear, "AppearFromSmoke", 0.04f);
            AddExitToState(stAppear, stIdle, 0.94f, 0.14f);

            AddAnyStateTrigger(sm, stGreen, "CastGreenMagic", 0.06f);
            AddExitToState(stGreen, stIdle, 0.90f, 0.12f);

            AddAnyStateTrigger(sm, stThrow, "ThrowHat", 0.05f);
            AddExitToState(stThrow, stIdle, 0.92f, 0.12f);

            AddAnyStateTrigger(sm, stCmd, "CommandHat", 0.06f);
            AddExitToState(stCmd, stIdle, 0.90f, 0.12f);

            AddAnyStateTrigger(sm, stMelee, "MeleeSlash", 0.05f);
            AddExitToState(stMelee, stIdle, 0.90f, 0.10f);

            AddAnyStateTrigger(sm, stHit, "TakeHit", 0.05f);
            AddExitToState(stHit, stIdle, 0.85f, 0.10f);

            AddAnyStateTrigger(sm, stDeath, "Death", 0.08f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorController BuildHatAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateOrResetController(HatControllerPath);

            controller.AddParameter("IsSpinning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("SwoopBite", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Hat_Fly_Idle", new Vector3(260f, 120f, 0f));
            AnimatorState stSpin = sm.AddState("Hat_Spin_Attack", new Vector3(520f, 120f, 0f));
            AnimatorState stBite = sm.AddState("Hat_Swoop_Bite", new Vector3(260f, 250f, 0f));
            AnimatorState stHit = sm.AddState("Hat_TakeHit", new Vector3(260f, 0f, 0f));
            AnimatorState stDeath = sm.AddState("Hat_Death", new Vector3(40f, -80f, 0f));

            sm.defaultState = stIdle;

            if (clips.TryGetValue("Hat_Fly_Idle", out var cIdle)) stIdle.motion = cIdle;
            if (clips.TryGetValue("Hat_Spin_Attack", out var cSpin)) stSpin.motion = cSpin;
            if (clips.TryGetValue("Hat_Swoop_Bite", out var cBite)) stBite.motion = cBite;
            if (clips.TryGetValue("Hat_TakeHit", out var cHit)) stHit.motion = cHit;
            if (clips.TryGetValue("Hat_Death", out var cDeath)) stDeath.motion = cDeath;

            AddInstantTransition(stIdle, stSpin, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "IsSpinning");
            AddInstantTransition(stSpin, stIdle, 0.10f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSpinning");

            AddAnyStateTrigger(sm, stBite, "SwoopBite", 0.05f);
            AddExitToState(stBite, stIdle, 0.90f, 0.10f);

            AddAnyStateTrigger(sm, stHit, "TakeHit", 0.04f);
            AddExitToState(stHit, stIdle, 0.85f, 0.08f);

            AddAnyStateTrigger(sm, stDeath, "Death", 0.06f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorController BuildDoorAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateOrResetController(DoorControllerPath);

            controller.AddParameter("IsLocked", AnimatorControllerParameterType.Bool);
            controller.AddParameter("SlamClose", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("UnlockOpen", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stOpen = sm.AddState("Door_Open_Idle", new Vector3(260f, 120f, 0f));
            AnimatorState stSlam = sm.AddState("Door_Slam_Close", new Vector3(500f, 40f, 0f));
            AnimatorState stLocked = sm.AddState("Door_Locked_Idle", new Vector3(540f, 180f, 0f));
            AnimatorState stUnlock = sm.AddState("Door_Unlock_Open", new Vector3(280f, 260f, 0f));

            sm.defaultState = stOpen;

            if (clips.TryGetValue("Door_Open_Idle", out var cOpen)) stOpen.motion = cOpen;
            if (clips.TryGetValue("Door_Slam_Close", out var cSlam)) stSlam.motion = cSlam;
            if (clips.TryGetValue("Door_Locked_Idle", out var cLocked)) stLocked.motion = cLocked;
            if (clips.TryGetValue("Door_Unlock_Open", out var cUnlock)) stUnlock.motion = cUnlock;

            AddAnyStateTrigger(sm, stSlam, "SlamClose", 0.03f);
            AddExitToState(stSlam, stLocked, 0.96f, 0.06f);

            AddAnyStateTrigger(sm, stUnlock, "UnlockOpen", 0.05f);
            AddExitToState(stUnlock, stOpen, 0.95f, 0.08f);

            AddInstantTransition(stOpen, stLocked, 0.10f).AddCondition(AnimatorConditionMode.If, 0f, "IsLocked");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorController BuildSingleClipController(string path, string clipName, Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = CreateOrResetController(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState st = sm.AddState(clipName, new Vector3(280f, 120f, 0f));
            sm.defaultState = st;
            if (clips.TryGetValue(clipName, out var clip))
                st.motion = clip;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorController CreateOrResetController(string path)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }
            else
            {
                while (controller.layers.Length > 0) controller.RemoveLayer(0);
                for (int i = controller.parameters.Length - 1; i >= 0; i--) controller.RemoveParameter(i);
                controller.AddLayer("Base Layer");
            }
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

        private static GameObject BuildSimpleAnimatedPrefab(
            string fbxPath,
            string prefabName,
            Dictionary<string, Material> mats,
            AnimatorController controller,
            string outPathA,
            string outPathB,
            string hideChild = null)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = prefabName;

            Animator anim = instance.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            RemapRendererMaterials(instance, mats);

            if (!string.IsNullOrEmpty(hideChild))
                SetChildActive(instance.transform, hideChild, false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, outPathA);
            PrefabUtility.SaveAsPrefabAsset(instance, outPathB);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static GameObject BuildFlyingHatPrefab(string fbxPath, Dictionary<string, Material> mats, AnimatorController controller)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "Witch_FlyingHat";

            Animator anim = instance.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            RemapRendererMaterials(instance, mats);

            SphereCollider col = instance.GetComponent<SphereCollider>();
            if (col == null) col = instance.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.22f, 0f);
            col.radius = 0.62f;

            if (instance.GetComponent<WitchFlyingHatMinion>() == null)
                instance.AddComponent<WitchFlyingHatMinion>();

            SetChildActive(instance.transform, "FlyingHat_Stage3_Torn", false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, HatPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(instance, HatResPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static GameObject BuildWitchPrefab(
            string fbxPath,
            Dictionary<string, Material> mats,
            AnimatorController controller,
            GameObject hatPrefab)
        {
            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxRoot == null) return null;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "Witch_MiniBoss";

            Animator anim = instance.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            RemapRendererMaterials(instance, mats);

            CapsuleCollider col = instance.GetComponent<CapsuleCollider>();
            if (col == null) col = instance.AddComponent<CapsuleCollider>();
            col.direction = 1;
            col.center = new Vector3(0f, 1.05f, 0f);
            col.radius = 0.52f;
            col.height = 2.15f;

            BoarHealthAndXP health = instance.GetComponent<BoarHealthAndXP>();
            if (health == null) health = instance.AddComponent<BoarHealthAndXP>();
            health.isBoss = true;
            health.boarDisplayName = "Morwenna, Vrăjitoarea Cabanei";
            health.rankLabel = "[LV.5 · MINI-BOSS CABANĂ]";
            health.maxHealth = 460f;
            health.currentHealth = 460f;
            health.stage1WoundThreshold = 0.75f;
            health.stage2WoundThreshold = 0.50f;
            health.totalXpReward = 480;
            health.xpOrbCount = 24;
            health.burstRadius = 2.15f;
            health.dissolveDelay = 2.10f;
            health.essenceReward = 220;
            health.xpOrbColor = new Color(0.20f, 0.96f, 0.48f, 1f);
            health.animator = anim;

            WitchMiniBossEnemy ai = instance.GetComponent<WitchMiniBossEnemy>();
            if (ai == null) ai = instance.AddComponent<WitchMiniBossEnemy>();
            ai.bossMaxHealth = 460f;
            ai.greenMagicDamage = 16.5f;
            ai.flyingHatDamage = 13.5f;
            ai.meleeWandDamage = 15.0f;
            ai.bossXpReward = 480;
            ai.bossEssenceReward = 220;
            ai.flyingHatPrefab = hatPrefab;

            SetChildActive(instance.transform, "Witch_Stage1_TornRobes", false);
            SetChildActive(instance.transform, "Witch_Stage2_UnboundHairAndCracks", false);
            SetChildActive(instance.transform, "Witch_Stage3_HexBurnedFrenzy", false);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, WitchPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(instance, WitchResPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static void RemapRendererMaterials(GameObject root, Dictionary<string, Material> mats)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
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
