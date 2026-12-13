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
        private const float RoadOffset = .065f;
        private const float SidewalkOffset = .17f;
        private const float PaintOffset = .085f;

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
                        worldX + CellSize * .5f, worldZ + CellSize * .5f, verticalDashes, horizontalDashes);
                }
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
                LoadMaterial("RoadMarking", new Color(.78f, .70f, .48f))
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
            HashSet<Vector4> verticalDashes, HashSet<Vector4> horizontalDashes)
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
                        Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg, 0f), .18f, 3.4f);
            }
            dashIndex = Mathf.Floor(local.x / 8f);
            dashCenter = dashIndex * 8f + 2f;
            if (distanceZ < 1.2f && distanceX > DuskCityLayout.StreetWidth * .5f + 1f && Mathf.Abs(local.x - dashCenter) < 1.25f)
            {
                var key = new Vector4(district.Center.x, district.Center.y, centerZ, dashIndex);
                Vector3 world = DuskCityLayout.LocalToWorld(district, new Vector2(dashCenter, centerZ));
                if (horizontalDashes.Add(key) && IsRoad(generator, world.x, world.z))
                    AddOrientedQuad(vertices, uv, paint, generator, parentPosition, world,
                        Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg + 90f, 0f), .18f, 3.4f);
            }
        }

        private static void AddOrientedQuad(List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
            DuskWorldGenerator generator, Vector3 parentPosition, Vector3 center, Quaternion rotation, float width, float length)
        {
            int start = vertices.Count;
            Vector3[] corners =
            {
                new Vector3(-width * .5f, 0f, -length * .5f), new Vector3(width * .5f, 0f, -length * .5f),
                new Vector3(width * .5f, 0f, length * .5f), new Vector3(-width * .5f, 0f, length * .5f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 world = center + rotation * corners[i];
                world.y = generator.Height(world.x, world.z) + PaintOffset;
                vertices.Add(world - parentPosition);
                uv.Add(new Vector2(world.x, world.z));
            }
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
            triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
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

        private static Material LoadMaterial(string resourceName, Color fallbackColor)
        {
            Material material = Resources.Load<Material>("DuskRealism/" + resourceName);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { name = "Dusk Street " + resourceName, color = fallbackColor };
        }
    }
}

