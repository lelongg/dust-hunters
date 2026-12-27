using System;
using System.Collections.Generic;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Geometry;
using DustHunters.Core.Localization;
using DustHunters.Core.MissionSystem;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.Session;
using DustHunters.Core.VacuumTracking;
using DustHunters.Runtime.UserInterface;
using UnityEngine;
using UnityEngine.UI;

namespace DustHunters.Runtime.Game
{
    public sealed class AlignScreen : GameScreen
    {
        const float StableSeconds = 0.6f;

        readonly MissionDefinition _mission;
        PlanarPose _target;
        Text _status;
        float _stable;

        public AlignScreen(MissionDefinition mission) => _mission = mission;

        public override bool NeedsTracking => true;

        public override void Enter()
        {
            Game.IgnoreVacuumController();
            Panel.Title(T("align.title"));
            if (Game.Tracking.NeedsAlignment)
            {
                Panel.Label(T("align.body"));
                Panel.Button(T("align.ready"), () => Game.Tracking.Seed(_target), ButtonStyle.Primary);
                _target = Game.AheadOfPlayer(0.75f);
                Game.Vacuum.ShowHologram(_target, Game.Session.Vacuum.Width, Game.Session.Vacuum.Length, true);
            }
            _status = Panel.Label(T("align.searching"), 28, Theme.Amber);
            Panel.Button(T("common.cancel"), () => Game.Show(new HomeScreen()));
        }

        public override void Tick()
        {
            var tracking = Game.Session.Head.CanClean;
            _stable = tracking ? _stable + Time.deltaTime : 0f;
            _status.text = tracking ? T("status.Tracking") : Game.Tracking.LastError ?? T("align.searching");
            _status.color = tracking ? Theme.Green : Theme.Amber;
            if (_stable < StableSeconds || !Game.Platform.RoomLocalized) return;
            Game.Audio.Play("locked");
            Game.Show(_mission == null ? (GameScreen)new DiagnosticsScreen() : new MissionScreen(_mission));
        }

        public override void Exit() => Game.Vacuum.HideHologram();
    }

    public sealed class MissionScreen : GameScreen
    {
        const float AutosaveSeconds = 15f;

        readonly MissionDefinition _mission;
        readonly Dictionary<int, CreatureState> _states = new Dictionary<int, CreatureState>();
        Hud _hud;
        SessionPhase _phase;
        TrackingStatus _status;
        SafetyWarning _warning;
        float _nextAutosave;
        bool _finished;

        public MissionScreen(MissionDefinition mission) => _mission = mission;

        public override bool NeedsTracking => true;
        public override bool ShowRays => _phase != SessionPhase.Playing;

        GameSession Session => Game.Session;

        public override void Enter()
        {
            Game.IgnoreVacuumController();
            var grid = Game.ActiveRoom.Grid;
            Session.Start(_mission, unchecked((int)DateTime.UtcNow.Ticks), GameRoot.Minute);
            _phase = SessionPhase.Playing;
            _status = TrackingStatus.Tracking;
            Game.Floor.Inspecting = false;
            Game.Floor.Bind(grid);
            Game.Contaminations.Bind(grid, Session.Contaminations);
            Game.Creatures.Bind(Session.Creatures);
            Game.Room.SetZonesVisible(true);
            Game.Panel.gameObject.SetActive(false);
            _hud = new Hud(Game, () => Session.Pause(PauseReason.Player), ToggleInspection, Finish);
            _nextAutosave = Time.unscaledTime + AutosaveSeconds;
        }

        void ToggleInspection() => Game.Floor.Inspecting = !Game.Floor.Inspecting;

        public override void Tick()
        {
            if (_finished) return;
            if (_phase != Session.Phase) ChangePhase(Session.Phase);
            var time = GameRoot.Now;
            var head = Session.Head;
            if (_phase == SessionPhase.Playing) React(head);
            var intake = head.Pose.Position.OnFloor(0.035f);
            var active = head.CanClean && _phase == SessionPhase.Playing;
            Game.Audio.SetSuction(active && head.Speed > 0.03f, Game.RoomRoot.TransformPoint(intake), head.Speed);
            Game.Contaminations.Draw(Game.RoomRoot.localToWorldMatrix, Game.Platform.Head, intake, active, time);
            Game.Creatures.Draw(Game.Platform.Head.transform.position, time);
            _hud.Tick(Session);
            if (Time.unscaledTime < _nextAutosave) return;
            _nextAutosave = Time.unscaledTime + AutosaveSeconds;
            Game.Library.SaveInBackground(Game.ActiveRoom);
        }

        void React(in HeadState head)
        {
            if (Session.NewlyCleaned.Count > 0)
            {
                Game.Floor.MarkCleaned(Session.NewlyCleaned);
                Game.Contaminations.EmitCleaned(Session.NewlyCleaned);
            }
            foreach (var spot in Session.Contaminations.HitThisStep)
                if (spot.Active)
                    Game.Audio.Play("hit", World(spot.Position), 0.8f, UnityEngine.Random.Range(0.92f, 1.08f));
            foreach (var spot in Session.Contaminations.ClearedThisStep)
            {
                Game.Contaminations.Burst(spot.Position.OnFloor(0.03f), new Vector4(1f, 0.72f, 0.25f, 0.95f), 22, 0.06f);
                Game.Audio.Play("clear", World(spot.Position), 0.9f, UnityEngine.Random.Range(0.95f, 1.08f));
            }
            foreach (var creature in Session.Creatures.CapturedThisStep)
            {
                Game.Contaminations.Burst(creature.Position.OnFloor(0.06f), new Vector4(0.35f, 1f, 0.9f, 1f), 48, 0.1f);
                Game.Audio.Play("capture", World(creature.Position));
                for (var hand = 0; hand < XrPlatform.HandCount; hand++) Game.Platform.Haptic(hand, 0.6f, 0.18f);
            }
            foreach (var creature in Session.Creatures.Creatures)
            {
                if (creature.State == CreatureState.Startled && _states.TryGetValue(creature.Id, out var last) && last != CreatureState.Startled)
                    Game.Audio.Play("squeak", World(creature.Position), 0.6f, 0.85f + creature.Id % 5 * 0.09f, 0.3f);
                _states[creature.Id] = creature.State;
            }
            if (Session.JustCompleted) Game.Audio.Play("complete");
            if (head.Status != _status)
            {
                if (head.Status == TrackingStatus.Lost) Game.Audio.Play("lost", null, 0.7f, 1f, 2f);
                else if (head.Status == TrackingStatus.Tracking && _status == TrackingStatus.Lost) Game.Audio.Play("locked", null, 0.5f, 1f, 2f);
                _status = head.Status;
            }
            var warning = Session.Safety.Warning;
            if (warning != _warning && warning != SafetyWarning.None) Game.Audio.Play("warning", null, 1f, 1f, 1.5f);
            _warning = warning;
        }

        Vector3 World(System.Numerics.Vector2 position) => Game.RoomRoot.TransformPoint(position.OnFloor(0.05f));

        void ChangePhase(SessionPhase phase)
        {
            _phase = phase;
            var paused = phase == SessionPhase.Paused;
            _hud.SetVisible(!paused);
            Panel.gameObject.SetActive(paused);
            if (!paused) return;
            Game.Audio.Play("back");
            Game.Library.SaveInBackground(Game.ActiveRoom);
            Panel.Clear();
            Panel.Title(T("pause.title"));
            Panel.Label(T("pause." + Session.PauseReason), 30, Session.PauseReason == PauseReason.Player ? Theme.Text : Theme.Amber);
            Panel.Row(
                (T("hud.finish"), Finish, ButtonStyle.Normal),
                (T("pause.resume"), Session.Resume, ButtonStyle.Primary));
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            var reward = Session.Finish(Game.Player, GameRoot.Minute);
            Game.SaveProgress();
            Game.Show(new ResultsScreen(reward));
        }

        public override void Exit()
        {
            Game.Audio.SetSuction(false, Vector3.zero, 0f);
            _hud.Dispose();
            Game.Creatures.Bind(null);
            Game.Contaminations.Bind(null, null);
        }
    }

    public sealed class ResultsScreen : GameScreen
    {
        readonly MissionReward _reward;
        CoverageMap _map;

        public ResultsScreen(MissionReward reward) => _reward = reward;

        public override void Enter()
        {
            var progress = Game.Session.Progress;
            _map = new CoverageMap(Game.ActiveRoom.Grid);
            _map.Refresh(null);
            Game.Floor.Inspecting = true;
            Panel.Title(T(progress.IsComplete ? "results.complete" : "results.partial"));
            Panel.Label(T("results.body", Percent(progress.Coverage), progress.CleanedArea.ToString("0.0", Texts.Culture), progress.SpotsCleared,
                progress.SpotsTotal, progress.CaptureCount, Texts.Duration(progress.ActiveSeconds), Percent(progress.Precision)), 30);
            var picture = Panel.Picture(_map.Texture, 190f);
            var width = Mathf.Min(picture.rectTransform.sizeDelta.x, 190f * _map.Aspect);
            picture.rectTransform.sizeDelta = new Vector2(width, width / _map.Aspect);
            Panel.Label(T("results.xp", _reward.Total), 44, Theme.Green, TextAnchor.UpperLeft, Theme.TitleFont);
            if (_reward.LevelAfter > _reward.LevelBefore)
            {
                Panel.Label(T("results.level", _reward.LevelAfter), 32, Theme.Amber);
                Game.Audio.Play("levelup");
            }
            foreach (var species in _reward.NewSpecies) Panel.Label(T("results.species", T("species." + species)), 28, Theme.Cyan);
            foreach (var achievement in _reward.NewAchievements) Panel.Label("+ " + T("achievement." + achievement), 28, Theme.Cyan);
            Panel.Label(T("results.note"), 22, Theme.Muted);
            Panel.Button(T("results.home"), () => Game.Show(new HomeScreen()), ButtonStyle.Primary);
        }

        public override void Exit()
        {
            _map.Dispose();
            Game.Floor.Bind(null);
            Game.Session.ReturnToLobby();
        }
    }
}
