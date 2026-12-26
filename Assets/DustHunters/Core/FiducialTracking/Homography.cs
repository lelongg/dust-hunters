using System;
using System.Numerics;

namespace DustHunters.Core.FiducialTracking
{
    public sealed class Homography
    {
        readonly double[] _h = new double[9];
        readonly double[,] _system = new double[8, 9];

        public double this[int row, int column] => _h[row * 3 + column];

        public bool FromUnitSquare(ReadOnlySpan<Vector2> corners)
        {
            ReadOnlySpan<double> xs = stackalloc double[] { -1, 1, 1, -1 };
            ReadOnlySpan<double> ys = stackalloc double[] { -1, -1, 1, 1 };
            for (var i = 0; i < 4; i++)
            {
                double x = xs[i], y = ys[i], u = corners[i].X, v = corners[i].Y;
                SetRow(i * 2, x, y, 1, 0, 0, 0, -u * x, -u * y, u);
                SetRow(i * 2 + 1, 0, 0, 0, x, y, 1, -v * x, -v * y, v);
            }
            if (!LinearSolver.Solve(_system, 8, _h)) return false;
            _h[8] = 1;
            return true;
        }

        public Vector2 Map(double x, double y)
        {
            var w = _h[6] * x + _h[7] * y + _h[8];
            return new Vector2(
                (float)((_h[0] * x + _h[1] * y + _h[2]) / w),
                (float)((_h[3] * x + _h[4] * y + _h[5]) / w));
        }

        void SetRow(int row, double a, double b, double c, double d, double e, double f, double g, double h, double rhs)
        {
            _system[row, 0] = a;
            _system[row, 1] = b;
            _system[row, 2] = c;
            _system[row, 3] = d;
            _system[row, 4] = e;
            _system[row, 5] = f;
            _system[row, 6] = g;
            _system[row, 7] = h;
            _system[row, 8] = rhs;
        }
    }

    public static class LinearSolver
    {
        public static bool Solve(double[,] augmented, int size, double[] solution)
        {
            for (var column = 0; column < size; column++)
            {
                var pivot = column;
                for (var row = column + 1; row < size; row++)
                    if (Math.Abs(augmented[row, column]) > Math.Abs(augmented[pivot, column]))
                        pivot = row;
                if (Math.Abs(augmented[pivot, column]) < 1e-12) return false;
                if (pivot != column)
                    for (var k = column; k <= size; k++)
                        (augmented[pivot, k], augmented[column, k]) = (augmented[column, k], augmented[pivot, k]);
                for (var row = column + 1; row < size; row++)
                {
                    var factor = augmented[row, column] / augmented[column, column];
                    if (factor == 0) continue;
                    for (var k = column; k <= size; k++) augmented[row, k] -= factor * augmented[column, k];
                }
            }
            for (var row = size - 1; row >= 0; row--)
            {
                var value = augmented[row, size];
                for (var k = row + 1; k < size; k++) value -= augmented[row, k] * solution[k];
                solution[row] = value / augmented[row, row];
            }
            return true;
        }
    }
}
