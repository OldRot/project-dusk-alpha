using System.Text;
using UnityEditor;
using UnityEngine;

namespace DuskEditor.BuildTools
{
    /// <summary>Batch-mode diagnostic: logs vertex-stream stats for the approved tree meshes.</summary>
    public static class DuskMeshAudit
    {
        [MenuItem("Tools/Project Dusk/Audit Tree Meshes")]
        public static void AuditTrees()
        {
            var report = new StringBuilder("[DuskMeshAudit] ---- begin ----\n");
            Audit(report, "DuskNextArt/DuskNextApprovedTree");
            Audit(report, "DuskNextArt/DuskNextApprovedPine");
            report.Append("[DuskMeshAudit] ---- end ----");
            Debug.Log(report.ToString());
        }

        private static void Audit(StringBuilder report, string path)
        {
            GameObject root = Resources.Load<GameObject>(path);
            report.Append($"[DuskMeshAudit] {path} -> {(root == null ? "MISSING" : root.name)}\n");
            if (root == null) return;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                report.Append($"  mesh '{mesh.name}' verts={mesh.vertexCount} subMeshes={mesh.subMeshCount} " +
                              $"colors={mesh.colors.Length} colors32={mesh.colors32.Length} uvs={mesh.uv.Length}\n");
                Color[] colors = mesh.colors;
                if (colors.Length > 0)
                {
                    Color min = colors[0], max = colors[0], sum = Color.black;
                    foreach (Color color in colors)
                    {
                        min = new Color(Mathf.Min(min.r, color.r), Mathf.Min(min.g, color.g),
                            Mathf.Min(min.b, color.b), Mathf.Min(min.a, color.a));
                        max = new Color(Mathf.Max(max.r, color.r), Mathf.Max(max.g, color.g),
                            Mathf.Max(max.b, color.b), Mathf.Max(max.a, color.a));
                        sum += color;
                    }
                    Color mean = sum / colors.Length;
                    report.Append($"    colors min={min} max={max} mean={mean}\n");
                }
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null && renderer.sharedMaterials != null)
                    for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                    {
                        Material m = renderer.sharedMaterials[i];
                        report.Append($"    material[{i}]={(m == null ? "null" : m.name)}" +
                                      (m != null ? $" shader={m.shader.name}" : string.Empty) + "\n");
                    }
            }
        }
    }
}
