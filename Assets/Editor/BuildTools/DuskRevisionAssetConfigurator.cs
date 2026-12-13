using System.IO;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    public static class DuskRevisionAssetConfigurator
    {
        private const string MaterialFolder = "Assets/FPSWeaponPack/Models/Materials";
        private const string TextureFolder = "Assets/FPSWeaponPack/Textures";

        public static void ConfigureWeaponMaterials()
        {
            ConfigurePbr("PBR_Gunmetal", "Gunmetal", .68f, .34f);
            ConfigurePbr("PBR_BlackOxide", "BlackOxide", .72f, .28f);
            ConfigurePbr("PBR_Polymer", "Polymer", 0f, .18f);
            ConfigurePbr("MAT_Skin_L", "Skin", 0f, .32f);
            ConfigurePbr("MAT_Skin_R", "Skin", 0f, .32f);
            ConfigurePbr("MAT_Glove_L", "Glove", 0f, .24f);
            ConfigurePbr("MAT_Glove_R", "Glove", 0f, .24f);
            ConfigureSimple("MAT_Accessory_Black", new Color(.025f, .03f, .035f), .15f, .28f);
            ConfigureSimple("MAT_Optic_Glass", new Color(.035f, .09f, .12f), .2f, .9f);
            ConfigureSimple("MAT_Laser_Red", new Color(.55f, .005f, .002f), 0f, .25f, new Color(2f, .005f, .001f));
            AssetDatabase.SaveAssets();
        }

        public static void ConfigureBatch()
        {
            ConfigureWeaponMaterials();
            EditorApplication.Exit(0);
        }

        private static void ConfigurePbr(string materialName, string textureStem, float metallic, float smoothness)
        {
            Material material = LoadMaterial(materialName);
            if (material == null) return;
            SetLit(material, Color.white, metallic, smoothness);
            Texture2D color = LoadTexture(textureStem + "_BaseColor.png", false);
            Texture2D normal = LoadTexture(textureStem + "_Normal.png", true);
            Texture2D orm = LoadTexture(textureStem + "_ORM.png", false, true);
            if (color != null) material.SetTexture("_BaseMap", color);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            if (orm != null)
            {
                material.SetTexture("_OcclusionMap", orm);
                material.SetFloat("_OcclusionStrength", .75f);
            }
            EditorUtility.SetDirty(material);
        }

        private static void ConfigureSimple(string materialName, Color color, float metallic, float smoothness, Color emission = default)
        {
            Material material = LoadMaterial(materialName);
            if (material == null) return;
            SetLit(material, color, metallic, smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(material);
        }

        private static void SetLit(Material material, Color color, float metallic, float smoothness)
        {
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Surface", 0f);
            material.renderQueue = -1;
        }

        private static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        private static Texture2D LoadTexture(string fileName, bool normal, bool linear = false)
        {
            string path = $"{TextureFolder}/{fileName}";
            if (!File.Exists(path)) return null;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                TextureImporterType desired = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != desired) { importer.textureType = desired; changed = true; }
                if (!normal && importer.sRGBTexture == linear) { importer.sRGBTexture = !linear; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}

