using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.VacuumTracking
{
    public sealed class VacuumProfile
    {
        public const float DefaultMarkerSize = 0.08f;

        public string Name = "";
        public TrackingMethod Method = TrackingMethod.Marker;
        public float Width = 0.28f;
        public float Length = 0.12f;
        public Pose3 TrackerToHead = Pose3.Identity;
        public Pose3 HeadToTracker = Pose3.Identity;
        public int MarkerId;
        public float MarkerSize = DefaultMarkerSize;
        public float ResidualMeters;
        public bool Calibrated;
        public MarkerlessTracking.HeadTemplate Template;

        Vector2[] _footprint;
        float _footprintWidth;
        float _footprintLength;

        public IReadOnlyList<Vector2> Footprint
        {
            get
            {
                if (_footprint == null || _footprintWidth != Width || _footprintLength != Length)
                {
                    _footprint = Polygons.Rectangle(Width, Length);
                    _footprintWidth = Width;
                    _footprintLength = Length;
                }
                return _footprint;
            }
        }

        public float TrackerHeight => HeadToTracker.Position.Y;
        public Vector3 TrackerUpWhenFlat => HeadToTracker.Up;

        public void SetHeadToTracker(Pose3 headToTracker)
        {
            HeadToTracker = headToTracker;
            TrackerToHead = headToTracker.Inverse();
        }

        public static VacuumProfile Uncalibrated(TrackingMethod method)
        {
            var profile = new VacuumProfile { Method = method };
            profile.SetHeadToTracker(new Pose3(new Vector3(0f, 0.07f, 0f), Quaternion.Identity));
            return profile;
        }

        public bool HasPlausibleSize =>
            Width >= 0.08f && Width <= 0.6f && Length >= 0.03f && Length <= 0.5f && !float.IsNaN(Width + Length);
    }
}
