using System;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.VacuumTracking;
using DustHunters.Runtime;
using Meta.XR;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace DustHunters.Meta
{
    public sealed class HeadsetCamera : MonoBehaviour
    {
        const int Framerate = 30;
        const float StartTimeout = 8f;
        static readonly Vector2Int Resolution = new Vector2Int(1280, 960);

        PassthroughCameraAccess _access;
        bool _reading;
        float _startedAt;

        struct Shot
        {
            public FrameTrackerWorker Sink;
            public double Time;
            public Pose CameraInRoom;
            public CameraModel Model;
            public Vector2Int Size;
            public int Epoch;
            public bool Localized;
        }

        public MetaPlatform Platform { get; set; }
        public string Error { get; private set; }
        public static bool IsSupported { get; private set; }

        void Awake()
        {
            IsSupported = PassthroughCameraAccess.IsSupported;
            gameObject.SetActive(false);
            _access = gameObject.AddComponent<PassthroughCameraAccess>();
            _access.enabled = false;
            _access.CameraPosition = PassthroughCameraAccess.CameraPositionType.Left;
            _access.RequestedResolution = Resolution;
            _access.MaxFramerate = Framerate;
            gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            var wanted = Platform.CameraSink != null && IsSupported && Platform.CameraGranted;
            if (_access.enabled != wanted)
            {
                _access.enabled = wanted;
                _startedAt = Time.unscaledTime;
                Error = null;
            }
            if (!wanted) return;
            if (!_access.IsPlaying)
            {
                if (Time.unscaledTime - _startedAt > StartTimeout) Error = "Headset camera did not start";
                return;
            }
            Error = null;
            if (_reading || !_access.IsUpdatedThisFrame) return;
            Request();
        }

        void Request()
        {
            var pose = _access.GetCameraPose();
            var size = _access.CurrentResolution;
            var age = (DateTime.UtcNow - _access.Timestamp).TotalSeconds;
            var shot = new Shot
            {
                Sink = Platform.CameraSink,
                Time = Time.realtimeSinceStartupAsDouble - Math.Clamp(age, 0.0, 0.5),
                CameraInRoom = Platform.RoomPose.Inverse().Multiply(pose),
                Model = ReadModel(size),
                Size = size,
                Epoch = Platform.SpaceEpoch,
                Localized = Platform.RoomLocalized
            };
            _reading = true;
            AsyncGPUReadback.Request(_access.GetTexture(), 0, request => Complete(request, shot));
        }

        CameraModel ReadModel(Vector2Int size)
        {
            var identity = Pose.identity;
            return CameraModel.FromCornerRays(
                _access.ViewportPointToRay(new Vector2(0f, 0.5f), identity).direction.ToCore(),
                _access.ViewportPointToRay(new Vector2(1f, 0.5f), identity).direction.ToCore(),
                _access.ViewportPointToRay(new Vector2(0.5f, 0f), identity).direction.ToCore(),
                _access.ViewportPointToRay(new Vector2(0.5f, 1f), identity).direction.ToCore(), size.x, size.y);
        }

        void Complete(AsyncGPUReadbackRequest request, Shot shot)
        {
            _reading = false;
            if (request.hasError || !this || shot.Sink != Platform.CameraSink) return;
            NativeArray<byte> pixels = request.GetData<byte>();
            if (pixels.Length != shot.Size.x * shot.Size.y * 4) return;
            var frame = shot.Sink.BeginFrame();
            pixels.CopyTo(frame.ReserveRgba(shot.Size.x, shot.Size.y));
            frame.Camera = shot.Model;
            frame.CameraPose = shot.CameraInRoom.ToCore();
            frame.Time = shot.Time;
            frame.SpaceEpoch = shot.Epoch;
            frame.HasSpace = shot.Localized;
            shot.Sink.SubmitFrame(frame);
        }
    }
}
