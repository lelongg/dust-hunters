using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.CleaningCoverage;
using DustHunters.Core.Geometry;
using DustHunters.Core.Simulation;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class CoverageTests
    {
        static readonly IReadOnlyList<Vector2> Footprint = Polygons.Rectangle(0.3f, 0.1f);

        static FloorGrid EmptyRoom(float size = 3f)
        {
            var half = size / 2f;
            return FloorGrid.Build(new RoomModel
            {
                Outline = { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) }
            });
        }

        static HeadState Head(double time, float x, float y, float yaw = 0f, TrackingStatus status = TrackingStatus.Tracking, int stroke = 1) =>
            new HeadState(time, new PlanarPose(new Vector2(x, y), yaw), 0f, 0f, 0f, 1f, status, stroke);

        [Test]
        public void StraightStrokeCoversSweptRectangle()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f), Footprint, 1);
            engine.Process(Head(0.1, 0f, 1f), Footprint, 1);
            Assert.That(grid.CleanedArea, Is.EqualTo(0.3f * 2.1f).Within(0.02f));
        }

        [TestCase(0.4f)]
        [TestCase(0.785f)]
        [TestCase(1.2f)]
        public void DiagonalStrokeAreaIsAccurate(float yaw)
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            var direction = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
            for (var i = 0; i <= 20; i++)
            {
                var p = direction * (i * 0.06f - 0.6f);
                engine.Process(Head(i * 0.03, p.X, p.Y, yaw), Footprint, 1);
            }
            Assert.That(grid.CleanedArea, Is.EqualTo(0.3f * 1.3f).Within(0.035f));
        }

        [Test]
        public void RotationInPlaceSweepsDiscSector()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            for (var i = 0; i <= 12; i++) engine.Process(Head(i * 0.03, 0f, 0f, i * MathF.PI / 12f), Footprint, 1);
            var radius = MathF.Sqrt(0.15f * 0.15f + 0.05f * 0.05f);
            Assert.That(grid.CleanedArea, Is.EqualTo(MathF.PI * radius * radius).Within(0.012f));
        }

        [Test]
        public void BackAndForthDoesNotCountTwice()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f), Footprint, 1);
            engine.Process(Head(1.0, 0f, 1f), Footprint, 1);
            var once = grid.CleanedCount;
            var step = engine.Process(Head(2.0, 0f, -1f), Footprint, 1);
            Assert.That(grid.CleanedCount, Is.EqualTo(once));
            Assert.That(step.NewlyCleaned, Is.Empty);
            Assert.That(step.PassStarted.Count, Is.GreaterThan(once / 2));
        }

        [Test]
        public void TrackingLossNeverFillsTheGap()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f), Footprint, 1);
            engine.Process(Head(0.1, 0f, -1f, 0f, TrackingStatus.Lost), Footprint, 1);
            engine.Process(Head(0.2, 0f, 1f), Footprint, 1);
            Assert.That(grid.Coverage, Is.LessThan(0.012f));
            Assert.That(grid.IsCleaned(grid.IndexAt(new Vector2(0.02f, 0.02f))), Is.False);
        }

        [Test]
        public void NewStrokeIsNotJoinedToThePrevious()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f, 0f, TrackingStatus.Tracking, 1), Footprint, 1);
            engine.Process(Head(0.1, 0f, 1f, 0f, TrackingStatus.Tracking, 2), Footprint, 1);
            Assert.That(grid.IsCleaned(grid.IndexAt(new Vector2(0.02f, 0.02f))), Is.False);
        }

        [TestCase(TrackingStatus.Lifted)]
        [TestCase(TrackingStatus.Unreliable)]
        [TestCase(TrackingStatus.Lost)]
        public void OnlyReliableContactCleans(TrackingStatus status)
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f, 0f, status), Footprint, 1);
            engine.Process(Head(0.1, 0f, 1f, 0f, status), Footprint, 1);
            Assert.That(grid.CleanedCount, Is.Zero);
        }

        [Test]
        public void HeadOutsideTheRoomIsHarmless()
        {
            var engine = new CoverageEngine();
            var grid = EmptyRoom();
            engine.Bind(grid);
            engine.Process(Head(0.0, 40f, 40f), Footprint, 1);
            engine.Process(Head(0.1, 41f, -40f), Footprint, 1);
            Assert.That(grid.CleanedCount, Is.Zero);
        }

        [Test]
        public void StairsAndFurnitureAreExcluded()
        {
            var room = SimulatedRooms.LivingRoom();
            var grid = FloorGrid.Build(room);
            Assert.That(grid.IsAccessible(new Vector2(1.7f, -1.2f)), Is.False);
            Assert.That(grid.IsAccessible(new Vector2(1.7f, -0.7f)), Is.False, "marge de sécurité");
            Assert.That(grid.IsAccessible(new Vector2(1.2f, 0.2f)), Is.False);
            Assert.That(grid.IsAccessible(new Vector2(-0.4f, 0.6f)), Is.True, "tapis nettoyable");
            Assert.That(grid.IsAccessible(new Vector2(1.5f, 2.0f)), Is.False, "hors de la pièce en L");
        }

        [Test]
        public void GridBuiltAgainKeepsProgress()
        {
            var room = SimulatedRooms.LivingRoom();
            var grid = FloorGrid.Build(room);
            var engine = new CoverageEngine();
            engine.Bind(grid);
            engine.Process(Head(0.0, 0f, -1f), Footprint, 99);
            engine.Process(Head(0.1, 0f, 0f), Footprint, 99);
            room.Outline[1] = new Vector2(2.4f, -1.5f);
            room.Outline[2] = new Vector2(2.4f, 1.5f);
            var rebuilt = FloorGrid.Build(room);
            rebuilt.CopyHistoryFrom(grid);
            Assert.That(rebuilt.CleanedCount, Is.EqualTo(grid.CleanedCount));
            Assert.That(rebuilt.LastCleanedMinute[rebuilt.IndexAt(new Vector2(0f, -0.5f))], Is.EqualTo(99));
        }
    }
}
