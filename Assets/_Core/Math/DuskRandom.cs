using System;

namespace DuskCore.Math
{
    /// <summary>Deterministic, serializable PRNG. Never use UnityEngine.Random in simulation code.</summary>
    [Serializable]
    public struct DuskRandom
    {
        public uint State;

        public DuskRandom(uint seed)
        {
            State = seed == 0u ? 0x9E3779B9u : seed;
        }

        public uint NextUInt()
        {
            State += 0x9E3779B9u;
            uint z = State;
            z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
            z = (z ^ (z >> 13)) * 0xC2B2AE35u;
            return z ^ (z >> 16);
        }

        public float NextFloat() => (NextUInt() & 0x00FFFFFFu) / 16777216f;
        public float Range(float min, float max) => min + (max - min) * NextFloat();
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
        public bool Chance(float probability) => NextFloat() < probability;
        public Vector2Like NextInsideUnitCircle()
        {
            float angle = Range(0f, MathF.PI * 2f);
            float radius = MathF.Sqrt(NextFloat());
            return new Vector2Like(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
        }
    }

    [Serializable]
    public struct Vector2Like
    {
        public float X;
        public float Y;
        public Vector2Like(float x, float y) { X = x; Y = y; }
    }
}
