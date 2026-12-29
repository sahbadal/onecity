using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core.Editor;
using UnityEngine;

namespace OneCity.Core.Tests
{
    public class MixedSurfaceTests
    {
        private const float Kerb = 0.2f;

        [Test]
        public void RaisedEdges_AreFootpath() => CheckRoad(0f);

        [Test]
        public void RoadOnASlope_IsSplitToo() => CheckRoad(0.15f);

        [Test]
        public void FlatRoad_HasNoFootpath()
        {
            var triangles = new List<Vector3>();
            AddStrip(triangles, -10f, 10f, 0f, 0f);
            Assert.That(MixedSurface.HasFootpath(triangles), Is.False);

            var city = new CityGeometry();
            MixedSurface.Split(triangles, city);
            Assert.That(city.Footpath.Count, Is.Zero);
            Assert.That(city.Road.Count, Is.EqualTo(triangles.Count));
        }

        [Test]
        public void TallParts_AreObstacles()
        {
            var triangles = new List<Vector3>();
            AddStrip(triangles, -10f, 10f, 0f, 0f);
            AddStrip(triangles, -0.2f, 0.2f, 1f, 0f);
            var city = new CityGeometry();
            MixedSurface.Split(triangles, city);
            Assert.That(city.Obstacles.Count, Is.EqualTo(6));
            Assert.That(city.Footpath.Count, Is.Zero);
        }

        private static void CheckRoad(float slope)
        {
            var triangles = new List<Vector3>();
            AddStrip(triangles, -7f, 7f, 0f, slope);
            AddStrip(triangles, -10f, -7f, Kerb, slope);
            AddStrip(triangles, 7f, 10f, Kerb, slope);
            Assert.That(MixedSurface.HasFootpath(triangles), Is.True);

            var city = new CityGeometry();
            MixedSurface.Split(triangles, city);
            Assert.That(city.Road.Count, Is.EqualTo(6));
            Assert.That(city.Footpath.Count, Is.EqualTo(12));
            foreach (Vector3 point in city.Footpath)
                Assert.That(Mathf.Abs(point.x), Is.GreaterThan(6.9f));
        }

        // 20 m long, rising along its length.
        private static void AddStrip(List<Vector3> triangles, float left, float right, float height, float slope)
        {
            var a = new Vector3(left, height, 0f);
            var b = new Vector3(left, height + 20f * slope, 20f);
            var c = new Vector3(right, height + 20f * slope, 20f);
            var d = new Vector3(right, height, 0f);
            triangles.AddRange(new[] { a, b, c, a, c, d });
        }
    }
}
