using UnityEditor;
using UnityEngine;

namespace FPSWeaponPack.Editor
{
    public static class WeaponPackBatchRunner
    {
        public static void Run()
        {
            try
            {
                WeaponPackImporter.ImportGeneratedAssets();
                WeaponPackReleaseBuilder.BuildReleaseAssets();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("WEAPON_PACK_BATCH_SUCCESS");
                EditorApplication.Exit(0);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("WEAPON_PACK_BATCH_FAILURE: " + ex);
                EditorApplication.Exit(1);
            }
        }
    }
}
