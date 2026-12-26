using System;

namespace DustHunters.Core.FiducialTracking
{
    public sealed class GrayImage
    {
        public byte[] Data;
        public int Width { get; private set; }
        public int Height { get; private set; }

        public GrayImage(int width, int height)
        {
            Data = new byte[width * height];
            Width = width;
            Height = height;
        }

        public void Resize(int width, int height)
        {
            if (Data.Length < width * height) Data = new byte[width * height];
            Width = width;
            Height = height;
        }

        public byte this[int x, int y]
        {
            get => Data[y * Width + x];
            set => Data[y * Width + x] = value;
        }

        public bool InBounds(float x, float y, float margin = 1f) =>
            x >= margin && y >= margin && x < Width - 1 - margin && y < Height - 1 - margin;

        public float Sample(float x, float y)
        {
            x = Math.Clamp(x, 0f, Width - 1.001f);
            y = Math.Clamp(y, 0f, Height - 1.001f);
            var ix = (int)x;
            var iy = (int)y;
            var fx = x - ix;
            var fy = y - iy;
            var i = iy * Width + ix;
            var top = Data[i] + (Data[i + 1] - Data[i]) * fx;
            var bottom = Data[i + Width] + (Data[i + Width + 1] - Data[i + Width]) * fx;
            return top + (bottom - top) * fy;
        }

        public void HalfInto(GrayImage target)
        {
            var width = Width / 2;
            var height = Height / 2;
            target.Resize(width, height);
            for (var y = 0; y < height; y++)
            {
                var a = y * 2 * Width;
                var b = a + Width;
                var o = y * width;
                for (var x = 0; x < width; x++, a += 2, b += 2)
                    target.Data[o + x] = (byte)((Data[a] + Data[a + 1] + Data[b] + Data[b + 1] + 2) >> 2);
            }
        }
    }
}
