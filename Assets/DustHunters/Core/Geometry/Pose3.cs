using System.Numerics;

namespace DustHunters.Core.Geometry
{
    public readonly struct Pose3
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public Pose3(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
        }

        public static Pose3 Identity => new Pose3(Vector3.Zero, Quaternion.Identity);

        public Vector3 Forward => Vector3.Transform(Vector3.UnitZ, Rotation);
        public Vector3 Up => Vector3.Transform(Vector3.UnitY, Rotation);
        public Vector3 Right => Vector3.Transform(Vector3.UnitX, Rotation);

        public Vector3 TransformPoint(Vector3 local) => Position + Vector3.Transform(local, Rotation);

        public Vector3 TransformDirection(Vector3 local) => Vector3.Transform(local, Rotation);

        public Pose3 Inverse()
        {
            var inverse = Quaternion.Conjugate(Quaternion.Normalize(Rotation));
            return new Pose3(Vector3.Transform(-Position, inverse), inverse);
        }

        public static Pose3 operator *(Pose3 parent, Pose3 child) =>
            new Pose3(parent.TransformPoint(child.Position), Quaternion.Normalize(parent.Rotation * child.Rotation));
    }
}
