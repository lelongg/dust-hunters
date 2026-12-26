using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.CreatureSystem
{
    public enum Rarity : byte
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2
    }

    public enum CreatureBehaviour : byte
    {
        Rolling = 0,
        Walking = 1,
        Hiding = 2
    }

    public enum CreatureState : byte
    {
        Idle = 0,
        Moving = 1,
        Startled = 2,
        Captured = 3
    }

    public sealed class CreatureSpecies
    {
        public readonly string Id;
        public readonly Rarity Rarity;
        public readonly CreatureBehaviour Behaviour;
        public readonly float Speed;
        public readonly float Size;
        public readonly int Variants;
        public readonly int Experience;

        public CreatureSpecies(string id, Rarity rarity, CreatureBehaviour behaviour, float speed, float size, int variants, int experience)
        {
            Id = id;
            Rarity = rarity;
            Behaviour = behaviour;
            Speed = speed;
            Size = size;
            Variants = variants;
            Experience = experience;
        }
    }

    public static class Bestiary
    {
        public const float MaxSpeed = 0.15f;

        public static readonly CreatureSpecies Dustling =
            new CreatureSpecies("dustling", Rarity.Common, CreatureBehaviour.Rolling, 0.10f, 0.085f, 3, 15);
        public static readonly CreatureSpecies Sporewalker =
            new CreatureSpecies("sporewalker", Rarity.Uncommon, CreatureBehaviour.Walking, 0.05f, 0.10f, 3, 30);
        public static readonly CreatureSpecies Glimmer =
            new CreatureSpecies("glimmer", Rarity.Rare, CreatureBehaviour.Hiding, 0f, 0.095f, 3, 60);

        public static readonly CreatureSpecies[] All = { Dustling, Sporewalker, Glimmer };

        public static int IndexOf(string id)
        {
            for (var i = 0; i < All.Length; i++)
                if (All[i].Id == id)
                    return i;
            return -1;
        }
    }

    public sealed class Creature
    {
        public int Id;
        public CreatureSpecies Species;
        public int Variant;
        public Vector2 Position;
        public float Yaw;
        public CreatureState State;
        public double StateUntil;
        public Vector2 Target;
        public double CapturedTime = double.NegativeInfinity;
        public Vector2 CapturedAt;

        public bool Active => State != CreatureState.Captured;
    }

    public sealed class CreatureSimulation
    {
        public const int MaxActive = 12;
        const float StartleDistance = 0.35f;
        const float CaptureMargin = 0.02f;
        const float WallClearance = 0.12f;
        const float GlimmerCoverage = 0.45f;

        readonly List<Creature> _creatures = new List<Creature>();
        readonly List<Creature> _captured = new List<Creature>();
        FloorGrid _grid;
        Random _random = new Random(0);
        int _glimmers;
        int _nextId;

        public IReadOnlyList<Creature> Creatures => _creatures;
        public IReadOnlyList<Creature> CapturedThisStep => _captured;

        public void Populate(FloorGrid grid, int seed)
        {
            _grid = grid;
            _random = new Random(seed);
            _creatures.Clear();
            _captured.Clear();
            _nextId = 0;
            var area = grid.AccessibleArea;
            var dustlings = Math.Clamp((int)MathF.Round(area * 0.35f), 2, 7);
            var sporewalkers = Math.Clamp((int)MathF.Round(area * 0.15f), 1, 3);
            _glimmers = area > 3f ? 1 + _random.Next(2) : 1;
            for (var i = 0; i < dustlings; i++) Spawn(Bestiary.Dustling, false);
            for (var i = 0; i < sporewalkers; i++) Spawn(Bestiary.Sporewalker, false);
        }

        public void Tick(double time, float deltaTime, in HeadState head, float footprintWidth, float footprintLength)
        {
            _captured.Clear();
            if (_grid == null) return;
            if (_glimmers > 0 && _grid.Coverage > GlimmerCoverage && ActiveCount() < MaxActive && Spawn(Bestiary.Glimmer, true))
                _glimmers--;
            foreach (var creature in _creatures)
            {
                if (!creature.Active) continue;
                if (head.CanClean && ContaminationField.Covers(head.Pose, creature.Position,
                        footprintWidth + CaptureMargin * 2f, footprintLength + CaptureMargin * 2f))
                {
                    creature.State = CreatureState.Captured;
                    creature.CapturedTime = time;
                    creature.CapturedAt = head.Pose.Position;
                    _captured.Add(creature);
                    continue;
                }
                var near = head.Status >= TrackingStatus.Lifted &&
                           Vector2.Distance(head.Pose.Position, creature.Position) < StartleDistance;
                Behave(creature, time, deltaTime, near);
            }
        }

        public int ActiveCount()
        {
            var count = 0;
            foreach (var creature in _creatures)
                if (creature.Active)
                    count++;
            return count;
        }

        void Behave(Creature creature, double time, float deltaTime, bool vacuumNear)
        {
            if (vacuumNear)
            {
                creature.State = CreatureState.Startled;
                creature.StateUntil = time + 0.8;
                return;
            }
            if (creature.State == CreatureState.Moving) Move(creature, time, deltaTime);
            else if (time >= creature.StateUntil) ChooseTarget(creature, time);
        }

        void ChooseTarget(Creature creature, double time)
        {
            creature.State = CreatureState.Idle;
            creature.StateUntil = time + 1.5 + _random.NextDouble() * 3.0;
            if (creature.Species.Speed <= 0f) return;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var angle = (float)_random.NextDouble() * MathF.PI * 2f;
                var distance = 0.15f + (float)_random.NextDouble() * 0.45f;
                var target = creature.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                if (!IsPathFree(creature.Position, target)) continue;
                creature.Target = target;
                creature.State = CreatureState.Moving;
                return;
            }
        }

        bool IsPathFree(Vector2 from, Vector2 to)
        {
            var steps = Math.Max(1, (int)(Vector2.Distance(from, to) / _grid.CellSize));
            for (var i = 1; i <= steps; i++)
                if (!_grid.IsAccessible(Vector2.Lerp(from, to, (float)i / steps)))
                    return false;
            return ContaminationField.HasClearance(_grid, to, WallClearance);
        }

        void Move(Creature creature, double time, float deltaTime)
        {
            var delta = creature.Target - creature.Position;
            var distance = delta.Length();
            var step = MathF.Min(creature.Species.Speed, Bestiary.MaxSpeed) * deltaTime;
            if (distance <= step || distance < 0.005f)
            {
                creature.State = CreatureState.Idle;
                creature.StateUntil = time + 1.0 + _random.NextDouble() * 3.0;
                return;
            }
            creature.Position += delta * (step / distance);
            var heading = MathF.Atan2(delta.X, delta.Y);
            creature.Yaw = Angles.Wrap(creature.Yaw + Angles.Delta(creature.Yaw, heading) * MathF.Min(1f, deltaTime * 5f));
        }

        bool Spawn(CreatureSpecies species, bool onlyForgotten)
        {
            for (var attempt = 0; attempt < 400; attempt++)
            {
                var index = _random.Next(_grid.Count);
                if (!_grid.IsAccessible(index) || onlyForgotten && _grid.IsCleaned(index)) continue;
                var position = _grid.Center(index);
                if (!ContaminationField.HasClearance(_grid, position, WallClearance)) continue;
                _creatures.Add(new Creature
                {
                    Id = _nextId++,
                    Species = species,
                    Variant = _random.Next(species.Variants),
                    Position = position,
                    Yaw = (float)(_random.NextDouble() * Math.PI * 2.0),
                    State = CreatureState.Idle
                });
                return true;
            }
            return false;
        }
    }
}
