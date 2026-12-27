using System;
using System.Numerics;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.MarkerlessTracking
{
    public sealed class MarkerlessFrameProcessor : IFrameProcessor
    {
        const float AcquireScore = 0.72f;
        const float KeepScore = 0.62f;
        const float AdaptScore = 0.85f;
        const float AdaptWeight = 0.3f;
        const float AdaptHeight = 0.01f;
        const float AdaptRate = 0.05f;
        const float MaxReach = 2.4f;
        const float MinReach = 0.25f;
        const double MemorySeconds = 0.35;
        const float MinDistinctness = 0.08f;
        const float ReliableDistinctness = 0.25f;
        const float DistinctShift = 0.05f;
        const float DistinctTurn = 0.45f;
        const int Rivals = 10;
        const double RecallSeconds = 3.0;
        const float HeightSigma = 0.005f;

        readonly GrayImage _half = new GrayImage(640, 480);
        readonly GrayImage _quarter = new GrayImage(320, 240);
        readonly GrayImage _eighth = new GrayImage(160, 120);
        readonly double[,] _system = new double[4, 5];
        readonly double[] _delta = new double[4];
        readonly PlanarPose[] _rivals = new PlanarPose[Rivals];
        readonly float[] _rivalScores = new float[Rivals];
        HeadTemplate _template;
        SampleSet _fine;
        SampleSet _coarse;
        SampleSet _sparse;
        float[] _adapted;
        float[] _blended;
        float[] _values;
        Vector2[] _points;
        float[][] _jacobian;
        PlanarPose _pose;
        Vector2 _velocity;
        float _yawRate;
        float _height;
        double _lastTime = double.NegativeInfinity;
        int _lastEpoch;
        bool _tracking;
        PlanarPose? _requestedSeed;
        readonly object _seedGate = new object();

        public float LastScore { get; private set; }
        public float LastDistinctness { get; private set; }
        public bool HasTemplate => _template != null;

        public void SetProfile(VacuumProfile profile) => SetTemplate(profile.Template);

        public void SetTemplate(HeadTemplate template)
        {
            _template = template;
            _tracking = false;
            if (template == null) return;
            _fine = new SampleSet(template, 1);
            _coarse = new SampleSet(template, HeadTemplate.CoarseStride);
            _sparse = new SampleSet(template, HeadTemplate.CoarseStride * 2);
            _adapted = (float[])template.Values.Clone();
            _blended = new float[_adapted.Length];
            _jacobian = new float[4][];
            _points = new Vector2[_adapted.Length];
            _values = new float[_adapted.Length];
            for (var i = 0; i < _points.Length; i++) _points[i] = template.Local(i % template.Columns, i / template.Columns);
            for (var i = 0; i < 4; i++) _jacobian[i] = new float[_fine.Points.Length];
            RefreshReferences();
        }

        public void RequestSeed(PlanarPose pose)
        {
            lock (_seedGate) _requestedSeed = pose;
        }

        void ApplyRequestedSeed(CameraFrame frame)
        {
            lock (_seedGate)
            {
                if (_requestedSeed.HasValue) SeedPose(_requestedSeed.Value, frame.Time - 0.001, frame.SpaceEpoch);
                _requestedSeed = null;
            }
        }

        public void SeedPose(PlanarPose pose, double time, int epoch)
        {
            _pose = pose;
            _velocity = Vector2.Zero;
            _yawRate = 0f;
            _height = _template != null ? _template.SurfaceHeight : 0f;
            _lastTime = time;
            _lastEpoch = epoch;
            _tracking = true;
        }

        public bool Process(CameraFrame frame, out TrackerSample sample)
        {
            sample = default;
            if (_template == null || !frame.HasSpace || !frame.Camera.IsValid) return false;
            ApplyRequestedSeed(frame);
            frame.Image.HalfInto(_half);
            var elapsed = frame.Time - _lastTime;
            if (_tracking && (elapsed <= 0 || elapsed > MemorySeconds || frame.SpaceEpoch != _lastEpoch)) _tracking = false;

            if (!_tracking) _height = _template.SurfaceHeight;
            PlanarPose candidate;
            var wasTracking = _tracking;
            if (_tracking)
            {
                var dt = (float)elapsed;
                var predicted = new PlanarPose(_pose.Position + _velocity * dt, _pose.Yaw + _yawRate * dt);
                if (!SearchLocal(frame, predicted, out candidate)) return Fail(elapsed);
            }
            else
            {
                if (!SearchNearLast(frame, elapsed, out candidate))
                {
                    _half.HalfInto(_quarter);
                    _quarter.HalfInto(_eighth);
                    if (!SearchGlobal(frame, out candidate)) return Fail(elapsed);
                }
            }
            var height = _height;
            if (!RefineFine(frame, ref candidate, ref height, out var score)) return Fail(elapsed);
            LastScore = score;
            if (score < (wasTracking ? KeepScore : AcquireScore)) return Fail(elapsed);
            LastDistinctness = Distinctness(frame, candidate, height);
            if (LastDistinctness < MinDistinctness) return Fail(elapsed);

            _height = height;
            Remember(frame, candidate, wasTracking, (float)elapsed);
            if (score > AdaptScore && MathF.Abs(height - _template.SurfaceHeight) < AdaptHeight) Adapt(frame, candidate, height);
            var pose = candidate.ToPose3(height);
            var confidence = Math.Clamp((score - 0.4f) / 0.45f, 0f, 1f) *
                             Math.Clamp(LastDistinctness / ReliableDistinctness, 0f, 1f);
            sample = new TrackerSample(frame.Time, pose, confidence, HeightSigma, frame.SpaceEpoch, frame.CameraPose.Position);
            return true;
        }

        bool Fail(double elapsed)
        {
            if (elapsed > MemorySeconds) _tracking = false;
            return false;
        }

        void Remember(CameraFrame frame, PlanarPose pose, bool wasTracking, float elapsed)
        {
            if (wasTracking)
            {
                _velocity = Vector2.Lerp(_velocity, (pose.Position - _pose.Position) / elapsed, 0.7f);
                _yawRate += (Angles.Delta(_pose.Yaw, pose.Yaw) / elapsed - _yawRate) * 0.7f;
            }
            else
            {
                _velocity = Vector2.Zero;
                _yawRate = 0f;
            }
            _pose = new PlanarPose(pose.Position, Angles.Wrap(pose.Yaw));
            _lastTime = frame.Time;
            _lastEpoch = frame.SpaceEpoch;
            _tracking = true;
        }

        float Score(CameraFrame frame, GrayImage image, float scale, SampleSet samples, PlanarPose pose, float height)
        {
            var projector = new FloorProjector(frame.CameraPose, frame.Camera, image, scale, pose, height);
            if (!projector.SampleAll(samples.Points, samples.Buffer) || !samples.Normalize(samples.Buffer)) return -1f;
            return samples.Correlation(samples.Buffer);
        }

        bool SearchLocal(CameraFrame frame, PlanarPose predicted, out PlanarPose best)
        {
            best = predicted;
            var bestScore = -1f;
            Scan(frame, _half, 0.5f, _coarse, predicted, 4, 0.02f, 2, 7f * Angles.Deg2Rad, ref best, ref bestScore);
            if (bestScore < 0.25f) return false;
            Scan(frame, _half, 0.5f, _coarse, best, 1, 0.01f, 1, 3f * Angles.Deg2Rad, ref best, ref bestScore);
            return bestScore > 0.35f;
        }

        float Distinctness(CameraFrame frame, PlanarPose pose, float height)
        {
            var reference = Score(frame, _half, 0.5f, _coarse, pose, height);
            var rival = -1f;
            for (var i = 0; i < 8; i++)
            {
                var angle = i * MathF.PI / 4f;
                var shift = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * DistinctShift;
                rival = MathF.Max(rival, Score(frame, _half, 0.5f, _coarse, new PlanarPose(pose.TransformPoint(shift), pose.Yaw), height));
            }
            for (var turn = -1; turn <= 1; turn += 2)
                rival = MathF.Max(rival, Score(frame, _half, 0.5f, _coarse, new PlanarPose(pose.Position, pose.Yaw + turn * DistinctTurn), height));
            return reference - rival;
        }

        void Scan(CameraFrame frame, GrayImage image, float scale, SampleSet samples, PlanarPose center, int steps, float step,
            int yawSteps, float yawStep, ref PlanarPose best, ref float bestScore)
        {
            for (var turn = -yawSteps; turn <= yawSteps; turn++)
            {
                for (var y = -steps; y <= steps; y++)
                {
                    for (var x = -steps; x <= steps; x++)
                    {
                        var pose = new PlanarPose(center.Position + new Vector2(x, y) * step, center.Yaw + turn * yawStep);
                        var score = Score(frame, image, scale, samples, pose, _height);
                        if (score <= bestScore) continue;
                        bestScore = score;
                        best = pose;
                    }
                }
            }
        }

        bool SearchNearLast(CameraFrame frame, double elapsed, out PlanarPose best)
        {
            best = _pose;
            if (elapsed <= 0 || elapsed > RecallSeconds || frame.SpaceEpoch != _lastEpoch) return false;
            var bestScore = -1f;
            Scan(frame, _half, 0.5f, _coarse, _pose, 10, 0.02f, 3, 9f * Angles.Deg2Rad, ref best, ref bestScore);
            if (bestScore < 0.45f) return false;
            Scan(frame, _half, 0.5f, _coarse, best, 1, 0.01f, 1, 4f * Angles.Deg2Rad, ref best, ref bestScore);
            return bestScore > 0.6f;
        }

        bool SearchGlobal(CameraFrame frame, out PlanarPose best)
        {
            const float step = 0.028f;
            const float yawStep = 11f * Angles.Deg2Rad;
            const int yawSteps = 6;
            best = default;
            Array.Clear(_rivalScores, 0, Rivals);
            var observer = new Vector2(frame.CameraPose.Position.X, frame.CameraPose.Position.Z);
            var count = (int)(MaxReach / step);
            for (var y = -count; y <= count; y++)
            {
                for (var x = -count; x <= count; x++)
                {
                    var offset = new Vector2(x, y) * step;
                    var distance = offset.Length();
                    if (distance > MaxReach || distance < MinReach) continue;
                    var position = observer + offset;
                    if (!IsVisible(frame, position)) continue;
                    var facing = MathF.Atan2(offset.X, offset.Y);
                    for (var turn = -yawSteps; turn <= yawSteps; turn++)
                    {
                        var pose = new PlanarPose(position, facing + turn * yawStep);
                        Rank(pose, Score(frame, _eighth, 0.125f, _sparse, pose, _template.SurfaceHeight));
                    }
                }
            }
            var bestScore = -1f;
            for (var i = 0; i < Rivals; i++)
            {
                if (_rivalScores[i] < 0.3f) continue;
                var candidate = _rivals[i];
                var candidateScore = -1f;
                Scan(frame, _half, 0.5f, _coarse, _rivals[i], 3, 0.011f, 2, 5f * Angles.Deg2Rad, ref candidate, ref candidateScore);
                if (candidateScore <= bestScore) continue;
                bestScore = candidateScore;
                best = candidate;
            }
            return bestScore > 0.45f;
        }

        void Rank(PlanarPose pose, float score)
        {
            if (score <= _rivalScores[Rivals - 1]) return;
            var slot = Rivals - 1;
            for (var i = 0; i < Rivals; i++)
            {
                if (_rivalScores[i] <= 0f || Vector2.DistanceSquared(_rivals[i].Position, pose.Position) > 0.01f) continue;
                if (score <= _rivalScores[i]) return;
                slot = i;
                break;
            }
            while (slot > 0 && _rivalScores[slot - 1] < score)
            {
                _rivalScores[slot] = _rivalScores[slot - 1];
                _rivals[slot] = _rivals[slot - 1];
                slot--;
            }
            _rivalScores[slot] = score;
            _rivals[slot] = pose;
        }

        bool IsVisible(CameraFrame frame, Vector2 position)
        {
            var local = frame.CameraPose.Inverse().TransformPoint(new Vector3(position.X, _template.SurfaceHeight, position.Y));
            return frame.Camera.TryProject(local, out var pixel) && frame.Image.InBounds(pixel.X, pixel.Y, 8f);
        }

        bool RefineFine(CameraFrame frame, ref PlanarPose pose, ref float height, out float score)
        {
            score = Score(frame, frame.Image, 1f, _fine, pose, height);
            if (score < 0f) return false;
            var parameters = 3;
            for (var iteration = 0; iteration < 16; iteration++)
            {
                if (!Linearize(frame, pose, height, parameters)) break;
                var improvement = 0f;
                for (var scale = 1f; scale > 0.2f && improvement <= 0f; scale *= 0.5f)
                {
                    var nextPose = new PlanarPose(
                        pose.Position + Clamp(new Vector2((float)_delta[0], (float)_delta[1]) * scale, 0.03f),
                        pose.Yaw + Math.Clamp((float)_delta[2] * scale, -0.1f, 0.1f));
                    var nextHeight = parameters == 4
                        ? Math.Clamp(height + Math.Clamp((float)_delta[3] * scale, -0.04f, 0.04f),
                            _template.SurfaceHeight - 0.05f, _template.SurfaceHeight + 0.4f)
                        : height;
                    var nextScore = Score(frame, frame.Image, 1f, _fine, nextPose, nextHeight);
                    if (nextScore <= score) continue;
                    improvement = nextScore - score;
                    pose = nextPose;
                    height = nextHeight;
                    score = nextScore;
                }
                if (improvement > 2e-5f) continue;
                if (parameters == 4) break;
                parameters = 4;
            }
            return true;
        }

        bool Linearize(CameraFrame frame, PlanarPose pose, float height, int parameters)
        {
            for (var p = 0; p < parameters; p++)
            {
                var step = p == 2 ? 0.012f : 0.0025f;
                if (Score(frame, frame.Image, 1f, _fine, Offset(pose, p, step), p == 3 ? height + step : height) < -0.99f) return false;
                Array.Copy(_fine.Buffer, _jacobian[p], _fine.Buffer.Length);
                if (Score(frame, frame.Image, 1f, _fine, Offset(pose, p, -step), p == 3 ? height - step : height) < -0.99f) return false;
                var column = _jacobian[p];
                var inverse = 0.5f / step;
                for (var i = 0; i < column.Length; i++) column[i] = (column[i] - _fine.Buffer[i]) * inverse;
            }
            Score(frame, frame.Image, 1f, _fine, pose, height);
            for (var row = 0; row < parameters; row++)
            {
                var a = _jacobian[row];
                for (var column = row; column < parameters; column++)
                {
                    var b = _jacobian[column];
                    var sum = 0f;
                    for (var i = 0; i < a.Length; i++) sum += a[i] * b[i] * _fine.Weights[i];
                    _system[row, column] = sum;
                    _system[column, row] = sum;
                }
                var rhs = 0f;
                for (var i = 0; i < a.Length; i++) rhs += a[i] * (_fine.Reference[i] - _fine.Buffer[i]) * _fine.Weights[i];
                _system[row, parameters] = rhs;
                _system[row, row] *= 1.0005;
            }
            return LinearSolver.Solve(_system, parameters, _delta);
        }

        static PlanarPose Offset(PlanarPose pose, int parameter, float step) => parameter switch
        {
            0 => new PlanarPose(pose.Position + new Vector2(step, 0f), pose.Yaw),
            1 => new PlanarPose(pose.Position + new Vector2(0f, step), pose.Yaw),
            2 => new PlanarPose(pose.Position, pose.Yaw + step),
            _ => pose
        };

        static Vector2 Clamp(Vector2 value, float limit)
        {
            var length = value.Length();
            return length > limit ? value * (limit / length) : value;
        }

        void Adapt(CameraFrame frame, PlanarPose pose, float height)
        {
            var projector = new FloorProjector(frame.CameraPose, frame.Camera, frame.Image, 1f, pose, height);
            if (!projector.SampleAll(_points, _values)) return;
            for (var i = 0; i < _adapted.Length; i++) _adapted[i] += (_values[i] - _adapted[i]) * AdaptRate;
            RefreshReferences();
        }

        void RefreshReferences()
        {
            for (var i = 0; i < _blended.Length; i++)
                _blended[i] = _template.Values[i] * (1f - AdaptWeight) + _adapted[i] * AdaptWeight;
            _fine.LoadReference(_template, _blended, 1);
            _coarse.LoadReference(_template, _blended, HeadTemplate.CoarseStride);
            _sparse.LoadReference(_template, _blended, HeadTemplate.CoarseStride * 2);
        }
    }
}
