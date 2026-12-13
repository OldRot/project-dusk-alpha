using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Shared deterministic rules for the protected, empty player spawn.</summary>
    public static class DuskSpawnProtection
    {
        /// <summary>Radius around the origin that contains no generic procedural world content.</summary>
        public const float ProtectedRadius = 120f;

        /// <summary>Radius kept visually clear so the player never spawns inside a prop.</summary>
        public const float VisualPropExclusionRadius = 22f;

        /// <summary>Minimum distance from the origin to a generated city center.</summary>
        public const float MinimumCityCenterDistance = 500f;

        public static bool IsProtected(float x, float z)
        {
            return x * x + z * z < ProtectedRadius * ProtectedRadius;
        }

        public static bool IsCityCenterAllowed(Vector2 center, float cityRadius)
        {
            float centerDistance = center.magnitude;
            return centerDistance >= MinimumCityCenterDistance &&
                   centerDistance - cityRadius >= ProtectedRadius;
        }
    }
}

