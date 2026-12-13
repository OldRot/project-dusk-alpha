using System;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Math;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Pure deterministic world model shared by local and multiplayer clients.</summary>
    public sealed class DuskWorldGenerator
    {
        public const float WorldRadius = 4000f;
        private readonly DuskRandom random;

        public uint Seed { get; }
        public DuskWorldGenerator(uint seed) { Seed = seed; random = new DuskRandom(seed ^ 0xC2B2AE35u); }

        public float Height(float x, float z)
        {
            float height = NaturalHeight(x, z);
            // Cities need a continuous construction surface. Blend every nearby
            // district instead of switching at a nearest-centre boundary; each
            // weight reaches zero before its search radius, so there are no steps.
            float margin = DuskCityLayout.BlockSize * 3f;
            int centerX = Mathf.FloorToInt(x / DuskCityLayout.AnchorSpacing);
            int centerZ = Mathf.FloorToInt(z / DuskCityLayout.AnchorSpacing);
            const int searchRadius = 1;
            float weightedCityHeight = 0f;
            float totalWeight = 0f;
            float cityBlend = 0f;
            for (int dz = -searchRadius; dz <= searchRadius; dz++)
            {
                for (int dx = -searchRadius; dx <= searchRadius; dx++)
                {
                    if (!DuskCityLayout.TryCreateDistrict(Seed, centerX + dx, centerZ + dz, out DuskCityDistrict district)) continue;
                    float distance = Vector2.Distance(new Vector2(x, z), district.Center);
                    float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(district.Radius * .92f, district.Radius + margin, distance));
                    if (weight <= 0f) continue;
                    weightedCityHeight += NaturalHeight(district.Center.x, district.Center.y) * weight;
                    totalWeight += weight;
                    cityBlend = Mathf.Max(cityBlend, weight);
                }
            }
            if (totalWeight <= 0f) return height;
            return Mathf.Lerp(height, weightedCityHeight / totalWeight, cityBlend);
        }

        private static float NaturalHeight(float x, float z)
        {
            // Broad continental relief, sharp eroded ridges and a second mountain
            // octave create broad, believable ranges instead of noisy low hills.
            float continental = Mathf.PerlinNoise(x * .00042f + .17f, z * .00042f + .29f);
            float mass = Mathf.PerlinNoise(x * .00076f + 4.8f, z * .00076f - 2.1f);
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * .00078f + .63f, z * .00078f + .11f) - 1f);
            float ridge2 = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * .00162f - 3.4f, z * .00162f + 6.2f) - 1f);
            float detail = Mathf.PerlinNoise(x * .0055f, z * .0055f);
            float edge = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + z * z) / WorldRadius);
            edge = edge * edge * (3f - 2f * edge);
            float mountainMask = Mathf.SmoothStep(.36f, .88f, mass * .72f + continental * .42f);
            float height = 18f + continental * 105f + mountainMask * (ridge * ridge * 245f + ridge2 * ridge2 * 72f) + detail * 7f;
            height *= .82f + edge * .18f;

            // Wetlands are broad, gently graded basins rather than hard cliffs.
            float wetNoise = Mathf.PerlinNoise(x * .00072f + .91f, z * .00072f + .33f);
            float wetlandBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, .94f, wetNoise));
            height = Mathf.Lerp(height, Mathf.Min(height, 12f), wetlandBlend);

            // A continuous alpine pass cuts through the highest ranges. Its centre
            // follows a gentle curve, while the broad falloff keeps slopes walkable.
            float trailDistance = Mathf.Abs(z - TrailCenterZ(x));
            float trailMask = 1f - Mathf.SmoothStep(18f, 190f, trailDistance);
            float passHeight = 32f + Mathf.Sin(x * .00072f) * 6f + Mathf.PerlinNoise(x * .0025f, 17f) * 2f;
            return Mathf.Lerp(height, passHeight, trailMask * .92f);
        }

        public static float TrailCenterZ(float x) => 480f + Mathf.Sin((x + 3000f) / 6000f * Mathf.PI * 4f) * 170f;

        public bool IsNavigableTrail(float x, float z)
        {
            if (Mathf.Abs(x) > 3200f) return false;
            float distance = Mathf.Abs(z - TrailCenterZ(x));
            if (distance < 16f) return true;
            // Secondary trails connect the main pass to the northern wetlands.
            float secondary = Mathf.Abs(z + 280f - Mathf.Sin(x * .0011f) * 210f);
            return secondary < 12f;
        }

        public BiomeKind Biome(float x, float z)
        {
            if (Mathf.Sqrt(x * x + z * z) > WorldRadius * .82f) return BiomeKind.Ashland;
            float district = Mathf.PerlinNoise(x * .00045f + .71f, z * .00045f + .23f);
            if (district > .93f) return BiomeKind.Industrial;
            if (district < .045f) return BiomeKind.Ruins;
            float wet = Mathf.PerlinNoise(x * .00092f + .31f, z * .00092f + .87f);
            if (wet > .93f) return BiomeKind.Wetland;
            float height = Height(x, z);
            if (height > 155f) return BiomeKind.Highlands;
            // Forest is the default biome. Scrub and meadow only survive as
            // small clearings along the navigable trail network.
            float clearing = Mathf.PerlinNoise(x * .0026f + .42f, z * .0026f + .55f);
            if (IsNavigableTrail(x, z) && clearing > .55f) return BiomeKind.Meadow;
            return BiomeKind.Forest;
        }

        public bool IsWetland(float x, float z)
            => Mathf.PerlinNoise(x * .00092f + .31f, z * .00092f + .87f) > .93f;

        /// <summary>
        /// Returns the visual forest density at a location. Highlands remain a
        /// separate biome for terrain shape, but are still forested instead of
        /// becoming broad, lifeless rock fields.
        /// </summary>
        public float ForestDensity(float x, float z)
        {
            switch (Biome(x, z))
            {
                case BiomeKind.Forest: return 1f;
                case BiomeKind.Meadow: return .58f;
                case BiomeKind.Highlands:
                    return Mathf.Lerp(.82f, .48f, Mathf.InverseLerp(155f, 340f, Height(x, z)));
                case BiomeKind.Scrub: return .34f;
                case BiomeKind.Ruins: return .28f;
                case BiomeKind.Wetland: return .18f;
                case BiomeKind.Industrial: return 0f;
                case BiomeKind.Ashland: return .08f;
                default: return .9f;
            }
        }

        public bool IsRoad(float x, float z)
        {
            if (DuskSpawnProtection.IsProtected(x, z)) return false;
            // Only authored city streets count as roads. The former world-wide
            // ring/radial/cross-road masks carved enormous empty corridors through
            // the forest and were the main reason the landscape looked like desert.
            // City street masks apply only inside an actual urban footprint;
            // the layout helper also uses a margin for query/chunk purposes.
            bool cityStreet = IsUrban(x, z) && IsCityStreet(x, z);
            return cityStreet;
        }

        public bool IsCityStreet(float x, float z)
        {
            return DuskCityLayout.IsCityStreet(Seed, x, z);
        }

        public bool IsSettlement(float x, float z)
        {
            if (DuskSpawnProtection.IsProtected(x, z)) return false;
            float local = Mathf.PerlinNoise(x * .0035f + .19f, z * .0035f + .73f);
            return local > .97f || IsUrban(x, z);
        }

        public bool IsUrban(float x, float z)
        {
            return DuskCityLayout.IsUrban(Seed, x, z);
        }

        public bool IsResourceNode(float x, float z, ResourceKind kind)
        {
            if (DuskSpawnProtection.IsProtected(x, z)) return false;
            BiomeKind biome = Biome(x, z);
            float frequency = kind switch
            {
                ResourceKind.Wood => .72f, ResourceKind.Stone => .78f, ResourceKind.Scrap => .84f,
                ResourceKind.Fuel => .88f, ResourceKind.Water => .74f, ResourceKind.Herb => .81f,
                ResourceKind.Food => .77f, ResourceKind.Fiber => .79f, _ => .86f
            };
            float mask = Mathf.PerlinNoise(x * .007f + (int)kind * .13f, z * .007f - (int)kind * .09f);
            return mask > frequency && biome != BiomeKind.Industrial;
        }

        public Vector3 FindSafeSpawn()
        {
            // Keep the deterministic opening location at the world origin while
            // the protected reservation itself contains no authored world content.
            return new Vector3(0f, Height(0f, 0f) + 2f, 0f);
        }
    }
}


