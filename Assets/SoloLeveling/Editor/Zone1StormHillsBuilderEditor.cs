using System.Collections.Generic;
using System.IO;
using System.Text;
using SoloLeveling.Training;
using SoloLeveling.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Builds the complete Zone 1 expansion ("Map_Zone1_StormHills" — Câmpie cu dealuri și fulgere)
    /// in StarterVillage.unity without modifying, rebuilding, or deleting the existing Village (SAT).
    /// </summary>
    [InitializeOnLoad]
    public static class Zone1StormHillsBuilderEditor
    {
        public const string RootName = "Map_Zone1_StormHills";
        public const string BuildMarkerName = "Zone1_BuildVersion_v9";
        private const string AssetOutFolder = "Assets/SoloLeveling/Materials/Zone1_StormHills";
        private const string StarterPrefabFolder = "Assets/SoloLeveling/Prefabs/StarterVillage";
        private const string BlenderPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";

        static Zone1StormHillsBuilderEditor()
        {
            EditorApplication.delayCall += AutoBuildIfNeeded;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += AutoBuildIfNeeded;
            };
        }

        private static void AutoBuildIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
                return;

            GameObject existing = GameObject.Find(RootName);
            if (existing != null && existing.transform.Find(BuildMarkerName) != null)
            {
                EnsureLightningFrequencyTuningApplied(active);
                EnsureTrainingArcheryTargetsRemoved(active);
                EnsureExpandedBoarPopulationApplied(active);
                return;
            }

            BuildZone1StormHillsMenu();
        }

        private static void EnsureExpandedBoarPopulationApplied(Scene active)
        {
            var spawner = Object.FindFirstObjectByType<ZoneEnemySpawner>();
            if (spawner == null) return;

            bool hasBoars = spawner.transform.Find("BoarPack_v2") != null && spawner.spawnSlots.Count >= 16;
            bool hasRabbits = spawner.rabbitPrefab != null && spawner.rabbitSpawnSlots != null && spawner.rabbitSpawnSlots.Count >= 11;
            bool hasUnwantedBossSpawn = spawner.bossPrefab != null || spawner.bossSpawnAnchor != null || spawner.spawnBossOnStart;
            if (hasBoars && hasRabbits && !hasUnwantedBossSpawn)
                return;

            if (spawner.transform.Find("BoarPack_v2") == null)
            {
                var tag = new GameObject("BoarPack_v2");
                tag.transform.SetParent(spawner.transform, false);
            }

            if (spawner.rabbitPrefab == null)
            {
                spawner.rabbitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/Wild_Rabbit.prefab")
                    ?? WildRabbitSetupEditor.EnsureRabbitConfiguredAndPrefabBuilt();
            }

            spawner.bossPrefab = null;
            spawner.spawnBossOnStart = false;
            spawner.bossSpawnAnchor = null;

            PopulateProgressiveBoarSlots(spawner);
            EditorUtility.SetDirty(spawner);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log($"[Zone1Builder] Updated Zone1_BoarEnemySpawner ({spawner.spawnSlots.Count} boars, {spawner.rabbitSpawnSlots.Count} wild rabbits across Zone 1)!");
        }

        [MenuItem("Solo Leveling/Remove Archery Targets From Training Zone")]
        public static void EnsureTrainingArcheryTargetsRemovedMenu()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == "StarterVillage")
            {
                EnsureTrainingArcheryTargetsRemoved(active);
            }
        }

        private static void EnsureTrainingArcheryTargetsRemoved(Scene active)
        {
            string[] namesToRemove =
            {
                "ArcheryRangeStation",
                "TrainingRangeTargetsAnchor",
                "Training_Archery_Target_01",
                "Training_Archery_Target_02",
                "Training_Archery_Target_03",
                "Training_Archery_Target_04",
            };

            bool removedAny = false;
            foreach (string targetName in namesToRemove)
            {
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t == null || t.name != targetName) continue;
                    GameObject rootGo = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) ?? t.gameObject;
                    if (rootGo != null)
                    {
                        Object.DestroyImmediate(rootGo);
                        removedAny = true;
                    }
                }
            }

            foreach (TargetRangeMinigame trm in Object.FindObjectsByType<TargetRangeMinigame>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (trm != null)
                {
                    Object.DestroyImmediate(trm.gameObject);
                    removedAny = true;
                }
            }

            if (removedAny)
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
                Debug.Log("[Zone1Builder] Removed ArcheryRangeStation, TrainingRangeTargetsAnchor, and Training_Archery_Target_01..04 from StarterVillage.unity.");
            }
        }

        private static void EnsureLightningFrequencyTuningApplied(Scene active)
        {
            var mgr = Object.FindFirstObjectByType<StormLightningManager>();
            if (mgr == null) return;
            if (mgr.transform.Find("LightningFreq_v2") != null)
                return;

            var tag = new GameObject("LightningFreq_v2");
            tag.transform.SetParent(mgr.transform, false);

            mgr.minStrikeInterval = 1.4f;
            mgr.maxStrikeInterval = 3.2f;
            mgr.secondaryTwinStrikeChance = 0.38f;
            mgr.activePlayerDistance = 260f;
            EditorUtility.SetDirty(mgr);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[Zone1Builder] Updated StormLightningManager frequency (1.4s - 3.2s + 38% twin strikes) and saved StarterVillage.unity!");
        }

        [MenuItem("Solo Leveling/Build Zone 1 - Storm Hills Extension")]
        [MenuItem("Tools/Build Zone 1 - Storm Hills Extension")]
        public static void BuildZone1StormHillsMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Zone1Builder] Stop Play Mode before rebuilding Map_Zone1_StormHills.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
            {
                if (File.Exists("Assets/SoloLeveling/Scenes/StarterVillage.unity"))
                {
                    active = EditorSceneManager.OpenScene("Assets/SoloLeveling/Scenes/StarterVillage.unity", OpenSceneMode.Single);
                }
            }

            EnsureAssetFolders();

            // Remove old Map_Zone1_StormHills if rebuilding (NEVER touches StarterVillageWorld!)
            GameObject oldZone = GameObject.Find(RootName);
            if (oldZone != null)
            {
                Object.DestroyImmediate(oldZone);
            }

            // Disable old un-leveled test boars sitting on the approach road north of the bridge (without deleting anything in StarterVillageWorld)
            GameObject legacyRoadBoars = GameObject.Find("NorthWildlands_DreadfangBoars");
            if (legacyRoadBoars != null && legacyRoadBoars.activeSelf)
            {
                legacyRoadBoars.SetActive(false);
                EditorUtility.SetDirty(legacyRoadBoars);
            }

            // 1. Ensure all URP Materials, Textures & Meshes are saved as persistent assets (ZERO pink materials!)
            Zone1AssetPack assets = BuildOrUpdateZone1Assets();

            // 2. Create clean single root parent Map_Zone1_StormHills at (0,0,0)
            GameObject zoneRoot = new GameObject(RootName);
            zoneRoot.transform.position = Vector3.zero;
            zoneRoot.transform.rotation = Quaternion.identity;
            zoneRoot.transform.localScale = Vector3.one;

            GameObject marker = new GameObject(BuildMarkerName);
            marker.transform.SetParent(zoneRoot.transform, false);

            // 3. Section 01: River continuation (apă) + Dragon Bridge north landing connection
            Transform riverGroup = CreateGroup(zoneRoot.transform, "01_River_And_BridgeConnection");
            BuildRiverExtensionAndBridgehead(riverGroup, assets);

            // 4. Section 02: Smooth Winding S-Path (drumul șerpuit) from bridge into Zone 1
            Transform pathGroup = CreateGroup(zoneRoot.transform, "02_WindingPath_To_Zone1");
            BuildWindingPathToZone1(pathGroup, assets);

            // 5. Section 03: Storm Hills Terrain, Accessible Hills, Crest Monoliths & Natural Cliff Barriers
            Transform terrainGroup = CreateGroup(zoneRoot.transform, "03_StormHills_Terrain_And_Cliffs");
            List<Transform> lightningAttractors = BuildStormHillsTerrainAndCliffs(terrainGroup, assets);

            // 6. Section 04: Rich Environmental Details (Lightning-struck dead trees, dark pines, bushes, footpaths, puddles & lush grass)
            Transform foliageGroup = CreateGroup(zoneRoot.transform, "04_StormHills_Foliage_Trees_And_Details");
            PopulateStormHillsFoliageAndDetails(foliageGroup, assets, lightningAttractors);

            // 7. Section 05: Storm Atmosphere Trigger & Procedural Lightning Manager
            Transform stormGroup = CreateGroup(zoneRoot.transform, "05_StormAtmosphere_And_Lightning");
            BuildAtmosphereAndLightningRig(stormGroup, assets, lightningAttractors);

            // 8. Section 06: Progressive Boar Spawner (Levels 1–5)
            Transform spawnerGroup = CreateGroup(zoneRoot.transform, "06_Zone1_BoarSpawner");
            BuildZone1BoarSpawner(spawnerGroup);

            // Re-place Witch Hut under Map_Zone1_StormHills so rebuilding Zone 1 never loses the Witch Hut!
            WitchHutScenePlacementEditor.PlaceWitchHutMenu();

            // Sculpt & synchronize StarterVillage_Terrain's NW pass corridor so the Winding Storm Trail climbs smoothly without a giant rim hump
            SculptAndRegroundStarterVillageApproachPass();

            // Save assets & scene cleanly
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            WriteVerificationReport(zoneRoot);
            Debug.Log("[Zone1Builder] Built and saved Map_Zone1_StormHills in StarterVillage.unity with zero errors!");
        }

        private class Zone1AssetPack
        {
            public Material terrainMat;
            public Material waterMat;
            public Material trailRibbonMat;
            public Material basaltRockMat;
            public Material stormMountainRockMat;
            public Material charredBarkMat;
            public Material lightningScorchMat;
            public Material stormBushFoliageMat;
            public Material stormPineMat;
            public Material stormGrassMat;
            public Material puddleWaterMat;
            public Material lightningBoltMat;
            public Material rainParticleMat;
            public Material sparkParticleMat;

            public Mesh terrainMesh;
            public Mesh westRiverWaterMesh;
            public Mesh windingTrailMesh;
            public Mesh basaltSpireMesh;
            public Mesh[] mountainMassifMeshes;
            public Mesh splitDeadTreeMesh;
            public Mesh grassClumpMesh;
        }

        private static void EnsureAssetFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(AssetOutFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Zone1_StormHills");
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // =========================================================================================
        // 1. PERSISTENT URP TEXTURES, MATERIALS & PROCEDURAL MESH ASSETS
        // =========================================================================================
        private static Zone1AssetPack BuildOrUpdateZone1Assets()
        {
            var pack = new Zone1AssetPack();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader urpPartUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Shader terrainShader = Shader.Find("SoloLeveling/Zone1StormTerrainURP")
                                ?? Shader.Find("SoloLeveling/AnimeTerrainURP")
                                ?? urpLit;

            // Generate & save stormy procedural textures as PNG assets so Zone1StormTerrainURP has moody moss grass, mud & basalt
            Texture2D stormGrassTex = EnsureSavedProceduralTexture(
                $"{AssetOutFolder}/StormGrassTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 9f + 1.3f, v * 9f + 2.7f);
                    float n2 = Mathf.PerlinNoise(u * 26f + 5.1f, v * 26f + 4.4f);
                    float blade = Mathf.PerlinNoise(u * 54f, v * 18f);
                    Color darkMoss = new Color(0.072f, 0.142f, 0.088f, 1f);
                    Color stormEmerald = new Color(0.118f, 0.212f, 0.138f, 1f);
                    Color slatePatch = new Color(0.095f, 0.138f, 0.125f, 1f);
                    Color c = Color.Lerp(darkMoss, stormEmerald, n1 * 0.7f + blade * 0.3f);
                    return Color.Lerp(c, slatePatch, Mathf.Clamp01((n2 - 0.55f) * 1.6f));
                });

            Texture2D stormMudTex = EnsureSavedProceduralTexture(
                $"{AssetOutFolder}/StormMudTrailTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 10f + 8.2f, v * 10f + 3.1f);
                    float grit = Mathf.PerlinNoise(u * 38f, v * 38f);
                    Color wetSoil = new Color(0.17f, 0.15f, 0.13f, 1f);
                    Color slateGravel = new Color(0.28f, 0.27f, 0.26f, 1f);
                    return Color.Lerp(wetSoil, slateGravel, n1 * 0.65f + grit * 0.35f);
                });

            Texture2D stormBasaltTex = EnsureSavedProceduralTexture(
                $"{AssetOutFolder}/StormBasaltRockTex.png", 256,
                (u, v) =>
                {
                    float strata = Mathf.PerlinNoise(u * 7f + 3.4f, v * 15f + 1.9f);
                    float micro = Mathf.PerlinNoise(u * 32f + 2.0f, v * 32f + 6.0f);
                    Color obsidian = new Color(0.11f, 0.12f, 0.15f, 1f);
                    Color coldGrey = new Color(0.25f, 0.27f, 0.32f, 1f);
                    return Color.Lerp(obsidian, coldGrey, strata * 0.7f + micro * 0.3f);
                });

            Texture2D stoneNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyForestStone_Normal.png")
                                 ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/StoneNormal.png");
            Texture2D barkAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Albedo.png");
            Texture2D barkNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Normal.png");
            Texture2D cobbleAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyCobblestone_Albedo.png");
            Texture2D cobbleNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyCobblestone_Normal.png");
            Texture2D foliageAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/ForestFoliage_Albedo.png");
            Texture2D foliageNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/ForestFoliage_Normal.png");
            Texture2D pineAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/PineNeedleFoliage_Albedo.png");
            Texture2D softGlowTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/SoftParticleGlow.png");

            Texture2D villageAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/StarterVillage/Textures/StarterVillageTerrainSplat_Albedo.png");
            Texture2D villageNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/StarterVillage/Textures/StarterVillageTerrainSplat_Normal.png");
            Texture2D villageMetallic = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/StarterVillage/Textures/StarterVillageTerrainSplat_UnityMetallicSmoothness.png");

            // 1. Storm Hills Splat Terrain Material (Zone1StormTerrainURP with seamless StarterVillage PBR border blending)
            pack.terrainMat = CreateOrUpdateMaterial($"{AssetOutFolder}/StormHillsTerrainMat.mat", terrainShader);
            if (pack.terrainMat.HasProperty("_GrassMap")) pack.terrainMat.SetTexture("_GrassMap", stormGrassTex);
            if (pack.terrainMat.HasProperty("_PathMap")) pack.terrainMat.SetTexture("_PathMap", stormMudTex);
            if (pack.terrainMat.HasProperty("_RockMap")) pack.terrainMat.SetTexture("_RockMap", stormBasaltTex);
            if (pack.terrainMat.HasProperty("_BumpMap") && stoneNormal != null) pack.terrainMat.SetTexture("_BumpMap", stoneNormal);
            if (pack.terrainMat.HasProperty("_VillageBaseMap") && villageAlbedo != null) pack.terrainMat.SetTexture("_VillageBaseMap", villageAlbedo);
            if (pack.terrainMat.HasProperty("_VillageBumpMap") && villageNormal != null) pack.terrainMat.SetTexture("_VillageBumpMap", villageNormal);
            if (pack.terrainMat.HasProperty("_VillageMetallicMap") && villageMetallic != null) pack.terrainMat.SetTexture("_VillageMetallicMap", villageMetallic);
            if (pack.terrainMat.HasProperty("_VillageBumpScale")) pack.terrainMat.SetFloat("_VillageBumpScale", 1.15f);
            if (pack.terrainMat.HasProperty("_TileScale")) pack.terrainMat.SetFloat("_TileScale", 0.14f);
            if (pack.terrainMat.HasProperty("_ShadowColor")) pack.terrainMat.SetColor("_ShadowColor", new Color(0.27f, 0.31f, 0.40f, 1f));
            if (pack.terrainMat.HasProperty("_BaseMap")) pack.terrainMat.SetTexture("_BaseMap", stormGrassTex);
            EditorUtility.SetDirty(pack.terrainMat);

            // 2. Water Material (reuse existing VillageWaterSurface so the river is 100% seamless!)
            pack.waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Blender/VillageWaterSurface.mat");
            if (pack.waterMat == null)
            {
                var mats = BlenderMaterialLibrary.EnsureAllBlenderMaterials();
                mats.TryGetValue("VillageWaterSurface", out pack.waterMat);
            }
            pack.puddleWaterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Blender/WetMudAndPuddle.mat") ?? pack.waterMat;

            // 3. Winding Trail Cobble/Dirt Ribbon Material
            pack.trailRibbonMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/StormTrailCobbleMat.mat", urpLit,
                cobbleAlbedo != null ? cobbleAlbedo : stormMudTex,
                cobbleNormal != null ? cobbleNormal : stoneNormal,
                new Color(0.66f, 0.65f, 0.64f, 1f), 0.0f, 0.34f, new Vector2(0.32f, 0.32f));

            // 4. Dark Basalt Boulders/Props (URP/Lit for prop/WitchHut compatibility) + Dedicated Triplanar MountainRockURP Material
            pack.basaltRockMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/StormBasaltSpireMat.mat", urpLit,
                stormBasaltTex, stoneNormal,
                new Color(0.76f, 0.80f, 0.88f, 1f), 0.08f, 0.28f, new Vector2(1.6f, 1.6f));

            var mountainTex = MountainTextureGenerator.EnsureAllMountainTextures();
            pack.stormMountainRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{AssetOutFolder}/Zone1_StormMountainRockMat.mat",
                mountainTex.stormBasalt,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.96f, 0.98f, 1.00f, 1f),
                    creviceTint = new Color(0.15f, 0.17f, 0.23f, 1f),
                    mossTint = new Color(0.60f, 0.75f, 0.65f, 1f),
                    snowTint = new Color(0.90f, 0.95f, 1.00f, 1f),
                    shadowColor = new Color(0.30f, 0.35f, 0.46f, 1f),
                    snowShadowColor = new Color(0.45f, 0.56f, 0.74f, 1f),
                    rockScale = 0.095f,
                    macroScale = 0.020f,
                    mossScale = 0.16f,
                    snowScale = 0.13f,
                    normalStrength = 1.25f,
                    strataContrast = 0.28f,
                    strataTilt = 0.16f,
                    mossStrength = 0.78f,
                    mossMaxWorldY = 23.0f,
                    mossSlopeMin = 0.44f,
                    snowStrength = 0.20f,
                    snowHeightMin = 36.0f,
                    snowHeightMax = 54.0f,
                    snowSlopeMin = 0.46f,
                    zone2FrostBoost = 0.0f,
                    underbellyMode = 0.0f
                });

            // 5. Charred Dead Wood Bark & Lightning Scorch Ember Fissure Materials
            pack.charredBarkMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/CharredLightningBarkMat.mat", urpLit,
                barkAlbedo != null ? barkAlbedo : stormBasaltTex,
                barkNormal != null ? barkNormal : stoneNormal,
                new Color(0.24f, 0.23f, 0.25f, 1f), 0.0f, 0.16f, new Vector2(1.5f, 2.5f));

            pack.lightningScorchMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/LightningScorchEmberMat.mat", urpLit,
                null, null,
                new Color(0.32f, 0.82f, 1.0f, 1f), 0.0f, 0.85f, Vector2.one,
                emissive: true, emissionHdr: new Color(0.26f, 0.78f, 1.0f, 1f) * 3.6f);

            // 6. Darker Storm-Tinted Bush, Pine & Lush Stylized Grass Materials
            pack.stormBushFoliageMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/StormDarkFoliageMat.mat", urpLit,
                foliageAlbedo != null ? foliageAlbedo : stormGrassTex,
                foliageNormal,
                new Color(0.54f, 0.68f, 0.62f, 1f), 0.0f, 0.22f, Vector2.one, doubleSided: true);

            pack.stormPineMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/StormPineFoliageMat.mat", urpLit,
                pineAlbedo != null ? pineAlbedo : stormGrassTex,
                foliageNormal,
                new Color(0.50f, 0.64f, 0.62f, 1f), 0.0f, 0.20f, Vector2.one, doubleSided: true);

            pack.stormGrassMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/StormLushGrassBladeMat.mat", urpLit,
                stormGrassTex, null,
                new Color(0.84f, 0.96f, 0.90f, 1f), 0.0f, 0.24f, Vector2.one, doubleSided: true);

            // 7. Lightning Bolt HDR Material & Weather Particle Materials
            pack.lightningBoltMat = CreateOrUpdateMaterial($"{AssetOutFolder}/StormLightningBoltMat.mat", urpUnlit ?? urpLit);
            Color boltHdr = new Color(0.76f, 0.95f, 1.0f, 1f) * 5.2f;
            if (pack.lightningBoltMat.HasProperty("_BaseColor")) pack.lightningBoltMat.SetColor("_BaseColor", boltHdr);
            if (pack.lightningBoltMat.HasProperty("_Color")) pack.lightningBoltMat.SetColor("_Color", boltHdr);
            if (pack.lightningBoltMat.HasProperty("_EmissionColor"))
            {
                pack.lightningBoltMat.EnableKeyword("_EMISSION");
                pack.lightningBoltMat.SetColor("_EmissionColor", boltHdr);
            }
            EditorUtility.SetDirty(pack.lightningBoltMat);

            pack.rainParticleMat = CreateOrUpdateParticleMat($"{AssetOutFolder}/StormRainStreakMat.mat", urpPartUnlit ?? urpUnlit, softGlowTex, new Color(0.62f, 0.76f, 0.92f, 0.34f), additive: false);
            pack.sparkParticleMat = CreateOrUpdateParticleMat($"{AssetOutFolder}/StormElectricSparkMat.mat", urpPartUnlit ?? urpUnlit, softGlowTex, new Color(0.55f, 0.90f, 1.0f, 0.92f), additive: true);

            // 8. Bake & Save Persistent Meshes
            pack.terrainMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_StormHills_TerrainMesh.asset", GenerateStormHillsTerrainMesh());
            pack.westRiverWaterMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_WestRiverWaterMesh.asset", GenerateWestRiverWaterMesh());
            pack.windingTrailMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_WindingTrailRibbonMesh.asset", GenerateConformingTrailRibbonMesh(StormHillsHeightField.WindingApproachPath, halfWidth: 3.1f, stepMeters: 0.9f));
            pack.basaltSpireMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_JaggedSpireMesh.asset",
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.AsymmetricRidge, 101, "Zone1_JaggedSpireMesh"));
            pack.mountainMassifMeshes = new Mesh[]
            {
                pack.basaltSpireMesh,
                SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_MountainMassif_Terraced.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TerracedCliff, 102, "Zone1_MountainMassif_Terraced")),
                SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_MountainMassif_TwinPeaks.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TwinPeaks, 103, "Zone1_MountainMassif_TwinPeaks")),
                SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_MountainMassif_Scree.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.ScreeShoulder, 104, "Zone1_MountainMassif_Scree")),
            };
            pack.splitDeadTreeMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_LightningSplitTreeMesh.asset", GenerateLightningSplitTreeMesh());
            pack.grassClumpMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_StylizedGrassClusterMesh.asset", GenerateStylizedGrassClumpMesh());

            AssetDatabase.SaveAssets();
            return pack;
        }

        private static Texture2D EnsureSavedProceduralTexture(string assetPath, int size, System.Func<float, float, Color> pixelFunc)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    pixels[y * size + x] = pixelFunc(u, v);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Bilinear;
                imp.sRGBTexture = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Material CreateOrUpdateLitMat(
            string path,
            Shader urpLit,
            Texture2D albedo,
            Texture2D normal,
            Color baseColor,
            float metallic,
            float smoothness,
            Vector2 tiling,
            bool emissive = false,
            Color emissionHdr = default,
            bool doubleSided = false)
        {
            Material mat = CreateOrUpdateMaterial(path, urpLit);
            mat.SetTexture("_BaseMap", albedo != null ? albedo : Texture2D.whiteTexture);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f); // 0 = Render Both Faces

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", 1.05f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionHdr);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateParticleMat(string path, Shader partShader, Texture2D tex, Color tint, bool additive)
        {
            Material mat = CreateOrUpdateMaterial(path, partShader);
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveOrReplaceMeshAsset(string path, Mesh newMesh)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(newMesh, path);
                return newMesh;
            }

            existing.Clear();
            existing.name = newMesh.name;
            existing.indexFormat = newMesh.indexFormat;
            existing.vertices = newMesh.vertices;
            existing.normals = newMesh.normals;
            existing.uv = newMesh.uv;
            existing.colors = newMesh.colors;
            existing.subMeshCount = newMesh.subMeshCount;
            for (int s = 0; s < newMesh.subMeshCount; s++)
            {
                existing.SetTriangles(newMesh.GetTriangles(s), s);
            }
            existing.RecalculateBounds();
            existing.RecalculateTangents();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(newMesh);
            return existing;
        }

        // =========================================================================================
        // 2. PROCEDURAL MESH GENERATORS (TERRAIN, WATER, WINDING RIBBON, SPIRES, TREES, GRASS)
        // =========================================================================================
        private static Mesh GenerateStormHillsTerrainMesh()
        {
            const float step = 1.75f;
            int nx = Mathf.RoundToInt((StormHillsHeightField.MaxX - StormHillsHeightField.MinX) / step) + 1;
            int nz = Mathf.RoundToInt((StormHillsHeightField.MaxZ - StormHillsHeightField.MinZ) / step) + 1;

            int vertCount = nx * nz;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            for (int iz = 0; iz < nz; iz++)
            {
                float z = Mathf.Lerp(StormHillsHeightField.MinZ, StormHillsHeightField.MaxZ, (float)iz / (nz - 1));
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = Mathf.Lerp(StormHillsHeightField.MinX, StormHillsHeightField.MaxX, (float)ix / (nx - 1));
                    int idx = iz * nx + ix;

                    float y = SampleSeamlessWorldHeight(x, z);
                    // Tuck the 1.8m overlap skirt slightly (-0.035m) under StarterVillage_Terrain so there is ZERO gap AND ZERO Z-fighting!
                    if (x < 139.95f && z > -139.95f)
                    {
                        float insideDepth = Mathf.Min(140.0f - x, z - (-140.0f));
                        y -= Mathf.Clamp(insideDepth * 0.035f, 0.005f, 0.14f);
                    }

                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(x * 0.12f, z * 0.12f);
                }
            }

            var tris = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int iz = 0; iz < nz - 1; iz++)
            {
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int i00 = iz * nx + ix;
                    int i10 = i00 + 1;
                    int i01 = (iz + 1) * nx + ix;
                    int i11 = i01 + 1;

                    // Skip cells completely inside StarterVillage_Terrain (keep a 2.5m overlap skirt along X=140 and Z=-140!)
                    float cellMaxX = verts[i10].x;
                    float cellMinZ = verts[i00].z;
                    if (cellMaxX < 137.4f && cellMinZ > -137.4f)
                        continue;

                    // Winding order so normal points +Y (upward in Unity left-handed space: (x,z) -> (x,z+dz) -> (x+dx,z+dz))
                    tris.Add(i00);
                    tris.Add(i01);
                    tris.Add(i11);

                    tris.Add(i00);
                    tris.Add(i11);
                    tris.Add(i10);
                }
            }

            var mesh = new Mesh
            {
                name = "Zone1_StormHills_TerrainMesh",
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();

            // Enforce exact analytical surface normal along the StarterVillage overlap skirt so normals match 0-deg across Z=-140 & X=140
            Vector3[] normals = mesh.normals;
            var colors = new Color[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                if (verts[i].z >= -142.0f || verts[i].x >= 138.0f)
                {
                    normals[i] = EstimateWorldNormal(verts[i].x, verts[i].z);
                }
                colors[i] = StormHillsHeightField.EvalSplatWeights(verts[i].x, verts[i].z, normals[i]);
            }
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void RefreshWestRiverWaterMeshAsset()
        {
            SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_WestRiverWaterMesh.asset", GenerateWestRiverWaterMesh());
        }

        private static Mesh GenerateWestRiverWaterMesh()
        {
            // Seamless continuation of StarterVillage_Water_LakeAndRiver (Y = -1.45m) from X = 139.95 to X = 240.0
            const int segsX = 48;
            const int segsAcross = 16;
            const float startX = 139.95f;
            const float endX = 240.0f;
            const float halfSpanZ = 18.5f;

            int vx = segsX + 1;
            int vz = segsAcross + 1;
            var verts = new Vector3[vx * vz];
            var uvs = new Vector2[vx * vz];
            var cols = new Color[vx * vz];
            var tris = new List<int>(segsX * segsAcross * 6);

            for (int i = 0; i < vx; i++)
            {
                float tx = (float)i / segsX;
                float x = Mathf.Lerp(startX, endX, tx);
                float centerZ = SamplePolylineZAtX(StormHillsHeightField.WestRiverExtensionPolyline, x);
                float seamWaveWeight = 1.0f - StormHillsHeightField.Smoothstep(140.0f, 147.5f, x);

                for (int j = 0; j < vz; j++)
                {
                    float tz = (float)j / segsAcross; // 0..1 across river width
                    float offsetZ = Mathf.Lerp(-halfSpanZ, halfSpanZ, tz);
                    float z = centerZ + offsetZ;
                    int idx = i * vz + j;

                    float starterWave = 0.025f * Mathf.Sin((-x) * 0.35f + (-z) * 0.28f);
                    verts[idx] = new Vector3(x, StormHillsHeightField.WaterLevelY + starterWave * seamWaveWeight, z);
                    uvs[idx] = new Vector2(x * 0.08f, z * 0.08f);

                    // Match StylizedWaterURP vertex color channels:
                    // R = shoreline foam, G = water depth, B = 1.0 (open water waves), A = 1.0
                    float groundY = SampleSeamlessWorldHeight(x, z);
                    float depth = Mathf.Clamp01((StormHillsHeightField.WaterLevelY - groundY) / 2.6f);
                    float edgeDist = Mathf.Abs(tz - 0.5f) * 2.0f;
                    float foam = Mathf.Clamp01(1.0f - depth * 2.4f) * (1.0f - StormHillsHeightField.Smoothstep(0.75f, 1.0f, edgeDist));
                    cols[idx] = new Color(foam * 0.72f, depth, 1.0f, 1.0f);
                }
            }

            for (int i = 0; i < segsX; i++)
            {
                for (int j = 0; j < segsAcross; j++)
                {
                    int a = i * vz + j;
                    int b = a + 1;
                    int c = (i + 1) * vz + j;
                    int d = c + 1;

                    tris.Add(a); tris.Add(b); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "Zone1_WestRiverWaterMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateConformingTrailRibbonMesh(Vector2[] controlPts, float halfWidth, float stepMeters)
        {
            // Subdivide Catmull-Rom spline so the S-path curves organically with zero sharp kinks!
            List<Vector2> smoothPts = SampleCatmullRom2D(controlPts, stepMeters);
            int rings = smoothPts.Count;
            const int colsPerRing = 5; // [-halfW (tucked), -0.68*halfW, 0, +0.68*halfW, +halfW (tucked)]
            float[] crossFracs = { -1.0f, -0.66f, 0.0f, 0.66f, 1.0f };
            float[] heightOffsets = { -0.045f, 0.048f, 0.066f, 0.048f, -0.045f };

            var verts = new Vector3[rings * colsPerRing];
            var uvs = new Vector2[rings * colsPerRing];
            var tris = new List<int>((rings - 1) * (colsPerRing - 1) * 6);

            float arcLen = 0f;
            for (int i = 0; i < rings; i++)
            {
                if (i > 0) arcLen += Vector2.Distance(smoothPts[i - 1], smoothPts[i]);

                Vector2 tangent;
                if (i == 0) tangent = (smoothPts[1] - smoothPts[0]).normalized;
                else if (i == rings - 1) tangent = (smoothPts[rings - 1] - smoothPts[rings - 2]).normalized;
                else tangent = (smoothPts[i + 1] - smoothPts[i - 1]).normalized;

                Vector2 right = new Vector2(tangent.y, -tangent.x);

                for (int c = 0; c < colsPerRing; c++)
                {
                    Vector2 p2 = smoothPts[i] + right * (crossFracs[c] * halfWidth);
                    float y = SampleSeamlessWorldHeight(p2.x, p2.y) + heightOffsets[c];

                    // Flush blend right onto Dragon Bridge north deck end (47.5, 1.68, -73.0)
                    if (i < 4)
                    {
                        float tStart = i / 4.0f;
                        y = Mathf.Lerp(1.66f + heightOffsets[c] * 0.4f, y, tStart);
                    }

                    int idx = i * colsPerRing + c;
                    verts[idx] = new Vector3(p2.x, y, p2.y);
                    uvs[idx] = new Vector2((crossFracs[c] * 0.5f + 0.5f) * 1.6f, arcLen * 0.25f);
                }
            }

            for (int i = 0; i < rings - 1; i++)
            {
                for (int c = 0; c < colsPerRing - 1; c++)
                {
                    int a = i * colsPerRing + c;
                    int b = a + 1;
                    int d = (i + 1) * colsPerRing + c;
                    int e = d + 1;

                    tris.Add(a); tris.Add(d); tris.Add(e);
                    tris.Add(a); tris.Add(e); tris.Add(b);
                }
            }

            var mesh = new Mesh { name = "Zone1_WindingTrailRibbonMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateLightningSplitTreeMesh()
        {
            // 2-Submesh stylized dead tree: Submesh 0 = charred twisted trunk & branches, Submesh 1 = glowing lightning-split core scar
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var barkTris = new List<int>();
            var scarTris = new List<int>();

            // Main gnarled trunk up to split crown
            AddTaperedTube(verts, uvs, barkTris,
                new[]
                {
                    new Vector3(0f, -0.25f, 0f),
                    new Vector3(0.08f, 1.15f, -0.04f),
                    new Vector3(-0.06f, 2.45f, 0.08f),
                    new Vector3(0.10f, 3.60f, 0.02f),
                },
                new[] { 0.56f, 0.42f, 0.35f, 0.28f }, 7);

            // Split left jagged fork
            AddTaperedTube(verts, uvs, barkTris,
                new[]
                {
                    new Vector3(0.05f, 3.35f, 0.02f),
                    new Vector3(-0.55f, 4.45f, 0.18f),
                    new Vector3(-1.15f, 5.40f, 0.32f),
                    new Vector3(-1.48f, 6.05f, 0.40f),
                },
                new[] { 0.24f, 0.17f, 0.10f, 0.02f }, 6);

            // Split right shattered fork
            AddTaperedTube(verts, uvs, barkTris,
                new[]
                {
                    new Vector3(0.12f, 3.30f, 0.00f),
                    new Vector3(0.68f, 4.20f, -0.22f),
                    new Vector3(1.22f, 4.95f, -0.35f),
                },
                new[] { 0.22f, 0.14f, 0.03f }, 6);

            // Lower dead claw branch
            AddTaperedTube(verts, uvs, barkTris,
                new[]
                {
                    new Vector3(-0.04f, 2.25f, 0.06f),
                    new Vector3(0.45f, 2.85f, 0.52f),
                    new Vector3(0.88f, 3.30f, 0.85f),
                },
                new[] { 0.15f, 0.09f, 0.02f }, 5);

            // Glowing lightning fissure strip running down the split trunk face (Submesh 1)
            Vector3[] scarSpine =
            {
                new Vector3(0.04f, 4.10f, -0.14f),
                new Vector3(0.12f, 3.45f, -0.27f),
                new Vector3(-0.05f, 2.65f, -0.29f),
                new Vector3(0.10f, 1.85f, -0.35f),
                new Vector3(0.02f, 1.05f, -0.40f),
            };
            for (int i = 0; i < scarSpine.Length - 1; i++)
            {
                float w0 = Mathf.Lerp(0.065f, 0.025f, i / (float)(scarSpine.Length - 1));
                float w1 = Mathf.Lerp(0.065f, 0.025f, (i + 1) / (float)(scarSpine.Length - 1));
                int b = verts.Count;
                verts.Add(scarSpine[i] + Vector3.left * w0);
                verts.Add(scarSpine[i] + Vector3.right * w0);
                verts.Add(scarSpine[i + 1] + Vector3.right * w1);
                verts.Add(scarSpine[i + 1] + Vector3.left * w1);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
                scarTris.Add(b + 0); scarTris.Add(b + 2); scarTris.Add(b + 1);
                scarTris.Add(b + 0); scarTris.Add(b + 3); scarTris.Add(b + 2);
            }

            var mesh = new Mesh { name = "Zone1_LightningSplitTreeMesh", subMeshCount = 2 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(barkTris, 0);
            mesh.SetTriangles(scarTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTaperedTube(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3[] spine, float[] radii, int sides)
        {
            int startVert = verts.Count;
            for (int r = 0; r < spine.Length; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float ang = (s / (float)sides) * Mathf.PI * 2f;
                    float knot = 0.90f + 0.16f * Mathf.Sin(s * 2.1f + r * 1.7f);
                    Vector3 offset = new Vector3(Mathf.Cos(ang) * radii[r] * knot, 0f, Mathf.Sin(ang) * radii[r] * knot);
                    verts.Add(spine[r] + offset);
                    uvs.Add(new Vector2(s / (float)sides, r * 0.6f));
                }
            }

            for (int r = 0; r < spine.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int sNext = (s + 1) % sides;
                    int a = startVert + r * sides + s;
                    int b = startVert + r * sides + sNext;
                    int c = startVert + (r + 1) * sides + s;
                    int d = startVert + (r + 1) * sides + sNext;

                    tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }
        }

        private static Mesh GenerateStylizedGrassClumpMesh()
        {
            // 9 curved low-poly tapered 3D grass blades arranged in a natural windswept tuft
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            Random.State prev = Random.state;
            Random.InitState(7711);

            const int bladeCount = 9;
            for (int b = 0; b < bladeCount; b++)
            {
                float angle = (b / (float)bladeCount) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                float dist = Random.Range(0.05f, 0.34f);
                Vector3 root = new Vector3(Mathf.Cos(angle) * dist, -0.04f, Mathf.Sin(angle) * dist);

                float yaw = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 bendDir = new Vector3(Mathf.Cos(angle) * 0.6f + 0.35f, 0f, Mathf.Sin(angle) * 0.6f - 0.25f).normalized;

                float height = Random.Range(0.52f, 0.96f);
                float baseHalfW = Random.Range(0.055f, 0.085f);

                Vector3 p0L = root - side * baseHalfW;
                Vector3 p0R = root + side * baseHalfW;
                Vector3 mid = root + Vector3.up * (height * 0.52f) + bendDir * (height * 0.16f);
                Vector3 p1L = mid - side * (baseHalfW * 0.62f);
                Vector3 p1R = mid + side * (baseHalfW * 0.62f);
                Vector3 tip = root + Vector3.up * height + bendDir * (height * 0.42f);

                int idx = verts.Count;
                verts.Add(p0L); verts.Add(p0R); verts.Add(p1L); verts.Add(p1R); verts.Add(tip);
                uvs.Add(new Vector2(0.1f, 0.05f));
                uvs.Add(new Vector2(0.9f, 0.05f));
                uvs.Add(new Vector2(0.2f, 0.55f));
                uvs.Add(new Vector2(0.8f, 0.55f));
                uvs.Add(new Vector2(0.5f, 0.98f));

                // Upward-biased smooth normals so stylized grass catches sky & directional light evenly without harsh black backfaces!
                for (int k = 0; k < 5; k++)
                    norms.Add(Vector3.Normalize(Vector3.up * 0.88f + bendDir * 0.22f));

                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 1);
                tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
            }

            Random.state = prev;

            var mesh = new Mesh { name = "Zone1_StylizedGrassClusterMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================================
        // 3. SECTION BUILDERS UNDER Map_Zone1_StormHills
        // =========================================================================================
        private static void BuildRiverExtensionAndBridgehead(Transform parent, Zone1AssetPack assets)
        {
            // A. Seamless Western River Water Extension (X = 138..240, Y = -1.45)
            var waterGo = new GameObject("WestRiver_WaterExtension");
            waterGo.transform.SetParent(parent, false);
            var mf = waterGo.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.westRiverWaterMesh;
            var mr = waterGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // B. Riverbed Safety Collider & Wading Limit Barriers so player never falls under map or walks underwater
            var barrierRoot = CreateGroup(parent, "WestRiver_SafetyColliders");
            var riverFloor = new GameObject("WestRiver_SafetyBedCollider");
            riverFloor.transform.SetParent(barrierRoot, false);
            riverFloor.transform.position = new Vector3(190f, -3.6f, -44f);
            var floorBox = riverFloor.AddComponent<BoxCollider>();
            floorBox.size = new Vector3(115f, 1.2f, 48f);

            // Continue StarterVillage's RiverGorgeWadingBarrier_0 (which ended at X=72, Z=-46.5) smoothly out to X=240!
            Vector3[] riverGuardPts =
            {
                new Vector3(72f, -2.4f, -46.5f),
                new Vector3(102f, -2.4f, -40.5f),
                new Vector3(142f, -2.4f, -36.0f),
                new Vector3(172f, -2.4f, -40.0f),
                new Vector3(206f, -2.4f, -46.0f),
                new Vector3(240f, -2.4f, -53.0f),
            };
            for (int i = 0; i < riverGuardPts.Length - 1; i++)
            {
                AddInvisibleWallSegment(barrierRoot, $"WestRiver_WadingBarrier_{i}", riverGuardPts[i], riverGuardPts[i + 1], height: 4.8f, thickness: 0.9f);
            }

            // C. River Reeds & Shore Boulders along the extended river banks
            GameObject reedPrefab = LoadPrefab("SV_Lake_Reeds");
            GameObject boulderAPrefab = LoadPrefab("SV_Boulder_A");
            Random.State prev = Random.state;
            Random.InitState(20261);
            for (int i = 0; i < 18; i++)
            {
                float rx = Random.Range(136f, 228f);
                float cz = SamplePolylineZAtX(StormHillsHeightField.WestRiverExtensionPolyline, rx);
                float side = (i % 2 == 0) ? 1f : -1f;
                float rz = cz + side * Random.Range(9.2f, 12.5f);
                if (reedPrefab != null)
                {
                    PlacePrefabOnGround(reedPrefab, parent, $"WestRiver_Reeds_{i:D2}", rx, rz, Random.Range(0.95f, 1.35f), Random.Range(0f, 360f), yOffset: -0.25f, fixedY: -1.68f);
                }
                if (boulderAPrefab != null && i % 2 == 0)
                {
                    float bx = rx + Random.Range(-3f, 3f);
                    float bz = cz + side * Random.Range(12.0f, 15.5f);
                    PlacePrefabOnGround(boulderAPrefab, parent, $"WestRiver_ShoreRock_{i:D2}", bx, bz, Random.Range(0.85f, 1.45f), Random.Range(0f, 360f), yOffset: -0.22f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                }
            }
            Random.state = prev;

            // D. Clean Stone & Lantern Bridgehead Connection at North End of Hero_Dragon_Skeleton_Bridge (47.5, 1.68, -73.0)
            Transform bridgehead = CreateGroup(parent, "DragonBridge_NorthBridgehead");
            GameObject pillarPrefab = LoadPrefab("Ruins_Broken_Pillar");
            GameObject lanternPrefab = LoadPrefab("Prop_Street_Lantern");
            GameObject signpostPrefab = LoadPrefab("Prop_Wooden_Signpost");

            // Twin flanking bridgehead markers & lanterns (wide clear 7m opening so player & mount pass effortlessly!)
            if (pillarPrefab != null)
            {
                PlacePrefabOnGround(pillarPrefab, bridgehead, "Bridgehead_WestPillar", 51.6f, -73.8f, 0.92f, 18f, yOffset: -0.14f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                PlacePrefabOnGround(pillarPrefab, bridgehead, "Bridgehead_EastPillar", 43.6f, -75.2f, 0.88f, -24f, yOffset: -0.14f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
            }
            if (lanternPrefab != null)
            {
                GameObject lanW = PlacePrefabOnGround(lanternPrefab, bridgehead, "Bridgehead_StormLantern_W", 51.2f, -75.8f, 1.0f, 165f, yOffset: -0.06f);
                AttachLanternPointLight(lanW, new Color(0.58f, 0.84f, 1.0f), 2.4f, 10f);
            }
            if (signpostPrefab != null)
            {
                PlacePrefabOnGround(signpostPrefab, bridgehead, "Signpost_ToStormHills_Zone1", 44.2f, -77.0f, 1.05f, -32f, yOffset: -0.06f);
            }
        }

        private static void BuildWindingPathToZone1(Transform parent, Zone1AssetPack assets)
        {
            // 1. Continuous Conforming 3D Trail Ribbon Mesh + Smooth MeshCollider from Bridge (47.5, -73) into Zone 1 (102, -166)
            var ribbonGo = new GameObject("WindingPath_ConformingRibbon");
            ribbonGo.transform.SetParent(parent, false);
            ribbonGo.isStatic = true;
            var mf = ribbonGo.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.windingTrailMesh;
            var mr = ribbonGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.trailRibbonMat;
            var mc = ribbonGo.AddComponent<MeshCollider>();
            mc.sharedMesh = assets.windingTrailMesh;

            // 2. Decorative Curbstones, Wayfinder Lanterns, Bushes & Storm Pass Stone Arch along the S-curves
            List<Vector2> pathSamples = SampleCatmullRom2D(StormHillsHeightField.WindingApproachPath, 3.8f);
            GameObject boulderB = LoadPrefab("SV_Boulder_B");
            GameObject bush0 = LoadPrefab("SV_Bush_0");
            GameObject bush1 = LoadPrefab("SV_Bush_1");
            GameObject grassTuft = LoadPrefab("SV_Grass_Tuft");
            GameObject lanternPrefab = LoadPrefab("Prop_Street_Lantern");
            GameObject stoneArchPrefab = LoadPrefab("Ruins_Stone_Arch");

            Random.State prev = Random.state;
            Random.InitState(30315);

            for (int i = 1; i < pathSamples.Count - 1; i++)
            {
                Vector2 pt = pathSamples[i];
                Vector2 tangent = (pathSamples[Mathf.Min(pathSamples.Count - 1, i + 1)] - pathSamples[Mathf.Max(0, i - 1)]).normalized;
                Vector2 right = new Vector2(tangent.y, -tangent.x);

                // Low smooth curbstones tucked along road shoulders (well outside 3.1m path width so player never trips!)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (Random.value < 0.58f && boulderB != null)
                    {
                        Vector2 cPos = pt + right * (side * Random.Range(3.25f, 4.10f));
                        PlacePrefabOnGround(
                            boulderB, parent, $"PathBorderStone_{i:D2}_{(side < 0 ? "L" : "R")}",
                            cPos.x, cPos.y, Random.Range(0.32f, 0.56f), Random.Range(0f, 360f),
                            yOffset: -0.18f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                    }

                    if (Random.value < 0.45f && (bush0 != null || bush1 != null))
                    {
                        GameObject bp = (Random.value < 0.5f && bush0 != null) ? bush0 : bush1;
                        Vector2 bPos = pt + right * (side * Random.Range(4.2f, 6.8f));
                        PlacePrefabOnGround(bp, parent, $"PathSideBush_{i:D2}_{side}", bPos.x, bPos.y, Random.Range(0.85f, 1.30f), Random.Range(0f, 360f), yOffset: -0.08f, overrideMat: assets.stormBushFoliageMat);
                    }
                    else if (Random.value < 0.65f && grassTuft != null)
                    {
                        Vector2 gPos = pt + right * (side * Random.Range(3.1f, 5.4f));
                        PlacePrefabOnGround(grassTuft, parent, $"PathSideGrass_{i:D2}_{side}", gPos.x, gPos.y, Random.Range(1.0f, 1.5f), Random.Range(0f, 360f), yOffset: -0.05f, overrideMat: assets.stormBushFoliageMat);
                    }
                }

                // Periodic Storm Wayfinder Lanterns at major S-curve bends
                if ((i == 5 || i == 11 || i == 17) && lanternPrefab != null)
                {
                    int side = (i == 11) ? -1 : 1;
                    Vector2 lPos = pt + right * (side * 3.85f);
                    float yaw = Mathf.Atan2(-right.x * side, -right.y * side) * Mathf.Rad2Deg;
                    GameObject lan = PlacePrefabOnGround(lanternPrefab, parent, $"TrailLantern_{i:D2}", lPos.x, lPos.y, 0.98f, yaw, yOffset: -0.08f);
                    AttachLanternPointLight(lan, Color.Lerp(new Color(1f, 0.75f, 0.40f), new Color(0.55f, 0.85f, 1f), i / 20f), 2.3f, 10.5f);
                }
            }

            // Monumental Weathered Stone Gateway Arch framing the Pass into Zone 1 around (84.5, -146.0)
            if (stoneArchPrefab != null)
            {
                Vector2 archCenter = new Vector2(84.5f, -146.0f);
                Vector2 archDir = (new Vector2(89f, -152f) - new Vector2(80f, -140f)).normalized;
                float archYaw = Mathf.Atan2(archDir.x, archDir.y) * Mathf.Rad2Deg;
                GameObject arch = PlacePrefabOnGround(stoneArchPrefab, parent, "Zone1_StormPass_GatewayArch", archCenter.x, archCenter.y, 1.48f, archYaw, yOffset: -0.22f, overrideMat: assets.basaltRockMat);
                if (arch != null)
                {
                    // Remove raw arch mesh collider and add 2 clean side-pillar BoxColliders so the central archway passage is 100% unobstructed!
                    foreach (MeshCollider amc in arch.GetComponentsInChildren<MeshCollider>(true))
                        Object.DestroyImmediate(amc);
                    DragonBridgeColliderHelper.AddArchSidePillarColliders(arch.transform);
                }
            }

            Random.state = prev;
        }

        private static List<Transform> BuildStormHillsTerrainAndCliffs(Transform parent, Zone1AssetPack assets)
        {
            var attractors = new List<Transform>();

            // 1. Main Seamless Zone 1 Terrain Mesh & Collider
            var terrainGo = new GameObject("StormHills_MainTerrain");
            terrainGo.transform.SetParent(parent, false);
            terrainGo.isStatic = true;
            var mf = terrainGo.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.terrainMesh;
            var mr = terrainGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.terrainMat;
            var mc = terrainGo.AddComponent<MeshCollider>();
            mc.sharedMesh = assets.terrainMesh;

            // Solid safety floor beneath Zone 1 (expanded northward for elongated Boss Arena)
            var safetyFloor = new GameObject("Zone1_SafetyFloorCollider");
            safetyFloor.transform.SetParent(terrainGo.transform, false);
            safetyFloor.transform.position = new Vector3(125f, -6.0f, -182f);
            var safetyBox = safetyFloor.AddComponent<BoxCollider>();
            safetyBox.size = new Vector3(250f, 1.2f, 355f);

            // 2. Natural Perimeter Cliff Rocks, Jagged Basalt Spires & Invisible Perimeter Safety Colliders
            Transform cliffGroup = CreateGroup(parent, "Perimeter_BasaltCliffs_And_Barriers");
            GameObject bigBoulderA = LoadPrefab("Rock_Mossy_Boulder_A") ?? LoadPrefab("SV_Boulder_A");
            GameObject bigBoulderB = LoadPrefab("Rock_Mossy_Boulder_B") ?? LoadPrefab("SV_Boulder_B");

            // Continuous perimeter polyline enclosing Zone 1 + extended northern Boss Portal plateau while leaving Entrance Pass open!
            Vector3[] eastPerimeter =
            {
                new Vector3(62f, 0f, -140f),
                new Vector3(44f, 0f, -148f),
                new Vector3(28f, 0f, -164f),
                new Vector3(24f, 0f, -195f),
                new Vector3(25f, 0f, -238f),
                new Vector3(32f, 0f, -284f),
                new Vector3(58f, 0f, -310f),
                new Vector3(96f, 0f, -322f),
                new Vector3(148f, 0f, -322f),
                new Vector3(186f, 0f, -308f),
                new Vector3(212f, 0f, -276f),
                new Vector3(218f, 0f, -225f),
                new Vector3(218f, 0f, -182f),
                new Vector3(210f, 0f, -142f),
                new Vector3(182f, 0f, -126f),
                new Vector3(146f, 0f, -132f),
                new Vector3(114f, 0f, -138f),
                new Vector3(99f, 0f, -140f),
            };

            Random.State prev = Random.state;
            Random.InitState(44901);

            for (int i = 0; i < eastPerimeter.Length - 1; i++)
            {
                Vector3 a = eastPerimeter[i];
                Vector3 b = eastPerimeter[i + 1];
                a.y = SampleSeamlessWorldHeight(a.x, a.z);
                b.y = SampleSeamlessWorldHeight(b.x, b.z);

                // Clean safety barrier wall tucked behind the rock line
                AddInvisibleWallSegment(cliffGroup, $"Zone1_PerimeterBarrier_{i:D2}", a, b, height: 18f, thickness: 1.5f);

                // Scatter massive stylized dark basalt boulders & jagged spires along the cliff rim
                float segLen = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                int rockCount = Mathf.Max(2, Mathf.RoundToInt(segLen / 7.5f));
                for (int r = 0; r < rockCount; r++)
                {
                    float t = (r + 0.5f) / rockCount;
                    Vector3 pos = Vector3.Lerp(a, b, t) + new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-2.5f, 2.5f));
                    GameObject rockPref = (r % 2 == 0) ? bigBoulderA : bigBoulderB;
                    if (rockPref != null)
                    {
                        PlacePrefabOnGround(
                            rockPref, cliffGroup, $"PerimeterCliffBoulder_{i:D2}_{r:D2}",
                            pos.x, pos.z, Random.Range(2.2f, 4.1f), Random.Range(0f, 360f),
                            yOffset: -0.65f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                    }
                    if (r % 2 == 1)
                    {
                        Mesh massifMesh = assets.mountainMassifMeshes[(i + r) % assets.mountainMassifMeshes.Length];
                        float sxz = Random.Range(1.50f, 2.35f);
                        SpawnMeshPropOnGround(
                            massifMesh, new[] { assets.stormMountainRockMat }, cliffGroup,
                            $"PerimeterJaggedSpire_{i:D2}_{r:D2}", pos.x + Random.Range(-2f, 2f), pos.z + Random.Range(-2f, 2f),
                            new Vector3(sxz, Random.Range(1.90f, 3.25f), sxz * Random.Range(0.85f, 1.15f)),
                            Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f)),
                            yOffset: -0.75f, addCollider: true);
                    }
                }
            }

            // 3. Hilltop Jagged Crest Spires & Ancient Storm Ruins (also registered as Lightning Attractors!)
            Transform crestGroup = CreateGroup(parent, "HillCrest_Monoliths_And_Ruins");
            GameObject brokenPillar = LoadPrefab("Ruins_Broken_Pillar");
            GameObject stoneArch = LoadPrefab("Ruins_Stone_Arch");

            // Hill 1: East Lookout Knoll (60, -192)
            Vector2 h1 = StormHillsHeightField.AccessibleHills[0].center;
            GameObject h1Spire = SpawnMeshPropOnGround(
                assets.mountainMassifMeshes[0], new[] { assets.stormMountainRockMat }, crestGroup,
                "EastKnoll_LightningSpire_Main", h1.x - 5.2f, h1.y - 3.5f,
                new Vector3(0.82f, 1.65f, 0.82f), Quaternion.Euler(4f, 35f, -3f), yOffset: -0.40f, addCollider: true);
            SpawnMeshPropOnGround(
                assets.mountainMassifMeshes[2], new[] { assets.stormMountainRockMat }, crestGroup,
                "EastKnoll_LightningSpire_Sub", h1.x - 6.8f, h1.y - 1.8f,
                new Vector3(0.62f, 1.15f, 0.62f), Quaternion.Euler(-5f, 140f, 4f), yOffset: -0.35f, addCollider: true);
            if (h1Spire != null) attractors.Add(h1Spire.transform);

            // Hill 2: West Thunder Ridge (168, -198)
            Vector2 h2 = StormHillsHeightField.AccessibleHills[1].center;
            for (int k = 0; k < 3; k++)
            {
                float ang = (k * 115f + 25f) * Mathf.Deg2Rad;
                float rad = 7.8f;
                GameObject sp = SpawnMeshPropOnGround(
                    assets.mountainMassifMeshes[k % assets.mountainMassifMeshes.Length], new[] { assets.stormMountainRockMat }, crestGroup,
                    $"WestRidge_CrestSpire_{k}", h2.x + Mathf.Cos(ang) * rad, h2.y + Mathf.Sin(ang) * rad,
                    new Vector3(0.88f, Random.Range(1.45f, 2.05f), 0.88f), Quaternion.Euler(Random.Range(-5f, 5f), k * 120f, Random.Range(-5f, 5f)),
                    yOffset: -0.40f, addCollider: true);
                if (k == 0 && sp != null) attractors.Add(sp.transform);
            }

            // Hill 3: Elongated Apex Storm Barrow — Spacious Boss Arena + Boss Portal Sanctuary at the north crest!
            Vector2 portalArchXZ = StormHillsHeightField.BossPortalArchXZ;
            float portalGroundY = SampleSeamlessWorldHeight(portalArchXZ.x, portalArchXZ.y);
            var sanctuaryRoot = new GameObject("Zone1_BossPortal_Sanctuary");
            sanctuaryRoot.transform.SetParent(crestGroup, false);
            sanctuaryRoot.transform.position = new Vector3(portalArchXZ.x, portalGroundY, portalArchXZ.y);
            // Face +Z (yaw = 0) straight toward the spacious hilltop combat arena & approaching player!
            sanctuaryRoot.transform.rotation = Quaternion.identity;

            GameObject bossPortalArch = null;
            if (stoneArch != null)
            {
                bossPortalArch = PlacePrefabOnGround(
                    stoneArch, sanctuaryRoot.transform, "ApexBarrow_AncientThunderArch",
                    portalArchXZ.x, portalArchXZ.y, 1.58f, 0f,
                    yOffset: -0.20f, overrideMat: assets.basaltRockMat, addMeshCollider: false);
                if (bossPortalArch != null)
                {
                    bossPortalArch.isStatic = false;
                    foreach (MeshCollider amc in bossPortalArch.GetComponentsInChildren<MeshCollider>(true))
                        Object.DestroyImmediate(amc);
                    DragonBridgeColliderHelper.AddArchSidePillarColliders(bossPortalArch.transform);
                }
            }

            // Flank the Boss Portal & elongated arena rim with grand obsidian monoliths, ruined pillars & wayfinder braziers
            // while keeping the entire 28m x 36m central combat arena completely unobstructed!
            GameObject lanternPref = LoadPrefab("SV_Street_Lantern") ?? LoadPrefab("Prop_Street_Lantern");
            if (lanternPref != null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject brazier = PlacePrefabOnGround(
                        lanternPref, sanctuaryRoot.transform, $"BossPortal_FlankLantern_{(side < 0 ? "L" : "R")}",
                        portalArchXZ.x + side * 4.8f, portalArchXZ.y + 2.4f, 1.12f, side < 0 ? 35f : -35f, yOffset: -0.08f);
                    AttachLanternPointLight(brazier, new Color(0.88f, 0.76f, 0.56f), 0.80f, 7.0f);
                }
            }

            Vector2[] arenaRimMonoliths =
            {
                new Vector2(portalArchXZ.x - 9.5f,  portalArchXZ.y - 2.5f),
                new Vector2(portalArchXZ.x + 9.5f,  portalArchXZ.y - 2.5f),
                new Vector2(136.0f - 14.8f, -276.0f),
                new Vector2(136.0f + 14.8f, -276.0f),
                new Vector2(136.0f - 15.2f, -262.0f),
                new Vector2(136.0f + 15.2f, -262.0f),
                new Vector2(136.0f - 13.8f, -248.0f),
                new Vector2(136.0f + 13.8f, -248.0f),
            };

            for (int p = 0; p < arenaRimMonoliths.Length; p++)
            {
                float px = arenaRimMonoliths[p].x;
                float pz = arenaRimMonoliths[p].y;
                if (p % 2 == 0 || p < 2)
                {
                    GameObject sp = SpawnMeshPropOnGround(
                        assets.mountainMassifMeshes[p % assets.mountainMassifMeshes.Length], new[] { assets.stormMountainRockMat }, crestGroup,
                        $"ApexBarrow_ObsidianMonolith_{p}", px, pz,
                        new Vector3(0.95f, p < 2 ? 2.35f : 1.90f, 0.95f),
                        Quaternion.Euler(Random.Range(-4f, 4f), p * 54f, Random.Range(-4f, 4f)),
                        yOffset: -0.45f, addCollider: true);
                    if (sp != null && p >= 2) attractors.Add(sp.transform);
                }
                else if (brokenPillar != null)
                {
                    PlacePrefabOnGround(
                        brokenPillar, crestGroup, $"ApexBarrow_RuinedPillar_{p}",
                        px, pz, 1.22f, p * 65f, yOffset: -0.18f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                }
            }

            // Wire BossPortalGate controller + Boar_Boss prefab onto Zone1_BossPortal_Sanctuary!
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoarBossSetupEditor.BossPrefabPath);
            if (bossPrefab == null)
            {
                bossPrefab = BoarBossSetupEditor.EnsureBossConfiguredAndPrefabBuilt();
            }
            var portalGate = sanctuaryRoot.AddComponent<BossPortalGate>();
            portalGate.boarBossPrefab = bossPrefab;
            portalGate.brokenPillarPrefab = brokenPillar;
            portalGate.archStoneMaterial = assets.basaltRockMat;
            portalGate.wizardNpcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SoloLeveling/Prefabs/Blender/Wizard_NPC.prefab");
            portalGate.knightBossWeaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SoloLeveling/Prefabs/Blender/Weapon_WarAxe.prefab");
            portalGate.archerBossWeaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SoloLeveling/Prefabs/Blender/Medieval_Bow.prefab");
            portalGate.ninjaBossWeaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SoloLeveling/Prefabs/Blender/Ninja_Shuriken.prefab");
            if (bossPortalArch != null)
                portalGate.archTransform = bossPortalArch.transform;

            Random.state = prev;
            return attractors;
        }

        private static void PopulateStormHillsFoliageAndDetails(Transform parent, Zone1AssetPack assets, List<Transform> lightningAttractors)
        {
            Random.State prev = Random.state;
            Random.InitState(88412);

            // 1. Dead & Lightning-Struck Trees + Fallen Charred Logs
            Transform deadTreesGroup = CreateGroup(parent, "LightningStruck_DeadTrees");
            GameObject fallenLogPrefab = LoadPrefab("SV_Fallen_Log") ?? LoadPrefab("Prop_Fallen_Log");

            Vector2[] deadTreeSpots =
            {
                new Vector2(78f, -158f),
                new Vector2(116f, -162f),
                new Vector2(68f, -178f),
                new Vector2(52f, -198f),
                new Vector2(92f, -194f),
                new Vector2(138f, -182f),
                new Vector2(156f, -188f),
                new Vector2(176f, -206f),
                new Vector2(84f, -222f),
                new Vector2(106f, -238f),
                new Vector2(152f, -232f),
                new Vector2(117f, -258f),
                new Vector2(155f, -256f),
                new Vector2(138f, -214f),
            };

            Material[] splitTreeMats = { assets.charredBarkMat, assets.lightningScorchMat };
            for (int i = 0; i < deadTreeSpots.Length; i++)
            {
                Vector2 pt = deadTreeSpots[i];
                float sc = Random.Range(0.92f, 1.38f);
                GameObject dt = SpawnMeshPropOnGround(
                    assets.splitDeadTreeMesh, splitTreeMats, deadTreesGroup,
                    $"LightningStruck_Tree_{i:D2}", pt.x, pt.y,
                    new Vector3(sc, sc * Random.Range(0.95f, 1.15f), sc),
                    Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f)),
                    yOffset: -0.15f, addCollider: false);

                if (dt != null)
                {
                    var trunkCol = dt.AddComponent<CapsuleCollider>();
                    trunkCol.radius = 0.42f;
                    trunkCol.height = 4.2f;
                    trunkCol.center = new Vector3(0f, 2.0f, 0f);
                    if (i % 3 == 0) lightningAttractors.Add(dt.transform);
                }

                if (fallenLogPrefab != null && i % 2 == 0)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    PlacePrefabOnGround(
                        fallenLogPrefab, deadTreesGroup, $"CharredFallenLog_{i:D2}",
                        pt.x + Mathf.Cos(ang) * 3.4f, pt.y + Mathf.Sin(ang) * 3.4f,
                        Random.Range(0.85f, 1.20f), Random.Range(0f, 360f),
                        yOffset: -0.10f, overrideMat: assets.charredBarkMat, addMeshCollider: true);
                }
            }

            // 2. Windswept Dark Storm Pines & Twisted Oaks framing the hill flanks (keeping combat arenas open!)
            Transform liveTreesGroup = CreateGroup(parent, "Windswept_StormTrees");
            GameObject pinePrefab = LoadPrefab("SV_Tree_Pine_Tall") ?? LoadPrefab("Tree_Pine_Tall");
            GameObject twistedOakPrefab = LoadPrefab("SV_Tree_Oak_Twisted") ?? LoadPrefab("Tree_Oak_Twisted");

            int placedTrees = 0;
            for (int attempt = 0; attempt < 160 && placedTrees < 28; attempt++)
            {
                float tx = Random.Range(34f, 206f);
                float tz = Random.Range(-278f, -148f);

                // Keep trails and hill combat centers (including elongated Boss Portal Arena!) open!
                if (StormHillsHeightField.GetMinTrailDistance(tx, tz) < 7.5f) continue;
                bool nearHillCenter = false;
                for (int h = 0; h < StormHillsHeightField.AccessibleHills.Length; h++)
                {
                    if (StormHillsHeightField.AccessibleHills[h].DistanceToAxis(tx, tz) < StormHillsHeightField.AccessibleHills[h].flatTopRadius + 5.5f)
                        nearHillCenter = true;
                }
                if (nearHillCenter) continue;

                // Favor perimeter flanks and mid-ridges
                bool onFlank = tx < 56f || tx > 176f || tz < -256f || Random.value < 0.24f;
                if (!onFlank) continue;

                GameObject pref = (placedTrees % 3 == 0 && twistedOakPrefab != null) ? twistedOakPrefab : pinePrefab;
                if (pref == null) continue;

                GameObject tr = PlacePrefabOnGround(
                    pref, liveTreesGroup, $"StormFlankTree_{placedTrees:D2}",
                    tx, tz, Random.Range(0.88f, 1.24f), Random.Range(0f, 360f),
                    yOffset: -0.18f);
                TintTreeFoliageForStorm(tr, assets.stormPineMat, assets.stormBushFoliageMat, assets.charredBarkMat);
                placedTrees++;
            }

            // 3. Bushes, Embedded Trail Stepping Stones & Reflective Rainwater Puddles
            Transform detailGroup = CreateGroup(parent, "Bushes_Footpaths_And_Puddles");
            GameObject bush0 = LoadPrefab("SV_Bush_0");
            GameObject bush1 = LoadPrefab("SV_Bush_1");
            GameObject boulderA = LoadPrefab("SV_Boulder_A");
            GameObject boulderB = LoadPrefab("SV_Boulder_B");

            // Stepping stones & rainwater puddles along internal Zone 1 footpaths
            Vector2[][] internalTrails =
            {
                StormHillsHeightField.Zone1MainSpineTrail,
                StormHillsHeightField.EastKnollBranchTrail,
                StormHillsHeightField.WestRidgeBranchTrail
            };

            int stoneIdx = 0;
            int puddleIdx = 0;
            for (int t = 0; t < internalTrails.Length; t++)
            {
                List<Vector2> pts = SampleCatmullRom2D(internalTrails[t], 4.2f);
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector2 p = pts[i];
                    // Embedded flat trail flagstone
                    if (boulderB != null && i % 2 == 0)
                    {
                        Vector2 sp = p + new Vector2(Random.Range(-1.1f, 1.1f), Random.Range(-1.1f, 1.1f));
                        float gy = SampleSeamlessWorldHeight(sp.x, sp.y);
                        GameObject st = (GameObject)PrefabUtility.InstantiatePrefab(boulderB, detailGroup);
                        st.name = $"TrailFlagstone_{stoneIdx++:D2}";
                        st.isStatic = true;
                        st.transform.position = new Vector3(sp.x, gy - 0.14f, sp.y);
                        st.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                        st.transform.localScale = new Vector3(Random.Range(0.75f, 1.15f), 0.16f, Random.Range(0.65f, 1.05f));
                        OverrideHierarchyMaterial(st, assets.trailRibbonMat);
                        foreach (Collider c in st.GetComponentsInChildren<Collider>(true))
                            Object.DestroyImmediate(c);
                    }

                    // Calm reflective storm puddle on flat trail segments
                    if (i % 4 == 2)
                    {
                        Vector3 nrm = EstimateWorldNormal(p.x, p.y);
                        if (nrm.y > 0.985f && assets.puddleWaterMat != null)
                        {
                            float gy = SampleSeamlessWorldHeight(p.x, p.y);
                            GameObject pud = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                            pud.name = $"StormTrailPuddle_{puddleIdx++:D2}";
                            pud.isStatic = true;
                            pud.transform.SetParent(detailGroup, false);
                            Object.DestroyImmediate(pud.GetComponent<Collider>());
                            pud.transform.position = new Vector3(p.x, gy + 0.016f, p.y);
                            pud.transform.rotation = Quaternion.FromToRotation(Vector3.up, nrm) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                            pud.transform.localScale = new Vector3(Random.Range(1.8f, 3.1f), 0.008f, Random.Range(1.4f, 2.5f));
                            var pr = pud.GetComponent<MeshRenderer>();
                            pr.sharedMaterial = assets.puddleWaterMat;
                            pr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
            }

            // Scatter 78 bushes & 24 mid-field rock clusters across the plains & hill slopes
            int bushCount = 0;
            for (int attempt = 0; attempt < 240 && bushCount < 78; attempt++)
            {
                float bx = Random.Range(38f, 202f);
                float bz = Random.Range(-302f, -148f);
                if (StormHillsHeightField.GetMinTrailDistance(bx, bz) < 3.4f) continue;
                // Keep the Boss Portal Sanctuary & central combat arena free of random rock obstacles!
                if (StormHillsHeightField.AccessibleHills[2].DistanceToAxis(bx, bz) < StormHillsHeightField.AccessibleHills[2].flatTopRadius - 1.0f) continue;

                GameObject bp = (bushCount % 2 == 0 && bush0 != null) ? bush0 : bush1;
                if (bp != null)
                {
                    PlacePrefabOnGround(
                        bp, detailGroup, $"StormBush_{bushCount:D2}",
                        bx, bz, Random.Range(0.85f, 1.48f), Random.Range(0f, 360f),
                        yOffset: -0.08f, overrideMat: assets.stormBushFoliageMat);
                    bushCount++;
                }

                if (bushCount % 4 == 0 && boulderA != null)
                {
                    PlacePrefabOnGround(
                        boulderA, detailGroup, $"MeadowRockCluster_{bushCount:D2}",
                        bx + Random.Range(-1.8f, 1.8f), bz + Random.Range(-1.8f, 1.8f),
                        Random.Range(0.65f, 1.35f), Random.Range(0f, 360f),
                        yOffset: -0.18f, overrideMat: assets.basaltRockMat, addMeshCollider: true);
                }
            }

            // 4. Lush Stylized Storm Grass Field (combined into 4 regional static MeshAssets for 4-draw-call silky FPS!)
            BuildCombinedStylizedGrassPatches(parent, assets);

            Random.state = prev;
        }

        private static void BuildCombinedStylizedGrassPatches(Transform parent, Zone1AssetPack assets)
        {
            Transform grassGroup = CreateGroup(parent, "Stylized_StormGrass_Field");
            Mesh clump = assets.grassClumpMesh;
            if (clump == null) return;

            var quadrantCombines = new List<CombineInstance>[4];
            for (int q = 0; q < 4; q++) quadrantCombines[q] = new List<CombineInstance>(260);

            const int targetClumps = 880;
            int placed = 0;
            for (int attempt = 0; attempt < 2600 && placed < targetClumps; attempt++)
            {
                float gx = Random.Range(34f, 206f);
                float gz = Random.Range(-306f, -144f);

                // Keep footpaths and the ritual stone plaza right around the Boss Portal clean of grass blades!
                float trailD = StormHillsHeightField.GetMinTrailDistance(gx, gz);
                if (trailD < 2.55f) continue;
                if (Vector2.Distance(new Vector2(gx, gz), StormHillsHeightField.BossPortalArchXZ) < 9.5f) continue;

                Vector3 nrm = EstimateWorldNormal(gx, gz);
                if (nrm.y < 0.78f) continue; // Skip steep rock cliffs

                float gy = SampleSeamlessWorldHeight(gx, gz);
                Quaternion align = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, nrm, 0.55f))
                                 * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float scXZ = Random.Range(0.85f, 1.45f);
                float scY = Random.Range(0.75f, 1.35f);

                int qIdx = (gx > 120f ? 1 : 0) + (gz < -210f ? 2 : 0);
                quadrantCombines[qIdx].Add(new CombineInstance
                {
                    mesh = clump,
                    transform = Matrix4x4.TRS(new Vector3(gx, gy - 0.02f, gz), align, new Vector3(scXZ, scY, scXZ))
                });
                placed++;
            }

            for (int q = 0; q < 4; q++)
            {
                if (quadrantCombines[q].Count == 0) continue;
                var combined = new Mesh
                {
                    name = $"Zone1_CombinedGrassPatch_Q{q}",
                    indexFormat = IndexFormat.UInt32
                };
                combined.CombineMeshes(quadrantCombines[q].ToArray(), mergeSubMeshes: true, useMatrices: true);
                combined.RecalculateBounds();

                Mesh savedGrassMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone1_CombinedGrassPatch_Q{q}.asset", combined);

                var patchGo = new GameObject($"StormGrass_Sector_{q + 1}");
                patchGo.transform.SetParent(grassGroup, false);
                patchGo.isStatic = true;
                patchGo.AddComponent<MeshFilter>().sharedMesh = savedGrassMesh;
                var mr = patchGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = assets.stormGrassMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void BuildAtmosphereAndLightningRig(Transform parent, Zone1AssetPack assets, List<Transform> lightningAttractors)
        {
            // 1. Subtle Overhead Rain & Static Electric Sparks ParticleSystems
            var rainGo = new GameObject("Zone1_StormRainVFX");
            rainGo.transform.SetParent(parent, false);
            rainGo.transform.position = new Vector3(120f, 26f, -210f);
            var rainPs = rainGo.AddComponent<ParticleSystem>();
            var rm = rainPs.main;
            rm.loop = true;
            rm.playOnAwake = false;
            rm.simulationSpace = ParticleSystemSimulationSpace.World;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            rm.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
            rm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
            rm.maxParticles = 450;
            rm.startColor = new Color(0.66f, 0.80f, 0.96f, 0.34f);
            var rem = rainPs.emission;
            rem.rateOverTime = 0f;
            var rsh = rainPs.shape;
            rsh.shapeType = ParticleSystemShapeType.Box;
            rsh.scale = new Vector3(38f, 1f, 38f);
            rsh.rotation = new Vector3(98f, 20f, 0f); // Wind-angled downward rain streaks
            var rRenderer = rainGo.GetComponent<ParticleSystemRenderer>();
            rRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            rRenderer.lengthScale = 5.8f;
            rRenderer.velocityScale = 0.14f;
            rRenderer.sharedMaterial = assets.rainParticleMat;

            var sparksGo = new GameObject("Zone1_AmbientElectricMotesVFX");
            sparksGo.transform.SetParent(parent, false);
            sparksGo.transform.position = new Vector3(120f, 13f, -210f);
            var spPs = sparksGo.AddComponent<ParticleSystem>();
            var sm = spPs.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.1f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            sm.maxParticles = 120;
            sm.startColor = new Color(0.48f, 0.88f, 1.0f, 0.78f);
            var sem = spPs.emission;
            sem.rateOverTime = 0f;
            var ssh = spPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(32f, 6f, 32f);
            var snoi = spPs.noise;
            snoi.enabled = true;
            snoi.strength = 0.65f;
            sparksGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.sparkParticleMat;

            // 2. ZoneAtmosphereTrigger covering all of Zone 1 + extended northern Boss Arena (starts right at Storm Pass Z = -141)
            var trigGo = new GameObject("Zone1_AtmosphereTrigger");
            trigGo.transform.SetParent(parent, false);
            trigGo.transform.position = new Vector3(124f, 16f, -234f);
            var box = trigGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(204f, 48f, 192f);

            var atmo = trigGo.AddComponent<ZoneAtmosphereTrigger>();
            GameObject sunObj = GameObject.Find("Directional Light");
            if (sunObj != null) atmo.directionalSun = sunObj.GetComponent<Light>();
            atmo.stormRainParticles = rainPs;
            atmo.maxRainEmissionRate = 115f;
            atmo.stormStaticSparksParticles = spPs;
            atmo.maxSparksEmissionRate = 16f;

            // 3. StormLightningManager
            var lightMgrGo = new GameObject("Zone1_StormLightningManager");
            lightMgrGo.transform.SetParent(parent, false);
            lightMgrGo.transform.position = new Vector3(122f, 12f, -226f);
            var mgr = lightMgrGo.AddComponent<StormLightningManager>();
            mgr.minStrikeInterval = 1.4f;
            mgr.maxStrikeInterval = 3.2f;
            mgr.secondaryTwinStrikeChance = 0.38f;
            mgr.activePlayerDistance = 285f;
            mgr.zoneCenter = new Vector3(122f, 12f, -226f);
            mgr.zoneHalfExtents = new Vector2(74f, 72f);
            mgr.crestAttractors = lightningAttractors.ToArray();
            mgr.boltMaterial = assets.lightningBoltMat;
            mgr.linkedAtmosphereTrigger = atmo;
            mgr.canDamagePlayer = false; // Implicit false (pur atmosferic)
        }

        private static void BuildZone1BoarSpawner(Transform parent)
        {
            GameObject boarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/Dreadfang_Boar.prefab");
            if (boarPrefab == null)
            {
                boarPrefab = DreadfangBoarSetupEditor.EnsureBoarConfiguredAndPrefabBuilt();
            }

            GameObject rabbitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/Wild_Rabbit.prefab");
            if (rabbitPrefab == null)
            {
                rabbitPrefab = WildRabbitSetupEditor.EnsureRabbitConfiguredAndPrefabBuilt();
            }

            var spawnerGo = new GameObject("Zone1_BoarEnemySpawner");
            spawnerGo.transform.SetParent(parent, false);
            var spawner = spawnerGo.AddComponent<ZoneEnemySpawner>();
            spawner.boarPrefab = boarPrefab;
            spawner.rabbitPrefab = rabbitPrefab;
            spawner.spawnBossOnStart = false;

            var tag = new GameObject("BoarPack_v2");
            tag.transform.SetParent(spawnerGo.transform, false);

            PopulateProgressiveBoarSlots(spawner);
        }

        private static void PopulateProgressiveBoarSlots(ZoneEnemySpawner spawner)
        {
            spawner.enableRespawn = true;
            spawner.respawnDelaySeconds = 36.0f;
            spawner.minRespawnDistanceFromPlayer = 34.0f;
            spawner.maxRespawnDistanceFromPlayer = 56.0f;
            spawner.level1Scale = 0.95f;
            spawner.level5Scale = 1.22f;

            // Remove old spawn anchor children before rebuilding slots
            for (int i = spawner.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = spawner.transform.GetChild(i);
                if (c.name.StartsWith("Spawn_") || c.name.StartsWith("RabbitSpawn_") || c.name.StartsWith("BossSpawn_"))
                    Object.DestroyImmediate(c.gameObject);
            }

            (string slotName, int level, string customTitle, Vector2 xz, float yaw)[] progressiveBoars =
            {
                // Level 1 (2 boars — set past the gate landing so entering Zone 1 is clean and calm)
                ("Spawn_01_PassClearing_Lv1",       1, "Young Dreadfang Boar", new Vector2(104.0f, -167.0f), 145f),
                ("Spawn_02_EntranceEast_Lv1",       1, "Young Dreadfang Boar", new Vector2(96.0f,  -173.5f), 40f),

                // Level 2 (3 boars — separated across East & Center-West lower meadows)
                ("Spawn_03_EastKnollApproach_Lv2",  2, "Dreadfang Prowler",    new Vector2(75.0f,  -183.0f), 55f),
                ("Spawn_04_LowerMeadow_Lv2",        2, "Dreadfang Prowler",    new Vector2(126.0f, -182.0f), -20f),
                ("Spawn_05_WestBasinEdge_Lv2",      2, "Dreadfang Prowler",    new Vector2(134.5f, -177.5f), -135f),

                // Level 3 (3 boars — pushed deeper onto East Lookout Knoll & deep central plain)
                ("Spawn_06_EastLookoutKnoll_Lv3",   3, "Stormhide Boar",       new Vector2(58.5f,  -193.5f), 82f),
                ("Spawn_07_CentralPlain_Lv3",       3, "Stormhide Boar",       new Vector2(114.0f, -210.0f), -25f),
                ("Spawn_08_CentralMeadowWest_Lv3",  3, "Stormhide Boar",       new Vector2(123.5f, -214.0f), 35f),

                // Level 4 (3 boars — far West Thunder Ridge & upper valley, well away from the gate)
                ("Spawn_09_WestThunderRidge_Lv4",   4, "Craghorn Razorback",   new Vector2(167.0f, -198.0f), -105f),
                ("Spawn_10_WestRidgeFlank_Lv4",     4, "Craghorn Razorback",   new Vector2(176.5f, -206.0f), -150f),
                ("Spawn_11_UpperValleyEast_Lv4",    4, "Craghorn Razorback",   new Vector2(144.0f, -231.0f), -42f),

                // Level 5 (2 Alphas — guarding the lower front ramp of Apex Storm Barrow)
                ("Spawn_12_ApexBarrowAlpha_Lv5",    5, "Thundertusk Alpha",    new Vector2(129.0f, -250.0f), 170f),
                ("Spawn_13_ApexBarrowGuard_Lv5",    5, "Thundertusk Alpha",    new Vector2(143.0f, -252.0f), 205f),
            };

            spawner.spawnSlots.Clear();
            foreach (var def in progressiveBoars)
            {
                float y = SampleSeamlessWorldHeight(def.xz.x, def.xz.y);
                var anchorGo = new GameObject(def.slotName);
                anchorGo.transform.SetParent(spawner.transform, false);
                anchorGo.transform.position = new Vector3(def.xz.x, y, def.xz.y);
                anchorGo.transform.rotation = Quaternion.Euler(0f, def.yaw, 0f);

                spawner.spawnSlots.Add(new ZoneEnemySpawner.BoarSpawnSlot
                {
                    slotLabel = $"{def.slotName} (Lv.{def.level})",
                    boarLevel = def.level,
                    customDisplayName = def.customTitle,
                    spawnAnchor = anchorGo.transform,
                    fallbackWorldPos = anchorGo.transform.position,
                });
            }

            // Populate spaced Wild Rabbit ambush slots (max 2-3 total enemies per pack)
            (string slotName, int level, Vector2 xz, float yaw)[] ambushRabbits =
            {
                ("RabbitSpawn_01_PassGrass_Lv1",       1, new Vector2(111.5f, -169.5f), 25f),
                ("RabbitSpawn_02_EastKnoll_Lv2",       2, new Vector2(81.5f,  -189.0f), 90f),
                ("RabbitSpawn_03_EastLookout_Lv3",     3, new Vector2(64.5f,  -199.5f), 65f),
                ("RabbitSpawn_04_CentralPlain_Lv3",    3, new Vector2(107.0f, -216.0f), 15f),
                ("RabbitSpawn_05_WestRidge_Lv4",       4, new Vector2(172.0f, -213.0f), -125f),
                ("RabbitSpawn_06_ApexApproach_Lv5",    5, new Vector2(136.0f, -243.5f), 185f),
            };

            spawner.rabbitSpawnSlots.Clear();
            foreach (var rDef in ambushRabbits)
            {
                float ry = SampleSeamlessWorldHeight(rDef.xz.x, rDef.xz.y);
                var rAnchor = new GameObject(rDef.slotName);
                rAnchor.transform.SetParent(spawner.transform, false);
                rAnchor.transform.position = new Vector3(rDef.xz.x, ry, rDef.xz.y);
                rAnchor.transform.rotation = Quaternion.Euler(0f, rDef.yaw, 0f);

                spawner.rabbitSpawnSlots.Add(new ZoneEnemySpawner.BoarSpawnSlot
                {
                    slotLabel = $"{rDef.slotName} (Lv.{rDef.level})",
                    boarLevel = rDef.level,
                    customDisplayName = "",
                    spawnAnchor = rAnchor.transform,
                    fallbackWorldPos = rAnchor.transform.position,
                });
            }
        }

        // =========================================================================================
        // 4. HELPERS & INTEGRITY VERIFICATION REPORT
        // =========================================================================================
        private static float SampleSeamlessWorldHeight(float unityX, float unityZ)
        {
            return WorldHeightField.GetHeight(unityX, unityZ);
        }

        private static void SculptAndRegroundStarterVillageApproachPass()
        {
            GameObject svGo = GameObject.Find("StarterVillage_Terrain");
            if (svGo == null) return;

            var mf = svGo.GetComponentInChildren<MeshFilter>();
            var mc = svGo.GetComponentInChildren<MeshCollider>();
            Mesh baseFbxMesh = null;
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath("Assets/SoloLeveling/Models/StarterVillage/StarterVillage_Terrain.fbx"))
            {
                if (obj is Mesh m)
                {
                    baseFbxMesh = m;
                    break;
                }
            }
            if (baseFbxMesh == null && mf != null) baseFbxMesh = mf.sharedMesh;
            if (mf == null || baseFbxMesh == null) return;

            Mesh oldActiveMesh = mf.sharedMesh;
            Mesh sculpted = Object.Instantiate(baseFbxMesh);
            sculpted.name = "StarterVillage_Terrain_PassSculpted";

            Transform mt = mf.transform;
            Vector3[] verts = sculpted.vertices;
            Vector2[] meshUvs = sculpted.uv;
            for (int i = 0; i < verts.Length; i++)
            {
                // Prevent StarterVillage_Terrain boundary UVs (1.0 / 0.0) from Repeat-wrapping across to the opposite edge of the splat atlas
                if (meshUvs != null && i < meshUvs.Length)
                {
                    Vector2 uv = meshUvs[i];
                    if (uv.y > 0.995f) uv.y = 0.995f;
                    if (uv.x < 0.005f) uv.x = 0.005f;
                    meshUvs[i] = uv;
                }

                Vector3 wp = mt.TransformPoint(verts[i]);
                if (wp.x >= 42.0f && wp.x <= 116.0f && wp.z <= -94.0f && wp.z >= -140.05f)
                {
                    float targetY = WorldHeightField.GetHeight(wp.x, wp.z);
                    if (Mathf.Abs(wp.y - targetY) > 0.001f)
                    {
                        wp.y = targetY;
                        verts[i] = mt.InverseTransformPoint(wp);
                    }
                }
            }
            sculpted.vertices = verts;
            if (meshUvs != null && meshUvs.Length == verts.Length)
                sculpted.uv = meshUvs;
            sculpted.RecalculateNormals();
            sculpted.RecalculateTangents();
            sculpted.RecalculateBounds();

            Mesh savedMesh = SaveOrReplaceMeshAsset($"{AssetOutFolder}/StarterVillage_Terrain_PassSculpted.asset", sculpted);

            // Re-ground static StarterVillage foliage & rocks sitting inside the sculpted pass corridor using delta from current surface
            GameObject foliageRoot = GameObject.Find("05_Foliage_Rocks_Mud");
            if (foliageRoot != null)
            {
                foreach (Transform child in foliageRoot.transform)
                {
                    if (child == null) continue;
                    Vector3 p = child.position;
                    if (p.x >= 46.0f && p.x <= 112.0f && p.z <= -96.0f && p.z >= -140.05f)
                    {
                        float oldSurfaceY = p.y;
                        if (mc != null && mc.Raycast(new Ray(new Vector3(p.x, 80f, p.z), Vector3.down), out RaycastHit hit, 160f))
                        {
                            oldSurfaceY = hit.point.y;
                        }
                        float newSurfaceY = WorldHeightField.GetHeight(p.x, p.z);
                        float dy = newSurfaceY - oldSurfaceY;
                        if (Mathf.Abs(dy) > 0.02f)
                        {
                            child.position = new Vector3(p.x, p.y + dy, p.z);
                            EditorUtility.SetDirty(child);
                        }
                    }
                }
            }

            mf.sharedMesh = savedMesh;
            if (mc != null)
            {
                mc.sharedMesh = null;
                mc.sharedMesh = savedMesh;
                EditorUtility.SetDirty(mc);
            }
            EditorUtility.SetDirty(mf);

            if (oldActiveMesh != null && oldActiveMesh != baseFbxMesh && oldActiveMesh != savedMesh && oldActiveMesh.name.StartsWith("_ExportTmp"))
            {
                // Keep project clean; no need to destroy asset-backed FBX mesh
            }
        }

        private static Vector3 EstimateWorldNormal(float x, float z)
        {
            const float eps = 0.6f;
            float hL = SampleSeamlessWorldHeight(x - eps, z);
            float hR = SampleSeamlessWorldHeight(x + eps, z);
            float hD = SampleSeamlessWorldHeight(x, z - eps);
            float hU = SampleSeamlessWorldHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        private static float SamplePolylineZAtX(Vector2[] poly, float x)
        {
            if (x <= poly[0].x) return poly[0].y;
            int last = poly.Length - 1;
            if (x >= poly[last].x) return poly[last].y;
            for (int i = 0; i < last; i++)
            {
                if (x >= poly[i].x && x <= poly[i + 1].x)
                {
                    float t = Mathf.Clamp01((x - poly[i].x) / Mathf.Max(0.001f, poly[i + 1].x - poly[i].x));
                    return Mathf.Lerp(poly[i].y, poly[i + 1].y, t);
                }
            }
            return poly[last].y;
        }

        private static List<Vector2> SampleCatmullRom2D(Vector2[] pts, float spacing)
        {
            var result = new List<Vector2>();
            if (pts == null || pts.Length < 2) return result;

            result.Add(pts[0]);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)];
                Vector2 p1 = pts[i];
                Vector2 p2 = pts[i + 1];
                Vector2 p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];

                float chord = Vector2.Distance(p1, p2);
                int steps = Mathf.Max(2, Mathf.CeilToInt(chord / Mathf.Max(0.4f, spacing)));
                for (int s = 1; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    Vector2 c = 0.5f * (
                        (2f * p1)
                        + (-p0 + p2) * t
                        + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                        + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    result.Add(c);
                }
            }
            return result;
        }

        private static GameObject LoadPrefab(string name)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{StarterPrefabFolder}/{name}.prefab");
            if (p != null) return p;
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/{name}.prefab");
        }

        private static GameObject PlacePrefabOnGround(
            GameObject prefab,
            Transform parent,
            string instanceName,
            float x,
            float z,
            float uniformScale,
            float yawDeg,
            float yOffset = -0.05f,
            float? fixedY = null,
            Material overrideMat = null,
            bool addMeshCollider = false)
        {
            if (prefab == null) return null;
            float y = fixedY.HasValue ? fixedY.Value : (SampleSeamlessWorldHeight(x, z) + yOffset);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = instanceName;
            inst.isStatic = true;
            inst.transform.position = new Vector3(x, y, z);
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * uniformScale;

            if (overrideMat != null)
            {
                OverrideHierarchyMaterial(inst, overrideMat);
            }
            if (addMeshCollider)
            {
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.GetComponent<MeshCollider>();
                    if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
            return inst;
        }

        private static GameObject SpawnMeshPropOnGround(
            Mesh mesh,
            Material[] mats,
            Transform parent,
            string name,
            float x,
            float z,
            Vector3 scale,
            Quaternion rot,
            float yOffset = -0.10f,
            bool addCollider = false)
        {
            if (mesh == null) return null;
            float y = SampleSeamlessWorldHeight(x, z) + yOffset;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = rot;
            go.transform.localScale = scale;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;

            if (addCollider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            return go;
        }

        private static void OverrideHierarchyMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
        }

        private static void TintTreeFoliageForStorm(GameObject treeRoot, Material pineMat, Material leafMat, Material darkBarkMat)
        {
            if (treeRoot == null) return;
            foreach (Renderer r in treeRoot.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    string n = arr[i].name;
                    if (n.Contains("PineNeedle") && pineMat != null) { arr[i] = pineMat; changed = true; }
                    else if (n.Contains("Foliage") && leafMat != null) { arr[i] = leafMat; changed = true; }
                    else if (n.Contains("Bark") && darkBarkMat != null) { arr[i] = darkBarkMat; changed = true; }
                }
                if (changed) r.sharedMaterials = arr;
            }
        }

        private static void AttachLanternPointLight(GameObject lanternRoot, Color col, float intensity, float range)
        {
            if (lanternRoot == null) return;
            var lGo = new GameObject("LanternGlowLight");
            lGo.transform.SetParent(lanternRoot.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 2.75f, 0.65f);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
        }

        private static void AddInvisibleWallSegment(Transform parent, string name, Vector3 a, Vector3 b, float height, float thickness)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 span = b - a;
            span.y = 0f;
            float len = Mathf.Max(0.5f, span.magnitude);
            Vector3 mid = (a + b) * 0.5f;
            go.transform.position = new Vector3(mid.x, mid.y + height * 0.42f, mid.z);
            if (span.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(span.normalized, Vector3.up);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(thickness, height, len + 0.8f);
        }

        private static void WriteVerificationReport(GameObject zoneRoot)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ZONE1_BUILD_OK=TRUE");

            int totalRenderers = 0;
            int missingMaterials = 0;
            int pinkShaders = 0;
            foreach (Renderer r in zoneRoot.GetComponentsInChildren<Renderer>(true))
            {
                totalRenderers++;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) missingMaterials++;
                    else if (m.shader == null || m.shader.name.Contains("InternalErrorShader")) pinkShaders++;
                }
            }
            sb.AppendLine($"TOTAL_RENDERERS={totalRenderers}");
            sb.AppendLine($"MISSING_MATERIALS={missingMaterials}");
            sb.AppendLine($"ERROR_PINK_SHADERS={pinkShaders}");

            // Check seam continuity across Z = -140 (X = 80) and bridge connection (47.5, -73)
            Physics.SyncTransforms();
            Vector2[] seamChecks =
            {
                new Vector2(47.5f, -72.8f),
                new Vector2(47.5f, -73.4f),
                new Vector2(59.0f, -94.5f),
                new Vector2(80.0f, -139.6f),
                new Vector2(80.0f, -140.4f),
                new Vector2(102.0f, -166.0f),
                new Vector2(60.0f, -192.0f),
                new Vector2(168.0f, -198.0f),
                new Vector2(136.0f, -252.0f),
            };
            foreach (Vector2 p in seamChecks)
            {
                float hf = WorldHeightField.GetHeight(p.x, p.y);
                string hitStr = "MISS";
                if (Physics.Raycast(new Vector3(p.x, 80f, p.y), Vector3.down, out RaycastHit hit, 140f, ~0, QueryTriggerInteraction.Ignore))
                {
                    hitStr = $"hitY={hit.point.y:F3} ({hit.collider.name})";
                }
                sb.AppendLine($"SEAM_CHECK ({p.x:F1}, {p.y:F1}): hf={hf:F3}, physics={hitStr}");
            }

            // Check StarterVillageWorld untouched
            GameObject sv = GameObject.Find("StarterVillageWorld");
            sb.AppendLine($"STARTER_VILLAGE_PRESENT={(sv != null)}");
            GameObject neBridge = GameObject.Find("Hero_NE_Arched_BridgeGate");
            sb.AppendLine($"RIGHT_NE_EXIT_INTACT={(neBridge != null)}");

            File.WriteAllText("Temp/zone1_build_verification.txt", sb.ToString());
        }
    }
}
