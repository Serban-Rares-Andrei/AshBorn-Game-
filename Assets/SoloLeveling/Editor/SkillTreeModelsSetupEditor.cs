using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Configures Assets/SoloLeveling/Models/Exports/SkillTreeStages.fbx,
    /// builds URP Lit materials (bark, glowing sap veins, canopy foliage, seed shell, dark roots),
    /// and saves the runtime prefab to Assets/SoloLeveling/Resources/SkillTree/SkillTree3DStages.prefab.
    /// </summary>
    [InitializeOnLoad]
    public static class SkillTreeModelsSetupEditor
    {
        public const string FbxPath = "Assets/SoloLeveling/Models/Exports/SkillTreeStages.fbx";
        public const string MatFolder = "Assets/SoloLeveling/Materials/SkillTree";
        public const string ResourcesRoot = "Assets/SoloLeveling/Resources";
        public const string ResourcesSubFolder = "Assets/SoloLeveling/Resources/SkillTree";
        public const string PrefabPath = ResourcesSubFolder + "/SkillTree3DStages.prefab";

        static SkillTreeModelsSetupEditor()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (!File.Exists(FbxPath)) return;

            bool needPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null;
            if (!needPrefab)
            {
                var fbxTime = File.GetLastWriteTimeUtc(FbxPath);
                var prefabTime = File.GetLastWriteTimeUtc(PrefabPath);
                if (fbxTime > prefabTime) needPrefab = true;
            }

            if (needPrefab)
            {
                SetupSkillTreeModels();
            }
        }

        [MenuItem("Solo Leveling/Setup Skill Tree 3D Stages")]
        [MenuItem("Tools/Setup Skill Tree 3D Stages")]
        public static void SetupSkillTreeModels()
        {
            if (!File.Exists(FbxPath))
            {
                Debug.LogWarning($"[SkillTreeModelsSetupEditor] Missing FBX at {FbxPath}");
                return;
            }

            EnsureFolders();

            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.importAnimation)
                {
                    importer.importAnimation = false;
                    dirty = true;
                }
                if (!Mathf.Approximately(importer.globalScale, 1f))
                {
                    importer.globalScale = 1f;
                    dirty = true;
                }
                if (!importer.useFileScale)
                {
                    importer.useFileScale = true;
                    dirty = true;
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            var mats = BuildOrUpdateMaterials();

            GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxRoot == null)
            {
                Debug.LogError($"[SkillTreeModelsSetupEditor] Could not load FBX asset at {FbxPath}");
                return;
            }

            GameObject instance = Object.Instantiate(fbxRoot);
            instance.name = "SkillTree3DStages";

            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string cleanName = shared[i].name.Replace(" (Instance)", "");
                    int dotIdx = cleanName.IndexOf('.');
                    if (dotIdx > 0) cleanName = cleanName.Substring(0, dotIdx);

                    if (mats.TryGetValue(cleanName, out Material mat) && mat != null)
                    {
                        shared[i] = mat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SkillTreeModelsSetupEditor] Built prefab at {PrefabPath}");
        }

        private static Dictionary<string, Material> BuildOrUpdateMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            var map = new Dictionary<string, Material>
            {
                ["Tree_Bark_Light"] = CreateOrUpdateMat("Tree_Bark_Light", urpLit, new Color(0.32f, 0.22f, 0.14f, 1f), 0.18f, 0f, null, 0f),
                ["Tree_Vein_Glow"] = CreateOrUpdateMat("Tree_Vein_Glow", urpLit, new Color(0.98f, 0.80f, 0.36f, 1f), 0.72f, 0.15f, new Color(1.0f, 0.78f, 0.32f, 1f), 2.2f),
                ["Tree_Foliage_Canopy"] = CreateOrUpdateMat("Tree_Foliage_Canopy", urpLit, new Color(0.36f, 0.72f, 0.42f, 1f), 0.42f, 0f, new Color(0.28f, 0.62f, 0.35f, 1f), 0.55f),
                ["Tree_Seed_Shell"] = CreateOrUpdateMat("Tree_Seed_Shell", urpLit, new Color(0.38f, 0.28f, 0.18f, 1f), 0.38f, 0.08f, new Color(0.22f, 0.15f, 0.06f, 1f), 0.25f),
                ["Root_Bark_Dark"] = CreateOrUpdateMat("Root_Bark_Dark", urpLit, new Color(0.11f, 0.08f, 0.15f, 1f), 0.20f, 0.05f, null, 0f),
                ["Root_Vein_Shadow"] = CreateOrUpdateMat("Root_Vein_Shadow", urpLit, new Color(0.56f, 0.28f, 0.84f, 1f), 0.68f, 0.1f, new Color(0.54f, 0.22f, 0.86f, 1f), 1.9f),
            };

            AssetDatabase.SaveAssets();
            return map;
        }

        private static Material CreateOrUpdateMat(
            string matName,
            Shader shader,
            Color baseColor,
            float smoothness,
            float metallic,
            Color? emissionColor,
            float emissionIntensity)
        {
            string path = $"{MatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.name = matName;
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emissionColor.HasValue && emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", emissionColor.Value * emissionIntensity);
                }
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "SkillTree");
            if (!AssetDatabase.IsValidFolder(ResourcesRoot))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Resources");
            if (!AssetDatabase.IsValidFolder(ResourcesSubFolder))
                AssetDatabase.CreateFolder(ResourcesRoot, "SkillTree");
        }
    }

    public class SkillTreeFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            for (int i = 0; i < importedAssets.Length; i++)
            {
                if (importedAssets[i] == SkillTreeModelsSetupEditor.FbxPath)
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            SkillTreeModelsSetupEditor.SetupSkillTreeModels();
                        }
                    };
                    break;
                }
            }
        }
    }
}
