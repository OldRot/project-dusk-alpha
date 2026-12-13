using System.IO;
using DuskCore.Persistence;
using DuskCore.Types;
using NUnit.Framework;

namespace DuskEditor.Debug
{
    public sealed class DuskNextPersistenceRecoveryTests
    {
        [Test]
        public void CorruptPrimary_LoadsKnownGoodBackupInsteadOfAnEmptyDefaultSnapshot()
        {
            string primary = DuskPersistence.SavePath;
            string backup = primary + ".bak";
            string temporary = primary + ".tmp";
            byte[] previousPrimary = File.Exists(primary) ? File.ReadAllBytes(primary) : null;
            byte[] previousBackup = File.Exists(backup) ? File.ReadAllBytes(backup) : null;
            byte[] previousTemporary = File.Exists(temporary) ? File.ReadAllBytes(temporary) : null;
            try
            {
                DeleteIfPresent(primary);
                DeleteIfPresent(backup);
                DeleteIfPresent(temporary);

                Assert.That(DuskPersistence.TrySave(new DuskWorldSnapshot
                {
                    Seed = 111u,
                    Clock = DuskGameClock.Start(2, 360f),
                    Weather = new WeatherState { Kind = WeatherKind.Rain, TemperatureC = 8f }
                }, out string error), Is.True, error);

                Assert.That(DuskPersistence.TrySave(new DuskWorldSnapshot
                {
                    Seed = 222u,
                    Clock = DuskGameClock.Start(3, 720f),
                    Weather = new WeatherState { Kind = WeatherKind.Clear, TemperatureC = 18f }
                }, out error), Is.True, error);
                Assert.That(File.Exists(backup), Is.True, "The second atomic save must retain the previous known-good primary.");

                File.WriteAllText(primary, "{}");
                Assert.That(DuskPersistence.TryLoad(out DuskWorldSnapshot loaded, out error), Is.True, error);
                Assert.That(loaded.SchemaVersion, Is.GreaterThanOrEqualTo(1));
                Assert.That(loaded.Seed, Is.EqualTo(111u),
                    "A syntactically empty JSON object is not a valid save and must fall back to the backup.");
                Assert.That(loaded.Clock.Day, Is.EqualTo(2));
                Assert.That(loaded.Weather.Kind, Is.EqualTo(WeatherKind.Rain));
            }
            finally
            {
                DeleteIfPresent(primary);
                DeleteIfPresent(backup);
                DeleteIfPresent(temporary);
                RestoreIfPresent(primary, previousPrimary);
                RestoreIfPresent(backup, previousBackup);
                RestoreIfPresent(temporary, previousTemporary);
            }
        }

        [Test]
        public void Load_NormalizesUnboundedInventoryAndCampfireMeasurements()
        {
            string primary = DuskPersistence.SavePath;
            string backup = primary + ".bak";
            string temporary = primary + ".tmp";
            byte[] previousPrimary = File.Exists(primary) ? File.ReadAllBytes(primary) : null;
            byte[] previousBackup = File.Exists(backup) ? File.ReadAllBytes(backup) : null;
            byte[] previousTemporary = File.Exists(temporary) ? File.ReadAllBytes(temporary) : null;
            try
            {
                DeleteIfPresent(primary);
                DeleteIfPresent(backup);
                DeleteIfPresent(temporary);
                Assert.That(DuskPersistence.TrySave(new DuskWorldSnapshot
                {
                    Seed = 333u,
                    Inventory = new[] { new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 20000 } },
                    Campfires = new[] { new DuskCampfireState { X = 1f, Y = 2f, Z = 3f, FuelSeconds = 99999f } }
                }, out string error), Is.True, error);

                Assert.That(DuskPersistence.TryLoad(out DuskWorldSnapshot loaded, out error), Is.True, error);
                Assert.That(loaded.Inventory, Has.Length.EqualTo(1));
                Assert.That(loaded.Inventory[0].Amount, Is.EqualTo(9999));
                Assert.That(loaded.Campfires, Has.Length.EqualTo(1));
                Assert.That(loaded.Campfires[0].FuelSeconds, Is.EqualTo(600f).Within(.001f));
            }
            finally
            {
                DeleteIfPresent(primary);
                DeleteIfPresent(backup);
                DeleteIfPresent(temporary);
                RestoreIfPresent(primary, previousPrimary);
                RestoreIfPresent(backup, previousBackup);
                RestoreIfPresent(temporary, previousTemporary);
            }
        }

        private static void DeleteIfPresent(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }

        private static void RestoreIfPresent(string path, byte[] bytes)
        {
            if (bytes == null) return;
            File.WriteAllBytes(path, bytes);
        }
    }
}
