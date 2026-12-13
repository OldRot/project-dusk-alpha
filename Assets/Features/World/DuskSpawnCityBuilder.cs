using System.Collections.Generic;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Builds the detailed, abandoned district around the player's origin spawn.</summary>
    public static class DuskSpawnCityBuilder
    {
        public const float SafeSpawnRadius = 26f;
        public const int BuildingCount = 14;
        public const int VehicleCount = 9;
        public const int PropCount = 72;

        public static int Build(Transform parent, DuskWorldGenerator generator,
            DuskApprovedAssetLibrary.ApprovedMesh approvedBuilding)
        {
            if (parent == null || generator == null) return 0;
            GameObject root = new GameObject("Dusk Spawn City");
            root.transform.SetParent(parent, false);
            var instances = new List<Matrix4x4>();
            int built = 0;
            for (int i = 0; i < BuildingCount; i++)
            {
                float angle = i / (float)BuildingCount * Mathf.PI * 2f + .17f;
                float radius = 42f + (i % 3) * 13f;
                Vector3 world = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                float ground = generator.Height(world.x, world.z);
                float width = 11f + (i % 4) * 2.4f;
                float depth = 10f + ((i * 3) % 5) * 1.8f;
                float height = 8f + (i % 3) * 3.5f;
                float yaw = angle + Mathf.PI * .5f + ((i % 2 == 0) ? .12f : -.16f);
                world.y = ground;
                if (approvedBuilding != null)
                {
                    Vector3 scale = new Vector3(width / Mathf.Max(.01f, approvedBuilding.Size.x),
                        height / Mathf.Max(.01f, approvedBuilding.Size.y),
                        depth / Mathf.Max(.01f, approvedBuilding.Size.z));
                    instances.Add(Matrix4x4.TRS(world, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), scale));
                }
                else
                {
                    GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    fallback.name = "Spawn City Building " + (i + 1);
                    fallback.transform.SetParent(root.transform, false);
                    fallback.transform.position = world + Vector3.up * (height * .5f);
                    fallback.transform.localScale = new Vector3(width, height, depth);
                    fallback.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                }
                if (approvedBuilding == null) continue;
                GameObject collision = new GameObject("Spawn Building Collision " + (i + 1));
                collision.transform.SetParent(root.transform, false);
                collision.transform.position = world + Vector3.up * (height * .5f);
                collision.transform.localScale = new Vector3(width, height, depth);
                collision.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
                collision.AddComponent<BoxCollider>();
                built++;
            }
            if (approvedBuilding != null && instances.Count > 0)
                DuskApprovedAssetLibrary.CreateRenderers(root.transform, approvedBuilding, instances, "Approved Spawn City Buildings");
            BuildRoads(root.transform, generator);
            DuskSpawnCityDetails.Build(root.transform, generator);
            return built;
        }

        private static void BuildRoads(Transform parent, DuskWorldGenerator generator)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f;
                Vector3 center = new Vector3(Mathf.Cos(angle) * 54f, 0f, Mathf.Sin(angle) * 54f);
                center.y = generator.Height(center.x, center.z) + .025f;
                GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
                road.name = "Abandoned Street " + (i + 1);
                road.transform.SetParent(parent, false);
                road.transform.position = center;
                road.transform.localScale = new Vector3(9f, .08f, 108f);
                road.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                Collider roadCollider = road.GetComponent<Collider>();
                if (roadCollider != null)
                {
                    if (Application.isPlaying) Object.Destroy(roadCollider);
                    else Object.DestroyImmediate(roadCollider);
                }
                Renderer renderer = road.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = CreateRoadMaterial();
            }
        }

        private static Material CreateRoadMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { name = "Abandoned Asphalt", color = new Color(.18f, .17f, .15f) };
        }
    }
}

