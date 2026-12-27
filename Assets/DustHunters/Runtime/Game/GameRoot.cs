using System;
using System.IO;
using System.Threading.Tasks;
using DustHunters.Core.Geometry;
using DustHunters.Core.Localization;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Core.RoomPersistence;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.SaveSystem;
using DustHunters.Core.Session;
using DustHunters.Core.VacuumTracking;
using DustHunters.Runtime.Audio;
using DustHunters.Runtime.Rendering;
using DustHunters.Runtime.UserInterface;
using UnityEngine;

namespace DustHunters.Runtime.Game
{
    public sealed class GameRoot : MonoBehaviour
    {
        const float PanelDistance = 0.95f;
        const float PanelFollowAngle = 48f;

        SaveStore _store;
        GameScreen _screen;
        Transform _roomRoot;
        Material _lines;
        Vector3 _panelTarget;
        bool _panelMoving;

        public XrPlatform Platform { get; private set; }
        public GameRepository Repository { get; private set; }
        public RoomLibrary Library { get; private set; }
        public GameSettings Settings { get; private set; }
        public PlayerProfile Player { get; private set; }
        public GameSession Session { get; private set; }
        public TrackingService Tracking { get; private set; }
        public AudioDirector Audio { get; private set; }
        public Panel Panel { get; private set; }
        public PointerSystem Pointer { get; private set; }
        public FloorView Floor { get; private set; }
        public ContaminationView Contaminations { get; private set; }
        public CreatureView Creatures { get; private set; }
        public VacuumView Vacuum { get; private set; }
        public RoomView Room { get; private set; }
        public Transform RoomRoot => _roomRoot;
        public Material LineMaterial => _lines;
        public SavedRoom ActiveRoom { get; private set; }
        public bool HasVacuum => Session.Vacuum.Calibrated;
        public string DataFolder => _store.Root;

        public static double Now => Time.realtimeSinceStartupAsDouble;
        public static uint Minute => (uint)(DateTime.UtcNow - new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMinutes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var platform = XrPlatform.Create();
            if (!platform)
            {
                Debug.LogError("No XR platform is available");
                return;
            }
            var game = new GameObject("Dust Hunters").AddComponent<GameRoot>();
            game.Initialize(platform);
        }

        void Initialize(XrPlatform platform)
        {
            Platform = platform;
            _store = new SaveStore(Path.Combine(Application.persistentDataPath, "save"));
            Repository = new GameRepository(_store);
            LoadProfile();
            var vacuum = Repository.LoadVacuum() ?? VacuumProfile.Uncalibrated(TrackingMethod.Markerless);
            if (platform.SimulatedTracker != null)
            {
                vacuum = VacuumProfile.Uncalibrated(TrackingMethod.Simulated);
                vacuum.Calibrated = true;
            }
            Session = new GameSession(vacuum);
            Library = new RoomLibrary(new RoomRepository(_store), platform);
            Tracking = new TrackingService(platform);

            _roomRoot = new GameObject("Room Space").transform;
            _lines = Materials.Create("Line");
            Floor = FloorView.Create(_roomRoot);
            Contaminations = ContaminationView.Create(_roomRoot);
            Creatures = CreatureView.Create(_roomRoot);
            Vacuum = VacuumView.Create(_roomRoot, _lines);
            Room = RoomView.Create(_roomRoot, _lines);
            Audio = AudioDirector.Create();
            Pointer = PointerSystem.Create(platform, _roomRoot);
            Panel = CreatePanel("Main Panel", 760f);
            ApplySettings();
            Show(Settings.Introduced ? new LoadingScreen() : (GameScreen)new WelcomeScreen());
        }

        void LoadProfile()
        {
            Settings = Repository.LoadSettings();
            if (string.IsNullOrEmpty(Settings.Language))
                Settings.Language = Application.systemLanguage == SystemLanguage.French ? Texts.French : Texts.English;
            Texts.Language = Settings.Language;
            Player = Repository.LoadPlayer() ?? new PlayerProfile();
        }

        public Panel CreatePanel(string panelName, float width)
        {
            var panel = Panel.Create(transform, panelName, width);
            panel.ButtonHovered += _ => Audio.Play("hover", null, 0.5f);
            panel.ButtonPressed += _ => Audio.Play("press", null, 0.7f);
            Pointer.Add(panel);
            return panel;
        }

        public void ApplySettings()
        {
            Texts.Language = Settings.Language;
            Audio.EffectsVolume = Settings.EffectsVolume;
            Audio.MusicVolume = Settings.MusicVolume;
            Contaminations.ReducedEffects = Settings.ReducedEffects;
        }

        public void SaveSettings()
        {
            ApplySettings();
            Repository.SaveSettings(Settings);
        }

        public void Show(GameScreen screen)
        {
            _screen?.Exit();
            _screen = screen;
            Pointer.IgnoredHand = -1;
            Panel.gameObject.SetActive(true);
            Panel.Clear();
            screen.Attach(this);
            if (screen.NeedsTracking && HasVacuum)
            {
                if (Tracking.Tracker == null) Tracking.Use(Session.Vacuum);
            }
            else if (!screen.OwnsTracker)
            {
                Tracking.Stop();
            }
            screen.Enter();
            PlacePanel(false);
        }

        public void ActivateRoom(SavedRoom room)
        {
            ActiveRoom = room;
            Session.SetRoom(room);
            Room.Bind(room.Model);
            Platform.OnRoomActivated(room.Grid, Session.Vacuum);
        }

        public void DeactivateRoom()
        {
            ActiveRoom = null;
            Room.Bind(null);
            Floor.Bind(null);
        }

        public void SetVacuum(VacuumProfile profile)
        {
            Session.SetVacuum(profile);
            Repository.SaveVacuum(profile);
        }

        public async Task EraseEverything()
        {
            Tracking.Stop();
            await Library.Clear();
            _store.DeleteEverything();
            DeactivateRoom();
            LoadProfile();
            Session.SetVacuum(VacuumProfile.Uncalibrated(TrackingMethod.Markerless));
            ApplySettings();
            Show(new WelcomeScreen());
        }

        public void IgnoreVacuumController()
        {
            if (Session.Vacuum.Method == TrackingMethod.Controller) Pointer.IgnoredHand = Platform.ControllerHand;
        }

        public Pose HeadInRoom => new Pose(_roomRoot.InverseTransformPoint(Platform.Head.transform.position),
            Quaternion.Inverse(_roomRoot.rotation) * Platform.Head.transform.rotation);

        public PlanarPose AheadOfPlayer(float distance)
        {
            var head = HeadInRoom;
            var forward = Vector3.ProjectOnPlane(head.rotation * Vector3.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(head.rotation * Vector3.up, Vector3.up);
            forward.Normalize();
            return new PlanarPose((head.position + forward * distance).ToPlanar(), Mathf.Atan2(forward.x, forward.z));
        }

        void Update()
        {
            if (_screen == null) return;
            var room = Platform.RoomPose;
            _roomRoot.SetPositionAndRotation(room.position, room.rotation);
            var safety = Platform.ReadSafety();
            Session.Tick(Now, Time.deltaTime, HasVacuum && !_screen.OwnsTracker ? Tracking.Tracker : null, safety, Minute);
            Pointer.Tick(_screen.ShowRays);
            _screen.Tick();
            Vacuum.ShowOutline = _screen.NeedsTracking;
            Vacuum.Draw(Session.Head, Session.Vacuum.Width, Session.Vacuum.Length);
            PlacePanel(true);
        }

        void PlacePanel(bool smooth)
        {
            if (!Panel.gameObject.activeSelf) return;
            var head = Platform.Head.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.04f) return;
            forward.Normalize();
            var offset = Vector3.ProjectOnPlane(Panel.transform.position - head.position, Vector3.up);
            var stray = Vector3.Angle(forward, offset) > PanelFollowAngle || offset.magnitude > 1.7f || offset.magnitude < 0.45f;
            if (!smooth || stray && !_panelMoving)
            {
                _panelTarget = head.position + forward * PanelDistance + Vector3.down * 0.12f;
                _panelMoving = true;
            }
            if (!_panelMoving) return;
            var position = smooth ? Vector3.Lerp(Panel.transform.position, _panelTarget, 1f - Mathf.Exp(-5f * Time.deltaTime)) : _panelTarget;
            Panel.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position));
            if ((position - _panelTarget).sqrMagnitude < 0.0004f) _panelMoving = false;
        }

        public void SaveProgress()
        {
            if (ActiveRoom != null) Library.SaveNow(ActiveRoom);
            Repository.SavePlayer(Player);
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || Session == null) return;
            Session.Pause(PauseReason.HeadsetRemoved);
            SaveProgress();
        }

        void OnApplicationQuit()
        {
            if (Session == null) return;
            SaveProgress();
        }

        void OnDestroy()
        {
            Tracking?.Dispose();
            if (_lines) Destroy(_lines);
        }
    }
}
