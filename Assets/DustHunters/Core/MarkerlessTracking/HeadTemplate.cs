using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.MarkerlessTracking
{
    public sealed class HeadTemplate
    {
        public const float FineStep = 0.006f;
        public const int CoarseStride = 3;
        public const float Margin = 0.024f;
        const float MarginWeight = 0.3f;
        const float TubeHalfWidth = 0.034f;

        public readonly float Width;
        public readonly float Length;
        public readonly float SurfaceHeight;
        public readonly int Columns;
        public readonly int Rows;
        public readonly float[] Values;

        public float Trackability;

        public HeadTemplate(float width, float length, float surfaceHeight)
        {
            Width = width;
            Length = length;
            SurfaceHeight = surfaceHeight;
            Columns = (int)MathF.Round((width + 2f * Margin) / FineStep);
            Rows = (int)MathF.Round((length + 2f * Margin) / FineStep);
            Values = new float[Columns * Rows];
        }

        public HeadTemplate(float width, float length, float surfaceHeight, float trackability, float[] values)
            : this(width, length, surfaceHeight)
        {
            if (values.Length != Values.Length) throw new ArgumentException("Template size mismatch", nameof(values));
            Trackability = trackability;
            Array.Copy(values, Values, values.Length);
        }

        public Vector2 Local(int column, int row) => new Vector2(
            (column + 0.5f - Columns * 0.5f) * FineStep,
            (row + 0.5f - Rows * 0.5f) * FineStep);

        public float Weight(Vector2 local) =>
            MathF.Abs(local.X) < TubeHalfWidth ? 0f :
            MathF.Abs(local.X) <= Width * 0.5f && MathF.Abs(local.Y) <= Length * 0.5f ? 1f : MarginWeight;
    }

    public sealed class SampleSet
    {
        public readonly Vector2[] Points;
        public readonly float[] Weights;
        public readonly float[] Reference;
        public readonly float[] Buffer;
        public readonly float TotalWeight;

        public float LastDeviation { get; private set; }

        public SampleSet(HeadTemplate template, int stride)
        {
            var points = new List<Vector2>();
            for (var row = stride / 2; row < template.Rows; row += stride)
                for (var column = stride / 2; column < template.Columns; column += stride)
                    if (template.Weight(template.Local(column, row)) > 0f)
                        points.Add(template.Local(column, row));
            Points = points.ToArray();
            Weights = new float[Points.Length];
            Reference = new float[Points.Length];
            Buffer = new float[Points.Length];
            for (var i = 0; i < Points.Length; i++)
            {
                Weights[i] = template.Weight(Points[i]);
                TotalWeight += Weights[i];
            }
        }

        public void LoadReference(HeadTemplate template, float[] values, int stride)
        {
            var index = 0;
            for (var row = stride / 2; row < template.Rows; row += stride)
                for (var column = stride / 2; column < template.Columns; column += stride)
                    if (template.Weight(template.Local(column, row)) > 0f)
                        Reference[index++] = Box(template, values, column, row, stride / 2);
            Normalize(Reference);
        }

        static float Box(HeadTemplate template, float[] values, int column, int row, int radius)
        {
            var sum = 0f;
            var count = 0;
            for (var y = Math.Max(0, row - radius); y <= Math.Min(template.Rows - 1, row + radius); y++)
            {
                for (var x = Math.Max(0, column - radius); x <= Math.Min(template.Columns - 1, column + radius); x++)
                {
                    sum += values[y * template.Columns + x];
                    count++;
                }
            }
            return sum / count;
        }

        public bool Normalize(float[] values)
        {
            var mean = 0f;
            for (var i = 0; i < values.Length; i++) mean += values[i] * Weights[i];
            mean /= TotalWeight;
            var variance = 0f;
            for (var i = 0; i < values.Length; i++)
            {
                values[i] -= mean;
                variance += values[i] * values[i] * Weights[i];
            }
            variance /= TotalWeight;
            LastDeviation = MathF.Sqrt(variance);
            if (variance < 4f) return false;
            var inverse = 1f / MathF.Sqrt(variance);
            for (var i = 0; i < values.Length; i++) values[i] *= inverse;
            return true;
        }

        public float Correlation(float[] normalized)
        {
            var sum = 0f;
            for (var i = 0; i < normalized.Length; i++) sum += normalized[i] * Reference[i] * Weights[i];
            return sum / TotalWeight;
        }
    }

    public readonly struct FloorProjector
    {
        readonly Vector3 _origin;
        readonly Vector3 _x;
        readonly Vector3 _y;
        readonly CameraModel _camera;
        readonly GrayImage _image;
        readonly float _scale;

        public FloorProjector(Pose3 cameraPose, CameraModel camera, GrayImage image, float scale, PlanarPose head, float height)
        {
            var inverse = cameraPose.Inverse();
            _origin = inverse.TransformPoint(new Vector3(head.Position.X, height, head.Position.Y));
            _x = inverse.TransformDirection(new Vector3(head.Right.X, 0f, head.Right.Y));
            _y = inverse.TransformDirection(new Vector3(head.Forward.X, 0f, head.Forward.Y));
            _camera = camera;
            _image = image;
            _scale = scale;
        }

        public bool TrySample(Vector2 local, out float value)
        {
            var point = _origin + _x * local.X + _y * local.Y;
            value = 0f;
            if (point.Z < 0.1f) return false;
            var u = (_camera.Cx + _camera.Fx * point.X / point.Z + 0.5f) * _scale - 0.5f;
            var v = (_camera.Cy - _camera.Fy * point.Y / point.Z + 0.5f) * _scale - 0.5f;
            if (u < 0f || v < 0f || u >= _image.Width - 1 || v >= _image.Height - 1) return false;
            value = _image.Sample(u, v);
            return true;
        }

        public bool SampleAll(Vector2[] points, float[] output)
        {
            for (var i = 0; i < points.Length; i++)
                if (!TrySample(points[i], out output[i]))
                    return false;
            return true;
        }
    }
}
