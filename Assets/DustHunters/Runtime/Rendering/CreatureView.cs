using System.Collections.Generic;
using DustHunters.Core.CreatureSystem;
using UnityEngine;

namespace DustHunters.Runtime.Rendering
{
    public sealed class CreatureView : MonoBehaviour
    {
        const float CaptureSeconds = 0.75f;
        const float DetailDistance = 1.8f;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AnimationId = Shader.PropertyToID("_Animation");

        sealed class Avatar
        {
            public GameObject Root;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MeshRenderer Shadow;
            public Mesh High;
            public Mesh Low;
            public float Yaw;
            public float Roll;
            public float Startle;
            public Vector3 Last;
        }

        readonly List<Avatar> _pool = new List<Avatar>();
        MaterialPropertyBlock _properties;
        Material _body;
        Material _shadow;
        CreatureSimulation _simulation;

        public static CreatureView Create(Transform parent)
        {
            var host = new GameObject("Creatures");
            host.transform.SetParent(parent, false);
            var view = host.AddComponent<CreatureView>();
            view._properties = new MaterialPropertyBlock();
            view._body = Materials.Create("Creature");
            view._shadow = Materials.Create("Shadow");
            for (var i = 0; i < CreatureSimulation.MaxActive; i++) view._pool.Add(view.CreateAvatar());
            return view;
        }

        Avatar CreateAvatar()
        {
            var root = new GameObject("Creature");
            root.transform.SetParent(transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            shadow.AddComponent<MeshFilter>().sharedMesh = Meshes.FloorQuad;
            var avatar = new Avatar
            {
                Root = root,
                Filter = body.AddComponent<MeshFilter>(),
                Renderer = body.AddComponent<MeshRenderer>(),
                Shadow = shadow.AddComponent<MeshRenderer>()
            };
            avatar.Renderer.sharedMaterial = _body;
            avatar.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            avatar.Shadow.sharedMaterial = _shadow;
            _properties.SetVector(TintId, new Vector4(0f, 0f, 0f, 0.45f));
            avatar.Shadow.SetPropertyBlock(_properties);
            root.SetActive(false);
            return avatar;
        }

        public void Bind(CreatureSimulation simulation)
        {
            _simulation = simulation;
            foreach (var avatar in _pool)
            {
                avatar.Root.SetActive(false);
                avatar.High = null;
            }
        }

        public void Draw(Vector3 viewer, double time)
        {
            if (_simulation == null) return;
            var creatures = _simulation.Creatures;
            var slot = 0;
            foreach (var creature in creatures)
            {
                var captured = creature.State == CreatureState.Captured;
                var progress = captured ? (float)(time - creature.CapturedTime) / CaptureSeconds : 0f;
                if (progress >= 1f || slot >= _pool.Count) continue;
                Pose(_pool[slot++], creature, viewer, time, captured, progress);
            }
            for (; slot < _pool.Count; slot++) _pool[slot].Root.SetActive(false);
        }

        void Pose(Avatar avatar, Creature creature, Vector3 viewer, double time, bool captured, float progress)
        {
            var species = creature.Species;
            var high = Meshes.Creature(species.Id, creature.Variant, true);
            var position = creature.Position.OnFloor();
            if (avatar.High != high || !avatar.Root.activeSelf)
            {
                avatar.High = high;
                avatar.Low = Meshes.Creature(species.Id, creature.Variant, false);
                avatar.Yaw = creature.Yaw * Mathf.Rad2Deg;
                avatar.Last = position;
                avatar.Root.SetActive(true);
            }
            var distance = Vector3.Distance(viewer, transform.TransformPoint(position));
            avatar.Filter.sharedMesh = distance < DetailDistance ? avatar.High : avatar.Low;

            var speed = (position - avatar.Last).magnitude / Mathf.Max(1e-4f, Time.deltaTime);
            avatar.Last = position;
            avatar.Yaw = Mathf.LerpAngle(avatar.Yaw, creature.Yaw * Mathf.Rad2Deg, 1f - Mathf.Exp(-6f * Time.deltaTime));
            avatar.Startle = Mathf.MoveTowards(avatar.Startle, creature.State == CreatureState.Startled ? 1f : 0f, Time.deltaTime * 5f);
            var clock = (float)(time % 1000.0) + creature.Id * 1.7f;
            var breath = Mathf.Sin(clock * 2.2f) * 0.03f;
            var hop = species.Behaviour == CreatureBehaviour.Rolling ? Mathf.Abs(Mathf.Sin(clock * 7f)) * Mathf.Clamp01(speed * 12f) * 0.018f : 0f;
            hop += Mathf.Sin(avatar.Startle * Mathf.PI) * 0.03f;
            var tremble = avatar.Startle * Mathf.Sin(clock * 55f) * 3f;
            var scale = species.Size;
            var tilt = Quaternion.identity;

            if (captured)
            {
                var eased = progress * progress;
                position = Vector3.Lerp(position, creature.CapturedAt.OnFloor(0.03f), eased) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.09f);
                scale *= 1f - eased;
                tilt = Quaternion.Euler(eased * 200f, eased * 720f, 0f);
            }
            var body = avatar.Filter.transform;
            avatar.Root.transform.localPosition = position;
            avatar.Root.transform.localRotation = Quaternion.Euler(0f, avatar.Yaw + tremble, 0f);
            body.localPosition = new Vector3(0f, hop, 0f);
            body.localRotation = tilt;
            var squash = 1f + breath - avatar.Startle * 0.12f;
            body.localScale = new Vector3(scale / Mathf.Sqrt(squash), scale * squash, scale / Mathf.Sqrt(squash));
            avatar.Shadow.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            avatar.Shadow.transform.localScale = Vector3.one * (scale * 2.8f);
            avatar.Shadow.enabled = !captured;

            var walking = 1f + Mathf.Clamp01(speed * 20f) * 4f;
            _properties.SetVector(TintId, Vector4.one);
            _properties.SetVector(AnimationId, new Vector4(creature.Id * 1.7f, captured ? 1f - progress : avatar.Startle * 0.35f, 0f, walking));
            avatar.Renderer.SetPropertyBlock(_properties);
        }

        void OnDestroy()
        {
            Destroy(_body);
            Destroy(_shadow);
        }
    }
}
