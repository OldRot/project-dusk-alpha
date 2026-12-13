using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Math;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Builds low-poly biome props into one mesh per chunk.</summary>
    internal static class DuskWorldDetailBuilder
    {
        public static void Build(Transform parent, DuskWorldGenerator generator, int cx, int cz, Material material, Material foliageMaterial,
            DuskApprovedAssetLibrary.ApprovedMesh approvedTree = null, bool useApprovedTree = false, int sampleCount = 720,
            DuskApprovedAssetLibrary.ApprovedMesh approvedPine = null)
        {
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            var grassVertices = new List<Vector3>(); var grassColors = new List<Color>(); var grassTriangles = new List<int>();
            var approvedTreeInstances = new List<Matrix4x4>();
            var approvedPineInstances = new List<Matrix4x4>();
            uint seed = generator.Seed ^ (uint)(cx * 73856093) ^ (uint)(cz * 19349663);
            var random = new DuskRandom(seed);
            for (int i = 0; i < sampleCount; i++)
            {
                // Props belong to the chunk whose bounds contain them. Sampling
                // -63..63 shifted every chunk by 64 m and left vegetation-free
                // strips along the nominal chunk boundaries.
                float wx = cx * 128f + random.Range(0f, 128f);
                float wz = cz * 128f + random.Range(0f, 128f);
                // Only the immediate player clearing is empty. The former 120 m
                // protected radius removed every tree around the opening and made
                // the spawn look like a desert.
                if (wx * wx + wz * wz < DuskSpawnProtection.VisualPropExclusionRadius * DuskSpawnProtection.VisualPropExclusionRadius) continue;
                if (generator.IsRoad(wx, wz) || generator.IsSettlement(wx, wz)) continue;
                BiomeKind biome = generator.Biome(wx, wz); float y = generator.Height(wx, wz);
                // Detail mesh is parented under the chunk root, so its vertices must be chunk-local.
                float localX = wx - cx * 128f;
                float localZ = wz - cz * 128f;
                float density = generator.ForestDensity(wx, wz);
                if (density > 0f)
                {
                    // Forest is intentionally near-continuous. Natural stands and
                    // trail clearings break repetition without creating empty land.
                    float stand = Mathf.PerlinNoise(wx * .018f + 3.1f, wz * .018f - 1.7f);
                    float edge = Mathf.PerlinNoise(wx * .043f - 8.2f, wz * .043f + 5.4f);
                    float trailClearing = generator.IsNavigableTrail(wx, wz) ? .58f : 1f;
                    float probability = density * Mathf.SmoothStep(.02f, .54f, stand) * Mathf.Lerp(.78f, 1f, edge) * trailClearing;
                    if (random.NextFloat() < probability)
                    {
                        bool conifer = biome == BiomeKind.Highlands
                            ? random.NextFloat() < .78f
                            : stand > .35f && random.NextFloat() < .60f;
                        float treeScale = random.Range(2.8f, 4.6f);
                        // Approved broadleaf FBX crowns render near-black (dark leaf
                        // texture x shadowed normals) and read as solid diamonds at
                        // close range; procedural broadleaf matches the pine styling.
                        var selectedTree = conifer ? approvedPine : null;
                        var instances = conifer && approvedPine != null ? approvedPineInstances : approvedTreeInstances;
                        if (selectedTree != null && useApprovedTree && instances.Count < 150)
                        {
                            float yaw = random.Range(0f, Mathf.PI * 2f);
                            float desiredHeight = conifer ? random.Range(8f, 13f) : random.Range(7f, 12.5f);
                            float uniformScale = desiredHeight / Mathf.Max(.01f, selectedTree.Size.y);
                            instances.Add(Matrix4x4.TRS(
                                new Vector3(localX, y, localZ), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                                Vector3.one * uniformScale));
                        }
                        else AddTree(vertices, colors, triangles, localX, y, localZ, treeScale, biome, conifer, random);
                    }
                    else
                    {
                        float groundDetail = random.NextFloat();
                        if (groundDetail < .07f)
                            AddRock(vertices, colors, triangles, localX, y, localZ, random.Range(.30f, .85f));
                        else if (groundDetail < .34f)
                            AddShrub(vertices, colors, triangles, localX, y, localZ, random.Range(.45f, 1.05f));
                    }
                    if (density >= .18f && random.NextFloat() < .97f)
                        AddGrassTuft(grassVertices, grassColors, grassTriangles, localX, y, localZ, random.Range(.65f, 1.35f), random);
                }
                else if ((biome == BiomeKind.Meadow || biome == BiomeKind.Scrub) && random.NextFloat() < .32f)
                    AddShrub(vertices, colors, triangles, localX, y, localZ, random.Range(.35f, .80f));
                else if (biome == BiomeKind.Wetland) AddReed(vertices, colors, triangles, localX, y, localZ, random.Range(.45f, 1f));
                else if (biome == BiomeKind.Industrial) AddBarrel(vertices, colors, triangles, localX, y, localZ, random.Range(.6f, 1.1f));
            }
            if (approvedTree != null && approvedTreeInstances.Count > 0)
                DuskApprovedAssetLibrary.CreateRenderers(parent, approvedTree, approvedTreeInstances, $"Approved Broadleaf Trees {cx}_{cz}");
            if (approvedPine != null && approvedPineInstances.Count > 0)
                DuskApprovedAssetLibrary.CreateRenderers(parent, approvedPine, approvedPineInstances, $"Approved Pine Trees {cx}_{cz}");

            if (grassVertices.Count > 0)
            {
                var grassMesh = new Mesh { name = $"Grass_{cx}_{cz}" };
                grassMesh.SetVertices(grassVertices); grassMesh.SetColors(grassColors); grassMesh.SetTriangles(grassTriangles, 0);
                grassMesh.RecalculateNormals(); grassMesh.RecalculateBounds();
                var grassObject = new GameObject("Wind Animated Grass"); grassObject.transform.SetParent(parent, false);
                grassObject.AddComponent<MeshFilter>().sharedMesh = grassMesh;
                MeshRenderer grassRenderer = grassObject.AddComponent<MeshRenderer>();
                grassRenderer.sharedMaterial = foliageMaterial;
                grassRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                grassRenderer.receiveShadows = true;
            }

            if (vertices.Count == 0) return;
            var mesh = new Mesh { name = $"Details_{cx}_{cz}" };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Biome Props"); go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private static List<Material> CreateApprovedTreeMaterials(IReadOnlyList<Material> sourceMaterials)
        {
            var result = new List<Material>();
            if (sourceMaterials == null) return result;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return result;
            for (int i = 0; i < sourceMaterials.Count; i++)
            {
                Material source = sourceMaterials[i];
                string sourceName = source != null ? source.name : string.Empty;
                string semantic = sourceName.ToLowerInvariant();
                Color color;
                Color emission;
                if (semantic.Contains("bark") || semantic.Contains("ridge"))
                {
                    color = semantic.Contains("ridge") ? new Color(.25f, .17f, .095f) : new Color(.38f, .25f, .14f);
                    emission = new Color(.025f, .014f, .008f);
                }
                else
                {
                    if (semantic.Contains("sunlit")) color = new Color(.20f, .34f, .105f);
                    else if (semantic.Contains("deep")) color = new Color(.075f, .25f, .085f);
                    else if (semantic.Contains("dry") || semantic.Contains("olive")) color = new Color(.20f, .28f, .095f);
                    else color = new Color(.13f, .30f, .09f);
                    emission = color * .035f;
                }
                var material = new Material(shader) { name = "Dusk Approved Tree " + sourceName };
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .08f);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", emission);
                    material.EnableKeyword("_EMISSION");
                }
                result.Add(material);
            }
            return result;
        }

        private static void AddGrassTuft(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size, DuskRandom random)
        {
            int start = v.Count;
            // Six narrow, leaning blades form a short grass tuft rather than a knee-high spike.
            for (int blade = 0; blade < 6; blade++)
            {
                float angle = random.Range(0f, Mathf.PI * 2f);
                float width = .018f * size;
                float height = random.Range(.30f, .62f) * size;
                Vector3 right = new Vector3(Mathf.Cos(angle) * width, 0f, Mathf.Sin(angle) * width);
                Vector3 root = new Vector3(x + random.Range(-.16f, .16f), y + .015f, z + random.Range(-.16f, .16f));
                Vector3 lean = new Vector3(Mathf.Cos(angle + .8f), 0f, Mathf.Sin(angle + .8f)) * height * .28f;
                Vector3 middle = root + Vector3.up * height * .58f + lean * .28f;
                Vector3 tip = root + Vector3.up * height + lean;
                v.Add(root - right); v.Add(root + right); v.Add(middle + right * .55f);
                v.Add(root - right); v.Add(middle + right * .55f); v.Add(middle - right * .55f);
                v.Add(middle - right * .55f); v.Add(middle + right * .55f); v.Add(tip);
                Color rootColor = new Color(.10f, .20f, .05f, 1f);
                Color tipColor = new Color(.24f, .36f, .10f, 1f);
                for (int vertex = 0; vertex < 9; vertex++) c.Add(Color.Lerp(rootColor, tipColor, vertex / 8f));
                for (int triangle = 0; triangle < 9; triangle++) t.Add(start + triangle);
                start += 9;
            }
        }

        private static void AddTree(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size, BiomeKind biome, bool conifer, DuskRandom random)
        {
            Color leaf = biome == BiomeKind.Highlands ? new Color(.19f, .36f, .14f) :
                biome == BiomeKind.Forest ? new Color(.20f, .40f, .15f) : new Color(.24f, .42f, .15f);
            Color bark = new Color(.25f, .16f, .085f);
            float leanX = random.Range(-.12f, .12f) * size;
            float leanZ = random.Range(-.12f, .12f) * size;
            float trunkHeight = (conifer ? 3.7f : 2.3f) * size;
            AddTaperedTrunk(v, c, t, new Vector3(x, y, z), new Vector3(x + leanX, y + trunkHeight, z + leanZ), .22f * size, .09f * size, bark);
            if (conifer)
            {
                AddCanopyCluster(v, c, t, new Vector3(x + leanX, y + 2.35f * size, z + leanZ), 1.45f * size, 2.5f * size, leaf, 7, 3);
                AddCanopyCluster(v, c, t, new Vector3(x + leanX, y + 3.55f * size, z + leanZ), 1.15f * size, 2.15f * size, leaf * 1.12f, 7, 3);
                AddCanopyCluster(v, c, t, new Vector3(x + leanX, y + 4.55f * size, z + leanZ), .72f * size, 1.55f * size, leaf * 1.2f, 6, 2);
            }
            else
            {
                for (int branch = 0; branch < 3; branch++)
                {
                    float angle = random.Range(0f, Mathf.PI * 2f);
                    Vector3 start = new Vector3(x + leanX * .72f, y + trunkHeight * .68f, z + leanZ * .72f);
                    Vector3 end = start + new Vector3(Mathf.Cos(angle) * 1.05f * size, .72f * size, Mathf.Sin(angle) * 1.05f * size);
                    AddCylinderBetween(v, c, t, start, end, .085f * size, bark, 5);
                    AddCanopyCluster(v, c, t, end, 1.15f * size, .85f * size, leaf * random.Range(.88f, 1.16f), 6, 2);
                }
                AddCanopyCluster(v, c, t, new Vector3(x + leanX, y + trunkHeight, z + leanZ), 1.05f * size, 1.45f * size, leaf * 1.08f, 7, 4);
            }
        }

        private static void AddTaperedTrunk(List<Vector3> v, List<Color> c, List<int> t, Vector3 start, Vector3 end, float bottomRadius, float topRadius, Color color, int sides = 7)
        {
            Vector3 axis = end - start;
            Vector3 forward = Vector3.Normalize(axis);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Mathf.Abs(forward.y) < .9f ? Vector3.up : Vector3.right));
            Vector3 up = Vector3.Normalize(Vector3.Cross(right, forward));
            int first = v.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vector3 offset = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                v.Add(start + offset * bottomRadius); c.Add(color);
                v.Add(end + offset * topRadius); c.Add(color);
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                int a = first + i * 2, b = first + n * 2;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(b); t.Add(b + 1); t.Add(a + 1);
            }
        }

        private static void AddCylinderBetween(List<Vector3> v, List<Color> c, List<int> t, Vector3 start, Vector3 end, float radius, Color color, int sides)
        {
            AddTaperedTrunk(v, c, t, start, end, radius, radius * .65f, color, sides);
        }

        private static void AddCanopyCluster(List<Vector3> v, List<Color> c, List<int> t, Vector3 center, float radius, float height, Color color, int sides, int rings)
        {
            int start = v.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float v01 = ring / (float)rings;
                float ringRadius = radius * Mathf.Sin(v01 * Mathf.PI);
                float ringY = center.y + (v01 - .42f) * height;
                for (int side = 0; side < sides; side++)
                {
                    float angle = side / (float)sides * Mathf.PI * 2f + ring * .23f;
                    float irregular = 1f + Mathf.PerlinNoise(center.x * .7f + side, center.z * .7f + ring) * .18f;
                    v.Add(new Vector3(center.x + Mathf.Cos(angle) * ringRadius * irregular, ringY, center.z + Mathf.Sin(angle) * ringRadius * irregular));
                    c.Add(color * (.86f + v01 * .22f));
                }
            }
            for (int ring = 0; ring < rings; ring++)
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                int a = start + ring * sides + side, b = start + ring * sides + next;
                int d = start + (ring + 1) * sides + side, e = start + (ring + 1) * sides + next;
                // Outward winding: previous (a,d,b) pointed normals inward/down,
                // which made every canopy top render black at dusk.
                t.Add(a); t.Add(b); t.Add(d); t.Add(b); t.Add(e); t.Add(d);
            }
        }
        private static void AddRock(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size)
            => AddPrism(v, c, t, new Vector3(x, y + size * .45f, z), size, size * .65f, size * .8f, new Color(.24f, .235f, .21f));
        private static void AddShrub(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size)
            => AddPrism(v, c, t, new Vector3(x, y + size * .35f, z), size, size * .7f, size, new Color(.20f, .21f, .085f));
        private static void AddReed(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size)
        { for (int i = 0; i < 3; i++) AddCone(v, c, t, new Vector3(x + (i - 1) * .12f, y + .5f * size, z), .08f, size, new Color(.15f, .25f, .12f), 4); }
        private static void AddBarrel(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float z, float size)
            => AddCylinder(v, c, t, new Vector3(x, y + size * .45f, z), size * .35f, size * .9f, new Color(.28f, .16f, .09f), 8);

        private static void AddCylinder(List<Vector3> v, List<Color> c, List<int> t, Vector3 center, float radius, float height, Color color, int sides)
        {
            int start = v.Count;
            for (int i = 0; i < sides; i++) { float a = i / (float)sides * Mathf.PI * 2f; v.Add(center + new Vector3(Mathf.Cos(a) * radius, -height * .5f, Mathf.Sin(a) * radius)); c.Add(color); }
            for (int i = 0; i < sides; i++) { float a = i / (float)sides * Mathf.PI * 2f; v.Add(center + new Vector3(Mathf.Cos(a) * radius, height * .5f, Mathf.Sin(a) * radius)); c.Add(color); }
            for (int i = 0; i < sides; i++) { int n = (i + 1) % sides; t.Add(start + i); t.Add(start + n); t.Add(start + sides + i); t.Add(start + n); t.Add(start + sides + n); t.Add(start + sides + i); }
        }
        private static void AddCone(List<Vector3> v, List<Color> c, List<int> t, Vector3 center, float radius, float height, Color color, int sides)
        {
            int start = v.Count;
            for (int i = 0; i < sides; i++) { float a = i / (float)sides * Mathf.PI * 2f; v.Add(center + new Vector3(Mathf.Cos(a) * radius, -height * .5f, Mathf.Sin(a) * radius)); c.Add(color); }
            v.Add(center + Vector3.up * height * .5f); c.Add(color);
            for (int i = 0; i < sides; i++)
            {
                t.Add(start + i); t.Add(start + sides); t.Add(start + (i + 1) % sides);
            }
        }
        private static void AddPrism(List<Vector3> v, List<Color> c, List<int> t, Vector3 center, float sx, float sy, float sz, Color color)
        {
            int s = v.Count;
            Vector3 p0=center+new Vector3(-sx,-sy,-sz), p1=center+new Vector3(sx,-sy,-sz), p2=center+new Vector3(sx,-sy,sz), p3=center+new Vector3(-sx,-sy,sz);
            Vector3 p4=center+new Vector3(-sx*.35f,sy,-sz*.6f), p5=center+new Vector3(sx*.35f,sy,-sz*.6f), p6=center+new Vector3(sx*.35f,sy,sz*.6f), p7=center+new Vector3(-sx*.35f,sy,sz*.6f);
            v.AddRange(new[]{p0,p1,p2,p3,p4,p5,p6,p7}); for(int i=0;i<8;i++)c.Add(color);
            int[] tri={0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5};
            for(int i=0;i<tri.Length;i++)t.Add(s+tri[i]);
        }
    }
}


