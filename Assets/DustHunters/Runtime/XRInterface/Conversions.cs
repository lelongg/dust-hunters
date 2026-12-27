using DustHunters.Core.Geometry;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Runtime
{
    public static class Conversions
    {
        public static Vector3 ToUnity(this Num.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public static Vector2 ToUnity(this Num.Vector2 v) => new Vector2(v.X, v.Y);
        public static Quaternion ToUnity(this Num.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
        public static Pose ToUnity(this Pose3 pose) => new Pose(pose.Position.ToUnity(), pose.Rotation.ToUnity());
        public static Vector3 OnFloor(this Num.Vector2 v, float height = 0f) => new Vector3(v.X, height, v.Y);

        public static Num.Vector3 ToCore(this Vector3 v) => new Num.Vector3(v.x, v.y, v.z);
        public static Num.Quaternion ToCore(this Quaternion q) => new Num.Quaternion(q.x, q.y, q.z, q.w);
        public static Pose3 ToCore(this Pose pose) => new Pose3(pose.position.ToCore(), pose.rotation.ToCore());
        public static Num.Vector2 ToPlanar(this Vector3 v) => new Num.Vector2(v.x, v.z);

        public static Pose Inverse(this Pose pose)
        {
            var rotation = Quaternion.Inverse(pose.rotation);
            return new Pose(rotation * -pose.position, rotation);
        }

        public static Pose Multiply(this Pose parent, Pose child) =>
            new Pose(parent.position + parent.rotation * child.position, parent.rotation * child.rotation);

        public static Vector3 TransformPoint(this Pose pose, Vector3 local) => pose.position + pose.rotation * local;
    }
}
