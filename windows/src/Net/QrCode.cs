using System;
using System.Collections.Generic;
using System.Text;

namespace SolDisplay.Net
{
    /// <summary>
    /// Minimal ISO/IEC 18004 QR Code generator (Byte mode, ECC Level M, Versions 1..10, up to 213 UTF-8 bytes).
    /// Zero third-party dependencies.
    /// </summary>
    public static class QrCode
    {
        // (version, totalCodewords, ecPerBlock, g1Blocks, g1Data, g2Blocks, g2Data) for ECC Level M
        private static readonly int[][] Table =
        {
            new[] {  1,  26, 10, 1, 16, 0,  0 },
            new[] {  2,  44, 16, 1, 28, 0,  0 },
            new[] {  3,  70, 26, 1, 44, 0,  0 },
            new[] {  4, 100, 18, 2, 32, 0,  0 },
            new[] {  5, 134, 24, 2, 43, 0,  0 },
            new[] {  6, 172, 16, 4, 27, 0,  0 },
            new[] {  7, 196, 18, 4, 31, 0,  0 },
            new[] {  8, 242, 22, 2, 38, 2, 39 },
            new[] {  9, 292, 22, 3, 36, 2, 37 },
            new[] { 10, 346, 26, 4, 43, 1, 44 },
        };

        private static readonly int[][] Align =
        {
            new int[0],
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 },
            new[] { 6, 34 },
            new[] { 6, 22, 38 },
            new[] { 6, 24, 42 },
            new[] { 6, 26, 46 },
            new[] { 6, 28, 50 },
        };

        public static bool[,] Encode(string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            int[] spec = null;
            foreach (var row in Table)
            {
                int cap = row[3] * row[4] + row[5] * row[6];
                int overhead = row[0] < 10 ? 2 : 3;
                if (utf8.Length + overhead <= cap) { spec = row; break; }
            }
            if (spec == null) throw new ArgumentException("QR payload too long");

            int ver = spec[0], ecLen = spec[2], g1b = spec[3], g1d = spec[4], g2b = spec[5], g2d = spec[6];
            int dataCap = g1b * g1d + g2b * g2d;

            var bits = new List<bool>(dataCap * 8);
            AppendBits(bits, 0x4, 4); // Byte mode
            AppendBits(bits, utf8.Length, ver < 10 ? 8 : 16);
            foreach (byte b in utf8) AppendBits(bits, b, 8);
            int term = Math.Min(4, dataCap * 8 - bits.Count);
            AppendBits(bits, 0, term);
            while ((bits.Count & 7) != 0) bits.Add(false);

            var data = new byte[dataCap];
            for (int i = 0; i < bits.Count / 8; i++)
            {
                int v = 0;
                for (int b = 0; b < 8; b++) v = (v << 1) | (bits[i * 8 + b] ? 1 : 0);
                data[i] = (byte)v;
            }
            for (int i = bits.Count / 8, pad = 0; i < dataCap; i++, pad ^= 1)
                data[i] = (byte)(pad == 0 ? 0xEC : 0x11);

            // Split into RS blocks & interleave.
            int totalBlocks = g1b + g2b;
            var dBlocks = new byte[totalBlocks][];
            var eBlocks = new byte[totalBlocks][];
            byte[] poly = RsPoly(ecLen);
            int pos = 0;
            for (int i = 0; i < totalBlocks; i++)
            {
                int len = i < g1b ? g1d : g2d;
                dBlocks[i] = new byte[len];
                Buffer.BlockCopy(data, pos, dBlocks[i], 0, len);
                pos += len;
                eBlocks[i] = RsRemainder(dBlocks[i], poly);
            }

            var codewords = new List<byte>(spec[1]);
            int maxD = Math.Max(g1d, g2d);
            for (int i = 0; i < maxD; i++)
                for (int b = 0; b < totalBlocks; b++)
                    if (i < dBlocks[b].Length) codewords.Add(dBlocks[b][i]);
            for (int i = 0; i < ecLen; i++)
                for (int b = 0; b < totalBlocks; b++)
                    codewords.Add(eBlocks[b][i]);

            int size = 17 + ver * 4;
            var mod = new bool[size, size];
            var fn = new bool[size, size];

            DrawFinder(mod, fn, 0, 0);
            DrawFinder(mod, fn, size - 7, 0);
            DrawFinder(mod, fn, 0, size - 7);
            for (int i = 8; i < size - 8; i++)
            {
                SetFn(mod, fn, 6, i, (i & 1) == 0);
                SetFn(mod, fn, i, 6, (i & 1) == 0);
            }
            int[] al = Align[ver - 1];
            foreach (int r in al)
                foreach (int c in al)
                    // Only the three finder corners have no alignment pattern; the ones on the timing lines are needed.
                    if (!((r == 6 && (c == 6 || c == size - 7)) || (r == size - 7 && c == 6))) DrawAlign(mod, fn, r, c);

            // Reserve format info & dark module; version info for v >= 7.
            for (int i = 0; i < 9; i++) { fn[8, i] = true; fn[i, 8] = true; }
            for (int i = 0; i < 8; i++) { fn[8, size - 1 - i] = true; fn[size - 1 - i, 8] = true; }
            SetFn(mod, fn, size - 8, 8, true);
            if (ver >= 7) DrawVersion(mod, fn, ver);

            // Place data bits in zigzag columns.
            int bitIdx = 0;
            bool up = true;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = up ? size - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (fn[y, x]) continue;
                        bool dark = false;
                        if (bitIdx < codewords.Count * 8)
                            dark = ((codewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                        bitIdx++;
                        mod[y, x] = dark;
                    }
                }
                up = !up;
            }

            // Pick lowest-penalty mask (0..7).
            int bestMask = 0, bestPen = int.MaxValue;
            bool[,] best = null;
            for (int m = 0; m < 8; m++)
            {
                var cand = (bool[,])mod.Clone();
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                        if (!fn[r, c] && MaskBit(m, r, c)) cand[r, c] = !cand[r, c];
                DrawFormat(cand, m);
                int pen = Penalty(cand);
                if (pen < bestPen) { bestPen = pen; bestMask = m; best = cand; }
            }
            return best;
        }

        private static void AppendBits(List<bool> bits, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--) bits.Add(((val >> i) & 1) != 0);
        }

        private static void SetFn(bool[,] mod, bool[,] fn, int r, int c, bool dark)
        {
            mod[r, c] = dark;
            fn[r, c] = true;
        }

        private static void DrawFinder(bool[,] mod, bool[,] fn, int top, int left)
        {
            int size = mod.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
                for (int dx = -1; dx <= 7; dx++)
                {
                    int r = top + dy, c = left + dx;
                    if (r < 0 || r >= size || c < 0 || c >= size) continue;
                    int d = Math.Max(Math.Abs(dx - 3), Math.Abs(dy - 3));
                    SetFn(mod, fn, r, c, d != 2 && d != 4);
                }
        }

        private static void DrawAlign(bool[,] mod, bool[,] fn, int cr, int cc)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    SetFn(mod, fn, cr + dy, cc + dx, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        private static void DrawFormat(bool[,] mod, int mask)
        {
            int size = mod.GetLength(0);
            int data = (0 << 3) | mask; // Level M = 00
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;

            for (int i = 0; i <= 5; i++) mod[i, 8] = ((bits >> i) & 1) != 0;
            mod[7, 8] = ((bits >> 6) & 1) != 0;
            mod[8, 8] = ((bits >> 7) & 1) != 0;
            mod[8, 7] = ((bits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) mod[8, 14 - i] = ((bits >> i) & 1) != 0;

            for (int i = 0; i < 8; i++) mod[8, size - 1 - i] = ((bits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) mod[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
            mod[size - 8, 8] = true;
        }

        private static void DrawVersion(bool[,] mod, bool[,] fn, int ver)
        {
            int size = mod.GetLength(0);
            int rem = ver;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int bits = (ver << 12) | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                int a = size - 11 + i % 3, b = i / 3;
                SetFn(mod, fn, a, b, bit);
                SetFn(mod, fn, b, a, bit);
            }
        }

        private static bool MaskBit(int m, int r, int c)
        {
            switch (m)
            {
                case 0: return ((r + c) & 1) == 0;
                case 1: return (r & 1) == 0;
                case 2: return c % 3 == 0;
                case 3: return (r + c) % 3 == 0;
                case 4: return (((r / 2) + (c / 3)) & 1) == 0;
                case 5: return (r * c) % 2 + (r * c) % 3 == 0;
                case 6: return (((r * c) % 2 + (r * c) % 3) & 1) == 0;
                default: return (((r + c) % 2 + (r * c) % 3) & 1) == 0;
            }
        }

        private static int Penalty(bool[,] m)
        {
            int n = m.GetLength(0), pen = 0, dark = 0;
            for (int r = 0; r < n; r++)
            {
                int runR = 1, runC = 1;
                for (int c = 0; c < n; c++)
                {
                    if (m[r, c]) dark++;
                    if (c > 0)
                    {
                        if (m[r, c] == m[r, c - 1]) { if (++runR == 5) pen += 3; else if (runR > 5) pen++; } else runR = 1;
                        if (m[c, r] == m[c - 1, r]) { if (++runC == 5) pen += 3; else if (runC > 5) pen++; } else runC = 1;
                    }
                    if (r + 1 < n && c + 1 < n && m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c] && m[r, c] == m[r + 1, c + 1]) pen += 3;
                }
            }
            int k = Math.Abs(dark * 20 - n * n * 10) / (n * n);
            return pen + k * 10;
        }

        private static byte GfMul(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static byte[] RsPoly(int degree)
        {
            var res = new byte[degree];
            res[degree - 1] = 1;
            byte root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    res[j] = GfMul(res[j], root);
                    if (j + 1 < degree) res[j] ^= res[j + 1];
                }
                root = GfMul(root, 0x02);
            }
            return res;
        }

        private static byte[] RsRemainder(byte[] data, byte[] poly)
        {
            var rem = new byte[poly.Length];
            foreach (byte b in data)
            {
                byte factor = (byte)(b ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, rem.Length - 1);
                rem[rem.Length - 1] = 0;
                for (int i = 0; i < poly.Length; i++) rem[i] ^= GfMul(poly[i], factor);
            }
            return rem;
        }
    }
}
