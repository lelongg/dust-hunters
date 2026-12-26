using System;
using System.Collections.Generic;
using DustHunters.Core.CleaningCoverage;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Diagnostics;
using DustHunters.Core.MissionSystem;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Core.RoomPersistence;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.Session
{
    public enum SessionPhase : byte
    {
        Idle = 0,
        Playing = 1,
        Paused = 2,
        Finished = 3
    }

    public sealed class GameSession
    {
        const float SpotDensity = 3.2f;

        public readonly CoverageEngine Coverage = new CoverageEngine();
        public readonly ContaminationField Contaminations = new ContaminationField();
        public readonly CreatureSimulation Creatures = new CreatureSimulation();
        public readonly SafetyMonitor Safety = new SafetyMonitor();
        public readonly TrackingDiagnostics Diagnostics = new TrackingDiagnostics();
        public readonly HeadPoseEstimator Estimator;

        readonly List<int> _newlyCleaned = new List<int>(512);

        public GameSession(VacuumProfile vacuum)
        {
            Vacuum = vacuum;
            Estimator = new HeadPoseEstimator(vacuum);
        }

        public VacuumProfile Vacuum { get; private set; }
        public SavedRoom Room { get; private set; }
        public SessionPhase Phase { get; private set; }
        public PauseReason PauseReason { get; private set; }
        public MissionProgress Progress { get; private set; } = new MissionProgress();
        public MissionReward Reward { get; private set; }
        public HeadState Head => Estimator.State;
        public IReadOnlyList<int> NewlyCleaned => _newlyCleaned;
        public bool JustCompleted { get; private set; }

        public void SetVacuum(VacuumProfile vacuum)
        {
            Vacuum = vacuum;
            Estimator.SetProfile(vacuum);
        }

        public void SetRoom(SavedRoom room)
        {
            Room = room;
            Coverage.Bind(room.Grid);
            Phase = SessionPhase.Idle;
        }

        public void Start(MissionDefinition mission, int seed, uint minute)
        {
            if (Room == null) throw new InvalidOperationException("No room is loaded");
            Room.Grid.ResetSession();
            Room.MissionInProgress = true;
            Coverage.Bind(Room.Grid);
            Contaminations.Generate(Room.Grid, seed, SpotDensity, minute);
            Creatures.Populate(Room.Grid, seed + 1);
            Progress = new MissionProgress
            {
                Definition = mission,
                SpotsTotal = Contaminations.Spots.Count,
                Captures = new int[Bestiary.All.Length]
            };
            Reward = null;
            JustCompleted = false;
            Safety.Reset();
            Estimator.Reset();
            PauseReason = PauseReason.None;
            Phase = SessionPhase.Playing;
        }

        public void Pause(PauseReason reason)
        {
            if (Phase != SessionPhase.Playing) return;
            Phase = SessionPhase.Paused;
            PauseReason = reason;
            Coverage.Interrupt();
        }

        public void Resume()
        {
            if (Phase != SessionPhase.Paused) return;
            Phase = SessionPhase.Playing;
            PauseReason = PauseReason.None;
            Safety.Reset();
            Estimator.Reset();
        }

        public void Tick(double time, float deltaTime, IVacuumTracker tracker, in SafetyInputs safety, uint minute)
        {
            _newlyCleaned.Clear();
            JustCompleted = false;
            if (Phase == SessionPhase.Playing && Safety.Evaluate(time, safety, Room.Model, Head) != PauseReason.None)
                Pause(Safety.Reason);

            var cleaning = false;
            while (tracker != null && tracker.TryDequeue(out var sample))
            {
                var before = Head.Time;
                var head = Estimator.Submit(sample);
                Diagnostics.Record(head, time);
                if (Phase != SessionPhase.Playing || head.Time == before && head.CanClean) continue;
                var step = Coverage.Process(head, Vacuum.Footprint, minute);
                if (!step.Active) continue;
                cleaning = true;
                _newlyCleaned.AddRange(step.NewlyCleaned);
            }
            var current = Estimator.Tick(time);
            if (!current.CanClean) Coverage.Interrupt();
            if (Phase != SessionPhase.Playing) return;

            var effective = cleaning ? current : current.WithStatus(
                current.CanClean ? TrackingStatus.Unreliable : current.Status, current.StrokeId);
            Contaminations.Tick(time, effective, Vacuum.Width, Vacuum.Length);
            Creatures.Tick(time, deltaTime, effective, Vacuum.Width, Vacuum.Length);
            UpdateProgress(deltaTime, current);
        }

        void UpdateProgress(float deltaTime, in HeadState head)
        {
            var wasComplete = Progress.IsComplete;
            Progress.Coverage = Room.Grid.Coverage;
            Progress.CleanedArea = Room.Grid.CleanedArea;
            Progress.SpotsCleared = Contaminations.ClearedCount;
            foreach (var creature in Creatures.CapturedThisStep)
                Progress.Captures[Bestiary.IndexOf(creature.Species.Id)]++;
            Progress.ActiveSeconds += deltaTime;
            if (head.CanClean)
            {
                Progress.TrackedSeconds += deltaTime;
                if (head.Speed <= SafetyMonitor.FastVacuum) Progress.GentleSeconds += deltaTime;
            }
            JustCompleted = !wasComplete && Progress.IsComplete;
        }

        public MissionReward Finish(PlayerProfile player, uint minute)
        {
            if (Phase == SessionPhase.Idle || Phase == SessionPhase.Finished) return Reward;
            Phase = SessionPhase.Finished;
            PauseReason = PauseReason.None;
            Room.MissionInProgress = false;
            Coverage.Interrupt();
            Reward = player.Apply(Progress, Contaminations.Spots, Creatures.Creatures, Room.Model.Id, minute);
            return Reward;
        }

        public void ReturnToLobby() => Phase = SessionPhase.Idle;
    }
}
