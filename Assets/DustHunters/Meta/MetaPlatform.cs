using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DustHunters.Core.ControllerTracking;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.SpatialMapping;
using DustHunters.Runtime;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace DustHunters.Meta
{
    public sealed class MetaPlatform : XrPlatform
    {
        const float PreferredFrequency = 90f;
        const float AnchorRefreshSeconds = 0.1f;
        const float AnchorJump = 0.05f;
        const float SpeedSmoothing = 0.3f;

        readonly float[] _hapticUntil = new float[HandCount];
        OVRManager _manager;
        OVRCameraRig _rig;
        Camera _head;
        MRUK _mruk;
        HeadsetCamera _camera;
        HandInput _hands;
        OVRAnchor _anchor;
        OVRLocatable _locatable;
        bool _sceneAnchor;
        bool _hasAnchor;
        bool _localized;
        Pose _roomPose = Pose.identity;
        float _nextAnchorRefresh;
        int _epoch;
        Vector3 _lastHead;
        float _speed;
        bool _simultaneous;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterPlatform() => Register<MetaPlatform>(10, () => OVRManager.isHmdPresent || Application.platform == RuntimePlatform.Android);

        public override Camera Head => _head;
        public override bool IsSimulated => false;
        public override Pose RoomPose => _roomPose;
        public override bool RoomLocalized => _localized;
        public override int SpaceEpoch => _epoch;
        public override bool CameraSupported => HeadsetCamera.IsSupported;
        public override bool CameraGranted => OVRPermissionsRequester.IsPermissionGranted(OVRPermissionsRequester.Permission.PassthroughCameraAccess);
        public override bool SceneGranted => OVRPermissionsRequester.IsPermissionGranted(OVRPermissionsRequester.Permission.Scene);
        public override string CameraError => _camera.Error;

        void Awake()
        {
            var host = new GameObject("Rig");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            _manager = host.AddComponent<OVRManager>();
            _manager.isInsightPassthroughEnabled = true;
            _manager.trackingOriginType = OVRManager.TrackingOrigin.Stage;
            _rig = host.AddComponent<OVRCameraRig>();
            var passthrough = host.AddComponent<OVRPassthroughLayer>();
            host.SetActive(true);

            _head = _rig.centerEyeAnchor.GetComponent<Camera>();
            _head.clearFlags = CameraClearFlags.SolidColor;
            _head.backgroundColor = Color.clear;
            _head.nearClipPlane = 0.08f;
            _head.farClipPlane = 30f;
            if (!_head.GetComponent<AudioListener>()) _head.gameObject.AddComponent<AudioListener>();

            var kit = new GameObject("Room Scanner");
            kit.SetActive(false);
            kit.transform.SetParent(transform, false);
            _mruk = kit.AddComponent<MRUK>();
            _mruk.EnableWorldLock = false;
            _mruk.SceneSettings = new MRUK.MRUKSettings { DataSource = MRUK.SceneDataSource.Device, LoadSceneOnStartup = false };
            kit.SetActive(true);

            _camera = new GameObject("Headset Camera").AddComponent<HeadsetCamera>();
            _camera.transform.SetParent(transform, false);
            _camera.Platform = this;
            _hands = new HandInput(_rig);
        }

        void Start()
        {
            OVRManager.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.High;
            OVRManager.useDynamicFoveatedRendering = true;
            OVRManager.suggestedCpuPerfLevel = OVRManager.ProcessorPerformanceLevel.SustainedHigh;
            OVRManager.suggestedGpuPerfLevel = OVRManager.ProcessorPerformanceLevel.SustainedHigh;
            if (Array.IndexOf(OVRManager.display.displayFrequenciesAvailable, PreferredFrequency) >= 0)
                OVRManager.display.displayFrequency = PreferredFrequency;
        }

        void Update()
        {
            if (_hasAnchor && Time.unscaledTime >= _nextAnchorRefresh)
            {
                _nextAnchorRefresh = Time.unscaledTime + AnchorRefreshSeconds;
                RefreshRoomPose();
            }
            var head = _head.transform.position;
            var step = Vector3.ProjectOnPlane(head - _lastHead, Vector3.up).magnitude / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            _lastHead = head;
            _speed = Mathf.Lerp(_speed, step, 1f - Mathf.Exp(-Time.unscaledDeltaTime / SpeedSmoothing));

            UseSimultaneousInput(ControllerSink != null);
            if (ControllerSink != null) PushController();
            for (var hand = 0; hand < HandCount; hand++)
            {
                if (_hapticUntil[hand] <= 0f || Time.unscaledTime < _hapticUntil[hand]) continue;
                _hapticUntil[hand] = 0f;
                OVRInput.SetControllerVibration(0f, 0f, HandInput.ControllerOf(hand));
            }
        }

        void UseSimultaneousInput(bool active)
        {
            if (_simultaneous == active) return;
            _simultaneous = active;
            if (active) OVRInput.EnableSimultaneousHandsAndControllers();
            else OVRInput.DisableSimultaneousHandsAndControllers();
        }

        void PushController()
        {
            var controller = HandInput.ControllerOf(ControllerHand);
            var connected = _hands.TryGetController(ControllerHand, out var world);
            var local = _roomPose.Inverse().Multiply(world);
            ControllerSink.Push(new ControllerReading(Time.realtimeSinceStartupAsDouble, local.ToCore(), connected && _localized,
                OVRInput.GetControllerOrientationTracked(controller), OVRInput.GetControllerPositionTracked(controller), _epoch));
        }

        void RefreshRoomPose()
        {
            if (!TryReadAnchor(out var pose))
            {
                _localized = false;
                return;
            }
            if (_localized && Vector3.Distance(pose.position, _roomPose.position) > AnchorJump) _epoch++;
            _roomPose = pose;
            _localized = true;
        }

        bool TryReadAnchor(out Pose pose)
        {
            pose = Pose.identity;
            OVRLocatable.TrackingSpacePose tracked;
            var found = _sceneAnchor ? _locatable.TryGetSceneAnchorPose(out tracked) : _locatable.TryGetSpatialAnchorPose(out tracked);
            if (!found) return false;
            var position = tracked.ComputeWorldPosition(_rig.trackingSpace);
            var rotation = tracked.ComputeWorldRotation(_rig.trackingSpace);
            if (!position.HasValue || !rotation.HasValue) return false;
            pose = Level(position.Value, rotation.Value);
            return true;
        }

        static Pose Level(Vector3 position, Quaternion rotation)
        {
            var axis = Vector3.ProjectOnPlane(rotation * Vector3.up, Vector3.up);
            if (axis.sqrMagnitude < 0.25f) axis = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            return new Pose(position, Quaternion.LookRotation(axis.normalized, Vector3.up));
        }

        async Task<bool> Bind(OVRAnchor anchor, bool sceneAnchor, double timeout)
        {
            if (!anchor.TryGetComponent<OVRLocatable>(out var locatable)) return false;
            if (!locatable.IsEnabled && !await locatable.SetEnabledAsync(true, timeout)) return false;
            _anchor = anchor;
            _locatable = locatable;
            _sceneAnchor = sceneAnchor;
            _hasAnchor = true;
            _localized = false;
            _epoch++;
            for (var attempt = 0; attempt < 20 && !_localized; attempt++)
            {
                RefreshRoomPose();
                if (!_localized) await Task.Delay(100);
            }
            return _localized;
        }

        public override PointerState ReadPointer(int hand) => _hands.Read(hand);

        public override SafetyInputs ReadSafety() => new SafetyInputs
        {
            HeadsetMounted = _manager.isUserPresent,
            HasFocus = OVRManager.hasVrFocus && OVRManager.hasInputFocus,
            SpatialTracking = OVRManager.tracker.isPositionTracked && _localized,
            Player = _roomPose.Inverse().TransformPoint(_head.transform.position).ToPlanar(),
            PlayerSpeed = _speed
        };

        public override void RequestPermissions() => OVRPermissionsRequester.Request(new[]
        {
            OVRPermissionsRequester.Permission.Scene,
            OVRPermissionsRequester.Permission.PassthroughCameraAccess
        });

        public override async Task<RoomScan> ScanRoom(bool allowSpaceSetup)
        {
            if (!SceneGranted) return new RoomScan(RoomScanStatus.PermissionDenied);
            if (allowSpaceSetup) await OVRScene.RequestSpaceSetup();
            var result = await _mruk.LoadSceneFromDevice(false);
            if (result == MRUK.LoadDeviceResult.NoScenePermission) return new RoomScan(RoomScanStatus.PermissionDenied);
            if (result == MRUK.LoadDeviceResult.NoRoomsFound) return new RoomScan(RoomScanStatus.NoRoom);
            if (result != MRUK.LoadDeviceResult.Success) return new RoomScan(RoomScanStatus.Failed);
            var room = _mruk.GetCurrentRoom();
            if (room == null || room.FloorAnchor == null) return new RoomScan(RoomScanStatus.NoRoom);
            if (!await Bind(room.FloorAnchor.Anchor, true, 10)) return new RoomScan(RoomScanStatus.Failed);
            return new RoomScan(RoomScanStatus.Success, SceneRoomReader.Read(room, _roomPose.Inverse()), _anchor.Uuid);
        }

        public override async Task<Guid> AnchorManualRoom(Pose worldFloor)
        {
            var tracking = _rig.trackingSpace;
            var local = new Pose(tracking.InverseTransformPoint(worldFloor.position), Quaternion.Inverse(tracking.rotation) * worldFloor.rotation);
            var anchor = await OVRAnchor.CreateSpatialAnchorAsync(local);
            if (anchor == OVRAnchor.Null || !await Bind(anchor, false, 10)) return Guid.Empty;
            var saved = await anchor.SaveAsync();
            return saved.Success ? anchor.Uuid : Guid.Empty;
        }

        public override async Task<bool> Localize(RoomSource source, Guid anchorId)
        {
            if (source == RoomSource.Simulated || anchorId == Guid.Empty) return false;
            if (source == RoomSource.SceneApi && !SceneGranted) return false;
            var anchors = new List<OVRAnchor>();
            var result = await OVRAnchor.FetchAnchorsAsync(anchors, new OVRAnchor.FetchOptions { SingleUuid = anchorId });
            return result.Success && anchors.Count > 0 && await Bind(anchors[0], source == RoomSource.SceneApi, 5);
        }

        public override async Task Forget(RoomSource source, Guid anchorId)
        {
            if (_hasAnchor && _anchor.Uuid == anchorId)
            {
                _hasAnchor = false;
                _localized = false;
            }
            if (source != RoomSource.Manual || anchorId == Guid.Empty) return;
            await OVRAnchor.EraseAsync(null, new[] { anchorId });
        }

        public override void Haptic(int hand, float amplitude, float seconds)
        {
            OVRInput.SetControllerVibration(0.5f, amplitude, HandInput.ControllerOf(hand));
            _hapticUntil[hand] = Time.unscaledTime + seconds;
        }
    }
}
