using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.Simulation
{
    public static class SimulatedRooms
    {
        public static RoomModel LivingRoom()
        {
            var room = new RoomModel
            {
                Id = new Guid("5d6a2f0e-6c1c-4a51-9b1f-2b8a2f7f1c01"),
                Name = "Salon",
                Source = RoomSource.Simulated,
                Outline = { new Vector2(-2f, -1.5f), new Vector2(2f, -1.5f), new Vector2(2f, 1.5f), new Vector2(0.5f, 1.5f), new Vector2(0.5f, 2.5f), new Vector2(-2f, 2.5f) }
            };
            room.Zones.Add(Box(ZoneKind.Furniture, "COUCH", -1.2f, 2.05f, 1.6f, 0.9f, 0.7f));
            room.Zones.Add(Box(ZoneKind.Furniture, "TABLE", 1.2f, 0.2f, 0.8f, 0.5f, 0.45f));
            room.Zones.Add(Box(ZoneKind.Rug, "RUG", -0.4f, 0.6f, 1.6f, 1.1f, 0f));
            room.Zones.Add(Box(ZoneKind.Stairs, "STAIRS", 1.7f, -1.2f, 0.6f, 0.6f, 0f));
            return room;
        }

        public static Zone Box(ZoneKind kind, string label, float x, float z, float width, float length, float height) => new Zone
        {
            Kind = kind,
            Label = label,
            Height = height,
            Polygon =
            {
                new Vector2(x - width / 2, z - length / 2), new Vector2(x + width / 2, z - length / 2),
                new Vector2(x + width / 2, z + length / 2), new Vector2(x - width / 2, z + length / 2)
            }
        };
    }

    public sealed class VirtualVacuum : IVacuumTracker
    {
        readonly Queue<TrackerSample> _samples = new Queue<TrackerSample>();
        readonly Random _random = new Random(42);
        VacuumProfile _profile = VacuumProfile.Uncalibrated(TrackingMethod.Simulated);

        public float NoiseMeters = 0.003f;
        public float Confidence = 0.95f;

        public TrackingMethod Method => TrackingMethod.Simulated;
        public bool IsAvailable => true;

        public void SetProfile(VacuumProfile profile) => _profile = profile;

        public void Push(double time, PlanarPose head, float lift = 0f, int epoch = 0)
        {
            var noise = new Vector3(Noise(), Noise(), Noise());
            var tracker = head.ToPose3(lift) * _profile.HeadToTracker;
            _samples.Enqueue(new TrackerSample(time, new Pose3(tracker.Position + noise, tracker.Rotation), Confidence, NoiseMeters, epoch));
        }

        public bool TryDequeue(out TrackerSample sample)
        {
            sample = default;
            if (_samples.Count == 0) return false;
            sample = _samples.Dequeue();
            return true;
        }

        float Noise() => ((float)_random.NextDouble() * 2f - 1f) * NoiseMeters;
    }

    public sealed class AutoPilot
    {
        readonly List<Vector2> _waypoints = new List<Vector2>();
        int _next;

        public AutoPilot(FloorGrid grid, float headWidth, float headLength)
        {
            var spacing = headWidth * 0.8f;
            var margin = headLength * 0.4f;
            var min = grid.Min;
            var max = min + grid.Size;
            var upward = true;
            for (var x = min.X + headWidth * 0.5f; x < max.X; x += spacing)
            {
                var column = new List<Vector2>();
                var open = false;
                var last = Vector2.Zero;
                for (var y = min.Y + margin; y < max.Y; y += grid.CellSize)
                {
                    var point = new Vector2(x, y);
                    if (grid.IsAccessible(point))
                    {
                        if (!open) column.Add(point);
                        open = true;
                        last = point;
                    }
                    else if (open)
                    {
                        column.Add(last);
                        open = false;
                    }
                }
                if (open) column.Add(last);
                if (!upward) column.Reverse();
                _waypoints.AddRange(column);
                upward = !upward;
            }
            if (_waypoints.Count > 0) Pose = new PlanarPose(_waypoints[0], 0f);
        }

        public PlanarPose Pose { get; private set; }
        public bool Finished => _next >= _waypoints.Count;

        public PlanarPose Advance(float distance)
        {
            while (distance > 0f && !Finished)
            {
                var delta = _waypoints[_next] - Pose.Position;
                var length = delta.Length();
                if (length <= distance)
                {
                    Pose = new PlanarPose(_waypoints[_next++], Pose.Yaw);
                    distance -= length;
                    continue;
                }
                Pose = new PlanarPose(Pose.Position + delta * (distance / length), Pose.Yaw);
                distance = 0f;
            }
            return Pose;
        }
    }
}
