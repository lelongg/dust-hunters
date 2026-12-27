using DustHunters.Core.Geometry;
using DustHunters.Core.SpatialMapping;
using UnityEngine;

namespace DustHunters.Runtime.UserInterface
{
    public sealed class CoverageMap
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Blocked = new Color32(60, 70, 80, 120);
        static readonly Color32 Missed = new Color32(255, 173, 46, 190);
        static readonly Color32 Cleaned = new Color32(70, 225, 120, 235);
        static readonly Color32 Head = new Color32(255, 255, 255, 255);

        readonly FloorGrid _grid;
        readonly Color32[] _pixels;

        public CoverageMap(FloorGrid grid)
        {
            _grid = grid;
            _pixels = new Color32[grid.Count];
            Texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }

        public Texture2D Texture { get; }
        public float Aspect => (float)_grid.Width / _grid.Height;

        public void Refresh(PlanarPose? head)
        {
            for (var i = 0; i < _pixels.Length; i++)
                _pixels[i] = _grid.IsAccessible(i) ? _grid.IsCleaned(i) ? Cleaned : Missed
                    : (_grid.Flags[i] & CellFlags.Inside) != 0 ? Blocked : Clear;
            if (head.HasValue)
                for (var y = -1; y <= 1; y++)
                for (var x = -1; x <= 1; x++)
                {
                    var index = _grid.IndexAt(head.Value.Position + new System.Numerics.Vector2(x, y) * _grid.CellSize);
                    if (index >= 0) _pixels[index] = Head;
                }
            Texture.SetPixels32(_pixels);
            Texture.Apply(false);
        }

        public void Dispose() => Object.Destroy(Texture);
    }
}
