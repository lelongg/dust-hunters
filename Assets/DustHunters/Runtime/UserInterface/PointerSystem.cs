using System.Collections.Generic;
using DustHunters.Runtime.Rendering;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Runtime.UserInterface
{
    public sealed class PointerSystem : MonoBehaviour
    {
        const float TouchHeight = 0.1f;
        const float PressCooldown = 0.18f;
        const float RayLength = 0.6f;

        readonly List<Panel> _panels = new List<Panel>();
        readonly bool[] _pressed = new bool[XrPlatform.HandCount];
        readonly float[] _lastPress = new float[XrPlatform.HandCount];
        readonly LineRenderer[] _rays = new LineRenderer[XrPlatform.HandCount];
        readonly Transform[] _cursors = new Transform[XrPlatform.HandCount];
        XrPlatform _platform;
        Transform _room;
        int _activeHand = 1;

        public bool FloorHovered { get; private set; }
        public bool FloorPressed { get; private set; }
        public bool FloorTouched { get; private set; }
        public Vector3 FloorPoint { get; private set; }
        public Vector3 WorldTip { get; private set; }
        public bool WorldPressed { get; private set; }
        public int ActiveHand => _activeHand;
        public int IgnoredHand { get; set; } = -1;

        public Num.Vector2 FloorPlanar => FloorPoint.ToPlanar();

        public static PointerSystem Create(XrPlatform platform, Transform room)
        {
            var host = new GameObject("Pointers");
            var system = host.AddComponent<PointerSystem>();
            system._platform = platform;
            system._room = room;
            var line = Materials.Create("Line");
            var spark = Materials.Create("Spark");
            for (var i = 0; i < XrPlatform.HandCount; i++)
            {
                var ray = new GameObject("Ray " + i).AddComponent<LineRenderer>();
                ray.transform.SetParent(host.transform, false);
                ray.sharedMaterial = line;
                ray.positionCount = 2;
                ray.startWidth = 0.004f;
                ray.endWidth = 0.001f;
                ray.textureMode = LineTextureMode.Stretch;
                ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ray.startColor = new Color(0.5f, 1f, 0.95f, 0.8f);
                ray.endColor = new Color(0.5f, 1f, 0.95f, 0.1f);
                system._rays[i] = ray;
                var cursor = new GameObject("Cursor " + i);
                cursor.transform.SetParent(host.transform, false);
                cursor.transform.localScale = Vector3.one * 0.018f;
                cursor.AddComponent<MeshFilter>().sharedMesh = Meshes.Quad;
                cursor.AddComponent<MeshRenderer>().sharedMaterial = spark;
                system._cursors[i] = cursor.transform;
            }
            return system;
        }

        public void Add(Panel panel) => _panels.Add(panel);
        public void Remove(Panel panel) => _panels.Remove(panel);

        public void Tick(bool showRays)
        {
            FloorHovered = false;
            FloorPressed = false;
            FloorTouched = false;
            WorldPressed = false;
            for (var hand = 0; hand < XrPlatform.HandCount; hand++) TickHand(hand, showRays);
        }

        void TickHand(int hand, bool showRays)
        {
            var pointer = hand == IgnoredHand ? default : _platform.ReadPointer(hand);
            var down = pointer.Active && pointer.Pressed && !_pressed[hand] && Time.unscaledTime - _lastPress[hand] > PressCooldown;
            _pressed[hand] = pointer.Active && pointer.Pressed;
            if (down)
            {
                _lastPress[hand] = Time.unscaledTime;
                _activeHand = hand;
            }

            var length = RayLength;
            Panel hitPanel = null;
            PanelButton button = null;
            if (pointer.Active)
            {
                var nearest = float.MaxValue;
                foreach (var panel in _panels)
                {
                    if (!panel.Raycast(pointer.Ray, out var distance, out var candidate) || distance >= nearest) continue;
                    nearest = distance;
                    hitPanel = panel;
                    button = candidate;
                }
                if (hitPanel != null) length = nearest;
            }

            if (hitPanel != null)
            {
                hitPanel.Hover(button);
                if (down && button != null)
                {
                    _platform.Haptic(hand, 0.5f, 0.03f);
                    hitPanel.Press(button);
                }
            }
            else if (pointer.Active && hand == _activeHand)
            {
                WorldTip = pointer.Tip;
                WorldPressed = down;
                TickFloor(pointer, down, ref length);
            }

            var visible = pointer.Active && (showRays || hitPanel != null);
            _rays[hand].enabled = visible;
            _cursors[hand].gameObject.SetActive(hitPanel != null);
            if (!visible) return;
            _rays[hand].SetPosition(0, pointer.Ray.origin);
            _rays[hand].SetPosition(1, pointer.Ray.GetPoint(length));
            if (hitPanel == null) return;
            _cursors[hand].position = pointer.Ray.GetPoint(length - 0.004f);
            _cursors[hand].rotation = hitPanel.transform.rotation;
        }

        void TickFloor(in PointerState pointer, bool down, ref float length)
        {
            var tip = _room.InverseTransformPoint(pointer.Tip);
            if (tip.y < TouchHeight && tip.y > -TouchHeight)
            {
                FloorPoint = new Vector3(tip.x, 0f, tip.z);
                FloorTouched = true;
            }
            else
            {
                var origin = _room.InverseTransformPoint(pointer.Ray.origin);
                var direction = _room.InverseTransformDirection(pointer.Ray.direction);
                if (direction.y > -0.05f) return;
                var distance = -origin.y / direction.y;
                if (distance < 0f || distance > 8f) return;
                FloorPoint = origin + direction * distance;
                length = distance;
            }
            FloorHovered = true;
            FloorPressed = down;
        }
    }
}
