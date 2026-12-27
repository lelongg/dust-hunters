using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DustHunters.Core.Geometry;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.Simulation;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;
using DustHunters.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Scripting;
using Num = System.Numerics;

[assembly: AlwaysLinkAssembly]

namespace DustHunters.Simulator
{
    public sealed class SimulatedPlatform : XrPlatform
    {
        const float EyeHeight = 1.65f;
        const float WalkSpeed = 1.2f;
        const float LookSpeed = 0.14f;
        const float VacuumSpeed = 0.7f;
        const float VacuumTurn = 140f;
        const float SampleRate = 30f;

        static readonly Guid AnchorId = new Guid("5d6a2f0e-6c1c-4a51-9b1f-2b8a2f7f1c02");

        readonly VirtualVacuum _tracker = new VirtualVacuum();
        readonly Dictionary<Guid, Pose> _anchors = new Dictionary<Guid, Pose>();
        Camera _head;
        SimulatedRoomScenery _scenery;
        AutoPilot _pilot;
        FloorGrid _grid;
        VacuumProfile _profile;
        PlanarPose _vacuum = new PlanarPose(new Num.Vector2(-0.4f, -0.6f), 0f);
        Pose _roomPose = Pose.identity;
        float _yaw = 20f;
        float _pitch = 25f;
        float _lift;
        float _speed;
        double _nextSample;
        bool _automatic;
        bool _hidden;
        bool _paused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterPlatform() => Register<SimulatedPlatform>(0, () => true);

        public override Camera Head => _head;
        public override bool IsSimulated => true;
        public override Pose RoomPose => _roomPose;
        public override bool RoomLocalized => true;
        public override int SpaceEpoch => 0;
        public override bool CameraSupported => false;
        public override bool CameraGranted => false;
        public override bool SceneGranted => true;
        public override IVacuumTracker SimulatedTracker => _tracker;

        void Awake()
        {
            var host = new GameObject("Head") { tag = "MainCamera" };
            host.transform.SetParent(transform, false);
            host.transform.position = new Vector3(-1.1f, EyeHeight, -1.1f);
            _head = host.AddComponent<Camera>();
            _head.clearFlags = CameraClearFlags.SolidColor;
            _head.backgroundColor = new Color(0.55f, 0.6f, 0.65f, 1f);
            _head.nearClipPlane = 0.05f;
            _head.fieldOfView = 80f;
            host.AddComponent<AudioListener>();
            _scenery = SimulatedRoomScenery.Create(transform, SimulatedRooms.LivingRoom());
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;
            Walk(keyboard, mouse);
            if (keyboard.tabKey.wasPressedThisFrame) _automatic = !_automatic;
            if (keyboard.hKey.wasPressedThisFrame) _hidden = !_hidden;
            if (keyboard.pKey.wasPressedThisFrame) _paused = !_paused;
            _lift = Mathf.MoveTowards(_lift, keyboard.spaceKey.isPressed ? 0.12f : 0f, Time.deltaTime * 0.6f);
            Drive(keyboard);
            _scenery.PlaceVacuum(_roomPose.Multiply(_vacuum.ToPose3(_lift).ToUnity()), _profile?.Width ?? 0.28f, _profile?.Length ?? 0.12f);
            Sample();
        }

        void Walk(Keyboard keyboard, Mouse mouse)
        {
            if (mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * LookSpeed;
                _pitch = Mathf.Clamp(_pitch - delta.y * LookSpeed, -80f, 85f);
            }
            var move = new Vector3(Axis(keyboard.dKey, keyboard.aKey), 0f, Axis(keyboard.wKey, keyboard.sKey));
            _speed = move.magnitude > 0f ? WalkSpeed : 0f;
            _head.transform.position += Quaternion.Euler(0f, _yaw, 0f) * Vector3.ClampMagnitude(move, 1f) * (WalkSpeed * Time.deltaTime);
            _head.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        void Drive(Keyboard keyboard)
        {
            var speed = keyboard.leftShiftKey.isPressed ? VacuumSpeed * 2.6f : VacuumSpeed;
            if (_automatic && _pilot != null && !_pilot.Finished)
            {
                _vacuum = _pilot.Advance(speed * Time.deltaTime);
                return;
            }
            var turn = Axis(keyboard.rightArrowKey, keyboard.leftArrowKey) * VacuumTurn * Mathf.Deg2Rad * Time.deltaTime;
            var advance = Axis(keyboard.upArrowKey, keyboard.downArrowKey) * speed * Time.deltaTime;
            var turned = new PlanarPose(_vacuum.Position, _vacuum.Yaw + turn);
            _vacuum = new PlanarPose(turned.TransformPoint(new Num.Vector2(0f, advance)), turned.Yaw);
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl positive, UnityEngine.InputSystem.Controls.KeyControl negative) =>
            (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);

        void Sample()
        {
            var now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextSample || _hidden) return;
            _nextSample = Math.Max(_nextSample + 1.0 / SampleRate, now - 0.1);
            _tracker.Push(now - 0.03, _vacuum, _lift);
        }

        public override PointerState ReadPointer(int hand)
        {
            var mouse = Mouse.current;
            if (hand != 1 || mouse == null) return default;
            var ray = _head.ScreenPointToRay(mouse.position.ReadValue());
            var tip = ray.GetPoint(0.4f);
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var distance)) tip = ray.GetPoint(distance);
            return new PointerState { Active = true, Pressed = mouse.leftButton.isPressed, Ray = ray, Tip = tip, Grip = new Pose(tip, Quaternion.identity) };
        }

        public override SafetyInputs ReadSafety() => new SafetyInputs
        {
            HeadsetMounted = !_paused,
            HasFocus = true,
            SpatialTracking = true,
            Player = _roomPose.Inverse().TransformPoint(_head.transform.position).ToPlanar(),
            PlayerSpeed = _speed
        };

        public override void RequestPermissions()
        {
        }

        public override Task<RoomScan> ScanRoom(bool allowSpaceSetup)
        {
            _roomPose = Pose.identity;
            var room = SimulatedRooms.LivingRoom();
            foreach (var zone in room.Zones) zone.UserDefined = zone.Kind == ZoneKind.Stairs;
            return Task.FromResult(new RoomScan(RoomScanStatus.Success, room, AnchorId));
        }

        public override Task<Guid> AnchorManualRoom(Pose worldFloor)
        {
            var id = Guid.NewGuid();
            _anchors[id] = _roomPose = worldFloor;
            return Task.FromResult(id);
        }

        public override Task<bool> Localize(RoomSource source, Guid anchorId)
        {
            if (anchorId == AnchorId)
            {
                _roomPose = Pose.identity;
                return Task.FromResult(true);
            }
            if (!_anchors.TryGetValue(anchorId, out var pose)) return Task.FromResult(false);
            _roomPose = pose;
            return Task.FromResult(true);
        }

        public override Task Forget(RoomSource source, Guid anchorId)
        {
            _anchors.Remove(anchorId);
            return Task.CompletedTask;
        }

        public override void OnRoomActivated(FloorGrid grid, VacuumProfile vacuum)
        {
            _grid = grid;
            _profile = vacuum;
            _pilot = new AutoPilot(_grid, vacuum.Width, vacuum.Length);
            _automatic = false;
        }

        void OnGUI() => GUI.Label(new Rect(12, 10, 900, 60),
            "ZQSD / WASD: walk   right mouse: look   left mouse: point   arrows: vacuum   Tab: autopilot " + (_automatic ? "ON" : "off") +
            "   Shift: fast\nSpace: lift head   H: hide tracker " + (_hidden ? "ON" : "off") + "   P: headset off " + (_paused ? "ON" : "off"));
    }
}
