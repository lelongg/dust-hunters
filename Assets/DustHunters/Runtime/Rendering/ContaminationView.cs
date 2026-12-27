using System;
using System.Collections.Generic;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.SpatialMapping;
using UnityEngine;

namespace DustHunters.Runtime.Rendering
{
    public sealed class ContaminationView : MonoBehaviour
    {
        const int MaxMotes = 384;
        const int MaxTufts = 1500;
        const float AbsorbSeconds = 0.55f;
        const float HitSeconds = 0.35f;

        struct Mote
        {
            public Vector3 Start;
            public float Age;
            public float Life;
            public float Spin;
            public float Size;
            public Vector4 Tint;
        }

        readonly List<(int Cell, Matrix4x4 Local, float Phase)> _tufts = new List<(int, Matrix4x4, float)>();
        readonly Mote[] _motes = new Mote[MaxMotes];
        InstancedBatch[] _batches;
        InstancedBatch _glow;
        InstancedBatch _shadow;
        FloorGrid _grid;
        ContaminationField _field;
        int _nextMote;

        public bool ReducedEffects { get; set; }

        public static ContaminationView Create(Transform parent)
        {
            var host = new GameObject("Contaminations");
            host.transform.SetParent(parent, false);
            var view = host.AddComponent<ContaminationView>();
            var creature = Materials.Create("Creature");
            view._batches = new InstancedBatch[ContaminationCatalog.All.Length];
            for (var i = 0; i < view._batches.Length; i++)
                view._batches[i] = new InstancedBatch(Meshes.Contamination((ContaminationKind)i), creature);
            view._glow = new InstancedBatch(Meshes.Quad, Materials.Create("Spark"));
            view._shadow = new InstancedBatch(Meshes.FloorQuad, Materials.Create("Shadow"));
            return view;
        }

        public void Bind(FloorGrid grid, ContaminationField field)
        {
            _grid = grid;
            _field = field;
            _tufts.Clear();
            Array.Clear(_motes, 0, _motes.Length);
            if (grid == null) return;
            var random = new System.Random(7);
            var keep = Math.Min(1.0, MaxTufts / Math.Max(1.0, grid.AccessibleCount));
            for (var i = 0; i < grid.Count; i++)
            {
                if (!grid.IsAccessible(i) || grid.IsCleaned(i)) continue;
                var density = 0.12 + grid.Dust[i] / 255.0 * 0.5;
                if (random.NextDouble() > density * keep) continue;
                var jitter = new System.Numerics.Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * grid.CellSize;
                var scale = 0.35f + (float)random.NextDouble() * 0.45f;
                var local = Matrix4x4.TRS((grid.Center(i) + jitter).OnFloor(0.003f),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one * (scale * ContaminationCatalog.Get(ContaminationKind.Dust).Radius));
                _tufts.Add((i, local, (float)random.NextDouble() * 6.28f));
            }
        }

        public void EmitCleaned(IReadOnlyList<int> cells)
        {
            var stride = Math.Max(1, cells.Count / (ReducedEffects ? 6 : 24));
            for (var i = 0; i < cells.Count; i += stride)
                Emit(_grid.Center(cells[i]).OnFloor(0.01f), new Vector4(0.45f, 1f, 0.86f, 0.7f), 0.011f, 0.04f);
        }

        public void Burst(Vector3 local, Vector4 tint, int count, float spread)
        {
            if (ReducedEffects) count /= 3;
            for (var i = 0; i < count; i++) Emit(local, tint, 0.017f, spread);
        }

        void Emit(Vector3 local, Vector4 tint, float size, float spread)
        {
            var offset = UnityEngine.Random.insideUnitSphere * spread;
            offset.y = Mathf.Abs(offset.y);
            _motes[_nextMote] = new Mote
            {
                Start = local + offset,
                Life = UnityEngine.Random.Range(0.35f, 0.75f),
                Spin = UnityEngine.Random.Range(3f, 7f),
                Size = size * UnityEngine.Random.Range(0.6f, 1.4f),
                Tint = tint
            };
            _nextMote = (_nextMote + 1) % MaxMotes;
        }

        public void Draw(Matrix4x4 room, Camera head, Vector3 intake, bool intakeActive, double time)
        {
            if (_grid == null || _field == null) return;
            DrawTufts(room, time);
            DrawSpots(room, time);
            DrawMotes(room, head, intake, intakeActive);
            foreach (var batch in _batches) batch.Flush();
            _shadow.Flush();
            _glow.Flush();
        }

        void DrawTufts(Matrix4x4 room, double time)
        {
            var batch = _batches[(int)ContaminationKind.Dust];
            for (var i = _tufts.Count - 1; i >= 0; i--)
            {
                var tuft = _tufts[i];
                if (_grid.IsCleaned(tuft.Cell))
                {
                    _tufts[i] = _tufts[_tufts.Count - 1];
                    _tufts.RemoveAt(_tufts.Count - 1);
                    continue;
                }
                batch.Add(room * tuft.Local, Vector4.one, new Vector4(tuft.Phase, 0f, 0f, 1f));
            }
        }

        void DrawSpots(Matrix4x4 room, double time)
        {
            foreach (var spot in _field.Spots)
            {
                var spec = spot.Spec;
                var position = spot.Position.OnFloor(0.002f);
                var scale = spec.Radius * (0.6f + 0.4f * spot.Integrity);
                var flash = 1f - Mathf.Clamp01((float)(time - spot.LastPassTime) / HitSeconds);
                var twist = spot.Phase * Mathf.Rad2Deg;
                if (!spot.Active)
                {
                    var progress = (float)(time - spot.ClearedTime) / AbsorbSeconds;
                    if (progress >= 1f) continue;
                    var eased = progress * progress;
                    position = Vector3.Lerp(position, spot.ClearedToward.OnFloor(0.03f), eased);
                    scale = spec.Radius * 0.6f * (1f - eased);
                    twist += eased * 540f;
                }
                else
                {
                    var shadow = room * Matrix4x4.TRS(position + Vector3.up * 0.002f, Quaternion.identity, Vector3.one * (spec.Radius * 2.6f));
                    _shadow.Add(shadow, new Vector4(0f, 0f, 0f, 0.38f), Vector4.zero);
                }
                var squash = 1f + Mathf.Sin(flash * Mathf.PI) * 0.25f;
                var matrix = room * Matrix4x4.TRS(position, Quaternion.Euler(0f, twist, 0f), new Vector3(scale * squash, scale / squash, scale * squash));
                _batches[(int)spot.Kind].Add(matrix, Vector4.one, new Vector4(spot.Phase, flash, 0f, 1f));
            }
        }

        void DrawMotes(Matrix4x4 room, Camera head, Vector3 intake, bool intakeActive)
        {
            var facing = head.transform.rotation;
            for (var i = 0; i < MaxMotes; i++)
            {
                ref var mote = ref _motes[i];
                if (mote.Life <= 0f) continue;
                mote.Age += Time.deltaTime;
                var progress = mote.Age / mote.Life;
                if (progress >= 1f)
                {
                    mote.Life = 0f;
                    continue;
                }
                var target = intakeActive ? intake : mote.Start + Vector3.up * 0.12f;
                var eased = progress * progress;
                var position = Vector3.Lerp(mote.Start, target, eased);
                if (intakeActive)
                {
                    var radius = (1f - eased) * Mathf.Min(0.07f, Vector3.Distance(mote.Start, target) * 0.6f) * Mathf.Sin(progress * Mathf.PI);
                    var angle = progress * mote.Spin * Mathf.PI + i;
                    position += new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(progress * Mathf.PI) * 0.035f, Mathf.Sin(angle) * radius);
                }
                var tint = mote.Tint;
                tint.w *= Mathf.Sin(progress * Mathf.PI);
                _glow.Add(Matrix4x4.TRS(room.MultiplyPoint3x4(position), facing, Vector3.one * mote.Size), tint, Vector4.zero);
            }
        }
    }
}
