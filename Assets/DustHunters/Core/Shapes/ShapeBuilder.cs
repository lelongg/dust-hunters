using System;
using System.Collections.Generic;
using System.Numerics;

namespace DustHunters.Core.Shapes
{
    public sealed class Shape
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector4> Colors = new List<Vector4>();
        public readonly List<Vector2> Motion = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();
    }

    public sealed class ShapeBuilder
    {
        readonly Shape _shape = new Shape();
        readonly Random _random;

        public ShapeBuilder(int seed) => _random = new Random(seed);

        public Shape Build() => _shape;

        public float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        public Vector3 OnSphere()
        {
            var y = Range(-1f, 1f);
            var angle = Range(0f, MathF.PI * 2f);
            var radius = MathF.Sqrt(1f - y * y);
            return new Vector3(radius * MathF.Cos(angle), y, radius * MathF.Sin(angle));
        }

        int Vertex(Vector3 position, Vector3 normal, Vector3 color, float glow, float sway, float phase)
        {
            _shape.Positions.Add(position);
            _shape.Normals.Add(normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY);
            _shape.Colors.Add(new Vector4(color, glow));
            _shape.Motion.Add(new Vector2(sway, phase));
            return _shape.Positions.Count - 1;
        }

        void Triangle(int a, int b, int c)
        {
            _shape.Triangles.Add(a);
            _shape.Triangles.Add(b);
            _shape.Triangles.Add(c);
        }

        public void Ellipsoid(Vector3 center, Vector3 radius, Quaternion rotation, Vector3 color, float glow, int rings, int segments,
            float roughness = 0f, float colorNoise = 0f, float sway = 0f, float phase = 0f)
        {
            var start = _shape.Positions.Count;
            for (var ring = 0; ring <= rings; ring++)
            {
                var polar = MathF.PI * ring / rings;
                for (var segment = 0; segment <= segments; segment++)
                {
                    var azimuth = MathF.PI * 2f * (segment % segments) / segments;
                    var unit = new Vector3(MathF.Sin(polar) * MathF.Cos(azimuth), MathF.Cos(polar), MathF.Sin(polar) * MathF.Sin(azimuth));
                    var bump = 1f + roughness * Bumps(unit * 4f + center * 40f);
                    var tint = 1f + colorNoise * Bumps(unit * 7f + center * 60f);
                    var position = center + Vector3.Transform(unit * radius * bump, rotation);
                    var normal = Vector3.Transform(unit / radius, rotation);
                    Vertex(position, normal, color * tint, glow, sway, phase);
                }
            }
            for (var ring = 0; ring < rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var a = start + ring * (segments + 1) + segment;
                    var b = a + segments + 1;
                    Triangle(a, a + 1, b);
                    Triangle(b, a + 1, b + 1);
                }
            }
        }

        static float Bumps(Vector3 p) =>
            (MathF.Sin(p.X * 2.1f + p.Y * 1.3f) + MathF.Sin(p.Y * 2.7f + p.Z * 1.9f) + MathF.Sin(p.Z * 2.3f + p.X * 1.7f)) / 3f;

        public void Fiber(Vector3 root, Vector3 direction, float length, float width, float curl, Vector3 baseColor, Vector3 tipColor,
            int segments, float sway, float glowTip = 0f)
        {
            direction = Vector3.Normalize(direction);
            var side = Vector3.Cross(direction, OnSphere());
            if (side.LengthSquared() < 1e-6f) side = Vector3.UnitX;
            side = Vector3.Normalize(side);
            var bend = Vector3.Normalize(Vector3.Cross(side, direction));
            var phase = Range(0f, 6.28f);
            var position = root;
            var heading = direction;
            var previous = -1;
            for (var i = 0; i <= segments; i++)
            {
                var t = (float)i / segments;
                var half = side * (width * 0.5f * (1f - t * 0.75f));
                var color = Vector3.Lerp(baseColor, tipColor, t);
                var normal = Vector3.Normalize(direction + bend * 0.3f);
                var left = Vertex(position - half, normal, color, glowTip * t, sway * t, phase);
                Vertex(position + half, normal, color, glowTip * t, sway * t, phase);
                if (previous >= 0)
                {
                    Triangle(previous, left, previous + 1);
                    Triangle(previous + 1, left, left + 1);
                    Triangle(previous, previous + 1, left);
                    Triangle(previous + 1, left + 1, left);
                }
                previous = left;
                heading = Vector3.Normalize(heading + bend * (curl / segments));
                bend = Vector3.Normalize(Vector3.Cross(side, heading));
                position += heading * (length / segments);
            }
        }

        public void Tube(IReadOnlyList<Vector3> path, float startRadius, float endRadius, Vector3 startColor, Vector3 endColor, int sides,
            float sway = 0f, float phase = 0f, float glow = 0f)
        {
            var start = _shape.Positions.Count;
            for (var i = 0; i < path.Count; i++)
            {
                var t = (float)i / (path.Count - 1);
                var tangent = Vector3.Normalize(path[Math.Min(i + 1, path.Count - 1)] - path[Math.Max(i - 1, 0)]);
                var reference = MathF.Abs(tangent.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
                var u = Vector3.Normalize(Vector3.Cross(reference, tangent));
                var v = Vector3.Cross(tangent, u);
                var radius = startRadius + (endRadius - startRadius) * t;
                for (var s = 0; s <= sides; s++)
                {
                    var angle = MathF.PI * 2f * (s % sides) / sides;
                    var normal = u * MathF.Cos(angle) + v * MathF.Sin(angle);
                    Vertex(path[i] + normal * radius, normal, Vector3.Lerp(startColor, endColor, t), glow, sway * t, phase);
                }
            }
            for (var i = 0; i < path.Count - 1; i++)
            {
                for (var s = 0; s < sides; s++)
                {
                    var a = start + i * (sides + 1) + s;
                    var b = a + sides + 1;
                    Triangle(a, a + 1, b);
                    Triangle(b, a + 1, b + 1);
                }
            }
        }

        public void Revolve(Vector3 center, Quaternion rotation, IReadOnlyList<Vector2> profile, IReadOnlyList<Vector3> colors, int segments,
            float glow = 0f, float ripple = 0f)
        {
            var start = _shape.Positions.Count;
            for (var i = 0; i < profile.Count; i++)
            {
                var tangent = profile[Math.Min(i + 1, profile.Count - 1)] - profile[Math.Max(i - 1, 0)];
                for (var s = 0; s <= segments; s++)
                {
                    var angle = MathF.PI * 2f * (s % segments) / segments;
                    var wave = 1f + ripple * MathF.Sin(angle * 5f) * profile[i].X;
                    var local = new Vector3(MathF.Cos(angle) * profile[i].X * wave, profile[i].Y, MathF.Sin(angle) * profile[i].X * wave);
                    var normal = new Vector3(MathF.Cos(angle) * -tangent.Y, tangent.X, MathF.Sin(angle) * -tangent.Y);
                    Vertex(center + Vector3.Transform(local, rotation), Vector3.Transform(normal, rotation), colors[i], glow, 0f, 0f);
                }
            }
            for (var i = 0; i < profile.Count - 1; i++)
            {
                for (var s = 0; s < segments; s++)
                {
                    var a = start + i * (segments + 1) + s;
                    var b = a + segments + 1;
                    Triangle(a, a + 1, b);
                    Triangle(b, a + 1, b + 1);
                }
            }
        }

        public void Crystal(Vector3 root, Vector3 direction, float length, float radius, Vector3 dark, Vector3 light, int sides, float glow)
        {
            direction = Vector3.Normalize(direction);
            var reference = MathF.Abs(direction.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
            var u = Vector3.Normalize(Vector3.Cross(reference, direction));
            var v = Vector3.Cross(direction, u);
            var twist = Range(0f, 6.28f);
            var tip = root + direction * length;
            var ringA = new Vector3[sides];
            var ringB = new Vector3[sides];
            for (var i = 0; i < sides; i++)
            {
                var angle = twist + MathF.PI * 2f * i / sides;
                var spoke = u * MathF.Cos(angle) + v * MathF.Sin(angle);
                ringA[i] = root + spoke * radius * 0.7f;
                ringB[i] = root + direction * length * 0.62f + spoke * radius * Range(0.85f, 1.1f);
            }
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                var tint = Vector3.Lerp(dark, light, Range(0f, 1f));
                Flat(ringA[i], ringB[i], ringB[next], tint, glow, root);
                Flat(ringA[i], ringB[next], ringA[next], tint, glow, root);
                Flat(ringB[i], tip, ringB[next], Vector3.Lerp(tint, light, 0.5f), glow, root);
            }
        }

        void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 color, float glow, Vector3 inside)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, a - inside + (b - a) * 0.3f + (c - a) * 0.3f) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            var first = Vertex(a, normal, color, glow, 0f, 0f);
            Vertex(b, normal, color, glow, 0f, 0f);
            Vertex(c, normal, color, glow, 0f, 0f);
            Triangle(first, first + 1, first + 2);
        }
    }
}
