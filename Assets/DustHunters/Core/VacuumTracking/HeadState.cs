using DustHunters.Core.Geometry;

namespace DustHunters.Core.VacuumTracking
{
    public enum TrackingStatus : byte
    {
        Lost = 0,
        Unreliable = 1,
        Lifted = 2,
        Tracking = 3
    }

    public readonly struct HeadState
    {
        public readonly double Time;
        public readonly PlanarPose Pose;
        public readonly float Height;
        public readonly float Tilt;
        public readonly float Speed;
        public readonly float Confidence;
        public readonly TrackingStatus Status;
        public readonly int StrokeId;

        public HeadState(double time, PlanarPose pose, float height, float tilt, float speed, float confidence,
            TrackingStatus status, int strokeId)
        {
            Time = time;
            Pose = pose;
            Height = height;
            Tilt = tilt;
            Speed = speed;
            Confidence = confidence;
            Status = status;
            StrokeId = strokeId;
        }

        public bool CanClean => Status == TrackingStatus.Tracking;

        public HeadState WithStatus(TrackingStatus status, int strokeId) =>
            new HeadState(Time, Pose, Height, Tilt, Speed, status == TrackingStatus.Lost ? 0f : Confidence, status, strokeId);
    }
}
