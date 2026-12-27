using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.SpatialMapping
{
    public enum ZoneKind : byte
    {
        Furniture = 0,
        Rug = 1,
        Excluded = 2,
        Stairs = 3,
        Door = 4
    }

    public enum RoomSource : byte
    {
        SceneApi = 0,
        Manual = 1,
        Simulated = 2
    }

    public sealed class Zone
    {
        public ZoneKind Kind;
        public string Label = "";
        public List<Vector2> Polygon = new List<Vector2>();
        public float Height;
        public bool UserDefined;

        public bool BlocksCleaning => Kind == ZoneKind.Furniture || Kind == ZoneKind.Excluded || Kind == ZoneKind.Stairs;
        public bool IsHazard => Kind == ZoneKind.Stairs;
    }

    public sealed class RoomModel
    {
        public Guid Id = Guid.NewGuid();
        public string Name = "";
        public RoomSource Source;
        public float MappingConfidence = 1f;
        public List<Vector2> Outline = new List<Vector2>();
        public List<Zone> Zones = new List<Zone>();

        public bool IsValid => Outline.Count >= 3 && Polygons.Area(Outline) > 0.25f;

        public void MergeUserZones(RoomModel previous)
        {
            foreach (var zone in previous.Zones)
                if (zone.UserDefined)
                    Zones.Add(zone);
        }

        public float DistanceToHazard(Vector2 point)
        {
            var best = float.MaxValue;
            foreach (var zone in Zones)
                if (zone.IsHazard && zone.Polygon.Count >= 3)
                    best = MathF.Min(best, Polygons.DistanceTo(zone.Polygon, point));
            return best;
        }
    }
}
