using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class GeometryTests
    {
        [Test]
        public void PoseInverseCancelsPose()
        {
            var pose = new Pose3(new Vector3(1f, 2f, -3f), Quaternion.CreateFromYawPitchRoll(0.7f, -0.3f, 0.2f));
            var identity = pose * pose.Inverse();
            Assert.That(identity.Position.Length(), Is.LessThan(1e-5f));
            Assert.That(MathF.Abs(identity.Rotation.W), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void PlanarPoseMatchesPose3()
        {
            var planar = new PlanarPose(new Vector2(0.4f, -1.2f), 0.9f);
            var point = planar.TransformPoint(new Vector2(0.1f, 0.3f));
            var spatial = planar.ToPose3().TransformPoint(new Vector3(0.1f, 0f, 0.3f));
            Assert.That(point.X, Is.EqualTo(spatial.X).Within(1e-5f));
            Assert.That(point.Y, Is.EqualTo(spatial.Z).Within(1e-5f));
            var back = PlanarPose.FromPose3(planar.ToPose3());
            Assert.That(back.Yaw, Is.EqualTo(planar.Yaw).Within(1e-5f));
        }

        [Test]
        public void YawInterpolationTakesShortestArc()
        {
            var middle = PlanarPose.Lerp(new PlanarPose(Vector2.Zero, 3.1f), new PlanarPose(Vector2.Zero, -3.1f), 0.5f);
            Assert.That(MathF.Abs(Angles.Wrap(middle.Yaw)), Is.EqualTo(MathF.PI).Within(1e-3f));
        }

        [Test]
        public void ConvexHullOfTwoRectanglesHasExpectedArea()
        {
            var points = new List<Vector2>();
            foreach (var corner in Polygons.Rectangle(0.3f, 0.1f))
            {
                points.Add(corner);
                points.Add(corner + new Vector2(0f, 0.5f));
            }
            var hull = new List<Vector2>();
            Polygons.ConvexHull(points, hull);
            Assert.That(Polygons.Area(hull), Is.EqualTo(0.3f * 0.6f).Within(1e-5f));
            Assert.That(hull.Count, Is.EqualTo(4));
        }

        [Test]
        public void ContainsHandlesConcavePolygons()
        {
            var shape = new[]
            {
                new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 2f), new Vector2(0f, 2f)
            };
            Assert.That(Polygons.Contains(shape, new Vector2(0.5f, 1.5f)), Is.True);
            Assert.That(Polygons.Contains(shape, new Vector2(1.5f, 1.5f)), Is.False);
        }
    }
}
