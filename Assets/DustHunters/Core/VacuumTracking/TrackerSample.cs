using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.VacuumTracking
{
    public enum TrackingMethod : byte
    {
        Marker = 0,
        Controller = 1,
        Markerless = 2,
        Simulated = 3
    }

    public readonly struct TrackerSample
    {
        public readonly double Time;
        public readonly Pose3 Pose;
        public readonly float Confidence;
        public readonly float PositionSigma;
        public readonly bool HasObserver;
        public readonly Vector3 Observer;
        public readonly int SpaceEpoch;

        public TrackerSample(double time, Pose3 pose, float confidence, float positionSigma, int spaceEpoch)
        {
            Time = time;
            Pose = pose;
            Confidence = confidence;
            PositionSigma = positionSigma;
            SpaceEpoch = spaceEpoch;
            HasObserver = false;
            Observer = Vector3.Zero;
        }

        public TrackerSample(double time, Pose3 pose, float confidence, float positionSigma, int spaceEpoch, Vector3 observer)
            : this(time, pose, confidence, positionSigma, spaceEpoch)
        {
            HasObserver = true;
            Observer = observer;
        }
    }

    public interface IVacuumTracker
    {
        TrackingMethod Method { get; }
        bool IsAvailable { get; }
        void SetProfile(VacuumProfile profile);
        bool TryDequeue(out TrackerSample sample);
    }
}
