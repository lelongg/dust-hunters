using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;
using DustHunters.Core.MarkerlessTracking;
using DustHunters.Core.Simulation;
using DustHunters.Core.VacuumTracking;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class VisionTests
    {
        static readonly string[] OfficialTagZero =
        {
            "########",
            "#..#.#.#",
            "##...#.#",
            "##..####",
            "#.#.####",
            "##.#..##",
            "####.###",
            "########"
        };

        static readonly PlanarPose Rest = new PlanarPose(new Vector2(0.1f, 1.0f), 0.1f);

        static CameraFrame Frame(float time, float eyeX = 0f) => new CameraFrame
        {
            HasSpace = true,
            Time = time,
            CameraPose = SyntheticScene.LookAt(new Vector3(eyeX, 1.62f, 0f), new Vector3(0.1f, 0f, 1.0f))
        };

        static VacuumProfile MarkerProfile(float offset)
        {
            var profile = VacuumProfile.Uncalibrated(TrackingMethod.Marker);
            profile.SetHeadToTracker(new Pose3(new Vector3(offset, 0.07f, 0f), Quaternion.Identity));
            return profile;
        }

        static VacuumProfile MarkerlessProfile(SyntheticScene scene)
        {
            var builder = new HeadTemplateBuilder(Rest, scene.HeadWidth, scene.HeadLength, scene.HeadHeight);
            for (var i = 0; i < 3; i++)
            {
                var frame = Frame(i, i * 0.03f);
                scene.Render(frame, 1280, 960, Rest, 0f);
                Assert.That(builder.Add(frame), Is.True);
            }
            var profile = VacuumProfile.Uncalibrated(TrackingMethod.Markerless);
            profile.Template = builder.Build();
            return profile;
        }

        [Test]
        public void TagLayoutMatchesOfficialImage()
        {
            for (var y = 0; y < 8; y++)
                for (var x = 0; x < 8; x++)
                    Assert.That(Tag36h11.IsWhite(0, x, y), Is.EqualTo(OfficialTagZero[y][x] == '.'), $"module {x},{y}");
        }

        [Test]
        public void EveryTagDecodesInEveryRotation()
        {
            var modules = new bool[64];
            for (var id = 0; id < Tag36h11.Count; id++)
            {
                for (var quarter = 0; quarter < 4; quarter++)
                {
                    for (var y = 0; y < 8; y++)
                    {
                        for (var x = 0; x < 8; x++)
                        {
                            int rx = x, ry = y;
                            for (var i = 0; i < quarter; i++) (rx, ry) = (7 - ry, rx);
                            modules[ry * 8 + rx] = Tag36h11.IsWhite(id, x, y);
                        }
                    }
                    Assert.That(Tag36h11.TryDecode(modules, out var decoded, out _, out var hamming), Is.True);
                    Assert.That(decoded, Is.EqualTo(id));
                    Assert.That(hamming, Is.Zero);
                }
            }
        }

        [TestCase(0f)]
        [TestCase(1.4f)]
        [TestCase(-2.6f)]
        public void MarkerPoseIsAccurate(float yaw)
        {
            var scene = new SyntheticScene { ShowMarker = true, MarkerOffset = new Vector2(0.085f, 0f) };
            var head = new PlanarPose(Rest.Position, yaw);
            var frame = Frame(1f);
            scene.Render(frame, 1280, 960, head, 0f);
            var processor = new MarkerFrameProcessor();
            processor.SetProfile(MarkerProfile(0.085f));
            Assert.That(processor.Process(frame, out var sample), Is.True);
            var expected = head.TransformPoint(new Vector2(0.085f, 0f));
            Assert.That(sample.Pose.Position.X, Is.EqualTo(expected.X).Within(0.015f));
            Assert.That(sample.Pose.Position.Z, Is.EqualTo(expected.Y).Within(0.015f));
            Assert.That(sample.Pose.Position.Y, Is.EqualTo(0.07f).Within(0.02f));
            Assert.That(MathF.Abs(Angles.Delta(PlanarPose.FromPose3(sample.Pose).Yaw, yaw)), Is.LessThan(1.5f * Angles.Deg2Rad));
        }

        [Test]
        public void MarkerWithAnotherIdIsIgnored()
        {
            var scene = new SyntheticScene { ShowMarker = true, MarkerId = 3, MarkerOffset = new Vector2(0.085f, 0f) };
            var frame = Frame(1f);
            scene.Render(frame, 1280, 960, Rest, 0f);
            var processor = new MarkerFrameProcessor();
            processor.SetProfile(MarkerProfile(0.085f));
            Assert.That(processor.Process(frame, out _), Is.False);
        }

        [TestCase(FloorStyle.OakParquet)]
        [TestCase(FloorStyle.DarkParquet)]
        [TestCase(FloorStyle.WhiteTiles)]
        [TestCase(FloorStyle.PatternedRug)]
        public void NothingIsDetectedWithoutVacuum(FloorStyle floor)
        {
            var frame = Frame(1f);
            new SyntheticScene { Floor = floor }.Render(frame, 1280, 960, new PlanarPose(new Vector2(20f, 20f), 0f), 0f);
            var marker = new MarkerFrameProcessor();
            Assert.That(marker.Process(frame, out _), Is.False);
            var markerless = new MarkerlessFrameProcessor();
            markerless.SetProfile(MarkerlessProfile(new SyntheticScene()));
            Assert.That(markerless.Process(frame, out _), Is.False);
        }

        [Test]
        public void MarkerlessFollowsTheHead()
        {
            var scene = new SyntheticScene();
            var profile = MarkerlessProfile(scene);
            Assert.That(profile.Template.Trackability, Is.GreaterThan(HeadTemplateBuilder.MinTrackability));
            var processor = new MarkerlessFrameProcessor();
            processor.SetProfile(profile);
            processor.SeedPose(Rest, 10.0, 0);
            for (var i = 1; i <= 12; i++)
            {
                var head = new PlanarPose(Rest.Position + new Vector2(0.005f, 0.018f) * i, Rest.Yaw + 0.02f * i);
                var frame = Frame(10f + i / 30f, i * 0.004f);
                scene.Render(frame, 1280, 960, head, 0f);
                Assert.That(processor.Process(frame, out var sample), Is.True, $"image {i}");
                Assert.That(Vector2.Distance(new Vector2(sample.Pose.Position.X, sample.Pose.Position.Z), head.Position), Is.LessThan(0.015f));
                Assert.That(MathF.Abs(Angles.Delta(PlanarPose.FromPose3(sample.Pose).Yaw, head.Yaw)), Is.LessThan(4f * Angles.Deg2Rad));
            }
        }

        [Test]
        public void MarkerlessFindsTheHeadWithoutHint()
        {
            var scene = new SyntheticScene();
            var processor = new MarkerlessFrameProcessor();
            processor.SetProfile(MarkerlessProfile(scene));
            var head = new PlanarPose(new Vector2(-0.15f, 1.15f), -0.25f);
            var frame = Frame(20f);
            scene.Render(frame, 1280, 960, head, 0f);
            Assert.That(processor.Process(frame, out var sample), Is.True);
            Assert.That(Vector2.Distance(new Vector2(sample.Pose.Position.X, sample.Pose.Position.Z), head.Position), Is.LessThan(0.02f));
        }

        [Test]
        public void MarkerlessNoticesLifting()
        {
            var scene = new SyntheticScene();
            var profile = MarkerlessProfile(scene);
            var processor = new MarkerlessFrameProcessor();
            processor.SetProfile(profile);
            processor.SeedPose(Rest, 10.0, 0);
            var estimator = new HeadPoseEstimator(profile);
            for (var i = 1; i <= 20; i++)
            {
                var lift = MathF.Max(0f, i - 5) * 0.012f;
                var frame = Frame(10f + i / 30f);
                scene.Render(frame, 1280, 960, Rest, lift);
                if (processor.Process(frame, out var sample)) estimator.Submit(sample);
                else estimator.Tick(frame.Time);
                TestContext.WriteLine($"{lift * 100f:0.0} cm : {estimator.State.Status} {estimator.State.Height * 100f:0.0} cm");
                if (i == 5) Assert.That(estimator.State.CanClean, Is.True);
                if (lift > 0.115f) Assert.That(estimator.State.CanClean, Is.False, $"soulevé de {lift * 100f:0} cm");
            }
        }

        [Test]
        public void UniformHeadOnDarkFloorIsReportedAsHardToTrack()
        {
            var scene = new SyntheticScene { HeadDetails = false, HeadBrightness = 45f, Floor = FloorStyle.DarkParquet };
            Assert.That(MarkerlessProfile(scene).Template.Trackability, Is.LessThan(HeadTemplateBuilder.MinTrackability));
        }
    }
}
