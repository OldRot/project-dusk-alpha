using System;
using System.Collections.Generic;
using DuskCore.Runtime;
using DuskCore.Types;
using DuskFeatures.Campfire;
using DuskFeatures.Player;
using DuskFeatures.World;
using DuskInfrastructure.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    public enum DuskMapLegendKind
    {
        Biome,
        Contour,
        Road,
        Trail,
        City,
        Campfire,
        Camp,
        Player
    }

    /// <summary>One truthful item shown in the map legend.</summary>
    public readonly struct DuskMapLegendEntry
    {
        public readonly string Label;
        public readonly Color Color;
        public readonly DuskMapLegendKind Kind;
        public readonly string Glyph;

        public DuskMapLegendEntry(string label, Color color, DuskMapLegendKind kind, string glyph = "")
        {
            Label = label;
            Color = color;
            Kind = kind;
            Glyph = glyph;
        }
    }

    /// <summary>A square map viewport expressed in the local space of its available frame.</summary>
    public readonly struct DuskMapSquareViewport
    {
        public readonly Vector2 Center;
        public readonly float Side;

        public Rect Bounds => new Rect(Center.x - Side * .5f, Center.y - Side * .5f, Side, Side);
        public bool IsSquare => Mathf.Abs(Bounds.width - Bounds.height) <= .001f;

        public DuskMapSquareViewport(Vector2 center, float side)
        {
            Center = center;
            Side = Mathf.Max(0f, side);
        }
    }

    /// <summary>
    /// Pure cartography helpers and deterministic map raster generation shared by the panel and EditMode tests.
    /// </summary>
    public static class DuskMapCartography
    {
        public const int WorldTextureSize = 512;
        public const int LocalTextureSize = 256;
        public const float MapFramePadding = 12f;

        private const int WorldTerrainSampleSize = 256;
        private const float WorldMinorContourInterval = 25f;
        private const float WorldMajorContourInterval = 100f;
        private const float LocalMinorContourInterval = 10f;
        private const float LocalMajorContourInterval = 40f;

        private static readonly Color Paper = new Color(.82f, .71f, .51f, 1f);
        private static readonly Color Ink = new Color(.18f, .135f, .095f, 1f);
        private static readonly Color MajorContourInk = new Color(.25f, .18f, .115f, 1f);
        private static readonly Color CityWash = new Color(.55f, .39f, .235f, 1f);
        private static readonly Color StreetInk = new Color(.22f, .16f, .115f, 1f);
        private static readonly Color MainTrailInk = new Color(.48f, .235f, .075f, 1f);
        private static readonly Color SecondaryTrailInk = new Color(.61f, .35f, .11f, 1f);

        private static readonly DuskMapLegendEntry[] Legend =
        {
            new DuskMapLegendEntry("ORMAN", new Color(.34f, .43f, .25f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("ÇAYIR", new Color(.48f, .55f, .27f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("SULAK ALAN", new Color(.29f, .42f, .40f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("HARABE", new Color(.47f, .40f, .31f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("SANAYİ", new Color(.40f, .40f, .38f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("YAYLA", new Color(.51f, .47f, .31f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("KÜL", new Color(.39f, .31f, .25f), DuskMapLegendKind.Biome),
            new DuskMapLegendEntry("KONTUR EĞRİSİ", MajorContourInk, DuskMapLegendKind.Contour, "≈"),
            new DuskMapLegendEntry("YOL", StreetInk, DuskMapLegendKind.Road, "="),
            new DuskMapLegendEntry("PATİKA", MainTrailInk, DuskMapLegendKind.Trail, "-"),
            new DuskMapLegendEntry("ŞEHİR", new Color(.55f, .16f, .10f), DuskMapLegendKind.City, "S"),
            new DuskMapLegendEntry("KAMP ATEŞİ", new Color(.88f, .31f, .045f), DuskMapLegendKind.Campfire, "●"),
            new DuskMapLegendEntry("KAMP", new Color(.18f, .38f, .22f), DuskMapLegendKind.Camp, "■"),
            new DuskMapLegendEntry("OYUNCU", new Color(.06f, .29f, .36f), DuskMapLegendKind.Player, "▲")
        };

        /// <summary>The world map's truthful half extent.</summary>
        public static float WorldHalfExtent => DuskWorldGenerator.WorldRadius;

        /// <summary>The local view half extent for the persisted zoom setting.</summary>
        public static float LocalHalfExtentForZoom(int zoom)
        {
            return zoom switch
            {
                0 => 225f,
                1 => 450f,
                _ => 700f
            };
        }

        /// <summary>Project a world position into RawImage UV space without introducing aspect distortion.</summary>
        public static Vector2 ProjectWorldToMap(Vector2 world, Vector2 center, float halfExtent)
        {
            if (halfExtent <= 0f) return new Vector2(.5f, .5f);
            return new Vector2(
                (world.x - center.x + halfExtent) / (halfExtent * 2f),
                (world.y - center.y + halfExtent) / (halfExtent * 2f));
        }

        /// <summary>Project RawImage UV space back into world coordinates.</summary>
        public static Vector2 ProjectMapToWorld(Vector2 map, Vector2 center, float halfExtent)
        {
            return new Vector2(
                center.x + (map.x - .5f) * halfExtent * 2f,
                center.y + (map.y - .5f) * halfExtent * 2f);
        }

        /// <summary>Crop a player-centred viewport from a larger cached local-map texture.</summary>
        public static Rect CalculateLocalUvRect(
            Vector2 textureCenter,
            float textureHalfExtent,
            Vector2 viewportCenter,
            float viewportHalfExtent)
        {
            if (textureHalfExtent <= 0f) return new Rect(0f, 0f, 1f, 1f);
            float minU = (viewportCenter.x - viewportHalfExtent - (textureCenter.x - textureHalfExtent)) / (textureHalfExtent * 2f);
            float minV = (viewportCenter.y - viewportHalfExtent - (textureCenter.y - textureHalfExtent)) / (textureHalfExtent * 2f);
            float scale = viewportHalfExtent / textureHalfExtent;
            return new Rect(minU, minV, scale, scale);
        }

        /// <summary>Return true only while the player-centred crop remains inside its cached source.</summary>
        public static bool CanReuseLocalTexture(
            Vector2 textureCenter,
            Vector2 viewportCenter,
            float textureHalfExtent,
            float viewportHalfExtent)
        {
            if (textureHalfExtent <= 0f || viewportHalfExtent <= 0f) return false;
            float safeDistance = Mathf.Max(0f, textureHalfExtent - viewportHalfExtent);
            return Vector2.Distance(textureCenter, viewportCenter) < safeDistance;
        }

        /// <summary>Fit the largest non-stretched square into an available rectangular frame.</summary>
        public static DuskMapSquareViewport CalculateSquareViewport(Rect available, float padding = MapFramePadding)
        {
            float inset = Mathf.Max(0f, padding) * 2f;
            float side = Mathf.Max(0f, Mathf.Min(available.width, available.height) - inset);
            return new DuskMapSquareViewport(available.center, side);
        }

        /// <summary>Fit the largest non-stretched square into an available rectangular frame.</summary>
        public static DuskMapSquareViewport CalculateSquareViewport(Vector2 availableSize, float padding = MapFramePadding)
        {
            return CalculateSquareViewport(new Rect(Vector2.zero, availableSize), padding);
        }

        /// <summary>Legend entries are ordered from terrain to roads and then landmarks.</summary>
        public static IReadOnlyList<DuskMapLegendEntry> LegendEntries => Legend;

        /// <summary>True when the generator can produce this biome and the map therefore draws and lists it.</summary>
        public static bool IsLegendBiome(BiomeKind biome)
        {
            return biome == BiomeKind.Forest ||
                   biome == BiomeKind.Meadow ||
                   biome == BiomeKind.Wetland ||
                   biome == BiomeKind.Ruins ||
                   biome == BiomeKind.Industrial ||
                   biome == BiomeKind.Ashland ||
                   biome == BiomeKind.Highlands;
        }

        /// <summary>Turkish biome name used by coordinates and the legend.</summary>
        public static string BiomeName(BiomeKind biome)
        {
            return biome switch
            {
                BiomeKind.Forest => "ORMAN",
                BiomeKind.Wetland => "SULAK ALAN",
                BiomeKind.Scrub => "ÇALI",
                BiomeKind.Meadow => "ÇAYIR",
                BiomeKind.Ruins => "HARABE",
                BiomeKind.Industrial => "SANAYİ",
                BiomeKind.Ashland => "KÜL",
                BiomeKind.Highlands => "YAYLA",
                _ => "DÜZLÜK"
            };
        }

        /// <summary>Turkish map mode title.</summary>
        public static string ModeName(int mapMode)
        {
            return mapMode == 0 ? "DÜNYA HARİTASI" : "BÖLGE HARİTASI";
        }

        /// <summary>
        /// Generates deterministic RGBA pixels. World maps use a coarse terrain sample and upscale it;
        /// streets and trails are then drawn from the real world generator masks at texture resolution.
        /// </summary>
        public static Color32[] GeneratePixels(uint seed, Vector2 center, float halfExtent, int size, bool worldMode)
        {
            size = Mathf.Clamp(size, 8, WorldTextureSize);
            float safeHalfExtent = Mathf.Max(1f, halfExtent);
            var generator = new DuskWorldGenerator(seed);

            int terrainSampleSize = worldMode ? Mathf.Min(WorldTerrainSampleSize, size) : size;
            float terrainSampleStep = safeHalfExtent * 2f / Mathf.Max(1f, terrainSampleSize - 1);
            var heights = new float[terrainSampleSize * terrainSampleSize];
            var biomes = new BiomeKind[terrainSampleSize * terrainSampleSize];

            for (int y = 0; y < terrainSampleSize; y++)
            {
                float worldZ = center.y - safeHalfExtent + y * terrainSampleStep;
                for (int x = 0; x < terrainSampleSize; x++)
                {
                    float worldX = center.x - safeHalfExtent + x * terrainSampleStep;
                    int index = y * terrainSampleSize + x;
                    biomes[index] = generator.Biome(worldX, worldZ);
                    heights[index] = generator.Height(worldX, worldZ);
                }
            }

            var pixels = new Color32[size * size];
            float worldMetersPerPixel = safeHalfExtent * 2f / Mathf.Max(1f, size - 1);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float worldX = center.x - safeHalfExtent + u * safeHalfExtent * 2f;
                    float worldZ = center.y - safeHalfExtent + v * safeHalfExtent * 2f;
                    float height = SampleGrid(heights, terrainSampleSize, u, v);
                    Vector2 gradient = SampleGradient(heights, terrainSampleSize, u, v, terrainSampleStep);
                    BiomeKind biome = SampleBiome(biomes, terrainSampleSize, u, v);

                    Color color = BiomePaperColor(biome);
                    float grain = (Hash01((uint)x, (uint)y, seed) - .5f) * .035f;
                    color.r = Mathf.Clamp01(color.r + grain);
                    color.g = Mathf.Clamp01(color.g + grain * .72f);
                    color.b = Mathf.Clamp01(color.b + grain * .42f);

                    float shade = Hillshade(gradient);
                    color.r *= shade;
                    color.g *= shade;
                    color.b *= shade;
                    color = ApplyContours(color, height, gradient.magnitude, worldMetersPerPixel, worldMode);

                    if (IsOnNavigableTrail(generator, worldX, worldZ, worldMetersPerPixel))
                    {
                        bool mainTrail = Mathf.Abs(worldZ - DuskWorldGenerator.TrailCenterZ(worldX)) < 16f;
                        Color trailInk = mainTrail ? MainTrailInk : SecondaryTrailInk;
                        color = Color.Lerp(color, trailInk, mainTrail ? .84f : .72f);
                    }

                    pixels[y * size + x] = color;
                }
            }

            var districts = new List<DuskCityDistrict>();
            DuskCityLayout.CollectDistrictsForBounds(
                seed,
                center.x - safeHalfExtent,
                center.x + safeHalfExtent,
                center.y - safeHalfExtent,
                center.y + safeHalfExtent,
                districts);

            for (int i = 0; i < districts.Count; i++)
            {
                DuskCityDistrict district = districts[i];
                float districtExtent = district.Radius + DuskCityLayout.BlockSize * 1.5f;
                int minX = Mathf.Clamp(Mathf.FloorToInt((district.Center.x - districtExtent - (center.x - safeHalfExtent)) / worldMetersPerPixel), 0, size - 1);
                int maxX = Mathf.Clamp(Mathf.CeilToInt((district.Center.x + districtExtent - (center.x - safeHalfExtent)) / worldMetersPerPixel), 0, size - 1);
                int minY = Mathf.Clamp(Mathf.FloorToInt((district.Center.y - districtExtent - (center.y - safeHalfExtent)) / worldMetersPerPixel), 0, size - 1);
                int maxY = Mathf.Clamp(Mathf.CeilToInt((district.Center.y + districtExtent - (center.y - safeHalfExtent)) / worldMetersPerPixel), 0, size - 1);

                for (int y = minY; y <= maxY; y++)
                {
                    float worldZ = center.y - safeHalfExtent + y * worldMetersPerPixel;
                    for (int x = minX; x <= maxX; x++)
                    {
                        float worldX = center.x - safeHalfExtent + x * worldMetersPerPixel;
                        Vector2 delta = new Vector2(worldX - district.Center.x, worldZ - district.Center.y);
                        if (delta.sqrMagnitude <= district.Radius * district.Radius * .92f * .92f)
                            BlendPixel(pixels, size, x, y, CityWash, .18f);

                        bool onStreet = worldMode
                            ? IsOnPrimaryCityStreet(district, worldX, worldZ, worldMetersPerPixel)
                            : IsOnCityStreet(generator, worldX, worldZ, worldMetersPerPixel);
                        if (onStreet)
                            BlendPixel(pixels, size, x, y, StreetInk, worldMode ? .82f : .76f);
                    }
                }
            }

            if (worldMode)
            {
                for (int y = 0; y < size; y++)
                {
                    float worldZ = center.y - safeHalfExtent + y * worldMetersPerPixel;
                    for (int x = 0; x < size; x++)
                    {
                        float worldX = center.x - safeHalfExtent + x * worldMetersPerPixel;
                        float radius = Mathf.Sqrt(worldX * worldX + worldZ * worldZ);
                        int index = y * size + x;
                        if (radius > DuskWorldGenerator.WorldRadius)
                        {
                            Color outside = Color.Lerp(pixels[index], Paper, .78f);
                            pixels[index] = outside;
                            continue;
                        }

                        float edgeDistance = Mathf.Abs(radius - DuskWorldGenerator.WorldRadius);
                        float edgeWidth = Mathf.Max(worldMetersPerPixel * 1.25f, 12f);
                        if (edgeDistance <= edgeWidth)
                            BlendPixel(pixels, size, x, y, Ink, .22f * (1f - edgeDistance / edgeWidth));
                    }
                }
            }

            return pixels;
        }

        /// <summary>Builds a Unity texture from the deterministic map raster.</summary>
        public static Texture2D BuildTexture(uint seed, Vector2 center, float halfExtent, int size, bool worldMode)
        {
            size = Mathf.Clamp(size, 8, WorldTextureSize);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = worldMode ? "Dusk Truthful World Map" : "Dusk Truthful Local Map",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            texture.SetPixels32(GeneratePixels(seed, center, halfExtent, size, worldMode));
            texture.Apply(false, false);
            return texture;
        }

        private static bool IsOnCityStreet(DuskWorldGenerator generator, float x, float z, float worldMetersPerPixel)
        {
            if (generator.IsCityStreet(x, z)) return true;
            float offset = worldMetersPerPixel * .32f;
            return generator.IsCityStreet(x - offset, z) ||
                   generator.IsCityStreet(x + offset, z) ||
                   generator.IsCityStreet(x, z - offset) ||
                   generator.IsCityStreet(x, z + offset);
        }

        private static bool IsOnPrimaryCityStreet(
            DuskCityDistrict district,
            float x,
            float z,
            float worldMetersPerPixel)
        {
            Vector2 world = new Vector2(x, z);
            Vector2 local = DuskCityLayout.WorldToLocal(district, world);
            float cityRadius = district.Radius * .92f;
            if ((world - district.Center).sqrMagnitude > cityRadius * cityRadius) return false;
            float halfWidth = DuskCityLayout.StreetWidth * .5f;
            float sampling = Mathf.Max(.5f, worldMetersPerPixel * .28f);
            bool onPrimaryAxis = Mathf.Abs(local.x) <= halfWidth + sampling ||
                                 Mathf.Abs(local.y) <= halfWidth + sampling;
            if (onPrimaryAxis) return true;

            // Sample one texel around the axis so the line remains continuous
            // at world-map scale without exposing every 78 m back street.
            Vector2 localOffset = DuskCityLayout.WorldToLocal(
                district,
                new Vector2(x + sampling, z));
            return Mathf.Abs(localOffset.x) <= halfWidth ||
                   Mathf.Abs(localOffset.y) <= halfWidth;
        }

        private static bool IsOnNavigableTrail(DuskWorldGenerator generator, float x, float z, float worldMetersPerPixel)
        {
            if (generator.IsNavigableTrail(x, z)) return true;
            float offset = worldMetersPerPixel * .30f;
            return generator.IsNavigableTrail(x - offset, z) ||
                   generator.IsNavigableTrail(x + offset, z) ||
                   generator.IsNavigableTrail(x, z - offset) ||
                   generator.IsNavigableTrail(x, z + offset);
        }

        private static float SampleGrid(float[] values, int size, float u, float v)
        {
            float gridX = Mathf.Clamp01(u) * (size - 1);
            float gridY = Mathf.Clamp01(v) * (size - 1);
            int x0 = Mathf.FloorToInt(gridX);
            int y0 = Mathf.FloorToInt(gridY);
            int x1 = Mathf.Min(x0 + 1, size - 1);
            int y1 = Mathf.Min(y0 + 1, size - 1);
            float tx = gridX - x0;
            float ty = gridY - y0;
            float bottom = Mathf.Lerp(values[y0 * size + x0], values[y0 * size + x1], tx);
            float top = Mathf.Lerp(values[y1 * size + x0], values[y1 * size + x1], tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        private static BiomeKind SampleBiome(BiomeKind[] values, int size, float u, float v)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(u) * (size - 1)), 0, size - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v) * (size - 1)), 0, size - 1);
            return values[y * size + x];
        }

        private static Vector2 SampleGradient(float[] heights, int size, float u, float v, float sampleStep)
        {
            float deltaU = 1f / Mathf.Max(1f, size - 1);
            float deltaV = deltaU;
            float left = SampleGrid(heights, size, u - deltaU, v);
            float right = SampleGrid(heights, size, u + deltaU, v);
            float down = SampleGrid(heights, size, u, v - deltaV);
            float up = SampleGrid(heights, size, u, v + deltaV);
            float divisor = Mathf.Max(.0001f, sampleStep * 2f);
            return new Vector2((right - left) / divisor, (up - down) / divisor);
        }

        private static float Hillshade(Vector2 gradient)
        {
            Vector3 normal = new Vector3(-gradient.x, 1f, -gradient.y).normalized;
            Vector3 lightDirection = new Vector3(-.52f, .76f, -.39f).normalized;
            float light = Mathf.Clamp01(Vector3.Dot(normal, lightDirection));
            return Mathf.Lerp(.88f, 1.08f, light);
        }

        private static Color ApplyContours(Color color, float height, float gradient, float worldMetersPerPixel, bool worldMode)
        {
            float minorInterval = worldMode ? WorldMinorContourInterval : LocalMinorContourInterval;
            float majorInterval = worldMode ? WorldMajorContourInterval : LocalMajorContourInterval;
            float minimumWidth = worldMode ? .45f : .30f;
            float lineWidth = Mathf.Max(minimumWidth, gradient * worldMetersPerPixel * .60f);
            float majorDistance = DistanceToMultiple(height, majorInterval);
            if (majorDistance <= lineWidth * 1.05f)
                return Color.Lerp(color, MajorContourInk, .48f);

            float minorDistance = DistanceToMultiple(height, minorInterval);
            if (minorDistance <= lineWidth * .72f)
                return Color.Lerp(color, Ink, .23f);
            return color;
        }

        private static float DistanceToMultiple(float value, float interval)
        {
            if (interval <= 0f) return float.PositiveInfinity;
            float normalized = value / interval;
            return Mathf.Abs(normalized - Mathf.Round(normalized)) * interval;
        }

        private static Color BiomePaperColor(BiomeKind biome)
        {
            Color tint = biome switch
            {
                BiomeKind.Forest => new Color(.31f, .40f, .23f),
                BiomeKind.Meadow => new Color(.48f, .55f, .27f),
                BiomeKind.Wetland => new Color(.29f, .42f, .40f),
                BiomeKind.Ruins => new Color(.46f, .39f, .30f),
                BiomeKind.Industrial => new Color(.39f, .39f, .37f),
                BiomeKind.Ashland => new Color(.38f, .30f, .24f),
                BiomeKind.Highlands => new Color(.51f, .47f, .31f),
                BiomeKind.Scrub => new Color(.45f, .45f, .25f),
                _ => new Color(.39f, .43f, .27f)
            };
            return Color.Lerp(Paper, tint, .43f);
        }

        private static void BlendPixel(Color32[] pixels, int size, int x, int y, Color color, float amount)
        {
            if (x < 0 || y < 0 || x >= size || y >= size) return;
            int index = y * size + x;
            pixels[index] = Color.Lerp(pixels[index], color, amount);
        }

        private static float Hash01(uint x, uint y, uint seed)
        {
            uint hash = x * 0x8DA6B343u ^ y * 0xD8163841u ^ seed ^ 0xC2B2AE35u;
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            hash ^= hash >> 16;
            return (hash & 0x00FFFFFFu) / 16777216f;
        }
    }

    /// <summary>Detailed world/local parchment map panel. Toggle with M.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskNextMapPanel : MonoBehaviour
    {
        private static readonly Color Panel = new Color(.075f, .058f, .040f, .975f);
        private static readonly Color Panel2 = new Color(.125f, .094f, .061f, 1f);
        private static readonly Color TextColor = new Color(.91f, .84f, .68f, 1f);
        private static readonly Color Muted = new Color(.72f, .65f, .52f, 1f);
        private static readonly Color Dim = new Color(.53f, .47f, .38f, 1f);
        private static readonly Color Accent = new Color(.78f, .56f, .25f, 1f);
        private static readonly Color PlayerColor = new Color(.06f, .29f, .36f, 1f);
        private static readonly Color CityColor = new Color(.55f, .16f, .10f, 1f);
        private static readonly Color CampfireColor = new Color(.88f, .31f, .045f, 1f);
        private static readonly Color CampColor = new Color(.18f, .38f, .22f, 1f);

        private DuskNextRuntime runtime;
        private DuskSurvivalGameplay gameplay;
        private DuskNextTitleScreen titleScreen;
        private DuskWorldGenerator mapGenerator;
        private GameObject root;
        private RectTransform safeAreaRect;
        private RectTransform mapFrameRect;
        private RawImage mapImage;
        private TMP_Text coordText;
        private TMP_Text biomeText;
        private TMP_Text scopeText;
        private TMP_Text modeText;
        private TMP_Text titleText;
        private MapMarker playerMarker;
        private MapMarker campMarker;
        private readonly List<MapMarker> campfireMarkers = new List<MapMarker>();
        private readonly List<MapMarker> cityMarkers = new List<MapMarker>();
        private readonly List<DuskCityDistrict> cityDistricts = new List<DuskCityDistrict>();
        private readonly List<CampfirePoint> campfirePoints = new List<CampfirePoint>();
        private Texture2D worldTexture;
        private Texture2D localTexture;
        private Vector2 localTextureAnchor;
        private float localTextureHalfExtent;
        private bool built;
        private bool open;
        private bool hasSeed;
        private float nextRefresh;
        private int mode;
        private int lastZoom = -1;
        private uint lastSeed;
        private Vector2 sortReference;
        private Vector2 lastMapFrameSize;
        private Rect lastSafeArea;
        private bool lastLayoutValid;

        public bool IsOpen => open;

        private static float LocalHalfExtent => DuskMapCartography.LocalHalfExtentForZoom(DuskNextMainMenuPreferences.LoadMapZoom());

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (built) return;
            Build();
            built = true;
        }

        private void Update()
        {
            EnsureBuilt();
            if (runtime == null) runtime = DuskNextRuntime.Instance ?? FindAnyObjectByType<DuskNextRuntime>();
            if (gameplay == null) gameplay = FindAnyObjectByType<DuskSurvivalGameplay>();
            if (titleScreen == null) titleScreen = FindAnyObjectByType<DuskNextTitleScreen>();

            bool menuVisible = titleScreen != null && titleScreen.IsVisible;
            bool adminOpen = (bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false);
            if (menuVisible || adminOpen)
            {
                if (open) SetOpen(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.M)) SetOpen(!open);
            if (open && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab))) SetOpen(false);
            if (open && Input.GetKeyDown(KeyCode.N)) SetMode(1 - mode);
            if (!open) return;

            ApplyResponsiveLayout(false);
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .12f;
            Refresh();
        }

        /// <summary>Preserves the public overlay contract used by the inventory and shared overlay state.</summary>
        public void SetOpen(bool value)
        {
            open = value;
            DuskOverlayState.SetMapOpen(open);
            if (root != null) root.SetActive(open);
            if (open)
            {
                DuskNextInventoryPanel inventory = FindAnyObjectByType<DuskNextInventoryPanel>();
                if (inventory != null && inventory.IsOpen) inventory.SetOpen(false);

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                EnsureTextures();
                Refresh();
            }
            else
            {
                bool otherOpen = IsOtherOverlayOpen();
                if (!otherOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        /// <summary>Switches between the truthful world map and the player-centred regional map.</summary>
        public void SetMode(int newMode)
        {
            mode = Mathf.Clamp(newMode, 0, 1);
            EnsureTextures();
            Refresh();
        }

        /// <summary>Current map mode: 0 is world, 1 is regional.</summary>
        public int Mode => mode;

        private void Refresh()
        {
            if (runtime == null) return;
            Transform player = runtime.LocalPlayerTransform;
            if (player == null) return;

            EnsureTextures();
            Vector3 position = player.position;
            Vector2 playerPosition = new Vector2(position.x, position.z);
            float halfExtent = mode == 0 ? DuskMapCartography.WorldHalfExtent : LocalHalfExtent;
            Vector2 center = mode == 0 ? Vector2.zero : playerPosition;

            if (playerMarker != null)
            {
                SetMarker(playerMarker, playerPosition, center, halfExtent, false);
                playerMarker.Shape.rectTransform.localEulerAngles = new Vector3(0f, 0f, -player.eulerAngles.y);
            }

            if (coordText != null) coordText.text = $"KONUM   X {position.x:0}   Z {position.z:0}";
            if (biomeText != null)
            {
                EnsureGenerator();
                biomeText.text = "BÖLGE   " + DuskMapCartography.BiomeName(mapGenerator.Biome(position.x, position.z));
            }
            if (scopeText != null)
                scopeText.text = mode == 0
                    ? $"KAPSAM   {DuskMapCartography.WorldHalfExtent:0} m YARIÇAP"
                    : "KAPSAM   OYUNCU MERKEZLİ";
            if (modeText != null) modeText.text = DuskMapCartography.ModeName(mode);
            if (titleText != null) titleText.text = mode == 0 ? "HARİTA / DÜNYA" : "HARİTA / BÖLGE";

            RefreshCityMarkers(playerPosition, center, halfExtent);
            RefreshCampfireMarkers(playerPosition, center, halfExtent);
            RefreshCampMarker(playerPosition, center, halfExtent);
        }

        private void EnsureGenerator()
        {
            if (runtime == null) return;
            if (mapGenerator == null || mapGenerator.Seed != runtime.WorldSeed)
                mapGenerator = new DuskWorldGenerator(runtime.WorldSeed);
        }

        private void EnsureTextures()
        {
            if (runtime == null || mapImage == null) return;
            EnsureGenerator();

            uint seed = runtime.WorldSeed;
            if (!hasSeed || lastSeed != seed)
            {
                DestroyTexture(worldTexture);
                DestroyTexture(localTexture);
                worldTexture = null;
                localTexture = null;
                hasSeed = true;
                lastSeed = seed;
                localTextureHalfExtent = 0f;
            }

            int zoom = DuskNextMainMenuPreferences.LoadMapZoom();
            if (zoom != lastZoom)
            {
                DestroyTexture(localTexture);
                localTexture = null;
                localTextureHalfExtent = 0f;
                lastZoom = zoom;
            }

            if (mode == 0)
            {
                if (worldTexture == null)
                    worldTexture = DuskMapCartography.BuildTexture(seed, Vector2.zero, DuskMapCartography.WorldHalfExtent, DuskMapCartography.WorldTextureSize, true);
                mapImage.texture = worldTexture;
                mapImage.uvRect = new Rect(0f, 0f, 1f, 1f);
                return;
            }

            Transform player = runtime.LocalPlayerTransform;
            if (player == null) return;
            Vector2 playerPosition = new Vector2(player.position.x, player.position.z);
            float viewHalfExtent = LocalHalfExtent;
            float sourceHalfExtent = viewHalfExtent * 2f;
            bool outsideTexture = localTexture != null &&
                !DuskMapCartography.CanReuseLocalTexture(
                    localTextureAnchor,
                    playerPosition,
                    sourceHalfExtent,
                    viewHalfExtent);
            if (localTexture == null || outsideTexture || Mathf.Abs(localTextureHalfExtent - sourceHalfExtent) > .01f)
            {
                DestroyTexture(localTexture);
                localTexture = DuskMapCartography.BuildTexture(seed, playerPosition, sourceHalfExtent, DuskMapCartography.LocalTextureSize, false);
                localTextureAnchor = playerPosition;
                localTextureHalfExtent = sourceHalfExtent;
            }

            mapImage.texture = localTexture;
            mapImage.uvRect = DuskMapCartography.CalculateLocalUvRect(
                localTextureAnchor,
                localTextureHalfExtent,
                playerPosition,
                viewHalfExtent);
        }

        private void RefreshCityMarkers(Vector2 playerPosition, Vector2 center, float halfExtent)
        {
            if (runtime == null) return;
            float collectionHalfExtent = mode == 0 ? halfExtent : halfExtent + 1400f;
            cityDistricts.Clear();
            DuskCityLayout.CollectDistrictsForBounds(
                runtime.WorldSeed,
                center.x - collectionHalfExtent,
                center.x + collectionHalfExtent,
                center.y - collectionHalfExtent,
                center.y + collectionHalfExtent,
                cityDistricts);

            sortReference = playerPosition;
            cityDistricts.Sort(CompareDistrictsByDistance);
            int count = Mathf.Min(mode == 0 ? 6 : 2, cityDistricts.Count);
            while (cityMarkers.Count < count)
            {
                MapMarker marker = MakeMarker("CityMarker", "S", CityColor, "ŞEHİR", 18f, mapImage.rectTransform);
                cityMarkers.Add(marker);
            }

            for (int i = 0; i < cityMarkers.Count; i++)
            {
                bool active = i < count;
                cityMarkers[i].Root.gameObject.SetActive(active);
                if (!active) continue;
                Vector2 cityPosition = cityDistricts[i].Center;
                bool outside = mode == 1 &&
                    (Mathf.Abs(cityPosition.x - center.x) > halfExtent ||
                     Mathf.Abs(cityPosition.y - center.y) > halfExtent);
                SetMarker(cityMarkers[i], cityPosition, center, halfExtent, outside);
                cityMarkers[i].Label.gameObject.SetActive(i < (mode == 0 ? 3 : 1));
            }
        }

        private void RefreshCampfireMarkers(Vector2 playerPosition, Vector2 center, float halfExtent)
        {
            bool showMarkers = DuskNextMainMenuPreferences.LoadShowMapMarkers();
            campfirePoints.Clear();
            if (showMarkers && gameplay != null)
            {
                IReadOnlyList<DuskCampfire> fires = gameplay.Campfires;
                for (int i = 0; i < fires.Count; i++)
                {
                    DuskCampfire fire = fires[i];
                    if (fire == null) continue;
                    Vector3 firePosition = fire.transform.position;
                    campfirePoints.Add(new CampfirePoint(new Vector2(firePosition.x, firePosition.z), fire));
                }
            }

            sortReference = playerPosition;
            campfirePoints.Sort(CompareCampfiresByDistance);
            int maximumVisible = mode == 0 ? 8 : 4;
            int visibleCount = 0;
            for (int i = 0; i < campfirePoints.Count && visibleCount < maximumVisible; i++)
            {
                CampfirePoint point = campfirePoints[i];
                if (Mathf.Abs(point.Position.x - center.x) > halfExtent ||
                    Mathf.Abs(point.Position.y - center.y) > halfExtent) continue;
                visibleCount++;
            }

            while (campfireMarkers.Count < visibleCount)
            {
                MapMarker marker = MakeMarker("CampfireMarker", "●", CampfireColor, "KAMP ATEŞİ", 15f, mapImage.rectTransform);
                campfireMarkers.Add(marker);
            }

            int markerIndex = 0;
            for (int i = 0; i < campfirePoints.Count && markerIndex < campfireMarkers.Count; i++)
            {
                CampfirePoint point = campfirePoints[i];
                if (Mathf.Abs(point.Position.x - center.x) > halfExtent ||
                    Mathf.Abs(point.Position.y - center.y) > halfExtent) continue;
                campfireMarkers[markerIndex].Root.gameObject.SetActive(true);
                SetMarker(campfireMarkers[markerIndex], point.Position, center, halfExtent, false);
                campfireMarkers[markerIndex].Label.gameObject.SetActive(markerIndex < 3);
                markerIndex++;
            }
            for (int i = markerIndex; i < campfireMarkers.Count; i++)
                campfireMarkers[i].Root.gameObject.SetActive(false);
        }

        private void RefreshCampMarker(Vector2 playerPosition, Vector2 center, float halfExtent)
        {
            if (campMarker == null) return;
            Vector2 campPosition = Vector2.zero;
            bool inside = Mathf.Abs(campPosition.x - center.x) <= halfExtent &&
                          Mathf.Abs(campPosition.y - center.y) <= halfExtent;
            campMarker.Root.gameObject.SetActive(inside);
            if (!inside) return;
            SetMarker(campMarker, campPosition, center, halfExtent, false);
            campMarker.Label.gameObject.SetActive(Vector2.Distance(campPosition, playerPosition) > 25f);
        }

        private int CompareDistrictsByDistance(DuskCityDistrict left, DuskCityDistrict right)
        {
            float leftDistance = (left.Center - sortReference).sqrMagnitude;
            float rightDistance = (right.Center - sortReference).sqrMagnitude;
            return leftDistance.CompareTo(rightDistance);
        }

        private int CompareCampfiresByDistance(CampfirePoint left, CampfirePoint right)
        {
            float leftDistance = (left.Position - sortReference).sqrMagnitude;
            float rightDistance = (right.Position - sortReference).sqrMagnitude;
            return leftDistance.CompareTo(rightDistance);
        }

        private static void SetMarker(MapMarker marker, Vector2 worldPosition, Vector2 center, float halfExtent, bool clampToEdge)
        {
            if (marker == null) return;
            Vector2 map = DuskMapCartography.ProjectWorldToMap(worldPosition, center, halfExtent);
            if (clampToEdge)
            {
                map.x = Mathf.Clamp(map.x, .018f, .982f);
                map.y = Mathf.Clamp(map.y, .018f, .982f);
            }
            marker.Root.anchorMin = marker.Root.anchorMax = map;
            marker.Root.anchoredPosition = Vector2.zero;
            marker.SetLabelOnLeft(map.x > .70f);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!built) return;
            ApplyResponsiveLayout(true);
        }

        private void ApplyResponsiveLayout(bool force)
        {
            if (safeAreaRect == null || mapFrameRect == null) return;
            Rect safeArea = Screen.safeArea;
            if (force || !lastLayoutValid || safeArea != lastSafeArea)
            {
                lastSafeArea = safeArea;
                ApplySafeAreaInsets(safeArea);
            }

            Vector2 frameSize = mapFrameRect.rect.size;
            if (!force && lastLayoutValid && (frameSize - lastMapFrameSize).sqrMagnitude < .01f) return;
            lastMapFrameSize = frameSize;
            DuskMapSquareViewport viewport = DuskMapCartography.CalculateSquareViewport(mapFrameRect.rect, DuskMapCartography.MapFramePadding);
            RectTransform mapRect = mapImage.rectTransform;
            mapRect.anchorMin = mapRect.anchorMax = new Vector2(.5f, .5f);
            mapRect.anchoredPosition = Vector2.zero;
            mapRect.sizeDelta = new Vector2(viewport.Side, viewport.Side);
            lastLayoutValid = true;
        }

        private void ApplySafeAreaInsets(Rect safeArea)
        {
            if (safeAreaRect == null) return;
            float screenWidth = Mathf.Max(1f, Screen.width);
            float screenHeight = Mathf.Max(1f, Screen.height);
            safeAreaRect.anchorMin = new Vector2(safeArea.xMin / screenWidth, safeArea.yMin / screenHeight);
            safeAreaRect.anchorMax = new Vector2(safeArea.xMax / screenWidth, safeArea.yMax / screenHeight);
            safeAreaRect.offsetMin = Vector2.zero;
            safeAreaRect.offsetMax = Vector2.zero;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Dusk Next Map", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 31900;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            Stretch(root.GetComponent<RectTransform>());

            Image shade = MakeImage("Shade", root.transform, new Color(0f, 0f, 0f, .62f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = false;

            GameObject safeAreaObject = new GameObject("Safe Area", typeof(RectTransform));
            safeAreaObject.transform.SetParent(root.transform, false);
            safeAreaRect = safeAreaObject.GetComponent<RectTransform>();
            Stretch(safeAreaRect);

            Image panel = MakeImage("Panel", safeAreaRect, Panel);
            Set(panel.rectTransform, new Vector2(.025f, .035f), new Vector2(.975f, .965f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;
            Image top = MakeImage("Top Accent", safeAreaRect, Accent);
            Set(top.rectTransform, new Vector2(.025f, .955f), new Vector2(.975f, .965f), Vector2.zero, Vector2.zero);
            top.raycastTarget = false;

            titleText = MakeText("Title", safeAreaRect, "HARİTA / DÜNYA", 34f, TextColor);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = 4f;
            Set(titleText.rectTransform, new Vector2(.055f, .865f), new Vector2(.36f, .925f), Vector2.zero, Vector2.zero);

            modeText = MakeText("Mode", safeAreaRect, "DÜNYA HARİTASI", 14f, Muted);
            modeText.characterSpacing = 3f;
            Set(modeText.rectTransform, new Vector2(.055f, .835f), new Vector2(.30f, .865f), Vector2.zero, Vector2.zero);

            TMP_Text hint = MakeText("Hint", safeAreaRect, "M / ESC / TAB Kapat    N Mod Değiştir (Dünya/Bölge)", 13f, Dim);
            hint.alignment = TextAlignmentOptions.Right;
            Set(hint.rectTransform, new Vector2(.52f, .875f), new Vector2(.945f, .92f), Vector2.zero, Vector2.zero);

            Image frame = MakeImage("Map Frame", safeAreaRect, new Color(.25f, .165f, .095f, 1f));
            Set(frame.rectTransform, new Vector2(.265f, .08f), new Vector2(.945f, .79f), Vector2.zero, Vector2.zero);
            frame.raycastTarget = false;
            mapFrameRect = frame.rectTransform;

            GameObject mapObject = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
            mapObject.transform.SetParent(mapFrameRect, false);
            mapImage = mapObject.GetComponent<RawImage>();
            mapImage.color = Color.white;
            mapImage.raycastTarget = false;
            mapImage.rectTransform.anchorMin = mapImage.rectTransform.anchorMax = new Vector2(.5f, .5f);
            mapImage.rectTransform.sizeDelta = new Vector2(10f, 10f);

            Image info = MakeImage("Info", safeAreaRect, Panel2);
            Set(info.rectTransform, new Vector2(.045f, .08f), new Vector2(.235f, .79f), Vector2.zero, Vector2.zero);
            info.raycastTarget = false;

            coordText = MakeText("Coords", safeAreaRect, "KONUM   X 0   Z 0", 17f, TextColor);
            Set(coordText.rectTransform, new Vector2(.06f, .735f), new Vector2(.225f, .775f), Vector2.zero, Vector2.zero);
            biomeText = MakeText("Biome", safeAreaRect, "BÖLGE   ORMAN", 15f, Muted);
            biomeText.characterSpacing = 2f;
            Set(biomeText.rectTransform, new Vector2(.06f, .695f), new Vector2(.225f, .73f), Vector2.zero, Vector2.zero);
            scopeText = MakeText("Scope", safeAreaRect, $"KAPSAM   {DuskMapCartography.WorldHalfExtent:0} m YARIÇAP", 13f, Dim);
            Set(scopeText.rectTransform, new Vector2(.06f, .655f), new Vector2(.225f, .69f), Vector2.zero, Vector2.zero);

            float legendY = .61f;
            for (int i = 0; i < DuskMapCartography.LegendEntries.Count; i++)
            {
                MakeLegend(.06f, legendY, DuskMapCartography.LegendEntries[i]);
                legendY -= .036f;
            }

            TMP_Text north = MakeText("North", mapImage.rectTransform, "K", 16f, Accent);
            north.alignment = TextAlignmentOptions.Center;
            Set(north.rectTransform, new Vector2(.47f, .955f), new Vector2(.53f, .995f), Vector2.zero, Vector2.zero);
            TMP_Text south = MakeText("South", mapImage.rectTransform, "G", 14f, Dim);
            south.alignment = TextAlignmentOptions.Center;
            Set(south.rectTransform, new Vector2(.47f, .005f), new Vector2(.53f, .045f), Vector2.zero, Vector2.zero);
            TMP_Text west = MakeText("West", mapImage.rectTransform, "B", 14f, Dim);
            west.alignment = TextAlignmentOptions.Center;
            Set(west.rectTransform, new Vector2(.005f, .47f), new Vector2(.045f, .53f), Vector2.zero, Vector2.zero);
            TMP_Text east = MakeText("East", mapImage.rectTransform, "D", 14f, Dim);
            east.alignment = TextAlignmentOptions.Center;
            Set(east.rectTransform, new Vector2(.955f, .47f), new Vector2(.995f, .53f), Vector2.zero, Vector2.zero);

            playerMarker = MakeMarker("PlayerMarker", "▲", PlayerColor, "OYUNCU", 21f, mapImage.rectTransform);
            campMarker = MakeMarker("CampMarker", "■", CampColor, "KAMP", 18f, mapImage.rectTransform);

            root.SetActive(false);
            open = false;
            DuskOverlayState.SetMapOpen(false);
            ApplySafeAreaInsets(Screen.safeArea);
        }

        private void MakeLegend(float x, float y, DuskMapLegendEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Glyph))
            {
                Image swatch = MakeImage("Legend " + entry.Label, safeAreaRect, entry.Color);
                Set(swatch.rectTransform, new Vector2(x, y), new Vector2(x + .014f, y + .016f), Vector2.zero, Vector2.zero);
                swatch.raycastTarget = false;
            }
            else
            {
                TMP_Text glyph = MakeText("LegendGlyph " + entry.Label, safeAreaRect, entry.Glyph, 17f, entry.Color);
                glyph.alignment = TextAlignmentOptions.Center;
                Set(glyph.rectTransform, new Vector2(x - .002f, y - .004f), new Vector2(x + .022f, y + .022f), Vector2.zero, Vector2.zero);
            }

            TMP_Text text = MakeText("LegendText " + entry.Label, safeAreaRect, entry.Label, 11.5f, Muted);
            Set(text.rectTransform, new Vector2(x + .025f, y - .004f), new Vector2(x + .19f, y + .021f), Vector2.zero, Vector2.zero);
        }

        private static MapMarker MakeMarker(string name, string glyph, Color color, string label, float size, Transform parent)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            RectTransform root = item.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.sizeDelta = Vector2.zero;

            TMP_Text shape = MakeText(name + "Shape", root, glyph, size, color);
            shape.alignment = TextAlignmentOptions.Center;
            shape.fontStyle = FontStyles.Bold;
            Set(shape.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-16f, -16f), new Vector2(16f, 16f));

            TMP_Text text = MakeText(name + "Label", root, label, 11f, new Color(.12f, .085f, .055f, 1f));
            text.alignment = TextAlignmentOptions.Left;
            Set(text.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(12f, 4f), new Vector2(112f, 22f));
            text.gameObject.AddComponent<Shadow>();

            return new MapMarker(root, shape, text);
        }

        private static TMP_Text MakeText(string name, Transform parent, string value, float size, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            TMP_Text text = item.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = DuskNextFontProvider.Font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static Image MakeImage(string name, Transform parent, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            Image image = item.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Set(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private bool IsOtherOverlayOpen()
        {
            var admin = Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation");
            if (admin != null && (admin.GetProperty("IsOpen")?.GetValue(null) as bool? ?? false)) return true;
            DuskNextInventoryPanel inventory = FindAnyObjectByType<DuskNextInventoryPanel>();
            if (inventory != null && inventory.IsOpen) return true;
            return false;
        }

        private void DestroyTexture(Texture2D texture)
        {
            if (texture == null) return;
            if (Application.isPlaying) Destroy(texture);
            else DestroyImmediate(texture);
        }

        private void OnDestroy()
        {
            DuskOverlayState.SetMapOpen(false);
            DestroyTexture(worldTexture);
            DestroyTexture(localTexture);
        }

        private sealed class MapMarker
        {
            public readonly RectTransform Root;
            public readonly TMP_Text Shape;
            public readonly TMP_Text Label;

            public MapMarker(RectTransform root, TMP_Text shape, TMP_Text label)
            {
                Root = root;
                Shape = shape;
                Label = label;
            }

            public void SetLabelOnLeft(bool onLeft)
            {
                Label.alignment = onLeft ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
                Label.rectTransform.anchoredPosition = new Vector2(onLeft ? -12f : 12f, 4f);
            }
        }

        private readonly struct CampfirePoint
        {
            public readonly Vector2 Position;
            public readonly DuskCampfire Fire;

            public CampfirePoint(Vector2 position, DuskCampfire fire)
            {
                Position = position;
                Fire = fire;
            }
        }
    }
}
