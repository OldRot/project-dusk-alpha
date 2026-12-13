using System.Collections.Generic;
using DuskCore.Types;
using DuskFeatures.World;
using DuskPresentation.Menus;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextMapTests
    {
        [Test]
        public void MapWorldExtent_UsesGeneratorWorldRadius()
        {
            Assert.That(DuskMapCartography.WorldHalfExtent, Is.EqualTo(DuskWorldGenerator.WorldRadius));
            Assert.That(DuskMapCartography.WorldHalfExtent, Is.EqualTo(4000f));
            Assert.That(DuskMapCartography.WorldTextureSize, Is.EqualTo(512));
            Assert.That(DuskMapCartography.LocalTextureSize, Is.EqualTo(256));
        }

        [Test]
        public void MapProjection_IsSquareAndMapsCenterAndEdgesCorrectly()
        {
            Vector2 center = Vector2.zero;
            float halfExtent = DuskMapCartography.WorldHalfExtent;

            Assert.That(DuskMapCartography.ProjectWorldToMap(center, center, halfExtent), Is.EqualTo(new Vector2(.5f, .5f)));
            Assert.That(DuskMapCartography.ProjectWorldToMap(new Vector2(-halfExtent, -halfExtent), center, halfExtent),
                Is.EqualTo(Vector2.zero));
            Assert.That(DuskMapCartography.ProjectWorldToMap(new Vector2(halfExtent, halfExtent), center, halfExtent),
                Is.EqualTo(Vector2.one));

            Vector2 northEast = DuskMapCartography.ProjectWorldToMap(new Vector2(halfExtent, 0f), center, halfExtent);
            Assert.That(northEast.x, Is.EqualTo(1f));
            Assert.That(northEast.y, Is.EqualTo(.5f));

            Vector2 localPlayer = new Vector2(137f, -291f);
            Assert.That(DuskMapCartography.ProjectWorldToMap(localPlayer, localPlayer, 450f), Is.EqualTo(new Vector2(.5f, .5f)));
        }

        [Test]
        public void MapViewport_StaysSquareOnWideAndUltrawideFrames()
        {
            DuskMapSquareViewport wide = DuskMapCartography.CalculateSquareViewport(new Rect(0f, 0f, 1600f, 900f));
            DuskMapSquareViewport ultrawide = DuskMapCartography.CalculateSquareViewport(new Rect(0f, 0f, 2560f, 1080f));

            Assert.That(wide.IsSquare, Is.True);
            Assert.That(ultrawide.IsSquare, Is.True);
            Assert.That(wide.Bounds.width, Is.EqualTo(wide.Bounds.height));
            Assert.That(ultrawide.Bounds.width, Is.EqualTo(ultrawide.Bounds.height));
            Assert.That(wide.Side, Is.EqualTo(900f - DuskMapCartography.MapFramePadding * 2f).Within(.001f));
            Assert.That(ultrawide.Side, Is.EqualTo(1080f - DuskMapCartography.MapFramePadding * 2f).Within(.001f));
            Assert.That(ultrawide.Bounds.center.x, Is.EqualTo(1280f).Within(.001f));
        }

        [Test]
        public void MapGeography_UsesRealTrailsAndRotatedCityStreetMasks()
        {
            const uint seed = 777u;
            var generator = new DuskWorldGenerator(seed);

            bool foundTrail = false;
            for (int x = -3000; x <= 3000; x += 25)
            {
                float z = DuskWorldGenerator.TrailCenterZ(x);
                if (!generator.IsNavigableTrail(x, z)) continue;
                foundTrail = true;
                break;
            }
            Assert.That(foundTrail, Is.True, "The map must use DuskWorldGenerator.IsNavigableTrail.");

            var districts = new List<DuskCityDistrict>();
            DuskCityLayout.CollectDistrictsForBounds(seed, -4000f, 4000f, -4000f, 4000f, districts);
            Assert.That(districts.Count, Is.GreaterThan(0));
            DuskCityDistrict district = districts[0];

            Vector2 streetLocal = new Vector2(DuskCityLayout.BlockSize * .5f, 0f);
            Vector2 streetWorld = DuskCityLayout.LocalToWorld(district, streetLocal);
            Vector2 blockLocal = new Vector2(DuskCityLayout.BlockSize * .5f, DuskCityLayout.BlockSize * .5f);
            Vector2 blockWorld = DuskCityLayout.LocalToWorld(district, blockLocal);

            Assert.That(DuskCityLayout.BlockSize, Is.EqualTo(78f));
            Assert.That(generator.IsCityStreet(streetWorld.x, streetWorld.y), Is.True,
                "The map street mask must follow the real rotated 78 metre city blocks.");
            Assert.That(generator.IsCityStreet(blockWorld.x, blockWorld.y), Is.False,
                "A block interior must not be mistaken for a street.");
        }

        [Test]
        public void MapLocalCrop_StaysInsideCachedTextureAndRebuildsBeforeBoundary()
        {
            const float viewportHalfExtent = 225f;
            const float textureHalfExtent = 450f;
            Vector2 textureCenter = Vector2.zero;
            Vector2 playerInsideBoundary = new Vector2(viewportHalfExtent - .01f, 0f);

            Rect safeUv = DuskMapCartography.CalculateLocalUvRect(
                textureCenter,
                textureHalfExtent,
                playerInsideBoundary,
                viewportHalfExtent);

            Assert.That(safeUv.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(safeUv.yMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(safeUv.xMax, Is.LessThanOrEqualTo(1f));
            Assert.That(safeUv.yMax, Is.LessThanOrEqualTo(1f));
            Assert.That(
                DuskMapCartography.CanReuseLocalTexture(
                    textureCenter,
                    playerInsideBoundary,
                    textureHalfExtent,
                    viewportHalfExtent),
                Is.True);

            Vector2 playerOutsideBoundary = new Vector2(viewportHalfExtent + .01f, 0f);
            Rect outsideUv = DuskMapCartography.CalculateLocalUvRect(
                textureCenter,
                textureHalfExtent,
                playerOutsideBoundary,
                viewportHalfExtent);

            Assert.That(outsideUv.xMax, Is.GreaterThan(1f));
            Assert.That(
                DuskMapCartography.CanReuseLocalTexture(
                    textureCenter,
                    playerOutsideBoundary,
                    textureHalfExtent,
                    viewportHalfExtent),
                Is.False);
        }

        [Test]
        public void MapLegend_UsesTurkishAndTruthfulLabels()
        {
            var labels = new HashSet<string>();
            for (int i = 0; i < DuskMapCartography.LegendEntries.Count; i++)
                labels.Add(DuskMapCartography.LegendEntries[i].Label);

            string[] required =
            {
                "ORMAN", "ÇAYIR", "HARABE", "SANAYİ",
                "KAMP", "OYUNCU", "YOL", "PATİKA", "ŞEHİR"
            };
            for (int i = 0; i < required.Length; i++)
            {
                bool found = false;
                foreach (string label in labels)
                {
                    if (!string.Equals(label, required[i], System.StringComparison.Ordinal)) continue;
                    found = true;
                    break;
                }
                Assert.That(found, Is.True, "The map legend is missing Turkish label: " + required[i]);
            }

            Assert.That(DuskMapCartography.ModeName(0), Does.Contain("DÜNYA"));
            Assert.That(DuskMapCartography.ModeName(1), Does.Contain("BÖLGE"));
            Assert.That(labels.Contains("ÇALI"), Is.False, "Scrub cannot occur in the current biome generator.");
            Assert.That(labels.Contains("CALI"), Is.False, "The legend must use Turkish diacritics.");
            Assert.That(DuskMapCartography.IsLegendBiome(BiomeKind.Scrub), Is.False);
            Assert.That(DuskMapCartography.IsLegendBiome(BiomeKind.Forest), Is.True);
            Assert.That(DuskMapCartography.IsLegendBiome(BiomeKind.Meadow), Is.True);
            Assert.That(DuskMapCartography.BiomeName(BiomeKind.Industrial), Is.EqualTo("SANAYİ"));
            Assert.That(DuskMapCartography.BiomeName(BiomeKind.Ruins), Is.EqualTo("HARABE"));
        }

        [Test]
        public void MapTexture_IsDeterministicForSameSeedAndCenter()
        {
            const uint seed = 20261203u;
            Vector2 center = new Vector2(125f, -275f);

            Color32[] first = DuskMapCartography.GeneratePixels(seed, center, 400f, 32, false);
            Color32[] second = DuskMapCartography.GeneratePixels(seed, center, 400f, 32, false);

            Assert.That(first.Length, Is.EqualTo(32 * 32));
            Assert.That(second.Length, Is.EqualTo(first.Length));
            for (int i = 0; i < first.Length; i++)
            {
                Assert.That(second[i].r, Is.EqualTo(first[i].r), "Map pixel differs at " + i);
                Assert.That(second[i].g, Is.EqualTo(first[i].g), "Map pixel differs at " + i);
                Assert.That(second[i].b, Is.EqualTo(first[i].b), "Map pixel differs at " + i);
                Assert.That(second[i].a, Is.EqualTo(first[i].a), "Map pixel differs at " + i);
            }
        }
    }
}
