using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.FiducialTracking
{
    public readonly struct CameraModel
    {
        public readonly float Fx;
        public readonly float Fy;
        public readonly float Cx;
        public readonly float Cy;

        public CameraModel(float fx, float fy, float cx, float cy)
        {
            Fx = fx;
            Fy = fy;
            Cx = cx;
            Cy = cy;
        }

        public bool IsValid => Fx > 1f && Fy > 1f;

        public Vector3 Ray(float x, float y) => new Vector3((x - Cx) / Fx, (Cy - y) / Fy, 1f);

        public bool TryProject(Vector3 local, out Vector2 pixel)
        {
            if (local.Z < 0.05f)
            {
                pixel = default;
                return false;
            }
            pixel = new Vector2(Cx + Fx * local.X / local.Z, Cy - Fy * local.Y / local.Z);
            return true;
        }

        public static CameraModel FromCornerRays(Vector3 left, Vector3 right, Vector3 bottom, Vector3 top, int width, int height)
        {
            var xl = left.X / left.Z;
            var xr = right.X / right.Z;
            var yb = bottom.Y / bottom.Z;
            var yt = top.Y / top.Z;
            var fx = width / (xr - xl);
            var fy = height / (yt - yb);
            return new CameraModel(fx, fy, -xl * fx - 0.5f, yt * fy - 0.5f);
        }
    }

    public sealed class CameraFrame
    {
        public readonly GrayImage Image = new GrayImage(1280, 960);
        public CameraModel Camera;
        public Pose3 CameraPose;
        public double Time;
        public int SpaceEpoch;
        public bool HasSpace;
    }
}
