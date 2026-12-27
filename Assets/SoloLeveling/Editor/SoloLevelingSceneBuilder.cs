using System.Collections.Generic;
using System.IO;
using SoloLeveling.Audio;
using SoloLeveling.Core;
using SoloLeveling.Player;
using SoloLeveling.Training;
using SoloLeveling.UI;
using SoloLeveling.Visuals;
using SoloLeveling.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SoloLeveling.Editor
{
    public static class SoloLevelingSceneBuilder
    {
        private const string MatFolder = "Assets/SoloLeveling/Materials";
        private const string PrefabFolder = "Assets/SoloLeveling/Prefabs/Blender";
        private const string StarterPrefabFolder = "Assets/SoloLeveling/Prefabs/StarterVillage";
        private const string SceneFolder = "Assets/SoloLeveling/Scenes";
        private const string CharFbxFolder = "Assets/SoloLeveling/Models/Exports";
        private const string EnvFbxFolder = "Assets/SoloLeveling/Models/Environment";
        private const string LayoutJsonPath = "Assets/SoloLeveling/Models/Environment/world_layout.json";
        private const string StarterFbxFolder = "Assets/SoloLeveling/Models/StarterVillage";
        private const string StarterLayoutJsonPath = "Assets/SoloLeveling/Models/StarterVillage/world_layout_starter.json";

        [System.Serializable]
        private class Vec3Json { public float x, y, z; }

        [System.Serializable]
        private class QuatJson { public float x, y, z, w; }

        [System.Serializable]
        private class ColorJson { public float r, g, b; }

        [System.Serializable]
        private class LayoutInstanceJson
        {
            public string instance_name;
            public string prefab;
            public string collection;
            public Vec3Json unity_position;
            public QuatJson unity_rotation_quaternion;
            public Vec3Json unity_scale;
        }

        [System.Serializable]
        private class LayoutLightJson
        {
            public string name;
            public Vec3Json unity_position;
            public ColorJson color;
            public float energy;
        }

        [System.Serializable]
        private class WorldLayoutJson
        {
            public Vec3Json player_spawn_unity;
            public List<LayoutInstanceJson> instances;
            public List<LayoutLightJson> lights;
        }

        [MenuItem("Solo Leveling/Build Playable World")]
        public static void BuildPlayableWorld()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Stop Play Mode First",
                    "Oprește mai întâi Play Mode (apasă pătratul albastru ■ de sus), apoi apasă din nou Build Playable World!",
                    "OK");
                return;
            }

            EnsureFolders();

            // 1. Build URP PBR Materials from Blender-synthesized PNGs + Procedural fallback textures
            var tex = ProceduralTextureGenerator.EnsureAllTextures();
            Dictionary<string, Material> blenderMats = BlenderMaterialLibrary.EnsureAllBlenderMaterials();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader skyboxShader = Shader.Find("SoloLeveling/GoldenHourSkyboxURP");

            Material silverSteelMat = blenderMats.TryGetValue("SilverBattleSteel", out var mSteel) && mSteel != null
                ? mSteel : CreatePBR3MapMat("BattleWornSilverSteelMat", urpLit, tex.battleSteel, new Color(0.90f, 0.92f, 0.95f), new Vector2(2f, 2f), 0.85f);
            Material darkWarlordIronMat = blenderMats.TryGetValue("BlackenedForgedIron", out var mDark) && mDark != null
                ? mDark : CreatePBR3MapMat("BlackenedWarlordSteelMat", urpLit, tex.battleSteel, new Color(0.24f, 0.23f, 0.25f), new Vector2(2f, 2f), 0.95f);
            Material burnishedGoldMat = blenderMats.TryGetValue("RoyalGoldTrim", out var mGold) && mGold != null
                ? mGold : CreatePBR3MapMat("BurnishedGoldTrimMat", urpLit, tex.battleSteel, new Color(0.95f, 0.76f, 0.34f), Vector2.one, 0.55f);
            Material wornLeatherMat = blenderMats.TryGetValue("WornDarkLeather", out var mLeather) && mLeather != null
                ? mLeather : CreatePBR3MapMat("WornArmorLeatherMat", urpLit, tex.wornLeather, Color.white, new Vector2(3f, 3f), 1.0f);
            Material ashHaftMat = blenderMats.TryGetValue("AgedAshWood", out var mWood) && mWood != null
                ? mWood : CreatePBR3MapMat("AshWeaponHaftMat", urpLit, tex.agedDarkWood, new Color(1.22f, 1.15f, 1.05f), new Vector2(1f, 3f), 1.1f);
            Material bullseyeMat = CreateCustomPBRMat("BullseyePBRMat", urpLit, tex.bullseyeTex, tex.agedDarkWood.normal, null, Color.white, 0f, 0.28f, Vector2.one, 0.8f);
            Material glowingCoalsMat = CreateEmissivePBRMat("BrazierCoalsMat", urpLit, tex.weatheredStone.albedo, new Color(1.0f, 0.45f, 0.12f), new Color(2.6f, 0.95f, 0.18f));
            Material dustMoteParticleMat = CreateParticleMat("GoldenDustMoteMat", tex.softParticleTex, additive: false);

            // 2. Prepare Unity Prefabs from Blender FBX Exports
            GameObject playerKnightPrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Player_Knight.fbx", "Player_Knight", blenderMats, addMeshCollider: false);
            GameObject enemyKnightPrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Enemy_Horned_Knight.fbx", "Enemy_Horned_Knight", blenderMats, addMeshCollider: false);
            GameObject dreadfangBoarPrefab = DreadfangBoarSetupEditor.EnsureBoarConfiguredAndPrefabBuilt();
            GameObject warAxePrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Weapon_WarAxe.fbx", "Weapon_WarAxe", blenderMats, addMeshCollider: false);
            GameObject heavyMaulPrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Weapon_HeavyMaul.fbx", "Weapon_HeavyMaul", blenderMats, addMeshCollider: false);

            // 3. Create Scene + Golden Hour Lighting, Hemisphere Ambient, Custom Skybox & ACES Post-Processing
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            if (skyboxShader != null)
            {
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/GoldenHourSkyboxMat.mat");
                if (skyMat == null)
                {
                    skyMat = new Material(skyboxShader);
                    AssetDatabase.CreateAsset(skyMat, $"{MatFolder}/GoldenHourSkyboxMat.mat");
                }
                else skyMat.shader = skyboxShader;

                skyMat.SetColor("_TopSkyColor", new Color(0.38f, 0.52f, 0.70f, 1f));
                skyMat.SetColor("_HorizonColor", new Color(0.95f, 0.82f, 0.62f, 1f));
                skyMat.SetColor("_GroundColor", new Color(0.56f, 0.45f, 0.33f, 1f));
                skyMat.SetColor("_SunColor", new Color(1.0f, 0.89f, 0.70f, 1f));
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.75f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.64f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.55f, 0.46f, 0.35f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.79f, 0.68f);
            RenderSettings.fogStartDistance = 68f;
            RenderSettings.fogEndDistance = 220f;

            var lightObj = GameObject.Find("Directional Light");
            if (lightObj != null)
            {
                var sun = lightObj.GetComponent<Light>();
                sun.color = new Color(1.0f, 0.90f, 0.74f);
                sun.intensity = 1.85f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.80f;
                sun.shadowBias = 0.04f;
                sun.shadowNormalBias = 0.35f;
                lightObj.transform.rotation = Quaternion.Euler(38f, -42f, 0f);
            }

            var probeGo = new GameObject("WorldReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 6.0f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(170f, 45f, 170f);
            probe.intensity = 1.05f;

            VolumeProfile arenaProfile = CreateOrUpdateArenaVolumeProfile();
            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = arenaProfile;

            BuildFloatingSunlightDustMotes(dustMoteParticleMat);

            // 4. Populate Complete Medieval Village & Dark Forest from world_layout.json
            var worldRoot = new GameObject("MedievalWorld").transform;
            PopulateWorldFromLayoutJson(worldRoot, blenderMats);

            // Add Archery Target Range post in the village training corner
            var archeryAnchor = new GameObject("VillageArcheryTargets");
            archeryAnchor.transform.SetParent(worldRoot, false);
            archeryAnchor.transform.position = new Vector3(-6.0f, 0f, -12.0f);
            var rangeStation = new GameObject("ArcheryRangeStation");
            rangeStation.transform.SetParent(worldRoot, false);
            rangeStation.transform.position = new Vector3(-4.0f, 0.1f, -9.0f);
            var rangeMinigame = rangeStation.AddComponent<TargetRangeMinigame>();
            rangeMinigame.mode = RangeMode.Archery;
            rangeMinigame.spawnAnchor = archeryAnchor.transform;
            rangeMinigame.bullseyeMaterial = bullseyeMat;
            rangeMinigame.frameMaterial = ashHaftMat;

            // Apple Toss Dexterity Trial right beside the Village Archery Range corner
            AppleTossMinigame.CreateStationAt(
                worldRoot,
                new Vector3(-1.0f, 0.1f, -13.5f),
                new Vector3(-6.0f, 0.1f, -18.5f));

            // 5. EventSystem & System Managers
            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            var sysObj = new GameObject("SystemManagers");
            sysObj.AddComponent<HunterStats>();
            sysObj.AddComponent<ProceduralSFX>();
            sysObj.AddComponent<SystemUI>();

            // 6. Player Silver-Steel Knight (Rigged Blender FBX + War Axe) in Village Square facing Well & South Gate
            var player = new GameObject("HunterPlayer");
            player.tag = "Player";
            player.transform.position = new Vector3(0.0f, 0.18f, -6.5f);
            player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.82f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.92f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.38f;

            CharacterRigAnimator playerRig = null;
            if (playerKnightPrefab != null)
            {
                GameObject pVisual = UnityEngine.Object.Instantiate(playerKnightPrefab);
                playerRig = BlenderKnightRigHelper.AttachAndBind(
                    player.transform,
                    pVisual,
                    warAxePrefab,
                    buildPlayerRangedWeapons: true,
                    silverSteelMat,
                    burnishedGoldMat,
                    ashHaftMat);
            }
            else
            {
                var fallbackPalette = new ModelBuilder.HumanoidPalette
                {
                    armorSteelMat = silverSteelMat,
                    trimGoldMat = burnishedGoldMat,
                    clothCapeMat = silverSteelMat,
                    underGambesonMat = wornLeatherMat,
                    plumeMat = burnishedGoldMat,
                    visorGlowMat = darkWarlordIronMat,
                    woodHaftMat = ashHaftMat
                };
                playerRig = ModelBuilder.BuildArmoredKnight(player.transform, fallbackPalette, true, WeaponType.Melee, true, true);
            }

            var controller = player.AddComponent<HunterController>();
            controller.rigAnimator = playerRig;
            controller.weaponMetalMat = silverSteelMat;
            controller.weaponGlowMat = burnishedGoldMat;
            controller.weaponWoodMat = ashHaftMat;
            CharacterClassesSetupEditor.WireActiveSceneHunterControllers();

            // 7. Tactical Elevated 3/4 Camera
            var cam = Camera.main;
            if (cam != null)
            {
                cam.fieldOfView = 47f;
                cam.allowHDR = true;
                cam.allowMSAA = true;
                cam.farClipPlane = 220f;
                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.stopNaN = true;

                controller.playerCamera = cam;
                var tpCam = cam.gameObject.AddComponent<ThirdPersonCamera>();
                tpCam.target = player.transform;

                cam.transform.position = new Vector3(-1.2f, 4.2f, -12.2f);
                cam.transform.LookAt(new Vector3(0f, 1.2f, -4.0f));
            }

            // 8. Forest Monster Clearing Spawner (3 Clearings: E-D, C-B, and A-S Boss)
            var spawnerObj = new GameObject("ForestMonsterSpawner");
            var spawner = spawnerObj.AddComponent<WorldMonsterSpawner>();
            spawner.enemyHornedKnightPrefab = enemyKnightPrefab;
            spawner.dreadfangBoarPrefab = dreadfangBoarPrefab;
            spawner.weaponWarAxePrefab = warAxePrefab;
            spawner.weaponHeavyMaulPrefab = heavyMaulPrefab;
            spawner.silverSteelMat = silverSteelMat;
            spawner.darkIronMat = darkWarlordIronMat;
            spawner.goldTrimMat = burnishedGoldMat;
            spawner.leatherMat = wornLeatherMat;
            spawner.woodMat = ashHaftMat;
            spawner.redEmberMat = glowingCoalsMat;

            string scenePath = $"{SceneFolder}/SoloLevelingWorld.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Medieval World Build] Populated Blender Village, Dark Forest, Rigged Knights & Weapons at {scenePath}!");
        }

        [MenuItem("Solo Leveling/Build Starter Village")]
        public static void BuildStarterVillage()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Stop Play Mode First",
                    "Oprește mai întâi Play Mode (apasă pătratul albastru ■ de sus), apoi apasă din nou Build Starter Village!",
                    "OK");
                return;
            }

            EnsureFolders();
            if (!AssetDatabase.IsValidFolder(StarterPrefabFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", "StarterVillage");

            var tex = ProceduralTextureGenerator.EnsureAllTextures();
            Dictionary<string, Material> blenderMats = BlenderMaterialLibrary.EnsureAllBlenderMaterials();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader skyboxShader = Shader.Find("SoloLeveling/GoldenHourSkyboxURP");

            Material silverSteelMat = blenderMats.TryGetValue("SilverBattleSteel", out var mSteel) && mSteel != null
                ? mSteel : CreatePBR3MapMat("BattleWornSilverSteelMat", urpLit, tex.battleSteel, new Color(0.90f, 0.92f, 0.95f), new Vector2(2f, 2f), 0.85f);
            Material darkWarlordIronMat = blenderMats.TryGetValue("BlackenedForgedIron", out var mDark) && mDark != null
                ? mDark : CreatePBR3MapMat("BlackenedWarlordSteelMat", urpLit, tex.battleSteel, new Color(0.24f, 0.23f, 0.25f), new Vector2(2f, 2f), 0.95f);
            Material burnishedGoldMat = blenderMats.TryGetValue("RoyalGoldTrim", out var mGold) && mGold != null
                ? mGold : CreatePBR3MapMat("BurnishedGoldTrimMat", urpLit, tex.battleSteel, new Color(0.95f, 0.76f, 0.34f), Vector2.one, 0.55f);
            Material wornLeatherMat = blenderMats.TryGetValue("WornDarkLeather", out var mLeather) && mLeather != null
                ? mLeather : CreatePBR3MapMat("WornArmorLeatherMat", urpLit, tex.wornLeather, Color.white, new Vector2(3f, 3f), 1.0f);
            Material ashHaftMat = blenderMats.TryGetValue("AgedAshWood", out var mWood) && mWood != null
                ? mWood : CreatePBR3MapMat("AshWeaponHaftMat", urpLit, tex.agedDarkWood, new Color(1.22f, 1.15f, 1.05f), new Vector2(1f, 3f), 1.1f);
            Material bullseyeMat = CreateCustomPBRMat("BullseyePBRMat", urpLit, tex.bullseyeTex, tex.agedDarkWood.normal, null, Color.white, 0f, 0.28f, Vector2.one, 0.8f);
            Material dustMoteParticleMat = CreateParticleMat("GoldenDustMoteMat", tex.softParticleTex, additive: false);
            Material forgeFireParticleMat = CreateParticleMat("ForgeFireFlameMat", tex.softParticleTex, additive: true);

            GameObject playerKnightPrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Player_Knight.fbx", "Player_Knight", blenderMats, addMeshCollider: false);
            GameObject warAxePrefab = PrepareBlenderPrefab($"{CharFbxFolder}/Weapon_WarAxe.fbx", "Weapon_WarAxe", blenderMats, addMeshCollider: false);
            GameObject dreadfangBoarPrefab = DreadfangBoarSetupEditor.EnsureBoarConfiguredAndPrefabBuilt();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            if (skyboxShader != null)
            {
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/GoldenHourSkyboxMat.mat");
                if (skyMat == null)
                {
                    skyMat = new Material(skyboxShader);
                    AssetDatabase.CreateAsset(skyMat, $"{MatFolder}/GoldenHourSkyboxMat.mat");
                }
                else skyMat.shader = skyboxShader;
                skyMat.SetColor("_TopSkyColor", new Color(0.38f, 0.52f, 0.70f, 1f));
                skyMat.SetColor("_HorizonColor", new Color(0.95f, 0.82f, 0.62f, 1f));
                skyMat.SetColor("_GroundColor", new Color(0.56f, 0.45f, 0.33f, 1f));
                skyMat.SetColor("_SunColor", new Color(1.0f, 0.89f, 0.70f, 1f));
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.75f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.64f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.55f, 0.46f, 0.35f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.79f, 0.68f);
            RenderSettings.fogStartDistance = 115f;
            RenderSettings.fogEndDistance = 340f;

            var lightObj = GameObject.Find("Directional Light");
            if (lightObj != null)
            {
                var sun = lightObj.GetComponent<Light>();
                sun.color = new Color(1.0f, 0.90f, 0.74f);
                sun.intensity = 1.85f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.80f;
                sun.shadowBias = 0.04f;
                sun.shadowNormalBias = 0.35f;
                lightObj.transform.rotation = Quaternion.Euler(40f, -42f, 0f);
            }

            var probeGo = new GameObject("WorldReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 9.0f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(300f, 70f, 300f);
            probe.intensity = 1.05f;

            VolumeProfile arenaProfile = CreateOrUpdateArenaVolumeProfile();
            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = arenaProfile;

            BuildFloatingSunlightDustMotes(dustMoteParticleMat);

            // Populate Expanded V2 Starter Village organized by the 6 Blender collections
            var worldRoot = new GameObject("StarterVillageWorld").transform;
            Vector3 spawnPos = PopulateStarterVillageFromLayoutJson(worldRoot, blenderMats, forgeFireParticleMat, dustMoteParticleMat);

            // Add Deep-Water Wading Limit Colliders so player can walk on dock & over Dragon Bridge, never walk underwater out of bounds!
            BuildStarterVillageDeepWaterBarriers(worldRoot);

            // Apple Toss Dexterity Trial: stand on firing line, cannon centered in the archery field
            AppleTossMinigame.CreateStationAt(
                worldRoot,
                new Vector3(45.8f, 0.28f, 8.0f),
                new Vector3(55.4f, 0.28f, 13.7f));

            // Spiked Parry Dummy for Knight Dexterity training
            SpikedParryDummy.CreateDummyAt(
                worldRoot,
                new Vector3(40.1f, 0.28f, 17.8f),
                new Vector3(37.2f, 0.28f, 14.8f));

            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            var sysObj = new GameObject("SystemManagers");
            sysObj.AddComponent<HunterStats>();
            sysObj.AddComponent<ProceduralSFX>();
            sysObj.AddComponent<SystemUI>();

            var player = new GameObject("HunterPlayer");
            player.tag = "Player";
            player.transform.position = spawnPos;
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.82f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.92f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.38f;

            CharacterRigAnimator playerRig = null;
            if (playerKnightPrefab != null)
            {
                GameObject pVisual = UnityEngine.Object.Instantiate(playerKnightPrefab);
                playerRig = BlenderKnightRigHelper.AttachAndBind(
                    player.transform,
                    pVisual,
                    warAxePrefab,
                    buildPlayerRangedWeapons: true,
                    silverSteelMat,
                    burnishedGoldMat,
                    ashHaftMat);
            }
            else
            {
                var fallbackPalette = new ModelBuilder.HumanoidPalette
                {
                    armorSteelMat = silverSteelMat,
                    trimGoldMat = burnishedGoldMat,
                    clothCapeMat = silverSteelMat,
                    underGambesonMat = wornLeatherMat,
                    plumeMat = burnishedGoldMat,
                    visorGlowMat = darkWarlordIronMat,
                    woodHaftMat = ashHaftMat
                };
                playerRig = ModelBuilder.BuildArmoredKnight(player.transform, fallbackPalette, true, WeaponType.Melee, true, true);
            }

            var controller = player.AddComponent<HunterController>();
            controller.rigAnimator = playerRig;
            controller.weaponMetalMat = silverSteelMat;
            controller.weaponGlowMat = burnishedGoldMat;
            controller.weaponWoodMat = ashHaftMat;
            CharacterClassesSetupEditor.WireActiveSceneHunterControllers();

            var cam = Camera.main;
            if (cam != null)
            {
                cam.fieldOfView = 47f;
                cam.allowHDR = true;
                cam.allowMSAA = true;
                cam.farClipPlane = 360f;
                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.stopNaN = true;

                controller.playerCamera = cam;
                var tpCam = cam.gameObject.AddComponent<ThirdPersonCamera>();
                tpCam.target = player.transform;

                cam.transform.position = spawnPos + new Vector3(0f, 3.8f, 6.2f);
                cam.transform.LookAt(spawnPos + new Vector3(0f, 1.3f, -4.5f));
            }

            // Spawn Dreadfang Boars in the North Wildlands across the Dragon Skeleton Bridge!
            if (dreadfangBoarPrefab != null)
            {
                var boarPackRoot = new GameObject("NorthWildlands_DreadfangBoars").transform;
                boarPackRoot.SetParent(worldRoot, false);

                (string name, string rank, Vector3 pos, float hp, float dmg, int xp, long ess, float scale)[] starterBoars =
                {
                    ("Dreadfang Boar", "[E-RANK]", new Vector3(50.5f, 0f, -84.0f), 100f, 7.5f, 55, 22, 1.00f),
                    ("Dreadfang Prowler", "[E-RANK]", new Vector3(58.0f, 0f, -96.5f), 115f, 8.5f, 65, 26, 1.04f),
                    ("Alpha Dreadfang Razorback", "[D-RANK]", new Vector3(64.5f, 0f, -112.0f), 165f, 11.5f, 95, 40, 1.18f),
                };

                foreach (var sb in starterBoars)
                {
                    Vector3 bPos = sb.pos;
                    bPos.y = WorldHeightField.GetHeight(bPos.x, bPos.z);
                    GameObject bInst = (GameObject)PrefabUtility.InstantiatePrefab(dreadfangBoarPrefab, boarPackRoot);
                    bInst.name = $"{sb.rank} {sb.name}";
                    bInst.transform.position = bPos;
                    bInst.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    bInst.transform.localScale = Vector3.one * sb.scale;

                    var bAi = bInst.GetComponent<DreadfangBoarEnemy>();
                    if (bAi != null)
                        bAi.Configure(sb.name, sb.rank, sb.hp, sb.dmg, sb.xp, sb.ess);
                }
            }

            string scenePath = $"{SceneFolder}/StarterVillage.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Starter Village V2] Built complete Expanded Starter Village scene at {scenePath}!");
        }

        private static Vector3 PopulateStarterVillageFromLayoutJson(
            Transform worldRoot,
            Dictionary<string, Material> matMap,
            Material forgeFireMat,
            Material smokeDustMat)
        {
            Vector3 defaultSpawn = new Vector3(-2.0f, 0.45f, 5.5f);
            if (!File.Exists(StarterLayoutJsonPath))
            {
                Debug.LogError($"[Starter Village] Missing layout JSON at {StarterLayoutJsonPath}");
                return defaultSpawn;
            }

            WorldLayoutJson layout = JsonUtility.FromJson<WorldLayoutJson>(File.ReadAllText(StarterLayoutJsonPath));
            if (layout == null || layout.instances == null)
            {
                Debug.LogError("[Starter Village] Failed to parse world_layout_starter.json!");
                return defaultSpawn;
            }

            if (layout.player_spawn_unity != null)
                defaultSpawn = new Vector3(layout.player_spawn_unity.x, layout.player_spawn_unity.y, layout.player_spawn_unity.z);

            var groupRoots = new Dictionary<string, Transform>();
            var prefabCache = new Dictionary<string, GameObject>();

            foreach (LayoutInstanceJson item in layout.instances)
            {
                if (item.prefab.StartsWith("Training_Archery_Target"))
                    continue;

                string groupName = string.IsNullOrEmpty(item.collection) ? "00_Misc" : item.collection;
                if (!groupRoots.TryGetValue(groupName, out Transform groupParent))
                {
                    var grp = new GameObject(groupName);
                    grp.transform.SetParent(worldRoot, false);
                    groupParent = grp.transform;
                    groupRoots[groupName] = groupParent;
                }

                if (!prefabCache.TryGetValue(item.prefab, out GameObject prefab))
                {
                    // Staircase and Dragon Skeleton Bridge use dedicated snag-free smooth ramp + wall colliders instead of raw MeshColliders!
                    bool useCustomSmoothColliders =
                        item.prefab == "Hero_MageHill_Staircase"
                        || item.prefab == "Hero_Dragon_Skeleton_Bridge";

                    bool needsCollider = !useCustomSmoothColliders && (
                        item.prefab == "StarterVillage_Terrain"
                        || item.prefab == "StarterVillage_Perimeter_CliffRocks"
                        || item.prefab.StartsWith("Hero_")
                        || item.prefab.StartsWith("House_")
                        || item.prefab.StartsWith("Palisade_")
                        || item.prefab.StartsWith("Farm_Tool_Shed")
                        || item.prefab.StartsWith("Farm_Fences")
                        || item.prefab.StartsWith("Training_Zone")
                        || item.prefab.StartsWith("Training_Archery")
                        || item.prefab.StartsWith("SV_Boulder")
                        || item.prefab == "SV_Fallen_Log"
                        || item.prefab.StartsWith("SV_Tree_")
                        || item.prefab.StartsWith("Prop_"));

                    prefab = PrepareBlenderPrefab(
                        $"{StarterFbxFolder}/{item.prefab}.fbx",
                        item.prefab,
                        matMap,
                        addMeshCollider: needsCollider,
                        outFolder: StarterPrefabFolder);
                    prefabCache[item.prefab] = prefab;
                }

                if (prefab == null) continue;

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, groupParent);
                go.name = item.instance_name;
                go.transform.position = new Vector3(item.unity_position.x, item.unity_position.y, item.unity_position.z);
                go.transform.rotation = new Quaternion(
                    item.unity_rotation_quaternion.x,
                    item.unity_rotation_quaternion.y,
                    item.unity_rotation_quaternion.z,
                    item.unity_rotation_quaternion.w);
                go.transform.localScale = new Vector3(item.unity_scale.x, item.unity_scale.y, item.unity_scale.z);

                if (item.prefab == "StarterVillage_Terrain")
                {
                    var safetyFloor = new GameObject("WorldSafetyFloorCollider");
                    safetyFloor.transform.SetParent(go.transform, false);
                    var box = safetyFloor.AddComponent<BoxCollider>();
                    box.size = new Vector3(280f, 1.0f, 280f);
                    box.center = new Vector3(0f, -5.2f, 0f);
                }

                if (item.prefab == "Hero_Blacksmith_Forge")
                {
                    AttachBlacksmithForgeVFX(go.transform, forgeFireMat, smokeDustMat);
                }
                else if (item.prefab == "Hero_MageHill_Staircase")
                {
                    AttachMageHillStaircaseSmoothColliders(go.transform);
                }
                else if (item.prefab == "Hero_Dragon_Skeleton_Bridge")
                {
                    AttachDragonBridgeSmoothColliders(go.transform);
                }

                if (item.instance_name.StartsWith("Training_Dummy_"))
                {
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = 0.44f;
                    cap.height = 1.96f;
                    cap.center = new Vector3(0f, 0.98f, 0f);
                    var td = go.AddComponent<TrainingDummy>();
                    td.wobblePivot = go.transform;
                }
            }

            if (layout.lights != null)
            {
                if (!groupRoots.TryGetValue("06_Props_and_Lights", out Transform lightsParent))
                {
                    var grp = new GameObject("06_Props_and_Lights");
                    grp.transform.SetParent(worldRoot, false);
                    lightsParent = grp.transform;
                }

                foreach (LayoutLightJson lj in layout.lights)
                {
                    var lObj = new GameObject(lj.name);
                    lObj.transform.SetParent(lightsParent, false);
                    lObj.transform.position = new Vector3(lj.unity_position.x, lj.unity_position.y, lj.unity_position.z);
                    var lt = lObj.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = new Color(lj.color.r, lj.color.g, lj.color.b);
                    lt.intensity = Mathf.Clamp(lj.energy * 0.03f, 1.8f, 12.0f);
                    lt.range = Mathf.Clamp(Mathf.Sqrt(lj.energy) * 1.15f, 8.0f, 28.0f);
                    lt.shadows = LightShadows.None;
                    if (lj.name.Contains("ForgeHearth"))
                    {
                        var fl = lObj.AddComponent<FlickeringBrazierLight>();
                        fl.baseIntensity = lt.intensity;
                        fl.flickerAmplitude = 1.8f;
                        fl.flickerSpeed = 7.5f;
                    }
                }
            }

            return defaultSpawn;
        }

        private static void AttachMageHillStaircaseSmoothColliders(Transform stairRoot)
        {
            DragonBridgeColliderHelper.RebuildSmoothStaircaseColliders(stairRoot);
        }

        [InitializeOnLoadMethod]
        private static void AutoUpgradeDragonBridgeCollidersOnce()
        {
            void TryUpgrade()
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    EditorApplication.delayCall += TryUpgrade;
                    return;
                }
                Transform bridge = DragonBridgeColliderHelper.FindUprightObject("Hero_Dragon_Skeleton_Bridge");
                Transform stair = DragonBridgeColliderHelper.FindUprightObject("Hero_MageHill_Staircase");
                GameObject barriers = GameObject.Find("SealedDeepWaterBarriers");
                GameObject arch = GameObject.Find("Zone1_StormPass_GatewayArch");
                bool needsBridge = bridge != null && bridge.Find(DragonBridgeColliderHelper.MarkerName) == null;
                bool needsStair = stair != null && stair.Find(DragonBridgeColliderHelper.StaircaseMarkerName) == null;
                bool needsBarriers = barriers != null && barriers.transform.Find(DragonBridgeColliderHelper.RiverBarrierMarkerName) == null;
                bool needsArch = arch != null && arch.transform.Find("GatewayArch_LeftPillarCollider") == null;
                if (needsBridge || needsStair || needsBarriers || needsArch)
                {
                    FixDragonBridgeCollidersInActiveScene();
                }
            }
            EditorApplication.delayCall += TryUpgrade;
        }

        [MenuItem("Tools/Fix Dragon Bridge Colliders (Active Scene)")]
        public static void FixDragonBridgeCollidersInActiveScene()
        {
            Transform bridge = DragonBridgeColliderHelper.FindUprightObject("Hero_Dragon_Skeleton_Bridge");
            Transform stair = DragonBridgeColliderHelper.FindUprightObject("Hero_MageHill_Staircase");
            if (bridge == null && stair == null)
            {
                Debug.LogWarning("[DragonBridgeFix] Hero_Dragon_Skeleton_Bridge and Hero_MageHill_Staircase not found in active scene.");
                return;
            }

            UnityEngine.SceneManagement.Scene targetScene = default;
            if (bridge != null)
            {
                DragonBridgeColliderHelper.EnsureFlushColliders(bridge);
                targetScene = bridge.gameObject.scene;
            }
            if (stair != null)
            {
                DragonBridgeColliderHelper.EnsureSmoothStaircaseColliders(stair);
                targetScene = stair.gameObject.scene;
            }
            GameObject barriers = GameObject.Find("SealedDeepWaterBarriers");
            if (barriers != null)
            {
                DragonBridgeColliderHelper.EnsureRiverBarriersClearBridges();
                targetScene = barriers.scene;
            }
            DragonBridgeColliderHelper.EnsureZoneRocksAndArchColliders();

            if (targetScene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(targetScene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(targetScene);
            }
            Debug.Log("[DragonBridgeFix] Updated SmoothDragonSpineColliders_v10, arch pillars, path stones & staircase colliders and saved scene!");
        }

        private static void AttachDragonBridgeSmoothColliders(Transform bridgeRoot)
        {
            DragonBridgeColliderHelper.RebuildFlushColliders(bridgeRoot);
        }

        private static void AddSmoothRampSegment(Transform parent, string name, Vector3 topStartLocal, Vector3 topEndLocal, float width, float thickness)
        {
            Vector3 span = topEndLocal - topStartLocal;
            float len = span.magnitude;
            if (len < 0.01f) return;

            Quaternion rot = Quaternion.LookRotation(span.normalized, Vector3.up);
            Vector3 upNormal = rot * Vector3.up;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = rot;
            // Offset center by -0.5 * thickness along local normal so the BoxCollider's TOP face lies exactly on topStartLocal -> topEndLocal!
            go.transform.localPosition = (topStartLocal + topEndLocal) * 0.5f - upNormal * (thickness * 0.5f);

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(width, thickness, len + 0.04f);
        }

        private static void AttachBlacksmithForgeVFX(Transform forgeRoot, Material fireMat, Material smokeMat)
        {
            // Blender local (-1.75, 1.85, 1.52) -> Unity local (+1.75, 1.52, -1.85) inside upright wrapper!
            Vector3 hearthLocal = new Vector3(1.75f, 1.52f, -1.85f);
            Vector3 chimneyTopLocal = new Vector3(1.75f, 7.10f, -2.07f);

            // 1. Live Flickering Forge Fire & Sparks Particle System
            var fireGo = new GameObject("ForgeFireAndSparksVFX");
            fireGo.transform.SetParent(forgeRoot, false);
            fireGo.transform.localPosition = hearthLocal;
            var psFire = fireGo.AddComponent<ParticleSystem>();
            var fm = psFire.main;
            fm.loop = true;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.65f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.44f);
            fm.maxParticles = 80;
            fm.startColor = new Color(1.0f, 0.55f, 0.14f, 0.85f);
            var fe = psFire.emission;
            fe.rateOverTime = 34f;
            var fsh = psFire.shape;
            fsh.shapeType = ParticleSystemShapeType.Box;
            fsh.scale = new Vector3(0.85f, 0.12f, 0.55f);
            var fcol = psFire.colorOverLifetime;
            fcol.enabled = true;
            var fgrad = new Gradient();
            fgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.38f), 0f), new GradientColorKey(new Color(1f, 0.36f, 0.06f), 0.6f), new GradientColorKey(new Color(0.35f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fcol.color = fgrad;
            fireGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMat;

            // 2. Rising Glowing Forge Sparks
            var spkGo = new GameObject("ForgeEmberSparksVFX");
            spkGo.transform.SetParent(forgeRoot, false);
            spkGo.transform.localPosition = hearthLocal + Vector3.up * 0.15f;
            var psSpk = spkGo.AddComponent<ParticleSystem>();
            var sm = psSpk.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
            sm.maxParticles = 60;
            sm.startColor = new Color(1f, 0.76f, 0.24f, 1f);
            var se = psSpk.emission;
            se.rateOverTime = 16f;
            var ssh = psSpk.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 18f;
            ssh.radius = 0.38f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);
            var snoi = psSpk.noise;
            snoi.enabled = true;
            snoi.strength = 0.45f;
            spkGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMat;

            // 3. Curling Brick-Chimney Smoke Plume
            var smkGo = new GameObject("ForgeChimneySmokeVFX");
            smkGo.transform.SetParent(forgeRoot, false);
            smkGo.transform.localPosition = chimneyTopLocal;
            var psSmk = smkGo.AddComponent<ParticleSystem>();
            var km = psSmk.main;
            km.loop = true;
            km.simulationSpace = ParticleSystemSimulationSpace.World;
            km.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            km.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            km.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            km.maxParticles = 90;
            km.startColor = new Color(0.26f, 0.24f, 0.23f, 0.32f);
            var ke = psSmk.emission;
            ke.rateOverTime = 11f;
            var ksh = psSmk.shape;
            ksh.shapeType = ParticleSystemShapeType.Cone;
            ksh.angle = 14f;
            ksh.radius = 0.36f;
            ksh.rotation = new Vector3(-90f, 0f, 0f);
            var ksz = psSmk.sizeOverLifetime;
            ksz.enabled = true;
            ksz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 2.6f));
            var kcol = psSmk.colorOverLifetime;
            kcol.enabled = true;
            var kgrad = new Gradient();
            kgrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.25f, 0.23f, 0.22f), 0f), new GradientColorKey(new Color(0.45f, 0.43f, 0.42f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.2f), new GradientAlphaKey(0f, 1f) });
            kcol.color = kgrad;
            smkGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMat;
        }

        private static void BuildStarterVillageDeepWaterBarriers(Transform worldRoot)
        {
            var barrierRoot = new GameObject("SealedDeepWaterBarriers").transform;
            barrierRoot.SetParent(worldRoot, false);

            // Prevent wading underwater across the SW Lake while keeping shallow beach & entire Wooden Dock (X=30.5, Z=41..53.5) 100% open!
            AddBarrierWall(barrierRoot, "LakeDeepWall_EastOfDock", new Vector3(11.5f, -1.2f, 44.5f), new Vector3(28.0f, -1.2f, 44.8f), 4.5f);
            AddBarrierWall(barrierRoot, "LakeDeepWall_DockEastSide", new Vector3(28.2f, -1.2f, 44.8f), new Vector3(27.5f, -1.2f, 54.2f), 4.5f);
            AddBarrierWall(barrierRoot, "LakeDeepWall_DockEnd", new Vector3(27.5f, -1.2f, 54.2f), new Vector3(33.8f, -1.2f, 54.2f), 4.5f);
            AddBarrierWall(barrierRoot, "LakeDeepWall_DockWestSide", new Vector3(33.8f, -1.2f, 54.2f), new Vector3(33.2f, -1.2f, 44.2f), 4.5f);
            AddBarrierWall(barrierRoot, "LakeDeepWall_WestToHeadland", new Vector3(33.2f, -1.2f, 44.2f), new Vector3(50.8f, -1.2f, 45.8f), 4.5f);

            // Prevent wading across the deep NW/NE River channel while staying below water/shoreline
            // and leaving clear openings under Dragon Bridge & NE Arched BridgeGate.
            DragonBridgeColliderHelper.RebuildRiverWadingBarriers(barrierRoot);
        }

        private static void AddBarrierWall(Transform parent, string name, Vector3 a, Vector3 b, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            float len = Mathf.Max(0.5f, dir.magnitude);
            go.transform.position = mid + Vector3.up * (height * 0.5f - 1.2f);
            if (dir.sqrMagnitude > 0.001f)
                go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.8f, height, len + 0.6f);
        }

        private static GameObject PrepareBlenderPrefab(string fbxPath, string prefabName, Dictionary<string, Material> matMap, bool addMeshCollider, string outFolder = PrefabFolder)
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Prefabs"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Prefabs");
            if (!AssetDatabase.IsValidFolder(outFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Prefabs", Path.GetFileName(outFolder));

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogWarning($"[BlenderPrefab] Missing FBX at {fbxPath}");
                return null;
            }

            // Wrap FBX asset inside an upright Unity root GameObject so child FBX preserves its native -90 deg X import rotation!
            GameObject wrapperRoot = new GameObject(prefabName);
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, wrapperRoot.transform);
            BlenderMaterialLibrary.ApplyMaterialsToHierarchy(temp, matMap);

            if (addMeshCollider)
            {
                foreach (MeshFilter mf in temp.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.GetComponent<MeshCollider>();
                    if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }

            string outPath = $"{outFolder}/{prefabName}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(wrapperRoot, outPath);
            UnityEngine.Object.DestroyImmediate(wrapperRoot);
            return prefab;
        }

        private static void PopulateWorldFromLayoutJson(Transform worldRoot, Dictionary<string, Material> matMap)
        {
            if (!File.Exists(LayoutJsonPath))
            {
                Debug.LogError($"[Medieval World] Missing layout JSON at {LayoutJsonPath}");
                return;
            }

            string jsonText = File.ReadAllText(LayoutJsonPath);
            WorldLayoutJson layout = JsonUtility.FromJson<WorldLayoutJson>(jsonText);
            if (layout == null || layout.instances == null)
            {
                Debug.LogError("[Medieval World] Failed to parse world_layout.json!");
                return;
            }

            var prefabCache = new Dictionary<string, GameObject>();

            foreach (LayoutInstanceJson item in layout.instances)
            {
                if (!prefabCache.TryGetValue(item.prefab, out GameObject prefab))
                {
                    bool needsCollider =
                        item.prefab == "World_Terrain_Ground"
                        || item.prefab.StartsWith("House_")
                        || item.prefab.StartsWith("Building_")
                        || item.prefab.StartsWith("Wall_")
                        || item.prefab.StartsWith("Gate_")
                        || item.prefab.StartsWith("Rock_")
                        || item.prefab.StartsWith("Ruins_")
                        || item.prefab == "Prop_Village_Well"
                        || item.prefab == "Prop_Market_Stall"
                        || item.prefab == "Prop_Fallen_Log"
                        || item.prefab == "Prop_Monster_Campfire";

                    prefab = PrepareBlenderPrefab($"{EnvFbxFolder}/{item.prefab}.fbx", item.prefab, matMap, needsCollider);
                    prefabCache[item.prefab] = prefab;
                }

                if (prefab == null) continue;

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, worldRoot);
                go.name = item.instance_name;
                go.transform.position = new Vector3(item.unity_position.x, item.unity_position.y, item.unity_position.z);
                go.transform.rotation = new Quaternion(
                    item.unity_rotation_quaternion.x,
                    item.unity_rotation_quaternion.y,
                    item.unity_rotation_quaternion.z,
                    item.unity_rotation_quaternion.w);
                go.transform.localScale = new Vector3(item.unity_scale.x, item.unity_scale.y, item.unity_scale.z);

                // Safety solid floor slab at y=0 under the 160m world
                if (item.prefab == "World_Terrain_Ground")
                {
                    var safetyFloor = new GameObject("WorldSafetyFloorCollider");
                    safetyFloor.transform.SetParent(go.transform, false);
                    var box = safetyFloor.AddComponent<BoxCollider>();
                    box.size = new Vector3(160f, 1.0f, 160f);
                    box.center = new Vector3(0f, -0.52f, 0f);
                }

                // Interactive Training Dummy minigame in the village square
                if (item.prefab == "Prop_Training_Dummy")
                {
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = 0.42f;
                    cap.height = 1.9f;
                    cap.center = new Vector3(0f, 0.95f, 0f);
                    var td = go.AddComponent<TrainingDummy>();
                    td.wobblePivot = go.transform;
                }

                // Warm point lights on glowing village lanterns, gate braziers, and forest campfires
                if (item.prefab == "Prop_Street_Lantern")
                {
                    AddWarmPointLight(go.transform, new Vector3(0f, 2.75f, 0.82f), new Color(1.0f, 0.72f, 0.36f), 2.4f, 9.0f);
                }
                else if (item.prefab == "Prop_Monster_Campfire")
                {
                    AddWarmPointLight(go.transform, new Vector3(0f, 0.75f, 0f), new Color(1.0f, 0.48f, 0.16f), 3.6f, 12.0f);
                }
            }
        }

        private static void AddWarmPointLight(Transform parent, Vector3 localPos, Color col, float intensity, float range)
        {
            var lObj = new GameObject("WarmGlowLight");
            lObj.transform.SetParent(parent, false);
            lObj.transform.localPosition = localPos;
            var lt = lObj.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
        }

        private static VolumeProfile CreateOrUpdateArenaVolumeProfile()
        {
            string path = $"{MatFolder}/GladiatorArenaVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            // 1. ACES Filmic Tonemapping
            var tonemap = profile.Add<Tonemapping>(overrides: true);
            tonemap.mode.Override(TonemappingMode.ACES);

            // 2. Subtle Golden Bloom (clamped so HDR spikes or speculars never blow out the screen)
            var bloom = profile.Add<Bloom>(overrides: true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.56f);
            bloom.clamp.Override(3.5f);
            bloom.tint.Override(new Color(1.0f, 0.95f, 0.86f));
            bloom.highQualityFiltering.Override(true);

            // 3. Soft Atmospheric Vignette
            var vignette = profile.Add<Vignette>(overrides: true);
            vignette.color.Override(new Color(0.08f, 0.05f, 0.03f));
            vignette.intensity.Override(0.25f);
            vignette.smoothness.Override(0.45f);

            // 4. Warm Sunlit Color Adjustments (rich contrast, zero washed-out greys!)
            var colorAdj = profile.Add<ColorAdjustments>(overrides: true);
            colorAdj.postExposure.Override(0.16f);
            colorAdj.contrast.Override(15f);
            colorAdj.colorFilter.Override(new Color(1.0f, 0.97f, 0.91f));
            colorAdj.saturation.Override(7f);

            // 5. Shadows / Midtones / Highlights Balance
            var smh = profile.Add<ShadowsMidtonesHighlights>(overrides: true);
            smh.shadows.Override(new Vector4(0.96f, 0.95f, 1.00f, -0.02f));
            smh.midtones.Override(new Vector4(1.02f, 0.99f, 0.95f, 0.00f));
            smh.highlights.Override(new Vector4(1.05f, 0.99f, 0.90f, 0.04f));

            // Volume components must be saved as sub-assets or they are lost when the scene reloads
            foreach (var component in profile.components)
            {
                if (component != null && !AssetDatabase.IsSubAsset(component))
                {
                    AssetDatabase.AddObjectToAsset(component, profile);
                }
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void BuildFloatingSunlightDustMotes(Material dustMat)
        {
            var go = new GameObject("FloatingSunlightDustMotes");
            go.transform.position = new Vector3(0f, 3.2f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1.0f, 0.91f, 0.72f, 0.34f);

            var emission = ps.emission;
            emission.rateOverTime = 22f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 6.5f, 34f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.35f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.88f, 0.68f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.36f, 0.25f), new GradientAlphaKey(0.36f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = dustMat;
        }

        private static void BuildEnclosedColosseumArena(
            Transform parent,
            Material arenaFloorMat,
            Material limestoneMat,
            Material stoneTrimMat,
            Material darkRecessMat,
            Material darkOakMat,
            Material ironMat,
            Material goldMat,
            Material crimsonBannerWindMat,
            Material shieldCrestMat,
            Material stripedAwningMat,
            Material coalsMat,
            Material fireParticleMat,
            Material[] crowdTunicMats)
        {
            // 1. Circular Packed-Sand & Chiseled Stone Compass Arena Floor (41.5m diameter)
            var floorVisual = ModelBuilder.CreateArmorMeshPart(
                ArmorShape.FlatCircularDisc,
                parent,
                "ArenaPackedSandFloor",
                Vector3.zero,
                new Vector3(41.5f, 1f, 41.5f),
                arenaFloorMat);
            floorVisual.isStatic = true;

            // Underlying solid physics floor slab
            var floorColGo = new GameObject("ArenaPhysicsFloor");
            floorColGo.transform.SetParent(parent, false);
            floorColGo.transform.position = new Vector3(0f, -0.25f, 0f);
            var boxCol = floorColGo.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(52f, 0.5f, 52f);

            // Subtle 3D Chiseled Stone Ring Curbs & Outer Sand Rubble Stones for extra SSAO contact depth!
            BuildChiseledCurbSegments(parent, radius: 7.15f, segments: 32, width: 0.34f, height: 0.025f, stoneTrimMat);
            BuildChiseledCurbSegments(parent, radius: 1.78f, segments: 18, width: 0.22f, height: 0.028f, stoneTrimMat);

            Random.State prev = Random.state;
            Random.InitState(5150);
            for (int r = 0; r < 26; r++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(16.2f, 18.0f);
                var pebble = ModelBuilder.CreateArmorMeshPart(
                    ArmorShape.JaggedBoulder,
                    parent,
                    $"SandEdgeStone_{r}",
                    new Vector3(Mathf.Cos(ang) * dist, -0.02f, Mathf.Sin(ang) * dist),
                    new Vector3(Random.Range(0.28f, 0.65f), Random.Range(0.14f, 0.28f), Random.Range(0.28f, 0.58f)),
                    stoneTrimMat,
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                pebble.isStatic = true;
            }
            Random.state = prev;

            // 2. Continuous Circular Inner Dark-Wood Palisade / Barricade (Radius = 18.2m, 28 segments, full 360°!)
            const int fenceSegs = 28;
            const float fenceRadius = 18.2f;
            float fenceChord = 2f * fenceRadius * Mathf.Sin(Mathf.PI / fenceSegs);

            for (int i = 0; i < fenceSegs; i++)
            {
                float angMid = ((i + 0.5f) / fenceSegs) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angMid), 0f, Mathf.Sin(angMid));
                Quaternion faceInward = Quaternion.LookRotation(-dir, Vector3.up);

                var seg = new GameObject($"PalisadeSegment_{i}").transform;
                seg.SetParent(parent, false);
                seg.position = dir * fenceRadius;
                seg.rotation = faceInward;

                // Invisible smooth collision barrier wall keeping combatants inside the sand ring
                var wallCol = new GameObject("BarrierCollider");
                wallCol.transform.SetParent(seg, false);
                wallCol.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                var bc = wallCol.AddComponent<BoxCollider>();
                bc.size = new Vector3(fenceChord * 1.04f, 2.8f, 0.45f);

                // Aged Dark-Oak Posts + Iron Bands + Gold Finials + Rails
                CreateStaticBox(seg, "OakPost", new Vector3(-fenceChord * 0.5f, 0.68f, 0f), new Vector3(0.25f, 1.36f, 0.25f), darkOakMat);
                CreateStaticBox(seg, "IronCollar", new Vector3(-fenceChord * 0.5f, 1.24f, 0f), new Vector3(0.28f, 0.10f, 0.28f), ironMat);
                var cap = ModelBuilder.CreatePrimitivePart(PrimitiveType.Sphere, seg, "PostFinial", new Vector3(-fenceChord * 0.5f, 1.40f, 0f), new Vector3(0.24f, 0.18f, 0.24f), goldMat);
                cap.isStatic = true;

                CreateStaticBox(seg, "UpperTimberRail", new Vector3(0f, 1.12f, 0f), new Vector3(fenceChord * 1.02f, 0.15f, 0.16f), darkOakMat);
                CreateStaticBox(seg, "LowerTimberRail", new Vector3(0f, 0.56f, 0f), new Vector3(fenceChord * 1.02f, 0.14f, 0.15f), darkOakMat);
                CreateStaticBox(seg, "PlankSkirt", new Vector3(0f, 0.22f, -0.03f), new Vector3(fenceChord * 1.02f, 0.44f, 0.08f), darkOakMat);

                // Alternating Mounted Iron-Rimmed Heraldic Shields & Crimson/Gold Star Crests!
                if (i % 2 == 0)
                {
                    var crest = ModelBuilder.CreateArmorMeshPart(
                        ArmorShape.HeraldicCapeCloth,
                        seg,
                        "FenceHeraldicCrest",
                        new Vector3(0f, 1.14f, 0.11f),
                        new Vector3(1.15f, 0.85f, 0.4f),
                        shieldCrestMat);
                    crest.isStatic = true;
                }
                else
                {
                    var shield = ModelBuilder.CreateArmorMeshPart(
                        ArmorShape.RoundShieldDomed,
                        seg,
                        "IronRimmedFenceShield",
                        new Vector3(0f, 0.82f, 0.11f),
                        new Vector3(0.92f, 0.92f, 0.85f),
                        shieldCrestMat);
                    shield.isStatic = true;
                    var boss = ModelBuilder.CreatePrimitivePart(PrimitiveType.Sphere, seg, "ShieldIronBoss", new Vector3(0f, 0.82f, 0.19f), new Vector3(0.18f, 0.18f, 0.08f), ironMat);
                    boss.isStatic = true;
                }
            }

            // 3. Outer Colosseum Limestone Podium, Tall Dark Stone Arches, Shaded Striped Grandstands, Wind Banners & Flickering Fire Braziers!
            const int totalBays = 20;
            const float podiumRadius = 21.2f;
            const float archWallRadius = 24.4f;
            float podiumChord = 2f * podiumRadius * Mathf.Sin(Mathf.PI / totalBays);
            float archChord = 2f * archWallRadius * Mathf.Sin(Mathf.PI / totalBays);

            // Outer sand walkway ring between fence (18.2m) and limestone podium (21.2m)
            BuildChiseledCurbSegments(parent, radius: 19.8f, segments: 24, width: 3.4f, height: 0.04f, limestoneMat);

            for (int bay = 0; bay < totalBays; bay++)
            {
                float angMid = ((bay + 0.5f) / totalBays) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angMid), 0f, Mathf.Sin(angMid));
                Quaternion faceCenter = Quaternion.LookRotation(-dir, Vector3.up);

                var bayRoot = new GameObject($"ColosseumBay_{bay}").transform;
                bayRoot.SetParent(parent, false);
                bayRoot.position = dir * podiumRadius;
                bayRoot.rotation = faceCenter;

                // Raised Weathered Limestone Podium Parapet Wall (height 2.35m)
                CreateStaticBox(bayRoot, "LimestonePodiumWall", new Vector3(0f, 1.15f, 0f), new Vector3(podiumChord * 1.04f, 2.3f, 1.4f), limestoneMat);
                CreateStaticBox(bayRoot, "PodiumCopingLedge", new Vector3(0f, 2.36f, 0.12f), new Vector3(podiumChord * 1.06f, 0.22f, 1.65f), stoneTrimMat);
                CreateStaticBox(bayRoot, "PodiumPierPilaster", new Vector3(-podiumChord * 0.48f, 1.38f, 0.22f), new Vector3(0.85f, 2.76f, 1.55f), stoneTrimMat);

                bool isMonumentalGateway = (bay % 4 == 0);

                if (isMonumentalGateway)
                {
                    // Tall Dark Vaulted Colosseum Stone Arch Gateway + Hanging Wind Banners + Flaming Iron Braziers!
                    CreateStaticBox(bayRoot, "GatewayArchBlock", new Vector3(0f, 4.4f, -2.4f), new Vector3(archChord * 1.08f, 8.8f, 2.4f), limestoneMat);
                    CreateStaticBox(bayRoot, "DarkVaultedTunnel", new Vector3(0f, 3.2f, -1.6f), new Vector3(archChord * 0.66f, 5.6f, 1.4f), darkRecessMat);
                    CreateStaticBox(bayRoot, "ArchKeystoneMold", new Vector3(0f, 6.2f, -1.1f), new Vector3(archChord * 0.78f, 0.65f, 0.55f), stoneTrimMat);
                    CreateStaticBox(bayRoot, "UpperBattlement", new Vector3(0f, 9.05f, -2.1f), new Vector3(archChord * 1.10f, 0.75f, 2.8f), stoneTrimMat);

                    // Iron Portcullis Bars inside Dark Archway
                    for (int b = -2; b <= 2; b++)
                    {
                        CreateStaticBox(bayRoot, $"PortcullisBar_{b}", new Vector3(b * 0.85f, 3.3f, -1.05f), new Vector3(0.11f, 5.4f, 0.11f), ironMat);
                    }

                    // Tall Hanging Wind-Displaced Crimson & Gold Medieval Banners flanking the Arch!
                    SpawnWindBanner(bayRoot, new Vector3(-podiumChord * 0.42f, 7.2f, -0.95f), new Vector3(2.2f, 3.6f, 1f), crimsonBannerWindMat, goldMat);
                    SpawnWindBanner(bayRoot, new Vector3(podiumChord * 0.42f, 7.2f, -0.95f), new Vector3(2.2f, 3.6f, 1f), crimsonBannerWindMat, goldMat);

                    // Stone Pedestal + Heavy Iron Fire Brazier with Flickering Particle Flames & Warm Point Light!
                    CreateStaticBox(bayRoot, "BrazierStonePlinth", new Vector3(-podiumChord * 0.46f, 2.85f, 0.25f), new Vector3(1.1f, 0.9f, 1.1f), stoneTrimMat);
                    BuildFlickeringParticleBrazier(bayRoot, new Vector3(-podiumChord * 0.46f, 3.32f, 0.25f), ironMat, coalsMat, fireParticleMat, addPointLight: true);
                }
                else
                {
                    // Shaded Two-Tier Spectator Grandstand + Back Colonnade Wall + Striped Canvas Sun Awning!
                    CreateStaticBox(bayRoot, "Tier1Bench", new Vector3(0f, 2.35f, -0.95f), new Vector3(podiumChord * 1.04f, 0.45f, 1.4f), stoneTrimMat);
                    CreateStaticBox(bayRoot, "Tier2Bench", new Vector3(0f, 3.05f, -2.35f), new Vector3(archChord * 1.04f, 0.95f, 1.6f), stoneTrimMat);
                    CreateStaticBox(bayRoot, "BackColonnadeWall", new Vector3(0f, 5.2f, -3.4f), new Vector3(archChord * 1.06f, 7.6f, 1.2f), limestoneMat);
                    CreateStaticBox(bayRoot, "ShadedBackAlcove", new Vector3(0f, 4.4f, -2.9f), new Vector3(archChord * 0.80f, 4.4f, 0.5f), darkRecessMat);

                    // Dark-Oak Canopy Posts & Pitched Red/Cream Striped Canvas Awning Shading the Crowd!
                    CreateStaticBox(bayRoot, "AwningPostL", new Vector3(-podiumChord * 0.46f, 4.4f, 0.1f), new Vector3(0.18f, 4.0f, 0.18f), darkOakMat);
                    CreateStaticBox(bayRoot, "AwningCrossbeam", new Vector3(0f, 6.3f, 0.1f), new Vector3(podiumChord * 1.04f, 0.18f, 0.20f), darkOakMat);
                    CreateStaticBox(bayRoot, "StripedCanvasAwning", new Vector3(0f, 6.85f, -1.65f), new Vector3(archChord * 1.05f, 0.12f, 4.1f), stripedAwningMat, Quaternion.Euler(16f, 0f, 0f));

                    // Periodic Wall Banner or Brazier along Grandstand Piers
                    if (bay % 2 == 0)
                    {
                        SpawnWindBanner(bayRoot, new Vector3(0f, 2.28f, 0.86f), new Vector3(1.55f, 1.75f, 1f), crimsonBannerWindMat, goldMat);
                    }
                    else
                    {
                        BuildFlickeringParticleBrazier(bayRoot, new Vector3(-podiumChord * 0.48f, 2.48f, 0.22f), ironMat, coalsMat, fireParticleMat, addPointLight: bay % 3 == 0);
                    }
                }
            }

            // 4. GPU-Instanced Animated Crowd Spectators filling all shaded Grandstand Bays!
            var crowdGo = new GameObject("GPUInstancedSpectatorCrowd");
            crowdGo.transform.SetParent(parent, false);
            var crowd = crowdGo.AddComponent<ArenaCrowdRenderer>();
            crowd.tunicMaterials = crowdTunicMats;
            crowd.totalBays = totalBays;
            crowd.innerStandRadius = 22.15f;
            crowd.outerStandRadius = 23.55f;
            crowd.innerStandY = 2.52f;
            crowd.outerStandY = 3.45f;
        }

        private static void BuildChiseledCurbSegments(Transform parent, float radius, int segments, float width, float height, Material stoneMat)
        {
            float chord = 2f * radius * Mathf.Sin(Mathf.PI / segments);
            for (int i = 0; i < segments; i++)
            {
                float ang = ((i + 0.5f) / segments) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                CreateStaticBox(
                    parent,
                    $"StoneCurb_{radius:F0}_{i}",
                    dir * radius + new Vector3(0f, height * 0.5f, 0f),
                    new Vector3(chord * 1.02f, height, width),
                    stoneMat,
                    Quaternion.LookRotation(-dir, Vector3.up));
            }
        }

        private static void SpawnWindBanner(Transform parent, Vector3 localPos, Vector3 clothScale, Material windClothMat, Material rodMat)
        {
            var piv = new GameObject("HeraldicWindBanner").transform;
            piv.SetParent(parent, false);
            piv.localPosition = localPos;
            var rod = ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, piv, "BrassRod", Vector3.zero, new Vector3(0.07f, clothScale.x * 0.34f, 0.07f), rodMat, Quaternion.Euler(0f, 0f, 90f));
            rod.isStatic = true;
            // Note: Do NOT mark banner cloth static so GPU vertex displacement runs freely without static-batch baking!
            ModelBuilder.CreateArmorMeshPart(ArmorShape.HeraldicCapeCloth, piv, "WindBannerCloth", Vector3.zero, clothScale, windClothMat);
        }

        private static void BuildFlickeringParticleBrazier(
            Transform parent,
            Vector3 localPos,
            Material ironMat,
            Material coalsMat,
            Material fireParticleMat,
            bool addPointLight)
        {
            var br = new GameObject("FlamingIronBrazier").transform;
            br.SetParent(parent, false);
            br.localPosition = localPos;

            ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, br, "IronPedestal", new Vector3(0f, 0.16f, 0f), new Vector3(0.46f, 0.16f, 0.46f), ironMat).isStatic = true;
            ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, br, "IronFireBowl", new Vector3(0f, 0.42f, 0f), new Vector3(0.95f, 0.20f, 0.95f), ironMat).isStatic = true;
            ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, br, "IronCageRim", new Vector3(0f, 0.62f, 0f), new Vector3(1.08f, 0.07f, 1.08f), ironMat).isStatic = true;
            ModelBuilder.CreatePrimitivePart(PrimitiveType.Sphere, br, "GlowingCoals", new Vector3(0f, 0.56f, 0f), new Vector3(0.80f, 0.32f, 0.80f), coalsMat).isStatic = true;

            // Real Flickering Fire & Rising Ember Particle System!
            var fireGo = new GameObject("BrazierFireParticles");
            fireGo.transform.SetParent(br, false);
            fireGo.transform.localPosition = new Vector3(0f, 0.64f, 0f);

            var ps = fireGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            main.maxParticles = 36;
            main.gravityModifier = -0.35f;

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.26f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.0f, 1f, 0.12f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.86f, 0.42f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.45f, 0.10f), 0.55f),
                    new GradientColorKey(new Color(0.55f, 0.12f, 0.04f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.2f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = grad;

            var psr = fireGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = fireParticleMat;

            if (addPointLight)
            {
                var lGo = new GameObject("WarmFlickerLight");
                lGo.transform.SetParent(br, false);
                lGo.transform.localPosition = new Vector3(0f, 1.15f, 0.25f);
                var pl = lGo.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = new Color(1.0f, 0.62f, 0.24f);
                pl.range = 14f;
                pl.intensity = 2.4f;

                var flicker = lGo.AddComponent<FlickeringBrazierLight>();
                flicker.baseIntensity = 2.4f;
                flicker.flickerAmplitude = 0.55f;
            }
        }

        private static void BuildArenaSideTrainingProps(
            Transform parent,
            Material stoneMat,
            Material woodMat,
            Material burlapMat,
            Material ropeMat,
            Material steelMat,
            Material bullseyeMat,
            Material goldMat)
        {
            // Tucked neatly against the South-West & South-East inner barricade edge (clear of the central Compass Star duel!)
            var dummyRoot = new GameObject("MeleeTrainingDummy");
            dummyRoot.transform.SetParent(parent, false);
            dummyRoot.transform.position = new Vector3(-13.8f, 0f, -6.2f);
            dummyRoot.transform.rotation = Quaternion.Euler(0f, -65f, 0f);
            var dummyCol = dummyRoot.AddComponent<CapsuleCollider>();
            dummyCol.radius = 0.58f;
            dummyCol.height = 2.2f;
            dummyCol.center = new Vector3(0f, 1.1f, 0f);

            Transform wobblePivot = ModelBuilder.BuildDetailedTrainingDummy(
                dummyRoot.transform,
                stoneMat,
                woodMat,
                burlapMat,
                ropeMat,
                steelMat,
                bullseyeMat);
            var dummyComp = dummyRoot.AddComponent<TrainingDummy>();
            dummyComp.wobblePivot = wobblePivot;
            dummyComp.interactRadius = 2.7f;

            // Compact Archery & Throwing-Blade Trial Rings along East/South-East Barricade
            var archeryRoot = new GameObject("ArcheryRangeStation");
            archeryRoot.transform.SetParent(parent, false);
            archeryRoot.transform.position = new Vector3(13.2f, 0f, -6.8f);
            ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, archeryRoot.transform, "StonePad", new Vector3(0f, 0.04f, 0f), new Vector3(2.0f, 0.04f, 2.0f), stoneMat).isStatic = true;
            var archAnchor = new GameObject("ArcheryTargetsAnchor");
            archAnchor.transform.SetParent(parent, false);
            archAnchor.transform.position = new Vector3(12.2f, 0.4f, 4.5f);
            var archMG = archeryRoot.AddComponent<TargetRangeMinigame>();
            archMG.mode = RangeMode.Archery;
            archMG.bullseyeMaterial = bullseyeMat;
            archMG.frameMaterial = woodMat;
            archMG.spawnAnchor = archAnchor.transform;

            var bladeRoot = new GameObject("ShurikenReflexStation");
            bladeRoot.transform.SetParent(parent, false);
            bladeRoot.transform.position = new Vector3(10.2f, 0f, -11.2f);
            ModelBuilder.CreatePrimitivePart(PrimitiveType.Cylinder, bladeRoot.transform, "StonePad", new Vector3(0f, 0.04f, 0f), new Vector3(2.0f, 0.04f, 2.0f), stoneMat).isStatic = true;
            var bladeAnchor = new GameObject("ShurikenTargetsAnchor");
            bladeAnchor.transform.SetParent(parent, false);
            bladeAnchor.transform.position = new Vector3(9.5f, 0.4f, -1.5f);
            var bladeMG = bladeRoot.AddComponent<TargetRangeMinigame>();
            bladeMG.mode = RangeMode.Shuriken;
            bladeMG.bullseyeMaterial = bullseyeMat;
            bladeMG.frameMaterial = steelMat;
            bladeMG.spawnAnchor = bladeAnchor.transform;
        }

        private static GameObject CreateStaticBox(
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void EnsureFolders()
        {
            Directory.CreateDirectory(MatFolder);
            Directory.CreateDirectory(SceneFolder);
        }

        private static Material CreatePBR3MapMat(
            string name,
            Shader urpLit,
            ProceduralTextureGenerator.PBRTextureSet set,
            Color baseTint,
            Vector2 tiling,
            float bumpScale)
        {
            return CreateCustomPBRMat(name, urpLit, set.albedo, set.normal, set.metallicSmooth, baseTint, 0f, 1.0f, tiling, bumpScale);
        }

        private static Material CreateCustomPBRMat(
            string name,
            Shader urpLit,
            Texture2D albedo,
            Texture2D normalMap,
            Texture2D metallicSmoothMap,
            Color baseTint,
            float fallbackMetallic,
            float smoothnessMultiplier,
            Vector2 tiling,
            float bumpScale)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = urpLit;

            mat.SetTexture("_BaseMap", albedo != null ? albedo : Texture2D.whiteTexture);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", baseTint);
            mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");

            if (metallicSmoothMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothMap);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.SetFloat("_Smoothness", smoothnessMultiplier);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", fallbackMetallic);
                mat.SetFloat("_Smoothness", smoothnessMultiplier);
            }

            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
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

        private static Material CreateClothWindMat(
            string name,
            Shader clothShader,
            ProceduralTextureGenerator.PBRTextureSet set,
            Color baseTint,
            float windSpeed,
            float windAmp)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(clothShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = clothShader;

            mat.SetTexture("_BaseMap", set.albedo);
            mat.SetTexture("_BumpMap", set.normal);
            mat.SetTexture("_MetallicGlossMap", set.metallicSmooth);
            mat.SetColor("_BaseColor", baseTint);
            mat.SetFloat("_BumpScale", 1.15f);
            mat.SetFloat("_WindSpeed", windSpeed);
            mat.SetFloat("_WindAmp", windAmp);
            mat.SetFloat("_FlutterAmp", windAmp * 0.42f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissivePBRMat(string name, Shader urpLit, Texture2D tex, Color baseCol, Color hdrEmission)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = urpLit;

            mat.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetColor("_EmissionColor", hdrEmission);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleMat(string name, Texture2D particleTex, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");

            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = sh;

            mat.SetTexture("_BaseMap", particleTex);
            mat.mainTexture = particleTex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
            mat.SetFloat("_SrcBlend", 5f);                       // SrcAlpha
            mat.SetFloat("_DstBlend", additive ? 1f : 10f);      // One / OneMinusSrcAlpha
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
