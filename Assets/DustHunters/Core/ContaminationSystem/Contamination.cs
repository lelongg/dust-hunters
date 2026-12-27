using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.CleaningCoverage;
using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.ContaminationSystem
{
    public enum ContaminationKind : byte
    {
        Dust = 0,
        Spores = 1,
        Slime = 2,
        Web = 3,
        Crystals = 4,
        Colony = 5,
        Nest = 6,
        Parasite = 7
    }

    public sealed class ContaminationSpec
    {
        public readonly ContaminationKind Kind;
        public readonly int Passes;
        public readonly float Radius;
        public readonly float Speed;
        public readonly int Weight;
        public readonly int Experience;

        public ContaminationSpec(ContaminationKind kind, int passes, float radius, float speed, int weight, int experience)
        {
            Kind = kind;
            Passes = passes;
            Radius = radius;
            Speed = speed;
            Weight = weight;
            Experience = experience;
        }
    }

    public static class ContaminationCatalog
    {
        public static readonly ContaminationSpec[] All =
        {
            new ContaminationSpec(ContaminationKind.Dust, 1, 0.05f, 0f, 0, 0),
            new ContaminationSpec(ContaminationKind.Spores, 1, 0.07f, 0f, 30, 4),
            new ContaminationSpec(ContaminationKind.Slime, 2, 0.09f, 0f, 16, 8),
            new ContaminationSpec(ContaminationKind.Web, 2, 0.10f, 0f, 14, 8),
            new ContaminationSpec(ContaminationKind.Crystals, 3, 0.06f, 0f, 10, 14),
            new ContaminationSpec(ContaminationKind.Colony, 2, 0.08f, 0f, 14, 10),
            new ContaminationSpec(ContaminationKind.Nest, 3, 0.10f, 0f, 6, 18),
            new ContaminationSpec(ContaminationKind.Parasite, 1, 0.05f, 0.06f, 10, 6)
        };

        public static ContaminationSpec Get(ContaminationKind kind) => All[(int)kind];
    }

    public sealed class ContaminationSpot
    {
        public int Id;
        public ContaminationKind Kind;
        public Vector2 Position;
        public Vector2 Home;
        public float Phase;
        public int PassesRemaining;
        public double LastPassTime = double.NegativeInfinity;
        public double ClearedTime = double.NegativeInfinity;
        public Vector2 ClearedToward;

        public bool Active => PassesRemaining > 0;
        public ContaminationSpec Spec => ContaminationCatalog.Get(Kind);
        public float Integrity => (float)PassesRemaining / Spec.Passes;
    }

    public sealed class ContaminationField
    {
        const double PassCooldown = 0.6;
        const float MinSpacing = 0.28f;
        const float EdgeClearance = 0.12f;
        public const int MaxSpots = 160;

        readonly List<ContaminationSpot> _spots = new List<ContaminationSpot>();
        readonly List<ContaminationSpot> _hit = new List<ContaminationSpot>();
        readonly List<ContaminationSpot> _cleared = new List<ContaminationSpot>();
        FloorGrid _grid;

        public IReadOnlyList<ContaminationSpot> Spots => _spots;
        public IReadOnlyList<ContaminationSpot> HitThisStep => _hit;
        public IReadOnlyList<ContaminationSpot> ClearedThisStep => _cleared;
        public int ClearedCount { get; private set; }

        public void Generate(FloorGrid grid, int seed, float density, uint nowMinute)
        {
            _grid = grid;
            _spots.Clear();
            _hit.Clear();
            _cleared.Clear();
            ClearedCount = 0;
            var random = new Random(seed);
            SeedDust(grid, random, nowMinute);
            var target = Math.Min(MaxSpots, (int)MathF.Round(grid.AccessibleArea * density));
            var attempts = target * 40;
            while (_spots.Count < target && attempts-- > 0)
            {
                var index = random.Next(grid.Count);
                if (!grid.IsAccessible(index)) continue;
                var position = grid.Center(index);
                if (!HasClearance(grid, position, EdgeClearance) || TooClose(position)) continue;
                var spec = Pick(random);
                _spots.Add(new ContaminationSpot
                {
                    Id = _spots.Count,
                    Kind = spec.Kind,
                    Position = position,
                    Home = position,
                    Phase = (float)random.NextDouble() * MathF.PI * 2f,
                    PassesRemaining = spec.Passes
                });
            }
        }

        public void Tick(double time, in HeadState head, float footprintWidth, float footprintLength)
        {
            _hit.Clear();
            _cleared.Clear();
            foreach (var spot in _spots)
            {
                if (!spot.Active) continue;
                if (spot.Spec.Speed > 0f) Wander(spot, time);
                if (!head.CanClean || !Covers(head.Pose, spot.Position, footprintWidth, footprintLength)) continue;
                if (time - spot.LastPassTime > PassCooldown)
                {
                    spot.PassesRemaining--;
                    _hit.Add(spot);
                    if (!spot.Active)
                    {
                        spot.ClearedTime = time;
                        spot.ClearedToward = head.Pose.Position;
                        ClearedCount++;
                        _cleared.Add(spot);
                    }
                }
                spot.LastPassTime = time;
            }
        }

        public static bool Covers(PlanarPose head, Vector2 point, float width, float length)
        {
            var local = head.InverseTransformPoint(point);
            return MathF.Abs(local.X) <= width * 0.5f && MathF.Abs(local.Y) <= length * 0.5f;
        }

        void Wander(ContaminationSpot spot, double time)
        {
            var angle = spot.Phase + (float)(time * spot.Spec.Speed / 0.1);
            var next = spot.Home + new Vector2(MathF.Cos(angle), MathF.Sin(angle * 0.7f)) * 0.1f;
            if (_grid.IsAccessible(next)) spot.Position = next;
        }

        static void SeedDust(FloorGrid grid, Random random, uint nowMinute)
        {
            for (var i = 0; i < grid.Count; i++)
            {
                if (!grid.IsAccessible(i)) continue;
                var last = grid.LastCleanedMinute[i];
                var days = last == 0 || nowMinute < last ? 7f : (nowMinute - last) / 1440f;
                var amount = 90f + Math.Min(days, 7f) * 15f + (float)random.NextDouble() * 60f;
                grid.Dust[i] = (byte)Math.Clamp(amount, 1f, 255f);
            }
        }

        bool TooClose(Vector2 position)
        {
            foreach (var spot in _spots)
                if (Vector2.DistanceSquared(spot.Position, position) < MinSpacing * MinSpacing)
                    return true;
            return false;
        }

        public static bool HasClearance(FloorGrid grid, Vector2 position, float clearance)
        {
            for (var i = 0; i < 8; i++)
            {
                var angle = i * MathF.PI / 4f;
                if (!grid.IsAccessible(position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * clearance)) return false;
            }
            return true;
        }

        static ContaminationSpec Pick(Random random)
        {
            var total = 0;
            foreach (var spec in ContaminationCatalog.All) total += spec.Weight;
            var roll = random.Next(total);
            foreach (var spec in ContaminationCatalog.All)
            {
                roll -= spec.Weight;
                if (roll < 0) return spec;
            }
            return ContaminationCatalog.Get(ContaminationKind.Spores);
        }
    }
}
