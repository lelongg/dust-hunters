using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.VacuumCalibration
{
    public enum CalibrationError
    {
        None,
        CornersNotRectangular,
        ImplausibleSize,
        NotEnoughSamples,
        TrackerMoving
    }

    public readonly struct HeadOutline
    {
        public readonly PlanarPose Pose;
        public readonly float Width;
        public readonly float Length;
        public readonly float SkewDegrees;

        public HeadOutline(PlanarPose pose, float width, float length, float skewDegrees)
        {
            Pose = pose;
            Width = width;
            Length = length;
            SkewDegrees = skewDegrees;
        }
    }

    public static class CalibrationSolver
    {
        public const float MaxSkewDegrees = 14f;
        public const int RequiredSamples = 20;
        public const float MaxJitter = 0.012f;

        public static CalibrationError SolveOutline(Vector2 frontLeft, Vector2 frontRight, Vector2 backRight, out HeadOutline outline)
        {
            outline = default;
            var across = frontRight - frontLeft;
            var along = frontRight - backRight;
            var width = across.Length();
            var length = along.Length();
            if (width < 0.08f || width > 0.6f || length < 0.03f || length > 0.5f) return CalibrationError.ImplausibleSize;
            across /= width;
            along /= length;
            var skew = MathF.Asin(Math.Clamp(Vector2.Dot(across, along), -1f, 1f)) * Angles.Rad2Deg;
            if (MathF.Abs(skew) > MaxSkewDegrees) return CalibrationError.CornersNotRectangular;
            var forwardFromWidth = new Vector2(-across.Y, across.X);
            if (Vector2.Dot(forwardFromWidth, along) < 0f) return CalibrationError.CornersNotRectangular;
            var forward = Vector2.Normalize(forwardFromWidth * width + along * length);
            var center = (frontLeft + backRight) * 0.5f;
            outline = new HeadOutline(new PlanarPose(center, MathF.Atan2(forward.X, forward.Y)), width, length, skew);
            return CalibrationError.None;
        }

        public static CalibrationError SolveTracker(HeadOutline outline, IReadOnlyList<Pose3> trackerPoses, VacuumProfile profile)
        {
            if (trackerPoses.Count < RequiredSamples) return CalibrationError.NotEnoughSamples;
            var mean = Average(trackerPoses, out var jitter);
            if (jitter > MaxJitter) return CalibrationError.TrackerMoving;
            profile.Width = outline.Width;
            profile.Length = outline.Length;
            profile.ResidualMeters = jitter;
            profile.SetHeadToTracker(outline.Pose.ToPose3().Inverse() * mean);
            profile.Calibrated = true;
            return CalibrationError.None;
        }

        public static HeadOutline OutlineFromTracker(Pose3 tracker, float width, float length, float forwardOffset, float rightOffset,
            float yawOffsetRadians)
        {
            var planar = PlanarPose.FromPose3(tracker);
            var oriented = new PlanarPose(planar.Position, planar.Yaw + yawOffsetRadians);
            var center = oriented.TransformPoint(new Vector2(-rightOffset, -forwardOffset));
            return new HeadOutline(new PlanarPose(center, oriented.Yaw), width, length, 0f);
        }

        public static Pose3 Average(IReadOnlyList<Pose3> poses, out float jitter)
        {
            var position = Vector3.Zero;
            var reference = poses[0].Rotation;
            var x = 0f;
            var y = 0f;
            var z = 0f;
            var w = 0f;
            foreach (var pose in poses)
            {
                position += pose.Position;
                var sign = Quaternion.Dot(reference, pose.Rotation) < 0f ? -1f : 1f;
                x += pose.Rotation.X * sign;
                y += pose.Rotation.Y * sign;
                z += pose.Rotation.Z * sign;
                w += pose.Rotation.W * sign;
            }
            position /= poses.Count;
            var variance = 0f;
            foreach (var pose in poses) variance += Vector3.DistanceSquared(pose.Position, position);
            jitter = MathF.Sqrt(variance / poses.Count);
            return new Pose3(position, Quaternion.Normalize(new Quaternion(x, y, z, w)));
        }
    }
}
