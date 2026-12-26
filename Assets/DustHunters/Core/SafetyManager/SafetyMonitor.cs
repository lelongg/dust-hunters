using System.Numerics;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.SafetyManager
{
    public enum PauseReason : byte
    {
        None = 0,
        Player = 1,
        HeadsetRemoved = 2,
        FocusLost = 3,
        SpatialTrackingLost = 4,
        NearHazard = 5,
        LeftRoom = 6
    }

    public enum SafetyWarning : byte
    {
        None = 0,
        TooFast = 1,
        HazardAhead = 2
    }

    public struct SafetyInputs
    {
        public bool HeadsetMounted;
        public bool HasFocus;
        public bool SpatialTracking;
        public Vector2 Player;
        public float PlayerSpeed;
    }

    public sealed class SafetyMonitor
    {
        public const float HazardStop = 0.35f;
        public const float HazardWarn = 0.8f;
        public const float FastVacuum = 1.3f;
        public const float FastPlayer = 1.6f;
        const double FastHold = 0.6;
        const double SpatialGrace = 0.4;
        const float RoomTolerance = 1.2f;

        double _fastSince = double.PositiveInfinity;
        double _spatialLostSince = double.PositiveInfinity;

        public PauseReason Reason { get; private set; }
        public SafetyWarning Warning { get; private set; }

        public void Reset()
        {
            _fastSince = double.PositiveInfinity;
            _spatialLostSince = double.PositiveInfinity;
            Reason = PauseReason.None;
            Warning = SafetyWarning.None;
        }

        public PauseReason Evaluate(double time, in SafetyInputs inputs, RoomModel room, in HeadState head)
        {
            _spatialLostSince = inputs.SpatialTracking ? double.PositiveInfinity : System.Math.Min(_spatialLostSince, time);
            var hazard = room.DistanceToHazard(inputs.Player);
            var fast = head.CanClean && head.Speed > FastVacuum || inputs.PlayerSpeed > FastPlayer;
            _fastSince = fast ? System.Math.Min(_fastSince, time) : double.PositiveInfinity;

            Warning = hazard < HazardWarn ? SafetyWarning.HazardAhead
                : time - _fastSince > FastHold ? SafetyWarning.TooFast
                : SafetyWarning.None;

            Reason = !inputs.HeadsetMounted ? PauseReason.HeadsetRemoved
                : !inputs.HasFocus ? PauseReason.FocusLost
                : time - _spatialLostSince > SpatialGrace ? PauseReason.SpatialTrackingLost
                : hazard < HazardStop ? PauseReason.NearHazard
                : Geometry.Polygons.DistanceTo(room.Outline, inputs.Player) > RoomTolerance ? PauseReason.LeftRoom
                : PauseReason.None;
            return Reason;
        }
    }
}
