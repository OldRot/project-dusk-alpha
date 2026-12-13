using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    /// <summary>Keeps approved source meshes readable so runtime chunk combination can split submeshes.</summary>
    public sealed class DuskNextReadableModelImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("DuskNextApproved")) return;
            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null || importer.isReadable) return;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }
}

