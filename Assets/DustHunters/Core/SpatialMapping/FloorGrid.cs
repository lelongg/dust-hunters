using System;
using System.Collections.Generic;
using System.Numerics;
using DustHunters.Core.Geometry;

namespace DustHunters.Core.SpatialMapping
{
    [Flags]
    public enum CellFlags : byte
    {
        None = 0,
        Inside = 1,
        Blocked = 2,
        HazardMargin = 4,
        Rug = 8
    }

    public sealed class FloorGrid
    {
        public const float DefaultCellSize = 0.05f;
        public const float HazardMargin = 0.4f;
        public const int MaxCells = 400_000;
        public const byte FullMask = 0b1111;

        public readonly float CellSize;
        public readonly int OriginX;
        public readonly int OriginY;
        public readonly int Width;
        public readonly int Height;

        public readonly CellFlags[] Flags;
        public readonly byte[] SweptMask;
        public readonly byte[] Passes;
        public readonly byte[] Dust;
        public readonly byte[] Confidence;
        public readonly uint[] LastCleanedMinute;

        public int AccessibleCount { get; private set; }
        public int CleanedCount { get; private set; }

        public FloorGrid(float cellSize, int originX, int originY, int width, int height)
        {
            if (cellSize < 0.01f || cellSize > 0.5f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (width <= 0 || height <= 0 || (long)width * height > MaxCells)
                throw new ArgumentOutOfRangeException(nameof(width));
            CellSize = cellSize;
            OriginX = originX;
            OriginY = originY;
            Width = width;
            Height = height;
            var count = width * height;
            Flags = new CellFlags[count];
            SweptMask = new byte[count];
            Passes = new byte[count];
            Dust = new byte[count];
            Confidence = new byte[count];
            LastCleanedMinute = new uint[count];
        }

        public int Count => Flags.Length;
        public float CellArea => CellSize * CellSize;
        public Vector2 Min => new Vector2(OriginX * CellSize, OriginY * CellSize);
        public Vector2 Size => new Vector2(Width * CellSize, Height * CellSize);
        public float AccessibleArea => AccessibleCount * CellArea;
        public float CleanedArea => CleanedCount * CellArea;
        public float Coverage => AccessibleCount == 0 ? 0f : (float)CleanedCount / AccessibleCount;

        public bool IsAccessible(int index) =>
            (Flags[index] & (CellFlags.Inside | CellFlags.Blocked | CellFlags.HazardMargin)) == CellFlags.Inside;

        public bool IsCleaned(int index) => IsCleanMask(SweptMask[index]);

        public static bool IsCleanMask(byte mask)
        {
            var bits = (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1) + ((mask >> 3) & 1);
            return bits >= 3;
        }

        public Vector2 Center(int index) => new Vector2(
            (OriginX + index % Width + 0.5f) * CellSize,
            (OriginY + index / Width + 0.5f) * CellSize);

        public int IndexAt(Vector2 point)
        {
            var x = (int)MathF.Floor(point.X / CellSize) - OriginX;
            var y = (int)MathF.Floor(point.Y / CellSize) - OriginY;
            return x < 0 || y < 0 || x >= Width || y >= Height ? -1 : y * Width + x;
        }

        public bool IsAccessible(Vector2 point)
        {
            var index = IndexAt(point);
            return index >= 0 && IsAccessible(index);
        }

        public bool Sweep(int index, byte mask, uint minute)
        {
            var before = SweptMask[index];
            var after = (byte)(before | mask);
            SweptMask[index] = after;
            if (!IsCleanMask(after)) return false;
            LastCleanedMinute[index] = minute;
            Dust[index] = 0;
            if (IsCleanMask(before)) return false;
            CleanedCount++;
            return true;
        }

        public void ResetSession()
        {
            Array.Clear(SweptMask, 0, SweptMask.Length);
            Array.Clear(Passes, 0, Passes.Length);
            CleanedCount = 0;
        }

        public void Recount()
        {
            AccessibleCount = 0;
            CleanedCount = 0;
            for (var i = 0; i < Count; i++)
            {
                if (!IsAccessible(i))
                {
                    SweptMask[i] = 0;
                    Passes[i] = 0;
                    Dust[i] = 0;
                    continue;
                }
                AccessibleCount++;
                if (IsCleaned(i)) CleanedCount++;
            }
        }

        public void CopyHistoryFrom(FloorGrid previous)
        {
            if (MathF.Abs(previous.CellSize - CellSize) > 1e-5f) return;
            for (var y = 0; y < Height; y++)
            {
                var sourceY = y + OriginY - previous.OriginY;
                if (sourceY < 0 || sourceY >= previous.Height) continue;
                for (var x = 0; x < Width; x++)
                {
                    var sourceX = x + OriginX - previous.OriginX;
                    if (sourceX < 0 || sourceX >= previous.Width) continue;
                    var target = y * Width + x;
                    var source = sourceY * previous.Width + sourceX;
                    SweptMask[target] = previous.SweptMask[source];
                    Passes[target] = previous.Passes[source];
                    Dust[target] = previous.Dust[source];
                    LastCleanedMinute[target] = previous.LastCleanedMinute[source];
                }
            }
            Recount();
        }

        public static FloorGrid Build(RoomModel room, float cellSize = DefaultCellSize)
        {
            if (!room.IsValid) throw new ArgumentException("Room outline is not a valid polygon", nameof(room));
            Polygons.Bounds(room.Outline, out var min, out var max);
            var originX = (int)MathF.Floor(min.X / cellSize);
            var originY = (int)MathF.Floor(min.Y / cellSize);
            var width = (int)MathF.Ceiling(max.X / cellSize) - originX;
            var height = (int)MathF.Ceiling(max.Y / cellSize) - originY;
            var grid = new FloorGrid(cellSize, originX, originY, width, height);
            var confidence = (byte)Math.Clamp((int)(room.MappingConfidence * 255f), 0, 255);
            var bounds = ZoneBounds(room.Zones, HazardMargin);
            for (var i = 0; i < grid.Count; i++)
            {
                var center = grid.Center(i);
                if (!Polygons.Contains(room.Outline, center)) continue;
                grid.Confidence[i] = confidence;
                grid.Flags[i] = CellFlags.Inside | ClassifyZones(room.Zones, bounds, center);
            }
            grid.Recount();
            return grid;
        }

        static List<(Vector2 min, Vector2 max)> ZoneBounds(List<Zone> zones, float margin)
        {
            var bounds = new List<(Vector2, Vector2)>(zones.Count);
            foreach (var zone in zones)
            {
                Polygons.Bounds(zone.Polygon, out var min, out var max);
                bounds.Add((min - new Vector2(margin), max + new Vector2(margin)));
            }
            return bounds;
        }

        static CellFlags ClassifyZones(List<Zone> zones, List<(Vector2 min, Vector2 max)> bounds, Vector2 center)
        {
            var flags = CellFlags.None;
            for (var z = 0; z < zones.Count; z++)
            {
                var zone = zones[z];
                var (min, max) = bounds[z];
                if (zone.Polygon.Count < 3 || center.X < min.X || center.Y < min.Y || center.X > max.X || center.Y > max.Y)
                    continue;
                if (Polygons.Contains(zone.Polygon, center))
                {
                    if (zone.BlocksCleaning) flags |= CellFlags.Blocked;
                    if (zone.Kind == ZoneKind.Rug) flags |= CellFlags.Rug;
                }
                else if (zone.IsHazard && Polygons.DistanceToBoundary(zone.Polygon, center) < HazardMargin)
                {
                    flags |= CellFlags.HazardMargin;
                }
            }
            return flags;
        }
    }
}
