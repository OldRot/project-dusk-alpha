using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DuskFeatures.World
{
    /// <summary>Terrain-conforming street surfaces, curbs and paint in one renderer per chunk.</summary>
    public static class DuskCityStreetBuilder
    {
        private const int ChunkSize = 128;
        private const float CellSize = 2f;
        private const float SidewalkWidth = .9f;
        private const float RoadOffset = .12f;
        private const float SidewalkOffset = .22f;
        private const float PaintOffset = .20f;

        public static MeshFilter Build(Transform parent, DuskWorldGenerator generator, int chunkX, int chunkZ)
        {
            int cells = ChunkSize / 2;
            bool[,] road = new bool[cells + 3, cells + 3];
            float originX = chunkX * ChunkSize;
            float originZ = chunkZ * ChunkSize;
            for (int z = -1; z <= cells + 1; z++)
            {
                for (int x = -1; x <= cells + 1; x++)
                {
                    road[x + 1, z + 1] = IsRoad(generator, originX + x * CellSize, originZ + z * CellSize);
                }
            }

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var asphalt = new List<int>();
            var sidewalks = new List<int>();
            var paint = new List<int>();
            var verticalDashes = new HashSet<Vector4>();
            var horizontalDashes = new HashSet<Vector4>();
            var verticalEdgeLines = new HashSet<Vector4>();
            var horizontalEdgeLines = new HashSet<Vector4>();
            // Props (stone walls, utility poles, sagging wires) in chunk-local space.
            var propVertices = new List<Vector3>();
            var propUv = new List<Vector2>();
            var wallTris = new List<int>();
            var poleTris = new List<int>();
            var poplarTris = new List<int>();
            var polesByColumn = new Dictionary<int, List<Vector3>>();
            Vector3 parentPosition = parent.position;
            for (int z = 0; z < cells; z++)
            {
                for (int x = 0; x < cells; x++)
                {
                    if (!road[x + 1, z + 1]) continue;
                    float worldX = originX + x * CellSize;
                    float worldZ = originZ + z * CellSize;
                    AddGroundQuad(vertices, uv, asphalt, generator, parentPosition, worldX, worldZ,
                        worldX + CellSize, worldZ + CellSize, RoadOffset, .015f);

                    bool west = !road[x, z + 1];
                    bool east = !road[x + 2, z + 1];
                    bool south = !road[x + 1, z];
                    bool north = !road[x + 1, z + 2];
                    if (west) AddSidewalk(vertices, uv, sidewalks, paint, generator, parentPosition,
                        worldX, worldZ, worldX + SidewalkWidth, worldZ + CellSize, true);
                    if (east) AddSidewalk(vertices, uv, sidewalks, paint, generator, parentPosition,
                        worldX + CellSize - SidewalkWidth, worldZ, worldX + CellSize, worldZ + CellSize, true);
                    float insetWest = west ? SidewalkWidth : 0f;
                    float insetEast = east ? SidewalkWidth : 0f;
                    if (south) AddSidewalk(vertices, uv, sidewalks, paint, generator, parentPosition,
                        worldX + insetWest, worldZ, worldX + CellSize - insetEast, worldZ + SidewalkWidth, false);
                    if (north) AddSidewalk(vertices, uv, sidewalks, paint, generator, parentPosition,
                        worldX + insetWest, worldZ + CellSize - SidewalkWidth,
                        worldX + CellSize - insetEast, worldZ + CellSize, false);

                    AddLaneDashes(vertices, uv, paint, generator, parentPosition,
                        worldX + CellSize * .5f, worldZ + CellSize * .5f,
                        verticalDashes, horizontalDashes, verticalEdgeLines, horizontalEdgeLines);

                    // Stone frontage walls along street edges (gaps at driveways).
                    int cellHash = (int)(((uint)((chunkX * 64 + x) * 73856093) ^ (uint)((chunkZ * 64 + z) * 19349663)) & 7u);
                    if (west && cellHash != 0)
                    {
                        float gy = generator.Height(worldX + .2f, worldZ + CellSize * .5f);
                        AddPropBox(propVertices, propUv, wallTris, parentPosition,
                            new Vector3(worldX + .18f, gy + .45f, worldZ + CellSize * .5f),
                            new Vector3(.36f, .9f, CellSize));
                    }
                    if (east && cellHash != 3)
                    {
                        float gy = generator.Height(worldX + CellSize - .2f, worldZ + CellSize * .5f);
                        AddPropBox(propVertices, propUv, wallTris, parentPosition,
                            new Vector3(worldX + CellSize - .18f, gy + .45f, worldZ + CellSize * .5f),
                            new Vector3(.36f, .9f, CellSize));
                    }

                    // Poplars along street edges (offset from pole rhythm).
                    if (east && z % 6 == 3 && cellHash % 3 != 0)
                    {
                        float px = worldX + CellSize - .55f;
                        float pz = worldZ + CellSize * .5f;
                        float gy = generator.Height(px, pz);
                        AddPropBox(propVertices, propUv, poleTris, parentPosition,
                            new Vector3(px, gy + 1.1f, pz), new Vector3(.15f, 2.2f, .15f));
                        AddPoplarCanopy(propVertices, propUv, poplarTris, parentPosition,
                            new Vector3(px, gy + 2.0f, pz));
                    }

                    // Utility poles along vertical streets (east edge, every 8 cells).
                    if (east && z % 8 == 0 && road[x + 1, z + 2])
                    {
                        float px = worldX + CellSize - .35f;
                        float pz = worldZ + CellSize * .5f;
                        float gy = generator.Height(px, pz);
                        AddPropBox(propVertices, propUv, poleTris, parentPosition,
                            new Vector3(px, gy + 3.2f, pz), new Vector3(.17f, 6.4f, .17f));
                        AddPropBox(propVertices, propUv, poleTris, parentPosition,
                            new Vector3(px, gy + 6.05f, pz), new Vector3(1.5f, .12f, .12f));
                        if (!polesByColumn.TryGetValue(x, out List<Vector3> column))
                        {
                            column = new List<Vector3>();
                            polesByColumn[x] = column;
                        }
                        column.Add(new Vector3(px, gy + 6.05f, pz));
                    }
                }
            }
            // Sagging wires between consecutive poles in the same column.
            foreach (KeyValuePair<int, List<Vector3>> pair in polesByColumn)
            {
                List<Vector3> tops = pair.Value;
                for (int i = 0; i + 1 < tops.Count; i++)
                {
                    foreach (float offsetX in new[] { -.65f, .65f })
                    {
                        Vector3 a = tops[i] + new Vector3(offsetX, 0f, 0f);
                        Vector3 b = tops[i + 1] + new Vector3(offsetX, 0f, 0f);
                        Vector3 prev = a;
                        for (int s = 1; s <= 6; s++)
                        {
                            float t = s / 6f;
                            Vector3 p = Vector3.Lerp(a, b, t);
                            p.y -= Mathf.Sin(t * Mathf.PI) * .55f;
                            AddBeam(propVertices, propUv, poleTris, parentPosition, prev, p, .035f);
                            prev = p;
                        }
                    }
                }
            }

            if (propVertices.Count > 0)
            {
                var propObject = new GameObject("Street Walls and Poles");
                propObject.transform.SetParent(parent, false);
                var propMesh = new Mesh { name = $"Street Props {chunkX},{chunkZ}" };
                if (propVertices.Count > 65535) propMesh.indexFormat = IndexFormat.UInt32;
                propMesh.SetVertices(propVertices);
                propMesh.SetUVs(0, propUv);
                propMesh.subMeshCount = 3;
                propMesh.SetTriangles(wallTris, 0);
                propMesh.SetTriangles(poleTris, 1);
                propMesh.SetTriangles(poplarTris, 2);
                propMesh.RecalculateNormals();
                propMesh.RecalculateBounds();
                propObject.AddComponent<MeshFilter>().sharedMesh = propMesh;
                MeshRenderer propRenderer = propObject.AddComponent<MeshRenderer>();
                propRenderer.sharedMaterials = new[]
                {
                    LoadMaterial("Stone", new Color(.36f, .33f, .28f)),
                    LoadMaterial("Bark", new Color(.16f, .11f, .07f)),
                    LoadMaterial("Foliage", new Color(.18f, .34f, .14f))
                };
                propRenderer.receiveShadows = true;
            }

            if (asphalt.Count == 0) return null;

            var streetObject = new GameObject("City Streets");
            streetObject.transform.SetParent(parent, false);
            MeshFilter filter = streetObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = streetObject.AddComponent<MeshRenderer>();
            var mesh = new Mesh { name = $"City Streets {chunkX},{chunkZ}" };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(asphalt, 0);
            mesh.SetTriangles(sidewalks, 1);
            mesh.SetTriangles(paint, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = new[]
            {
                LoadMaterial("Asphalt", new Color(.13f, .14f, .15f)),
                LoadMaterial("Stone", new Color(.31f, .30f, .27f)),
                LoadMaterial("RoadMarking", new Color(.88f, .84f, .72f))
            };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return filter;
        }

        private static bool IsRoad(DuskWorldGenerator generator, float x, float z)
        {
            if (!DuskCityLayout.TryGetDistrict(generator.Seed, x, z, out DuskCityDistrict district)) return false;
            Vector2 offset = new Vector2(x - district.Center.x, z - district.Center.y);
            if (offset.sqrMagnitude > district.Radius * district.Radius * .8464f) return false;
            Vector2 local = DuskCityLayout.WorldToLocal(district, new Vector2(x, z));
            float centerX = Mathf.Round(local.x / DuskCityLayout.BlockSize) * DuskCityLayout.BlockSize;
            float centerZ = Mathf.Round(local.y / DuskCityLayout.BlockSize) * DuskCityLayout.BlockSize;
            float halfStreet = DuskCityLayout.StreetWidth * .5f;
            return Mathf.Abs(local.x - centerX) <= halfStreet || Mathf.Abs(local.y - centerZ) <= halfStreet;
        }

        private static void AddSidewalk(List<Vector3> vertices, List<Vector2> uv, List<int> sidewalks, List<int> paint,
            DuskWorldGenerator generator, Vector3 parentPosition, float x0, float z0, float x1, float z1, bool vertical)
        {
            AddGroundQuad(vertices, uv, sidewalks, generator, parentPosition, x0, z0, x1, z1, SidewalkOffset, .09f);
            const float stripeWidth = .10f;
            if (vertical)
            {
                AddGroundQuad(vertices, uv, paint, generator, parentPosition, x0 + .08f, z0,
                    x0 + .08f + stripeWidth, z1, SidewalkOffset + .012f, 1f);
            }
            else
            {
                AddGroundQuad(vertices, uv, paint, generator, parentPosition, x0, z0 + .08f,
                    x1, z0 + .08f + stripeWidth, SidewalkOffset + .012f, 1f);
            }
        }

        private static void AddLaneDashes(List<Vector3> vertices, List<Vector2> uv, List<int> paint,
            DuskWorldGenerator generator, Vector3 parentPosition, float x, float z,
            HashSet<Vector4> verticalDashes, HashSet<Vector4> horizontalDashes,
            HashSet<Vector4> verticalEdgeLines, HashSet<Vector4> horizontalEdgeLines)
        {
            if (!DuskCityLayout.TryGetDistrict(generator.Seed, x, z, out DuskCityDistrict district)) return;
            Vector2 local = DuskCityLayout.WorldToLocal(district, new Vector2(x, z));
            float centerX = Mathf.Round(local.x / DuskCityLayout.BlockSize) * DuskCityLayout.BlockSize;
            float centerZ = Mathf.Round(local.y / DuskCityLayout.BlockSize) * DuskCityLayout.BlockSize;
            float distanceX = Mathf.Abs(local.x - centerX);
            float distanceZ = Mathf.Abs(local.y - centerZ);
            float dashIndex = Mathf.Floor(local.y / 8f);
            float dashCenter = dashIndex * 8f + 2f;
            if (distanceX < 1.2f && distanceZ > DuskCityLayout.StreetWidth * .5f + 1f && Mathf.Abs(local.y - dashCenter) < 1.25f)
            {
                var key = new Vector4(district.Center.x, district.Center.y, centerX, dashIndex);
                Vector3 world = DuskCityLayout.LocalToWorld(district, new Vector2(centerX, dashCenter));
                if (verticalDashes.Add(key) && IsRoad(generator, world.x, world.z))
                    AddOrientedQuad(vertices, uv, paint, generator, parentPosition, world,
                        Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg, 0f), .22f, 3.8f);

                // Near-continuous edge lines, built in the same local street
                // frame so they remain straight across rotated districts.
                float edgeOffset = DuskCityLayout.StreetWidth * .5f - .42f;
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    var edgeKey = new Vector4(centerX, dashIndex, edge, 0f);
                    Vector3 edgeWorld = DuskCityLayout.LocalToWorld(district,
                        new Vector2(centerX + edge * edgeOffset, dashCenter));
                    if (verticalEdgeLines.Add(edgeKey) && IsRoad(generator, edgeWorld.x, edgeWorld.z))
                        AddOrientedQuad(vertices, uv, paint, generator, parentPosition, edgeWorld,
                            Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg, 0f), .13f, 7.35f);
                }
            }
            dashIndex = Mathf.Floor(local.x / 8f);
            dashCenter = dashIndex * 8f + 2f;
            if (distanceZ < 1.2f && distanceX > DuskCityLayout.StreetWidth * .5f + 1f && Mathf.Abs(local.x - dashCenter) < 1.25f)
            {
                var key = new Vector4(district.Center.x, district.Center.y, centerZ, dashIndex);
                Vector3 world = DuskCityLayout.LocalToWorld(district, new Vector2(dashCenter, centerZ));
                if (horizontalDashes.Add(key) && IsRoad(generator, world.x, world.z))
                    AddOrientedQuad(vertices, uv, paint, generator, parentPosition, world,
                        Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg + 90f, 0f), .22f, 3.8f);

                float edgeOffset = DuskCityLayout.StreetWidth * .5f - .42f;
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    var edgeKey = new Vector4(centerZ, dashIndex, edge, 1f);
                    Vector3 edgeWorld = DuskCityLayout.LocalToWorld(district,
                        new Vector2(dashCenter, centerZ + edge * edgeOffset));
                    if (horizontalEdgeLines.Add(edgeKey) && IsRoad(generator, edgeWorld.x, edgeWorld.z))
                        AddOrientedQuad(vertices, uv, paint, generator, parentPosition, edgeWorld,
                            Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg + 90f, 0f), .13f, 7.35f);
                }
            }
        }

        private static void AddOrientedQuad(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            DuskWorldGenerator generator, Vector3 parentPosition, Vector3 center, Quaternion rotation, float width, float length)
        {
            // Subdivide long markings so every vertex follows the terrain. A
            // single 7 m quad could chord below the analytic surface and vanish
            // beneath the rendered terrain mesh.
            int segments = Mathf.Max(1, Mathf.CeilToInt(length / 1.8f));
            int start = vertices.Count;
            Vector3 forward = rotation * Vector3.forward;
            Vector3 right = rotation * Vector3.right;
            for (int segment = 0; segment <= segments; segment++)
            {
                float along = Mathf.Lerp(-length * .5f, length * .5f, segment / (float)segments);
                for (int side = 0; side < 2; side++)
                {
                    float lateral = (side == 0 ? -width * .5f : width * .5f);
                    Vector3 world = center + forward * along + right * lateral;
                    world.y = generator.Height(world.x, world.z) + PaintOffset;
                    vertices.Add(world - parentPosition);
                    uv.Add(new Vector2(world.x, world.z));
                }
            }
            for (int segment = 0; segment < segments; segment++)
            {
                int a = start + segment * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                triangles.Add(a); triangles.Add(d); triangles.Add(b);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }
        }

        private static void AddGroundQuad(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            DuskWorldGenerator generator, Vector3 parentPosition, float x0, float z0, float x1, float z1,
            float heightOffset, float uvScale)
        {
            int start = vertices.Count;
            Vector2[] corners = { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 corner = corners[i];
                Vector3 point = new Vector3(corner.x, generator.Height(corner.x, corner.y) + heightOffset, corner.y);
                vertices.Add(point - parentPosition);
                uv.Add(corner * uvScale);
            }
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
            triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
        }

        // Axis-aligned box in chunk-local space (outward winding).
        private static void AddPropBox(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            Vector3 parentPosition, Vector3 centerWorld, Vector3 size)
        {
            Vector3 half = size * .5f;
            int start = vertices.Count;
            Vector3[] corners =
            {
                centerWorld + new Vector3(-half.x, -half.y, -half.z),
                centerWorld + new Vector3(half.x, -half.y, -half.z),
                centerWorld + new Vector3(half.x, -half.y, half.z),
                centerWorld + new Vector3(-half.x, -half.y, half.z),
                centerWorld + new Vector3(-half.x, half.y, -half.z),
                centerWorld + new Vector3(half.x, half.y, -half.z),
                centerWorld + new Vector3(half.x, half.y, half.z),
                centerWorld + new Vector3(-half.x, half.y, half.z)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                vertices.Add(corners[i] - parentPosition);
                uv.Add(new Vector2(corners[i].x, corners[i].z));
            }
            int[] tris =
            {
                0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6,
                0, 5, 1, 0, 4, 5, 1, 6, 2, 1, 5, 6,
                2, 7, 3, 2, 6, 7, 3, 4, 0, 3, 7, 4
            };
            for (int i = 0; i < tris.Length; i++) triangles.Add(start + tris[i]);
        }

        // Square-section beam between two world points (wire segments).
        private static void AddBeam(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            Vector3 parentPosition, Vector3 aWorld, Vector3 bWorld, float thickness)
        {
            Vector3 axis = bWorld - aWorld;
            if (axis.sqrMagnitude < 1e-6f) return;
            Vector3 forward = axis.normalized;
            Vector3 right = Vector3.Cross(forward, Vector3.up);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, forward).normalized;
            float h = thickness * .5f;
            int start = vertices.Count;
            Vector3[] offsets =
            {
                -right * h - up * h, right * h - up * h, right * h + up * h, -right * h + up * h
            };
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(aWorld + offsets[i] - parentPosition);
                uv.Add(new Vector2(aWorld.x, aWorld.z));
            }
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(bWorld + offsets[i] - parentPosition);
                uv.Add(new Vector2(bWorld.x, bWorld.z));
            }
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                triangles.Add(start + i); triangles.Add(start + 4 + i); triangles.Add(start + 4 + n);
                triangles.Add(start + i); triangles.Add(start + 4 + n); triangles.Add(start + n);
            }
        }

        // Tall narrow poplar crown: lathe of 5 rings, outward winding.
        private static void AddPoplarCanopy(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            Vector3 parentPosition, Vector3 baseWorld)
        {
            const int sides = 6;
            const int rings = 4;
            int start = vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float v01 = ring / (float)rings;
                float radius = .8f * Mathf.Sin(Mathf.PI * Mathf.Pow(v01, .75f));
                if (ring == rings) radius = .02f;
                float y = baseWorld.y + v01 * 5.4f;
                for (int side = 0; side < sides; side++)
                {
                    float angle = side / (float)sides * Mathf.PI * 2f + ring * .35f;
                    var point = new Vector3(
                        baseWorld.x + Mathf.Cos(angle) * radius,
                        y,
                        baseWorld.z + Mathf.Sin(angle) * radius);
                    vertices.Add(point - parentPosition);
                    uv.Add(new Vector2(point.x, point.z));
                }
            }
            for (int ring = 0; ring < rings; ring++)
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                int a = start + ring * sides + side, b = start + ring * sides + next;
                int d = start + (ring + 1) * sides + side, e = start + (ring + 1) * sides + next;
                triangles.Add(a); triangles.Add(b); triangles.Add(d);
                triangles.Add(b); triangles.Add(e); triangles.Add(d);
            }
        }

        private static Material LoadMaterial(string resourceName, Color fallbackColor)
        {
            Material material = Resources.Load<Material>("DuskRealism/" + resourceName);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var runtimeMaterial = new Material(shader) { name = "Dusk Street " + resourceName };
            if (runtimeMaterial.HasProperty("_BaseColor")) runtimeMaterial.SetColor("_BaseColor", fallbackColor);
            if (runtimeMaterial.HasProperty("_Color")) runtimeMaterial.SetColor("_Color", fallbackColor);
            runtimeMaterial.color = fallbackColor;
            return runtimeMaterial;
        }
    }
}

