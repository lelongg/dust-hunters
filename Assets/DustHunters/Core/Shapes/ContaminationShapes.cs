using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.ContaminationSystem;

namespace DustHunters.Core.Shapes
{
    public static class ContaminationShapes
    {
        public static Shape Create(ContaminationKind kind)
        {
            var b = new ShapeBuilder(500 + (int)kind);
            switch (kind)
            {
                case ContaminationKind.Dust: Dust(b); break;
                case ContaminationKind.Spores: Spores(b); break;
                case ContaminationKind.Slime: Slime(b); break;
                case ContaminationKind.Web: Web(b); break;
                case ContaminationKind.Crystals: Crystals(b); break;
                case ContaminationKind.Colony: Colony(b); break;
                case ContaminationKind.Nest: Nest(b); break;
                case ContaminationKind.Parasite: Parasite(b); break;
            }
            return b.Build();
        }

        static void Dust(ShapeBuilder b)
        {
            var grey = new Vector3(0.62f, 0.60f, 0.62f);
            for (var i = 0; i < 9; i++)
            {
                var n = b.OnSphere();
                n.Y = MathF.Abs(n.Y) * 0.6f;
                b.Fiber(new Vector3(n.X * 0.25f, 0.05f, n.Z * 0.25f), n, b.Range(0.5f, 1.0f), 0.07f, b.Range(2f, 5f), grey * 0.8f, grey * 1.2f, 3, 0.05f);
            }
            b.Ellipsoid(new Vector3(0f, 0.28f, 0f), new Vector3(0.10f), Quaternion.Identity, Palette.Cyan, 0.8f, 4, 6, 0f, 0f, 0.1f);
        }

        static void Spores(ShapeBuilder b)
        {
            for (var i = 0; i < 9; i++)
            {
                var angle = b.Range(0f, 6.28f);
                var radius = MathF.Sqrt(b.Range(0f, 1f)) * 0.8f;
                var root = new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
                var tip = root + new Vector3(b.Range(-0.15f, 0.15f), b.Range(0.45f, 1.15f), b.Range(-0.15f, 0.15f));
                var phase = b.Range(0f, 6f);
                b.Tube(new[] { root, Vector3.Lerp(root, tip, 0.6f) + new Vector3(0.05f, 0f, 0f), tip }, 0.035f, 0.022f,
                    new Vector3(0.55f, 0.42f, 0.22f), Palette.Amber, 5, 0.06f, phase);
                b.Ellipsoid(tip, new Vector3(0.15f, 0.10f, 0.15f), Quaternion.Identity, Palette.Amber, 0.85f, 5, 9, 0f, 0f, 0.06f, phase);
            }
            Fluff(b, 70, new Vector3(0.50f, 0.47f, 0.47f), 1f, 0.35f);
        }

        static void Fluff(ShapeBuilder b, int count, Vector3 color, float radius, float height)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = b.Range(0f, 6.28f);
                var distance = MathF.Sqrt(b.Range(0f, 1f)) * radius;
                var tint = color * b.Range(0.7f, 1.25f);
                b.Fiber(new Vector3(MathF.Cos(angle) * distance, 0.02f, MathF.Sin(angle) * distance),
                    new Vector3(b.Range(-1f, 1f), b.Range(0.4f, 1.2f), b.Range(-1f, 1f)), height * b.Range(0.6f, 1.4f), 0.035f, b.Range(2f, 4f),
                    tint * 0.8f, tint, 3, 0.02f);
            }
        }

        static void Slime(ShapeBuilder b)
        {
            var green = new Vector3(0.38f, 0.86f, 0.30f);
            b.Ellipsoid(new Vector3(0f, 0.03f, 0f), new Vector3(0.95f, 0.16f, 0.85f), Quaternion.Identity, green * 0.7f, 0.25f, 8, 22, 0.12f, 0.2f, 0.01f);
            for (var i = 0; i < 7; i++)
            {
                var angle = b.Range(0f, 6.28f);
                var size = b.Range(0.09f, 0.22f);
                b.Ellipsoid(new Vector3(MathF.Cos(angle) * 0.5f, 0.13f, MathF.Sin(angle) * 0.45f), new Vector3(size, size * 0.8f, size),
                    Quaternion.Identity, green * 1.15f, 0.45f, 6, 10, 0f, 0f, 0.05f, i);
            }
        }

        static void Web(ShapeBuilder b)
        {
            var silk = new Vector3(0.88f, 0.84f, 0.95f);
            const int spokes = 9;
            var ends = new Vector3[spokes];
            for (var i = 0; i < spokes; i++)
            {
                var angle = MathF.PI * 2f * i / spokes + b.Range(-0.15f, 0.15f);
                ends[i] = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * b.Range(0.85f, 1.1f);
                b.Tube(new[] { new Vector3(0f, 0.28f, 0f), ends[i] * 0.5f + new Vector3(0f, 0.10f, 0f), ends[i] + new Vector3(0f, 0.01f, 0f) },
                    0.018f, 0.012f, silk, silk * 0.8f, 4, 0f, 0f, 0.25f);
            }
            for (var ring = 1; ring <= 4; ring++)
            {
                var t = ring / 4.6f;
                for (var i = 0; i < spokes; i++)
                {
                    var from = ends[i] * t + new Vector3(0f, 0.28f * (1f - t) * (1f - t) + 0.02f, 0f);
                    var to = ends[(i + 1) % spokes] * t + new Vector3(0f, 0.28f * (1f - t) * (1f - t) + 0.02f, 0f);
                    b.Tube(new[] { from, Vector3.Lerp(from, to, 0.5f) * 0.93f, to }, 0.010f, 0.010f, silk, silk, 4, 0f, 0f, 0.25f);
                }
            }
            b.Ellipsoid(new Vector3(0f, 0.27f, 0f), new Vector3(0.10f), Quaternion.Identity, Palette.Violet, 0.9f, 6, 8);
        }

        static void Crystals(ShapeBuilder b)
        {
            for (var i = 0; i < 11; i++)
            {
                var angle = b.Range(0f, 6.28f);
                var radius = b.Range(0f, 0.65f);
                var root = new Vector3(MathF.Cos(angle) * radius, -0.04f, MathF.Sin(angle) * radius);
                b.Crystal(root, new Vector3(root.X * 0.7f, 1f, root.Z * 0.7f), b.Range(0.5f, 1.35f) * (1.1f - radius), b.Range(0.10f, 0.20f),
                    new Vector3(0.34f, 0.52f, 0.86f), new Vector3(0.80f, 0.93f, 1f), 6, 0.22f);
            }
        }

        static void Colony(ShapeBuilder b)
        {
            for (var i = 0; i < 12; i++)
            {
                var angle = i * 2.4f;
                var radius = 0.25f * MathF.Sqrt(i);
                var center = new Vector3(MathF.Cos(angle) * radius, 0.17f, MathF.Sin(angle) * radius);
                var size = b.Range(0.13f, 0.20f);
                b.Ellipsoid(center, new Vector3(size, size * 0.85f, size), Quaternion.Identity, new Vector3(0.60f, 0.34f, 0.52f), 0.05f, 6, 9, 0.05f, 0.2f, 0.06f, i);
                foreach (var side in new[] { -1f, 1f })
                    b.Ellipsoid(center + new Vector3(side * size * 0.4f, size * 0.35f, size * 0.8f), new Vector3(size * 0.2f, size * 0.32f, size * 0.12f),
                        Quaternion.Identity, Palette.Cyan, 1f, 4, 6, 0f, 0f, 0.06f, i);
            }
        }

        static void Nest(ShapeBuilder b)
        {
            Fluff(b, 190, new Vector3(0.45f, 0.36f, 0.30f), 0.95f, 0.75f);
            for (var i = 0; i < 6; i++)
            {
                var angle = i * MathF.PI / 3f;
                var radius = i == 0 ? 0f : 0.32f;
                b.Ellipsoid(new Vector3(MathF.Cos(angle) * radius, 0.34f, MathF.Sin(angle) * radius), new Vector3(0.17f, 0.23f, 0.17f),
                    Quaternion.Identity, Palette.Coral, 0.55f, 7, 10, 0f, 0.1f, 0.02f, i);
            }
        }

        static void Parasite(ShapeBuilder b)
        {
            var path = new List<Vector3>();
            for (var i = 0; i <= 14; i++)
            {
                var t = i / 14f;
                path.Add(new Vector3(MathF.Sin(t * 7f) * 0.28f, 0.17f + 0.08f * MathF.Sin(t * 11f), 0.95f - t * 1.9f));
            }
            b.Tube(path, 0.20f, 0.05f, new Vector3(0.75f, 0.28f, 0.42f), new Vector3(0.42f, 0.16f, 0.40f), 9, 0.12f, 0f, 0.08f);
            foreach (var side in new[] { -1f, 1f })
                b.Ellipsoid(path[0] + new Vector3(side * 0.10f, 0.13f, 0.08f), new Vector3(0.05f, 0.08f, 0.05f), Quaternion.Identity, Palette.Amber, 1f, 5, 7);
        }
    }
}
