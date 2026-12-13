using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    public static class DuskRevisionAssetAudit
    {
        public static void AuditBatch()
        {
            string folder = "Assets/DuskNext/Resources/DuskNextArt";
            foreach (string file in Directory.GetFiles(folder, "*.fbx").OrderBy(path => path))
            {
                string path = file.Replace('\\', '/');
                foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                {
                    Debug.Log($"DUSK_REVISION_ASSET {Path.GetFileName(path)} mesh={mesh.name} size={mesh.bounds.size} vertices={mesh.vertexCount} triangles={mesh.triangles.Length / 3} submeshes={mesh.subMeshCount}");
                    for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                    {
                        Debug.Log($"DUSK_REVISION_SUBMESH {Path.GetFileName(path)} index={subMesh} triangles={mesh.GetTriangles(subMesh).Length / 3}");
                    }
                    if (DuskFeatures.World.DuskApprovedAssetLibrary.TryLoad(path.Replace("Assets/DuskNext/Resources/", "").Replace(".fbx", ""), out var approved))
                    {
                        Debug.Log($"DUSK_REVISION_TRANSFORM {Path.GetFileName(path)} size={approved.Size} baseY={approved.BaseOffsetY} determinant={approved.SourceToAsset.determinant} matrix={approved.SourceToAsset}");
                    }
                }
            }
            EditorApplication.Exit(0);
        }
    }
}


