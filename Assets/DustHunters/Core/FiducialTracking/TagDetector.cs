using System;
using System.Collections.Generic;
using System.Numerics;

namespace DustHunters.Core.FiducialTracking
{
    public struct TagDetection
    {
        public int Id;
        public int Hamming;
        public float Contrast;
        public float SidePixels;
        public Vector2 TopLeft;
        public Vector2 TopRight;
        public Vector2 BottomRight;
        public Vector2 BottomLeft;

        public Vector2 Center => (TopLeft + TopRight + BottomRight + BottomLeft) * 0.25f;
    }

    public readonly struct PixelRect
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;

        public PixelRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public static PixelRect Around(Vector2 center, float radius, int imageWidth, int imageHeight)
        {
            var x = Math.Clamp((int)(center.X - radius), 0, imageWidth - 1);
            var y = Math.Clamp((int)(center.Y - radius), 0, imageHeight - 1);
            var right = Math.Clamp((int)(center.X + radius), x + 1, imageWidth);
            var bottom = Math.Clamp((int)(center.Y + radius), y + 1, imageHeight);
            return new PixelRect(x, y, right - x, bottom - y);
        }
    }

    public sealed class TagDetector
    {
        const int Tile = 8;
        const int MinTileContrast = 22;
        const float MinSidePixels = 14f;

        readonly GrayImage _half = new GrayImage(640, 480);
        readonly Homography _homography = new Homography();
        readonly bool[] _modules = new bool[Tag36h11.BorderModules * Tag36h11.BorderModules];
        readonly List<Vector2> _contour = new List<Vector2>(4096);
        readonly Queue<int> _queue = new Queue<int>(4096);
        byte[] _tileMin = Array.Empty<byte>();
        byte[] _tileMax = Array.Empty<byte>();
        byte[] _dark = Array.Empty<byte>();

        public void Detect(GrayImage image, PixelRect region, bool decimate, List<TagDetection> results)
        {
            results.Clear();
            if (decimate)
            {
                image.HalfInto(_half);
                var half = new PixelRect(region.X / 2, region.Y / 2, region.Width / 2, region.Height / 2);
                Search(_half, half, image, 2f, results);
            }
            else
            {
                Search(image, region, image, 1f, results);
            }
        }

        void Search(GrayImage search, PixelRect region, GrayImage full, float scale, List<TagDetection> results)
        {
            if (region.Width < Tile * 3 || region.Height < Tile * 3) return;
            Threshold(search, region);
            var width = region.Width;
            var height = region.Height;
            for (var y = 1; y < height - 1; y++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    var index = y * width + x;
                    if (_dark[index] != 1) continue;
                    if (!FloodComponent(index, width, height, out var min, out var max)) continue;
                    var size = max - min;
                    if (MathF.Min(size.X, size.Y) * scale < MinSidePixels * 0.6f) continue;
                    if (MathF.Max(size.X, size.Y) * scale < MinSidePixels) continue;
                    TraceContour(x, y, width, height);
                    TryQuad(full, new Vector2(region.X, region.Y), scale, results);
                }
            }
        }

        void Threshold(GrayImage image, PixelRect region)
        {
            var width = region.Width;
            var height = region.Height;
            var tilesX = (width + Tile - 1) / Tile;
            var tilesY = (height + Tile - 1) / Tile;
            Ensure(ref _tileMin, tilesX * tilesY);
            Ensure(ref _tileMax, tilesX * tilesY);
            Ensure(ref _dark, width * height);
            for (var ty = 0; ty < tilesY; ty++)
            {
                for (var tx = 0; tx < tilesX; tx++)
                {
                    byte low = 255, high = 0;
                    var endY = Math.Min(height, (ty + 1) * Tile);
                    var endX = Math.Min(width, (tx + 1) * Tile);
                    for (var y = ty * Tile; y < endY; y++)
                    {
                        var row = (region.Y + y) * image.Width + region.X;
                        for (var x = tx * Tile; x < endX; x++)
                        {
                            var value = image.Data[row + x];
                            if (value < low) low = value;
                            if (value > high) high = value;
                        }
                    }
                    _tileMin[ty * tilesX + tx] = low;
                    _tileMax[ty * tilesX + tx] = high;
                }
            }
            for (var ty = 0; ty < tilesY; ty++)
            {
                for (var tx = 0; tx < tilesX; tx++)
                {
                    int low = 255, high = 0;
                    for (var ny = Math.Max(0, ty - 1); ny <= Math.Min(tilesY - 1, ty + 1); ny++)
                    {
                        for (var nx = Math.Max(0, tx - 1); nx <= Math.Min(tilesX - 1, tx + 1); nx++)
                        {
                            low = Math.Min(low, _tileMin[ny * tilesX + nx]);
                            high = Math.Max(high, _tileMax[ny * tilesX + nx]);
                        }
                    }
                    var threshold = high - low < MinTileContrast ? -1 : (low + high) / 2;
                    var endY = Math.Min(height, (ty + 1) * Tile);
                    var endX = Math.Min(width, (tx + 1) * Tile);
                    for (var y = ty * Tile; y < endY; y++)
                    {
                        var row = (region.Y + y) * image.Width + region.X;
                        var output = y * width;
                        for (var x = tx * Tile; x < endX; x++)
                            _dark[output + x] = image.Data[row + x] <= threshold ? (byte)1 : (byte)0;
                    }
                }
            }
        }

        bool FloodComponent(int seed, int width, int height, out Vector2 min, out Vector2 max)
        {
            int minX = width, minY = height, maxX = 0, maxY = 0;
            var touchesBorder = false;
            _queue.Clear();
            _queue.Enqueue(seed);
            _dark[seed] = 2;
            while (_queue.Count > 0)
            {
                var index = _queue.Dequeue();
                var x = index % width;
                var y = index / width;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                if (x == 0 || y == 0 || x == width - 1 || y == height - 1)
                {
                    touchesBorder = true;
                    continue;
                }
                Visit(index - 1);
                Visit(index + 1);
                Visit(index - width);
                Visit(index + width);
            }
            min = new Vector2(minX, minY);
            max = new Vector2(maxX, maxY);
            return !touchesBorder;
        }

        void Visit(int index)
        {
            if (_dark[index] != 1) return;
            _dark[index] = 2;
            _queue.Enqueue(index);
        }

        static readonly int[] StepX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        static readonly int[] StepY = { 0, 1, 1, 1, 0, -1, -1, -1 };

        void TraceContour(int startX, int startY, int width, int height)
        {
            _contour.Clear();
            int x = startX, y = startY, direction = 7;
            var limit = 4 * (width + height);
            do
            {
                _contour.Add(new Vector2(x, y));
                var found = false;
                var first = (direction + (direction % 2 == 0 ? 7 : 6)) % 8;
                for (var i = 0; i < 8; i++)
                {
                    var candidate = (first + i) % 8;
                    var nx = x + StepX[candidate];
                    var ny = y + StepY[candidate];
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height || _dark[ny * width + nx] == 0) continue;
                    x = nx;
                    y = ny;
                    direction = candidate;
                    found = true;
                    break;
                }
                if (!found) return;
            } while ((x != startX || y != startY) && _contour.Count < limit);
        }

        void TryQuad(GrayImage image, Vector2 offset, float scale, List<TagDetection> results)
        {
            if (_contour.Count < 24) return;
            Span<int> corner = stackalloc int[4];
            if (!FitQuad(corner)) return;
            Span<Vector2> quad = stackalloc Vector2[4];
            for (var i = 0; i < 4; i++)
                quad[i] = (_contour[corner[i]] + offset + new Vector2(0.5f)) * scale - new Vector2(0.5f);
            var shortest = float.MaxValue;
            for (var i = 0; i < 4; i++) shortest = MathF.Min(shortest, Vector2.Distance(quad[i], quad[(i + 1) % 4]));
            if (shortest < MinSidePixels * 0.6f) return;
            if (!Refine(image, quad, 1.5f * scale)) return;
            if (!Refine(image, quad, 1.5f)) return;
            if (!_homography.FromUnitSquare(quad)) return;
            if (!ReadModules(image, out var contrast)) return;
            if (!Tag36h11.TryDecode(_modules, out var id, out var rotation, out var hamming)) return;
            var side = 0f;
            for (var i = 0; i < 4; i++) side += Vector2.Distance(quad[i], quad[(i + 1) % 4]) * 0.25f;
            results.Add(new TagDetection
            {
                Id = id,
                Hamming = hamming,
                Contrast = contrast,
                SidePixels = side,
                TopLeft = quad[rotation % 4],
                TopRight = quad[(rotation + 1) % 4],
                BottomRight = quad[(rotation + 2) % 4],
                BottomLeft = quad[(rotation + 3) % 4]
            });
        }

        bool FitQuad(Span<int> corner)
        {
            var centroid = Vector2.Zero;
            foreach (var point in _contour) centroid += point;
            centroid /= _contour.Count;
            var first = Farthest(centroid);
            var third = Farthest(_contour[first]);
            var axis = _contour[third] - _contour[first];
            float positive = 0f, negative = 0f;
            int second = -1, fourth = -1;
            for (var i = 0; i < _contour.Count; i++)
            {
                var side = Geometry.Polygons.Cross(axis, _contour[i] - _contour[first]);
                if (side > positive)
                {
                    positive = side;
                    second = i;
                }
                if (side < negative)
                {
                    negative = side;
                    fourth = i;
                }
            }
            if (second < 0 || fourth < 0) return false;
            corner[0] = first;
            corner[1] = fourth;
            corner[2] = third;
            corner[3] = second;
            var a = _contour[corner[0]];
            var b = _contour[corner[1]];
            var c = _contour[corner[2]];
            var d = _contour[corner[3]];
            var perimeter = Vector2.Distance(a, b) + Vector2.Distance(b, c) + Vector2.Distance(c, d) + Vector2.Distance(d, a);
            var area = MathF.Abs(Geometry.Polygons.Cross(c - a, d - b)) * 0.5f;
            if (area < perimeter * perimeter / 16f * 0.2f) return false;
            var tolerance = MathF.Max(1.6f, perimeter * 0.02f);
            var outliers = 0;
            foreach (var point in _contour)
            {
                var distance = MathF.Min(
                    MathF.Min(Geometry.Polygons.DistanceToSegment(point, a, b), Geometry.Polygons.DistanceToSegment(point, b, c)),
                    MathF.Min(Geometry.Polygons.DistanceToSegment(point, c, d), Geometry.Polygons.DistanceToSegment(point, d, a)));
                if (distance > tolerance) outliers++;
            }
            return outliers <= _contour.Count * 0.08f;
        }

        int Farthest(Vector2 from)
        {
            var best = -1f;
            var index = 0;
            for (var i = 0; i < _contour.Count; i++)
            {
                var distance = Vector2.DistanceSquared(from, _contour[i]);
                if (distance <= best) continue;
                best = distance;
                index = i;
            }
            return index;
        }

        static bool Refine(GrayImage image, Span<Vector2> quad, float range)
        {
            Span<Vector2> origins = stackalloc Vector2[4];
            Span<Vector2> directions = stackalloc Vector2[4];
            var center = (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f;
            for (var side = 0; side < 4; side++)
            {
                var a = quad[side];
                var b = quad[(side + 1) % 4];
                var edge = b - a;
                var length = edge.Length();
                if (length < 4f) return false;
                edge /= length;
                var normal = new Vector2(-edge.Y, edge.X);
                if (Vector2.Dot(normal, (a + b) * 0.5f - center) < 0f) normal = -normal;
                var samples = Math.Clamp((int)length, 8, 64);
                var sum = Vector2.Zero;
                var weightSum = 0f;
                float xx = 0f, xy = 0f, yy = 0f;
                for (var i = 0; i < samples; i++)
                {
                    var point = a + edge * (length * (0.08f + 0.84f * i / (samples - 1)));
                    float moment = 0f, weight = 0f;
                    for (var n = -range; n <= range; n += 0.25f)
                    {
                        var inner = point + normal * (n - 0.5f);
                        var outer = point + normal * (n + 0.5f);
                        if (!image.InBounds(inner.X, inner.Y) || !image.InBounds(outer.X, outer.Y)) continue;
                        var gradient = image.Sample(outer.X, outer.Y) - image.Sample(inner.X, inner.Y);
                        if (gradient <= 2f) continue;
                        gradient *= gradient;
                        moment += gradient * n;
                        weight += gradient;
                    }
                    if (weight <= 0f) continue;
                    var refined = point + normal * (moment / weight);
                    sum += refined;
                    weightSum += 1f;
                    xx += refined.X * refined.X;
                    xy += refined.X * refined.Y;
                    yy += refined.Y * refined.Y;
                }
                if (weightSum < samples * 0.5f) return false;
                var mean = sum / weightSum;
                var cxx = xx / weightSum - mean.X * mean.X;
                var cxy = xy / weightSum - mean.X * mean.Y;
                var cyy = yy / weightSum - mean.Y * mean.Y;
                var angle = 0.5f * MathF.Atan2(2f * cxy, cxx - cyy);
                origins[side] = mean;
                directions[side] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            }
            for (var i = 0; i < 4; i++)
            {
                var previous = (i + 3) % 4;
                var denominator = Geometry.Polygons.Cross(directions[previous], directions[i]);
                if (MathF.Abs(denominator) < 0.05f) return false;
                var t = Geometry.Polygons.Cross(origins[i] - origins[previous], directions[i]) / denominator;
                var refined = origins[previous] + directions[previous] * t;
                if (Vector2.Distance(refined, quad[i]) > range * 4f) return false;
                quad[i] = refined;
            }
            return true;
        }

        bool ReadModules(GrayImage image, out float contrast)
        {
            const int modules = Tag36h11.BorderModules;
            contrast = 0f;
            float white = 0f, black = 0f;
            for (var i = 0; i < modules; i++)
            {
                white += Module(image, i, -1) + Module(image, i, modules) + Module(image, -1, i) + Module(image, modules, i);
                black += Module(image, i, 0) + Module(image, i, modules - 1) + Module(image, 0, i) + Module(image, modules - 1, i);
            }
            white /= modules * 4;
            black /= modules * 4;
            contrast = white - black;
            if (contrast < 18f) return false;
            var threshold = (white + black) * 0.5f;
            var borderErrors = 0;
            for (var y = 0; y < modules; y++)
            {
                for (var x = 0; x < modules; x++)
                {
                    var value = Module(image, x, y) > threshold;
                    _modules[y * modules + x] = value;
                    if (value && (x == 0 || y == 0 || x == modules - 1 || y == modules - 1)) borderErrors++;
                }
            }
            return borderErrors <= 2;
        }

        float Module(GrayImage image, int x, int y)
        {
            const float scale = 2f / Tag36h11.BorderModules;
            var sum = 0f;
            for (var i = -1; i <= 1; i += 2)
            {
                for (var j = -1; j <= 1; j += 2)
                {
                    var point = _homography.Map((x + 0.5f + i * 0.15f) * scale - 1f, (y + 0.5f + j * 0.15f) * scale - 1f);
                    sum += image.Sample(point.X, point.Y);
                }
            }
            return sum * 0.25f;
        }

        static void Ensure(ref byte[] buffer, int size)
        {
            if (buffer.Length < size) buffer = new byte[size];
        }
    }
}
