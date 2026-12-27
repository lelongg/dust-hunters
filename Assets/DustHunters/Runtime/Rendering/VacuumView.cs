using DustHunters.Core.Geometry;
using DustHunters.Core.VacuumTracking;
using UnityEngine;

namespace DustHunters.Runtime.Rendering
{
    public sealed class VacuumView : MonoBehaviour
    {
        static readonly Color Tracking = new Color(0.18f, 0.95f, 0.86f, 0.95f);
        static readonly Color Warning = new Color(1f, 0.68f, 0.18f, 0.95f);
        static readonly Color Lost = new Color(1f, 0.38f, 0.32f, 0.95f);

        FloorLines _outline;
        FloorLines _hologram;
        Material _material;
        float _width;
        float _length;
        TrackingStatus _status;
        bool _built;

        public bool ShowOutline { get; set; } = true;

        public static VacuumView Create(Transform parent, Material material)
        {
            var host = new GameObject("Vacuum");
            host.transform.SetParent(parent, false);
            var view = host.AddComponent<VacuumView>();
            view._material = material;
            view._outline = FloorLines.Create(host.transform, "Outline", material);
            view._hologram = FloorLines.Create(host.transform, "Hologram", material);
            view._outline.gameObject.SetActive(false);
            view._hologram.gameObject.SetActive(false);
            return view;
        }

        public void Draw(in HeadState head, float width, float length)
        {
            var visible = ShowOutline && head.Status != TrackingStatus.Lost;
            if (_outline.gameObject.activeSelf != visible) _outline.gameObject.SetActive(visible);
            if (!visible) return;
            if (!_built || _status != head.Status || _width != width || _length != length)
            {
                _built = true;
                _status = head.Status;
                _width = width;
                _length = length;
                Build(_outline, width, length, ColorOf(head.Status), 0.006f, head.Status == TrackingStatus.Tracking);
            }
            Place(_outline.transform, head.Pose);
        }

        public void ShowHologram(PlanarPose pose, float width, float length, bool ready)
        {
            Build(_hologram, width, length, ready ? Tracking : Warning, 0.009f, true);
            Place(_hologram.transform, pose);
            _hologram.gameObject.SetActive(true);
        }

        public void HideHologram() => _hologram.gameObject.SetActive(false);

        public static Color ColorOf(TrackingStatus status) =>
            status == TrackingStatus.Tracking ? Tracking : status == TrackingStatus.Lost ? Lost : Warning;

        static void Place(Transform target, PlanarPose pose)
        {
            target.localPosition = pose.Position.OnFloor(0.006f);
            target.localRotation = Quaternion.Euler(0f, pose.Yaw * Mathf.Rad2Deg, 0f);
        }

        static void Build(FloorLines lines, float width, float length, Color color, float stroke, bool arrow)
        {
            lines.Clear();
            var x = width * 0.5f + 0.012f;
            var z = length * 0.5f + 0.012f;
            var corner = Mathf.Min(x, z) * 0.6f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var point = new Vector3(sx * x, 0f, sz * z);
                lines.Segment(point, point - new Vector3(sx * corner, 0f, 0f), stroke, color);
                lines.Segment(point, point - new Vector3(0f, 0f, sz * corner), stroke, color);
            }
            var faint = color;
            faint.a *= 0.35f;
            lines.Segment(new Vector3(-x, 0f, z), new Vector3(x, 0f, z), stroke * 0.5f, faint);
            lines.Segment(new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z), stroke * 0.5f, faint);
            if (arrow)
            {
                var tip = new Vector3(0f, 0f, z + 0.065f);
                lines.Segment(new Vector3(-0.03f, 0f, z + 0.03f), tip, stroke, color);
                lines.Segment(new Vector3(0.03f, 0f, z + 0.03f), tip, stroke, color);
            }
            lines.Apply();
        }
    }
}
