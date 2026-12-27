using System.Collections.Generic;
using DustHunters.Core.SpatialMapping;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Runtime.Rendering
{
    public sealed class RoomView : MonoBehaviour
    {
        static readonly Color Outline = new Color(0.18f, 0.95f, 0.86f, 0.75f);
        static readonly Color Excluded = new Color(1f, 0.68f, 0.18f, 0.8f);
        static readonly Color Hazard = new Color(1f, 0.38f, 0.32f, 0.95f);
        static readonly Color Rug = new Color(0.68f, 0.42f, 1f, 0.7f);
        static readonly Color Door = new Color(1f, 1f, 1f, 0.6f);

        readonly List<GameObject> _occluders = new List<GameObject>();
        FloorLines _zones;
        FloorLines _draft;
        Material _occluder;

        public static RoomView Create(Transform parent, Material lines)
        {
            var host = new GameObject("Room");
            host.transform.SetParent(parent, false);
            var view = host.AddComponent<RoomView>();
            view._zones = FloorLines.Create(host.transform, "Zones", lines);
            view._draft = FloorLines.Create(host.transform, "Draft", lines);
            view._occluder = Materials.Create("Occluder");
            return view;
        }

        public void Bind(RoomModel room)
        {
            foreach (var occluder in _occluders)
            {
                Destroy(occluder.GetComponent<MeshFilter>().sharedMesh);
                Destroy(occluder);
            }
            _occluders.Clear();
            _zones.Clear();
            if (room != null)
            {
                _zones.Path(room.Outline, true, 0.014f, Outline);
                foreach (var zone in room.Zones)
                {
                    var color = ColorOf(zone.Kind);
                    _zones.Path(zone.Polygon, true, zone.IsHazard ? 0.02f : 0.01f, color);
                    if (zone.Kind == ZoneKind.Excluded || zone.Kind == ZoneKind.Stairs) _zones.Hatch(zone.Polygon, 0.14f, 0.006f, color);
                    if (zone.Kind == ZoneKind.Furniture && zone.Height > 0.05f) AddOccluder(zone);
                }
            }
            _zones.Apply();
        }

        public void SetZonesVisible(bool visible) => _zones.gameObject.SetActive(visible);

        public void DrawDraft(IReadOnlyList<Num.Vector2> points, Vector3? cursor, bool closed, ZoneKind? kind)
        {
            var color = kind.HasValue ? ColorOf(kind.Value) : Outline;
            _draft.Clear();
            _draft.Path(points, closed, 0.012f, color, 0.012f);
            foreach (var point in points) _draft.Circle(point.OnFloor(0.013f), 0.03f, 0.008f, color, 16);
            if (cursor.HasValue)
            {
                var position = cursor.Value + Vector3.up * 0.014f;
                if (points.Count > 0) _draft.Segment(points[points.Count - 1].OnFloor(0.012f), position, 0.006f, color);
                _draft.Circle(position, 0.022f, 0.006f, Color.white, 16);
                _draft.Circle(position, 0.004f, 0.006f, Color.white, 8);
            }
            _draft.Apply();
        }

        public void ClearDraft()
        {
            _draft.Clear();
            _draft.Apply();
        }

        static Color ColorOf(ZoneKind kind) => kind switch
        {
            ZoneKind.Stairs => Hazard,
            ZoneKind.Rug => Rug,
            ZoneKind.Door => Door,
            _ => Excluded
        };

        void AddOccluder(Zone zone)
        {
            var count = zone.Polygon.Count;
            var vertices = new Vector3[count * 2];
            var triangles = new List<int>();
            for (var i = 0; i < count; i++)
            {
                vertices[i] = zone.Polygon[i].OnFloor(0.01f);
                vertices[i + count] = zone.Polygon[i].OnFloor(zone.Height);
                var next = (i + 1) % count;
                triangles.AddRange(new[] { i, i + count, next, next, i + count, next + count });
                if (i > 0 && i + 1 < count) triangles.AddRange(new[] { count, count + i, count + i + 1 });
            }
            var mesh = new Mesh { name = zone.Label };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var host = new GameObject("Occluder " + zone.Label);
            host.transform.SetParent(transform, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            host.AddComponent<MeshRenderer>().sharedMaterial = _occluder;
            _occluders.Add(host);
        }

        void OnDestroy() => Destroy(_occluder);
    }
}
