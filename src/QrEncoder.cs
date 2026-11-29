using System;
using System.Collections.Generic;
using System.Text;

namespace AgentDock
{
    public class QrMatrixResult
    {
        public int version { get; set; }
        public int size { get; set; }
        public int[] flatModules { get; set; }
    }

    // Compact zero-dependency ISO/IEC 18004 QR Code encoder (Byte mode, ECC Level L, Versions 1..6, max 134 bytes).
    // Allows AgentDock to render scannable mobile LAN onboarding QR codes completely offline.
    public static class QrEncoder
    {
        private static readonly int[] DataCodewordsL = new int[] { 0, 19, 34, 55, 80, 108, 136 };
        private static readonly int[] EcPerBlockL = new int[] { 0, 7, 10, 15, 20, 26, 18 };
        private static readonly int[] NumBlocksL = new int[] { 0, 1, 1, 1, 1, 1, 2 };
        private static readonly int[][] AlignCoords = new int[][]
        {
            new int[0],
            new int[0],
            new int[] { 6, 18 },
            new int[] { 6, 22 },
            new int[] { 6, 26 },
            new int[] { 6, 30 },
            new int[] { 6, 34 }
        };

        private static readonly byte[] GfExp = new byte[512];
        private static readonly byte[] GfLog = new byte[256];

        static QrEncoder()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if ((x & 0x100) != 0) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++) GfExp[i] = GfExp[i - 255];
        }

        private static byte GfMul(byte a, byte b)
        {
            if (a == 0 || b == 0) return 0;
            return GfExp[GfLog[a] + GfLog[b]];
        }

        private static byte[] ComputeRsEc(byte[] data, int offset, int len, int ecCount)
        {
            byte[] gen = new byte[ecCount + 1];
            gen[0] = 1;
            for (int i = 0; i < ecCount; i++)
            {
                byte root = GfExp[i];
                for (int j = i + 1; j >= 1; j--)
                {
                    gen[j] = (byte)(gen[j] ^ GfMul(gen[j - 1], root));
                }
            }

            byte[] rem = new byte[ecCount];
            for (int i = 0; i < len; i++)
            {
                byte factor = (byte)(data[offset + i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, ecCount - 1);
                rem[ecCount - 1] = 0;
                if (factor != 0)
                {
                    for (int j = 0; j < ecCount; j++)
                    {
                        rem[j] ^= GfMul(gen[j + 1], factor);
                    }
                }
            }
            return rem;
        }

        public static QrMatrixResult Encode(string text)
        {
            byte[] raw = Encoding.UTF8.GetBytes(text ?? "");
            int ver = 1;
            while (ver <= 6 && raw.Length + 2 > DataCodewordsL[ver]) ver++;
            if (ver > 6) throw new ArgumentException("QR payload exceeds 134 bytes");

            int dataCap = DataCodewordsL[ver];
            int ecCount = EcPerBlockL[ver];
            int blocks = NumBlocksL[ver];

            List<int> bits = new List<int>();
            // Byte mode indicator (0100) + 8-bit length
            AppendBits(bits, 0x4, 4);
            AppendBits(bits, raw.Length, 8);
            for (int i = 0; i < raw.Length; i++) AppendBits(bits, raw[i], 8);
            AppendBits(bits, 0, Math.Min(4, dataCap * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(0);

            byte[] dataBytes = new byte[dataCap];
            int idx = 0;
            for (int b = 0; b < bits.Count && idx < dataCap; b += 8)
            {
                int val = 0;
                for (int k = 0; k < 8; k++) val = (val << 1) | bits[b + k];
                dataBytes[idx++] = (byte)val;
            }
            int padToggle = 0;
            while (idx < dataCap)
            {
                dataBytes[idx++] = (padToggle % 2 == 0) ? (byte)0xEC : (byte)0x11;
                padToggle++;
            }

            // Build interleaved codewords (1 block for V1..5, 2 equal blocks for V6)
            int blockDataLen = dataCap / blocks;
            byte[][] dataBlocks = new byte[blocks][];
            byte[][] ecBlocks = new byte[blocks][];
            for (int b = 0; b < blocks; b++)
            {
                dataBlocks[b] = new byte[blockDataLen];
                Array.Copy(dataBytes, b * blockDataLen, dataBlocks[b], 0, blockDataLen);
                ecBlocks[b] = ComputeRsEc(dataBlocks[b], 0, blockDataLen, ecCount);
            }

            List<byte> allCodewords = new List<byte>();
            for (int i = 0; i < blockDataLen; i++)
            {
                for (int b = 0; b < blocks; b++) allCodewords.Add(dataBlocks[b][i]);
            }
            for (int i = 0; i < ecCount; i++)
            {
                for (int b = 0; b < blocks; b++) allCodewords.Add(ecBlocks[b][i]);
            }

            int n = 17 + 4 * ver;
            int[,] grid = new int[n, n];
            bool[,] isFn = new bool[n, n];

            DrawFinder(grid, isFn, 0, 0, n);
            DrawFinder(grid, isFn, n - 7, 0, n);
            DrawFinder(grid, isFn, 0, n - 7, n);

            int[] ap = AlignCoords[ver];
            for (int r = 0; r < ap.Length; r++)
            {
                for (int c = 0; c < ap.Length; c++)
                {
                    if ((r == 0 && c == 0) || (r == 0 && c == ap.Length - 1) || (r == ap.Length - 1 && c == 0)) continue;
                    DrawAlign(grid, isFn, ap[r], ap[c]);
                }
            }

            for (int i = 8; i < n - 8; i++)
            {
                SetFn(grid, isFn, 6, i, i % 2 == 0);
                SetFn(grid, isFn, i, 6, i % 2 == 0);
            }
            SetFn(grid, isFn, n - 8, 8, true); // dark module

            // Reserve format info strips
            for (int i = 0; i <= 8; i++)
            {
                if (!isFn[8, i]) { isFn[8, i] = true; }
                if (!isFn[i, 8]) { isFn[i, 8] = true; }
            }
            for (int i = n - 8; i < n; i++)
            {
                isFn[8, i] = true;
                if (i < n - 7) isFn[i, 8] = true;
                else isFn[i, 8] = true;
            }

            // Place data + EC bits in standard zigzag order
            List<int> streamBits = new List<int>(allCodewords.Count * 8 + 7);
            for (int i = 0; i < allCodewords.Count; i++) AppendBits(streamBits, allCodewords[i], 8);
            while (streamBits.Count < n * n) streamBits.Add(0);

            int bitIdx = 0;
            bool up = true;
            for (int rightCol = n - 1; rightCol >= 1; rightCol -= 2)
            {
                if (rightCol == 6) rightCol--;
                for (int step = 0; step < n; step++)
                {
                    int row = up ? (n - 1 - step) : step;
                    for (int dc = 0; dc < 2; dc++)
                    {
                        int col = rightCol - dc;
                        if (isFn[row, col]) continue;
                        int bit = bitIdx < streamBits.Count ? streamBits[bitIdx++] : 0;
                        // Mask pattern 0: (row + col) % 2 == 0
                        if (((row + col) & 1) == 0) bit ^= 1;
                        grid[row, col] = bit;
                    }
                }
                up = !up;
            }

            // Compute exact 15-bit format info for ECC L (01) + Mask 0 (000) -> data=01000=8
            int fmtData = 8 << 10;
            int remBch = fmtData;
            for (int i = 14; i >= 10; i--)
            {
                if (((remBch >> i) & 1) != 0) remBch ^= (0x537 << (i - 10));
            }
            int fmtBits = (fmtData | remBch) ^ 0x5412;
            for (int i = 0; i <= 5; i++)
            {
                int b = (fmtBits >> (14 - i)) & 1;
                grid[8, i] = b;
                grid[n - 1 - i, 8] = b;
            }
            grid[8, 7] = (fmtBits >> 8) & 1;
            grid[8, 8] = (fmtBits >> 7) & 1;
            grid[7, 8] = (fmtBits >> 6) & 1;
            grid[n - 7, 8] = (fmtBits >> 8) & 1;
            for (int i = 0; i < 6; i++)
            {
                int b = (fmtBits >> i) & 1;
                grid[i, 8] = b;
                grid[8, n - 1 - i] = b;
            }
            grid[8, n - 7] = (fmtBits >> 6) & 1;
            grid[8, n - 8] = (fmtBits >> 7) & 1;

            int[] flat = new int[n * n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++) flat[r * n + c] = grid[r, c];
            }
            return new QrMatrixResult { version = ver, size = n, flatModules = flat };
        }

        private static void AppendBits(List<int> list, int val, int count)
        {
            for (int i = count - 1; i >= 0; i--) list.Add((val >> i) & 1);
        }

        private static void SetFn(int[,] g, bool[,] fn, int r, int c, bool dark)
        {
            fn[r, c] = true;
            g[r, c] = dark ? 1 : 0;
        }

        private static void DrawFinder(int[,] g, bool[,] fn, int r0, int c0, int n)
        {
            for (int dr = -1; dr <= 7; dr++)
            {
                for (int dc = -1; dc <= 7; dc++)
                {
                    int r = r0 + dr;
                    int c = c0 + dc;
                    if (r < 0 || r >= n || c < 0 || c >= n) continue;
                    bool dark = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6
                        && (dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                    SetFn(g, fn, r, c, dark);
                }
            }
        }

        private static void DrawAlign(int[,] g, bool[,] fn, int cr, int cc)
        {
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dc = -2; dc <= 2; dc++)
                {
                    bool dark = Math.Abs(dr) == 2 || Math.Abs(dc) == 2 || (dr == 0 && dc == 0);
                    SetFn(g, fn, cr + dr, cc + dc, dark);
                }
            }
        }
    }
}
