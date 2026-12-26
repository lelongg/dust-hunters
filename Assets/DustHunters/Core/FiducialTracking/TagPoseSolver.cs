using System;
using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.FiducialTracking
{
    public struct TagPoseSolution
    {
        public Pose3 Pose;
        public float ReprojectionError;
    }

    public sealed class TagPoseSolver
    {
        readonly Homography _homography = new Homography();
        readonly double[,] _normal = new double[6, 7];
        readonly double[] _delta = new double[6];
        readonly Vector2[] _pixels = new Vector2[4];
        readonly Vector3[] _corners = new Vector3[4];
        readonly float[] _residuals = new float[8];
        readonly float[] _perturbed = new float[8];
        readonly float[,] _jacobian = new float[8, 6];

        public bool Solve(in TagDetection detection, CameraModel camera, float tagSize,
            out TagPoseSolution best, out TagPoseSolution alternative)
        {
            best = default;
            alternative = default;
            var half = tagSize * 0.5f;
            _corners[0] = new Vector3(-half, 0f, half);
            _corners[1] = new Vector3(half, 0f, half);
            _corners[2] = new Vector3(half, 0f, -half);
            _corners[3] = new Vector3(-half, 0f, -half);
            _pixels[0] = detection.TopLeft;
            _pixels[1] = detection.TopRight;
            _pixels[2] = detection.BottomRight;
            _pixels[3] = detection.BottomLeft;
            if (!InitialPose(camera, half, out var initial)) return false;
            best = Refine(initial, camera);
            alternative = Refine(Mirror(best.Pose), camera);
            if (alternative.ReprojectionError < best.ReprojectionError)
                (best, alternative) = (alternative, best);
            return !float.IsNaN(best.ReprojectionError) && best.Pose.Position.Z > 0.05f;
        }

        bool InitialPose(CameraModel camera, float half, out Pose3 pose)
        {
            pose = Pose3.Identity;
            if (!_homography.FromUnitSquare(_pixels)) return false;
            var right = Column(camera, 0);
            var back = Column(camera, 1);
            var center = Column(camera, 2);
            var scale = 2f / (right.Length() + back.Length());
            if (center.Z < 0f) scale = -scale;
            var position = center * scale * half;
            right = Vector3.Normalize(right * scale);
            var forward = -back * scale;
            forward = Vector3.Normalize(forward - right * Vector3.Dot(forward, right));
            var up = Vector3.Cross(forward, right);
            pose = new Pose3(position, FromAxes(right, up, forward));
            return !float.IsNaN(position.X) && !float.IsNaN(pose.Rotation.W);
        }

        Vector3 Column(CameraModel camera, int column)
        {
            var w = (float)_homography[2, column];
            return new Vector3(
                ((float)_homography[0, column] - camera.Cx * w) / camera.Fx,
                -((float)_homography[1, column] - camera.Cy * w) / camera.Fy,
                w);
        }

        public static Quaternion FromAxes(Vector3 right, Vector3 up, Vector3 forward) =>
            Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                right.X, right.Y, right.Z, 0f,
                up.X, up.Y, up.Z, 0f,
                forward.X, forward.Y, forward.Z, 0f,
                0f, 0f, 0f, 1f)));

        static Pose3 Mirror(Pose3 pose)
        {
            var view = Vector3.Normalize(pose.Position);
            var up = pose.Up;
            var mirroredUp = Vector3.Normalize(2f * Vector3.Dot(up, view) * view - up);
            var axis = Vector3.Cross(up, mirroredUp);
            var sine = axis.Length();
            if (sine < 1e-4f) return pose;
            var angle = MathF.Atan2(sine, Vector3.Dot(up, mirroredUp));
            return new Pose3(pose.Position,
                Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis / sine, angle) * pose.Rotation));
        }

        TagPoseSolution Refine(Pose3 pose, CameraModel camera)
        {
            var error = Residuals(pose, camera, _residuals);
            var damping = 1e-3;
            for (var iteration = 0; iteration < 12 && damping < 1e6; iteration++)
            {
                for (var p = 0; p < 6; p++)
                {
                    const float step = 1e-4f;
                    Residuals(Perturb(pose, p, step), camera, _perturbed);
                    for (var r = 0; r < 8; r++) _jacobian[r, p] = (_perturbed[r] - _residuals[r]) / step;
                }
                for (var row = 0; row < 6; row++)
                {
                    for (var column = 0; column < 6; column++)
                    {
                        var sum = 0.0;
                        for (var r = 0; r < 8; r++) sum += (double)_jacobian[r, row] * _jacobian[r, column];
                        _normal[row, column] = row == column ? sum * (1 + damping) + 1e-9 : sum;
                    }
                    var rhs = 0.0;
                    for (var r = 0; r < 8; r++) rhs -= (double)_jacobian[r, row] * _residuals[r];
                    _normal[row, 6] = rhs;
                }
                if (!LinearSolver.Solve(_normal, 6, _delta)) break;
                var candidate = pose;
                for (var p = 0; p < 6; p++) candidate = Perturb(candidate, p, (float)_delta[p]);
                var candidateError = Residuals(candidate, camera, _perturbed);
                if (candidateError < error)
                {
                    var converged = error - candidateError < 1e-5f;
                    pose = candidate;
                    error = candidateError;
                    Array.Copy(_perturbed, _residuals, 8);
                    damping *= 0.2;
                    if (converged) break;
                }
                else
                {
                    damping *= 8;
                }
            }
            return new TagPoseSolution { Pose = pose, ReprojectionError = error };
        }

        static Pose3 Perturb(Pose3 pose, int parameter, float amount)
        {
            if (parameter < 3)
            {
                var translation = parameter == 0 ? Vector3.UnitX : parameter == 1 ? Vector3.UnitY : Vector3.UnitZ;
                return new Pose3(pose.Position + translation * amount, pose.Rotation);
            }
            var axis = parameter == 3 ? Vector3.UnitX : parameter == 4 ? Vector3.UnitY : Vector3.UnitZ;
            return new Pose3(pose.Position,
                Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, amount) * pose.Rotation));
        }

        float Residuals(Pose3 pose, CameraModel camera, float[] output)
        {
            var sum = 0f;
            for (var i = 0; i < 4; i++)
            {
                var point = pose.TransformPoint(_corners[i]);
                if (!camera.TryProject(point, out var pixel)) return float.MaxValue;
                var delta = pixel - _pixels[i];
                output[i * 2] = delta.X;
                output[i * 2 + 1] = delta.Y;
                sum += delta.LengthSquared();
            }
            return MathF.Sqrt(sum / 4f);
        }
    }
}
