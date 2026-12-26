using System.IO;
using SoloLeveling.Core;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    [InitializeOnLoad]
    public static class GameBalanceConfigEditorMenu
    {
        private const string FolderRoot = "Assets/SoloLeveling/Resources";
        private const string BalanceFolder = "Assets/SoloLeveling/Resources/Balance";
        private const string AssetPath = "Assets/SoloLeveling/Resources/Balance/DefaultGameBalanceConfig.asset";

        static GameBalanceConfigEditorMenu()
        {
            EditorApplication.delayCall += EnsureAssetExistsSilent;
        }

        private static void EnsureAssetExistsSilent()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (File.Exists(AssetPath) || AssetDatabase.LoadAssetAtPath<GameBalanceConfig>(AssetPath) != null)
                return;
            CreateOrLoadConfigAsset();
        }

        [MenuItem("Solo Leveling/Balance/Select Game Balance Config", priority = 1)]
        public static void SelectBalanceConfig()
        {
            GameBalanceConfig asset = CreateOrLoadConfigAsset();
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        public static GameBalanceConfig CreateOrLoadConfigAsset()
        {
            GameBalanceConfig existing = AssetDatabase.LoadAssetAtPath<GameBalanceConfig>(AssetPath);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(FolderRoot))
                AssetDatabase.CreateFolder("Assets/SoloLeveling", "Resources");
            if (!AssetDatabase.IsValidFolder(BalanceFolder))
                AssetDatabase.CreateFolder(FolderRoot, "Balance");

            var created = ScriptableObject.CreateInstance<GameBalanceConfig>();
            AssetDatabase.CreateAsset(created, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GameBalanceConfig] Created centralized balance config at '{AssetPath}'.");
            return created;
        }
    }
}
