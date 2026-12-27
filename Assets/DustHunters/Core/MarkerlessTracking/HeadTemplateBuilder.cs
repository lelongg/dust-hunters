using System;
using System.Numerics;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.MarkerlessTracking
{
    public sealed class HeadTemplateBuilder
    {
        public const int RequiredFrames = 12;
        public const float MinTrackability = 0.35f;
        const float MinContrast = 4f;
        const float GoodContrast = 12f;
        const float DistinctShift = 0.06f;

        readonly HeadTemplate _template;
        readonly PlanarPose _pose;
        readonly float[] _sum;
        readonly Vector2[] _points;
        readonly float[] _values;
        readonly SampleSet _fine;
        float _worstSimilarity;

        public HeadTemplateBuilder(PlanarPose headPose, float width, float length, float surfaceHeight)
        {
            _pose = headPose;
            _template = new HeadTemplate(width, length, surfaceHeight);
            _sum = new float[_template.Values.Length];
            _values = new float[_sum.Length];
            _points = new Vector2[_sum.Length];
            for (var i = 0; i < _points.Length; i++) _points[i] = _template.Local(i % _template.Columns, i / _template.Columns);
            _fine = new SampleSet(_template, 1);
        }

        public int FrameCount { get; private set; }
        public bool IsReady => FrameCount >= RequiredFrames;

        public bool Add(CameraFrame frame)
        {
            if (!frame.HasSpace || !frame.Camera.IsValid) return false;
            var projector = new FloorProjector(frame.CameraPose, frame.Camera, frame.Image, 1f, _pose, _template.SurfaceHeight);
            if (!projector.SampleAll(_points, _values)) return false;
            for (var i = 0; i < _sum.Length; i++) _sum[i] += _values[i];
            projector.SampleAll(_fine.Points, _fine.Reference);
            FrameCount++;
            if (!_fine.Normalize(_fine.Reference))
                _worstSimilarity = 1f;
            else
                MeasureSimilarity(frame);
            return true;
        }

        void MeasureSimilarity(CameraFrame frame)
        {
            for (var i = 0; i < 8; i++)
            {
                var angle = i * MathF.PI / 4f;
                var shift = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * DistinctShift;
                var shifted = new PlanarPose(_pose.TransformPoint(shift), _pose.Yaw);
                var projector = new FloorProjector(frame.CameraPose, frame.Camera, frame.Image, 1f, shifted, _template.SurfaceHeight);
                if (!projector.SampleAll(_fine.Points, _fine.Buffer) || !_fine.Normalize(_fine.Buffer)) continue;
                _worstSimilarity = MathF.Max(_worstSimilarity, _fine.Correlation(_fine.Buffer));
            }
        }

        public HeadTemplate Build()
        {
            if (FrameCount == 0) throw new InvalidOperationException("No frame was added");
            for (var i = 0; i < _sum.Length; i++) _template.Values[i] = _sum[i] / FrameCount;
            _template.Trackability = Math.Clamp(1f - _worstSimilarity, 0f, 1f) *
                                     Math.Clamp((Contrast() - MinContrast) / (GoodContrast - MinContrast), 0f, 1f);
            return _template;
        }

        float Contrast()
        {
            _fine.LoadReference(_template, _template.Values, 1);
            return _fine.LastDeviation;
        }
    }
}
