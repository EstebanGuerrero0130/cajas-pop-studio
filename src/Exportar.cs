using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CajasPop
{
    public class Papel
    {
        public string Nombre; public float W, H; // mm, vertical
        public Papel(string n, float w, float h) { Nombre = n; W = w; H = h; }
        public override string ToString() { return Nombre; }
        public static readonly List<Papel> Lista = new List<Papel>
        {
            new Papel("Carta (216 × 279 mm)", 215.9f, 279.4f),
            new Papel("Oficio / Legal (216 × 356 mm)", 215.9f, 355.6f),
            new Papel("Tabloide (279 × 432 mm)", 279.4f, 431.8f),
            new Papel("A4 (210 × 297 mm)", 210f, 297f),
            new Papel("A3 (297 × 420 mm)", 297f, 420f),
            new Papel("A3+ / Súper B (330 × 483 mm)", 330.2f, 482.6f),
            new Papel("A2 (420 × 594 mm)", 420f, 594f),
            new Papel("Pliego (500 × 700 mm)", 500f, 700f),
        };
    }

    /// Una hoja de impresión: qué parte del plano (en mm) va en ella
    public class Hoja
    {
        public float PapelW, PapelH, Margen;
        public RectangleF Region;  // región del plano (coordenadas del troquel, mm)
        public int Fila, Columna, Filas, Columnas;
    }

    public static class Exportar
    {
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        const float PT = 72f / 25.4f;
        public const float Solape = 12f;
        static string N(float v) { return v.ToString("0.###", CI); }

        // ---------- dividir en hojas automáticamente ----------
        public static List<Hoja> Dividir(RectangleF contenido, float papelW, float papelH, float margen, bool permitirGirar = true)
        {
            List<Hoja> mejor = null;
            foreach (bool horizontal in permitirGirar ? new[] { false, true } : new[] { false })
            {
                float pw = horizontal ? papelH : papelW, ph = horizontal ? papelW : papelH;
                float aw = pw - 2 * margen, ah = ph - 2 * margen;
                int cols = contenido.Width <= aw ? 1 : (int)Math.Ceiling((contenido.Width - Solape) / (aw - Solape));
                int filas = contenido.Height <= ah ? 1 : (int)Math.Ceiling((contenido.Height - Solape) / (ah - Solape));
                List<Hoja> l = new List<Hoja>();
                // centrar el contenido en el área total
                float totW = cols == 1 ? aw : cols * (aw - Solape) + Solape;
                float totH = filas == 1 ? ah : filas * (ah - Solape) + Solape;
                float ox = contenido.X - (totW - contenido.Width) / 2, oy = contenido.Y - (totH - contenido.Height) / 2;
                for (int f = 0; f < filas; f++)
                    for (int c = 0; c < cols; c++)
                        l.Add(new Hoja
                        {
                            PapelW = pw, PapelH = ph, Margen = margen, Fila = f, Columna = c, Filas = filas, Columnas = cols,
                            Region = new RectangleF(ox + c * (aw - Solape), oy + f * (ah - Solape), aw, ah)
                        });
                if (mejor == null || l.Count < mejor.Count) mejor = l;
            }
            return mejor;
        }

        static float DpiSeguro(RectangleF r, float dpi)
        {
            double px = (r.Width / 25.4 * dpi) * (r.Height / 25.4 * dpi);
            if (px > 70e6) dpi = (float)(dpi * Math.Sqrt(70e6 / px));
            return dpi;
        }

        static byte[] Jpeg(Bitmap bmp)
        {
            ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (EncoderParameters ep = new EncoderParameters(1))
            using (MemoryStream ms = new MemoryStream())
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L);
                bmp.Save(ms, codec, ep);
                return ms.ToArray();
            }
        }

        // ================== PDF mínimo (sin librerías) ==================
        class Pdf
        {
            List<byte[]> objs = new List<byte[]>();
            List<int> paginas = new List<int>();
            public int Reservar() { objs.Add(null); return objs.Count; }
            public void Poner(int id, string s) { objs[id - 1] = Encoding.GetEncoding(1252).GetBytes(s); }
            public void Poner(int id, byte[] b) { objs[id - 1] = b; }
            public int Agregar(string s) { int id = Reservar(); Poner(id, s); return id; }

            public int Imagen(Bitmap bmp)
            {
                byte[] j = Jpeg(bmp);
                int id = Reservar();
                byte[] cab = Encoding.ASCII.GetBytes(string.Format("<< /Type /XObject /Subtype /Image /Width {0} /Height {1} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {2} >>\nstream\n", bmp.Width, bmp.Height, j.Length));
                byte[] fin = Encoding.ASCII.GetBytes("\nendstream");
                Poner(id, cab.Concat(j).Concat(fin).ToArray());
                return id;
            }

            /// Imagen en CMYK (para imprenta), comprimida con zlib/Flate
            public int ImagenCMYK(Bitmap bmp)
            {
                int w = bmp.Width, h = bmp.Height;
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] fila = new byte[bd.Stride];
                byte[] cmyk = new byte[w * 4];
                byte[] comprimido;
                uint a = 1, b2 = 0;
                using (MemoryStream ms = new MemoryStream())
                {
                    ms.WriteByte(0x78); ms.WriteByte(0x9C);
                    using (System.IO.Compression.DeflateStream ds = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Compress, true))
                    {
                        for (int y = 0; y < h; y++)
                        {
                            System.Runtime.InteropServices.Marshal.Copy(bd.Scan0 + y * bd.Stride, fila, 0, bd.Stride);
                            for (int x = 0; x < w; x++)
                            {
                                float bb = fila[x * 4] / 255f, gg = fila[x * 4 + 1] / 255f, rr = fila[x * 4 + 2] / 255f, al = fila[x * 4 + 3] / 255f;
                                // sobre blanco
                                rr = rr * al + (1 - al); gg = gg * al + (1 - al); bb = bb * al + (1 - al);
                                float k = 1 - Math.Max(rr, Math.Max(gg, bb));
                                float c = 0, m = 0, yy = 0;
                                if (k < 0.999f) { c = (1 - rr - k) / (1 - k); m = (1 - gg - k) / (1 - k); yy = (1 - bb - k) / (1 - k); }
                                cmyk[x * 4] = (byte)(c * 255); cmyk[x * 4 + 1] = (byte)(m * 255); cmyk[x * 4 + 2] = (byte)(yy * 255); cmyk[x * 4 + 3] = (byte)(k * 255);
                            }
                            for (int i = 0; i < cmyk.Length; i++) { a = (a + cmyk[i]) % 65521; b2 = (b2 + a) % 65521; }
                            ds.Write(cmyk, 0, cmyk.Length);
                        }
                    }
                    uint adler = (b2 << 16) | a;
                    ms.WriteByte((byte)(adler >> 24)); ms.WriteByte((byte)(adler >> 16)); ms.WriteByte((byte)(adler >> 8)); ms.WriteByte((byte)adler);
                    comprimido = ms.ToArray();
                }
                bmp.UnlockBits(bd);
                int id = Reservar();
                byte[] cab = Encoding.ASCII.GetBytes(string.Format("<< /Type /XObject /Subtype /Image /Width {0} /Height {1} /ColorSpace /DeviceCMYK /BitsPerComponent 8 /Filter /FlateDecode /Length {2} >>\nstream\n", w, h, comprimido.Length));
                Poner(id, cab.Concat(comprimido).Concat(Encoding.ASCII.GetBytes("\nendstream")).ToArray());
                return id;
            }

            public void Pagina(float wMm, float hMm, string contenido, Dictionary<string, int> imagenes)
            {
                byte[] c = Encoding.GetEncoding(1252).GetBytes(contenido);
                int cid = Reservar();
                Poner(cid, Encoding.ASCII.GetBytes("<< /Length " + c.Length + " >>\nstream\n").Concat(c).Concat(Encoding.ASCII.GetBytes("\nendstream")).ToArray());
                string xo = string.Join(" ", imagenes.Select(kv => "/" + kv.Key + " " + kv.Value + " 0 R"));
                int pid = Agregar(string.Format("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {0} {1}] /Contents {2} 0 R /Resources << /Font << /F1 1 0 R >> /XObject << {3} >> >> >>",
                    N(wMm * PT), N(hMm * PT), cid, xo));
                paginas.Add(pid);
            }

            public byte[] Generar()
            {
                Poner(1, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
                Poner(2, "<< /Type /Pages /Kids [" + string.Join(" ", paginas.Select(p => p + " 0 R")) + "] /Count " + paginas.Count + " >>");
                int cat = Agregar("<< /Type /Catalog /Pages 2 0 R >>");
                using (MemoryStream ms = new MemoryStream())
                {
                    Action<string> W = s => { byte[] b = Encoding.ASCII.GetBytes(s); ms.Write(b, 0, b.Length); };
                    W("%PDF-1.4\n%âã\n");
                    List<long> off = new List<long>();
                    for (int i = 0; i < objs.Count; i++)
                    {
                        off.Add(ms.Position);
                        W((i + 1) + " 0 obj\n");
                        ms.Write(objs[i], 0, objs[i].Length);
                        W("\nendobj\n");
                    }
                    long xref = ms.Position;
                    W("xref\n0 " + (objs.Count + 1) + "\n0000000000 65535 f \n");
                    foreach (long o in off) W(o.ToString("0000000000") + " 00000 n \n");
                    W("trailer\n<< /Size " + (objs.Count + 1) + " /Root " + cat + " 0 R >>\nstartxref\n" + xref + "\n%%EOF");
                    return ms.ToArray();
                }
            }

            public Pdf() { Reservar(); Reservar(); } // 1 = fuente, 2 = páginas
        }

        static string Texto(string s) { return "(" + s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + ")"; }

        // dibuja líneas del troquel en PDF; mapa: mm del troquel -> pt de la página
        static void LineasPdf(StringBuilder sb, Troquel t, Func<PointF, PointF> mapa, string colCorte, string colDoblez, float grosorPt)
        {
            sb.Append("q " + N(grosorPt) + " w 1 J 1 j " + colCorte + " RG\n");
            foreach (PointF[] p in t.Cortes) Polilinea(sb, p, mapa);
            sb.Append("Q\nq " + N(grosorPt) + " w [4 3] 0 d " + colDoblez + " RG\n");
            foreach (PointF[] p in t.Dobleces) Polilinea(sb, p, mapa);
            sb.Append("Q\n");
        }

        static void Polilinea(StringBuilder sb, PointF[] p, Func<PointF, PointF> mapa)
        {
            for (int i = 0; i < p.Length; i++)
            {
                PointF q = mapa(p[i]);
                sb.Append(N(q.X) + " " + N(q.Y) + (i == 0 ? " m\n" : " l\n"));
            }
            sb.Append("S\n");
        }

        /// PDF para imprimir en casa (divide en hojas si no cabe)
        public static void PdfCasa(IList<Diseno> disenos, Papel papel, bool lineas, string ruta, Action<string> estado)
        {
            Pdf pdf = new Pdf();
            int n = 0;
            foreach (Diseno d in disenos)
            {
                n++;
                if (estado != null) estado(string.Format("Generando caja {0} de {1}...", n, disenos.Count));
                Troquel t = new Troquel(d);
                float bl = d.SangradoMm;
                RectangleF cont = new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl);
                float dpi = DpiSeguro(cont, 300);
                int img;
                using (Bitmap bmp = Renderizador.Plano(d, dpi / 25.4f, false, false)) img = pdf.Imagen(bmp);

                List<Hoja> hojas = Dividir(cont, papel.W, papel.H, 7f);
                foreach (Hoja h in hojas)
                {
                    StringBuilder sb = new StringBuilder();
                    float m = h.Margen;
                    Func<PointF, PointF> mapa = p => new PointF((m + p.X - h.Region.X) * PT, (h.PapelH - (m + p.Y - h.Region.Y)) * PT);
                    // recorte al área imprimible
                    sb.Append("q " + N(m * PT) + " " + N(m * PT) + " " + N(h.Region.Width * PT) + " " + N(h.Region.Height * PT) + " re W n\n");
                    PointF esqSupIzq = mapa(new PointF(cont.X, cont.Y));
                    float iw = cont.Width * PT, ih = cont.Height * PT;
                    sb.Append("q " + N(iw) + " 0 0 " + N(ih) + " " + N(esqSupIzq.X) + " " + N(esqSupIzq.Y - ih) + " cm /Im0 Do Q\n");
                    LineasPdf(sb, t, mapa, "0 0 0", EsOscuro(d.Estilo.CFondo) ? "0.88 0.90 0.96" : "0.35 0.35 0.35", 0.7f);
                    sb.Append("Q\n");

                    // guías de unión entre hojas
                    if (hojas.Count > 1)
                    {
                        sb.Append("q 0.4 w [2 2] 0 d 0 0.6 0.9 RG\n");
                        if (h.Columna < h.Columnas - 1)
                        {
                            float x = (m + h.Region.Width - Solape) * PT;
                            sb.Append(N(x) + " " + N(m * PT) + " m " + N(x) + " " + N((h.PapelH - m) * PT) + " l S\n");
                        }
                        if (h.Fila < h.Filas - 1)
                        {
                            float y = (h.PapelH - (m + h.Region.Height - Solape)) * PT;
                            sb.Append(N(m * PT) + " " + N(y) + " m " + N((h.PapelW - m) * PT) + " " + N(y) + " l S\n");
                        }
                        sb.Append("Q\n");
                        string et = string.Format("{0} - Hoja {1} de {2} (fila {3}, columna {4}). Recorta por la linea azul y pega encima de la siguiente hoja.",
                            Limpio(d.Nombre), h.Fila * h.Columnas + h.Columna + 1, hojas.Count, h.Fila + 1, h.Columna + 1);
                        sb.Append("BT /F1 7 Tf 0.3 g " + N(m * PT) + " " + N(m * PT * 0.35f) + " Td " + Texto(et) + " Tj ET\n");
                    }
                    else
                        sb.Append("BT /F1 7 Tf 0.4 g " + N(m * PT) + " " + N(m * PT * 0.35f) + " Td " + Texto(Limpio(d.Nombre) + " - imprimir al 100% (sin ajustar a pagina)") + " Tj ET\n");
                    pdf.Pagina(h.PapelW, h.PapelH, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
                }
            }
            File.WriteAllBytes(ruta, pdf.Generar());
        }

        static string Limpio(string s) { return (s ?? "").Replace("\n", " ").Replace("\r", ""); }

        /// PDF para imprenta: tamaño real en una hoja + página 2 con troquel vectorial
        public static void PdfImprenta(IList<Diseno> disenos, string ruta, Action<string> estado)
        {
            Pdf pdf = new Pdf();
            int n = 0;
            foreach (Diseno d in disenos)
            {
                n++;
                if (estado != null) estado(string.Format("Generando caja {0} de {1}...", n, disenos.Count));
                Troquel t = new Troquel(d);
                float bl = d.SangradoMm, m = 15f;
                RectangleF cont = new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl);
                float pw = t.AnchoTotal + 2 * m, ph = t.AltoTotal + 2 * m + 10;
                float dpi = DpiSeguro(cont, 300);
                int img;
                using (Bitmap bmp = Renderizador.Plano(d, dpi / 25.4f, false, false)) img = pdf.Imagen(bmp);
                Func<PointF, PointF> mapa = p => new PointF((m + p.X) * PT, (ph - (m + p.Y)) * PT);

                StringBuilder sb = new StringBuilder();
                PointF tl = mapa(new PointF(-bl, -bl));
                sb.Append("q " + N(cont.Width * PT) + " 0 0 " + N(cont.Height * PT) + " " + N(tl.X) + " " + N(tl.Y - cont.Height * PT) + " cm /Im0 Do Q\n");
                Marcas(sb, t, mapa);
                sb.Append("BT /F1 8 Tf 0 g " + N(m * PT) + " " + N(5 * PT) + " Td " + Texto(string.Format("{0} | Arte con sangrado {1} mm | Caja {2} x {3} x {4} mm",
                    Limpio(d.Nombre), N(bl), N(t.W), N(t.H), N(t.D))) + " Tj ET\n");
                pdf.Pagina(pw, ph, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });

                StringBuilder sb2 = new StringBuilder();
                LineasPdf(sb2, t, mapa, "1 0 0", "0 0 1", 0.5f);
                Marcas(sb2, t, mapa);
                sb2.Append("BT /F1 8 Tf 0 g " + N(m * PT) + " " + N(5 * PT) + " Td " + Texto("TROQUEL: rojo = corte | azul punteado = doblez | " + Limpio(d.Nombre)) + " Tj ET\n");
                pdf.Pagina(pw, ph, sb2.ToString(), new Dictionary<string, int>());
            }
            File.WriteAllBytes(ruta, pdf.Generar());
        }

        static void Marcas(StringBuilder sb, Troquel t, Func<PointF, PointF> mapa)
        {
            sb.Append("q 0.3 w 0 G\n");
            foreach (PointF c in new[] { new PointF(0, 0), new PointF(t.AnchoTotal, 0), new PointF(0, t.AltoTotal), new PointF(t.AnchoTotal, t.AltoTotal) })
            {
                float sx = c.X == 0 ? -1 : 1, sy = c.Y == 0 ? -1 : 1;
                PointF a = mapa(new PointF(c.X + sx * 5, c.Y)), b = mapa(new PointF(c.X + sx * 12, c.Y));
                PointF a2 = mapa(new PointF(c.X, c.Y + sy * 5)), b2 = mapa(new PointF(c.X, c.Y + sy * 12));
                sb.Append(N(a.X) + " " + N(a.Y) + " m " + N(b.X) + " " + N(b.Y) + " l S " + N(a2.X) + " " + N(a2.Y) + " m " + N(b2.X) + " " + N(b2.Y) + " l S\n");
            }
            sb.Append("Q\n");
        }

        // ================== Piezas vectoriales (acetato y base interna) ==================
        // tipo: 0 = corte (rojo), 1 = doblez (azul punteado), 2 = guía (gris punteado)
        class Pieza { public List<KeyValuePair<PointF[], int>> Lineas = new List<KeyValuePair<PointF[], int>>(); public PointF[] Relleno; public Color ColorRelleno; public string Titulo; }

        static void GuardarPieza(Pieza pz, string ruta)
        {
            float minX = pz.Lineas.SelectMany(l => l.Key).Min(p => p.X), minY = pz.Lineas.SelectMany(l => l.Key).Min(p => p.Y);
            float maxX = pz.Lineas.SelectMany(l => l.Key).Max(p => p.X), maxY = pz.Lineas.SelectMany(l => l.Key).Max(p => p.Y);
            float m = 15, w = maxX - minX + 2 * m, h = maxY - minY + 2 * m + 10;
            Func<PointF, PointF> loc = p => new PointF(p.X - minX + m, p.Y - minY + m);
            if (ruta.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                sb.AppendLine(string.Format("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{0}mm\" height=\"{1}mm\" viewBox=\"0 0 {0} {1}\">", N(w), N(h)));
                if (pz.Relleno != null)
                    sb.AppendLine("<g id=\"impresion\"><polygon fill=\"" + ColorTranslator.ToHtml(pz.ColorRelleno) + "\" points=\"" + string.Join(" ", pz.Relleno.Select(p => { PointF q = loc(p); return N(q.X) + "," + N(q.Y); })) + "\"/></g>");
                string[] ids = { "corte", "doblez", "guia" }, est = { "stroke=\"#FF0000\"", "stroke=\"#0000FF\" stroke-dasharray=\"3,2\"", "stroke=\"#999999\" stroke-dasharray=\"1,1.5\"" };
                for (int t = 0; t < 3; t++)
                {
                    sb.AppendLine("<g id=\"" + ids[t] + "\" fill=\"none\" stroke-width=\"0.25\" " + est[t] + ">");
                    foreach (KeyValuePair<PointF[], int> l in pz.Lineas.Where(x => x.Value == t))
                        sb.AppendLine("<polyline points=\"" + string.Join(" ", l.Key.Select(p => { PointF q = loc(p); return N(q.X) + "," + N(q.Y); })) + "\"/>");
                    sb.AppendLine("</g>");
                }
                sb.AppendLine("</svg>");
                File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
                return;
            }
            Pdf pdf = new Pdf();
            Func<PointF, PointF> mapa = p => { PointF q = loc(p); return new PointF(q.X * PT, (h - q.Y) * PT); };
            StringBuilder c = new StringBuilder();
            if (pz.Relleno != null)
            {
                c.Append(string.Format(CI, "q {0:0.###} {1:0.###} {2:0.###} rg\n", pz.ColorRelleno.R / 255f, pz.ColorRelleno.G / 255f, pz.ColorRelleno.B / 255f));
                for (int i = 0; i < pz.Relleno.Length; i++) { PointF q = mapa(pz.Relleno[i]); c.Append(N(q.X) + " " + N(q.Y) + (i == 0 ? " m\n" : " l\n")); }
                c.Append("h f Q\n");
            }
            string[] estilos = { "q 0.6 w 1 0 0 RG\n", "q 0.6 w [4 3] 0 d 0 0 1 RG\n", "q 0.4 w [1 2] 0 d 0.5 0.5 0.5 RG\n" };
            foreach (KeyValuePair<PointF[], int> l in pz.Lineas) { c.Append(estilos[l.Value]); Polilinea(c, l.Key, mapa); c.Append("Q\n"); }
            c.Append("BT /F1 8 Tf 0 g " + N(m * PT) + " " + N(5 * PT) + " Td " + Texto(pz.Titulo) + " Tj ET\n");
            pdf.Pagina(w, h, c.ToString(), new Dictionary<string, int>());
            File.WriteAllBytes(ruta, pdf.Generar());
        }

        /// Plantilla del acetato (plástico transparente) de la ventana, con 8 mm extra para pegar
        public static void Acetato(Diseno d, string ruta)
        {
            Troquel t = new Troquel(d);
            if (t.VentanaPts == null) throw new Exception("La caja no tiene ventana.");
            Pieza pz = new Pieza { Titulo = "ACETATO: corta por la linea roja, dobla por la azul y pega por dentro. Gris = borde de la ventana." };
            float m = 8f;
            RectangleF a = RectangleF.Inflate(t.Ventana, m, m);
            // no pasar sobre un doblez que la ventana no cruza (y tampoco fuera de la caja)
            float izq = t.Ventana.Left < t.a1 ? t.a0 + 1 : t.a1 + 1;
            float der = t.Ventana.Right > t.a2 ? t.a3 - 1 : t.a2 - 1;
            a = RectangleF.FromLTRB(Math.Max(a.Left, izq), Math.Max(a.Top, t.b0 + 1), Math.Min(a.Right, der), Math.Min(a.Bottom, t.b1 - 1));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(Troquel.FormaPts(a, FormaVentana.Redondeada), 0));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(t.VentanaPts, 2));
            foreach (float x in new[] { t.a1, t.a2 })
                if (x > t.Ventana.Left + 0.5f && x < t.Ventana.Right - 0.5f) pz.Lineas.Add(new KeyValuePair<PointF[], int>(new[] { new PointF(x, a.Top), new PointF(x, a.Bottom) }, 1));
            if (t.VentanaSupPts != null)
            {
                // segunda pieza (tapa) al lado
                RectangleF s = RectangleF.Inflate(t.VentanaSup, m, m);
                float dx = a.Right + 15 - s.Left, dy = a.Top - s.Top;
                Func<PointF[], PointF[]> mover = ps => ps.Select(p => new PointF(p.X + dx, p.Y + dy)).ToArray();
                pz.Lineas.Add(new KeyValuePair<PointF[], int>(mover(Troquel.FormaPts(s, FormaVentana.Redondeada)), 0));
                pz.Lineas.Add(new KeyValuePair<PointF[], int>(mover(t.VentanaSupPts), 2));
            }
            GuardarPieza(pz, ruta);
        }

        /// Base interna de cartón: pared trasera + piso + ceja frontal + aletas laterales
        public static void BaseInterna(Diseno d, string ruta)
        {
            Diseno c = d.Clonar(); c.BaseSujetadora = true;
            List<PiezaExtra> ps = PiezasExtra(c);
            Pieza todo = new Pieza { Titulo = "BASE QUE SUJETA AL MUNECO" + (ps.Count > 1 ? " Y FONDO" : "") + ": rojo = corte, azul = doblez." };
            float x0 = 0;
            foreach (PiezaExtra p in ps)
            {
                float dx = x0;
                Func<PointF[], PointF[]> mv = a => a.Select(q => new PointF(q.X + dx, q.Y)).ToArray();
                todo.Lineas.Add(new KeyValuePair<PointF[], int>(mv(p.Contorno), 0));
                foreach (PointF[] h in p.Huecos) todo.Lineas.Add(new KeyValuePair<PointF[], int>(mv(h), 0));
                foreach (PointF[] l in p.Dobleces) todo.Lineas.Add(new KeyValuePair<PointF[], int>(mv(l), 1));
                x0 += p.W + 15;
            }
            GuardarPieza(todo, ruta);
        }

        /// (versión anterior, ya no se usa)
        static void BaseInternaVieja(Diseno d, string ruta)
        {
            float w = d.AnchoMm - 2, p = d.FondoMm - 2, hb = d.AltoMm * 0.6f, ceja = Math.Min(15f, d.AltoMm * 0.1f), al = Math.Min(12f, d.AnchoMm * 0.1f);
            float y1 = hb, y2 = hb + p, y3 = hb + p + ceja;
            PointF[] contorno = {
                new PointF(0, 0), new PointF(w, 0), new PointF(w, y1), new PointF(w + al, y1 + 2), new PointF(w + al, y2 - 2), new PointF(w, y2),
                new PointF(w, y3), new PointF(0, y3), new PointF(0, y2), new PointF(-al, y2 - 2), new PointF(-al, y1 + 2), new PointF(0, y1), new PointF(0, 0) };
            Pieza pz = new Pieza { Titulo = "BASE INTERNA: la pared alta va contra la trasera de la caja; la figura se para sobre el piso.", Relleno = contorno, ColorRelleno = d.Estilo.CFondo };
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(contorno, 0));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(new[] { new PointF(0, y1), new PointF(w, y1) }, 1));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(new[] { new PointF(0, y2), new PointF(w, y2) }, 1));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(new[] { new PointF(0, y1), new PointF(0, y2) }, 1));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(new[] { new PointF(w, y1), new PointF(w, y2) }, 1));
            // guía de dónde va la figura
            float r = Math.Min(w, p) * 0.28f;
            List<PointF> circ = new List<PointF>();
            for (int i = 0; i <= 36; i++) circ.Add(new PointF(w / 2 + (float)Math.Cos(i * Math.PI / 18) * r, y1 + p / 2 + (float)Math.Sin(i * Math.PI / 18) * r));
            pz.Lineas.Add(new KeyValuePair<PointF[], int>(circ.ToArray(), 2));
            GuardarPieza(pz, ruta);
        }

        /// Imagen 3D de la caja en alta resolución (para redes o tienda)
        public static void Imagen3D(Diseno d, float yaw, float pitch, string ruta, bool transparente)
        {
            Troquel t = new Troquel(d);
            float px = Math.Min(12f, 6000f / Math.Max(t.AnchoTotal, t.AltoTotal));
            using (Bitmap tex = Renderizador.Plano(d, px, true, false))
            using (Bitmap b = new Bitmap(3000, 3000, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(b))
            {
                if (transparente) g.Clear(Color.Transparent);
                else
                    using (System.Drawing.Drawing2D.LinearGradientBrush lg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 3000, 3000), Color.FromArgb(46, 46, 56), Color.FromArgb(16, 16, 20), 90f))
                        g.FillRectangle(lg, 0, 0, 3000, 3000);
                Vista3D.Dibujar(g, new Rectangle(0, 0, 3000, 3000), tex, px, t, yaw, pitch, 1.05f);
                b.Save(ruta, ImageFormat.Png);
            }
        }

        /// Personaje con borde blanco como sticker recortable: PNG transparente o PDF con varias copias
        public static void StickerPersonaje(Diseno d, string ruta)
        {
            Image src = Renderizador.Img(d.ImgPersonaje);
            if (src == null) throw new Exception("Primero elige la imagen del personaje.");
            using (Bitmap conBorde = Renderizador.ConBorde(src, Math.Max(0.015f, d.BordeGrosor)))
            {
                float altoMm = d.StickerPjCm * 10, anchoMm = altoMm * conBorde.Width / conBorde.Height;
                float pxmm = 300 / 25.4f;
                if (!ruta.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    using (Bitmap b = new Bitmap(Math.Max(1, (int)(anchoMm * pxmm)), Math.Max(1, (int)(altoMm * pxmm)), PixelFormat.Format32bppArgb))
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        b.SetResolution(300, 300);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(conBorde, 0, 0, b.Width, b.Height);
                        b.Save(ruta, ImageFormat.Png);
                    }
                    return;
                }
                using (Bitmap hoja = new Bitmap((int)(215.9f * pxmm), (int)(279.4f * pxmm)))
                using (Graphics g = Graphics.FromImage(hoja))
                {
                    hoja.SetResolution(300, 300);
                    g.Clear(Color.FromArgb(235, 235, 238)); // gris claro para ver el borde blanco
                    g.ScaleTransform(pxmm, pxmm);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    float gap = 6, m = 10;
                    for (float y = m; y + altoMm <= 279.4f - m; y += altoMm + gap)
                        for (float x = m; x + anchoMm <= 215.9f - m; x += anchoMm + gap)
                            g.DrawImage(conBorde, x, y, anchoMm, altoMm);
                    Pdf pdf = new Pdf();
                    int img = pdf.Imagen(hoja);
                    pdf.Pagina(215.9f, 279.4f, "q " + N(215.9f * PT) + " 0 0 " + N(279.4f * PT) + " 0 0 cm /Im0 Do Q\n", new Dictionary<string, int> { { "Im0", img } });
                    File.WriteAllBytes(ruta, pdf.Generar());
                }
            }
        }

        // ================== PDF casa: varias cajas por hoja + copias ==================
        public static void PdfCasa(IList<Diseno> disenos, Papel papel, bool lineas, string ruta, Action<string> estado, bool acomodar, int copias)
        {
            Pdf pdf = new Pdf();
            float m = 7f, gap = 5f;
            float aw = papel.W - 2 * m, ah = papel.H - 2 * m - 4;
            List<Diseno> items = new List<Diseno>();
            foreach (Diseno d in disenos) for (int i = 0; i < Math.Max(1, copias); i++) items.Add(d);
            Dictionary<Diseno, int> imgs = new Dictionary<Diseno, int>();
            Dictionary<Diseno, Troquel> tqs = new Dictionary<Diseno, Troquel>();
            int hechas = 0;
            Func<Diseno, int> imagen = d =>
            {
                int id;
                if (imgs.TryGetValue(d, out id)) return id;
                hechas++;
                if (estado != null) estado(string.Format("Generando caja {0} de {1}...", hechas, disenos.Count));
                Troquel t = tqs[d];
                RectangleF c = new RectangleF(-d.SangradoMm, -d.SangradoMm, t.AnchoTotal + 2 * d.SangradoMm, t.AltoTotal + 2 * d.SangradoMm);
                using (Bitmap bmp = Renderizador.Plano(d, DpiSeguro(c, 300) / 25.4f, false, false)) id = pdf.Imagen(bmp);
                imgs[d] = id;
                return id;
            };
            foreach (Diseno d in items) if (!tqs.ContainsKey(d)) tqs[d] = new Troquel(d);
            Func<Diseno, SizeF> tam = d => new SizeF(tqs[d].AnchoTotal + 2 * d.SangradoMm, tqs[d].AltoTotal + 2 * d.SangradoMm);
            List<Diseno> chicas = acomodar ? items.Where(d => tam(d).Width <= aw && tam(d).Height <= ah).ToList() : new List<Diseno>();
            List<Diseno> grandes = items.Where(d => !chicas.Contains(d)).ToList();

            // acomodo por filas (shelf packing)
            StringBuilder sb = null; Dictionary<string, int> xo = null;
            float x = 0, y = 0, fila = 0; int pag = 0;
            Action cerrar = () =>
            {
                if (sb == null) return;
                sb.Append("BT /F1 7 Tf 0.4 g " + N(m * PT) + " " + N(m * PT * 0.35f) + " Td " + Texto("Pagina " + (++pag) + " - imprimir al 100% (tamano real)") + " Tj ET\n");
                pdf.Pagina(papel.W, papel.H, sb.ToString(), xo);
                sb = null;
            };
            foreach (Diseno d in chicas.OrderByDescending(z => tam(z).Height))
            {
                SizeF s = tam(d);
                if (sb == null) { sb = new StringBuilder(); xo = new Dictionary<string, int>(); x = 0; y = 0; fila = 0; }
                if (x + s.Width > aw) { x = 0; y += fila + gap; fila = 0; }
                if (y + s.Height > ah) { cerrar(); sb = new StringBuilder(); xo = new Dictionary<string, int>(); x = 0; y = 0; fila = 0; }
                int id = imagen(d);
                string nom = "I" + id;
                xo[nom] = id;
                Troquel t = tqs[d];
                float ox = m + x + d.SangradoMm, oy = m + y + d.SangradoMm;
                Func<PointF, PointF> mapa = p => new PointF((ox + p.X) * PT, (papel.H - (oy + p.Y)) * PT);
                PointF tl = mapa(new PointF(-d.SangradoMm, -d.SangradoMm));
                sb.Append("q " + N(s.Width * PT) + " 0 0 " + N(s.Height * PT) + " " + N(tl.X) + " " + N(tl.Y - s.Height * PT) + " cm /" + nom + " Do Q\n");
                LineasPdf(sb, t, mapa, "0 0 0", EsOscuro(d.Estilo.CFondo) ? "0.88 0.90 0.96" : "0.35 0.35 0.35", 0.7f);
                x += s.Width + gap; fila = Math.Max(fila, s.Height);
            }
            cerrar();
            foreach (Diseno d in grandes)
            {
                Diseno dd = ParaDosPartes(d, papel.W, papel.H);
                Troquel tq = dd == d ? tqs[d] : new Troquel(dd);
                List<Parte> partes = PorPartes ? Partes(dd, tq, papel.W, papel.H, MargenCasa) : null;
                if (partes != null) { if (estado != null) estado("Preparando partes de " + Limpio(d.Nombre) + "..."); AgregarPartes(pdf, dd, tq, papel, lineas, partes); }
                else AgregarMosaico(pdf, d, imagen(d), tqs[d], papel, lineas);
            }
            foreach (Diseno d in items) AgregarExtras(pdf, d, papel, lineas);
            File.WriteAllBytes(ruta, pdf.Generar());
        }

        // ================== Imprimir por partes (cortando solo por los dobleces) ==================
        public static bool PorPartes = true;
        public const float MargenCasa = 5f, AnchoPestana = 10f;

        public class Parte
        {
            public float Xs, Xe, Ys, Ye;      // región del troquel (mm), incluye sangrado en bordes exteriores
            public float Corte;               // x del doblez donde empieza esta parte (si no es la primera)
            public float Doblez;              // x del doblez donde termina (si lleva pestaña)
            public bool Pestana, Girada;
            public bool CorteSup, CorteInf;   // el cuerpo fue separado por el doblez horizontal B0 / B1
            public bool PestanaSup, PestanaInf; // lleva pestaña en B1 (arriba) o B0 (abajo)
            public float XMat0, XMat1;        // ancho útil del material en el doblez horizontal
            public int Indice, Total;
            public float B0, B1;              // alto del cuerpo (para la pestaña)
            public float AnchoLocal { get { return Xe - Xs + (Pestana ? AnchoPestana : 0); } }
            public float AltoLocal { get { return Ye - Ys + (PestanaSup ? AnchoPestana : 0) + (PestanaInf ? AnchoPestana : 0); } }
            public PointF[] Pestanita() { return new[] { new PointF(Xe, B0 + 2), new PointF(Xe + AnchoPestana, B0 + 10), new PointF(Xe + AnchoPestana, B1 - 10), new PointF(Xe, B1 - 2) }; }
            public PointF[] PestanitaInf() { float x0 = XMat0, x1 = XMat1; return new[] { new PointF(x0 + 2, B0), new PointF(x0 + 10, B0 + AnchoPestana), new PointF(x1 - 10, B0 + AnchoPestana), new PointF(x1 - 2, B0) }; }
            public PointF[] PestanitaSup() { float x0 = XMat0, x1 = XMat1; return new[] { new PointF(x0 + 2, B1), new PointF(x0 + 10, B1 - AnchoPestana), new PointF(x1 - 10, B1 - AnchoPestana), new PointF(x1 - 2, B1) }; }
            /// troquel (mm) -> página (mm)
            public PointF EnPagina(PointF p, float pw, float ph, float m)
            {
                float u = p.X - Xs, v = p.Y - Ys + (PestanaSup ? AnchoPestana : 0);
                float cw = Girada ? AltoLocal : AnchoLocal, ch = Girada ? AnchoLocal : AltoLocal;
                float ox = m + (pw - 2 * m - cw) / 2, oy = m + (ph - 2 * m - 4 - ch) / 2;
                return Girada ? new PointF(ox + (AltoLocal - v), oy + u) : new PointF(ox + u, oy + v);
            }
        }

        /// Divide la caja en el menor número de partes que caben en el papel, cortando solo por dobleces (verticales y, si hace falta, horizontales)
        public static List<Parte> Partes(Diseno d, Troquel t, float pw, float ph, float m)
        {
            float bl = d.SangradoMm, aw = pw - 2 * m, ah = ph - 2 * m - 4;
            float[] xb; float[] arriba, abajo;
            if (t.Blister) { xb = new[] { 0f, t.W, 2 * t.W }; arriba = new[] { 0f, 0f }; abajo = new[] { t.H, t.H }; }
            else
            {
                xb = new[] { t.a0, t.a1, t.a2, t.a3, t.a4, t.a5 };
                bool simple = d.GuardapolvoSimple;
                arriba = new[] { simple ? t.b0 : t.b0 - t.DF, t.TapaEnFrente ? t.b0 - t.D - t.T : t.b0, simple ? t.b0 : t.b0 - t.DF, t.HT > 0 ? t.b0 - t.HT : t.b0 - t.D - t.T, t.b0 };
                abajo = t.FondoAparte ? new[] { t.b1, t.b1, t.b1, t.b1, t.b1 }
                    : new[] { t.b1 + t.DF, t.b1 + t.D + t.T, simple ? t.b1 : t.b1 + t.DF, t.b1, t.b1 };
            }
            int cols = xb.Length - 1;
            List<Parte> res = new List<Parte>();
            int ini = 0;
            Func<Parte, bool> cabe = p =>
            {
                bool normal = p.AnchoLocal <= aw && p.AltoLocal <= ah, girada = p.AltoLocal <= aw && p.AnchoLocal <= ah;
                if (!normal && !girada) return false;
                p.Girada = !normal;
                return true;
            };
            while (ini < cols)
            {
                int mejor = -1; Parte mp = null;
                for (int fin = ini + 1; fin <= cols; fin++)
                {
                    Parte p = new Parte
                    {
                        Xs = xb[ini] - (ini == 0 ? bl : 0), Xe = xb[fin] + (fin == cols ? bl : 0),
                        Ys = Enumerable.Range(ini, fin - ini).Min(c => arriba[c]) - bl, Ye = Enumerable.Range(ini, fin - ini).Max(c => abajo[c]) + bl,
                        Pestana = fin < cols, Corte = xb[ini], Doblez = xb[fin], B0 = t.b0, B1 = t.b1
                    };
                    if (!cabe(p)) break;
                    mejor = fin; mp = p;
                }
                if (mp != null) { res.Add(mp); ini = mejor; continue; }
                // si la columna individual no cabe por altura (tapa arriba o fondo abajo), cortar por el doblez horizontal B0 / B1
                if (t.Blister) return null;
                int finC = ini + 1;
                // si el cuerpo de ini tiene que separarse de su tapa/fondo, intentar incluir columnas contiguas sin tapa/fondo (p. ej. la solapa de pegado)
                float xs = xb[ini] - (ini == 0 ? bl : 0);
                float yTop = arriba[ini] - bl, yBot = abajo[ini] + bl;
                bool hayArriba = yTop < t.b0 - bl - 0.5f, hayAbajo = yBot > t.b1 + bl + 0.5f;
                int mejorC = finC; Parte cuerpo = null;
                for (int fc = ini + 1; fc <= cols; fc++)
                {
                    if (fc > ini + 1 && (arriba[fc - 1] < t.b0 - 0.5f || abajo[fc - 1] > t.b1 + 0.5f)) break;
                    Parte cand = new Parte
                    {
                        Xs = xs, Xe = xb[fc] + (fc == cols ? bl : 0),
                        Ys = hayArriba ? t.b0 : yTop, Ye = hayAbajo ? t.b1 : yBot,
                        CorteSup = hayArriba, CorteInf = hayAbajo, XMat0 = xb[ini], XMat1 = xb[ini + 1],
                        Pestana = fc < cols, Corte = xb[ini], Doblez = xb[fc], B0 = t.b0, B1 = t.b1
                    };
                    if (!cabe(cand)) break;
                    mejorC = fc; cuerpo = cand;
                }
                if (cuerpo == null) return null;
                float xeTapa = xb[ini + 1] + (ini + 1 == cols ? bl : 0);
                if (hayArriba)
                {
                    Parte sup = new Parte
                    {
                        Xs = xs, Xe = xeTapa, Ys = yTop, Ye = t.b0,
                        PestanaInf = true, XMat0 = xb[ini], XMat1 = xb[ini + 1],
                        Corte = xb[ini], Doblez = xb[ini + 1], B0 = t.b0, B1 = t.b1
                    };
                    if (!cabe(sup)) return null;
                    res.Add(sup);
                }
                res.Add(cuerpo);
                if (hayAbajo)
                {
                    Parte inf = new Parte
                    {
                        Xs = xs, Xe = xeTapa, Ys = t.b1, Ye = yBot,
                        PestanaSup = true, XMat0 = xb[ini], XMat1 = xb[ini + 1],
                        Corte = xb[ini], Doblez = xb[ini + 1], B0 = t.b0, B1 = t.b1
                    };
                    if (!cabe(inf)) return null;
                    res.Add(inf);
                }
                ini = mejorC;
            }
            for (int i = 0; i < res.Count; i++) { res[i].Indice = i + 1; res[i].Total = res.Count; }
            return res;
        }

        /// Si la caja sale en más de 2 partes, prueba quitando un guardapolvo de cada tapa (el que hace crecer
        /// cada mitad): así una caja para figura de 120 mm sale en 2 mitades hasta en carta. Devuelve el diseño a usar.
        public static Diseno ParaDosPartes(Diseno d, float pw, float ph)
        {
            if (!PorPartes || d.Producto == Producto.Blister || d.GuardapolvoSimple) return d;
            List<Parte> ps = Partes(d, new Troquel(d), pw, ph, MargenCasa);
            if (ps != null && ps.Count <= 2) return d;
            Diseno c = d.Clonar();
            c.GuardapolvoSimple = true;
            List<Parte> p2 = Partes(c, new Troquel(c), pw, ph, MargenCasa);
            return p2 != null && p2.Count <= 2 ? c : d;
        }

        /// Texto con la medida máxima que cabe en 2 mitades en ese papel (para avisar)
        public static string MedidaMaxDosMitades(Diseno d, Papel papel)
        {
            Troquel t = new Troquel(d);
            float bl = d.SangradoMm, aw = papel.W - 2 * MargenCasa, ah = papel.H - 2 * MargenCasa - 4;
            float anchoMasFondo = aw - bl - Math.Max(AnchoPestana, t.G), altoMasFondo = ah - 2 * bl - t.T;
            return string.Format("En {0} cabe en 2 mitades si: ancho + fondo de la caja no pasa de {1:0} mm (la tuya: {2:0} mm) y alto + fondo no pasa de {3:0} mm (la tuya: {4:0} mm).",
                papel.Nombre, anchoMasFondo, d.AnchoMm + d.FondoMm, altoMasFondo, d.AltoMm + d.FondoMm);
        }

        /// Cuántas partes saldrían en casa (1 = cabe entera, 0 = mosaico)
        public static int CuantasPartes(Diseno d, Papel papel)
        {
            Troquel t = new Troquel(d);
            float w = t.AnchoTotal + 2 * d.SangradoMm, h = t.AltoTotal + 2 * d.SangradoMm;
            float aw = papel.W - 2 * MargenCasa, ah = papel.H - 2 * MargenCasa - 4;
            if ((w <= aw && h <= ah) || (h <= aw && w <= ah)) return 1;
            Diseno dd = ParaDosPartes(d, papel.W, papel.H);
            List<Parte> ps = Partes(dd, new Troquel(dd), papel.W, papel.H, MargenCasa);
            return ps == null ? 0 : ps.Count;
        }

        // ================== Piezas extra: fondo aparte y base que sujeta al muñeco ==================
        public class PiezaExtra
        {
            public string Nota;
            public float W, H;
            public PointF[] Contorno;
            public List<PointF[]> Dobleces = new List<PointF[]>(), Huecos = new List<PointF[]>();
            public RectangleF Arte;   // dónde va el dibujo del fondo (vacío = solo color)
            public RectangleF Pared;  // zona de la pared interna de la base (escenario)
            public List<KeyValuePair<PointF, string>> Textos = new List<KeyValuePair<PointF, string>>();
        }

        public static List<PiezaExtra> PiezasExtra(Diseno d)
        {
            List<PiezaExtra> res = new List<PiezaExtra>();
            if (d.Producto == Producto.Blister) return res;
            Troquel t = new Troquel(d);
            if (t.FondoAparte)
            {
                // fondo un poco más chico que la caja (grosor del papel) con 4 pestañas que van por dentro
                float fw = d.AnchoMm - 1, fd = d.FondoMm - 1, s = Math.Max(7f, Math.Min(8f, Math.Min(fw, fd) * 0.16f)), c = Math.Min(s, Math.Min(fw, fd) * 0.3f);
                PiezaExtra f = new PiezaExtra
                {
                    W = fw + 2 * s, H = fd + 2 * s, Arte = new RectangleF(s, s, fw, fd),
                    Nota = "FONDO: dobla las 4 pestanas hacia el lado blanco, mete el fondo por abajo de la caja (FRENTE hacia la ventana) y pega las pestanas por dentro."
                };
                f.Contorno = new[] {
                    new PointF(s, s), new PointF(s + c, 0), new PointF(s + fw - c, 0), new PointF(s + fw, s),
                    new PointF(2 * s + fw, s + c), new PointF(2 * s + fw, s + fd - c), new PointF(s + fw, s + fd),
                    new PointF(s + fw - c, 2 * s + fd), new PointF(s + c, 2 * s + fd), new PointF(s, s + fd),
                    new PointF(0, s + fd - c), new PointF(0, s + c), new PointF(s, s) };
                f.Dobleces.Add(new[] { new PointF(s, s), new PointF(s + fw, s) });
                f.Dobleces.Add(new[] { new PointF(s + fw, s), new PointF(s + fw, s + fd) });
                f.Dobleces.Add(new[] { new PointF(s + fw, s + fd), new PointF(s, s + fd) });
                f.Dobleces.Add(new[] { new PointF(s, s + fd), new PointF(s, s) });
                f.Textos.Add(new KeyValuePair<PointF, string>(new PointF(s + fw / 2, s / 2), "FRENTE"));
                res.Add(f);
            }
            if (d.BaseSujetadora)
            {
                // perfil de escalón: pared trasera, piso, frente del escalón, techo con hueco y pestaña que se pega a la pared
                float w = d.AnchoMm - 6, p = d.FondoMm - 2, hb = Math.Max(30f, d.AltoMm * 0.45f), r = 12f, pe = 10f;
                float diaW = d.BaseMunecoMm > 0 ? d.BaseMunecoMm + 1 : Math.Min(w, p) * (d.BaseForma == FormaHuecoBase.Circulo ? 0.62f : 0.68f);
                diaW = Math.Max(10f, Math.Min(diaW, w - 8));
                float diaH = d.BaseForma == FormaHuecoBase.Circulo ? diaW
                    : (d.BaseLargoMm > 0 ? d.BaseLargoMm + 1 : diaW * 0.72f);
                diaH = Math.Max(10f, Math.Min(diaH, p - 8));
                float y1 = hb, y2 = y1 + p, y3 = y2 + r, y4 = y3 + p, y5 = y4 + pe;
                PiezaExtra b = new PiezaExtra
                {
                    W = w, H = y5, Pared = new RectangleF(0, 0, w, y1),
                    Nota = "BASE: dobla en escalon (pared, piso, escalon, tapa con hueco) y pega la pestana contra la pared. Va al fondo de la caja; el muneco se encaja en el hueco."
                };
                b.Contorno = new[] { new PointF(0, 0), new PointF(w, 0), new PointF(w, y4), new PointF(w - 4, y5), new PointF(4, y5), new PointF(0, y4), new PointF(0, 0) };
                foreach (float y in new[] { y1, y2, y3, y4 }) b.Dobleces.Add(new[] { new PointF(0, y), new PointF(w, y) });
                float cx = w / 2, cy = y3 + p / 2;
                if (d.BaseForma == FormaHuecoBase.Rectangulo)
                    b.Huecos.Add(Troquel.FormaPts(RectangleF.FromLTRB(cx - diaW / 2, cy - diaH / 2, cx + diaW / 2, cy + diaH / 2), FormaVentana.Redondeada));
                else
                {
                    List<PointF> circ = new List<PointF>();
                    for (int i = 0; i <= 48; i++) circ.Add(new PointF(cx + (float)Math.Cos(i * Math.PI / 24) * diaW / 2, cy + (float)Math.Sin(i * Math.PI / 24) * diaH / 2));
                    b.Huecos.Add(circ.ToArray());
                }
                b.Textos.Add(new KeyValuePair<PointF, string>(new PointF(w / 2, y1 / 2), "PARED (contra la trasera)"));
                b.Textos.Add(new KeyValuePair<PointF, string>(new PointF(w / 2, y1 + p / 2), "PISO"));
                b.Textos.Add(new KeyValuePair<PointF, string>(new PointF(w / 2, y2 + r / 2), "ESCALON"));
                b.Textos.Add(new KeyValuePair<PointF, string>(new PointF(w / 2, y4 + pe / 2), "PEGAR"));
                res.Add(b);
            }
            return res;
        }

        /// Dibujo del fondo (sacado del plano con la tapa de abajo puesta), con un margen e alrededor
        static Bitmap ArteFondo(Diseno d, float pxmm, float e)
        {
            Diseno c = d.Clonar(); c.FondoAparte = false; c.GuardapolvoSimple = false;
            Troquel t = new Troquel(c);
            float bl = c.SangradoMm;
            using (Bitmap plano = Renderizador.Plano(c, pxmm, false, false))
            {
                float k = plano.Width / (t.AnchoTotal + 2 * bl);
                RectangleF src = new RectangleF((t.Fondo.X - e + bl) * k, (t.Fondo.Y - e + bl) * k, (t.Fondo.Width + 2 * e) * k, (t.Fondo.Height + 2 * e) * k);
                Bitmap b = new Bitmap(Math.Max(1, (int)src.Width), Math.Max(1, (int)src.Height), PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(b))
                    g.DrawImage(plano, new Rectangle(0, 0, b.Width, b.Height), src, GraphicsUnit.Pixel);
                return b;
            }
        }

        public const float MargenPieza = 1.0f;
        static bool EsOscuro(Color c) { return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) < 115; }

        static Bitmap ImagenPieza(Diseno d, PiezaExtra pz, Bitmap arte, float pxmm, bool lineas, bool conTextos = false)
        {
            float mg = MargenPieza;
            Bitmap b = new Bitmap((int)Math.Ceiling((pz.W + 2 * mg) * pxmm), (int)Math.Ceiling((pz.H + 2 * mg) * pxmm), PixelFormat.Format24bppRgb);
            b.SetResolution(pxmm * 25.4f, pxmm * 25.4f);
            using (Graphics g = Graphics.FromImage(b))
            using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                g.Clear(Color.White);
                g.ScaleTransform(pxmm, pxmm);
                g.TranslateTransform(mg, mg);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                gp.AddPolygon(pz.Contorno);
                using (SolidBrush sb = new SolidBrush(d.Estilo.CFondo)) g.FillPath(sb, gp);
                if (arte != null && !pz.Arte.IsEmpty)
                {
                    g.SetClip(gp);
                    g.DrawImage(arte, RectangleF.Inflate(pz.Arte, 1.5f, 1.5f));
                    g.ResetClip();
                }
                else if (!pz.Pared.IsEmpty && (d.BaseDecorada || d.ImgEscenarioBase != null))
                {
                    g.SetClip(gp);
                    if (d.BaseDecorada) Renderizador.Fondo(g, d, new RectangleF(0, 0, pz.W, pz.H), 19, null);
                    if (d.ImgEscenarioBase != null) Renderizador.Fondo(g, d, pz.Pared, 19, d.ImgEscenarioBase);
                    g.ResetClip();
                }
                foreach (PointF[] h in pz.Huecos) g.FillPolygon(Brushes.White, h);
                if (conTextos)
                {
                    using (Font f = new Font("Segoe UI", 3f, FontStyle.Bold, GraphicsUnit.World))
                    using (SolidBrush fondo = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                    using (SolidBrush tb = new SolidBrush(Color.FromArgb(80, 80, 90)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        foreach (KeyValuePair<PointF, string> tx in pz.Textos)
                        {
                            SizeF sz = g.MeasureString(tx.Value, f);
                            g.FillRectangle(fondo, tx.Key.X - sz.Width / 2 - 1, tx.Key.Y - 2.4f, sz.Width + 2, 4.8f);
                            g.DrawString(tx.Value, f, tb, tx.Key, sf);
                        }
                }
                if (lineas)
                {
                    Color colDoblez = EsOscuro(d.Estilo.CFondo) ? Color.FromArgb(230, 235, 242, 255) : Color.FromArgb(140, 60, 60, 60);
                    using (Pen pc = new Pen(Color.Black, 0.35f))
                    using (Pen pd = new Pen(colDoblez, 0.3f) { DashPattern = new[] { 4f, 3f } })
                    {
                        g.DrawPolygon(pc, pz.Contorno);
                        foreach (PointF[] h in pz.Huecos) g.DrawPolygon(pc, h);
                        foreach (PointF[] l in pz.Dobleces) g.DrawLines(pd, l);
                    }
                }
            }
            return b;
        }

        /// Piezas extra ya dibujadas (para mostrarlas junto al plano en la app)
        public static List<KeyValuePair<PiezaExtra, Bitmap>> ImagenesExtras(Diseno d, float pxmm)
        {
            List<KeyValuePair<PiezaExtra, Bitmap>> res = new List<KeyValuePair<PiezaExtra, Bitmap>>();
            List<PiezaExtra> ps = PiezasExtra(d);
            if (ps.Count == 0) return res;
            using (Bitmap arte = ps.Any(z => !z.Arte.IsEmpty) ? ArteFondo(d, Math.Max(2f, pxmm), 1.5f) : null)
                foreach (PiezaExtra p in ps) res.Add(new KeyValuePair<PiezaExtra, Bitmap>(p, ImagenPieza(d, p, arte, pxmm, true, true)));
            return res;
        }

        public class Colocada { public PiezaExtra P; public float X, Y; public bool Girada; }
        public class PaginaExtras { public List<Colocada> Piezas = new List<Colocada>(); }

        /// Acomoda las piezas extra en hojas del papel (por filas; gira una pieza si así cabe)
        public static List<PaginaExtras> AcomodarExtras(List<PiezaExtra> ps, float pw, float ph)
        {
            float aw = pw - 2 * MargenCasa, ah = ph - 2 * MargenCasa - 12, gap = 4;
            List<PaginaExtras> pags = new List<PaginaExtras>();
            PaginaExtras act = null; float x = 0, y = 0, fila = 0;
            foreach (PiezaExtra p in ps.OrderByDescending(z => Math.Max(z.W, z.H)))
            {
                bool colocada = false;
                for (int intento = 0; intento < 3 && !colocada; intento++)
                {
                    if (intento == 1) { x = 0; y += fila + gap; fila = 0; }
                    if (intento == 2) { act = null; }
                    if (act == null) { act = new PaginaExtras(); pags.Add(act); x = 0; y = 0; fila = 0; }
                    foreach (bool gir in new[] { false, true })
                    {
                        float w = gir ? p.H : p.W, h = gir ? p.W : p.H;
                        bool ultima = intento == 2 && gir;   // no cabe ni sola: va igual
                        if ((x + w <= aw && y + h <= ah) || ultima)
                        {
                            act.Piezas.Add(new Colocada { P = p, X = MargenCasa + x, Y = MargenCasa + y, Girada = gir && !(ultima && p.W <= aw) });
                            x += w + gap; fila = Math.Max(fila, h); colocada = true;
                            break;
                        }
                    }
                }
            }
            return pags;
        }

        static void AgregarExtras(Pdf pdf, Diseno d, Papel papel, bool lineas)
        {
            List<PiezaExtra> ps = PiezasExtra(d);
            if (ps.Count == 0) return;
            float pxmm = 300 / 25.4f;
            using (Bitmap arte = ps.Any(z => !z.Arte.IsEmpty) ? ArteFondo(d, pxmm, 1.5f) : null)
                foreach (PaginaExtras pg in AcomodarExtras(ps, papel.W, papel.H))
                {
                    StringBuilder sb = new StringBuilder();
                    Dictionary<string, int> xo = new Dictionary<string, int>();
                    int n = 0;
                    foreach (Colocada c in pg.Piezas)
                    {
                        int id;
                        using (Bitmap b = ImagenPieza(d, c.P, arte, pxmm, true, false))
                        {
                            if (c.Girada) b.RotateFlip(RotateFlipType.Rotate90FlipNone);
                            id = pdf.Imagen(b);
                        }
                        string nom = "Ex" + (n++);
                        xo[nom] = id;
                        float mg = MargenPieza;
                        float w = (c.Girada ? c.P.H : c.P.W) + 2 * mg, h = (c.Girada ? c.P.W : c.P.H) + 2 * mg;
                        sb.Append("q " + N(w * PT) + " 0 0 " + N(h * PT) + " " + N((c.X - mg) * PT) + " " + N((papel.H - (c.Y - mg) - h) * PT) + " cm /" + nom + " Do Q\n");
                    }
                    sb.Append("BT /F1 7 Tf 0.3 g " + N(MargenCasa * PT) + " " + N((MargenCasa * 0.45f) * PT) + " Td " + Texto(Limpio(d.Nombre) + " - Piezas extra (imprime al 100%)") + " Tj ET\n");
                    ReglaPdf(sb, papel.W, MargenCasa);
                    pdf.Pagina(papel.W, papel.H, sb.ToString(), xo);
                }
        }

        static void DibujarExtras(Graphics g, Diseno d, PaginaExtras pg, float pw, float ph, bool lineas)
        {
            float pxmm = 200 / 25.4f, mg = MargenPieza;
            using (Bitmap arte = pg.Piezas.Any(z => !z.P.Arte.IsEmpty) ? ArteFondo(d, pxmm, 1.5f) : null)
                foreach (Colocada c in pg.Piezas)
                    using (Bitmap b = ImagenPieza(d, c.P, arte, pxmm, true, false))
                    {
                        if (c.Girada) b.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(b, new RectangleF(c.X - mg, c.Y - mg, b.Width / pxmm, b.Height / pxmm));
                    }
            ReglaGdi(g, pw, ph, MargenCasa);
        }

        /// Hojas tal cual saldrán de la impresora de casa (para verlas en la app antes de imprimir).
        /// Devuelve las hojas con su título; si la caja no sale por partes, devuelve las hojas del mosaico.
        public static List<KeyValuePair<string, Bitmap>> VistaHojas(Diseno d, Papel papel, bool lineas, float pxmm)
        {
            List<KeyValuePair<string, Bitmap>> res = new List<KeyValuePair<string, Bitmap>>();
            Func<Bitmap> nueva = () =>
            {
                Bitmap b = new Bitmap((int)(papel.W * pxmm), (int)(papel.H * pxmm), PixelFormat.Format24bppRgb);
                b.SetResolution(pxmm * 25.4f, pxmm * 25.4f);
                return b;
            };
            Diseno dd = ParaDosPartes(d, papel.W, papel.H);
            Troquel t = new Troquel(dd);
            List<Parte> partes = PorPartes ? Partes(dd, t, papel.W, papel.H, MargenCasa) : null;
            if (partes != null)
                using (Bitmap plano = Renderizador.Plano(dd, 8f, false, false))
                    foreach (Parte p in partes)
                    {
                        Bitmap b = nueva();
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.Clear(Color.White); g.PageUnit = GraphicsUnit.Millimeter;
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            DibujarParte(g, plano, dd, t, p, papel.W, papel.H, lineas);
                        }
                        res.Add(new KeyValuePair<string, Bitmap>(partes.Count == 2 ? "Mitad " + p.Indice + " de 2" : "Parte " + p.Indice + " de " + p.Total, b));
                    }
            else
            {
                Troquel tt = new Troquel(d);
                RectangleF cont = new RectangleF(-d.SangradoMm, -d.SangradoMm, tt.AnchoTotal + 2 * d.SangradoMm, tt.AltoTotal + 2 * d.SangradoMm);
                List<Hoja> hojas = Dividir(cont, papel.W, papel.H, 7f, false);
                using (Bitmap plano = Renderizador.Plano(d, 8f, false, false))
                    for (int i = 0; i < hojas.Count; i++)
                    {
                        Hoja hh = hojas[i];
                        Bitmap b = nueva();
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.Clear(Color.White); g.PageUnit = GraphicsUnit.Millimeter;
                            g.TranslateTransform(hh.Margen - hh.Region.X, hh.Margen - hh.Region.Y);
                            g.SetClip(hh.Region);
                            g.DrawImage(plano, cont);
                            if (lineas) Renderizador.Lineas(g, tt, 0.2f);
                        }
                        res.Add(new KeyValuePair<string, Bitmap>("Hoja " + (i + 1) + " de " + hojas.Count + " (mosaico)", b));
                    }
            }
            List<PaginaExtras> ex = AcomodarExtras(PiezasExtra(d), papel.W, papel.H);
            for (int i = 0; i < ex.Count; i++)
            {
                Bitmap b = nueva();
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.White); g.PageUnit = GraphicsUnit.Millimeter;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    DibujarExtras(g, d, ex[i], papel.W, papel.H, lineas);
                }
                res.Add(new KeyValuePair<string, Bitmap>(ex.Count == 1 ? "Fondo y base" : "Piezas extra " + (i + 1), b));
            }
            return res;
        }

        /// Primer papel de la lista en el que la caja sale en 2 partes o menos (para recomendarlo)
        public static string PapelParaDosPartes(Diseno d)
        {
            foreach (Papel p in Papel.Lista)
            {
                Diseno dd = ParaDosPartes(d, p.W, p.H);
                List<Parte> ps = Partes(dd, new Troquel(dd), p.W, p.H, MargenCasa);
                if (ps != null && ps.Count <= 2) return p.Nombre;
            }
            return null;
        }

        /// Imagen de UNA parte: solo su material (+ sangrado exterior) y la pestaña gris. Nada de las otras partes.
        static Bitmap ImagenParte(Diseno d, Troquel t, Bitmap plano, Parte p, float pxmm, bool conEtiquetas = false)
        {
            float bl = d.SangradoMm;
            float x0Base = t.Blister ? 0f : t.a0;
            bool corteIzq = p.Corte > x0Base + 0.05f;
            float loX = corteIzq ? p.Corte : p.Xs - 50, hiX = p.Pestana ? p.Doblez : p.Xe + 50;
            float loY = p.CorteSup ? p.B0 : (p.PestanaSup ? p.B1 : p.Ys - 50);
            float hiY = p.CorteInf ? p.B1 : (p.PestanaInf ? p.B0 : p.Ye + 50);

            Bitmap b = new Bitmap(Math.Max(1, (int)(p.AnchoLocal * pxmm)), Math.Max(1, (int)(p.AltoLocal * pxmm)), PixelFormat.Format24bppRgb);
            b.SetResolution(pxmm * 25.4f, pxmm * 25.4f);
            using (Graphics g = Graphics.FromImage(b))
            using (System.Drawing.Drawing2D.GraphicsPath contorno = new System.Drawing.Drawing2D.GraphicsPath())
            {
                g.Clear(Color.White);
                g.ScaleTransform(pxmm, pxmm);
                g.TranslateTransform(-p.Xs, -p.Ys + (p.PestanaSup ? AnchoPestana : 0));
                contorno.AddPolygon(t.Contorno);
                using (Region propio = new Region(contorno))
                {
                    propio.Intersect(RectangleF.FromLTRB(loX, loY, hiX, hiY));
                    using (Region zona = propio.Clone())
                    {
                        if (bl > 0)
                            for (int i = 0; i < 16; i++)
                                using (Region c = propio.Clone())
                                {
                                    double a = i * Math.PI / 8;
                                    c.Translate((float)Math.Cos(a) * bl, (float)Math.Sin(a) * bl);
                                    zona.Union(c);
                                }
                        zona.Intersect(RectangleF.FromLTRB(
                            corteIzq ? p.Corte : p.Xs,
                            p.CorteSup ? p.B0 : (p.PestanaSup ? p.B1 : p.Ys),
                            p.Pestana ? p.Doblez : p.Xe,
                            p.CorteInf ? p.B1 : (p.PestanaInf ? p.B0 : p.Ye)));
                        if (p.Pestana)
                            using (System.Drawing.Drawing2D.GraphicsPath tab = new System.Drawing.Drawing2D.GraphicsPath())
                            { tab.AddPolygon(p.Pestanita()); zona.Union(tab); }
                        if (p.PestanaInf)
                            using (System.Drawing.Drawing2D.GraphicsPath tab = new System.Drawing.Drawing2D.GraphicsPath())
                            { tab.AddPolygon(p.PestanitaInf()); zona.Union(tab); }
                        if (p.PestanaSup)
                            using (System.Drawing.Drawing2D.GraphicsPath tab = new System.Drawing.Drawing2D.GraphicsPath())
                            { tab.AddPolygon(p.PestanitaSup()); zona.Union(tab); }
                        g.SetClip(zona, System.Drawing.Drawing2D.CombineMode.Replace);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.DrawImage(plano, new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl));
                        g.ResetClip();
                    }
                }
                if (conEtiquetas)
                {
                    Action<float, float, float> etiquetaPegar = (cx, cy, rot) =>
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        GraphicsState st = g.Save();
                        g.TranslateTransform(cx, cy);
                        if (rot != 0) g.RotateTransform(rot);
                        using (Font f = new Font("Segoe UI", 2.6f, FontStyle.Bold, GraphicsUnit.World))
                        using (SolidBrush fondo = new SolidBrush(Color.FromArgb(225, 255, 255, 255)))
                        using (SolidBrush tb = new SolidBrush(Color.FromArgb(90, 90, 100)))
                        using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        {
                            string txt = "PEGAR AQUÍ";
                            SizeF sz = g.MeasureString(txt, f);
                            g.FillRectangle(fondo, -sz.Width / 2 - 1.5f, -2.6f, sz.Width + 3, 5.2f);
                            g.DrawString(txt, f, tb, 0, 0, sf);
                        }
                        g.Restore(st);
                    };
                    if (p.Pestana) etiquetaPegar(p.Doblez + AnchoPestana / 2, (p.B0 + p.B1) / 2, 90);
                    if (p.PestanaInf) etiquetaPegar((p.XMat0 + p.XMat1) / 2, p.B0 + AnchoPestana / 2, 0);
                    if (p.PestanaSup) etiquetaPegar((p.XMat0 + p.XMat1) / 2, p.B1 - AnchoPestana / 2, 0);
                }
            }
            return b;
        }

        /// Líneas (corte o doblez) que pertenecen solo a esta parte
        static List<PointF[]> LineasParte(Troquel t, Parte p, List<PointF[]> fuente, bool dobleces, Region material)
        {
            const float eps = 0.05f;
            float x0Base = t.Blister ? 0f : t.a0;
            float lo = p.Corte > x0Base + eps ? p.Corte : float.MinValue;
            float hi = p.Pestana ? p.Doblez : float.MaxValue;
            float loY = p.CorteSup ? p.B0 : (p.PestanaSup ? p.B1 : float.MinValue);
            float hiY = p.CorteInf ? p.B1 : (p.PestanaInf ? p.B0 : float.MaxValue);
            List<PointF[]> res = new List<PointF[]>();
            foreach (PointF[] linea in fuente)
                for (int i = 1; i < linea.Length; i++)
                {
                    PointF a = linea[i - 1], b = linea[i];
                    bool vertical = Math.Abs(a.X - b.X) < eps;
                    bool horizontal = Math.Abs(a.Y - b.Y) < eps;
                    if (vertical)
                    {
                        float x = a.X;
                        if (x < lo - eps || x > hi + eps) continue;
                        float y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
                        if (y1 <= loY + eps || y0 >= hiY - eps) continue;
                        PointF pa = a, pb = b;
                        if (pa.Y < loY) pa.Y = loY; if (pa.Y > hiY) pa.Y = hiY;
                        if (pb.Y < loY) pb.Y = loY; if (pb.Y > hiY) pb.Y = hiY;
                        float my = (pa.Y + pb.Y) / 2;
                        if (Math.Abs(x - lo) < eps) { if (dobleces || !material.IsVisible(x + 0.6f, my)) continue; }
                        if (Math.Abs(x - hi) < eps) { if (dobleces) continue; if (!material.IsVisible(x - 0.6f, my)) continue; }
                        res.Add(new[] { pa, pb });
                        continue;
                    }
                    if (horizontal)
                    {
                        float y = a.Y;
                        if (y < loY - eps || y > hiY + eps) continue;
                        float x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X);
                        if (x1 <= lo + eps || x0 >= hi - eps) continue;
                        PointF pa = a, pb = b;
                        if (pa.X < lo) pa.X = lo; if (pa.X > hi) pa.X = hi;
                        if (pb.X < lo) pb.X = lo; if (pb.X > hi) pb.X = hi;
                        float mx = (pa.X + pb.X) / 2;
                        if (Math.Abs(y - loY) < eps) { if (dobleces || !material.IsVisible(mx, y + 0.6f)) continue; }
                        if (Math.Abs(y - hiY) < eps) { if (dobleces || !material.IsVisible(mx, y - 0.6f)) continue; }
                        res.Add(new[] { pa, pb });
                        continue;
                    }
                    float rx0 = Math.Min(a.X, b.X), rx1 = Math.Max(a.X, b.X);
                    float ry0 = Math.Min(a.Y, b.Y), ry1 = Math.Max(a.Y, b.Y);
                    if (rx1 <= lo + eps || rx0 >= hi - eps || ry1 <= loY + eps || ry0 >= hiY - eps) continue;
                    Func<float, PointF> enX = x => new PointF(x, a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X));
                    PointF q1 = a, q2 = b;
                    if (q1.X < lo) q1 = enX(lo); if (q1.X > hi) q1 = enX(hi);
                    if (q2.X < lo) q2 = enX(lo); if (q2.X > hi) q2 = enX(hi);
                    res.Add(new[] { q1, q2 });
                }
            return res;
        }

        static void LineasDeParte(Troquel t, Parte p, out List<PointF[]> cortes, out List<PointF[]> dobleces)
        {
            using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                gp.AddPolygon(t.Contorno);
                using (Region material = new Region(gp))
                {
                    cortes = LineasParte(t, p, t.Cortes, false, material);
                    dobleces = LineasParte(t, p, t.Dobleces, true, material);
                }
            }
            float x0Base = t.Blister ? 0f : t.a0;
            float yBot = p.CorteInf ? p.B1 : p.B1, yTop = p.CorteSup ? p.B0 : p.B0;
            if (!p.PestanaInf && !p.PestanaSup && p.Corte > x0Base + 0.05f) cortes.Add(new[] { new PointF(p.Corte, p.B0), new PointF(p.Corte, p.B1) });
            if (p.Pestana)
            {
                cortes.Add(p.Pestanita());
                dobleces.Add(new[] { new PointF(p.Doblez, p.B0), new PointF(p.Doblez, p.B1) });
            }
            if (p.CorteSup) cortes.Add(new[] { new PointF(p.XMat0, p.B0), new PointF(p.XMat1, p.B0) });
            if (p.CorteInf) cortes.Add(new[] { new PointF(p.XMat0, p.B1), new PointF(p.XMat1, p.B1) });
            if (p.PestanaInf)
            {
                cortes.Add(p.PestanitaInf());
                dobleces.Add(new[] { new PointF(p.XMat0, p.B0), new PointF(p.XMat1, p.B0) });
            }
            if (p.PestanaSup)
            {
                cortes.Add(p.PestanitaSup());
                dobleces.Add(new[] { new PointF(p.XMat0, p.B1), new PointF(p.XMat1, p.B1) });
            }
        }

        static void ReglaPdf(StringBuilder sb, float pw, float m)
        {
            float x1 = pw - m, x0 = x1 - 50f, y = m * 0.48f;
            sb.Append("q 0.5 w 0.35 0.35 0.35 RG ");
            sb.Append(N(x0 * PT) + " " + N(y * PT) + " m " + N(x1 * PT) + " " + N(y * PT) + " l ");
            for (int i = 0; i <= 5; i++)
            {
                float xx = (x0 + i * 10f) * PT, th = (i == 0 || i == 5 ? 1.8f : 1.0f) * PT;
                sb.Append(N(xx) + " " + N(y * PT) + " m " + N(xx) + " " + N(y * PT + th) + " l ");
            }
            sb.Append("S Q\n");
            sb.Append("BT /F1 6.5 Tf 0.35 g " + N((x0 - 11f) * PT) + " " + N(y * PT) + " Td (50 mm) Tj ET\n");
        }

        static void ReglaGdi(Graphics g, float pw, float ph, float m)
        {
            float x1 = pw - m, x0 = x1 - 50f, y = ph - m * 0.55f;
            using (Pen p = new Pen(Color.FromArgb(110, 110, 110), 0.25f))
            {
                g.DrawLine(p, x0, y, x1, y);
                for (int i = 0; i <= 5; i++)
                {
                    float xx = x0 + i * 10f, th = i == 0 || i == 5 ? 1.8f : 1.0f;
                    g.DrawLine(p, xx, y, xx, y - th);
                }
            }
            using (Font f = new Font("Segoe UI", 2.2f, GraphicsUnit.Millimeter))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                g.DrawString("50 mm", f, Brushes.Gray, x0 - 1.2f, y - 0.8f, sf);
        }

        static bool EsCorteInteriorColgador(Troquel t, PointF[] l)
        {
            if (t.HT <= 0 || l == null || l.Length == 0) return false;
            return l[0].X > t.a3 + 0.5f && l[0].X < t.a4 - 0.5f && l[0].Y < t.b0 - 0.5f;
        }

        static void AgregarPartes(Pdf pdf, Diseno d, Troquel t, Papel papel, bool lineas, List<Parte> partes)
        {
            float m = MargenCasa, bl = d.SangradoMm;
            float dpi = DpiSeguro(new RectangleF(0, 0, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl), 300);
            using (Bitmap plano = Renderizador.Plano(d, dpi / 25.4f, false, false))
                foreach (Parte p in partes)
                {
                    int img;
                    using (Bitmap bp = ImagenParte(d, t, plano, p, Math.Min(300f, dpi) / 25.4f))
                    {
                        if (p.Girada) bp.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        img = pdf.Imagen(bp);
                    }
                    Func<PointF, PointF> mapa = q => { PointF pg = p.EnPagina(q, papel.W, papel.H, m); return new PointF(pg.X * PT, (papel.H - pg.Y) * PT); };
                    float cw = p.Girada ? p.AltoLocal : p.AnchoLocal, ch = p.Girada ? p.AnchoLocal : p.AltoLocal;
                    float ox = m + (papel.W - 2 * m - cw) / 2, oy = m + (papel.H - 2 * m - 4 - ch) / 2;
                    StringBuilder sb = new StringBuilder();
                    sb.Append("q " + N(cw * PT) + " 0 0 " + N(ch * PT) + " " + N(ox * PT) + " " + N((papel.H - oy - ch) * PT) + " cm /Im0 Do Q\n");
                    List<PointF[]> cortes, dobleces;
                    LineasDeParte(t, p, out cortes, out dobleces);
                    bool oscuro = EsOscuro(d.Estilo.CFondo);
                    sb.Append("q 0.9 w 1 J 1 j 0 0 0 RG\n");
                    foreach (PointF[] l in cortes) if (!oscuro || !EsCorteInteriorColgador(t, l)) Polilinea(sb, l, mapa);
                    if (oscuro && cortes.Any(l => EsCorteInteriorColgador(t, l)))
                    {
                        sb.Append("Q\nq 0.9 w 1 J 1 j 0.88 0.90 0.96 RG\n");
                        foreach (PointF[] l in cortes) if (EsCorteInteriorColgador(t, l)) Polilinea(sb, l, mapa);
                    }
                    sb.Append(oscuro ? "Q\nq 0.75 w [4 3] 0 d 0.88 0.90 0.96 RG\n" : "Q\nq 0.7 w [4 3] 0 d 0.35 0.35 0.35 RG\n");
                    foreach (PointF[] l in dobleces) Polilinea(sb, l, mapa);
                    sb.Append("Q\n");
                    string et = string.Format("{0} - Parte {1} de {2} (100% tamano real)", Limpio(d.Nombre), p.Indice, p.Total);
                    sb.Append("BT /F1 7 Tf 0.3 g " + N(m * PT) + " " + N(m * PT * 0.45f) + " Td " + Texto(et) + " Tj ET\n");
                    ReglaPdf(sb, papel.W, m);
                    pdf.Pagina(papel.W, papel.H, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
                }
        }

        /// Dibuja una parte con GDI (impresión directa)
        static void DibujarParte(Graphics g, Bitmap plano, Diseno d, Troquel t, Parte p, float pw, float ph, bool lineas)
        {
            float m = MargenCasa;
            float cw = p.Girada ? p.AltoLocal : p.AnchoLocal, ch = p.Girada ? p.AnchoLocal : p.AltoLocal;
            float ox = m + (pw - 2 * m - cw) / 2, oy = m + (ph - 2 * m - 4 - ch) / 2;
            using (Bitmap bp = ImagenParte(d, t, plano, p, 200 / 25.4f))
            {
                if (p.Girada) bp.RotateFlip(RotateFlipType.Rotate90FlipNone);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(bp, new RectangleF(ox, oy, cw, ch));
            }
            List<PointF[]> cortes, dobleces;
            LineasDeParte(t, p, out cortes, out dobleces);
            Func<PointF, PointF> enPag = q => p.EnPagina(q, pw, ph, m);
            bool oscuro = EsOscuro(d.Estilo.CFondo);
            Color colClaro = Color.FromArgb(230, 235, 242, 255);
            using (Pen pc = new Pen(Color.Black, 0.35f))
            using (Pen pcc = new Pen(colClaro, 0.35f))
            using (Pen pd = new Pen(oscuro ? colClaro : Color.FromArgb(90, 90, 90), 0.3f) { DashPattern = new[] { 4f, 3f } })
            {
                foreach (PointF[] l in cortes) g.DrawLines(oscuro && EsCorteInteriorColgador(t, l) ? pcc : pc, l.Select(enPag).ToArray());
                foreach (PointF[] l in dobleces) g.DrawLines(pd, l.Select(enPag).ToArray());
            }
            using (Font f = new Font("Segoe UI", 2.5f, GraphicsUnit.Millimeter))
                g.DrawString(string.Format("{0} - Parte {1} de {2}", Limpio(d.Nombre), p.Indice, p.Total), f, Brushes.Gray, m, ph - m - 1);
            ReglaGdi(g, pw, ph, m);
        }

        static void AgregarMosaico(Pdf pdf, Diseno d, int img, Troquel t, Papel papel, bool lineas)
        {
            float bl = d.SangradoMm;
            RectangleF cont = new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl);
            List<Hoja> hojas = Dividir(cont, papel.W, papel.H, 7f);
            foreach (Hoja h in hojas)
            {
                StringBuilder sb = new StringBuilder();
                float m = h.Margen;
                Func<PointF, PointF> mapa = p => new PointF((m + p.X - h.Region.X) * PT, (h.PapelH - (m + p.Y - h.Region.Y)) * PT);
                sb.Append("q " + N(m * PT) + " " + N(m * PT) + " " + N(h.Region.Width * PT) + " " + N(h.Region.Height * PT) + " re W n\n");
                PointF esq = mapa(new PointF(cont.X, cont.Y));
                sb.Append("q " + N(cont.Width * PT) + " 0 0 " + N(cont.Height * PT) + " " + N(esq.X) + " " + N(esq.Y - cont.Height * PT) + " cm /Im0 Do Q\n");
                LineasPdf(sb, t, mapa, "0 0 0", EsOscuro(d.Estilo.CFondo) ? "0.88 0.90 0.96" : "0.35 0.35 0.35", 0.7f);
                sb.Append("Q\n");
                if (hojas.Count > 1)
                {
                    sb.Append("q 0.4 w [2 2] 0 d 0 0.6 0.9 RG\n");
                    if (h.Columna < h.Columnas - 1) { float xx = (m + h.Region.Width - Solape) * PT; sb.Append(N(xx) + " " + N(m * PT) + " m " + N(xx) + " " + N((h.PapelH - m) * PT) + " l S\n"); }
                    if (h.Fila < h.Filas - 1) { float yy = (h.PapelH - (m + h.Region.Height - Solape)) * PT; sb.Append(N(m * PT) + " " + N(yy) + " m " + N((h.PapelW - m) * PT) + " " + N(yy) + " l S\n"); }
                    sb.Append("Q\n");
                }
                string et = hojas.Count > 1
                    ? string.Format("{0} - Hoja {1} de {2} (fila {3}, columna {4}). Recorta por la linea azul y pega encima de la siguiente hoja.", Limpio(d.Nombre), h.Fila * h.Columnas + h.Columna + 1, hojas.Count, h.Fila + 1, h.Columna + 1)
                    : Limpio(d.Nombre) + " - imprimir al 100% (sin ajustar a pagina)";
                sb.Append("BT /F1 7 Tf 0.3 g " + N(m * PT) + " " + N(m * PT * 0.35f) + " Td " + Texto(et) + " Tj ET\n");
                ReglaPdf(sb, h.PapelW, m);
                pdf.Pagina(h.PapelW, h.PapelH, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
            }
        }

        // ================== PDF imprenta en CMYK ==================
        public static void PdfImprenta(IList<Diseno> disenos, string ruta, Action<string> estado, bool cmyk)
        {
            if (!cmyk) { PdfImprenta(disenos, ruta, estado); return; }
            Pdf pdf = new Pdf();
            int n = 0;
            foreach (Diseno d in disenos)
            {
                n++;
                if (estado != null) estado(string.Format("Convirtiendo a CMYK caja {0} de {1}...", n, disenos.Count));
                Troquel t = new Troquel(d);
                float bl = d.SangradoMm, m = 15f;
                RectangleF cont = new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl);
                float pw = t.AnchoTotal + 2 * m, ph = t.AltoTotal + 2 * m + 10;
                int img;
                using (Bitmap bmp = Renderizador.Plano(d, DpiSeguro(cont, 300) / 25.4f, false, false)) img = pdf.ImagenCMYK(bmp);
                Func<PointF, PointF> mapa = p => new PointF((m + p.X) * PT, (ph - (m + p.Y)) * PT);
                StringBuilder sb = new StringBuilder();
                PointF tl = mapa(new PointF(-bl, -bl));
                sb.Append("q " + N(cont.Width * PT) + " 0 0 " + N(cont.Height * PT) + " " + N(tl.X) + " " + N(tl.Y - cont.Height * PT) + " cm /Im0 Do Q\n");
                sb.Append("q 0 0 0 1 K\n"); Marcas(sb, t, mapa); sb.Append("Q\n");
                sb.Append("BT /F1 8 Tf 0 0 0 1 k " + N(m * PT) + " " + N(5 * PT) + " Td " + Texto(string.Format("{0} | CMYK | sangrado {1} mm | caja {2} x {3} x {4} mm", Limpio(d.Nombre), N(bl), N(t.W), N(t.H), N(t.D))) + " Tj ET\n");
                pdf.Pagina(pw, ph, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
                StringBuilder sb2 = new StringBuilder();
                LineasPdfCmyk(sb2, t, mapa);
                sb2.Append("q 0 0 0 1 K\n"); Marcas(sb2, t, mapa); sb2.Append("Q\n");
                sb2.Append("BT /F1 8 Tf 0 0 0 1 k " + N(m * PT) + " " + N(5 * PT) + " Td " + Texto("TROQUEL (tinta directa): magenta = corte | cian punteado = doblez | " + Limpio(d.Nombre)) + " Tj ET\n");
                pdf.Pagina(pw, ph, sb2.ToString(), new Dictionary<string, int>());
            }
            File.WriteAllBytes(ruta, pdf.Generar());
        }

        static void LineasPdfCmyk(StringBuilder sb, Troquel t, Func<PointF, PointF> mapa)
        {
            sb.Append("q 0.5 w 1 J 1 j 0 1 0 0 K\n");
            foreach (PointF[] p in t.Cortes) Polilinea(sb, p, mapa);
            sb.Append("Q\nq 0.5 w [4 3] 0 d 1 0 0 0 K\n");
            foreach (PointF[] p in t.Dobleces) Polilinea(sb, p, mapa);
            sb.Append("Q\n");
        }

        // ================== Print & Cut (marcas de registro) ==================
        const float CartaW = 215.9f, CartaH = 279.4f;

        static void MarcasRegistro(StringBuilder sb)
        {
            // cuadro arriba-izquierda + escuadras arriba-derecha y abajo-izquierda (estándar Silhouette)
            Func<float, float, PointF> m = (x, y) => new PointF(x * PT, (CartaH - y) * PT);
            PointF a = m(10, 15);
            sb.Append("q 0 g " + N(a.X) + " " + N(a.Y) + " " + N(5 * PT) + " " + N(5 * PT) + " re f Q\n");
            sb.Append("q 0 G " + N(0.5f * PT) + " w\n");
            PointF p1 = m(CartaW - 30, 10), p2 = m(CartaW - 10, 10), p3 = m(CartaW - 10, 30);
            sb.Append(N(p1.X) + " " + N(p1.Y) + " m " + N(p2.X) + " " + N(p2.Y) + " l " + N(p3.X) + " " + N(p3.Y) + " l S\n");
            PointF q1 = m(10, CartaH - 30), q2 = m(10, CartaH - 10), q3 = m(30, CartaH - 10);
            sb.Append(N(q1.X) + " " + N(q1.Y) + " m " + N(q2.X) + " " + N(q2.Y) + " l " + N(q3.X) + " " + N(q3.Y) + " l S\nQ\n");
        }

        static void SvgCarta(string ruta, List<PointF[]> cortes, List<PointF[]> dobleces)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine(string.Format("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{0}mm\" height=\"{1}mm\" viewBox=\"0 0 {0} {1}\">", N(CartaW), N(CartaH)));
            sb.AppendLine("<g id=\"registro\" fill=\"#000\" stroke=\"none\"><rect x=\"10\" y=\"10\" width=\"5\" height=\"5\"/></g>");
            sb.AppendLine("<g id=\"registro-escuadras\" fill=\"none\" stroke=\"#000\" stroke-width=\"0.5\"><polyline points=\"" + N(CartaW - 30) + ",10 " + N(CartaW - 10) + ",10 " + N(CartaW - 10) + ",30\"/><polyline points=\"10," + N(CartaH - 30) + " 10," + N(CartaH - 10) + " 30," + N(CartaH - 10) + "\"/></g>");
            sb.AppendLine("<g id=\"corte\" fill=\"none\" stroke=\"#FF0000\" stroke-width=\"0.25\">");
            foreach (PointF[] p in cortes) sb.AppendLine("<polyline points=\"" + string.Join(" ", p.Select(q => N(q.X) + "," + N(q.Y))) + "\"/>");
            sb.AppendLine("</g><g id=\"doblez\" fill=\"none\" stroke=\"#0000FF\" stroke-width=\"0.25\" stroke-dasharray=\"3,2\">");
            if (dobleces != null) foreach (PointF[] p in dobleces) sb.AppendLine("<polyline points=\"" + string.Join(" ", p.Select(q => N(q.X) + "," + N(q.Y))) + "\"/>");
            sb.AppendLine("</g></svg>");
            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
        }

        /// Caja en hoja carta con marcas de registro: PDF para imprimir + SVG de corte en la misma posición
        public static void PrintAndCut(Diseno d, string rutaPdf)
        {
            Troquel t = new Troquel(d);
            float bl = d.SangradoMm;
            RectangleF zona = new RectangleF(20, 35, CartaW - 40, CartaH - 70);
            float cw = t.AnchoTotal + 2 * bl, ch = t.AltoTotal + 2 * bl;
            bool cabe = cw <= zona.Width && ch <= zona.Height, girada = !cabe && ch <= zona.Width && cw <= zona.Height;
            if (!cabe && !girada)
                throw new Exception(string.Format("Esta caja desplegada mide {0:0.0} x {1:0.0} cm y para Print & Cut debe caber en {2:0.0} x {3:0.0} cm (hoja carta con marcas).\n\nUsa una caja más pequeña (Pocket, Mini o blíster) o el PDF normal para cortar a mano.", cw / 10, ch / 10, zona.Width / 10, zona.Height / 10));
            float pw = girada ? ch : cw, ph = girada ? cw : ch;   // tamaño en la hoja
            float zx = zona.X + (zona.Width - pw) / 2, zy = zona.Y + (zona.Height - ph) / 2;
            // punto del troquel (mm) -> hoja (mm); girada = 90° en sentido horario
            Func<PointF, PointF> enHoja = p => girada ? new PointF(zx + (ch - (p.Y + bl)), zy + (p.X + bl)) : new PointF(zx + p.X + bl, zy + p.Y + bl);
            Pdf pdf = new Pdf();
            int img;
            using (Bitmap bmp = Renderizador.Plano(d, 300 / 25.4f, false, false))
            {
                if (girada) bmp.RotateFlip(RotateFlipType.Rotate90FlipNone);
                img = pdf.Imagen(bmp);
            }
            StringBuilder sb = new StringBuilder();
            PointF tl = new PointF(zx * PT, (CartaH - zy) * PT);
            sb.Append("q " + N(pw * PT) + " 0 0 " + N(ph * PT) + " " + N(tl.X) + " " + N(tl.Y - ph * PT) + " cm /Im0 Do Q\n");
            MarcasRegistro(sb);
            sb.Append("BT /F1 7 Tf 0.4 g " + N(20 * PT) + " " + N(6 * PT) + " Td " + Texto(Limpio(d.Nombre) + " - Print & Cut: imprime al 100% y carga el SVG del mismo nombre para cortar") + " Tj ET\n");
            pdf.Pagina(CartaW, CartaH, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
            File.WriteAllBytes(rutaPdf, pdf.Generar());
            Func<PointF[], PointF[]> mover = ps => ps.Select(enHoja).ToArray();
            SvgCarta(Path.ChangeExtension(rutaPdf, ".svg"), t.Cortes.Select(mover).ToList(), t.Dobleces.Select(mover).ToList());
        }

        /// Hoja de stickers del personaje con borde blanco + contorno de corte (PDF con marcas + SVG)
        public static void StickersConCorte(Diseno d, string rutaPdf)
        {
            Image src = Renderizador.Img(d.ImgPersonaje);
            if (src == null) throw new Exception("Primero elige la imagen del personaje (y quítale el fondo).");
            using (Bitmap conBorde = Renderizador.ConBorde(src, Math.Max(0.015f, d.BordeGrosor)))
            {
                PointF[] contorno = Contornos.ContornoImagen(conBorde, 0.004f);
                if (contorno == null) throw new Exception("No se pudo detectar el contorno del personaje. Usa una imagen sin fondo.");
                float altoMm = d.StickerPjCm * 10, anchoMm = altoMm * conBorde.Width / conBorde.Height;
                float k = altoMm / conBorde.Height;
                RectangleF zona = new RectangleF(20, 35, CartaW - 40, CartaH - 70);
                if (anchoMm > zona.Width || altoMm > zona.Height) throw new Exception("El sticker es más grande que el área de corte. Baja el alto del sticker.");
                float gap = 6;
                List<PointF> pos = new List<PointF>();
                for (float y = zona.Y; y + altoMm <= zona.Bottom; y += altoMm + gap)
                    for (float x = zona.X; x + anchoMm <= zona.Right; x += anchoMm + gap) pos.Add(new PointF(x, y));
                float pxmm = 300 / 25.4f;
                Pdf pdf = new Pdf();
                int img;
                using (Bitmap hoja = new Bitmap((int)(CartaW * pxmm), (int)(CartaH * pxmm)))
                {
                    using (Graphics g = Graphics.FromImage(hoja))
                    {
                        g.Clear(Color.White);
                        g.ScaleTransform(pxmm, pxmm);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        foreach (PointF p in pos) g.DrawImage(conBorde, p.X, p.Y, anchoMm, altoMm);
                    }
                    img = pdf.Imagen(hoja);
                }
                StringBuilder sb = new StringBuilder();
                sb.Append("q " + N(CartaW * PT) + " 0 0 " + N(CartaH * PT) + " 0 0 cm /Im0 Do Q\n");
                MarcasRegistro(sb);
                sb.Append("BT /F1 7 Tf 0.4 g " + N(20 * PT) + " " + N(6 * PT) + " Td " + Texto("Stickers del personaje - imprime al 100% en papel adhesivo y corta con el SVG del mismo nombre") + " Tj ET\n");
                pdf.Pagina(CartaW, CartaH, sb.ToString(), new Dictionary<string, int> { { "Im0", img } });
                File.WriteAllBytes(rutaPdf, pdf.Generar());
                List<PointF[]> cortes = pos.Select(p => contorno.Select(c => new PointF(p.X + c.X * k, p.Y + c.Y * k)).ToArray()).ToList();
                SvgCarta(Path.ChangeExtension(rutaPdf, ".svg"), cortes, null);
            }
        }

        // ================== Mockups (escena + cajas en 3D) ==================
        public static readonly string[] Escenas = { "Estante de madera", "Estudio blanco", "Estudio oscuro", "Neón", "Mi foto de fondo" };

        static void DibujarEscena(Graphics g, int w, int h, int escena, byte[] foto, float pisoY)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, w, h);
            Func<Color, Color, float, System.Drawing.Drawing2D.LinearGradientBrush> grad = (a, b, ang) => new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, -1, w, h + 2), a, b, ang);
            switch (escena)
            {
                case 0:
                    using (var b = grad(Color.FromArgb(118, 104, 92), Color.FromArgb(58, 50, 44), 90f)) g.FillRectangle(b, r);
                    Luz(g, w, h, new PointF(w / 2f, pisoY * 0.45f), w * 0.75f, Color.FromArgb(90, 255, 236, 205));
                    {
                        float top = pisoY - h * 0.04f, frente = h * 0.06f;
                        RectangleF sup = new RectangleF(0, top, w, pisoY - top + h * 0.05f);
                        using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(RectangleF.Inflate(sup, 0, 1), Color.FromArgb(150, 104, 66), Color.FromArgb(112, 74, 44), 90f)) g.FillRectangle(b, sup);
                        Random rnd = new Random(3);
                        for (int i = 0; i < 70; i++)
                            using (Pen p = new Pen(Color.FromArgb(25 + rnd.Next(30), 60, 35, 15), 1 + rnd.Next(3)))
                            {
                                float yy = sup.Y + (float)rnd.NextDouble() * sup.Height;
                                g.DrawBezier(p, 0, yy, w * 0.3f, yy + rnd.Next(-6, 6), w * 0.7f, yy + rnd.Next(-6, 6), w, yy + rnd.Next(-4, 4));
                            }
                        RectangleF borde = new RectangleF(0, sup.Bottom, w, frente);
                        using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(RectangleF.Inflate(borde, 0, 1), Color.FromArgb(96, 62, 36), Color.FromArgb(60, 38, 22), 90f)) g.FillRectangle(b, borde);
                        using (Pen p = new Pen(Color.FromArgb(70, 255, 220, 180), 2)) g.DrawLine(p, 0, sup.Bottom, w, sup.Bottom);
                        using (var b = grad(Color.FromArgb(40, 30, 24), Color.FromArgb(20, 15, 12), 90f)) g.FillRectangle(b, 0, borde.Bottom, w, h - borde.Bottom);
                    }
                    break;
                case 1:
                    using (var b = grad(Color.FromArgb(250, 250, 252), Color.FromArgb(214, 216, 222), 90f)) g.FillRectangle(b, r);
                    Luz(g, w, h, new PointF(w / 2f, pisoY * 0.6f), w * 0.8f, Color.FromArgb(120, 255, 255, 255));
                    break;
                case 3:
                    using (var b = grad(Color.FromArgb(28, 12, 48), Color.FromArgb(8, 4, 16), 90f)) g.FillRectangle(b, r);
                    Neon(g, new PointF[] { new PointF(w * 0.12f, h * 0.18f), new PointF(w * 0.12f, pisoY * 0.9f) }, Color.FromArgb(255, 40, 200), w / 220f);
                    Neon(g, new PointF[] { new PointF(w * 0.88f, h * 0.18f), new PointF(w * 0.88f, pisoY * 0.9f) }, Color.FromArgb(0, 220, 255), w / 220f);
                    Neon(g, new PointF[] { new PointF(w * 0.2f, h * 0.12f), new PointF(w * 0.8f, h * 0.12f) }, Color.FromArgb(160, 90, 255), w / 260f);
                    using (var b = grad(Color.FromArgb(40, 18, 60), Color.FromArgb(10, 5, 20), 90f)) g.FillRectangle(b, 0, pisoY, w, h - pisoY);
                    break;
                case 4:
                    {
                        Image img = Renderizador.Img(foto);
                        if (img != null)
                        {
                            float s = Math.Max((float)w / img.Width, (float)h / img.Height);
                            g.DrawImage(img, (w - img.Width * s) / 2, (h - img.Height * s) / 2, img.Width * s, img.Height * s);
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillRectangle(b, r);
                        }
                        else goto default;
                        break;
                    }
                default:
                    using (var b = grad(Color.FromArgb(52, 52, 62), Color.FromArgb(14, 14, 18), 90f)) g.FillRectangle(b, r);
                    Luz(g, w, h, new PointF(w / 2f, pisoY * 0.5f), w * 0.7f, Color.FromArgb(70, 140, 150, 255));
                    break;
            }
        }

        static void Luz(Graphics g, int w, int h, PointF c, float rad, Color col)
        {
            using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                gp.AddEllipse(c.X - rad, c.Y - rad * 0.8f, rad * 2, rad * 1.6f);
                using (System.Drawing.Drawing2D.PathGradientBrush pg = new System.Drawing.Drawing2D.PathGradientBrush(gp))
                {
                    pg.CenterColor = col; pg.SurroundColors = new[] { Color.FromArgb(0, col) };
                    g.FillPath(pg, gp);
                }
            }
        }

        static void Neon(Graphics g, PointF[] pts, Color c, float grosor)
        {
            for (int i = 6; i >= 1; i--)
                using (Pen p = new Pen(Color.FromArgb(18 + (6 - i) * 8, c), grosor * i * 2.2f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    g.DrawLines(p, pts);
            using (Pen p = new Pen(Color.FromArgb(255, Math.Min(255, c.R + 120), Math.Min(255, c.G + 120), Math.Min(255, c.B + 120)), grosor) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                g.DrawLines(p, pts);
        }

        /// Mockup: una o varias cajas (máx. 5) sobre una escena
        public static Bitmap Mockup(IList<Diseno> cajas, int escena, byte[] foto, int w, int h, float yaw, float pitch)
        {
            List<Diseno> lista = cajas.Take(5).ToList();
            int n = lista.Count;
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            float pisoY = h * (n > 1 ? 0.8f : 0.84f);
            using (Graphics g = Graphics.FromImage(b))
            {
                DibujarEscena(g, w, h, escena, foto, pisoY);
                float anchoArea = w * (n > 1 ? 0.92f : 0.85f) / n;
                float altoArea = Math.Min(h * 0.86f, anchoArea * 1.9f);
                for (int i = 0; i < n; i++)
                {
                    Diseno d = lista[i];
                    Troquel t = new Troquel(d);
                    Rectangle area0 = new Rectangle(0, 0, (int)anchoArea, (int)altoArea);
                    RectangleF lim1 = Vista3D.Limites(area0, t, yaw, pitch, 1f);
                    // que la caja llene su espacio (88% del ancho, máx. 72% del alto de la imagen)
                    float zoom = Math.Min(anchoArea * 0.88f / lim1.Width, h * 0.72f / lim1.Height);
                    RectangleF lim = Vista3D.Limites(area0, t, yaw, pitch, zoom);
                    float x = (w - anchoArea * n) / 2 + i * anchoArea;
                    float y = pisoY - lim.Bottom;
                    Rectangle area = new Rectangle((int)x, (int)y, (int)anchoArea, (int)altoArea);
                    float px = Math.Min(10f, 4000f / Math.Max(t.AnchoTotal, t.AltoTotal));
                    using (Bitmap tex = Renderizador.Plano(d, px, true, false))
                        Vista3D.Dibujar(g, area, tex, px, t, yaw, pitch, zoom);
                }
                // viñeta suave
                using (System.Drawing.Drawing2D.GraphicsPath gp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    gp.AddEllipse(-w * 0.25f, -h * 0.25f, w * 1.5f, h * 1.5f);
                    using (System.Drawing.Drawing2D.PathGradientBrush pg = new System.Drawing.Drawing2D.PathGradientBrush(gp))
                    {
                        pg.CenterColor = Color.FromArgb(0, 0, 0, 0); pg.SurroundColors = new[] { Color.FromArgb(110, 0, 0, 0) };
                        g.FillRectangle(pg, 0, 0, w, h);
                    }
                }
            }
            return b;
        }

        // ================== Video giratorio (MP4 o GIF) ==================
        public static void VideoGiratorio(Diseno d, string ruta, int escena, byte[] foto, Action<string> estado)
        {
            bool gif = ruta.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);
            int tam = gif ? 540 : 1080, cuadros = gif ? 60 : 120, fps = 30;
            Troquel t = new Troquel(d);
            float px = Math.Min(10f, (gif ? 2400f : 4200f) / Math.Max(t.AnchoTotal, t.AltoTotal));
            float pisoY = tam * 0.86f;
            using (Bitmap fondo = new Bitmap(tam, tam, PixelFormat.Format32bppArgb))
            using (Bitmap tex = Renderizador.Plano(d, px, true, false))
            {
                using (Graphics gf = Graphics.FromImage(fondo)) DibujarEscena(gf, tam, tam, escena, foto, pisoY);
                Rectangle area = new Rectangle((int)(tam * 0.08f), 0, (int)(tam * 0.84f), (int)(tam * 0.84f));
                Func<int, Bitmap> cuadro = i =>
                {
                    float yaw = -30 + 360f * i / cuadros;
                    Bitmap b = new Bitmap(tam, tam, PixelFormat.Format32bppRgb);
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.DrawImageUnscaled(fondo, 0, 0);
                        RectangleF lim = Vista3D.Limites(area, t, -30, 12, 1f);
                        Rectangle a2 = new Rectangle(area.X, (int)(pisoY - lim.Bottom), area.Width, area.Height);
                        Vista3D.Dibujar(g, a2, tex, px, t, yaw, 12, 1f);
                    }
                    return b;
                };
                if (gif)
                {
                    List<Bitmap> lista = new List<Bitmap>();
                    try
                    {
                        for (int i = 0; i < cuadros; i++) { if (estado != null && i % 10 == 0) estado(string.Format("Cuadro {0} de {1}...", i + 1, cuadros)); lista.Add(cuadro(i)); }
                        if (estado != null) estado("Comprimiendo GIF...");
                        Gif.Guardar(lista, 100 / 20, ruta);
                    }
                    finally { foreach (Bitmap b in lista) b.Dispose(); }
                }
                else
                {
                    using (EscritorMp4 mp4 = new EscritorMp4(ruta, tam, tam, fps, 8000000))
                        for (int i = 0; i < cuadros; i++)
                        {
                            if (estado != null && i % 10 == 0) estado(string.Format("Cuadro {0} de {1}...", i + 1, cuadros));
                            using (Bitmap b = cuadro(i)) mp4.Cuadro(b);
                        }
                }
            }
        }

        // ================== Hoja de stickers ==================
        public static void HojaStickers(Diseno d, string ruta)
        {
            using (Bitmap b = Renderizador.HojaStickers(d, 300))
            {
                if (!ruta.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) { b.Save(ruta, ImageFormat.Png); return; }
                Pdf pdf = new Pdf();
                int img = pdf.Imagen(b);
                pdf.Pagina(215.9f, 279.4f, "q " + N(215.9f * PT) + " 0 0 " + N(279.4f * PT) + " 0 0 cm /Im0 Do Q\n", new Dictionary<string, int> { { "Im0", img } });
                File.WriteAllBytes(ruta, pdf.Generar());
            }
        }

        // ================== SVG (Cricut / Silhouette) ==================
        public static void Svg(Diseno d, string ruta, bool conImagen)
        {
            Troquel t = new Troquel(d);
            float bl = d.SangradoMm;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine(string.Format("<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"{0}mm\" height=\"{1}mm\" viewBox=\"{2} {3} {0} {1}\">",
                N(t.AnchoTotal + 2 * bl), N(t.AltoTotal + 2 * bl), N(-bl), N(-bl)));
            if (conImagen)
            {
                float dpi = DpiSeguro(new RectangleF(0, 0, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl), 200);
                using (Bitmap bmp = Renderizador.Plano(d, dpi / 25.4f, false, false))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    sb.AppendLine(string.Format("<g id=\"impresion\"><image x=\"{0}\" y=\"{0}\" width=\"{1}\" height=\"{2}\" xlink:href=\"data:image/png;base64,{3}\"/></g>",
                        N(-bl), N(t.AnchoTotal + 2 * bl), N(t.AltoTotal + 2 * bl), Convert.ToBase64String(ms.ToArray())));
                }
            }
            sb.AppendLine("<g id=\"corte\" fill=\"none\" stroke=\"#FF0000\" stroke-width=\"0.25\">");
            foreach (PointF[] p in t.Cortes) sb.AppendLine("<polyline points=\"" + string.Join(" ", p.Select(q => N(q.X) + "," + N(q.Y))) + "\"/>");
            sb.AppendLine("</g>");
            sb.AppendLine("<g id=\"doblez\" fill=\"none\" stroke=\"#0000FF\" stroke-width=\"0.25\" stroke-dasharray=\"3,2\">");
            foreach (PointF[] p in t.Dobleces) sb.AppendLine("<polyline points=\"" + string.Join(" ", p.Select(q => N(q.X) + "," + N(q.Y))) + "\"/>");
            sb.AppendLine("</g></svg>");
            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
        }

        // ================== DXF (láser / plotter) ==================
        public static void Dxf(Diseno d, string ruta)
        {
            Troquel t = new Troquel(d);
            StringBuilder sb = new StringBuilder();
            Action<int, string> P = (c, v) => sb.Append(c).Append("\r\n").Append(v).Append("\r\n");
            P(0, "SECTION"); P(2, "HEADER"); P(9, "$INSUNITS"); P(70, "4"); P(0, "ENDSEC");
            P(0, "SECTION"); P(2, "TABLES");
            P(0, "TABLE"); P(2, "LTYPE"); P(70, "1"); P(0, "LTYPE"); P(2, "CONTINUOUS"); P(70, "0"); P(3, "Solid line"); P(72, "65"); P(73, "0"); P(40, "0.0"); P(0, "ENDTAB");
            P(0, "TABLE"); P(2, "LAYER"); P(70, "2");
            P(0, "LAYER"); P(2, "CORTE"); P(70, "0"); P(62, "1"); P(6, "CONTINUOUS");
            P(0, "LAYER"); P(2, "DOBLEZ"); P(70, "0"); P(62, "5"); P(6, "CONTINUOUS");
            P(0, "ENDTAB"); P(0, "ENDSEC");
            P(0, "SECTION"); P(2, "ENTITIES");
            Action<string, List<PointF[]>> capa = (nombre, lista) =>
            {
                foreach (PointF[] p in lista)
                    for (int i = 1; i < p.Length; i++)
                    {
                        P(0, "LINE"); P(8, nombre);
                        P(10, N(p[i - 1].X)); P(20, N(t.AltoTotal - p[i - 1].Y)); P(30, "0");
                        P(11, N(p[i].X)); P(21, N(t.AltoTotal - p[i].Y)); P(31, "0");
                    }
            };
            capa("CORTE", t.Cortes);
            capa("DOBLEZ", t.Dobleces);
            P(0, "ENDSEC"); P(0, "EOF");
            File.WriteAllText(ruta, sb.ToString(), Encoding.ASCII);
        }

        // ================== PNG ==================
        public static void Png(Diseno d, string ruta, bool lineas)
        {
            Troquel t = new Troquel(d);
            float dpi = DpiSeguro(new RectangleF(0, 0, t.AnchoTotal + 2 * d.SangradoMm, t.AltoTotal + 2 * d.SangradoMm), 300);
            using (Bitmap bmp = Renderizador.Plano(d, dpi / 25.4f, false, lineas)) bmp.Save(ruta, ImageFormat.Png);
        }

        // ================== Impresión directa ==================
        public static PrintDocument Documento(IList<Diseno> disenos, bool lineas)
        {
            PrintDocument doc = new PrintDocument();
            doc.DocumentName = "Cajas";
            List<KeyValuePair<Diseno, object>> cola = null;
            Bitmap actual = null; Diseno dActual = null;
            doc.BeginPrint += (s, e) => { cola = null; };
            doc.PrintPage += (s, e) =>
            {
                float pw = e.PageSettings.PaperSize.Width * 0.254f, ph = e.PageSettings.PaperSize.Height * 0.254f;
                if (e.PageSettings.Landscape) { float tmp = pw; pw = ph; ph = tmp; }
                if (cola == null)
                {
                    cola = new List<KeyValuePair<Diseno, object>>();
                    List<KeyValuePair<Diseno, object>> extras = new List<KeyValuePair<Diseno, object>>();
                    foreach (Diseno d in disenos)
                    {
                        Diseno dd = ParaDosPartes(d, pw, ph);
                        foreach (PaginaExtras px in AcomodarExtras(PiezasExtra(d), pw, ph)) extras.Add(new KeyValuePair<Diseno, object>(d, px));
                        List<Parte> partes = PorPartes ? Partes(dd, new Troquel(dd), pw, ph, MargenCasa) : null;
                        if (partes != null) { foreach (Parte p in partes) cola.Add(new KeyValuePair<Diseno, object>(dd, p)); continue; }
                        Troquel tt = new Troquel(d);
                        RectangleF cont = new RectangleF(-d.SangradoMm, -d.SangradoMm, tt.AnchoTotal + 2 * d.SangradoMm, tt.AltoTotal + 2 * d.SangradoMm);
                        float mx = Math.Max(5f, Math.Max(e.PageSettings.HardMarginX, e.PageSettings.HardMarginY) * 0.254f + 1);
                        foreach (Hoja h in Dividir(cont, pw, ph, mx, false))
                            cola.Add(new KeyValuePair<Diseno, object>(d, h));
                    }
                    cola.AddRange(extras);
                }
                KeyValuePair<Diseno, object> par = cola[0];
                cola.RemoveAt(0);
                PaginaExtras pex = par.Value as PaginaExtras;
                if (pex != null)
                {
                    Graphics ge = e.Graphics;
                    ge.PageUnit = GraphicsUnit.Millimeter;
                    ge.TranslateTransform(-e.PageSettings.HardMarginX * 0.254f, -e.PageSettings.HardMarginY * 0.254f);
                    DibujarExtras(ge, par.Key, pex, pw, ph, lineas);
                    e.HasMorePages = cola.Count > 0;
                    if (!e.HasMorePages && actual != null) { actual.Dispose(); actual = null; dActual = null; }
                    return;
                }
                if (dActual != par.Key)
                {
                    if (actual != null) actual.Dispose();
                    dActual = par.Key;
                    actual = Renderizador.Plano(dActual, 200 / 25.4f, false, false);
                }
                Troquel t = new Troquel(dActual);
                Graphics g = e.Graphics;
                g.PageUnit = GraphicsUnit.Millimeter;
                // compensar el margen físico de la impresora
                g.TranslateTransform(-e.PageSettings.HardMarginX * 0.254f, -e.PageSettings.HardMarginY * 0.254f);
                Parte parte = par.Value as Parte;
                if (parte != null)
                {
                    DibujarParte(g, actual, dActual, t, parte, pw, ph, lineas);
                    e.HasMorePages = cola.Count > 0;
                    if (!e.HasMorePages && actual != null) { actual.Dispose(); actual = null; dActual = null; }
                    return;
                }
                Hoja hh = (Hoja)par.Value;
                g.TranslateTransform(hh.Margen - hh.Region.X, hh.Margen - hh.Region.Y);
                g.SetClip(hh.Region);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float bl = dActual.SangradoMm;
                g.DrawImage(actual, new RectangleF(-bl, -bl, t.AnchoTotal + 2 * bl, t.AltoTotal + 2 * bl));
                if (lineas) Renderizador.Lineas(g, t, 0.2f);
                e.HasMorePages = cola.Count > 0;
                if (!e.HasMorePages && actual != null) { actual.Dispose(); actual = null; dActual = null; }
            };
            return doc;
        }

        /// Crea copias del diseño para cada fila del lote
        public static List<Diseno> DesdeLote(Diseno baseD)
        {
            List<Diseno> l = new List<Diseno>();
            foreach (FilaLote f in baseD.Lote)
            {
                if (string.IsNullOrWhiteSpace(f.Nombre)) continue;
                Diseno d = baseD.Clonar();
                d.Nombre = f.Nombre;
                if (!string.IsNullOrWhiteSpace(f.Franquicia)) d.Franquicia = f.Franquicia;
                if (!string.IsNullOrWhiteSpace(f.Numero)) d.Numero = f.Numero;
                if (!string.IsNullOrWhiteSpace(f.Subtitulo)) d.Subtitulo = f.Subtitulo;
                if (f.ImagenBytes != null) d.ImgPersonaje = f.ImagenBytes;
                else if (!string.IsNullOrWhiteSpace(f.Imagen) && File.Exists(f.Imagen)) d.ImgPersonaje = File.ReadAllBytes(f.Imagen);
                l.Add(d);
            }
            return l;
        }
    }
}
