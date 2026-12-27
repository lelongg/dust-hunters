using System;
using System.Numerics;
using System.Threading.Tasks;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.Simulation
{
    public enum FloorStyle
    {
        OakParquet,
        DarkParquet,
        WhiteTiles,
        PatternedRug
    }

    public sealed class SyntheticScene
    {
        public FloorStyle Floor = FloorStyle.OakParquet;
        public float HeadWidth = 0.28f;
        public float HeadLength = 0.12f;
        public float HeadHeight = 0.07f;
        public float HeadBrightness = 38f;
        public bool HeadDetails = true;
        public bool ShowMarker;
        public int MarkerId;
        public float MarkerSize = 0.08f;
        public Vector2 MarkerOffset;
        public float LightGain = 1f;
        public float NoiseSigma = 3f;
        public float Occlusion;
        public float Gloss;
        public int Seed = 1;

        public static CameraModel QuestLikeCamera(int width, int height)
        {
            var focal = 870f * width / 1280f;
            return new CameraModel(focal, focal, width * 0.5f - 0.5f, height * 0.5f - 0.5f);
        }

        public static Pose3 LookAt(Vector3 eye, Vector3 target)
        {
            var forward = Vector3.Normalize(target - eye);
            var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
            var up = Vector3.Cross(forward, right);
            return new Pose3(eye, TagPoseSolver.FromAxes(right, up, forward));
        }

        public void Render(CameraFrame frame, int width, int height, PlanarPose head, float lift) =>
            Render(frame, width, height, head, head, lift, 1);

        public void Render(CameraFrame frame, int width, int height, PlanarPose from, PlanarPose to, float lift, int blurSamples)
        {
            frame.Image.Resize(width, height);
            frame.Camera = QuestLikeCamera(width, height);
            var camera = frame.CameraPose;
            var model = frame.Camera;
            var image = frame.Image;
            var views = new HeadView[blurSamples];
            for (var b = 0; b < blurSamples; b++)
                views[b] = new HeadView(blurSamples == 1 ? to : PlanarPose.Lerp(from, to, (b + 0.5f) / blurSamples), camera.Position, lift);
            var rayX = camera.TransformDirection(new Vector3(1f / model.Fx, 0f, 0f));
            Parallel.For(0, height, y =>
            {
                var random = new Random(Seed * 73856093 ^ y * 19349663 ^ (int)(frame.Time * 1000) * 83492791);
                var rowStart = camera.TransformDirection(model.Ray(0f, y));
                for (var x = 0; x < width; x++)
                {
                    var direction = rowStart + rayX * x;
                    var sum = 0f;
                    for (var b = 0; b < blurSamples; b++)
                        sum += Shade(camera.Position, direction, views[b]);
                    var value = sum / blurSamples * LightGain + Gaussian(random) * NoiseSigma;
                    image[x, y] = (byte)Math.Clamp(value, 0f, 255f);
                }
            });
        }

        readonly struct HeadView
        {
            public readonly Vector3 Origin;
            readonly Vector2 _right;
            readonly Vector2 _forward;

            public HeadView(PlanarPose head, Vector3 eye, float lift)
            {
                _right = head.Right;
                _forward = head.Forward;
                var local = head.InverseTransformPoint(new Vector2(eye.X, eye.Z));
                Origin = new Vector3(local.X, eye.Y - lift, local.Y);
            }

            public Vector3 Ray(Vector3 direction)
            {
                var planar = new Vector2(direction.X, direction.Z);
                return new Vector3(Vector2.Dot(planar, _right), direction.Y, Vector2.Dot(planar, _forward));
            }
        }

        float Shade(Vector3 eye, Vector3 direction, in HeadView view)
        {
            var origin = view.Origin;
            var ray = view.Ray(direction);
            if (HitTube(origin, ray, out var tube)) return tube;
            if (HitBox(origin, ray, out var point, out var top)) return top ? TopSurface(point) : SideSurface(point);
            if (direction.Y >= -1e-4f) return 150f;
            var t = -eye.Y / direction.Y;
            var x = eye.X + direction.X * t;
            var z = eye.Z + direction.Z * t;
            return FloorSurface(x, z) + Gloss * Reflection(x, z, eye);
        }

        static float Reflection(float x, float z, Vector3 eye)
        {
            var dx = x - eye.X * 0.4f - 0.2f;
            var dz = z - eye.Z * 0.4f - 0.9f;
            return 140f * MathF.Exp(-(dx * dx + dz * dz) * 9f);
        }

        bool HitTube(Vector3 origin, Vector3 ray, out float shade)
        {
            shade = 0f;
            var start = new Vector3(0f, HeadHeight * 0.7f, -HeadLength * 0.35f);
            var axis = Vector3.Normalize(new Vector3(0f, 0.75f, -0.66f));
            var toStart = origin - start;
            var a = ray - axis * Vector3.Dot(ray, axis);
            var b = toStart - axis * Vector3.Dot(toStart, axis);
            var qa = Vector3.Dot(a, a);
            var qb = 2f * Vector3.Dot(a, b);
            var qc = Vector3.Dot(b, b) - 0.018f * 0.018f;
            var discriminant = qb * qb - 4f * qa * qc;
            if (discriminant < 0f || qa < 1e-8f) return false;
            var t = (-qb - MathF.Sqrt(discriminant)) / (2f * qa);
            if (t <= 0f) return false;
            var hit = origin + ray * t;
            var along = Vector3.Dot(hit - start, axis);
            if (along < 0f || along > 1.1f) return false;
            shade = 150f + 60f * (hit.X / 0.018f);
            return true;
        }

        bool HitBox(Vector3 origin, Vector3 ray, out Vector3 point, out bool top)
        {
            var half = new Vector3(HeadWidth * 0.5f, HeadHeight * 0.5f, HeadLength * 0.5f);
            var center = new Vector3(0f, HeadHeight * 0.5f, 0f);
            var enter = float.MinValue;
            var exit = float.MaxValue;
            var axis = 0;
            point = default;
            top = false;
            for (var i = 0; i < 3; i++)
            {
                var o = i == 0 ? origin.X - center.X : i == 1 ? origin.Y - center.Y : origin.Z - center.Z;
                var d = i == 0 ? ray.X : i == 1 ? ray.Y : ray.Z;
                var h = i == 0 ? half.X : i == 1 ? half.Y : half.Z;
                if (MathF.Abs(d) < 1e-7f)
                {
                    if (MathF.Abs(o) > h) return false;
                    continue;
                }
                var near = (-h - o) / d;
                var far = (h - o) / d;
                if (near > far) (near, far) = (far, near);
                if (near > enter)
                {
                    enter = near;
                    axis = i;
                }
                exit = MathF.Min(exit, far);
            }
            if (enter > exit || enter <= 0f) return false;
            point = origin + ray * enter;
            top = axis == 1;
            return true;
        }

        float TopSurface(Vector3 point)
        {
            if (Occlusion > 0f && point.X > HeadWidth * (0.5f - Occlusion)) return 175f + 20f * MathF.Sin(point.Z * 160f);
            if (ShowMarker && Marker(point.X - MarkerOffset.X, point.Z - MarkerOffset.Y, out var marker)) return marker;
            if (!HeadDetails) return HeadBrightness;
            var value = HeadBrightness;
            var z = point.Z / HeadLength;
            var x = point.X / HeadWidth;
            if (z > 0.1f && z < 0.34f && MathF.Abs(x) > 0.12f && MathF.Abs(x) < 0.44f)
                value += 28f + 20f * MathF.Sin(point.X * 140f + point.Z * 90f);
            if (MathF.Abs(x) < 0.09f) value += 22f;
            if (x > 0.26f && x < 0.4f && z < -0.2f && z > -0.32f) value += 75f;
            if (MathF.Abs(x) > 0.47f || MathF.Abs(z) > 0.46f) value += 18f;
            return value;
        }

        float SideSurface(Vector3 point) => HeadBrightness * 0.65f + 12f * point.Y / HeadHeight;

        bool Marker(float x, float z, out float value)
        {
            value = 0f;
            var module = MarkerSize / Tag36h11.BorderModules;
            var column = (int)MathF.Floor((x + MarkerSize * 0.5f) / module);
            var row = (int)MathF.Floor((MarkerSize * 0.5f - z) / module);
            if (column < -1 || row < -1 || column > Tag36h11.BorderModules || row > Tag36h11.BorderModules) return false;
            var inside = column >= 0 && row >= 0 && column < Tag36h11.BorderModules && row < Tag36h11.BorderModules;
            value = !inside || Tag36h11.IsWhite(MarkerId, column, row) ? 215f : 28f;
            return true;
        }

        float FloorSurface(float x, float z)
        {
            switch (Floor)
            {
                case FloorStyle.WhiteTiles:
                    return Grout(x, 0.3f) || Grout(z, 0.3f) ? 150f : 205f + 8f * Noise(x * 9f, z * 9f);
                case FloorStyle.PatternedRug:
                    return 130f + (MathF.Abs(Fraction(x / 0.24f + z / 0.24f) - 0.5f) < 0.12f ? -80f : 25f) + 30f * Noise(x * 90f, z * 90f);
                case FloorStyle.DarkParquet:
                    return Planks(x, z) * 0.32f;
                default:
                    return Planks(x, z);
            }
        }

        static float Planks(float x, float z)
        {
            var plank = MathF.Floor(x / 0.09f);
            var shifted = z + Hash(plank, 3f) * 0.7f;
            var board = MathF.Floor(shifted / 0.7f);
            if (Grout(x, 0.09f) || Grout(shifted, 0.7f)) return 78f;
            return 128f + 34f * Hash(plank, board) + 18f * Noise(x * 60f, z * 6f);
        }

        static bool Grout(float value, float period) => Fraction(value / period) * period < 0.003f;

        static float Fraction(float value) => value - MathF.Floor(value);

        static float Hash(float x, float y) => Fraction(MathF.Sin(x * 127.1f + y * 311.7f) * 43758.547f);

        static float Noise(float x, float y)
        {
            var ix = MathF.Floor(x);
            var iy = MathF.Floor(y);
            var fx = x - ix;
            var fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var top = Hash(ix, iy) + (Hash(ix + 1f, iy) - Hash(ix, iy)) * fx;
            var bottom = Hash(ix, iy + 1f) + (Hash(ix + 1f, iy + 1f) - Hash(ix, iy + 1f)) * fx;
            return (top + (bottom - top) * fy) * 2f - 1f;
        }

        static float Gaussian(Random random)
        {
            var u = 1.0 - random.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * random.NextDouble()));
        }
    }
}
