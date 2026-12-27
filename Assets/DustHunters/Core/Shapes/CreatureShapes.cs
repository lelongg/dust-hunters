using System;
using System.Collections.Generic;
using System.Numerics;

namespace DustHunters.Core.Shapes
{
    public static class Palette
    {
        public static readonly Vector3 Cyan = new Vector3(0.18f, 0.95f, 0.86f);
        public static readonly Vector3 Amber = new Vector3(1f, 0.68f, 0.18f);
        public static readonly Vector3 Green = new Vector3(0.36f, 0.95f, 0.42f);
        public static readonly Vector3 Violet = new Vector3(0.68f, 0.42f, 1f);
        public static readonly Vector3 Coral = new Vector3(1f, 0.38f, 0.32f);
        public static readonly Vector3 Face = new Vector3(0.05f, 0.05f, 0.065f);
    }

    public static class CreatureShapes
    {
        public static Shape Create(string species, int variant, bool detailed)
        {
            switch (species)
            {
                case "sporewalker": return Sporewalker(variant, detailed);
                case "glimmer": return Glimmer(variant, detailed);
                default: return Dustling(variant, detailed);
            }
        }

        static void Face(ShapeBuilder b, Vector3 center, float size, Vector3 glow)
        {
            b.Ellipsoid(center, new Vector3(0.27f, 0.21f, 0.09f) * size, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.12f), Palette.Face, 0f, 8, 12);
            foreach (var side in new[] { -1f, 1f })
                b.Ellipsoid(center + new Vector3(side * 0.105f, 0.015f, 0.082f) * size, new Vector3(0.042f, 0.085f, 0.022f) * size,
                    Quaternion.Identity, glow, 1f, 8, 10);
        }

        static void Legs(ShapeBuilder b, int pairs, float body, float height, float radius, Vector3 top, Vector3 foot, float spread)
        {
            for (var i = 0; i < pairs; i++)
            {
                var z = pairs == 1 ? 0f : (i / (float)(pairs - 1) - 0.5f) * body;
                foreach (var side in new[] { -1f, 1f })
                {
                    var hip = new Vector3(side * spread * 0.55f, height, z * 0.8f);
                    var knee = new Vector3(side * spread * 0.98f, height * 0.9f, z);
                    var ankle = new Vector3(side * spread * 1.05f, 0.015f, z * 1.12f);
                    b.Tube(new[] { hip, knee, Vector3.Lerp(knee, ankle, 0.55f) + new Vector3(side * 0.02f, 0f, 0f), ankle },
                        radius, radius * 0.75f, top, foot, 7, 0.02f, (i * 2 + (side > 0f ? 1 : 0)) * 1.7f);
                }
            }
        }

        static void Antenna(ShapeBuilder b, Vector3 root, Vector3 tip, Vector3 stem, Vector3 glow, float bulb)
        {
            var phase = b.Range(0f, 6.28f);
            var middle = Vector3.Lerp(root, tip, 0.5f) + new Vector3(0f, 0.06f, 0f);
            b.Tube(new[] { root, middle, tip }, 0.012f, 0.008f, stem, glow, 5, 0.05f, phase, 0.3f);
            b.Ellipsoid(tip, new Vector3(bulb), Quaternion.Identity, glow, 1f, 6, 8, 0f, 0f, 0.05f, phase);
        }

        static Shape Dustling(int variant, bool detailed)
        {
            var b = new ShapeBuilder(100 + variant);
            var fur = variant == 0 ? new Vector3(0.52f, 0.49f, 0.49f) : variant == 1 ? new Vector3(0.70f, 0.64f, 0.54f) : new Vector3(0.42f, 0.44f, 0.54f);
            var glow = variant == 2 ? Palette.Amber : Palette.Cyan;
            var center = new Vector3(0f, 0.44f, 0f);
            var radius = new Vector3(0.40f, 0.36f, 0.42f);
            b.Ellipsoid(center, radius, Quaternion.Identity, fur * 0.55f, 0f, 14, 20, 0.05f, 0.25f);
            var fibers = detailed ? 900 : 220;
            var width = detailed ? 0.014f : 0.034f;
            for (var i = 0; i < fibers; i++)
            {
                var n = b.OnSphere();
                if (n.Z > 0.72f && n.Y > -0.35f && n.Y < 0.55f && MathF.Abs(n.X) < 0.58f) continue;
                var tint = fur * b.Range(0.75f, 1.35f);
                b.Fiber(center + n * radius * 0.96f, n + b.OnSphere() * 0.55f, b.Range(0.08f, 0.19f), width, b.Range(1.2f, 3.4f),
                    tint * 0.8f, tint * 1.15f, detailed ? 4 : 2, 0.03f);
            }
            var threads = new[] { new Vector3(0.62f, 0.25f, 0.25f), new Vector3(0.38f, 0.50f, 0.68f), new Vector3(0.80f, 0.74f, 0.62f) };
            for (var i = 0; i < 9; i++)
            {
                var n = b.OnSphere();
                if (n.Z > 0.6f) n.Z = -n.Z;
                b.Fiber(center + n * radius, n, 0.36f, 0.022f, 4.5f, threads[i % 3], threads[i % 3] * 1.1f, 9, 0.05f);
            }
            Face(b, center + new Vector3(0f, 0.02f, 0.37f), 0.92f, glow);
            Antenna(b, new Vector3(-0.13f, 0.76f, 0.12f), new Vector3(-0.22f, 1.02f, 0.16f), fur * 0.7f, glow, 0.045f);
            Antenna(b, new Vector3(0.13f, 0.76f, 0.12f), new Vector3(0.20f, 1.05f, 0.14f), fur * 0.7f, glow, 0.045f);
            Legs(b, 2, 0.42f, 0.16f, 0.045f, fur * 0.6f, fur * 0.9f, 0.27f);
            return b.Build();
        }

        static Shape Sporewalker(int variant, bool detailed)
        {
            var b = new ShapeBuilder(200 + variant);
            var cap = variant == 0 ? new Vector3(0.86f, 0.38f, 0.10f) : variant == 1 ? new Vector3(0.74f, 0.20f, 0.24f) : new Vector3(0.48f, 0.36f, 0.72f);
            var glow = variant == 2 ? Palette.Violet : Palette.Amber;
            var moss = new Vector3(0.36f, 0.44f, 0.13f);
            var center = new Vector3(0f, 0.40f, 0f);
            var radius = new Vector3(0.32f, 0.24f, 0.40f);
            b.Ellipsoid(center, radius, Quaternion.Identity, moss * 0.6f, 0f, 12, 18, 0.07f, 0.3f);
            var tufts = detailed ? 620 : 160;
            for (var i = 0; i < tufts; i++)
            {
                var n = b.OnSphere();
                if (n.Z > 0.78f && n.Y > -0.4f && n.Y < 0.5f) continue;
                var tint = moss * b.Range(0.7f, 1.6f);
                b.Fiber(center + n * radius * 0.97f, n + b.OnSphere() * 0.4f, b.Range(0.03f, 0.085f), detailed ? 0.018f : 0.04f, b.Range(0.4f, 1.6f),
                    tint * 0.7f, tint * 1.2f, 2, 0.015f);
            }
            var bark = new Vector3(0.50f, 0.42f, 0.31f);
            Legs(b, 3, 0.62f, 0.27f, 0.075f, bark, bark * 0.75f, 0.30f);
            Mushroom(b, new Vector3(0.02f, 0.56f, -0.05f), new Vector3(0.08f, 1f, -0.05f), 0.30f, 0.40f, cap, detailed);
            Mushroom(b, new Vector3(-0.22f, 0.50f, -0.16f), new Vector3(-0.35f, 1f, -0.2f), 0.18f, 0.22f, cap * 0.95f, detailed);
            Mushroom(b, new Vector3(0.25f, 0.46f, -0.24f), new Vector3(0.45f, 1f, -0.25f), 0.13f, 0.16f, cap * 1.05f, detailed);
            for (var i = 0; i < (detailed ? 9 : 4); i++)
            {
                var angle = b.Range(0f, 6.28f);
                var root = new Vector3(MathF.Cos(angle) * 0.24f, 0.56f, MathF.Sin(angle) * 0.28f - 0.06f);
                Antenna(b, root, root + new Vector3(MathF.Cos(angle) * 0.13f, b.Range(0.30f, 0.52f), MathF.Sin(angle) * 0.13f), moss, glow, 0.028f);
            }
            Face(b, center + new Vector3(0f, 0.01f, 0.35f), 0.82f, Palette.Cyan);
            return b.Build();
        }

        static void Mushroom(ShapeBuilder b, Vector3 root, Vector3 axis, float height, float radius, Vector3 cap, bool detailed)
        {
            axis = Vector3.Normalize(axis);
            var stem = new Vector3(0.86f, 0.74f, 0.56f);
            b.Tube(new[] { root, root + axis * height * 0.5f, root + axis * height }, radius * 0.24f, radius * 0.18f, stem * 0.8f, stem, 9);
            var rotation = Between(Vector3.UnitY, axis);
            var profile = new List<Vector2>
            {
                new Vector2(0.001f, -0.02f) * radius, new Vector2(0.55f, -0.06f) * radius, new Vector2(0.97f, -0.10f) * radius,
                new Vector2(1.04f, -0.02f) * radius, new Vector2(0.92f, 0.16f) * radius, new Vector2(0.62f, 0.33f) * radius,
                new Vector2(0.28f, 0.42f) * radius, new Vector2(0.001f, 0.44f) * radius
            };
            var gill = new Vector3(0.90f, 0.66f, 0.38f);
            var colors = new[] { gill * 0.6f, gill * 0.8f, gill, cap * 1.35f, cap * 1.12f, cap, cap * 0.88f, cap * 0.8f };
            profile.Reverse();
            Array.Reverse(colors);
            b.Revolve(root + axis * height, rotation, profile, colors, detailed ? 22 : 10, 0f, 0.35f);
        }

        static Quaternion Between(Vector3 from, Vector3 to)
        {
            var axis = Vector3.Cross(from, to);
            var length = axis.Length();
            return length < 1e-5f ? Quaternion.Identity
                : Quaternion.CreateFromAxisAngle(axis / length, MathF.Atan2(length, Vector3.Dot(from, to)));
        }

        static Shape Glimmer(int variant, bool detailed)
        {
            var b = new ShapeBuilder(300 + variant);
            var dark = variant == 0 ? new Vector3(0.46f, 0.60f, 0.76f) : variant == 1 ? new Vector3(0.66f, 0.46f, 0.72f) : new Vector3(0.44f, 0.70f, 0.58f);
            var light = variant == 0 ? new Vector3(0.88f, 0.95f, 1f) : variant == 1 ? new Vector3(1f, 0.88f, 0.98f) : new Vector3(0.90f, 1f, 0.92f);
            var center = new Vector3(0f, 0.36f, 0f);
            b.Ellipsoid(center, new Vector3(0.27f, 0.20f, 0.38f), Quaternion.Identity, dark, 0.05f, 5, 8, 0.06f, 0.3f);
            b.Ellipsoid(center + new Vector3(0f, 0.10f, -0.03f), new Vector3(0.20f, 0.14f, 0.20f), Quaternion.Identity, Palette.Cyan, 0.9f, 8, 12);
            var shards = detailed ? 15 : 9;
            for (var i = 0; i < shards; i++)
            {
                var t = i / (float)(shards - 1);
                var z = 0.26f - t * 0.62f;
                var side = (i % 3 - 1) * 0.17f;
                var length = 0.26f + 0.34f * MathF.Sin(MathF.PI * (0.15f + t * 0.8f));
                b.Crystal(new Vector3(side, 0.40f - MathF.Abs(side) * 0.4f, z), new Vector3(side * 2.4f, 1f, -0.35f - t * 0.75f),
                    length, b.Range(0.075f, 0.12f), dark, light, 5, 0.10f);
            }
            for (var i = 0; i < 6; i++)
            {
                var angle = i * MathF.PI / 3f;
                b.Crystal(center + new Vector3(MathF.Cos(angle) * 0.14f, -0.02f, 0.18f + MathF.Sin(angle) * 0.05f),
                    new Vector3(MathF.Cos(angle) * 0.9f, 0.25f + MathF.Sin(angle) * 0.6f, 0.75f), 0.22f, 0.10f, dark, light, 4, 0.06f);
            }
            Legs(b, 3, 0.56f, 0.28f, 0.045f, light * 0.9f, dark, 0.33f);
            Face(b, center + new Vector3(0f, 0.03f, 0.38f), 0.8f, Palette.Cyan);
            return b.Build();
        }
    }
}
