using System;
using System.Collections.Generic;
using System.Numerics;

namespace DustHunters.Core.Geometry
{
    public static class Polygons
    {
        public static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        public static float SignedArea(IReadOnlyList<Vector2> polygon)
        {
            var sum = 0f;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
                sum += Cross(polygon[j], polygon[i]);
            return sum * 0.5f;
        }

        public static float Area(IReadOnlyList<Vector2> polygon) => MathF.Abs(SignedArea(polygon));

        public static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            var inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if (a.Y > point.Y != b.Y > point.Y &&
                    point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var edge = b - a;
            var lengthSquared = edge.LengthSquared();
            var t = lengthSquared < 1e-12f ? 0f : Math.Clamp(Vector2.Dot(point - a, edge) / lengthSquared, 0f, 1f);
            return Vector2.Distance(point, a + edge * t);
        }

        public static float DistanceToBoundary(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            var best = float.MaxValue;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
                best = MathF.Min(best, DistanceToSegment(point, polygon[j], polygon[i]));
            return best;
        }

        public static float DistanceTo(IReadOnlyList<Vector2> polygon, Vector2 point) =>
            Contains(polygon, point) ? 0f : DistanceToBoundary(polygon, point);

        public static void Bounds(IReadOnlyList<Vector2> polygon, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue);
            max = new Vector2(float.MinValue);
            for (var i = 0; i < polygon.Count; i++)
            {
                min = Vector2.Min(min, polygon[i]);
                max = Vector2.Max(max, polygon[i]);
            }
        }

        public static Vector2[] Rectangle(float width, float length)
        {
            var x = width * 0.5f;
            var y = length * 0.5f;
            return new[] { new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y) };
        }

        public static void ConvexHull(List<Vector2> points, List<Vector2> hull)
        {
            hull.Clear();
            points.Sort(CompareLexicographic);
            var count = points.Count;
            if (count < 3)
            {
                hull.AddRange(points);
                return;
            }
            for (var i = 0; i < count; i++)
                AddHullPoint(hull, points[i], 1);
            var lower = hull.Count;
            for (var i = count - 2; i >= 0; i--)
                AddHullPoint(hull, points[i], lower);
            hull.RemoveAt(hull.Count - 1);
        }

        static readonly Comparison<Vector2> CompareLexicographic = (a, b) =>
        {
            var x = a.X.CompareTo(b.X);
            return x != 0 ? x : a.Y.CompareTo(b.Y);
        };

        static void AddHullPoint(List<Vector2> hull, Vector2 point, int floor)
        {
            while (hull.Count > floor &&
                   Cross(hull[hull.Count - 1] - hull[hull.Count - 2], point - hull[hull.Count - 1]) <= 0f)
                hull.RemoveAt(hull.Count - 1);
            hull.Add(point);
        }
    }
}
