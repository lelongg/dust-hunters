using System.Collections.Generic;
using DustHunters.Core.SpatialMapping;
using UnityEngine;

namespace DustHunters.Runtime.Rendering
{
    public sealed class FloorView : MonoBehaviour
    {
        const float FadePerSecond = 90f;
        const float UploadInterval = 1f / 30f;

        static readonly int GridId = Shader.PropertyToID("_Grid");
        static readonly int GridSizeId = Shader.PropertyToID("_GridSize");
        static readonly int InspectionId = Shader.PropertyToID("_Inspection");

        readonly List<int> _recent = new List<int>(1024);
        readonly List<float> _glow = new List<float>(1024);
        FloorGrid _grid;
        Texture2D _texture;
        Color32[] _pixels;
        Material _material;
        MeshRenderer _renderer;
        bool _dirty;
        float _lastUpload;
        float _inspection;

        public bool Inspecting { get; set; }

        public static FloorView Create(Transform parent)
        {
            var host = new GameObject("Floor");
            host.transform.SetParent(parent, false);
            host.AddComponent<MeshFilter>().sharedMesh = Meshes.FloorQuad;
            var view = host.AddComponent<FloorView>();
            view._renderer = host.AddComponent<MeshRenderer>();
            view._renderer.sharedMaterial = view._material = Materials.Create("Floor");
            view._renderer.enabled = false;
            return view;
        }

        public void Bind(FloorGrid grid)
        {
            _grid = grid;
            _recent.Clear();
            _glow.Clear();
            if (_texture) Destroy(_texture);
            _texture = null;
            _renderer.enabled = grid != null;
            if (grid == null) return;
            _texture = new Texture2D(grid.Width, grid.Height, TextureFormat.RGBA32, false, true)
            {
                name = "Coverage",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color32[grid.Count];
            for (var i = 0; i < _pixels.Length; i++) _pixels[i] = PixelOf(i, 0);
            _material.SetTexture(GridId, _texture);
            _material.SetVector(GridSizeId, new Vector4(grid.Width, grid.Height, 1f / grid.Width, 1f / grid.Height));
            var size = grid.Size;
            var center = grid.Min + size * 0.5f;
            transform.localPosition = center.OnFloor(0.004f);
            transform.localScale = new Vector3(size.X, 1f, size.Y);
            _dirty = true;
        }

        public void MarkCleaned(IReadOnlyList<int> cells)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                _recent.Add(cells[i]);
                _glow.Add(255f);
            }
        }

        Color32 PixelOf(int index, byte glow) => new Color32(
            _grid.Dust[index],
            _grid.IsCleaned(index) ? (byte)255 : (byte)0,
            _grid.IsAccessible(index) ? (byte)255 : (byte)0,
            glow);

        void Update()
        {
            if (_grid == null) return;
            _inspection = Mathf.MoveTowards(_inspection, Inspecting ? 1f : 0f, Time.deltaTime * 3f);
            _material.SetFloat(InspectionId, _inspection);
            var fade = FadePerSecond * Time.deltaTime;
            for (var i = _recent.Count - 1; i >= 0; i--)
            {
                _glow[i] = Mathf.Max(0f, _glow[i] - fade);
                _pixels[_recent[i]] = PixelOf(_recent[i], (byte)_glow[i]);
                _dirty = true;
                if (_glow[i] > 0f) continue;
                var last = _recent.Count - 1;
                _recent[i] = _recent[last];
                _glow[i] = _glow[last];
                _recent.RemoveAt(last);
                _glow.RemoveAt(last);
            }
            if (!_dirty || Time.unscaledTime - _lastUpload < UploadInterval) return;
            _texture.SetPixelData(_pixels, 0);
            _texture.Apply(false);
            _lastUpload = Time.unscaledTime;
            _dirty = false;
        }

        void OnDestroy()
        {
            Destroy(_texture);
            Destroy(_material);
        }
    }
}
