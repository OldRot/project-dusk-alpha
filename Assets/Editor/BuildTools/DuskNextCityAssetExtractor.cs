using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    /// <summary>Extracts visual-only meshes from legacy prefabs for the authored spawn city.</summary>
    public static class DuskNextCityAssetExtractor
    {
        private const string OutputFolder = "Assets/DuskNext/Resources/DuskCityAssets";

        [MenuItem("Tools/Project Dusk/Extract Spawn City Visuals")]
        public static void ExtractVisuals()
        {
            EnsureFolder(OutputFolder);
            Extract("Assets/GameObject/ArabaModel.prefab", "AbandonedCar");
            Extract("Assets/GameObject/Araba.prefab", "DerelictCar");
            Extract("Assets/GameObject/BicycleModel.prefab", "AbandonedBicycle");
            Extract("Assets/GameObject/Scooter.prefab", "AbandonedScooter");
            Extract("Assets/GameObject/Fener.prefab", "Flashlight");
            Extract("Assets/GameObject/gaz maskesi.prefab", "GasMask");
            Extract("Assets/GameObject/Radyasyon Kıyafeti.prefab", "RadiationSuit");
            Extract("Assets/GameObject/Tahta Zırh.prefab", "WoodenArmor");
            Extract("Assets/GameObject/Metal Zırh.prefab", "MetalArmor");
            Extract("Assets/GameObject/Titanyum Zırh.prefab", "TitaniumArmor");
            Extract("Assets/GameObject/Kol Saati.prefab", "Wristwatch");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void ExtractVisualsBatch() => ExtractVisuals();

        private static void Extract(string prefabPath, string assetName)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (source == null) { Debug.LogWarning("[DuskNext] Missing city visual source: " + prefabPath); return; }
            GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
            try
            {
                instance.name = assetName + " Source";
                Bounds bounds = CalculateBounds(instance);
                Vector3 pivot = bounds.center;
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                AppendHierarchy(instance, instance.transform, pivot, vertices, normals, uv, triangles);
                // Material references cannot be stored on a standalone Mesh asset; the runtime applies a city material.
                if (vertices.Count == 0) { Debug.LogWarning("[DuskNext] No mesh found in " + prefabPath); return; }

                var mesh = new Mesh { name = assetName };
                mesh.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string path = OutputFolder + "/" + assetName + ".asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                Debug.Log("[DuskNext] Extracted city visual: " + path + " vertices=" + vertices.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void AppendHierarchy(GameObject root, Transform current, Vector3 pivot,
            List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, List<int> triangles)
        {
            MeshFilter filter = current.GetComponent<MeshFilter>();
            MeshRenderer renderer = current.GetComponent<MeshRenderer>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh != null && renderer != null)
            {
                Matrix4x4 transform = root.transform.worldToLocalMatrix * current.localToWorldMatrix;
                Vector3[] meshVertices = mesh.vertices;
                Vector3[] meshNormals = mesh.normals;
                Vector2[] meshUv = mesh.uv;
                int start = vertices.Count;
                for (int i = 0; i < meshVertices.Length; i++)
                {
                    vertices.Add(transform.MultiplyPoint3x4(meshVertices[i]) - pivot);
                    Vector3 normal = meshNormals.Length == meshVertices.Length ? meshNormals[i] : Vector3.up;
                    normals.Add(transform.MultiplyVector(normal).normalized);
                    uv.Add(meshUv.Length == meshVertices.Length ? meshUv[i] : Vector2.zero);
                }
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    int[] indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i++) triangles.Add(start + indices[i]);
                }
            }
            for (int i = 0; i < current.childCount; i++)
                AppendHierarchy(root, current.GetChild(i), pivot, vertices, normals, uv, triangles);
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            bool initialized = false;
            Bounds bounds = default;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                MeshFilter filter = transforms[i].GetComponent<MeshFilter>();
                Mesh mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null || mesh.vertexCount == 0) continue;
                Matrix4x4 matrix = root.transform.worldToLocalMatrix * transforms[i].localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                for (int v = 0; v < vertices.Length; v++)
                {
                    Vector3 point = matrix.MultiplyPoint3x4(vertices[v]);
                    if (!initialized) { bounds = new Bounds(point, Vector3.zero); initialized = true; }
                    else bounds.Encapsulate(point);
                }
            }
            return initialized ? bounds : new Bounds(Vector3.zero, Vector3.one);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }
    }
}

