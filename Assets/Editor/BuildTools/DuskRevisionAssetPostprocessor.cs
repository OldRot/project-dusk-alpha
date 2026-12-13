using System.IO;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    public sealed class DuskRevisionAssetPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (!assetPath.Replace('\\', '/').StartsWith("Assets/DuskNext/Resources/DuskNextArt/") ||
                (!name.StartsWith("DuskNextApproved_") && name != "DuskNextApprovedTree" && name != "DuskNextApprovedPine")) return;
            var importer = (ModelImporter)assetImporter;
            importer.bakeAxisConversion = true;
            importer.globalScale = 1f;
            importer.useFileScale = true;
        }
    }
}

