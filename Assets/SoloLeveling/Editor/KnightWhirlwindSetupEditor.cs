using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoloLeveling.Editor
{
    /// <summary>
    /// Ensures Knight_Whirlwind_Q.fbx exported from Blender imports cleanly as a Generic
    /// non-looping animation clip ("Knight_Whirlwind_Q", frames 0..42).
    /// </summary>
    [InitializeOnLoad]
    public static class KnightWhirlwindSetupEditor
    {
        public const string WhirlwindFbxPath = "Assets/SoloLeveling/Models/Exports/Knight_Whirlwind_Q.fbx";

        static KnightWhirlwindSetupEditor()
        {
            EditorApplication.delayCall += ConfigureIfNeeded;
        }

        [MenuItem("Solo Leveling/Setup Knight Whirlwind FBX Clip")]
        public static void ConfigureIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (!File.Exists(WhirlwindFbxPath)) return;

            var importer = AssetImporter.GetAtPath(WhirlwindFbxPath) as ModelImporter;
            if (importer == null) return;

            var clips = importer.clipAnimations;
            bool alreadyConfigured = clips != null && clips.Length == 1
                && clips[0].name == "Knight_Whirlwind_Q"
                && Mathf.Approximately(clips[0].lastFrame, 72f)
                && !clips[0].loopTime
                && importer.animationType == ModelImporterAnimationType.Generic;

            if (alreadyConfigured) return;

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            var clip = new ModelImporterClipAnimation
            {
                name = "Knight_Whirlwind_Q",
                takeName = "Knight_Whirlwind_Q",
                firstFrame = 0f,
                lastFrame = 72f,
                loopTime = false,
                wrapMode = WrapMode.Once,
            };
            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();
            Debug.Log("[KnightWhirlwindSetupEditor] Configured Blender FBX clip 'Knight_Whirlwind_Q'!");
        }
    }
}
