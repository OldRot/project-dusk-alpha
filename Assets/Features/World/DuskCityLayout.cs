using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Deterministic district and plot layout shared by every client.</summary>
    public readonly struct DuskCityDistrict
    {
        public readonly Vector2 Center;
        public readonly float Radius;
        public readonly float Rotation;
        public readonly uint Seed;
        public readonly int CellX;
        public readonly int CellZ;

        public DuskCityDistrict(Vector2 center, float radius, float rotation, uint seed, int cellX, int cellZ)
        {
            Center = center;
            Radius = radius;
            Rotation = rotation;
            Seed = seed;
            CellX = cellX;
            CellZ = cellZ;
        }
    }

    /// <summary>
    /// Places dense city districts throughout the world. City centers use a coarse
    /// jittered lattice so they are reproducible and cover every direction without
    /// looking like an obvious checkerboard.
    /// </summary>
    public static class DuskCityLayout
    {
        public const float AnchorSpacing = 900f;
        public const float BlockSize = 78f;
        public const float StreetWidth = 13f;
        public const int PlotsPerBlockAxis = 2;

        private const uint AnchorSalt = 0xA53C9E17u;
        private const uint DistrictSalt = 0x7F4A7C15u;
        private const float MinimumRadius = 240f;
        private const float MaximumRadius = 285f;

        public static bool TryGetDistrict(uint seed, float x, float z, out DuskCityDistrict district, float margin = 0f)
        {
            return TryFindDistrict(seed, x, z, margin, out district);
        }

        public static bool IsUrban(uint seed, float x, float z)
        {
            if (!TryFindDistrict(seed, x, z, 0f, out DuskCityDistrict district)) return false;
            float radius = district.Radius * .92f;
            return (new Vector2(x, z) - district.Center).sqrMagnitude <= radius * radius;
        }

        public static bool IsCityStreet(uint seed, float x, float z)
        {
            if (!TryFindDistrict(seed, x, z, BlockSize, out DuskCityDistrict district)) return false;
            Vector2 local = Rotate(new Vector2(x, z) - district.Center, -district.Rotation);
            float blockX = Mathf.Abs(Mathf.Repeat(local.x, BlockSize) - BlockSize * .5f);
            float blockZ = Mathf.Abs(Mathf.Repeat(local.y, BlockSize) - BlockSize * .5f);
            return blockX >= BlockSize * .5f - StreetWidth * .5f ||
                   blockZ >= BlockSize * .5f - StreetWidth * .5f;
        }

        public static void CollectDistrictsForBounds(uint seed, float minX, float maxX, float minZ, float maxZ, List<DuskCityDistrict> output)
        {
            output.Clear();
            int minCellX = Mathf.FloorToInt(minX / AnchorSpacing) - 1;
            int maxCellX = Mathf.FloorToInt(maxX / AnchorSpacing) + 1;
            int minCellZ = Mathf.FloorToInt(minZ / AnchorSpacing) - 1;
            int maxCellZ = Mathf.FloorToInt(maxZ / AnchorSpacing) + 1;
            for (int cz = minCellZ; cz <= maxCellZ; cz++)
            for (int cx = minCellX; cx <= maxCellX; cx++)
            {
                if (!TryCreateDistrict(seed, cx, cz, out DuskCityDistrict district)) continue;
                float radius = district.Radius + BlockSize;
                if (district.Center.x + radius < minX || district.Center.x - radius > maxX ||
                    district.Center.y + radius < minZ || district.Center.y - radius > maxZ) continue;
                output.Add(district);
            }
        }

        public static Vector2 LocalToWorld(in DuskCityDistrict district, Vector2 local)
        {
            return district.Center + Rotate(local, district.Rotation);
        }

        public static Vector2 WorldToLocal(in DuskCityDistrict district, Vector2 world)
        {
            return Rotate(world - district.Center, -district.Rotation);
        }

        private static bool TryFindDistrict(uint seed, float x, float z, float margin, out DuskCityDistrict district)
        {
            district = default;
            float bestDistance = float.PositiveInfinity;
            int cellX = Mathf.FloorToInt(x / AnchorSpacing);
            int cellZ = Mathf.FloorToInt(z / AnchorSpacing);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!TryCreateDistrict(seed, cellX + dx, cellZ + dz, out DuskCityDistrict candidate)) continue;
                float distance = (new Vector2(x, z) - candidate.Center).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                district = candidate;
            }
            if (float.IsPositiveInfinity(bestDistance)) return false;
            float influence = district.Radius + margin;
            return bestDistance <= influence * influence;
        }

        internal static bool TryCreateDistrict(uint seed, int cellX, int cellZ, out DuskCityDistrict district)
        {
            district = default;
            uint anchorHash = Hash((uint)(cellX + 32768), (uint)(cellZ + 32768), seed ^ AnchorSalt);
            // Cities are deliberate landmarks separated by broad wilderness.
            // A sparse anchor distribution keeps the forest as the dominant
            // biome while preserving cities in every region.
            if ((anchorHash & 1023u) >= 640u) return false;
            Vector2 cellCenter = new Vector2((cellX + .5f) * AnchorSpacing, (cellZ + .5f) * AnchorSpacing);
            Vector2 jitter = new Vector2(Hash01(anchorHash, 1u) * 220f - 110f, Hash01(anchorHash, 2u) * 220f - 110f);
            Vector2 center = cellCenter + jitter;
            float radius = Mathf.Lerp(MinimumRadius, MaximumRadius, Hash01(anchorHash, 3u));
            // The whole city footprint must remain outside the protected spawn.
            // This is stricter than only moving the center beyond 1.4 km.
            if (!DuskSpawnProtection.IsCityCenterAllowed(center, radius)) return false;
            float rotation = Hash01(anchorHash, 4u) * Mathf.PI;
            district = new DuskCityDistrict(center, radius, rotation, HashMix(anchorHash, 5u, DistrictSalt), cellX, cellZ);
            return true;
        }

        private static uint Hash(uint x, uint z, uint salt)
        {
            uint h = x * 0x8DA6B343u ^ z * 0xD8163841u ^ salt;
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return h;
        }

        private static uint HashMix(uint value, uint salt, uint extra)
        {
            return Hash(value ^ salt, extra, salt);
        }

        private static float Hash01(uint value, uint salt)
        {
            return (Hash(value, salt, salt) & 0x00FFFFFFu) / 16777216f;
        }

        private static Vector2 Rotate(Vector2 value, float radians)
        {
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
        }
    }
}


