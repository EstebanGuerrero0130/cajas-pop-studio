using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace CajasPop
{
    /// Trazado del contorno de una imagen con transparencia (silueta del personaje, corte de stickers)
    public static class Contornos
    {
        /// Máscara binaria de la silueta, reducida a maxLado y engordada (dilatada) una fracción del tamaño.
        /// esc = píxeles de máscara por píxel de imagen; m = margen agregado alrededor.
        public static bool[] Mascara(Image img, int maxLado, float dilatar, out int w, out int h, out float esc, out int m)
        {
            esc = Math.Min(1f, (float)maxLado / Math.Max(img.Width, img.Height));
            int iw = Math.Max(1, (int)(img.Width * esc)), ih = Math.Max(1, (int)(img.Height * esc));
            float rad = Math.Max(1f, Math.Max(iw, ih) * dilatar);
            m = (int)Math.Ceiling(rad) + 3;
            w = iw + 2 * m; h = ih + 2 * m;
            byte[] alfa = new byte[w * h];
            using (Bitmap peq = new Bitmap(iw, ih, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(peq)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(img, 0, 0, iw, ih); }
                BitmapData bd = peq.LockBits(new Rectangle(0, 0, iw, ih), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] px = new byte[bd.Stride * ih];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                peq.UnlockBits(bd);
                for (int y = 0; y < ih; y++) for (int x = 0; x < iw; x++) alfa[(y + m) * w + x + m] = px[y * bd.Stride + x * 4 + 3];
            }
            float[] dist = Distancia(alfa, w, h, 100);
            bool[] r = new bool[w * h];
            for (int i = 0; i < r.Length; i++) r[i] = dist[i] <= rad;
            return r;
        }

        /// Transformada de distancia chamfer (distancia al píxel opaco más cercano)
        public static float[] Distancia(byte[] alfa, int w, int h, int umbral)
        {
            float[] d = new float[w * h];
            for (int i = 0; i < d.Length; i++) d[i] = alfa[i] > umbral ? 0 : 1e9f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; float v = d[i];
                    if (v == 0) continue;
                    if (x > 0) v = Math.Min(v, d[i - 1] + 1);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - w] + 1);
                        if (x > 0) v = Math.Min(v, d[i - w - 1] + 1.4142f);
                        if (x < w - 1) v = Math.Min(v, d[i - w + 1] + 1.4142f);
                    }
                    d[i] = v;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x; float v = d[i];
                    if (v == 0) continue;
                    if (x < w - 1) v = Math.Min(v, d[i + 1] + 1);
                    if (y < h - 1)
                    {
                        v = Math.Min(v, d[i + w] + 1);
                        if (x < w - 1) v = Math.Min(v, d[i + w + 1] + 1.4142f);
                        if (x > 0) v = Math.Min(v, d[i + w - 1] + 1.4142f);
                    }
                    d[i] = v;
                }
            return d;
        }

        static readonly int[] DX = { -1, -1, 0, 1, 1, 1, 0, -1 };  // W, NW, N, NE, E, SE, S, SW (sentido horario)
        static readonly int[] DY = { 0, -1, -1, -1, 0, 1, 1, 1 };

        static int Indice(int dx, int dy)
        {
            for (int i = 0; i < 8; i++) if (DX[i] == dx && DY[i] == dy) return i;
            return 0;
        }

        /// Contorno exterior de la mancha más grande (algoritmo de vecinos de Moore)
        public static List<PointF> Trazar(bool[] m, int w, int h)
        {
            int[] etiqueta = new int[w * h];
            int mejor = 0, mejorTam = 0, n = 0;
            Queue<int> cola = new Queue<int>();
            for (int i = 0; i < m.Length; i++)
            {
                if (!m[i] || etiqueta[i] != 0) continue;
                n++; int tam = 0;
                etiqueta[i] = n; cola.Enqueue(i);
                while (cola.Count > 0)
                {
                    int c = cola.Dequeue(); tam++;
                    int cx = c % w, cy = c / w;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = cx + DX[k], ny = cy + DY[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (m[ni] && etiqueta[ni] == 0) { etiqueta[ni] = n; cola.Enqueue(ni); }
                    }
                }
                if (tam > mejorTam) { mejorTam = tam; mejor = n; }
            }
            if (mejor == 0) return null;
            Func<int, int, bool> lleno = (x, y) => x >= 0 && y >= 0 && x < w && y < h && etiqueta[y * w + x] == mejor;

            int sx = -1, sy = -1;
            for (int i = 0; i < m.Length && sx < 0; i++) if (etiqueta[i] == mejor) { sx = i % w; sy = i / w; }
            List<PointF> pts = new List<PointF> { new PointF(sx, sy) };
            int px = sx, py = sy, b = 0; // retroceso: oeste (vacío)
            int limite = w * h * 4;
            for (int paso = 0; paso < limite; paso++)
            {
                bool hallado = false;
                for (int k = 1; k <= 8; k++)
                {
                    int idx = (b + k) % 8;
                    int cx = px + DX[idx], cy = py + DY[idx];
                    if (lleno(cx, cy))
                    {
                        int prev = (b + k - 1) % 8;
                        int bx = px + DX[prev], by = py + DY[prev];
                        px = cx; py = cy;
                        b = Indice(bx - px, by - py);
                        hallado = true;
                        break;
                    }
                }
                if (!hallado) break;
                if (px == sx && py == sy) break;
                pts.Add(new PointF(px, py));
            }
            return pts;
        }

        /// Simplificación Douglas-Peucker
        public static List<PointF> Simplificar(List<PointF> p, float eps)
        {
            if (p.Count < 4) return p;
            bool[] guardar = new bool[p.Count];
            guardar[0] = guardar[p.Count - 1] = true;
            Stack<Tuple<int, int>> pila = new Stack<Tuple<int, int>>();
            pila.Push(Tuple.Create(0, p.Count - 1));
            while (pila.Count > 0)
            {
                Tuple<int, int> s = pila.Pop();
                float maxD = 0; int idx = -1;
                PointF a = p[s.Item1], b = p[s.Item2];
                float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                for (int i = s.Item1 + 1; i < s.Item2; i++)
                {
                    float dd = len < 1e-4f ? (float)Math.Sqrt((p[i].X - a.X) * (p[i].X - a.X) + (p[i].Y - a.Y) * (p[i].Y - a.Y))
                                            : Math.Abs(dy * p[i].X - dx * p[i].Y + b.X * a.Y - b.Y * a.X) / len;
                    if (dd > maxD) { maxD = dd; idx = i; }
                }
                if (idx >= 0 && maxD > eps) { guardar[idx] = true; pila.Push(Tuple.Create(s.Item1, idx)); pila.Push(Tuple.Create(idx, s.Item2)); }
            }
            List<PointF> r = new List<PointF>();
            for (int i = 0; i < p.Count; i++) if (guardar[i]) r.Add(p[i]);
            return r;
        }

        /// Suavizado de Chaikin (polígono cerrado)
        public static List<PointF> Suavizar(List<PointF> p, int iter)
        {
            for (int k = 0; k < iter; k++)
            {
                if (p.Count < 3) return p;
                List<PointF> q = new List<PointF>();
                for (int i = 0; i < p.Count; i++)
                {
                    PointF a = p[i], b = p[(i + 1) % p.Count];
                    q.Add(new PointF(a.X * 0.75f + b.X * 0.25f, a.Y * 0.75f + b.Y * 0.25f));
                    q.Add(new PointF(a.X * 0.25f + b.X * 0.75f, a.Y * 0.25f + b.Y * 0.75f));
                }
                p = q;
            }
            return p;
        }

        /// Contorno de corte de una imagen ya bordeada (sticker): devuelve puntos en píxeles de la imagen
        public static PointF[] ContornoImagen(Image img, float holgura)
        {
            int w, h, m; float esc;
            bool[] mascara = Mascara(img, 600, holgura, out w, out h, out esc, out m);
            List<PointF> pts = Trazar(mascara, w, h);
            if (pts == null || pts.Count < 8) return null;
            pts = Suavizar(Simplificar(pts, 0.6f), 2);
            List<PointF> r = pts.Select(p => new PointF((p.X - m) / esc, (p.Y - m) / esc)).ToList();
            r.Add(r[0]);
            return r.ToArray();
        }
    }
}
