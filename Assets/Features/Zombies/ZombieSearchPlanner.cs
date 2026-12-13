using DuskCore.Math;
using UnityEngine;

namespace DuskFeatures
{
    /// <summary>One deterministic search waypoint and its bounded dwell duration.</summary>
    public readonly struct ZombieSearchDecision
    {
        public Vector3 Target { get; }
        public float Duration { get; }

        public ZombieSearchDecision(Vector3 target, float duration)
        {
            Target = target;
            Duration = duration;
        }
    }

    /// <summary>
    /// Seeded planner for bounded waypoints around a last-known target position.
    /// The sequence never depends on frame rate or UnityEngine.Random.
    /// </summary>
    public sealed class ZombieSearchPlanner
    {
        public const float MinimumRadius = 1f;
        public const float MaximumRadius = 12f;
        public const float MinimumDurationSeconds = .5f;
        public const float MaximumDurationSeconds = 3f;

        private const int WaypointCount = 4;

        private readonly uint seed;
        private int step;

        public ZombieSearchPlanner(uint seed)
        {
            this.seed = seed == 0u ? 0x9E3779B9u : seed;
        }

        public int Step => step;

        public ZombieSearchDecision Next(Vector3 center, float radius, float intervalSeconds)
        {
            float safeRadius = Mathf.Clamp(radius, MinimumRadius, MaximumRadius);
            float safeInterval = Mathf.Clamp(intervalSeconds, MinimumDurationSeconds, MaximumDurationSeconds);
            var random = new DuskRandom(Mix(seed, (uint)step));
            int currentStep = step;
            step++;

            Vector3 target;
            if (currentStep == 0)
            {
                // Inspect the last-known position itself before expanding around it.
                target = center;
            }
            else
            {
                float sector = (currentStep - 1) * Mathf.PI * 2f / WaypointCount;
                float angle = sector + random.Range(-.35f, .35f);
                float radial = random.Range(safeRadius * .35f, safeRadius);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                target = center + direction * radial;
                target.y = center.y;
            }

            float duration = currentStep == 0
                ? safeInterval * .6f
                : safeInterval + random.Range(-.25f, .5f);
            duration = Mathf.Clamp(duration, MinimumDurationSeconds, MaximumDurationSeconds);
            return new ZombieSearchDecision(target, duration);
        }

        private static uint Mix(uint value, uint step)
        {
            unchecked
            {
                uint mixed = value ^ (step + 0x9E3779B9u + (value << 6) + (value >> 2));
                mixed ^= mixed >> 16;
                mixed *= 0x7FEB352Du;
                mixed ^= mixed >> 15;
                mixed *= 0x846CA68Bu;
                mixed ^= mixed >> 16;
                return mixed == 0u ? 0xA341316Cu : mixed;
            }
        }
    }
}
