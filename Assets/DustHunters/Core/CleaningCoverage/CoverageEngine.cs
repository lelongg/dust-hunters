using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.CleaningCoverage
{
    public sealed class CoverageStep
    {
        public readonly List<int> NewlyCleaned = new List<int>(256);
        public readonly List<int> PassStarted = new List<int>(256);
        public bool Active;

        public void Clear()
        {
            NewlyCleaned.Clear();
            PassStarted.Clear();
            Active = false;
        }
    }

    public sealed class CoverageEngine
    {
        const float MaxRotationStep = 5f * Angles.Deg2Rad;
        const double PassCooldownSeconds = 0.6;

        public readonly CoverageStep Step = new CoverageStep();

        readonly List<Vector2> _points = new List<Vector2>(16);
        readonly List<Vector2> _hull = new List<Vector2>(16);
        FloorGrid _grid;
        double[] _lastTouch = Array.Empty<double>();
        bool _hasPrevious;
        PlanarPose _previousPose;
        int _previousStroke;

        public FloorGrid Grid => _grid;
        public float SweptDistance { get; private set; }

        public void Bind(FloorGrid grid)
        {
            _grid = grid;
            _lastTouch = new double[grid.Count];
            for (var i = 0; i < _lastTouch.Length; i++) _lastTouch[i] = double.NegativeInfinity;
            SweptDistance = 0f;
            Interrupt();
        }

        public void Interrupt() => _hasPrevious = false;

        public CoverageStep Process(in HeadState head, IReadOnlyList<Vector2> footprint, uint minute)
        {
            Step.Clear();
            if (_grid == null || !head.CanClean)
            {
                Interrupt();
                return Step;
            }
            if (_hasPrevious && head.StrokeId == _previousStroke)
                SweepBetween(_previousPose, head.Pose, footprint, head.Time, minute);
            else
                SweepPolygon(head.Pose, head.Pose, footprint, head.Time, minute);
            _previousPose = head.Pose;
            _previousStroke = head.StrokeId;
            _hasPrevious = true;
            Step.Active = true;
            return Step;
        }

        void SweepBetween(PlanarPose from, PlanarPose to, IReadOnlyList<Vector2> footprint, double time, uint minute)
        {
            SweptDistance += Vector2.Distance(from.Position, to.Position);
            var rotation = MathF.Abs(Angles.Delta(from.Yaw, to.Yaw));
            var steps = Math.Max(1, (int)MathF.Ceiling(rotation / MaxRotationStep));
            var start = from;
            for (var i = 1; i <= steps; i++)
            {
                var end = i == steps ? to : PlanarPose.Lerp(from, to, (float)i / steps);
                SweepPolygon(start, end, footprint, time, minute);
                start = end;
            }
        }

        void SweepPolygon(PlanarPose start, PlanarPose end, IReadOnlyList<Vector2> footprint, double time, uint minute)
        {
            _points.Clear();
            for (var i = 0; i < footprint.Count; i++)
            {
                _points.Add(start.TransformPoint(footprint[i]));
                _points.Add(end.TransformPoint(footprint[i]));
            }
            Polygons.ConvexHull(_points, _hull);
            Rasterize(time, minute);
        }

        void Rasterize(double time, uint minute)
        {
            Polygons.Bounds(_hull, out var min, out var max);
            var half = _grid.CellSize * 0.5f;
            var origin = _grid.Min;
            var firstRow = Math.Max(0, (int)MathF.Ceiling((min.Y - origin.Y) / half - 0.5f));
            var lastRow = Math.Min(_grid.Height * 2 - 1, (int)MathF.Floor((max.Y - origin.Y) / half - 0.5f));
            for (var row = firstRow; row <= lastRow; row++)
            {
                var y = origin.Y + (row + 0.5f) * half;
                if (!Span(y, out var left, out var right)) continue;
                var firstColumn = Math.Max(0, (int)MathF.Ceiling((left - origin.X) / half - 0.5f));
                var lastColumn = Math.Min(_grid.Width * 2 - 1, (int)MathF.Floor((right - origin.X) / half - 0.5f));
                var rowStart = (row >> 1) * _grid.Width;
                for (var column = firstColumn; column <= lastColumn; column++)
                    Touch(rowStart + (column >> 1), (byte)(1 << ((column & 1) | ((row & 1) << 1))), time, minute);
            }
        }

        bool Span(float y, out float left, out float right)
        {
            left = float.MaxValue;
            right = float.MinValue;
            for (int i = 0, j = _hull.Count - 1; i < _hull.Count; j = i++)
            {
                var a = _hull[j];
                var b = _hull[i];
                if (a.Y > y == b.Y > y) continue;
                var x = a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
                left = MathF.Min(left, x);
                right = MathF.Max(right, x);
            }
            return left <= right;
        }

        void Touch(int index, byte mask, double time, uint minute)
        {
            if (!_grid.IsAccessible(index)) return;
            if (time - _lastTouch[index] > PassCooldownSeconds)
            {
                if (_grid.Passes[index] < byte.MaxValue) _grid.Passes[index]++;
                Step.PassStarted.Add(index);
            }
            _lastTouch[index] = time;
            if (_grid.Sweep(index, mask, minute)) Step.NewlyCleaned.Add(index);
        }
    }
}
