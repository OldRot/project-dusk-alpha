using Debug = UnityEngine.Debug;
using System.Collections.Generic;
using System.Linq;
using DuskFeatures.World;
using DuskFeatures.Environment;
using DuskFeatures.Vehicles;
using NUnit.Framework;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DuskEditor.Debug
{
    public sealed class DuskApprovedAssetTests
    {
        [Test]
        public void ApprovedTree_LoadsFromResourcesWithUsableGeometry()
        {
            bool loaded = DuskApprovedAssetLibrary.TryLoadTree(out DuskApprovedAssetLibrary.ApprovedMesh tree);
            Assert.That(loaded, Is.True, "Approved tree FBX must be importable from Resources.");
            Assert.That(tree.IsValid, Is.True);
            Assert.That(tree.SourceMesh.vertexCount, Is.InRange(100, 15000));
            UnityEngine.Debug.Log($"DUSK_APPROVED_TREE_IMPORTED_VERTICES={tree.SourceMesh.vertexCount}");
            Assert.That(tree.Size.x, Is.InRange(1f, 30f));
            Assert.That(tree.Size.y, Is.InRange(2f, 30f));
            Assert.That(tree.Size.z, Is.InRange(1f, 30f));
            Assert.That(tree.Materials, Is.Not.Null);
            Assert.That(tree.Materials.Length, Is.GreaterThan(0));
        }

        [Test]
        public void ApprovedBuilding_LoadsFromResourcesWithUsableGeometry()
        {
            bool loaded = DuskApprovedAssetLibrary.TryLoadBuilding(out DuskApprovedAssetLibrary.ApprovedMesh building);
            Assert.That(loaded, Is.True, "Approved building FBX must be importable from Resources.");
            Assert.That(building.IsValid, Is.True);
            Assert.That(building.SourceMesh.vertexCount, Is.InRange(100, 40000));
            UnityEngine.Debug.Log($"DUSK_APPROVED_BUILDING_IMPORTED_VERTICES={building.SourceMesh.vertexCount}");
            Assert.That(building.Size.x, Is.InRange(3f, 30f));
            Assert.That(building.Size.y, Is.InRange(5f, 40f));
            Assert.That(building.Size.z, Is.InRange(2f, 30f));
            Assert.That(building.Materials, Is.Not.Null);
            Assert.That(building.Materials.Length, Is.GreaterThan(0));
        }

        [Test]
        public void ApprovedTrees_CombineWithVerticalYAxis()
        {
            AssertApprovedTreeIsUpright(DuskApprovedAssetLibrary.TreeResourcePath);
            AssertApprovedTreeIsUpright(DuskApprovedAssetLibrary.PineResourcePath);
        }

        private static void AssertApprovedTreeIsUpright(string resourcePath)
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoad(resourcePath, out DuskApprovedAssetLibrary.ApprovedMesh asset), Is.True,
                $"{resourcePath} must load from Resources.");
            Assert.That(asset.Size.y, Is.GreaterThan(asset.Size.z),
                $"{resourcePath} must use Y as its vertical axis after import correction.");

            var instances = new List<Matrix4x4> { Matrix4x4.identity };
            List<Mesh> combined = DuskApprovedAssetLibrary.BuildCombinedMeshes(asset, instances, $"Upright {resourcePath} Test");
            try
            {
                Assert.That(combined.Count, Is.EqualTo(asset.SourceMesh.subMeshCount));
                var combinedBounds = new Bounds(combined[0].bounds.center, Vector3.zero);
                foreach (Mesh mesh in combined)
                {
                    Assert.That(mesh, Is.Not.Null);
                    Assert.That(mesh.bounds.size.y, Is.GreaterThan(0f));
                    Assert.That(mesh.bounds.max.y, Is.GreaterThan(mesh.bounds.min.y));
                    combinedBounds.Encapsulate(mesh.bounds);
                }
                Assert.That(combinedBounds.size.y, Is.GreaterThan(combinedBounds.size.x),
                    $"{resourcePath} combined geometry must not render sideways.");
                Assert.That(combinedBounds.size.y, Is.GreaterThan(combinedBounds.size.z),
                    $"{resourcePath} combined geometry must use Y as its vertical axis.");
            }
            finally
            {
                foreach (Mesh mesh in combined) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ApprovedTree_CombinesWithinPerformanceBudget()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadTree(out DuskApprovedAssetLibrary.ApprovedMesh tree), Is.True);
            var instances = new List<Matrix4x4> { Matrix4x4.identity };
            Stopwatch stopwatch = Stopwatch.StartNew();
            List<Mesh> combined = DuskApprovedAssetLibrary.BuildCombinedMeshes(tree, instances, "Approved Tree Performance Test");
            stopwatch.Stop();
            try
            {
                UnityEngine.Debug.Log($"DUSK_APPROVED_TREE_COMBINE_MS={stopwatch.ElapsedMilliseconds}");
                Assert.That(combined.Count, Is.EqualTo(tree.SourceMesh.subMeshCount));
                Assert.That(stopwatch.ElapsedMilliseconds, Is.LessThan(10000),
                    "Approved tree combination must not block the main thread for ten seconds or longer.");
            }
            finally
            {
                foreach (Mesh mesh in combined) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ApprovedBuilding_CombinesWithinPerformanceBudget()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadBuilding(out DuskApprovedAssetLibrary.ApprovedMesh building), Is.True);
            var instances = new List<Matrix4x4> { Matrix4x4.identity };
            Stopwatch stopwatch = Stopwatch.StartNew();
            List<Mesh> combined = DuskApprovedAssetLibrary.BuildCombinedMeshes(building, instances, "Approved Building Performance Test");
            stopwatch.Stop();
            try
            {
                UnityEngine.Debug.Log($"DUSK_APPROVED_BUILDING_COMBINE_MS={stopwatch.ElapsedMilliseconds}");
                Assert.That(combined.Count, Is.EqualTo(building.SourceMesh.subMeshCount));
                Assert.That(stopwatch.ElapsedMilliseconds, Is.LessThan(10000),
                    "Approved building combination must not block the main thread for ten seconds or longer.");
            }
            finally
            {
                foreach (Mesh mesh in combined) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ApprovedTree_CombinesInstancesIntoChunkMeshesAndRenderers()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadTree(out DuskApprovedAssetLibrary.ApprovedMesh tree), Is.True);
            var instances = new List<Matrix4x4>
            {
                Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one),
                Matrix4x4.TRS(new Vector3(8f, 0f, 3f), Quaternion.Euler(0f, 35f, 0f), Vector3.one)
            };

            List<Mesh> combined = DuskApprovedAssetLibrary.BuildCombinedMeshes(tree, instances, "Approved Tree Test");
            try
            {
                Assert.That(combined.Count, Is.EqualTo(tree.SourceMesh.subMeshCount));
                for (int i = 0; i < combined.Count; i++)
                {
                    Assert.That(combined[i], Is.Not.Null);
                    Assert.That(combined[i].vertexCount, Is.GreaterThan(0));
                    Assert.That(combined[i].normals.Length, Is.EqualTo(combined[i].vertexCount));
                    Assert.That(combined[i].uv.Length, Is.EqualTo(combined[i].vertexCount));
                    Assert.That(combined[i].bounds.size.x, Is.GreaterThan(8f),
                        "Combined tree mesh must contain both placed instances.");
                }

                var root = new GameObject("Approved Tree Renderer Test");
                try
                {
                    int rendererCount = DuskApprovedAssetLibrary.CreateRenderers(root.transform, tree, instances, "Approved Trees Test");
                    Assert.That(rendererCount, Is.EqualTo(combined.Count));
                    Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(combined.Count));
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
            finally
            {
                foreach (Mesh mesh in combined) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ApprovedBuilding_PlacesCombinedInstancesInCityChunk()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadBuilding(out DuskApprovedAssetLibrary.ApprovedMesh building), Is.True);
            var generator = new DuskWorldGenerator(777u);
            var root = new GameObject("Approved City Test");
            try
            {
                FindUrbanChunk(generator, out int cx, out int cz);
                int count = DuskCityBuilder.Build(root.transform, generator, cx, cz, null, building);
                Assert.That(count, Is.GreaterThan(0));
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(0));
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = filter.sharedMesh;
                    Assert.That(mesh, Is.Not.Null);
                    Assert.That(mesh.normals.Length, Is.EqualTo(mesh.vertexCount));
                    Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
                }
                Assert.That(root.GetComponentsInChildren<MeshCollider>(true).Length, Is.EqualTo(1),
                    "Approved visuals must retain one closed chunk-level collision mesh.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SpawnCity_UsesApprovedBuildingsAndKeepsOriginClear()
        {
            Assert.That(DuskApprovedAssetLibrary.TryLoadBuilding(out DuskApprovedAssetLibrary.ApprovedMesh building), Is.True);
            var generator = new DuskWorldGenerator(777u);
            var root = new GameObject("Spawn City Test");
            try
            {
                int count = DuskSpawnCityBuilder.Build(root.transform, generator, building);
                Assert.That(count, Is.EqualTo(DuskSpawnCityBuilder.BuildingCount));
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(0));
                BoxCollider[] colliders = root.GetComponentsInChildren<BoxCollider>(true);
                Assert.That(colliders.Length, Is.GreaterThanOrEqualTo(DuskSpawnCityBuilder.BuildingCount),
                    "Detailed city modules add collision volumes beyond the approved building shells.");
                foreach (BoxCollider collider in colliders)
                {
                    Vector3 closest = collider.ClosestPoint(Vector3.zero);
                    Assert.That(closest.magnitude, Is.GreaterThanOrEqualTo(DuskSpawnCityBuilder.SafeSpawnRadius),
                        "No spawn-city collision volume may cover the origin.");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SpawnCity_ContainsTerrainRoadsInteriorsVehiclesAndEquipment()
        {
            var generator = new DuskWorldGenerator(777u);
            var root = new GameObject("Detailed Spawn City Test");
            try
            {
                DuskSpawnCityDetails.Build(root.transform, generator);
                Assert.That(root.GetComponentsInChildren<MeshFilter>(true).Length, Is.GreaterThan(100),
                    "The city must contain many modular visible parts.");
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(50));
                Assert.That(root.GetComponentsInChildren<MeshFilter>(true).Any(filter => filter.name.Contains("Terrain Conforming Road")), Is.True);
                Assert.That(root.GetComponentsInChildren<Transform>(true).Count(item => item.name.Contains("Door Lintel")), Is.GreaterThanOrEqualTo(8));
                Assert.That(root.GetComponentsInChildren<Transform>(true).Count(item => item.name.Contains("Walkable Stair Step")), Is.GreaterThan(0));
                Assert.That(root.GetComponentsInChildren<DuskDrivableVehicle>(true).Count(item => item.drivable), Is.EqualTo(4));
                Assert.That(root.GetComponentsInChildren<DuskCityEquipmentPickup>(true).Length, Is.EqualTo(7));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MissingApprovedAssets_KeepProceduralCityFallback()
        {
            var generator = new DuskWorldGenerator(777u);
            var root = new GameObject("Procedural City Fallback Test");
            try
            {
                FindUrbanChunk(generator, out int cx, out int cz);
                int count = DuskCityBuilder.Build(root.transform, generator, cx, cz, null, null);
                Assert.That(count, Is.GreaterThan(0));
                // 2026-12-13: street walls/poles/wires mesh added as a third
                // combined mesh alongside building visuals and streets.
                Assert.That(root.GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(3),
                    "Procedural city must keep its combined building, street and prop meshes.");
                Assert.That(root.GetComponentsInChildren<MeshRenderer>(true).Length, Is.EqualTo(3));
                Assert.That(root.GetComponentsInChildren<MeshCollider>(true).Length, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void FindUrbanChunk(DuskWorldGenerator generator, out int cx, out int cz)
        {
            cx = 0;
            cz = 0;
            bool found = false;
            for (int z = -20; z <= 20 && !found; z++)
            for (int x = -20; x <= 20 && !found; x++)
            {
                float wx = x * 128f + 64f;
                float wz = z * 128f + 64f;
                if (!generator.IsUrban(wx, wz)) continue;
                cx = x; cz = z; found = true;
            }
            Assert.That(found, Is.True, "Expected at least one city district in the seeded world.");
        }
    }
}



