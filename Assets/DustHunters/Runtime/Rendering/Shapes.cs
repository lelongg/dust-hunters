using System.Collections.Generic;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.Shapes;
using UnityEngine;

namespace DustHunters.Runtime.Rendering
{
    public static class Meshes
    {
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();
        static Mesh _quad;
        static Mesh _floorQuad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cache.Clear();
            _quad = null;
            _floorQuad = null;
        }

        public static Mesh Creature(string species, int variant, bool detailed)
        {
            var key = species + variant + (detailed ? "-high" : "-low");
            if (!Cache.TryGetValue(key, out var mesh))
                Cache[key] = mesh = Build(key, CreatureShapes.Create(species, variant, detailed));
            return mesh;
        }

        public static Mesh Contamination(ContaminationKind kind)
        {
            var key = "contamination-" + kind;
            if (!Cache.TryGetValue(key, out var mesh)) Cache[key] = mesh = Build(key, ContaminationShapes.Create(kind));
            return mesh;
        }

        public static Mesh Quad => _quad ? _quad : _quad = Plane("Quad", Vector3.right, Vector3.up);
        public static Mesh FloorQuad => _floorQuad ? _floorQuad : _floorQuad = Plane("Floor quad", Vector3.right, Vector3.forward);

        static Mesh Plane(string name, Vector3 right, Vector3 up)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { (-right - up) * 0.5f, (right - up) * 0.5f, (right + up) * 0.5f, (up - right) * 0.5f });
            mesh.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Build(string name, Shape shape)
        {
            var count = shape.Positions.Count;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color[count];
            var motion = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                positions[i] = shape.Positions[i].ToUnity();
                normals[i] = shape.Normals[i].ToUnity();
                var color = shape.Colors[i];
                colors[i] = new Color(color.X, color.Y, color.Z, color.W);
                motion[i] = shape.Motion[i].ToUnity();
            }
            var mesh = new Mesh { name = name };
            if (count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, motion);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    public static class Materials
    {
        public static Material Create(string shader)
        {
            var asset = Resources.Load<Shader>("Shaders/" + shader);
            if (!asset) throw new System.InvalidOperationException("Missing shader " + shader);
            return new Material(asset) { name = shader, enableInstancing = true };
        }
    }

    public sealed class InstancedBatch
    {
        const int Capacity = 256;
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int AnimationId = Shader.PropertyToID("_Animation");

        readonly Mesh _mesh;
        readonly RenderParams _parameters;
        readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        readonly Matrix4x4[] _matrices = new Matrix4x4[Capacity];
        readonly Vector4[] _tints = new Vector4[Capacity];
        readonly Vector4[] _animations = new Vector4[Capacity];
        int _count;

        public InstancedBatch(Mesh mesh, Material material)
        {
            _mesh = mesh;
            _parameters = new RenderParams(material)
            {
                matProps = _properties,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100f),
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false
            };
        }

        public void Add(in Matrix4x4 matrix, Vector4 tint, Vector4 animation)
        {
            _matrices[_count] = matrix;
            _tints[_count] = tint;
            _animations[_count] = animation;
            if (++_count == Capacity) Flush();
        }

        public void Flush()
        {
            if (_count == 0) return;
            _properties.SetVectorArray(TintId, _tints);
            _properties.SetVectorArray(AnimationId, _animations);
            Graphics.RenderMeshInstanced(_parameters, _mesh, 0, _matrices, _count);
            _count = 0;
        }
    }
}
