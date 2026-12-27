using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.ControllerTracking;
using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumCalibration;
using DustHunters.Core.VacuumTracking;
using NUnit.Framework;

namespace DustHunters.Core.Tests
{
    public class EstimatorTests
    {
        static TrackerSample Sample(double time, float x, float height = 0f, float confidence = 0.9f, int epoch = 0) =>
            new TrackerSample(time, new Pose3(new Vector3(x, 0.07f + height, 0f), Quaternion.Identity), confidence, 0.002f, epoch);

        static HeadPoseEstimator Create() => new HeadPoseEstimator(VacuumProfile.Uncalibrated(TrackingMethod.Controller));

        static double Acquire(HeadPoseEstimator estimator, int epoch = 0)
        {
            for (var i = 0; i < 5; i++) estimator.Submit(Sample(i * 0.03, 0f, 0f, 0.9f, epoch));
            return 4 * 0.03;
        }

        [Test]
        public void NeedsSeveralSamplesBeforeCleaning()
        {
            var estimator = Create();
            Assert.That(estimator.Submit(Sample(0.00, 0f)).CanClean, Is.False);
            Assert.That(estimator.Submit(Sample(0.03, 0f)).CanClean, Is.False);
            Assert.That(estimator.Submit(Sample(0.06, 0f)).CanClean, Is.True);
        }

        [Test]
        public void SilenceBecomesLossAndNewStroke()
        {
            var estimator = Create();
            var time = Acquire(estimator);
            var stroke = estimator.State.StrokeId;
            Assert.That(estimator.Tick(time + 0.1).CanClean, Is.True);
            Assert.That(estimator.Tick(time + 0.3).Status, Is.EqualTo(TrackingStatus.Lost));
            estimator.Submit(Sample(time + 0.33, 0.5f));
            Assert.That(estimator.State.StrokeId, Is.Not.EqualTo(stroke));
            Assert.That(estimator.State.CanClean, Is.False);
        }

        [Test]
        public void LowConfidenceSuspendsImmediately()
        {
            var estimator = Create();
            var time = Acquire(estimator);
            Assert.That(estimator.Submit(Sample(time + 0.03, 0.01f, 0f, 0.2f)).CanClean, Is.False);
        }

        [Test]
        public void SingleOutlierIsRejected()
        {
            var estimator = Create();
            var time = Acquire(estimator);
            var state = estimator.Submit(Sample(time + 0.03, 1.5f));
            Assert.That(state.Pose.Position.X, Is.EqualTo(0f).Within(0.01f));
            Assert.That(estimator.RejectedSamples, Is.EqualTo(1));
        }

        [Test]
        public void LiftingStopsCleaningAndLandingStartsNewStroke()
        {
            var estimator = Create();
            var time = Acquire(estimator);
            var stroke = estimator.State.StrokeId;
            Assert.That(estimator.Submit(Sample(time + 0.03, 0f, 0.08f)).Status, Is.EqualTo(TrackingStatus.Lifted));
            var landed = estimator.Submit(Sample(time + 0.06, 0f));
            Assert.That(landed.CanClean, Is.True);
            Assert.That(landed.StrokeId, Is.Not.EqualTo(stroke));
        }

        [Test]
        public void ChangeOfSpaceBreaksTheStroke()
        {
            var estimator = Create();
            var time = Acquire(estimator);
            var state = estimator.Submit(Sample(time + 0.03, 0.02f, 0f, 0.9f, 1));
            Assert.That(state.CanClean, Is.False);
        }

        [Test]
        public void ControllerWithoutOpticalTrackingIsNotTrusted()
        {
            var tracker = new ControllerTracker();
            var estimator = Create();
            for (var i = 0; i < 20; i++)
                tracker.Push(new ControllerReading(i * 0.014, new Pose3(new Vector3(0f, 0.07f, 0f), Quaternion.Identity), true, true, i < 10, 0));
            var cleaned = 0;
            while (tracker.TryDequeue(out var sample))
                if (estimator.Submit(sample).CanClean)
                    cleaned++;
            Assert.That(cleaned, Is.GreaterThan(0));
            Assert.That(estimator.State.CanClean, Is.False);
        }

        [Test]
        public void CalibrationRecoversHeadOffset()
        {
            var truth = new PlanarPose(new Vector2(0.3f, 0.8f), 0.6f);
            var trackerInHead = new Pose3(new Vector3(0.05f, 0.09f, -0.02f), Quaternion.CreateFromYawPitchRoll(0.4f, 0.1f, -0.05f));
            var poses = new List<Pose3>();
            for (var i = 0; i < CalibrationSolver.RequiredSamples; i++) poses.Add(truth.ToPose3() * trackerInHead);
            var error = CalibrationSolver.SolveOutline(
                truth.TransformPoint(new Vector2(-0.14f, 0.06f)),
                truth.TransformPoint(new Vector2(0.14f, 0.06f)),
                truth.TransformPoint(new Vector2(0.14f, -0.06f)), out var outline);
            Assert.That(error, Is.EqualTo(CalibrationError.None));
            var profile = new VacuumProfile();
            Assert.That(CalibrationSolver.SolveTracker(outline, poses, profile), Is.EqualTo(CalibrationError.None));
            Assert.That(profile.Width, Is.EqualTo(0.28f).Within(1e-4f));
            Assert.That(profile.Length, Is.EqualTo(0.12f).Within(1e-4f));

            var elsewhere = new PlanarPose(new Vector2(-1f, 0.2f), -2f);
            var head = PlanarPose.FromPose3(elsewhere.ToPose3() * trackerInHead * profile.TrackerToHead);
            Assert.That(Vector2.Distance(head.Position, elsewhere.Position), Is.LessThan(1e-4f));
            Assert.That(MathF.Abs(Angles.Delta(head.Yaw, elsewhere.Yaw)), Is.LessThan(1e-3f));
        }

        [Test]
        public void CalibrationRefusesBadCorners()
        {
            Assert.That(CalibrationSolver.SolveOutline(new Vector2(0f, 0f), new Vector2(0.3f, 0f), new Vector2(0.45f, -0.1f), out _),
                Is.EqualTo(CalibrationError.CornersNotRectangular));
            Assert.That(CalibrationSolver.SolveOutline(new Vector2(0f, 0f), new Vector2(1.3f, 0f), new Vector2(1.3f, -0.1f), out _),
                Is.EqualTo(CalibrationError.ImplausibleSize));
            Assert.That(CalibrationSolver.SolveOutline(new Vector2(0.3f, 0f), new Vector2(0f, 0f), new Vector2(0f, -0.1f), out _),
                Is.EqualTo(CalibrationError.CornersNotRectangular));
        }
    }
}
