using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DuskCore.Math;
using NUnit.Framework;

namespace DuskEditor.Debug
{
    /// <summary>
    /// Faz 1 determinism regression: loot streams must be a pure function of
    /// (identity, day, generation) so save/load and host/client agree.
    /// The simulated loop mirrors LootContainer.GenerateLoot ordering
    /// (chance roll first, then amount roll, multipliers = 1).
    /// </summary>
    public sealed class DuskDeterminismLootTests
    {
        private static readonly (string ItemId, float Chance, int Min, int Max)[] Entries =
        {
            ("bandage", 0.9f, 1, 3),
            ("canned", 0.7f, 1, 2),
            ("water", 0.8f, 1, 4),
            ("ammo", 0.4f, 2, 8),
            ("medicine", 0.25f, 1, 1),
            ("filter", 0.3f, 1, 2),
            ("parts", 0.5f, 1, 3),
            ("herb", 0.6f, 1, 2),
        };

        private static List<string> SimulateLoot(string containerId, int day, int generation)
        {
            var rng = new DuskRandom(DuskStreamSeed.Combine(containerId, day, generation));
            var result = new List<string>();
            foreach ((string itemId, float chance, int min, int max) in Entries)
            {
                if (rng.NextFloat() > chance)
                {
                    continue;
                }

                result.Add(itemId + ":" + rng.Range(min, max + 1));
            }

            return result;
        }

        [Test]
        public void SameIdentityDayAndGeneration_ProducesIdenticalLootSequence()
        {
            List<string> first = SimulateLoot("locker_1", 3, 0);
            List<string> regeneratedAfterReload = SimulateLoot("locker_1", 3, 0);

            Assert.That(regeneratedAfterReload, Is.EqualTo(first),
                "Reloading on the same day must regenerate the identical loot stream.");
        }

        [Test]
        public void DifferentDayGenerationOrContainer_ProducesDifferentLootSequence()
        {
            List<string> baseline = SimulateLoot("locker_1", 3, 0);

            Assert.That(SimulateLoot("locker_1", 4, 0), Is.Not.EqualTo(baseline));
            Assert.That(SimulateLoot("locker_1", 3, 1), Is.Not.EqualTo(baseline));
            Assert.That(SimulateLoot("locker_2", 3, 0), Is.Not.EqualTo(baseline));
        }

        [Test]
        public void StableHash_IsProcessIndependentAndIdentitySensitive()
        {
            Assert.That(DuskStreamSeed.StableHash("locker_1"),
                Is.EqualTo(DuskStreamSeed.StableHash("locker_1")));
            Assert.That(DuskStreamSeed.StableHash("locker_1"),
                Is.Not.EqualTo(DuskStreamSeed.StableHash("locker_2")));
            Assert.That(DuskStreamSeed.StableHash(null), Is.EqualTo(0u));
            Assert.That(DuskStreamSeed.StableHash(string.Empty), Is.EqualTo(0u));
        }

        [Test]
        public void RaidRoll_IsPureFunctionOfDay()
        {
            // Mirrors ZombieManager.RollRaid expressions exactly.
            static bool IsRaidNight(int day) =>
                new DuskRandom(DuskStreamSeed.Combine("ZombieManager:Raid", day, 0)).Range(0, 100) < 30;
            static int RaidWaves(int day) =>
                new DuskRandom(DuskStreamSeed.Combine("ZombieManager:RaidWaves", day, 0)).Range(1, 5);

            Assert.That(IsRaidNight(6), Is.True);
            Assert.That(IsRaidNight(6), Is.EqualTo(IsRaidNight(6)), "Reloading on the same day must reproduce the raid night.");
            Assert.That(IsRaidNight(5), Is.False);
            Assert.That(RaidWaves(5), Is.EqualTo(3));
            Assert.That(RaidWaves(5), Is.EqualTo(RaidWaves(5)));
        }

        [Test]
        public void AcidRoll_IsStableWithinDayAndVariesByDay()
        {
            // Mirrors RainManager.RollAcidForDay at 50% chance.
            static bool IsAcid(int day) =>
                new DuskRandom(DuskStreamSeed.Combine("RainManager:Acid", day, 0)).Range(0, 100) < 50;

            Assert.That(IsAcid(12), Is.True);
            Assert.That(IsAcid(12), Is.EqualTo(IsAcid(12)));
            Assert.That(IsAcid(5), Is.False);
        }

        [Test]
        public void AnomalyDayStream_ReplaysForSameDayOnly()
        {
            // Mirrors AnomalyManager.NewDay: one stream per day, draws in order.
            static float[] DayDraws(int day)
            {
                var rng = new DuskRandom(DuskStreamSeed.Combine("AnomalyManager", day, 0));
                return new[] { rng.NextFloat(), rng.NextFloat(), rng.NextFloat() };
            }

            Assert.That(DayDraws(4), Is.EqualTo(DayDraws(4)));
            Assert.That(DayDraws(4), Is.Not.EqualTo(DayDraws(5)));
        }

        [Test]
        public void ActiveSource_ContainsNoUnityEngineRandomCalls()
        {
            // P1-006 gate: authoritative simulation must use DuskRandom streams.
            // Word-boundary pattern avoids matching DuskRandom.*; comment lines excluded.
            var pattern = new Regex(@"\bRandom\.(Range|value|insideUnitCircle|onUnitSphere|rotation|position)\b");
            string root = Directory.GetCurrentDirectory();
            var offenders = new List<string>();
            foreach (string dir in new[] { "_Core", "_Infrastructure", "Features", "Presentation" })
            {
                string path = Path.Combine(root, "Assets", dir);
                if (!Directory.Exists(path))
                {
                    continue;
                }

                foreach (string file in Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories))
                {
                    string[] lines = File.ReadAllLines(file);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string trimmed = lines[i].TrimStart();
                        if (trimmed.StartsWith("//"))
                        {
                            continue;
                        }

                        if (pattern.IsMatch(lines[i]))
                        {
                            offenders.Add(file.Substring(root.Length + 1) + ":" + (i + 1));
                        }
                    }
                }
            }

            Assert.That(offenders, Is.Empty,
                "UnityEngine.Random usage in active source:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void DuskRandom_SameSeed_ProducesSameStream()
        {
            var a = new DuskRandom(0xD15CA7u);
            var b = new DuskRandom(0xD15CA7u);
            for (int i = 0; i < 16; i++)
            {
                Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
            }
        }
    }
}
