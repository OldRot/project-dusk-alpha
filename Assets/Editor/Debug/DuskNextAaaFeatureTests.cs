using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DuskCore.Types;
using DuskCore.Runtime;
using DuskFeatures;
using DuskFeatures.Combat;
using DuskFeatures.Player;
using DuskFeatures.Weather;
using DuskFeatures.World;
using DuskInfrastructure.Networking;
using DuskPresentation.Menus;
using DuskPresentation.Settings;
using Mirror;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    /// <summary>Focused EditMode guarantees for the AAA movement, survival, combat and AI contracts.</summary>
    public sealed class DuskNextAaaFeatureTests
    {
        [Test]
        public void MovementRules_GateSprintAndBoundDegradedSpeed()
        {
            var ready = new DuskPlayerState { Stamina = 100f, Fatigue = 0f };
            var exhausted = new DuskPlayerState { Stamina = DuskMovementRules.MinimumSprintStamina - .01f, Fatigue = 0f };
            var fatigued = new DuskPlayerState { Stamina = 100f, Fatigue = DuskMovementRules.FatigueUnlockThreshold };
            var invalid = new DuskPlayerState { Stamina = float.NaN, Fatigue = 0f };

            Assert.That(DuskMovementRules.CanSprint(ready, 1f, true), Is.True);
            Assert.That(DuskMovementRules.CanSprint(ready, 1f, false), Is.False);
            Assert.That(DuskMovementRules.CanSprint(exhausted, 1f, true), Is.False);
            Assert.That(DuskMovementRules.CanSprint(fatigued, 1f, true), Is.False);
            Assert.That(DuskMovementRules.CanSprint(invalid, 1f, true), Is.False);
            Assert.That(DuskMovementRules.EffectiveSprint(exhausted, 1f, true), Is.Zero);

            Assert.That(DuskMovementRules.SpeedMultiplier(ready), Is.EqualTo(1f).Within(.0001f));
            float degraded = DuskMovementRules.SpeedMultiplier(new DuskPlayerState { Stamina = 0f, Fatigue = 100f });
            Assert.That(degraded, Is.InRange(.55f, 1f));
            Assert.That(degraded, Is.LessThan(1f));
        }

        [Test]
        public void PlayerSimulation_ClampsRestoredFatigueAndReportsStableNeedStages()
        {
            var player = new PlayerSimulation("test", "Tester");
            player.RestoreState(new DuskPlayerState
            {
                Health = 50f,
                Hunger = 50f,
                Thirst = 50f,
                Stamina = 50f,
                Fatigue = 500f,
                Temperature = 37f,
                Radiation = 0f,
                Morale = 70f
            });

            Assert.That(player.State.Fatigue, Is.EqualTo(100f));
            Assert.That(player.NeedStage, Is.EqualTo(DuskNeedStage.Emergency));

            player.RestoreState(new DuskPlayerState { Hunger = 50f, Thirst = 100f, Temperature = 37f, Fatigue = 0f, Morale = 70f });
            Assert.That(player.NeedStage, Is.EqualTo(DuskNeedStage.Stable));
            player.RestoreState(new DuskPlayerState { Hunger = 0f, Thirst = 100f, Temperature = 37f, Fatigue = 0f, Morale = 70f });
            Assert.That(player.NeedStage, Is.EqualTo(DuskNeedStage.Emergency));
            player.RestoreState(new DuskPlayerState { Hunger = 30f, Thirst = 100f, Temperature = 37f, Fatigue = 0f, Morale = 70f });
            Assert.That(player.NeedStage, Is.EqualTo(DuskNeedStage.Watch));
        }

        [Test]
        public void SurvivalRecipe_FailedCraftLeavesEveryResourceUnchanged()
        {
            var host = new GameObject("AAA survival recipe test");
            try
            {
                var gameplay = host.AddComponent<DuskSurvivalGameplay>();
                gameplay.EnsureInventoryOwner(7, false);
                Assert.That(gameplay.AddResource(7, ResourceKind.Herb, 1), Is.True);

                DuskInventoryEntry[] before = gameplay.CaptureInventory(7);
                Assert.That(gameplay.TryCraftRecipe(7, DuskSurvivalRecipes.Bandage), Is.False);
                Assert.That(gameplay.CaptureInventory(7), Is.EqualTo(before));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SurvivalRecipe_DuplicateIngredientsCannotPartiallyConsumeInventory()
        {
            var host = new GameObject("AAA duplicate recipe test");
            try
            {
                var gameplay = host.AddComponent<DuskSurvivalGameplay>();
                gameplay.EnsureInventoryOwner(9, false);
                Assert.That(gameplay.AddResource(9, ResourceKind.Herb, 3), Is.True);

                var recipe = new DuskSurvivalRecipe(
                    "Invalid duplicate recipe",
                    new[]
                    {
                        new DuskRecipeIngredient(ResourceKind.Herb, 2),
                        new DuskRecipeIngredient(ResourceKind.Herb, 2)
                    },
                    ResourceKind.Medicine, 1, "missing", "crafted");
                DuskInventoryEntry[] before = gameplay.CaptureInventory(9);

                Assert.That(gameplay.TryCraftRecipe(9, recipe), Is.False);
                Assert.That(gameplay.CaptureInventory(9), Is.EqualTo(before));
                Assert.That(gameplay.GetResource(9, ResourceKind.Herb), Is.EqualTo(3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CombatBallistics_AreDeterministicAndRejectMalformedAim()
        {
            DuskShotSolution first = DuskCombatBallistics.Solve(42f, -8f, true, false, 12f, 7);
            DuskShotSolution second = DuskCombatBallistics.Solve(42f, -8f, true, false, 12f, 7);
            Assert.That(second.Direction.x, Is.EqualTo(first.Direction.x).Within(.0001f));
            Assert.That(second.Direction.y, Is.EqualTo(first.Direction.y).Within(.0001f));
            Assert.That(second.Direction.z, Is.EqualTo(first.Direction.z).Within(.0001f));
            Assert.That(second.SpreadDegrees, Is.EqualTo(first.SpreadDegrees).Within(.0001f));
            Assert.That(DuskCombatBallistics.SpreadDegrees(true, false, 0f, 0), Is.LessThan(
                DuskCombatBallistics.SpreadDegrees(false, false, 0f, 0)));
            Assert.That(DuskCombatBallistics.IsValidAim(0f, 0f), Is.True);
            Assert.That(DuskCombatBallistics.IsValidAim(float.NaN, 0f), Is.False);
            Assert.That(DuskCombatBallistics.IsValidAim(0f, 100f), Is.False);
        }

        [Test]
        public void NetworkProtocol_RoundTripsIntentAndWeaponResultWithoutAuthorityPayloads()
        {
            DuskNextNetworkProtocol.EnsureRegistered();
            var writer = new NetworkWriter();
            var action = new DuskSurvivalActionMessage { Kind = (int)DuskSurvivalActionKind.CraftBandage, Sequence = 42 };
            Writer<DuskSurvivalActionMessage>.write(writer, action);
            DuskSurvivalActionMessage actionResult = Reader<DuskSurvivalActionMessage>.read(new NetworkReader(writer));
            Assert.That(actionResult.Kind, Is.EqualTo(action.Kind));
            Assert.That(actionResult.Sequence, Is.EqualTo(action.Sequence));

            writer.Reset();
            var request = new DuskWeaponRequestMessage
            {
                Kind = (int)DuskWeaponCommandKind.Fire,
                Sequence = 43,
                AimYaw = 12f,
                AimPitch = -4f,
                IsAiming = true
            };
            Writer<DuskWeaponRequestMessage>.write(writer, request);
            DuskWeaponRequestMessage requestResult = Reader<DuskWeaponRequestMessage>.read(new NetworkReader(writer));
            Assert.That(requestResult.Kind, Is.EqualTo(request.Kind));
            Assert.That(requestResult.Sequence, Is.EqualTo(request.Sequence));
            Assert.That(requestResult.AimYaw, Is.EqualTo(request.AimYaw).Within(.0001f));
            Assert.That(requestResult.AimPitch, Is.EqualTo(request.AimPitch).Within(.0001f));
            Assert.That(requestResult.IsAiming, Is.True);

            writer.Reset();
            var shot = new DuskWeaponResultMessage
            {
                Sequence = 43, Accepted = true, Hit = true, Magazine = 29, Reserve = 120,
                Damage = 34f, ReloadRemaining = 0f
            };
            Writer<DuskWeaponResultMessage>.write(writer, shot);
            DuskWeaponResultMessage shotResult = Reader<DuskWeaponResultMessage>.read(new NetworkReader(writer));
            Assert.That(shotResult.Hit, Is.True);
            Assert.That(shotResult.Magazine, Is.EqualTo(29));
            Assert.That(shotResult.Damage, Is.EqualTo(34f).Within(.0001f));

            writer.Reset();
            var threat = new DuskThreatStateMessage { Engaged = 2, Searching = 3 };
            Writer<DuskThreatStateMessage>.write(writer, threat);
            DuskThreatStateMessage threatResult = Reader<DuskThreatStateMessage>.read(new NetworkReader(writer));
            Assert.That(threatResult.Engaged, Is.EqualTo(2));
            Assert.That(threatResult.Searching, Is.EqualTo(3));
        }

        [Test]
        public void NetworkProtocol_WritersRejectInvalidHostSnapshots()
        {
            DuskNextNetworkProtocol.EnsureRegistered();

            Assert.Throws<System.FormatException>(() =>
            {
                Writer<DuskPlayerStateMessage>.write(new NetworkWriter(), new DuskPlayerStateMessage
                {
                    ConnectionId = 1u,
                    Health = 100f,
                    Hunger = 100f,
                    Thirst = 100f,
                    Stamina = float.NaN,
                    Fatigue = 0f,
                    Temperature = 37f,
                    Radiation = 0f,
                    Morale = 70f
                });
            }, "The host must not serialize malformed vitals.");

            Assert.Throws<System.FormatException>(() =>
            {
                Writer<DuskWeaponResultMessage>.write(new NetworkWriter(), new DuskWeaponResultMessage
                {
                    Sequence = 1u,
                    Accepted = true,
                    Hit = false,
                    Magazine = -1,
                    Reserve = 10,
                    Damage = 0f,
                    ReloadRemaining = 0f
                });
            }, "The host must not serialize malformed weapon results.");
        }

        [Test]
        public void NetworkProtocol_RejectsMalformedWeaponResultSnapshot()
        {
            DuskNextNetworkProtocol.EnsureRegistered();

            var writer = new NetworkWriter();
            writer.WriteUInt(4u);
            writer.WriteBool(true);
            writer.WriteBool(false);
            writer.WriteInt(-1);
            writer.WriteInt(10);
            writer.WriteFloat(float.NaN);
            writer.WriteFloat(0f);

            Assert.Throws<System.FormatException>(() =>
            {
                Reader<DuskWeaponResultMessage>.read(new NetworkReader(writer));
            }, "Invalid weapon results must never cross the network boundary.");
        }

        [Test]
        public void NetworkProtocol_RejectsMalformedPlayerVitalsSnapshot()
        {
            DuskNextNetworkProtocol.EnsureRegistered();

            var writer = new NetworkWriter();
            writer.WriteUInt(7u);
            writer.WriteFloat(100f);
            writer.WriteFloat(100f);
            writer.WriteFloat(100f);
            writer.WriteFloat(float.NaN);
            writer.WriteFloat(0f);
            writer.WriteFloat(37f);
            writer.WriteFloat(0f);
            writer.WriteFloat(70f);

            Assert.Throws<System.FormatException>(() =>
            {
                Reader<DuskPlayerStateMessage>.read(new NetworkReader(writer));
            }, "Non-finite vitals must never cross the network boundary.");
        }

        [Test]
        public void NetworkProtocol_RejectsMalformedInventoryAndCampfireSnapshots()
        {
            DuskNextNetworkProtocol.EnsureRegistered();

            var writer = new NetworkWriter();
            writer.WriteInt(1);
            writer.WriteInt((int)ResourceKind.Wood);
            writer.WriteInt(-1);
            Assert.Throws<System.FormatException>(() =>
            {
                Reader<DuskInventoryStateMessage>.read(new NetworkReader(writer));
            }, "A negative inventory amount must never cross the network boundary.");

            writer.Reset();
            writer.WriteInt(1);
            writer.WriteInt(999);
            writer.WriteInt(1);
            Assert.Throws<System.FormatException>(() =>
            {
                Reader<DuskInventoryStateMessage>.read(new NetworkReader(writer));
            }, "An undefined resource kind must never cross the network boundary.");

            writer.Reset();
            writer.WriteInt(1);
            writer.WriteFloat(1f);
            writer.WriteFloat(2f);
            writer.WriteFloat(3f);
            writer.WriteFloat(float.NaN);
            Assert.Throws<System.FormatException>(() =>
            {
                Reader<DuskCampfireStateMessage>.read(new NetworkReader(writer));
            }, "Non-finite campfire measurements must never cross the network boundary.");
        }

        [Test]
        public void RequestGuard_RejectsReplayInvalidActionAndRequestFloods()
        {
            var guard = new DuskNetworkRequestGuard();
            Assert.That(guard.TryAcceptAction(1, 1, (int)DuskSurvivalActionKind.DrinkWater, 0f),
                Is.EqualTo(DuskNetworkRequestDecision.Accepted));
            Assert.That(guard.TryAcceptAction(1, 1, (int)DuskSurvivalActionKind.DrinkWater, .01f),
                Is.EqualTo(DuskNetworkRequestDecision.InvalidSequence));
            Assert.That(guard.TryAcceptAction(1, 2, 999, .02f),
                Is.EqualTo(DuskNetworkRequestDecision.InvalidAction));

            for (uint sequence = 2; sequence <= DuskNetworkRequestGuard.MaximumActionsPerWindow; sequence++)
                Assert.That(guard.TryAcceptAction(1, sequence, (int)DuskSurvivalActionKind.EatFood, .1f),
                    Is.EqualTo(DuskNetworkRequestDecision.Accepted));
            Assert.That(guard.TryAcceptAction(1, DuskNetworkRequestGuard.MaximumActionsPerWindow + 1,
                    (int)DuskSurvivalActionKind.EatFood, .2f),
                Is.EqualTo(DuskNetworkRequestDecision.RateLimited));
        }

        [Test]
        public void ZombiePerception_ReactionDelayElapsesWhileTargetRemainsVisible()
        {
            var perception = new ZombiePerceptionState();
            ZombieAwarenessState state = ZombieAwarenessState.Unaware;
            for (int i = 0; i < 12; i++)
            {
                state = perception.Evaluate(new ZombiePerceptionObservation(true, false, 4f,
                    new Vector3(2f, 0f, 3f), true), .1f);
            }

            Assert.That(perception.Awareness, Is.GreaterThanOrEqualTo(ZombiePerceptionState.EngageThreshold));
            Assert.That(state, Is.EqualTo(ZombieAwarenessState.Engaged),
                "A continuously visible target must engage after the bounded reaction delay.");
        }

        [Test]
        public void HudState_UsesLabelsAndSymbolsForNeedAndThreatMeaning()
        {
            var stable = DuskHudState.EvaluateNeed(new DuskPlayerState
            {
                Hunger = 100f, Thirst = 100f, Temperature = 37f, Radiation = 0f, Fatigue = 0f, Morale = 70f
            });
            var emergency = DuskHudState.EvaluateNeed(new DuskPlayerState
            {
                Hunger = 0f, Thirst = 100f, Temperature = 37f, Radiation = 0f, Fatigue = 0f, Morale = 70f
            });
            Assert.That(stable.Stage, Is.EqualTo(DuskNeedStage.Stable));
            Assert.That(stable.Label, Is.Not.Empty);
            Assert.That(stable.Symbol, Is.Not.Empty);
            Assert.That(emergency.Stage, Is.EqualTo(DuskNeedStage.Emergency));
            Assert.That(emergency.Symbol, Is.Not.EqualTo(stable.Symbol),
                "A critical state must remain distinguishable without color.");

            DuskHudThreatSummary threat = DuskHudState.EvaluateThreat(2, 1);
            Assert.That(threat.Label, Does.Contain("2"));
            Assert.That(threat.Symbol, Is.Not.Empty);
            Assert.That(DuskHudState.CompassHeading(0f), Does.Contain("K"));
            Assert.That(DuskHudState.CompassHeading(90f), Does.Contain("D"));
            Assert.That(DuskHudState.CompassHeading(180f), Does.Contain("G"));
            Assert.That(DuskHudState.CompassHeading(270f), Does.Contain("B"));
        }

        [Test]
        public void Hud_BuildsAccessibleCompassHitMarkerAndWeaponState()
        {
            var host = new GameObject("AAA HUD state test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                Assert.That(hud.CompassPanel, Is.Not.Null);
                Assert.That(hud.HitMarkerRoot, Is.Not.Null);
                Assert.That(hud.WeaponModeValue, Is.Not.Null);
                Assert.That(hud.StatusPanel.Find("Status Symbol"), Is.Not.Null);
                Assert.That(hud.StatusPanel.Find("Status Value").GetComponent<TMPro.TMP_Text>().text,
                    Is.Not.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Hud_ResponsiveLayoutKeepsPrimaryPanelsInsideTheSafeRoot()
        {
            var host = new GameObject("AAA HUD responsive test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                hud.ApplyResponsiveLayout(640f, 360f);
                Assert.That(hud.VitalsPanel.sizeDelta.x, Is.LessThanOrEqualTo(330f));
                Assert.That(hud.WeaponPanel.sizeDelta.x, Is.LessThanOrEqualTo(230f));
                Assert.That(hud.CompassPanel.anchorMin.x, Is.EqualTo(.5f));

                hud.ApplyResponsiveLayout(3440f, 1440f);
                Assert.That(hud.VitalsPanel.sizeDelta.x, Is.GreaterThan(300f));
                Assert.That(hud.CompassPanel.sizeDelta.x, Is.GreaterThanOrEqualTo(420f));
                Assert.That(hud.WeaponPanel.anchorMax.x, Is.EqualTo(1f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ApprovedBuildings_LayerRealismPbrMapsAndFoliageReceivesRuntimeWetness()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadBuilding(
                out DuskApprovedAssetLibrary.ApprovedMesh building), Is.True);
            Assert.That(building, Is.Not.Null);
            try
            {
                Assert.That(building.Materials, Is.Not.Empty);
                Material surface = building.Materials[0];
                Assert.That(surface, Is.Not.Null);
                Assert.That(surface.HasProperty("_BaseMap"), Is.True);
                Assert.That(surface.GetTexture("_BaseMap"), Is.Not.Null,
                    "The approved building must use the approved realism PBR source as its base layer.");
                Assert.That(surface.HasProperty("_DetailAlbedoMap"), Is.True);
                Assert.That(surface.GetTexture("_DetailAlbedoMap"), Is.Not.Null,
                    "The approved building must keep a complete PBR detail layer.");
            }
            finally
            {
                DuskApprovedAssetLibrary.Release(building);
            }

            Assert.That(DuskApprovedAssetLibrary.TryLoadPine(
                out DuskApprovedAssetLibrary.ApprovedMesh pine), Is.True);
            try
            {
                DuskApprovedAssetLibrary.ApplyWetness(pine, .75f);
                Material[] wetMaterials = pine.Materials.Where(material =>
                    material != null && material.HasProperty("_Wetness")).ToArray();
                Assert.That(wetMaterials, Is.Not.Empty);
                for (int i = 0; i < wetMaterials.Length; i++)
                    Assert.That(wetMaterials[i].GetFloat("_Wetness"), Is.EqualTo(.75f).Within(.0001f));
            }
            finally
            {
                DuskApprovedAssetLibrary.Release(pine);
            }
        }

        [Test]
        public void TerrainAndFoliage_KeepRequiredUrpShadowDepthAndAdditionalLightPasses()
        {
            Shader terrain = Shader.Find("DuskNext/TerrainLit");
            Shader foliage = Shader.Find("DuskNext/FoliageWind");
            Assert.That(terrain, Is.Not.Null);
            Assert.That(foliage, Is.Not.Null);
            var terrainMaterial = new Material(terrain);
            var foliageMaterial = new Material(foliage);
            try
            {
                Assert.That(foliageMaterial.HasProperty("_BaseMap"), Is.True);
                Assert.That(foliageMaterial.HasProperty("_Wetness"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(terrainMaterial);
                UnityEngine.Object.DestroyImmediate(foliageMaterial);
            }

            string renderingRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Assets",
                "_Infrastructure", "Rendering"));
            string terrainSource = File.ReadAllText(Path.Combine(renderingRoot, "DuskNextTerrain.shader"));
            string foliageSource = File.ReadAllText(Path.Combine(renderingRoot, "DuskNextFoliageWind.shader"));
            Assert.That(terrainSource, Does.Contain("Name \"ShadowCaster\""));
            Assert.That(terrainSource, Does.Contain("Name \"DepthOnly\""));
            Assert.That(foliageSource, Does.Contain("Name \"ShadowCaster\""));
            Assert.That(foliageSource, Does.Contain("Name \"DepthOnly\""));
            Assert.That(foliageSource, Does.Contain("_ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS"));
        }

        [Test]
        public void ZombieWanderPlanner_ProducesIdenticalBoundedSequencesForTheSameSeed()
        {
            var first = new ZombieWanderPlanner(918273u);
            var second = new ZombieWanderPlanner(918273u);
            var origin = new Vector3(14f, 3f, -8f);
            for (int i = 0; i < 6; i++)
            {
                ZombieWanderDecision firstDecision = first.Next(origin, 12f, 6f);
                ZombieWanderDecision secondDecision = second.Next(origin, 12f, 6f);
                Assert.That(secondDecision.Target, Is.EqualTo(firstDecision.Target));
                Assert.That(secondDecision.Duration, Is.EqualTo(firstDecision.Duration).Within(.0001f));
                Assert.That(Vector3.Distance(origin, firstDecision.Target), Is.LessThanOrEqualTo(12.0001f));
                Assert.That(firstDecision.Duration, Is.GreaterThanOrEqualTo(.25f));
            }
        }

        [Test]
        public void PresentationAudioAndTerrain_UseStableCategoriesAndWetnessProperties()
        {
            Assert.That(DuskAudioSettings.ClassifyName("Dusk Ambient Wind"),
                Is.EqualTo(DuskAudioSettings.AudioCategory.Ambience));
            Assert.That(DuskAudioSettings.ClassifyName("Dusk Ambient Rain Loop"),
                Is.EqualTo(DuskAudioSettings.AudioCategory.Ambience));
            Assert.That(DuskAudioSettings.ClassifyName("SCART Layered Fire"),
                Is.EqualTo(DuskAudioSettings.AudioCategory.Sfx));
            Assert.That(DuskAudioSettings.ClassifyName("Main Theme"),
                Is.EqualTo(DuskAudioSettings.AudioCategory.Music));

            Shader terrain = Shader.Find("DuskNext/TerrainLit");
            Assert.That(terrain, Is.Not.Null);
            var material = new Material(terrain);
            try
            {
                Assert.That(material.HasProperty("_Wetness"), Is.True);
                Assert.That(material.HasProperty("_DetailScale"), Is.True);
                Assert.That(material.HasProperty("_HeightContrast"), Is.True);
                Assert.That(material.HasProperty("_PuddleStrength"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void PerformanceRates_NormalizeCountersAndRejectInvalidWindows()
        {
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(30, 1f), Is.EqualTo(30));
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(30, 2f), Is.EqualTo(15));
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(1, .25f), Is.EqualTo(4));
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(0, 1f), Is.Zero);
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(-1, 1f), Is.Zero);
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(10, 0f), Is.Zero);
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(10, float.NaN), Is.Zero);
            Assert.That(DuskPerformanceBudget.CalculatePerSecondRate(long.MaxValue, .001f),
                Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void AudioSettings_ApplyAmbienceMultiplierToOneRoutedSource()
        {
            float oldMaster = DuskAudioSettings.MasterVolume;
            bool oldMasterMuted = DuskAudioSettings.MasterMuted;
            float oldAmbience = DuskAudioSettings.AmbienceVolume;
            bool oldAmbienceMuted = DuskAudioSettings.AmbienceMuted;
            var sourceObject = new GameObject("Dusk Ambient Wind Test");
            try
            {
                DuskAudioSettings.MasterVolume = 1f;
                DuskAudioSettings.MasterMuted = false;
                DuskAudioSettings.AmbienceVolume = .5f;
                DuskAudioSettings.AmbienceMuted = false;
                AudioSource source = sourceObject.AddComponent<AudioSource>();
                DuskAudioSettings.ApplyNow(source, .4f);
                Assert.That(source.volume, Is.EqualTo(.2f).Within(.0001f));
            }
            finally
            {
                DuskAudioSettings.MasterVolume = oldMaster;
                DuskAudioSettings.MasterMuted = oldMasterMuted;
                DuskAudioSettings.AmbienceVolume = oldAmbience;
                DuskAudioSettings.AmbienceMuted = oldAmbienceMuted;
                UnityEngine.Object.DestroyImmediate(sourceObject);
            }
        }

        [Test]
        public void PerformanceBudgets_AcceptHealthySamplesAndIdentifyFirstViolation()
        {
            var healthy = new DuskPerformanceSample(121, 4, 2048, 64, 32, 64, 12);
            DuskPerformanceBudgetResult healthyResult = DuskPerformanceBudget.Evaluate(healthy);
            Assert.That(healthyResult.IsWithinBudget, Is.True);
            Assert.That(healthyResult.ViolationCode, Is.Empty);

            var overloaded = new DuskPerformanceSample(122, 4, 2048, 64, 32, 64, 12);
            DuskPerformanceBudgetResult overloadedResult = DuskPerformanceBudget.Evaluate(overloaded);
            Assert.That(overloadedResult.IsWithinBudget, Is.False);
            Assert.That(overloadedResult.ChunksWithinBudget, Is.False);
            Assert.That(overloadedResult.ViolationCode, Is.EqualTo("chunks"));

            var hudOverloaded = new DuskPerformanceSample(9, 4, 120, 8, 2, 3, 13);
            DuskPerformanceBudgetResult hudResult = DuskPerformanceBudget.Evaluate(hudOverloaded);
            Assert.That(hudResult.HudWithinBudget, Is.False);
            Assert.That(hudResult.ViolationCode, Is.EqualTo("hud"));
        }

        [Test]
        public void ZombiePerception_ExpiresBoundedLastKnownSearchMemory()
        {
            var perception = new ZombiePerceptionState();
            Vector3 lastKnown = new Vector3(9f, 0f, -4f);
            for (int i = 0; i < 12; i++)
                perception.Evaluate(new ZombiePerceptionObservation(true, false, 3f, lastKnown, true), .1f);
            Assert.That(perception.State, Is.EqualTo(ZombieAwarenessState.Engaged));
            Assert.That(perception.HasLastKnownPosition, Is.True);

            for (int i = 0; i < 80; i++)
                perception.Evaluate(new ZombiePerceptionObservation(false, false, 999f,
                    Vector3.zero, false), .1f);
            Assert.That(perception.SearchMemoryRemaining, Is.Zero);
            Assert.That(perception.HasLastKnownPosition, Is.False,
                "A lost target must not remain a valid search objective forever.");
            Assert.That(perception.State, Is.EqualTo(ZombieAwarenessState.Unaware));
        }

        [Test]
        public void ZombiePerception_UsesHysteresisBeforeReleasingAnEngagedTarget()
        {
            var perception = new ZombiePerceptionState();
            for (int i = 0; i < 12; i++)
                perception.Evaluate(new ZombiePerceptionObservation(true, false, 4f,
                    new Vector3(2f, 0f, 3f), true), .1f);
            Assert.That(perception.State, Is.EqualTo(ZombieAwarenessState.Engaged));

            perception.Evaluate(new ZombiePerceptionObservation(false, false, 999f,
                Vector3.zero, false), 1f);
            Assert.That(perception.State, Is.EqualTo(ZombieAwarenessState.Engaged),
                "Awareness must fall through the release hysteresis band before the target is dropped.");
            for (int i = 0; i < 4; i++)
                perception.Evaluate(new ZombiePerceptionObservation(false, false, 999f,
                    Vector3.zero, false), 1f);
            Assert.That(perception.State, Is.EqualTo(ZombieAwarenessState.Searching));
            Assert.That(perception.SearchMemoryRemaining, Is.GreaterThan(0f));
        }

        [Test]
        public void ZombiePerceptionClock_UsesFixedTenHertzCadence()
        {
            var clock = new ZombiePerceptionClock();
            Assert.That(ZombiePerceptionClock.IntervalSeconds, Is.EqualTo(.1f).Within(.0001f));
            Assert.That(clock.Advance(.05f), Is.Zero);
            Assert.That(clock.Advance(.05f), Is.EqualTo(1));
            Assert.That(clock.Advance(.25f), Is.EqualTo(2));
            Assert.That(clock.Advance(1f), Is.EqualTo(ZombiePerceptionClock.MaximumUpdatesPerAdvance),
                "A long server stall must not create an unbounded burst of stale observations.");
        }

        [Test]
        public void ZombieSearchPlanner_IsDeterministicAndBoundedAroundLastKnownPosition()
        {
            var first = new ZombieSearchPlanner(12345u);
            var second = new ZombieSearchPlanner(12345u);
            var center = new Vector3(7f, 0f, -3f);

            for (int i = 0; i < 8; i++)
            {
                ZombieSearchDecision a = first.Next(center, 4f, 1.25f);
                ZombieSearchDecision b = second.Next(center, 4f, 1.25f);
                Assert.That(a.Target.x, Is.EqualTo(b.Target.x).Within(.0001f));
                Assert.That(a.Target.y, Is.EqualTo(b.Target.y).Within(.0001f));
                Assert.That(a.Target.z, Is.EqualTo(b.Target.z).Within(.0001f));
                Assert.That(a.Duration, Is.EqualTo(b.Duration).Within(.0001f));
                Assert.That(Vector3.Distance(center, a.Target), Is.LessThanOrEqualTo(4.001f));
                Assert.That(a.Duration, Is.InRange(ZombieSearchPlanner.MinimumDurationSeconds,
                    ZombieSearchPlanner.MaximumDurationSeconds));
            }
            Assert.That(first.Step, Is.EqualTo(8));
        }

        [Test]
        public void ZombieAttackTiming_ClampsTelegraphCooldownAndDuration()
        {
            Assert.That(ZombieAttackTiming.ClampWindUp(-1f),
                Is.EqualTo(ZombieAttackTiming.MinimumWindUpSeconds).Within(.0001f));
            Assert.That(ZombieAttackTiming.ClampWindUp(99f),
                Is.EqualTo(ZombieAttackTiming.MaximumWindUpSeconds).Within(.0001f));
            Assert.That(ZombieAttackTiming.ClampCooldown(0f),
                Is.EqualTo(ZombieAttackTiming.MinimumCooldownSeconds).Within(.0001f));
            Assert.That(ZombieAttackTiming.ClampCooldown(99f),
                Is.EqualTo(ZombieAttackTiming.MaximumCooldownSeconds).Within(.0001f));
            Assert.That(ZombieAttackTiming.ClampDuration(99f, 1f),
                Is.EqualTo(ZombieAttackTiming.MaximumDurationSeconds).Within(.0001f));
            Assert.That(ZombieAttackTiming.ClampReleaseTime(-1f, 1f, 4f),
                Is.EqualTo(1f).Within(.0001f));
        }
    }
}
