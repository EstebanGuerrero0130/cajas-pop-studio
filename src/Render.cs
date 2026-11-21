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
    //  FUENTES: carga las fuentes de la carpeta "fuentes" sin instalarlas
    // =====================================================================
    public static class Fuentes
    {
        static PrivateFontCollection privadas = new PrivateFontCollection();
        static Dictionary<string, FontFamily> porNombre = new Dictionary<string, FontFamily>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, string> Categoria = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static List<string> Incluidas = new List<string>();
        public static List<string> Windows = new List<string>();
        public static string Carpeta;

        public static void Cargar(string carpeta)
        {
            Carpeta = carpeta;
            Directory.CreateDirectory(carpeta);
            List<KeyValuePair<string, string>> cats = new List<KeyValuePair<string, string>>();
            string archCat = Path.Combine(carpeta, "categorias.txt");
            if (File.Exists(archCat))
                foreach (string l in File.ReadAllLines(archCat))
                {
                    string[] p = l.Trim().Trim('﻿').Split('|');
                    if (p.Length == 2) cats.Add(new KeyValuePair<string, string>(p[1].Trim(), p[0].Trim()));
                }
            foreach (string f in Directory.GetFiles(carpeta, "*.ttf").Concat(Directory.GetFiles(carpeta, "*.otf")))
            {
                try { privadas.AddFontFile(f); } catch { }
            }
            foreach (FontFamily fam in privadas.Families)
            {
                if (porNombre.ContainsKey(fam.Name)) continue;
                porNombre[fam.Name] = fam;
                Incluidas.Add(fam.Name);
                string cat = "Importadas";
                string comp = fam.Name.Replace(" ", "");
                foreach (KeyValuePair<string, string> kv in cats.OrderByDescending(k => k.Key.Length))
                {
                    string b = kv.Key.Replace(" ", "");
                    if (comp.StartsWith(b, StringComparison.OrdinalIgnoreCase)) { cat = kv.Value; break; }
                }
                Categoria[fam.Name] = cat;
            }
            Incluidas.Sort();
            using (InstalledFontCollection inst = new InstalledFontCollection())
                foreach (FontFamily f in inst.Families) { Windows.Add(f.Name); if (!Categoria.ContainsKey(f.Name)) Categoria[f.Name] = "Windows"; }
        }

        public static string Importar(string archivo)
        {
            string destino = Path.Combine(Carpeta, Path.GetFileName(archivo));
            if (!File.Exists(destino)) File.Copy(archivo, destino);
            int antes = privadas.Families.Length;
            privadas.AddFontFile(destino);
            string ultimo = null;
            foreach (FontFamily fam in privadas.Families)
                if (!porNombre.ContainsKey(fam.Name))
                {
                    porNombre[fam.Name] = fam; Incluidas.Add(fam.Name); Categoria[fam.Name] = "Importadas"; ultimo = fam.Name;
                }
            Incluidas.Sort();
            return ultimo;
        }

        public static List<string> Categorias()
        {
            List<string> c = Incluidas.Select(n => Categoria[n]).Distinct().OrderBy(x => x).ToList();
            c.Add("Windows");
            return c;
        }

        public static FontFamily Familia(string nombre)
        {
            FontFamily f;
            if (string.IsNullOrEmpty(nombre)) return FontFamily.GenericSansSerif;
            if (porNombre.TryGetValue(nombre, out f)) return f;
            // coincidencia parcial ("Fredoka" -> "Fredoka Medium")
            foreach (KeyValuePair<string, FontFamily> kv in porNombre)
                if (kv.Key.StartsWith(nombre, StringComparison.OrdinalIgnoreCase)) { porNombre[nombre] = kv.Value; return kv.Value; }
            try { f = new FontFamily(nombre); porNombre[nombre] = f; return f; }
            catch { return FontFamily.GenericSansSerif; }
        }

        public static FontStyle Estilo(FontFamily f, bool negrita)
        {
            if (negrita && f.IsStyleAvailable(FontStyle.Bold)) return FontStyle.Bold;
            if (f.IsStyleAvailable(FontStyle.Regular)) return FontStyle.Regular;
            if (f.IsStyleAvailable(FontStyle.Bold)) return FontStyle.Bold;
            return FontStyle.Italic;
        }

        public static Font Crear(string nombre, float tam, bool negrita, GraphicsUnit u)
        {
            FontFamily f = Familia(nombre);
            return new Font(f, tam, Estilo(f, negrita), u);
        }
    }

    // =====================================================================
    //  TROQUEL: geometría de la caja desplegada (todo en milímetros)
    // =====================================================================
    public class Troquel
    {
        public float W, H, D, T, G, DF, HT;
        public float a0, a1, a2, a3, a4, a5, b0, b1, AnchoTotal, AltoTotal;
        public RectangleF LadoIzq, Frente, LadoDer, Trasera, Tapa, Fondo, Ventana, VentanaSup, Pegado, VentanaFrente, Colgador, Ventana2;
        public List<PointF[]> Cortes = new List<PointF[]>();
        public List<PointF[]> Dobleces = new List<PointF[]>();
        public List<PointF[]> Guias = new List<PointF[]>();
        public PointF[] Contorno, VentanaPts, VentanaSupPts, Ventana2Pts;
        /// contorno para pintar (con la tapa de abajo aunque el fondo vaya aparte, así el 3D y la pieza del fondo tienen su dibujo)
        public PointF[] ContornoArte;
        public bool Blister, TapaEnFrente, Doble, FondoAparte;

        public Troquel(Diseno d)
        {
            W = d.AnchoMm; H = d.AltoMm; D = d.FondoMm;
            if (d.Producto == Producto.Blister) { ConstruirBlister(d); return; }
            Doble = d.VentanaPos == PosVentana.Doble;
            TapaEnFrente = d.Colgador;
            T = d.LenguetaMm > 0 ? d.LenguetaMm : Math.Max(8f, Math.Min(20f, D * 0.28f));
            G = d.PegadoMm > 0 ? d.PegadoMm : Math.Max(8f, Math.Min(12f, W * 0.09f));
            DF = D * 0.72f;
            HT = d.Colgador ? Math.Max(22f, Math.Min(45f, W * 0.32f)) : 0;
            a0 = 0; a1 = D; a2 = D + W; a3 = 2 * D + W; a4 = 2 * D + 2 * W; a5 = a4 + G;
            b0 = Math.Max(D + T, HT); b1 = b0 + H;
            AnchoTotal = a5; AltoTotal = b1 + D + T;

            LadoIzq = new RectangleF(a0, b0, D, H);
            Frente = new RectangleF(a1, b0, W, H);
            LadoDer = new RectangleF(a2, b0, D, H);
            Trasera = new RectangleF(a3, b0, W, H);
            Tapa = TapaEnFrente ? new RectangleF(a1, b0 - D, W, D) : new RectangleF(a3, b0 - D, W, D);
            Fondo = new RectangleF(a1, b1, W, D);
            Pegado = new RectangleF(a4, b0, G, H);
            if (d.Colgador) Colgador = new RectangleF(a3, b0 - HT, W, HT);

            // ----- contorno exterior (corte) -----
            bool simple = d.GuardapolvoSimple && !TapaEnFrente;
            bool sinFondo = d.FondoAparte && !TapaEnFrente;
            FondoAparte = sinFondo;
            Contorno = HacerContorno(d, simple, sinFondo);
            ContornoArte = sinFondo ? HacerContorno(d, simple, false) : Contorno;
            Cortes.Add(Contorno);
            ConstruirResto(d, simple, sinFondo);
        }

        PointF[] HacerContorno(Diseno d, bool simple, bool sinFondo)
        {
            List<PointF> p = new List<PointF>();
            float r = Math.Min(T * 0.7f, 8f);
            p.Add(new PointF(a0, b0));
            // guardapolvo superior izquierdo
            if (!simple) { p.Add(new PointF(a0 + 1, b0 - DF)); p.Add(new PointF(a1 - DF * 0.35f, b0 - DF)); p.Add(new PointF(a1, b0 - 1.5f)); }
            if (TapaEnFrente)
            {
                // tapa unida al frente
                p.Add(new PointF(a1, b0 - D)); p.Add(new PointF(a1 + 1, b0 - D));
                Esquina(p, a1 + 1 + r, b0 - D - T + r, r, 180, 270);
                Esquina(p, a2 - 1 - r, b0 - D - T + r, r, 270, 360);
                p.Add(new PointF(a2 - 1, b0 - D)); p.Add(new PointF(a2, b0 - D));
            }
            else { p.Add(new PointF(a1, b0)); p.Add(new PointF(a2, b0)); }
            // guardapolvo superior derecho
            p.Add(new PointF(a2, b0 - 1.5f)); p.Add(new PointF(a2 + DF * 0.35f, b0 - DF)); p.Add(new PointF(a3 - 1, b0 - DF)); p.Add(new PointF(a3, b0 - 1.5f));
            if (d.Colgador)
            {
                // colgador: la trasera sigue hacia arriba con esquinas redondas
                float rc = Math.Min(8f, HT * 0.3f);
                p.Add(new PointF(a3, b0 - HT + rc));
                Esquina(p, a3 + rc, b0 - HT + rc, rc, 180, 270);
                Esquina(p, a4 - rc, b0 - HT + rc, rc, 270, 360);
                p.Add(new PointF(a4, b0));
            }
            else
            {
                p.Add(new PointF(a3, b0 - D)); p.Add(new PointF(a3 + 1, b0 - D));
                Esquina(p, a3 + 1 + r, b0 - D - T + r, r, 180, 270);
                Esquina(p, a4 - 1 - r, b0 - D - T + r, r, 270, 360);
                p.Add(new PointF(a4 - 1, b0 - D)); p.Add(new PointF(a4, b0 - D));
                p.Add(new PointF(a4, b0));
            }
            // solapa de pegado
            float gi = Math.Min(G * 0.8f, H * 0.1f);
            p.Add(new PointF(a5, b0 + gi)); p.Add(new PointF(a5, b1 - gi)); p.Add(new PointF(a4, b1));
            p.Add(new PointF(a3, b1));
            if (sinFondo)
            {
                // el fondo va como pieza aparte: abajo todo queda recto
                p.Add(new PointF(a0, b1)); p.Add(new PointF(a0, b0));
                return p.ToArray();
            }
            // guardapolvo inferior derecho
            if (simple) p.Add(new PointF(a2, b1));
            else { p.Add(new PointF(a3 - 1, b1 + DF)); p.Add(new PointF(a2 + DF * 0.35f, b1 + DF)); p.Add(new PointF(a2, b1 + 1.5f)); }
            // tapa inferior + lengüeta
            p.Add(new PointF(a2, b1 + D)); p.Add(new PointF(a2 - 1, b1 + D));
            Esquina(p, a2 - 1 - r, b1 + D + T - r, r, 0, 90);
            Esquina(p, a1 + 1 + r, b1 + D + T - r, r, 90, 180);
            p.Add(new PointF(a1 + 1, b1 + D)); p.Add(new PointF(a1, b1 + D));
            p.Add(new PointF(a1, b1 + 1.5f));
            // guardapolvo inferior izquierdo
            p.Add(new PointF(a1 - DF * 0.35f, b1 + DF)); p.Add(new PointF(a0 + 1, b1 + DF)); p.Add(new PointF(a0, b1));
            p.Add(new PointF(a0, b0));
            return p.ToArray();
        }

        void ConstruirResto(Diseno d, bool simple, bool sinFondo)
        {
            // ----- dobleces -----
            foreach (float x in new[] { a1, a2, a3, a4 }) Dobleces.Add(new[] { new PointF(x, b0), new PointF(x, b1) });
            if (!simple) Dobleces.Add(new[] { new PointF(a0, b0), new PointF(a1, b0) });
            Dobleces.Add(new[] { new PointF(a2, b0), new PointF(a3, b0) });
            if (TapaEnFrente)
            {
                Dobleces.Add(new[] { new PointF(a1, b0), new PointF(a2, b0) });
                Dobleces.Add(new[] { new PointF(a1 + 1, b0 - D), new PointF(a2 - 1, b0 - D) });
            }
            else
            {
                Dobleces.Add(new[] { new PointF(a3, b0), new PointF(a4, b0) });
                Dobleces.Add(new[] { new PointF(a3 + 1, b0 - D), new PointF(a4 - 1, b0 - D) });
            }
            if (!sinFondo)
            {
                Dobleces.Add(new[] { new PointF(a0, b1), new PointF(a1, b1) });
                Dobleces.Add(new[] { new PointF(a1, b1), new PointF(a2, b1) });
                if (!simple) Dobleces.Add(new[] { new PointF(a2, b1), new PointF(a3, b1) });
                Dobleces.Add(new[] { new PointF(a1 + 1, b1 + D), new PointF(a2 - 1, b1 + D) });
            }

            // ranura del colgador (tipo euro)
            if (d.Colgador)
                Cortes.Add(Ranura((a3 + a4) / 2, b0 - HT * 0.55f, Math.Min(30f, W * 0.35f), Math.Min(8f, HT * 0.25f)));

            // ----- ventanas -----
            float vTop = b0 + H * d.VentArriba, vBot = b1 - H * d.VentAbajo;
            if (Doble)
            {
                float hueco = W * 0.04f, l = W * d.VentLados;
                Ventana = RectangleF.FromLTRB(a1 + l, vTop, a1 + W / 2 - hueco / 2, vBot);
                Ventana2 = RectangleF.FromLTRB(a1 + W / 2 + hueco / 2, vTop, a2 - l, vBot);
                VentanaFrente = Ventana;
                FormaVentana f2 = d.Ventana == FormaVentana.Silueta ? FormaVentana.Redondeada : d.Ventana;
                VentanaPts = FormaPts(Ventana, f2);
                Ventana2Pts = FormaPts(Ventana2, f2);
                if (VentanaPts != null) { Cortes.Add(VentanaPts); Cortes.Add(Ventana2Pts); }
            }
            else
            {
                float vIzq = a1 + W * d.VentLados, vDer = a2 - W * d.VentLados;
                if (d.VentanaPos == PosVentana.Derecha) vDer = a2 + D * d.VentanaEnvuelve;
                if (d.VentanaPos == PosVentana.Izquierda) vIzq = a1 - D * d.VentanaEnvuelve;
                Ventana = RectangleF.FromLTRB(vIzq, vTop, vDer, vBot);
                VentanaFrente = RectangleF.Intersect(Ventana, Frente);
                if (d.Ventana == FormaVentana.Silueta)
                {
                    VentanaPts = Renderizador.SiluetaVentana(d, VentanaFrente, RectangleF.Inflate(Frente, -3, -3));
                    if (VentanaPts == null) VentanaPts = FormaPts(Ventana, FormaVentana.Redondeada);
                }
                else VentanaPts = FormaPts(Ventana, d.Ventana);
                if (VentanaPts != null) Cortes.Add(VentanaPts);
            }
            if (VentanaPts != null)
            {
                // los dobleces verticales no cruzan el hueco de la ventana
                List<PointF[]> nuevos = new List<PointF[]>();
                foreach (PointF[] dl in Dobleces)
                {
                    bool vertical = Math.Abs(dl[0].X - dl[1].X) < 0.01f;
                    if (vertical && dl[0].X > Ventana.Left + 0.01f && dl[0].X < Ventana.Right - 0.01f && dl[0].Y < Ventana.Bottom && dl[1].Y > Ventana.Top)
                    {
                        nuevos.Add(new[] { new PointF(dl[0].X, b0), new PointF(dl[0].X, Ventana.Top) });
                        nuevos.Add(new[] { new PointF(dl[0].X, Ventana.Bottom), new PointF(dl[0].X, b1) });
                    }
                    else nuevos.Add(dl);
                }
                Dobleces = nuevos;
            }
            if (d.VentanaSuperior)
            {
                VentanaSup = new RectangleF(Tapa.X + W * 0.15f, Tapa.Y + D * 0.2f, W * 0.7f, D * 0.6f);
                VentanaSupPts = FormaPts(VentanaSup, FormaVentana.Redondeada);
                Cortes.Add(VentanaSupPts);
            }
        }

        // Blíster: tarjeta doble (frente | trasera) con ranura para colgar y guía de la burbuja
        void ConstruirBlister(Diseno d)
        {
            Blister = true;
            D = 2f; T = 0; G = 0; DF = 0;
            a0 = 0; a1 = 0; a2 = W; a3 = W; a4 = 2 * W; a5 = 2 * W; b0 = 0; b1 = H;
            AnchoTotal = 2 * W; AltoTotal = H;
            Frente = new RectangleF(0, 0, W, H);
            Trasera = new RectangleF(W, 0, W, H);
            LadoIzq = LadoDer = Tapa = Fondo = Pegado = RectangleF.Empty;
            List<PointF> p = new List<PointF>();
            float r = Math.Min(5f, W * 0.06f);
            Esquina(p, r, r, r, 180, 270); Esquina(p, 2 * W - r, r, r, 270, 360);
            Esquina(p, 2 * W - r, H - r, r, 0, 90); Esquina(p, r, H - r, r, 90, 180);
            p.Add(p[0]);
            Contorno = p.ToArray();
            ContornoArte = Contorno;
            Cortes.Add(Contorno);
            Dobleces.Add(new[] { new PointF(W, 0), new PointF(W, H) });
            float ancho = Math.Min(26f, W * 0.34f), alto = Math.Min(7f, H * 0.06f), cy = Math.Max(alto, H * 0.065f);
            Cortes.Add(Ranura(W / 2, cy, ancho, alto));
            Cortes.Add(Ranura(W + W / 2, cy, ancho, alto));
            // burbuja (no se corta: es una guía)
            Ventana = RectangleF.FromLTRB(W * d.VentLados, H * d.VentArriba, W * (1 - d.VentLados), H * (1 - d.VentAbajo));
            VentanaFrente = Ventana;
            VentanaPts = FormaPts(Ventana, d.Ventana == FormaVentana.SinVentana || d.Ventana == FormaVentana.Silueta ? FormaVentana.Redondeada : d.Ventana);
            Guias.Add(VentanaPts);
        }

        static PointF[] Ranura(float cx, float cy, float ancho, float alto)
        {
            List<PointF> p = new List<PointF>();
            float rr = alto / 2;
            for (int i = 0; i <= 12; i++) { double a = Math.PI / 2 + Math.PI * i / 12; p.Add(new PointF(cx - ancho / 2 + rr + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr)); }
            for (int i = 0; i <= 12; i++) { double a = -Math.PI / 2 + Math.PI * i / 12; p.Add(new PointF(cx + ancho / 2 - rr + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr)); }
            p.Add(p[0]);
            return p.ToArray();
        }

        static void Esquina(List<PointF> p, float cx, float cy, float r, float desde, float hasta)
        {
            for (int i = 0; i <= 6; i++)
            {
                double a = (desde + (hasta - desde) * i / 6.0) * Math.PI / 180;
                p.Add(new PointF(cx + (float)(r * Math.Cos(a)), cy + (float)(r * Math.Sin(a))));
            }
        }

        public static PointF[] FormaPts(RectangleF v, FormaVentana f)
        {
            List<PointF> p = new List<PointF>();
            float m = Math.Min(v.Width, v.Height);
            float cx = v.X + v.Width / 2, cy = v.Y + v.Height / 2;
            switch (f)
            {
                case FormaVentana.SinVentana: return null;
                case FormaVentana.Rectangular:
                    p.Add(new PointF(v.Left, v.Top)); p.Add(new PointF(v.Right, v.Top)); p.Add(new PointF(v.Right, v.Bottom)); p.Add(new PointF(v.Left, v.Bottom)); break;
                case FormaVentana.EsquinasCortadas:
                    {
                        float c = m * 0.12f;
                        p.Add(new PointF(v.Left + c, v.Top)); p.Add(new PointF(v.Right - c, v.Top)); p.Add(new PointF(v.Right, v.Top + c));
                        p.Add(new PointF(v.Right, v.Bottom - c)); p.Add(new PointF(v.Right - c, v.Bottom)); p.Add(new PointF(v.Left + c, v.Bottom));
                        p.Add(new PointF(v.Left, v.Bottom - c)); p.Add(new PointF(v.Left, v.Top + c)); break;
                    }
                case FormaVentana.Arco:
                    {
                        float r = v.Width / 2;
                        float cya = v.Top + Math.Min(r, v.Height * 0.5f);
                        for (int i = 0; i <= 24; i++)
                        {
                            double a = Math.PI + Math.PI * i / 24.0;
                            p.Add(new PointF(v.Left + r + (float)(r * Math.Cos(a)), cya + (float)((cya - v.Top) * Math.Sin(a))));
                        }
                        p.Add(new PointF(v.Right, v.Bottom)); p.Add(new PointF(v.Left, v.Bottom)); break;
                    }
                case FormaVentana.Ovalo:
                    for (int i = 0; i < 64; i++) { double a = i * 2 * Math.PI / 64; p.Add(new PointF(cx + (float)Math.Cos(a) * v.Width / 2, cy + (float)Math.Sin(a) * v.Height / 2)); }
                    break;
                case FormaVentana.Hexagono:
                    {
                        float c = v.Width * 0.22f;
                        p.Add(new PointF(v.Left + c, v.Top)); p.Add(new PointF(v.Right - c, v.Top)); p.Add(new PointF(v.Right, cy));
                        p.Add(new PointF(v.Right - c, v.Bottom)); p.Add(new PointF(v.Left + c, v.Bottom)); p.Add(new PointF(v.Left, cy)); break;
                    }
                case FormaVentana.Estrella:
                    for (int i = 0; i < 10; i++)
                    {
                        double a = (-90 + i * 36) * Math.PI / 180;
                        float k = i % 2 == 0 ? 1f : 0.5f;
                        p.Add(new PointF(cx + (float)Math.Cos(a) * v.Width / 2 * k, cy + 0.06f * v.Height + (float)Math.Sin(a) * v.Height / 2 * k));
                    }
                    break;
                default: // Redondeada
                    {
                        float r = m * 0.08f;
                        Esquina(p, v.Left + r, v.Top + r, r, 180, 270); Esquina(p, v.Right - r, v.Top + r, r, 270, 360);
                        Esquina(p, v.Right - r, v.Bottom - r, r, 0, 90); Esquina(p, v.Left + r, v.Bottom - r, r, 90, 180); break;
                    }
            }
            p.Add(p[0]);
            return p.ToArray();
        }
    }

    // =====================================================================
    //  PATRONES DE FONDO
    // =====================================================================
    public static class Patrones
    {
        public static void Dibujar(Graphics g, RectangleF r, TipoPatron tipo, Color fondo, Color col, int semilla)
        {
            using (SolidBrush b = new SolidBrush(fondo)) g.FillRectangle(b, r);
            Random rnd = new Random(semilla);
            PointF c = new PointF(r.X + r.Width / 2, r.Y + r.Height * 0.45f);
            float diag = (float)Math.Sqrt(r.Width * r.Width + r.Height * r.Height);
            switch (tipo)
            {
                case TipoPatron.Solido: break;
                case TipoPatron.Degradado:
                    using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), fondo, col, 90f))
                        g.FillRectangle(lg, r);
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(c.X - diag * 0.5f, c.Y - diag * 0.5f, diag, diag);
                        using (PathGradientBrush pg = new PathGradientBrush(gp))
                        {
                            pg.CenterColor = Color.FromArgb(70, Color.White);
                            pg.SurroundColors = new[] { Color.FromArgb(0, Color.White) };
                            g.FillRectangle(pg, r);
                        }
                    }
                    break;
                case TipoPatron.Rayos:
                case TipoPatron.Velocidad:
                    {
                        int n = tipo == TipoPatron.Rayos ? 28 : 90;
                        using (SolidBrush b = new SolidBrush(col))
                            for (int i = 0; i < n; i++)
                            {
                                double a0 = i * 2 * Math.PI / n;
                                double w = tipo == TipoPatron.Rayos ? Math.PI / n : (0.2 + rnd.NextDouble() * 0.8) * Math.PI / n;
                                if (tipo == TipoPatron.Velocidad) a0 += rnd.NextDouble() * 0.05;
                                if (tipo == TipoPatron.Rayos || i % 1 == 0)
                                {
                                    float rin = tipo == TipoPatron.Velocidad ? diag * (0.12f + (float)rnd.NextDouble() * 0.15f) : 0;
                                    PointF[] pts = {
                                        new PointF(c.X + (float)(Math.Cos(a0) * rin), c.Y + (float)(Math.Sin(a0) * rin)),
                                        new PointF(c.X + (float)(Math.Cos(a0) * diag), c.Y + (float)(Math.Sin(a0) * diag)),
                                        new PointF(c.X + (float)(Math.Cos(a0 + w) * diag), c.Y + (float)(Math.Sin(a0 + w) * diag)) };
                                    g.FillPolygon(b, pts);
                                }
                            }
                        if (tipo == TipoPatron.Velocidad)
                            using (GraphicsPath gp = new GraphicsPath())
                            {
                                gp.AddEllipse(c.X - diag * 0.3f, c.Y - diag * 0.3f, diag * 0.6f, diag * 0.6f);
                                using (PathGradientBrush pg = new PathGradientBrush(gp))
                                {
                                    pg.CenterColor = fondo; pg.SurroundColors = new[] { Color.FromArgb(0, fondo) };
                                    g.FillEllipse(pg, c.X - diag * 0.3f, c.Y - diag * 0.3f, diag * 0.6f, diag * 0.6f);
                                }
                            }
                        break;
                    }
                case TipoPatron.Semitono:
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        float s = 4f;
                        for (float y = r.Top; y < r.Bottom + s; y += s)
                            for (float x = r.Left + ((int)((y - r.Top) / s) % 2) * s / 2; x < r.Right + s; x += s)
                            {
                                float t = (x - r.Left) / r.Width * 0.6f + (y - r.Top) / r.Height * 0.4f;
                                float d = s * 0.85f * t;
                                if (d > 0.15f) g.FillEllipse(b, x - d / 2, y - d / 2, d, d);
                            }
                    }
                    break;
                case TipoPatron.Rayas:
                    using (Pen pen = new Pen(col, 5f))
                        for (float x = r.Left - r.Height; x < r.Right; x += 12f)
                            g.DrawLine(pen, x, r.Bottom, x + r.Height, r.Top);
                    break;
                case TipoPatron.Estrellas:
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        int n = (int)(r.Width * r.Height / 120);
                        for (int i = 0; i < n; i++)
                        {
                            float x = r.Left + (float)rnd.NextDouble() * r.Width, y = r.Top + (float)rnd.NextDouble() * r.Height;
                            float s = (float)(0.4 + Math.Pow(rnd.NextDouble(), 4) * 4.5);
                            if (s > 2.2f) g.FillPolygon(b, Estrella(x, y, s, s * 0.42f, 5));
                            else g.FillEllipse(b, x - s / 4, y - s / 4, s / 2, s / 2);
                        }
                    }
                    break;
                case TipoPatron.Cuadricula:
                    using (Pen pen = new Pen(col, 0.6f))
                    {
                        float hz = r.Top + r.Height * 0.55f;
                        using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, hz - r.Y + 2), fondo, Color.FromArgb(120, col), 90f))
                            g.FillRectangle(lg, r.X, r.Y, r.Width, hz - r.Y);
                        for (int i = -20; i <= 20; i++)
                            g.DrawLine(pen, c.X + i * 4, hz, c.X + i * r.Width * 0.18f, r.Bottom);
                        float y = hz; float paso = 1.5f;
                        while (y < r.Bottom) { g.DrawLine(pen, r.Left, y, r.Right, y); y += paso; paso *= 1.35f; }
                    }
                    break;
                case TipoPatron.Hexagonos:
                    using (Pen pen = new Pen(col, 0.8f))
                    {
                        float s = 6f, hh = s * (float)Math.Sqrt(3);
                        for (float y = r.Top - hh; y < r.Bottom + hh; y += hh)
                            for (int i = 0; ; i++)
                            {
                                float x = r.Left - s + i * s * 1.5f;
                                if (x > r.Right + s) break;
                                float yy = y + (i % 2) * hh / 2;
                                g.DrawPolygon(pen, Estrella(x, yy, s, s, 3, 0));
                            }
                    }
                    break;
                case TipoPatron.Pixeles:
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        float s = 5f;
                        for (float y = r.Top; y < r.Bottom; y += s)
                            for (float x = r.Left; x < r.Right; x += s)
                                if (rnd.NextDouble() < 0.18 + 0.3 * (y - r.Top) / r.Height) g.FillRectangle(b, x, y, s, s);
                    }
                    break;
                case TipoPatron.Burbujas:
                    {
                        int n = (int)(r.Width * r.Height / 260);
                        for (int i = 0; i < n; i++)
                        {
                            float x = r.Left + (float)rnd.NextDouble() * r.Width, y = r.Top + (float)rnd.NextDouble() * r.Height;
                            float s = 2 + (float)rnd.NextDouble() * 12;
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(60 + rnd.Next(120), col)))
                                g.FillEllipse(b, x - s / 2, y - s / 2, s, s);
                        }
                        break;
                    }
                case TipoPatron.Petalos:
                    {
                        int n = (int)(r.Width * r.Height / 220);
                        for (int i = 0; i < n; i++)
                        {
                            float x = r.Left + (float)rnd.NextDouble() * r.Width, y = r.Top + (float)rnd.NextDouble() * r.Height;
                            float s = 2.5f + (float)rnd.NextDouble() * 4;
                            GraphicsState st = g.Save();
                            g.TranslateTransform(x, y); g.RotateTransform(rnd.Next(360));
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(150 + rnd.Next(100), col)))
                                g.FillEllipse(b, -s, -s / 2.4f, s * 2, s / 1.2f);
                            g.Restore(st);
                        }
                        break;
                    }
                case TipoPatron.Telarana:
                    using (Pen pen = new Pen(col, 0.6f))
                    {
                        PointF o = new PointF(r.Right, r.Top);
                        int rad = 14;
                        for (int i = 0; i <= rad; i++)
                        {
                            double a = Math.PI / 2 + i * (Math.PI / 2) / rad;
                            g.DrawLine(pen, o, new PointF(o.X + (float)Math.Cos(a) * diag, o.Y + (float)Math.Sin(a) * diag));
                        }
                        for (float d = 8; d < diag; d += 9 + d * 0.12f)
                        {
                            List<PointF> pts = new List<PointF>();
                            for (int i = 0; i <= rad; i++)
                            {
                                double a = Math.PI / 2 + i * (Math.PI / 2) / rad;
                                float dd = d * (i % 2 == 0 ? 1f : 0.93f);
                                pts.Add(new PointF(o.X + (float)Math.Cos(a) * dd, o.Y + (float)Math.Sin(a) * dd));
                            }
                            g.DrawCurve(pen, pts.ToArray(), 0.3f);
                        }
                    }
                    break;
                case TipoPatron.Ondas:
                    using (Pen pen = new Pen(col, 1.6f))
                        for (float y = r.Top - 10; y < r.Bottom + 10; y += 7)
                        {
                            List<PointF> pts = new List<PointF>();
                            for (float x = r.Left - 5; x <= r.Right + 5; x += 3)
                                pts.Add(new PointF(x, y + (float)Math.Sin(x * 0.18 + y * 0.05) * 2.4f));
                            g.DrawLines(pen, pts.ToArray());
                        }
                    break;
                case TipoPatron.Circuito:
                    using (Pen pen = new Pen(Color.FromArgb(170, col), 0.6f))
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        int n = (int)(r.Width * r.Height / 90);
                        for (int i = 0; i < n; i++)
                        {
                            float x = r.Left + (float)Math.Round(rnd.NextDouble() * r.Width / 4) * 4;
                            float y = r.Top + (float)Math.Round(rnd.NextDouble() * r.Height / 4) * 4;
                            float l = 4 + rnd.Next(4) * 4;
                            PointF a = new PointF(x, y), bb = rnd.Next(2) == 0 ? new PointF(x + l, y) : new PointF(x, y + l);
                            PointF cc = new PointF(bb.X + 3, bb.Y + 3);
                            g.DrawLines(pen, new[] { a, bb, cc });
                            g.FillEllipse(b, cc.X - 0.8f, cc.Y - 0.8f, 1.6f, 1.6f);
                        }
                    }
                    break;
                case TipoPatron.Llamas:
                    {
                        for (int capa = 0; capa < 3; capa++)
                        {
                            List<PointF> pts = new List<PointF>();
                            pts.Add(new PointF(r.Left, r.Bottom));
                            float alt = r.Height * (0.55f - capa * 0.15f);
                            for (float x = r.Left; x <= r.Right + 6; x += 6)
                            {
                                float h = alt * (0.6f + (float)rnd.NextDouble() * 0.6f);
                                pts.Add(new PointF(x, r.Bottom - h * 0.6f));
                                pts.Add(new PointF(x + 3, r.Bottom - h));
                            }
                            pts.Add(new PointF(r.Right, r.Bottom));
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(90 + capa * 60, col)))
                                g.FillPolygon(b, pts.ToArray());
                        }
                        break;
                    }
                case TipoPatron.Lunares:
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        float s = 9f; int fila = 0;
                        for (float y = r.Top - s; y < r.Bottom + s; y += s * 0.8f, fila++)
                            for (float x = r.Left - s + (fila % 2) * s / 2; x < r.Right + s; x += s)
                                g.FillEllipse(b, x - 2.2f, y - 2.2f, 4.4f, 4.4f);
                    }
                    break;
                case TipoPatron.Cuadros:
                    using (SolidBrush b = new SolidBrush(col))
                    {
                        float s = 7f;
                        for (int fy = 0; r.Top + fy * s < r.Bottom; fy++)
                            for (int fx = 0; r.Left + fx * s < r.Right; fx++)
                                if ((fx + fy) % 2 == 0) g.FillRectangle(b, r.Left + fx * s, r.Top + fy * s, s, s);
                    }
                    break;
                case TipoPatron.Diagonal:
                    using (SolidBrush b = new SolidBrush(col))
                        g.FillPolygon(b, new[] { new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Top + r.Height * 0.3f), new PointF(r.Right, r.Bottom) });
                    using (Pen p = new Pen(Color.FromArgb(120, Color.White), 1.2f))
                        g.DrawLine(p, r.Left, r.Bottom - r.Height * 0.06f, r.Right, r.Top + r.Height * 0.24f);
                    break;
                case TipoPatron.Confeti:
                    {
                        int n = (int)(r.Width * r.Height / 45);
                        for (int i = 0; i < n; i++)
                        {
                            float x = r.Left + (float)rnd.NextDouble() * r.Width, y = r.Top + (float)rnd.NextDouble() * r.Height;
                            GraphicsState st = g.Save();
                            g.TranslateTransform(x, y); g.RotateTransform(rnd.Next(360));
                            Color cc = rnd.Next(3) == 0 ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(150 + rnd.Next(100), col);
                            using (SolidBrush b = new SolidBrush(cc))
                            {
                                if (rnd.Next(2) == 0) g.FillRectangle(b, -1.6f, -0.6f, 3.2f, 1.2f);
                                else g.FillEllipse(b, -0.9f, -0.9f, 1.8f, 1.8f);
                            }
                            g.Restore(st);
                        }
                        break;
                    }
            }
        }

        public static PointF[] Estrella(float cx, float cy, float r1, float r2, int puntas, float giro = -90)
        {
            PointF[] p = new PointF[puntas * 2];
            for (int i = 0; i < p.Length; i++)
            {
                double a = (giro + i * 180.0 / puntas) * Math.PI / 180;
                float r = i % 2 == 0 ? r1 : r2;
                p[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
            }
            return p;
        }
    }

    // =====================================================================
    //  VISTA 3D (proyección ortográfica con caras texturizadas)
    // =====================================================================
    public static class Vista3D
    {
        struct V3 { public float X, Y, Z; public V3(float x, float y, float z) { X = x; Y = y; Z = z; } }

        class Camara
        {
            public double cy, sy, cp, sp; public float esc, oy; public PointF centro;
            public V3 Rot(V3 v)
            {
                double x1 = v.X * cy + v.Z * sy, z1 = -v.X * sy + v.Z * cy;
                double y2 = v.Y * cp - z1 * sp, z2 = v.Y * sp + z1 * cp;
                return new V3((float)x1, (float)y2, (float)z2);
            }
            public PointF Proy(V3 v) { V3 r = Rot(new V3(v.X, v.Y - oy, v.Z)); return new PointF(centro.X + r.X * esc, centro.Y - r.Y * esc); }
        }

        static Camara Preparar(Rectangle area, Troquel t, float yaw, float pitch, float zoom)
        {
            float W = t.W / 2, H = t.H / 2, D = t.D / 2, HT = t.HT;
            Camara c = new Camara();
            c.cy = Math.Cos(yaw * Math.PI / 180); c.sy = Math.Sin(yaw * Math.PI / 180);
            c.cp = Math.Cos(pitch * Math.PI / 180); c.sp = Math.Sin(pitch * Math.PI / 180);
            c.oy = HT / 2;
            float hh = H + HT / 2;
            float rad = (float)Math.Sqrt(W * W + hh * hh + D * D);
            c.esc = Math.Min(area.Width, area.Height) * 0.42f / rad * zoom;
            c.centro = new PointF(area.X + area.Width / 2f, area.Y + area.Height / 2f);
            return c;
        }

        /// Rectángulo que ocupa la caja en pantalla (para acomodar varias cajas en un mockup)
        public static RectangleF Limites(Rectangle area, Troquel t, float yaw, float pitch, float zoom)
        {
            Camara c = Preparar(area, t, yaw, pitch, zoom);
            float W = t.W / 2, H = t.H / 2, D = t.D / 2;
            List<PointF> pts = new List<PointF>();
            foreach (float x in new[] { -W, W }) foreach (float y in new[] { -H, H + t.HT }) foreach (float z in new[] { -D, D }) pts.Add(c.Proy(new V3(x, y, z)));
            return RectangleF.FromLTRB(pts.Min(q => q.X), pts.Min(q => q.Y), pts.Max(q => q.X), pts.Max(q => q.Y));
        }

        public static void Dibujar(Graphics g, Rectangle area, Bitmap tex, float texPxMm, Troquel t, float yaw, float pitch, float zoom, bool rapido = false, bool sombra = true)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = rapido ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = rapido ? PixelOffsetMode.HighSpeed : PixelOffsetMode.HighQuality;
            g.CompositingQuality = rapido ? CompositingQuality.HighSpeed : CompositingQuality.HighQuality;
            float W = t.W / 2, H = t.H / 2, D = t.D / 2, HT = t.HT;
            Camara cam = Preparar(area, t, yaw, pitch, zoom);
            Func<V3, PointF> proy = cam.Proy;

            if (sombra)
            {
                PointF piso = proy(new V3(0, -H, 0));
                using (GraphicsPath sp2 = new GraphicsPath())
                {
                    float rx = (float)Math.Sqrt(W * W + D * D) * cam.esc * 1.25f, ry = rx * 0.26f;
                    sp2.AddEllipse(piso.X - rx, piso.Y - ry, rx * 2, ry * 2);
                    using (PathGradientBrush pg = new PathGradientBrush(sp2))
                    {
                        pg.CenterColor = Color.FromArgb(130, 0, 0, 0); pg.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                        g.FillPath(pg, sp2);
                    }
                }
            }

            RectangleF srcTapa = t.Tapa;
            V3 tTL, tTR, tBL;
            if (t.TapaEnFrente) { tTL = new V3(-W, H, -D); tTR = new V3(W, H, -D); tBL = new V3(-W, H, D); }
            else { tTL = new V3(W, H, D); tTR = new V3(-W, H, D); tBL = new V3(W, H, -D); }

            List<Tuple<RectangleF, V3, V3, V3, V3>> caras = new List<Tuple<RectangleF, V3, V3, V3, V3>>
            {
                Tuple.Create(t.Frente,  new V3(-W, H, D),  new V3(W, H, D),   new V3(-W, -H, D),  new V3(0, 0, 1)),
                Tuple.Create(t.LadoDer, new V3(W, H, D),   new V3(W, H, -D),  new V3(W, -H, D),   new V3(1, 0, 0)),
                Tuple.Create(t.Trasera, new V3(W, H, -D),  new V3(-W, H, -D), new V3(W, -H, -D),  new V3(0, 0, -1)),
                Tuple.Create(t.LadoIzq, new V3(-W, H, -D), new V3(-W, H, D),  new V3(-W, -H, -D), new V3(-1, 0, 0)),
                Tuple.Create(srcTapa,   tTL, tTR, tBL, new V3(0, 1, 0)),
                Tuple.Create(t.Fondo,   new V3(-W, -H, D), new V3(W, -H, D),  new V3(-W, -H, -D), new V3(0, -1, 0)),
            };

            // colgador: cartón vertical sobre la trasera
            Tuple<RectangleF, V3, V3, V3, V3> colg = HT > 0 ? Tuple.Create(t.Colgador, new V3(W, H + HT, -D), new V3(-W, H + HT, -D), new V3(W, H, -D), new V3(0, 0, -1)) : null;
            bool colgVisible = colg != null && cam.Rot(colg.Item5).Z > 0.001f;
            if (colg != null && !colgVisible) Cara(g, tex, texPxMm, cam, colg, true);
            foreach (var c in caras)
                if (cam.Rot(c.Item5).Z > 0.001f) Cara(g, tex, texPxMm, cam, c, false);
            if (colg != null && colgVisible) Cara(g, tex, texPxMm, cam, colg, false);
        }

        static void Cara(Graphics g, Bitmap tex, float texPxMm, Camara cam, Tuple<RectangleF, V3, V3, V3, V3> c, bool reverso)
        {
            PointF tl = cam.Proy(c.Item2), tr = cam.Proy(c.Item3), bl = cam.Proy(c.Item4);
            PointF br = new PointF(tr.X + bl.X - tl.X, tr.Y + bl.Y - tl.Y);
            PointF[] quad = { tl, tr, br, bl };
            if (reverso || c.Item1.Width <= 0.01f || c.Item1.Height <= 0.01f)
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(226, 224, 220))) g.FillPolygon(sb, quad);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillPolygon(sb, quad);
                return;
            }
            RectangleF src = new RectangleF(c.Item1.X * texPxMm, c.Item1.Y * texPxMm, c.Item1.Width * texPxMm, c.Item1.Height * texPxMm);
            g.DrawImage(tex, new[] { tl, tr, bl }, src, GraphicsUnit.Pixel);
            V3 luz = new V3(-0.4f, 0.7f, 0.6f);
            float l = c.Item5.X * luz.X + c.Item5.Y * luz.Y + c.Item5.Z * luz.Z;
            int alfa = (int)Math.Max(0, Math.Min(90, (0.75f - l) * 75));
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(alfa, 0, 0, 0))) g.FillPolygon(sb, quad);
            using (LinearGradientBrush lg = new LinearGradientBrush(tl, br.X == tl.X && br.Y == tl.Y ? new PointF(tl.X + 1, tl.Y + 1) : br, Color.FromArgb(28, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
                g.FillPolygon(lg, quad);
            using (Pen p = new Pen(Color.FromArgb(40, 255, 255, 255), 1f)) g.DrawLine(p, tl, tr);
        }
    }
}
