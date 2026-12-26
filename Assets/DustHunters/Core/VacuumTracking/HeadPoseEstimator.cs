using System;
using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.VacuumTracking
{
    public sealed class EstimatorSettings
    {
        public float MinConfidence = 0.45f;
        public double MaxGapSeconds = 0.2;
        public float MaxSpeed = 3f;
        public float MaxTurnRate = 14f;
        public float LiftHeight = 0.045f;
        public float LandHeight = 0.025f;
        public float LiftSigmas = 2.5f;
        public float MaxTilt = 25f * Angles.Deg2Rad;
        public int SamplesToAcquire = 3;
        public int RejectionsToRestart = 3;
        public float MinCutoffHz = 3f;
        public float SpeedCoefficient = 25f;
    }

    public sealed class HeadPoseEstimator
    {
        readonly EstimatorSettings _settings;
        VacuumProfile _profile;
        HeadState _state;
        PlanarPose _filtered;
        PlanarPose _lastRaw;
        double _lastTime = double.NegativeInfinity;
        int _epoch;
        int _stroke;
        int _acquired;
        int _rejected;
        bool _lifted;

        public HeadPoseEstimator(VacuumProfile profile, EstimatorSettings settings = null)
        {
            _profile = profile;
            _settings = settings ?? new EstimatorSettings();
        }

        public HeadState State => _state;
        public int LossCount { get; private set; }
        public int RejectedSamples { get; private set; }

        public void SetProfile(VacuumProfile profile)
        {
            _profile = profile;
            Reset();
        }

        public void Reset()
        {
            if (_acquired > 0) LossCount++;
            _acquired = 0;
            _rejected = 0;
            _stroke++;
            _lastTime = double.NegativeInfinity;
            _state = _state.WithStatus(TrackingStatus.Lost, _stroke);
        }

        public HeadState Tick(double now)
        {
            if (_acquired > 0 && now - _lastTime > _settings.MaxGapSeconds) Reset();
            return _state;
        }

        public HeadState Submit(in TrackerSample sample)
        {
            if (sample.Time <= _lastTime) return _state;
            if (_acquired > 0 && (sample.SpaceEpoch != _epoch || sample.Time - _lastTime > _settings.MaxGapSeconds))
                Reset();
            _epoch = sample.SpaceEpoch;
            if (sample.Confidence < _settings.MinConfidence)
                return Suspend(sample.Confidence);

            var head = sample.Pose * _profile.TrackerToHead;
            var tilt = MathF.Acos(Math.Clamp(head.Up.Y, -1f, 1f));
            var raw = SolvePlanar(sample, head);
            var speed = 0f;
            if (_acquired > 0)
            {
                var dt = (float)(sample.Time - _lastTime);
                speed = Vector2.Distance(raw.Position, _lastRaw.Position) / dt;
                var turnRate = MathF.Abs(Angles.Delta(_lastRaw.Yaw, raw.Yaw)) / dt;
                if (speed > _settings.MaxSpeed || turnRate > _settings.MaxTurnRate)
                {
                    RejectedSamples++;
                    if (++_rejected < _settings.RejectionsToRestart) return _state;
                    Reset();
                    speed = 0f;
                }
            }
            _rejected = 0;
            _filtered = _acquired == 0 ? raw : Filter(raw, speed, (float)(sample.Time - _lastTime));
            _lastRaw = raw;
            _lastTime = sample.Time;
            _acquired++;

            UpdateLift(head.Position.Y, tilt, sample.PositionSigma);
            var status = _acquired < _settings.SamplesToAcquire ? TrackingStatus.Unreliable
                : _lifted ? TrackingStatus.Lifted
                : TrackingStatus.Tracking;
            _state = new HeadState(sample.Time, _filtered, head.Position.Y, tilt, speed, sample.Confidence, status, _stroke);
            return _state;
        }

        HeadState Suspend(float confidence)
        {
            if (_acquired > 0)
            {
                _acquired = 0;
                _stroke++;
            }
            _state = new HeadState(_state.Time, _state.Pose, _state.Height, _state.Tilt, 0f, confidence,
                TrackingStatus.Unreliable, _stroke);
            return _state;
        }

        PlanarPose SolvePlanar(in TrackerSample sample, Pose3 head)
        {
            var free = PlanarPose.FromPose3(head);
            if (!sample.HasObserver) return free;
            var ray = sample.Pose.Position - sample.Observer;
            if (ray.Y > -0.05f * ray.Length()) return free;
            var t = (_profile.TrackerHeight - sample.Observer.Y) / ray.Y;
            if (t < 0.5f || t > 1.5f) return free;
            var tracker = sample.Observer + ray * t;
            var offset = _profile.HeadToTracker.Position;
            var origin = new PlanarPose(Vector2.Zero, free.Yaw).TransformPoint(new Vector2(offset.X, offset.Z));
            return new PlanarPose(new Vector2(tracker.X, tracker.Z) - origin, free.Yaw);
        }

        PlanarPose Filter(PlanarPose raw, float speed, float dt)
        {
            var cutoff = _settings.MinCutoffHz + _settings.SpeedCoefficient * speed;
            var tau = 1f / (2f * MathF.PI * cutoff);
            return PlanarPose.Lerp(_filtered, raw, dt / (dt + tau));
        }

        void UpdateLift(float height, float tilt, float sigma)
        {
            var margin = sigma * _settings.LiftSigmas;
            var tooTilted = tilt > _settings.MaxTilt;
            if (_lifted)
            {
                if (height >= _settings.LandHeight + margin || tooTilted) return;
                _lifted = false;
                _stroke++;
            }
            else if (height > _settings.LiftHeight + margin || tooTilted)
            {
                _lifted = true;
                _stroke++;
            }
        }
    }
}
