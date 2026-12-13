using Debug = UnityEngine.Debug;
using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using DuskInfrastructure.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DuskEditor.Debug
{
    /// <summary>Repairs recovered TMP font atlases and the recovered URP renderer data.</summary>
    public static class DuskRecoveryAssetRepair
    {
        private const string RendererPath = "Assets/MonoBehaviour/PC_Renderer.asset";
        private const string SsaoPath = "Assets/MonoBehaviour/ScreenSpaceAmbientOcclusion.asset";
        private const string DecalPath = "Assets/MonoBehaviour/DecalRendererFeature.asset";
        private const string ShaderPath = "Assets/DuskVisuals/DuskVolumetricSunShafts.shader";
        private const string MaterialPath = "Assets/DuskVisuals/DuskVolumetricSunShafts.mat";
        private const string FontRoot = "Assets/Resources/fonts & materials/";
        private const string CharacterSet =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÇĞİÖŞÜçğıöşüÂâÎîÛû€₺";

        private sealed class FontRepair
        {
            public string AssetPath;
            public string SourceFontPath;
            public string MaterialPrefix;
            public string MaterialName;
            public int Width;
            public int Height;
        }

        private static readonly FontRepair[] BrokenDynamicFonts =
        {
            new FontRepair { AssetPath = FontRoot + "Anton SDF.asset", SourceFontPath = "Assets/Font/Anton.ttf", MaterialPrefix = "Anton SDF", Width = 1024, Height = 1024 },
            new FontRepair { AssetPath = FontRoot + "Bangers SDF.asset", SourceFontPath = "Assets/Font/Bangers.ttf", MaterialPrefix = "Bangers SDF", Width = 1024, Height = 1024 },
            new FontRepair { AssetPath = FontRoot + "Electronic Highway Sign SDF.asset", SourceFontPath = "Assets/Font/Electronic Highway Sign.ttf", MaterialPrefix = "Electronic Highway Sign SDF", Width = 1024, Height = 1024 },
            new FontRepair { AssetPath = FontRoot + "LiberationSans SDF - Fallback.asset", SourceFontPath = "Assets/Font/LiberationSans.ttf", MaterialName = "LiberationSans SDF Material.mat", Width = 512, Height = 512 },
            new FontRepair { AssetPath = FontRoot + "Oswald Bold SDF.asset", SourceFontPath = "Assets/Font/Oswald-Bold.ttf", MaterialPrefix = "Oswald Bold SDF", Width = 1024, Height = 1024 },
            new FontRepair { AssetPath = FontRoot + "Roboto-Bold SDF.asset", SourceFontPath = "Assets/Font/Roboto-Bold.ttf", MaterialPrefix = "Roboto-Bold SDF", Width = 1024, Height = 1024 }
        };

        [MenuItem("Tools/Project Dusk/Repair Recovered Assets")]
        public static void RepairAll()
        {
            int repairedFonts = RepairDynamicFonts();
            bool rendererRepaired = RepairRendererFeatures();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("[Dusk Asset Repair] fonts=" + repairedFonts + " renderer=" + rendererRepaired);
        }

        public static void ValidateAll()
        {
            List<string> report = new List<string>();
            int validFonts = 0;
            foreach (FontRepair repair in BrokenDynamicFonts)
            {
                TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(repair.AssetPath);
                if (fontAsset == null)
                {
                    report.Add("font INVALID missing=" + repair.AssetPath);
                    continue;
                }

                Texture2D[] atlases = fontAsset.atlasTextures;
                int atlasCount = atlases != null ? atlases.Length : 0;
                bool atlasValid = atlasCount > 0 && atlases[0] != null;
                int glyphCount = fontAsset.glyphTable != null ? fontAsset.glyphTable.Count : 0;
                int characterCount = fontAsset.characterTable != null ? fontAsset.characterTable.Count : 0;
                Material fontMaterial = fontAsset.material;
                bool materialValid = fontMaterial != null && fontMaterial.HasProperty("_MainTex")
                    && fontMaterial.GetTexture("_MainTex") != null;
                bool valid = atlasValid && glyphCount > 0 && characterCount > 0 && materialValid;
                if (valid) validFonts++;

                report.Add("font " + (valid ? "VALID" : "INVALID")
                    + " name=" + fontAsset.name
                    + " atlases=" + atlasCount
                    + " glyphs=" + glyphCount
                    + " characters=" + characterCount
                    + " material=" + (materialValid ? "VALID" : "INVALID"));
            }

            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            FieldInfo featuresField = typeof(ScriptableRendererData).GetField("m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.Instance | BindingFlags.NonPublic);
            int featureCount = 0;
            int mapCount = 0;
            bool mapValid = false;
            if (rendererData != null && featuresField != null && mapField != null)
            {
                var features = (List<ScriptableRendererFeature>)featuresField.GetValue(rendererData);
                var map = (List<long>)mapField.GetValue(rendererData);
                featureCount = features != null ? features.Count : 0;
                mapCount = map != null ? map.Count : 0;
                mapValid = featureCount == 3 && mapCount == featureCount;
                if (mapValid)
                {
                    for (int i = 0; i < features.Count; i++)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(features[i], out string _, out long localId);
                        if (map[i] != localId)
                        {
                            mapValid = false;
                            break;
                        }
                    }
                }

                report.Add("renderer " + (mapValid ? "VALID" : "INVALID")
                    + " features=" + featureCount + " mapEntries=" + mapCount
                    + " sunShafts=" + (features != null && features.Exists(feature => feature is DuskSunShaftsFeature)));
            }
            else
            {
                report.Add("renderer INVALID missing=" + RendererPath);
            }

            report.Insert(0, "valid_fonts=" + validFonts + "/" + BrokenDynamicFonts.Length);
            report.Insert(1, "renderer_map_valid=" + mapValid);
            UnityEngine.Debug.Log("[Dusk Asset Validation] " + string.Join(" | ", report));
        }

        private static int RepairDynamicFonts()
        {
            int repaired = 0;
            foreach (FontRepair repair in BrokenDynamicFonts)
            {
                TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(repair.AssetPath);
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(repair.SourceFontPath);
                if (fontAsset == null || sourceFont == null)
                {
                    UnityEngine.Debug.LogError("[Dusk Asset Repair] Missing font or source: " + repair.AssetPath);
                    continue;
                }

                foreach (UnityEngine.Object subAsset in AssetDatabase.LoadAllAssetsAtPath(repair.AssetPath))
                {
                    if (subAsset is Texture2D) UnityEngine.Object.DestroyImmediate(subAsset, true);
                }

                Texture2D atlas = new Texture2D(repair.Width, repair.Height, TextureFormat.Alpha8, false);
                atlas.name = fontAsset.name + " Atlas";
                atlas.wrapMode = TextureWrapMode.Clamp;
                atlas.filterMode = FilterMode.Bilinear;
                atlas.Apply(false, false);
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);

                SerializedObject fontSerialized = new SerializedObject(fontAsset);
                SetObjectReference(fontSerialized, "m_SourceFontFile", sourceFont);
                SetObjectReference(fontSerialized, "m_SourceFontFile_EditorRef", sourceFont);
                SetString(fontSerialized, "m_SourceFontFileGUID", AssetDatabase.AssetPathToGUID(repair.SourceFontPath));
                SetInteger(fontSerialized, "m_AtlasPopulationMode", 1);
                SetInteger(fontSerialized, "m_AtlasTextureIndex", 0);
                SetInteger(fontSerialized, "m_AtlasWidth", repair.Width);
                SetInteger(fontSerialized, "m_AtlasHeight", repair.Height);
                SetBoolean(fontSerialized, "m_ClearDynamicDataOnBuild", false);

                SerializedProperty atlases = fontSerialized.FindProperty("m_AtlasTextures");
                if (atlases != null)
                {
                    atlases.arraySize = 1;
                    atlases.GetArrayElementAtIndex(0).objectReferenceValue = atlas;
                }
                ClearArray(fontSerialized, "m_GlyphTable");
                ClearArray(fontSerialized, "m_CharacterTable");
                ClearArray(fontSerialized, "m_UsedGlyphRects");
                fontSerialized.ApplyModifiedPropertiesWithoutUndo();

                UpdateFontMaterials(repair, atlas);
                EditorUtility.SetDirty(fontAsset);

                bool added = fontAsset.TryAddCharacters(CharacterSet, out string missingCharacters, true);
                if (!added && !string.IsNullOrEmpty(missingCharacters))
                {
                    UnityEngine.Debug.LogWarning("[Dusk Asset Repair] Missing glyphs in " + fontAsset.name + ": " + missingCharacters);
                }

                EditorUtility.SetDirty(fontAsset);
                repaired++;
            }
            return repaired;
        }

        private static void UpdateFontMaterials(FontRepair repair, Texture2D atlas)
        {
            foreach (string materialGuid in AssetDatabase.FindAssets("t:Material", new[] { FontRoot }))
            {
                string materialPath = AssetDatabase.GUIDToAssetPath(materialGuid);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null) continue;
                bool matches = repair.MaterialName != null
                    ? string.Equals(material.name, repair.MaterialName, StringComparison.OrdinalIgnoreCase)
                    : material.name.StartsWith(repair.MaterialPrefix, StringComparison.OrdinalIgnoreCase);
                if (!matches) continue;

                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", atlas);
                if (material.HasProperty("_FaceTex")) material.SetTexture("_FaceTex", atlas);
                EditorUtility.SetDirty(material);
            }
        }

        private static bool RepairRendererFeatures()
        {
            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            ScriptableRendererFeature ssao = AssetDatabase.LoadAssetAtPath<ScriptableRendererFeature>(SsaoPath);
            ScriptableRendererFeature decal = AssetDatabase.LoadAssetAtPath<ScriptableRendererFeature>(DecalPath);
            if (rendererData == null || ssao == null || decal == null)
            {
                UnityEngine.Debug.LogError("[Dusk Asset Repair] Renderer, SSAO, or Decal asset is missing.");
                return false;
            }

            foreach (UnityEngine.Object subAsset in AssetDatabase.LoadAllAssetsAtPath(RendererPath))
            {
                if (subAsset is DuskSunShaftsFeature) UnityEngine.Object.DestroyImmediate(subAsset, true);
            }

            DuskSunShaftsFeature sunShafts = ScriptableObject.CreateInstance<DuskSunShaftsFeature>();
            sunShafts.name = "Dusk Volumetric Sun Shafts";
            sunShafts.SetActive(true);
            sunShafts.SetMaterial(EnsureSunShaftMaterial());
            AssetDatabase.AddObjectToAsset(sunShafts, rendererData);

            FieldInfo featuresField = typeof(ScriptableRendererData).GetField("m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap", BindingFlags.Instance | BindingFlags.NonPublic);
            if (featuresField == null || mapField == null)
            {
                UnityEngine.Debug.LogError("[Dusk Asset Repair] URP renderer feature fields were not found.");
                return false;
            }

            var features = (List<ScriptableRendererFeature>)featuresField.GetValue(rendererData);
            features.Clear();
            features.Add(ssao);
            features.Add(decal);
            features.Add(sunShafts);

            var map = (List<long>)mapField.GetValue(rendererData);
            map.Clear();
            foreach (ScriptableRendererFeature feature in features)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                map.Add(localId);
            }

            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(decal);
            EditorUtility.SetDirty(sunShafts);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(RendererPath, ImportAssetOptions.ForceUpdate);
            return true;
        }

        private static Material EnsureSunShaftMaterial()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null && shader != null)
            {
                material = new Material(shader) { name = "Dusk Volumetric Sun Shafts" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            if (material != null && shader != null && material.shader != shader) material.shader = shader;
            return material;
        }

        private static void SetObjectReference(SerializedObject serialized, string name, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.objectReferenceValue = value;
        }

        private static void SetString(SerializedObject serialized, string name, string value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.stringValue = value;
        }

        private static void SetInteger(SerializedObject serialized, string name, int value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.intValue = value;
        }

        private static void SetBoolean(SerializedObject serialized, string name, bool value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.boolValue = value;
        }

        private static void ClearArray(SerializedObject serialized, string name)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null) property.arraySize = 0;
        }
    }
}

