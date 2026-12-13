using Debug = UnityEngine.Debug;
using System.Linq;
using DuskInfrastructure.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DuskEditor.Debug
{
    /// <summary>Installs the sun-shaft renderer feature into the recovered PC renderer.</summary>
    public static class DuskSunShaftsInstaller
    {
        private const string RendererPath = "Assets/MonoBehaviour/PC_Renderer.asset";

        [MenuItem("Tools/Project Dusk/Install Volumetric Sun Shafts")]
        public static void Install()
        {
            ScriptableRendererData rendererData =
                AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            if (rendererData == null)
            {
                throw new System.InvalidOperationException(
                    "Could not load the Project Dusk renderer at " + RendererPath);
            }

            DuskSunShaftsFeature existing = rendererData.rendererFeatures
                .OfType<DuskSunShaftsFeature>()
                .FirstOrDefault();
            if (existing != null)
            {
                EditorUtility.SetDirty(existing);
                EditorUtility.SetDirty(rendererData);
                AssetDatabase.SaveAssets();
                UnityEngine.Debug.Log("[Dusk Sun Shafts] Feature was already installed; asset refreshed.");
                return;
            }

            DuskSunShaftsFeature feature =
                ScriptableObject.CreateInstance<DuskSunShaftsFeature>();
            feature.name = "Dusk Volumetric Sun Shafts";
            AssetDatabase.AddObjectToAsset(feature, rendererData);
            rendererData.rendererFeatures.Add(feature);

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(RendererPath, ImportAssetOptions.ForceUpdate);
            UnityEngine.Debug.Log("[Dusk Sun Shafts] Installed into " + RendererPath);
        }
    }
}



