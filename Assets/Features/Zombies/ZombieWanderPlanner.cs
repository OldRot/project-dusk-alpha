using DuskCore.Math;
using UnityEngine;

namespace DuskFeatures
{
    /// <summary>One deterministic wander destination and its dwell duration.</summary>
    public readonly struct ZombieWanderDecision
    {
        public Vector3 Target { get; }
        public float Duration { get; }

        public ZombieWanderDecision(Vector3 target, float duration)
        {
            Target = target;
            Duration = duration;
        }
    }

    /// <summary>
    /// Seeded wander planner whose sequence is independent of frame rate and
    /// global Unity random state.
    /// </summary>
    public sealed class ZombieWanderPlanner
    {
        private readonly uint seed;
        private int step;

        public ZombieWanderPlanner(uint seed)
        {
            this.seed = seed == 0u ? 0x9E3779B9u : seed;
        }

        public int Step => step;

        public ZombieWanderDecision Next(Vector3 origin, float radius, float intervalSeconds)
        {
            var random = new DuskRandom(Mix(seed, (uint)step));
            step++;
            float angle = random.Range(0f, Mathf.PI * 2f);
            float radial = Mathf.Sqrt(random.NextFloat()) * Mathf.Max(0f, radius);
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 target = origin + direction * radial;
            float duration = Mathf.Max(.25f, intervalSeconds + random.Range(-1.5f, 2f));
            return new ZombieWanderDecision(target, duration);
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
