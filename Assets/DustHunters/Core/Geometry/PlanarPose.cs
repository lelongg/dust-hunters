using System;
using System.Numerics;

namespace DustHunters.Core.Geometry
{
    public readonly struct PlanarPose
    {
        public readonly Vector2 Position;
        public readonly float Yaw;

        public PlanarPose(Vector2 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
        }

        public Vector2 Forward => new Vector2(MathF.Sin(Yaw), MathF.Cos(Yaw));
        public Vector2 Right => new Vector2(MathF.Cos(Yaw), -MathF.Sin(Yaw));

        public Vector2 TransformPoint(Vector2 local) => Position + Right * local.X + Forward * local.Y;

        public Vector2 InverseTransformPoint(Vector2 world)
        {
            var delta = world - Position;
            return new Vector2(Vector2.Dot(delta, Right), Vector2.Dot(delta, Forward));
        }

        public Pose3 ToPose3(float height = 0f) => new Pose3(
            new Vector3(Position.X, height, Position.Y),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw));

        public static PlanarPose FromPose3(Pose3 pose)
        {
            var forward = pose.Forward;
            return new PlanarPose(new Vector2(pose.Position.X, pose.Position.Z), MathF.Atan2(forward.X, forward.Z));
        }

        public static PlanarPose Lerp(PlanarPose a, PlanarPose b, float t) => new PlanarPose(
            Vector2.Lerp(a.Position, b.Position, t),
            a.Yaw + Angles.Delta(a.Yaw, b.Yaw) * t);
    }

    public static class Angles
    {
        public const float Deg2Rad = MathF.PI / 180f;
        public const float Rad2Deg = 180f / MathF.PI;

        public static float Wrap(float radians)
        {
            var wrapped = radians % (2f * MathF.PI);
            if (wrapped > MathF.PI) wrapped -= 2f * MathF.PI;
            if (wrapped <= -MathF.PI) wrapped += 2f * MathF.PI;
            return wrapped;
        }

        public static float Delta(float from, float to) => Wrap(to - from);
    }
}
