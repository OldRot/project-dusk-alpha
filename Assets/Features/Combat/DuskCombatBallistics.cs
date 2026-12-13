using DuskCore.Math;
using DuskCore.Types;
using UnityEngine;

namespace DuskFeatures.Combat
{
    public enum DuskWeaponCommandKind
    {
        Fire = 1,
        Reload = 2
    }

    public readonly struct DuskShotSolution
    {
        public Vector3 Direction { get; }
        public float SpreadDegrees { get; }
        public int ShotIndex { get; }

        public DuskShotSolution(Vector3 direction, float spreadDegrees, int shotIndex)
        {
            Direction = direction;
            SpreadDegrees = spreadDegrees;
            ShotIndex = shotIndex;
        }
    }

    /// <summary>Pure deterministic weapon timing and spread calculations.</summary>
    public static class DuskCombatBallistics
    {
        public const float FireIntervalSeconds = .1f;
        public const float ReloadDurationSeconds = DuskWeaponContract.ReloadDurationSeconds;
        public const float MaximumRangeMeters = 120f;
        public const float BaseDamage = DuskWeaponContract.BaseDamage;
        public const float HeadshotMultiplier = DuskWeaponContract.HeadshotMultiplier;

        public static float SpreadDegrees(bool aiming, bool moving, float fatigue, int shotIndex)
        {
            float spread = aiming ? .32f : 2.4f;
            if (moving) spread += aiming ? .55f : 1.15f;
            if (fatigue >= 25f) spread += Mathf.Lerp(0f, .9f, Mathf.Clamp01((fatigue - 25f) / 75f));
            int safeIndex = Mathf.Max(0, shotIndex);
            spread += Mathf.Min(1.25f, safeIndex * .055f);
            return Mathf.Clamp(spread, .2f, 5f);
        }

        public static DuskShotSolution Solve(float yawDegrees, float pitchDegrees, bool aiming, bool moving,
            float fatigue, int shotIndex)
        {
            float spread = SpreadDegrees(aiming, moving, fatigue, shotIndex);
            uint seed = 0xD15CA7u ^ ((uint)Mathf.Max(0, shotIndex) * 0x9E3779B9u);
            var random = new DuskRandom(seed);
            float yaw = yawDegrees + (random.NextFloat() * 2f - 1f) * spread;
            float pitch = Mathf.Clamp(pitchDegrees + (random.NextFloat() * 2f - 1f) * spread, -89f, 89f);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            return new DuskShotSolution(rotation * Vector3.forward, spread, shotIndex);
        }

        public static bool IsValidAim(float yawDegrees, float pitchDegrees)
            => IsFinite(yawDegrees) && IsFinite(pitchDegrees) &&
               Mathf.Abs(yawDegrees) <= 100000f && pitchDegrees >= -89f && pitchDegrees <= 89f;

        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
