using SoloLeveling.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Places the Witch's Hut + spooky witch coven yard props directly into StarterVillage.unity
    /// on the West Thunder Ridge left clearing, keeping the Portal Boss summit completely clear.
    /// </summary>
    [InitializeOnLoad]
    public static class WitchHutScenePlacementEditor
    {
        private const string HutAssetPath = "Assets/SoloLeveling/Resources/LootMeshes/Witch_Hut.fbx";
        private const string PlacedMarkerName = "WitchHut_Placed_v3";

        private static readonly Vector3 DefaultHutXZ = new Vector3(169.5f, 0f, -198.5f);
        private static readonly Vector3 DefaultFaceTargetXZ = new Vector3(142.0f, 0f, -197.0f);

        static WitchHutScenePlacementEditor()
        {
            EditorApplication.delayCall += AutoPlaceIfNeeded;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += AutoPlaceIfNeeded;
            };
        }

        private static void AutoPlaceIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
                return;

            GameObject existing = GameObject.Find("Witch_Hut");
            if (existing != null && existing.transform.Find(PlacedMarkerName) != null)
                return;

            PlaceWitchHutInternal(active, forceReposition: false);
        }

        [MenuItem("Solo Leveling/Place Witch Hut In Scene")]
        public static void PlaceWitchHutMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[WitchHut] Stop Play Mode before placing Witch_Hut in the scene.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.name != "StarterVillage")
            {
                Debug.LogWarning("[WitchHut] Open StarterVillage.unity first.");
                return;
            }

            PlaceWitchHutInternal(active, forceReposition: true);
        }

        private static void PlaceWitchHutInternal(Scene active, bool forceReposition)
        {
            GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HutAssetPath);
            if (fbxPrefab == null)
            {
                Debug.LogWarning($"[WitchHut] Could not load {HutAssetPath}. Wait for Unity asset import and re-run.");
                return;
            }

            GameObject existing = GameObject.Find("Witch_Hut");
            if (existing != null)
            {
                if (!forceReposition && existing.transform.Find(PlacedMarkerName) != null)
                    return;
                Object.DestroyImmediate(existing);
            }

            Transform parent = null;
            GameObject zoneRoot = GameObject.Find(Zone1StormHillsBuilderEditor.RootName);
            if (zoneRoot != null)
                parent = zoneRoot.transform;

            float groundY = WorldHeightField.GetHeight(DefaultHutXZ.x, DefaultHutXZ.z);
            Vector3 worldPos = new Vector3(DefaultHutXZ.x, groundY - 0.04f, DefaultHutXZ.z);
            Vector3 lookDir = DefaultFaceTargetXZ - worldPos;
            lookDir.y = 0f;

            var hutRoot = new GameObject("Witch_Hut");
            if (parent != null) hutRoot.transform.SetParent(parent, false);
            hutRoot.transform.position = worldPos;
            hutRoot.transform.rotation = lookDir.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.identity;

            var marker = new GameObject(PlacedMarkerName);
            marker.transform.SetParent(hutRoot.transform, false);

            var modelInst = Object.Instantiate(fbxPrefab);
            modelInst.name = "WitchHutModel";
            modelInst.transform.SetParent(hutRoot.transform, false);
            modelInst.transform.localPosition = Vector3.zero;
            // Preserve fbxPrefab.transform.localRotation so WitchHut.AlignModelUprightAndForward rotates cleanly!

            // Grab existing Zone 1 bark & basalt textures for crisp dark-fantasy surface detail
            Material barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Zone1_StormHills/CharredLightningBarkMat.mat");
            Material basaltMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/SoloLeveling/Materials/Zone1_StormHills/StormBasaltSpireMat.mat");
            Texture2D woodTex = barkMat != null ? barkMat.GetTexture("_BaseMap") as Texture2D : null;
            Texture2D stoneTex = basaltMat != null ? basaltMat.GetTexture("_BaseMap") as Texture2D : null;
            Texture2D stoneNrm = basaltMat != null ? basaltMat.GetTexture("_BumpMap") as Texture2D : null;

            var hutComp = hutRoot.AddComponent<WitchHut>();
            hutComp.InitializeInEditor(woodTex, stoneTex, stoneNrm);

            // Persist dark-fantasy URP materials as real .mat assets so Unity saves/reloads cleanly
            PersistWitchMaterialAssets(modelInst.transform, woodTex, stoneTex, stoneNrm);

            // Ensure mobs near West Thunder Ridge don't spawn inside the Witch Hut or yard props
            var spawner = Object.FindFirstObjectByType<ZoneEnemySpawner>();
            if (spawner != null)
            {
                NudgeSpawnSlot(spawner, "Spawn_13_WestThunderRidge_Lv4", worldPos, 11.5f, new Vector2(149.0f, -196.0f), isRabbit: false);
                NudgeSpawnSlot(spawner, "RabbitSpawn_09_WestRidge_Lv4", worldPos, 10.5f, new Vector2(153.5f, -206.5f), isRabbit: true);
                EditorUtility.SetDirty(spawner);
            }

            EditorUtility.SetDirty(hutRoot);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            WitchMiniBossSetupEditor.EnsurePlacedAtWitchHutIfStarterVillage(forceReposition: forceReposition);
            Selection.activeGameObject = hutRoot;
            Debug.Log($"[WitchHut] Placed Witch_Hut (v2 upright + dark URP mats + witch yard decor) at {worldPos}.");
        }

        private static void PersistWitchMaterialAssets(Transform modelRoot, Texture2D woodTex, Texture2D stoneTex, Texture2D stoneNrm)
        {
            const string folder = "Assets/SoloLeveling/Materials/WitchHut";
            if (!AssetDatabase.IsValidFolder("Assets/SoloLeveling/Materials"))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Materials");
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/SoloLeveling/Materials", "WitchHut");

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var assetCache = new System.Collections.Generic.Dictionary<string, Material>();

            foreach (MeshRenderer mr in modelRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string srcName = mats[i] != null ? mats[i].name : mr.gameObject.name;
                    string key = srcName.StartsWith("WitchMat_")
                        ? srcName.Substring("WitchMat_".Length)
                        : WitchHut.GetWitchMaterialKey(srcName, mr.gameObject.name);

                    if (!assetCache.TryGetValue(key, out Material assetMat))
                    {
                        string matPath = $"{folder}/WitchMat_{key}.mat";
                        assetMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (assetMat == null)
                        {
                            assetMat = WitchHut.BuildWitchMaterialInstance(key, urp, woodTex, stoneTex, stoneNrm);
                            AssetDatabase.CreateAsset(assetMat, matPath);
                        }
                        else
                        {
                            Material fresh = WitchHut.BuildWitchMaterialInstance(key, urp, woodTex, stoneTex, stoneNrm);
                            EditorUtility.CopySerialized(fresh, assetMat);
                            Object.DestroyImmediate(fresh);
                            EditorUtility.SetDirty(assetMat);
                        }
                        assetCache[key] = assetMat;
                    }

                    if (mats[i] != assetMat)
                    {
                        mats[i] = assetMat;
                        changed = true;
                    }
                }
                if (changed)
                    mr.sharedMaterials = mats;
            }
            AssetDatabase.SaveAssets();
        }

        private static void NudgeSpawnSlot(ZoneEnemySpawner spawner, string anchorName, Vector3 hutPos, float minClearDist, Vector2 safeXZ, bool isRabbit)
        {
            Transform anchor = spawner.transform.Find(anchorName);
            if (anchor == null) return;

            if (Vector2.Distance(new Vector2(anchor.position.x, anchor.position.z), new Vector2(hutPos.x, hutPos.z)) >= minClearDist)
                return;

            float sy = WorldHeightField.GetHeight(safeXZ.x, safeXZ.y);
            anchor.position = new Vector3(safeXZ.x, sy, safeXZ.y);

            if (!isRabbit)
            {
                for (int i = 0; i < spawner.spawnSlots.Count; i++)
                {
                    if (spawner.spawnSlots[i].spawnAnchor == anchor)
                    {
                        spawner.spawnSlots[i].fallbackWorldPos = anchor.position;
                        break;
                    }
                }
            }
            else if (spawner.rabbitSpawnSlots != null)
            {
                for (int i = 0; i < spawner.rabbitSpawnSlots.Count; i++)
                {
                    if (spawner.rabbitSpawnSlots[i].spawnAnchor == anchor)
                    {
                        spawner.rabbitSpawnSlots[i].fallbackWorldPos = anchor.position;
                        break;
                    }
                }
            }
        }
    }
}
