using System.Collections.Generic;
using UnityEngine;

namespace FPSWeaponPack
{
    /// <summary>Navigation and gameplay metadata for an enterable building prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class ApocalypticBuildingMetadata : MonoBehaviour
    {
        [Header("Building")]
        public string buildingStyle = "apocalypse";
        public Vector3 buildingSizeMeters;
        public bool enterable = true;

        [Header("Navigation")]
        [Tooltip("Bake or rebuild a NavMesh for this building using these surfaces.")]
        public List<Transform> navigationSurfaces = new List<Transform>();
        [Tooltip("Recommended walkable points outside the main entrances.")]
        public List<Transform> entrances = new List<Transform>();
        [Tooltip("Optional bounds used to restrict zombie spawn/patrol zones.")]
        public Transform interiorBounds;

        [Header("Gameplay")]
        [Tooltip("Suggested radius for a zombie agent to patrol around cover points.")]
        [Min(0.1f)] public float patrolRadius = 8f;
        [Tooltip("Suggested hearing range for enemies interacting with this building.")]
        [Min(0f)] public float alertRadius = 18f;

        public void Configure(string style, Vector3 size, Transform bounds)
        {
            buildingStyle = style;
            buildingSizeMeters = size;
            interiorBounds = bounds;
        }
    }
}
