using System.Collections.Generic;
using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using DustHunters.Runtime;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Meta
{
    public static class SceneRoomReader
    {
        const float OverheadClearance = 0.4f;
        const float DoorDepth = 0.06f;

        const MRUKAnchor.SceneLabels FurnitureLabels =
            MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.OTHER | MRUKAnchor.SceneLabels.STORAGE |
            MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.SCREEN | MRUKAnchor.SceneLabels.LAMP | MRUKAnchor.SceneLabels.PLANT;

        public static RoomModel Read(MRUKRoom source, Pose worldToRoom)
        {
            var room = new RoomModel { Source = RoomSource.SceneApi };
            var floor = source.FloorAnchor;
            foreach (var point in floor.PlaneBoundary2D) room.Outline.Add(ToRoom(floor.transform, new Vector3(point.x, point.y, 0f), worldToRoom).ToPlanar());
            foreach (var anchor in source.Anchors)
            {
                if (anchor.HasAnyLabel(MRUKAnchor.SceneLabels.DOOR_FRAME) && anchor.PlaneRect.HasValue) room.Zones.Add(Door(anchor, worldToRoom));
                else if (anchor.HasAnyLabel(FurnitureLabels) && anchor.VolumeBounds.HasValue) AddFurniture(room, anchor, worldToRoom);
            }
            return room;
        }

        static Vector3 ToRoom(Transform anchor, Vector3 local, Pose worldToRoom) => worldToRoom.TransformPoint(anchor.TransformPoint(local));

        static void AddFurniture(RoomModel room, MRUKAnchor anchor, Pose worldToRoom)
        {
            var bounds = anchor.VolumeBounds.Value;
            var points = new List<Num.Vector2>();
            var bottom = float.MaxValue;
            var top = float.MinValue;
            for (var i = 0; i < 8; i++)
            {
                var sign = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) * 0.5f - 1f);
                var corner = ToRoom(anchor.transform, bounds.center + Vector3.Scale(bounds.extents, sign), worldToRoom);
                points.Add(corner.ToPlanar());
                bottom = Mathf.Min(bottom, corner.y);
                top = Mathf.Max(top, corner.y);
            }
            if (bottom > OverheadClearance) return;
            var hull = new List<Num.Vector2>();
            Polygons.ConvexHull(points, hull);
            if (hull.Count < 3) return;
            room.Zones.Add(new Zone { Kind = ZoneKind.Furniture, Label = anchor.Label.ToString(), Height = top, Polygon = hull });
        }

        static Zone Door(MRUKAnchor anchor, Pose worldToRoom)
        {
            var rect = anchor.PlaneRect.Value;
            return new Zone
            {
                Kind = ZoneKind.Door,
                Label = "DOOR",
                Polygon =
                {
                    ToRoom(anchor.transform, new Vector3(rect.xMin, rect.yMin, -DoorDepth), worldToRoom).ToPlanar(),
                    ToRoom(anchor.transform, new Vector3(rect.xMax, rect.yMin, -DoorDepth), worldToRoom).ToPlanar(),
                    ToRoom(anchor.transform, new Vector3(rect.xMax, rect.yMin, DoorDepth), worldToRoom).ToPlanar(),
                    ToRoom(anchor.transform, new Vector3(rect.xMin, rect.yMin, DoorDepth), worldToRoom).ToPlanar()
                }
            };
        }
    }
}
