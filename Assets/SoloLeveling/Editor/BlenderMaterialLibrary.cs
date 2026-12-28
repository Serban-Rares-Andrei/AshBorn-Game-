using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Builds URP Lit materials from the Blender-synthesized PNG PBR sets (Albedo, Normal,
    /// UnityMetallicSmoothness) and assigns them cleanly onto imported Blender FBX renderers.
    /// </summary>
    public static class BlenderMaterialLibrary
    {
        private const string OutMatFolder = "Assets/SoloLeveling/Materials/Blender";
        private const string CharTexFolder = "Assets/SoloLeveling/Models/Exports/Textures";
        private const string EnvTexFolder = "Assets/SoloLeveling/Models/Environment/Textures";
        private const string StarterTexFolder = "Assets/SoloLeveling/Models/StarterVillage/Textures";

        private static readonly string[] CharMatNames =
        {
            "SilverBattleSteel",
            "BlackenedForgedIron",
            "RoyalGoldTrim",
            "TealHeraldicCape",
            "TealPlumeAndCloth",
            "CrimsonBattleCloth",
            "DarkBullHorn",
            "WornDarkLeather",
            "AgedAshWood",
        };

        private static readonly string[] EnvMatNames =
        {
            "WeatheredPlaster",
            "AgedDarkOak",
            "LayeredRoofShingles",
            "MossyCobblestone",
            "RoughTreeBark",
            "ForestFoliage",
            "PineNeedleFoliage",
            "MossyForestStone",
            "ForgedDarkIron",
            "HeraldicStripedCloth",
            "WarmAmberGlow",
            "WorldTerrainSplat",
        };

        private static readonly string[] StarterMatNames =
        {
            "AncientDragonBone",
            "ArcaneCrystalGlow",
            "VillageWaterSurface",
            "WetMudAndPuddle",
            "GoldenStrawAndHay",
            "WeatheredCrateBarrelOak",
            "KilnedForgeBrick",
            "StarterVillageTerrainSplat",
        };

        public static Dictionary<string, Material> EnsureAllBlenderMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(OutMatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "Blender");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var map = new Dictionary<string, Material>();

            foreach (string name in CharMatNames)
                map[name] = BuildOrUpdateMaterial(name, CharTexFolder, urpLit, emissive: false);

            foreach (string name in EnvMatNames)
                map[name] = BuildOrUpdateMaterial(name, EnvTexFolder, urpLit, emissive: name == "WarmAmberGlow");

            foreach (string name in StarterMatNames)
            {
                bool isEmissive = name == "ArcaneCrystalGlow";
                bool isWater = name == "VillageWaterSurface";
                map[name] = BuildOrUpdateMaterial(name, StarterTexFolder, urpLit, emissive: isEmissive, transparentWater: isWater);
            }

            AssetDatabase.SaveAssets();
            return map;
        }

        public static void ApplyMaterialsToHierarchy(GameObject root, Dictionary<string, Material> matMap)
        {
            if (root == null || matMap == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "");
                    int dotIdx = cleanName.IndexOf('.');
                    if (dotIdx > 0) cleanName = cleanName.Substring(0, dotIdx);

                    if (matMap.TryGetValue(cleanName, out Material replacement) && replacement != null)
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static Material BuildOrUpdateMaterial(string matName, string texFolder, Shader urpLit, bool emissive, bool transparentWater = false)
        {
            string albPath = $"{texFolder}/{matName}_Albedo.png";
            string nrmPath = $"{texFolder}/{matName}_Normal.png";
            string msPath = $"{texFolder}/{matName}_UnityMetallicSmoothness.png";

            Texture2D albTex = LoadTexture(albPath, isNormal: false, srgb: true);
            Texture2D nrmTex = LoadTexture(nrmPath, isNormal: true, srgb: false);
            Texture2D msTex = LoadTexture(msPath, isNormal: false, srgb: false);

            string matPath = $"{OutMatFolder}/{matName}.mat";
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

            if (albTex != null)
            {
                mat.SetTexture("_BaseMap", albTex);
                mat.SetColor("_BaseColor", transparentWater ? new Color(1f, 1f, 1f, 0.84f) : Color.white);
            }

            if (transparentWater)
            {
                Shader waterShader = Shader.Find("SoloLeveling/StylizedWaterURP");
                if (waterShader != null)
                {
                    mat.shader = waterShader;
                    if (albTex != null) mat.SetTexture("_BaseMap", albTex);
                    if (nrmTex != null) mat.SetTexture("_BumpMap", nrmTex);
                    mat.SetFloat("_BumpScale", 1.35f);
                    mat.SetFloat("_RiverFlowSpeed", 0.35f);
                    mat.SetFloat("_CausticIntensity", 0.40f);
                    mat.SetFloat("_SpecPower", 205f);
                    mat.SetFloat("_SpecIntensity", 2.35f);
                    mat.SetColor("_ShallowColor", new Color(0.12f, 0.56f, 0.59f, 0.56f));
                    mat.SetColor("_DeepColor", new Color(0.03f, 0.24f, 0.40f, 0.85f));
                    mat.SetColor("_HorizonColor", new Color(0.56f, 0.76f, 0.92f, 1.0f));
                    mat.SetColor("_FoamColor", new Color(0.80f, 0.88f, 0.92f, 0.68f));
                    mat.SetColor("_CausticColor", new Color(0.42f, 0.94f, 0.92f, 1.0f));
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    EditorUtility.SetDirty(mat);
                    return mat;
                }

                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }

            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.SetFloat("_Smoothness", matName == "WarmAmberGlow" ? 0.45f : 0.82f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emissive && albTex != null)
            {
                mat.SetTexture("_EmissionMap", albTex);
                Color emCol = matName == "ArcaneCrystalGlow"
                    ? new Color(0.28f, 1.55f, 1.48f)
                    : new Color(1.15f, 0.78f, 0.32f);
                mat.SetColor("_EmissionColor", emCol);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D LoadTexture(string assetPath, bool isNormal, bool srgb)
        {
            if (!File.Exists(assetPath)) return null;
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (isNormal && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                else if (!isNormal && importer.sRGBTexture != srgb)
                {
                    importer.sRGBTexture = srgb;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
