using Debug = UnityEngine.Debug;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DuskCore.Types;
using DuskCore.Math;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskFeatures.Weather;
using DuskInfrastructure.Networking;
using Mirror;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextCoreTests
    {
        [Test]
        public void Prng_IsDeterministic_ForSameSeed()
        {
            var first = new DuskRandom(12345u);
            var second = new DuskRandom(12345u);
            for (int i = 0; i < 1000; i++) Assert.That(second.NextUInt(), Is.EqualTo(first.NextUInt()));
        }

        [Test]
        public void LoadingProgress_PercentDependsOnStepsAndReachesHundredOnlyWhenComplete()
        {
            var progress = new DuskLoadingProgress();
            Assert.That(progress.Percent, Is.EqualTo(0), "Nothing is planned yet.");
            Assert.That(progress.IsComplete, Is.False);

            // Fixed step counts must always map to the same percentage.
            var first = new DuskLoadingProgress(); var second = new DuskLoadingProgress();
            first.Set(37, 123); second.Set(37, 123);
            Assert.That(second.Percent, Is.EqualTo(first.Percent));
            Assert.That(first.Percent, Is.EqualTo(30));

            progress.Set(122, 123);
            Assert.That(progress.Percent, Is.EqualTo(99), "The percentage is floored and never rounds ahead of the work.");
            Assert.That(progress.IsComplete, Is.False);

            progress.Set(500, 123);
            Assert.That(progress.CompletedSteps, Is.EqualTo(123), "Steps cannot exceed the plan.");
            Assert.That(progress.IsComplete, Is.True);
            Assert.That(progress.Complete(), Is.False, "Clamping to the plan already completed every step.");
            Assert.That(progress.Percent, Is.EqualTo(100));

            var incomplete = new DuskLoadingProgress();
            incomplete.Set(9, 11);
            Assert.That(incomplete.Complete(), Is.True, "Completing an incomplete plan is a state change.");
            Assert.That(incomplete.Percent, Is.EqualTo(100));
            Assert.That(incomplete.Complete(), Is.False, "Completing twice is not a change.");

            progress.Reset();
            Assert.That(progress.TotalSteps, Is.EqualTo(0));
            Assert.That(progress.Percent, Is.EqualTo(0));
            Assert.That(progress.SetPhase("Dünya hazırlanıyor"), Is.True);
            Assert.That(progress.SetPhase("Dünya hazırlanıyor"), Is.False);
        }

        [Test]
        public void WorldRenderer_PlayableChunksAreCenterFirstAndDeterministic()
        {
            IReadOnlyList<Vector2Int> offsets = DuskWorldRenderer.PlayableChunkOffsets;
            Assert.That(offsets.Count, Is.EqualTo(DuskWorldRenderer.PlayableChunkTotal));
            Assert.That(offsets[0], Is.EqualTo(Vector2Int.zero), "The chunk under the player must be built first.");
            Assert.That(offsets, Does.Contain(new Vector2Int(-1, -1)));
            Assert.That(offsets, Does.Contain(new Vector2Int(1, 1)));
            Assert.That(offsets.Select(value => value.x).Distinct().Count(), Is.EqualTo(3));
            Assert.That(offsets.Select(value => value.y).Distinct().Count(), Is.EqualTo(3));

            var second = DuskWorldRenderer.PlayableChunkOffsets;
            Assert.That(second, Is.EqualTo(offsets), "Chunk order must never depend on elapsed time or frame scheduling.");
        }

        [Test]
        public void World_IsDeterministic_ForSameSeed()
        {
            var first = new DuskWorldGenerator(777u);
            var second = new DuskWorldGenerator(777u);
            for (int i = 0; i < 500; i++)
            {
                float x = i * 13.7f - 2000f;
                float z = i * -9.1f + 1700f;
                Assert.That(second.Height(x, z), Is.EqualTo(first.Height(x, z)).Within(0.00001f));
                Assert.That(second.Biome(x, z), Is.EqualTo(first.Biome(x, z)));
            }
        }

        [Test]
        public void World_HeightRemainsContinuousAcrossWetlandBoundaries()
        {
            var generator = new DuskWorldGenerator(777u);
            float maximumStep = 0f;
            for (int i = 0; i < 12000; i++)
            {
                float x = i * .73f - 4300f;
                float z = i * -.41f + 2900f;
                float step = Mathf.Abs(generator.Height(x + 1f, z) - generator.Height(x, z));
                maximumStep = Mathf.Max(maximumStep, step);
            }
            Assert.That(maximumStep, Is.LessThan(1.5f), "Terrain must not contain hard wetland cliffs.");
        }

        [Test]
        public void World_PreservesDenseForestAndRealisticMountainPasses()
        {
            var generator = new DuskWorldGenerator(777u);
            int forestSamples = 0;
            int navigableSamples = 0;
            float maximumMountain = 0f;
            const int sampleCount = 4000;
            for (int i = 0; i < sampleCount; i++)
            {
                float angle = i / (float)sampleCount * Mathf.PI * 2f * 17f;
                float radius = 140f + (i * 37f) % 3100f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (!generator.IsRoad(x, z) && !generator.IsSettlement(x, z) && !generator.IsWetland(x, z))
                    forestSamples++;
                if (generator.IsNavigableTrail(x, z)) navigableSamples++;
                maximumMountain = Mathf.Max(maximumMountain, generator.Height(x, z));
            }

            float forestRatio = forestSamples / (float)sampleCount;
            Assert.That(forestRatio, Is.GreaterThan(.80f), $"The playable world should read as forest, not empty scrubland. Forest ratio: {forestRatio:P1}");
            Assert.That(navigableSamples, Is.GreaterThan(0), "Natural routes must remain walkable through the forest.");
            Assert.That(maximumMountain, Is.GreaterThan(180f), "The world needs real, substantial mountain relief.");
        }

        [Test]
        public void World_HighlandsRemainForestedInsteadOfBecomingDeadRockFields()
        {
            var generator = new DuskWorldGenerator(777u);
            int highlands = 0;
            int forestedHighlands = 0;
            for (int i = 0; i < 6000; i++)
            {
                float angle = i / 6000f * Mathf.PI * 2f * 29f;
                float radius = 400f + (i * 53f) % 3200f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (generator.Biome(x, z) != BiomeKind.Highlands) continue;
                highlands++;
                if (generator.ForestDensity(x, z) >= .45f) forestedHighlands++;
            }

            Assert.That(highlands, Is.GreaterThan(0), "The test world must contain alpine highlands.");
            Assert.That(forestedHighlands / (float)highlands, Is.GreaterThan(.90f),
                "At least 90% of highlands must retain forest cover.");
        }

        [Test]
        public void World_GlobalRoadMasksDoNotCarveEmptyCorridorsThroughForest()
        {
            var generator = new DuskWorldGenerator(777u);
            int forestRoadSamples = 0;
            for (int i = 0; i < 12000; i++)
            {
                float x = i * 31.7f - 190000f;
                float z = i * -17.3f + 91000f;
                if (generator.Biome(x, z) != BiomeKind.Forest) continue;
                if (generator.IsRoad(x, z)) forestRoadSamples++;
            }
            Assert.That(forestRoadSamples, Is.Zero,
                "Only city streets may be roads; wilderness roads must not erase forest props.");
        }

        [Test]
        public void World_TrailCorridorsRemainContinuousAndNotVerticalCliffs()
        {
            var generator = new DuskWorldGenerator(777u);
            for (int i = 0; i < 1800; i++)
            {
                float t = i / 1800f;
                float x = Mathf.Lerp(-3000f, 3000f, t);
                float z = 480f + Mathf.Sin(t * Mathf.PI * 4f) * 170f;
                Assert.That(generator.IsNavigableTrail(x, z), Is.True, "A continuous forest trail must cross the world.");
                float previous = generator.Height(x - 1f, z);
                float current = generator.Height(x, z);
                Assert.That(Mathf.Abs(current - previous), Is.LessThan(1.5f), "Trail gradients must remain traversable.");
            }
        }

        [Test]
        public void CityLayout_IsDeterministicAndSurroundsWorld()
        {
            var first = new DuskWorldGenerator(777u);
            var second = new DuskWorldGenerator(777u);
            int northern = 0, southern = 0, eastern = 0, western = 0;
            for (int i = 0; i < 4000; i++)
            {
                float angle = i / 4000f * Mathf.PI * 2f;
                float radius = 420f + i % 31 * 90f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                bool expected = DuskCityLayout.IsUrban(777u, x, z);
                Assert.That(DuskCityLayout.IsUrban(777u, x, z), Is.EqualTo(expected));
                Assert.That(second.IsUrban(x, z), Is.EqualTo(first.IsUrban(x, z)));
                if (!expected) continue;
                if (z > 100f) northern++;
                if (z < -100f) southern++;
                if (x > 100f) eastern++;
                if (x < -100f) western++;
            }
            Assert.That(northern, Is.GreaterThan(0));
            Assert.That(southern, Is.GreaterThan(0));
            Assert.That(eastern, Is.GreaterThan(0));
            Assert.That(western, Is.GreaterThan(0));
        }

        [Test]
        public void CityLayout_UsesMultiStoreyPlotsAndRealStreets()
        {
            Assert.That(DuskCityLayout.BlockSize, Is.GreaterThan(60f));
            Assert.That(DuskCityLayout.StreetWidth, Is.GreaterThan(8f));
            Assert.That(DuskCityLayout.PlotsPerBlockAxis, Is.GreaterThanOrEqualTo(2));
            Assert.That(DuskCityLayout.IsCityStreet(777u, 0f, 0f), Is.False, "The origin must not belong to a city grid.");
        }

        [Test]
        public void SpawnProtection_KeepsOriginAndCityDistancesDeterministic()
        {
            Assert.That(DuskSpawnProtection.ProtectedRadius, Is.EqualTo(120f));
            Assert.That(DuskSpawnProtection.MinimumCityCenterDistance, Is.GreaterThanOrEqualTo(500f));
            Assert.That(DuskSpawnProtection.IsProtected(0f, 0f), Is.True);
            Assert.That(DuskSpawnProtection.IsProtected(80f, -80f), Is.True);
            Assert.That(DuskSpawnProtection.IsProtected(DuskSpawnProtection.ProtectedRadius + 1f, 0f), Is.False);
        }

        [Test]
        public void SpawnProtection_ExcludesRoadsSettlementsAndResources()
        {
            var generator = new DuskWorldGenerator(777u);
            for (int i = 0; i < 500; i++)
            {
                float angle = i / 500f * Mathf.PI * 2f;
                float radius = i / 500f * DuskSpawnProtection.ProtectedRadius;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                Assert.That(generator.IsRoad(x, z), Is.False, "No procedural road may cross the protected spawn area.");
                Assert.That(generator.IsSettlement(x, z), Is.False, "No settlement may be placed in the protected spawn area.");
                Assert.That(generator.IsResourceNode(x, z, ResourceKind.Wood), Is.False, "No resource node may be placed in the protected spawn area.");
            }
        }

        [Test]
        public void CityLayout_AllDistrictCentersStayBeyondRequiredSpawnDistance()
        {
            var districts = new System.Collections.Generic.List<DuskCityDistrict>();
            for (int seedOffset = 0; seedOffset < 8; seedOffset++)
            {
                districts.Clear();
                DuskCityLayout.CollectDistrictsForBounds(777u + (uint)seedOffset, -4000f, 4000f, -4000f, 4000f, districts);
                Assert.That(districts.Count, Is.GreaterThan(0));
                foreach (DuskCityDistrict district in districts)
                {
                    Assert.That(district.Center.magnitude, Is.GreaterThanOrEqualTo(DuskSpawnProtection.MinimumCityCenterDistance));
                    Assert.That(district.Center.magnitude - district.Radius, Is.GreaterThanOrEqualTo(DuskSpawnProtection.ProtectedRadius),
                        "A city footprint must not enter the protected spawn area.");
                }
            }
        }

        [Test]
        public void CityLayout_UrbanCoreHasLevelConstructionHeight()
        {
            var generator = new DuskWorldGenerator(777u);
            var districts = new System.Collections.Generic.List<DuskCityDistrict>();
            DuskCityLayout.CollectDistrictsForBounds(777u, -2000f, 2000f, -2000f, 2000f, districts);
            bool found = false;
            foreach (DuskCityDistrict district in districts)
            {
                if (districts.Any(other => other.CellX != district.CellX || other.CellZ != district.CellZ
                    ? Vector2.Distance(other.Center, district.Center) < (other.Radius + district.Radius) * 1.1f
                    : false)) continue;
                found = true;
                float centerHeight = generator.Height(district.Center.x, district.Center.y);
                for (int z = -3; z <= 3; z++)
                for (int x = -3; x <= 3; x++)
                {
                    float wx = district.Center.x + x * district.Radius * .22f;
                    float wz = district.Center.y + z * district.Radius * .22f;
                    Assert.That(generator.Height(wx, wz), Is.EqualTo(centerHeight).Within(.10f),
                        "Building foundations and street paint need one level urban construction surface.");
                }
                break;
            }
            Assert.That(found, Is.True, "Expected an isolated city district in the seeded world.");
        }

        [Test]
        public void CityBuilder_CreatesClosedSolidBuildings()
        {
            var generator = new DuskWorldGenerator(777u);
            var root = new GameObject("City Test Root");
            try
            {
                bool found = false;
                int cx = 0, cz = 0;
                for (int z = -20; z <= 20 && !found; z++)
                for (int x = -20; x <= 20 && !found; x++)
                {
                    float wx = x * 128f + 64f;
                    float wz = z * 128f + 64f;
                    if (!generator.IsUrban(wx, wz)) continue;
                    cx = x; cz = z; found = true;
                }
                Assert.That(found, Is.True, "Expected at least one city district in the seeded world.");
                int count = DuskCityBuilder.Build(root.transform, generator, cx, cz, null);
                Assert.That(count, Is.GreaterThan(0));
                MeshCollider collider = root.GetComponentInChildren<MeshCollider>();
                Assert.That(collider, Is.Not.Null);
                Assert.That(collider.convex, Is.False);
                Assert.That(collider.sharedMesh.vertexCount, Is.EqualTo(count * 8));
                Assert.That(collider.sharedMesh.triangles.Length, Is.EqualTo(count * 36));
                Assert.That(root.GetComponentsInChildren<MeshCollider>().Length, Is.EqualTo(1),
                    "Street decoration must not add collision or change the closed building shells.");

                MeshFilter streets = root.GetComponentsInChildren<MeshFilter>().FirstOrDefault(filter => filter.name == "City Streets");
                Assert.That(streets, Is.Not.Null, "An urban chunk must contain terrain-conforming street geometry.");
                Assert.That(streets.sharedMesh.subMeshCount, Is.EqualTo(3), "Asphalt, sidewalks and paint share one renderer.");
                Assert.That(streets.sharedMesh.vertexCount, Is.GreaterThan(0));
                Assert.That(streets.sharedMesh.uv.Length, Is.EqualTo(streets.sharedMesh.vertexCount));
                Assert.That(streets.sharedMesh.normals.Length, Is.EqualTo(streets.sharedMesh.vertexCount));
                foreach (Vector3 vertex in streets.sharedMesh.vertices)
                {
                    Vector3 world = streets.transform.TransformPoint(vertex);
                    float clearance = world.y - generator.Height(world.x, world.z);
                    // Upper bound raised 2026-12-13: sidewalk/paint offsets increased
                    // (.22/.16) so street layers survive terrain-mesh deviation
                    // between 4 m terrain samples and 2 m street cells.
                    Assert.That(clearance, Is.InRange(.05f, .28f), "Street surfaces must follow the terrain without z-fighting.");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Weather_TransitionsAndRemainsDeterministic()
        {
            var first = new WeatherSimulation(99u);
            var second = new WeatherSimulation(99u);
            for (int i = 0; i < 400; i++)
            {
                first.Tick(1f, 2, .5f);
                second.Tick(1f, 2, .5f);
            }
            Assert.That(second.State.Kind, Is.EqualTo(first.State.Kind));
            Assert.That(second.State.TemperatureC, Is.EqualTo(first.State.TemperatureC).Within(0.0001f));
            Assert.That(first.State.Precipitation, Is.InRange(0f, 1f));
            Assert.That(first.State.VisibilityMeters, Is.GreaterThan(0f));
        }

        [Test]
        public void Weather_AdminPresetCanTriggerEveryConditionWithRealisticValues()
        {
            foreach (WeatherKind kind in System.Enum.GetValues(typeof(WeatherKind)))
            {
                var simulation = new WeatherSimulation(4242u);
                simulation.Force(kind, 1, .5f);
                WeatherState state = simulation.State;

                Assert.That(state.Kind, Is.EqualTo(kind));
                Assert.That(state.Humidity, Is.InRange(.30f, 1f), kind + " humidity must be normalized.");
                Assert.That(state.PressureHpa, Is.InRange(950f, 1040f), kind + " pressure must be plausible.");
                Assert.That(state.WindMps, Is.InRange(0f, 30f), kind + " wind must remain physical.");
                Assert.That(state.Cloudiness, Is.InRange(0f, 1f));
                Assert.That(state.Precipitation, Is.InRange(0f, 1f));
                Assert.That(state.VisibilityMeters, Is.InRange(40f, 3500f));
                Assert.That(state.Radiation, Is.InRange(0f, 1f));

                switch (kind)
                {
                    case WeatherKind.Clear:
                        Assert.That(state.Precipitation, Is.EqualTo(0f));
                        Assert.That(state.Cloudiness, Is.LessThan(.2f));
                        Assert.That(state.VisibilityMeters, Is.GreaterThan(2500f));
                        break;
                    case WeatherKind.Cloudy:
                        Assert.That(state.Precipitation, Is.EqualTo(0f));
                        Assert.That(state.Cloudiness, Is.GreaterThan(.5f));
                        break;
                    case WeatherKind.Rain:
                        Assert.That(state.Precipitation, Is.GreaterThan(.3f));
                        Assert.That(state.VisibilityMeters, Is.LessThan(1200f));
                        break;
                    case WeatherKind.Storm:
                        Assert.That(state.Precipitation, Is.GreaterThan(.7f));
                        Assert.That(state.WindMps, Is.GreaterThan(12f));
                        Assert.That(state.PressureHpa, Is.LessThan(1000f));
                        Assert.That(state.LightningEnergy, Is.GreaterThan(0f));
                        break;
                    case WeatherKind.Fog:
                        Assert.That(state.VisibilityMeters, Is.LessThan(150f));
                        Assert.That(state.WindMps, Is.LessThan(3f));
                        Assert.That(state.Humidity, Is.GreaterThan(.9f));
                        break;
                    case WeatherKind.Snow:
                        Assert.That(state.TemperatureC, Is.LessThanOrEqualTo(.5f));
                        Assert.That(state.Precipitation, Is.GreaterThan(.2f));
                        break;
                    case WeatherKind.AcidRain:
                        Assert.That(state.Precipitation, Is.GreaterThan(.4f));
                        Assert.That(state.Radiation, Is.GreaterThan(0f));
                        break;
                    case WeatherKind.RadiationStorm:
                        Assert.That(state.Radiation, Is.GreaterThan(.5f));
                        Assert.That(state.Precipitation, Is.LessThan(.4f));
                        Assert.That(state.VisibilityMeters, Is.LessThan(600f));
                        break;
                }
            }
        }

        [Test]
        public void Weather_GroundWetnessAccumulatesInRainAndDriesAfterwards()
        {
            var simulation = new WeatherSimulation(77u);
            simulation.Force(WeatherKind.Rain, 1, .5f);
            for (int i = 0; i < 60; i++) simulation.Tick(1f, 1, .5f);
            float wetAfterRain = simulation.State.Wetness;
            Assert.That(wetAfterRain, Is.GreaterThan(.25f));

            simulation.Force(WeatherKind.Clear, 1, .5f);
            for (int i = 0; i < 30; i++) simulation.Tick(1f, 1, .5f);
            Assert.That(simulation.State.Wetness, Is.LessThan(wetAfterRain));
        }

        [Test]
        public void Weather_ManualRegimeKeepsWetnessAndLightningDynamic()
        {
            var simulation = new WeatherSimulation(91u);
            simulation.Force(WeatherKind.Rain, 1, .5f);
            for (int i = 0; i < 30; i++)
                simulation.TickManual(1f, 1, .5f, .65f, WeatherKind.Rain);
            Assert.That(simulation.State.Wetness, Is.GreaterThan(.1f));

            simulation.Force(WeatherKind.Storm, 1, .5f);
            simulation.TickManual(.5f, 1, .5f, .92f, WeatherKind.Storm);
            float firstPulse = simulation.State.LightningEnergy;
            simulation.TickManual(.75f, 1, .5f, .92f, WeatherKind.Storm);
            float secondPulse = simulation.State.LightningEnergy;
            Assert.That(firstPulse, Is.GreaterThan(0f));
            Assert.That(secondPulse, Is.GreaterThan(0f));
            Assert.That(secondPulse, Is.Not.EqualTo(firstPulse).Within(.0001f));
        }

        [Test]
        public void Weather_ColdSeasonProducesFreezingTemperatures()
        {
            var simulation = new WeatherSimulation(51u);
            simulation.Force(WeatherKind.Clear, 23, 0f);
            Assert.That(simulation.State.TemperatureC, Is.LessThan(0f));

            simulation.Force(WeatherKind.Rain, 23, 0f);
            Assert.That(simulation.State.TemperatureC, Is.GreaterThanOrEqualTo(1f),
                "Liquid rain must not be triggered at a sub-zero temperature.");
        }

        [Test]
        public void Weather_FogIsNotAutomaticallySelectedAtMidday()
        {
            for (uint seed = 1; seed <= 32; seed++)
            {
                var simulation = new WeatherSimulation(seed);
                simulation.Force(WeatherKind.Clear, 1, .5f);
                simulation.AdvanceCycle(1, .5f);
                simulation.Tick(100f, 1, .5f);
                Assert.That(simulation.State.Kind, Is.Not.EqualTo(WeatherKind.Fog),
                    "Radiation fog should only form during the night or early-morning window.");
            }
        }

        [Test]
        public void Weather_RestoredStateKeepsItsRegimeAndMeasuredValues()
        {
            var simulation = new WeatherSimulation(18u);
            var saved = new WeatherState
            {
                Kind = WeatherKind.RadiationStorm,
                TemperatureC = -3f,
                Humidity = .71f,
                PressureHpa = 999f,
                WindMps = 17f,
                WindDirection = 45f,
                Cloudiness = .9f,
                Precipitation = .2f,
                VisibilityMeters = 350f,
                Wetness = .4f,
                Radiation = .8f,
                LightningEnergy = .2f
            };

            simulation.RestoreState(saved, 24, .25f);
            WeatherState restored = simulation.State;
            Assert.That(restored.Kind, Is.EqualTo(WeatherKind.RadiationStorm));
            Assert.That(restored.Humidity, Is.EqualTo(saved.Humidity).Within(.001f));
            Assert.That(restored.PressureHpa, Is.EqualTo(saved.PressureHpa).Within(.001f));
            Assert.That(restored.WindMps, Is.EqualTo(saved.WindMps).Within(.001f));
            Assert.That(restored.VisibilityMeters, Is.EqualTo(saved.VisibilityMeters).Within(.001f));
            Assert.That(restored.Radiation, Is.EqualTo(saved.Radiation).Within(.001f));
            Assert.That(restored.LightningEnergy, Is.EqualTo(saved.LightningEnergy).Within(.001f));
            Assert.That(restored.Wetness, Is.EqualTo(saved.Wetness).Within(.001f));
        }

        [Test]
        public void Weather_InvalidLegacySnapshotFallsBackToRealisticProfile()
        {
            var simulation = new WeatherSimulation(29u);
            simulation.RestoreState(default, 1, .5f);

            Assert.That(simulation.State.Kind, Is.EqualTo(WeatherKind.Clear));
            Assert.That(simulation.State.Humidity, Is.GreaterThan(.3f));
            Assert.That(simulation.State.PressureHpa, Is.GreaterThan(900f));
            Assert.That(simulation.State.VisibilityMeters, Is.GreaterThan(2000f));
        }

        [Test]
        public void Weather_CorruptMeasurementsFallBackToTheRealisticRegimeProfile()
        {
            var simulation = new WeatherSimulation(29u);
            simulation.RestoreState(new WeatherState
            {
                Kind = WeatherKind.Rain,
                TemperatureC = 12f,
                Humidity = float.NaN,
                PressureHpa = 1003f,
                WindMps = 8f,
                WindDirection = 45f,
                Cloudiness = .9f,
                Precipitation = .5f,
                VisibilityMeters = 780f,
                Wetness = .2f,
                Radiation = 0f,
                LightningEnergy = 0f
            }, 1, .5f);

            WeatherState restored = simulation.State;
            Assert.That(restored.Kind, Is.EqualTo(WeatherKind.Rain));
            Assert.That(float.IsNaN(restored.Humidity), Is.False);
            Assert.That(restored.Humidity, Is.InRange(.3f, 1f));
            Assert.That(restored.PressureHpa, Is.InRange(900f, 1100f));
            Assert.That(restored.VisibilityMeters, Is.GreaterThan(200f));
            Assert.That(restored.Wetness, Is.InRange(0f, 1f));
        }

        [Test]
        public void Weather_ManualCycleProducesAContinuousVisibleTransition()
        {
            var simulation = new WeatherSimulation(123u);
            simulation.Force(WeatherKind.Cloudy, 1, .5f);
            simulation.AdvanceCycle(1, .5f);
            simulation.Tick(10f, 1, .5f);
            float cloudinessBeforeQueue = simulation.State.Cloudiness;
            float progressBeforeQueue = simulation.State.FrontProgress;

            simulation.AdvanceCycle(1, .5f);
            Assert.That(simulation.State.Cloudiness, Is.EqualTo(cloudinessBeforeQueue).Within(.0001f),
                "Queueing another cycle must not snap the visible blend backward.");
            Assert.That(simulation.State.FrontProgress, Is.EqualTo(progressBeforeQueue).Within(.0001f));

            Assert.That(simulation.State.FrontProgress, Is.InRange(.1f, .9f));
            Assert.That(float.IsNaN(simulation.State.TemperatureC), Is.False);
            Assert.That(simulation.State.Cloudiness, Is.InRange(0f, 1f));
            Assert.That(simulation.State.VisibilityMeters, Is.GreaterThan(0f));
        }

        [Test]
        public void SolarCycle_StartsInMorningWithDirectionalSunriseAndNoonPeak()
        {
            var cycle = new DuskSolarCycle();
            DuskSolarState morning = cycle.Evaluate(DuskGameClock.Start(1, 480f));
            DuskSolarState noon = cycle.Evaluate(DuskGameClock.Start(1, 720f));
            DuskSolarState night = cycle.Evaluate(DuskGameClock.Start(1, 0f));

            Assert.That(morning.sunDirection.y, Is.GreaterThan(0f), "The 08:00 sun must be above the horizon.");
            Assert.That(morning.sunDirection.x, Is.GreaterThan(0f), "Morning sunlight must travel from the eastern side of the world.");
            Assert.That(morning.intensity, Is.GreaterThan(0f));
            Assert.That(noon.elevationDegrees, Is.GreaterThan(morning.elevationDegrees));
            Assert.That(noon.intensity, Is.GreaterThan(morning.intensity));
            Assert.That(night.intensity, Is.EqualTo(0f).Within(.0001f));
            Assert.That(noon.elevationDegrees, Is.InRange(65f, 70f));
            Assert.That(noon.sunDirection.y, Is.GreaterThan(.9f));
        }

        [Test]
        public void SolarCycle_CloudinessAttenuatesIntensityWithoutChangingDirection()
        {
            var cycle = new DuskSolarCycle();
            DuskSolarState clear = cycle.Evaluate(DuskGameClock.Start(1, 600f));
            DuskSolarState cloudy = cycle.Evaluate(DuskGameClock.Start(1, 600f), .9f);
            Assert.That(cloudy.intensity, Is.LessThan(clear.intensity));
            Assert.That(Vector3.Distance(cloudy.sunDirection, clear.sunDirection), Is.LessThan(.0001f));
        }

        [Test]
        public void WeaponStateMachine_MovesThroughFireReloadAimInspectAndDropStates()
        {
            var weapon = new DuskWeaponStateMachine();
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Unequipped));
            Assert.That(weapon.Transition(DuskWeaponCommand.Equip), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Ready));

            Assert.That(weapon.Transition(DuskWeaponCommand.Fire), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Firing));
            weapon.Tick(.2f);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Ready));

            Assert.That(weapon.Transition(DuskWeaponCommand.Reload), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Reloading));
            weapon.Tick(3f);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Ready));

            Assert.That(weapon.Transition(DuskWeaponCommand.Aim), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Aiming));
            Assert.That(weapon.Transition(DuskWeaponCommand.Aim), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Ready));

            Assert.That(weapon.Transition(DuskWeaponCommand.Inspect), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Inspecting));
            weapon.Tick(2f);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Ready));

            Assert.That(weapon.Transition(DuskWeaponCommand.Drop), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Dropped));
        }

        [Test]
        public void WeaponStateMachine_BlocksFireWhileSprinting()
        {
            var weapon = new DuskWeaponStateMachine();
            weapon.Transition(DuskWeaponCommand.Equip);
            Assert.That(weapon.Transition(DuskWeaponCommand.Sprint), Is.True);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Sprinting));
            Assert.That(weapon.Transition(DuskWeaponCommand.Fire), Is.False);
            Assert.That(weapon.State, Is.EqualTo(DuskWeaponState.Sprinting));
        }

        [Test]
        public void Player_SurvivalChangesDeterministically()
        {
            var player = new PlayerSimulation("test", "Tester");
            WeatherState severe = new WeatherState { Kind = WeatherKind.Storm, TemperatureC = -5f, Radiation = 1f };
            player.Tick(10f, severe, 1f, 0f, 1f);
            Assert.That(player.State.Thirst, Is.LessThan(100f));
            Assert.That(player.State.Health, Is.LessThan(100f));
            Assert.That(player.State.Stamina, Is.LessThan(100f));
        }

        [Test]
        public void NetworkSerializer_RoundTripsWorldState()
        {
            DuskInfrastructure.Networking.DuskNextNetworkProtocol.EnsureRegistered();
            var writer = new NetworkWriter();
            var expected = new DuskWorldStateMessage
            {
                Seed = 99u, Day = 4, Minute = 321f, WeatherKind = 3, Temperature = 12.5f,
                Humidity = .6f, Pressure = 1005f, Wind = 8f, WindDirection = 45f,
                Cloudiness = .8f, Precipitation = .4f, Visibility = 500f, Wetness = .2f, Radiation = .1f
            };
            Writer<DuskWorldStateMessage>.write(writer, expected);
            var actual = Reader<DuskWorldStateMessage>.read(new NetworkReader(writer));
            Assert.That(actual.Seed, Is.EqualTo(expected.Seed));
            Assert.That(actual.Day, Is.EqualTo(expected.Day));
            Assert.That(actual.WeatherKind, Is.EqualTo(expected.WeatherKind));
            Assert.That(actual.Visibility, Is.EqualTo(expected.Visibility).Within(0.001f));
        }

        [Test]
        public void LookMath_AppliesImmediateUnwrappedYawAndClampedPitch()
        {
            float yaw = DuskLookMath.ApplyYawDelta(359f, 20f, .25f);
            Assert.That(yaw, Is.EqualTo(4f).Within(.0001f));
            float pitch = DuskLookMath.ApplyPitchDelta(10f, 100f, .25f, -60f, 70f);
            Assert.That(pitch, Is.EqualTo(-15f).Within(.0001f));
            pitch = DuskLookMath.ApplyPitchDelta(10f, -100f, .25f, -60f, 70f);
            Assert.That(pitch, Is.EqualTo(35f).Within(.0001f));
        }

        [Test]
        public void Persistence_RoundTripsVersionedSnapshot()
        {
            string path = DuskPersistence.SavePath;
            bool existed = File.Exists(path);
            byte[] previous = existed ? File.ReadAllBytes(path) : null;
            try
            {
                var snapshot = new DuskWorldSnapshot
                {
                    Seed = 4242u,
                    Clock = new DuskGameClock { Day = 8, MinuteOfDay = 721f, ElapsedSeconds = 1234 },
                    Weather = new WeatherState { Kind = WeatherKind.RadiationStorm, TemperatureC = -3f, Radiation = .8f }
                };
                Assert.That(DuskPersistence.TrySave(snapshot, out string error), Is.True, error);
                Assert.That(DuskPersistence.TryLoad(out DuskWorldSnapshot loaded, out error), Is.True, error);
                Assert.That(loaded.SchemaVersion, Is.EqualTo(DuskPersistence.CurrentSchemaVersion));
                Assert.That(loaded.Seed, Is.EqualTo(4242u));
                Assert.That(loaded.Clock.Day, Is.EqualTo(8));
                Assert.That(loaded.Weather.Kind, Is.EqualTo(WeatherKind.RadiationStorm));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (existed && previous != null) File.WriteAllBytes(path, previous);
            }
        }
    }
}



