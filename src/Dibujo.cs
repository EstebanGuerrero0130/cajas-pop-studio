using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace CajasPop
{
    // =====================================================================
    //  RENDERIZADOR: dibuja la caja completa en milímetros
    // =====================================================================
    public static class Renderizador
    {
        // la caché se indexa por el propio arreglo de bytes (referencia), así nunca se confunden dos imágenes
        static Dictionary<byte[], Image> cacheImg = new Dictionary<byte[], Image>();
        static Dictionary<string, Image> cacheRuta = new Dictionary<string, Image>();

        public static Image Img(byte[] b)
        {
            if (b == null) return null;
            byte[] k = b;
            Image i;
            if (cacheImg.TryGetValue(k, out i)) return i;
            if (cacheImg.Count > 24) cacheImg.Clear(); // libera referencias viejas (el recolector las limpia)
            try
            {
                using (MemoryStream ms = new MemoryStream(b))
                using (Image tmp = Image.FromStream(ms))
                {
                    // imágenes gigantes se reducen a 2400 px (sobra para imprimir a 300 dpi) -> todo dibuja mucho más rápido
                    float esc = Math.Min(1f, 2400f / Math.Max(tmp.Width, tmp.Height));
                    int w = Math.Max(1, (int)(tmp.Width * esc)), h = Math.Max(1, (int)(tmp.Height * esc));
                    Bitmap bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    bm.SetResolution(96, 96);
                    using (Graphics g = Graphics.FromImage(bm))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(tmp, 0, 0, w, h);
                    }
                    i = bm;
                }
            }
            catch { i = null; }
            cacheImg[k] = i;
            return i;
        }

        // ---------- caché de fondos con patrón (no se redibujan si solo cambia el texto) ----------
        static Dictionary<string, Bitmap> cacheFondos = new Dictionary<string, Bitmap>();
        static Queue<string> ordenFondos = new Queue<string>();

        static bool FondoDesdeCache(Graphics g, Diseno d, RectangleF r, int sem)
        {
            float esc, sesgo;
            using (Matrix m = g.Transform) { esc = m.Elements[0]; sesgo = m.Elements[1]; }
            if (esc <= 0 || Math.Abs(sesgo) > 0.0001f) return false;
            int pw = (int)Math.Ceiling(r.Width * esc), ph = (int)Math.Ceiling(r.Height * esc);
            if (pw < 1 || ph < 1 || (double)pw * ph > 6e6) return false;
            Estilo e = d.Estilo;
            string k = string.Join("|", pw, ph, esc.ToString("0.0000"), (int)e.Patron, e.Fondo, e.ColPatron, e.IntensidadPatron.ToString("0.00"), sem);
            Bitmap bm;
            if (!cacheFondos.TryGetValue(k, out bm))
            {
                bm = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
                using (Graphics gb = Graphics.FromImage(bm))
                {
                    gb.SmoothingMode = SmoothingMode.AntiAlias;
                    gb.ScaleTransform(esc, esc);
                    gb.TranslateTransform(-r.X, -r.Y);
                    FondoPatron(gb, d, r, sem);
                }
                cacheFondos[k] = bm; ordenFondos.Enqueue(k);
                while (ordenFondos.Count > 40) { string viejo = ordenFondos.Dequeue(); Bitmap b2; if (cacheFondos.TryGetValue(viejo, out b2)) { b2.Dispose(); cacheFondos.Remove(viejo); } }
            }
            GraphicsState st = g.Save();
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(bm, new RectangleF(r.X, r.Y, pw / esc, ph / esc));
            g.Restore(st);
            return true;
        }

        public static Image ImgRuta(string ruta)
        {
            if (string.IsNullOrEmpty(ruta)) return null;
            Image i;
            if (cacheRuta.TryGetValue(ruta, out i)) return i;
            try { i = File.Exists(ruta) ? Img(File.ReadAllBytes(ruta)) : null; } catch { i = null; }
            cacheRuta[ruta] = i;
            return i;
        }

        // ---------- personaje: borde blanco tipo sticker ----------
        static Dictionary<Tuple<Image, float>, Image> cacheBorde = new Dictionary<Tuple<Image, float>, Image>();

        public static Image Personaje(Diseno d) { return Procesar(d.ImgPersonaje, d); }
        public static Image Lateral(Diseno d) { return Procesar(d.ImgLateral, d); }
        public static Image Trasera(Diseno d) { return Procesar(d.ImgTrasera, d); }

        static Image Procesar(byte[] b, Diseno d)
        {
            Image img = Img(b);
            if (img == null || !d.BordeBlanco) return img;
            Tuple<Image, float> k = Tuple.Create(img, d.BordeGrosor);
            Image r;
            if (!cacheBorde.TryGetValue(k, out r))
            {
                if (cacheBorde.Count > 8) { foreach (Image old in cacheBorde.Values) old.Dispose(); cacheBorde.Clear(); }
                r = ConBorde(img, d.BordeGrosor); cacheBorde[k] = r;
            }
            return r;
        }

        // mapa de distancias por imagen (se calcula una vez; cambiar el grosor es instantáneo)
        static Dictionary<Image, float[]> cacheDist = new Dictionary<Image, float[]>();
        const int MargenBorde = 200;

        /// Agrega un contorno blanco sólido alrededor de la silueta (transformada de distancia, rápida)
        public static Bitmap ConBorde(Image img, float fraccion)
        {
            // se trabaja a máx. 1200 px: rápido y de sobra para el borde
            float esc = Math.Min(1f, 2000f / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * esc)), h = Math.Max(1, (int)(img.Height * esc));
            int rad = Math.Max(2, (int)(Math.Max(w, h) * Math.Max(0.005f, Math.Min(0.1f, fraccion))));
            int m = Math.Min(MargenBorde, Math.Max(rad + 2, (int)(Math.Max(w, h) * 0.1f) + 2));
            int W = w + 2 * m, H = h + 2 * m;

            float[] dist;
            if (!cacheDist.TryGetValue(img, out dist) || dist.Length != W * H)
            {
                // alfa de la imagen reducida
                byte[] alfa = new byte[W * H];
                using (Bitmap peq = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(peq)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(img, 0, 0, w, h); }
                    BitmapData bd0 = peq.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    byte[] px0 = new byte[bd0.Stride * h];
                    System.Runtime.InteropServices.Marshal.Copy(bd0.Scan0, px0, 0, px0.Length);
                    peq.UnlockBits(bd0);
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) alfa[(y + m) * W + x + m] = px0[y * bd0.Stride + x * 4 + 3];
                }
                // transformada de distancia chamfer (3-4) en dos pasadas
                dist = new float[W * H];
                const float INF = 1e9f;
                for (int i = 0; i < dist.Length; i++) dist[i] = alfa[i] > 100 ? 0 : INF;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x; float v = dist[i];
                        if (v == 0) continue;
                        if (x > 0) v = Math.Min(v, dist[i - 1] + 1);
                        if (y > 0)
                        {
                            v = Math.Min(v, dist[i - W] + 1);
                            if (x > 0) v = Math.Min(v, dist[i - W - 1] + 1.4142f);
                            if (x < W - 1) v = Math.Min(v, dist[i - W + 1] + 1.4142f);
                        }
                        dist[i] = v;
                    }
                for (int y = H - 1; y >= 0; y--)
                    for (int x = W - 1; x >= 0; x--)
                    {
                        int i = y * W + x; float v = dist[i];
                        if (v == 0) continue;
                        if (x < W - 1) v = Math.Min(v, dist[i + 1] + 1);
                        if (y < H - 1)
                        {
                            v = Math.Min(v, dist[i + W] + 1);
                            if (x < W - 1) v = Math.Min(v, dist[i + W + 1] + 1.4142f);
                            if (x > 0) v = Math.Min(v, dist[i + W - 1] + 1.4142f);
                        }
                        dist[i] = v;
                    }
                if (cacheDist.Count > 4) cacheDist.Clear();
                cacheDist[img] = dist;
            }

            // contorno blanco con borde suave
            Bitmap res = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            BitmapData bd = res.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            byte[] px = new byte[bd.Stride * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dd = dist[y * W + x];
                    float a = dd <= rad - 1 ? 1f : dd >= rad + 1 ? 0f : (rad + 1 - dd) / 2f;
                    if (a <= 0) continue;
                    byte b = (byte)(255 * a);
                    int o = y * bd.Stride + x * 4;
                    px[o] = b; px[o + 1] = b; px[o + 2] = b; px[o + 3] = b;
                }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
            res.UnlockBits(bd);
            using (Graphics g = Graphics.FromImage(res))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, m, m, w, h);
            }
            // recorta el margen sobrante alrededor del borde
            int recorte = Math.Max(0, m - rad - 2);
            if (recorte <= 0) return res;
            Bitmap final = res.Clone(new Rectangle(recorte, recorte, W - 2 * recorte, H - 2 * recorte), PixelFormat.Format32bppPArgb);
            res.Dispose();
            return final;
        }

        /// Quita el fondo uniforme (blanco o de color) conectado a los bordes de la imagen. Devuelve PNG.
        public static byte[] QuitarFondo(byte[] datos, int tolerancia)
        {
            Image src = Img(datos);
            if (src == null) return datos;
            using (Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp)) g.DrawImage(src, 0, 0, src.Width, src.Height);
                int w = bmp.Width, h = bmp.Height;
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                int stride = bd.Stride;
                byte[] px = new byte[stride * h];
                System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, px, 0, px.Length);

                // color de fondo = promedio de las 4 esquinas
                int[] esq = { 0, (w - 1) * 4, (h - 1) * stride, (h - 1) * stride + (w - 1) * 4 };
                int fb = 0, fg = 0, fr = 0;
                foreach (int o in esq) { fb += px[o]; fg += px[o + 1]; fr += px[o + 2]; }
                fb /= 4; fg /= 4; fr /= 4;
                Func<int, int> dist = o => Math.Abs(px[o] - fb) + Math.Abs(px[o + 1] - fg) + Math.Abs(px[o + 2] - fr);

                bool[] fuera = new bool[w * h];
                Queue<int> cola = new Queue<int>();
                Action<int, int> semilla = (x, y) =>
                {
                    int i = y * w + x, o = y * stride + x * 4;
                    if (!fuera[i] && (px[o + 3] < 20 || dist(o) <= tolerancia)) { fuera[i] = true; cola.Enqueue(i); }
                };
                for (int x = 0; x < w; x++) { semilla(x, 0); semilla(x, h - 1); }
                for (int y = 0; y < h; y++) { semilla(0, y); semilla(w - 1, y); }
                while (cola.Count > 0)
                {
                    int i = cola.Dequeue(), x = i % w, y = i / w;
                    if (x > 0) semilla(x - 1, y);
                    if (x < w - 1) semilla(x + 1, y);
                    if (y > 0) semilla(x, y - 1);
                    if (y < h - 1) semilla(x, y + 1);
                }
                // transparencia + borde suave
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x, o = y * stride + x * 4;
                        if (fuera[i]) { px[o + 3] = 0; continue; }
                        bool vecino = (x > 0 && fuera[i - 1]) || (x < w - 1 && fuera[i + 1]) || (y > 0 && fuera[i - w]) || (y < h - 1 && fuera[i + w]);
                        if (vecino)
                        {
                            int dd = dist(o);
                            if (dd < tolerancia * 2.5f) px[o + 3] = (byte)Math.Min(px[o + 3], (int)(255 * Math.Max(0.25f, dd / (tolerancia * 2.5f))));
                        }
                    }
                System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
                bmp.UnlockBits(bd);
                using (MemoryStream ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); return ms.ToArray(); }
            }
        }

        public static GraphicsPath Camino(PointF[] p)
        {
            GraphicsPath gp = new GraphicsPath();
            if (p != null) gp.AddPolygon(p);
            return gp;
        }

        /// vistaPrevia: dibuja al personaje dentro de la ventana y los stickers sobre el acetato (no se imprimen)
        public static void Dibujar(Graphics g, Diseno d, Troquel t, bool vistaPrevia, bool soloFrente = false)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Estilo e = d.Estilo;
            float bl = vistaPrevia ? 0 : d.SangradoMm;

            GraphicsState inicio = g.Save();
            capaActual = null;
            if (Registro != null && !soloFrente)
            {
                Registro.Clear();
                using (Matrix m = g.Transform) { baseInv = m.Clone(); baseInv.Invert(); }
            }
            else baseInv = null;
            using (GraphicsPath contorno = Camino(vistaPrevia && PintarFondoPegado && t.ContornoArte != null ? t.ContornoArte : t.Contorno))
            using (Region reg = new Region(contorno))
            {
                if (bl > 0)
                    using (GraphicsPath ancho = (GraphicsPath)contorno.Clone())
                    using (Pen pw = new Pen(Color.Black, bl * 2))
                    { ancho.Widen(pw); reg.Union(ancho); }
                g.SetClip(reg, CombineMode.Intersect);

                if (!soloFrente)
                    using (SolidBrush sb = new SolidBrush(e.CSolapas))
                        g.FillRectangle(sb, -bl - 1, -bl - 1, t.AnchoTotal + 2 * bl + 2, t.AltoTotal + 2 * bl + 2);

                if (t.Blister)
                {
                    // tarjeta: frente y trasera ocupan todo, con sangrado alrededor
                    Fondo(g, d, RectangleF.FromLTRB(t.Frente.Left - bl, t.Frente.Top - bl, t.Frente.Right, t.Frente.Bottom + bl), 8, d.ImgFondoFrente);
                    if (!soloFrente) Fondo(g, d, RectangleF.FromLTRB(t.Trasera.Left, t.Trasera.Top - bl, t.Trasera.Right + bl, t.Trasera.Bottom + bl), 10, d.ImgFondoTrasera);
                }
                else
                {
                    RectangleF[] paneles = soloFrente ? new[] { t.Frente } : new[] { t.LadoIzq, t.Frente, t.LadoDer, t.Trasera };
                    byte[][] propios = soloFrente ? new[] { d.ImgFondoFrente } : new[] { d.ImgFondoLados, d.ImgFondoFrente, d.ImgFondoLados, d.ImgFondoTrasera };
                    int sem = 7;
                    for (int i = 0; i < paneles.Length; i++)
                    {
                        RectangleF p = paneles[i];
                        RectangleF rr = RectangleF.FromLTRB(p.Left - (p == t.LadoIzq ? bl : 0), p.Top - bl, p.Right + (p == t.Trasera ? bl : 0), p.Bottom + bl);
                        Fondo(g, d, rr, sem++, propios[i]);
                    }
                    if (!soloFrente)
                    {
                        Fondo(g, d, RectangleF.FromLTRB(t.Tapa.Left - bl, t.Tapa.Top - bl, t.Tapa.Right + bl, t.Tapa.Bottom), 3, d.ImgFondoTapas);
                        Fondo(g, d, RectangleF.FromLTRB(t.Fondo.Left - bl, t.Fondo.Top, t.Fondo.Right + bl, t.Fondo.Bottom + bl), 4, d.ImgFondoTapas);
                        if (t.HT > 0) Fondo(g, d, RectangleF.FromLTRB(t.Colgador.Left - bl, t.Colgador.Top - bl, t.Colgador.Right + bl, t.Colgador.Bottom), 5, d.ImgFondoTrasera);
                    }
                }

                PanelFrente(g, d, t, vistaPrevia);
                if (!soloFrente)
                {
                    if (!t.Blister)
                    {
                        PanelLado(g, d, t, t.LadoIzq, false);
                        PanelLado(g, d, t, t.LadoDer, true);
                        PanelTapa(g, d, t, vistaPrevia);
                        PanelFondo(g, d, t.Fondo);
                        if (t.HT > 0) PanelColgador(g, d, t.Colgador);
                    }
                    PanelTrasero(g, d, t.Trasera);
                    DibujarLibres(g, d, t);
                }
                // en la vista previa, las ranuras para colgar se ven como agujeros
                if (vistaPrevia && !soloFrente)
                    using (SolidBrush hueco = new SolidBrush(Color.FromArgb(46, 46, 54)))
                        foreach (PointF[] c in t.Cortes)
                            if (c != t.Contorno && c != t.VentanaPts && c != t.Ventana2Pts && c != t.VentanaSupPts) g.FillPolygon(hueco, c);
                // guías (burbuja del blíster): línea fina punteada
                if (!vistaPrevia && t.Guias.Count > 0)
                    using (Pen pg = new Pen(Color.FromArgb(120, 128, 128, 128), Math.Max(0.2f, t.W / 400)) { DashPattern = new[] { 3f, 3f } })
                        foreach (PointF[] gp in t.Guias) g.DrawLines(pg, gp);
            }
            if (baseInv != null) { baseInv.Dispose(); baseInv = null; }
            g.Restore(inicio);
        }

        public static void Fondo(Graphics g, Diseno d, RectangleF r, int sem, byte[] propio = null)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            GraphicsState st = g.Save();
            g.IntersectClip(r);
            Image img = Img(propio) ?? Img(d.ImgFondo);
            if (img != null) DibujarCubrir(g, img, r);
            else if (!FondoDesdeCache(g, d, r, sem)) FondoPatron(g, d, r, sem);
            g.Restore(st);
        }

        static void FondoPatron(Graphics g, Diseno d, RectangleF r, int sem)
        {
            {
                float k = Math.Max(0, Math.Min(1, d.Estilo.IntensidadPatron));
                Color c = d.Estilo.CPatron, f = d.Estilo.CFondo;
                Color mezcla = Color.FromArgb(255, (int)(f.R + (c.R - f.R) * k), (int)(f.G + (c.G - f.G) * k), (int)(f.B + (c.B - f.B) * k));
                Patrones.Dibujar(g, r, d.Estilo.Patron, f, mezcla, sem);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(RectangleF.Inflate(r, r.Width * 0.35f, r.Height * 0.3f));
                    using (PathGradientBrush pg = new PathGradientBrush(gp))
                    {
                        pg.CenterColor = Color.FromArgb(0, 0, 0, 0);
                        pg.SurroundColors = new[] { Color.FromArgb(60, 0, 0, 0) };
                        pg.FocusScales = new PointF(0.55f, 0.55f);
                        g.FillRectangle(pg, r);
                    }
                }
            }
        }

        static void DibujarCubrir(Graphics g, Image img, RectangleF r)
        {
            float s = Math.Max(r.Width / img.Width, r.Height / img.Height);
            float w = img.Width * s, h = img.Height * s;
            g.DrawImage(img, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }

        public static void DibujarContener(Graphics g, Image img, RectangleF r, float escala = 1, float dy = 0, bool abajo = true)
        {
            float s = Math.Min(r.Width / img.Width, r.Height / img.Height) * escala;
            float w = img.Width * s, h = img.Height * s;
            float y = abajo ? r.Bottom - h : r.Y + (r.Height - h) / 2;
            g.DrawImage(img, r.X + (r.Width - w) / 2, y + dy * r.Height, w, h);
        }

        // ---------- texto ajustado (vectorial, con contorno opcional) ----------
        public static void Texto(Graphics g, string txt, string fuente, bool negrita, RectangleF rect, Color relleno,
                                 Color contorno, float grosor, StringAlignment alin = StringAlignment.Center, float maxAlto = 0, float sombra = 0)
        {
            if (string.IsNullOrEmpty(txt) || rect.Width <= 0 || rect.Height <= 0) return;
            FontFamily fam = Fuentes.Familia(fuente);
            using (GraphicsPath gp = new GraphicsPath())
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = alin;
                try { gp.AddString(txt, fam, (int)Fuentes.Estilo(fam, negrita), 100f, new RectangleF(0, 0, 100000, 100000), sf); }
                catch { return; }
                RectangleF b = gp.GetBounds();
                if (b.Width <= 0 || b.Height <= 0) return;
                float s = Math.Min(rect.Width / b.Width, rect.Height / b.Height);
                if (maxAlto > 0) s = Math.Min(s, maxAlto / b.Height);
                float w = b.Width * s, h = b.Height * s;
                float x = alin == StringAlignment.Near ? rect.X : alin == StringAlignment.Far ? rect.Right - w : rect.X + (rect.Width - w) / 2;
                float y = rect.Y + (rect.Height - h) / 2;
                using (Matrix m = new Matrix())
                {
                    m.Translate(x, y); m.Scale(s, s); m.Translate(-b.X, -b.Y);
                    gp.Transform(m);
                }
                if (sombra > 0)
                    using (GraphicsPath sp = (GraphicsPath)gp.Clone())
                    using (Matrix m2 = new Matrix())
                    {
                        m2.Translate(sombra, sombra); sp.Transform(m2);
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, sp);
                        if (grosor > 0) using (Pen ps = new Pen(Color.FromArgb(110, 0, 0, 0), grosor * 2) { LineJoin = LineJoin.Round }) g.DrawPath(ps, sp);
                    }
                if (grosor > 0)
                    using (Pen p = new Pen(contorno, grosor * 2) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                using (SolidBrush br = new SolidBrush(relleno)) g.FillPath(br, gp);
            }
        }

        static Color Mezclar(Color a, Color b, float k)
        {
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        /// Texto con efecto: contorno, degradado, neón, metálico o sombra 3D
        public static void TextoEfecto(Graphics g, string txt, string fuente, bool negrita, RectangleF rect, Color relleno, Color color2, EfectoTexto ef, StringAlignment alin = StringAlignment.Center)
        {
            if (ef == EfectoTexto.Ninguno) { Texto(g, txt, fuente, negrita, rect, relleno, color2, 0, alin); return; }
            if (string.IsNullOrEmpty(txt) || rect.Width <= 0 || rect.Height <= 0) return;
            // deja aire para el efecto
            float aire = ef == EfectoTexto.Neon ? 0.16f : ef == EfectoTexto.Sombra3D ? 0.12f : 0.08f;
            RectangleF ri = RectangleF.Inflate(rect, -rect.Height * aire * 0.5f, -rect.Height * aire);
            FontFamily fam = Fuentes.Familia(fuente);
            using (GraphicsPath gp = new GraphicsPath())
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = alin;
                try { gp.AddString(txt, fam, (int)Fuentes.Estilo(fam, negrita), 100f, new RectangleF(0, 0, 100000, 100000), sf); }
                catch { return; }
                RectangleF b = gp.GetBounds();
                if (b.Width <= 0 || b.Height <= 0) return;
                float s = Math.Min(ri.Width / b.Width, ri.Height / b.Height);
                float w = b.Width * s, h = b.Height * s;
                float x = alin == StringAlignment.Near ? ri.X : alin == StringAlignment.Far ? ri.Right - w : ri.X + (ri.Width - w) / 2;
                float y = ri.Y + (ri.Height - h) / 2;
                using (Matrix m = new Matrix()) { m.Translate(x, y); m.Scale(s, s); m.Translate(-b.X, -b.Y); gp.Transform(m); }
                RectangleF bb = gp.GetBounds();
                float alto = Math.Max(0.1f, bb.Height);
                switch (ef)
                {
                    case EfectoTexto.Contorno:
                        using (GraphicsPath sh = (GraphicsPath)gp.Clone())
                        using (Matrix m2 = new Matrix())
                        {
                            m2.Translate(alto * 0.05f, alto * 0.06f); sh.Transform(m2);
                            using (Pen ps = new Pen(Color.FromArgb(110, 0, 0, 0), alto * 0.16f) { LineJoin = LineJoin.Round }) g.DrawPath(ps, sh);
                        }
                        using (Pen p = new Pen(color2, alto * 0.16f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                        using (SolidBrush br = new SolidBrush(relleno)) g.FillPath(br, gp);
                        break;
                    case EfectoTexto.Degradado:
                        using (Pen p = new Pen(Mezclar(color2, Color.Black, 0.35f), alto * 0.06f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                        using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(bb, 0, 1), relleno, color2, 90f)) g.FillPath(lg, gp);
                        break;
                    case EfectoTexto.Neon:
                        for (int i = 5; i >= 1; i--)
                            using (Pen p = new Pen(Color.FromArgb(28 + (5 - i) * 10, relleno), alto * 0.07f * i) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                        using (Pen p = new Pen(relleno, alto * 0.05f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                        using (SolidBrush br = new SolidBrush(Mezclar(relleno, Color.White, 0.75f))) g.FillPath(br, gp);
                        break;
                    case EfectoTexto.Metalico:
                        using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(bb, 0, 1), Color.White, Color.Black, 90f))
                        {
                            ColorBlend cb = new ColorBlend();
                            cb.Colors = new[] { Mezclar(relleno, Color.White, 0.85f), Mezclar(relleno, Color.White, 0.35f), Mezclar(relleno, Color.Black, 0.45f), Mezclar(relleno, Color.White, 0.55f), Mezclar(relleno, Color.Black, 0.25f) };
                            cb.Positions = new[] { 0f, 0.42f, 0.5f, 0.62f, 1f };
                            lg.InterpolationColors = cb;
                            using (Pen p = new Pen(Mezclar(relleno, Color.Black, 0.6f), alto * 0.07f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                            g.FillPath(lg, gp);
                        }
                        using (Pen p = new Pen(Color.FromArgb(150, 255, 255, 255), alto * 0.015f)) g.DrawPath(p, gp);
                        break;
                    case EfectoTexto.Sombra3D:
                        {
                            int pasos = 10;
                            Color prof = Mezclar(color2, Color.Black, 0.2f);
                            for (int i = pasos; i >= 1; i--)
                                using (GraphicsPath sh = (GraphicsPath)gp.Clone())
                                using (Matrix m2 = new Matrix())
                                {
                                    m2.Translate(alto * 0.011f * i, alto * 0.013f * i); sh.Transform(m2);
                                    using (SolidBrush br = new SolidBrush(prof)) g.FillPath(br, sh);
                                }
                            using (Pen p = new Pen(color2, alto * 0.05f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                            using (SolidBrush br = new SolidBrush(relleno)) g.FillPath(br, gp);
                            break;
                        }
                }
            }
        }

        /// Texto girado 90° (se lee de arriba hacia abajo), ocupa el rectángulo vertical r
        public static void TextoVertical(Graphics g, string txt, string fuente, bool negrita, RectangleF r, Color c)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
            g.RotateTransform(90);
            Texto(g, txt, fuente, negrita, new RectangleF(-r.Height / 2, -r.Width / 2, r.Height, r.Width), c, Color.Black, 0);
            g.Restore(st);
        }

        public static GraphicsPath Redondeado(RectangleF r, float rad)
        {
            GraphicsPath gp = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2);
            if (rad <= 0.01f) { gp.AddRectangle(r); return gp; }
            gp.AddArc(r.X, r.Y, rad * 2, rad * 2, 180, 90);
            gp.AddArc(r.Right - rad * 2, r.Y, rad * 2, rad * 2, 270, 90);
            gp.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
            gp.AddArc(r.X, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        static void Caja(Graphics g, RectangleF r, float rad, Color relleno)
        {
            using (GraphicsPath gp = Redondeado(r, rad))
            using (SolidBrush b = new SolidBrush(relleno)) g.FillPath(b, gp);
        }

        // ---------- piezas comunes ----------
        static void Insignia(Graphics g, Diseno d, RectangleF r)
        {
            if (string.IsNullOrEmpty(d.Insignia)) return;
            using (GraphicsPath gp = Redondeado(r, r.Height * 0.5f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(18, 18, 20))) g.FillPath(b, gp);
            RectangleF tr = RectangleF.Inflate(r, -Math.Min(r.Height * 0.32f, r.Width * 0.14f), -r.Height * 0.24f);
            Texto(g, d.Insignia, LetraDe(d, d.Estilo.FuenteInsignia), false, tr, Color.White, Color.Black, 0);
        }

        // número del frente, colgador y lados con personaje: usa el diseño elegido
        static void CajaNumero(Graphics g, Diseno d, RectangleF r)
        {
            DibujarNumero(g, d, r, d.NumForma, Color.FromArgb(d.NumFondo), Color.FromArgb(d.NumTexto));
        }

        // número en los lados con nombre vertical y en "Colecciónalos": círculo invertido (clásico) o el mismo diseño
        static void CirculoNumero(Graphics g, Diseno d, RectangleF r)
        {
            if (d.NumLadosCirculo) DibujarNumero(g, d, r, FormaNumero.Circulo, Color.FromArgb(d.NumTexto), Color.FromArgb(d.NumFondo));
            else DibujarNumero(g, d, r, d.NumForma, Color.FromArgb(d.NumFondo), Color.FromArgb(d.NumTexto));
        }

        public static void DibujarNumero(Graphics g, Diseno d, RectangleF r, FormaNumero forma, Color fondo, Color texto)
        {
            if (string.IsNullOrEmpty(d.Numero) || r.Width <= 0 || r.Height <= 0) return;
            float k = Math.Max(0.3f, d.NumTam);
            r = new RectangleF(r.X + r.Width * (1 - k) / 2, r.Y + r.Height * (1 - k) / 2, r.Width * k, r.Height * k);
            float lado = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            RectangleF cuadro = new RectangleF(cx - lado / 2, cy - lado / 2, lado, lado);
            RectangleF zt;
            string txt = (d.NumPrefijo ?? "") + d.Numero;
            using (GraphicsPath gp = new GraphicsPath())
            {
                switch (forma)
                {
                    case FormaNumero.Circulo:
                        gp.AddEllipse(cuadro); zt = RectangleF.Inflate(cuadro, -lado * 0.22f, -lado * 0.26f); break;
                    case FormaNumero.Pildora:
                        {
                            RectangleF p = new RectangleF(cx - Math.Max(r.Width, lado * 1.5f) / 2, cy - lado * 0.4f, Math.Max(r.Width, lado * 1.5f), lado * 0.8f);
                            using (GraphicsPath rp = Redondeado(p, p.Height / 2)) gp.AddPath(rp, false);
                            zt = RectangleF.Inflate(p, -p.Height * 0.4f, -p.Height * 0.2f); break;
                        }
                    case FormaNumero.Hexagono:
                        gp.AddPolygon(Patrones.Estrella(cx, cy, lado / 2, lado / 2, 3, 0)); zt = RectangleF.Inflate(cuadro, -lado * 0.24f, -lado * 0.28f); break;
                    case FormaNumero.Estrella:
                        gp.AddPolygon(Patrones.Estrella(cx, cy + lado * 0.03f, lado * 0.56f, lado * 0.3f, 5)); zt = RectangleF.Inflate(cuadro, -lado * 0.33f, -lado * 0.33f); zt.Y += lado * 0.05f; break;
                    case FormaNumero.Escudo:
                        {
                            RectangleF s = cuadro;
                            gp.AddLines(new[] { new PointF(s.Left + lado * 0.08f, s.Top), new PointF(s.Right - lado * 0.08f, s.Top), new PointF(s.Right, s.Top + lado * 0.12f),
                                                new PointF(s.Right, cy + lado * 0.08f), new PointF(cx, s.Bottom), new PointF(s.Left, cy + lado * 0.08f), new PointF(s.Left, s.Top + lado * 0.12f) });
                            gp.CloseFigure();
                            zt = new RectangleF(s.X + lado * 0.16f, s.Y + lado * 0.14f, lado * 0.68f, lado * 0.46f); break;
                        }
                    case FormaNumero.SinFondo:
                        zt = r; break;
                    default: // cuadro redondeado (usa todo el rectángulo)
                        using (GraphicsPath rp = Redondeado(r, lado * 0.22f)) gp.AddPath(rp, false);
                        zt = RectangleF.Inflate(r, -r.Width * 0.16f, -r.Height * 0.2f); break;
                }
                if (forma != FormaNumero.SinFondo)
                {
                    using (SolidBrush b = new SolidBrush(fondo)) g.FillPath(b, gp);
                    if (d.NumGrosor > 0)
                        using (Pen p = new Pen(Color.FromArgb(d.NumBorde), lado * d.NumGrosor) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                }
            }
            string letra = LetraDe(d, d.Estilo.FuenteNumero);
            if (forma == FormaNumero.SinFondo && d.NumGrosor > 0)
                Texto(g, txt, letra, true, zt, texto, Color.FromArgb(d.NumBorde), lado * d.NumGrosor * 0.5f);
            else
                Texto(g, txt, letra, true, zt, texto, Color.Black, 0);
        }

        static void Franquicia(Graphics g, Diseno d, RectangleF r)
        {
            Image logo = Img(d.ImgLogo);
            if (logo != null) { DibujarContener(g, logo, r, 1, 0, false); return; }
            float k = Math.Max(0.3f, Math.Min(1f, d.TamFranquicia));
            if (k < 1) r = RectangleF.Inflate(r, -r.Width * (1 - k) / 2, -r.Height * (1 - k) / 2);
            Estilo e = d.Estilo;
            EfectoTexto ef = e.EfectoFranquicia != EfectoTexto.Ninguno ? e.EfectoFranquicia : (e.EfectoTexto ? EfectoTexto.Contorno : EfectoTexto.Ninguno);
            Color c2 = ef == EfectoTexto.Degradado ? e.CAcento : e.CContorno;
            TextoEfecto(g, d.Franquicia, LetraDe(d, e.FuenteFranquicia), e.FranquiciaNegrita, r, e.CTextoFranquicia, c2, ef);
        }

        static void BandaNombre(Graphics g, Diseno d, RectangleF r, bool conSub, string nombre = null)
        {
            Estilo e = d.Estilo;
            if (nombre == null) nombre = d.Nombre;
            Caja(g, r, Math.Min(r.Height * 0.22f, r.Width * 0.06f), e.CBanda);
            bool sub = conSub && !string.IsNullOrEmpty(d.Subtitulo);
            RectangleF tn = sub
                ? new RectangleF(r.X + r.Width * 0.07f, r.Y + r.Height * 0.12f, r.Width * 0.86f, r.Height * 0.54f)
                : RectangleF.Inflate(r, -r.Width * 0.07f, -r.Height * 0.18f);
            float k = Math.Max(0.3f, Math.Min(1f, d.TamNombre));
            if (k < 1) tn = RectangleF.Inflate(tn, -tn.Width * (1 - k) / 2, -tn.Height * (1 - k) / 2);
            Color c2 = e.EfectoNombre == EfectoTexto.Degradado ? e.CAcento : (e.EfectoNombre == EfectoTexto.Contorno || e.EfectoNombre == EfectoTexto.Sombra3D ? e.CContorno : e.CBanda);
            TextoEfecto(g, nombre, LetraDe(d, e.FuenteNombre), e.NombreNegrita, tn, e.CTextoNombre, c2, e.EfectoNombre);
            if (sub)
                Texto(g, d.Subtitulo.ToUpper(), "Montserrat", false,
                      new RectangleF(r.X + r.Width * 0.18f, r.Y + r.Height * 0.71f, r.Width * 0.64f, r.Height * 0.13f), Color.FromArgb(160, e.CTextoNombre), Color.Black, 0);
        }

        // ---------- sticker ----------
        public static float TamSticker(Diseno d) { return d.AnchoMm * 0.24f * Math.Max(0.4f, d.StickerTam); }

        public static void DibujarSticker(Graphics g, Diseno d, RectangleF sr)
        {
            if (string.IsNullOrEmpty(d.Sticker) && string.IsNullOrEmpty(d.Sticker2)) return;
            Color c = Color.FromArgb(d.ColorSticker), ct = Color.FromArgb(d.ColorTextoSticker);
            float cx = sr.X + sr.Width / 2, cy = sr.Y + sr.Height / 2, r = sr.Width / 2;
            RectangleF zonaTexto = RectangleF.Inflate(sr, -sr.Width * 0.17f, -sr.Height * 0.28f);
            using (GraphicsPath gp = new GraphicsPath())
            {
                switch (d.StickerForma)
                {
                    case FormaSticker.Explosion: gp.AddPolygon(Patrones.Estrella(cx, cy, r, r * 0.84f, 16)); zonaTexto = RectangleF.Inflate(sr, -sr.Width * 0.2f, -sr.Height * 0.3f); break;
                    case FormaSticker.Escudo:
                        gp.AddLines(new[] { new PointF(sr.Left + r * 0.12f, sr.Top), new PointF(sr.Right - r * 0.12f, sr.Top), new PointF(sr.Right, sr.Top + r * 0.2f),
                                            new PointF(sr.Right, cy + r * 0.15f), new PointF(cx, sr.Bottom), new PointF(sr.Left, cy + r * 0.15f), new PointF(sr.Left, sr.Top + r * 0.2f) });
                        gp.CloseFigure();
                        zonaTexto = new RectangleF(sr.X + sr.Width * 0.14f, sr.Y + sr.Height * 0.16f, sr.Width * 0.72f, sr.Height * 0.46f); break;
                    case FormaSticker.Rectangulo:
                        {
                            RectangleF rr = new RectangleF(sr.X - sr.Width * 0.15f, cy - sr.Height * 0.32f, sr.Width * 1.3f, sr.Height * 0.64f);
                            using (GraphicsPath rp = Redondeado(rr, rr.Height * 0.22f)) gp.AddPath(rp, false);
                            zonaTexto = RectangleF.Inflate(rr, -rr.Width * 0.08f, -rr.Height * 0.16f); break;
                        }
                    case FormaSticker.Hexagono: gp.AddPolygon(Patrones.Estrella(cx, cy, r, r, 3, 0)); break;
                    default: gp.AddEllipse(sr); break;
                }
                using (Matrix m = new Matrix())
                using (GraphicsPath sombra = (GraphicsPath)gp.Clone())
                {
                    m.Translate(r * 0.03f, r * 0.05f); sombra.Transform(m);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillPath(b, sombra);
                }
                using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
                using (Pen p = new Pen(Color.White, r * 0.07f) { LineJoin = LineJoin.Round }) g.DrawPath(p, gp);
                using (Pen p = new Pen(Color.FromArgb(70, 0, 0, 0), r * 0.015f)) g.DrawPath(p, gp);
            }
            if (string.IsNullOrEmpty(d.Sticker2))
                Texto(g, d.Sticker, "Anton", false, zonaTexto, ct, Color.Black, 0);
            else
            {
                Texto(g, d.Sticker, "Anton", false, new RectangleF(zonaTexto.X, zonaTexto.Y, zonaTexto.Width, zonaTexto.Height * 0.6f), ct, Color.Black, 0);
                Texto(g, d.Sticker2, "Montserrat", true, new RectangleF(zonaTexto.X + zonaTexto.Width * 0.06f, zonaTexto.Y + zonaTexto.Height * 0.68f, zonaTexto.Width * 0.88f, zonaTexto.Height * 0.32f), ct, Color.Black, 0);
            }
        }

        // ---------- CAPAS: cada elemento se puede ocultar, mover y escalar ----------
        public static List<KeyValuePair<string, RectangleF>> Registro;   // posiciones (mm) para seleccionar con el mouse
        static Matrix baseInv;

        // elemento que se está dibujando: así cada uno puede tener su propia letra
        static string capaActual;

        /// Letra a usar: la propia del elemento (si se eligió en Capas) o la general
        static string LetraDe(Diseno d, string general)
        {
            AjusteCapa a;
            if (capaActual != null && d.Capas != null && d.Capas.TryGetValue(capaActual, out a) && !string.IsNullOrEmpty(a.Fuente)) return a.Fuente;
            return general;
        }

        static bool Capa(Graphics g, Diseno d, string id, ref RectangleF r)
        {
            AjusteCapa a;
            capaActual = id;
            if (d.Capas != null && d.Capas.TryGetValue(id, out a))
            {
                if (!a.Visible) { capaActual = null; return false; }
                float w = r.Width * a.Escala, h = r.Height * a.Escala;
                r = new RectangleF(r.X + (r.Width - w) / 2 + a.X, r.Y + (r.Height - h) / 2 + a.Y, w, h);
            }
            if (Registro != null && baseInv != null)
            {
                PointF[] p = { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };
                using (Matrix m = g.Transform) m.TransformPoints(p);
                baseInv.TransformPoints(p);
                float x1 = p.Min(q => q.X), y1 = p.Min(q => q.Y), x2 = p.Max(q => q.X), y2 = p.Max(q => q.Y);
                Registro.Add(new KeyValuePair<string, RectangleF>(id, RectangleF.FromLTRB(x1, y1, x2, y2)));
            }
            return true;
        }

        // ---------- VENTANA CON LA SILUETA DEL PERSONAJE ----------
        static Dictionary<string, PointF[]> cacheSilueta = new Dictionary<string, PointF[]>();

        public static PointF[] SiluetaVentana(Diseno d, RectangleF zona, RectangleF limite)
        {
            Image img = Personaje(d);
            if (img == null || zona.Width < 5 || zona.Height < 5) return null;
            RectangleF zp = RectangleF.Inflate(zona, -zona.Width * 0.04f, -zona.Height * 0.03f);
            AjusteCapa a;
            if (d.Capas != null && d.Capas.TryGetValue("f.personaje", out a) && a.Visible)
            {
                float aw = zp.Width * a.Escala, ah = zp.Height * a.Escala;
                zp = new RectangleF(zp.X + (zp.Width - aw) / 2 + a.X, zp.Y + (zp.Height - ah) / 2 + a.Y, aw, ah);
            }
            float s = Math.Min(zp.Width / img.Width, zp.Height / img.Height) * d.PersonajeEscala;
            float w = img.Width * s, h = img.Height * s;
            float x = zp.X + (zp.Width - w) / 2, y = zp.Bottom - h + d.PersonajeY * zp.Height;
            string k = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(img) + "|" + x.ToString("0.0") + "|" + y.ToString("0.0") + "|" + w.ToString("0.0") + "|" + limite.ToString();
            PointF[] res;
            if (cacheSilueta.TryGetValue(k, out res)) return res;
            int mw, mh, m; float esc;
            bool[] mascara = Contornos.Mascara(img, 260, 0.05f, out mw, out mh, out esc, out m);
            List<PointF> pts = Contornos.Trazar(mascara, mw, mh);
            if (pts == null || pts.Count < 12) return null;
            pts = Contornos.Suavizar(Contornos.Simplificar(pts, 0.7f), 2);
            List<PointF> mm = new List<PointF>();
            foreach (PointF p in pts)
                mm.Add(new PointF(Math.Max(limite.Left, Math.Min(limite.Right, x + (p.X - m) / esc * s)),
                                  Math.Max(limite.Top, Math.Min(limite.Bottom, y + (p.Y - m) / esc * s))));
            mm.Add(mm[0]);
            res = mm.ToArray();
            if (cacheSilueta.Count > 20) cacheSilueta.Clear();
            cacheSilueta[k] = res;
            return res;
        }

        // ---------- FRENTE CON DOS VENTANAS (2 figuras) ----------
        static void PanelFrenteDoble(Graphics g, Diseno d, Troquel t, bool vistaPrevia)
        {
            Estilo e = d.Estilo;
            RectangleF f = t.Frente;
            float u = f.Width / 100f;
            bool hay = t.VentanaPts != null;
            Image pj1 = Personaje(d), pj2 = Procesar(d.ImgPersonaje2, d) ?? pj1;
            var ventanas = new[]
            {
                Tuple.Create(t.Ventana, t.VentanaPts, pj1, "f.personaje", d.Nombre, "f.nombre"),
                Tuple.Create(t.Ventana2, t.Ventana2Pts, pj2, "f.personaje2", d.Nombre2, "f.nombre2"),
            };
            foreach (var vn in ventanas)
            {
                RectangleF zp = RectangleF.Inflate(vn.Item1, -vn.Item1.Width * 0.05f, -vn.Item1.Height * 0.03f);
                if (hay && vistaPrevia)
                    using (GraphicsPath vp = Camino(vn.Item2))
                    {
                        GraphicsState st = g.Save();
                        g.SetClip(vp, CombineMode.Intersect);
                        using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(vn.Item1, 0, 1), Color.FromArgb(238, 238, 243), Color.FromArgb(172, 177, 188), 90f))
                            g.FillRectangle(lg, vn.Item1);
                        if (d.PersonajeEnVentana && vn.Item3 != null && Capa(g, d, vn.Item4, ref zp)) DibujarContener(g, vn.Item3, zp, d.PersonajeEscala, d.PersonajeY);
                        using (SolidBrush br = new SolidBrush(Color.FromArgb(45, 255, 255, 255)))
                            g.FillPolygon(br, new[] { new PointF(vn.Item1.Left, vn.Item1.Top), new PointF(vn.Item1.Left + vn.Item1.Width * 0.4f, vn.Item1.Top), new PointF(vn.Item1.Left, vn.Item1.Top + vn.Item1.Height * 0.5f) });
                        g.Restore(st);
                    }
                else if (!hay && vn.Item3 != null && Capa(g, d, vn.Item4, ref zp))
                    DibujarContener(g, vn.Item3, zp, d.PersonajeEscala, d.PersonajeY);
                if (hay)
                    using (GraphicsPath vp = Camino(vn.Item2))
                    using (Pen p = new Pen(e.CAcento, u * 0.6f)) g.DrawPath(p, vp);
            }

            float cab = t.Ventana.Top - f.Top;
            float altIns = Math.Min(cab * 0.42f, u * 9), altNum = Math.Min(cab * 0.48f, u * 10);
            RectangleF ri = new RectangleF(f.X + u * 3, f.Top + u * 2.5f, u * 16, altIns);
            if (Capa(g, d, "f.insignia", ref ri)) Insignia(g, d, ri);
            RectangleF rn = new RectangleF(f.Right - u * 14, f.Top + u * 2.5f, u * 11, altNum);
            if (Capa(g, d, "f.numero", ref rn)) CajaNumero(g, d, rn);
            float fy = f.Top + u * 2.5f + Math.Max(altIns, altNum) + u * 1f;
            RectangleF rf = new RectangleF(f.X + u * 6, fy, u * 88, Math.Max(u * 3, t.Ventana.Top - fy - u * 1.5f));
            if (Capa(g, d, "f.franquicia", ref rf)) Franquicia(g, d, rf);

            float pie = f.Bottom - t.Ventana.Bottom;
            bool sticker = d.MostrarSticker && (!string.IsNullOrEmpty(d.Sticker) || !string.IsNullOrEmpty(d.Sticker2));
            float s = Math.Min(TamSticker(d) * 0.6f, pie * 0.95f);
            RectangleF b1 = new RectangleF(t.Ventana.X, f.Bottom - pie * 0.88f, t.Ventana.Width, pie * 0.76f);
            RectangleF b2 = new RectangleF(t.Ventana2.X, f.Bottom - pie * 0.88f, t.Ventana2.Width, pie * 0.76f);
            if (sticker && d.StickerPos != PosSticker.SobreVentana) b2.Width -= s * 0.95f;
            if (Capa(g, d, "f.nombre", ref b1)) BandaNombre(g, d, b1, true, d.Nombre);
            if (Capa(g, d, "f.nombre2", ref b2)) BandaNombre(g, d, b2, true, d.Nombre2);
            if (!sticker) return;
            RectangleF sr;
            if (d.StickerPos == PosSticker.SobreVentana) { if (!vistaPrevia) return; float s2 = TamSticker(d) * 0.7f; sr = new RectangleF(t.Ventana2.Right - s2 * 1.05f, t.Ventana2.Bottom - s2 * 1.1f, s2, s2); }
            else sr = new RectangleF(b2.Right - s * 0.05f, b2.Y + b2.Height / 2 - s / 2, s, s);
            if (Capa(g, d, "f.sticker", ref sr)) DibujarSticker(g, d, sr);
        }

        // ---------- COLGADOR (para exhibir en pared) ----------
        static void PanelColgador(Graphics g, Diseno d, RectangleF r)
        {
            float u = r.Width / 100f;
            RectangleF rf = new RectangleF(r.X + u * 8, r.Y + r.Height * 0.08f, u * 84, r.Height * 0.26f);
            if (Capa(g, d, "c.franquicia", ref rf)) Franquicia(g, d, rf);
            RectangleF ri = new RectangleF(r.X + u * 5, r.Bottom - r.Height * 0.3f, u * 22, r.Height * 0.2f);
            if (Capa(g, d, "c.insignia", ref ri)) Insignia(g, d, ri);
            RectangleF rn = new RectangleF(r.Right - u * 19, r.Bottom - r.Height * 0.32f, u * 14, r.Height * 0.24f);
            if (Capa(g, d, "c.numero", ref rn)) CajaNumero(g, d, rn);
        }

        // ---------- TEXTOS E IMÁGENES LIBRES ----------
        static void DibujarLibres(Graphics g, Diseno d, Troquel t)
        {
            if (d.Libres == null) return;
            foreach (ElementoLibre el in d.Libres)
            {
                RectangleF pr;
                switch (el.Panel)
                {
                    case PanelCaja.LadoIzq: pr = t.LadoIzq; break;
                    case PanelCaja.LadoDer: pr = t.LadoDer; break;
                    case PanelCaja.Trasera: pr = t.Trasera; break;
                    case PanelCaja.Tapa: pr = t.Tapa; break;
                    case PanelCaja.Fondo: pr = t.Fondo; break;
                    case PanelCaja.Colgador: pr = t.Colgador; break;
                    default: pr = t.Frente; break;
                }
                if (pr.Width <= 0 || pr.Height <= 0) continue;
                GraphicsState st = g.Save();
                RectangleF l = pr;
                if (el.Panel == PanelCaja.Tapa && !t.TapaEnFrente)
                {
                    g.TranslateTransform(pr.X + pr.Width / 2, pr.Y + pr.Height / 2);
                    g.RotateTransform(180);
                    l = new RectangleF(-pr.Width / 2, -pr.Height / 2, pr.Width, pr.Height);
                }
                Image img = el.EsImagen ? Img(el.Imagen) : null;
                float w = el.Ancho * l.Width;
                float h = el.EsImagen ? (img != null ? w * img.Height / img.Width : w) : el.Alto * l.Height;
                RectangleF r = new RectangleF(l.X + el.X * l.Width - w / 2, l.Y + el.Y * l.Height - h / 2, w, h);
                if (Capa(g, d, "x." + el.Id, ref r))
                {
                    g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
                    if (Math.Abs(el.Rotacion) > 0.01f) g.RotateTransform(el.Rotacion);
                    RectangleF rl = new RectangleF(-r.Width / 2, -r.Height / 2, r.Width, r.Height);
                    if (el.EsImagen) { if (img != null) g.DrawImage(img, rl); }
                    else TextoEfecto(g, el.Texto, el.Fuente, false, rl, Color.FromArgb(el.Color), Color.FromArgb(el.Color2), el.Efecto);
                }
                g.Restore(st);
            }
        }

        // ---------- FRENTE ----------
        static void PanelFrente(Graphics g, Diseno d, Troquel t, bool vistaPrevia)
        {
            if (t.Doble) { PanelFrenteDoble(g, d, t, vistaPrevia); return; }
            Estilo e = d.Estilo;
            RectangleF f = t.Frente, v = t.Ventana, vf = t.VentanaFrente;
            float u = f.Width / 100f;
            bool hayVentana = t.VentanaPts != null;
            Image pj = Personaje(d);

            // interior de la ventana (solo vista previa: en la caja real es un hueco con acetato)
            if (vistaPrevia && hayVentana)
                using (GraphicsPath vp = Camino(t.VentanaPts))
                {
                    GraphicsState st = g.Save();
                    g.SetClip(vp, CombineMode.Intersect);
                    using (LinearGradientBrush lg = new LinearGradientBrush(RectangleF.Inflate(v, 0, 1), Color.FromArgb(238, 238, 243), Color.FromArgb(172, 177, 188), 90f))
                        g.FillRectangle(lg, v);
                    if (vf.Width > 1)
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
                        {
                            if (vf.Right < v.Right - 0.5f) g.FillRectangle(sb, RectangleF.FromLTRB(vf.Right, v.Top, v.Right, v.Bottom));
                            if (vf.Left > v.Left + 0.5f) g.FillRectangle(sb, RectangleF.FromLTRB(v.Left, v.Top, vf.Left, v.Bottom));
                        }
                    RectangleF zp = RectangleF.Inflate(vf.Width > 1 ? vf : v, -vf.Width * 0.04f, -vf.Height * 0.03f);
                    if (d.PersonajeEnVentana && pj != null && vf.Width > 1 && Capa(g, d, "f.personaje", ref zp))
                    {
                        g.IntersectClip(vf);
                        DibujarContener(g, pj, zp, d.PersonajeEscala, d.PersonajeY);
                    }
                    g.Restore(st);
                    GraphicsState st2 = g.Save();
                    g.SetClip(vp, CombineMode.Intersect);
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(45, 255, 255, 255)))
                        g.FillPolygon(br, new[] { new PointF(v.Left, v.Top), new PointF(v.Left + v.Width * 0.35f, v.Top), new PointF(v.Left, v.Top + v.Height * 0.55f) });
                    g.Restore(st2);
                }

            // cabecera: insignia, número y franquicia
            float cab = hayVentana ? v.Top - f.Top : f.Height * d.VentArriba;
            float altIns = Math.Min(cab * 0.42f, u * 12);
            float altNum = Math.Min(cab * 0.48f, u * 13);
            RectangleF ri = new RectangleF(f.X + u * 3, f.Top + u * 3, u * 22, altIns);
            if (Capa(g, d, "f.insignia", ref ri)) Insignia(g, d, ri);
            RectangleF rn = new RectangleF(f.Right - u * 20, f.Top + u * 3, u * 17, altNum);
            if (Capa(g, d, "f.numero", ref rn)) CajaNumero(g, d, rn);
            float fy = f.Top + u * 3 + Math.Max(altIns, altNum) + u * 1.5f;
            RectangleF rf = new RectangleF(f.X + u * 6, fy, u * 88, Math.Max(u * 4, f.Top + cab - fy - u * 2));
            if (Capa(g, d, "f.franquicia", ref rf)) Franquicia(g, d, rf);

            float pie = hayVentana ? f.Bottom - v.Bottom : f.Height * d.VentAbajo;
            bool sticker = d.MostrarSticker && (!string.IsNullOrEmpty(d.Sticker) || !string.IsNullOrEmpty(d.Sticker2));
            bool lateral = d.VentanaPos != PosVentana.Centro && hayVentana;

            RectangleF banda;
            if (d.VentanaPos == PosVentana.Derecha && hayVentana) banda = RectangleF.FromLTRB(Math.Max(f.X + f.Width * 0.38f, vf.Left), 0, f.Right - u * 5, 1);
            else if (d.VentanaPos == PosVentana.Izquierda && hayVentana) banda = RectangleF.FromLTRB(f.X + u * 5, 0, Math.Min(f.Right - f.Width * 0.38f, vf.Right), 1);
            else banda = RectangleF.FromLTRB(f.X + u * 6, 0, f.Right - u * 6, 1);
            banda.Y = f.Bottom - pie * 0.88f; banda.Height = pie * 0.76f;

            float s = Math.Min(TamSticker(d), pie * 1.05f * Math.Max(0.4f, d.StickerTam));
            bool stickerEnBanda = sticker && (d.StickerPos != PosSticker.SobreVentana || !hayVentana);
            if (stickerEnBanda && d.StickerPos == PosSticker.AbajoDerecha) banda.Width -= s * 0.95f;
            if (stickerEnBanda && d.StickerPos == PosSticker.AbajoIzquierda) { banda.X += s * 0.95f; banda.Width -= s * 0.95f; }

            // personaje impreso junto a la ventana (estilo custom) o sin ventana
            if (pj != null && ((lateral && d.PersonajeImpreso) || !hayVentana))
            {
                float ancho = f.Width * 0.62f;
                RectangleF zona = !hayVentana ? v
                    : d.VentanaPos == PosVentana.Derecha
                        ? new RectangleF(f.X - f.Width * 0.08f, f.Top + f.Height * 0.38f, ancho, f.Height * 0.62f)
                        : new RectangleF(f.Right - ancho + f.Width * 0.08f, f.Top + f.Height * 0.38f, ancho, f.Height * 0.62f);
                if (Capa(g, d, "f.impreso", ref zona))
                {
                    GraphicsState st = g.Save();
                    g.IntersectClip(f);
                    if (hayVentana) using (GraphicsPath vp = Camino(t.VentanaPts)) g.SetClip(vp, CombineMode.Exclude);
                    DibujarContener(g, pj, zona, d.PersonajeEscala, d.PersonajeY);
                    g.Restore(st);
                }
            }

            if (hayVentana)
                using (GraphicsPath vp = Camino(t.VentanaPts))
                using (Pen p = new Pen(e.CAcento, u * 0.7f)) g.DrawPath(p, vp);

            if (Capa(g, d, "f.nombre", ref banda)) BandaNombre(g, d, banda, true);

            if (!sticker) return;
            RectangleF sr;
            if (d.StickerPos == PosSticker.SobreVentana && hayVentana)
            {
                if (!vistaPrevia) return; // va en la hoja de stickers aparte
                RectangleF zona = vf.Width > 1 ? vf : v;
                s = TamSticker(d);
                sr = new RectangleF(zona.Right - s * 1.08f, zona.Bottom - s * 1.1f, s, s);
            }
            else
            {
                sr = d.StickerPos == PosSticker.AbajoIzquierda
                    ? new RectangleF(banda.X - s * 0.95f, banda.Y + banda.Height / 2 - s / 2, s, s)
                    : new RectangleF(banda.Right - s * 0.05f, banda.Y + banda.Height / 2 - s / 2, s, s);
                if (hayVentana && sr.Top < v.Bottom + u) { float k = (banda.Bottom - v.Bottom - u * 2) / s; if (k < 1) { float ns = s * Math.Max(0.5f, k); sr = new RectangleF(sr.X + (s - ns) / 2, v.Bottom + u, ns, ns); } }
                if (sr.Right > f.Right - u) sr.X = f.Right - u - sr.Width;
                if (sr.Left < f.Left + u) sr.X = f.Left + u;
            }
            if (Capa(g, d, "f.sticker", ref sr)) DibujarSticker(g, d, sr);
        }

        // ---------- LADOS ----------
        static void PanelLado(Graphics g, Diseno d, Troquel t, RectangleF r, bool derecho)
        {
            Estilo e = d.Estilo;
            float u = r.Width / 100f;
            RectangleF vent = t.VentanaPts != null ? RectangleF.Intersect(t.Ventana, r) : RectangleF.Empty;
            string nombre = (d.Nombre ?? "").Replace("\n", " ");

            if (vent.Width > 1)
            {
                RectangleF franja = derecho ? RectangleF.FromLTRB(vent.Right, r.Top, r.Right, r.Bottom) : RectangleF.FromLTRB(r.Left, r.Top, vent.Left, r.Bottom);
                if (franja.Width > 8)
                {
                    float m = franja.Width * 0.14f;
                    RectangleF zn = RectangleF.FromLTRB(franja.Left + m, vent.Top, franja.Right - m, vent.Bottom);
                    if (Capa(g, d, "l.nombre", ref zn)) TextoVertical(g, nombre, LetraDe(d, e.FuenteNombre), e.NombreNegrita, zn, e.CTextoFranquicia);
                    float c = Math.Min(franja.Width - 2 * m, (r.Bottom - vent.Bottom) * 0.7f);
                    RectangleF rc = new RectangleF(franja.X + (franja.Width - c) / 2, vent.Bottom + (r.Bottom - vent.Bottom - c) / 2, c, c);
                    if (Capa(g, d, "l.numero", ref rc)) CirculoNumero(g, d, rc);
                    float ci = Math.Min((franja.Width - 2 * m) / 1.6f, (vent.Top - r.Top) * 0.5f);
                    RectangleF rins = new RectangleF(franja.X + (franja.Width - ci * 1.6f) / 2, r.Top + (vent.Top - r.Top - ci) / 2, ci * 1.6f, ci);
                    if (ci > 4 && Capa(g, d, "l.insignia", ref rins)) Insignia(g, d, rins);
                }
                return;
            }

            if (d.Lado == EstiloLado.NombreVertical)
            {
                RectangleF banda = new RectangleF(r.X + r.Width * 0.28f, r.Y + r.Height * 0.16f, r.Width * 0.44f, r.Height * 0.6f);
                if (Capa(g, d, "l.nombre", ref banda))
                {
                    Caja(g, banda, banda.Width * 0.18f, e.CBanda);
                    TextoVertical(g, nombre, LetraDe(d, e.FuenteNombre), e.NombreNegrita, RectangleF.Inflate(banda, -banda.Width * 0.16f, -banda.Width * 0.3f), e.CTextoNombre);
                }
                float c = r.Width * 0.4f;
                RectangleF rc = new RectangleF(r.X + (r.Width - c) / 2, r.Bottom - r.Height * 0.03f - c, c, c);
                if (Capa(g, d, "l.numero", ref rc)) CirculoNumero(g, d, rc);
                RectangleF rins = new RectangleF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.04f, r.Width * 0.6f, r.Width * 0.24f);
                if (Capa(g, d, "l.insignia", ref rins)) Insignia(g, d, rins);
                return;
            }

            RectangleF rn = new RectangleF(r.X + r.Width * 0.5f - u * 22, r.Y + u * 6, u * 44, u * 26);
            if (Capa(g, d, "l.numero", ref rn)) CajaNumero(g, d, rn);
            Image img = Lateral(d) ?? (d.PersonajeEnLados ? Personaje(d) : null);
            RectangleF zona2 = new RectangleF(r.X + u * 6, r.Y + u * 36, r.Width - u * 12, r.Height - u * 36 - r.Height * 0.2f);
            if (Capa(g, d, "l.personaje", ref zona2))
            {
                if (img != null) DibujarContener(g, img, zona2, 1, 0, true);
                else Texto(g, d.Franquicia, e.FuenteFranquicia, true,
                           new RectangleF(zona2.X, zona2.Y + zona2.Height * 0.3f, zona2.Width, zona2.Height * 0.4f), Color.FromArgb(110, e.CTextoFranquicia), Color.Black, 0);
            }
            RectangleF rb = new RectangleF(r.X + u * 6, r.Bottom - r.Height * 0.17f, r.Width - u * 12, r.Height * 0.13f);
            if (Capa(g, d, "l.nombre", ref rb)) BandaNombre(g, d, rb, false);
        }

        // ---------- TRASERA ----------
        static void PanelTrasero(Graphics g, Diseno d, RectangleF r)
        {
            float u = r.Width / 100f;
            float uv = Math.Min(u, r.Height / 140f);
            RectangleF ri = new RectangleF(r.X + u * 4, r.Y + uv * 4, u * 24, uv * 13);
            if (Capa(g, d, "t.insignia", ref ri)) Insignia(g, d, ri);
            RectangleF rf = new RectangleF(r.X + u * 30, r.Y + uv * 3, u * 66, uv * 15);
            if (Capa(g, d, "t.franquicia", ref rf)) Franquicia(g, d, rf);
            RectangleF rb = new RectangleF(r.X + u * 6, r.Y + uv * 22, u * 88, uv * 18);
            if (Capa(g, d, "t.nombre", ref rb)) BandaNombre(g, d, rb, true);

            float py = r.Bottom - r.Height * 0.2f;
            float zonaTop = r.Y + uv * 44;
            float colH = r.Height * 0.14f;
            float limiteBajo = d.ColeccionTrasera ? py - colH - uv * 5 : py - uv * 3;
            float altoZona = Math.Max(uv * 10, Math.Min(d.ColeccionTrasera ? r.Height * 0.3f : r.Height * 0.42f, limiteBajo - zonaTop));
            Image img = Trasera(d) ?? Lateral(d) ?? Personaje(d);
            AjusteCapa ad;
            bool descVisible = d.Capas == null || !d.Capas.TryGetValue("t.descripcion", out ad) || ad.Visible;
            bool hayTexto = d.MostrarDescripcionTrasera && !string.IsNullOrWhiteSpace(d.Descripcion) && descVisible;
            RectangleF zi = new RectangleF(r.X + u * 6, zonaTop, hayTexto ? u * 40 : u * 88, altoZona);
            float colY = zi.Bottom + uv * 3;
            if (Capa(g, d, "t.imagen", ref zi))
            {
                if (d.CuadroImagenTrasera) Caja(g, zi, uv * 3, Color.FromArgb(38, 255, 255, 255));
                if (img != null) DibujarContener(g, img, d.CuadroImagenTrasera ? RectangleF.Inflate(zi, -uv * 2, -uv * 2) : zi, 1, 0, true);
            }

            RectangleF zt = new RectangleF(r.X + u * 50, zonaTop, u * 44, altoZona);
            if (hayTexto && Capa(g, d, "t.descripcion", ref zt))
            {
                Caja(g, zt, uv * 3, Color.FromArgb(245, 255, 255, 255));
                RectangleF tr = RectangleF.Inflate(zt, -uv * 3, -uv * 3);
                float tam = uv * 4.2f;
                using (StringFormat sf = new StringFormat())
                {
                    for (int i = 0; i < 14; i++)
                    {
                        using (Font f = Fuentes.Crear("Nunito", tam, false, GraphicsUnit.World))
                            if (g.MeasureString(d.Descripcion, f, new SizeF(tr.Width, 100000), sf).Height <= tr.Height) break;
                        tam *= 0.88f;
                    }
                    using (Font f = Fuentes.Crear("Nunito", tam, false, GraphicsUnit.World))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 30, 30)))
                        g.DrawString(d.Descripcion, f, b, tr, sf);
                }
            }

            RectangleF rcol = new RectangleF(r.X + u * 6, colY, u * 88, Math.Max(1, Math.Min(colH, py - uv * 2 - colY)));
            if (d.ColeccionTrasera && Capa(g, d, "t.coleccion", ref rcol)) Coleccion(g, d, rcol);

            RectangleF adv = new RectangleF(r.X + u * 6, py, u * 50, r.Height * 0.16f);
            if (Capa(g, d, "t.advertencia", ref adv))
            {
                Caja(g, adv, uv * 2, Color.White);
                RectangleF txtAdv = RectangleF.Inflate(adv, -uv, -uv);
                if (d.IconoAdvertencia)
                {
                    float ic = Math.Min(adv.Height * 0.62f, adv.Width * 0.24f);
                    RectangleF ric = new RectangleF(adv.X + uv * 2, adv.Y + (adv.Height - ic) / 2, ic, ic);
                    Texto(g, "0-3", "Anton", false, RectangleF.Inflate(ric, -ic * 0.24f, -ic * 0.3f), Color.Black, Color.Black, 0);
                    using (Pen p = new Pen(Color.FromArgb(211, 47, 47), ic * 0.09f))
                    {
                        g.DrawEllipse(p, ric);
                        g.DrawLine(p, ric.X + ic * 0.17f, ric.Y + ic * 0.17f, ric.Right - ic * 0.17f, ric.Bottom - ic * 0.17f);
                    }
                    txtAdv = RectangleF.FromLTRB(ric.Right + uv * 1.5f, adv.Top + uv, adv.Right - uv, adv.Bottom - uv);
                }
                string aviso = "ARTÍCULO DE COLECCIÓN\nNo apto para menores de 3 años.\n" + d.TextoInferior;
                float ta = uv * 2.8f;
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    for (int i = 0; i < 10; i++)
                    {
                        using (Font f = new Font("Segoe UI", ta, FontStyle.Bold, GraphicsUnit.World))
                            if (g.MeasureString(aviso, f, new SizeF(txtAdv.Width, 100000), sf).Height <= txtAdv.Height) break;
                        ta *= 0.9f;
                    }
                    using (Font f = new Font("Segoe UI", ta, FontStyle.Bold, GraphicsUnit.World))
                    using (SolidBrush b = new SolidBrush(Color.Black))
                        g.DrawString(aviso, f, b, txtAdv, sf);
                }
            }

            RectangleF cb = new RectangleF(r.X + u * 62, py, u * 32, r.Height * 0.16f);
            if (d.MostrarCodigoBarras && Capa(g, d, "t.barras", ref cb))
            {
                if (d.UsarQR)
                {
                    float lado = Math.Min(cb.Width, cb.Height);
                    RectangleF rq = new RectangleF(cb.Right - lado, cb.Y + (cb.Height - lado) / 2, lado, lado);
                    Caja(g, rq, Math.Min(lado * 0.08f, u * 1.5f), Color.White);
                    string qrTxt = !string.IsNullOrWhiteSpace(d.TextoQR) ? d.TextoQR : (d.Franquicia + " - " + d.Nombre);
                    bool[,] mat = CodigoQR.Generar(qrTxt);
                    int n = mat.GetLength(0);
                    float pad = lado * 0.1f, mod = (lado - 2 * pad) / n;
                    SmoothingMode sm = g.SmoothingMode;
                    g.SmoothingMode = SmoothingMode.None;
                    using (SolidBrush b = new SolidBrush(Color.Black))
                        for (int my = 0; my < n; my++)
                            for (int mx = 0; mx < n; mx++)
                                if (mat[my, mx]) g.FillRectangle(b, rq.X + pad + mx * mod, rq.Y + pad + my * mod, mod + 0.02f, mod + 0.02f);
                    g.SmoothingMode = sm;
                }
                else
                {
                    float uu = cb.Width / 32f;
                    Caja(g, cb, Math.Min(uu * 1.5f, cb.Height * 0.15f), Color.White);
                    string txtBarra = !string.IsNullOrWhiteSpace(d.CodigoBarrasTexto)
                        ? d.CodigoBarrasTexto
                        : ("8 89698 " + (((d.Nombre ?? "").GetHashCode() & 0x7FFFFFFF) % 100000).ToString("00000") + " " + d.Numero);
                    Random rnd = new Random(txtBarra.GetHashCode());
                    float x = cb.X + uu * 2;
                    float txtH = Math.Min(uu * 3.4f, cb.Height * 0.24f);
                    using (SolidBrush b = new SolidBrush(Color.Black))
                        while (x < cb.Right - uu * 2)
                        {
                            float w = uu * (0.35f + rnd.Next(3) * 0.35f);
                            g.FillRectangle(b, x, cb.Y + cb.Height * 0.1f, w, cb.Height * 0.82f - txtH);
                            x += w + uu * (0.35f + rnd.Next(2) * 0.4f);
                        }
                    using (Font f = new Font(FontFamily.GenericMonospace, txtH * 0.72f, FontStyle.Regular, GraphicsUnit.World))
                    using (SolidBrush b = new SolidBrush(Color.Black))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(txtBarra, f, b, new RectangleF(cb.X, cb.Bottom - txtH - cb.Height * 0.04f, cb.Width, txtH), sf);
                }
            }
        }

        // fila "Colecciónalos todos" con los personajes del lote
        static void Coleccion(Graphics g, Diseno d, RectangleF r)
        {
            List<KeyValuePair<Image, string>> items = new List<KeyValuePair<Image, string>>();
            foreach (FilaLote fl in d.Lote.Where(z => !string.IsNullOrWhiteSpace(z.Nombre) || !string.IsNullOrEmpty(z.Imagen) || z.ImagenBytes != null).Take(6))
                items.Add(new KeyValuePair<Image, string>(Img(fl.ImagenBytes) ?? ImgRuta(fl.Imagen) ?? Personaje(d), fl.Numero ?? ""));
            if (items.Count == 0) items.Add(new KeyValuePair<Image, string>(Personaje(d), d.Numero));
            Texto(g, "COLECCIÓNALOS TODOS", "Montserrat", true, new RectangleF(r.X, r.Y, r.Width, r.Height * 0.2f), d.Estilo.CTextoFranquicia, Color.Black, 0);
            float gap = r.Width * 0.02f;
            float c = Math.Min(r.Height * 0.72f, (r.Width - (items.Count - 1) * gap) / items.Count);
            float total = items.Count * c + (items.Count - 1) * gap;
            float x = r.X + (r.Width - total) / 2;
            Diseno dn = d.Clonar();
            foreach (KeyValuePair<Image, string> it in items)
            {
                RectangleF rc = new RectangleF(x, r.Y + r.Height * 0.26f, c, c);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillEllipse(b, rc);
                if (it.Key != null)
                {
                    GraphicsState st = g.Save();
                    using (GraphicsPath gp = new GraphicsPath()) { gp.AddEllipse(rc); g.SetClip(gp, CombineMode.Intersect); }
                    DibujarContener(g, it.Key, RectangleF.Inflate(rc, -c * 0.06f, -c * 0.06f), 1.25f, 0.1f, false);
                    g.Restore(st);
                }
                if (!string.IsNullOrEmpty(it.Value)) { dn.Numero = it.Value; CirculoNumero(g, dn, new RectangleF(rc.Right - c * 0.36f, rc.Bottom - c * 0.36f, c * 0.38f, c * 0.38f)); }
                x += c + gap;
            }
        }

        // ---------- TAPA (rotada 180° para que se lea desde el frente) ----------
        static void PanelTapa(Graphics g, Diseno d, Troquel t, bool vistaPrevia)
        {
            RectangleF r = t.Tapa;
            GraphicsState st = g.Save();
            g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
            if (!t.TapaEnFrente) g.RotateTransform(180); // si la tapa va unida al frente se lee derecha
            RectangleF l = new RectangleF(-r.Width / 2, -r.Height / 2, r.Width, r.Height);
            float u = r.Width / 100f;
            Image pj = Personaje(d);
            RectangleF ri, rf;
            if (t.VentanaSupPts != null)
            {
                ri = new RectangleF(l.X + u * 3, l.Y + l.Height * 0.04f, u * 13, l.Height * 0.14f);
                if (Capa(g, d, "a.insignia", ref ri)) Insignia(g, d, ri);
            }
            else if (d.TapaPersonaje && pj != null)
            {
                float w = l.Width * 0.58f, h = pj.Height * (w / pj.Width);
                RectangleF rp = new RectangleF(l.X + (l.Width - w) / 2, l.Bottom - l.Height * 0.66f, w, h);
                if (Capa(g, d, "a.personaje", ref rp))
                {
                    GraphicsState s2 = g.Save();
                    g.IntersectClip(l);
                    g.DrawImage(pj, rp);
                    g.Restore(s2);
                }
                ri = new RectangleF(l.X + u * 4, l.Y + l.Height * 0.08f, u * 24, Math.Min(l.Height * 0.22f, u * 11));
                if (Capa(g, d, "a.insignia", ref ri)) Insignia(g, d, ri);
                rf = new RectangleF(l.X + u * 32, l.Y + l.Height * 0.06f, u * 64, l.Height * 0.24f);
                if (Capa(g, d, "a.franquicia", ref rf)) Franquicia(g, d, rf);
            }
            else
            {
                ri = new RectangleF(l.X + u * 5, l.Y + l.Height * 0.36f, u * 28, Math.Min(l.Height * 0.28f, u * 12));
                if (Capa(g, d, "a.insignia", ref ri)) Insignia(g, d, ri);
                rf = new RectangleF(l.X + u * 36, l.Y + l.Height * 0.15f, u * 58, l.Height * 0.7f);
                if (Capa(g, d, "a.franquicia", ref rf)) Franquicia(g, d, rf);
            }
            g.Restore(st);
            if (t.VentanaSupPts != null)
                using (GraphicsPath vp = Camino(t.VentanaSupPts))
                {
                    if (vistaPrevia) using (SolidBrush b = new SolidBrush(Color.FromArgb(200, 210, 215, 225))) g.FillPath(b, vp);
                    using (Pen p = new Pen(d.Estilo.CAcento, u * 0.7f)) g.DrawPath(p, vp);
                }
        }

        static void PanelFondo(Graphics g, Diseno d, RectangleF r)
        {
            float u = r.Width / 100f;
            Image pj = Personaje(d);
            if (d.FondoPersonaje && pj != null)
            {
                float w = r.Width * 0.5f;
                RectangleF rp = new RectangleF(r.X + (r.Width - w) / 2, r.Y + r.Height * 0.22f, w, pj.Height * (w / pj.Width));
                if (!Capa(g, d, "b.contenido", ref rp)) return;
                GraphicsState st = g.Save();
                g.IntersectClip(r);
                g.DrawImage(pj, rp);
                g.Restore(st);
                return;
            }
            RectangleF rt = new RectangleF(r.X + u * 8, r.Y + r.Height * 0.4f, u * 84, r.Height * 0.2f);
            if (Capa(g, d, "b.contenido", ref rt))
                Texto(g, d.Franquicia + "  •  " + (d.Nombre ?? "").Replace("\n", " "), LetraDe(d, d.Estilo.FuenteFranquicia), false,
                      rt, Color.FromArgb(160, d.Estilo.CTextoFranquicia), Color.Black, 0);
        }

        // ---------- líneas de troquel ----------
        public static void Lineas(Graphics g, Troquel t, float grosor)
        {
            using (Pen corte = new Pen(Color.FromArgb(230, 220, 20, 60), grosor))
            using (Pen doblez = new Pen(Color.FromArgb(230, 30, 110, 230), grosor) { DashPattern = new[] { 4f, 3f } })
            {
                foreach (PointF[] p in t.Cortes) g.DrawLines(corte, p);
                foreach (PointF[] p in t.Dobleces) g.DrawLines(doblez, p);
            }
        }

        /// false = en la vista plana no se pinta la tapa de abajo cuando el fondo va aparte
        public static bool PintarFondoPegado = true;

        public static Bitmap Plano(Diseno d, float pxPorMm, bool vistaPrevia, bool lineas, bool fondoBlanco = true)
        {
            Troquel t = new Troquel(d);
            float bl = vistaPrevia ? 0 : d.SangradoMm;
            int w = Math.Max(1, (int)Math.Ceiling((t.AnchoTotal + 2 * bl) * pxPorMm));
            int h = Math.Max(1, (int)Math.Ceiling((t.AltoTotal + 2 * bl) * pxPorMm));
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            float dpi = pxPorMm * 25.4f;
            bmp.SetResolution(dpi, dpi);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(fondoBlanco ? Color.White : Color.Transparent);
                g.ScaleTransform(pxPorMm, pxPorMm);
                g.TranslateTransform(bl, bl);
                Dibujar(g, d, t, vistaPrevia);
                if (lineas) Lineas(g, t, Math.Max(0.25f, 1.2f / pxPorMm));
            }
            return bmp;
        }

        public static Bitmap Miniatura(Diseno d, int w, int h)
        {
            Troquel t = new Troquel(d);
            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                float s = Math.Min(w / t.Frente.Width, h / t.Frente.Height);
                g.TranslateTransform((w - t.Frente.Width * s) / 2, (h - t.Frente.Height * s) / 2);
                g.ScaleTransform(s, s);
                g.TranslateTransform(-t.Frente.X, -t.Frente.Y);
                g.SetClip(t.Frente);
                Dibujar(g, d, t, true, true);
            }
            return bmp;
        }

        /// Hoja carta con stickers a tamaño real para imprimir en papel adhesivo
        public static Bitmap HojaStickers(Diseno d, float dpi)
        {
            float pxmm = dpi / 25.4f;
            Bitmap bmp = new Bitmap((int)(215.9f * pxmm), (int)(279.4f * pxmm));
            bmp.SetResolution(dpi, dpi);
            float alto = TamSticker(d);
            float ancho = alto * (d.StickerForma == FormaSticker.Rectangulo ? 1.3f : 1f);
            float off = d.StickerForma == FormaSticker.Rectangulo ? alto * 0.15f : 0;
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.ScaleTransform(pxmm, pxmm);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float gap = 8, m = 12;
                for (float y = m + 8; y + alto <= 279.4f - m; y += alto + gap)
                    for (float x = m; x + ancho <= 215.9f - m; x += ancho + gap)
                        DibujarSticker(g, d, new RectangleF(x + off, y, alto, alto));
                using (Font f = new Font("Segoe UI", 3.2f, FontStyle.Regular, GraphicsUnit.World))
                using (SolidBrush b = new SolidBrush(Color.Gray))
                    g.DrawString("Hoja de stickers - imprime al 100% en papel adhesivo y recorta por el borde blanco", f, b, m, 8);
            }
            return bmp;
        }
    }
}
