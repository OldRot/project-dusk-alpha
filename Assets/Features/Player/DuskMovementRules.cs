using DuskCore.Types;
using UnityEngine;

namespace DuskFeatures.Player
{
    /// <summary>Pure rules shared by local prediction and authoritative LAN movement.</summary>
    public static class DuskMovementRules
    {
        public const float MinimumSprintStamina = 8f;
        public const float FatigueUnlockThreshold = 25f;
        public const float MaximumFatigue = 100f;

        public static bool CanSprint(DuskPlayerState state, float sprintIntent, bool moving)
        {
            if (!moving || sprintIntent <= .01f) return false;
            if (!IsFinite(state.Stamina) || !IsFinite(state.Fatigue)) return false;
            if (state.Stamina < MinimumSprintStamina) return false;
            return state.Fatigue < FatigueUnlockThreshold;
        }

        public static float EffectiveSprint(DuskPlayerState state, float sprintIntent, bool moving)
            => CanSprint(state, sprintIntent, moving) ? Mathf.Clamp01(sprintIntent) : 0f;

        public static float SpeedMultiplier(DuskPlayerState state)
        {
            float stamina = IsFinite(state.Stamina) ? Mathf.Clamp(state.Stamina, 0f, 100f) : 0f;
            float fatigue = IsFinite(state.Fatigue) ? Mathf.Clamp(state.Fatigue, 0f, MaximumFatigue) : MaximumFatigue;
            float multiplier = 1f;
            if (stamina < 20f) multiplier *= Mathf.Lerp(.72f, 1f, stamina / 20f);
            if (fatigue >= FatigueUnlockThreshold)
                multiplier *= Mathf.Lerp(.82f, 1f, 1f - (fatigue - FatigueUnlockThreshold) /
                    (MaximumFatigue - FatigueUnlockThreshold));
            return Mathf.Clamp(multiplier, .55f, 1f);
        }

        public static bool IsSprintLocked(DuskPlayerState state)
            => !IsFinite(state.Stamina) || !IsFinite(state.Fatigue) ||
               state.Stamina < MinimumSprintStamina || state.Fatigue >= FatigueUnlockThreshold;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
