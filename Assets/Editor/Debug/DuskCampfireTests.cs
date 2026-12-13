using Debug = UnityEngine.Debug;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Weather;
using DuskFeatures.Campfire;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskCampfireTests
    {
        [Test]
        public void Fuel_BurnsOutAndWoodRelightsWithoutExceedingCap()
        {
            var fire = new DuskCampfireState { FuelSeconds = 10f };
            DuskCampfireLogic.Tick(ref fire, 4f);
            Assert.That(fire.FuelSeconds, Is.EqualTo(6f).Within(.001f));
            DuskCampfireLogic.Tick(ref fire, 20f);
            Assert.That(fire.FuelSeconds, Is.Zero);
            Assert.That(DuskCampfireLogic.IsLit(fire), Is.False);

            Assert.That(DuskCampfireLogic.AddWood(ref fire), Is.True);
            Assert.That(fire.FuelSeconds, Is.EqualTo(DuskCampfireLogic.WoodFuelSeconds).Within(.001f));
            Assert.That(DuskCampfireLogic.IsLit(fire), Is.True);
            fire.FuelSeconds = DuskCampfireLogic.MaximumFuelSeconds - 5f;
            Assert.That(DuskCampfireLogic.AddWood(ref fire), Is.True);
            Assert.That(fire.FuelSeconds, Is.EqualTo(DuskCampfireLogic.MaximumFuelSeconds));
            Assert.That(DuskCampfireLogic.AddWood(ref fire), Is.False, "A full fire must not waste wood.");
        }

        [Test]
        public void Warmth_IsStrongNearFireAndZeroOutsideRadiusOrWhenExtinguished()
        {
            var fire = new DuskCampfireState { X = 4f, Y = 10f, Z = -2f, FuelSeconds = 60f };
            Vector3Like near = new Vector3Like(4f, 10f, 0f);
            Vector3Like outside = new Vector3Like(4f, 10f, 7f);
            Assert.That(DuskCampfireLogic.Warmth(fire, near), Is.EqualTo(.75f).Within(.001f));
            Assert.That(DuskCampfireLogic.CanRest(fire, near), Is.True);
            Assert.That(DuskCampfireLogic.Warmth(fire, outside), Is.Zero);
            Assert.That(DuskCampfireLogic.CanRest(fire, outside), Is.False);
            fire.FuelSeconds = 0f;
            Assert.That(DuskCampfireLogic.Warmth(fire, near), Is.Zero);
        }

        [Test]
        public void SnapshotJson_RoundTripsInventoryAndCampfiresIncludingEmptyInventory()
        {
            var snapshot = new DuskWorldSnapshot
            {
                SchemaVersion = DuskPersistence.CurrentSchemaVersion,
                Seed = 42u,
                Inventory = new[]
                {
                    new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 7 },
                    new DuskInventoryEntry { Kind = ResourceKind.Stone, Amount = 3 }
                },
                Campfires = new[] { new DuskCampfireState { X = 2f, Y = 30f, Z = -4f, FuelSeconds = 91f } }
            };
            DuskWorldSnapshot loaded = JsonUtility.FromJson<DuskWorldSnapshot>(JsonUtility.ToJson(snapshot));
            Assert.That(loaded.Inventory.Length, Is.EqualTo(2));
            Assert.That(loaded.Inventory[0].Kind, Is.EqualTo(ResourceKind.Wood));
            Assert.That(loaded.Inventory[0].Amount, Is.EqualTo(7));
            Assert.That(loaded.Campfires.Length, Is.EqualTo(1));
            Assert.That(loaded.Campfires[0].FuelSeconds, Is.EqualTo(91f));

            snapshot.Inventory = new DuskInventoryEntry[0];
            loaded = JsonUtility.FromJson<DuskWorldSnapshot>(JsonUtility.ToJson(snapshot));
            Assert.That(loaded.Inventory, Is.Not.Null.And.Empty, "An empty bag is meaningful saved progress.");
        }

        [Test]
        public void LegacySnapshot_LeavesGameplayFieldsAbsentForMigration()
        {
            const string json = "{\"SchemaVersion\":2,\"Seed\":42,\"Clock\":{\"Day\":1,\"MinuteOfDay\":480.0}}";
            DuskWorldSnapshot loaded = JsonUtility.FromJson<DuskWorldSnapshot>(json);
            Assert.That(loaded.SchemaVersion, Is.EqualTo(2));
            Assert.That(loaded.Inventory, Is.Null);
            Assert.That(loaded.Campfires, Is.Null);
        }

        [Test]
        public void CampfireRecovery_RestoresVitalsAndRespectsLimits()
        {
            var player = new PlayerSimulation("test", "Tester");
            var severe = new WeatherState { TemperatureC = -10f, Radiation = 2f };
            player.Tick(12f, severe, 2f, 0f, 1f);
            float stamina = player.State.Stamina;
            float morale = player.State.Morale;
            player.RecoverAtCampfire();
            Assert.That(player.State.Stamina, Is.GreaterThan(stamina));
            Assert.That(player.State.Morale, Is.GreaterThan(morale));
            player.RecoverAtCampfire();
            Assert.That(player.State.Stamina, Is.LessThanOrEqualTo(100f));
            Assert.That(player.State.Health, Is.LessThanOrEqualTo(100f));
            Assert.That(player.State.Morale, Is.LessThanOrEqualTo(100f));
        }
    }
}


