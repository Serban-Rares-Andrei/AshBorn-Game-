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
    /// Builds the complete Zone 2 map expansion ("Map_Zone2_Frostlands" — Ținutul Înghețat al Nordului, Lv. 5–15)
    /// in StarterVillage.unity beyond Hero_NE_Arched_BridgeGate (-29.5, -35.5, rotY = 38 deg),
    /// keeping StarterVillageWorld (SAT) and Map_Zone1_StormHills 100% untouched and intact.
    ///
    /// Pure Map Build (ZERO enemies, ZERO spawners, ZERO mini-boss/boss):
    ///   1. Vast 570m x 565m Nordic Valley (~2.8x larger than Zone 1) with 0.000m seam stitching &
    ///      towering dividing mountain wall separating Zone 1 from Zone 2.
    ///   2. Grand ~760m S-curve Viking road + lakeside branch trails.
    ///   3. ~124m x 112m Great Frost-Emerald Lake ("LAC", ~16m abyssal depth) with 22 calibrated
    ///      jumpable Giant Ice-Emerald Lilypads ("NUFĂR", 1.96m-2.95m jump gaps), timber docks & beached Viking Drakkar.
    ///   4. Fully Modular Circular Arena ("Zone2_CircularArenaIsland", 40m inner radius + 360° mountain ring +
    ///      29m-deep sculpted conical floating-island rock underbelly & independent MeshColliders).
    ///   5. Progressive frost/snow splatmap, dynamic player-following snowfall/blizzard ("Zone2AtmosphereTrigger"),
    ///      and rich non-interactive Viking decor (glowing Runestones, Dragon-Prow gates, watchtowers, flickering braziers, wind banners).
    /// </summary>
    [InitializeOnLoad]
    public static class Zone2FrostlandsBuilderEditor
    {
        public const string RootName = "Map_Zone2_Frostlands";
        public const string BuildMarkerName = "Zone2_BuildVersion_v7";
        public const string RenderVerifyMarkerFile = "Temp/zone2_renders/renders_v7_done.txt";

        private const string AssetOutFolder = "Assets/SoloLeveling/Materials/Zone2_Frostlands";
        private const string StarterPrefabFolder = "Assets/SoloLeveling/Prefabs/StarterVillage";
        private const string BlenderPrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        private const string StarterScenePath = "Assets/SoloLeveling/Scenes/StarterVillage.unity";

        static Zone2FrostlandsBuilderEditor()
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
            bool zone2UpToDate = existing != null && existing.transform.Find(BuildMarkerName) != null;

            GameObject vista = GameObject.Find(DistantVistaBackdrop.RootObjectName);
            bool vistaUpToDate = vista != null && vista.transform.Find(DistantVistaBackdrop.BuildVersionMarker) != null;

            if (!zone2UpToDate)
            {
                BuildZone2FrostlandsMenu();
                return;
            }

            if (!vistaUpToDate)
            {
                DistantVistaBackdropBuilderEditor.BuildDistantVistaMenu();
            }

            if (!File.Exists(RenderVerifyMarkerFile))
            {
                RenderZone2VerificationViewsMenu();
            }
        }

        [MenuItem("Solo Leveling/Build Zone 2 - Frostlands Map")]
        [MenuItem("Tools/Build Zone 2 - Frostlands Map")]
        public static void BuildZone2FrostlandsMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Zone2Builder] Stop Play Mode before rebuilding Map_Zone2_Frostlands.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
            {
                if (File.Exists(StarterScenePath))
                    active = EditorSceneManager.OpenScene(StarterScenePath, OpenSceneMode.Single);
            }

            if (!active.IsValid() || active.name != "StarterVillage")
            {
                Debug.LogError("[Zone2Builder] Could not open StarterVillage.unity!");
                return;
            }

            EnsureAssetFolders();

            // Remove old Map_Zone2_Frostlands cleanly (NEVER touches StarterVillageWorld or Map_Zone1_StormHills!)
            GameObject oldZone2 = GameObject.Find(RootName);
            if (oldZone2 != null)
            {
                Object.DestroyImmediate(oldZone2);
            }

            Zone2AssetPack assets = BuildOrUpdateZone2Assets();

            GameObject zoneRoot = new GameObject(RootName);
            zoneRoot.transform.position = Vector3.zero;
            zoneRoot.transform.rotation = Quaternion.identity;
            zoneRoot.transform.localScale = Vector3.one;

            var marker = new GameObject(BuildMarkerName);
            marker.transform.SetParent(zoneRoot.transform, false);

            // Section 01: Main Frostlands Terrain, Perimeter Barriers & Towering Dividing Mountains with Zone 1
            Transform terrainGroup = CreateGroup(zoneRoot.transform, "01_Frostlands_Terrain_And_BorderMountains");
            BuildTerrainAndBorderMountains(terrainGroup, assets);

            // Section 02: Bridge #2 Approach Seam & Grand Winding Viking S-Road
            Transform roadGroup = CreateGroup(zoneRoot.transform, "02_BridgeConnection_And_WindingVikingRoad");
            BuildBridgeheadAndWindingRoad(roadGroup, assets);

            // Section 03: Great Frost-Emerald Lake ("LAC"), 22 Jumpable Giant Lilypads ("NUFĂR"), Docks & Viking Drakkar
            Transform lakeGroup = CreateGroup(zoneRoot.transform, "03_GreatLake_JumpableLilypads_And_Drakkar");
            BuildGreatLakeLilypadsAndDrakkar(lakeGroup, assets);

            // Section 04: Modular Circular Arena Island ("Zone2_CircularArenaIsland") — Ready for Future Sky Levitation!
            Transform arenaParentGroup = CreateGroup(zoneRoot.transform, "04_Modular_CircularArena_Container");
            GameObject modularArenaIsland = BuildModularCircularArenaIsland(arenaParentGroup, assets);

            // Section 05: Living Non-Interactive Viking Decor, Watchtowers, Braziers, Runestones & Progressive Snow Forest
            Transform decorGroup = CreateGroup(zoneRoot.transform, "05_VikingDecor_Outposts_And_ProgressiveForest");
            BuildVikingDecorAndProgressiveForest(decorGroup, assets);

            // Section 06: Progressive Winter Atmosphere & Player-Following Snowfall / Blizzard Rig
            Transform atmoGroup = CreateGroup(zoneRoot.transform, "06_Zone2_ProgressiveWinterAtmosphere");
            BuildZone2WinterAtmosphereRig(atmoGroup, assets);

            // Rebuild DistantVistaBackdrop so outer horizon wraps cleanly around Zone 2 without overlapping meshes!
            DistantVistaBackdropBuilderEditor.BuildDistantVistaMenu();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            WriteVerificationReport(zoneRoot, modularArenaIsland);
            RenderZone2VerificationViewsMenu();

            Debug.Log("[Zone2Builder] Built and saved Map_Zone2_Frostlands in StarterVillage.unity (0 enemies, modular circular arena, 22 jumpable lilypads) with zero errors!");
        }

        private class Zone2AssetPack
        {
            public Material terrainMat;
            public Material frostLakeWaterMat;
            public Material roadRibbonMat;
            public Material glacierGraniteMat;
            public Material snowRockMat;
            public Material mountainRockMat;
            public Material arenaMountainRockMat;
            public Material arenaUnderbellyRockMat;
            public Material iceCrystalMat;
            public Material lilypadLeafMat;
            public Material lilypadFrostRimMat;
            public Material iceLotusGlowMat;
            public Material vikingDarkTimberMat;
            public Material vikingWeatheredPlankMat;
            public Material vikingRoofShingleMat;
            public Material vikingForgedIronMat;
            public Material vikingCarvedHornMat;
            public Material vikingRunestoneMat;
            public Material vikingRuneGlowMat;
            public Material vikingBannerWindMat;
            public Material vikingSailClothMat;
            public Material vikingShieldRedMat;
            public Material lanternAmberGlowMat;
            public Material brazierEmberMat;
            public Material nordicColdPineMat;
            public Material frostedMidPineMat;
            public Material snowLadenPineMat;
            public Material frostGrassBladeMat;
            public Material snowflakeParticleMat;
            public Material flameParticleMat;
            public Material smokeParticleMat;

            public Mesh mainTerrainMesh;
            public Mesh bridgeApproachRibbonMesh;
            public Mesh mainVikingRoadRibbonMesh;
            public Mesh southDockTrailRibbonMesh;
            public Mesh northDockTrailRibbonMesh;
            public Mesh greatLakeWaterMesh;
            public Mesh giantLilypadMesh;
            public Mesh iceLotusFlowerMesh;
            public Mesh modularArenaTopAndRimMesh;
            public Mesh modularArenaUnderbellyMesh;
            public Mesh mountainSpireMesh;
            public Mesh[] mountainMassifMeshes;
            public Mesh iceCrystalClusterMesh;
            public Mesh vikingRunestoneMesh;
            public Mesh bannerClothMesh;
            public Mesh frostGrassClumpMesh;
        }

        private static void EnsureAssetFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(AssetOutFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Zone2_Frostlands");
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // =========================================================================================
        // 1. PERSISTENT URP TEXTURES, MATERIALS & BAKED PROCEDURAL MESH ASSETS
        // =========================================================================================
        private static Zone2AssetPack BuildOrUpdateZone2Assets()
        {
            var pack = new Zone2AssetPack();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;
            Shader urpPartUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? urpUnlit;
            Shader frostTerrainShader = Shader.Find("SoloLeveling/Zone2FrostTerrainURP")
                                     ?? Shader.Find("SoloLeveling/AnimeTerrainURP")
                                     ?? urpLit;
            Shader waterShader = Shader.Find("SoloLeveling/StylizedWaterURP") ?? urpLit;
            Shader clothWindShader = Shader.Find("SoloLeveling/HeraldicClothWindURP") ?? urpLit;

            Texture2D coldGrassTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2ColdNordicGrassTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 8.5f + 2.3f, v * 8.5f + 5.1f);
                    float n2 = Mathf.PerlinNoise(u * 25f + 1.7f, v * 25f + 6.4f);
                    float blade = Mathf.PerlinNoise(u * 52f, v * 19f);
                    Color spruceMoss = new Color(0.12f, 0.22f, 0.18f, 1f);
                    Color coldTundra = new Color(0.20f, 0.30f, 0.25f, 1f);
                    Color frostLichen = new Color(0.25f, 0.33f, 0.34f, 1f);
                    Color c = Color.Lerp(spruceMoss, coldTundra, n1 * 0.68f + blade * 0.32f);
                    return Color.Lerp(c, frostLichen, Mathf.Clamp01((n2 - 0.54f) * 1.65f));
                });

            Texture2D frostRoadTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2FrostCobbleRoadTex.png", 256,
                (u, v) =>
                {
                    float n1 = Mathf.PerlinNoise(u * 11f + 4.1f, v * 11f + 2.8f);
                    float grit = Mathf.PerlinNoise(u * 36f + 3.0f, v * 36f + 7.0f);
                    float rime = Mathf.PerlinNoise(u * 22f + 9.2f, v * 22f + 1.5f);
                    Color nordicEarth = new Color(0.22f, 0.21f, 0.22f, 1f);
                    Color slateFlagstone = new Color(0.37f, 0.39f, 0.43f, 1f);
                    Color frostCrevice = new Color(0.62f, 0.70f, 0.78f, 1f);
                    Color c = Color.Lerp(nordicEarth, slateFlagstone, n1 * 0.65f + grit * 0.35f);
                    return Color.Lerp(c, frostCrevice, Mathf.Clamp01((rime - 0.66f) * 2.1f));
                });

            Texture2D glacierRockTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2GlacierGraniteTex.png", 256,
                (u, v) =>
                {
                    float strata = Mathf.PerlinNoise(u * 7.5f + 5.2f, v * 16f + 2.4f);
                    float crag = Mathf.PerlinNoise(u * 30f + 1.4f, v * 30f + 4.9f);
                    Color deepFjordSlate = new Color(0.16f, 0.19f, 0.25f, 1f);
                    Color coldGranite = new Color(0.34f, 0.39f, 0.47f, 1f);
                    Color iceVein = new Color(0.60f, 0.74f, 0.86f, 1f);
                    Color c = Color.Lerp(deepFjordSlate, coldGranite, strata * 0.70f + crag * 0.30f);
                    return Color.Lerp(c, iceVein, Mathf.Clamp01((strata * crag - 0.46f) * 2.4f));
                });

            Texture2D deepSnowTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2DeepAlpineSnowTex.png", 256,
                (u, v) =>
                {
                    float drift = Mathf.PerlinNoise(u * 7f + 3.7f, v * 7f + 8.1f);
                    float sparkle = Mathf.PerlinNoise(u * 42f + 2.2f, v * 42f + 5.5f);
                    Color shadowSnow = new Color(0.76f, 0.84f, 0.93f, 1f);
                    Color pureSnow = new Color(0.94f, 0.97f, 1.00f, 1f);
                    return Color.Lerp(shadowSnow, pureSnow, drift * 0.65f + sparkle * 0.35f);
                });

            Texture2D lilypadTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2FrostLilypadLeafTex.png", 256,
                (u, v) =>
                {
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float veins = Mathf.Abs(Mathf.Sin(ang * 11f));
                    float cell = Mathf.PerlinNoise(u * 18f + 1.1f, v * 18f + 3.3f);
                    Color deepJade = new Color(0.08f, 0.36f, 0.33f, 1f);
                    Color emeraldLeaf = new Color(0.16f, 0.56f, 0.48f, 1f);
                    Color frostRim = new Color(0.62f, 0.90f, 0.94f, 1f);
                    Color c = Color.Lerp(deepJade, emeraldLeaf, cell * 0.65f + (1f - veins) * 0.35f);
                    float rimT = Mathf.SmoothStep(0.72f, 0.98f, r);
                    return Color.Lerp(c, frostRim, rimT * 0.72f + (1f - veins) * 0.16f);
                });

            Texture2D bannerTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2VikingClanBannerTex.png", 128,
                (u, v) =>
                {
                    // Tattered V-notched Viking banner cutout at bottom hem (v < 0.16)
                    float vNotch = Mathf.Abs(u - 0.5f) * 0.24f;
                    float tearNoise = (Mathf.PerlinNoise(u * 18f + 2.4f, v * 12f) - 0.5f) * 0.06f;
                    float alpha = (v > (0.06f + vNotch + tearNoise)) ? 1f : 0f;

                    Color darkCrimson = new Color(0.46f, 0.10f, 0.12f, alpha);
                    Color midnightSlate = new Color(0.12f, 0.16f, 0.23f, alpha);
                    Color norseGold = new Color(0.86f, 0.68f, 0.28f, alpha);
                    Color frostDust = new Color(0.80f, 0.88f, 0.95f, alpha);

                    bool border = u < 0.11f || u > 0.89f || (v > 0.88f);
                    bool centerBand = Mathf.Abs(u - 0.5f) < 0.13f;
                    // Geometric Norse rune diamond motif in center
                    float runeDiamond = Mathf.Abs(u - 0.5f) * 1.4f + Mathf.Abs(v - 0.56f) * 1.1f;
                    bool isGoldRune = (Mathf.Abs(runeDiamond - 0.20f) < 0.032f) || (Mathf.Abs(u - 0.5f) < 0.022f && v > 0.36f && v < 0.76f);

                    Color col = centerBand ? midnightSlate : darkCrimson;
                    if (border || isGoldRune) col = norseGold;
                    float fabricWeave = Mathf.PerlinNoise(u * 38f, v * 38f) * 0.18f + 0.88f;
                    col.r *= fabricWeave; col.g *= fabricWeave; col.b *= fabricWeave;
                    col = Color.Lerp(col, frostDust, Mathf.Clamp01((1f - v) * 0.28f));
                    col.a = alpha;
                    return col;
                });

            Texture2D stoneNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyForestStone_Normal.png")
                                 ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/StoneNormal.png");
            Texture2D oakAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/AgedDarkOak_Albedo.png")
                               ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Albedo.png");
            Texture2D oakNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/AgedDarkOak_Normal.png")
                               ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Normal.png");
            Texture2D ashAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Exports/Textures/AgedAshWood_Albedo.png")
                               ?? oakAlbedo;
            Texture2D ashNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Exports/Textures/AgedAshWood_Normal.png")
                               ?? oakNormal;
            Texture2D barkAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Albedo.png");
            Texture2D barkNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/RoughTreeBark_Normal.png");
            Texture2D cobbleNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/MossyCobblestone_Normal.png") ?? stoneNormal;
            Texture2D pineAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Models/Environment/Textures/PineNeedleFoliage_Albedo.png") ?? coldGrassTex;
            Texture2D softGlowTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/SoloLeveling/Textures/SoftParticleGlow.png");

            Texture2D shingleTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2NorseRoofShingleTex.png", 256,
                (u, v) =>
                {
                    int row = Mathf.FloorToInt(v * 8f);
                    float rowV = (v * 8f) - row;
                    float stagger = (row % 2) * 0.5f;
                    float colU = Mathf.Repeat(u * 6f + stagger, 1f);
                    float seamH = Mathf.Clamp01(rowV * 6.0f);
                    float seamV = Mathf.Clamp01(Mathf.Min(colU, 1f - colU) * 14.0f);
                    float grain = Mathf.PerlinNoise(u * 28f + row * 1.7f, v * 12f);
                    Color slateWood = new Color(0.20f, 0.23f, 0.27f, 1f);
                    Color weatheredPine = new Color(0.32f, 0.30f, 0.28f, 1f);
                    Color c = Color.Lerp(slateWood, weatheredPine, grain * 0.72f + rowV * 0.22f);
                    float ao = 0.58f + 0.42f * (seamH * seamV);
                    return new Color(c.r * ao, c.g * ao, c.b * ao, 1f);
                });

            Texture2D shieldTex = EnsureProceduralTexture(
                $"{AssetOutFolder}/Zone2VikingClanShieldTex.png", 256,
                (u, v) =>
                {
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool q = (dx * dy) >= 0f;
                    float plankLine = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f));
                    float grain = Mathf.PerlinNoise(u * 32f, v * 8f) * 0.18f;
                    Color crimson = new Color(0.68f, 0.14f, 0.14f, 1f);
                    Color goldOchre = new Color(0.84f, 0.62f, 0.18f, 1f);
                    Color runeRing = new Color(0.24f, 0.25f, 0.28f, 1f);
                    Color c = q ? crimson : goldOchre;
                    if (r > 0.80f && r < 0.90f) c = Color.Lerp(c, runeRing, 0.85f);
                    c *= (0.86f + grain) * (0.74f + 0.26f * Mathf.Clamp01(plankLine * 4f));
                    c.a = 1f;
                    return c;
                });

            // 1. Progressive Frost & Snow Terrain Material
            pack.terrainMat = CreateOrUpdateMaterial($"{AssetOutFolder}/Zone2FrostTerrainMat.mat", frostTerrainShader);
            SetTex(pack.terrainMat, "_GrassMap", coldGrassTex);
            SetTex(pack.terrainMat, "_PathMap", frostRoadTex);
            SetTex(pack.terrainMat, "_RockMap", glacierRockTex);
            SetTex(pack.terrainMat, "_SnowMap", deepSnowTex);
            SetTex(pack.terrainMat, "_BumpMap", stoneNormal);
            if (pack.terrainMat.HasProperty("_TileScale")) pack.terrainMat.SetFloat("_TileScale", 0.135f);
            if (pack.terrainMat.HasProperty("_MacroScale")) pack.terrainMat.SetFloat("_MacroScale", 0.020f);
            if (pack.terrainMat.HasProperty("_ShadowColor")) pack.terrainMat.SetColor("_ShadowColor", new Color(0.28f, 0.35f, 0.46f, 1f));
            if (pack.terrainMat.HasProperty("_SnowShadowColor")) pack.terrainMat.SetColor("_SnowShadowColor", new Color(0.50f, 0.62f, 0.78f, 1f));
            if (pack.terrainMat.HasProperty("_IceTint")) pack.terrainMat.SetColor("_IceTint", new Color(0.64f, 0.82f, 0.96f, 1f));
            EditorUtility.SetDirty(pack.terrainMat);

            // 2. Stylized Deep Glacial Lake Water Material (copied from VillageWaterSurface so normal/ripple maps are identical!)
            Material baseVillageWater = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Blender/VillageWaterSurface.mat");
            pack.frostLakeWaterMat = CreateOrUpdateMaterial($"{AssetOutFolder}/Zone2FrostLakeWaterMat.mat", waterShader);
            if (baseVillageWater != null && baseVillageWater.shader == waterShader)
            {
                pack.frostLakeWaterMat.CopyPropertiesFromMaterial(baseVillageWater);
            }
            if (pack.frostLakeWaterMat.HasProperty("_ShallowColor"))
                pack.frostLakeWaterMat.SetColor("_ShallowColor", new Color(0.10f, 0.54f, 0.62f, 0.70f));
            if (pack.frostLakeWaterMat.HasProperty("_DeepColor"))
                pack.frostLakeWaterMat.SetColor("_DeepColor", new Color(0.02f, 0.13f, 0.26f, 0.95f));
            if (pack.frostLakeWaterMat.HasProperty("_HorizonColor"))
                pack.frostLakeWaterMat.SetColor("_HorizonColor", new Color(0.56f, 0.78f, 0.94f, 1.0f));
            if (pack.frostLakeWaterMat.HasProperty("_FoamColor"))
                pack.frostLakeWaterMat.SetColor("_FoamColor", new Color(0.84f, 0.94f, 1.00f, 0.76f));
            if (pack.frostLakeWaterMat.HasProperty("_CausticColor"))
                pack.frostLakeWaterMat.SetColor("_CausticColor", new Color(0.38f, 0.92f, 0.96f, 1.0f));
            EditorUtility.SetDirty(pack.frostLakeWaterMat);

            // 3. Road, Rock, Snow-Rock & Glacier Ice Crystal Materials
            pack.roadRibbonMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingRoadRibbonMat.mat", urpLit,
                frostRoadTex, cobbleNormal, new Color(0.76f, 0.80f, 0.86f, 1f), 0.02f, 0.34f, new Vector2(0.34f, 0.34f));

            pack.glacierGraniteMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2GlacierGraniteMat.mat", urpLit,
                glacierRockTex, stoneNormal, new Color(0.76f, 0.82f, 0.90f, 1f), 0.08f, 0.32f, new Vector2(1.5f, 1.5f));

            pack.snowRockMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2SnowCappedRockMat.mat", urpLit,
                deepSnowTex, stoneNormal, new Color(0.90f, 0.95f, 1.00f, 1f), 0.04f, 0.42f, new Vector2(1.2f, 1.2f));

            var mountainTex = MountainTextureGenerator.EnsureAllMountainTextures();
            pack.mountainRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{AssetOutFolder}/Zone2_MountainRockMat.mat",
                mountainTex.granite,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.92f, 0.95f, 1.00f, 1f),
                    creviceTint = new Color(0.18f, 0.22f, 0.30f, 1f),
                    mossTint = new Color(0.70f, 0.80f, 0.74f, 1f),
                    snowTint = new Color(0.94f, 0.97f, 1.00f, 1f),
                    shadowColor = new Color(0.32f, 0.39f, 0.52f, 1f),
                    snowShadowColor = new Color(0.50f, 0.62f, 0.79f, 1f),
                    rockScale = 0.082f,
                    macroScale = 0.018f,
                    mossScale = 0.15f,
                    snowScale = 0.13f,
                    normalStrength = 1.20f,
                    strataContrast = 0.24f,
                    strataTilt = 0.14f,
                    mossStrength = 0.80f,
                    mossMaxWorldY = 18.0f,
                    mossSlopeMin = 0.44f,
                    snowStrength = 1.15f,
                    snowHeightMin = 17.5f,
                    snowHeightMax = 34.0f,
                    snowSlopeMin = 0.38f,
                    zone2FrostBoost = 1.0f,
                    underbellyMode = 0.0f
                });

            pack.arenaMountainRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{AssetOutFolder}/Zone2_ArenaMountainRockMat.mat",
                mountainTex.granite,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.92f, 0.95f, 1.00f, 1f),
                    creviceTint = new Color(0.18f, 0.23f, 0.32f, 1f),
                    mossTint = new Color(0.70f, 0.78f, 0.74f, 1f),
                    snowTint = new Color(0.94f, 0.97f, 1.00f, 1f),
                    shadowColor = new Color(0.33f, 0.40f, 0.53f, 1f),
                    snowShadowColor = new Color(0.50f, 0.62f, 0.80f, 1f),
                    rockScale = 0.085f,
                    macroScale = 0.020f,
                    mossScale = 0.15f,
                    snowScale = 0.13f,
                    normalStrength = 1.22f,
                    strataContrast = 0.22f,
                    strataTilt = 0.15f,
                    mossStrength = 0.10f,
                    mossMaxWorldY = 14.0f,
                    mossSlopeMin = 0.50f,
                    snowStrength = 1.15f,
                    snowHeightMin = 24.0f,
                    snowHeightMax = 38.0f,
                    snowSlopeMin = 0.38f,
                    zone2FrostBoost = 1.0f,
                    underbellyMode = 0.0f
                });

            pack.arenaUnderbellyRockMat = MountainTextureGenerator.CreateOrUpdateMountainMaterial(
                $"{AssetOutFolder}/Zone2_ArenaUnderbellyRockMat.mat",
                mountainTex.granite,
                mountainTex.coldMossGravel,
                mountainTex.alpineSnow,
                new MountainTextureGenerator.MountainMaterialParams
                {
                    rockTint = new Color(0.94f, 0.96f, 1.00f, 1f),
                    creviceTint = new Color(0.16f, 0.20f, 0.28f, 1f),
                    mossTint = new Color(0.65f, 0.75f, 0.70f, 1f),
                    snowTint = new Color(0.93f, 0.97f, 1.00f, 1f),
                    shadowColor = new Color(0.34f, 0.41f, 0.54f, 1f),
                    snowShadowColor = new Color(0.48f, 0.60f, 0.78f, 1f),
                    rockScale = 0.052f,
                    macroScale = 0.014f,
                    mossScale = 0.14f,
                    snowScale = 0.12f,
                    normalStrength = 1.30f,
                    strataContrast = 0.34f,
                    strataTilt = 0.12f,
                    mossStrength = 0.0f,
                    mossMaxWorldY = 0.0f,
                    mossSlopeMin = 0.9f,
                    snowStrength = 0.0f,
                    snowHeightMin = 20.0f,
                    snowHeightMax = 34.0f,
                    snowSlopeMin = 0.42f,
                    zone2FrostBoost = 1.0f,
                    underbellyMode = 1.0f
                });

            pack.iceCrystalMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2GlacierCrystalMat.mat", urpLit,
                deepSnowTex, stoneNormal, new Color(0.52f, 0.84f, 0.98f, 1f), 0.14f, 0.88f, Vector2.one,
                emissive: true, emissionHdr: new Color(0.14f, 0.42f, 0.62f, 1f));

            // 4. Giant Frost-Emerald Lilypad & Glowing Ice-Lotus Materials
            pack.lilypadLeafMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2GiantLilypadLeafMat.mat", urpLit,
                lilypadTex, stoneNormal, new Color(0.88f, 0.98f, 0.95f, 1f), 0.06f, 0.56f, Vector2.one);

            pack.lilypadFrostRimMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2LilypadFrostRimMat.mat", urpLit,
                deepSnowTex, stoneNormal, new Color(0.68f, 0.94f, 0.96f, 1f), 0.10f, 0.76f, Vector2.one,
                emissive: true, emissionHdr: new Color(0.10f, 0.38f, 0.42f, 1f));

            pack.iceLotusGlowMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2IceLotusBlossomMat.mat", urpLit,
                null, null, new Color(0.42f, 0.98f, 0.88f, 1f), 0.05f, 0.82f, Vector2.one,
                emissive: true, emissionHdr: new Color(0.24f, 0.92f, 0.82f, 1f) * 2.2f, doubleSided: true);

            // 5. Viking Architecture, Drakkar, Runestone & Wind-Banner Materials (warm readable oak/ash textures!)
            pack.vikingDarkTimberMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingDarkTimberMat.mat", urpLit,
                oakAlbedo != null ? oakAlbedo : frostRoadTex, oakNormal,
                new Color(0.76f, 0.62f, 0.48f, 1f), 0.0f, 0.26f, new Vector2(1.4f, 2.2f));

            pack.vikingWeatheredPlankMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingFrostPlankMat.mat", urpLit,
                ashAlbedo != null ? ashAlbedo : frostRoadTex, ashNormal,
                new Color(0.88f, 0.78f, 0.66f, 1f), 0.0f, 0.28f, new Vector2(1.8f, 2.4f));

            pack.vikingRoofShingleMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingRoofShingleMat.mat", urpLit,
                shingleTex, oakNormal,
                new Color(0.86f, 0.90f, 0.94f, 1f), 0.04f, 0.24f, new Vector2(2.2f, 2.2f), doubleSided: true);

            pack.vikingForgedIronMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingForgedIronMat.mat", urpLit,
                glacierRockTex, stoneNormal, new Color(0.30f, 0.33f, 0.38f, 1f), 0.80f, 0.50f, Vector2.one);

            pack.vikingCarvedHornMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingCarvedHornMat.mat", urpLit,
                deepSnowTex, barkNormal, new Color(0.76f, 0.71f, 0.60f, 1f), 0.05f, 0.44f, Vector2.one);

            pack.vikingRunestoneMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingRunestoneGraniteMat.mat", urpLit,
                glacierRockTex, stoneNormal, new Color(0.44f, 0.48f, 0.56f, 1f), 0.10f, 0.35f, new Vector2(1.2f, 1.8f));

            pack.vikingRuneGlowMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingRuneInlayGlowMat.mat", urpLit,
                null, null, new Color(0.34f, 0.88f, 1.00f, 1f), 0.0f, 0.85f, Vector2.one,
                emissive: true, emissionHdr: new Color(0.24f, 0.82f, 1.00f, 1f) * 3.1f);

            pack.vikingBannerWindMat = CreateOrUpdateMaterial($"{AssetOutFolder}/Zone2VikingBannerWindMat.mat", clothWindShader);
            SetTex(pack.vikingBannerWindMat, "_BaseMap", bannerTex);
            if (pack.vikingBannerWindMat.HasProperty("_BaseColor")) pack.vikingBannerWindMat.SetColor("_BaseColor", Color.white);
            if (pack.vikingBannerWindMat.HasProperty("_WindSpeed")) pack.vikingBannerWindMat.SetFloat("_WindSpeed", 3.8f);
            if (pack.vikingBannerWindMat.HasProperty("_WindAmp")) pack.vikingBannerWindMat.SetFloat("_WindAmp", 0.085f);
            if (pack.vikingBannerWindMat.HasProperty("_FlutterAmp")) pack.vikingBannerWindMat.SetFloat("_FlutterAmp", 0.035f);
            EditorUtility.SetDirty(pack.vikingBannerWindMat);

            pack.vikingSailClothMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2DrakkarStripedSailMat.mat", urpLit,
                bannerTex, null, new Color(0.95f, 0.92f, 0.88f, 1f), 0.0f, 0.20f, new Vector2(2f, 1f), doubleSided: true);

            pack.vikingShieldRedMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingShieldCrimsonMat.mat", urpLit,
                shieldTex, ashNormal,
                new Color(0.96f, 0.94f, 0.92f, 1f), 0.08f, 0.38f, Vector2.one);

            pack.lanternAmberGlowMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2VikingLanternAmberMat.mat", urpLit,
                null, null, new Color(1.0f, 0.72f, 0.28f, 1f), 0.0f, 0.70f, Vector2.one,
                emissive: true, emissionHdr: new Color(1.0f, 0.65f, 0.22f, 1f) * 3.8f);

            pack.brazierEmberMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2BrazierEmberGlowMat.mat", urpLit,
                null, null, new Color(1.0f, 0.44f, 0.10f, 1f), 0.0f, 0.35f, Vector2.one,
                emissive: true, emissionHdr: new Color(1.0f, 0.42f, 0.08f, 1f) * 3.4f);

            // 6. Progressive Pine & Tundra Grass Materials (Cold Foothills -> Frosted Mid-Valley -> Snow-Laden North!)
            pack.nordicColdPineMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2ColdSprucePineMat.mat", urpLit,
                pineAlbedo, null, new Color(0.46f, 0.62f, 0.56f, 1f), 0.0f, 0.20f, Vector2.one, doubleSided: true);

            pack.frostedMidPineMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2FrostedPineMat.mat", urpLit,
                pineAlbedo, null, new Color(0.66f, 0.80f, 0.84f, 1f), 0.0f, 0.28f, Vector2.one, doubleSided: true);

            pack.snowLadenPineMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2SnowLadenPineMat.mat", urpLit,
                deepSnowTex, stoneNormal, new Color(0.90f, 0.95f, 1.00f, 1f), 0.02f, 0.38f, Vector2.one, doubleSided: true);

            pack.frostGrassBladeMat = CreateOrUpdateLitMat(
                $"{AssetOutFolder}/Zone2FrostTundraGrassMat.mat", urpLit,
                coldGrassTex, null, new Color(0.76f, 0.88f, 0.86f, 1f), 0.0f, 0.24f, Vector2.one, doubleSided: true);

            // 7. Snowfall, Fire & Smoke Particle Materials
            pack.snowflakeParticleMat = CreateOrUpdateParticleMat(
                $"{AssetOutFolder}/Zone2SnowflakeParticleMat.mat", urpPartUnlit, softGlowTex,
                new Color(0.92f, 0.97f, 1.00f, 0.86f), additive: false);

            pack.flameParticleMat = CreateOrUpdateParticleMat(
                $"{AssetOutFolder}/Zone2BrazierFlameParticleMat.mat", urpPartUnlit, softGlowTex,
                new Color(1.00f, 0.56f, 0.16f, 0.88f), additive: true);

            pack.smokeParticleMat = CreateOrUpdateParticleMat(
                $"{AssetOutFolder}/Zone2CampfireSmokeParticleMat.mat", urpPartUnlit, softGlowTex,
                new Color(0.64f, 0.70f, 0.78f, 0.28f), additive: false);

            // 8. Bake & Persist All Zone 2 Meshes
            pack.mainTerrainMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_Frostlands_MainTerrainMesh.asset",
                GenerateZone2MainTerrainMesh());

            pack.bridgeApproachRibbonMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_BridgeApproachRibbonMesh.asset",
                GenerateConformingRoadRibbonMesh("Zone2_BridgeApproachRibbonMesh", Zone2FrostlandsHeightField.BridgeApproachPath, halfWidth: 3.2f, stepMeters: 1.5f, blendBridgeStart: true));

            pack.mainVikingRoadRibbonMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_MainVikingRoadRibbonMesh.asset",
                GenerateConformingRoadRibbonMesh("Zone2_MainVikingRoadRibbonMesh", Zone2FrostlandsHeightField.MainVikingRoad, halfWidth: 4.4f, stepMeters: 2.2f, blendBridgeStart: false));

            pack.southDockTrailRibbonMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_SouthDockTrailRibbonMesh.asset",
                GenerateConformingRoadRibbonMesh("Zone2_SouthDockTrailRibbonMesh", Zone2FrostlandsHeightField.SouthLakeDockTrail, halfWidth: 2.9f, stepMeters: 1.8f, blendBridgeStart: false));

            pack.northDockTrailRibbonMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_NorthDockTrailRibbonMesh.asset",
                GenerateConformingRoadRibbonMesh("Zone2_NorthDockTrailRibbonMesh", Zone2FrostlandsHeightField.NorthLakeReturnTrail, halfWidth: 2.9f, stepMeters: 1.8f, blendBridgeStart: false));

            pack.greatLakeWaterMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_GreatLakeWaterMesh.asset",
                GenerateGreatLakeWaterMesh());

            pack.giantLilypadMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_GiantFrostLilypadMesh.asset",
                GenerateGiantFrostLilypadMesh());

            pack.iceLotusFlowerMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_IceLotusBlossomMesh.asset",
                GenerateIceLotusBlossomMesh());

            pack.modularArenaTopAndRimMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_ModularCircularArenaTopMesh.asset",
                GenerateModularCircularArenaTopAndRimMesh());

            pack.modularArenaUnderbellyMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_ModularCircularArenaUnderbellyMesh.asset",
                MountainMassifMeshGenerator.GenerateSculptedArenaUnderbellyMesh());

            pack.mountainSpireMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_AlpineMountainSpireMesh.asset",
                MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.AsymmetricRidge, 201, "Zone2_AlpineMountainSpireMesh"));

            pack.mountainMassifMeshes = new Mesh[]
            {
                pack.mountainSpireMesh,
                SaveOrReplaceMeshAsset(
                    $"{AssetOutFolder}/Zone2_MountainMassif_Terraced.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TerracedCliff, 202, "Zone2_MountainMassif_Terraced")),
                SaveOrReplaceMeshAsset(
                    $"{AssetOutFolder}/Zone2_MountainMassif_TwinPeaks.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.TwinPeaks, 203, "Zone2_MountainMassif_TwinPeaks")),
                SaveOrReplaceMeshAsset(
                    $"{AssetOutFolder}/Zone2_MountainMassif_Scree.asset",
                    MountainMassifMeshGenerator.GenerateMountainMassif(MountainMassifMeshGenerator.MassifVariant.ScreeShoulder, 204, "Zone2_MountainMassif_Scree")),
            };

            pack.iceCrystalClusterMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_GlacierIceCrystalClusterMesh.asset",
                GenerateGlacierIceCrystalClusterMesh());

            pack.vikingRunestoneMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_VikingRunestoneMesh.asset",
                GenerateVikingRunestoneMesh());

            pack.bannerClothMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_VikingWindBannerMesh.asset",
                GenerateSubdividedBannerClothMesh());

            pack.frostGrassClumpMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_FrostGrassClumpMesh.asset",
                GenerateStylizedTundraGrassClumpMesh());

            AssetDatabase.SaveAssets();
            return pack;
        }

        // =========================================================================================
        // 2. PROCEDURAL MESH GENERATORS (TERRAIN, LAKE, LILYPADS, MODULAR ARENA, VIKING PROPS)
        // =========================================================================================
        private static Mesh GenerateZone2MainTerrainMesh()
        {
            const float step = 2.25f;
            int nx = Mathf.RoundToInt((Zone2FrostlandsHeightField.MaxX - Zone2FrostlandsHeightField.MinX) / step) + 1;
            int nz = Mathf.RoundToInt((Zone2FrostlandsHeightField.MaxZ - Zone2FrostlandsHeightField.MinZ) / step) + 1;

            int vertCount = nx * nz;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            for (int iz = 0; iz < nz; iz++)
            {
                float z = Mathf.Lerp(Zone2FrostlandsHeightField.MinZ, Zone2FrostlandsHeightField.MaxZ, (float)iz / (nz - 1));
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = Mathf.Lerp(Zone2FrostlandsHeightField.MinX, Zone2FrostlandsHeightField.MaxX, (float)ix / (nx - 1));
                    int idx = iz * nx + ix;

                    float y = SampleBaseTerrainOnlyHeight(x, z);

                    // Tuck the 2.6m overlap skirt slightly (-0.035m) beneath StarterVillage_Terrain [-140..140]^2
                    // so there is ZERO gap AND ZERO Z-fighting!
                    if (x > -139.95f && z > -139.95f)
                    {
                        float insideDepth = Mathf.Min(x - (-140.0f), z - (-140.0f));
                        y -= Mathf.Clamp(insideDepth * 0.038f, 0.005f, 0.16f);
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

                    // Skip cells deep inside StarterVillage_Terrain (keep 2.6m tucked overlap skirt along X=-140 & Z=-140)
                    float cellMinX = verts[i00].x;
                    float cellMinZ = verts[i00].z;
                    if (cellMinX > -137.3f && cellMinZ > -137.3f)
                        continue;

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
                name = "Zone2_Frostlands_MainTerrainMesh",
                indexFormat = IndexFormat.UInt32
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();

            Vector3[] normals = mesh.normals;
            var colors = new Color[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                colors[i] = Zone2FrostlandsHeightField.EvalSplatWeights(verts[i].x, verts[i].z, verts[i].y, normals[i]);
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateConformingRoadRibbonMesh(
            string meshName,
            Vector2[] controlPts,
            float halfWidth,
            float stepMeters,
            bool blendBridgeStart)
        {
            List<Vector2> smoothPts = SampleCatmullRom2D(controlPts, stepMeters);
            int rings = smoothPts.Count;
            const int colsPerRing = 5;
            float[] crossFracs = { -1.0f, -0.66f, 0.0f, 0.66f, 1.0f };
            float[] heightOffsets = { -0.10f, 0.032f, 0.048f, 0.032f, -0.10f };

            var verts = new Vector3[rings * colsPerRing];
            var uvs = new Vector2[rings * colsPerRing];
            var tris = new List<int>((rings - 1) * (colsPerRing - 1) * 6);

            float bridgeStartY = SampleBaseTerrainOnlyHeight(controlPts[0].x, controlPts[0].y) + 0.04f;
            Transform bridgeTf = DragonBridgeColliderHelper.FindUprightObject("Hero_NE_Arched_BridgeGate");
            if (blendBridgeStart && bridgeTf != null)
            {
                Physics.SyncTransforms();
                if (Physics.Raycast(new Vector3(controlPts[0].x, 15f, controlPts[0].y), Vector3.down, out RaycastHit bHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bridgeStartY = bHit.point.y;
                }
            }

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
                    float y = SampleBaseTerrainOnlyHeight(p2.x, p2.y) + heightOffsets[c];

                    if (blendBridgeStart && i < 5)
                    {
                        float tStart = i / 5.0f;
                        y = Mathf.Lerp(bridgeStartY + heightOffsets[c] * 0.35f, y, tStart);
                    }

                    int idx = i * colsPerRing + c;
                    verts[idx] = new Vector3(p2.x, y, p2.y);
                    uvs[idx] = new Vector2((crossFracs[c] * 0.5f + 0.5f) * 1.8f, arcLen * 0.24f);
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

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateGreatLakeWaterMesh()
        {
            Vector2 c = Zone2FrostlandsHeightField.LakeCenterXZ;
            float minX = c.x - Zone2FrostlandsHeightField.LakeRadiusX - 10.0f;
            float maxX = c.x + Zone2FrostlandsHeightField.LakeRadiusX + 10.0f;
            float minZ = c.y - Zone2FrostlandsHeightField.LakeRadiusZ - 10.0f;
            float maxZ = c.y + Zone2FrostlandsHeightField.LakeRadiusZ + 10.0f;

            const int nx = 96;
            const int nz = 88;
            float waterY = Zone2FrostlandsHeightField.LakeWaterLevelY;

            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            var cols = new Color[nx * nz];
            var groundY = new float[nx * nz];

            for (int iz = 0; iz < nz; iz++)
            {
                float z = Mathf.Lerp(minZ, maxZ, iz / (float)(nz - 1));
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = Mathf.Lerp(minX, maxX, ix / (float)(nx - 1));
                    int idx = iz * nx + ix;

                    verts[idx] = new Vector3(x, waterY, z);
                    uvs[idx] = new Vector2(x / 11.0f, z / 11.0f);

                    float gy = SampleBaseTerrainOnlyHeight(x, z);
                    groundY[idx] = gy;

                    float depth = Mathf.Clamp01((waterY - gy) / 4.2f);
                    float foamNoise = 0.5f + 0.5f * Mathf.Sin(x * 0.45f + z * 0.38f) * Mathf.Cos(x * 0.29f - z * 0.51f);
                    float shoreFoam = Mathf.Pow(Mathf.Max(0f, 1.0f - depth / (0.38f + 0.24f * foamNoise)), 1.5f)
                                    * (0.48f + 0.36f * foamNoise);

                    // Blue = 0.25 activates Lake wave bobbing & calm shimmer in StylizedWaterURP!
                    cols[idx] = new Color(Mathf.Min(0.82f, shoreFoam), depth, 0.25f, 1.0f);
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

                    float minG = Mathf.Min(
                        Mathf.Min(groundY[i00], groundY[i10]),
                        Mathf.Min(groundY[i01], groundY[i11]));

                    if (minG > waterY + 0.55f)
                        continue;

                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            var mesh = new Mesh
            {
                name = "Zone2_GreatLakeWaterMesh",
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

        private static Mesh GenerateGiantFrostLilypadMesh()
        {
            // Unit-radius (R = 1.0) sculpted 3D giant Nordic Ice-Emerald Lilypad:
            // Submesh 0 = Ribbed emerald leaf top & buoyant underside; Submesh 1 = Crystalline frosted rim lip
            const int angularSegs = 44;
            float[] radStops = { 0.06f, 0.38f, 0.72f, 0.92f, 1.00f, 0.97f };
            float[] yStops   = { 0.19f, 0.21f, 0.22f, 0.24f, 0.14f, -0.22f };

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var leafTris = new List<int>();
            var rimTris = new List<int>();

            // Center hub vertex
            verts.Add(new Vector3(0.04f, 0.20f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int ringStride = angularSegs + 1;
            // Characteristic lilypad V-notch spans angle [348 deg .. 360 deg / 0 deg .. 12 deg], so parametrize theta over [13 deg .. 347 deg]!
            const float startDeg = 13.5f;
            const float endDeg = 346.5f;

            for (int rIdx = 0; rIdx < radStops.Length; rIdx++)
            {
                for (int s = 0; s <= angularSegs; s++)
                {
                    float u = s / (float)angularSegs;
                    float ang = Mathf.Lerp(startDeg, endDeg, u) * Mathf.Deg2Rad;
                    float rad = radStops[rIdx];

                    // Subtle organic leaf-vein scalloping around outer edge
                    float veinBump = (rIdx >= 2 && rIdx <= 4) ? (0.018f * Mathf.Sin(u * Mathf.PI * 14f)) : 0f;
                    float notchPinch = 1.0f - 0.12f * (Mathf.Exp(-u * 18f) + Mathf.Exp(-(1f - u) * 18f));
                    float finalR = (rad + veinBump) * notchPinch;

                    float px = Mathf.Cos(ang) * finalR;
                    float pz = Mathf.Sin(ang) * finalR;
                    float py = yStops[rIdx] + ((rIdx <= 2) ? 0.012f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 14f)) : 0f);

                    verts.Add(new Vector3(px, py, pz));
                    uvs.Add(new Vector2(0.5f + px * 0.48f, 0.5f + pz * 0.48f));
                }
            }

            // Connect center hub (0) to first ring (1 .. 1 + angularSegs)
            for (int s = 0; s < angularSegs; s++)
            {
                leafTris.Add(0);
                leafTris.Add(1 + s + 1);
                leafTris.Add(1 + s);
            }

            // Connect concentric rings; ring 3->4 is the raised frost-ice lip (Submesh 1)
            for (int rIdx = 0; rIdx < radStops.Length - 1; rIdx++)
            {
                List<int> targetList = (rIdx == 3) ? rimTris : leafTris;
                int rowA = 1 + rIdx * ringStride;
                int rowB = 1 + (rIdx + 1) * ringStride;

                for (int s = 0; s < angularSegs; s++)
                {
                    int a = rowA + s;
                    int b = rowA + s + 1;
                    int c = rowB + s;
                    int d = rowB + s + 1;

                    targetList.Add(a); targetList.Add(b); targetList.Add(d);
                    targetList.Add(a); targetList.Add(d); targetList.Add(c);
                }
            }

            // Close the V-notch side walls cleanly so the leaf has solid 3D thickness from all angles!
            int botCenterIdx = verts.Count;
            verts.Add(new Vector3(0.04f, -0.24f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int lastRingStart = 1 + (radStops.Length - 1) * ringStride;
            for (int s = 0; s < angularSegs; s++)
            {
                leafTris.Add(botCenterIdx);
                leafTris.Add(lastRingStart + s);
                leafTris.Add(lastRingStart + s + 1);
            }

            for (int side = 0; side <= 1; side++)
            {
                int colOffset = (side == 0) ? 0 : angularSegs;
                for (int rIdx = 0; rIdx < radStops.Length - 1; rIdx++)
                {
                    int topA = 1 + rIdx * ringStride + colOffset;
                    int topB = 1 + (rIdx + 1) * ringStride + colOffset;
                    if (side == 0)
                    {
                        rimTris.Add(0); rimTris.Add(topA); rimTris.Add(topB);
                    }
                    else
                    {
                        rimTris.Add(0); rimTris.Add(topB); rimTris.Add(topA);
                    }
                }
            }

            var mesh = new Mesh { name = "Zone2_GiantFrostLilypadMesh", subMeshCount = 2 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(leafTris, 0);
            mesh.SetTriangles(rimTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateIceLotusBlossomMesh()
        {
            // Multi-layered glowing crystalline 3D Ice-Lotus flower crowning key lilypads
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            (int count, float baseR, float tipR, float baseY, float tipY, float twist)[] layers =
            {
                (8, 0.16f, 0.68f, 0.02f, 0.34f, 0.00f),
                (7, 0.12f, 0.46f, 0.08f, 0.56f, 0.38f),
                (5, 0.06f, 0.24f, 0.14f, 0.72f, 0.75f),
            };

            for (int l = 0; l < layers.Length; l++)
            {
                var ly = layers[l];
                for (int p = 0; p < ly.count; p++)
                {
                    float ang = (p / (float)ly.count) * Mathf.PI * 2f + ly.twist;
                    Vector3 fwd = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);

                    Vector3 bL = fwd * ly.baseR - side * 0.11f + Vector3.up * ly.baseY;
                    Vector3 bR = fwd * ly.baseR + side * 0.11f + Vector3.up * ly.baseY;
                    Vector3 midL = fwd * (ly.tipR * 0.68f) - side * 0.17f + Vector3.up * Mathf.Lerp(ly.baseY, ly.tipY, 0.48f);
                    Vector3 midR = fwd * (ly.tipR * 0.68f) + side * 0.17f + Vector3.up * Mathf.Lerp(ly.baseY, ly.tipY, 0.48f);
                    Vector3 tip = fwd * ly.tipR + Vector3.up * ly.tipY;

                    int idx = verts.Count;
                    verts.Add(bL); verts.Add(bR); verts.Add(midL); verts.Add(midR); verts.Add(tip);
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 0.6f)); uvs.Add(new Vector2(1f, 0.6f));
                    uvs.Add(new Vector2(0.5f, 1f));

                    tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
                    tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 1);
                    tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
                }
            }

            var mesh = new Mesh { name = "Zone2_IceLotusBlossomMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateModularCircularArenaTopAndRimMesh()
        {
            // Radial-polar mesh centered at local (0, 0, 0) out to R = 62.0m so the circular floor
            // and 360-degree mountain ring are 100% round with zero square grid staircase artifacts!
            const int radialRings = 56;
            const int angularSegs = 144;
            float maxR = Zone2FrostlandsHeightField.CircularArenaOuterRadius;

            int cols = angularSegs + 1;
            int vertCount = (radialRings + 1) * cols;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            for (int ir = 0; ir <= radialRings; ir++)
            {
                float tR = ir / (float)radialRings;
                float r = tR * maxR;
                for (int ia = 0; ia <= angularSegs; ia++)
                {
                    float ang = (ia / (float)angularSegs) * Mathf.PI * 2f;
                    float lx = Mathf.Cos(ang) * r;
                    float lz = Mathf.Sin(ang) * r;
                    float ly = Zone2FrostlandsHeightField.EvalModularArenaLocalHeight(lx, lz, out _);

                    int idx = ir * cols + ia;
                    verts[idx] = new Vector3(lx, ly, lz);
                    uvs[idx] = new Vector2(lx * 0.12f, lz * 0.12f);
                }
            }

            var tris = new List<int>(radialRings * angularSegs * 6);
            for (int ir = 0; ir < radialRings; ir++)
            {
                for (int ia = 0; ia < angularSegs; ia++)
                {
                    int a = ir * cols + ia;
                    int b = a + 1;
                    int c = (ir + 1) * cols + ia;
                    int d = c + 1;

                    // Upward +Y normal in left-handed space: (r, ang) -> (r+dr, ang+dang) -> (r+dr, ang)
                    tris.Add(a); tris.Add(d); tris.Add(c);
                    tris.Add(a); tris.Add(b); tris.Add(d);
                }
            }

            var mesh = new Mesh
            {
                name = "Zone2_ModularCircularArenaTopMesh",
                indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();

            Vector3[] normals = mesh.normals;
            var colors = new Color[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                colors[i] = Zone2FrostlandsHeightField.EvalModularArenaSplatWeights(verts[i].x, verts[i].z, verts[i].y, normals[i]);
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateGlacierIceCrystalClusterMesh()
        {
            // 5 angled 6-sided hexagonal quartz-like ice crystal prisms sprouting from a frozen base
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            (Vector3 offset, Quaternion rot, float radius, float height)[] shards =
            {
                (Vector3.zero,                         Quaternion.Euler(4f, 0f, -3f),   0.36f, 2.55f),
                (new Vector3( 0.34f, -0.05f,  0.18f),  Quaternion.Euler(18f, 45f, -14f),0.26f, 1.85f),
                (new Vector3(-0.32f, -0.06f,  0.22f),  Quaternion.Euler(15f, 155f, 18f),0.24f, 1.65f),
                (new Vector3( 0.14f, -0.08f, -0.34f),  Quaternion.Euler(-22f, 80f, -8f),0.22f, 1.45f),
                (new Vector3(-0.24f, -0.08f, -0.26f),  Quaternion.Euler(-18f, 240f, 16f),0.19f, 1.25f),
            };

            const int hex = 6;
            for (int c = 0; c < shards.Length; c++)
            {
                var sh = shards[c];
                float shoulderY = sh.height * 0.76f;
                for (int s = 0; s < hex; s++)
                {
                    int sn = (s + 1) % hex;
                    float a0 = (s / (float)hex) * Mathf.PI * 2f;
                    float a1 = (sn / (float)hex) * Mathf.PI * 2f;

                    Vector3 b0 = sh.offset + sh.rot * new Vector3(Mathf.Cos(a0) * sh.radius, -0.15f, Mathf.Sin(a0) * sh.radius);
                    Vector3 b1 = sh.offset + sh.rot * new Vector3(Mathf.Cos(a1) * sh.radius, -0.15f, Mathf.Sin(a1) * sh.radius);
                    Vector3 m0 = sh.offset + sh.rot * new Vector3(Mathf.Cos(a0) * sh.radius * 0.88f, shoulderY, Mathf.Sin(a0) * sh.radius * 0.88f);
                    Vector3 m1 = sh.offset + sh.rot * new Vector3(Mathf.Cos(a1) * sh.radius * 0.88f, shoulderY, Mathf.Sin(a1) * sh.radius * 0.88f);
                    Vector3 tip = sh.offset + sh.rot * new Vector3(0f, sh.height, 0f);

                    int idx = verts.Count;
                    verts.Add(b0); verts.Add(b1); verts.Add(m1); verts.Add(m0); verts.Add(tip);
                    uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up); uvs.Add(new Vector2(0.5f, 1f));

                    tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
                    tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                    tris.Add(idx + 3); tris.Add(idx + 4); tris.Add(idx + 2);
                }
            }

            var mesh = new Mesh { name = "Zone2_GlacierIceCrystalClusterMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateVikingRunestoneMesh()
        {
            // 2-Submesh standing Norse Runestone:
            // Submesh 0 = Chiseled tapered granite monolith slab
            // Submesh 1 = Glowing Elder-Futhark geometric rune bars & border band
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var stoneTris = new List<int>();
            var runeTris = new List<int>();

            float[] yStops = { -0.25f, 0.45f, 1.85f, 2.75f, 3.25f };
            Vector2[] halfExt =
            {
                new Vector2(0.68f, 0.28f),
                new Vector2(0.62f, 0.25f),
                new Vector2(0.54f, 0.22f),
                new Vector2(0.40f, 0.18f),
                new Vector2(0.08f, 0.10f),
            };

            for (int r = 0; r < yStops.Length - 1; r++)
            {
                Vector3[] ringA =
                {
                    new Vector3(-halfExt[r].x, yStops[r], -halfExt[r].y),
                    new Vector3( halfExt[r].x, yStops[r], -halfExt[r].y),
                    new Vector3( halfExt[r].x * 0.94f, yStops[r],  halfExt[r].y),
                    new Vector3(-halfExt[r].x * 0.94f, yStops[r],  halfExt[r].y),
                };
                Vector3[] ringB =
                {
                    new Vector3(-halfExt[r + 1].x, yStops[r + 1], -halfExt[r + 1].y),
                    new Vector3( halfExt[r + 1].x, yStops[r + 1], -halfExt[r + 1].y),
                    new Vector3( halfExt[r + 1].x * 0.94f, yStops[r + 1],  halfExt[r + 1].y),
                    new Vector3(-halfExt[r + 1].x * 0.94f, yStops[r + 1],  halfExt[r + 1].y),
                };

                for (int s = 0; s < 4; s++)
                {
                    int sn = (s + 1) % 4;
                    int idx = verts.Count;
                    verts.Add(ringA[s]); verts.Add(ringA[sn]); verts.Add(ringB[sn]); verts.Add(ringB[s]);
                    uvs.Add(new Vector2(0f, yStops[r] * 0.4f));
                    uvs.Add(new Vector2(1f, yStops[r] * 0.4f));
                    uvs.Add(new Vector2(1f, yStops[r + 1] * 0.4f));
                    uvs.Add(new Vector2(0f, yStops[r + 1] * 0.4f));
                    stoneTris.Add(idx + 0); stoneTris.Add(idx + 3); stoneTris.Add(idx + 2);
                    stoneTris.Add(idx + 0); stoneTris.Add(idx + 2); stoneTris.Add(idx + 1);
                }
            }

            // Add glowing carved Norse rune strokes on both front (-Z) and back (+Z) faces!
            void AddRuneStroke(float ax, float ay, float bx, float by, float halfW, float zPlane, bool flipNormal)
            {
                Vector2 dir = new Vector2(bx - ax, by - ay);
                if (dir.sqrMagnitude < 1e-5f) return;
                dir.Normalize();
                Vector2 perp = new Vector2(-dir.y, dir.x) * halfW;

                int idx = verts.Count;
                verts.Add(new Vector3(ax - perp.x, ay - perp.y, zPlane));
                verts.Add(new Vector3(ax + perp.x, ay + perp.y, zPlane));
                verts.Add(new Vector3(bx + perp.x, by + perp.y, zPlane));
                verts.Add(new Vector3(bx - perp.x, by - perp.y, zPlane));
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);

                if (!flipNormal)
                {
                    runeTris.Add(idx + 0); runeTris.Add(idx + 3); runeTris.Add(idx + 2);
                    runeTris.Add(idx + 0); runeTris.Add(idx + 2); runeTris.Add(idx + 1);
                }
                else
                {
                    runeTris.Add(idx + 0); runeTris.Add(idx + 2); runeTris.Add(idx + 3);
                    runeTris.Add(idx + 0); runeTris.Add(idx + 1); runeTris.Add(idx + 2);
                }
            }

            for (int face = 0; face <= 1; face++)
            {
                float zOff = (face == 0) ? -0.245f : 0.245f;
                bool flip = (face == 1);

                // Vertical central stave + Algiz / Othala / Fehu Norse rune branches
                AddRuneStroke(0.00f, 0.72f,  0.00f, 2.42f, 0.026f, zOff, flip);
                AddRuneStroke(0.00f, 1.95f, -0.24f, 2.32f, 0.022f, zOff, flip);
                AddRuneStroke(0.00f, 1.95f,  0.24f, 2.32f, 0.022f, zOff, flip);
                AddRuneStroke(0.00f, 1.48f,  0.22f, 1.75f, 0.022f, zOff, flip);
                AddRuneStroke(0.00f, 1.48f, -0.22f, 1.24f, 0.022f, zOff, flip);
                AddRuneStroke(-0.18f, 0.92f, 0.18f, 1.18f, 0.020f, zOff, flip);
                // Framing rune border lines
                AddRuneStroke(-0.36f, 0.65f, -0.30f, 2.45f, 0.016f, zOff, flip);
                AddRuneStroke( 0.36f, 0.65f,  0.30f, 2.45f, 0.016f, zOff, flip);
            }

            var mesh = new Mesh { name = "Zone2_VikingRunestoneMesh", subMeshCount = 2 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(stoneTris, 0);
            mesh.SetTriangles(runeTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateSubdividedBannerClothMesh()
        {
            // Subdivided vertical cloth grid (uv.y = 1 at top crossbar so HeraldicClothWindURP pins top & flutters bottom!)
            const int cols = 6;
            const int rows = 10;
            const float width = 1.05f;
            const float height = 2.65f;

            var verts = new Vector3[(cols + 1) * (rows + 1)];
            var norms = new Vector3[verts.Length];
            var tangs = new Vector4[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>(cols * rows * 6);

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; // 0 at bottom hem, 1 at top crossbar
                float y = (v - 1.0f) * height;
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float x = (u - 0.5f) * width;
                    int idx = r * (cols + 1) + c;
                    verts[idx] = new Vector3(x, y, 0f);
                    norms[idx] = Vector3.back;
                    tangs[idx] = new Vector4(1f, 0f, 0f, 1f);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c;
                    int b = a + 1;
                    int d = (r + 1) * (cols + 1) + c;
                    int e = d + 1;
                    tris.Add(a); tris.Add(d); tris.Add(e);
                    tris.Add(a); tris.Add(e); tris.Add(b);
                }
            }

            var mesh = new Mesh { name = "Zone2_VikingWindBannerMesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tangs;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh GenerateStylizedTundraGrassClumpMesh()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            Random.State prev = Random.state;
            Random.InitState(8821);

            for (int b = 0; b < 8; b++)
            {
                float angle = (b / 8f) * Mathf.PI * 2f + Random.Range(-0.20f, 0.20f);
                float dist = Random.Range(0.05f, 0.32f);
                Vector3 root = new Vector3(Mathf.Cos(angle) * dist, -0.04f, Mathf.Sin(angle) * dist);

                float yaw = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 bend = new Vector3(Mathf.Cos(angle) * 0.55f - 0.30f, 0f, Mathf.Sin(angle) * 0.55f - 0.20f).normalized;

                float h = Random.Range(0.45f, 0.85f);
                float hw = Random.Range(0.05f, 0.08f);

                int idx = verts.Count;
                verts.Add(root - side * hw);
                verts.Add(root + side * hw);
                verts.Add(root + Vector3.up * (h * 0.52f) + bend * (h * 0.15f) - side * (hw * 0.6f));
                verts.Add(root + Vector3.up * (h * 0.52f) + bend * (h * 0.15f) + side * (hw * 0.6f));
                verts.Add(root + Vector3.up * h + bend * (h * 0.38f));

                uvs.Add(new Vector2(0.1f, 0.05f)); uvs.Add(new Vector2(0.9f, 0.05f));
                uvs.Add(new Vector2(0.2f, 0.55f)); uvs.Add(new Vector2(0.8f, 0.55f));
                uvs.Add(new Vector2(0.5f, 0.98f));

                for (int k = 0; k < 5; k++)
                    norms.Add(Vector3.Normalize(Vector3.up * 0.88f + bend * 0.22f));

                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 1);
                tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
            }

            Random.state = prev;

            var mesh = new Mesh { name = "Zone2_FrostGrassClumpMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================================
        // 3. SECTION 01: TERRAIN, ZONE 1 DIVIDING MOUNTAINS & OUTER PERIMETER BARRIERS
        // =========================================================================================
        private static void BuildTerrainAndBorderMountains(Transform parent, Zone2AssetPack assets)
        {
            var terrainGo = new GameObject("Zone2_Frostlands_MainTerrain");
            terrainGo.transform.SetParent(parent, false);
            terrainGo.isStatic = true;
            terrainGo.AddComponent<MeshFilter>().sharedMesh = assets.mainTerrainMesh;
            terrainGo.AddComponent<MeshRenderer>().sharedMaterial = assets.terrainMat;
            terrainGo.AddComponent<MeshCollider>().sharedMesh = assets.mainTerrainMesh;

            // Safety floor collider deep below the lake abyss bed (-8.5m) so nothing can ever fall into void
            var safetyFloor = new GameObject("Zone2_SafetyFloorCollider");
            safetyFloor.transform.SetParent(terrainGo.transform, false);
            safetyFloor.transform.position = new Vector3(-275f, -14.5f, -300f);
            safetyFloor.AddComponent<BoxCollider>().size = new Vector3(590f, 1.5f, 590f);

            // Colossal Dividing Mountain Wall separating Zone 1 and Zone 2 (strictly distinct from Circular Arena mountains!)
            Transform dividerGroup = CreateGroup(parent, "Zone1_Zone2_DividingMountainRange");
            GameObject boulderA = LoadPrefab("Rock_Mossy_Boulder_A") ?? LoadPrefab("SV_Boulder_A");
            GameObject boulderB = LoadPrefab("Rock_Mossy_Boulder_B") ?? LoadPrefab("SV_Boulder_B");

            Random.State prev = Random.state;
            Random.InitState(202602);

            // Populate sculpted alpine massifs along both Zone1BorderMountainSpine & InnerWestAlpineRidgeSpine
            PopulateMountainSpinePeaks(dividerGroup, "BorderMtn", Zone2FrostlandsHeightField.Zone1BorderMountainSpine, assets, boulderA, boulderB, scaleMin: 2.8f, scaleMax: 4.8f, addBarrierWall: true);
            PopulateMountainSpinePeaks(dividerGroup, "InnerAlpineRidge", Zone2FrostlandsHeightField.InnerWestAlpineRidgeSpine, assets, boulderA, boulderB, scaleMin: 2.3f, scaleMax: 3.9f, addBarrierWall: false);

            // Outer Perimeter Alpine Cliffs & Invisible Safety Colliders around South, East, and Far North of Zone 2
            Transform perimGroup = CreateGroup(parent, "OuterPerimeter_Mountains_And_Barriers");
            Vector3[] outerPerimeter =
            {
                new Vector3(-142f, 0f,  -36f),
                new Vector3(-205f, 0f,  -28f),
                new Vector3(-295f, 0f,  -28f),
                new Vector3(-395f, 0f,  -38f),
                new Vector3(-478f, 0f,  -85f),
                new Vector3(-516f, 0f, -165f),
                new Vector3(-522f, 0f, -265f),
                new Vector3(-512f, 0f, -375f),
                new Vector3(-475f, 0f, -475f),
                new Vector3(-395f, 0f, -538f),
                new Vector3(-290f, 0f, -552f),
                new Vector3(-175f, 0f, -542f),
                new Vector3( -75f, 0f, -535f),
                new Vector3( -22f, 0f, -535f),
            };

            for (int i = 0; i < outerPerimeter.Length - 1; i++)
            {
                Vector3 a = outerPerimeter[i];
                Vector3 b = outerPerimeter[i + 1];
                a.y = SampleBaseTerrainOnlyHeight(a.x, a.z);
                b.y = SampleBaseTerrainOnlyHeight(b.x, b.z);

                AddInvisibleWallSegment(perimGroup, $"Zone2_PerimeterBarrier_{i:D2}", a, b, height: 26f, thickness: 2.0f);

                float segLen = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                int spireCount = Mathf.Max(3, Mathf.RoundToInt(segLen / 18f));
                for (int k = 0; k < spireCount; k++)
                {
                    float t = (k + 0.5f) / spireCount;
                    Vector3 p = Vector3.Lerp(a, b, t) + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
                    Mesh massifMesh = assets.mountainMassifMeshes[(i + k) % assets.mountainMassifMeshes.Length];
                    float sxz = Random.Range(2.6f, 4.3f);

                    SpawnMeshPropOnBaseTerrain(
                        massifMesh, new[] { assets.mountainRockMat }, perimGroup,
                        $"PerimeterAlpineSpire_{i:D2}_{k:D2}", p.x, p.z,
                        new Vector3(sxz, Random.Range(3.2f, 5.4f), sxz * Random.Range(0.86f, 1.16f)),
                        Quaternion.Euler(Random.Range(-5f, 5f), Random.Range(0f, 360f), Random.Range(-5f, 5f)),
                        yOffset: -1.35f, addCollider: true);
                }
            }

            // Seal the short gap from (-18, -140) to (-22, -156) so player cannot slip between Village NE rim and Border Mountains into Zone 1
            Vector3 sealA = new Vector3(-14f, SampleBaseTerrainOnlyHeight(-14f, -138f), -138f);
            Vector3 sealB = new Vector3(-22f, SampleBaseTerrainOnlyHeight(-22f, -158f), -158f);
            AddInvisibleWallSegment(dividerGroup, "Zone1_Zone2_SouthEndSealBarrier", sealA, sealB, height: 24f, thickness: 2.0f);

            Random.state = prev;
        }

        private static void PopulateMountainSpinePeaks(
            Transform parent,
            string prefix,
            Vector2[] spine,
            Zone2AssetPack assets,
            GameObject boulderA,
            GameObject boulderB,
            float scaleMin,
            float scaleMax,
            bool addBarrierWall)
        {
            for (int i = 0; i < spine.Length - 1; i++)
            {
                Vector3 a = new Vector3(spine[i].x, SampleBaseTerrainOnlyHeight(spine[i].x, spine[i].y), spine[i].y);
                Vector3 b = new Vector3(spine[i + 1].x, SampleBaseTerrainOnlyHeight(spine[i + 1].x, spine[i + 1].y), spine[i + 1].y);

                if (addBarrierWall)
                {
                    AddInvisibleWallSegment(parent, $"{prefix}_DividerWall_{i:D2}", a, b, height: 34f, thickness: 2.4f);
                }

                float segLen = Vector2.Distance(spine[i], spine[i + 1]);
                int count = Mathf.Max(4, Mathf.RoundToInt(segLen / 13.5f));
                for (int k = 0; k < count; k++)
                {
                    float t = (k + 0.5f) / count;
                    Vector2 pos = Vector2.Lerp(spine[i], spine[i + 1], t) + new Vector2(Random.Range(-5.5f, 5.5f), Random.Range(-4.0f, 4.0f));
                    Mesh massifMesh = assets.mountainMassifMeshes[(i * 3 + k) % assets.mountainMassifMeshes.Length];
                    float sx = Random.Range(scaleMin, scaleMax);
                    float sz = sx * Random.Range(0.84f, 1.18f);
                    float sy = Random.Range(scaleMin * 1.20f, scaleMax * 1.38f);

                    SpawnMeshPropOnBaseTerrain(
                        massifMesh, new[] { assets.mountainRockMat }, parent,
                        $"{prefix}_PeakSpire_{i:D2}_{k:D2}", pos.x, pos.y,
                        new Vector3(sx, sy, sz),
                        Quaternion.Euler(Random.Range(-5f, 5f), Random.Range(0f, 360f), Random.Range(-5f, 5f)),
                        yOffset: -2.20f, addCollider: true);

                    GameObject rockPref = (k % 2 == 0) ? boulderA : boulderB;
                    if (rockPref != null)
                    {
                        PlacePrefabOnBaseTerrain(
                            rockPref, parent, $"{prefix}_ShoulderCrag_{i:D2}_{k:D2}",
                            pos.x + Random.Range(-7f, 7f), pos.y + Random.Range(-5f, 5f),
                            Random.Range(2.4f, 4.2f), Random.Range(0f, 360f),
                            yOffset: -0.75f, overrideMat: assets.glacierGraniteMat, addMeshCollider: true);
                    }
                }
            }
        }

        // =========================================================================================
        // 4. SECTION 02: BRIDGE #2 CONNECTION, GRAND S-ROAD, RUNESTONES & DRAGON-PROW GATES
        // =========================================================================================
        private static void BuildBridgeheadAndWindingRoad(Transform parent, Zone2AssetPack assets)
        {
            // 1. Conforming Road Ribbons (+ Smooth MeshColliders)
            SpawnRibbonObject(parent, "Bridge2_ApproachTrailRibbon", assets.bridgeApproachRibbonMesh, assets.roadRibbonMat);
            SpawnRibbonObject(parent, "Zone2_MainVikingRoadRibbon", assets.mainVikingRoadRibbonMesh, assets.roadRibbonMat);
            SpawnRibbonObject(parent, "Zone2_SouthLakeDockTrailRibbon", assets.southDockTrailRibbonMesh, assets.roadRibbonMat);
            SpawnRibbonObject(parent, "Zone2_NorthLakeReturnTrailRibbon", assets.northDockTrailRibbonMesh, assets.roadRibbonMat);

            // 2. Bridge #2 NE Exit Viking Welcome Markers (safely clear of bridge gate doors!)
            Transform bridgehead = CreateGroup(parent, "SecondBridge_NE_VikingBridgehead");
            SpawnVikingRunestone(bridgehead, "Bridgehead_VikingRunestone_L", -34.2f, -49.5f, 138f, 0.92f, assets);
            SpawnVikingIronBrazier(bridgehead, "Bridgehead_VikingBrazier_R", -41.6f, -44.2f, 1.0f, assets);
            SpawnVikingWindBannerPole(bridgehead, "Bridgehead_NorseBanner_L", -33.4f, -51.4f, 145f, 1.0f, assets);
            SpawnVikingWindBannerPole(bridgehead, "Bridgehead_NorseBanner_R", -43.2f, -45.6f, 125f, 1.0f, assets);

            // 3. Monumental Viking Dragon-Prow Timber Gateways along the Grand Road!
            Transform gatesGroup = CreateGroup(parent, "Viking_DragonProw_TimberGateways");

            // Gate 1: Threshold into Frostlands right past the X=-140 seam
            BuildVikingDragonTimberGate(gatesGroup, "Zone2_Entry_DragonProwGate", new Vector2(-154.0f, -65.2f), new Vector2(-168f, -68f) - new Vector2(-140f, -62f), spanWidth: 9.6f, height: 7.4f, assets);

            // Gate 2: Lake Fork Wayfinder Arch on SouthLakeDockTrail
            BuildVikingDragonTimberGate(gatesGroup, "Zone2_GreatLakeFork_TimberGate", new Vector2(-209.2f, -79.0f), new Vector2(-211f, -104f) - new Vector2(-208f, -63f), spanWidth: 7.2f, height: 5.8f, assets);

            // Gate 3: Mid-Valley Frost Outpost Dragon Gate
            BuildVikingDragonTimberGate(gatesGroup, "Zone2_MidValley_DragonProwGate", new Vector2(-348.0f, -222.0f), new Vector2(-290f, -244f) - new Vector2(-398f, -194f), spanWidth: 10.2f, height: 7.8f, assets);

            // Gate 4: Northern Snowbrand Blizzard Pass Gate
            BuildVikingDragonTimberGate(gatesGroup, "Zone2_Snowfields_DragonProwGate", new Vector2(-262.0f, -378.0f), new Vector2(-286f, -400f) - new Vector2(-224f, -344f), spanWidth: 10.0f, height: 8.0f, assets);

            // 4. Roadside Carved Runestones, Flickering Iron Braziers, Wind Banners & Curbstones along the 760m S-Road
            Transform roadsideGroup = CreateGroup(parent, "Roadside_Runestones_Braziers_And_Curbs");
            List<Vector2> roadPts = SampleCatmullRom2D(Zone2FrostlandsHeightField.MainVikingRoad, 9.5f);
            GameObject boulderB = LoadPrefab("SV_Boulder_B");

            Random.State prev = Random.state;
            Random.InitState(41022);

            for (int i = 1; i < roadPts.Count - 1; i++)
            {
                Vector2 pt = roadPts[i];
                Vector2 tangent = (roadPts[Mathf.Min(roadPts.Count - 1, i + 1)] - roadPts[Mathf.Max(0, i - 1)]).normalized;
                Vector2 right = new Vector2(tangent.y, -tangent.x);
                float snowProg = Zone2FrostlandsHeightField.EvalSnowProgression(pt.x, pt.y);

                // Low frost-granite curbstones outside the 4.4m road half-width
                for (int side = -1; side <= 1; side += 2)
                {
                    if (boulderB != null && Random.value < 0.52f)
                    {
                        Vector2 cPos = pt + right * (side * Random.Range(4.8f, 5.9f));
                        Material cm = snowProg > 0.68f ? assets.snowRockMat : assets.glacierGraniteMat;
                        PlacePrefabOnBaseTerrain(
                            boulderB, roadsideGroup, $"RoadCurbStone_{i:D2}_{(side < 0 ? "L" : "R")}",
                            cPos.x, cPos.y, Random.Range(0.38f, 0.68f), Random.Range(0f, 360f),
                            yOffset: -0.20f, overrideMat: cm, addMeshCollider: true);
                    }
                }

                // Glowing Viking Runestones every ~55m with cairn offering stones beside them
                if (i % 6 == 3)
                {
                    int side = (i % 2 == 0) ? 1 : -1;
                    Vector2 rPos = pt + right * (side * 6.0f);
                    float faceRoadYaw = Mathf.Atan2(-right.x * side, -right.y * side) * Mathf.Rad2Deg;
                    SpawnVikingRunestone(roadsideGroup, $"Road_VikingRunestone_{i:D2}", rPos.x, rPos.y, faceRoadYaw, Random.Range(0.95f, 1.25f), assets);
                    SpawnRoadsideCairnWayfinder(roadsideGroup, $"Road_StoneCairn_{i:D2}", rPos + tangent * 1.9f + right * (side * 0.4f), faceRoadYaw, snowProg, assets);
                }

                // Flickering Viking Iron Tripod Braziers + Tattered Wind Banners every ~50m
                if (i % 5 == 2)
                {
                    int side = (i % 10 == 2) ? -1 : 1;
                    Vector2 bPos = pt + right * (side * 5.7f);
                    SpawnVikingIronBrazier(roadsideGroup, $"Road_IronBrazier_{i:D2}", bPos.x, bPos.y, 1.05f, assets);

                    Vector2 fPos = bPos + tangent * 2.1f + right * (side * 0.8f);
                    float bannerYaw = Mathf.Atan2(-right.x * side, -right.y * side) * Mathf.Rad2Deg;
                    SpawnVikingWindBannerPole(roadsideGroup, $"Road_ClanBanner_{i:D2}", fPos.x, fPos.y, bannerYaw, 1.05f, assets);
                }

                // Frosted Nordic supply carts, barrel stashes, log railings & ancient battle relics along bends
                if (i % 11 == 5)
                {
                    int side = (i % 22 == 5) ? 1 : -1;
                    Vector2 vPos = pt + right * (side * 6.6f);
                    float vYaw = Mathf.Atan2(tangent.x, tangent.y) * Mathf.Rad2Deg + Random.Range(-25f, 25f);
                    if (snowProg < 0.62f)
                    {
                        GameObject cartPref = LoadPrefab("Prop_Wooden_Cart_Market") ?? LoadPrefab("Prop_BarrelCrate_Cluster_01");
                        if (cartPref != null)
                        {
                            PlacePrefabOnBaseTerrain(cartPref, roadsideGroup, $"Roadside_AbandonedCart_{i:D2}", vPos.x, vPos.y, 0.96f, vYaw, yOffset: -0.06f, addMeshCollider: true);
                        }
                    }
                    else
                    {
                        // Northern snowy battle relic: half-buried painted Viking shield + leaning spear + cairn stones
                        float ry = SampleBaseTerrainOnlyHeight(vPos.x, vPos.y);
                        var relicGo = new GameObject($"Roadside_FrozenBattleRelic_{i:D2}");
                        relicGo.transform.SetParent(roadsideGroup, false);
                        relicGo.transform.position = new Vector3(vPos.x, ry, vPos.y);
                        relicGo.transform.rotation = Quaternion.Euler(0f, vYaw, 0f);
                        SpawnDetailedVikingShield(relicGo.transform, "Relic_BuriedShield", new Vector3(0f, 0.34f, 0f), Quaternion.Euler(58f, 18f, -14f), 1.05f, assets);
                        CreateCylinderPart(relicGo.transform, "Relic_SpearShaft", new Vector3(0.45f, 1.05f, -0.15f), new Vector3(0.07f, 1.35f, 0.07f), Quaternion.Euler(14f, 0f, -18f), assets.vikingWeatheredPlankMat, withCollider: false);
                        CreateBoxPart(relicGo.transform, "Relic_SpearHead", new Vector3(0.84f, 2.34f, 0.16f), new Vector3(0.11f, 0.36f, 0.05f), Quaternion.Euler(14f, 0f, -18f), assets.vikingForgedIronMat, withCollider: false);
                        CreateBoxPart(relicGo.transform, "Relic_SnowDriftMound", new Vector3(0f, 0.05f, 0.1f), new Vector3(1.65f, 0.24f, 1.45f), Quaternion.Euler(0f, 25f, 0f), assets.snowRockMat, withCollider: false);
                    }
                }
            }

            // Scatter atmospheric shore reeds & frosted cargo around the Great Lake landing bay
            GameObject reedPref = LoadPrefab("SV_Lake_Reeds");
            GameObject jettyCratePref = LoadPrefab("Prop_BarrelCrate_Cluster_03") ?? LoadPrefab("Prop_Village_Crates_Barrels_Firewood");
            if (jettyCratePref != null)
            {
                PlacePrefabOnBaseTerrain(jettyCratePref, roadsideGroup, "SouthJetty_ShoreSupplyCluster_A", -206.5f, -116.5f, 0.92f, 24f, yOffset: -0.04f, addMeshCollider: true);
                PlacePrefabOnBaseTerrain(jettyCratePref, roadsideGroup, "SouthJetty_ShoreSupplyCluster_B", -216.2f, -118.4f, 0.85f, -48f, yOffset: -0.04f, addMeshCollider: true);
            }
            if (reedPref != null)
            {
                for (int r = 0; r < 18; r++)
                {
                    float ang = (r / 18f) * Mathf.PI * 2f;
                    float rx = -222f + Mathf.Cos(ang) * Random.Range(46f, 54f);
                    float rz = -168f + Mathf.Sin(ang) * Random.Range(42f, 50f);
                    float ry = SampleBaseTerrainOnlyHeight(rx, rz);
                    if (ry > Zone2FrostlandsHeightField.LakeWaterLevelY - 0.5f && ry < Zone2FrostlandsHeightField.LakeWaterLevelY + 1.1f)
                    {
                        PlacePrefabOnBaseTerrain(reedPref, roadsideGroup, $"GreatLake_ShoreReeds_{r:D2}", rx, rz, Random.Range(0.85f, 1.35f), Random.Range(0f, 360f), yOffset: -0.10f);
                    }
                }
            }

            Random.state = prev;
        }

        private static void SpawnRibbonObject(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // =========================================================================================
        // 5. SECTION 03: GREAT FROST LAKE ("LAC"), 22 JUMPABLE LILYPADS ("NUFĂR"), DOCKS & DRAKKAR
        // =========================================================================================
        private static void BuildGreatLakeLilypadsAndDrakkar(Transform parent, Zone2AssetPack assets)
        {
            float waterY = Zone2FrostlandsHeightField.LakeWaterLevelY;

            // 1. Stylized Glacial Lake Water Surface (~128m x 116m)
            var waterGo = new GameObject("GreatLake_StylizedWaterSurface");
            waterGo.transform.SetParent(parent, false);
            waterGo.AddComponent<MeshFilter>().sharedMesh = assets.greatLakeWaterMesh;
            var wMr = waterGo.AddComponent<MeshRenderer>();
            wMr.sharedMaterial = assets.frostLakeWaterMat;
            wMr.shadowCastingMode = ShadowCastingMode.Off;
            wMr.receiveShadows = true;

            // 2. Southern Viking Timber Boathouse Jetty (-212, -117 -> -213, -133.5) & Northern Landing Jetty (-244, -229 -> -233.8, -213.6)
            Transform docksGroup = CreateGroup(parent, "Viking_Lakeside_TimberJetties");
            Transform southDockSafeAnchor = BuildVikingTimberJetty(
                docksGroup, "SouthLake_VikingBoathouseJetty",
                startShoreXZ: new Vector2(-212.0f, -116.5f),
                endWaterXZ: new Vector2(-213.0f, -133.2f),
                deckY: waterY + 0.28f,
                width: 4.8f,
                assets);

            Transform northDockSafeAnchor = BuildVikingTimberJetty(
                docksGroup, "NorthLake_FrostLandingJetty",
                startShoreXZ: new Vector2(-243.5f, -228.5f),
                endWaterXZ: new Vector2(-233.8f, -213.6f),
                deckY: waterY + 0.28f,
                width: 4.4f,
                assets);

            // 3. Full-Scale Viking Drakkar Longship anchored beside the Southern Jetty (-196.5, -130.5)
            BuildAnchoredVikingDrakkarLongship(
                docksGroup,
                new Vector3(-198.0f, waterY + 0.05f, -129.5f),
                yawDeg: -68f,
                mooringPostWorld: new Vector3(-209.6f, waterY + 1.05f, -126.5f),
                assets);

            // 4. Archipelago of 22 Giant Jumpable Frost-Emerald Lilypads ("NUFĂR")
            Transform padsGroup = CreateGroup(parent, "Jumpable_GiantFrostLilypads_Archipelago");
            Zone2FrostlandsHeightField.LilypadPlatformDef[] padDefs = Zone2FrostlandsHeightField.GetLakeLilypads();
            var safeAnchors = new List<Transform>(padDefs.Length + 2);
            if (southDockSafeAnchor != null) safeAnchors.Add(southDockSafeAnchor);
            if (northDockSafeAnchor != null) safeAnchors.Add(northDockSafeAnchor);

            Material[] padMats = { assets.lilypadLeafMat, assets.lilypadFrostRimMat };

            for (int i = 0; i < padDefs.Length; i++)
            {
                var def = padDefs[i];
                var padGo = new GameObject($"GiantFrostLilypad_{def.id}");
                padGo.transform.SetParent(padsGroup, false);
                padGo.isStatic = true;
                padGo.transform.position = new Vector3(def.centerXZ.x, waterY, def.centerXZ.y);
                padGo.transform.rotation = Quaternion.Euler(0f, def.yawDeg, 0f);

                // Visual sculpted 3D leaf scaled to def.radius in XZ and 1.0 in Y (top surface sits at waterY + 0.22m!)
                var visualGo = new GameObject("LilypadVisualMesh");
                visualGo.transform.SetParent(padGo.transform, false);
                visualGo.isStatic = true;
                visualGo.transform.localScale = new Vector3(def.radius, 1.0f, def.radius);
                visualGo.AddComponent<MeshFilter>().sharedMesh = assets.giantLilypadMesh;
                visualGo.AddComponent<MeshRenderer>().sharedMaterials = padMats;

                // Rock-solid flat smooth walkable platform collider (20-sided beveled cylinder disc, top at +0.22m!)
                // Guarantees CharacterController jumps & lands effortlessly without catching on V-notches!
                var colGo = new GameObject("LilypadSolidPlatformCollider");
                colGo.transform.SetParent(padGo.transform, false);
                colGo.isStatic = true;
                colGo.transform.localPosition = new Vector3(0f, -0.20f, 0f);
                colGo.transform.localScale = new Vector3(def.radius * 1.97f, 0.42f, def.radius * 1.97f);
                Mesh cylMesh = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
                var mc = colGo.AddComponent<MeshCollider>();
                if (cylMesh != null)
                {
                    mc.sharedMesh = cylMesh;
                    mc.convex = true;
                }
                else
                {
                    Object.DestroyImmediate(mc);
                    var bc = colGo.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.21f, 0f);
                    bc.size = new Vector3(0.92f, 1.0f, 0.92f);
                }

                // Safe rescue anchor at center top of pad
                var anchorGo = new GameObject("SafeJumpAnchor");
                anchorGo.transform.SetParent(padGo.transform, false);
                anchorGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                safeAnchors.Add(anchorGo.transform);

                // Optional Bioluminescent Ice-Lotus Blossom tucked toward rim so central combat space stays wide open!
                if (def.hasIceLotusFlower && assets.iceLotusFlowerMesh != null)
                {
                    var lotusGo = new GameObject("Bioluminescent_IceLotus");
                    lotusGo.transform.SetParent(padGo.transform, false);
                    lotusGo.isStatic = true;
                    bool isCenterPad = i == 2;
                    Vector3 lotusLocalPos = isCenterPad
                        ? new Vector3(0f, 0.21f, 0f)
                        : new Vector3(-def.radius * 0.58f, 0.22f, 0f);
                    float lotusScale = isCenterPad ? 1.55f : 1.05f;
                    lotusGo.transform.localPosition = lotusLocalPos;
                    lotusGo.transform.localScale = Vector3.one * lotusScale;
                    lotusGo.AddComponent<MeshFilter>().sharedMesh = assets.iceLotusFlowerMesh;
                    lotusGo.AddComponent<MeshRenderer>().sharedMaterial = assets.iceLotusGlowMat;

                    var lGo = new GameObject("IceLotusGlowLight");
                    lGo.transform.SetParent(lotusGo.transform, false);
                    lGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    var lt = lGo.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = new Color(0.32f, 0.96f, 0.88f, 1f);
                    lt.intensity = isCenterPad ? 2.4f : 1.35f;
                    lt.range = isCenterPad ? 11.5f : 6.5f;
                    lt.shadows = LightShadows.None;
                }
            }

            // 5. Deep Lake Abyss Safety Rescue Trigger (splashes & rescues if player misses a lilypad jump!)
            var safetyGo = new GameObject("GreatLake_AbyssSafetyRescueVolume");
            safetyGo.transform.SetParent(parent, false);
            safetyGo.transform.position = new Vector3(
                Zone2FrostlandsHeightField.LakeCenterXZ.x,
                waterY - 5.5f,
                Zone2FrostlandsHeightField.LakeCenterXZ.y);
            var sBox = safetyGo.AddComponent<BoxCollider>();
            sBox.isTrigger = true;
            sBox.size = new Vector3(
                Zone2FrostlandsHeightField.LakeRadiusX * 2.2f,
                10.0f,
                Zone2FrostlandsHeightField.LakeRadiusZ * 2.2f);

            var rescue = safetyGo.AddComponent<Zone2LakeSafetyVolume>();
            rescue.waterSurfaceY = waterY;
            rescue.submergeTriggerY = waterY - 1.55f;
            rescue.fallbackDockSafePoint = southDockSafeAnchor != null
                ? southDockSafeAnchor.position + Vector3.up * 0.35f
                : new Vector3(-212.5f, waterY + 0.65f, -125.0f);
            rescue.safeLandingAnchors = safeAnchors.ToArray();

            // 6. Lake Shoreline Reeds, Ice Crystals & Mossy Frost Boulders
            Transform shoreDecor = CreateGroup(parent, "LakeShore_Rocks_Reeds_And_IceCrystals");
            GameObject reedPref = LoadPrefab("SV_Lake_Reeds");
            GameObject boulderA = LoadPrefab("SV_Boulder_A");

            Random.State prev = Random.state;
            Random.InitState(51908);
            for (int i = 0; i < 42; i++)
            {
                float ang = (i / 42f) * Mathf.PI * 2f + Random.Range(-0.04f, 0.04f);
                // Leave dock approaches open
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 candidate = Zone2FrostlandsHeightField.LakeCenterXZ + new Vector2(dir.x * Zone2FrostlandsHeightField.LakeRadiusX * 0.98f, dir.y * Zone2FrostlandsHeightField.LakeRadiusZ * 0.98f);
                if (Vector2.Distance(candidate, new Vector2(-212.5f, -122f)) < 14f) continue;
                if (Vector2.Distance(candidate, new Vector2(-198.0f, -129.5f)) < 13f) continue;
                if (Vector2.Distance(candidate, new Vector2(-239.0f, -221f)) < 14f) continue;

                if (reedPref != null && i % 2 == 0)
                {
                    PlacePrefabOnBaseTerrain(reedPref, shoreDecor, $"FrostLake_Reeds_{i:D2}", candidate.x, candidate.y, Random.Range(1.0f, 1.45f), Random.Range(0f, 360f), fixedY: waterY - 0.25f);
                }
                if (boulderA != null && i % 3 == 0)
                {
                    Vector2 rockXZ = candidate + dir * Random.Range(2.5f, 6.5f);
                    PlacePrefabOnBaseTerrain(boulderA, shoreDecor, $"FrostLake_ShoreRock_{i:D2}", rockXZ.x, rockXZ.y, Random.Range(1.1f, 2.2f), Random.Range(0f, 360f), yOffset: -0.30f, overrideMat: assets.glacierGraniteMat, addMeshCollider: true);
                }
                if (i % 5 == 1)
                {
                    Vector2 iceXZ = candidate + dir * Random.Range(1.5f, 4.5f);
                    SpawnMeshPropOnBaseTerrain(
                        assets.iceCrystalClusterMesh, new[] { assets.iceCrystalMat }, shoreDecor,
                        $"FrostLake_IceCrystal_{i:D2}", iceXZ.x, iceXZ.y,
                        Vector3.one * Random.Range(0.95f, 1.55f),
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), yOffset: -0.10f, addCollider: true);
                }
            }
            Random.state = prev;
        }

        private static Mesh GenerateSleekDrakkarClinkerHullMesh()
        {
            // Continuous 15-rib clinker longship hull (Submesh 0 = curved outer strake planks, Submesh 1 = inner oak deck)
            const int zSegs = 14;
            const int crossProfilePts = 7; // -gunwale -> -chine -> -keel -> keel -> +keel -> +chine -> +gunwale
            float[] crossXFrac = { -1.00f, -0.86f, -0.35f, 0.0f, 0.35f, 0.86f, 1.00f };
            float[] crossYBase = {  1.05f,  0.42f, -0.32f, -0.45f, -0.32f, 0.42f, 1.05f };

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var hullTris = new List<int>();
            var deckTris = new List<int>();

            for (int iz = 0; iz <= zSegs; iz++)
            {
                float u = iz / (float)zSegs; // 0 = stern (-7.8m), 1 = bow (+7.8m)
                float z = Mathf.Lerp(-7.8f, 7.8f, u);
                float endDist = Mathf.Abs(u - 0.5f) * 2.0f; // 0 at midship, 1 at bow/stern tips
                float halfBeam = Mathf.Lerp(1.98f, 0.16f, Mathf.Pow(endDist, 1.65f));
                float sheerLift = Mathf.Pow(endDist, 2.2f) * 1.15f;

                for (int ic = 0; ic < crossProfilePts; ic++)
                {
                    float px = crossXFrac[ic] * halfBeam;
                    float py = crossYBase[ic] * Mathf.Lerp(1.0f, 0.58f, endDist * 0.7f) + sheerLift;
                    verts.Add(new Vector3(px, py, z));
                    uvs.Add(new Vector2(ic * 0.35f, u * 4.5f));
                }
            }

            for (int iz = 0; iz < zSegs; iz++)
            {
                int rowA = iz * crossProfilePts;
                int rowB = (iz + 1) * crossProfilePts;
                for (int ic = 0; ic < crossProfilePts - 1; ic++)
                {
                    int a = rowA + ic;
                    int b = rowA + ic + 1;
                    int c = rowB + ic;
                    int d = rowB + ic + 1;
                    // Double-sided hull strakes so both outer clinker hull and inner gunwales render cleanly
                    hullTris.Add(a); hullTris.Add(b); hullTris.Add(d);
                    hullTris.Add(a); hullTris.Add(d); hullTris.Add(c);
                    hullTris.Add(a); hullTris.Add(d); hullTris.Add(b);
                    hullTris.Add(a); hullTris.Add(c); hullTris.Add(d);
                }

                // Flat inner plank deck spanning between left chine/gunwale and right chine/gunwale
                int dL0 = rowA + 1, dR0 = rowA + crossProfilePts - 2;
                int dL1 = rowB + 1, dR1 = rowB + crossProfilePts - 2;
                deckTris.Add(dL0); deckTris.Add(dL1); deckTris.Add(dR1);
                deckTris.Add(dL0); deckTris.Add(dR1); deckTris.Add(dR0);
            }

            var mesh = new Mesh { name = "Zone2_VikingDrakkarHullMesh", subMeshCount = 2 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(hullTris, 0);
            mesh.SetTriangles(deckTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform BuildVikingTimberJetty(
            Transform parent,
            string name,
            Vector2 startShoreXZ,
            Vector2 endWaterXZ,
            float deckY,
            float width,
            Zone2AssetPack assets)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            Vector2 span2 = endWaterXZ - startShoreXZ;
            float len = span2.magnitude;
            Vector2 fwd2 = span2 / Mathf.Max(0.01f, len);
            float yaw = Mathf.Atan2(fwd2.x, fwd2.y) * Mathf.Rad2Deg;

            Vector2 mid2 = (startShoreXZ + endWaterXZ) * 0.5f;
            root.transform.position = new Vector3(mid2.x, deckY, mid2.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Smooth walkable solid plank deck + gently sloped entry ramp onto shore
            CreateBoxPart(root.transform, "Jetty_MainPlankDeck", new Vector3(0f, -0.12f, 0f), new Vector3(width, 0.24f, len), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: true);
            CreateBoxPart(root.transform, "Jetty_ShoreEntryRamp", new Vector3(0f, -0.22f, -len * 0.5f - 1.1f), new Vector3(width * 0.94f, 0.22f, 2.6f), Quaternion.Euler(-7f, 0f, 0f), assets.vikingWeatheredPlankMat, withCollider: true);

            // Side timber curbs, mooring piling posts & warm Viking lantern posts
            int postPairs = Mathf.Max(3, Mathf.RoundToInt(len / 3.8f));
            for (int i = 0; i <= postPairs; i++)
            {
                float lz = Mathf.Lerp(-len * 0.46f, len * 0.48f, i / (float)postPairs);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lx = side * (width * 0.5f + 0.16f);
                    CreateCylinderPart(root.transform, $"Jetty_PilingPost_{i}_{side}", new Vector3(lx, -1.35f, lz), new Vector3(0.36f, 2.25f, 0.36f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: true);
                }
            }

            // Twin flickering braziers at the water tip of the jetty welcoming jumpers onto the first lilypad!
            for (int side = -1; side <= 1; side += 2)
            {
                var tipPost = CreateGroup(root.transform, $"Jetty_TipLantern_{side}");
                tipPost.localPosition = new Vector3(side * (width * 0.5f - 0.2f), 0.0f, len * 0.46f);
                BuildStandingBrazierVisualAtLocalZero(tipPost, 0.88f, assets);
            }

            var safeAnchor = new GameObject("Jetty_SafeTipAnchor");
            safeAnchor.transform.SetParent(root.transform, false);
            safeAnchor.transform.localPosition = new Vector3(0f, 0.08f, len * 0.34f);
            return safeAnchor.transform;
        }

        private static void BuildAnchoredVikingDrakkarLongship(
            Transform parent,
            Vector3 worldPos,
            float yawDeg,
            Vector3 mooringPostWorld,
            Zone2AssetPack assets)
        {
            var ship = new GameObject("Viking_Drakkar_Longship");
            ship.transform.SetParent(parent, false);
            ship.transform.position = worldPos;
            ship.transform.rotation = Quaternion.Euler(2.5f, yawDeg, -3.5f); // Slight natural buoyancy tilt in the cove!

            // 1. Sleek sculpted clinker-built curved oak longship hull (~16.6m long, continuous curved ribs!)
            Mesh drakkarHullMesh = SaveOrReplaceMeshAsset(
                $"{AssetOutFolder}/Zone2_VikingDrakkarHullMesh.asset",
                GenerateSleekDrakkarClinkerHullMesh());
            var hullGo = new GameObject("Drakkar_SculptedClinkerHull");
            hullGo.transform.SetParent(ship.transform, false);
            hullGo.AddComponent<MeshFilter>().sharedMesh = drakkarHullMesh;
            hullGo.AddComponent<MeshRenderer>().sharedMaterials = new[] { assets.vikingDarkTimberMat, assets.vikingWeatheredPlankMat };
            hullGo.AddComponent<MeshCollider>().sharedMesh = drakkarHullMesh;

            // Keel spine
            CreateBoxPart(ship.transform, "Drakkar_KeelSpine", new Vector3(0f, 0.05f, 0.1f), new Vector3(0.38f, 0.85f, 15.6f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);

            // 2. Sweeping Carved Dragon-Head Prow (+Z bow) & Curled Serpent Tail Stern (-Z stern)
            CreateBoxPart(ship.transform, "Drakkar_BowNeckLower", new Vector3(0f, 1.45f, 7.85f), new Vector3(0.36f, 2.15f, 0.62f), Quaternion.Euler(-24f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: true);
            CreateBoxPart(ship.transform, "Drakkar_BowNeckUpper", new Vector3(0f, 3.05f, 8.55f), new Vector3(0.32f, 1.75f, 0.52f), Quaternion.Euler(-8f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            // Sculpted Dragon Skull, Open Snout & Twin Horns
            CreateBoxPart(ship.transform, "Drakkar_DragonHeadSkull", new Vector3(0f, 3.95f, 8.95f), new Vector3(0.54f, 0.56f, 0.92f), Quaternion.Euler(10f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(ship.transform, "Drakkar_DragonUpperSnout", new Vector3(0f, 3.98f, 9.62f), new Vector3(0.38f, 0.28f, 0.82f), Quaternion.Euler(6f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(ship.transform, "Drakkar_DragonLowerJaw", new Vector3(0f, 3.68f, 9.52f), new Vector3(0.32f, 0.18f, 0.72f), Quaternion.Euler(22f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateCylinderPart(ship.transform, $"Drakkar_DragonHorn_{side}", new Vector3(side * 0.30f, 4.35f, 8.65f), new Vector3(0.11f, 0.52f, 0.11f), Quaternion.Euler(-38f, side * -18f, side * 24f), assets.vikingCarvedHornMat, withCollider: false);
                CreateBoxPart(ship.transform, $"Drakkar_DragonGlowingEye_{side}", new Vector3(side * 0.26f, 4.04f, 9.16f), new Vector3(0.06f, 0.09f, 0.14f), Quaternion.identity, assets.vikingRuneGlowMat, withCollider: false);
            }

            // Curled Serpent Stern (-Z)
            CreateBoxPart(ship.transform, "Drakkar_SternPostLower", new Vector3(0f, 1.45f, -7.65f), new Vector3(0.34f, 2.05f, 0.56f), Quaternion.Euler(24f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(ship.transform, "Drakkar_SternCurlTip", new Vector3(0f, 2.95f, -8.15f), new Vector3(0.28f, 1.25f, 0.45f), Quaternion.Euler(-14f, 0f, 0f), assets.vikingCarvedHornMat, withCollider: false);

            // 3. Central Timber Mast, Cross-Yardarm & Striped Norse Sail
            CreateCylinderPart(ship.transform, "Drakkar_MainMast", new Vector3(0f, 4.65f, 0.35f), new Vector3(0.34f, 4.45f, 0.34f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: true);
            CreateCylinderPart(ship.transform, "Drakkar_CrossYardarm", new Vector3(0f, 7.35f, 0.55f), new Vector3(0.20f, 3.85f, 0.20f), Quaternion.Euler(0f, 0f, 90f), assets.vikingDarkTimberMat, withCollider: false);
            // Furled / semi-billowing Norse sail panel
            CreateBoxPart(ship.transform, "Drakkar_FurledNorseSail", new Vector3(0f, 5.85f, 0.82f), new Vector3(6.8f, 2.75f, 0.18f), Quaternion.Euler(10f, 0f, 0f), assets.vikingSailClothMat, withCollider: false);

            // Masthead wind-fluttering Viking Pennant
            var mastBanner = new GameObject("Drakkar_MastheadWindBanner");
            mastBanner.transform.SetParent(ship.transform, false);
            mastBanner.transform.localPosition = new Vector3(0f, 8.85f, 0.35f);
            mastBanner.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            mastBanner.transform.localScale = new Vector3(0.75f, 0.85f, 1f);
            mastBanner.AddComponent<MeshFilter>().sharedMesh = assets.bannerClothMesh;
            mastBanner.AddComponent<MeshRenderer>().sharedMaterial = assets.vikingBannerWindMat;

            // 4. 12 Round Viking Bossed Shields & Stowed Oars mounted along Port & Starboard Gunwales!
            for (int side = -1; side <= 1; side += 2)
            {
                for (int s = 0; s < 6; s++)
                {
                    float lz = Mathf.Lerp(-4.4f, 4.6f, s / 5f);
                    float hullHalfW = Mathf.Lerp(1.85f, 1.35f, Mathf.Abs(lz) / 5.2f);
                    Vector3 shPos = new Vector3(side * (hullHalfW + 0.08f), 0.78f, lz);
                    Material shMat = (s % 2 == 0) ? assets.vikingShieldRedMat : assets.vikingDarkTimberMat;

                    CreateCylinderPart(ship.transform, $"Drakkar_Shield_{side}_{s}", shPos, new Vector3(0.86f, 0.05f, 0.86f), Quaternion.Euler(0f, 0f, side * 82f), shMat, withCollider: false);
                    CreateCylinderPart(ship.transform, $"Drakkar_ShieldBoss_{side}_{s}", shPos + new Vector3(side * 0.05f, 0f, 0f), new Vector3(0.24f, 0.07f, 0.24f), Quaternion.Euler(0f, 0f, side * 82f), assets.vikingForgedIronMat, withCollider: false);

                    if (s % 2 == 1)
                    {
                        CreateCylinderPart(ship.transform, $"Drakkar_Oar_{side}_{s}", shPos + new Vector3(side * 0.75f, -0.38f, -0.35f), new Vector3(0.08f, 1.65f, 0.08f), Quaternion.Euler(18f, 0f, side * 56f), assets.vikingWeatheredPlankMat, withCollider: false);
                    }
                }
            }

            // 5. Mooring line tying Drakkar bow to the lakeside Viking jetty
            Vector3 bowTieWorld = ship.transform.TransformPoint(new Vector3(-0.3f, 1.25f, 7.2f));
            Vector3 ropeMid = (bowTieWorld + mooringPostWorld) * 0.5f;
            Vector3 ropeSpan = mooringPostWorld - bowTieWorld;
            if (ropeSpan.magnitude > 0.5f)
            {
                var ropeGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ropeGo.name = "Drakkar_MooringRope";
                Object.DestroyImmediate(ropeGo.GetComponent<Collider>());
                ropeGo.transform.SetParent(parent, false);
                ropeGo.transform.position = ropeMid;
                ropeGo.transform.rotation = Quaternion.FromToRotation(Vector3.up, ropeSpan.normalized);
                ropeGo.transform.localScale = new Vector3(0.09f, ropeSpan.magnitude * 0.5f, 0.09f);
                ropeGo.GetComponent<MeshRenderer>().sharedMaterial = assets.vikingWeatheredPlankMat;
            }
        }

        // =========================================================================================
        // 6. SECTION 04: MODULAR CIRCULAR ARENA SUB-ASSEMBLY ("Zone2_CircularArenaIsland")
        // =========================================================================================
        private static GameObject BuildModularCircularArenaIsland(Transform containerParent, Zone2AssetPack assets)
        {
            Vector3 groundedPos = new Vector3(
                Zone2FrostlandsHeightField.CircularArenaCenterXZ.x,
                Zone2FrostlandsHeightField.CircularArenaFloorY,
                Zone2FrostlandsHeightField.CircularArenaCenterXZ.y);

            // Standalone Modular Root: moving Zone2_CircularArenaIsland.transform.position.y lifts the ENTIRE
            // circular arena floor + 360-degree ring of mountains + conical rock underbelly + all rim decor as ONE piece!
            var islandRoot = new GameObject("Zone2_CircularArenaIsland");
            islandRoot.transform.SetParent(containerParent, false);
            islandRoot.transform.position = groundedPos;
            islandRoot.transform.rotation = Quaternion.identity;
            islandRoot.transform.localScale = Vector3.one;

            var islandCtrl = islandRoot.AddComponent<Zone2CircularArenaIsland>();
            islandCtrl.groundedWorldPosition = groundedPos;
            islandCtrl.playableInnerRadius = Zone2FrostlandsHeightField.CircularArenaInnerRadius;
            islandCtrl.outerMountainSkirtRadius = Zone2FrostlandsHeightField.CircularArenaOuterRadius;

            // 1. Modular Circular Floor (R = 40m) + 360-Degree Ring of Arena Mountains (R = 40m..62m) + Independent MeshCollider!
            var topDeckGo = new GameObject("Arena_ModularTopDeck_And_360MountainRing");
            topDeckGo.transform.SetParent(islandRoot.transform, false);
            topDeckGo.AddComponent<MeshFilter>().sharedMesh = assets.modularArenaTopAndRimMesh;
            topDeckGo.AddComponent<MeshRenderer>().sharedMaterial = assets.terrainMat;
            topDeckGo.AddComponent<MeshCollider>().sharedMesh = assets.modularArenaTopAndRimMesh;

            // 2. Sculpted Stratified Floating-Island Rock Underbelly (32m deep fractured rock hull + hanging crag spurs!)
            var underbellyGo = new GameObject("Arena_FloatingConicalRockUnderbelly");
            underbellyGo.transform.SetParent(islandRoot.transform, false);
            underbellyGo.AddComponent<MeshFilter>().sharedMesh = assets.modularArenaUnderbellyMesh;
            underbellyGo.AddComponent<MeshRenderer>().sharedMaterial = assets.arenaUnderbellyRockMat;
            underbellyGo.AddComponent<MeshCollider>().sharedMesh = assets.modularArenaUnderbellyMesh;

            Transform underStalactites = CreateGroup(underbellyGo.transform, "Underbelly_HangingRockAndIceSpires");
            for (int i = 0; i < 16; i++)
            {
                float ang = (i / 16f) * Mathf.PI * 2f;
                float rad = (i % 2 == 0) ? 38f : 22f;
                float yBase = (i % 2 == 0) ? -9.5f : -19.5f;
                bool isIce = (i % 4 == 0);
                var sp = new GameObject($"Underbelly_HangingSpire_{i:D2}");
                sp.transform.SetParent(underStalactites, false);
                sp.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, yBase, Mathf.Sin(ang) * rad);
                sp.transform.localRotation = Quaternion.Euler(180f + Mathf.Sin(i * 2.1f) * 6f, i * 37f, Mathf.Cos(i * 1.7f) * 6f);
                sp.transform.localScale = isIce
                    ? new Vector3(2.3f, 2.8f, 2.3f)
                    : new Vector3(1.85f, (i % 2 == 0) ? 2.4f : 3.0f, 1.85f);
                sp.AddComponent<MeshFilter>().sharedMesh = isIce ? assets.iceCrystalClusterMesh : assets.mountainMassifMeshes[i % assets.mountainMassifMeshes.Length];
                sp.AddComponent<MeshRenderer>().sharedMaterial = isIce ? assets.iceCrystalMat : assets.arenaUnderbellyRockMat;
            }

            // 3. Modular Mountain Crest Peaks, Glacier Ice Spires, Southern Pass Dragon-Arch & Ritual Rim Braziers/Banners
            // ALL parented under Zone2_CircularArenaIsland so they levitate together!
            Transform rimDecor = CreateGroup(islandRoot.transform, "Arena_ModularMountainPeaks_And_VikingSanctuaryDecor");

            // Monumental Viking Dragon-Prow Gateway framing the Southern Mountain Pass (local (0, 0, +46.5))
            BuildVikingDragonTimberGateLocal(
                rimDecor, "CircularArena_SouthPass_GrandDragonGate",
                localPos: new Vector3(0f, 0.0f, 47.0f),
                localYawDeg: 180f,
                spanWidth: 11.4f,
                height: 9.2f,
                assets);

            // 24 Sculpted Snow-Crowned Mountain Massifs crowning the 360-degree mountain ring (R = 50.8m)
            Random.State prev = Random.state;
            Random.InitState(77204);
            for (int i = 0; i < 24; i++)
            {
                float angDeg = i * 15f;
                // Keep the Southern Pass corridor (around +90 deg, i.e., localZ > 0, localX ~ 0) clear!
                if (angDeg > 70f && angDeg < 110f) continue;

                float rad = angDeg * Mathf.Deg2Rad;
                float rCrest = 48.8f + Random.Range(-0.8f, 0.9f);
                float lx = Mathf.Cos(rad) * rCrest;
                float lz = Mathf.Sin(rad) * rCrest;
                float ly = Zone2FrostlandsHeightField.EvalModularArenaLocalHeight(lx, lz, out _);

                Mesh crownMesh = assets.mountainMassifMeshes[i % assets.mountainMassifMeshes.Length];
                float sxz = Random.Range(1.90f, 2.40f);

                var crestSpire = new GameObject($"ArenaRing_CrownPeak_{i:D2}");
                crestSpire.transform.SetParent(rimDecor, false);
                crestSpire.transform.localPosition = new Vector3(lx, ly - 4.0f, lz);
                crestSpire.transform.localRotation = Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(0f, 360f), Random.Range(-3f, 3f));
                crestSpire.transform.localScale = new Vector3(sxz, Random.Range(2.75f, 3.85f), sxz * Random.Range(0.88f, 1.12f));
                crestSpire.AddComponent<MeshFilter>().sharedMesh = crownMesh;
                crestSpire.AddComponent<MeshRenderer>().sharedMaterial = assets.arenaMountainRockMat;
                crestSpire.AddComponent<MeshCollider>().sharedMesh = crownMesh;

                // Inner Rim Glacier Ice Crystals & Runic Ritual Pillars at R = 39.2m (keeping full 76m central arena floor 100% open!)
                if (i % 2 == 0)
                {
                    float rInner = 39.2f;
                    float ix = Mathf.Cos(rad) * rInner;
                    float iz = Mathf.Sin(rad) * rInner;
                    float iy = Zone2FrostlandsHeightField.EvalModularArenaLocalHeight(ix, iz, out _);
                    float inwardYaw = Mathf.Atan2(-ix, -iz) * Mathf.Rad2Deg;

                    if (i % 4 == 0)
                    {
                        SpawnVikingRunestoneLocal(rimDecor, $"ArenaRim_Runestone_{i:D2}", new Vector3(ix, iy, iz), inwardYaw, 1.32f, assets);
                        SpawnVikingWindBannerPoleLocal(rimDecor, $"ArenaRim_ClanBanner_{i:D2}", new Vector3(ix * 0.96f, iy, iz * 0.96f) + new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * 2.2f, inwardYaw, 1.18f, assets);
                    }
                    else
                    {
                        var iceGo = new GameObject($"ArenaRim_GlacierCrystal_{i:D2}");
                        iceGo.transform.SetParent(rimDecor, false);
                        iceGo.transform.localPosition = new Vector3(ix, iy - 0.1f, iz);
                        iceGo.transform.localRotation = Quaternion.Euler(0f, inwardYaw, 0f);
                        iceGo.transform.localScale = Vector3.one * 1.55f;
                        iceGo.AddComponent<MeshFilter>().sharedMesh = assets.iceCrystalClusterMesh;
                        iceGo.AddComponent<MeshRenderer>().sharedMaterial = assets.iceCrystalMat;
                        iceGo.AddComponent<MeshCollider>().sharedMesh = assets.iceCrystalClusterMesh;

                        var brazGo = CreateGroup(rimDecor, $"ArenaRim_IronBrazier_{i:D2}");
                        brazGo.localPosition = new Vector3(ix * 0.93f, iy, iz * 0.93f);
                        BuildStandingBrazierVisualAtLocalZero(brazGo, 1.12f, assets);
                    }
                }
            }
            Random.state = prev;

            return islandRoot;
        }

        // =========================================================================================
        // 7. SECTION 05: VIKING WATCHTOWERS, PALISADES, CAMPS & PROGRESSIVE WINTER FOREST
        // =========================================================================================
        private static void BuildVikingDecorAndProgressiveForest(Transform parent, Zone2AssetPack assets)
        {
            Random.State prev = Random.state;
            Random.InitState(93107);

            // 1. Atmospheric Non-Interactive Viking Camps, Watchtowers, Broken Palisades & Firewood Stacks
            Transform campsGroup = CreateGroup(parent, "Viking_Watchtowers_Camps_And_Palisades");
            GameObject firewoodPref = LoadPrefab("Prop_Village_Firewood_Stacks") ?? LoadPrefab("Prop_Village_Crates_Barrels_Firewood");
            GameObject cratePref = LoadPrefab("Prop_BarrelCrate_Cluster_03") ?? LoadPrefab("Prop_BarrelCrate_Cluster_01");
            GameObject campfirePref = LoadPrefab("Prop_Monster_Campfire");
            GameObject palisadePref = LoadPrefab("Wall_Palisade_Segment");

            // Outpost A: Foothill Lookout Camp overlooking the Great Lake fork (-184, -84)
            BuildVikingOutpostCluster(campsGroup, "Foothill_LakeOverlook_VikingCamp", new Vector2(-182.0f, -84.0f), yawDeg: -35f, withWatchtower: true, assets, firewoodPref, cratePref, campfirePref, palisadePref);

            // Outpost B: Eastern Hairpin Bend Waystation (-394, -124)
            BuildVikingOutpostCluster(campsGroup, "EastBend_FrostWaystation_Camp", new Vector2(-392.0f, -124.0f), yawDeg: 75f, withWatchtower: false, assets, firewoodPref, cratePref, campfirePref, palisadePref);

            // Outpost C: Mid-Valley Watchtower & Broken Norse Palisade Barricade (-336, -204)
            BuildVikingOutpostCluster(campsGroup, "MidValley_Watchtower_Outpost", new Vector2(-334.0f, -202.0f), yawDeg: 145f, withWatchtower: true, assets, firewoodPref, cratePref, campfirePref, palisadePref);

            // Outpost D: West-Central S-Bend Mountain Foot Camp (-186, -308)
            BuildVikingOutpostCluster(campsGroup, "MountainBend_Snowbound_VikingCamp", new Vector2(-188.0f, -308.0f), yawDeg: -105f, withWatchtower: true, assets, firewoodPref, cratePref, campfirePref, palisadePref);

            // Outpost E: Northern Blizzard Staging Camp beside the Circular Arena approach (-262, -392)
            BuildVikingOutpostCluster(campsGroup, "ArenaApproach_Blizzard_StagingCamp", new Vector2(-262.0f, -392.0f), yawDeg: 100f, withWatchtower: false, assets, firewoodPref, cratePref, campfirePref, palisadePref);

            // 2. Progressive Nordic Forest (~240 Trees transitioning from Dark Spruce -> Frosted Pine -> Snow-Laden White Pines!)
            Transform forestGroup = CreateGroup(parent, "Progressive_Nordic_And_SnowLaden_Forest");
            GameObject pinePrefab = LoadPrefab("SV_Tree_Pine_Tall") ?? LoadPrefab("Tree_Pine_Tall");
            GameObject twistedOakPrefab = LoadPrefab("SV_Tree_Oak_Twisted") ?? LoadPrefab("Tree_Oak_Twisted");
            GameObject boulderA = LoadPrefab("SV_Boulder_A");
            GameObject bush0 = LoadPrefab("SV_Bush_0");

            int placedTrees = 0;
            for (int attempt = 0; attempt < 2400 && placedTrees < 245; attempt++)
            {
                float tx = Random.Range(-505f, -35f);
                float tz = Random.Range(-525f, -38f);

                // Never place inside StarterVillage_Terrain [-140..140]^2!
                if (tx > -142f && tz > -142f) continue;

                // Keep all roads, Great Lake basin, and Circular Arena footprint 100% clear!
                if (Zone2FrostlandsHeightField.GetMinZone2TrailDistance(tx, tz) < 9.2f) continue;
                if (Zone2FrostlandsHeightField.EvalOrganicGreatLakeRadiusNorm(tx, tz) < 1.10f) continue;
                if (Vector2.Distance(new Vector2(tx, tz), Zone2FrostlandsHeightField.CircularArenaCenterXZ) < Zone2FrostlandsHeightField.CircularArenaOuterRadius + 6.0f)
                    continue;

                Vector3 nrm = EstimateBaseTerrainNormal(tx, tz);
                if (nrm.y < 0.75f) continue; // Skip steep cliff walls

                float ty = SampleBaseTerrainOnlyHeight(tx, tz);
                if (ty > 48.0f) continue;

                float snowProg = Zone2FrostlandsHeightField.EvalSnowProgression(tx, tz, ty);
                GameObject treePref = (snowProg < 0.32f && placedTrees % 5 == 0 && twistedOakPrefab != null)
                    ? twistedOakPrefab
                    : pinePrefab;
                if (treePref == null) continue;

                GameObject tr = PlacePrefabOnBaseTerrain(
                    treePref, forestGroup, $"Zone2_NordicTree_{placedTrees:D3}",
                    tx, tz, Random.Range(0.92f, 1.42f), Random.Range(0f, 360f), yOffset: -0.18f);

                Material targetFoliageMat = snowProg >= 0.68f
                    ? assets.snowLadenPineMat
                    : (snowProg >= 0.34f ? assets.frostedMidPineMat : assets.nordicColdPineMat);
                TintTreeFoliageForFrostlands(tr, targetFoliageMat, assets.vikingDarkTimberMat);
                placedTrees++;

                // Companion frost boulders, ice crystals & frozen shrubs
                if (placedTrees % 4 == 0 && boulderA != null)
                {
                    Material rm = snowProg > 0.62f ? assets.snowRockMat : assets.glacierGraniteMat;
                    PlacePrefabOnBaseTerrain(
                        boulderA, forestGroup, $"Zone2_ValleyBoulder_{placedTrees:D3}",
                        tx + Random.Range(-3.5f, 3.5f), tz + Random.Range(-3.5f, 3.5f),
                        Random.Range(0.85f, 1.85f), Random.Range(0f, 360f),
                        yOffset: -0.22f, overrideMat: rm, addMeshCollider: true);
                }
                if (snowProg > 0.45f && placedTrees % 7 == 0)
                {
                    SpawnMeshPropOnBaseTerrain(
                        assets.iceCrystalClusterMesh, new[] { assets.iceCrystalMat }, forestGroup,
                        $"Zone2_GlacierCrystal_{placedTrees:D3}",
                        tx + Random.Range(-3.2f, 3.2f), tz + Random.Range(-3.2f, 3.2f),
                        Vector3.one * Random.Range(0.9f, 1.65f),
                        Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f)),
                        yOffset: -0.10f, addCollider: true);
                }
                else if (snowProg < 0.55f && placedTrees % 3 == 0 && bush0 != null)
                {
                    PlacePrefabOnBaseTerrain(
                        bush0, forestGroup, $"Zone2_FrostShrub_{placedTrees:D3}",
                        tx + Random.Range(-2.8f, 2.8f), tz + Random.Range(-2.8f, 2.8f),
                        Random.Range(0.9f, 1.4f), Random.Range(0f, 360f),
                        yOffset: -0.08f, overrideMat: targetFoliageMat);
                }
            }

            // 3. Combined Tundra Grass Patches in Foothills & Mid-Valley (4 regional static meshes for high FPS!)
            BuildCombinedFrostGrassSectors(parent, assets);

            Random.state = prev;
        }

        private static void BuildCombinedFrostGrassSectors(Transform parent, Zone2AssetPack assets)
        {
            if (assets.frostGrassClumpMesh == null) return;
            Transform grassRoot = CreateGroup(parent, "Combined_NordicTundraGrass_Sectors");

            var combines = new List<CombineInstance>[4];
            for (int i = 0; i < 4; i++) combines[i] = new List<CombineInstance>(320);

            int placed = 0;
            for (int attempt = 0; attempt < 3600 && placed < 960; attempt++)
            {
                float gx = Random.Range(-485f, -142f);
                float gz = Random.Range(-365f, -38f);

                float snowProg = Zone2FrostlandsHeightField.EvalSnowProgression(gx, gz);
                if (snowProg > 0.78f && Random.value > 0.18f) continue; // Deep northern snow buries most grass tufts!
                if (Zone2FrostlandsHeightField.GetMinZone2TrailDistance(gx, gz) < 4.8f) continue;
                if (Zone2FrostlandsHeightField.EvalOrganicGreatLakeRadiusNorm(gx, gz) < 1.08f) continue;

                Vector3 nrm = EstimateBaseTerrainNormal(gx, gz);
                if (nrm.y < 0.82f) continue;

                float gy = SampleBaseTerrainOnlyHeight(gx, gz);
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, nrm, 0.5f))
                               * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float sc = Random.Range(0.85f, 1.40f) * Mathf.Lerp(1.0f, 0.65f, snowProg);

                int sIdx = (gx < -310f ? 1 : 0) + (gz < -200f ? 2 : 0);
                combines[sIdx].Add(new CombineInstance
                {
                    mesh = assets.frostGrassClumpMesh,
                    transform = Matrix4x4.TRS(new Vector3(gx, gy - 0.02f, gz), rot, Vector3.one * sc)
                });
                placed++;
            }

            for (int s = 0; s < 4; s++)
            {
                if (combines[s].Count == 0) continue;
                var m = new Mesh { name = $"Zone2_CombinedTundraGrass_S{s}", indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(combines[s].ToArray(), mergeSubMeshes: true, useMatrices: true);
                m.RecalculateBounds();
                Mesh saved = SaveOrReplaceMeshAsset($"{AssetOutFolder}/Zone2_CombinedTundraGrass_S{s}.asset", m);

                var go = new GameObject($"NordicTundraGrass_Sector_{s + 1}");
                go.transform.SetParent(grassRoot, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = saved;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = assets.frostGrassBladeMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // =========================================================================================
        // 8. VIKING ARCHITECTURAL PREFAB / PROCEDURAL BUILDERS (DRAGON GATES, WATCHTOWERS, BRAZIERS)
        // =========================================================================================
        private static void BuildVikingDragonTimberGate(
            Transform parent,
            string name,
            Vector2 centerXZ,
            Vector2 roadTangentXZ,
            float spanWidth,
            float height,
            Zone2AssetPack assets)
        {
            float y = SampleBaseTerrainOnlyHeight(centerXZ.x, centerXZ.y);
            float yaw = Mathf.Atan2(roadTangentXZ.x, roadTangentXZ.y) * Mathf.Rad2Deg;
            BuildVikingDragonTimberGateInternal(parent, name, new Vector3(centerXZ.x, y, centerXZ.y), yaw, isLocalSpace: false, spanWidth, height, assets);
        }

        private static void BuildVikingDragonTimberGateLocal(
            Transform parent,
            string name,
            Vector3 localPos,
            float localYawDeg,
            float spanWidth,
            float height,
            Zone2AssetPack assets)
        {
            BuildVikingDragonTimberGateInternal(parent, name, localPos, localYawDeg, isLocalSpace: true, spanWidth, height, assets);
        }

        private static void BuildVikingDragonTimberGateInternal(
            Transform parent,
            string name,
            Vector3 pos,
            float yawDeg,
            bool isLocalSpace,
            float spanWidth,
            float height,
            Zone2AssetPack assets)
        {
            var gate = new GameObject(name);
            gate.transform.SetParent(parent, false);
            if (isLocalSpace)
            {
                gate.transform.localPosition = pos;
                gate.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            else
            {
                gate.transform.position = pos;
                gate.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            }

            float halfSpan = spanWidth * 0.5f;

            // Twin heavy timber A-frame pillars, iron collars, knee braces, hanging lanterns & detailed clan shields!
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * halfSpan;
                CreateBoxPart(gate.transform, $"Gate_StonePlinth_{side}", new Vector3(px, 0.35f, 0f), new Vector3(1.65f, 1.05f, 1.75f), Quaternion.identity, assets.glacierGraniteMat, withCollider: true);
                CreateBoxPart(gate.transform, $"Gate_StoneCap_{side}", new Vector3(px, 0.88f, 0f), new Vector3(1.78f, 0.16f, 1.88f), Quaternion.identity, assets.snowRockMat, withCollider: false);
                CreateCylinderPart(gate.transform, $"Gate_MainTimberColumn_{side}", new Vector3(px, height * 0.5f, 0f), new Vector3(0.76f, height * 0.52f, 0.76f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: true);
                CreateCylinderPart(gate.transform, $"Gate_AngledButtress_{side}", new Vector3(px + side * 0.92f, height * 0.38f, 0f), new Vector3(0.48f, height * 0.44f, 0.48f), Quaternion.Euler(0f, 0f, side * 14f), assets.vikingDarkTimberMat, withCollider: true);
                CreateBoxPart(gate.transform, $"Gate_KneeBrace_{side}", new Vector3(px - side * 0.95f, height - 1.25f, 0f), new Vector3(1.85f, 0.34f, 0.44f), Quaternion.Euler(0f, 0f, side * 42f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(gate.transform, $"Gate_IronStrapLow_{side}", new Vector3(px, 1.85f, 0f), new Vector3(0.86f, 0.24f, 0.86f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
                CreateBoxPart(gate.transform, $"Gate_IronStrapHigh_{side}", new Vector3(px, height - 1.15f, 0f), new Vector3(0.86f, 0.24f, 0.86f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);

                // Layered shingled roof rafters + snow cap on top + outward Dragon-Head finial!
                CreateBoxPart(gate.transform, $"Gate_ShingleGable_{side}", new Vector3(side * (halfSpan * 0.52f), height + 1.02f, 0f), new Vector3(halfSpan * 1.32f, 0.24f, 1.65f), Quaternion.Euler(0f, 0f, -side * 19f), assets.vikingRoofShingleMat, withCollider: false);
                CreateBoxPart(gate.transform, $"Gate_SnowRoofCap_{side}", new Vector3(side * (halfSpan * 0.52f), height + 1.18f, 0f), new Vector3(halfSpan * 1.30f, 0.14f, 1.56f), Quaternion.Euler(0f, 0f, -side * 19f), assets.snowRockMat, withCollider: false);
                CreateBoxPart(gate.transform, $"Gate_GableRafter_{side}", new Vector3(side * (halfSpan * 0.52f), height + 0.90f, 0f), new Vector3(halfSpan * 1.30f, 0.34f, 0.56f), Quaternion.Euler(0f, 0f, -side * 19f), assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(gate.transform, $"Gate_DragonProwNeck_{side}", new Vector3(px + side * 0.72f, height + 0.60f, 0f), new Vector3(1.22f, 0.38f, 0.44f), Quaternion.Euler(0f, 0f, side * 32f), assets.vikingDarkTimberMat, withCollider: false);
                CreateCylinderPart(gate.transform, $"Gate_CarvedHornFinial_{side}", new Vector3(px + side * 1.24f, height + 1.14f, 0f), new Vector3(0.18f, 0.70f, 0.18f), Quaternion.Euler(0f, 0f, -side * 28f), assets.vikingCarvedHornMat, withCollider: false);

                // Hanging wrought-iron fire lantern swinging beneath the lintel
                SpawnHangingVikingLantern(gate.transform, $"Gate_HangingLantern_{side}", new Vector3(px - side * 1.35f, height - 0.65f, 0f), assets, lightRange: 10.5f, intensity: 2.3f);

                // Hanging wind-fluttering Viking clan banner on each side pillar
                var bannerGo = new GameObject($"Gate_HangingBanner_{side}");
                bannerGo.transform.SetParent(gate.transform, false);
                bannerGo.transform.localPosition = new Vector3(px - side * 0.72f, height - 0.65f, -0.44f);
                bannerGo.transform.localScale = new Vector3(0.95f, 1.05f, 1f);
                bannerGo.AddComponent<MeshFilter>().sharedMesh = assets.bannerClothMesh;
                bannerGo.AddComponent<MeshRenderer>().sharedMaterial = assets.vikingBannerWindMat;

                // Detailed painted & iron-bossed Viking shield mounted at lintel junction (front + back)
                SpawnDetailedVikingShield(gate.transform, $"Gate_NorseShieldFront_{side}", new Vector3(px, height - 0.35f, -0.46f), Quaternion.Euler(90f, 0f, 0f), 1.15f, assets);
                SpawnDetailedVikingShield(gate.transform, $"Gate_NorseShieldBack_{side}", new Vector3(px, height - 0.35f, 0.46f), Quaternion.Euler(-90f, 0f, 0f), 1.15f, assets);
            }

            // Heavy horizontal double cross-lintel beam + ridgepole + central glowing Norse rune keystone
            CreateBoxPart(gate.transform, "Gate_MainCrossLintel", new Vector3(0f, height - 0.35f, 0f), new Vector3(spanWidth + 1.8f, 0.58f, 0.80f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(gate.transform, "Gate_TopRidgeBeam", new Vector3(0f, height + 1.65f, 0f), new Vector3(0.44f, 0.44f, 1.85f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(gate.transform, "Gate_ApexRuneCrest", new Vector3(0f, height + 2.05f, 0f), new Vector3(0.68f, 1.15f, 0.40f), Quaternion.identity, assets.vikingRunestoneMat, withCollider: false);
            CreateBoxPart(gate.transform, "Gate_ApexRuneGlow", new Vector3(0f, height + 2.05f, 0f), new Vector3(0.20f, 0.75f, 0.44f), Quaternion.identity, assets.vikingRuneGlowMat, withCollider: false);
        }

        private static void BuildVikingOutpostCluster(
            Transform parent,
            string name,
            Vector2 centerXZ,
            float yawDeg,
            bool withWatchtower,
            Zone2AssetPack assets,
            GameObject firewoodPref,
            GameObject cratePref,
            GameObject campfirePref,
            GameObject palisadePref)
        {
            float baseY = SampleBaseTerrainOnlyHeight(centerXZ.x, centerXZ.y);
            var camp = new GameObject(name);
            camp.transform.SetParent(parent, false);
            camp.transform.position = new Vector3(centerXZ.x, baseY, centerXZ.y);
            camp.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // 1. Central Viking Campfire Hearth + Simmering Iron Cauldron on Tripod + 2 Rough-Hewn Log Benches!
            if (campfirePref != null)
            {
                GameObject cf = (GameObject)PrefabUtility.InstantiatePrefab(campfirePref, camp.transform);
                cf.name = "Viking_CampfireHearth";
                cf.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                cf.transform.localScale = Vector3.one * 1.18f;
            }
            AttachWarmFireLightAndSmoke(camp.transform, new Vector3(0f, 0.55f, 0f), assets, lightRange: 15.5f, baseIntensity: 3.4f);
            SpawnVikingCauldronAndBenches(camp.transform, assets);

            // 2. Detailed Multi-Tier Norse Timber Watchtower (stone piers, X-bracing, planked deck, railing, ladder, shingled snow-capped gable roof & warm lantern!)
            if (withWatchtower)
            {
                BuildDetailedNorseWatchtower(camp.transform, new Vector3(-4.6f, 0f, -3.8f), 14f, assets);
            }

            // 3. Detailed Blender Shelter / Supply Props (MiniCamp tent/shelter, barrel clusters, firewood stacks, supply cart)
            GameObject tentPref = LoadPrefab("Lakeside_MiniCamp_TentAndFire");
            if (tentPref != null)
            {
                GameObject tent = (GameObject)PrefabUtility.InstantiatePrefab(tentPref, camp.transform);
                tent.name = "Viking_HideShelterAndGear";
                Vector3 wp = camp.transform.TransformPoint(new Vector3(4.2f, 0f, 3.6f));
                wp.y = SampleBaseTerrainOnlyHeight(wp.x, wp.z) - 0.08f;
                tent.transform.position = wp;
                tent.transform.localRotation = Quaternion.Euler(0f, -142f, 0f);
                tent.transform.localScale = Vector3.one * 0.92f;
            }

            if (palisadePref != null)
            {
                for (int p = 0; p < 2; p++)
                {
                    GameObject pal = (GameObject)PrefabUtility.InstantiatePrefab(palisadePref, camp.transform);
                    pal.name = $"BrokenNorsePalisade_{p}";
                    Vector3 lp = new Vector3(4.0f + p * 2.5f, 0f, -2.9f + p * 1.5f);
                    Vector3 wp = camp.transform.TransformPoint(lp);
                    wp.y = SampleBaseTerrainOnlyHeight(wp.x, wp.z) - 0.16f;
                    pal.transform.position = wp;
                    pal.transform.localRotation = Quaternion.Euler(p == 1 ? 6f : -2f, -35f + p * 22f, p == 1 ? -9f : 2f);
                    pal.transform.localScale = Vector3.one * 0.98f;
                }
            }

            if (firewoodPref != null)
            {
                GameObject fw = (GameObject)PrefabUtility.InstantiatePrefab(firewoodPref, camp.transform);
                fw.name = "Viking_FirewoodStack_Detailed";
                Vector3 wp = camp.transform.TransformPoint(new Vector3(2.9f, 0f, 1.8f));
                wp.y = SampleBaseTerrainOnlyHeight(wp.x, wp.z) - 0.05f;
                fw.transform.position = wp;
                fw.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            }
            // Woodcutter's Chopping Stump with Embedded Iron Axe beside the firewood stack
            var stump = CreateGroup(camp.transform, "Viking_ChoppingStumpAndAxe");
            stump.localPosition = new Vector3(2.15f, 0f, 1.45f);
            CreateCylinderPart(stump, "ChoppingStump", new Vector3(0f, 0.28f, 0f), new Vector3(0.58f, 0.30f, 0.58f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: true);
            CreateCylinderPart(stump, "WoodAxe_Handle", new Vector3(0.05f, 0.88f, 0f), new Vector3(0.06f, 0.48f, 0.06f), Quaternion.Euler(0f, 0f, -28f), assets.vikingWeatheredPlankMat, withCollider: false);
            CreateBoxPart(stump, "WoodAxe_IronBlade", new Vector3(-0.08f, 0.58f, 0f), new Vector3(0.24f, 0.16f, 0.04f), Quaternion.Euler(0f, 0f, -28f), assets.vikingForgedIronMat, withCollider: false);

            if (cratePref != null)
            {
                GameObject cr = (GameObject)PrefabUtility.InstantiatePrefab(cratePref, camp.transform);
                cr.name = "Viking_SupplyBarrelsAndCrates";
                Vector3 wp = camp.transform.TransformPoint(new Vector3(-2.6f, 0f, 2.5f));
                wp.y = SampleBaseTerrainOnlyHeight(wp.x, wp.z) - 0.05f;
                cr.transform.position = wp;
                cr.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
            }

            // 4. Handcrafted Norse Weapon & Shield Rack + Standing Street Lantern + Clan Banner
            SpawnVikingWeaponRack(camp.transform, new Vector3(-1.4f, 0f, 3.3f), 160f, assets);
            SpawnVikingWindBannerPoleLocal(camp.transform, "Camp_NorseBanner", new Vector3(3.6f, 0f, 0.3f), -30f, 1.08f, assets);

            GameObject lanternPref = LoadPrefab("Prop_Street_Lantern");
            if (lanternPref != null)
            {
                GameObject lan = (GameObject)PrefabUtility.InstantiatePrefab(lanternPref, camp.transform);
                lan.name = "Camp_WayfinderLantern";
                Vector3 wp = camp.transform.TransformPoint(new Vector3(0.8f, 0f, 3.9f));
                wp.y = SampleBaseTerrainOnlyHeight(wp.x, wp.z) - 0.06f;
                lan.transform.position = wp;
                lan.transform.localRotation = Quaternion.Euler(0f, 170f, 0f);
            }
        }

        private static void BuildDetailedNorseWatchtower(Transform parent, Vector3 localPos, float localYawDeg, Zone2AssetPack assets)
        {
            var tower = CreateGroup(parent, "Viking_DetailedNorseWatchtower");
            tower.localPosition = new Vector3(localPos.x, localPos.y - 0.05f, localPos.z);
            tower.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);

            const float tw = 3.5f;
            const float hw = tw * 0.5f;
            const float deckY = 4.65f;
            const float roofBaseY = 7.15f;

            // 1. Heavy Stone Corner Piers + Full-Height Tapered Oak Corner Posts + Iron Straps
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float cx = sx * hw;
                    float cz = sz * hw;
                    CreateBoxPart(tower, $"Tower_StonePier_{sx}_{sz}", new Vector3(cx, 0.32f, cz), new Vector3(0.82f, 0.90f, 0.82f), Quaternion.identity, assets.glacierGraniteMat, withCollider: true);
                    CreateCylinderPart(tower, $"Tower_CornerPillar_{sx}_{sz}", new Vector3(cx, (roofBaseY + 0.15f) * 0.5f, cz), new Vector3(0.40f, roofBaseY * 0.52f, 0.40f), Quaternion.Euler(sz * -2.0f, 0f, sx * 2.0f), assets.vikingDarkTimberMat, withCollider: true);
                    CreateBoxPart(tower, $"Tower_IronCollarLow_{sx}_{sz}", new Vector3(cx, 0.95f, cz), new Vector3(0.48f, 0.16f, 0.48f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
                    CreateBoxPart(tower, $"Tower_IronCollarDeck_{sx}_{sz}", new Vector3(cx, deckY - 0.15f, cz), new Vector3(0.48f, 0.16f, 0.48f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
                }
            }

            // 2. Lower Structural Tie-Beams & Diagonal X-Bracing Trusses on All 4 Sides
            float[] braceY = { 2.15f };
            for (int bi = 0; bi < braceY.Length; bi++)
            {
                CreateBoxPart(tower, "Tower_MidTie_N", new Vector3(0f, 2.25f,  hw), new Vector3(tw, 0.24f, 0.24f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, "Tower_MidTie_S", new Vector3(0f, 2.25f, -hw), new Vector3(tw, 0.24f, 0.24f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, "Tower_MidTie_E", new Vector3( hw, 2.25f, 0f), new Vector3(0.24f, 0.24f, tw), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, "Tower_MidTie_W", new Vector3(-hw, 2.25f, 0f), new Vector3(0.24f, 0.24f, tw), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);

                // X-trusses on East, West, and South faces (North remains slightly freer for the ladder)
                CreateBoxPart(tower, "Tower_XBrace_SA", new Vector3(0f, 2.55f, -hw), new Vector3(4.3f, 0.18f, 0.16f), Quaternion.Euler(0f, 0f,  41f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(tower, "Tower_XBrace_SB", new Vector3(0f, 2.55f, -hw), new Vector3(4.3f, 0.18f, 0.16f), Quaternion.Euler(0f, 0f, -41f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(tower, "Tower_XBrace_EA", new Vector3( hw, 2.55f, 0f), new Vector3(0.16f, 0.18f, 4.3f), Quaternion.Euler( 41f, 0f, 0f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(tower, "Tower_XBrace_EB", new Vector3( hw, 2.55f, 0f), new Vector3(0.16f, 0.18f, 4.3f), Quaternion.Euler(-41f, 0f, 0f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(tower, "Tower_XBrace_WA", new Vector3(-hw, 2.55f, 0f), new Vector3(0.16f, 0.18f, 4.3f), Quaternion.Euler( 41f, 0f, 0f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(tower, "Tower_XBrace_WB", new Vector3(-hw, 2.55f, 0f), new Vector3(0.16f, 0.18f, 4.3f), Quaternion.Euler(-41f, 0f, 0f), assets.vikingWeatheredPlankMat, withCollider: false);
            }

            // 3. Protruding Floor Joist Beams + Knee Braces + Individually Planked Lookout Deck
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBoxPart(tower, $"Tower_MainJoist_{side}", new Vector3(side * (hw - 0.18f), deckY - 0.22f, 0f), new Vector3(0.30f, 0.34f, tw + 1.15f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, $"Tower_DeckKneeBraceF_{side}", new Vector3(side * hw, deckY - 0.72f, hw + 0.15f), new Vector3(0.22f, 0.22f, 1.35f), Quaternion.Euler(-44f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, $"Tower_DeckKneeBraceB_{side}", new Vector3(side * hw, deckY - 0.72f, -hw - 0.15f), new Vector3(0.22f, 0.22f, 1.35f), Quaternion.Euler(44f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            }
            // Individual floor planks
            for (int p = 0; p < 8; p++)
            {
                float pz = Mathf.Lerp(-hw - 0.35f, hw + 0.35f, p / 7.0f);
                CreateBoxPart(tower, $"Tower_DeckPlank_{p}", new Vector3(0f, deckY + 0.04f, pz), new Vector3(tw + 0.95f, 0.14f, 0.46f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: p % 2 == 0);
            }

            // 4. Slatted Timber Parapet Guardrail (North, East, West + partial South around ladder opening)
            float railTopY = deckY + 1.05f;
            float railMidY = deckY + 0.56f;
            CreateBoxPart(tower, "Tower_ParapetTop_N", new Vector3(0f, railTopY,  hw + 0.32f), new Vector3(tw + 0.85f, 0.18f, 0.20f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(tower, "Tower_ParapetMid_N", new Vector3(0f, railMidY,  hw + 0.32f), new Vector3(tw + 0.85f, 0.16f, 0.18f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: false);
            CreateBoxPart(tower, "Tower_ParapetTop_E", new Vector3( hw + 0.32f, railTopY, 0f), new Vector3(0.20f, 0.18f, tw + 0.85f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(tower, "Tower_ParapetMid_E", new Vector3( hw + 0.32f, railMidY, 0f), new Vector3(0.18f, 0.16f, tw + 0.85f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: false);
            CreateBoxPart(tower, "Tower_ParapetTop_W", new Vector3(-hw - 0.32f, railTopY, 0f), new Vector3(0.20f, 0.18f, tw + 0.85f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(tower, "Tower_ParapetMid_W", new Vector3(-hw - 0.32f, railMidY, 0f), new Vector3(0.18f, 0.16f, tw + 0.85f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: false);

            // 5. Angled Wooden Rung Ladder leading cleanly onto the South deck opening
            var ladder = CreateGroup(tower, "Tower_AccessLadder");
            ladder.localPosition = new Vector3(0f, 0f, -hw - 1.25f);
            ladder.localRotation = Quaternion.Euler(14f, 0f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBoxPart(ladder, $"Ladder_Stringer_{side}", new Vector3(side * 0.44f, 2.55f, 0f), new Vector3(0.12f, 5.25f, 0.16f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            }
            for (int r = 0; r < 10; r++)
            {
                float ry = 0.45f + r * 0.46f;
                CreateCylinderPart(ladder, $"Ladder_Rung_{r}", new Vector3(0f, ry, 0f), new Vector3(0.08f, 0.45f, 0.08f), Quaternion.Euler(0f, 0f, 90f), assets.vikingWeatheredPlankMat, withCollider: false);
            }

            // 6. Layered Shingled Gable Roof + Exposed Rafters + Ridgepole + Snow Mantle + Carved Dragon Horns!
            CreateBoxPart(tower, "Tower_RoofShingleL", new Vector3(-1.16f, roofBaseY + 0.78f, 0f), new Vector3(2.85f, 0.16f, tw + 1.55f), Quaternion.Euler(0f, 0f, 30f), assets.vikingRoofShingleMat, withCollider: false);
            CreateBoxPart(tower, "Tower_RoofShingleR", new Vector3( 1.16f, roofBaseY + 0.78f, 0f), new Vector3(2.85f, 0.16f, tw + 1.55f), Quaternion.Euler(0f, 0f, -30f), assets.vikingRoofShingleMat, withCollider: false);
            // Thick sculpted snow mantle sitting cleanly on TOP of the dark timber shingles
            CreateBoxPart(tower, "Tower_RoofSnowCapL", new Vector3(-1.12f, roofBaseY + 0.90f, 0f), new Vector3(2.68f, 0.14f, tw + 1.46f), Quaternion.Euler(0f, 0f, 30f), assets.snowRockMat, withCollider: false);
            CreateBoxPart(tower, "Tower_RoofSnowCapR", new Vector3( 1.12f, roofBaseY + 0.90f, 0f), new Vector3(2.68f, 0.14f, tw + 1.46f), Quaternion.Euler(0f, 0f, -30f), assets.snowRockMat, withCollider: false);

            // Exposed Gable Rafters (Front & Back) + Central Ridge Beam + Dragon-Horn Crossed Finials
            CreateBoxPart(tower, "Tower_RoofRidgeBeam", new Vector3(0f, roofBaseY + 1.44f, 0f), new Vector3(0.32f, 0.32f, tw + 1.85f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            for (int f = -1; f <= 1; f += 2)
            {
                float fz = f * (hw + 0.62f);
                CreateBoxPart(tower, $"Tower_GableBargeL_{f}", new Vector3(-1.14f, roofBaseY + 0.72f, fz), new Vector3(2.90f, 0.24f, 0.22f), Quaternion.Euler(0f, 0f, 30f), assets.vikingDarkTimberMat, withCollider: false);
                CreateBoxPart(tower, $"Tower_GableBargeR_{f}", new Vector3( 1.14f, roofBaseY + 0.72f, fz), new Vector3(2.90f, 0.24f, 0.22f), Quaternion.Euler(0f, 0f, -30f), assets.vikingDarkTimberMat, withCollider: false);
                CreateCylinderPart(tower, $"Tower_PeakHornL_{f}", new Vector3(-0.34f, roofBaseY + 1.82f, fz), new Vector3(0.11f, 0.56f, 0.11f), Quaternion.Euler(0f, 0f,  28f), assets.vikingCarvedHornMat, withCollider: false);
                CreateCylinderPart(tower, $"Tower_PeakHornR_{f}", new Vector3( 0.34f, roofBaseY + 1.82f, fz), new Vector3(0.11f, 0.56f, 0.11f), Quaternion.Euler(0f, 0f, -28f), assets.vikingCarvedHornMat, withCollider: false);
            }

            // 7. Detailed Painted & Iron-Bossed Clan Shields + Hanging Glowing Lantern + Top Wind Banner!
            SpawnDetailedVikingShield(tower, "Tower_GuardShield_North", new Vector3(0f, deckY + 0.65f, hw + 0.45f), Quaternion.Euler(90f, 0f, 0f), 1.05f, assets);
            SpawnDetailedVikingShield(tower, "Tower_GuardShield_East", new Vector3(hw + 0.45f, deckY + 0.65f, 0f), Quaternion.Euler(0f, 0f, -90f), 1.05f, assets);
            SpawnHangingVikingLantern(tower, "Tower_HangingWatchLantern", new Vector3(-hw - 0.55f, deckY + 1.85f, -hw - 0.35f), assets, lightRange: 12.5f, intensity: 2.8f);
            CreateBoxPart(tower, "Tower_LanternBracketArm", new Vector3(-hw - 0.22f, deckY + 2.15f, -hw - 0.12f), new Vector3(0.75f, 0.14f, 0.16f), Quaternion.Euler(0f, -35f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            SpawnVikingWindBannerPoleLocal(tower, "Tower_TopClanBanner", new Vector3(hw + 0.20f, deckY, hw + 0.20f), 15f, 0.96f, assets);
        }

        private static void SpawnDetailedVikingShield(Transform parent, string name, Vector3 localPos, Quaternion localRot, float diameter, Zone2AssetPack assets)
        {
            var sh = CreateGroup(parent, name);
            sh.localPosition = localPos;
            sh.localRotation = localRot;

            // Painted wooden plank face + forged iron perimeter ring segments + raised steel central boss!
            CreateCylinderPart(sh, "Shield_PaintedWoodFace", Vector3.zero, new Vector3(diameter, 0.045f, diameter), Quaternion.identity, assets.vikingShieldRedMat, withCollider: false);
            CreateCylinderPart(sh, "Shield_OuterIronRim", new Vector3(0f, -0.004f, 0f), new Vector3(diameter * 1.07f, 0.036f, diameter * 1.07f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
            CreateCylinderPart(sh, "Shield_CentralSteelBoss", new Vector3(0f, 0.048f, 0f), new Vector3(diameter * 0.28f, 0.055f, diameter * 0.28f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
        }

        private static void SpawnHangingVikingLantern(Transform parent, string name, Vector3 localPos, Zone2AssetPack assets, float lightRange, float intensity)
        {
            var lan = CreateGroup(parent, name);
            lan.localPosition = localPos;

            CreateCylinderPart(lan, "Lantern_IronChain", new Vector3(0f, 0.22f, 0f), new Vector3(0.04f, 0.24f, 0.04f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
            CreateBoxPart(lan, "Lantern_IronCap", new Vector3(0f, 0.06f, 0f), new Vector3(0.42f, 0.10f, 0.42f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
            CreateBoxPart(lan, "Lantern_GlowingCore", new Vector3(0f, -0.14f, 0f), new Vector3(0.28f, 0.34f, 0.28f), Quaternion.identity, assets.lanternAmberGlowMat, withCollider: false);
            CreateBoxPart(lan, "Lantern_IronBase", new Vector3(0f, -0.34f, 0f), new Vector3(0.36f, 0.08f, 0.36f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);

            var lGo = new GameObject("Lantern_WarmLight");
            lGo.transform.SetParent(lan, false);
            lGo.transform.localPosition = new Vector3(0f, -0.16f, 0f);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.00f, 0.68f, 0.28f, 1f);
            lt.intensity = intensity;
            lt.range = lightRange;
            lt.shadows = LightShadows.None;

            var flicker = lGo.AddComponent<VikingFireFlicker>();
            flicker.targetLight = lt;
            flicker.baseIntensity = intensity;
            flicker.flickerAmplitude = intensity * 0.18f;
        }

        private static void SpawnVikingCauldronAndBenches(Transform parent, Zone2AssetPack assets)
        {
            // Forged Iron Cooking Tripod + Simmering Cauldron above central hearth
            var cooking = CreateGroup(parent, "Viking_CookingTripodAndCauldron");
            for (int i = 0; i < 3; i++)
            {
                var legPiv = CreateGroup(cooking, $"TripodLeg_{i}");
                legPiv.localRotation = Quaternion.Euler(0f, i * 120f + 20f, 0f);
                CreateCylinderPart(legPiv, "Pole", new Vector3(0f, 0.92f, 0.56f), new Vector3(0.07f, 1.05f, 0.07f), Quaternion.Euler(-28f, 0f, 0f), assets.vikingForgedIronMat, withCollider: false);
            }
            CreateCylinderPart(cooking, "IronCauldronBody", new Vector3(0f, 0.92f, 0f), new Vector3(0.74f, 0.34f, 0.74f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);
            CreateCylinderPart(cooking, "IronCauldronRim", new Vector3(0f, 1.24f, 0f), new Vector3(0.78f, 0.06f, 0.78f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);

            // Twin Rough-Hewn Log Benches flanking the campfire
            for (int side = -1; side <= 1; side += 2)
            {
                var bench = CreateGroup(parent, $"Viking_LogBench_{side}");
                bench.localPosition = new Vector3(side * 2.25f, 0f, -0.35f);
                bench.localRotation = Quaternion.Euler(0f, side * -16f, 0f);
                CreateBoxPart(bench, "BenchPlank", new Vector3(0f, 0.42f, 0f), new Vector3(0.56f, 0.16f, 2.05f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: true);
                CreateCylinderPart(bench, "BenchStump_A", new Vector3(0f, 0.19f, -0.72f), new Vector3(0.38f, 0.20f, 0.38f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
                CreateCylinderPart(bench, "BenchStump_B", new Vector3(0f, 0.19f,  0.72f), new Vector3(0.38f, 0.20f, 0.38f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            }
        }

        private static void SpawnVikingWeaponRack(Transform parent, Vector3 localPos, float localYawDeg, Zone2AssetPack assets)
        {
            var rack = CreateGroup(parent, "Viking_WeaponAndShieldRack");
            rack.localPosition = localPos;
            rack.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);

            for (int s = -1; s <= 1; s += 2)
            {
                CreateBoxPart(rack, $"Rack_PostA_{s}", new Vector3(s * 0.95f, 0.78f, -0.22f), new Vector3(0.14f, 1.62f, 0.14f), Quaternion.Euler(14f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: true);
                CreateBoxPart(rack, $"Rack_PostB_{s}", new Vector3(s * 0.95f, 0.78f,  0.22f), new Vector3(0.14f, 1.62f, 0.14f), Quaternion.Euler(-14f, 0f, 0f), assets.vikingDarkTimberMat, withCollider: false);
            }
            CreateBoxPart(rack, "Rack_TopBeam", new Vector3(0f, 1.46f, 0f), new Vector3(2.25f, 0.16f, 0.18f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: false);
            CreateBoxPart(rack, "Rack_MidBeam", new Vector3(0f, 0.62f, -0.18f), new Vector3(2.15f, 0.14f, 0.14f), Quaternion.identity, assets.vikingWeatheredPlankMat, withCollider: false);

            // Twin resting painted clan shields + 3 leaning iron-tipped Viking spears!
            SpawnDetailedVikingShield(rack, "Rack_Shield_L", new Vector3(-0.48f, 0.56f, -0.32f), Quaternion.Euler(76f, 12f, 0f), 0.88f, assets);
            SpawnDetailedVikingShield(rack, "Rack_Shield_R", new Vector3( 0.52f, 0.56f, -0.30f), Quaternion.Euler(76f, -8f, 0f), 0.88f, assets);
            for (int sp = -1; sp <= 1; sp++)
            {
                float sx = sp * 0.42f;
                CreateCylinderPart(rack, $"Rack_SpearShaft_{sp + 1}", new Vector3(sx, 1.08f, 0.14f), new Vector3(0.06f, 1.18f, 0.06f), Quaternion.Euler(-12f, 0f, sp * 3f), assets.vikingWeatheredPlankMat, withCollider: false);
                CreateBoxPart(rack, $"Rack_SpearTip_{sp + 1}", new Vector3(sx - sp * 0.06f, 2.25f, -0.10f), new Vector3(0.09f, 0.30f, 0.04f), Quaternion.Euler(-12f, 0f, sp * 3f), assets.vikingForgedIronMat, withCollider: false);
            }
        }

        private static void SpawnRoadsideCairnWayfinder(Transform parent, string name, Vector2 xz, float yawDeg, float snowProg, Zone2AssetPack assets)
        {
            float y = SampleBaseTerrainOnlyHeight(xz.x, xz.y);
            var cairn = new GameObject(name);
            cairn.transform.SetParent(parent, false);
            cairn.transform.position = new Vector3(xz.x, y - 0.06f, xz.y);
            cairn.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            Material stoneMat = snowProg > 0.65f ? assets.snowRockMat : assets.glacierGraniteMat;
            CreateCylinderPart(cairn.transform, "Cairn_Slab0", new Vector3(0f, 0.16f, 0f), new Vector3(1.25f, 0.18f, 1.18f), Quaternion.Euler(2f, 15f, -2f), assets.glacierGraniteMat, withCollider: true);
            CreateCylinderPart(cairn.transform, "Cairn_Slab1", new Vector3(0.04f, 0.44f, -0.02f), new Vector3(0.92f, 0.14f, 0.88f), Quaternion.Euler(-3f, 45f, 2f), assets.glacierGraniteMat, withCollider: false);
            CreateCylinderPart(cairn.transform, "Cairn_Slab2", new Vector3(-0.02f, 0.68f, 0.03f), new Vector3(0.64f, 0.12f, 0.60f), Quaternion.Euler(2f, -30f, 0f), stoneMat, withCollider: false);
            CreateBoxPart(cairn.transform, "Cairn_TopRuneShard", new Vector3(0f, 0.98f, 0f), new Vector3(0.24f, 0.46f, 0.20f), Quaternion.Euler(0f, 12f, 0f), assets.vikingRuneGlowMat, withCollider: false);
        }

        private static void SpawnVikingRunestone(Transform parent, string name, float x, float z, float yawDeg, float scale, Zone2AssetPack assets)
        {
            float y = SampleBaseTerrainOnlyHeight(x, z);
            SpawnVikingRunestoneInternal(parent, name, new Vector3(x, y - 0.08f, z), yawDeg, isLocal: false, scale, assets);
        }

        private static void SpawnVikingRunestoneLocal(Transform parent, string name, Vector3 localPos, float yawDeg, float scale, Zone2AssetPack assets)
        {
            SpawnVikingRunestoneInternal(parent, name, localPos, yawDeg, isLocal: true, scale, assets);
        }

        private static void SpawnVikingRunestoneInternal(Transform parent, string name, Vector3 pos, float yawDeg, bool isLocal, float scale, Zone2AssetPack assets)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (isLocal)
            {
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            else
            {
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            go.transform.localScale = Vector3.one * scale;

            go.AddComponent<MeshFilter>().sharedMesh = assets.vikingRunestoneMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { assets.vikingRunestoneMat, assets.vikingRuneGlowMat };
            go.AddComponent<MeshCollider>().sharedMesh = assets.vikingRunestoneMesh;

            var lGo = new GameObject("RuneAmbientGlowLight");
            lGo.transform.SetParent(go.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.55f, -0.45f);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.28f, 0.85f, 1.00f, 1f);
            lt.intensity = 1.35f;
            lt.range = 6.2f;
            lt.shadows = LightShadows.None;
        }

        private static void SpawnVikingIronBrazier(Transform parent, string name, float x, float z, float scale, Zone2AssetPack assets)
        {
            float y = SampleBaseTerrainOnlyHeight(x, z);
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, y - 0.04f, z);
            BuildStandingBrazierVisualAtLocalZero(root.transform, scale, assets);
        }

        private static void BuildStandingBrazierVisualAtLocalZero(Transform brazierRoot, float scale, Zone2AssetPack assets)
        {
            brazierRoot.localScale = Vector3.one * scale;

            // Tripod forged iron legs + iron fire bowl + glowing embers + flickering warm light & smoke!
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f;
                var legPivot = CreateGroup(brazierRoot, $"LegPivot_{i}");
                legPivot.localRotation = Quaternion.Euler(0f, ang, 0f);
                CreateBoxPart(legPivot, "IronLeg", new Vector3(0f, 0.72f, 0.28f), new Vector3(0.11f, 1.52f, 0.11f), Quaternion.Euler(-16f, 0f, 0f), assets.vikingForgedIronMat, withCollider: false);
            }
            CreateCylinderPart(brazierRoot, "Brazier_IronBowl", new Vector3(0f, 1.42f, 0f), new Vector3(0.92f, 0.22f, 0.92f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: true);
            CreateCylinderPart(brazierRoot, "Brazier_GlowingEmbers", new Vector3(0f, 1.58f, 0f), new Vector3(0.76f, 0.10f, 0.76f), Quaternion.identity, assets.brazierEmberMat, withCollider: false);

            AttachWarmFireLightAndSmoke(brazierRoot, new Vector3(0f, 1.72f, 0f), assets, lightRange: 11.0f, baseIntensity: 2.5f);
        }

        private static void AttachWarmFireLightAndSmoke(Transform parent, Vector3 localOffset, Zone2AssetPack assets, float lightRange, float baseIntensity)
        {
            var lGo = new GameObject("VikingFireLight");
            lGo.transform.SetParent(parent, false);
            lGo.transform.localPosition = localOffset + Vector3.up * 0.35f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.00f, 0.62f, 0.24f, 1f);
            lt.intensity = baseIntensity;
            lt.range = lightRange;
            lt.shadows = LightShadows.None;

            var flicker = lGo.AddComponent<VikingFireFlicker>();
            flicker.targetLight = lt;
            flicker.baseIntensity = baseIntensity;
            flicker.flickerAmplitude = baseIntensity * 0.22f;

            // Flickering warm flame tongues
            var flameGo = new GameObject("VikingFlameVFX");
            flameGo.transform.SetParent(parent, false);
            flameGo.transform.localPosition = localOffset;
            var fPs = flameGo.AddComponent<ParticleSystem>();
            var fm = fPs.main;
            fm.loop = true;
            fm.playOnAwake = true;
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            fm.maxParticles = 28;
            fm.startColor = new Color(1.0f, 0.58f, 0.16f, 0.85f);
            var fem = fPs.emission;
            fem.rateOverTime = 16f;
            var fsh = fPs.shape;
            fsh.shapeType = ParticleSystemShapeType.Cone;
            fsh.angle = 12f;
            fsh.radius = 0.22f;
            fsh.rotation = new Vector3(-90f, 0f, 0f);
            flameGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.flameParticleMat;

            // Cold-wind-drifted hearth smoke wisps
            var smokeGo = new GameObject("VikingHearthSmokeVFX");
            smokeGo.transform.SetParent(parent, false);
            smokeGo.transform.localPosition = localOffset + Vector3.up * 0.35f;
            var sPs = smokeGo.AddComponent<ParticleSystem>();
            var sm = sPs.main;
            sm.loop = true;
            sm.playOnAwake = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            sm.maxParticles = 32;
            sm.startColor = new Color(0.68f, 0.74f, 0.82f, 0.26f);
            var sem = sPs.emission;
            sem.rateOverTime = 7f;
            var ssh = sPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 16f;
            ssh.radius = 0.20f;
            ssh.rotation = new Vector3(-82f, -35f, 0f);
            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.smokeParticleMat;
        }

        private static void SpawnVikingWindBannerPole(Transform parent, string name, float x, float z, float yawDeg, float scale, Zone2AssetPack assets)
        {
            float y = SampleBaseTerrainOnlyHeight(x, z);
            SpawnVikingWindBannerPoleInternal(parent, name, new Vector3(x, y - 0.05f, z), yawDeg, isLocal: false, scale, assets);
        }

        private static void SpawnVikingWindBannerPoleLocal(Transform parent, string name, Vector3 localPos, float yawDeg, float scale, Zone2AssetPack assets)
        {
            SpawnVikingWindBannerPoleInternal(parent, name, localPos, yawDeg, isLocal: true, scale, assets);
        }

        private static void SpawnVikingWindBannerPoleInternal(Transform parent, string name, Vector3 pos, float yawDeg, bool isLocal, float scale, Zone2AssetPack assets)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            if (isLocal)
            {
                root.transform.localPosition = pos;
                root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            else
            {
                root.transform.position = pos;
                root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            root.transform.localScale = Vector3.one * scale;

            CreateCylinderPart(root.transform, "Banner_TimberPole", new Vector3(0f, 2.25f, 0f), new Vector3(0.16f, 2.30f, 0.16f), Quaternion.identity, assets.vikingDarkTimberMat, withCollider: true);
            CreateCylinderPart(root.transform, "Banner_Crossbar", new Vector3(0f, 4.25f, -0.10f), new Vector3(0.11f, 0.68f, 0.11f), Quaternion.Euler(0f, 0f, 90f), assets.vikingDarkTimberMat, withCollider: false);
            CreateCylinderPart(root.transform, "Banner_SpearFinial", new Vector3(0f, 4.65f, 0f), new Vector3(0.12f, 0.22f, 0.12f), Quaternion.identity, assets.vikingForgedIronMat, withCollider: false);

            var cloth = new GameObject("Banner_WindFlutterCloth");
            cloth.transform.SetParent(root.transform, false);
            cloth.transform.localPosition = new Vector3(0f, 4.22f, -0.14f);
            cloth.AddComponent<MeshFilter>().sharedMesh = assets.bannerClothMesh;
            cloth.AddComponent<MeshRenderer>().sharedMaterial = assets.vikingBannerWindMat;
        }

        // =========================================================================================
        // 9. SECTION 06: PROGRESSIVE WINTER ATMOSPHERE & PLAYER-FOLLOWING SNOWFALL / BLIZZARD RIG
        // =========================================================================================
        private static void BuildZone2WinterAtmosphereRig(Transform parent, Zone2AssetPack assets)
        {
            // 1. Player-Following Overhead Snowfall ParticleSystem (ramps from sparse flakes -> dense 340/s snow!)
            var snowGo = new GameObject("Zone2_PlayerFollowing_SnowfallVFX");
            snowGo.transform.SetParent(parent, false);
            snowGo.transform.position = new Vector3(-250f, 34f, -260f);
            var snowPs = snowGo.AddComponent<ParticleSystem>();
            var sm = snowPs.main;
            sm.loop = true;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 4.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
            sm.maxParticles = 2200;
            sm.startColor = new Color(0.94f, 0.98f, 1.00f, 0.88f);
            var sem = snowPs.emission;
            sem.rateOverTime = 0f;
            var ssh = snowPs.shape;
            ssh.shapeType = ParticleSystemShapeType.Box;
            ssh.scale = new Vector3(48f, 2.0f, 48f);
            ssh.rotation = new Vector3(96f, -25f, 0f);
            var snoi = snowPs.noise;
            snoi.enabled = true;
            snoi.strength = 0.85f;
            snoi.frequency = 0.35f;
            snowGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.snowflakeParticleMat;

            // 2. Lateral Swirling Blizzard Wind-Gust ParticleSystem (activates in northern snowfields & Circular Arena!)
            var gustGo = new GameObject("Zone2_NorthernBlizzard_WindGustVFX");
            gustGo.transform.SetParent(parent, false);
            gustGo.transform.position = new Vector3(-290f, 29f, -440f);
            var gustPs = gustGo.AddComponent<ParticleSystem>();
            var gm = gustPs.main;
            gm.loop = true;
            gm.playOnAwake = false;
            gm.simulationSpace = ParticleSystemSimulationSpace.World;
            gm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            gm.startSpeed = new ParticleSystem.MinMaxCurve(9.5f, 15.5f);
            gm.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            gm.maxParticles = 600;
            gm.startColor = new Color(0.90f, 0.96f, 1.00f, 0.55f);
            var gem = gustPs.emission;
            gem.rateOverTime = 0f;
            var gsh = gustPs.shape;
            gsh.shapeType = ParticleSystemShapeType.Box;
            gsh.scale = new Vector3(34f, 11f, 34f);
            gsh.rotation = new Vector3(14f, -115f, 0f);
            var gnoi = gustPs.noise;
            gnoi.enabled = true;
            gnoi.strength = 1.45f;
            gnoi.frequency = 0.55f;
            var gRen = gustGo.GetComponent<ParticleSystemRenderer>();
            gRen.renderMode = ParticleSystemRenderMode.Stretch;
            gRen.lengthScale = 2.6f;
            gRen.velocityScale = 0.10f;
            gRen.sharedMaterial = assets.snowflakeParticleMat;

            // 3. Zone2AtmosphereTrigger controller
            var ctrlGo = new GameObject("Zone2_Frostlands_AtmosphereController");
            ctrlGo.transform.SetParent(parent, false);
            ctrlGo.transform.position = new Vector3(-260f, 18f, -260f);
            var atmo = ctrlGo.AddComponent<Zone2AtmosphereTrigger>();
            GameObject sunObj = GameObject.Find("Directional Light");
            if (sunObj != null) atmo.directionalSun = sunObj.GetComponent<Light>();
            atmo.snowfallParticles = snowPs;
            atmo.blizzardWindGustParticles = gustPs;
        }

        // =========================================================================================
        // 10. AUTOMATED UNITY CAMERA RENDER VERIFICATION & INTEGRITY REPORT
        // =========================================================================================
        [MenuItem("Solo Leveling/Render Zone 2 Verification Views")]
        public static void RenderZone2VerificationViewsMenu()
        {
            Directory.CreateDirectory("Temp/zone2_renders");

            (string fileName, Vector3 camPos, Vector3 lookTarget, float fov, bool winterFogPreview)[] shots =
            {
                // 1. Bridge #2 NE exit seam (looking from NE approach across the seamless cobble road & bridgehouse)
                ("01_Bridge2_Seam_And_Approach.png",
                    new Vector3(-53.0f, 9.5f, -63.0f),
                    new Vector3(-31.5f, 2.2f, -38.0f),
                    58f, false),

                // 2. Great Frost Lake ("LAC"), 22 Jumpable Lilypads ("NUFĂR"), Southern Jetty & Anchored Viking Drakkar
                ("02_GreatLake_Lilypads_And_Drakkar.png",
                    new Vector3(-188.0f, 27.5f, -102.0f),
                    new Vector3(-215.0f, 7.6f, -172.0f),
                    60f, false),

                // 3. Low Player-Level Jump Calibration View across South Jetty -> Lilypad Archipelago -> Ice-Lotus Center
                ("03_Lilypad_JumpCalibration_CloseView.png",
                    new Vector3(-212.5f, 11.4f, -127.0f),
                    new Vector3(-215.8f, 7.7f, -176.0f),
                    54f, false),

                // 4. Mid-Valley S-Bend, Watchtower Outpost, Glowing Runestones, Progressive Snow & Dividing Mountains
                ("04_MidValley_VikingDecor_And_SnowTransition.png",
                    new Vector3(-376.0f, 28.5f, -196.0f),
                    new Vector3(-265.0f, 18.0f, -258.0f),
                    58f, true),

                // 4b. Close-up on Upgraded Norse Watchtower & Lived-In Outpost Camp (-334, -202)
                ("04b_VikingWatchtower_Camp_CloseUp.png",
                    new Vector3(-318.0f, 20.5f, -189.0f),
                    new Vector3(-335.5f, 18.2f, -203.0f),
                    52f, false),

                // 4c. Close-up on Entry Dragon Gate & Foothill Lookout Watchtower (-182, -84)
                ("04c_EntryDragonGate_And_Outpost.png",
                    new Vector3(-164.0f, 11.8f, -72.0f),
                    new Vector3(-181.5f, 9.8f, -84.0f),
                    54f, false),

                // 5. Modular Final Circular Arena ("Zone2_CircularArenaIsland") + 360-Degree Ring of Mountains
                ("05_Modular_CircularArena_And_MountainRing.png",
                    new Vector3(-290.0f, 68.0f, -372.0f),
                    new Vector3(-290.0f, 25.5f, -468.0f),
                    60f, true),

                // 6. High Bird's-Eye Strategic Map Overview of Entire Zone 2 vs Zone 1 & Village
                ("06_Zone2_FullMap_BirdsEyeOverview.png",
                    new Vector3(-285.0f, 470.0f, -205.0f),
                    new Vector3(-275.0f, 14.0f, -295.0f),
                    64f, false),

                // 7. Dividing Mountain Range between Zone 1 & Zone 2 (viewed from Zone 2 mid-valley looking SE)
                ("07_Zone1_Zone2_DividingMountains.png",
                    new Vector3(-165.0f, 42.0f, -235.0f),
                    new Vector3(-35.0f, 34.0f, -290.0f),
                    58f, true),

                // 8. Zone 1 Storm Hills Mountains & Boss Barrow (looking north from Zone 1 entrance)
                ("08_Zone1_StormHills_Mountains.png",
                    new Vector3(115.0f, 38.0f, -155.0f),
                    new Vector3(135.0f, 28.0f, -275.0f),
                    60f, false),

                // 9. Distant Vista Horizon Alpine Ridges (looking NW across StarterVillage & Zone 2 horizon)
                ("09_DistantVista_Horizon_Peaks.png",
                    new Vector3(-40.0f, 48.0f, 45.0f),
                    new Vector3(-340.0f, 42.0f, -420.0f),
                    56f, false),

                // 10. Modular Circular Arena Floating Underbelly & 360 Ring (temporary +45m lift preview)
                ("10_Modular_Arena_Underbelly_FloatingPreview.png",
                    new Vector3(-290.0f, 46.0f, -356.0f),
                    new Vector3(-290.0f, 64.0f, -465.0f),
                    58f, true),
            };

            bool origFog = RenderSettings.fog;
            Color origFogCol = RenderSettings.fogColor;
            float origFogStart = RenderSettings.fogStartDistance;
            float origFogEnd = RenderSettings.fogEndDistance;

            Zone2CircularArenaIsland arenaIsland = Object.FindFirstObjectByType<Zone2CircularArenaIsland>();
            float origLift = arenaIsland != null ? arenaIsland.CurrentLiftOffsetY : 0f;

            var camGo = new GameObject("__Zone2_TempRenderVerifyCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1600f;
            cam.allowHDR = true;
            cam.allowMSAA = true;

            const int width = 1280;
            const int height = 720;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);

            try
            {
                for (int i = 0; i < shots.Length; i++)
                {
                    var sh = shots[i];
                    if (arenaIsland != null)
                        arenaIsland.SetFloatingLiftHeight(i == 9 ? 45.0f : origLift);

                    if (sh.winterFogPreview)
                    {
                        RenderSettings.fog = true;
                        RenderSettings.fogColor = new Color(0.74f, 0.83f, 0.93f, 1f);
                        RenderSettings.fogStartDistance = 65f;
                        RenderSettings.fogEndDistance = 460f;
                    }
                    else
                    {
                        RenderSettings.fog = (i != 5) && origFog;
                        RenderSettings.fogColor = origFogCol;
                        RenderSettings.fogStartDistance = 140f;
                        RenderSettings.fogEndDistance = 680f;
                    }

                    camGo.transform.position = sh.camPos;
                    camGo.transform.rotation = Quaternion.LookRotation((sh.lookTarget - sh.camPos).normalized, Vector3.up);
                    cam.fieldOfView = sh.fov;
                    cam.targetTexture = rt;
                    cam.Render();

                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes($"Temp/zone2_renders/{sh.fileName}", tex.EncodeToPNG());
                }
                File.WriteAllText(RenderVerifyMarkerFile, "OK");
            }
            finally
            {
                if (arenaIsland != null)
                    arenaIsland.SetFloatingLiftHeight(origLift);
                RenderTexture.active = null;
                cam.targetTexture = null;
                RenderSettings.fog = origFog;
                RenderSettings.fogColor = origFogCol;
                RenderSettings.fogStartDistance = origFogStart;
                RenderSettings.fogEndDistance = origFogEnd;
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void WriteVerificationReport(GameObject zoneRoot, GameObject modularArena)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ZONE2_BUILD_OK=TRUE");

            int totalRenderers = 0;
            int missingMats = 0;
            int pinkShaders = 0;
            foreach (Renderer r in zoneRoot.GetComponentsInChildren<Renderer>(true))
            {
                totalRenderers++;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) missingMats++;
                    else if (m.shader == null || m.shader.name.Contains("InternalErrorShader")) pinkShaders++;
                }
            }

            int enemyComponents = zoneRoot.GetComponentsInChildren<ZoneEnemySpawner>(true).Length
                                + zoneRoot.GetComponentsInChildren<WorldMonsterSpawner>(true).Length
                                + zoneRoot.GetComponentsInChildren<BoarHealthAndXP>(true).Length
                                + zoneRoot.GetComponentsInChildren<MonsterEnemy>(true).Length;

            sb.AppendLine($"TOTAL_RENDERERS={totalRenderers}");
            sb.AppendLine($"MISSING_MATERIALS={missingMats}");
            sb.AppendLine($"ERROR_PINK_SHADERS={pinkShaders}");
            sb.AppendLine($"ZONE2_ENEMY_OR_SPAWNER_COUNT={enemyComponents}");
            sb.AppendLine($"STARTER_VILLAGE_INTACT={(GameObject.Find("StarterVillageWorld") != null)}");
            sb.AppendLine($"ZONE1_STORMHILLS_INTACT={(GameObject.Find("Map_Zone1_StormHills") != null)}");
            sb.AppendLine($"MODULAR_ARENA_PRESENT={(modularArena != null)}");
            sb.AppendLine($"MODULAR_ARENA_COLLIDERS={(modularArena != null ? modularArena.GetComponentsInChildren<Collider>(true).Length : 0)}");

            // Verify lilypad edge-to-edge jump gaps
            var pads = Zone2FrostlandsHeightField.GetLakeLilypads();
            float worstNearestGap = 0f;
            for (int i = 0; i < pads.Length; i++)
            {
                float bestEdgeGap = 999f;
                for (int j = 0; j < pads.Length; j++)
                {
                    if (i == j) continue;
                    float gap = Vector2.Distance(pads[i].centerXZ, pads[j].centerXZ) - (pads[i].radius + pads[j].radius);
                    if (gap < bestEdgeGap) bestEdgeGap = gap;
                }
                if (bestEdgeGap > worstNearestGap) worstNearestGap = bestEdgeGap;
                sb.AppendLine($"LILYPAD_JUMP_CHECK {pads[i].id}: R={pads[i].radius:F2}m, nearestNeighborEdgeGap={bestEdgeGap:F2}m");
            }
            sb.AppendLine($"MAX_REQUIRED_LILYPAD_JUMP_GAP={worstNearestGap:F2}m");

            // Verify 0.000m seam continuity across X=-140, Z=-140, and X=+10 (Zone 1 shared border)
            Physics.SyncTransforms();
            Vector2[] seamPts =
            {
                new Vector2(-37.2f,  -45.4f), // Bridge #2 NE exit
                new Vector2(-139.8f, -62.0f), // Village side of road seam
                new Vector2(-140.2f, -62.0f), // Zone 2 side of road seam
                new Vector2(  10.0f, -220.0f), // Shared Zone 1 / Zone 2 mountain border
                new Vector2(-290.0f, -412.0f), // Modular Circular Arena south pass threshold
                new Vector2(-290.0f, -465.0f), // Modular Circular Arena center floor
            };
            foreach (Vector2 p in seamPts)
            {
                float hf = WorldHeightField.GetHeight(p.x, p.y);
                string hitStr = "MISS";
                if (Physics.Raycast(new Vector3(p.x, 120f, p.y), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                {
                    hitStr = $"hitY={hit.point.y:F3} ({hit.collider.name})";
                }
                sb.AppendLine($"SEAM_CHECK ({p.x:F1}, {p.y:F1}): hf={hf:F3}, physics={hitStr}");
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/zone2_build_verification.txt", sb.ToString());
        }

        // =========================================================================================
        // 11. SHARED PROCEDURAL GEOMETRY & ASSET HELPERS
        // =========================================================================================
        private static float SampleBaseTerrainOnlyHeight(float unityX, float unityZ)
        {
            if (Zone2FrostlandsHeightField.IsInExtensionDomain(unityX, unityZ))
            {
                return Zone2FrostlandsHeightField.GetBaseTerrainHeight(
                    unityX,
                    unityZ,
                    (bx, by) => WorldHeightField.GetHeight(-bx, -by));
            }
            return WorldHeightField.GetHeight(unityX, unityZ);
        }

        private static Vector3 EstimateBaseTerrainNormal(float x, float z)
        {
            const float eps = 0.8f;
            float hL = SampleBaseTerrainOnlyHeight(x - eps, z);
            float hR = SampleBaseTerrainOnlyHeight(x + eps, z);
            float hD = SampleBaseTerrainOnlyHeight(x, z - eps);
            float hU = SampleBaseTerrainOnlyHeight(x, z + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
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
                    float t = s / (float)steps;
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

        private static GameObject CreateBoxPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateCylinderPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject LoadPrefab(string name)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{StarterPrefabFolder}/{name}.prefab");
            if (p != null) return p;
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderPrefabFolder}/{name}.prefab");
        }

        private static GameObject PlacePrefabOnBaseTerrain(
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
            float y = fixedY.HasValue ? fixedY.Value : (SampleBaseTerrainOnlyHeight(x, z) + yOffset);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = instanceName;
            inst.isStatic = true;
            inst.transform.position = new Vector3(x, y, z);
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * uniformScale;

            if (overrideMat != null)
            {
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = overrideMat;
                    r.sharedMaterials = arr;
                }
            }
            if (addMeshCollider)
            {
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.GetComponent<MeshCollider>() ?? mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
            return inst;
        }

        private static GameObject SpawnMeshPropOnBaseTerrain(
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
            float y = SampleBaseTerrainOnlyHeight(x, z) + yOffset;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        private static void TintTreeFoliageForFrostlands(GameObject treeRoot, Material pineOrLeafMat, Material barkMat)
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
                    if ((n.Contains("PineNeedle") || n.Contains("Foliage")) && pineOrLeafMat != null) { arr[i] = pineOrLeafMat; changed = true; }
                    else if (n.Contains("Bark") && barkMat != null) { arr[i] = barkMat; changed = true; }
                }
                if (changed) r.sharedMaterials = arr;
            }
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
            go.AddComponent<BoxCollider>().size = new Vector3(thickness, height, len + 1.0f);
        }

        private static void SetTex(Material mat, string prop, Texture2D tex)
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
                imp.alphaIsTransparency = true;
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
            existing.tangents = newMesh.tangents;
            existing.uv = newMesh.uv;
            existing.colors = newMesh.colors;
            existing.subMeshCount = newMesh.subMeshCount;
            for (int s = 0; s < newMesh.subMeshCount; s++)
            {
                existing.SetTriangles(newMesh.GetTriangles(s), s);
            }
            existing.RecalculateBounds();
            if (existing.tangents == null || existing.tangents.Length == 0)
                existing.RecalculateTangents();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(newMesh);
            return existing;
        }
    }
}
