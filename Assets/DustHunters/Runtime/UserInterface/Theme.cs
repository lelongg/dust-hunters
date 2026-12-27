using UnityEngine;

namespace DustHunters.Runtime.UserInterface
{
    public static class Theme
    {
        public static readonly Color Cyan = new Color(0.18f, 0.95f, 0.86f);
        public static readonly Color Amber = new Color(1f, 0.68f, 0.18f);
        public static readonly Color Green = new Color(0.36f, 0.95f, 0.42f);
        public static readonly Color Coral = new Color(1f, 0.42f, 0.36f);
        public static readonly Color Ink = new Color(0.025f, 0.065f, 0.085f, 0.9f);
        public static readonly Color Text = new Color(0.93f, 0.98f, 0.98f);
        public static readonly Color Muted = new Color(0.66f, 0.79f, 0.8f);
        public static readonly Color ButtonIdle = new Color(0.07f, 0.2f, 0.22f, 0.95f);
        public static readonly Color ButtonHover = new Color(0.12f, 0.46f, 0.45f, 1f);

        static Font _title;
        static Font _body;
        static Sprite _panel;
        static Sprite _border;
        static Sprite _solid;
        static Sprite _ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _title = _body = null;
            _panel = _border = _solid = _ring = null;
        }

        public static Font TitleFont => _title ? _title : _title = Resources.Load<Font>("Fonts/ChakraPetch-SemiBold");
        public static Font BodyFont => _body ? _body : _body = Resources.Load<Font>("Fonts/ChakraPetch-Medium");
        public static Sprite Panel => _panel ? _panel : _panel = Chamfer(false);
        public static Sprite Border => _border ? _border : _border = Chamfer(true);
        public static Sprite Solid => _solid ? _solid : _solid = Flat();
        public static Sprite Ring => _ring ? _ring : _ring = Circle();

        static Sprite Chamfer(bool hollow)
        {
            const int size = 64;
            const float cut = 18f;
            const float stroke = 2.5f;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var px = x + 0.5f;
                var py = y + 0.5f;
                var edge = Mathf.Min(px, py, size - px, size - py);
                edge = Mathf.Min(edge, (px + size - py - cut) * 0.7071f, (size - px + py - cut) * 0.7071f);
                var alpha = Mathf.Clamp01(edge);
                if (hollow) alpha *= Mathf.Clamp01(stroke - edge + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            return Build(pixels, size, new Vector4(20f, 20f, 20f, 20f));
        }

        static Sprite Flat()
        {
            var pixels = new Color32[16];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            return Build(pixels, 4, Vector4.zero);
        }

        static Sprite Circle()
        {
            const int size = 256;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var radius = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(125f - radius) * Mathf.Clamp01(radius - 101f));
            }
            return Build(pixels, size, Vector4.zero);
        }

        static Sprite Build(Color32[] pixels, int size, Vector4 border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
