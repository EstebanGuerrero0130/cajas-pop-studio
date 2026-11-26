using System;
using System.Collections.Generic;
using System.Text;

namespace CajasPop
{
    /// Generador ligero de códigos QR (ISO/IEC 18004, modo Byte, ECC-L, versiones 1 a 6).
    public static class CodigoQR
    {
        static readonly int[] CapDatos = { 0, 17, 32, 53, 78, 106, 134 }; // bytes útiles en modo Byte (ECC-L)
        static readonly int[] TotalCodewords = { 0, 26, 44, 70, 100, 134, 172 };
        static readonly int[] EcPorBloque = { 0, 7, 10, 15, 20, 26, 18 };
        static readonly int[] Bloques = { 0, 1, 1, 1, 1, 1, 2 };
        static readonly int[][] Alineacion =
        {
            new int[0],
            new int[0],
            new[] { 6, 18 },
            new[] { 6, 22 },
            new[] { 6, 26 },
            new[] { 6, 30 },
            new[] { 6, 34 },
        };

        public static bool[,] Generar(string texto)
        {
            byte[] raw = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(texto) ? "https://github.com" : texto);
            int ver = 1;
            while (ver <= 6 && raw.Length > CapDatos[ver]) ver++;
            if (ver > 6) { ver = 6; Array.Resize(ref raw, CapDatos[6]); }

            int n = 17 + 4 * ver;
            int totalCw = TotalCodewords[ver];
            int nb = Bloques[ver], ecLen = EcPorBloque[ver];
            int dataCw = totalCw - nb * ecLen;

            // armar flujo de bits (modo 0100 + longitud 8 bits + datos + terminador + relleno)
            List<int> bits = new List<int>();
            Action<int, int> push = (v, len) => { for (int i = len - 1; i >= 0; i--) bits.Add((v >> i) & 1); };
            push(4, 4);
            push(raw.Length, 8);
            foreach (byte b in raw) push(b, 8);
            int maxBits = dataCw * 8;
            push(0, Math.Min(4, maxBits - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(0);
            int pad = 0;
            while (bits.Count < maxBits) { push(pad % 2 == 0 ? 0xEC : 0x11, 8); pad++; }

            byte[] data = new byte[dataCw];
            for (int i = 0; i < dataCw; i++)
            {
                int v = 0;
                for (int b = 0; b < 8; b++) v = (v << 1) | bits[i * 8 + b];
                data[i] = (byte)v;
            }

            // bloques e intercalado Reed-Solomon
            int cwPorBloque = dataCw / nb;
            byte[][] db = new byte[nb][], eb = new byte[nb][];
            for (int b = 0; b < nb; b++)
            {
                db[b] = new byte[cwPorBloque];
                Array.Copy(data, b * cwPorBloque, db[b], 0, cwPorBloque);
                eb[b] = ReedSolomon(db[b], ecLen);
            }
            List<byte> finalCw = new List<byte>(totalCw);
            for (int i = 0; i < cwPorBloque; i++) for (int b = 0; b < nb; b++) finalCw.Add(db[b][i]);
            for (int i = 0; i < ecLen; i++) for (int b = 0; b < nb; b++) finalCw.Add(eb[b][i]);

            bool[,] mod = new bool[n, n];
            bool[,] fijo = new bool[n, n];
            ColocarPatrones(mod, fijo, n, ver);
            ColocarDatos(mod, fijo, n, finalCw.ToArray());

            int mejorMask = 0, mejorPen = int.MaxValue;
            bool[,] mejorMat = null;
            for (int m = 0; m < 8; m++)
            {
                bool[,] cand = (bool[,])mod.Clone();
                AplicarMascara(cand, fijo, n, m);
                ColocarFormato(cand, n, m);
                int pen = Penalidad(cand, n);
                if (pen < mejorPen) { mejorPen = pen; mejorMask = m; mejorMat = cand; }
            }
            return mejorMat;
        }

        static void Poner(bool[,] mod, bool[,] fijo, int x, int y, bool v)
        {
            if (x >= 0 && y >= 0 && x < mod.GetLength(0) && y < mod.GetLength(1)) { mod[y, x] = v; fijo[y, x] = true; }
        }

        static void Finder(bool[,] mod, bool[,] fijo, int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    Poner(mod, fijo, cx + dx, cy + dy, dist != 2 && dist != 4);
                }
        }

        static void ColocarPatrones(bool[,] mod, bool[,] fijo, int n, int ver)
        {
            Finder(mod, fijo, 3, 3);
            Finder(mod, fijo, n - 4, 3);
            Finder(mod, fijo, 3, n - 4);
            for (int i = 8; i < n - 8; i++)
            {
                Poner(mod, fijo, i, 6, i % 2 == 0);
                Poner(mod, fijo, 6, i, i % 2 == 0);
            }
            int[] al = Alineacion[ver];
            foreach (int ay in al)
                foreach (int ax in al)
                {
                    if (fijo[ay, ax]) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            Poner(mod, fijo, ax + dx, ay + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            Poner(mod, fijo, 8, n - 8, true);
            for (int i = 0; i < 9; i++) { fijo[8, i] = true; fijo[i, 8] = true; }
            for (int i = 0; i < 8; i++) { fijo[8, n - 1 - i] = true; fijo[n - 1 - i, 8] = true; }
        }

        static void ColocarDatos(bool[,] mod, bool[,] fijo, int n, byte[] cw)
        {
            int idx = 0, totalBits = cw.Length * 8, dir = -1;
            for (int x = n - 1; x >= 1; x -= 2)
            {
                if (x == 6) x = 5;
                for (int k = 0; k < n; k++)
                {
                    int y = dir < 0 ? n - 1 - k : k;
                    for (int dx = 0; dx < 2; dx++)
                    {
                        int xx = x - dx;
                        if (fijo[y, xx]) continue;
                        bool bit = idx < totalBits && ((cw[idx >> 3] >> (7 - (idx & 7))) & 1) != 0;
                        mod[y, xx] = bit;
                        idx++;
                    }
                }
                dir = -dir;
            }
        }

        static void AplicarMascara(bool[,] mod, bool[,] fijo, int n, int mask)
        {
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (fijo[y, x]) continue;
                    bool inv;
                    switch (mask)
                    {
                        case 0: inv = (x + y) % 2 == 0; break;
                        case 1: inv = y % 2 == 0; break;
                        case 2: inv = x % 3 == 0; break;
                        case 3: inv = (x + y) % 3 == 0; break;
                        case 4: inv = (y / 2 + x / 3) % 2 == 0; break;
                        case 5: inv = (x * y) % 2 + (x * y) % 3 == 0; break;
                        case 6: inv = ((x * y) % 2 + (x * y) % 3) % 2 == 0; break;
                        default: inv = ((x + y) % 2 + (x * y) % 3) % 2 == 0; break;
                    }
                    if (inv) mod[y, x] = !mod[y, x];
                }
        }

        static void ColocarFormato(bool[,] mod, int n, int mask)
        {
            int data = (1 << 3) | mask; // ECC L = 01
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;
            for (int i = 0; i < 15; i++)
            {
                bool v = ((bits >> i) & 1) != 0;
                if (i < 6) mod[i, 8] = v; else if (i < 8) mod[i + 1, 8] = v; else mod[n - 15 + i, 8] = v;
                if (i < 8) mod[8, n - 1 - i] = v; else if (i < 9) mod[8, 7] = v; else mod[8, 14 - i] = v;
            }
        }

        static int Penalidad(bool[,] m, int n)
        {
            int pen = 0;
            for (int y = 0; y < n; y++)
            {
                int r = 1;
                for (int x = 1; x < n; x++) { if (m[y, x] == m[y, x - 1]) r++; else { if (r >= 5) pen += r - 2; r = 1; } }
                if (r >= 5) pen += r - 2;
            }
            for (int x = 0; x < n; x++)
            {
                int r = 1;
                for (int y = 1; y < n; y++) { if (m[y, x] == m[y - 1, x]) r++; else { if (r >= 5) pen += r - 2; r = 1; } }
                if (r >= 5) pen += r - 2;
            }
            return pen;
        }

        static byte[] ReedSolomon(byte[] data, int ecLen)
        {
            byte[] gen = new byte[ecLen + 1];
            gen[0] = 1;
            int root = 1;
            for (int i = 0; i < ecLen; i++)
            {
                for (int j = i + 1; j > 0; j--) gen[j] = (byte)(gen[j] ^ GfMul(gen[j - 1], (byte)root));
                root = GfMul((byte)root, 2);
            }
            byte[] rem = new byte[ecLen];
            foreach (byte b in data)
            {
                byte fac = (byte)(b ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, ecLen - 1);
                rem[ecLen - 1] = 0;
                for (int j = 0; j < ecLen; j++) rem[j] ^= GfMul(gen[j + 1], fac);
            }
            return rem;
        }

        static byte GfMul(byte x, byte y)
        {
            int r = 0, a = x, b = y;
            for (int i = 0; i < 8; i++) { if ((b & 1) != 0) r ^= a; a <<= 1; if ((a & 0x100) != 0) a ^= 0x11D; b >>= 1; }
            return (byte)r;
        }
    }
}
