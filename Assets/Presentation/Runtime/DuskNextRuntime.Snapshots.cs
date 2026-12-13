using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskInfrastructure.Networking;
using DuskFeatures;
using DuskFeatures.Weather;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskPresentation.Menus;
using DuskPresentation;
using Mirror;
using UnityEngine;

namespace DuskInfrastructure.Runtime
{
    public sealed partial class DuskNextRuntime
    {
        private void ApplyWorldMessage(DuskWorldStateMessage message)
        {
            if (message.Seed == 0 || !Enum.IsDefined(typeof(WeatherKind), message.WeatherKind)) return;
            if (!IsFinite(message.Minute) || !IsFinite(message.Temperature) || !IsFinite(message.Humidity) ||
                !IsFinite(message.Pressure) || !IsFinite(message.Wind) || !IsFinite(message.WindDirection) ||
                !IsFinite(message.Cloudiness) || !IsFinite(message.Precipitation) || !IsFinite(message.Visibility) ||
                !IsFinite(message.Wetness) || !IsFinite(message.Radiation)) return;

            if (message.Seed != worldSeed)
            {
                RebuildWorldForSeed(message.Seed);
            }
            Clock = DuskGameClock.Start(message.Day, message.Minute);
            Weather = new WeatherState
            {
                Kind = (WeatherKind)message.WeatherKind,
                TemperatureC = Mathf.Clamp(message.Temperature, -80f, 65f),
                Humidity = Mathf.Clamp01(message.Humidity),
                PressureHpa = Mathf.Clamp(message.Pressure, 800f, 1200f),
                WindMps = Mathf.Clamp(message.Wind, 0f, 80f),
                WindDirection = Mathf.Repeat(message.WindDirection, 360f),
                Cloudiness = Mathf.Clamp01(message.Cloudiness),
                Precipitation = Mathf.Clamp01(message.Precipitation),
                VisibilityMeters = Mathf.Clamp(message.Visibility, 20f, 5000f),
                Wetness = Mathf.Clamp01(message.Wetness),
                Radiation = Mathf.Clamp01(message.Radiation)
            };
            StateChanged?.Invoke(Clock, Weather);
        }

        private void ApplyPlayerMessage(DuskPlayerStateMessage message)
        {
            if (!DuskNextNetworkProtocol.IsValidPlayerState(message)) return;
            DuskPlayerState previous = LocalPlayer ?? default;
            var state = new DuskPlayerState
            {
                PlayerId = "network", DisplayName = "Dusk Survivor", Health = message.Health, Hunger = message.Hunger,
                Thirst = message.Thirst, Stamina = message.Stamina, Fatigue = message.Fatigue, Temperature = message.Temperature,
                Radiation = message.Radiation, Morale = message.Morale, X = previous.X, Y = previous.Y,
                Z = previous.Z, Yaw = previous.Yaw
            };
            localSimulation?.RestoreState(state);
            LocalPlayer = state;
        }

        private void ApplyInventoryMessage(DuskInventoryStateMessage message)
        {
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null)
            {
                pendingInventoryMessage = message;
                return;
            }
            gameplay.ReplaceInventory(0, message.Entries);
        }

        private DuskThreatStateMessage CaptureAuthoritativeThreatState()
        {
            int engaged = 0;
            int searching = 0;
            ZombieAI[] zombies = FindObjectsByType<ZombieAI>(FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int i = 0; i < zombies.Length; i++)
            {
                ZombieAwarenessState state = zombies[i].AwarenessState;
                if (state == ZombieAwarenessState.Engaged) engaged++;
                else if (state == ZombieAwarenessState.Searching) searching++;
            }
            return new DuskThreatStateMessage
            {
                Engaged = Mathf.Min(engaged, DuskNextNetworkProtocol.MaximumThreatCount),
                Searching = Mathf.Min(searching, DuskNextNetworkProtocol.MaximumThreatCount)
            };
        }

        private void ApplyThreatMessage(DuskThreatStateMessage message)
        {
            if (message.Engaged < 0 || message.Engaged > DuskNextNetworkProtocol.MaximumThreatCount ||
                message.Searching < 0 || message.Searching > DuskNextNetworkProtocol.MaximumThreatCount) return;
            EngagedThreatCount = message.Engaged;
            SearchingThreatCount = message.Searching;
        }

        /// <summary>Rejects a threat snapshot sent by a client.</summary>
        public bool RejectClientThreatState(uint ownerId, DuskThreatStateMessage message) => false;

        /// <summary>Applies a host-authoritative threat snapshot to the local HUD context.</summary>
        public bool ApplyAuthoritativeThreatSnapshot(DuskThreatStateMessage message)
        {
            ApplyThreatMessage(message);
            return EngagedThreatCount == message.Engaged && SearchingThreatCount == message.Searching;
        }

        /// <summary>
        /// Rejects a world snapshot sent by a client. World state is always
        /// produced by the host and broadcast through the server-to-client path.
        /// </summary>
        public bool RejectClientWorldState(uint ownerId, DuskWorldStateMessage message) => false;

        /// <summary>Rejects player vitals sent by a client.</summary>
        public bool RejectClientPlayerState(uint ownerId, DuskPlayerStateMessage message) => false;

        /// <summary>Rejects an inventory snapshot sent by a client.</summary>
        public bool RejectClientInventoryState(uint ownerId, DuskInventoryStateMessage message) => false;

        /// <summary>Rejects a campfire snapshot sent by a client.</summary>
        public bool RejectClientCampfireState(uint ownerId, DuskCampfireStateMessage message) => false;

        /// <summary>Applies a host-authoritative world snapshot to a client runtime.</summary>
        public bool ApplyAuthoritativeWorldSnapshot(DuskWorldStateMessage message)
        {
            ApplyWorldMessage(message);
            return worldSeed == message.Seed && Weather.Kind == (WeatherKind)message.WeatherKind;
        }

        /// <summary>Applies a host-authoritative inventory snapshot to the local client bag.</summary>
        public bool ApplyAuthoritativeInventorySnapshot(DuskInventoryStateMessage message)
        {
            ApplyInventoryMessage(message);
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null) return false;
            DuskInventoryEntry[] entries = gameplay.CaptureInventory(0);
            int expectedWood = entries.FirstOrDefault(entry => entry.Kind == ResourceKind.Wood).Amount;
            return gameplay.GetResource(0, ResourceKind.Wood) == expectedWood;
        }

        /// <summary>Returns the authoritative inventory snapshot for one connection owner.</summary>
        public DuskInventoryEntry[] CaptureAuthoritativeInventory(uint ownerId)
        {
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            return gameplay == null ? Array.Empty<DuskInventoryEntry>() : gameplay.CaptureInventory(ownerId);
        }

        /// <summary>Grants starter resources to one host-owned connection.</summary>
        public void EnsureAuthoritativeInventoryOwner(uint ownerId, bool grantStarterResources)
        {
            EnsureSurvivalGameplay();
            (survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay)?
                .EnsureInventoryOwner(ownerId, grantStarterResources);
        }

        /// <summary>Removes all inventory owned by a disconnected connection.</summary>
        public void RemoveAuthoritativeInventoryOwner(uint ownerId)
        {
            (survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay)?
                .RemoveInventoryOwner(ownerId);
        }

        /// <summary>Returns the current seed used by the generated world.</summary>
        public uint CurrentWorldSeed => worldSeed;

        /// <summary>Returns the current world renderer for integration assertions.</summary>
        public DuskWorldRenderer CurrentWorldRenderer => worldRenderer as DuskWorldRenderer;
    }
}
