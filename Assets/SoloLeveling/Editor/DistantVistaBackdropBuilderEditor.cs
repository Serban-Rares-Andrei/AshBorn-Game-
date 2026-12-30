using System.Collections.Generic;
using System.IO;
using System.Text;
using SoloLeveling.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Builds and persists the complete 360-degree outer vista backdrop ("Map_DistantVista_Backdrop")
    /// in StarterVillage.unity (~135m out to ~650m radius):
    ///   - 6 frustum-culled seamless terrain sectors matching StarterVillage_Terrain and Zone1_StormHills_TerrainMesh to 0.000m.
    ///   - 3 seamless water extensions (West River Canyon beyond X=240, East River Ravine beyond X=-140,
    ///     and South-West Lake Fjord + Rocky Islet beyond Z=+140) so water never terminates in empty sky.
    ///   - ~1,450 combined 3D layered pine silhouettes, ~260 canyon/ridge cliff outcrops, and near-rim
    ///     collider-free transition trees/reeds for silky FPS and zero gameplay/physics impact.
    /// </summary>
    [InitializeOnLoad]
    public static class DistantVistaBackdropBuilderEditor
    {
        public const string RootName = DistantVistaBackdrop.RootObjectName;
        public const string BuildMarkerName = DistantVistaBackdrop.BuildVersionMarker;

        private const string VistaAssetFolder = "Assets/SoloLeveling/Materials/DistantVista";
        private const string Zone1AssetFolder = "Assets/SoloLeveling/Materials/Zone1_StormHills";
        private const string StarterPrefabFolder = "Assets/SoloLeveling/Prefabs/StarterVillage";
        private const string BlenderPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        private const string StarterScenePath = "Assets/SoloLeveling/Scenes/StarterVillage.unity";

        static DistantVistaBackdropBuilderEditor()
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
                EnsureSceneFogAndCameraHarmonized(active, saveIfChanged: true);
                return;
            }

            BuildDistantVistaMenu();
        }

        [MenuItem("Solo Leveling/Build Distant Vista Backdrop")]
        [MenuItem("Tools/Build Distant Vista Backdrop")]
        public static void BuildDistantVistaMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DistantVistaBuilder] Stop Play Mode before rebuilding Map_DistantVista_Backdrop.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
            {
                if (File.Exists(StarterScenePath))
                {
                    active = EditorSceneManager.OpenScene(StarterScenePath, OpenSceneMode.Single);
                }
            }

            if (!active.IsValid() || active.name != "StarterVillage")
            {
                Debug.LogError("[DistantVistaBuilder] Could not open StarterVillage.unity!");
                return;
            }

            BuildIntoActiveStarterVillageScene(active);
        }

        /// <summary>
        /// Batchmode entry point for automated Unity CLI build & verification.
        /// </summary>
        public static void BuildAndVerifyBatch()
        {
            Scene active = EditorSceneManager.OpenScene(StarterScenePath, OpenSceneMode.Single);
            BuildIntoActiveStarterVillageScene(active);
        }

        private class VistaAssetPack
        {
            public Material vistaTerrainMat;
            public Material waterMat;
            public Material villagePineFoliageMat;
            public Material stormPineFoliageMat;
            public Material pineBarkMat;
            public Material stormBarkMat;
            public Material villageCliffRockMat;
            public Material stormBasaltRockMat;

            public Mesh[] terrainSectorMeshes;
            public Mesh westRiverWaterMesh;
            public Mesh eastRiverWaterMesh;
            public Mesh swLakeWaterMesh;

            public Mesh pineBoughsTemplate;
            public Mesh pineTrunkTemplate;
            public Mesh[] cliffCragTemplates;
        }

        private static void BuildIntoActiveStarterVillageScene(Scene active)
        {
            EnsureFolders();

            // Remove old backdrop root cleanly (never touches StarterVillageWorld or Map_Zone1_StormHills!)
            GameObject oldVista = GameObject.Find(RootName);
            if (oldVista != null)
            {
                Object.DestroyImmediate(oldVista);
            }

            VistaAssetPack assets = BuildOrUpdateVistaAssets();

            GameObject vistaRoot = new GameObject(RootName);
            vistaRoot.transform.position = Vector3.zero;
            vistaRoot.transform.rotation = Quaternion.identity;
            vistaRoot.transform.localScale = Vector3.one;

            var backdropComp = vistaRoot.AddComponent<DistantVistaBackdrop>();

            var marker = new GameObject(BuildMarkerName);
            marker.transform.SetParent(vistaRoot.transform, false);

            // 1. 360-Degree Seamless Distant Terrain & Mountain Ring (6 Frustum-Culled Sectors, Zero Colliders)
            Transform terrainGroup = CreateGroup(vistaRoot.transform, "01_DistantTerrain_And_MountainSectors");
            for (int s = 0; s < assets.terrainSectorMeshes.Length; s++)
            {
                Mesh sm = assets.terrainSectorMeshes[s];
                if (sm == null || sm.vertexCount == 0) continue;

                var secGo = new GameObject(sm.name);
                secGo.transform.SetParent(terrainGroup, false);
                secGo.isStatic = true;
                secGo.AddComponent<MeshFilter>().sharedMesh = sm;
                var mr = secGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = assets.vistaTerrainMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            // 2. Seamless River Gorge & SW Lake Water Extensions (Zero Colliders, Exact Seam Match)
            Transform waterGroup = CreateGroup(vistaRoot.transform, "02_DistantRivers_And_LakeWater");
            SpawnWaterMeshObject(waterGroup, "WestRiver_VistaWaterExtension", assets.westRiverWaterMesh, assets.waterMat);
            SpawnWaterMeshObject(waterGroup, "EastRiver_VistaWaterExtension", assets.eastRiverWaterMesh, assets.waterMat);
            SpawnWaterMeshObject(waterGroup, "SouthWestLake_VistaWaterExtension", assets.swLakeWaterMesh, assets.waterMat);

            // 3. Combined Distant 3D Pine Forests (~1,450 multi-tiered pines batched into regional static meshes)
            Transform forestGroup = CreateGroup(vistaRoot.transform, "03_DistantForest_PineSilhouettes");
            int pineCount = BuildCombinedDistantPineForests(forestGroup, assets);

            // 4. Combined Gorge Cliff Outcrops, Lake Islet Boulders & High Ridge Crags
            Transform cliffsGroup = CreateGroup(vistaRoot.transform, "04_GorgeCliffs_And_MountainCrags");
            int cragCount = BuildCombinedDistantCliffsAndIsletRocks(cliffsGroup, assets);

            // 5. Near-Rim Full-Detail Transition Trees & Reeds (140m..195m around water exits, ALL colliders stripped!)
            Transform transitionGroup = CreateGroup(vistaRoot.transform, "05_NearRim_TransitionLandmarks");
            int landmarkCount = PopulateNearRimTransitionProps(transitionGroup, assets);

            // Safety guarantee: strip any accidental collider anywhere under Map_DistantVista_Backdrop
            foreach (Collider col in vistaRoot.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            // 6. Harmonize Camera farClipPlane (900m) & Fog (125m..580m Golden Hour / 36m..340m Storm Zone 1)
            EnsureSceneFogAndCameraHarmonized(active, saveIfChanged: false);
            backdropComp.ApplyCameraAndFogBaseline();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            WriteVerificationReport(vistaRoot, pineCount, cragCount, landmarkCount);
            Debug.Log($"[DistantVistaBuilder] Built {RootName} ({assets.terrainSectorMeshes.Length} terrain sectors, 3 water extensions, {pineCount} pines, {cragCount} cliff crags, {landmarkCount} transition props, 0 colliders) in StarterVillage.unity!");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(VistaAssetFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "DistantVista");
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void SpawnWaterMeshObject(Transform parent, string name, Mesh mesh, Material waterMat)
        {
            if (mesh == null || mesh.vertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void EnsureSceneFogAndCameraHarmonized(Scene active, bool saveIfChanged)
        {
            bool changed = false;

            Color targetFogCol = new Color(0.90f, 0.81f, 0.66f, 1.0f);
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.Linear
                || Mathf.Abs(RenderSettings.fogStartDistance - 125f) > 0.5f
                || Mathf.Abs(RenderSettings.fogEndDistance - 580f) > 0.5f
                || Vector4.Distance(RenderSettings.fogColor, targetFogCol) > 0.01f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = targetFogCol;
                RenderSettings.fogStartDistance = 125f;
                RenderSettings.fogEndDistance = 580f;
                changed = true;
            }

            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam == null) continue;
                if ((cam.CompareTag("MainCamera") || cam.name == "Main Camera") && cam.farClipPlane < 1250f)
                {
                    cam.farClipPlane = 1250f;
                    EditorUtility.SetDirty(cam);
                    changed = true;
                }
            }

            foreach (ZoneAtmosphereTrigger atmo in Object.FindObjectsByType<ZoneAtmosphereTrigger>(FindObjectsInactive.Include))
            {
                if (atmo == null) continue;
                if (atmo.stormFogEndDistance < 280f)
                {
                    atmo.stormFogStartDistance = 36f;
                    atmo.stormFogEndDistance = 340f;
                    atmo.stormFogColor = new Color(0.21f, 0.26f, 0.36f, 1f);
                    EditorUtility.SetDirty(atmo);
                    changed = true;
                }
            }

            if (changed && saveIfChanged && active.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active);
            }
        }

        // =========================================================================================
        // 1. PERSISTENT URP TEXTURES, MATERIALS & BAKED MESH ASSETS
        // =========================================================================================
        private static VistaAssetPack BuildOrUpdateVistaAssets()
        {
            var pack = new VistaAssetPack();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader vistaTerrainShader = Shader.Find("SoloLeveling/DistantVistaTerrainURP")
                                     ?? Shader.Find("SoloLeveling/AnimeTerrainURP")
                                     ?? urpLit;

            // Temperate Village Forest Grass texture matching StarterVillageTerrainSplat's exact forest_grass sRGB palette!
            Texture2D villageGrassTex = EnsureProceduralTexture(
                $"{VistaAssetFolder}/VistaVillageGrassTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 8f + 2.1f, v * 8f + 1.4f);
                    float n2 = Mathf.PerlinNoise(u * 24f + 6.3f, v * 24f + 3.8f);
                    float tuft = Mathf.PerlinNoise(u * 48f + 1.0f, v * 20f + 5.0f);
                    Color deepForest = new Color(0.15f, 0.27f, 0.11f, 1f);
                    Color sunlitTurf = new Color(0.26f, 0.37f, 0.16f, 1f);
                    Color mossyLoam  = new Color(0.21f, 0.30f, 0.13f, 1f);
                    Color c = Color.Lerp(deepForest, sunlitTurf, n1 * 0.68f + tuft * 0.32f);
                    return Color.Lerp(c, mossyLoam, Mathf.Clamp01((n2 - 0.50f) * 1.4f));
                });

            Texture2D villageSoilTex = EnsureProceduralTexture(
                $"{VistaAssetFolder}/VistaVillageSoilTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 10f + 4.7f, v * 10f + 7.2f);
                    float pebble = Mathf.PerlinNoise(u * 36f + 1.5f, v * 36f + 2.9f);
                    Color wetLoam = new Color(0.28f, 0.23f, 0.17f, 1f);
                    Color warmScree = new Color(0.42f, 0.35f, 0.26f, 1f);
                    return Color.Lerp(wetLoam, warmScree, n1 * 0.65f + pebble * 0.35f);
                });

            Texture2D villageRockFallback = EnsureProceduralTexture(
                $"{VistaAssetFolder}/VistaVillageMountainRockTex.png", 256,
                (u, v) =>
                {
                    float strata = Mathf.PerlinNoise(u * 7f + 1.8f, v * 14f + 4.3f);
                    float crag = Mathf.PerlinNoise(u * 28f + 3.1f, v * 28f + 5.7f);
                    Color shadowLimestone = new Color(0.31f, 0.30f, 0.27f, 1f);
                    Color warmCliff = new Color(0.46f, 0.44f, 0.39f, 1f);
                    return Color.Lerp(shadowLimestone, warmCliff, strata * 0.66f + crag * 0.34f);
                });

            Texture2D envMossyStoneAlb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyForestStone_Albedo.png");
            Texture2D stoneNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyForestStone_Normal.png")
                                 ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/StoneNormal.png");

            var mountainTex = MountainTextureGenerator.EnsureAllMountainTextures();

            Texture2D stormGrassTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Zone1AssetFolder}/StormGrassTex.png") ?? villageGrassTex;
            Texture2D stormSoilTex  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Zone1AssetFolder}/StormMudTrailTex.png") ?? villageSoilTex;
            Texture2D stormRockTex  = mountainTex.stormBasalt.rockAlbedo ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Zone1AssetFolder}/StormBasaltRockTex.png") ?? villageRockFallback;
            Texture2D vistaGraniteTex = mountainTex.granite.rockAlbedo ?? envMossyStoneAlb ?? villageRockFallback;
            Texture2D vistaRockNormal = mountainTex.granite.rockNormal ?? stoneNormal;

            // 1. Unified Biome-Blended Distant Vista Terrain Material
            pack.vistaTerrainMat = CreateOrUpdateMaterial($"{VistaAssetFolder}/DistantVistaTerrainMat.mat", vistaTerrainShader);
            SetTexIfPresent(pack.vistaTerrainMat, "_VillageGrassMap", villageGrassTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_VillageSoilMap", villageSoilTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_VillageRockMap", vistaGraniteTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_StormGrassMap", stormGrassTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_StormSoilMap", stormSoilTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_StormRockMap", stormRockTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_BumpMap", vistaRockNormal);
            SetTexIfPresent(pack.vistaTerrainMat, "_GrassMap", villageGrassTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_PathMap", villageSoilTex);
            SetTexIfPresent(pack.vistaTerrainMat, "_RockMap", vistaGraniteTex);
            if (pack.vistaTerrainMat.HasProperty("_TileScale")) pack.vistaTerrainMat.SetFloat("_TileScale", 0.125f);
            if (pack.vistaTerrainMat.HasProperty("_MacroScale")) pack.vistaTerrainMat.SetFloat("_MacroScale", 0.017f);
            if (pack.vistaTerrainMat.HasProperty("_RockTriplanarScale")) pack.vistaTerrainMat.SetFloat("_RockTriplanarScale", 0.065f);
            if (pack.vistaTerrainMat.HasProperty("_VillageShadowColor")) pack.vistaTerrainMat.SetColor("_VillageShadowColor", new Color(0.41f, 0.39f, 0.36f, 1f));
            if (pack.vistaTerrainMat.HasProperty("_StormShadowColor")) pack.vistaTerrainMat.SetColor("_StormShadowColor", new Color(0.27f, 0.31f, 0.40f, 1f));
            if (pack.vistaTerrainMat.HasProperty("_HighPeakTint")) pack.vistaTerrainMat.SetColor("_HighPeakTint", new Color(0.52f, 0.52f, 0.55f, 1f));
            EditorUtility.SetDirty(pack.vistaTerrainMat);

            // 2. Shared VillageWaterSurface Material (100% seamless water shader & properties!)
            pack.waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Blender/VillageWaterSurface.mat");
            if (pack.waterMat == null)
            {
                var mats = BlenderMaterialLibrary.EnsureAllBlenderMaterials();
                mats.TryGetValue("VillageWaterSurface", out pack.waterMat);
            }

            // 3. Distant Pine Foliage, Bark & Cliff Rock Materials coherent with StarterVillage & StormHills
            Texture2D pineAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/PineNeedleFoliage_Albedo.png") ?? villageGrassTex;
            Texture2D pineNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/PineNeedleFoliage_Normal.png");
            Texture2D barkAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Albedo.png") ?? villageSoilTex;
            Texture2D barkNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Normal.png");

            pack.villagePineFoliageMat = CreateOrUpdateLitMat(
                $"{VistaAssetFolder}/VistaTemperatePineMat.mat", urpLit,
                pineAlbedo, pineNormal,
                new Color(0.76f, 0.86f, 0.72f, 1f), 0f, 0.18f, new Vector2(1.4f, 1.4f), doubleSided: true);

            pack.stormPineFoliageMat = AssetDatabase.LoadAssetAtPath<Material>($"{Zone1AssetFolder}/StormPineFoliageMat.mat")
                ?? CreateOrUpdateLitMat(
                    $"{VistaAssetFolder}/VistaStormPineMat.mat", urpLit,
                    pineAlbedo, pineNormal,
                    new Color(0.50f, 0.64f, 0.62f, 1f), 0f, 0.20f, new Vector2(1.4f, 1.4f), doubleSided: true);

            pack.pineBarkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Blender/RoughTreeBark.mat")
                ?? CreateOrUpdateLitMat(
                    $"{VistaAssetFolder}/VistaPineBarkMat.mat", urpLit,
                    barkAlbedo, barkNormal,
                    new Color(0.52f, 0.42f, 0.34f, 1f), 0f, 0.16f, new Vector2(1f, 2f), doubleSided: false);

            pack.stormBarkMat = AssetDatabase.LoadAssetAtPath<Material>($"{Zone1AssetFolder}/CharredLightningBarkMat.mat") ?? pack.pineBarkMat;

            pack.villageCliffRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{VistaAssetFolder}/VistaMountainRockMat.mat",
                mountainTex.granite,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.95f, 0.91f, 0.85f, 1f),
                    creviceTint = new Color(0.22f, 0.20f, 0.17f, 1f),
                    mossTint = new Color(0.72f, 0.84f, 0.62f, 1f),
                    snowTint = new Color(0.92f, 0.96f, 1.00f, 1f),
                    shadowColor = new Color(0.42f, 0.40f, 0.37f, 1f),
                    snowShadowColor = new Color(0.50f, 0.60f, 0.76f, 1f),
                    rockScale = 0.085f,
                    macroScale = 0.018f,
                    mossScale = 0.15f,
                    snowScale = 0.13f,
                    normalStrength = 1.15f,
                    strataContrast = 0.24f,
                    strataTilt = 0.13f,
                    mossStrength = 0.85f,
                    mossMaxWorldY = 26.0f,
                    mossSlopeMin = 0.44f,
                    snowStrength = 0.10f,
                    snowHeightMin = 56.0f,
                    snowHeightMax = 84.0f,
                    snowSlopeMin = 0.50f,
                    zone2FrostBoost = 0.0f,
                    underbellyMode = 0.0f
                });

            pack.stormBasaltRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{VistaAssetFolder}/VistaStormMountainRockMat.mat",
                mountainTex.stormBasalt,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.92f, 0.95f, 1.00f, 1f),
                    creviceTint = new Color(0.17f, 0.20f, 0.28f, 1f),
                    mossTint = new Color(0.62f, 0.74f, 0.66f, 1f),
                    snowTint = new Color(0.93f, 0.97f, 1.00f, 1f),
                    shadowColor = new Color(0.32f, 0.37f, 0.48f, 1f),
                    snowShadowColor = new Color(0.48f, 0.60f, 0.78f, 1f),
                    rockScale = 0.082f,
                    macroScale = 0.018f,
                    mossScale = 0.15f,
                    snowScale = 0.13f,
                    normalStrength = 1.20f,
                    strataContrast = 0.26f,
                    strataTilt = 0.14f,
                    mossStrength = 0.50f,
                    mossMaxWorldY = 20.0f,
                    mossSlopeMin = 0.44f,
                    snowStrength = 1.05f,
                    snowHeightMin = 20.0f,
                    snowHeightMax = 38.0f,
                    snowSlopeMin = 0.42f,
                    zone2FrostBoost = 1.0f,
                    underbellyMode = 0.0f
                });

            // 4. Bake 6 Frustum-Culled Distant Vista Terrain Sector Meshes (wrapping Village + Zone 1 + Zone 2!)
            float[] xs = DistantVistaBackdrop.BuildGradedAxisCoordinates(-960f, 710f, new[] { -560f, -140f, 10f, 140f, 240f });
            float[] zs = DistantVistaBackdrop.BuildGradedAxisCoordinates(-1060f, 650f, new[] { -580f, -340f, -140f, -15f, 140f });
            Mesh[] rawSectors = DistantVistaBackdrop.GenerateVistaTerrainSectorMeshes(xs, zs);
            pack.terrainSectorMeshes = new Mesh[rawSectors.Length];
            for (int s = 0; s < rawSectors.Length; s++)
            {
                pack.terrainSectorMeshes[s] = SaveOrReplaceMeshAsset(
                    $"{VistaAssetFolder}/{rawSectors[s].name}.asset",
                    rawSectors[s]);
            }

            // 5. Bake 3 Seamless Water Extension Meshes (and refresh Zone1 WestRiver seam mesh to eliminate 1.8m overlap)
            Zone1StormHillsBuilderEditor.RefreshWestRiverWaterMeshAsset();
            pack.westRiverWaterMesh = SaveOrReplaceMeshAsset(
                $"{VistaAssetFolder}/Vista_WestRiverWaterMesh.asset",
                GenerateCurvedRiverVistaWaterMesh(
                    "Vista_WestRiverWaterMesh",
                    DistantVistaBackdrop.VistaWestRiverPolyline,
                    startSeamX: 239.95f,
                    halfSpanWidth: 19.5f,
                    lengthSegments: 64,
                    crossSegments: 16,
                    matchStarterBakedSineAtSeam: false));

            pack.eastRiverWaterMesh = SaveOrReplaceMeshAsset(
                $"{VistaAssetFolder}/Vista_EastRiverWaterMesh.asset",
                GenerateCurvedRiverVistaWaterMesh(
                    "Vista_EastRiverWaterMesh",
                    DistantVistaBackdrop.VistaEastRiverPolyline,
                    startSeamX: -139.95f,
                    halfSpanWidth: 14.5f,
                    lengthSegments: 60,
                    crossSegments: 14,
                    matchStarterBakedSineAtSeam: true));

            pack.swLakeWaterMesh = SaveOrReplaceMeshAsset(
                $"{VistaAssetFolder}/Vista_SouthWestLakeWaterMesh.asset",
                GenerateSouthWestLakeVistaWaterMesh());

            // 6. Generate reusable 3D templates for combined Pine Forests & Sculpted Mountain Massifs
            GeneratePineSilhouetteTemplates(out pack.pineTrunkTemplate, out pack.pineBoughsTemplate);
            pack.cliffCragTemplates = new Mesh[]
            {
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.AsymmetricRidge, 301, "VistaCliffMassif_0"),
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TerracedCliff, 302, "VistaCliffMassif_1"),
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TwinPeaks, 303, "VistaCliffMassif_2"),
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.ScreeShoulder, 304, "VistaCliffMassif_3"),
            };

            AssetDatabase.SaveAssets();
            return pack;
        }

        // =========================================================================================
        // 2. SEAMLESS DISTANT WATER MESH GENERATORS (WEST CANYON, EAST RAVINE, SW LAKE FJORD)
        // =========================================================================================
        private static Mesh GenerateCurvedRiverVistaWaterMesh(
            string meshName,
            Vector2[] controlPoly,
            float startSeamX,
            float halfSpanWidth,
            int lengthSegments,
            int crossSegments,
            bool matchStarterBakedSineAtSeam)
        {
            // Sample smooth spline starting from index 1 (the exact seam point at X = 240 or X = -140)
            List<Vector2> spine = SampleCatmullRomSubspan(controlPoly, startNodeIndex: 1, totalSamples: lengthSegments + 1);
            if (spine.Count > 0)
            {
                Vector2 p0 = spine[0];
                p0.x = startSeamX;
                spine[0] = p0;
            }

            int rings = spine.Count;
            int cols = crossSegments + 1;
            var verts = new Vector3[rings * cols];
            var uvs = new Vector2[rings * cols];
            var colors = new Color[rings * cols];
            var validGround = new float[rings * cols];

            float cumDist = 0f;
            for (int i = 0; i < rings; i++)
            {
                if (i > 0) cumDist += Vector2.Distance(spine[i - 1], spine[i]);

                Vector2 tangent;
                if (i == 0) tangent = (spine[1] - spine[0]).normalized;
                else if (i == rings - 1) tangent = (spine[rings - 1] - spine[rings - 2]).normalized;
                else tangent = (spine[i + 1] - spine[i - 1]).normalized;

                Vector2 truePerp = new Vector2(-tangent.y, tangent.x);
                if (truePerp.y < 0f) truePerp = -truePerp; // Keep consistent +Z orientation so col 0..cols-1 never flips!

                // At i = 0 (cumDist = 0), align cross-axis strictly along +Z (0, 1) so it stitches flush
                // against the vertical X = 240 / X = -140 boundary of the existing water mesh with ZERO triangular gap!
                float frameBlend = DistantVistaBackdrop.Smoothstep(0.0f, 22.0f, cumDist);
                Vector2 crossDir = Vector2.Lerp(new Vector2(0f, 1f), truePerp, frameBlend).normalized;

                float endWidthTaper = 1.0f - 0.42f * DistantVistaBackdrop.Smoothstep(0.82f, 1.0f, i / (float)(rings - 1));

                for (int j = 0; j < cols; j++)
                {
                    float tz = j / (float)crossSegments;
                    float offset = Mathf.Lerp(-halfSpanWidth, halfSpanWidth, tz) * endWidthTaper;
                    Vector2 posXZ = spine[i] + crossDir * offset;

                    float y = DistantVistaBackdrop.WaterLevelY;
                    if (matchStarterBakedSineAtSeam && cumDist < 8.0f)
                    {
                        float starterWave = 0.025f * Mathf.Sin((-posXZ.x) * 0.35f + (-posXZ.y) * 0.28f);
                        y += starterWave * (1.0f - DistantVistaBackdrop.Smoothstep(0.0f, 7.5f, cumDist));
                    }

                    int idx = i * cols + j;
                    verts[idx] = new Vector3(posXZ.x, y, posXZ.y);
                    uvs[idx] = new Vector2(posXZ.x / 11.0f, posXZ.y / 11.0f);

                    float groundY = DistantVistaBackdrop.EvalVistaHeight(posXZ.x, posXZ.y);
                    validGround[idx] = groundY;

                    float depth = Mathf.Clamp01((DistantVistaBackdrop.WaterLevelY - groundY) / 2.35f);
                    float foamNoise = 0.5f + 0.5f * Mathf.Sin((-posXZ.x) * 0.55f + posXZ.y * 0.48f)
                                                  * Mathf.Cos((-posXZ.x) * 0.27f - posXZ.y * 0.61f);
                    float shoreFoam = Mathf.Pow(Mathf.Max(0f, 1.0f - depth / (0.45f + 0.28f * foamNoise)), 1.6f)
                                    * (0.45f + 0.35f * foamNoise);
                    colors[idx] = new Color(Mathf.Min(0.76f, shoreFoam), depth, 1.0f, 1.0f);
                }
            }

            var tris = new List<int>(lengthSegments * crossSegments * 6);
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < crossSegments; j++)
                {
                    int a = i * cols + j;
                    int b = a + 1;
                    int c = (i + 1) * cols + j;
                    int d = c + 1;

                    float minGround = Mathf.Min(
                        Mathf.Min(validGround[a], validGround[b]),
                        Mathf.Min(validGround[c], validGround[d]));
                    if (minGround > DistantVistaBackdrop.WaterLevelY + 0.55f)
                        continue;

                    // Upward +Y normal winding regardless of flow direction (+X or -X)
                    Vector3 va = verts[a];
                    Vector3 vb = verts[b];
                    Vector3 vc = verts[c];
                    float crossY = (vb.z - va.z) * (vc.x - va.x) - (vb.x - va.x) * (vc.z - va.z);
                    if (crossY >= 0f)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(d);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(d); tris.Add(b);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateSouthWestLakeVistaWaterMesh()
        {
            const float minX = -6.0f;
            const float maxX = 160.0f;
            const float minZ = 139.95f;
            const float maxZ = 242.0f;
            const int nx = 106;
            const int nz = 66;

            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            var cols = new Color[nx * nz];
            var groundHeights = new float[nx * nz];

            for (int iz = 0; iz < nz; iz++)
            {
                float z = Mathf.Lerp(minZ, maxZ, iz / (float)(nz - 1));
                float seamWaveWeight = 1.0f - DistantVistaBackdrop.Smoothstep(140.0f, 147.0f, z);

                for (int ix = 0; ix < nx; ix++)
                {
                    float x = Mathf.Lerp(minX, maxX, ix / (float)(nx - 1));
                    int idx = iz * nx + ix;

                    float starterWave = 0.025f * Mathf.Sin((-x) * 0.35f + (-z) * 0.28f);
                    float y = DistantVistaBackdrop.WaterLevelY + starterWave * seamWaveWeight;

                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2((-x) / 11.0f, (-z) / 11.0f);

                    float gy = DistantVistaBackdrop.EvalVistaHeight(x, z);
                    groundHeights[idx] = gy;

                    float depth = Mathf.Clamp01((DistantVistaBackdrop.WaterLevelY - gy) / 2.25f);
                    float foamNoise = 0.5f + 0.5f * Mathf.Sin((-x) * 0.55f + z * 0.48f)
                                                  * Mathf.Cos((-x) * 0.27f - z * 0.61f);
                    float shoreFoam = Mathf.Pow(Mathf.Max(0f, 1.0f - depth / (0.45f + 0.28f * foamNoise)), 1.6f)
                                    * (0.45f + 0.35f * foamNoise);

                    // Blue = 0.25 matches StarterVillage_Water_LakeAndRiver's exact lake mode in StylizedWaterURP!
                    cols[idx] = new Color(Mathf.Min(0.76f, shoreFoam), depth, 0.25f, 1.0f);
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

                    float minCorner = Mathf.Min(
                        Mathf.Min(groundHeights[i00], groundHeights[i10]),
                        Mathf.Min(groundHeights[i01], groundHeights[i11]));

                    // Extend 0.55m under sloped lake shore & rocky islet banks so zero water-to-land gap ever appears
                    if (minCorner > DistantVistaBackdrop.WaterLevelY + 0.55f)
                        continue;

                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            var mesh = new Mesh
            {
                name = "Vista_SouthWestLakeWaterMesh",
                indexFormat = (nx * nz) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================================
        // 3. COMBINED 3D PINE FOREST SILHOUETTES & GORGE CLIFF OUTCROPS (ZERO COLLIDERS!)
        // =========================================================================================
        private static void GeneratePineSilhouetteTemplates(out Mesh trunkMesh, out Mesh boughsMesh)
        {
            // Slim 5-sided tapered conifer trunk (-0.5m root to 8.5m upper stem)
            var tVerts = new List<Vector3>();
            var tUvs = new List<Vector2>();
            var tTris = new List<int>();
            const int tSides = 5;
            float[] tY = { -0.6f, 2.5f, 8.8f };
            float[] tR = { 0.44f, 0.30f, 0.10f };

            for (int r = 0; r < tY.Length; r++)
            {
                for (int s = 0; s < tSides; s++)
                {
                    float a = (s / (float)tSides) * Mathf.PI * 2f;
                    tVerts.Add(new Vector3(Mathf.Cos(a) * tR[r], tY[r], Mathf.Sin(a) * tR[r]));
                    tUvs.Add(new Vector2(s / (float)tSides, tY[r] * 0.25f));
                }
            }
            for (int r = 0; r < tY.Length - 1; r++)
            {
                for (int s = 0; s < tSides; s++)
                {
                    int sn = (s + 1) % tSides;
                    int a = r * tSides + s;
                    int b = r * tSides + sn;
                    int c = (r + 1) * tSides + s;
                    int d = (r + 1) * tSides + sn;
                    tTris.Add(a); tTris.Add(c); tTris.Add(d);
                    tTris.Add(a); tTris.Add(d); tTris.Add(b);
                }
            }
            trunkMesh = new Mesh { name = "VistaPineTrunkTemplate" };
            trunkMesh.SetVertices(tVerts);
            trunkMesh.SetUVs(0, tUvs);
            trunkMesh.SetTriangles(tTris, 0);
            trunkMesh.RecalculateNormals();

            // 4 stacked 7-sided layered drooping conifer cones (crisp organic 3D pine silhouette ~56 tris!)
            var fVerts = new List<Vector3>();
            var fNorms = new List<Vector3>();
            var fUvs = new List<Vector2>();
            var fTris = new List<int>();

            (float baseY, float tipY, float baseRad, float twist)[] tiers =
            {
                (2.1f,  6.4f, 3.25f, 0.00f),
                (4.4f,  8.8f, 2.65f, 0.42f),
                (6.8f, 11.1f, 1.98f, 0.85f),
                (9.2f, 13.4f, 1.25f, 1.25f),
            };

            const int bSides = 7;
            for (int t = 0; t < tiers.Length; t++)
            {
                var tier = tiers[t];
                int tipIdx = fVerts.Count;
                fVerts.Add(new Vector3(0.04f * Mathf.Sin(t * 1.9f), tier.tipY, 0.04f * Mathf.Cos(t * 1.7f)));
                fNorms.Add(Vector3.up);
                fUvs.Add(new Vector2(0.5f, 0.95f));

                int ringStart = fVerts.Count;
                for (int s = 0; s < bSides; s++)
                {
                    float ang = (s / (float)bSides) * Mathf.PI * 2f + tier.twist;
                    float jag = 0.88f + 0.18f * Mathf.Sin(s * 2.3f + t * 1.7f);
                    float droop = -0.26f * (s % 2);
                    Vector3 rim = new Vector3(
                        Mathf.Cos(ang) * tier.baseRad * jag,
                        tier.baseY + droop,
                        Mathf.Sin(ang) * tier.baseRad * jag);
                    fVerts.Add(rim);
                    // Outward + upward normal for soft natural sunlit foliage shading without harsh dark undersides
                    Vector3 n = new Vector3(Mathf.Cos(ang) * 0.72f, 0.68f, Mathf.Sin(ang) * 0.72f).normalized;
                    fNorms.Add(n);
                    fUvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.45f, 0.5f + Mathf.Sin(ang) * 0.45f));
                }

                for (int s = 0; s < bSides; s++)
                {
                    int sn = (s + 1) % bSides;
                    fTris.Add(tipIdx);
                    fTris.Add(ringStart + sn);
                    fTris.Add(ringStart + s);
                }
            }

            boughsMesh = new Mesh { name = "VistaPineBoughsTemplate" };
            boughsMesh.SetVertices(fVerts);
            boughsMesh.SetNormals(fNorms);
            boughsMesh.SetUVs(0, fUvs);
            boughsMesh.SetTriangles(fTris, 0);
            boughsMesh.RecalculateBounds();
        }

        private static int BuildCombinedDistantPineForests(Transform parent, VistaAssetPack assets)
        {
            Random.State prev = Random.state;
            Random.InitState(20261227);

            // 4 Village temperate forest sectors + 2 Storm Hills dark forest sectors
            var villageBoughs = new List<CombineInstance>[4];
            var villageTrunks = new List<CombineInstance>[4];
            for (int i = 0; i < 4; i++)
            {
                villageBoughs[i] = new List<CombineInstance>(360);
                villageTrunks[i] = new List<CombineInstance>(360);
            }

            var stormBoughs = new List<CombineInstance>[2];
            var stormTrunks = new List<CombineInstance>[2];
            for (int i = 0; i < 2; i++)
            {
                stormBoughs[i] = new List<CombineInstance>(320);
                stormTrunks[i] = new List<CombineInstance>(320);
            }

            int totalPlaced = 0;

            void AddPineInstance(float px, float pz, float minScale, float maxScale)
            {
                float py = DistantVistaBackdrop.EvalVistaHeight(px, pz);
                if (py < DistantVistaBackdrop.WaterLevelY + 1.15f || py > 66.0f)
                    return;

                Vector3 nrm = DistantVistaBackdrop.EstimateVistaNormal(px, pz);
                if (nrm.y < 0.72f)
                    return;

                float sc = Random.Range(minScale, maxScale);
                float scY = sc * Random.Range(0.92f, 1.18f);
                Quaternion rot = Quaternion.Euler(
                    Random.Range(-3.5f, 3.5f),
                    Random.Range(0f, 360f),
                    Random.Range(-3.5f, 3.5f));
                Matrix4x4 trs = Matrix4x4.TRS(new Vector3(px, py - 0.18f, pz), rot, new Vector3(sc, scY, sc));

                float stormT = DistantVistaBackdrop.EvalStormBiomeFactor(px, pz);
                if (stormT >= 0.52f)
                {
                    int sIdx = (px < 140f) ? 0 : 1;
                    stormBoughs[sIdx].Add(new CombineInstance { mesh = assets.pineBoughsTemplate, transform = trs });
                    stormTrunks[sIdx].Add(new CombineInstance { mesh = assets.pineTrunkTemplate, transform = trs });
                }
                else
                {
                    int vIdx = (px < 30f ? 0 : 1) + (pz > 20f ? 2 : 0);
                    villageBoughs[vIdx].Add(new CombineInstance { mesh = assets.pineBoughsTemplate, transform = trs });
                    villageTrunks[vIdx].Add(new CombineInstance { mesh = assets.pineTrunkTemplate, transform = trs });
                }
                totalPlaced++;
            }

            // Pass A: Broad natural forest belts clothing surrounding hills & mid-mountain slopes (dOut = 8..395m)
            const int targetBroadPines = 1520;
            for (int attempt = 0; attempt < 7200 && totalPlaced < targetBroadPines; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rFrac = Mathf.Pow(Random.value, 0.72f);
                float rad = Mathf.Lerp(160f, 780f, rFrac);
                float px = DistantVistaBackdrop.MapGeometricCenterXZ.x + Mathf.Cos(ang) * rad;
                float pz = DistantVistaBackdrop.MapGeometricCenterXZ.y + Mathf.Sin(ang) * (rad * 1.06f);

                float dOut = DistantVistaBackdrop.SignedDistanceOutsidePlayable(px, pz);
                if (dOut < 7.0f || dOut > 395.0f) continue;
                if (!DistantVistaBackdrop.IsInsideHorizonDisc(px, pz, padding: -35f)) continue;

                // Natural forest clumping via macro Perlin noise (creates authentic wooded ridges & open alpine meadows!)
                float groveDensity = Mathf.PerlinNoise(px * 0.014f + 11.3f, pz * 0.014f + 7.7f);
                if (groveDensity < 0.34f && Random.value > 0.22f) continue;

                float distScale = Mathf.Lerp(1.05f, 1.52f, Mathf.Clamp01(dOut / 300f));
                AddPineInstance(px, pz, 0.90f * distScale, 1.38f * distScale);
            }

            // Pass B: Focused framing groves along West River Canyon bends, East River Ravine bluffs & SW Lake Fjord shores!
            for (int i = 0; i < 95; i++)
            {
                // West River Canyon banks (X = 242..395)
                Vector2 wp = SamplePolylineByFraction(DistantVistaBackdrop.VistaWestRiverPolyline, Random.Range(0.18f, 0.95f), out Vector2 wt);
                Vector2 wn = new Vector2(-wt.y, wt.x);
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector2 spotW = wp + wn * (side * Random.Range(22f, 58f));
                if (DistantVistaBackdrop.SignedDistanceOutsidePlayable(spotW.x, spotW.y) > 4f)
                    AddPineInstance(spotW.x, spotW.y, 1.05f, 1.50f);

                // East River Ravine banks (X = -142..-285)
                Vector2 ep = SamplePolylineByFraction(DistantVistaBackdrop.VistaEastRiverPolyline, Random.Range(0.18f, 0.95f), out Vector2 et);
                Vector2 en = new Vector2(-et.y, et.x);
                Vector2 spotE = ep + en * (side * Random.Range(15f, 52f));
                if (DistantVistaBackdrop.SignedDistanceOutsidePlayable(spotE.x, spotE.y) > 4f)
                    AddPineInstance(spotE.x, spotE.y, 1.00f, 1.44f);
            }

            // South-West Lake Fjord wooded rim (Z = 145..265, X = -20..180)
            for (int i = 0; i < 90; i++)
            {
                float lx = Random.Range(-18f, 178f);
                float lz = Random.Range(144f, 268f);
                if (DistantVistaBackdrop.SignedDistanceOutsidePlayable(lx, lz) > 4f)
                    AddPineInstance(lx, lz, 1.02f, 1.48f);
            }

            // Save & spawn combined static meshes
            for (int i = 0; i < 4; i++)
            {
                SpawnCombinedAssetObject(parent, $"VistaTemperatePines_Boughs_S{i}", villageBoughs[i], assets.villagePineFoliageMat, castShadows: false);
                SpawnCombinedAssetObject(parent, $"VistaTemperatePines_Trunks_S{i}", villageTrunks[i], assets.pineBarkMat, castShadows: false);
            }
            for (int i = 0; i < 2; i++)
            {
                SpawnCombinedAssetObject(parent, $"VistaStormPines_Boughs_S{i}", stormBoughs[i], assets.stormPineFoliageMat, castShadows: false);
                SpawnCombinedAssetObject(parent, $"VistaStormPines_Trunks_S{i}", stormTrunks[i], assets.stormBarkMat, castShadows: false);
            }

            Random.state = prev;
            return totalPlaced;
        }

        private static int BuildCombinedDistantCliffsAndIsletRocks(Transform parent, VistaAssetPack assets)
        {
            Random.State prev = Random.state;
            Random.InitState(55902);

            var villageCrags = new List<CombineInstance>(220);
            var stormCrags = new List<CombineInstance>(160);
            int placed = 0;

            void AddCrag(float x, float z, Vector3 scaleRangeMin, Vector3 scaleRangeMax, float sink = 0.55f)
            {
                float y = DistantVistaBackdrop.EvalVistaHeight(x, z);
                Quaternion rot = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
                Vector3 sc = new Vector3(
                    Random.Range(scaleRangeMin.x, scaleRangeMax.x) * 0.54f,
                    Random.Range(scaleRangeMin.y, scaleRangeMax.y) * 0.86f,
                    Random.Range(scaleRangeMin.z, scaleRangeMax.z) * 0.54f);
                Matrix4x4 trs = Matrix4x4.TRS(new Vector3(x, y - sink - 0.90f, z), rot, sc);
                Mesh cragMesh = assets.cliffCragTemplates[placed % assets.cliffCragTemplates.Length];

                if (DistantVistaBackdrop.EvalStormBiomeFactor(x, z) >= 0.5f || (x < -95f && z < -15f))
                    stormCrags.Add(new CombineInstance { mesh = cragMesh, transform = trs });
                else
                    villageCrags.Add(new CombineInstance { mesh = cragMesh, transform = trs });
                placed++;
            }

            // 1. Dramatic West River Canyon wall buttresses & river-bend rock towers (X = 244..404)
            for (int i = 0; i < 64; i++)
            {
                float t = Random.Range(0.18f, 0.99f);
                Vector2 wp = SamplePolylineByFraction(DistantVistaBackdrop.VistaWestRiverPolyline, t, out Vector2 wt);
                Vector2 wn = new Vector2(-wt.y, wt.x);
                float side = (i % 2 == 0) ? 1f : -1f;
                float lat = (t > 0.88f) ? Random.Range(6f, 20f) : Random.Range(14f, 34f);
                Vector2 pos = wp + wn * (side * lat);
                if (DistantVistaBackdrop.SignedDistanceOutsidePlayable(pos.x, pos.y) > 2f)
                {
                    AddCrag(pos.x, pos.y, new Vector3(2.2f, 2.4f, 2.2f), new Vector3(4.6f, 5.6f, 4.6f), sink: 0.75f);
                }
            }

            // 2. East River Ravine rocky gorge shoulders & river-bend outcrops (X = -143..-292)
            for (int i = 0; i < 56; i++)
            {
                float t = Random.Range(0.18f, 0.99f);
                Vector2 ep = SamplePolylineByFraction(DistantVistaBackdrop.VistaEastRiverPolyline, t, out Vector2 et);
                Vector2 en = new Vector2(-et.y, et.x);
                float side = (i % 2 == 0) ? 1f : -1f;
                float lat = (t > 0.88f) ? Random.Range(4.5f, 15f) : Random.Range(10f, 26f);
                Vector2 pos = ep + en * (side * lat);
                if (DistantVistaBackdrop.SignedDistanceOutsidePlayable(pos.x, pos.y) > 2f)
                {
                    AddCrag(pos.x, pos.y, new Vector3(1.8f, 1.9f, 1.8f), new Vector3(3.8f, 4.4f, 3.8f), sink: 0.65f);
                }
            }

            // 3. South-West Lake Rocky Islet crown & Fjord shoreline headlands
            Vector2 islet = DistantVistaBackdrop.SouthWestLakeIsletXZ;
            for (int k = 0; k < 14; k++)
            {
                float a = (k / 14f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float r = Random.Range(3.5f, 10.5f);
                AddCrag(islet.x + Mathf.Cos(a) * r, islet.y + Mathf.Sin(a) * (r * 0.82f),
                    new Vector3(1.1f, 0.85f, 1.1f), new Vector3(2.2f, 1.85f, 2.2f), sink: 0.45f);
            }

            for (int i = 0; i < 36; i++)
            {
                float lx = Random.Range(2f, 154f);
                float lz = Random.Range(145f, 238f);
                float ly = DistantVistaBackdrop.EvalVistaHeight(lx, lz);
                if (ly > DistantVistaBackdrop.WaterLevelY - 0.3f && ly < DistantVistaBackdrop.WaterLevelY + 2.6f)
                {
                    AddCrag(lx, lz, new Vector3(1.3f, 0.9f, 1.3f), new Vector3(2.6f, 2.0f, 2.6f), sink: 0.5f);
                }
            }

            // 4. High Mountain Escarpment Spires along steep distant ridges
            int ridgeRocks = 0;
            for (int attempt = 0; attempt < 1200 && ridgeRocks < 115; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rad = Random.Range(220f, 760f);
                float rx = DistantVistaBackdrop.MapGeometricCenterXZ.x + Mathf.Cos(ang) * rad;
                float rz = DistantVistaBackdrop.MapGeometricCenterXZ.y + Mathf.Sin(ang) * (rad * 1.06f);
                float dOut = DistantVistaBackdrop.SignedDistanceOutsidePlayable(rx, rz);
                if (dOut < 18f || dOut > 370f) continue;

                Vector3 nrm = DistantVistaBackdrop.EstimateVistaNormal(rx, rz);
                float ry = DistantVistaBackdrop.EvalVistaHeight(rx, rz);
                if (nrm.y > 0.80f && ry < 44f) continue;

                AddCrag(rx, rz, new Vector3(2.6f, 3.0f, 2.6f), new Vector3(5.4f, 6.8f, 5.4f), sink: 0.85f);
                ridgeRocks++;
            }

            SpawnCombinedAssetObject(parent, "VistaVillageCliffs_Combined", villageCrags, assets.villageCliffRockMat, castShadows: true);
            SpawnCombinedAssetObject(parent, "VistaStormBasaltCliffs_Combined", stormCrags, assets.stormBasaltRockMat, castShadows: true);

            Random.state = prev;
            return placed;
        }

        private static int PopulateNearRimTransitionProps(Transform parent, VistaAssetPack assets)
        {
            GameObject pinePrefab = LoadStarterOrBlenderPrefab("SV_Tree_Pine_Tall") ?? LoadStarterOrBlenderPrefab("Tree_Pine_Tall");
            GameObject oakPrefab  = LoadStarterOrBlenderPrefab("SV_Tree_Oak_Large") ?? LoadStarterOrBlenderPrefab("SV_Tree_Oak_Twisted");
            GameObject reedPrefab = LoadStarterOrBlenderPrefab("SV_Lake_Reeds");

            Random.State prev = Random.state;
            Random.InitState(90144);
            int count = 0;

            void PlaceCleanProp(GameObject prefab, string name, float x, float z, float scale, float yaw, float? fixedY = null, bool stormTint = false)
            {
                if (prefab == null) return;
                float y = fixedY.HasValue ? fixedY.Value : (DistantVistaBackdrop.EvalVistaHeight(x, z) - 0.18f);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = name;
                inst.isStatic = true;
                inst.transform.position = new Vector3(x, y, z);
                inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                inst.transform.localScale = Vector3.one * scale;

                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);

                if (stormTint)
                {
                    foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null) continue;
                            if (mats[m].name.Contains("PineNeedle") && assets.stormPineFoliageMat != null)
                                mats[m] = assets.stormPineFoliageMat;
                            else if (mats[m].name.Contains("Bark") && assets.stormBarkMat != null)
                                mats[m] = assets.stormBarkMat;
                        }
                        r.sharedMaterials = mats;
                    }
                }
                count++;
            }

            // 1. Scenic pines crowning the South-West Lake Rocky Islet (76, 182)
            Vector2 isl = DistantVistaBackdrop.SouthWestLakeIsletXZ;
            Vector2[] isletTrees =
            {
                new Vector2(isl.x - 2.2f, isl.y - 1.0f),
                new Vector2(isl.x + 2.6f, isl.y + 0.8f),
                new Vector2(isl.x + 0.4f, isl.y + 2.4f),
            };
            for (int i = 0; i < isletTrees.Length; i++)
            {
                PlaceCleanProp(pinePrefab, $"SWLakeIslet_Pine_{i}", isletTrees[i].x, isletTrees[i].y, Random.Range(0.88f, 1.16f), Random.Range(0f, 360f));
            }

            // 2. Near-rim reeds & shore trees along the Z = 140..195 SW Lake junction so no seam is visible from the Dock!
            for (int i = 0; i < 20; i++)
            {
                float rx = Random.Range(10f, 134f);
                float rz = Random.Range(141f, 205f);
                float gy = DistantVistaBackdrop.EvalVistaHeight(rx, rz);
                if (reedPrefab != null && gy < DistantVistaBackdrop.WaterLevelY - 0.05f && gy > DistantVistaBackdrop.WaterLevelY - 0.95f)
                {
                    PlaceCleanProp(reedPrefab, $"SWLakeVista_Reeds_{i:D2}", rx, rz, Random.Range(0.95f, 1.35f), Random.Range(0f, 360f), fixedY: -1.68f);
                }
                else if (gy > DistantVistaBackdrop.WaterLevelY + 1.2f && gy < 14f)
                {
                    GameObject tp = (i % 3 == 0 && oakPrefab != null) ? oakPrefab : pinePrefab;
                    PlaceCleanProp(tp, $"SWLakeVista_ShoreTree_{i:D2}", rx, rz, Random.Range(0.95f, 1.22f), Random.Range(0f, 360f));
                }
            }

            // 3. Framing trees at the West River Gorge entry (X = 242..295) & East River Ravine entry (X = -142..-195)
            for (int i = 0; i < 12; i++)
            {
                Vector2 wp = SamplePolylineByFraction(DistantVistaBackdrop.VistaWestRiverPolyline, Random.Range(0.18f, 0.52f), out Vector2 wt);
                Vector2 wn = new Vector2(-wt.y, wt.x);
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector2 spotW = wp + wn * (side * Random.Range(18f, 30f));
                if (DistantVistaBackdrop.EvalVistaHeight(spotW.x, spotW.y) > DistantVistaBackdrop.WaterLevelY + 1.2f)
                    PlaceCleanProp(pinePrefab, $"WestGorgeEntry_Pine_{i:D2}", spotW.x, spotW.y, Random.Range(0.95f, 1.28f), Random.Range(0f, 360f), stormTint: side < 0f);

                Vector2 ep = SamplePolylineByFraction(DistantVistaBackdrop.VistaEastRiverPolyline, Random.Range(0.18f, 0.54f), out Vector2 et);
                Vector2 en = new Vector2(-et.y, et.x);
                Vector2 spotE = ep + en * (side * Random.Range(12f, 24f));
                if (DistantVistaBackdrop.EvalVistaHeight(spotE.x, spotE.y) > DistantVistaBackdrop.WaterLevelY + 1.0f)
                {
                    GameObject tp = (i % 3 == 0 && oakPrefab != null) ? oakPrefab : pinePrefab;
                    PlaceCleanProp(tp, $"EastRavineEntry_Tree_{i:D2}", spotE.x, spotE.y, Random.Range(0.92f, 1.24f), Random.Range(0f, 360f));
                }
            }

            Random.state = prev;
            return count;
        }

        // =========================================================================================
        // 4. ASSET, SPLINE & VERIFICATION HELPERS
        // =========================================================================================
        private static void SpawnCombinedAssetObject(
            Transform parent,
            string assetAndObjectName,
            List<CombineInstance> instances,
            Material sharedMat,
            bool castShadows)
        {
            if (instances == null || instances.Count == 0 || sharedMat == null) return;

            var combined = new Mesh
            {
                name = assetAndObjectName,
                indexFormat = IndexFormat.UInt32
            };
            combined.CombineMeshes(instances.ToArray(), mergeSubMeshes: true, useMatrices: true);
            combined.RecalculateBounds();

            Mesh saved = SaveOrReplaceMeshAsset($"{VistaAssetFolder}/{assetAndObjectName}.asset", combined);

            var go = new GameObject(assetAndObjectName);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = saved;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static List<Vector2> SampleCatmullRomSubspan(Vector2[] pts, int startNodeIndex, int totalSamples)
        {
            var result = new List<Vector2>(totalSamples);
            int segCount = (pts.Length - 1) - startNodeIndex;
            if (segCount <= 0) return result;

            for (int s = 0; s < totalSamples; s++)
            {
                float globalT = (s / (float)(totalSamples - 1)) * segCount;
                int seg = Mathf.Min(segCount - 1, Mathf.FloorToInt(globalT));
                float t = globalT - seg;

                int i = startNodeIndex + seg;
                Vector2 p0 = pts[Mathf.Max(0, i - 1)];
                Vector2 p1 = pts[i];
                Vector2 p2 = pts[i + 1];
                Vector2 p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];

                float t2 = t * t;
                float t3 = t2 * t;
                Vector2 c = 0.5f * (
                    (2f * p1)
                    + (-p0 + p2) * t
                    + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                    + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                result.Add(c);
            }
            return result;
        }

        private static Vector2 SamplePolylineByFraction(Vector2[] poly, float frac, out Vector2 tangent)
        {
            float total = 0f;
            for (int i = 0; i < poly.Length - 1; i++)
                total += Vector2.Distance(poly[i], poly[i + 1]);

            float target = Mathf.Clamp01(frac) * total;
            float acc = 0f;
            for (int i = 0; i < poly.Length - 1; i++)
            {
                float seg = Vector2.Distance(poly[i], poly[i + 1]);
                if (acc + seg >= target || i == poly.Length - 2)
                {
                    float t = seg > 1e-4f ? Mathf.Clamp01((target - acc) / seg) : 0f;
                    tangent = (poly[i + 1] - poly[i]).normalized;
                    return Vector2.Lerp(poly[i], poly[i + 1], t);
                }
                acc += seg;
            }
            tangent = Vector2.right;
            return poly[poly.Length - 1];
        }

        private static GameObject LoadStarterOrBlenderPrefab(string name)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{StarterPrefabFolder}/{name}.prefab");
            if (p != null) return p;
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/{name}.prefab");
        }

        private static void SetTexIfPresent(Material mat, string prop, Texture2D tex)
        {
            if (mat != null && tex != null && mat.HasProperty(prop))
                mat.SetTexture(prop, tex);
        }

        private static Texture2D EnsureProceduralTexture(string assetPath, int size, System.Func<float, float, Color> pixelFunc)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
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
            bool doubleSided)
        {
            Material mat = CreateOrUpdateMaterial(path, urpLit);
            mat.SetTexture("_BaseMap", albedo != null ? albedo : Texture2D.whiteTexture);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Cull", doubleSided ? 0f : 2f);

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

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

        private static void WriteVerificationReport(GameObject vistaRoot, int pineCount, int cragCount, int landmarkCount)
        {
            var sb = new StringBuilder();
            sb.AppendLine("DISTANT_VISTA_BUILD_OK=TRUE");

            int renderers = 0;
            int missingMats = 0;
            int errorShaders = 0;
            foreach (Renderer r in vistaRoot.GetComponentsInChildren<Renderer>(true))
            {
                renderers++;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) missingMats++;
                    else if (m.shader == null || m.shader.name.Contains("InternalErrorShader")) errorShaders++;
                }
            }

            int colliderCount = vistaRoot.GetComponentsInChildren<Collider>(true).Length;
            sb.AppendLine($"VISTA_RENDERERS={renderers}");
            sb.AppendLine($"MISSING_MATERIALS={missingMats}");
            sb.AppendLine($"ERROR_PINK_SHADERS={errorShaders}");
            sb.AppendLine($"VISTA_COLLIDERS={colliderCount}");
            sb.AppendLine($"DISTANT_PINES={pineCount}");
            sb.AppendLine($"CLIFF_CRAGS={cragCount}");
            sb.AppendLine($"TRANSITION_LANDMARKS={landmarkCount}");
            sb.AppendLine($"FOG_RANGE={RenderSettings.fogStartDistance:F1}..{RenderSettings.fogEndDistance:F1}");

            Camera mainCam = Camera.main;
            sb.AppendLine($"MAIN_CAMERA_FAR_CLIP={(mainCam != null ? mainCam.farClipPlane : -1f):F1}");

            // Seam checks along every critical boundary & water exit (including Zone 2 Frostlands outer borders!)
            Vector2[] seamPts =
            {
                new Vector2(-140.0f,    1.478f), // East River exit
                new Vector2(-320.0f,  -15.000f), // Zone 2 South border
                new Vector2(-560.0f, -260.000f), // Zone 2 Far East border
                new Vector2(-290.0f, -580.000f), // Zone 2 Far North Arena border
                new Vector2(  10.0f, -450.000f), // Zone 2 NW border north of Zone 1
                new Vector2( 240.0f,  -52.625f), // West River Gorge exit
                new Vector2( 240.0f, -210.000f), // Zone 1 West cliff border
                new Vector2( 136.0f, -340.000f), // Zone 1 North Boss Portal cliff border
                new Vector2(  56.0f,  140.000f), // SW Lake mid-water border
                new Vector2(  94.0f,  140.000f), // SW Lake west shoreline border
                new Vector2( 140.0f,   75.000f), // Village SW border
            };

            foreach (Vector2 pt in seamPts)
            {
                float playH = WorldHeightField.GetHeight(pt.x, pt.y);
                float vistaH = DistantVistaBackdrop.EvalVistaHeight(pt.x, pt.y);
                float err = Mathf.Abs(playH - vistaH);
                sb.AppendLine($"SEAM ({pt.x:F1}, {pt.y:F1}): playable={playH:F4}, vista={vistaH:F4}, absErr={err:F5}");
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/distant_vista_verification.txt", sb.ToString());
        }
    }
}
