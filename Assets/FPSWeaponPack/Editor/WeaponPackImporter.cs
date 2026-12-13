using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FPSWeaponPack.Editor
{
    public static class WeaponPackImporter
    {
        [MenuItem("FPS Weapon Pack/Import Generated Assets")]
        public static void ImportGeneratedAssets()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string exports = Path.Combine(project, "..", "02_Exports");
            string textures = Path.Combine(project, "..", "01_Source", "Textures");
            // The project lives in FPS_Weapon_Pack/03_UnityProject; one parent is the pack root.
            exports = Path.GetFullPath(exports); textures = Path.GetFullPath(textures);
            CopyToAssets(Path.Combine(exports, "FBX", "Hero_SCART_Pro.fbx"), "Assets/FPSWeaponPack/Models/Hero_SCART_Pro.fbx");
            CopyToAssets(Path.Combine(exports, "FBX", "Hero_SCART_Accessories.fbx"), "Assets/FPSWeaponPack/Models/Hero_SCART_Accessories.fbx");
            CopyToAssets(Path.Combine(exports, "FBX", "FPS_Hand_R.fbx"), "Assets/FPSWeaponPack/Models/FPS_Hand_R.fbx");
            CopyToAssets(Path.Combine(exports, "FBX", "FPS_Hand_L.fbx"), "Assets/FPSWeaponPack/Models/FPS_Hand_L.fbx");
            CopyExpandedModels(exports);
            CopyFolder(textures, "Assets/FPSWeaponPack/Textures");
            AssetDatabase.Refresh();
            ConfigureModels();
        }

        [MenuItem("FPS Weapon Pack/Create Verification Scene")]
        public static void CreateVerificationScene()
        {
            string modelPath="Assets/FPSWeaponPack/Models/Hero_SCART_Pro.fbx";
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if(model==null){ Debug.LogError("Import generated assets before creating the verification scene."); return; }
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(!scene.IsValid()) scene=UnityEngine.SceneManagement.SceneManager.CreateScene("FPS_Weapon_Verification");
            var root=new GameObject("FPS_Weapon_Verification"); root.transform.position=new Vector3(0,1.25f,0);
            var instance=UnityEngine.Object.Instantiate(model,root.transform); instance.name="Hero_SCART_Pro";
            instance.transform.localPosition=Vector3.zero; instance.transform.localRotation=Quaternion.identity;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name="Verification_Floor"; floor.transform.localScale=new Vector3(3,3,3);
            var camera=new GameObject("Main Camera"); camera.tag="MainCamera"; camera.transform.position=new Vector3(0.95f,-1.05f,1.67f); camera.transform.LookAt(new Vector3(0f,1.25f,1.28f)); camera.AddComponent<Camera>(); camera.GetComponent<Camera>().fieldOfView=48f;
            var light=new GameObject("Key Light"); light.transform.rotation=Quaternion.Euler(48f,-35f,0f); var l=light.AddComponent<Light>(); l.type=LightType.Directional; l.intensity=1.25f; l.color=new Color(.92f,.96f,1f);
            var fill=new GameObject("Fill Light"); fill.transform.rotation=Quaternion.Euler(25f,145f,0f); var f=fill.AddComponent<Light>(); f.type=LightType.Directional; f.intensity=.45f; f.color=new Color(1f,.88f,.75f);
            var driver=instance.AddComponent<FPSWeaponPack.WeaponRigDriver>();
            var input=instance.AddComponent<FPSWeaponPack.WeaponInputSource>();
            System.IO.Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"..","05_QA","Screenshots"));
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene,Path.Combine(Directory.GetParent(Application.dataPath).FullName,"..","05_QA","Weapon_Verification.unity"));
            AssetDatabase.SaveAssets();
        }

        private static void CopyExpandedModels(string exports)
        {
            string fbxRoot = Path.Combine(exports, "FBX");
            if (!Directory.Exists(fbxRoot)) return;
            var categories = new Dictionary<string, string[]>
            {
                { "Weapons", new[] { "WPN_" } },
                { "Attachments", new[] { "ATT_" } },
                { "Buildings", new[] { "BLD_" } },
                { "Props", new[] { "PRP_" } },
                { "Characters", new[] { "CHR_" } },
                { "Hands", new[] { "HAND_Operator", "HAND_Heavy" } },
                { "Vehicles", new[] { "VEH_" } }
            };
            foreach (var category in categories)
            {
                string destination = "Assets/FPSWeaponPack/Models/" + category.Key;
                Directory.CreateDirectory(destination);
                foreach (string source in Directory.GetFiles(fbxRoot, "*.fbx"))
                {
                    string name = Path.GetFileName(source);
                    if (name.StartsWith("BLD_APOC_", StringComparison.Ordinal)) continue;
                    if (!category.Value.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))) continue;
                    File.Copy(source, Path.Combine(destination, name), true);
                }
            }
            // Apocalyptic buildings use their own subfolder while retaining the
            // BLD_APOC_ prefix used by the release manifest and tooling.
            string buildingDestination = "Assets/FPSWeaponPack/Models/Buildings/Apocalyptic";
            Directory.CreateDirectory(buildingDestination);
            foreach (string source in Directory.GetFiles(fbxRoot, "BLD_APOC_*.fbx"))
                File.Copy(source, Path.Combine(buildingDestination, Path.GetFileName(source)), true);
        }

        private static void CopyToAssets(string source, string destination)
        {
            if (!File.Exists(source)) { Debug.LogWarning($"Missing export: {source}"); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source, destination, true);
        }

        private static void CopyFolder(string source, string destination)
        {
            if (!Directory.Exists(source)) return;
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar);
                string target = Path.Combine(destination, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file, target, true);
            }
        }

        private static void ConfigureModels()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[]{"Assets/FPSWeaponPack/Models"}))
            {
                var importer=(ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.importBlendShapes=true; importer.importCameras=false; importer.importLights=false;
                bool building = Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)).StartsWith("BLD_APOC_", StringComparison.Ordinal);
                importer.importAnimation=!building;
                importer.animationType=ModelImporterAnimationType.Generic;
                importer.globalScale=1f; importer.useFileScale=true; importer.bakeAxisConversion=true;
                importer.meshCompression=ModelImporterMeshCompression.Medium;
                importer.optimizeMeshPolygons=true; importer.optimizeMeshVertices=true;
                importer.weldVertices=true;
                importer.addCollider=false;
                importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation=ModelImporterMaterialLocation.InPrefab;
                importer.SaveAndReimport();
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[]{"Assets/FPSWeaponPack/Textures"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid); var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                bool data=path.Contains("_ORM")||path.Contains("_Normal")||path.Contains("_Height");
                importer.textureType=data?TextureImporterType.Default:TextureImporterType.Default;
                importer.sRGBTexture=!data; importer.mipmapEnabled=true; importer.maxTextureSize=4096;
                importer.textureCompression=TextureImporterCompression.CompressedHQ; importer.SaveAndReimport();
            }
        }
    }
}
