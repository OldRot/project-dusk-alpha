using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Builds dense, solid multi-storey city blocks for a streamed chunk.</summary>
    public static class DuskCityBuilder
    {
        private class MeshBuffer
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();
        }

        private const float FoundationLift = 1.1f; // wall base above the highest footprint corner
        private const float FoundationSink = .8f;  // skirt below the lowest footprint corner

        public static int Build(Transform parent, DuskWorldGenerator generator, int cx, int cz, Material material,
            DuskApprovedAssetLibrary.ApprovedMesh approvedBuilding = null, DuskVillageBuildingSet village = null)
        {
            if (generator == null || parent == null) return 0;
            float minX = cx * 128f;
            float minZ = cz * 128f;
            var districts = new List<DuskCityDistrict>();
            DuskCityLayout.CollectDistrictsForBounds(generator.Seed, minX, minX + 128f, minZ, minZ + 128f, districts);
            if (districts.Count == 0) return 0;

            DuskCityStreetBuilder.Build(parent, generator, cx, cz);
            var visuals = new MeshBuffer();
            var collision = new MeshBuffer();
            var approvedInstances = new List<Matrix4x4>();
            var villageInstances = new Dictionary<DuskApprovedAssetLibrary.ApprovedMesh, List<Matrix4x4>>();
            int totalBuildings = 0;
            for (int i = 0; i < districts.Count; i++)
            {
                BuildDistrict(parent, districts[i], generator, minX, minZ, visuals, collision, approvedBuilding, approvedInstances,
                    village, villageInstances, out int buildingCount);
                totalBuildings += buildingCount;
            }
            if (approvedBuilding != null && approvedInstances.Count > 0)
                DuskApprovedAssetLibrary.CreateRenderers(parent, approvedBuilding, approvedInstances, $"Approved City Buildings {cx}_{cz}");
            foreach (var pair in villageInstances)
                DuskApprovedAssetLibrary.CreateRenderers(parent, pair.Key, pair.Value, $"Baraka City Buildings {cx}_{cz}");
            if (approvedBuilding == null && villageInstances.Count == 0 && visuals.Vertices.Count > 0)
            {
                Mesh visualMesh = CreateMesh($"City Visuals_{cx}_{cz}", visuals);
                var visualObject = new GameObject("Dense City Buildings");
                visualObject.transform.SetParent(parent, false);
                visualObject.AddComponent<MeshFilter>().sharedMesh = visualMesh;
                MeshRenderer renderer = visualObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // The collision mesh contains only closed building volumes. It has no
            // doorway openings, so every city building remains inaccessible.
            Mesh collisionMesh = CreateMesh($"City Collision_{cx}_{cz}", collision);
            var collisionObject = new GameObject("Solid City Collision");
            collisionObject.transform.SetParent(parent, false);
            MeshCollider collider = collisionObject.AddComponent<MeshCollider>();
            collider.sharedMesh = collisionMesh;
            collider.convex = false;
            return totalBuildings;
        }

        private static void BuildDistrict(Transform parent, in DuskCityDistrict district, DuskWorldGenerator generator, float minX, float minZ, MeshBuffer visuals, MeshBuffer collision,
            DuskApprovedAssetLibrary.ApprovedMesh approvedBuilding, List<Matrix4x4> approvedInstances,
            DuskVillageBuildingSet village, Dictionary<DuskApprovedAssetLibrary.ApprovedMesh, List<Matrix4x4>> villageInstances, out int buildingCount)
        {
            Vector2 worldMin = new Vector2(minX, minZ);
            Vector2 worldMax = new Vector2(minX + 128f, minZ + 128f);
            Vector2 localMin = DuskCityLayout.WorldToLocal(district, worldMin);
            Vector2 localMax = DuskCityLayout.WorldToLocal(district, worldMax);
            int minBlockX = Mathf.FloorToInt(Mathf.Min(localMin.x, localMax.x) / DuskCityLayout.BlockSize) - 1;
            int maxBlockX = Mathf.CeilToInt(Mathf.Max(localMin.x, localMax.x) / DuskCityLayout.BlockSize) + 1;
            int minBlockZ = Mathf.FloorToInt(Mathf.Min(localMin.y, localMax.y) / DuskCityLayout.BlockSize) - 1;
            int maxBlockZ = Mathf.CeilToInt(Mathf.Max(localMin.y, localMax.y) / DuskCityLayout.BlockSize) + 1;
            buildingCount = 0;
            for (int blockZ = minBlockZ; blockZ <= maxBlockZ; blockZ++)
            for (int blockX = minBlockX; blockX <= maxBlockX; blockX++)
            {
                float blockLocalX = blockX * DuskCityLayout.BlockSize;
                float blockLocalZ = blockZ * DuskCityLayout.BlockSize;
                Vector2 blockCenterWorld = DuskCityLayout.LocalToWorld(district, new Vector2(blockLocalX, blockLocalZ));
                if ((blockCenterWorld - district.Center).sqrMagnitude > district.Radius * district.Radius) continue;
                for (int plotZ = 0; plotZ < DuskCityLayout.PlotsPerBlockAxis; plotZ++)
                for (int plotX = 0; plotX < DuskCityLayout.PlotsPerBlockAxis; plotX++)
                {
                    uint plotHash = Hash((uint)(blockX + 4096), (uint)(blockZ + 4096), (uint)(plotX + 16), (uint)(plotZ + 16), district.Seed);
                    float chance = (hash01(plotHash, 0u) & 1023u) / 1024f;
                    if (chance > .88f) continue;
                    float jitterX = (Hash01(plotHash, 1u) - .5f) * 4f;
                    float jitterZ = (Hash01(plotHash, 2u) - .5f) * 4f;
                    float plotSpacing = DuskCityLayout.BlockSize / DuskCityLayout.PlotsPerBlockAxis;
                    float localX = blockLocalX + (plotX + .5f) * plotSpacing + jitterX;
                    float localZ = blockLocalZ + (plotZ + .5f) * plotSpacing + jitterZ;
                    Vector2 world = DuskCityLayout.LocalToWorld(district, new Vector2(localX, localZ));
                    if ((world - district.Center).sqrMagnitude > district.Radius * district.Radius) continue;
                    // Assign each building to exactly one chunk by its center.
                    // Geometry may cross a chunk seam, but it is never duplicated.
                    if (world.x < minX || world.x >= minX + 128f || world.y < minZ || world.y >= minZ + 128f) continue;
                    Vector2 local = new Vector2(world.x - minX, world.y - minZ);
                    if (BuildBuilding(parent, generator, district, world, local, plotHash, visuals, collision, approvedBuilding, approvedInstances,
                        village, villageInstances)) buildingCount++;
                }
            }
        }

        private static bool BuildBuilding(Transform parent, DuskWorldGenerator generator, in DuskCityDistrict district, Vector2 world, Vector2 local, uint plotHash, MeshBuffer visuals, MeshBuffer collision,
            DuskApprovedAssetLibrary.ApprovedMesh approvedBuilding, List<Matrix4x4> approvedInstances,
            DuskVillageBuildingSet village = null, Dictionary<DuskApprovedAssetLibrary.ApprovedMesh, List<Matrix4x4>> villageInstances = null)
        {
            float centerFactor = 1f - Mathf.Clamp01((world - district.Center).magnitude / district.Radius);
            // The full plot grid is used inside the core. At the fringe a few
            // plots remain vacant, producing a natural dense-to-open gradient.
            if (centerFactor < .42f && (hash01(plotHash, 8u) & 3u) == 0u) return false;
            // Low-rise Anatolian town fabric: two to four storeys, deep tiled
            // eaves and restrained upper-floor balconies. Tall generic office
            // blocks made the districts read like a modern business park.
            float floors = 2f + Mathf.Floor(Hash01(plotHash, 3u) * (1.8f + centerFactor * 1.2f));
            float floorHeight = 3.15f;
            float width = Mathf.Lerp(13f, 25f, Hash01(plotHash, 4u));
            float depth = Mathf.Lerp(12f, 23f, Hash01(plotHash, 5u));
            float rotation = district.Rotation + (Hash01(plotHash, 6u) - .5f) * .14f;
            float height = floors * floorHeight;
            // Slope-aware base: the floor sits at the highest footprint corner and
            // the foundation skirt reaches below the lowest corner. On a hill the
            // building no longer floats on one side or sinks on the other.
            FootprintRange(generator, world, width, depth, rotation, out float lowestCorner, out float highestCorner);
            float floorLevel = highestCorner + FoundationLift;
            float foundationBottom = lowestCorner - FoundationSink;
            float foundationHeight = floorLevel - foundationBottom;
            Vector3 center = new Vector3(local.x, floorLevel + height * .5f, local.y);
            Color facade = FacadeColor(plotHash, centerFactor);
            Color roof = Color.Lerp(facade, new Color(.48f, .205f, .105f), .72f);

            if (village != null && village.IsValid && villageInstances != null)
            {
                int variant = (int)(plotHash % (uint)village.Visuals.Count);
                var asset = village.Visuals[variant];
                float uniformScale = Mathf.Lerp(.92f, 1.32f, Hash01(plotHash, 11u));
                Matrix4x4 placement = Matrix4x4.TRS(new Vector3(local.x, highestCorner + .025f, local.y),
                    Quaternion.Euler(0f, -rotation * Mathf.Rad2Deg, 0f), Vector3.one * uniformScale);
                if (!villageInstances.TryGetValue(asset, out var instances))
                {
                    instances = new List<Matrix4x4>();
                    villageInstances.Add(asset, instances);
                }
                instances.Add(placement);
                DuskApprovedAssetLibrary.CreateCollision(parent, village.Colliders[variant], placement, $"Baraka Collision {plotHash}");
                return true;
            }

            AddClosedBox(collision, new Vector3(local.x, floorLevel + (height - foundationHeight) * .5f, local.y), new Vector3(width, height + foundationHeight, depth), rotation, Color.white);
            if (approvedBuilding != null)
            {
                Vector3 scale = new Vector3(
                    width / Mathf.Max(.01f, approvedBuilding.Size.x),
                    (height + foundationHeight) / Mathf.Max(.01f, approvedBuilding.Size.y),
                    depth / Mathf.Max(.01f, approvedBuilding.Size.z));
                approvedInstances.Add(Matrix4x4.TRS(
                    new Vector3(local.x, foundationBottom, local.y), Quaternion.Euler(0f, -rotation * Mathf.Rad2Deg, 0f), scale));
                return true;
            }

            AddClosedBox(visuals, new Vector3(local.x, (foundationBottom + floorLevel) * .5f, local.y), new Vector3(width + .35f, foundationHeight, depth + .35f), rotation, new Color(.19f, .18f, .16f));
            AddClosedBox(visuals, center, new Vector3(width, height, depth), rotation, facade);
            float roofHeight = Mathf.Clamp(depth * .38f, 1.2f, 2.8f);
            AddGableRoof(visuals, new Vector3(local.x, floorLevel + height, local.y),
                width + .7f, depth + .7f, roofHeight, rotation, roof);
            // chimney on the ridge (offset along local x)
            Vector2 chimneyLocal = new Vector2(local.x + Mathf.Cos(rotation) * width * .26f,
                local.y + Mathf.Sin(rotation) * width * .26f);
            AddBox(visuals, new Vector3(chimneyLocal.x, floorLevel + height + roofHeight * .72f, chimneyLocal.y),
                new Vector3(.55f, 1.5f, .55f), rotation, new Color(.32f, .26f, .22f));
            // Window bands are deliberately visual-only. The collision shell has
            // no openings, therefore a player cannot enter a building.
            int windowRows = Mathf.Max(1, Mathf.RoundToInt(floors - 1f));
            for (int row = 0; row < windowRows; row++)
            {
                float y = floorLevel + floorHeight * (row + .72f);
                AddWindowBand(visuals, new Vector3(local.x, y, local.y), width, depth, rotation, plotHash, row);
            }
            // A restrained timber balcony is common on upper floors of Turkish
            // town houses. It is visual-only and does not enlarge the solid
            // collision shell.
            if (floors >= 3f && Hash01(plotHash, 13u) < .58f)
            {
                float balconyY = floorLevel + floorHeight * (floors - 1.42f);
                float balconyWidth = width * .58f;
                Vector3 balconyCenter = RotateOffset(new Vector3(local.x, balconyY, local.y),
                    new Vector3(0f, 0f, -depth * .5f - .58f), rotation);
                AddBox(visuals, balconyCenter, new Vector3(balconyWidth, .16f, 1.25f), rotation,
                    new Color(.22f, .16f, .105f));
                Vector3 railCenter = RotateOffset(new Vector3(local.x, balconyY + .82f, local.y),
                    new Vector3(0f, 0f, -depth * .5f - 1.13f), rotation);
                AddBox(visuals, railCenter, new Vector3(balconyWidth, .10f, .10f), rotation,
                    new Color(.17f, .115f, .075f));
                for (int post = -2; post <= 2; post++)
                {
                    Vector3 postCenter = RotateOffset(new Vector3(local.x, balconyY + .46f, local.y),
                        new Vector3(post * balconyWidth * .22f, 0f, -depth * .5f - 1.13f), rotation);
                    AddBox(visuals, postCenter, new Vector3(.085f, .72f, .085f), rotation,
                        new Color(.17f, .115f, .075f));
                }
            }

            // Door on the front face (+ porch roof above it).
            Vector3 doorCenter = RotateOffset(new Vector3(local.x, floorLevel + 1.15f, local.y),
                new Vector3(0f, 0f, -depth * .5f - .04f), rotation);
            AddBox(visuals, doorCenter, new Vector3(1.8f, 2.3f, .14f), rotation, new Color(.16f, .10f, .06f));
            Vector3 porchBase = RotateOffset(new Vector3(local.x, floorLevel + 2.35f, local.y),
                new Vector3(0f, 0f, -depth * .5f - .55f), rotation);
            AddGableRoof(visuals, porchBase, 2.6f, 1.3f, .55f, rotation + Mathf.PI * .5f, roof);
            return true;
        }

        /// <summary>Samples the terrain at the four footprint corners and the center.</summary>
        private static void FootprintRange(DuskWorldGenerator generator, Vector2 world, float width, float depth, float rotation, out float lowest, out float highest)
        {
            float sin = Mathf.Sin(rotation);
            float cos = Mathf.Cos(rotation);
            lowest = generator.Height(world.x, world.y);
            highest = lowest;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float ox = sx * width * .5f;
                float oz = sz * depth * .5f;
                float wx = world.x + ox * cos - oz * sin;
                float wz = world.y + ox * sin + oz * cos;
                float h = generator.Height(wx, wz);
                if (h < lowest) lowest = h;
                if (h > highest) highest = h;
            }
        }

        private static void AddWindowBand(MeshBuffer buffer, Vector3 center, float width, float depth, float rotation, uint plotHash, int row)
        {
            // Individual windows (not office bands): some lit warm at dusk.
            float bandHeight = .95f;
            float frontZ = -depth * .5f - .035f;
            float backZ = depth * .5f + .035f;
            for (int i = -1; i <= 1; i++)
            {
                Color glass = Hash01(plotHash, (uint)(20 + row * 7 + (i + 1) * 3)) < .38f
                    ? new Color(1f, .82f, .48f)
                    : new Color(.16f, .26f, .30f);
                float x = i * width * .27f;
                AddBox(buffer, RotateOffset(center, new Vector3(x, 0f, frontZ), rotation), new Vector3(width * .17f, bandHeight, .08f), rotation, glass);
                AddBox(buffer, RotateOffset(center, new Vector3(x, 0f, backZ), rotation), new Vector3(width * .17f, bandHeight, .08f), rotation, glass);
                // shutters flanking front windows (reference-style timber shutters)
                Color shutter = new Color(.13f, .17f, .22f);
                AddBox(buffer, RotateOffset(center, new Vector3(x - width * .115f, 0f, frontZ), rotation), new Vector3(width * .045f, bandHeight, .06f), rotation, shutter);
                AddBox(buffer, RotateOffset(center, new Vector3(x + width * .115f, 0f, frontZ), rotation), new Vector3(width * .045f, bandHeight, .06f), rotation, shutter);
            }
            for (int i = 0; i < 2; i++)
            {
                Color glass = Hash01(plotHash, (uint)(40 + row * 5 + i)) < .38f
                    ? new Color(1f, .82f, .48f)
                    : new Color(.16f, .26f, .30f);
                float z = (i == 0 ? -.2f : .2f) * depth;
                AddBox(buffer, RotateOffset(center, new Vector3(-width * .5f - .035f, 0f, z), rotation), new Vector3(.08f, bandHeight, depth * .16f), rotation, glass);
                AddBox(buffer, RotateOffset(center, new Vector3(width * .5f + .035f, 0f, z), rotation), new Vector3(.08f, bandHeight, depth * .16f), rotation, glass);
            }
        }

        private static Vector3 RotateOffset(Vector3 center, Vector3 offset, float rotation)
        {
            float sin = Mathf.Sin(rotation);
            float cos = Mathf.Cos(rotation);
            return center + new Vector3(offset.x * cos - offset.z * sin, offset.y, offset.x * sin + offset.z * cos);
        }

        private static Color FacadeColor(uint plotHash, float centerFactor)
        {
            Color[] palette =
            {
                new Color(.48f, .40f, .32f), new Color(.42f, .40f, .36f),
                new Color(.52f, .44f, .33f), new Color(.45f, .37f, .30f),
                new Color(.50f, .46f, .38f)
            };
            Color color = palette[Mathf.Clamp((int)(Hash01(plotHash, 7u) * palette.Length), 0, palette.Length - 1)];
            color *= 1.9f;
            return Color.Lerp(color, new Color(.56f, .52f, .46f), centerFactor * .18f);
        }

        // Pitched prism roof: ridge along local X, slopes falling to ±Z eaves,
        // triangular gables at ±X ends. baseCenter is the eave line center.
        // The two roof planes are closed, thick panels instead of single-sided
        // triangles. A single triangular slope was fragile in URP: depending on
        // the chunk's view angle it could be back-face culled and read as a dark
        // detached spike floating above the building.
        private static void AddGableRoof(MeshBuffer buffer, Vector3 baseCenter, float width, float depth, float roofHeight, float rotation, Color color)
        {
            Vector3 right = new Vector3(Mathf.Cos(rotation), 0f, Mathf.Sin(rotation));
            Vector3 forward = new Vector3(-Mathf.Sin(rotation), 0f, Mathf.Cos(rotation));
            Vector3 P(Vector3 local) => baseCenter + right * local.x + Vector3.up * local.y + forward * local.z;
            float hx = width * .5f, hz = depth * .5f;
            float panelLength = Mathf.Sqrt(roofHeight * roofHeight + hz * hz);
            const float thickness = .24f;

            // Back slope (-Z eave to ridge). The outward normal points up and -Z.
            Vector3 backNormal = (Vector3.up * hz - forward * roofHeight).normalized;
            Vector3 backOuterCenter = P(new Vector3(0f, roofHeight * .5f, -hz * .5f));
            Vector3 backCenter = backOuterCenter - backNormal * (thickness * .5f);
            Vector3 backForward = Vector3.Cross(right, backNormal).normalized;
            AddOrientedBox(buffer, backCenter, new Vector3(width, thickness, panelLength),
                right, backNormal, backForward, color);

            // Front slope (+Z eave to ridge). The outward normal points up and +Z.
            Vector3 frontNormal = (Vector3.up * hz + forward * roofHeight).normalized;
            Vector3 frontOuterCenter = P(new Vector3(0f, roofHeight * .5f, hz * .5f));
            Vector3 frontCenter = frontOuterCenter - frontNormal * (thickness * .5f);
            Vector3 frontForward = Vector3.Cross(right, frontNormal).normalized;
            AddOrientedBox(buffer, frontCenter, new Vector3(width, thickness, panelLength),
                right, frontNormal, frontForward, color);

            // Close the visible gable ends. Their winding faces outward along ±X.
            AddGableEnd(buffer, P(new Vector3(-hx, 0f, -hz)), P(new Vector3(-hx, 0f, hz)),
                P(new Vector3(-hx, roofHeight, 0f)), color);
            AddGableEnd(buffer, P(new Vector3(hx, 0f, hz)), P(new Vector3(hx, 0f, -hz)),
                P(new Vector3(hx, roofHeight, 0f)), color);
        }

        private static void AddGableEnd(MeshBuffer buffer, Vector3 eaveA, Vector3 eaveB, Vector3 ridge, Color color)
        {
            int start = buffer.Vertices.Count;
            buffer.Vertices.Add(eaveA);
            buffer.Vertices.Add(eaveB);
            buffer.Vertices.Add(ridge);
            for (int i = 0; i < 3; i++) buffer.Colors.Add(color);
            buffer.Triangles.Add(start);
            buffer.Triangles.Add(start + 1);
            buffer.Triangles.Add(start + 2);
        }

        private static void AddOrientedBox(MeshBuffer buffer, Vector3 center, Vector3 size,
            Vector3 right, Vector3 up, Vector3 forward, Color color)
        {
            Vector3 half = size * .5f;
            int start = buffer.Vertices.Count;
            buffer.Vertices.Add(center - right * half.x - forward * half.z - up * half.y);
            buffer.Vertices.Add(center + right * half.x - forward * half.z - up * half.y);
            buffer.Vertices.Add(center + right * half.x + forward * half.z - up * half.y);
            buffer.Vertices.Add(center - right * half.x + forward * half.z - up * half.y);
            buffer.Vertices.Add(center - right * half.x - forward * half.z + up * half.y);
            buffer.Vertices.Add(center + right * half.x - forward * half.z + up * half.y);
            buffer.Vertices.Add(center + right * half.x + forward * half.z + up * half.y);
            buffer.Vertices.Add(center - right * half.x + forward * half.z + up * half.y);
            for (int i = 0; i < 8; i++) buffer.Colors.Add(color);
            int[] triangles =
            {
                0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6,
                0, 5, 1, 0, 4, 5, 1, 6, 2, 1, 5, 6,
                2, 7, 3, 2, 6, 7, 3, 4, 0, 3, 7, 4
            };
            for (int i = 0; i < triangles.Length; i++) buffer.Triangles.Add(start + triangles[i]);
        }

        private static void AddClosedBox(MeshBuffer buffer, Vector3 center, Vector3 size, float rotation, Color color)
        {
            AddBox(buffer, center, size, rotation, color);
        }

        private static void AddBox(MeshBuffer buffer, Vector3 center, Vector3 size, float rotation, Color color)
        {
            Vector3 right = new Vector3(Mathf.Cos(rotation), 0f, Mathf.Sin(rotation));
            Vector3 forward = new Vector3(-Mathf.Sin(rotation), 0f, Mathf.Cos(rotation));
            Vector3 half = size * .5f;
            int start = buffer.Vertices.Count;
            buffer.Vertices.Add(center - right * half.x - forward * half.z - Vector3.up * half.y);
            buffer.Vertices.Add(center + right * half.x - forward * half.z - Vector3.up * half.y);
            buffer.Vertices.Add(center + right * half.x + forward * half.z - Vector3.up * half.y);
            buffer.Vertices.Add(center - right * half.x + forward * half.z - Vector3.up * half.y);
            buffer.Vertices.Add(center - right * half.x - forward * half.z + Vector3.up * half.y);
            buffer.Vertices.Add(center + right * half.x - forward * half.z + Vector3.up * half.y);
            buffer.Vertices.Add(center + right * half.x + forward * half.z + Vector3.up * half.y);
            buffer.Vertices.Add(center - right * half.x + forward * half.z + Vector3.up * half.y);
            for (int i = 0; i < 8; i++) buffer.Colors.Add(color);
            // Outward winding (previous order pointed normals inward: tops lit
            // from below and faces culled from outside).
            int[] triangles =
            {
                0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6,
                0, 5, 1, 0, 4, 5, 1, 6, 2, 1, 5, 6,
                2, 7, 3, 2, 6, 7, 3, 4, 0, 3, 7, 4
            };
            for (int i = 0; i < triangles.Length; i++) buffer.Triangles.Add(start + triangles[i]);
        }

        private static Mesh CreateMesh(string name, MeshBuffer buffer)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(buffer.Vertices);
            mesh.SetColors(buffer.Colors);
            mesh.SetTriangles(buffer.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static uint Hash(uint x, uint z, uint plotX, uint plotZ, uint seed)
        {
            uint h = x * 0x8DA6B343u ^ z * 0xD8163841u ^ plotX * 0xCBF29CE4u ^ plotZ * 0x165667B1u ^ seed;
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return h;
        }

        private static uint hash01(uint value, uint salt)
        {
            uint h = value ^ (salt * 0x9E3779B9u);
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return h;
        }

        private static float Hash01(uint value, uint salt)
        {
            return (hash01(value, salt) & 0x00FFFFFFu) / 16777216f;
        }
    }
}


