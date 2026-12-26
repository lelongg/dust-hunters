using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.FiducialTracking
{
    public interface IFrameProcessor
    {
        void SetProfile(VacuumProfile profile);
        bool Process(CameraFrame frame, out TrackerSample sample);
    }

    public sealed class MarkerFrameProcessor : IFrameProcessor
    {
        const float CornerNoisePixels = 0.35f;
        const float AmbiguityRatio = 3f;

        readonly TagDetector _detector = new TagDetector();
        readonly TagPoseSolver _solver = new TagPoseSolver();
        readonly List<TagDetection> _detections = new List<TagDetection>(8);
        VacuumProfile _profile = VacuumProfile.Uncalibrated(TrackingMethod.Marker);
        Vector3 _lastWorld;
        double _lastTime = double.NegativeInfinity;
        int _lastEpoch;

        public TagDetection LastDetection { get; private set; }
        public float LastReprojectionError { get; private set; }

        public void SetProfile(VacuumProfile profile) => _profile = profile;

        public bool Process(CameraFrame frame, out TrackerSample sample)
        {
            sample = default;
            if (!frame.Camera.IsValid || !frame.HasSpace) return false;
            if (!FindInPredictedRegion(frame, out var detection) && !FindInFullImage(frame, out detection)) return false;
            if (!_solver.Solve(detection, frame.Camera, _profile.MarkerSize, out var best, out var alternative)) return false;

            var world = Choose(frame.CameraPose, best, alternative, out var error);
            LastDetection = detection;
            LastReprojectionError = error;
            _lastWorld = world.Position;
            _lastTime = frame.Time;
            _lastEpoch = frame.SpaceEpoch;
            var distance = Vector3.Distance(world.Position, frame.CameraPose.Position);
            sample = new TrackerSample(frame.Time, world, Confidence(detection, error),
                distance * CornerNoisePixels / detection.SidePixels, frame.SpaceEpoch, frame.CameraPose.Position);
            return true;
        }

        bool FindInPredictedRegion(CameraFrame frame, out TagDetection detection)
        {
            detection = default;
            var elapsed = frame.Time - _lastTime;
            if (elapsed > 0.4 || elapsed < 0 || frame.SpaceEpoch != _lastEpoch) return false;
            var local = frame.CameraPose.Inverse().TransformPoint(_lastWorld);
            if (!frame.Camera.TryProject(local, out var pixel)) return false;
            var side = _profile.MarkerSize * frame.Camera.Fx / local.Z;
            var radius = side * 1.6f + (float)elapsed * 1.5f * frame.Camera.Fx / local.Z;
            var image = frame.Image;
            if (!image.InBounds(pixel.X, pixel.Y)) return false;
            _detector.Detect(image, PixelRect.Around(pixel, radius, image.Width, image.Height), false, _detections);
            return Select(out detection);
        }

        bool FindInFullImage(CameraFrame frame, out TagDetection detection)
        {
            var image = frame.Image;
            _detector.Detect(image, new PixelRect(0, 0, image.Width, image.Height), true, _detections);
            return Select(out detection);
        }

        bool Select(out TagDetection detection)
        {
            detection = default;
            var found = false;
            foreach (var candidate in _detections)
            {
                if (candidate.Id != _profile.MarkerId) continue;
                if (found && candidate.SidePixels <= detection.SidePixels) continue;
                detection = candidate;
                found = true;
            }
            return found;
        }

        Pose3 Choose(Pose3 camera, TagPoseSolution best, TagPoseSolution alternative, out float error)
        {
            var first = camera * best.Pose;
            error = best.ReprojectionError;
            if (alternative.ReprojectionError > MathF.Max(best.ReprojectionError, 0.05f) * AmbiguityRatio) return first;
            var second = camera * alternative.Pose;
            var expected = _profile.TrackerUpWhenFlat;
            var firstAlignment = ExpectedAlignment(first, expected);
            var secondAlignment = ExpectedAlignment(second, expected);
            if (secondAlignment <= firstAlignment) return first;
            error = alternative.ReprojectionError;
            return second;
        }

        static float ExpectedAlignment(Pose3 tag, Vector3 expectedUp)
        {
            var tilt = tag.Up.Y;
            return -MathF.Abs(MathF.Acos(Math.Clamp(tilt, -1f, 1f)) - MathF.Acos(Math.Clamp(expectedUp.Y, -1f, 1f)));
        }

        static float Confidence(in TagDetection detection, float error)
        {
            var bits = 1f - detection.Hamming * 0.15f;
            var geometry = Math.Clamp(1.2f - error / 1.5f, 0f, 1f);
            var size = Math.Clamp((detection.SidePixels - 10f) / 20f, 0.3f, 1f);
            var contrast = Math.Clamp(detection.Contrast / 50f, 0.4f, 1f);
            return bits * geometry * MathF.Sqrt(size * contrast);
        }
    }
}
