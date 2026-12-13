using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskFeatures.Player;
using DuskFeatures.World;
using DuskInfrastructure.Networking;
using Mirror;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextAuthorityTests
    {
        [Test]
        public void NetworkGuard_RejectsReplayAndNonIncreasingSequences()
        {
            var guard = new DuskNetworkRequestGuard();
            Assert.That(guard.TryAcceptAction(7, 1, (int)DuskSurvivalActionKind.DrinkWater, 0f),
                Is.EqualTo(DuskNetworkRequestDecision.Accepted));
            Assert.That(guard.TryAcceptAction(7, 1, (int)DuskSurvivalActionKind.DrinkWater, .1f),
                Is.EqualTo(DuskNetworkRequestDecision.InvalidSequence));
            Assert.That(guard.TryAcceptAction(7, 0, (int)DuskSurvivalActionKind.DrinkWater, .2f),
                Is.EqualTo(DuskNetworkRequestDecision.InvalidSequence));
            Assert.That(guard.TryAcceptAction(7, 2, (int)DuskSurvivalActionKind.DrinkWater, .3f),
                Is.EqualTo(DuskNetworkRequestDecision.Accepted));
        }

        [Test]
        public void NetworkGuard_RateLimitsSurvivalActionSpamPerConnection()
        {
            var guard = new DuskNetworkRequestGuard();
            for (uint sequence = 1; sequence <= DuskNetworkRequestGuard.MaximumActionsPerWindow; sequence++)
                Assert.That(guard.TryAcceptAction(3, sequence, (int)DuskSurvivalActionKind.DrinkWater, 1f),
                    Is.EqualTo(DuskNetworkRequestDecision.Accepted));

            Assert.That(guard.TryAcceptAction(3, DuskNetworkRequestGuard.MaximumActionsPerWindow + 1,
                    (int)DuskSurvivalActionKind.DrinkWater, 1f),
                Is.EqualTo(DuskNetworkRequestDecision.RateLimited));
            Assert.That(guard.TryAcceptAction(4, 1, (int)DuskSurvivalActionKind.DrinkWater, 1f),
                Is.EqualTo(DuskNetworkRequestDecision.Accepted),
                "A rate limit must never block another connection.");
            Assert.That(guard.TryAcceptAction(3, DuskNetworkRequestGuard.MaximumActionsPerWindow + 2,
                    (int)DuskSurvivalActionKind.DrinkWater, 2.01f),
                Is.EqualTo(DuskNetworkRequestDecision.Accepted));
        }

        [Test]
        public void NetworkGuard_RejectsInvalidMovementPayloadsAndUnknownActions()
        {
            var guard = new DuskNetworkRequestGuard();
            var invalid = new DuskInputMessage { MoveX = float.NaN, MoveZ = 0f, Sprint = 0f, Yaw = 0f, Sequence = 1 };
            Assert.That(guard.TryAcceptInput(1, invalid, 0f), Is.EqualTo(DuskNetworkRequestDecision.InvalidPayload));

            invalid = new DuskInputMessage { MoveX = 2f, MoveZ = 0f, Sprint = 0f, Yaw = 0f, Sequence = 2 };
            Assert.That(guard.TryAcceptInput(1, invalid, 0f), Is.EqualTo(DuskNetworkRequestDecision.InvalidPayload));

            invalid = new DuskInputMessage { MoveX = 0f, MoveZ = 0f, Sprint = 2f, Yaw = 0f, Sequence = 3 };
            Assert.That(guard.TryAcceptInput(1, invalid, 0f), Is.EqualTo(DuskNetworkRequestDecision.InvalidPayload));

            Assert.That(guard.TryAcceptAction(1, 1, 999, 0f), Is.EqualTo(DuskNetworkRequestDecision.InvalidAction));

            var valid = new DuskInputMessage { MoveX = .5f, MoveZ = -.25f, Sprint = 1f, Yaw = 123f, Sequence = 4 };
            Assert.That(guard.TryAcceptInput(1, valid, 0f), Is.EqualTo(DuskNetworkRequestDecision.Accepted));
        }

        [Test]
        public void NetworkProtocol_RoundTripsSurvivalInventoryAndCampfireMessages()
        {
            DuskNextNetworkProtocol.EnsureRegistered();

            var writer = new NetworkWriter();
            Writer<DuskSurvivalActionMessage>.write(writer, new DuskSurvivalActionMessage
            {
                Kind = (int)DuskSurvivalActionKind.BuildCampfire,
                Sequence = 42
            });
            DuskSurvivalActionMessage action = Reader<DuskSurvivalActionMessage>.read(new NetworkReader(writer));
            Assert.That(action.Kind, Is.EqualTo((int)DuskSurvivalActionKind.BuildCampfire));
            Assert.That(action.Sequence, Is.EqualTo(42));

            writer = new NetworkWriter();
            Writer<DuskInventoryStateMessage>.write(writer, new DuskInventoryStateMessage
            {
                Entries = new[]
                {
                    new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 7 },
                    new DuskInventoryEntry { Kind = ResourceKind.Medicine, Amount = 2 }
                }
            });
            DuskInventoryStateMessage inventory = Reader<DuskInventoryStateMessage>.read(new NetworkReader(writer));
            Assert.That(inventory.Entries.Length, Is.EqualTo(2));
            Assert.That(inventory.Entries[0].Kind, Is.EqualTo(ResourceKind.Wood));
            Assert.That(inventory.Entries[0].Amount, Is.EqualTo(7));
            Assert.That(inventory.Entries[1].Amount, Is.EqualTo(2));

            writer = new NetworkWriter();
            Writer<DuskCampfireStateMessage>.write(writer, new DuskCampfireStateMessage
            {
                Campfires = new[] { new DuskCampfireState { X = 2f, Y = 30f, Z = -4f, FuelSeconds = 91f } }
            });
            DuskCampfireStateMessage campfires = Reader<DuskCampfireStateMessage>.read(new NetworkReader(writer));
            Assert.That(campfires.Campfires.Length, Is.EqualTo(1));
            Assert.That(campfires.Campfires[0].FuelSeconds, Is.EqualTo(91f).Within(.001f));
        }

        [Test]
        public void SurvivalInventory_IsolatesOwnersAndRejectsOverflow()
        {
            var root = new GameObject("Survival Inventory Test");
            try
            {
                DuskSurvivalGameplay gameplay = root.AddComponent<DuskSurvivalGameplay>();
                gameplay.EnsureInventoryOwner(11, true);
                gameplay.EnsureInventoryOwner(22, true);

                Assert.That(gameplay.GetResource(11, ResourceKind.Water), Is.EqualTo(2));
                Assert.That(gameplay.GetResource(22, ResourceKind.Water), Is.EqualTo(2));
                Assert.That(gameplay.RemoveResource(11, ResourceKind.Water, 1), Is.True);
                Assert.That(gameplay.GetResource(11, ResourceKind.Water), Is.EqualTo(1));
                Assert.That(gameplay.GetResource(22, ResourceKind.Water), Is.EqualTo(2),
                    "One player's consumption must never mutate another player's bag.");

                Assert.That(gameplay.AddResource(22, ResourceKind.Wood, DuskSurvivalGameplay.MaximumResourceAmount), Is.True);
                Assert.That(gameplay.AddResource(22, ResourceKind.Wood, 1), Is.False);
                Assert.That(gameplay.GetResource(22, ResourceKind.Wood),
                    Is.EqualTo(DuskSurvivalGameplay.MaximumResourceAmount));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SpawnCityDetails_AreDeterministicForTheSameSeed()
        {
            var firstRoot = new GameObject("First Spawn Details");
            var secondRoot = new GameObject("Second Spawn Details");
            try
            {
                DuskSpawnCityDetails.Build(firstRoot.transform, new DuskWorldGenerator(777u));
                DuskSpawnCityDetails.Build(secondRoot.transform, new DuskWorldGenerator(777u));

                Transform[] first = firstRoot.GetComponentsInChildren<Transform>(true)
                    .Where(value => value.name.StartsWith("Collapsed Rubble", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Moss Covered Rubble", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Derelict", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Abandoned", StringComparison.Ordinal))
                    .OrderBy(value => value.name, StringComparer.Ordinal)
                    .ToArray();
                Transform[] second = secondRoot.GetComponentsInChildren<Transform>(true)
                    .Where(value => value.name.StartsWith("Collapsed Rubble", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Moss Covered Rubble", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Derelict", StringComparison.Ordinal) ||
                                   value.name.StartsWith("Abandoned", StringComparison.Ordinal))
                    .OrderBy(value => value.name, StringComparer.Ordinal)
                    .ToArray();

                Assert.That(first.Length, Is.GreaterThan(0));
                Assert.That(second.Length, Is.EqualTo(first.Length));
                for (int i = 0; i < first.Length; i++)
                {
                    Assert.That(second[i].name, Is.EqualTo(first[i].name));
                    Assert.That(second[i].position, Is.EqualTo(first[i].position));
                    Assert.That(second[i].rotation, Is.EqualTo(first[i].rotation));
                    Assert.That(second[i].localScale, Is.EqualTo(first[i].localScale));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(firstRoot);
                UnityEngine.Object.DestroyImmediate(secondRoot);
            }
        }

        [Test]
        public void WorldRenderer_ReinitializeWithNewSeedDisposesThePreviousChunks()
        {
            var root = new GameObject("Seed Reset Renderer");
            var player = new GameObject("Seed Reset Player");
            player.transform.SetParent(root.transform, false);
            try
            {
                DuskWorldRenderer renderer = root.AddComponent<DuskWorldRenderer>();
                renderer.Initialize(111u, player.transform);
                renderer.RebuildVisibleChunks(false);
                renderer.RebuildVisibleChunks(false);
                renderer.RebuildVisibleChunks(false);
                Assert.That(renderer.ChunkCount, Is.GreaterThan(0), "The test must create at least one old chunk.");

                renderer.Initialize(222u, player.transform);
                Assert.That(renderer.CurrentSeed, Is.EqualTo(222u));
                Assert.That(renderer.ChunkCount, Is.Zero, "Old chunks must not survive a seed rebuild.");
                Assert.That(renderer.StreamedChunkCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
