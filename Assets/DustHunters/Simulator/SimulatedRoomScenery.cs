using System.Collections.Generic;
using DustHunters.Core.SpatialMapping;
using DustHunters.Runtime;
using UnityEngine;

namespace DustHunters.Simulator
{
    public sealed class SimulatedRoomScenery : MonoBehaviour
    {
        const float WallHeight = 2.4f;

        readonly List<Material> _materials = new List<Material>();
        Transform _vacuum;

        public static SimulatedRoomScenery Create(Transform parent, RoomModel room)
        {
            var host = new GameObject("Simulated Room");
            host.transform.SetParent(parent, false);
            var scenery = host.AddComponent<SimulatedRoomScenery>();
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(host.transform, false);
            light.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            light.type = LightType.Directional;
            light.intensity = 1.1f;

            Core.Geometry.Polygons.Bounds(room.Outline, out var min, out var max);
            var size = max - min;
            var center = (min + max) * 0.5f;
            scenery.Box("Floor", center.OnFloor(-0.055f), new Vector3(size.X, 0.1f, size.Y), new Color(0.62f, 0.47f, 0.33f));
            for (var i = 0; i < room.Outline.Count; i++)
            {
                var from = room.Outline[i].OnFloor();
                var to = room.Outline[(i + 1) % room.Outline.Count].OnFloor();
                var wall = scenery.Box("Wall", (from + to) * 0.5f + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(0.04f, WallHeight, Vector3.Distance(from, to)), new Color(0.83f, 0.84f, 0.8f));
                wall.rotation = Quaternion.LookRotation(to - from);
            }
            foreach (var zone in room.Zones) scenery.AddZone(zone);
            scenery._vacuum = scenery.Box("Vacuum head", Vector3.zero, Vector3.one, new Color(0.15f, 0.16f, 0.18f));
            var tube = scenery.Box("Tube", Vector3.zero, Vector3.one, new Color(0.5f, 0.52f, 0.55f));
            tube.SetParent(scenery._vacuum, false);
            tube.localPosition = new Vector3(0f, 4f, -2.6f);
            tube.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            tube.localScale = new Vector3(0.13f, 9f, 0.3f);
            return scenery;
        }

        void AddZone(Zone zone)
        {
            Core.Geometry.Polygons.Bounds(zone.Polygon, out var min, out var max);
            var size = max - min;
            var height = Mathf.Max(0.004f, zone.Height);
            var color = zone.Kind == ZoneKind.Rug ? new Color(0.35f, 0.4f, 0.52f)
                : zone.Kind == ZoneKind.Stairs ? new Color(0.2f, 0.14f, 0.1f)
                : new Color(0.58f, 0.55f, 0.5f);
            Box(zone.Label, ((min + max) * 0.5f).OnFloor(height * 0.5f - 0.003f), new Vector3(size.X, height, size.Y), color);
        }

        Transform Box(string label, Vector3 position, Vector3 scale, Color color)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            var material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { color = color };
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            _materials.Add(material);
            return box.transform;
        }

        public void PlaceVacuum(Pose head, float width, float length)
        {
            _vacuum.SetPositionAndRotation(head.position + Vector3.up * 0.035f, head.rotation);
            _vacuum.localScale = new Vector3(width, 0.07f, length);
        }

        void OnDestroy()
        {
            foreach (var material in _materials) Destroy(material);
        }
    }
}
