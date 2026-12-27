using System.Collections.Generic;

namespace DustHunters.Core.FiducialTracking
{
    public static class Tag36h11
    {
        public const int Bits = 36;
        public const int BorderModules = 8;
        public const int MaxHamming = 3;

        static readonly ulong[] Codes =
        {
            0x0000000d7e00984bUL, 0x0000000dda664ca7UL, 0x0000000dc4a1c821UL,
            0x0000000e17b470e9UL, 0x0000000ef91d01b1UL, 0x0000000f429cdd73UL,
            0x000000005da29225UL, 0x00000001106cba43UL, 0x0000000223bed79dUL,
            0x000000021f51213cUL, 0x000000033eb19ca6UL, 0x00000003f76eb0f8UL,
            0x0000000469a97414UL, 0x000000045dcfe0b0UL, 0x00000004a6465f72UL,
            0x000000051801db96UL, 0x00000005eb946b4eUL, 0x000000068a7cc2ecUL,
            0x00000006f0ba2652UL, 0x000000078765559dUL, 0x000000087b83d129UL,
            0x000000086cc4a5c5UL, 0x00000008b64df90fUL, 0x00000009c577b611UL,
            0x0000000a3810f2f5UL, 0x0000000af4d75b83UL, 0x0000000b59a03fefUL,
            0x0000000bb1096f85UL, 0x0000000d1b92fc76UL, 0x0000000d0dd509d2UL,
        };

        static readonly int[] BitX = { 1, 2, 3, 4, 5, 2, 3, 4, 3, 6, 6, 6, 6, 6, 5, 5, 5, 4, 6, 5, 4, 3, 2, 5, 4, 3, 4, 1, 1, 1, 1, 1, 2, 2, 2, 3 };
        static readonly int[] BitY = { 1, 1, 1, 1, 1, 2, 2, 2, 3, 1, 2, 3, 4, 5, 2, 3, 4, 3, 6, 6, 6, 6, 6, 5, 5, 5, 4, 6, 5, 4, 3, 2, 5, 4, 3, 4 };

        public static int Count => Codes.Length;

        public static bool IsWhite(int id, int x, int y)
        {
            for (var i = 0; i < Bits; i++)
                if (BitX[i] == x && BitY[i] == y)
                    return (Codes[id] >> (Bits - 1 - i) & 1UL) != 0;
            return false;
        }

        public static bool TryDecode(IReadOnlyList<bool> modules, out int id, out int rotation, out int hamming)
        {
            id = -1;
            rotation = 0;
            hamming = int.MaxValue;
            for (var r = 0; r < 4; r++)
            {
                var code = 0UL;
                for (var i = 0; i < Bits; i++)
                {
                    Rotate(BitX[i], BitY[i], r, out var x, out var y);
                    code = code << 1 | (modules[y * BorderModules + x] ? 1UL : 0UL);
                }
                for (var c = 0; c < Codes.Length; c++)
                {
                    var distance = PopCount(code ^ Codes[c]);
                    if (distance >= hamming) continue;
                    hamming = distance;
                    id = c;
                    rotation = r;
                }
            }
            return hamming <= MaxHamming;
        }

        static void Rotate(int x, int y, int quarterTurns, out int rx, out int ry)
        {
            rx = x;
            ry = y;
            for (var i = 0; i < quarterTurns; i++)
            {
                var previous = rx;
                rx = BorderModules - 1 - ry;
                ry = previous;
            }
        }

        static int PopCount(ulong value)
        {
            var count = 0;
            while (value != 0)
            {
                value &= value - 1;
                count++;
            }
            return count;
        }
    }
}
