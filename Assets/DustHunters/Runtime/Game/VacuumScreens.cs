using System;
using System.Collections.Generic;
using System.IO;
using DustHunters.Core.Geometry;
using DustHunters.Core.Localization;
using DustHunters.Core.MarkerlessTracking;
using DustHunters.Core.VacuumCalibration;
using DustHunters.Core.VacuumTracking;
using DustHunters.Runtime.UserInterface;
using UnityEngine;
using UnityEngine.UI;
using Num = System.Numerics;

namespace DustHunters.Runtime.Game
{
    public sealed class VacuumScreen : GameScreen
    {
        public override void Enter()
        {
            Panel.Title(T("vacuum.title"));
            var vacuum = Game.Session.Vacuum;
            if (vacuum.Calibrated)
            {
                Panel.Label(T("vacuum.current", T("vacuum.method." + vacuum.Method), Centimeters(vacuum.Width), Centimeters(vacuum.Length)), 28, Theme.Muted);
                Panel.Button(T("vacuum.test"), () => Game.Show(new DiagnosticsScreen()), ButtonStyle.Primary);
            }
            if (Game.ActiveRoom == null)
            {
                Panel.Label(T("home.need_room"), 28, Theme.Amber);
                Panel.Button(T("home.room"), () => Game.Show(new RoomScreen()), ButtonStyle.Primary);
                Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
                return;
            }
            var camera = Game.Platform.CameraSupported && Game.Platform.CameraGranted;
            Panel.Label(camera ? T("vacuum.body") : T("vacuum.camera_missing"), 28, camera ? Theme.Text : Theme.Amber);
            Panel.Button(T("vacuum.markerless"), () => Begin(TrackingMethod.Markerless), ButtonStyle.Primary).Interactable = camera;
            Panel.Button(T("vacuum.marker"), () => Begin(TrackingMethod.Marker)).Interactable = camera;
            Panel.Button(T("vacuum.controller"), () => Begin(TrackingMethod.Controller));
            if (!camera && Game.Platform.CameraSupported) Panel.Button(T("permissions.ask"), Game.Platform.RequestPermissions);
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
        }

        void Begin(TrackingMethod method)
        {
            var profile = VacuumProfile.Uncalibrated(method);
            Game.Show(method == TrackingMethod.Controller ? (GameScreen)new ControllerPickScreen(profile) : new CornersScreen(profile));
        }

        public static string Centimeters(float meters) => (meters * 100f).ToString("0.#", Texts.Culture);
    }

    public sealed class ControllerPickScreen : GameScreen
    {
        const float RequiredTravel = 0.6f;

        readonly VacuumProfile _profile;
        readonly Vector3[] _last = new Vector3[XrPlatform.HandCount];
        readonly float[] _travel = new float[XrPlatform.HandCount];
        readonly bool[] _seen = new bool[XrPlatform.HandCount];
        Image _bar;

        public ControllerPickScreen(VacuumProfile profile) => _profile = profile;

        public override void Enter()
        {
            Panel.Title(T("vacuum.title"));
            Panel.Label(T("vacuum.which_controller"));
            _bar = Panel.Bar(Theme.Cyan);
            Panel.Button(T("common.cancel"), () => Game.Show(new VacuumScreen()));
        }

        public override void Tick()
        {
            for (var hand = 0; hand < XrPlatform.HandCount; hand++)
            {
                var pointer = Game.Platform.ReadPointer(hand);
                if (!pointer.Active || pointer.IsHand)
                {
                    _seen[hand] = false;
                    continue;
                }
                var step = _seen[hand] ? Vector3.Distance(pointer.Grip.position, _last[hand]) : 0f;
                _seen[hand] = true;
                _last[hand] = pointer.Grip.position;
                if (Game.RoomRoot.InverseTransformPoint(pointer.Grip.position).y < 0.45f) _travel[hand] += step;
            }
            var picked = _travel[1] > _travel[0] ? 1 : 0;
            _bar.fillAmount = _travel[picked] / RequiredTravel;
            if (_travel[picked] < RequiredTravel || _travel[1 - picked] > RequiredTravel * 0.5f) return;
            Game.Platform.ControllerHand = picked;
            _profile.MarkerId = picked;
            Game.Audio.Play("locked");
            Game.Show(new CornersScreen(_profile));
        }
    }

    public sealed class CornersScreen : GameScreen
    {
        readonly VacuumProfile _profile;
        readonly List<Num.Vector2> _corners = new List<Num.Vector2>();

        public CornersScreen(VacuumProfile profile) => _profile = profile;

        public override void Enter()
        {
            if (_profile.Method == TrackingMethod.Controller) Game.Pointer.IgnoredHand = Game.Platform.ControllerHand;
            Refresh(null);
        }

        void Refresh(string error)
        {
            Panel.Clear();
            Panel.Title(T("vacuum.title"));
            if (error != null) Panel.Label(error, 28, Theme.Amber);
            Panel.Label(T("vacuum.corner" + _corners.Count), 34, Theme.Cyan);
            Panel.Label(T("vacuum.corner_help"), 26, Theme.Muted);
            if (_corners.Count > 0) Panel.Button(T("common.undo"), Undo);
            Panel.Button(T("common.cancel"), () => Game.Show(new VacuumScreen()));
        }

        void Undo()
        {
            _corners.RemoveAt(_corners.Count - 1);
            Refresh(null);
        }

        public override void Tick()
        {
            var pointer = Game.Pointer;
            Vector3? cursor = pointer.FloorHovered ? pointer.FloorPoint : (Vector3?)null;
            Game.Room.DrawDraft(_corners, cursor, false, null);
            if (!pointer.FloorPressed) return;
            Game.Audio.Play("point", Game.RoomRoot.TransformPoint(pointer.FloorPoint));
            _corners.Add(pointer.FloorPlanar);
            if (_corners.Count < 3)
            {
                Refresh(null);
                return;
            }
            var error = CalibrationSolver.SolveOutline(_corners[0], _corners[1], _corners[2], out var outline);
            if (error == CalibrationError.None)
            {
                Game.Show(new AdjustScreen(_profile, outline));
                return;
            }
            _corners.Clear();
            Refresh(T("vacuum.error." + error));
        }

        public override void Exit() => Game.Room.ClearDraft();
    }

    public sealed class AdjustScreen : GameScreen
    {
        const float Step = 0.005f;

        readonly VacuumProfile _profile;
        PlanarPose _pose;
        float _width;
        float _length;
        float _height;
        Text _widthLabel;
        Text _lengthLabel;
        Text _heightLabel;

        public AdjustScreen(VacuumProfile profile, HeadOutline outline, float height = 0.07f)
        {
            _profile = profile;
            _pose = outline.Pose;
            _width = outline.Width;
            _length = outline.Length;
            _height = height;
        }

        public override void Enter()
        {
            if (_profile.Method == TrackingMethod.Controller) Game.Pointer.IgnoredHand = Game.Platform.ControllerHand;
            Panel.Title(T("vacuum.title"));
            Panel.Label(T("vacuum.adjust"), 28);
            _widthLabel = Panel.Stepper("", () => Resize(-Step, 0f), () => Resize(Step, 0f));
            _lengthLabel = Panel.Stepper("", () => Resize(0f, -Step), () => Resize(0f, Step));
            Panel.Stepper(T("vacuum.adjust.forward"), () => Move(0f, -Step), () => Move(0f, Step));
            Panel.Stepper(T("vacuum.adjust.side"), () => Move(-Step, 0f), () => Move(Step, 0f));
            Panel.Stepper(T("vacuum.adjust.yaw"), () => Turn(-1f), () => Turn(1f));
            if (_profile.Method == TrackingMethod.Markerless) _heightLabel = Panel.Stepper("", () => Raise(-Step), () => Raise(Step));
            Panel.Row(
                (T("common.back"), () => Game.Show(new CornersScreen(_profile)), ButtonStyle.Normal),
                (T("common.confirm"), Confirm, ButtonStyle.Primary));
            Refresh();
        }

        void Resize(float width, float length)
        {
            _width = Mathf.Clamp(_width + width, 0.08f, 0.6f);
            _length = Mathf.Clamp(_length + length, 0.03f, 0.5f);
            Refresh();
        }

        void Move(float right, float forward)
        {
            _pose = new PlanarPose(_pose.TransformPoint(new Num.Vector2(right, forward)), _pose.Yaw);
            Refresh();
        }

        void Turn(float degrees)
        {
            _pose = new PlanarPose(_pose.Position, _pose.Yaw + degrees * Mathf.Deg2Rad);
            Refresh();
        }

        void Raise(float delta)
        {
            _height = Mathf.Clamp(_height + delta, 0.02f, 0.2f);
            Refresh();
        }

        void Refresh()
        {
            _widthLabel.text = T("vacuum.adjust.width", VacuumScreen.Centimeters(_width));
            _lengthLabel.text = T("vacuum.adjust.length", VacuumScreen.Centimeters(_length));
            if (_heightLabel) _heightLabel.text = T("vacuum.adjust.height", VacuumScreen.Centimeters(_height));
            Game.Vacuum.ShowHologram(_pose, _width, _length, true);
        }

        void Confirm() => Game.Show(new HoldScreen(_profile, new HeadOutline(_pose, _width, _length, 0f), _height));

        public override void Exit() => Game.Vacuum.HideHologram();
    }

    public sealed class HoldScreen : GameScreen
    {
        const float Timeout = 12f;

        readonly VacuumProfile _profile;
        readonly HeadOutline _outline;
        readonly float _height;
        readonly List<Pose3> _samples = new List<Pose3>();
        Text _label;
        Image _bar;
        float _started;

        public HoldScreen(VacuumProfile profile, HeadOutline outline, float height)
        {
            _profile = profile;
            _outline = outline;
            _height = height;
        }

        public override void Enter()
        {
            _started = Time.unscaledTime;
            Panel.Title(T("vacuum.title"));
            _label = Panel.Label(Instruction(0f), 30, null, TextAnchor.UpperLeft, null, 3);
            _bar = Panel.Bar(Theme.Cyan);
            Panel.Button(T("common.cancel"), () => Game.Show(new VacuumScreen()));
            if (_profile.Method == TrackingMethod.Markerless)
            {
                Game.Tracking.BeginCapture(_outline.Pose, _outline.Width, _outline.Length, _height);
                return;
            }
            Game.Tracking.Use(_profile);
        }

        string Instruction(float progress) =>
            T(_profile.Method == TrackingMethod.Marker ? "vacuum.hold_marker" : "vacuum.hold", Percent(progress));

        public override void Tick()
        {
            var elapsed = Time.unscaledTime - _started;
            var markerless = _profile.Method == TrackingMethod.Markerless;
            if (!markerless) Game.Tracking.Drain(_samples);
            var progress = markerless ? Game.Tracking.Capture.Progress : (float)_samples.Count / CalibrationSolver.RequiredSamples;
            _bar.fillAmount = progress;
            _label.text = Instruction(Mathf.Clamp01(progress));
            if (markerless && Game.Tracking.Capture.Result != null)
            {
                FinishTemplate(Game.Tracking.Capture.Result);
                return;
            }
            if (!markerless && _samples.Count >= CalibrationSolver.RequiredSamples && elapsed > 1f)
            {
                FinishTracker();
                return;
            }
            if (elapsed > Timeout) Game.Show(new CalibrationResultScreen(_profile, CalibrationError.NotEnoughSamples));
        }

        void FinishTemplate(HeadTemplate template)
        {
            _profile.Width = _outline.Width;
            _profile.Length = _outline.Length;
            _profile.Template = template;
            _profile.SetHeadToTracker(new Pose3(new Num.Vector3(0f, template.SurfaceHeight, 0f), Num.Quaternion.Identity));
            _profile.Calibrated = true;
            Game.Show(new CalibrationResultScreen(_profile, CalibrationError.None));
        }

        void FinishTracker() => Game.Show(new CalibrationResultScreen(_profile, CalibrationSolver.SolveTracker(_outline, _samples, _profile)));

        public override bool OwnsTracker => true;
    }

    public sealed class CalibrationResultScreen : GameScreen
    {
        readonly VacuumProfile _profile;
        readonly CalibrationError _error;

        public CalibrationResultScreen(VacuumProfile profile, CalibrationError error)
        {
            _profile = profile;
            _error = error;
        }

        public override void Enter()
        {
            Panel.Title(T("vacuum.title"));
            if (_error != CalibrationError.None)
            {
                Panel.Label(T("vacuum.error." + _error), 30, Theme.Amber);
                Panel.Button(T("common.retry"), () => Game.Show(new CornersScreen(VacuumProfile.Uncalibrated(_profile.Method))), ButtonStyle.Primary);
                Panel.Button(T("common.cancel"), () => Game.Show(new VacuumScreen()));
                return;
            }
            Game.SetVacuum(_profile);
            Game.Audio.Play("locked");
            if (_profile.Method == TrackingMethod.Markerless)
            {
                var trackability = _profile.Template.Trackability;
                if (trackability < HeadTemplateBuilder.MinTrackability)
                {
                    Panel.Label(T("vacuum.poor_markerless", Percent(trackability)), 30, Theme.Amber);
                    Panel.Button(T("vacuum.marker"), () => Game.Show(new CornersScreen(VacuumProfile.Uncalibrated(TrackingMethod.Marker))), ButtonStyle.Primary);
                    Panel.Button(T("vacuum.use_anyway"), Test);
                    return;
                }
                Panel.Label(T("vacuum.good_markerless", Percent(trackability)), 30, Theme.Green);
            }
            else
            {
                Panel.Label(T("vacuum.good", (_profile.ResidualMeters * 1000f).ToString("0.0", Texts.Culture)), 30, Theme.Green);
            }
            Panel.Button(T("vacuum.test"), Test, ButtonStyle.Primary);
            Panel.Button(T("results.home"), () => Game.Show(new HomeScreen()));
        }

        void Test() => Game.Show(new DiagnosticsScreen());
    }

    public sealed class DiagnosticsScreen : GameScreen
    {
        const float RefreshInterval = 0.25f;

        Text _body;
        Text _note;
        float _nextRefresh;

        public override bool NeedsTracking => true;

        public override void Enter()
        {
            Panel.Title(T("diagnostics.title"));
            _body = Panel.Label(DiagnosticsText.Compose(Game), 27, null, TextAnchor.UpperLeft, null, 8);
            Panel.Row(
                (T("diagnostics.measure"), () => Game.Session.Diagnostics.BeginMeasure(Game.Session.Head), ButtonStyle.Normal),
                (T("diagnostics.export"), Export, ButtonStyle.Normal));
            _note = Panel.Label("", 20, Theme.Muted, TextAnchor.UpperLeft, null, 2);
            if (Game.Tracking.NeedsAlignment) Panel.Button(T("align.title"), () => Game.Show(new AlignScreen(null)));
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
        }

        void Export()
        {
            try
            {
                var folder = Path.Combine(Game.DataFolder, "diagnostics");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"tracking-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
                File.WriteAllText(path, Game.Session.Diagnostics.ToCsv());
                _note.text = T("diagnostics.exported", path);
            }
            catch (IOException error)
            {
                _note.text = error.Message;
            }
        }

        public override void Tick()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            _body.text = DiagnosticsText.Compose(Game);
            if (Game.Tracking.LastError != null) _note.text = Game.Tracking.LastError;
        }
    }

    public static class DiagnosticsText
    {
        public static string Compose(GameRoot game)
        {
            var head = game.Session.Head;
            var summary = game.Session.Diagnostics.Summarize(2.0);
            return Texts.Get("diagnostics.body", Texts.Get("status." + head.Status), (int)(head.Confidence * 100f), F(head.Speed, "0.00"),
                F(head.Height * 1000f, "0"), F(head.Tilt * Mathf.Rad2Deg, "0"), F(summary.SampleRate, "0"), (int)(summary.ValidRatio * 100f),
                F(summary.Jitter * 1000f, "0.0"), F(summary.LatencyMilliseconds, "0"), F(game.Tracking.ProcessingMilliseconds, "0.0"),
                game.Session.Estimator.LossCount, F(game.Session.Diagnostics.MeasuredDistance * 100f, "0.0"));
        }

        static string F(float value, string format) => value.ToString(format, Texts.Culture);
    }
}
