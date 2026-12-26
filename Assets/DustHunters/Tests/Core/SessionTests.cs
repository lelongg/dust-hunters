using System;
using System.IO;
using System.Linq;
using System.Numerics;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Geometry;
using DustHunters.Core.MissionSystem;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Core.RoomPersistence;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.SaveSystem;
using DustHunters.Core.Session;
using DustHunters.Core.Simulation;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class SessionTests
    {
        const float Step = 1f / 30f;

        static readonly SafetyInputs Safe = new SafetyInputs
        {
            HeadsetMounted = true,
            HasFocus = true,
            SpatialTracking = true,
            Player = new Vector2(-1f, -1f)
        };

        static GameSession NewSession(out SavedRoom room)
        {
            var vacuum = VacuumProfile.Uncalibrated(TrackingMethod.Simulated);
            var model = SimulatedRooms.LivingRoom();
            room = new SavedRoom { Model = model, Grid = FloorGrid.Build(model) };
            var session = new GameSession(vacuum);
            session.SetRoom(room);
            session.Start(MissionDefinition.Decontamination(), 7, 1000);
            return session;
        }

        static double Play(GameSession session, float metersPerSecond, Func<bool> until, int maxPasses = 6)
        {
            var tracker = new VirtualVacuum();
            tracker.SetProfile(session.Vacuum);
            var time = 1.0;
            for (var pass = 0; pass < maxPasses && !until(); pass++)
            {
                var pilot = new AutoPilot(session.Room.Grid, session.Vacuum.Width, session.Vacuum.Length);
                while (!pilot.Finished && !until())
                {
                    time += Step;
                    tracker.Push(time, pilot.Advance(metersPerSecond * Step));
                    session.Tick(time, Step, tracker, Safe, 1000);
                }
            }
            return time;
        }

        [Test]
        public void CleaningTheRoomCompletesTheMission()
        {
            var session = NewSession(out var room);
            Play(session, 0.5f, () => session.Progress.IsComplete);
            Assert.That(session.Progress.IsComplete, Is.True, $"{session.Progress.Coverage:P0} {session.Progress.SpotsCleared}/{session.Progress.SpotsRequired}");
            Assert.That(session.Progress.CaptureCount, Is.GreaterThan(0));
            var player = new PlayerProfile();
            var reward = session.Finish(player, 1010);
            Assert.That(reward.Total, Is.GreaterThan(0));
            Assert.That(player.History.Count, Is.EqualTo(1));
            Assert.That(session.Finish(player, 1011), Is.SameAs(reward));
            Assert.That(player.History.Count, Is.EqualTo(1));
            Assert.That(room.Grid.CleanedArea, Is.LessThanOrEqualTo(room.Grid.AccessibleArea));
        }

        [Test]
        public void SpeedDoesNotIncreaseTheReward()
        {
            var slow = NewSession(out _);
            Play(slow, 0.5f, () => slow.Progress.Coverage > 0.6f);
            var fast = NewSession(out _);
            Play(fast, 2.2f, () => fast.Progress.Coverage > 0.6f);
            Assert.That(fast.Progress.Precision, Is.LessThan(slow.Progress.Precision));
        }

        [Test]
        public void NothingIsValidatedWhilePaused()
        {
            var session = NewSession(out var room);
            session.Pause(PauseReason.Player);
            var tracker = new VirtualVacuum();
            tracker.SetProfile(session.Vacuum);
            for (var i = 0; i < 30; i++)
            {
                tracker.Push(i * Step, new PlanarPose(new Vector2(-1f, -1f + i * 0.02f), 0f));
                session.Tick(i * Step, Step, tracker, Safe, 1000);
            }
            Assert.That(room.Grid.CleanedCount, Is.Zero);
            session.Resume();
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Playing));
        }

        [Test]
        public void SafetyPausesTheGame()
        {
            foreach (var reason in new[] { PauseReason.HeadsetRemoved, PauseReason.FocusLost, PauseReason.NearHazard, PauseReason.LeftRoom, PauseReason.SpatialTrackingLost })
            {
                var session = NewSession(out _);
                var inputs = Safe;
                if (reason == PauseReason.HeadsetRemoved) inputs.HeadsetMounted = false;
                if (reason == PauseReason.FocusLost) inputs.HasFocus = false;
                if (reason == PauseReason.NearHazard) inputs.Player = new Vector2(1.3f, -1.2f);
                if (reason == PauseReason.LeftRoom) inputs.Player = new Vector2(8f, 0f);
                if (reason == PauseReason.SpatialTrackingLost) inputs.SpatialTracking = false;
                for (var i = 0; i < 30; i++) session.Tick(i * Step, Step, null, inputs, 1000);
                Assert.That(session.Phase, Is.EqualTo(SessionPhase.Paused));
                Assert.That(session.PauseReason, Is.EqualTo(reason));
            }
        }

        [Test]
        public void CreaturesStayOnAccessibleFloorAndMoveSlowly()
        {
            var grid = FloorGrid.Build(SimulatedRooms.LivingRoom());
            var simulation = new CreatureSimulation();
            simulation.Populate(grid, 3);
            var previous = simulation.Creatures.Select(c => c.Position).ToArray();
            for (var i = 0; i < 3000; i++)
            {
                simulation.Tick(i * Step, Step, default, 0.28f, 0.12f);
                for (var c = 0; c < previous.Length; c++)
                {
                    var creature = simulation.Creatures[c];
                    Assert.That(grid.IsAccessible(creature.Position), Is.True);
                    Assert.That(Vector2.Distance(previous[c], creature.Position), Is.LessThanOrEqualTo(Bestiary.MaxSpeed * Step + 1e-5f));
                    previous[c] = creature.Position;
                }
            }
        }

        [Test]
        public void ContaminationsAvoidDangerousPlaces()
        {
            var session = NewSession(out var room);
            Assert.That(session.Contaminations.Spots.Count, Is.GreaterThan(10));
            foreach (var spot in session.Contaminations.Spots)
            {
                Assert.That(room.Grid.IsAccessible(spot.Position), Is.True);
                Assert.That(room.Model.DistanceToHazard(spot.Position), Is.GreaterThanOrEqualTo(FloorGrid.HazardMargin - 0.05f));
            }
        }

        [Test]
        public void EverythingSurvivesARestart()
        {
            var root = Path.Combine(Path.GetTempPath(), "dust-hunters-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(root);
                var session = NewSession(out var room);
                Play(session, 0.5f, () => session.Progress.Coverage > 0.3f);
                var player = new PlayerProfile();
                session.Finish(player, 1010);
                new RoomRepository(store).Save(room);
                var repository = new GameRepository(store);
                repository.SavePlayer(player);
                repository.SavePlayer(player);
                session.Vacuum.Width = 0.31f;
                repository.SaveVacuum(session.Vacuum);

                var loaded = new RoomRepository(store).LoadAll().Single();
                Assert.That(loaded.Model.Id, Is.EqualTo(room.Model.Id));
                Assert.That(loaded.Model.Zones.Count, Is.EqualTo(room.Model.Zones.Count));
                Assert.That(loaded.Grid.CleanedCount, Is.EqualTo(room.Grid.CleanedCount));
                Assert.That(loaded.Grid.LastCleanedMinute, Is.EqualTo(room.Grid.LastCleanedMinute));
                Assert.That(repository.LoadPlayer().Experience, Is.EqualTo(player.Experience));
                Assert.That(repository.LoadVacuum().Width, Is.EqualTo(0.31f));

                var file = Directory.GetFiles(root, "player.dhs").Single();
                var bytes = File.ReadAllBytes(file);
                bytes[bytes.Length - 1] ^= 0xFF;
                File.WriteAllBytes(file, bytes);
                Assert.That(repository.LoadPlayer().Experience, Is.EqualTo(player.Experience), "reprise depuis la copie de secours");

                store.DeleteEverything();
                Assert.That(Directory.Exists(root), Is.False);
                Assert.That(repository.LoadPlayer().Experience, Is.Zero);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
