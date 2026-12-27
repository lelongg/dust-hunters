using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DustHunters.Core.ControllerTracking;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;
using UnityEngine;

namespace DustHunters.Runtime
{
    public struct PointerState
    {
        public bool Active;
        public bool IsHand;
        public bool Pressed;
        public Ray Ray;
        public Vector3 Tip;
        public Pose Grip;
    }

    public enum RoomScanStatus
    {
        Success,
        PermissionDenied,
        NoRoom,
        Unsupported,
        Failed
    }

    public readonly struct RoomScan
    {
        public readonly RoomScanStatus Status;
        public readonly RoomModel Room;
        public readonly Guid AnchorId;

        public RoomScan(RoomScanStatus status, RoomModel room = null, Guid anchorId = default)
        {
            Status = status;
            Room = room;
            AnchorId = anchorId;
        }
    }

    public abstract class XrPlatform : MonoBehaviour
    {
        public const int HandCount = 2;

        static readonly List<(int Priority, Func<bool> Supported, Func<GameObject, XrPlatform> Create)> Candidates =
            new List<(int, Func<bool>, Func<GameObject, XrPlatform>)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCandidates() => Candidates.Clear();

        public static void Register<T>(int priority, Func<bool> supported) where T : XrPlatform =>
            Candidates.Add((priority, supported, host => host.AddComponent<T>()));

        public static XrPlatform Create()
        {
            Candidates.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            foreach (var candidate in Candidates)
                if (candidate.Supported())
                    return candidate.Create(new GameObject("XR Platform"));
            return null;
        }

        public abstract Camera Head { get; }
        public abstract bool IsSimulated { get; }
        public abstract Pose RoomPose { get; }
        public abstract bool RoomLocalized { get; }
        public abstract int SpaceEpoch { get; }
        public abstract bool CameraSupported { get; }
        public abstract bool CameraGranted { get; }
        public abstract bool SceneGranted { get; }
        public virtual string CameraError => null;

        public FrameTrackerWorker CameraSink { get; set; }
        public ControllerTracker ControllerSink { get; set; }
        public int ControllerHand { get; set; } = -1;
        public virtual IVacuumTracker SimulatedTracker => null;

        public abstract PointerState ReadPointer(int hand);
        public abstract SafetyInputs ReadSafety();
        public abstract void RequestPermissions();
        public abstract Task<RoomScan> ScanRoom(bool allowSpaceSetup);
        public abstract Task<Guid> AnchorManualRoom(Pose worldFloor);
        public abstract Task<bool> Localize(RoomSource source, Guid anchorId);
        public abstract Task Forget(RoomSource source, Guid anchorId);

        public virtual void Haptic(int hand, float amplitude, float seconds)
        {
        }

        public virtual void OnRoomActivated(FloorGrid grid, VacuumProfile vacuum)
        {
        }
    }
}
