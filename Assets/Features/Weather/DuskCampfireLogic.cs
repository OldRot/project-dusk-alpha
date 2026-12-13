using System;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;

namespace DuskFeatures.Weather
{
    /// <summary>Deterministic campfire rules, independent of scene objects and rendering.</summary>
    public static class DuskCampfireLogic
    {
        public const float InitialFuelSeconds = 240f;
        public const float WoodFuelSeconds = 90f;
        public const float MaximumFuelSeconds = 600f;
        public const float HeatRadius = 8f;
        public const float InteractionDistance = 4f;
        public const float PlacementDistance = 2.4f;
        public const float MinimumSeparation = 2.5f;
        public const int MaximumCampfires = 24;

        public static bool IsLit(DuskCampfireState state) => state.FuelSeconds > 0f;

        public static void Tick(ref DuskCampfireState state, float deltaSeconds)
        {
            state.FuelSeconds = Math.Clamp(state.FuelSeconds - MathF.Max(0f, deltaSeconds), 0f, MaximumFuelSeconds);
        }

        public static bool AddWood(ref DuskCampfireState state)
        {
            if (state.FuelSeconds >= MaximumFuelSeconds - .01f) return false;
            state.FuelSeconds = Math.Clamp(state.FuelSeconds + WoodFuelSeconds, 0f, MaximumFuelSeconds);
            return true;
        }

        public static float Warmth(DuskCampfireState state, Vector3Like position)
        {
            if (!IsLit(state)) return 0f;
            float dx = position.X - state.X;
            float dy = position.Y - state.Y;
            float dz = position.Z - state.Z;
            float distance = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            return Math.Clamp(1f - distance / HeatRadius, 0f, 1f);
        }

        public static bool CanRest(DuskCampfireState state, Vector3Like position)
            => Warmth(state, position) > 0f;
    }
}


