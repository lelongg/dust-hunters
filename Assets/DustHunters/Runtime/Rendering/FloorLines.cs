using System.Collections.Generic;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Runtime.Rendering
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FloorLines : MonoBehaviour
    {
        readonly List<Vector3> _positions = new List<Vector3>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();
        Mesh _mesh;

        public static FloorLines Create(Transform parent, string name, Material material)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var lines = host.AddComponent<FloorLines>();
            host.GetComponent<MeshRenderer>().sharedMaterial = material;
            lines._mesh = new Mesh { name = name };
            lines._mesh.MarkDynamic();
            host.GetComponent<MeshFilter>().sharedMesh = lines._mesh;
            return lines;
        }

        public void Clear()
        {
            _positions.Clear();
            _colors.Clear();
            _uvs.Clear();
            _triangles.Clear();
        }

        public void Segment(Vector3 from, Vector3 to, float width, Color color)
        {
            var direction = to - from;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-8f) return;
            var side = Vector3.Cross(Vector3.up, direction.normalized) * (width * 0.5f);
            var start = _positions.Count;
            _positions.Add(from - side);
            _positions.Add(from + side);
            _positions.Add(to + side);
            _positions.Add(to - side);
            _uvs.Add(new Vector2(0f, 0.5f));
            _uvs.Add(new Vector2(1f, 0.5f));
            _uvs.Add(new Vector2(1f, 0.5f));
            _uvs.Add(new Vector2(0f, 0.5f));
            for (var i = 0; i < 4; i++) _colors.Add(color);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 1);
            _triangles.Add(start);
            _triangles.Add(start + 3);
            _triangles.Add(start + 2);
        }

        public void Path(IReadOnlyList<Num.Vector2> points, bool closed, float width, Color color, float height = 0.008f)
        {
            for (var i = 0; i + 1 < points.Count; i++) Segment(points[i].OnFloor(height), points[i + 1].OnFloor(height), width, color);
            if (closed && points.Count > 2) Segment(points[points.Count - 1].OnFloor(height), points[0].OnFloor(height), width, color);
        }

        public void Hatch(IReadOnlyList<Num.Vector2> polygon, float spacing, float width, Color color, float height = 0.007f)
        {
            Core.Geometry.Polygons.Bounds(polygon, out var min, out var max);
            var crossings = new List<float>();
            for (var offset = min.X + min.Y; offset < max.X + max.Y; offset += spacing)
            {
                crossings.Clear();
                for (var i = 0; i < polygon.Count; i++)
                {
                    var a = polygon[i];
                    var b = polygon[(i + 1) % polygon.Count];
                    var da = a.X + a.Y - offset;
                    var db = b.X + b.Y - offset;
                    if (da < 0f == db < 0f) continue;
                    crossings.Add(Mathf.Lerp(a.X, b.X, da / (da - db)));
                }
                crossings.Sort();
                for (var i = 0; i + 1 < crossings.Count; i += 2)
                    Segment(new Vector3(crossings[i], height, offset - crossings[i]),
                        new Vector3(crossings[i + 1], height, offset - crossings[i + 1]), width, color);
            }
        }

        public void Circle(Vector3 center, float radius, float width, Color color, int segments = 32)
        {
            for (var i = 0; i < segments; i++)
                Segment(center + Point(i, segments) * radius, center + Point(i + 1, segments) * radius, width, color);
        }

        static Vector3 Point(int index, int count)
        {
            var angle = index * Mathf.PI * 2f / count;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        public void Apply()
        {
            _mesh.Clear();
            _mesh.SetVertices(_positions);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();
        }

        void OnDestroy() => Destroy(_mesh);
    }
}
