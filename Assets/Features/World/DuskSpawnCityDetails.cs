using System.Collections.Generic;
using DuskFeatures.World;
using DuskFeatures.Environment;
using DuskFeatures.Player;
using DuskFeatures.Vehicles;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Math;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Adds terrain-aware structures, interiors, streets, props and equipment to the spawn district.</summary>
    public static class DuskSpawnCityDetails
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        public static void Build(Transform parent, DuskWorldGenerator generator)
        {
            if (parent == null || generator == null) return;
            GameObject root = new GameObject("Dusk Spawn City Details");
            root.transform.SetParent(parent, false);
            BuildRibbonRoads(root.transform, generator);
            for (int i = 0; i < 8; i++) BuildStructure(root.transform, generator, i);
            BuildBlenderHouses(root.transform, generator);
            BuildProps(root.transform, generator);
            BuildVehicles(root.transform, generator);
            BuildEquipment(root.transform, generator);
        }

        // Blender-authored buildings (docs/blender/build_*.py): exterior dressing
        // between the enterable structures, solid-collider facades facing the
        // spawn clearing. Each placement is skipped silently if its FBX is absent.
        private static void BuildBlenderHouses(Transform parent, DuskWorldGenerator generator)
        {
            // First house sits due north of the spawn clearing (first-view framing).
            PlaceBlenderHouse(parent, generator, "DuskNextArt/DuskNextBlenderVillageHouse",
                "Blender Village House 1", Mathf.PI * .5f, 30f, new Vector3(8.4f, 5.7f, 6.6f), 2.85f);
            PlaceBlenderHouse(parent, generator, "DuskNextArt/DuskNextBlenderVillageHouse",
                "Blender Village House 2", Mathf.PI * .5f + Mathf.PI * .8f, 30f, new Vector3(8.4f, 5.7f, 6.6f), 2.85f);
            PlaceBlenderHouse(parent, generator, "DuskNextArt/DuskNextBlenderBarn",
                "Blender Barn", Mathf.PI * 1.25f, 36f, new Vector3(13f, 7f, 6f), 3.5f);
            PlaceBlenderHouse(parent, generator, "DuskNextArt/DuskNextBlenderWorkshop",
                "Blender Workshop", Mathf.PI * .15f, 34f, new Vector3(10f, 7.6f, 7.2f), 3.8f);
        }

        private static void PlaceBlenderHouse(Transform parent, DuskWorldGenerator generator, string resourcePath,
            string instanceName, float angle, float radius, Vector3 colliderSize, float colliderCenterY)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[SpawnCity] Blender house prefab missing: " + resourcePath);
                return;
            }
            Vector3 center = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            float groundY = generator.Height(center.x, center.z);
            GameObject house = Object.Instantiate(prefab, parent);
            house.name = instanceName;
            house.transform.position = new Vector3(center.x, groundY - .05f, center.z);
            float yawToCenter = Mathf.Atan2(-center.x, -center.z) * Mathf.Rad2Deg;
            house.transform.rotation = Quaternion.Euler(0f, yawToCenter, 0f);
            BoxCollider collider = house.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, colliderCenterY, 0f);
            collider.size = colliderSize;
            // Own copies of meshes/materials: chunk teardown destroys every
            // mesh under the chunk root, and the FBX assets are shared.
            foreach (MeshFilter filter in house.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                {
                    filter.sharedMesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                }
            }
            foreach (MeshRenderer renderer in house.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    if (mats[mi] != null) mats[mi] = new Material(mats[mi]);
                }
                renderer.sharedMaterials = mats;
            }
            foreach (MeshCollider meshCollider in house.GetComponentsInChildren<MeshCollider>(true))
            {
                if (meshCollider.sharedMesh != null)
                {
                    meshCollider.sharedMesh = UnityEngine.Object.Instantiate(meshCollider.sharedMesh);
                }
            }
            Debug.Log("[SpawnCity] Blender house placed: " + house.name + " at " + center);
        }

        private static void BuildStructure(Transform parent, DuskWorldGenerator generator, int index)
        {
            float angle = index / 8f * Mathf.PI * 2f + .39f;
            float radius = 32f + (index % 3) * 2.4f;
            Vector3 center = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            float yaw = angle + Mathf.PI * .5f;
            GameObject building = new GameObject("Enterable Structure " + (index + 1));
            building.transform.SetParent(parent, false);
            building.transform.position = center;
            building.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);

            bool apartment = index % 3 == 1;
            bool tower = index % 4 == 2;
            bool ruin = index % 5 == 3;
            float width = tower ? 8.5f : apartment ? 9.5f : 7.5f;
            float depth = tower ? 7.5f : 8.5f;
            float levels = tower ? 4f : apartment ? 2f : 1f;
            float levelHeight = 3.1f;
            Vector3[] corners =
            {
                center + building.transform.right * -width * .5f + building.transform.forward * -depth * .5f,
                center + building.transform.right * width * .5f + building.transform.forward * -depth * .5f,
                center + building.transform.right * width * .5f + building.transform.forward * depth * .5f,
                center + building.transform.right * -width * .5f + building.transform.forward * depth * .5f
            };
            float highest = float.MinValue;
            float lowest = float.MaxValue;
            for (int c = 0; c < corners.Length; c++)
            {
                float h = generator.Height(corners[c].x, corners[c].z);
                corners[c].y = h;
                highest = Mathf.Max(highest, h);
                lowest = Mathf.Min(lowest, h);
            }
            float floorY = highest + .28f;
            BuildFoundation(building.transform, center, yaw, width + 1.2f, depth + 1.2f, floorY, lowest, generator);
            var random = new DuskRandom(generator.Seed ^ (0xA341316Cu + (uint)index * 0x9E3779B9u));
            BuildShell(building.transform, center, yaw, width, depth, levels, levelHeight, floorY, ruin, random);
            BuildInterior(building.transform, center, yaw, width, depth, levels, levelHeight, floorY, ruin, index);
        }

        private static void BuildFoundation(Transform parent, Vector3 center, float yaw, float width, float depth,
            float floorY, float lowest, DuskWorldGenerator generator)
        {
            float thickness = Mathf.Max(.45f, floorY - lowest + .65f);
            Vector3 local = parent.InverseTransformPoint(center + Vector3.up * (floorY - thickness * .5f));
            CreateBox("Stepped Terrain Foundation", parent, local + new Vector3(0f, .18f, 0f),
                new Vector3(width, thickness, depth), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                new Color(.24f, .23f, .21f), true);
            for (int side = 0; side < 4; side++)
            {
                float offset = side == 0 ? width * .5f : side == 1 ? -width * .5f : 0f;
                float offsetZ = side < 2 ? 0f : side == 2 ? depth * .5f : -depth * .5f;
                Vector3 p = center + parent.right * offset + parent.forward * offsetZ;
                p.y = generator.Height(p.x, p.z) + .12f;
                CreateBox("Foundation Retaining Step " + side, parent, parent.InverseTransformPoint(p),
                    side < 2 ? new Vector3(.55f, .7f, depth + .8f) : new Vector3(width + .8f, .7f, .55f),
                    Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), new Color(.2f, .2f, .19f), true);
            }
        }

        private static void BuildShell(Transform parent, Vector3 center, float yaw, float width, float depth,
            float levels, float levelHeight, float floorY, bool ruin, DuskRandom random)
        {
            for (int level = 0; level < levels; level++)
            {
                float y = floorY + level * levelHeight;
                float missing = ruin && level > 0 ? .28f : 0f;
                CreateBox("Floor Slab " + level, parent, parent.InverseTransformPoint(center + Vector3.up * (y + .12f)),
                    new Vector3(width, .24f, depth), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                    new Color(.27f, .25f, .23f), true);
                float wallHeight = levelHeight * (ruin ? .72f : 1f);
                CreateWall("Front Wall " + level, parent, center, yaw, width, depth, y, wallHeight, false, missing);
                CreateWall("Back Wall " + level, parent, center, yaw, width, depth, y, wallHeight, true, missing);
                CreateWall("Left Wall " + level, parent, center, yaw, width, depth, y, wallHeight, false, missing, true);
                CreateWall("Right Wall " + level, parent, center, yaw, width, depth, y, wallHeight, true, missing, true);
                if (!ruin && level < levels - 1)
                {
                    CreateBox("Upper Floor " + level, parent, parent.InverseTransformPoint(center + Vector3.up * (y + levelHeight + .08f)),
                        new Vector3(width - .3f, .18f, depth - .3f), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                        new Color(.3f, .28f, .25f), true);
                    CreateBox("Interior Stairs " + level, parent, parent.InverseTransformPoint(center + parent.right * width * .32f + Vector3.up * (y + levelHeight * .5f)),
                        new Vector3(1.8f, levelHeight, 2.6f), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                        new Color(.22f, .2f, .18f), true);
                }
            }
            if (ruin)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = center + parent.right * random.Range(-width * .42f, width * .42f) + parent.forward * random.Range(-depth * .42f, depth * .42f);
                    p.y = floorY + .25f;
                    CreateBox("Collapsed Rubble " + i, parent, parent.InverseTransformPoint(p),
                        new Vector3(random.Range(.8f, 2.2f), random.Range(.35f, .9f), random.Range(.8f, 2f)),
                        Quaternion.Euler(random.Range(-12f, 12f), yaw * Mathf.Rad2Deg + random.Range(-25f, 25f), random.Range(-8f, 8f)),
                        new Color(.25f, .24f, .21f), true);
                }
            }
        }

        private static void CreateWall(string name, Transform parent, Vector3 center, float yaw,
            float width, float depth, float floorY, float height, bool back, float missing, bool side = false)
        {
            float doorWidth = 2.15f;
            float segmentWidth = side ? depth : width;
            float half = (segmentWidth - doorWidth) * .5f;
            for (int segment = 0; segment < 2; segment++)
            {
                float along = segment == 0 ? -(doorWidth * .5f + half * .5f) : doorWidth * .5f + half * .5f;
                Vector3 p;
                Vector3 scale;
                if (side)
                {
                    float lateral = back ? width * .5f : -width * .5f;
                    p = center + parent.right * lateral + parent.forward * along + Vector3.up * (floorY + height * .5f);
                    scale = new Vector3(.28f, height, half);
                }
                else
                {
                    float lateral = back ? depth * .5f : -depth * .5f;
                    p = center + parent.forward * lateral + parent.right * along + Vector3.up * (floorY + height * .5f);
                    scale = new Vector3(half, height, .28f);
                }
                CreateBox(name + " Segment " + segment, parent, parent.InverseTransformPoint(p), scale,
                    Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), new Color(.31f, .29f, .26f), true);
            }
            CreateBox(name + " Door Lintel", parent, parent.InverseTransformPoint(center + Vector3.up * (floorY + 2.55f)),
                side ? new Vector3(.28f, .75f, doorWidth) : new Vector3(doorWidth, .75f, .28f),
                Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), new Color(.28f, .26f, .24f), true);
        }

        private static void BuildInterior(Transform parent, Vector3 center, float yaw, float width, float depth,
            float levels, float levelHeight, float floorY, bool ruin, int index)
        {
            for (int level = 0; level < levels; level++)
            {
                float y = floorY + level * levelHeight;
                for (int item = 0; item < 4; item++)
                {
                    float x = (item % 2 == 0 ? -1f : 1f) * width * .24f;
                    float z = (item < 2 ? -1f : 1f) * depth * .23f;
                    Vector3 p = center + parent.right * x + parent.forward * z + Vector3.up * (y + .48f);
                    Vector3 scale = item % 2 == 0 ? new Vector3(1.8f, .85f, .8f) : new Vector3(.8f, .85f, 1.5f);
                    CreateBox("Interior Furniture " + level + "-" + item, parent, parent.InverseTransformPoint(p), scale,
                        Quaternion.Euler(0f, yaw * Mathf.Rad2Deg + item * 17f, 0f), new Color(.23f, .17f, .11f), true);
                }
                if (!ruin && level < levels - 1)
                {
                    for (int step = 0; step < 7; step++)
                    {
                        Vector3 p = center + parent.right * (width * .32f) + parent.forward * (-depth * .3f + step * .42f)
                            + Vector3.up * (y + .22f + step * .34f);
                        CreateBox("Walkable Stair Step " + level + "-" + step, parent, parent.InverseTransformPoint(p),
                            new Vector3(1.7f, .28f, .48f), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f),
                            new Color(.25f, .23f, .21f), true);
                    }
                }
            }
        }

        private static void BuildRibbonRoads(Transform parent, DuskWorldGenerator generator)
        {
            for (int road = 0; road < 4; road++)
            {
                float angle = road * Mathf.PI * .5f;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                const int segments = 48;
                const float halfWidth = 4.5f;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float distance = Mathf.Lerp(-27f, 105f, t);
                    Vector3 forward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 right = new Vector3(-forward.z, 0f, forward.x);
                    Vector3 center = forward * distance + right * 54f;
                    float leftHeight = generator.Height(center.x - right.x * halfWidth, center.z - right.z * halfWidth);
                    float rightHeight = generator.Height(center.x + right.x * halfWidth, center.z + right.z * halfWidth);
                    vertices.Add(new Vector3(center.x - right.x * halfWidth, leftHeight + .07f, center.z - right.z * halfWidth));
                    vertices.Add(new Vector3(center.x + right.x * halfWidth, rightHeight + .07f, center.z + right.z * halfWidth));
                    if (i < segments)
                    {
                        int start = i * 2;
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                        triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                }
                var mesh = new Mesh { name = "Terrain Conforming Road " + road };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = new GameObject("Terrain Conforming Road " + road);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = GetMaterial(new Color(.16f, .155f, .14f));
                renderer.receiveShadows = true;
            }
        }

        private static void BuildProps(Transform parent, DuskWorldGenerator generator)
        {
            var random = new DuskRandom(generator.Seed ^ 0xC2B2AE35u);
            for (int i = 0; i < DuskSpawnCityBuilder.PropCount; i++)
            {
                float angle = i * 2.399963f;
                float radius = 29f + (i % 12) * 5.1f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                p.y = generator.Height(p.x, p.z);
                int kind = i % 5;
                if (kind == 0)
                {
                    CreateBox("Rusty Supply Crate " + i, parent, parent.InverseTransformPoint(p + Vector3.up * .55f),
                        new Vector3(1.1f, 1.1f, 1.1f), Quaternion.Euler(0f, i * 37f, 0f), new Color(.32f, .22f, .12f), true);
                }
                else if (kind == 1)
                {
                    CreateBox("Concrete Barrier " + i, parent, parent.InverseTransformPoint(p + Vector3.up * .65f),
                        new Vector3(2.8f, 1.3f, .45f), Quaternion.Euler(0f, i * 19f, random.Range(-4f, 4f)), new Color(.34f, .33f, .3f), true);
                }
                else if (kind == 2)
                {
                    CreateBox("Moss Covered Rubble " + i, parent, parent.InverseTransformPoint(p + Vector3.up * .18f),
                        new Vector3(random.Range(.5f, 1.5f), .35f, random.Range(.5f, 1.4f)),
                        Quaternion.Euler(random.Range(-8f, 8f), i * 23f, random.Range(-8f, 8f)), new Color(.16f, .23f, .12f), true);
                }
                else if (kind == 3)
                {
                    CreateBox("Abandoned Bench " + i, parent, parent.InverseTransformPoint(p + Vector3.up * .45f),
                        new Vector3(1.9f, .16f, .65f), Quaternion.Euler(0f, i * 41f, 0f), new Color(.25f, .19f, .12f), true);
                }
                else
                {
                    CreateBox("Street Lamp " + i, parent, parent.InverseTransformPoint(p + Vector3.up * 2.4f),
                        new Vector3(.14f, 4.8f, .14f), Quaternion.Euler(random.Range(-7f, 7f), 0f, random.Range(-7f, 7f)), new Color(.16f, .17f, .16f), true);
                }
            }
        }

        private static void BuildVehicles(Transform parent, DuskWorldGenerator generator)
        {
            var random = new DuskRandom(generator.Seed ^ 0x85EBCA6Bu);
            for (int i = 0; i < DuskSpawnCityBuilder.VehicleCount; i++)
            {
                float angle = i / (float)DuskSpawnCityBuilder.VehicleCount * Mathf.PI * 2f + .21f;
                float radius = 36f + (i % 3) * 7f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                p.y = generator.Height(p.x, p.z) + .55f;
                bool drivable = i < 4;
                string resource = i % 4 == 0 ? DuskCityVisualLibrary.DerelictCarMesh :
                    i % 4 == 1 ? DuskCityVisualLibrary.AbandonedCarMesh :
                    i % 4 == 2 ? DuskCityVisualLibrary.BicycleMesh : DuskCityVisualLibrary.ScooterMesh;
                GameObject vehicle = DuskCityVisualLibrary.CreateMeshObject(
                    (drivable ? "Drivable " : "Derelict ") + (i % 4 < 2 ? "Car" : i % 4 == 2 ? "Bicycle" : "Scooter") + " " + i,
                    resource, parent, GetMaterial(new Color(.21f, .19f, .15f)));
                vehicle.transform.position = p;
                vehicle.transform.rotation = Quaternion.Euler(random.Range(-4f, 4f), angle * Mathf.Rad2Deg, random.Range(-4f, 4f));
                MeshFilter filter = vehicle.GetComponent<MeshFilter>();
                BoxCollider vehicleCollider = vehicle.AddComponent<BoxCollider>();
                if (filter != null && filter.sharedMesh != null)
                {
                    Bounds bounds = filter.sharedMesh.bounds;
                    vehicleCollider.size = new Vector3(Mathf.Max(.6f, bounds.size.x), Mathf.Max(.6f, bounds.size.y), Mathf.Max(1.2f, bounds.size.z));
                    vehicleCollider.center = bounds.center;
                }
                else
                {
                    vehicleCollider.size = new Vector3(1.8f, 1f, 3.8f);
                }
                if (drivable)
                {
                    Rigidbody body = vehicle.AddComponent<Rigidbody>();
                    body.mass = i % 4 < 2 ? 1250f : 180f;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    DuskDrivableVehicle drive = vehicle.AddComponent<DuskDrivableVehicle>();
                    drive.drivable = true;
                    GameObject seat = new GameObject("Driver Seat");
                    seat.transform.SetParent(vehicle.transform, false);
                    seat.transform.localPosition = new Vector3(0f, .75f, .15f);
                    drive.seat = seat.transform;
                    GameObject exit = new GameObject("Exit Point");
                    exit.transform.SetParent(vehicle.transform, false);
                    exit.transform.localPosition = new Vector3(1.8f, .3f, 0f);
                    drive.exitPoint = exit.transform;
                }
                CreateBox("Moss On Vehicle " + i, parent, parent.InverseTransformPoint(p + Vector3.up * .62f),
                    new Vector3(1.2f, .08f, .7f), vehicle.transform.rotation, new Color(.15f, .22f, .11f), false);
            }
        }

        private static void BuildEquipment(Transform parent, DuskWorldGenerator generator)
        {
            string[] names = { "Flashlight", "Gas Mask", "Radiation Suit", "Wooden Armor", "Metal Armor", "Titanium Armor", "Wristwatch" };
            string[] paths =
            {
                DuskCityVisualLibrary.FlashlightMesh, DuskCityVisualLibrary.GasMaskMesh, DuskCityVisualLibrary.RadiationSuitMesh,
                DuskCityVisualLibrary.WoodenArmorMesh, DuskCityVisualLibrary.MetalArmorMesh, DuskCityVisualLibrary.TitaniumArmorMesh,
                DuskCityVisualLibrary.WatchMesh
            };
            for (int i = 0; i < names.Length; i++)
            {
                float angle = i / (float)names.Length * Mathf.PI * 2f + .8f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * 31f, 0f, Mathf.Sin(angle) * 31f);
                p.y = generator.Height(p.x, p.z) + .55f;
                GameObject prop = DuskCityVisualLibrary.CreateMeshObject("Equipment Prop " + names[i], paths[i], parent,
                    GetMaterial(new Color(.3f, .28f, .2f)));
                prop.transform.position = p;
                prop.transform.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                DuskCityEquipmentPickup pickup = prop.AddComponent<DuskCityEquipmentPickup>();
                pickup.Configure(names[i]);
            }
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPosition,
            Vector3 scale, Quaternion rotation, Color color, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = GetMaterial(color);
            if (!collider)
            {
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box != null)
                {
                    if (Application.isPlaying) Object.Destroy(box);
                    else Object.DestroyImmediate(box);
                }
            }
            return go;
        }

        private static Material GetMaterial(Color color)
        {
            if (Materials.TryGetValue(color, out Material material)) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = "Dusk City " + ColorUtility.ToHtmlStringRGB(color), color = color };
            Materials[color] = material;
            return material;
        }
    }
}


