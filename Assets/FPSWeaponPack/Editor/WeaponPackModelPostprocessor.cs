using UnityEditor;
using UnityEngine;

namespace FPSWeaponPack.Editor
{
    /// <summary>Applies Unity 6-safe model settings before the first FBX import.</summary>
    public sealed class WeaponPackModelPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/FPSWeaponPack/Models/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importCameras = false;
            importer.importLights = false;
        }
    }
}
