using System;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using DuskFeatures.World;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextCityBuilderTests
    {
        [Test]
        public void GableRoof_UsesClosedUpwardPanelsInsteadOfDetachedSingleTriangles()
        {
            Type builderType = typeof(DuskCityBuilder);
            Type bufferType = builderType.GetNestedType("MeshBuffer", BindingFlags.NonPublic);
            MethodInfo addRoof = builderType.GetMethod("AddGableRoof", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(bufferType, Is.Not.Null);
            Assert.That(addRoof, Is.Not.Null);

            object buffer = Activator.CreateInstance(bufferType, true);
            addRoof.Invoke(null, new object[] { buffer, Vector3.zero, 10f, 8f, 2f, 0f, Color.white });

            var vertices = (IList)bufferType.GetField("Vertices").GetValue(buffer);
            var triangles = (IList)bufferType.GetField("Triangles").GetValue(buffer);

            // Two closed roof panels (8 vertices / 12 triangles each) plus two
            // gable ends (3 vertices / 1 triangle each).
            Assert.That(vertices.Count, Is.EqualTo(22));
            Assert.That(triangles.Count, Is.EqualTo(78));

            int upwardPanelTriangles = 0;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = (Vector3)vertices[(int)triangles[i]];
                Vector3 b = (Vector3)vertices[(int)triangles[i + 1]];
                Vector3 c = (Vector3)vertices[(int)triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal.y > .75f) upwardPanelTriangles++;
            }
            Assert.That(upwardPanelTriangles, Is.GreaterThanOrEqualTo(4),
                "Both pitched roof planes must have outward, upward-facing normals.");
        }
        [Test]
        public void CityStreetChunk_ContainsVisibleCenterAndEdgeMarkings()
        {
            const uint seed = 20261203u;
            var districts = new List<DuskCityDistrict>();
            DuskCityLayout.CollectDistrictsForBounds(seed, -2000f, 2000f, -2000f, 2000f, districts);
            Assert.That(districts.Count, Is.GreaterThan(0));

            DuskCityDistrict district = districts[0];
            float bestDistance = float.PositiveInfinity;
            Vector2 captureCity = new Vector2(-420.17f, -448.37f);
            for (int i = 0; i < districts.Count; i++)
            {
                float distance = (districts[i].Center - captureCity).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                district = districts[i];
            }
            int chunkX = Mathf.FloorToInt(district.Center.x / 128f);
            int chunkZ = Mathf.FloorToInt(district.Center.y / 128f);
            var parent = new GameObject("Street marking test");
            try
            {
                var generator = new DuskWorldGenerator(seed);
                MeshFilter filter = DuskCityStreetBuilder.Build(parent.transform, generator, chunkX, chunkZ);
                Assert.That(filter, Is.Not.Null);
                Mesh mesh = filter.sharedMesh;
                Assert.That(mesh.subMeshCount, Is.GreaterThanOrEqualTo(3));
                int markingIndices = mesh.GetTriangles(2).Length;
                Assert.That(markingIndices, Is.GreaterThan(0), "City streets must contain lane paint triangles.");
                Assert.That(markingIndices, Is.GreaterThan(60), "Lane paint should include repeated center dashes and both road edges.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }
    }
}
