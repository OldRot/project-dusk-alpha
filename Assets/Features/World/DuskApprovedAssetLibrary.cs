using System;
using System.Collections.Generic;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Loads approved Blender-authored meshes and combines instances per chunk.</summary>
    public static class DuskApprovedAssetLibrary
    {
        public const string TreeResourcePath = "DuskNextArt/DuskNextApprovedTree";
        public const string PineResourcePath = "DuskNextArt/DuskNextApprovedPine";
        public const string BuildingResourcePath = "DuskNextArt/DuskNextApproved_ev_tahta_koy";
        public static readonly string[] VillageBuildingResourcePaths =
        {
            BuildingResourcePath,
            "DuskNextArt/DuskNextApproved_uzun_ahir",
            "DuskNextArt/DuskNextApproved_depo_ambarcilar",
            "DuskNextArt/DuskNextApproved_demirci",
            "DuskNextArt/DuskNextApproved_marangoz",
            "DuskNextArt/DuskNextApproved_dokuma_evi"
        };

        public sealed class ApprovedMesh
        {
            public Mesh SourceMesh { get; internal set; }
            public Material[] Materials { get; internal set; }
            public Vector3 Size { get; internal set; }
            public Matrix4x4 SourceToAsset { get; internal set; }
            public float BaseOffsetY { get; internal set; }
            // Vertex correction: rotates mesh vertices so Y is up (fixes sideways Blender exports)
            internal Matrix4x4 VertexCorrection { get; set; } = Matrix4x4.identity;
            internal List<Mesh> SourceParts { get; } = new List<Mesh>();
            public bool IsValid => SourceMesh != null && SourceMesh.vertexCount > 0;
        }

        public static bool TryLoadTree(out ApprovedMesh asset) => TryLoad(TreeResourcePath, out asset);
        public static bool TryLoadPine(out ApprovedMesh asset) => TryLoad(PineResourcePath, out asset);
        public static bool TryLoadBuilding(out ApprovedMesh asset) => TryLoad(BuildingResourcePath, out asset);

        /// <summary>Combines all instances into one renderer per source material.</summary>
        public static List<Mesh> BuildCombinedMeshes(ApprovedMesh asset, IReadOnlyList<Matrix4x4> instances, string name)
        {
            var result = new List<Mesh>();
            if (asset == null || !asset.IsValid || instances == null || instances.Count == 0) return result;
            int subMeshCount = asset.SourceMesh.subMeshCount;
            EnsureSourceParts(asset);
            for (int subMesh = 0; subMesh < subMeshCount; subMesh++)
            {
                Mesh sourcePart = asset.SourceParts[subMesh];
                if (sourcePart == null || sourcePart.vertexCount == 0) continue;
                var combine = new CombineInstance[instances.Count];
                for (int i = 0; i < instances.Count; i++)
                {
                    Matrix4x4 placement = instances[i] *
                                         Matrix4x4.Translate(new Vector3(0f, -asset.BaseOffsetY, 0f)) *
                                         asset.SourceToAsset;
                    combine[i] = new CombineInstance { mesh = sourcePart, transform = placement };
                }
                Mesh combined = new Mesh { name = $"{name} Material {subMesh}" };
                combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                combined.CombineMeshes(combine, true, true);
                combined.RecalculateBounds();
                result.Add(combined);
            }
            return result;
        }

        public static Mesh BuildCombinedMesh(ApprovedMesh asset, IReadOnlyList<Matrix4x4> instances, string name)
        {
            List<Mesh> meshes = BuildCombinedMeshes(asset, instances, name);
            if (meshes.Count == 0) return null;
            if (meshes.Count == 1) return meshes[0];
            var combine = new CombineInstance[meshes.Count];
            for (int i = 0; i < meshes.Count; i++)
                combine[i] = new CombineInstance { mesh = meshes[i], transform = Matrix4x4.identity };
            Mesh result = new Mesh { name = name };
            result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            result.CombineMeshes(combine, true, true);
            result.RecalculateBounds();
            foreach (Mesh mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            return result;
        }

        public static int CreateRenderers(Transform parent, ApprovedMesh asset, IReadOnlyList<Matrix4x4> instances, string name,
            IReadOnlyList<Material> materialOverrides = null)
        {
            if (parent == null) return 0;
            List<Mesh> meshes = BuildCombinedMeshes(asset, instances, name);
            int created = 0;
            for (int i = 0; i < meshes.Count; i++)
            {
                var go = new GameObject($"{name} Material {i}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var renderer = go.AddComponent<MeshRenderer>();
                if (materialOverrides != null && i < materialOverrides.Count && materialOverrides[i] != null)
                    renderer.sharedMaterial = materialOverrides[i];
                else if (asset.Materials != null && i < asset.Materials.Length && asset.Materials[i] != null)
                    renderer.sharedMaterial = asset.Materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                created++;
            }
            return created;
        }

        /// <summary>Applies one weather wetness value to every foliage-capable material.</summary>
        public static void ApplyWetness(ApprovedMesh asset, float wetness)
        {
            if (asset == null || asset.Materials == null) return;
            float value = Mathf.Clamp01(wetness);
            for (int i = 0; i < asset.Materials.Length; i++)
            {
                Material material = asset.Materials[i];
                if (material != null && material.HasProperty("_Wetness"))
                    material.SetFloat("_Wetness", value);
            }
        }

        /// <summary>Releases runtime-only materials and extracted mesh parts for one approved asset.</summary>
        public static void Release(ApprovedMesh asset)
        {
            if (asset == null) return;
            if (asset.Materials != null)
            {
                for (int i = 0; i < asset.Materials.Length; i++)
                    DestroyRuntimeAsset(asset.Materials[i]);
                asset.Materials = Array.Empty<Material>();
            }
            for (int i = 0; i < asset.SourceParts.Count; i++)
                DestroyRuntimeAsset(asset.SourceParts[i]);
            asset.SourceParts.Clear();
        }

        private static void DestroyRuntimeAsset(UnityEngine.Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
            else UnityEngine.Object.DestroyImmediate(asset);
        }

        public static bool TryLoad(string resourcePath, out ApprovedMesh asset)
        {
            asset = null;
            GameObject root = Resources.Load<GameObject>(resourcePath);
            if (root == null) return false;
            MeshFilter filter = root.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer renderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (filter == null || filter.sharedMesh == null || renderer == null) return false;

            // Sadece translation al, rotation'ı temizle: ağaçların yan durmasını engeller
            Vector3 worldPosition = filter.transform.position;
            Vector3 localPosition = root.transform.worldToLocalMatrix.MultiplyPoint(worldPosition);
            Matrix4x4 sourceToAsset = Matrix4x4.Translate(localPosition);
            Bounds bounds = filter.sharedMesh.bounds;
            Vector3 sourceMin = bounds.min;
            Vector3 sourceMax = bounds.max;
            Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            for (int z = 0; z <= 1; z++)
            {
                Vector3 corner = new Vector3(x == 0 ? sourceMin.x : sourceMax.x,
                    y == 0 ? sourceMin.y : sourceMax.y, z == 0 ? sourceMin.z : sourceMax.z);
                corner = sourceToAsset.MultiplyPoint3x4(corner);
                min = Vector3.Min(min, corner);
                max = Vector3.Max(max, corner);
            }

            // The approved tree and pine FBX roots are Blender-authored with their
            // vertical axis on local Z and Unity's importer rotates the root by +90° X.
            // Runtime combining uses the raw mesh, so apply that deterministic importer
            // correction to the vertices as well. Do not infer orientation from bounds:
            // broad crowns are legitimately wider than they are tall.
            // Village houses are exported Y-up (unlike the Z-up trees): applying
            // the +90 correction to them shards the geometry (verified visually
            // 2026-12-13). They keep identity correction + double-sided materials.
            bool canonicalVerticalAxisZ = resourcePath == TreeResourcePath || resourcePath == PineResourcePath;
            // Both approved tree FBXs are Blender Z-up exports; apply the same
            // deterministic Unity importer correction so crowns point upward.
            // Most trees were upside down with -90; use +90 to keep crowns above ground.
            float correctionX = 90f;
            Matrix4x4 vertexCorrection = canonicalVerticalAxisZ
                ? Matrix4x4.Rotate(Quaternion.Euler(correctionX, 0f, 0f))
                : Matrix4x4.identity;
            if (canonicalVerticalAxisZ)
            {
                min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                for (int x = 0; x <= 1; x++)
                for (int y = 0; y <= 1; y++)
                for (int z = 0; z <= 1; z++)
                {
                    Vector3 corner = new Vector3(x == 0 ? sourceMin.x : sourceMax.x,
                        y == 0 ? sourceMin.y : sourceMax.y, z == 0 ? sourceMin.z : sourceMax.z);
                    corner = vertexCorrection.MultiplyPoint3x4(corner);
                    corner = sourceToAsset.MultiplyPoint3x4(corner);
                    min = Vector3.Min(min, corner);
                    max = Vector3.Max(max, corner);
                }
                Debug.Log($"[DuskApprovedAssetLibrary] Applied canonical Z-up to Y-up vertex correction: {resourcePath}, corrected size={max - min}");
            }

            asset = new ApprovedMesh
            {
                SourceMesh = filter.sharedMesh,
                Materials = PrepareMaterials(renderer.sharedMaterials, resourcePath),
                Size = max - min,
                SourceToAsset = sourceToAsset,
                BaseOffsetY = min.y,
                VertexCorrection = vertexCorrection
            };
            return true;
        }

        private static Material[] PrepareMaterials(Material[] source, string resourcePath)
        {
            bool tree = resourcePath == TreeResourcePath || resourcePath == PineResourcePath;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader foliage = Shader.Find("DuskNext/FoliageWind") ?? lit;
            var result = new Material[Mathf.Max(1, source.Length)];
            for (int i = 0; i < result.Length; i++)
            {
                Material imported = i < source.Length ? source[i] : null;
                Color color = imported != null && imported.HasProperty("_BaseColor") ? imported.GetColor("_BaseColor") :
                    imported != null && imported.HasProperty("_Color") ? imported.GetColor("_Color") : Color.white;
                bool isFoliage = tree && i > 0;

                bool usesRealismLayer = false;
                if (isFoliage)
                {
                    result[i] = new Material(foliage) { name = "Dusk approved foliage" };
                    Material realismFoliage = Resources.Load<Material>("DuskRealism/Foliage");
                    Texture2D foliageTexture = realismFoliage != null && realismFoliage.HasProperty("_BaseMap")
                        ? realismFoliage.GetTexture("_BaseMap") as Texture2D : null;
                    if (foliageTexture != null && result[i].HasProperty("_BaseMap"))
                    {
                        result[i].SetTexture("_BaseMap", foliageTexture);
                        result[i].SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                    }
                }
                else if (tree)
                {
                    result[i] = imported != null && imported.shader == lit
                        ? new Material(imported) { name = imported.name + " URP" }
                        : new Material(lit) { name = "Dusk approved bark" };
                    CopyMaterialMaps(imported, result[i]);
                }
                else
                {
                    Material layered = LoadLayeredBuildingMaterial(resourcePath, imported);
                    usesRealismLayer = layered != null;
                    result[i] = layered != null
                        ? layered
                        : imported != null && imported.shader == lit
                            ? new Material(imported) { name = imported.name + " URP" }
                            : new Material(lit) { name = "Dusk approved building" };
                    if (layered == null) CopyMaterialMaps(imported, result[i]);
                }
                result[i].enableInstancing = true;

                if (isFoliage)
                {
                    Color leaf = new Color(.27f, .44f, .19f, 1f);
                    if (result[i].HasProperty("_BaseColor")) result[i].SetColor("_BaseColor", leaf);
                    if (result[i].HasProperty("_Color")) result[i].SetColor("_Color", leaf);
                    if (result[i].HasProperty("_WindStrength")) result[i].SetFloat("_WindStrength", .18f);
                    if (result[i].HasProperty("_WindSpeed")) result[i].SetFloat("_WindSpeed", 1.1f);
                    if (result[i].HasProperty("_SubsurfaceStrength")) result[i].SetFloat("_SubsurfaceStrength", .55f);
                }
                else if (tree)
                {
                    Color bark = new Color(.22f, .16f, .10f, 1f);
                    if (result[i].HasProperty("_BaseColor")) result[i].SetColor("_BaseColor", bark);
                    if (result[i].HasProperty("_Color")) result[i].SetColor("_Color", bark);
                    if (result[i].HasProperty("_Smoothness")) result[i].SetFloat("_Smoothness", .08f);
                }
                else
                {
                    if (!usesRealismLayer)
                    {
                        if (result[i].HasProperty("_BaseColor")) result[i].SetColor("_BaseColor", color);
                        if (result[i].HasProperty("_Color")) result[i].SetColor("_Color", color);
                    }
                    if (result[i].HasProperty("_Smoothness")) result[i].SetFloat("_Smoothness", .18f);
                    if (result[i].HasProperty("_Metallic")) result[i].SetFloat("_Metallic", .02f);
                    // Blender-exported village meshes can carry inward winding after
                    // the axis correction; double-sided rendering keeps walls visible
                    // from outside regardless (buildings were invisible otherwise).
                    if (result[i].HasProperty("_Cull")) result[i].SetFloat("_Cull", 0f);
                }
            }
            return result;
        }

        private static Material LoadLayeredBuildingMaterial(string resourcePath, Material imported)
        {
            string lower = resourcePath != null ? resourcePath.ToLowerInvariant() : string.Empty;
            string realism = lower.Contains("demirci") || lower.Contains("marangoz") ? "Bark" :
                lower.Contains("uzun_ahir") ? "Roof" :
                lower.Contains("depo") || lower.Contains("dokuma") ? "Plaster" : "Stone";
            Material realismSource = Resources.Load<Material>("DuskRealism/" + realism);
            if (realismSource == null) return null;

            // Realism PBR maps form the base layer. The authored FBX albedo is
            // projected through URP's detail map when present; otherwise the
            // approved realism albedo is reused at a different world-space UV
            // scale so every building still has a complete, deterministic PBR
            // detail stack instead of an untextured fallback.
            var layered = new Material(realismSource)
            {
                name = realismSource.name + " layered " + realism
            };
            Texture importedBase = GetPrimaryTexture(imported);
            Texture detailAlbedo = importedBase;
            if (detailAlbedo == null && realismSource.HasProperty("_BaseMap"))
                detailAlbedo = realismSource.GetTexture("_BaseMap");
            if (detailAlbedo != null && layered.HasProperty("_DetailAlbedoMap"))
            {
                layered.SetTexture("_DetailAlbedoMap", detailAlbedo);
                layered.SetTextureScale("_DetailAlbedoMap", new Vector2(4f, 4f));
                if (layered.HasProperty("_DetailMask")) layered.SetTexture("_DetailMask", Texture2D.whiteTexture);
                if (layered.HasProperty("_DetailAlbedoMapScale")) layered.SetFloat("_DetailAlbedoMapScale", .72f);
                layered.EnableKeyword("_DETAIL");
            }
            Texture importedNormal = imported != null && imported.HasProperty("_BumpMap")
                ? imported.GetTexture("_BumpMap") : null;
            if (importedNormal != null && layered.HasProperty("_DetailNormalMap"))
            {
                layered.SetTexture("_DetailNormalMap", importedNormal);
                layered.SetTextureScale("_DetailNormalMap", new Vector2(3f, 3f));
                if (layered.HasProperty("_DetailNormalMapScale")) layered.SetFloat("_DetailNormalMapScale", .55f);
                layered.EnableKeyword("_DETAIL");
            }
            return layered;
        }

        private static Texture GetPrimaryTexture(Material material)
        {
            if (material == null) return null;
            string[] properties = { "_BaseMap", "_MainTex", "_Albedo", "_BaseColorMap" };
            for (int i = 0; i < properties.Length; i++)
            {
                if (!material.HasProperty(properties[i])) continue;
                Texture texture = material.GetTexture(properties[i]);
                if (texture != null) return texture;
            }
            return null;
        }

        private static void CopyMaterialMaps(Material source, Material destination)
        {
            if (source == null || destination == null) return;
            CopyTexture(source, destination, "_BaseMap");
            CopyTexture(source, destination, "_MainTex");
            CopyTexture(source, destination, "_BumpMap");
            CopyTexture(source, destination, "_MetallicGlossMap");
            CopyTexture(source, destination, "_OcclusionMap");
        }

        private static void CopyTexture(Material source, Material destination, string property)
        {
            if (!source.HasProperty(property) || !destination.HasProperty(property)) return;
            Texture texture = source.GetTexture(property);
            if (texture != null) destination.SetTexture(property, texture);
        }

        public static MeshCollider CreateCollision(Transform parent, ApprovedMesh asset, Matrix4x4 placement, string name)
        {
            if (parent == null || asset == null || !asset.IsValid) return null;
            EnsureSourceParts(asset);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Matrix4x4 transform = placement * Matrix4x4.Translate(new Vector3(0f, -asset.BaseOffsetY, 0f)) * asset.SourceToAsset;
            go.transform.localPosition = transform.GetColumn(3);
            go.transform.localRotation = transform.rotation;
            go.transform.localScale = transform.lossyScale;
            MeshCollider collider = go.AddComponent<MeshCollider>();
            if (asset.SourceParts.Count == 1)
            {
                collider.sharedMesh = asset.SourceParts[0];
            }
            else if (asset.SourceParts.Count > 1)
            {
                var combine = new CombineInstance[asset.SourceParts.Count];
                for (int i = 0; i < asset.SourceParts.Count; i++)
                    combine[i] = new CombineInstance { mesh = asset.SourceParts[i], transform = Matrix4x4.identity };
                var combined = new Mesh { name = asset.SourceMesh.name + " Collision" };
                combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                combined.CombineMeshes(combine, true, true);
                combined.RecalculateBounds();
                collider.sharedMesh = combined;
            }
            else
            {
                collider.sharedMesh = asset.SourceMesh;
            }
            return collider;
        }

        private static void EnsureSourceParts(ApprovedMesh asset)
        {
            if (asset.SourceParts.Count == asset.SourceMesh.subMeshCount) return;
            asset.SourceParts.Clear();
            for (int subMesh = 0; subMesh < asset.SourceMesh.subMeshCount; subMesh++)
                asset.SourceParts.Add(ExtractSubMesh(asset.SourceMesh, subMesh, asset.VertexCorrection));
        }

        private static Mesh ExtractSubMesh(Mesh source, int subMesh, Matrix4x4 vertexCorrection)
        {
            if (source == null || subMesh < 0 || subMesh >= source.subMeshCount) return null;
            int[] triangles = source.GetTriangles(subMesh);
            if (triangles.Length == 0) return null;
            // Cache source arrays once per extraction (avoids Unity managed array copies per-call)
            Vector3[] sourceVertices = source.vertices;
            Vector3[] sourceNormals = source.normals;
            Vector2[] sourceUvs = source.uv;
            // Guard: if arrays mismatch, fall back gracefully per-vertex
            bool normalsMatch = sourceNormals.Length == sourceVertices.Length;
            bool uvsMatch = sourceUvs.Length == sourceVertices.Length;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var map = new Dictionary<int, int>();
            var indices = new int[triangles.Length];
            bool hasCorrection = vertexCorrection != Matrix4x4.identity;
            for (int i = 0; i < triangles.Length; i++)
            {
                int sourceIndex = triangles[i];
                if (!map.TryGetValue(sourceIndex, out int targetIndex))
                {
                    targetIndex = vertices.Count;
                    map[sourceIndex] = targetIndex;
                    Vector3 vertex = sourceVertices[sourceIndex];
                    Vector3 normal = normalsMatch ? sourceNormals[sourceIndex] : Vector3.up;
                    if (hasCorrection)
                    {
                        vertex = vertexCorrection.MultiplyPoint3x4(vertex);
                        normal = vertexCorrection.MultiplyVector(normal).normalized;
                    }
                    vertices.Add(vertex);
                    normals.Add(normal);
                    uv.Add(uvsMatch ? sourceUvs[sourceIndex] : Vector2.zero);
                }
                indices[i] = targetIndex;
            }
            var mesh = new Mesh { name = source.name + $" Part {subMesh}" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    public sealed class DuskVillageBuildingSet
    {
        public readonly List<DuskApprovedAssetLibrary.ApprovedMesh> Visuals = new List<DuskApprovedAssetLibrary.ApprovedMesh>();
        public readonly List<DuskApprovedAssetLibrary.ApprovedMesh> Colliders = new List<DuskApprovedAssetLibrary.ApprovedMesh>();
        public bool IsValid => Visuals.Count > 0 && Visuals.Count == Colliders.Count;

        public static DuskVillageBuildingSet Load(int lod)
        {
            var set = new DuskVillageBuildingSet();
            string suffix = lod <= 0 ? string.Empty : $"_LOD{Mathf.Clamp(lod, 1, 2)}";
            for (int i = 0; i < DuskApprovedAssetLibrary.VillageBuildingResourcePaths.Length; i++)
            {
                string path = DuskApprovedAssetLibrary.VillageBuildingResourcePaths[i];
                if (!DuskApprovedAssetLibrary.TryLoad(path + suffix, out var visual) ||
                    !DuskApprovedAssetLibrary.TryLoad(path + "_Collider", out var collider)) continue;
                set.Visuals.Add(visual);
                set.Colliders.Add(collider);
            }
            return set;
        }

        public int Select(int hash) => Visuals.Count == 0 ? 0 : Mathf.Abs(hash) % Visuals.Count;

        public void Release()
        {
            for (int i = 0; i < Visuals.Count; i++) DuskApprovedAssetLibrary.Release(Visuals[i]);
            for (int i = 0; i < Colliders.Count; i++) DuskApprovedAssetLibrary.Release(Colliders[i]);
            Visuals.Clear();
            Colliders.Clear();
        }
    }
}

