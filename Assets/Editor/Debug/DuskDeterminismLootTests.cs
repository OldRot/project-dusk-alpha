using System.Collections.Generic;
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
