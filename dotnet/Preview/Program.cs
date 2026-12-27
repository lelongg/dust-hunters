using System;
using System.IO;
using System.Numerics;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Shapes;

var output = args.Length > 0 ? args[0] : ".";
if (args.Length > 1 && args[1] == "portraits")
{
    const int size = 2400;
    foreach (var species in Bestiary.All)
    {
        var portrait = new Canvas(size, size);
        portrait.Clear(new Vector3(1f, 0f, 1f));
        portrait.Draw(CreatureShapes.Create(species.Id, 0, true), 0, 0, size, species.Id == "sporewalker" ? 0.74f : 0.66f, 0.32f, new Vector3(0f, 0.55f, 0f));
        portrait.Save(Path.Combine(output, species.Id + ".ppm"));
    }
    return;
}
const int cell = 480;
const int columns = 4;
const int rows = 4;
var canvas = new Canvas(cell * columns, cell * rows);
canvas.Clear(new Vector3(0.80f, 0.76f, 0.71f));
var slot = 0;
foreach (var species in Bestiary.All)
    for (var variant = 0; variant < 2; variant++)
        canvas.Draw(CreatureShapes.Create(species.Id, variant, true), slot % columns, slot++ / columns, cell, 0.62f, 0.5f, new Vector3(0f, 0.5f, 0f));
foreach (var spec in ContaminationCatalog.All)
    canvas.Draw(ContaminationShapes.Create(spec.Kind), slot % columns, slot++ / columns, cell, 1.15f, 0.7f, new Vector3(0f, 0.3f, 0f));
canvas.Draw(CreatureShapes.Create("dustling", 0, false), slot % columns, slot++ / columns, cell, 0.62f, 0.5f, new Vector3(0f, 0.5f, 0f));
canvas.Draw(CreatureShapes.Create("sporewalker", 0, false), slot % columns, slot++ / columns, cell, 0.62f, 0.5f, new Vector3(0f, 0.5f, 0f));
canvas.Save(Path.Combine(output, "shapes.ppm"));
foreach (var species in Bestiary.All)
{
    var full = CreatureShapes.Create(species.Id, 0, true);
    var light = CreatureShapes.Create(species.Id, 0, false);
    Console.WriteLine($"{species.Id}: {full.Triangles.Count / 3} triangles, {light.Triangles.Count / 3} de loin");
}
foreach (var spec in ContaminationCatalog.All)
    Console.WriteLine($"{spec.Kind}: {ContaminationShapes.Create(spec.Kind).Triangles.Count / 3} triangles");

sealed class Canvas
{
    readonly int _width;
    readonly int _height;
    readonly Vector3[] _color;
    readonly float[] _depth;

    public Canvas(int width, int height)
    {
        _width = width;
        _height = height;
        _color = new Vector3[width * height];
        _depth = new float[width * height];
    }

    public void Clear(Vector3 color)
    {
        Array.Fill(_color, color);
        Array.Fill(_depth, float.MaxValue);
    }

    public void Draw(Shape shape, int column, int row, int cell, float extent, float pitch, Vector3 target)
    {
        var view = Matrix4x4.CreateRotationY(MathF.PI - 0.55f) * Matrix4x4.CreateRotationX(-pitch);
        var sun = Vector3.Normalize(new Vector3(-0.4f, 0.9f, 0.45f));
        var points = new Vector3[shape.Positions.Count];
        for (var i = 0; i < points.Length; i++)
        {
            var p = Vector3.Transform(shape.Positions[i] - target, view);
            points[i] = new Vector3((column + 0.5f + p.X / extent * 0.5f) * cell, (row + 0.5f - p.Y / extent * 0.5f) * cell, p.Z);
        }
        for (var t = 0; t < shape.Triangles.Count; t += 3)
        {
            int ia = shape.Triangles[t], ib = shape.Triangles[t + 1], ic = shape.Triangles[t + 2];
            Vector3 a = points[ia], b = points[ib], c = points[ic];
            var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (area <= 1e-6f) continue;
            for (var y = Math.Max(row * cell, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y))); y <= Math.Min((row + 1) * cell - 1, MathF.Max(a.Y, MathF.Max(b.Y, c.Y))); y++)
            {
                for (var x = Math.Max(column * cell, (int)MathF.Min(a.X, MathF.Min(b.X, c.X))); x <= Math.Min((column + 1) * cell - 1, MathF.Max(a.X, MathF.Max(b.X, c.X))); x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    var wa = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    var wb = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                    var wc = 1f - wa - wb;
                    if (wa < 0f || wb < 0f || wc < 0f) continue;
                    var depth = a.Z * wa + b.Z * wb + c.Z * wc;
                    var index = y * _width + x;
                    if (depth >= _depth[index]) continue;
                    _depth[index] = depth;
                    var color = shape.Colors[ia] * wa + shape.Colors[ib] * wb + shape.Colors[ic] * wc;
                    var normal = Vector3.Normalize(shape.Normals[ia] * wa + shape.Normals[ib] * wb + shape.Normals[ic] * wc);
                    var light = 0.45f + 0.65f * MathF.Max(0f, Vector3.Dot(normal, sun));
                    var albedo = new Vector3(color.X, color.Y, color.Z);
                    _color[index] = Vector3.Lerp(albedo * light, albedo * 1.25f, color.W);
                }
            }
        }
    }

    public void Save(string path)
    {
        using var file = new BinaryWriter(File.Create(path));
        file.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{_width} {_height}\n255\n"));
        foreach (var color in _color)
        {
            var clamped = Vector3.Clamp(color, Vector3.Zero, Vector3.One) * 255f;
            file.Write((byte)clamped.X);
            file.Write((byte)clamped.Y);
            file.Write((byte)clamped.Z);
        }
    }
}
