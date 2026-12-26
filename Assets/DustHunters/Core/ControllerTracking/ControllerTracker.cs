using System.Collections.Generic;
using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.ControllerTracking
{
    public readonly struct ControllerReading
    {
        public readonly double Time;
        public readonly Pose3 Pose;
        public readonly bool Connected;
        public readonly bool OrientationTracked;
        public readonly bool PositionTracked;
        public readonly int SpaceEpoch;

        public ControllerReading(double time, Pose3 pose, bool connected, bool orientationTracked, bool positionTracked, int spaceEpoch)
        {
            Time = time;
            Pose = pose;
            Connected = connected;
            OrientationTracked = orientationTracked;
            PositionTracked = positionTracked;
            SpaceEpoch = spaceEpoch;
        }
    }

    public sealed class ControllerTracker : IVacuumTracker
    {
        const float TrackedConfidence = 0.95f;
        const float InertialConfidence = 0.2f;
        const float PositionSigma = 0.004f;
        const double RecoverySeconds = 0.15;

        readonly Queue<TrackerSample> _samples = new Queue<TrackerSample>();
        double _untrackedUntil = double.NegativeInfinity;

        public TrackingMethod Method => TrackingMethod.Controller;
        public bool IsAvailable { get; private set; }

        public void SetProfile(VacuumProfile profile) => _samples.Clear();

        public void Push(in ControllerReading reading)
        {
            IsAvailable = reading.Connected;
            if (!reading.Connected) return;
            var optical = reading.PositionTracked && reading.OrientationTracked;
            if (!optical) _untrackedUntil = reading.Time + RecoverySeconds;
            var confidence = optical && reading.Time > _untrackedUntil ? TrackedConfidence : InertialConfidence;
            if (_samples.Count > 16) _samples.Dequeue();
            _samples.Enqueue(new TrackerSample(reading.Time, reading.Pose, confidence, PositionSigma, reading.SpaceEpoch));
        }

        public bool TryDequeue(out TrackerSample sample)
        {
            if (_samples.Count == 0)
            {
                sample = default;
                return false;
            }
            sample = _samples.Dequeue();
            return true;
        }
    }
}
