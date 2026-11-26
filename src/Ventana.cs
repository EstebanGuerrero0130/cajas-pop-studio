using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CajasPop
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "errores.log"), DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n"); } catch { }
                MessageBox.Show("Ocurrió un error, pero la app sigue funcionando:\n\n" + e.Exception.Message, "Cajas Pop Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Tema.E = g.DpiX / 96f;
            Fuentes.Cargar(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fuentes"));
            if (args.Length >= 2 && args[0] == "--prueba") { Prueba(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--prueba2") { Prueba2(args[1]); return; }
            Principal p = new Principal();
            if (args.Length >= 2 && args[0] == "--captura") { p.Capturas(args[1]); Application.Run(p); return; }
            if (args.Length > 0 && File.Exists(args[0])) p.AbrirProyecto(args[0]);
            Application.Run(p);
        }

        // Prueba de las funciones nuevas (cajas especiales, efectos, mockups, video)
        static void Prueba2(string carpeta)
        {
            Directory.CreateDirectory(carpeta);
            StringBuilder log = new StringBuilder();
            Action<string, Action> paso = (nombre, a) =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                try { a(); log.AppendLine("OK   " + nombre + " (" + sw.ElapsedMilliseconds + " ms)"); }
                catch (Exception ex) { log.AppendLine("FALLO " + nombre + ": " + ex); }
            };
            byte[] pj;
            using (Bitmap b = new Bitmap(300, 420))
            using (Graphics g = Graphics.FromImage(b))
            using (MemoryStream ms = new MemoryStream())
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.SaddleBrown, 40, 10, 220, 200); g.FillEllipse(Brushes.PeachPuff, 55, 40, 190, 170);
                g.FillEllipse(Brushes.Black, 100, 110, 30, 34); g.FillEllipse(Brushes.Black, 170, 110, 30, 34);
                g.FillRectangle(Brushes.Firebrick, 90, 210, 120, 160); g.FillRectangle(Brushes.Gold, 130, 240, 40, 40);
                g.FillRectangle(Brushes.Firebrick, 40, 220, 50, 25); g.FillRectangle(Brushes.Firebrick, 210, 220, 50, 25);
                b.Save(ms, System.Drawing.Imaging.ImageFormat.Png); pj = ms.ToArray();
            }
            Func<Diseno> nueva = () => { Diseno x = new Diseno(); x.Nombre = "IRON MAN"; x.Franquicia = "MARVEL"; x.Numero = "28"; x.ImgPersonaje = pj; return x; };
            Action<Diseno, string> plano = (x, n) => { using (Bitmap b = Renderizador.Plano(x, 3f, true, true)) b.Save(Path.Combine(carpeta, n + ".png")); };
            Action<Diseno, string> tresD = (x, n) =>
            {
                Troquel t = new Troquel(x);
                using (Bitmap tex = Renderizador.Plano(x, 6f, true, false))
                using (Bitmap b = new Bitmap(800, 800))
                using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(24, 24, 30)); Vista3D.Dibujar(g, new Rectangle(0, 0, 800, 800), tex, 6f, t, -30, 14, 1); b.Save(Path.Combine(carpeta, n + ".png")); }
            };

            paso("colgador", () => { Diseno x = nueva(); x.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Colgador)); plano(x, "colgador-plano"); tresD(x, "colgador-3d"); Exportar.Svg(x, Path.Combine(carpeta, "colgador.svg"), false); });
            paso("doble", () => { Diseno x = nueva(); x.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Ventanas == PosVentana.Doble)); x.Nombre2 = "HULK"; plano(x, "doble-plano"); tresD(x, "doble-3d"); });
            paso("blister", () => { Diseno x = nueva(); x.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Producto == Producto.Blister)); plano(x, "blister-plano"); tresD(x, "blister-3d"); });
            paso("silueta", () => { Diseno x = nueva(); x.Ventana = FormaVentana.Silueta; plano(x, "silueta-plano"); tresD(x, "silueta-3d"); });
            paso("formas", () => { foreach (FormaVentana f in new[] { FormaVentana.Ovalo, FormaVentana.Hexagono, FormaVentana.Estrella }) { Diseno x = nueva(); x.Ventana = f; plano(x, "forma-" + f); } });
            paso("efectos y libres", () =>
            {
                Diseno x = nueva();
                x.Estilo.EfectoNombre = EfectoTexto.Metalico; x.Estilo.EfectoFranquicia = EfectoTexto.Neon;
                x.Libres.Add(new ElementoLibre { Texto = "EDICIÓN LIMITADA 1/100", Efecto = EfectoTexto.Sombra3D, Y = 0.18f, Rotacion = -8, Color = Color.Gold.ToArgb() });
                x.Libres.Add(new ElementoLibre { Texto = "¡NUEVO!", Panel = PanelCaja.Trasera, Efecto = EfectoTexto.Degradado, Y = 0.92f, Color2 = Color.Purple.ToArgb() });
                x.Libres.Add(new ElementoLibre { EsImagen = true, Imagen = pj, Panel = PanelCaja.LadoDer, Ancho = 0.5f, Y = 0.35f });
                plano(x, "efectos-libres");
                string rp = Path.Combine(carpeta, "libres.cajapop"); x.Guardar(rp);
                Diseno y = Diseno.Abrir(rp);
                if (y.Libres.Count != 3 || y.Libres[2].Imagen == null || y.Estilo.EfectoNombre != EfectoTexto.Metalico) throw new Exception("no se guardaron los elementos libres");
            });
            paso("numeros", () =>
            {
                foreach (FormaNumero fo in Enum.GetValues(typeof(FormaNumero)))
                {
                    Diseno x = nueva(); x.NumForma = fo; x.NumPrefijo = fo == FormaNumero.Pildora ? "#" : ""; x.NumGrosor = 0.06f;
                    x.NumFondo = Color.Gold.ToArgb(); x.Lado = EstiloLado.NombreVertical;
                    using (Bitmap b = Renderizador.Miniatura(x, 300, 420)) b.Save(Path.Combine(carpeta, "numero-" + fo + ".png"));
                }
            });
            paso("letra por lugar", () =>
            {
                Diseno x = nueva();
                x.Ajuste("l.nombre").Fuente = "Creepster";
                x.Ajuste("t.franquicia").Fuente = "Pacifico";
                x.Ajuste("f.numero").Fuente = "Press Start 2P";
                plano(x, "letra-por-lugar");
                Diseno y = Diseno.Abrir(Path.Combine(carpeta, "libres.cajapop"));
                string rp = Path.Combine(carpeta, "letras.cajapop"); x.Guardar(rp);
                if (Diseno.Abrir(rp).Ajuste("l.nombre").Fuente != "Creepster") throw new Exception("no se guardó la letra por lugar");
            });
            paso("partes", () =>
            {
                Diseno x = nueva();
                foreach (TipoCaja tc in new[] { TipoCaja.Predeterminadas[0], TipoCaja.ParaFigura(12, 0, 0, false), TipoCaja.ParaFigura(12, 0, 0, true) })
                {
                    Diseno z = nueva(); z.AplicarTipoCaja(tc);
                    Troquel tz = new Troquel(z);
                    StringBuilder r = new StringBuilder(tc.ConMedidas() + string.Format(" (desplegada {0:0.0} x {1:0.0} cm) -> ", tz.AnchoTotal / 10, tz.AltoTotal / 10));
                    foreach (Papel p in Papel.Lista)
                    {
                        Diseno zz = Exportar.ParaDosPartes(z, p.W, p.H);
                        List<Exportar.Parte> ps = Exportar.Partes(zz, new Troquel(zz), p.W, p.H, Exportar.MargenCasa);
                        r.Append(p.Nombre + ": " + (ps == null ? "mosaico" : ps.Count + " partes") + (zz.GuardapolvoSimple ? " (1 aleta)" : "") + " | ");
                    }
                    log.AppendLine("     " + r);
                }
                Exportar.PdfCasa(new List<Diseno> { x }, Papel.Lista[2], true, Path.Combine(carpeta, "partes-tabloide.pdf"), null, false, 1);
                Diseno co = nueva(); co.AplicarTipoCaja(TipoCaja.ParaFigura(12, 0, 0, true));
                Exportar.PdfCasa(new List<Diseno> { co }, Papel.Lista[1], true, Path.Combine(carpeta, "compacta-oficio.pdf"), null, false, 1);
                Exportar.PdfCasa(new List<Diseno> { co }, Papel.Lista[0], true, Path.Combine(carpeta, "compacta-carta.pdf"), null, false, 1);
                int nh = 0;
                foreach (KeyValuePair<string, Bitmap> h in Exportar.VistaHojas(co, Papel.Lista[0], true, 4f))
                    using (h.Value) h.Value.Save(Path.Combine(carpeta, "vista-carta-" + (++nh) + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                Exportar.BaseInterna(co, Path.Combine(carpeta, "base.svg"));
                Diseno y = nueva(); y.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Nombre.StartsWith("Pocket")));
                Exportar.PdfCasa(new List<Diseno> { y }, Papel.Lista[0], true, Path.Combine(carpeta, "partes-pocket-carta.pdf"), null, false, 1);
            });
            paso("pdf acomodado", () =>
            {
                List<Diseno> l = new List<Diseno>();
                for (int i = 0; i < 3; i++) { Diseno x = nueva(); x.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Nombre.StartsWith("Mini"))); x.Nombre = "MINI " + i; l.Add(x); }
                Exportar.PdfCasa(l, Papel.Lista[0], true, Path.Combine(carpeta, "acomodado.pdf"), null, true, 2);
            });
            paso("pdf cmyk", () => Exportar.PdfImprenta(new List<Diseno> { nueva() }, Path.Combine(carpeta, "cmyk.pdf"), null, true));
            paso("print&cut", () => { Diseno x = nueva(); x.AplicarTipoCaja(TipoCaja.Predeterminadas.First(z => z.Nombre.StartsWith("Mini"))); Exportar.PrintAndCut(x, Path.Combine(carpeta, "printcut.pdf")); });
            paso("stickers con corte", () => { Diseno x = nueva(); x.StickerPjCm = 6; Exportar.StickersConCorte(x, Path.Combine(carpeta, "stickers-corte.pdf")); });
            paso("mockups", () =>
            {
                for (int e = 0; e < 4; e++)
                {
                    List<Diseno> l = new List<Diseno>();
                    for (int i = 0; i < (e == 0 ? 3 : 1); i++) { Diseno x = nueva(); x.Estilo = Estilo.Predeterminados[i * 7].Clonar(); l.Add(x); }
                    using (Bitmap b = Exportar.Mockup(l, e, null, 1200, 1200, -28, 10)) b.Save(Path.Combine(carpeta, "mockup-" + e + ".png"));
                }
            });
            paso("gif", () => Exportar.VideoGiratorio(nueva(), Path.Combine(carpeta, "giro.gif"), 2, null, null));
            paso("mp4", () => Exportar.VideoGiratorio(nueva(), Path.Combine(carpeta, "giro.mp4"), 2, null, null));
            File.WriteAllText(Path.Combine(carpeta, "resultado.txt"), log.ToString());
        }

        // Exporta ejemplos de todos los formatos (verificación sin interfaz)
        static void Prueba(string carpeta)
        {
            Directory.CreateDirectory(carpeta);
            Diseno d = new Diseno();
            d.Nombre = "GOKU"; d.Franquicia = "DRAGON BALL Z"; d.Numero = "615"; d.MostrarSticker = true;
            foreach (int i in new[] { 0, 4, 11, 20 })
            {
                d.Estilo = Estilo.Predeterminados[i].Clonar();
                using (Bitmap b = Renderizador.Plano(d, 3f, false, true)) b.Save(Path.Combine(carpeta, "plano-" + i + ".png"));
            }
            d.Estilo = Estilo.Predeterminados[0].Clonar();
            using (Bitmap tex = Renderizador.Plano(d, 8f, true, false))
            using (Bitmap b = new Bitmap(900, 900))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(20, 20, 24));
                Vista3D.Dibujar(g, new Rectangle(0, 0, 900, 900), tex, 8f, new Troquel(d), -32, 16, 1);
                b.Save(Path.Combine(carpeta, "vista3d.png"));
            }
            // ventana a la derecha + sticker explosión + personaje de prueba
            using (Bitmap pjb = new Bitmap(300, 420))
            using (Graphics gp = Graphics.FromImage(pjb))
            using (MemoryStream ms = new MemoryStream())
            {
                gp.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                gp.FillEllipse(Brushes.SaddleBrown, 40, 10, 220, 200); gp.FillEllipse(Brushes.PeachPuff, 55, 40, 190, 170);
                gp.FillEllipse(Brushes.Black, 100, 110, 30, 34); gp.FillEllipse(Brushes.Black, 170, 110, 30, 34);
                gp.FillRectangle(Brushes.Firebrick, 90, 210, 120, 160); gp.FillRectangle(Brushes.Gold, 130, 240, 40, 40);
                pjb.Save(ms, System.Drawing.Imaging.ImageFormat.Png); d.ImgPersonaje = ms.ToArray();
            }
            Diseno d2 = d.Clonar();
            d2.Estilo = Estilo.Predeterminados[0].Clonar();
            d2.Nombre = "IRON MAN"; d2.Franquicia = "MARVEL"; d2.Numero = "28";
            d2.VentanaPos = PosVentana.Derecha; d2.VentLados = 0.06f; d2.StickerForma = FormaSticker.Explosion; d2.Sticker = "CHASE"; d2.Sticker2 = "EDICIÓN LIMITADA";
            d2.ColeccionTrasera = true;
            using (Bitmap b = Renderizador.Plano(d2, 3f, true, true)) b.Save(Path.Combine(carpeta, "plano-derecha.png"));
            using (Bitmap tex = Renderizador.Plano(d2, 8f, true, false))
            using (Bitmap b = new Bitmap(900, 900))
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(20, 20, 24));
                Vista3D.Dibujar(g, new Rectangle(0, 0, 900, 900), tex, 8f, new Troquel(d2), -30, 14, 1);
                b.Save(Path.Combine(carpeta, "vista3d-derecha.png"));
            }
            // fondo blanco -> quitar fondo -> borde sticker
            using (Bitmap conFondo = new Bitmap(300, 420))
            using (Graphics gf = Graphics.FromImage(conFondo))
            using (MemoryStream ms2 = new MemoryStream())
            {
                gf.Clear(Color.White); gf.DrawImage(Renderizador.Img(d.ImgPersonaje), 0, 0);
                conFondo.Save(ms2, System.Drawing.Imaging.ImageFormat.Png);
                Diseno d3 = d2.Clonar();
                d3.ImgPersonaje = Renderizador.QuitarFondo(ms2.ToArray(), 60);
                d3.BordeBlanco = true; d3.BordeGrosor = 0.04f;
                Stopwatch cr = Stopwatch.StartNew();
                Renderizador.Personaje(d3);
                long t1 = cr.ElapsedMilliseconds;
                d3.BordeGrosor = 0.06f; cr.Restart();
                Renderizador.Personaje(d3);
                File.WriteAllText(Path.Combine(carpeta, "tiempos.txt"), "borde primera vez: " + t1 + " ms, cambiar grosor: " + cr.ElapsedMilliseconds + " ms");
                d3.Ajuste("f.franquicia").Y = 6; d3.Ajuste("f.franquicia").Escala = 0.7f; d3.Ajuste("t.barras").Visible = false;
                string rp = Path.Combine(carpeta, "capas.cajapop");
                d3.Guardar(rp);
                Diseno d4 = Diseno.Abrir(rp);
                File.AppendAllText(Path.Combine(carpeta, "tiempos.txt"), "\r\ncapas reabiertas: franquicia Y=" + d4.Ajuste("f.franquicia").Y + " escala=" + d4.Ajuste("f.franquicia").Escala +
                    " barras visible=" + d4.Ajuste("t.barras").Visible + " borde=" + d4.BordeBlanco + " ventana=" + d4.VentanaPos + " imagen=" + (d4.ImgPersonaje != null));
                Exportar.StickerPersonaje(d3, Path.Combine(carpeta, "sticker-personaje.png"));
                Exportar.StickerPersonaje(d3, Path.Combine(carpeta, "sticker-personaje.pdf"));
                using (Bitmap b = Renderizador.Plano(d3, 3f, true, false)) b.Save(Path.Combine(carpeta, "plano-borde.png"));
            }
            Exportar.Acetato(d2, Path.Combine(carpeta, "acetato.pdf"));
            Exportar.Acetato(d2, Path.Combine(carpeta, "acetato.svg"));
            Exportar.BaseInterna(d2, Path.Combine(carpeta, "base.pdf"));
            Exportar.Imagen3D(d2, -30, 14, Path.Combine(carpeta, "imagen3d.png"), true);
            d2.StickerPos = PosSticker.SobreVentana;
            Exportar.HojaStickers(d2, Path.Combine(carpeta, "stickers.png"));
            Exportar.PdfCasa(new List<Diseno> { d }, Papel.Lista[0], true, Path.Combine(carpeta, "casa-carta.pdf"), null);
            Exportar.PdfImprenta(new List<Diseno> { d }, Path.Combine(carpeta, "imprenta.pdf"), null);
            Exportar.Svg(d, Path.Combine(carpeta, "corte.svg"), false);
            Exportar.Dxf(d, Path.Combine(carpeta, "corte.dxf"));
            string ruta = Path.Combine(carpeta, "proyecto.cajapop");
            d.Guardar(ruta);
            Diseno r = Diseno.Abrir(ruta);
            File.WriteAllText(Path.Combine(carpeta, "ok.txt"), "proyecto reabierto: " + r.Nombre + " / " + r.Estilo.Nombre);
        }
    }

    class Lienzo : Panel
    {
        public Lienzo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }
    }

    // Tarjeta de estilo para la galería
    class EstiloCard : Base
    {
        public Image Mini; public bool Activo; public Estilo Est;
        public EstiloCard(Estilo e, Image mini, bool activo, int w, int h)
        {
            Est = e; Mini = mini; Activo = activo; Text = e.Nombre; Size = new Size(w, h); Cursor = Cursors.Hand; Font = Tema.F(8.5f);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int lbl = Tema.S(24);
            RectangleF r = new RectangleF(Tema.S(3), Tema.S(3), Width - Tema.S(6), Height - lbl - Tema.S(6));
            if (Mini != null)
                using (GraphicsPath gp = Tema.Redondo(r, Tema.S(10)))
                using (TextureBrush tb = new TextureBrush(Mini, WrapMode.Clamp))
                {
                    tb.TranslateTransform(r.X, r.Y);
                    tb.ScaleTransform(r.Width / Mini.Width, r.Height / Mini.Height);
                    g.FillPath(tb, gp);
                }
            else Tema.Relleno(g, r, Tema.S(10), Tema.Campo);
            if (Activo || hover)
                using (GraphicsPath gp = Tema.Redondo(RectangleF.Inflate(r, Tema.S(1.5f), Tema.S(1.5f)), Tema.S(11)))
                using (Pen p = new Pen(Activo ? Tema.Acento : Tema.Borde, Tema.S(Activo ? 2.5f : 1.5f)))
                    g.DrawPath(p, gp);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush b = new SolidBrush(Activo ? Tema.Texto : Tema.Tenue))
            using (StringFormat sf = Tema.Centro())
                g.DrawString(Text, Font, b, new RectangleF(0, Height - lbl, Width, lbl), sf);
        }
    }

    public class Principal : Form
    {
        Diseno d = new Diseno();
        string rutaProyecto;
        Lienzo lienzo;
        FlowLayoutPanel editor;
        Rotulo tituloSec, descSec;
        List<NavBtn> nav = new List<NavBtn>();
        int seccion;
        bool modo3D = true;
        float yaw = -30, pitch = 14, zoom3D = 1f, zoomPlano = 1f;
        PointF pan;
        Bitmap cachePlano, tex3D, hq3D;
        string claveHq;
        Timer timer = new Timer { Interval = 420 };          // render de alta calidad (al dejar de editar)
        Timer timerRapido = new Timer { Interval = 35 };     // render rápido mientras editas
        Timer timerInter = new Timer { Interval = 260 };     // fin de giro / zoom
        Timer timerMinis = new Timer { Interval = 10 };      // miniaturas de estilos en segundo plano
        Queue<EstiloCard> minisPendientes = new Queue<EstiloCard>();
        bool interactuando, texAlta;
        Bitmap fondoLienzo;
        Point ultimo; bool arrastrando;
        string catEstilos = "Todos";
        int papelSel;
        bool lineasPdf = true;
        string toast; DateTime toastHasta; string ultimaRuta; Timer timerToast = new Timer { Interval = 250 };
        Dictionary<string, Bitmap> minis = new Dictionary<string, Bitmap>();
        string claveMinis;
        Tarjeta grupo;

        int S(float v) { return Tema.S(v); }
        int AnchoTarjeta { get { return S(352); } }
        int AnchoInterno { get { return AnchoTarjeta - S(28); } }

        public Principal()
        {
            Text = "Cajas Pop Studio";
            BackColor = Tema.Fondo; ForeColor = Tema.Texto;
            Font = Tema.F(9.5f);
            Rectangle pant = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(S(1000), pant.Width), Math.Min(S(640), pant.Height));
            Size = new Size(Math.Min(S(1440), pant.Width), Math.Min(S(900), pant.Height));
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ConstruirUI();
            timer.Tick += (s, e) => { timer.Stop(); RegenerarCache(true); lienzo.Invalidate(); };
            timerRapido.Tick += (s, e) => { timerRapido.Stop(); RegenerarCache(false); lienzo.Invalidate(); lienzo.Update(); };
            timerInter.Tick += (s, e) => { timerInter.Stop(); interactuando = false; if (!modo3D) { timer.Stop(); timer.Start(); } lienzo.Invalidate(); };
            timerMinis.Tick += (s, e) =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                while (minisPendientes.Count > 0 && sw.ElapsedMilliseconds < 25)
                {
                    EstiloCard c = minisPendientes.Dequeue();
                    if (c.IsDisposed) continue;
                    Bitmap mini;
                    if (!minis.TryGetValue(c.Est.Nombre, out mini))
                    {
                        Diseno tmp = d.Clonar(); tmp.Estilo = c.Est.Clonar();
                        mini = Renderizador.Miniatura(tmp, (int)(c.Width * 1.5f), (int)((c.Height - S(30)) * 1.5f));
                        minis[c.Est.Nombre] = mini;
                    }
                    c.Mini = mini; c.Invalidate();
                }
                if (minisPendientes.Count == 0) timerMinis.Stop();
            };
            timerToast.Tick += (s, e) => { if (toast != null && DateTime.Now > toastHasta) { toast = null; timerToast.Stop(); lienzo.Invalidate(); } };
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.S) { Guardar(); e.Handled = true; }
                if (e.Control && e.KeyCode == Keys.O) { Abrir(); e.Handled = true; }
                if (e.Control && e.KeyCode == Keys.P) { Imprimir(new List<Diseno> { d }, false); e.Handled = true; }
                if (e.Control && !e.Shift && e.KeyCode == Keys.Z) { Deshacer(); e.Handled = true; e.SuppressKeyPress = true; }
                if (e.Control && (e.KeyCode == Keys.Y || (e.Shift && e.KeyCode == Keys.Z))) { Rehacer(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            timerHistorial.Tick += (s, e) => ConfirmarHistorial();
            timerAuto.Tick += (s, e) => { if (sucio) try { d.Guardar(Usuario.Autoguardado); } catch { } };
            timerAuto.Start();
            estadoActual = d.Clonar(); firmaActual = Firma(d);
            FormClosing += (s, e) =>
            {
                if (sucio)
                {
                    DialogResult r = MessageBox.Show(this, "¿Guardar los cambios antes de salir?", "Cajas Pop Studio", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                    if (r == DialogResult.Yes) { Guardar(); if (sucio) { e.Cancel = true; return; } }
                }
                if (!modoPrueba) try { if (File.Exists(Usuario.Autoguardado)) File.Delete(Usuario.Autoguardado); } catch { }
            };
            MostrarSeccion(0);
            RefrescarVista();
            Shown += (s, e) => { ArribaEditor(); if (!modoPrueba) OfrecerRecuperacion(); };
        }

        /// Recorre todas las secciones y guarda una captura de cada una (verificación de la interfaz)
        bool modoPrueba;

        public void Capturas(string carpeta)
        {
            modoPrueba = true; timerAuto.Stop();   // las pruebas nunca tocan el autoguardado del usuario
            Directory.CreateDirectory(carpeta);
            WindowState = FormWindowState.Normal; Size = new Size(1366, 740); StartPosition = FormStartPosition.Manual; Location = new Point(0, 0);
            Shown += (s, e) =>
            {
                WindowState = FormWindowState.Normal; Size = new Size(1366, 740); Location = new Point(0, 0);
                Timer t = new Timer { Interval = 700 };
                int paso = 0;
                t.Tick += (s2, e2) =>
                {
                    int sec = paso / 2;
                    try
                    {
                        if (paso % 2 == 0)
                        {
                            if (sec <= 9) MostrarSeccion(sec);
                            if (sec == 10) { segVista.Indice = 0; modo3D = false; RegenerarCache(); lienzo.Invalidate(); }
                        }
                        else
                            using (Bitmap b = new Bitmap(Width, Height))
                            {
                                DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                                b.Save(Path.Combine(carpeta, "seccion-" + sec + ".png"));
                            }
                    }
                    catch (Exception ex) { File.AppendAllText(Path.Combine(carpeta, "error.txt"), paso + ": " + ex + "\r\n"); }
                    paso++;
                    if (paso > 21) { t.Stop(); sucio = false; Close(); }
                };
                t.Start();
            };
        }

        // =================== historial: deshacer / rehacer ===================
        List<Diseno> deshacer = new List<Diseno>(), rehacer = new List<Diseno>();
        Diseno estadoActual; string firmaActual;
        Timer timerHistorial = new Timer { Interval = 600 };
        Timer timerAuto = new Timer { Interval = 120000 };
        bool sucio;

        static string Firma(Diseno x)
        {
            Diseno c = x.Clonar();
            Func<byte[], int> h = b => b == null ? 0 : b.GetHashCode();
            string imgs = string.Join(",", h(c.ImgPersonaje), h(c.ImgLateral), h(c.ImgTrasera), h(c.ImgLogo), h(c.ImgFondo), h(c.ImgPersonaje2),
                h(c.ImgFondoFrente), h(c.ImgFondoLados), h(c.ImgFondoTrasera), h(c.ImgFondoTapas), h(c.ImgEscenarioBase),
                string.Join(".", c.Libres.Select(l => h(l.Imagen))), string.Join(".", c.Lote.Select(f => h(f.ImagenBytes))));
            c.ImgPersonaje = c.ImgLateral = c.ImgTrasera = c.ImgLogo = c.ImgFondo = c.ImgPersonaje2 = c.ImgEscenarioBase = null;
            c.ImgFondoFrente = c.ImgFondoLados = c.ImgFondoTrasera = c.ImgFondoTapas = null;
            foreach (ElementoLibre l in c.Libres) l.Imagen = null;
            foreach (FilaLote fl in c.Lote) fl.ImagenBytes = null;
            using (MemoryStream ms = new MemoryStream())
            {
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Diseno)).WriteObject(ms, c);
                return Encoding.UTF8.GetString(ms.ToArray()) + "|" + imgs;
            }
        }

        void ConfirmarHistorial()
        {
            timerHistorial.Stop();
            string f = Firma(d);
            if (f == firmaActual) return;
            if (estadoActual != null) { deshacer.Add(estadoActual); if (deshacer.Count > 80) deshacer.RemoveAt(0); }
            estadoActual = d.Clonar(); firmaActual = f;
            rehacer.Clear();
        }

        void Deshacer()
        {
            ConfirmarHistorial();
            if (deshacer.Count == 0) { Toast("No hay nada que deshacer", null, 2); return; }
            rehacer.Add(estadoActual);
            estadoActual = deshacer[deshacer.Count - 1]; deshacer.RemoveAt(deshacer.Count - 1);
            Restaurar("Deshecho");
        }

        void Rehacer()
        {
            ConfirmarHistorial();
            if (rehacer.Count == 0) { Toast("No hay nada que rehacer", null, 2); return; }
            deshacer.Add(estadoActual);
            estadoActual = rehacer[rehacer.Count - 1]; rehacer.RemoveAt(rehacer.Count - 1);
            Restaurar("Rehecho");
        }

        void Restaurar(string msg)
        {
            d = estadoActual.Clonar(); firmaActual = Firma(d);
            minis.Clear(); claveMinis = null; capaSel = null; sucio = true;
            MostrarSeccion(seccion);
            RefrescarVista();
            Toast(msg, null, 1);
        }

        void NuevoDiseno(Diseno nd, string ruta)
        {
            d = nd; rutaProyecto = ruta;
            minis.Clear(); claveMinis = null; originalPj = null; capaSel = null;
            deshacer.Clear(); rehacer.Clear();
            estadoActual = d.Clonar(); firmaActual = Firma(d); sucio = false;
            MostrarSeccion(seccion);
            RefrescarVista();
        }

        void OfrecerRecuperacion()
        {
            try
            {
                if (!File.Exists(Usuario.Autoguardado)) return;
                DateTime f = File.GetLastWriteTime(Usuario.Autoguardado);
                if (MessageBox.Show(this, "Encontré trabajo sin guardar de la última vez (" + f.ToString("dd/MM/yyyy HH:mm") + ").\n\n¿Quieres recuperarlo?", "Recuperar trabajo",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    NuevoDiseno(Diseno.Abrir(Usuario.Autoguardado), null);
                    sucio = true;
                    Toast("Trabajo recuperado. Guárdalo con Ctrl+S", null, 5);
                }
                else File.Delete(Usuario.Autoguardado);
            }
            catch { }
        }

        // =================== arrastrar y soltar ===================
        static readonly string[] ExtImagen = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };

        void PermitirSoltar(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            c.DragDrop += (s, e) =>
            {
                string[] archivos = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (archivos == null || archivos.Length == 0) return;
                BeginInvoke((Action)(() => Soltar(archivos)));
            };
        }

        void Soltar(string[] archivos)
        {
            string ext = Path.GetExtension(archivos[0]).ToLowerInvariant();
            if (ext == ".cajapop") { AbrirProyecto(archivos[0]); return; }
            if (ext == ".ttf" || ext == ".otf")
            {
                string ult = null;
                foreach (string a in archivos) try { ult = Fuentes.Importar(a) ?? ult; } catch { }
                Toast("Fuente importada: " + (ult ?? "lista"), null, 3);
                if (seccion == 2) MostrarSeccion(2);
                return;
            }
            List<string> imgs = archivos.Where(a => ExtImagen.Contains(Path.GetExtension(a).ToLowerInvariant())).ToList();
            if (imgs.Count == 0) { Toast("Ese tipo de archivo no se puede usar", null, 3); return; }
            if (imgs.Count > 1)
            {
                // varias imágenes: cada una es un personaje del lote
                foreach (string a in imgs) d.Lote.Add(new FilaLote { Nombre = Path.GetFileNameWithoutExtension(a).ToUpper(), Imagen = a, ImagenBytes = LeerBytesSeguro(a) });
                Cambio(); MostrarSeccion(6);
                Toast(imgs.Count + " personajes agregados al lote", null, 4);
                return;
            }
            byte[] b = File.ReadAllBytes(imgs[0]);
            if (Renderizador.Img(b) == null) { Toast("No se pudo leer la imagen", null, 3); return; }
            d.ImgPersonaje = b; originalPj = null;
            Cambio();
            if (seccion == 4) MostrarSeccion(4);
            Toast("Imagen del personaje cambiada", null, 3);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Tema.TituloOscuro(this); }

        // =================== interfaz ===================
        void ConstruirUI()
        {
            lienzo = new Lienzo { Dock = DockStyle.Fill, BackColor = Tema.Fondo };
            lienzo.Paint += PintarLienzo;
            lienzo.MouseDown += (s, e) =>
            {
                if (toast != null && ultimaRuta != null && RectToast().Contains(e.Location)) { AbrirCarpeta(ultimaRuta); return; }
                lienzo.Focus();
                ultimo = e.Location;
                if (!modo3D && e.Button == MouseButtons.Left)
                {
                    string id = CapaEn(e.Location);
                    if (id != null) { capaSel = id; moviendoCapa = true; lienzo.Invalidate(); if (seccion == 8) MostrarSeccion(8); return; }
                    if (capaSel != null) { capaSel = null; lienzo.Invalidate(); if (seccion == 8) MostrarSeccion(8); }
                }
                arrastrando = true;
            };
            lienzo.MouseUp += (s, e) =>
            {
                arrastrando = false;
                if (moviendoCapa) { moviendoCapa = false; if (seccion == 8) MostrarSeccion(8); }
                lienzo.Invalidate();
            };
            lienzo.MouseMove += (s, e) =>
            {
                if (moviendoCapa && capaSel != null)
                {
                    float sc = EscalaPlano(new Troquel(d));
                    float dxm = (e.X - ultimo.X) / sc, dym = (e.Y - ultimo.Y) / sc;
                    ultimo = e.Location;
                    if (EnTapaGirada(capaSel)) { dxm = -dxm; dym = -dym; } // la tapa está girada 180°
                    AjusteCapa a = d.Ajuste(capaSel);
                    a.X += dxm; a.Y += dym;
                    Cambio();
                    return;
                }
                if (!arrastrando)
                {
                    if (!modo3D) lienzo.Cursor = CapaEn(e.Location) != null ? Cursors.SizeAll : Cursors.Default;
                    return;
                }
                int dx = e.X - ultimo.X, dy = e.Y - ultimo.Y; ultimo = e.Location;
                Interaccion();
                if (modo3D) { yaw += dx * 0.45f; pitch = Math.Max(-80, Math.Min(80, pitch + dy * 0.3f)); }
                else { pan.X += dx; pan.Y += dy; }
                lienzo.Invalidate();
            };
            lienzo.KeyDown += (s, e) =>
            {
                if (capaSel == null || modo3D) return;
                if (e.KeyCode == Keys.Delete) { d.Ajuste(capaSel).Visible = false; Toast("Oculto: " + NombreCapa(capaSel) + " (actívalo en Capas)", null, 4); capaSel = null; Cambio(); if (seccion == 8) MostrarSeccion(8); }
                if (e.KeyCode == Keys.Escape) { capaSel = null; lienzo.Invalidate(); }
            };
            lienzo.MouseWheel += (s, e) =>
            {
                float f = e.Delta > 0 ? 1.12f : 1 / 1.12f;
                if (!modo3D && capaSel != null && (ModifierKeys & Keys.Control) != 0)
                {
                    AjusteCapa a = d.Ajuste(capaSel);
                    a.Escala = Math.Max(0.2f, Math.Min(3f, a.Escala * (e.Delta > 0 ? 1.06f : 1 / 1.06f)));
                    Cambio();
                    return;
                }
                Interaccion();
                if (modo3D) zoom3D = Math.Max(0.4f, Math.Min(3.5f, zoom3D * f));
                else zoomPlano = Math.Max(0.4f, Math.Min(10, zoomPlano * f));
                lienzo.Invalidate();
            };
            lienzo.DoubleClick += (s, e) => { yaw = -30; pitch = 14; zoom3D = 1; zoomPlano = 1; pan = PointF.Empty; timer.Start(); lienzo.Invalidate(); };
            lienzo.Resize += (s, e) => { if (!modo3D) { timer.Stop(); timer.Start(); } };
            Controls.Add(lienzo);

            // vistas rápidas 3D
            object[,] vistas = { { "Frente", -30f, 14f }, { "Lado", -75f, 10f }, { "Atrás", 150f, 14f }, { "Arriba", -20f, 70f }, { "Abajo", -20f, -70f } };
            for (int i = 0; i < vistas.GetLength(0); i++)
            {
                float vy = (float)vistas[i, 1], vp = (float)vistas[i, 2];
                Btn b = new Btn((string)vistas[i, 0]) { Height = S(32), Font = Tema.Semi(8.5f) };
                b.Ajustar();
                b.Pulsado += () => { yaw = vy; pitch = vp; zoom3D = 1; lienzo.Invalidate(); };
                vistasBtn.Add(b);
                lienzo.Controls.Add(b);
            }
            lienzo.Resize += (s, e) =>
            {
                int x = lienzo.Width - S(20);
                for (int i = vistasBtn.Count - 1; i >= 0; i--) { x -= vistasBtn[i].Width; vistasBtn[i].Location = new Point(x, S(18)); x -= S(6); }
            };

            // ---- editor ----
            Panel contEditor = new Panel { Dock = DockStyle.Left, Width = S(384), BackColor = Tema.Panel };
            Panel cabecera = new Panel { Dock = DockStyle.Top, Height = S(78), BackColor = Tema.Panel };
            tituloSec = new Rotulo("", Tema.Semi(15f), Tema.Texto, S(350), S(34)) { Location = new Point(S(18), S(10)) };
            descSec = new Rotulo("", Tema.F(9f), Tema.Tenue, S(350), S(24)) { Location = new Point(S(18), S(44)) };
            cabecera.Controls.Add(tituloSec); cabecera.Controls.Add(descSec);
            editor = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                BackColor = Tema.Panel, Padding = new Padding(S(16), S(4), 0, S(16))
            };
            editor.HandleCreated += (s, e) => Tema.ScrollOscuro(editor);
            contEditor.Controls.Add(editor);
            contEditor.Controls.Add(cabecera);
            Controls.Add(contEditor);

            // ---- navegación ----
            FlowLayoutPanel menu = new FlowLayoutPanel { Dock = DockStyle.Left, Width = S(80), FlowDirection = FlowDirection.TopDown, BackColor = Tema.Fondo, Padding = new Padding(S(2), S(12), 0, 0), WrapContents = false };
            string[,] secs = { { "", "Textos" }, { "", "Estilos" }, { "", "Fuentes" }, { "", "Tamaño" }, { "", "Imágenes" }, { "", "Extras" }, { "", "Lote" }, { "", "Exportar" }, { "", "Capas" }, { "", "Proyecto" } };
            for (int i = 0; i < secs.GetLength(0); i++)
            {
                int idx = i;
                NavBtn b = new NavBtn(secs[i, 0], secs[i, 1]) { Margin = new Padding(0, 0, 0, S(2)) };
                b.Click += (s, e) => MostrarSeccion(idx);
                nav.Add(b); menu.Controls.Add(b);
            }
            Controls.Add(menu);

            // ---- barra superior ----
            Panel barra = new Panel { Dock = DockStyle.Top, Height = S(60), BackColor = Tema.Fondo };
            barra.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Tema.Relleno(g, new RectangleF(S(22), S(16), S(28), S(28)), S(8), Tema.Acento);
                Tema.Relleno(g, new RectangleF(S(28), S(23), S(16), S(12)), S(3), Color.FromArgb(60, 255, 255, 255));
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillRectangle(b, S(27), S(37), S(18), S(3));
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Font f = Tema.Semi(11.5f)) using (SolidBrush b = new SolidBrush(Tema.Texto)) g.DrawString("Cajas Pop Studio", f, b, S(60), S(19));
                using (Pen p = new Pen(Tema.Panel)) g.DrawLine(p, 0, barra.Height - 1, barra.Width, barra.Height - 1);
            };
            Segmentado seg = new Segmentado(S(200), "Plano", "Vista 3D") { Indice = 1 };
            segVista = seg;
            seg.Cambiado += i => { modo3D = i == 1; foreach (Btn vb in vistasBtn) vb.Visible = modo3D; RegenerarCache(); lienzo.Invalidate(); };
            barra.Controls.Add(seg);
            List<Btn> acciones = new List<Btn>
            {
                Accion(new Btn("", "") { Fantasma = true }, () => { if (!sucio || Confirmar("¿Empezar una caja nueva? Lo que no hayas guardado se pierde.")) NuevoDiseno(new Diseno(), null); }, "Nueva caja"),
                Accion(new Btn("", "") { Fantasma = true }, Abrir, "Abrir proyecto (Ctrl+O)"),
                Accion(new Btn("", "") { Fantasma = true }, Guardar, "Guardar proyecto (Ctrl+S)"),
                Accion(new Btn("", "") { Fantasma = true }, Deshacer, "Deshacer (Ctrl+Z)"),
                Accion(new Btn("", "") { Fantasma = true }, Rehacer, "Rehacer (Ctrl+Y)"),
                Accion(new Btn("Imprimir", ""), () => Imprimir(new List<Diseno> { d }, false), "Imprimir (Ctrl+P)"),
                Accion(new Btn("Exportar PDF", "", true), () => ExportarPdfCasa(new List<Diseno> { d }), "PDF listo para imprimir"),
            };
            foreach (Btn b in acciones) { b.Ajustar(); if (b.Text == "") b.Width = S(40); barra.Controls.Add(b); }
            barra.Resize += (s, e) =>
            {
                int x = barra.Width - S(18);
                for (int i = acciones.Count - 1; i >= 0; i--)
                {
                    x -= acciones[i].Width;
                    acciones[i].Location = new Point(x, (barra.Height - acciones[i].Height) / 2);
                    x -= S(i == 5 || i == 3 ? 14 : 6);
                }
                seg.Location = new Point(S(80) + S(384) + (barra.Width - S(464) - seg.Width) / 2 - S(80), (barra.Height - seg.Height) / 2);
                seg.Left = Math.Max(S(240), Math.Min(seg.Left, x - seg.Width - S(20)));
            };
            Controls.Add(barra);
            lienzo.BringToFront();
            PermitirSoltar(this); PermitirSoltar(lienzo); PermitirSoltar(editor);
        }

        ToolTip tips = new ToolTip();
        List<Btn> vistasBtn = new List<Btn>();
        int tolFondo = 60;
        string capaSel; bool moviendoCapa;
        List<KeyValuePair<string, RectangleF>> registro = new List<KeyValuePair<string, RectangleF>>();
        Segmentado segVista;

        PointF PantallaAMm(Point p)
        {
            Troquel t = new Troquel(d);
            float s = EscalaPlano(t);
            PointF o = OrigenPlano(t, s);
            return new PointF((p.X - o.X) / s, (p.Y - o.Y) / s);
        }

        string CapaEn(Point p)
        {
            PointF mm = PantallaAMm(p);
            for (int i = registro.Count - 1; i >= 0; i--)
                if (registro[i].Value.Contains(mm)) return registro[i].Key;
            return null;
        }
        byte[] originalPj;
        Btn Accion(Btn b, Action a, string tip) { b.Pulsado += a; tips.SetToolTip(b, tip); return b; }

        // =================== helpers del editor ===================
        void Grupo(string titulo)
        {
            grupo = new Tarjeta(AnchoTarjeta);
            if (titulo != null) grupo.Controls.Add(new Rotulo(titulo, Tema.Semi(10f), Tema.Texto, AnchoInterno, S(28)) { Margin = new Padding(0, 0, 0, S(4)) });
            editor.Controls.Add(grupo);
        }
        void Etq(string t) { grupo.Controls.Add(new Rotulo(t, Tema.F(8.5f), Tema.Tenue, AnchoInterno, S(24)) { Margin = new Padding(0, S(4), 0, S(2)) }); }
        void Nota(string t)
        {
            Label l = new Label { Text = t, AutoSize = true, MaximumSize = new Size(AnchoInterno, 0), ForeColor = Tema.Tenue, BackColor = Tema.Tarjeta, Font = Tema.F(8.5f), Margin = new Padding(0, S(6), 0, S(2)) };
            grupo.Controls.Add(l);
        }
        void Agregar(Control c, int arriba = 0) { c.Width = AnchoInterno; c.Margin = new Padding(0, arriba, 0, S(4)); grupo.Controls.Add(c); }

        Campo CampoTxt(string etq, string valor, Action<string> set, int lineas = 1)
        {
            if (etq != null) Etq(etq);
            Campo c = new Campo(valor, lineas);
            c.Caja.TextChanged += (s, e) => { set(c.Valor); Cambio(); };
            Agregar(c);
            return c;
        }
        void Num(string etq, float v, float min, float max, float paso, int dec, string suf, Action<float> set)
        {
            Etq(etq);
            NumCampo n = new NumCampo(v, min, max, paso, dec, suf);
            n.Cambiado += x => { set(x); Cambio(); };
            Agregar(n);
        }
        void Slider(string etq, float v, float min, float max, string suf, Action<float> set)
        {
            Etq(etq);
            Deslizador s = new Deslizador(v, min, max, suf);
            s.Cambiado += x => { set(x); Cambio(); };
            Agregar(s);
        }
        Selector Sel(string etq, IEnumerable<string> items, int idx, Action<int> set, bool fuente = false)
        {
            if (etq != null) Etq(etq);
            Selector s = new Selector(items, idx, fuente);
            s.Cambiado += set;
            Agregar(s);
            return s;
        }
        void Toggle(string t, bool v, Action<bool> set)
        {
            Interruptor i = new Interruptor(t, v);
            i.Cambiado += x => { set(x); Cambio(); };
            Agregar(i, S(2));
        }
        Btn Boton(string t, string icono, Action a, bool primario = false)
        {
            Btn b = new Btn(t, icono, primario);
            b.Pulsado += a;
            Agregar(b, S(4));
            return b;
        }
        FlowLayoutPanel Fila()
        {
            FlowLayoutPanel f = new FlowLayoutPanel { Width = AnchoInterno + S(8), AutoSize = true, WrapContents = true, Margin = new Padding(0, S(4), 0, 0), BackColor = Tema.Tarjeta };
            grupo.Controls.Add(f);
            return f;
        }
        Btn BotonEn(FlowLayoutPanel f, string t, string icono, Action a, int ancho)
        {
            Btn b = new Btn(t, icono) { Width = ancho, Margin = new Padding(0, 0, S(6), S(6)) };
            b.Pulsado += a;
            f.Controls.Add(b);
            return b;
        }
        void Colores(params object[] defs) // (texto, color, Action<Color>)...
        {
            FlowLayoutPanel f = Fila();
            int w = (AnchoInterno - S(6)) / 2;
            for (int i = 0; i < defs.Length; i += 3)
            {
                ColorChip c = new ColorChip((string)defs[i], (Color)defs[i + 1]) { Width = w, Margin = new Padding(0, 0, S(6), S(6)) };
                Action<Color> set = (Action<Color>)defs[i + 2];
                c.Cambiado += x => { set(x); Cambio(); };
                f.Controls.Add(c);
            }
        }

        // =================== secciones ===================
        void MostrarSeccion(int i)
        {
            seccion = i;
            for (int k = 0; k < nav.Count; k++) { nav[k].Activo = k == i; nav[k].Invalidate(); }
            editor.SuspendLayout();
            foreach (Control c in editor.Controls.Cast<Control>().ToList()) c.Dispose();
            editor.Controls.Clear();
            switch (i)
            {
                case 0: SecTextos(); break;
                case 1: SecEstilos(); break;
                case 2: SecFuentes(); break;
                case 3: SecCaja(); break;
                case 4: SecImagenes(); break;
                case 5: SecExtras(); break;
                case 6: SecLote(); break;
                case 7: SecExportar(); break;
                case 8: SecCapas(); break;
                case 9: SecProyecto(); break;
            }
            editor.Controls.Add(new Panel { Height = S(60), Width = S(10), BackColor = Tema.Panel });
            editor.ResumeLayout();
            ArribaEditor();
        }

        void ArribaEditor()
        {
            ActiveControl = null;
            editor.AutoScrollPosition = Point.Empty;
            if (IsHandleCreated) BeginInvoke((Action)(() => { ActiveControl = null; editor.AutoScrollPosition = Point.Empty; }));
        }

        void Cabecera(string t, string d2) { tituloSec.Text = t; descSec.Text = d2; tituloSec.Invalidate(); descSec.Invalidate(); }

        void SecTextos()
        {
            Cabecera("Textos", "El tamaño de las letras se ajusta solo.");
            Grupo("Frente");
            CampoTxt("Nombre del personaje", d.Nombre, v => d.Nombre = v, 2);
            BotonLetra("Letra del nombre", () => d.Estilo.FuenteNombre, v => d.Estilo.FuenteNombre = v, () => d.Nombre);
            CampoTxt("Franquicia o serie", d.Franquicia, v => d.Franquicia = v);
            BotonLetra("Letra de la franquicia", () => d.Estilo.FuenteFranquicia, v => d.Estilo.FuenteFranquicia = v, () => d.Franquicia);
            FlowLayoutPanel f = Fila();
            int w = (AnchoInterno - S(6)) / 2;
            Campo num = new Campo(d.Numero) { Width = w, Margin = new Padding(0, 0, S(6), 0) };
            num.Caja.TextChanged += (s, e) => { d.Numero = num.Valor; Cambio(); };
            Campo ins = new Campo(d.Insignia) { Width = w, Margin = new Padding(0) };
            ins.Caja.TextChanged += (s, e) => { d.Insignia = ins.Valor; Cambio(); };
            f.Controls.Add(new Rotulo("Número", Tema.F(8.5f), Tema.Tenue, w, S(22)) { Margin = new Padding(0, 0, S(6), S(2)) });
            f.Controls.Add(new Rotulo("Insignia", Tema.F(8.5f), Tema.Tenue, w, S(22)) { Margin = new Padding(0, 0, 0, S(2)) });
            f.Controls.Add(num); f.Controls.Add(ins);
            Btn disNum = new Btn("Diseño del número (forma y colores)   ›") { Fantasma = true, Height = S(30), Font = Tema.F(9f) };
            disNum.Pulsado += () => MostrarSeccion(5);
            Agregar(disNum, S(2));
            CampoTxt("Subtítulo", d.Subtitulo, v => d.Subtitulo = v);
            if (d.VentanaPos == PosVentana.Doble && d.Producto == Producto.Caja)
                CampoTxt("Nombre de la 2ª figura", d.Nombre2, v => d.Nombre2 = v, 2);

            Grupo("Parte trasera");
            Toggle("Mostrar cuadro de texto", d.MostrarDescripcionTrasera, v => d.MostrarDescripcionTrasera = v);
            CampoTxt("Descripción", d.Descripcion, v => d.Descripcion = v, 5);
            Nota("Si lo dejas vacío o apagas el cuadro de texto, la imagen trasera ocupa todo el ancho.");
            Toggle("Cuadro semitransparente detrás de la imagen", d.CuadroImagenTrasera, v => d.CuadroImagenTrasera = v);
            CampoTxt("Texto inferior", d.TextoInferior, v => d.TextoInferior = v);
            Toggle("Código de barras decorativo", d.MostrarCodigoBarras, v => { d.MostrarCodigoBarras = v; MostrarSeccion(seccion); });
            if (d.MostrarCodigoBarras)
            {
                Toggle("Usar código QR en vez de código de barras", d.UsarQR, v => { d.UsarQR = v; MostrarSeccion(seccion); });
                if (d.UsarQR)
                {
                    CampoTxt("Enlace o texto del QR", d.TextoQR, v => d.TextoQR = v);
                    Nota("Pon tu Instagram, TikTok, tienda o un mensaje. Cualquier cámara lo puede escanear.");
                }
                else
                    CampoTxt("Número del código de barras (vacío = automático)", d.CodigoBarrasTexto, v => d.CodigoBarrasTexto = v);
            }
        }

        string ClaveMinis()
        {
            return string.Join("|", d.Nombre, d.Franquicia, d.Numero, d.Subtitulo, d.Insignia, d.AnchoMm, d.AltoMm, d.Ventana, d.VentArriba, d.VentAbajo, d.VentLados,
                d.ImgPersonaje == null ? 0 : d.ImgPersonaje.Length, d.ImgLogo == null ? 0 : d.ImgLogo.Length, d.ImgFondo == null ? 0 : d.ImgFondo.Length, d.MostrarSticker, d.PersonajeEnVentana);
        }

        void SecEstilos()
        {
            Cabecera("Estilos", "Elige una base y personalízala.");
            Grupo(null);
            List<string> cats = new List<string> { "Todos" };
            cats.AddRange(Usuario.TodosLosEstilos.Select(e => e.Categoria).Distinct());
            if (!cats.Contains(catEstilos)) catEstilos = "Todos";
            Sel("Categoría", cats, Math.Max(0, cats.IndexOf(catEstilos)), k => { catEstilos = cats[k]; MostrarSeccion(1); });

            string clave = ClaveMinis();
            if (clave != claveMinis) { foreach (Bitmap b in minis.Values) b.Dispose(); minis.Clear(); claveMinis = clave; }
            FlowLayoutPanel gal = Fila();
            int cw = (AnchoInterno - S(17)) / 3;
            int ch = (int)(cw * 1.38f) + S(26);
            minisPendientes.Clear();
            foreach (Estilo est in Usuario.TodosLosEstilos.Where(e => catEstilos == "Todos" || e.Categoria == catEstilos))
            {
                Bitmap mini;
                minis.TryGetValue(est.Nombre, out mini);
                EstiloCard card = new EstiloCard(est, mini, d.Estilo.Nombre == est.Nombre, cw, ch) { Margin = new Padding(0, 0, S(5), S(6)) };
                if (mini == null) minisPendientes.Enqueue(card);
                card.Click += (s, e) =>
                {
                    d.Estilo = card.Est.Clonar();
                    foreach (Control c in gal.Controls) { EstiloCard ec = c as EstiloCard; if (ec != null) { ec.Activo = ec == card; ec.Invalidate(); } }
                    Cambio();
                };
                gal.Controls.Add(card);
            }
            if (minisPendientes.Count > 0) timerMinis.Start();

            Grupo("Mis estilos");
            Nota("Guarda los colores, patrón y fuentes actuales como un estilo tuyo. Aparece primero en la galería.");
            Boton("Guardar el estilo actual", "", () =>
            {
                string n = Preguntar("Nombre del estilo", d.Estilo.Categoria == "Mis estilos" ? d.Estilo.Nombre : "Mi estilo " + (Usuario.MisEstilos.Count + 1));
                if (string.IsNullOrWhiteSpace(n)) return;
                Usuario.AgregarEstilo(d.Estilo, n.Trim());
                d.Estilo.Nombre = n.Trim(); d.Estilo.Categoria = "Mis estilos";
                minis.Remove(n.Trim());
                catEstilos = "Mis estilos"; MostrarSeccion(1);
                Toast("Estilo guardado: " + n.Trim(), null, 3);
            }, true);
            if (Usuario.MisEstilos.Any(x => x.Nombre == d.Estilo.Nombre))
                Boton("Eliminar \"" + d.Estilo.Nombre + "\" de mis estilos", "", () =>
                {
                    if (!Confirmar("¿Eliminar el estilo \"" + d.Estilo.Nombre + "\"?")) return;
                    Usuario.QuitarEstilo(d.Estilo.Nombre); MostrarSeccion(1);
                });

            Grupo("Colores");
            Estilo es = d.Estilo;
            Colores("Fondo", es.CFondo, (Action<Color>)(c => d.Estilo.CFondo = c),
                    "Patrón", es.CPatron, (Action<Color>)(c => d.Estilo.CPatron = c),
                    "Banda nombre", es.CBanda, (Action<Color>)(c => d.Estilo.CBanda = c),
                    "Texto nombre", es.CTextoNombre, (Action<Color>)(c => d.Estilo.CTextoNombre = c),
                    "Franquicia", es.CTextoFranquicia, (Action<Color>)(c => d.Estilo.CTextoFranquicia = c),
                    "Contorno", es.CContorno, (Action<Color>)(c => d.Estilo.CContorno = c),
                    "Marco ventana", es.CAcento, (Action<Color>)(c => d.Estilo.CAcento = c),
                    "Solapas", es.CSolapas, (Action<Color>)(c => d.Estilo.CSolapas = c));

            Grupo("Fondo");
            string[] patrones = { "Sólido", "Degradado", "Rayos de sol", "Líneas de velocidad", "Semitono (cómic)", "Rayas", "Estrellas",
                                  "Cuadrícula neón", "Hexágonos", "Píxeles", "Burbujas", "Pétalos", "Telaraña", "Ondas", "Circuito", "Llamas",
                                  "Lunares", "Cuadros", "Diagonal", "Confeti" };
            Sel("Patrón", patrones, (int)d.Estilo.Patron, k => { d.Estilo.Patron = (TipoPatron)k; Cambio(); });
            Slider("Intensidad del patrón", d.Estilo.IntensidadPatron * 100, 0, 100, "%", v => d.Estilo.IntensidadPatron = v / 100);
            Toggle("Contorno y sombra en el texto", d.Estilo.EfectoTexto, v => d.Estilo.EfectoTexto = v);
        }

        void BotonLetra(string titulo, Func<string> get, Action<string> set, Func<string> muestra)
        {
            Btn b = new Btn("Aa   " + get() + "  ·  en toda la caja   ›", null) { Fantasma = true, Height = S(32), Font = Tema.F(9f) };
            b.Pulsado += () => { ElegirFuente(titulo + " (en toda la caja)", muestra(), get, set); b.Text = "Aa   " + get() + "  ·  en toda la caja   ›"; b.Invalidate(); };
            Agregar(b, 0);
        }

        void ElegirFuente(string titulo, string muestra, Func<string> get, Action<string> set)
        {
            using (ExploradorFuentes ex = new ExploradorFuentes(titulo, muestra, get(), f => { set(f); Cambio(); }))
                if (ex.ShowDialog(this) == DialogResult.OK) { set(ex.Elegida); Cambio(); }
            minis.Clear(); claveMinis = null;
        }

        void Tipografia(string etq, Func<string> get, Action<string> set, string muestra, Func<float> tam, Action<float> setTam, Func<bool> neg, Action<bool> setNeg)
        {
            FuenteCard c = new FuenteCard(etq, get(), muestra);
            c.Click += (s, e) => { ElegirFuente("Fuente: " + etq, muestra, get, set); c.Fuente = get(); c.Invalidate(); };
            Agregar(c, S(4));
            if (tam != null) Slider("Tamaño del texto", tam() * 100, 30, 100, "%", v => setTam(v / 100));
            if (neg != null) Toggle("Negrita", neg(), setNeg);
        }

        void SecFuentes()
        {
            Cabecera("Tipografías", "Toca un texto para elegir su letra.");
            Grupo("Letra general (para todos)");
            Nota(string.Format("Estas letras se usan en TODOS los lugares de la caja (frente, lados, trasera...). Para cambiar solo uno, usa \"Cambiar solo un lugar\" más abajo. Tienes {0} fuentes incluidas y {1} de Windows.", Fuentes.Incluidas.Count, Fuentes.Windows.Count));
            Tipografia("Nombre del personaje", () => d.Estilo.FuenteNombre, v => d.Estilo.FuenteNombre = v, d.Nombre,
                       () => d.TamNombre, v => d.TamNombre = v, () => d.Estilo.NombreNegrita, v => d.Estilo.NombreNegrita = v);
            Sel("Efecto del nombre", NombresEfecto, (int)d.Estilo.EfectoNombre, k => { d.Estilo.EfectoNombre = (EfectoTexto)k; Cambio(); });
            Tipografia("Franquicia", () => d.Estilo.FuenteFranquicia, v => d.Estilo.FuenteFranquicia = v, d.Franquicia,
                       () => d.TamFranquicia, v => d.TamFranquicia = v, () => d.Estilo.FranquiciaNegrita, v => d.Estilo.FranquiciaNegrita = v);
            Sel("Efecto de la franquicia", NombresEfecto, (int)d.Estilo.EfectoFranquicia, k => { d.Estilo.EfectoFranquicia = (EfectoTexto)k; d.Estilo.EfectoTexto = false; Cambio(); });
            Nota("Degradado usa el color \"Marco ventana\" como segundo color; contorno y 3D usan el color \"Contorno\" (sección Estilos).");

            // ---- letra por lugar ----
            Grupo("Cambiar solo un lugar");
            Nota("Elige una letra distinta solo para ese texto. Los demás no cambian.");
            string panelAnt = null;
            for (int i = 0; i < AjusteCapa.Lista.GetLength(0); i++)
            {
                string id = AjusteCapa.Lista[i, 0], panel = AjusteCapa.Lista[i, 1], tituloLugar = AjusteCapa.Lista[i, 2];
                if (!AjusteCapa.EsTexto(id)) continue;
                if (id.StartsWith("c.") && !d.Colgador) continue;
                if (id == "f.nombre2" && d.VentanaPos != PosVentana.Doble) continue;
                if (d.Producto == Producto.Blister && (id.StartsWith("l.") || id.StartsWith("a.") || id.StartsWith("b.") || id.StartsWith("c."))) continue;
                if (panel != panelAnt)
                {
                    panelAnt = panel;
                    grupo.Controls.Add(new Rotulo(panel.ToUpper(), Tema.Semi(7.5f), Tema.AcentoHover, AnchoInterno, S(22)) { Margin = new Padding(S(2), S(6), 0, S(2)) });
                }
                BotonLetraLugar(id, tituloLugar);
            }
            if (d.Capas.Values.Any(a => a.Fuente != null))
                Boton("Volver todos a la letra general", "", () =>
                {
                    foreach (AjusteCapa a in d.Capas.Values) a.Fuente = null;
                    Cambio(); MostrarSeccion(2);
                });
            Tipografia("Número", () => d.Estilo.FuenteNumero, v => d.Estilo.FuenteNumero = v, d.Numero, null, null, null, null);
            Tipografia("Insignia", () => d.Estilo.FuenteInsignia, v => d.Estilo.FuenteInsignia = v, d.Insignia, null, null, null, null);

            Grupo("Más fuentes");
            Boton("Importar fuente .ttf / .otf", "", () =>
            {
                using (OpenFileDialog o = new OpenFileDialog { Filter = "Fuentes|*.ttf;*.otf", Multiselect = true })
                    if (o.ShowDialog(this) == DialogResult.OK)
                    {
                        string ult = null;
                        foreach (string f in o.FileNames) { try { ult = Fuentes.Importar(f) ?? ult; } catch (Exception ex) { Aviso(ex.Message); } }
                        MostrarSeccion(2);
                        Toast(ult != null ? "Fuente importada: " + ult : "Fuente agregada", null);
                    }
            });
            Nota("Se copian a la carpeta \"fuentes\" de la app. Puedes bajar fuentes de dafont.com o Google Fonts.");
        }

        void SecCaja()
        {
            Cabecera("Tamaño y ventana", "Elige el tamaño de la caja. Medidas en mm.");
            bool blister = d.Producto == Producto.Blister;
            Grupo("Producto");
            Segmentado prod = new Segmentado(AnchoInterno, "Caja", "Blíster (tarjeta)") { Indice = (int)d.Producto };
            prod.Cambiado += k =>
            {
                d.Producto = (Producto)k;
                TipoCaja tc = TipoCaja.Predeterminadas.FirstOrDefault(z => z.Producto == d.Producto);
                if (tc != null) d.AplicarTipoCaja(tc);
                MostrarSeccion(3); Cambio();
            };
            Agregar(prod);
            if (!blister)
                Toggle("Colgador para exhibir en pared", d.Colgador, v => { d.Colgador = v; MostrarSeccion(3); });
            else
                Nota("Tarjeta doble (frente y trasera) con ranura para colgar. La línea punteada marca dónde va la burbuja de plástico.");

            // ---- galería de tamaños ----
            Grupo(blister ? "Tamaño de la tarjeta" : "Tamaño de la caja");
            Nota("Toca un tamaño. Todo el diseño se acomoda solo. Si cambias las medidas abajo queda como \"Personalizada\".");
            FlowLayoutPanel galeria = Fila();
            int cw = (AnchoInterno - S(17)) / 3, chh = S(128);
            foreach (TipoCaja tc0 in TipoCaja.Predeterminadas.Where(z => z.Producto == d.Producto))
            {
                TipoCaja tc = tc0;
                bool activo = d.TipoCajaNombre == tc.Nombre;
                TamanoCard card = new TamanoCard(tc, tc.Nombre, tc.AnchoIn * 25.4f, tc.AltoIn * 25.4f, tc.FondoIn * 25.4f, blister, activo, cw, chh) { Margin = new Padding(0, 0, S(5), S(6)) };
                tips.SetToolTip(card, tc.ConMedidas());
                card.Click += (s, e) => { d.AplicarTipoCaja(tc); MostrarSeccion(3); Cambio(); };
                galeria.Controls.Add(card);
            }
            bool personalizada = !TipoCaja.Predeterminadas.Any(z => z.Nombre == d.TipoCajaNombre);
            TamanoCard propia = new TamanoCard(null, "Personalizada", d.AnchoMm, d.AltoMm, d.FondoMm, blister, personalizada, cw, chh) { Margin = new Padding(0, 0, S(5), S(6)) };
            tips.SetToolTip(propia, "Escribe tus medidas abajo");
            propia.Click += (s, e) => { d.TipoCajaNombre = "Personalizada"; MostrarSeccion(3); };
            galeria.Controls.Add(propia);

            if (!blister)
            {
                Grupo("Calcular para mi figura");
                Nota("Escribe cuánto mide tu figura en mm y la app calcula la caja. Ancho y fondo son opcionales (0 = automático).");
                Num("Alto de la figura", figAlto * 10f, 30, 600, 5, 0, "mm", v => figAlto = v / 10f);
                FlowLayoutPanel fx = Fila();
                int wf = (AnchoInterno - S(6)) / 2;
                NumCampo na = new NumCampo(figAncho * 10f, 0, 500, 5, 0, "mm") { Width = wf, Margin = new Padding(0, 0, S(6), 0) };
                na.Cambiado += v => figAncho = v / 10f;
                NumCampo nf = new NumCampo(figFondo * 10f, 0, 500, 5, 0, "mm") { Width = wf, Margin = new Padding(0) };
                nf.Cambiado += v => figFondo = v / 10f;
                fx.Controls.Add(new Rotulo("Ancho", Tema.F(8.5f), Tema.Tenue, wf, S(22)) { Margin = new Padding(0, 0, S(6), S(2)) });
                fx.Controls.Add(new Rotulo("Fondo", Tema.F(8.5f), Tema.Tenue, wf, S(22)) { Margin = new Padding(0, 0, 0, S(2)) });
                fx.Controls.Add(na); fx.Controls.Add(nf);
                TipoCaja orig = TipoCaja.ParaFigura(figAlto, figAncho, figFondo, false), comp = TipoCaja.ParaFigura(figAlto, figAncho, figFondo, true);
                FlowLayoutPanel fb = Fila();
                BotonEn(fb, "Proporción original", "", () => { d.AplicarTipoCaja(TipoCaja.ParaFigura(figAlto, figAncho, figFondo, false)); MostrarSeccion(3); Cambio(); }, wf).Primario = true;
                BotonEn(fb, "Compacta", "", () => { d.AplicarTipoCaja(TipoCaja.ParaFigura(figAlto, figAncho, figFondo, true)); MostrarSeccion(3); Cambio(); }, wf);
                Nota(string.Format("Original: {0:0} × {1:0} × {2:0} mm (se ve como una caja oficial).\nCompacta: {3:0} × {4:0} × {5:0} mm (menos cartón y papel).",
                    orig.AnchoIn * 25.4f, orig.AltoIn * 25.4f, orig.FondoIn * 25.4f, comp.AnchoIn * 25.4f, comp.AltoIn * 25.4f, comp.FondoIn * 25.4f));
            }

            Grupo("Medidas (mm)");
            Action personal = () => d.TipoCajaNombre = "Personalizada";
            Num(blister ? "Ancho de la tarjeta" : "Ancho del frente", d.AnchoMm, 20, 800, 1, 0, "mm", v => { d.AnchoMm = v; personal(); });
            Num(blister ? "Alto de la tarjeta" : "Alto", d.AltoMm, 20, 1000, 1, 0, "mm", v => { d.AltoMm = v; personal(); });
            if (!blister) Num("Fondo (profundidad)", d.FondoMm, 10, 600, 1, 0, "mm", v => { d.FondoMm = v; personal(); });
            Troquel tq = new Troquel(d);
            Nota(string.Format("{0} desplegada: {1:0} × {2:0} mm", blister ? "Tarjeta" : "Caja", tq.AnchoTotal, tq.AltoTotal));

            Grupo(blister ? "Burbuja" : "Ventana");
            if (!blister)
            {
                Etq("Posición");
                Segmentado pos = new Segmentado(AnchoInterno, "Centro", "Derecha", "Izquierda", "Doble") { Indice = (int)d.VentanaPos };
                pos.Cambiado += k =>
                {
                    d.VentanaPos = (PosVentana)k;
                    if ((k == 1 || k == 2) && d.VentLados > 0.2f) d.VentLados = 0.06f;
                    if (k == 3) { d.VentLados = 0.05f; if (d.AnchoMm < d.AltoMm) d.AnchoMm = Math.Max(d.AnchoMm, d.AltoMm * 1.25f); }
                    MostrarSeccion(3); Cambio();
                };
                Agregar(pos);
                if (d.VentanaPos == PosVentana.Derecha || d.VentanaPos == PosVentana.Izquierda)
                {
                    Nota("La ventana se dobla y sigue en el lado, como las cajas originales. En la franja libre del lado va el nombre en vertical.");
                    Slider("Cuánto entra al lado", d.VentanaEnvuelve * 100, 20, 85, "%", v => d.VentanaEnvuelve = v / 100);
                    Toggle("Personaje impreso junto a la ventana", d.PersonajeImpreso, v => d.PersonajeImpreso = v);
                }
                if (d.VentanaPos == PosVentana.Doble)
                    Nota("Dos ventanas para 2 figuras. Escribe el segundo nombre en Textos y elige su imagen en Imágenes.");
            }
            string[] formas = { "Rectangular", "Redondeada", "Esquinas cortadas", "Arco", "Sin ventana", "Óvalo", "Hexágono", "Estrella", "Silueta del personaje" };
            Sel("Forma", formas, (int)d.Ventana, k =>
            {
                d.Ventana = (FormaVentana)k;
                if (d.Ventana == FormaVentana.Silueta && d.ImgPersonaje == null) Toast("La silueta necesita la imagen del personaje (sin fondo)", null, 5);
                Cambio();
            });
            if (d.Ventana == FormaVentana.Silueta)
                Nota("La ventana sigue el contorno del personaje. Funciona mejor con PNG sin fondo; usa Tamaño y Posición del personaje para acomodarla.");
            Etq("Tamaño de la ventana");
            Slider("Espacio arriba", d.VentArriba * 100, 5, 50, "%", v => d.VentArriba = v / 100);
            Slider("Espacio abajo", d.VentAbajo * 100, 5, 50, "%", v => d.VentAbajo = v / 100);
            Slider(d.VentanaPos == PosVentana.Centro ? "Margen a los lados" : "Margen del lado opuesto", d.VentLados * 100, 2, 45, "%", v => d.VentLados = v / 100);
            Nota("Menos espacio y margen = ventana más grande.");
            if (!blister) Toggle("Ventana también en la tapa", d.VentanaSuperior, v => d.VentanaSuperior = v);

            Grupo("Troquel");
            Num("Sangrado", d.SangradoMm, 0, 10, 0.5f, 1, "mm", v => d.SangradoMm = v);
            if (!blister)
            {
                Num("Lengüeta de cierre (0 = auto)", d.LenguetaMm, 0, 60, 1, 0, "mm", v => d.LenguetaMm = v);
                Num("Solapa de pegado (0 = auto)", d.PegadoMm, 0, 40, 1, 0, "mm", v => d.PegadoMm = v);
            }
        }

        /// Letra general que le corresponde a un elemento de texto
        string LetraGeneral(string id)
        {
            if (id.EndsWith(".nombre") || id.EndsWith(".nombre2")) return d.Estilo.FuenteNombre;
            if (id.EndsWith(".numero")) return d.Estilo.FuenteNumero;
            if (id.EndsWith(".insignia")) return d.Estilo.FuenteInsignia;
            return d.Estilo.FuenteFranquicia;
        }

        string MuestraDe(string id)
        {
            if (id.EndsWith(".nombre")) return d.Nombre;
            if (id.EndsWith(".nombre2")) return d.Nombre2;
            if (id.EndsWith(".numero")) return d.Numero;
            if (id.EndsWith(".insignia")) return d.Insignia;
            return d.Franquicia;
        }

        /// Tarjeta compacta de 2 columnas para elegir la letra de UN solo elemento
        void BotonLetraLugar(string id, string tituloLugar = null)
        {
            AjusteCapa ac;
            string propia = d.Capas.TryGetValue(id, out ac) ? ac.Fuente : null;
            string fuenteActual = propia ?? LetraGeneral(id);
            string etiquetaIzq = tituloLugar ?? NombreCapa(id);
            bool tienePropia = propia != null;

            FlowLayoutPanel fila = Fila();
            fila.Margin = new Padding(0, S(3), 0, S(3));
            int wBtn = tienePropia ? AnchoInterno - S(38) : AnchoInterno;

            Panel card = new Panel { Width = wBtn, Height = S(36), Margin = new Padding(0), Cursor = Cursors.Hand, BackColor = Tema.Tarjeta };
            bool hover = false;
            card.MouseEnter += (s, e) => { hover = true; card.Invalidate(); };
            card.MouseLeave += (s, e) => { hover = false; card.Invalidate(); };
            card.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                RectangleF r = new RectangleF(0.5f, 0.5f, card.Width - 2, card.Height - 2);
                Color bg = tienePropia ? (hover ? Color.FromArgb(62, Tema.Acento) : Color.FromArgb(42, Tema.Acento)) : (hover ? Tema.CampoHover : Tema.Campo);
                Tema.Relleno(g, r, S(9), bg);
                if (tienePropia || hover)
                    using (GraphicsPath gp = Tema.Redondo(r, S(9)))
                    using (Pen p = new Pen(tienePropia ? Tema.Acento : Tema.Borde, S(1.2f))) g.DrawPath(p, gp);

                float pad = S(10), flechaW = S(16);
                RectangleF rIzq = new RectangleF(pad, 0, card.Width * 0.48f - pad, card.Height);
                using (SolidBrush bi = new SolidBrush(Tema.Texto))
                using (StringFormat si = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(etiquetaIzq, Tema.F(8.5f), bi, rIzq, si);

                string txtDer = fuenteActual + (tienePropia ? "" : " (general)");
                RectangleF rDer = new RectangleF(card.Width * 0.48f, 0, card.Width * 0.52f - flechaW - S(4), card.Height);
                using (Font fd = Fuentes.Crear(fuenteActual, S(9.2f), false, GraphicsUnit.Pixel))
                using (SolidBrush bd = new SolidBrush(tienePropia ? Color.White : Tema.Tenue))
                using (StringFormat sd = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(txtDer, fd, bd, rDer, sd);

                using (SolidBrush bf = new SolidBrush(tienePropia ? Tema.AcentoHover : Tema.Tenue))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("›", Tema.Semi(11f), bf, new RectangleF(card.Width - flechaW - S(4), 0, flechaW, card.Height), sf);
            };
            card.Click += (s, e) =>
            {
                ElegirFuente("Letra solo para: " + NombreCapa(id), MuestraDe(id),
                    () => { AjusteCapa x; return d.Capas.TryGetValue(id, out x) && x.Fuente != null ? x.Fuente : LetraGeneral(id); },
                    v => d.Ajuste(id).Fuente = v);
                MostrarSeccion(seccion);
            };
            fila.Controls.Add(card);
            if (tienePropia)
            {
                Btn rst = new Btn("", "") { Width = S(34), Height = S(36), Fantasma = true, Margin = new Padding(S(4), 0, 0, 0) };
                tips.SetToolTip(rst, "Volver a usar la letra general");
                rst.Pulsado += () => { d.Ajuste(id).Fuente = null; Cambio(); MostrarSeccion(seccion); };
                fila.Controls.Add(rst);
            }
        }

        static readonly string[] NombresEfecto = { "Sin efecto", "Contorno", "Degradado", "Neón", "Metálico", "Sombra 3D" };

        bool EnTapaGirada(string id)
        {
            if (id == null || d.Colgador) return false;
            if (id.StartsWith("a.")) return true;
            if (id.StartsWith("x."))
            {
                ElementoLibre el = d.Libres.FirstOrDefault(z => "x." + z.Id == id);
                return el != null && el.Panel == PanelCaja.Tapa;
            }
            return false;
        }

        string NombreCapa(string id)
        {
            if (id != null && id.StartsWith("x."))
            {
                ElementoLibre el = d.Libres.FirstOrDefault(z => "x." + z.Id == id);
                return el != null ? "Libre · " + el.Etiqueta() : "Elemento libre";
            }
            return AjusteCapa.Nombre(id);
        }

        /// Pequeña ventana para escribir un texto (nombre de estilo, de plantilla...)
        string Preguntar(string titulo, string valor)
        {
            using (Form f = new Form
            {
                Text = titulo, ClientSize = new Size(S(420), S(150)), StartPosition = FormStartPosition.CenterParent, BackColor = Tema.Panel, ForeColor = Tema.Texto,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, Font = Tema.F(9.5f)
            })
            {
                f.HandleCreated += (s, e) => Tema.TituloOscuro(f);
                Campo c = new Campo(valor) { Location = new Point(S(18), S(22)), Width = S(384) };
                Btn ok = new Btn("Aceptar", "", true) { Width = S(130), Location = new Point(S(272), S(90)) };
                Btn no = new Btn("Cancelar") { Width = S(110), Fantasma = true, Location = new Point(S(154), S(90)) };
                ok.Pulsado += () => f.DialogResult = DialogResult.OK;
                no.Pulsado += () => f.DialogResult = DialogResult.Cancel;
                c.Caja.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; e.SuppressKeyPress = true; } };
                f.Controls.Add(c); f.Controls.Add(ok); f.Controls.Add(no);
                f.Shown += (s, e) => { c.Caja.Focus(); c.Caja.SelectAll(); };
                return f.ShowDialog(this) == DialogResult.OK ? c.Valor : null;
            }
        }

        void SecCapas()
        {
            Cabecera("Capas", "Mueve, agranda u oculta cada texto e imagen.");
            Grupo("Cómo se usa");
            Nota("En la vista Plano haz clic en cualquier texto o imagen y arrástralo. Ctrl + rueda del mouse cambia su tamaño y la tecla Supr lo oculta.");
            if (modo3D) Boton("Cambiar a vista Plano", "", () => { segVista.Indice = 0; segVista.Invalidate(); modo3D = false; foreach (Btn vb in vistasBtn) vb.Visible = false; RegenerarCache(); lienzo.Invalidate(); MostrarSeccion(8); }, true);

            if (capaSel != null)
            {
                AjusteCapa a = d.Ajuste(capaSel);
                Grupo("Seleccionado: " + NombreCapa(capaSel));
                Toggle("Visible", a.Visible, v => a.Visible = v);
                Slider("Mover horizontal (mm)", a.X + 60, 0, 120, "", v => a.X = v - 60);
                Slider("Mover vertical (mm)", a.Y + 60, 0, 120, "", v => a.Y = v - 60);
                Slider("Tamaño", a.Escala * 100, 20, 300, "%", v => a.Escala = v / 100);
                if (AjusteCapa.EsTexto(capaSel)) { Etq("Letra de este elemento (solo este)"); BotonLetraLugar(capaSel); }
                FlowLayoutPanel fr = Fila();
                int wb = (AnchoInterno - S(6)) / 2;
                BotonEn(fr, "Restablecer", "", () => { d.Capas.Remove(capaSel); Cambio(); MostrarSeccion(8); }, wb);
                BotonEn(fr, "Quitar selección", "", () => { capaSel = null; lienzo.Invalidate(); MostrarSeccion(8); }, wb);
            }

            string panelActual = null;
            for (int i = 0; i < AjusteCapa.Lista.GetLength(0); i++)
            {
                string id = AjusteCapa.Lista[i, 0], panel = AjusteCapa.Lista[i, 1], nombre = AjusteCapa.Lista[i, 2];
                if (panel != panelActual) { Grupo(panel); panelActual = panel; }
                AjusteCapa ac;
                bool visible = !d.Capas.TryGetValue(id, out ac) || ac.Visible;
                bool movido = ac != null && (Math.Abs(ac.X) > 0.01f || Math.Abs(ac.Y) > 0.01f || Math.Abs(ac.Escala - 1) > 0.01f);
                FlowLayoutPanel fila = Fila();
                Interruptor sw = new Interruptor(nombre + (movido ? "  •" : ""), visible) { Width = AnchoInterno - S(48), Margin = new Padding(0, 0, S(6), 0) };
                sw.Cambiado += v => { d.Ajuste(id).Visible = v; Cambio(); };
                Btn ed = new Btn("", "") { Width = S(38), Height = S(34), Fantasma = capaSel != id, Activo = capaSel == id, Margin = new Padding(0) };
                tips.SetToolTip(ed, "Seleccionar para mover / cambiar tamaño");
                ed.Pulsado += () =>
                {
                    capaSel = id;
                    if (modo3D) { segVista.Indice = 0; segVista.Invalidate(); modo3D = false; foreach (Btn vb in vistasBtn) vb.Visible = false; RegenerarCache(); }
                    lienzo.Invalidate(); MostrarSeccion(8);
                };
                fila.Controls.Add(sw); fila.Controls.Add(ed);
            }
            if (d.Libres.Count > 0)
            {
                Grupo("Textos e imágenes libres");
                foreach (ElementoLibre el in d.Libres.ToList())
                {
                    string id = "x." + el.Id;
                    AjusteCapa ac;
                    bool visible = !d.Capas.TryGetValue(id, out ac) || ac.Visible;
                    FlowLayoutPanel fila = Fila();
                    Interruptor sw = new Interruptor(el.Etiqueta(), visible) { Width = AnchoInterno - S(48), Margin = new Padding(0, 0, S(6), 0) };
                    sw.Cambiado += v => { d.Ajuste(id).Visible = v; Cambio(); };
                    Btn ed = new Btn("", "") { Width = S(38), Height = S(34), Fantasma = capaSel != id, Activo = capaSel == id, Margin = new Padding(0) };
                    ed.Pulsado += () =>
                    {
                        capaSel = id;
                        if (modo3D) { segVista.Indice = 0; segVista.Invalidate(); modo3D = false; foreach (Btn vb in vistasBtn) vb.Visible = false; RegenerarCache(); }
                        lienzo.Invalidate(); MostrarSeccion(8);
                    };
                    fila.Controls.Add(sw); fila.Controls.Add(ed);
                }
            }
            Grupo(null);
            Boton("Restablecer todas las capas", "", () => { if (Confirmar("¿Volver todos los elementos a su posición y tamaño original?")) { d.Capas.Clear(); capaSel = null; Cambio(); MostrarSeccion(8); } });
        }

        void SecExtras()
        {
            Cabecera("Extras", "Detalles para que quede como una original.");

            // ---- imprimir en 2 partes ----
            Grupo("Imprimir en 2 partes");
            Sel("Papel", Papel.Lista.Select(p => p.Nombre), papelSel, k => { papelSel = k; MostrarSeccion(5); RegenerarCache(); lienzo.Invalidate(); });
            Etq("Cómo dividir la caja");
            Segmentado modoX = new Segmentado(AnchoInterno, "Por partes (dobleces)", "Mosaico") { Indice = Exportar.PorPartes ? 0 : 1 };
            modoX.Cambiado += k => { Exportar.PorPartes = k == 0; MostrarSeccion(5); RegenerarCache(); lienzo.Invalidate(); };
            Agregar(modoX);
            Nota("Toca \"Plano\" (arriba, en el centro) para ver la división, la pestaña para pegar, el fondo y la base.");
            if (Exportar.PorPartes)
            {
                int np = Exportar.CuantasPartes(d, Papel.Lista[papelSel]);
                if (np == 1) Nota("Cabe completa en una sola hoja.");
                else if (np == 2) Nota("✓ Sale en 2 mitades, cortadas en la esquina de la caja, con su pestaña \"PEGAR AQUÍ\" para unirlas.");
                else
                {
                    Nota("⚠ Esta caja NO cabe en 2 mitades en este papel (saldría en " + (np == 0 ? "mosaico" : np + " partes") + ").\n" + Exportar.MedidaMaxDosMitades(d, Papel.Lista[papelSel]));
                    TipoCaja fig = TipoCaja.Predeterminadas.FirstOrDefault(x => x.Nombre.Contains("compacta"));
                    if (fig != null && d.TipoCajaNombre != fig.Nombre)
                        Boton("Usar caja para figura de 120 mm (sale en 2 mitades)", "", () => { d.AplicarTipoCaja(fig); MostrarSeccion(5); Cambio(); });
                }
            }
            else
            {
                Troquel tm = new Troquel(d);
                RectangleF cm = new RectangleF(-d.SangradoMm, -d.SangradoMm, tm.AnchoTotal + 2 * d.SangradoMm, tm.AltoTotal + 2 * d.SangradoMm);
                List<Hoja> hm = Exportar.Dividir(cm, Papel.Lista[papelSel].W, Papel.Lista[papelSel].H, 7f);
                Nota(hm.Count == 1
                    ? "Cabe completa en una sola hoja de este papel."
                    : string.Format("Se imprime en mosaico: {0} hojas ({1} × {2}) en cuadrícula que se pegan siguiendo las guías azules.", hm.Count, hm[0].Columnas, hm[0].Filas));
            }
            Boton(Exportar.PorPartes ? "Ver cómo sale en 2 partes" : "Ver hojas del mosaico", "", () => VerHojas(d), true);
            Toggle("Fondo aparte (pieza que se pega por dentro)", d.FondoAparte, v => { d.FondoAparte = v; Cambio(); MostrarSeccion(5); });
            Toggle("Base que sujeta al muñeco", d.BaseSujetadora, v => { d.BaseSujetadora = v; Cambio(); MostrarSeccion(5); });
            if (d.BaseSujetadora)
            {
                Sel("Forma del hueco", new[] { "Círculo", "Óvalo", "Rectángulo" }, (int)d.BaseForma, k => { d.BaseForma = (FormaHuecoBase)k; Cambio(); MostrarSeccion(5); });
                Num(d.BaseForma == FormaHuecoBase.Circulo ? "Diámetro del hueco (0 = automático)" : "Ancho del hueco (0 = automático)", d.BaseMunecoMm, 0, 200, 1, 0, "mm", v => { d.BaseMunecoMm = v; Cambio(); });
                if (d.BaseForma != FormaHuecoBase.Circulo)
                    Num("Fondo / largo del hueco (0 = automático)", d.BaseLargoMm, 0, 200, 1, 0, "mm", v => { d.BaseLargoMm = v; Cambio(); });
                Toggle("Decorar la base con el estilo de la caja", d.BaseDecorada, v => d.BaseDecorada = v);
                BloqueImagen("Escenario interno detrás de la figura", "Opcional. Se imprime en la pared de la base y se ve detrás de la figura a través del acetato.", () => d.ImgEscenarioBase, b => d.ImgEscenarioBase = b);
                Nota("La base es un escalón con un hueco: el muñeco se encaja ahí y ya no se mueve. Mide el pie o la base de tu figura y ponle ese tamaño.");
            }

            // ---- diseño del número ----
            Grupo("Número");
            Etq("Diseños rápidos");
            FlowLayoutPanel rn = Fila();
            object[,] diseños = {
                { "Clásico", FormaNumero.Cuadro, "FFFFFF", "121214", "121214", 0f, "" },
                { "Círculo negro", FormaNumero.Circulo, "121214", "FFFFFF", "FFFFFF", 0f, "" },
                { "Círculo blanco", FormaNumero.Circulo, "FFFFFF", "121214", "121214", 0.08f, "" },
                { "Con #", FormaNumero.Pildora, "121214", "FFFFFF", "FFFFFF", 0f, "#" },
                { "Estrella", FormaNumero.Estrella, "FFD600", "121214", "121214", 0.04f, "" },
                { "Hexágono", FormaNumero.Hexagono, "FFFFFF", "121214", "121214", 0.06f, "" },
                { "Escudo", FormaNumero.Escudo, "121214", "FFD600", "FFD600", 0.05f, "" },
                { "Solo número", FormaNumero.SinFondo, "FFFFFF", "FFFFFF", "121214", 0.12f, "" } };
            for (int i = 0; i < diseños.GetLength(0); i++)
            {
                FormaNumero fo = (FormaNumero)diseños[i, 1];
                string cf = (string)diseños[i, 2], ct = (string)diseños[i, 3], cb = (string)diseños[i, 4], pre = (string)diseños[i, 6];
                float gr = (float)diseños[i, 5];
                Btn b = new Btn((string)diseños[i, 0]) { Height = S(30), Margin = new Padding(0, 0, S(6), S(6)), Font = Tema.Semi(8.5f) };
                b.Ajustar();
                b.Pulsado += () =>
                {
                    Func<string, int> col = h => Color.FromArgb(255, ColorTranslator.FromHtml("#" + h)).ToArgb();
                    d.NumForma = fo; d.NumFondo = col(cf); d.NumTexto = col(ct); d.NumBorde = col(cb); d.NumGrosor = gr; d.NumPrefijo = pre;
                    MostrarSeccion(5); Cambio();
                };
                rn.Controls.Add(b);
            }
            Sel("Forma", new[] { "Cuadro redondeado", "Círculo", "Píldora", "Hexágono", "Estrella", "Escudo", "Sin fondo (solo número)" }, (int)d.NumForma, k => { d.NumForma = (FormaNumero)k; Cambio(); });
            Sel("Prefijo", new[] { "Sin prefijo", "#", "Nº", "No." }, Math.Max(0, Array.IndexOf(new[] { "", "#", "Nº ", "No. " }, d.NumPrefijo ?? "")),
                k => { d.NumPrefijo = new[] { "", "#", "Nº ", "No. " }[k]; Cambio(); });
            Slider("Tamaño", d.NumTam * 100, 50, 150, "%", v => d.NumTam = v / 100);
            Slider("Grosor del borde", d.NumGrosor * 100, 0, 20, "%", v => d.NumGrosor = v / 100);
            Colores("Fondo", Color.FromArgb(d.NumFondo), (Action<Color>)(c => d.NumFondo = c.ToArgb()),
                    "Número", Color.FromArgb(d.NumTexto), (Action<Color>)(c => d.NumTexto = c.ToArgb()),
                    "Borde", Color.FromArgb(d.NumBorde), (Action<Color>)(c => d.NumBorde = c.ToArgb()));
            Toggle("Círculo invertido en los lados (como las originales)", d.NumLadosCirculo, v => d.NumLadosCirculo = v);
            Nota("La letra del número se cambia en la sección Fuentes. Mueve o agranda cada número en Capas.");

            Grupo("Textos e imágenes libres");
            Nota("Agrega textos o imágenes en cualquier panel (por ejemplo \"Edición limitada 1/100\" o el logo de una licencia). Muévelos arrastrando en la vista Plano.");
            FlowLayoutPanel nuevos = Fila();
            int wn = (AnchoInterno - S(6)) / 2;
            BotonEn(nuevos, "Agregar texto", "", () =>
            {
                ElementoLibre el = new ElementoLibre { Texto = "TEXTO NUEVO", Color = d.Estilo.CTextoFranquicia.ToArgb(), Color2 = d.Estilo.CContorno.ToArgb(), Y = 0.12f };
                d.Libres.Add(el); capaSel = "x." + el.Id; Cambio(); MostrarSeccion(5);
            }, wn);
            BotonEn(nuevos, "Agregar imagen", "", () =>
            {
                using (OpenFileDialog o = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif" })
                    if (o.ShowDialog(this) == DialogResult.OK)
                    {
                        byte[] b = File.ReadAllBytes(o.FileName);
                        if (Renderizador.Img(b) == null) { Aviso("No se pudo leer esa imagen."); return; }
                        ElementoLibre el = new ElementoLibre { EsImagen = true, Imagen = b, Ancho = 0.3f, Y = 0.15f };
                        d.Libres.Add(el); capaSel = "x." + el.Id; Cambio(); MostrarSeccion(5);
                    }
            }, wn);
            string[] paneles = { "Frente", "Lado izquierdo", "Lado derecho", "Trasera", "Tapa", "Fondo", "Colgador" };
            foreach (ElementoLibre el0 in d.Libres.ToList())
            {
                ElementoLibre el = el0;
                Tarjeta tj = new Tarjeta(AnchoInterno) { Color = Tema.Campo, Padding = new Padding(S(10), S(8), S(10), S(10)), Margin = new Padding(0, S(6), 0, S(2)) };
                grupo.Controls.Add(tj);
                int wi = AnchoInterno - S(20);
                Action<Control> poner = c => { c.Width = wi; c.Margin = new Padding(0, 0, 0, S(5)); tj.Controls.Add(c); };
                poner(new Rotulo(el.EsImagen ? "Imagen" : "Texto", Tema.Semi(9f), Tema.Texto, wi, S(22)));
                if (!el.EsImagen)
                {
                    Campo c = new Campo(el.Texto, 2);
                    c.Caja.BackColor = Tema.CampoHover;
                    c.Caja.TextChanged += (s, e) => { el.Texto = c.Valor; Cambio(); };
                    c.Paint += (s, e) => Tema.Relleno(e.Graphics, new RectangleF(0.5f, 0.5f, c.Width - 2, c.Height - 2), S(9), Tema.CampoHover);
                    poner(c);
                    Btn letra = new Btn("Aa   " + el.Fuente + "   ›") { Fantasma = true, Height = S(30), Font = Tema.F(9f) };
                    letra.Pulsado += () => { ElegirFuente("Fuente del texto libre", el.Texto, () => el.Fuente, v => el.Fuente = v); letra.Text = "Aa   " + el.Fuente + "   ›"; letra.Invalidate(); };
                    poner(letra);
                    Selector ef = new Selector(NombresEfecto, (int)el.Efecto);
                    ef.Cambiado += k => { el.Efecto = (EfectoTexto)k; Cambio(); };
                    poner(ef);
                    FlowLayoutPanel cols = new FlowLayoutPanel { Width = wi + S(6), AutoSize = true, Margin = new Padding(0), BackColor = Tema.Campo };
                    int wc = (wi - S(6)) / 2;
                    ColorChip c1 = new ColorChip("Color", Color.FromArgb(el.Color)) { Width = wc, Margin = new Padding(0, 0, S(6), S(5)) };
                    c1.Cambiado += x => { el.Color = x.ToArgb(); Cambio(); };
                    ColorChip c2 = new ColorChip("Contorno / 2º", Color.FromArgb(el.Color2)) { Width = wc, Margin = new Padding(0, 0, 0, S(5)) };
                    c2.Cambiado += x => { el.Color2 = x.ToArgb(); Cambio(); };
                    cols.Controls.Add(c1); cols.Controls.Add(c2);
                    tj.Controls.Add(cols);
                }
                Selector pn = new Selector(paneles, (int)el.Panel);
                pn.Cambiado += k => { el.Panel = (PanelCaja)k; Cambio(); };
                poner(pn);
                Deslizador dz = new Deslizador(el.Ancho * 100, 5, 100, "%");
                dz.Cambiado += v => { el.Ancho = v / 100; Cambio(); };
                poner(new Rotulo("Ancho", Tema.F(8.5f), Tema.Tenue, wi, S(20))); poner(dz);
                if (!el.EsImagen)
                {
                    Deslizador da = new Deslizador(el.Alto * 100, 3, 60, "%");
                    da.Cambiado += v => { el.Alto = v / 100; Cambio(); };
                    poner(new Rotulo("Alto", Tema.F(8.5f), Tema.Tenue, wi, S(20))); poner(da);
                }
                Deslizador rot = new Deslizador(el.Rotacion + 180, 0, 360, "°");
                rot.Cambiado += v => { el.Rotacion = v - 180; Cambio(); };
                poner(new Rotulo("Rotación (180 = recto)", Tema.F(8.5f), Tema.Tenue, wi, S(20))); poner(rot);
                Btn quitar = new Btn("Quitar", "") { Fantasma = true };
                quitar.Pulsado += () => { d.Libres.Remove(el); d.Capas.Remove("x." + el.Id); if (capaSel == "x." + el.Id) capaSel = null; Cambio(); MostrarSeccion(5); };
                poner(quitar);
            }

            Grupo("Sticker");
            Toggle("Mostrar sticker", d.MostrarSticker, v => d.MostrarSticker = v);
            Etq("Rápidos");
            FlowLayoutPanel rap = Fila();
            object[,] presets = {
                { "Exclusivo", "EXCLUSIVO", "", "FFD600", "141414" }, { "Chase", "CHASE", "EDICIÓN LIMITADA", "2E7D32", "FFFFFF" },
                { "Glow", "BRILLA", "EN LA OSCURIDAD", "76FF03", "141414" }, { "Metálico", "METÁLICO", "", "B0BEC5", "141414" },
                { "Flocked", "FLOCKED", "", "F48FB1", "141414" }, { "Limitada", "EDICIÓN", "LIMITADA", "D50000", "FFFFFF" },
                { "Convención", "CONVENCIÓN", "2026", "1E88E5", "FFFFFF" }, { "Especial", "EDICIÓN", "ESPECIAL", "7C4DFF", "FFFFFF" } };
            for (int i = 0; i < presets.GetLength(0); i++)
            {
                string t1 = (string)presets[i, 1], t2 = (string)presets[i, 2], c1 = (string)presets[i, 3], c2 = (string)presets[i, 4];
                Btn b = new Btn((string)presets[i, 0]) { Height = S(30), Margin = new Padding(0, 0, S(6), S(6)), Font = Tema.Semi(8.5f) };
                b.Ajustar();
                b.Pulsado += () =>
                {
                    d.MostrarSticker = true; d.Sticker = t1; d.Sticker2 = t2;
                    d.ColorSticker = Color.FromArgb(255, ColorTranslator.FromHtml("#" + c1)).ToArgb();
                    d.ColorTextoSticker = Color.FromArgb(255, ColorTranslator.FromHtml("#" + c2)).ToArgb();
                    MostrarSeccion(5); Cambio();
                };
                rap.Controls.Add(b);
            }
            CampoTxt("Texto principal", d.Sticker, v => d.Sticker = v);
            CampoTxt("Segunda línea (opcional)", d.Sticker2, v => d.Sticker2 = v);
            Sel("Forma", new[] { "Círculo", "Explosión", "Escudo", "Rectángulo", "Hexágono" }, (int)d.StickerForma, k => { d.StickerForma = (FormaSticker)k; Cambio(); });
            Sel("Posición", new[] { "Abajo a la derecha", "Abajo a la izquierda", "Sobre la ventana (sticker aparte)" }, (int)d.StickerPos, k => { d.StickerPos = (PosSticker)k; Cambio(); });
            Slider("Tamaño", d.StickerTam * 100, 50, 160, "%", v => d.StickerTam = v / 100);
            Colores("Fondo", Color.FromArgb(d.ColorSticker), (Action<Color>)(c => d.ColorSticker = c.ToArgb()),
                    "Texto", Color.FromArgb(d.ColorTextoSticker), (Action<Color>)(c => d.ColorTextoSticker = c.ToArgb()));
            Nota("\"Sobre la ventana\" no se imprime en la caja: sale en una hoja aparte para papel adhesivo y lo pegas sobre el acetato, como los originales.");
            Boton("Hoja de stickers (PDF)", "", () => ExportarArchivo("PDF|*.pdf", " - stickers.pdf", r => Exportar.HojaStickers(d, r)));

            Grupo("Lados de la caja");
            Sel("Diseño de los lados", new[] { "Personaje grande", "Nombre en vertical" }, (int)d.Lado, k => { d.Lado = (EstiloLado)k; Cambio(); });
            Nota("Si la ventana va a un lado, ese lado siempre lleva el nombre en vertical.");

            Grupo("Tapa y fondo");
            Toggle("Personaje asomado en la tapa", d.TapaPersonaje, v => d.TapaPersonaje = v);
            Toggle("Personaje asomado en el fondo", d.FondoPersonaje, v => d.FondoPersonaje = v);
            Nota("Necesita una imagen del personaje (sección Imágenes).");

            Grupo("Parte trasera");
            Toggle("\"Colecciónalos todos\" con el lote", d.ColeccionTrasera, v =>
            {
                d.ColeccionTrasera = v;
                if (v && d.Lote.Count == 0) SubirFotosColeccion();
                MostrarSeccion(seccion);
            });
            if (d.ColeccionTrasera)
            {
                Nota("Muestra hasta 6 personajes del lote en la trasera.");
                foreach (FilaLote fl in d.Lote.ToList())
                {
                    FilaLote item = fl;
                    FlowLayoutPanel fc = Fila();
                    int wNum = S(52), wBtn = S(34), wGap = S(6);
                    int wNom = AnchoInterno - wNum - wBtn * 2 - wGap * 3;
                    Campo cNom = new Campo(item.Nombre) { Width = wNom, Height = S(34), Marca = "Nombre", Margin = new Padding(0, 0, wGap, S(4)) };
                    cNom.Caja.TextChanged += (s, e) => { item.Nombre = cNom.Valor; Cambio(); };
                    Campo cNum = new Campo(item.Numero) { Width = wNum, Height = S(34), Marca = "Nº", Margin = new Padding(0, 0, wGap, S(4)) };
                    cNum.Caja.TextChanged += (s, e) => { item.Numero = cNum.Valor; Cambio(); };
                    Btn bImg = new Btn("", string.IsNullOrEmpty(item.Imagen) ? "" : "") { Width = wBtn, Height = S(34), Fantasma = string.IsNullOrEmpty(item.Imagen), Margin = new Padding(0, 0, wGap, S(4)) };
                    tips.SetToolTip(bImg, string.IsNullOrEmpty(item.Imagen) ? "Subir foto" : item.Imagen);
                    bImg.Pulsado += () =>
                    {
                        using (OpenFileDialog o = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" })
                            if (o.ShowDialog(this) == DialogResult.OK) { item.Imagen = o.FileName; item.ImagenBytes = LeerBytesSeguro(o.FileName); Cambio(); MostrarSeccion(seccion); }
                    };
                    Btn bDel = new Btn("", "") { Width = wBtn, Height = S(34), Fantasma = true, Margin = new Padding(0, 0, 0, S(4)) };
                    bDel.Pulsado += () => { d.Lote.Remove(item); Cambio(); MostrarSeccion(seccion); };
                    fc.Controls.Add(cNom); fc.Controls.Add(cNum); fc.Controls.Add(bImg); fc.Controls.Add(bDel);
                }
                Boton("Subir fotos de otros personajes", "", () => { SubirFotosColeccion(); MostrarSeccion(seccion); }, true);
                Boton("Abrir lista completa (Lote)   ›", null, () => MostrarSeccion(6));
            }
            Toggle("Ícono de advertencia 0-3 años", d.IconoAdvertencia, v => d.IconoAdvertencia = v);
            Toggle("Código de barras decorativo", d.MostrarCodigoBarras, v => { d.MostrarCodigoBarras = v; MostrarSeccion(seccion); });
            if (d.MostrarCodigoBarras)
            {
                Toggle("Usar código QR en vez de código de barras", d.UsarQR, v => { d.UsarQR = v; MostrarSeccion(seccion); });
                if (d.UsarQR)
                {
                    CampoTxt("Enlace o texto del QR", d.TextoQR, v => d.TextoQR = v);
                    Nota("Pon tu Instagram, TikTok, tienda o un mensaje. Cualquier cámara lo puede escanear.");
                }
                else
                    CampoTxt("Número del código de barras (vacío = automático)", d.CodigoBarrasTexto, v => d.CodigoBarrasTexto = v);
            }
        }

        static byte[] LeerBytesSeguro(string ruta) { try { return string.IsNullOrEmpty(ruta) || !File.Exists(ruta) ? null : File.ReadAllBytes(ruta); } catch { return null; } }

        void SubirFotosColeccion()
        {
            using (OpenFileDialog o = new OpenFileDialog { Title = "Elige las fotos de los otros personajes (puedes elegir varias)", Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp", Multiselect = true })
            {
                if (o.ShowDialog(this) != DialogResult.OK) return;
                int n = d.Lote.Count + 1;
                foreach (string archivo in o.FileNames)
                {
                    d.Lote.Add(new FilaLote { Nombre = Path.GetFileNameWithoutExtension(archivo), Numero = n.ToString("00"), Imagen = archivo, ImagenBytes = LeerBytesSeguro(archivo) });
                    n++;
                }
                Cambio();
            }
        }

        void SecImagenes()
        {
            Cabecera("Imágenes", "PNG con fondo transparente se ve mejor.");
            BloqueImagen("Personaje", "Aparece en los lados y atrás (en la ventana frontal va el acetato).", () => d.ImgPersonaje, b => { d.ImgPersonaje = b; originalPj = null; });
            Slider("Tamaño", d.PersonajeEscala * 100, 20, 200, "%", v => d.PersonajeEscala = v / 100);
            Slider("Posición vertical", d.PersonajeY * 100 + 50, 0, 100, "", v => d.PersonajeY = (v - 50) / 100);
            Toggle("Mostrar en los lados", d.PersonajeEnLados, v => d.PersonajeEnLados = v);
            Toggle("Mostrar en la ventana frontal (solo vista previa)", d.PersonajeEnVentana, v => d.PersonajeEnVentana = v);

            Grupo("Quitar fondo");
            Nota("Borra el fondo liso (blanco o de un color) que rodea al personaje. Sube la tolerancia si quedan restos.");
            Slider("Tolerancia", tolFondo, 10, 200, "", v => tolFondo = (int)v);
            FlowLayoutPanel ff = Fila();
            int wb = (AnchoInterno - S(6)) / 2;
            BotonEn(ff, "Quitar fondo", "", () =>
            {
                if (d.ImgPersonaje == null) { Aviso("Primero elige la imagen del personaje."); return; }
                Cursor = Cursors.WaitCursor;
                try
                {
                    if (originalPj == null) originalPj = d.ImgPersonaje;
                    d.ImgPersonaje = Renderizador.QuitarFondo(originalPj, tolFondo);
                    minis.Clear(); claveMinis = null; Cambio(); MostrarSeccion(4); Toast("Fondo quitado", null, 3);
                }
                finally { Cursor = Cursors.Default; }
            }, wb).Primario = true;
            BotonEn(ff, "Restaurar original", "", () =>
            {
                if (originalPj == null) return;
                d.ImgPersonaje = originalPj; originalPj = null; Cambio(); MostrarSeccion(4);
            }, wb);

            Grupo("Borde blanco tipo sticker");
            Toggle("Borde blanco alrededor del personaje", d.BordeBlanco, v => d.BordeBlanco = v);
            Slider("Grosor del borde", d.BordeGrosor * 100, 1, 8, "%", v => d.BordeGrosor = v / 100);
            Nota("Funciona con imágenes sin fondo (PNG transparente o después de \"Quitar fondo\").");
            Num("Alto del sticker del personaje", d.StickerPjCm * 10, 20, 250, 5, 0, "mm", v => d.StickerPjCm = v / 10);
            FlowLayoutPanel fs = Fila();
            BotonEn(fs, "Sticker PNG", "", () => ExportarArchivo("PNG transparente|*.png", " - sticker personaje.png", r => Exportar.StickerPersonaje(d, r)), wb);
            BotonEn(fs, "Hoja de stickers", "", () => ExportarArchivo("PDF|*.pdf", " - stickers personaje.pdf", r => Exportar.StickerPersonaje(d, r)), wb);
            Nota("El PNG transparente se sube directo a Cricut Design Space: detecta el contorno blanco y lo corta solo.");
            Boton("Stickers con línea de corte (PDF + SVG)", "", () => ExportarArchivo("PDF|*.pdf", " - stickers corte.pdf", r => Exportar.StickersConCorte(d, r)));
            Nota("Para Silhouette / Cricut: imprime el PDF (trae marcas de registro) y corta con el SVG del mismo nombre.");
            if (d.VentanaPos == PosVentana.Doble && d.Producto == Producto.Caja)
                BloqueImagen("Personaje 2 (segunda ventana)", "Si no eliges una, se repite el personaje 1.", () => d.ImgPersonaje2, b => d.ImgPersonaje2 = b);
            BloqueImagen("Arte de los lados", "Opcional. Reemplaza al personaje en los lados.", () => d.ImgLateral, b => d.ImgLateral = b);
            BloqueImagen("Imagen de la parte trasera", "Opcional. Va en la zona central trasera (sin texto ocupa todo el ancho). Si no eliges una, usa la de los lados o el personaje.", () => d.ImgTrasera, b => d.ImgTrasera = b);
            Toggle("Cuadro semitransparente detrás de la imagen", d.CuadroImagenTrasera, v => d.CuadroImagenTrasera = v);
            BloqueImagen("Logo de la franquicia", "Reemplaza el texto de la franquicia.", () => d.ImgLogo, b => d.ImgLogo = b);
            BloqueImagen("Fondo propio (toda la caja)", "Reemplaza el patrón de fondo en todos los paneles.", () => d.ImgFondo, b => d.ImgFondo = b);
            BloqueImagen("Fondo solo del frente", "Tiene prioridad sobre el fondo general.", () => d.ImgFondoFrente, b => d.ImgFondoFrente = b);
            if (d.Producto == Producto.Caja) BloqueImagen("Fondo de los lados", "Para los dos lados.", () => d.ImgFondoLados, b => d.ImgFondoLados = b);
            BloqueImagen("Fondo de la trasera", d.Colgador ? "También se usa en el colgador." : "Solo para la parte de atrás.", () => d.ImgFondoTrasera, b => d.ImgFondoTrasera = b);
            if (d.Producto == Producto.Caja) BloqueImagen("Fondo de tapa y fondo", "Para las tapas de arriba y abajo.", () => d.ImgFondoTapas, b => d.ImgFondoTapas = b);
        }

        void BloqueImagen(string t, string desc, Func<byte[]> get, Action<byte[]> set)
        {
            Grupo(t);
            Nota(desc);
            FlowLayoutPanel f = Fila();
            Panel vista = new Panel { Width = S(84), Height = S(84), Margin = new Padding(0, S(4), S(10), 0), BackColor = Tema.Tarjeta };
            Image img = Renderizador.Img(get());
            vista.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Tema.Relleno(g, new RectangleF(0, 0, vista.Width - 1, vista.Height - 1), S(10), Tema.Campo);
                if (img != null) Renderizador.DibujarContener(g, img, new RectangleF(S(6), S(6), vista.Width - S(12), vista.Height - S(12)), 1, 0, false);
                else using (Font fi = Tema.Icono(18f)) using (SolidBrush b = new SolidBrush(Tema.Tenue)) using (StringFormat sf = Tema.Centro())
                        g.DrawString("", fi, b, new RectangleF(0, 0, vista.Width, vista.Height), sf);
            };
            f.Controls.Add(vista);
            FlowLayoutPanel col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, S(4), 0, 0), BackColor = Tema.Tarjeta, WrapContents = false };
            int w = AnchoInterno - S(96);
            Btn elegir = new Btn(img == null ? "Elegir imagen" : "Cambiar", "") { Width = w, Margin = new Padding(0, 0, 0, S(6)) };
            Btn quitar = new Btn("Quitar", "") { Width = w, Fantasma = true, Margin = new Padding(0) };
            elegir.Pulsado += () =>
            {
                using (OpenFileDialog o = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" })
                    if (o.ShowDialog(this) == DialogResult.OK)
                    {
                        byte[] b = File.ReadAllBytes(o.FileName);
                        if (Renderizador.Img(b) == null) { Aviso("No se pudo leer esa imagen. Prueba con PNG o JPG."); return; }
                        set(b); img = Renderizador.Img(b); elegir.Text = "Cambiar"; vista.Invalidate(); elegir.Invalidate(); Cambio();
                    }
            };
            quitar.Pulsado += () => { set(null); img = null; elegir.Text = "Elegir imagen"; vista.Invalidate(); elegir.Invalidate(); Cambio(); };
            // arrastrar una imagen directo a este recuadro
            vista.AllowDrop = true;
            vista.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            vista.DragDrop += (s, e) =>
            {
                string[] a = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (a == null || a.Length == 0) return;
                try
                {
                    byte[] b = File.ReadAllBytes(a[0]);
                    if (Renderizador.Img(b) == null) { Toast("No se pudo leer esa imagen", null, 3); return; }
                    set(b); img = Renderizador.Img(b); elegir.Text = "Cambiar"; vista.Invalidate(); elegir.Invalidate(); Cambio();
                }
                catch (Exception ex) { Toast(ex.Message, null, 4); }
            };
            tips.SetToolTip(vista, "Arrastra una imagen aquí");
            col.Controls.Add(elegir); col.Controls.Add(quitar);
            f.Controls.Add(col);
        }

        void SecLote()
        {
            Cabecera("Lote", "Muchas cajas con el mismo estilo.");
            Grupo("Personajes");
            Nota("Lo que dejes vacío toma el valor de la caja actual. Tip: arrastra varias imágenes a la app y se crea un personaje por cada una.");
            foreach (FilaLote fl in d.Lote.ToList()) FilaPersonaje(fl);
            if (d.Lote.Count == 0) Nota("Todavía no hay personajes. Agrega uno o pega una lista.");
            FlowLayoutPanel f = Fila();
            int w = (AnchoInterno - S(6)) / 2;
            BotonEn(f, "Agregar", "", () => { d.Lote.Add(new FilaLote()); MostrarSeccion(6); }, w);
            BotonEn(f, "Pegar lista", "", PegarLista, w);

            Grupo("Generar todas" + (d.Lote.Count > 0 ? "  (" + d.Lote.Count(x => !string.IsNullOrWhiteSpace(x.Nombre)) + ")" : ""));
            Boton("Exportar PDF de todas", "", () => { List<Diseno> l = Exportar.DesdeLote(d); if (Hay(l)) ExportarPdfCasa(l); }, true);
            FlowLayoutPanel f2 = Fila();
            BotonEn(f2, "Imprimir", "", () => { List<Diseno> l = Exportar.DesdeLote(d); if (Hay(l)) Imprimir(l, false); }, w);
            BotonEn(f2, "PDF imprenta", "", () => { List<Diseno> l = Exportar.DesdeLote(d); if (Hay(l)) ExportarPdfImprenta(l); }, w);
            BotonEn(f2, "PNG en carpeta", "", () => { List<Diseno> l = Exportar.DesdeLote(d); if (Hay(l)) ExportarCarpeta(l); }, w);
            BotonEn(f2, "Vaciar lista", "", () => { if (Confirmar("¿Borrar todos los personajes de la lista?")) { d.Lote.Clear(); MostrarSeccion(6); } }, w);
        }

        void FilaPersonaje(FilaLote fl)
        {
            Tarjeta fila = new Tarjeta(AnchoInterno) { Color = Tema.Campo, Padding = new Padding(S(10), S(8), S(10), S(8)), Margin = new Padding(0, S(4), 0, S(4)) };
            fila.FlowDirection = FlowDirection.LeftToRight; fila.WrapContents = true;
            int ancho = AnchoInterno - S(20);
            Func<string, string, int, Action<string>, Campo> c = (marca, valor, w, set) =>
            {
                Campo x = new Campo(valor) { Width = w, Height = S(34), Marca = marca, Margin = new Padding(0, 0, S(6), S(6)) };
                x.Caja.BackColor = Tema.CampoHover;
                x.Caja.TextChanged += (s, e) => { set(x.Valor); if (d.ColeccionTrasera) Cambio(); };
                x.Paint += (s, e) => Tema.Relleno(e.Graphics, new RectangleF(0.5f, 0.5f, x.Width - 2, x.Height - 2), S(8), Tema.CampoHover);
                fila.Controls.Add(x);
                return x;
            };
            int iconos = S(34) * 2 + S(6);
            c("Nombre", fl.Nombre, ancho - iconos - S(6), v => fl.Nombre = v);
            Btn img = new Btn("", string.IsNullOrEmpty(fl.Imagen) ? "" : "") { Width = S(34), Height = S(34), Fantasma = string.IsNullOrEmpty(fl.Imagen), Margin = new Padding(0, 0, S(6), S(6)) };
            tips.SetToolTip(img, string.IsNullOrEmpty(fl.Imagen) ? "Elegir imagen" : fl.Imagen);
            img.Pulsado += () =>
            {
                using (OpenFileDialog o = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" })
                    if (o.ShowDialog(this) == DialogResult.OK) { fl.Imagen = o.FileName; fl.ImagenBytes = LeerBytesSeguro(o.FileName); img.Icono = ""; img.Fantasma = false; img.Invalidate(); if (d.ColeccionTrasera) Cambio(); }
            };
            Btn borrar = new Btn("", "") { Width = S(34), Height = S(34), Fantasma = true, Margin = new Padding(0, 0, 0, S(6)) };
            borrar.Pulsado += () => { d.Lote.Remove(fl); if (d.ColeccionTrasera) Cambio(); MostrarSeccion(6); };
            fila.Controls.Add(img); fila.Controls.Add(borrar);
            int w3 = (ancho - S(12)) / 3;
            c("Franquicia", fl.Franquicia, w3 + S(20), v => fl.Franquicia = v);
            c("Nº", fl.Numero, w3 - S(40), v => fl.Numero = v);
            Campo ult = c("Subtítulo", fl.Subtitulo, w3 + S(20), v => fl.Subtitulo = v);
            ult.Margin = new Padding(0, 0, 0, S(6));
            grupo.Controls.Add(fila);
        }

        bool Hay(List<Diseno> l)
        {
            if (l.Count == 0) { Aviso("La lista está vacía. Agrega al menos un nombre."); return false; }
            return true;
        }

        void PegarLista()
        {
            using (Form f = new Form
            {
                Text = "Pegar lista", ClientSize = new Size(S(520), S(420)), StartPosition = FormStartPosition.CenterParent, BackColor = Tema.Panel, ForeColor = Tema.Texto,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, Padding = new Padding(S(18)), Font = Tema.F(9.5f)
            })
            {
                f.HandleCreated += (s, e) => Tema.TituloOscuro(f);
                Rotulo r1 = new Rotulo("Un personaje por línea", Tema.Semi(11f), Tema.Texto, S(480), S(26)) { Dock = DockStyle.Top };
                Rotulo r2 = new Rotulo("Nombre ; Franquicia ; Número ; Subtítulo  — solo el nombre es obligatorio", Tema.F(8.5f), Tema.Tenue, S(480), S(28)) { Dock = DockStyle.Top };
                Campo tb = new Campo("Goku;Dragon Ball Z;01\nVegeta;Dragon Ball Z;02\nPiccolo;Dragon Ball Z;03", 10) { Dock = DockStyle.Fill };
                tb.Caja.Font = new Font("Consolas", 10.5f);
                Panel pie = new Panel { Dock = DockStyle.Bottom, Height = S(56), BackColor = Tema.Panel };
                Btn ok = new Btn("Agregar a la lista", "", true) { Width = S(200) };
                Btn cancelar = new Btn("Cancelar") { Width = S(110), Fantasma = true };
                ok.Location = new Point(S(484) - ok.Width, S(14)); cancelar.Location = new Point(ok.Left - cancelar.Width - S(8), S(14));
                ok.Pulsado += () => { f.DialogResult = DialogResult.OK; };
                cancelar.Pulsado += () => { f.DialogResult = DialogResult.Cancel; };
                pie.Controls.Add(ok); pie.Controls.Add(cancelar);
                f.Controls.Add(tb); f.Controls.Add(pie); f.Controls.Add(r2); f.Controls.Add(r1);
                tb.BringToFront();
                if (f.ShowDialog(this) != DialogResult.OK) return;
                foreach (string linea in tb.Valor.Split('\n'))
                {
                    if (string.IsNullOrWhiteSpace(linea)) continue;
                    string[] p = linea.Split(new[] { ';', '\t', '|' });
                    Func<int, string> v = i => i < p.Length ? p[i].Trim() : "";
                    d.Lote.Add(new FilaLote { Nombre = v(0), Franquicia = v(1), Numero = v(2), Subtitulo = v(3) });
                }
                MostrarSeccion(6);
            }
        }

        void SecExportar()
        {
            Cabecera("Exportar", "Imprime siempre al 100% (tamaño real).");
            Grupo("Impresora de casa");
            Sel("Papel", Papel.Lista.Select(p => p.Nombre), papelSel, k => { papelSel = k; MostrarSeccion(7); RegenerarCache(); lienzo.Invalidate(); });
            Troquel t = new Troquel(d);
            RectangleF cont = new RectangleF(0, 0, t.AnchoTotal + 2 * d.SangradoMm, t.AltoTotal + 2 * d.SangradoMm);
            List<Hoja> hojas = Exportar.Dividir(cont, Papel.Lista[papelSel].W, Papel.Lista[papelSel].H, 7f);
            Diseno dp = Exportar.ParaDosPartes(d, Papel.Lista[papelSel].W, Papel.Lista[papelSel].H);
            List<Exportar.Parte> partes = Exportar.Partes(dp, new Troquel(dp), Papel.Lista[papelSel].W, Papel.Lista[papelSel].H, Exportar.MargenCasa);
            Etq("Cómo dividir la caja");
            Segmentado modo = new Segmentado(AnchoInterno, "Por partes (dobleces)", "Mosaico") { Indice = Exportar.PorPartes ? 0 : 1 };
            modo.Cambiado += k => { Exportar.PorPartes = k == 0; MostrarSeccion(7); RegenerarCache(); lienzo.Invalidate(); };
            Agregar(modo);
            if (hojas.Count == 1) Nota("Cabe completa en una hoja de este papel.");
            else if (Exportar.PorPartes && partes != null)
            {
                Nota(partes.Count == 2
                    ? "Sale en 2 mitades, cortadas justo en la esquina de la caja (no se nota al armarla). La mitad 1 trae una pestaña \"PEGAR AQUÍ\" que va por dentro de la mitad 2."
                    : string.Format("Sale en {0} partes cortadas por los dobleces (nunca a mitad de un panel).", partes.Count));
                if (dp.GuardapolvoSimple)
                    Nota("Para que quepa en 2 mitades en este papel, cada tapa lleva una sola aleta interior en vez de dos. La caja cierra igual.");
            }
            else
                Nota(string.Format("Se imprime en mosaico: {0} hojas ({1} × {2}) que se pegan con guías azules.", hojas.Count, hojas[0].Columnas, hojas[0].Filas));
            if (hojas.Count > 1)
            {
                string mejor = Exportar.PapelParaDosPartes(d);
                if (Exportar.PorPartes && (partes == null || partes.Count > 2))
                {
                    Nota("Esta caja es muy grande para salir en 2 mitades en este papel." + (mejor != null ? " Cabría en 2 en: " + mejor + "." : ""));
                    TipoCaja fig = TipoCaja.Predeterminadas.FirstOrDefault(x => x.Nombre.Contains("compacta"));
                    if (fig != null && d.TipoCajaNombre != fig.Nombre)
                        Boton("Usar caja para figura de 120 mm (sale en 2 mitades)", "", () =>
                        {
                            d.AplicarTipoCaja(fig);
                            MostrarSeccion(7); Cambio();
                        }, true);
                }
            }
            Boton("Ver cómo sale (mitades, fondo y base)", "", () => VerHojas(d));
            Toggle("Líneas de corte y doblez", lineasPdf, v => lineasPdf = v);
            Toggle("Acomodar varias cajas por hoja", acomodar, v => acomodar = v);
            Num("Copias de cada caja", copias, 1, 50, 1, 0, "", v => copias = (int)v);
            Nota("Las cajas pequeñas (y las copias) se acomodan juntas en la misma hoja para ahorrar papel.");
            Boton("Exportar PDF", "", () => ExportarPdfCasa(new List<Diseno> { d }), true);
            FlowLayoutPanel f = Fila();
            int w = (AnchoInterno - S(6)) / 2;
            BotonEn(f, "Imprimir", "", () => Imprimir(new List<Diseno> { d }, false), w);
            BotonEn(f, "Vista previa", "", () => Imprimir(new List<Diseno> { d }, true), w);

            Grupo("Cricut / Silhouette");
            Boton("SVG con imagen y corte", "", () => ExportarArchivo("SVG|*.svg", ".svg", r => Exportar.Svg(d, r, true)));
            Boton("SVG solo troquel", "", () => ExportarArchivo("SVG|*.svg", " - troquel.svg", r => Exportar.Svg(d, r, false)));
            Nota("Rojo = corte, azul = doblez (cámbialo a Score en Design Space).");

            Grupo("Piezas extra");
            Nota("Acetato: el plástico transparente de la ventana, con 8 mm extra para pegarlo por dentro.");
            FlowLayoutPanel fa = Fila();
            BotonEn(fa, "Acetato PDF", "", () => ExportarArchivo("PDF|*.pdf", " - acetato.pdf", r => Exportar.Acetato(d, r)), w);
            BotonEn(fa, "Acetato SVG", "", () => ExportarArchivo("SVG|*.svg", " - acetato.svg", r => Exportar.Acetato(d, r)), w);
            Nota("Base interna: cartón que sostiene la figura (pared trasera, piso y ceja).");
            FlowLayoutPanel fb = Fila();
            BotonEn(fb, "Base PDF", "", () => ExportarArchivo("PDF|*.pdf", " - base interna.pdf", r => Exportar.BaseInterna(d, r)), w);
            BotonEn(fb, "Base SVG", "", () => ExportarArchivo("SVG|*.svg", " - base interna.svg", r => Exportar.BaseInterna(d, r)), w);

            Grupo("Print & Cut (Silhouette / Cricut)");
            Nota("PDF con marcas de registro + SVG de corte en la misma posición. La caja desplegada debe caber en una hoja carta (Pocket, Mini, blíster).");
            Boton("Caja Print & Cut (PDF + SVG)", "", () => ExportarArchivo("PDF|*.pdf", " - print and cut.pdf", r => Exportar.PrintAndCut(d, r)));

            Grupo("Mockup para redes o tienda");
            Sel("Escena", Exportar.Escenas, escenaMockup, k => { escenaMockup = k; MostrarSeccion(7); });
            if (escenaMockup == 4)
                Boton(fotoMockup == null ? "Elegir mi foto de fondo" : "Cambiar foto de fondo", "", () =>
                {
                    using (OpenFileDialog o = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" })
                        if (o.ShowDialog(this) == DialogResult.OK) { fotoMockup = File.ReadAllBytes(o.FileName); MostrarSeccion(7); }
                });
            string[] formatos = { "Cuadrado (2160 × 2160)", "Vertical Instagram (2160 × 2700)", "Horizontal (3840 × 2160)" };
            Sel("Formato", formatos, formatoMockup, k => formatoMockup = k);
            Toggle("Incluir las cajas del lote (hasta 5)", mockupLote, v => mockupLote = v);
            Nota("Usa el ángulo actual de la vista 3D.");
            Boton("Crear mockup (PNG)", "", () =>
            {
                List<Diseno> cajas = mockupLote ? Exportar.DesdeLote(d) : new List<Diseno>();
                if (cajas.Count == 0) cajas.Add(d);
                int[,] tam = { { 2160, 2160 }, { 2160, 2700 }, { 3840, 2160 } };
                float yv = modo3D ? yaw : -28, pv = modo3D ? Math.Max(0, Math.Min(25, pitch)) : 10;
                ExportarArchivo("PNG|*.png", " - mockup.png", r => { using (Bitmap b = Exportar.Mockup(cajas, escenaMockup, fotoMockup, tam[formatoMockup, 0], tam[formatoMockup, 1], yv, pv)) b.Save(r, System.Drawing.Imaging.ImageFormat.Png); });
            }, true);
            FlowLayoutPanel f3 = Fila();
            BotonEn(f3, "3D transparente", "", () => ExportarArchivo("PNG|*.png", " - 3D.png", r => Exportar.Imagen3D(d, yaw, pitch, r, true)), w);
            BotonEn(f3, "3D fondo oscuro", "", () => ExportarArchivo("PNG|*.png", " - 3D oscuro.png", r => Exportar.Imagen3D(d, yaw, pitch, r, false)), w);

            Grupo("Video giratorio");
            Nota("La caja da una vuelta completa sobre la escena elegida arriba. El MP4 sirve para Instagram, TikTok y WhatsApp.");
            FlowLayoutPanel fv = Fila();
            BotonEn(fv, "Video MP4", "", () => ExportarArchivo("Video MP4|*.mp4", " - giro.mp4", r => Exportar.VideoGiratorio(d, r, escenaMockup, fotoMockup, m => Toast(m, null, 60))), w);
            BotonEn(fv, "GIF animado", "", () => ExportarArchivo("GIF|*.gif", " - giro.gif", r => Exportar.VideoGiratorio(d, r, escenaMockup, fotoMockup, m => Toast(m, null, 60))), w);

            Grupo("Láser e imprenta");
            Toggle("PDF de imprenta en CMYK", cmyk, v => cmyk = v);
            Nota("CMYK es el formato que piden las imprentas profesionales. El troquel va en una página aparte.");
            Boton("PDF imprenta (tamaño real + troquel)", "", () => ExportarPdfImprenta(new List<Diseno> { d }));
            Boton("DXF para láser o plotter", "", () => ExportarArchivo("DXF|*.dxf", ".dxf", r => Exportar.Dxf(d, r)));

            Grupo("Imagen");
            FlowLayoutPanel f2 = Fila();
            BotonEn(f2, "PNG 300 dpi", "", () => ExportarArchivo("PNG|*.png", ".png", r => Exportar.Png(d, r, false)), w);
            BotonEn(f2, "PNG con líneas", "", () => ExportarArchivo("PNG|*.png", " - lineas.png", r => Exportar.Png(d, r, true)), w);
        }

        // =================== exportación ===================
        string NombreArchivo(string sufijo)
        {
            string n = (d.Nombre ?? "caja").Replace("\n", " ");
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return "Caja - " + n.Trim() + sufijo;
        }

        void ExportarArchivo(string filtro, string sufijo, Action<string> accion)
        {
            using (SaveFileDialog s = new SaveFileDialog { Filter = filtro, FileName = NombreArchivo(sufijo) })
            {
                if (s.ShowDialog(this) != DialogResult.OK) return;
                Trabajar(() => accion(s.FileName), s.FileName);
            }
        }

        void Trabajar(Action a, string ruta)
        {
            Cursor = Cursors.WaitCursor;
            Toast("Generando…", null, 60);
            try { a(); Toast("Guardado · clic aquí para abrir la carpeta", ruta, 8); }
            catch (Exception ex) { toast = null; Aviso("No se pudo exportar:\n" + ex.Message); }
            finally { Cursor = Cursors.Default; }
        }

        void ExportarPdfCasa(List<Diseno> l)
        {
            if (!AvisoDosMitades(l)) return;
            ExportarArchivo("PDF|*.pdf", l.Count > 1 ? " (lote).pdf" : ".pdf", r => Exportar.PdfCasa(l, Papel.Lista[papelSel], lineasPdf, r, m => Toast(m, null, 60), acomodar, copias));
        }

        void ExportarPdfImprenta(List<Diseno> l)
        {
            ExportarArchivo("PDF|*.pdf", l.Count > 1 ? " (lote imprenta).pdf" : (cmyk ? " - imprenta CMYK.pdf" : " - imprenta.pdf"), r => Exportar.PdfImprenta(l, r, m => Toast(m, null, 60), cmyk));
        }

        float figAlto = 12f, figAncho, figFondo;
        bool acomodar = true, cmyk, mockupLote;
        int copias = 1, escenaMockup, formatoMockup;
        byte[] fotoMockup;

        // =================== proyecto: plantillas y autoguardado ===================
        void SecProyecto()
        {
            Cabecera("Proyecto", "Plantillas, autoguardado y atajos.");
            Grupo("Plantillas");
            Nota("Guarda esta caja como plantilla para empezar otras iguales (por ejemplo una serie de personajes con el mismo diseño).");
            Boton("Guardar esta caja como plantilla", "", () =>
            {
                string n = Preguntar("Nombre de la plantilla", d.Franquicia + " - " + d.Estilo.Nombre);
                if (string.IsNullOrWhiteSpace(n)) return;
                try { d.Guardar(Usuario.RutaPlantilla(n.Trim())); Toast("Plantilla guardada: " + n.Trim(), null, 3); MostrarSeccion(9); }
                catch (Exception ex) { Aviso("No se pudo guardar la plantilla:\n" + ex.Message); }
            }, true);
            List<string> pl = Usuario.Plantillas();
            if (pl.Count == 0) Nota("Todavía no tienes plantillas.");
            foreach (string nombre in pl)
            {
                string n = nombre;
                FlowLayoutPanel fila = Fila();
                Btn usar = new Btn(n, "") { Width = AnchoInterno - S(46), Margin = new Padding(0, 0, S(6), S(6)) };
                usar.Pulsado += () =>
                {
                    if (sucio && !Confirmar("Hay cambios sin guardar. ¿Empezar desde la plantilla \"" + n + "\"?")) return;
                    try { NuevoDiseno(Diseno.Abrir(Usuario.RutaPlantilla(n)), null); sucio = true; Toast("Nueva caja desde la plantilla \"" + n + "\"", null, 4); }
                    catch (Exception ex) { Aviso("No se pudo abrir la plantilla:\n" + ex.Message); }
                };
                Btn borrar = new Btn("", "") { Width = S(38), Fantasma = true, Margin = new Padding(0, 0, 0, S(6)) };
                tips.SetToolTip(borrar, "Eliminar plantilla");
                borrar.Pulsado += () => { if (Confirmar("¿Eliminar la plantilla \"" + n + "\"?")) { try { File.Delete(Usuario.RutaPlantilla(n)); } catch { } MostrarSeccion(9); } };
                fila.Controls.Add(usar); fila.Controls.Add(borrar);
            }

            Grupo("Autoguardado");
            Nota("Mientras trabajas, la app guarda una copia cada 2 minutos. Si se cierra de golpe, al abrirla te ofrece recuperar el trabajo.");
            Boton("Abrir la carpeta de mis datos", "", () => AbrirCarpeta(Usuario.Carpeta));

            Grupo("Atajos de teclado");
            Nota("Ctrl+Z deshacer · Ctrl+Y rehacer · Ctrl+S guardar · Ctrl+O abrir · Ctrl+P imprimir\nEn la vista Plano: clic para seleccionar, arrastrar para mover, Ctrl+rueda para el tamaño, Supr para ocultar, Esc para soltar.\nArrastra a la app: imágenes (personaje), varias imágenes (lote), fuentes .ttf/.otf o proyectos .cajapop.");
        }

        void ExportarCarpeta(List<Diseno> l)
        {
            using (FolderBrowserDialog f = new FolderBrowserDialog { Description = "Carpeta donde guardar las cajas" })
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                Trabajar(() =>
                {
                    int i = 0;
                    foreach (Diseno x in l)
                    {
                        i++; Toast(string.Format("Caja {0} de {1}…", i, l.Count), null, 60);
                        string n = (x.Nombre ?? "caja").Replace("\n", " ");
                        foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
                        Exportar.Png(x, Path.Combine(f.SelectedPath, i.ToString("00") + " - " + n + ".png"), false);
                    }
                }, f.SelectedPath);
            }
        }

        /// Si alguna caja no sale en 2 mitades en el papel elegido, avisa (y deja seguir si el usuario quiere)
        bool AvisoDosMitades(List<Diseno> l)
        {
            if (!Exportar.PorPartes) return true;
            Papel p = Papel.Lista[papelSel];
            Diseno malo = l.FirstOrDefault(x => Exportar.CuantasPartes(x, p) > 2 || Exportar.CuantasPartes(x, p) == 0);
            if (malo == null) return true;
            int np = Exportar.CuantasPartes(malo, p);
            if (np > 2)
            {
                string sug = (malo.TipoCajaNombre ?? "").Contains("compacta") ? "" : "\n\nPara figuras de 120 mm cabe en 2 mitades usando \"Figura 120 mm (compacta)\".";
                return Confirmar("\"" + malo.Nombre + "\" saldrá en " + np + " partes cortadas por los dobleces en " + p.Nombre + " (para que al unirlas no se noten las marcas)." + sug + "\n\n¿Continuar?");
            }
            return Confirmar("\"" + malo.Nombre + "\" es más grande que una hoja de " + p.Nombre + " por panel y usará mosaico.\n\n" + Exportar.MedidaMaxDosMitades(malo, p) + "\n\n¿Seguir de todos modos?");
        }

        void Imprimir(List<Diseno> l, bool vista)
        {
            if (!vista && !AvisoDosMitades(l)) return;
            try
            {
                PrintDocument doc = Exportar.Documento(l, lineasPdf);
                Papel pap = Papel.Lista[papelSel];
                int w100 = (int)Math.Round(pap.W / 0.254f), h100 = (int)Math.Round(pap.H / 0.254f);
                PaperSize encontrado = doc.PrinterSettings.PaperSizes.Cast<PaperSize>().FirstOrDefault(p => Math.Abs(p.Width - w100) <= 15 && Math.Abs(p.Height - h100) <= 15);
                doc.DefaultPageSettings.PaperSize = encontrado ?? new PaperSize(pap.Nombre, w100, h100);
                doc.DefaultPageSettings.Landscape = false;
                if (vista)
                {
                    using (PrintPreviewDialog pv = new PrintPreviewDialog { Document = doc, Width = S(1000), Height = S(800) }) pv.ShowDialog(this);
                    return;
                }
                using (PrintDialog pd = new PrintDialog { Document = doc, UseEXDialog = true })
                    if (pd.ShowDialog(this) == DialogResult.OK) { Toast("Enviando a la impresora…", null, 4); doc.Print(); Toast("Enviado a la impresora", null, 4); }
            }
            catch (Exception ex) { Aviso("No se pudo imprimir:\n" + ex.Message); }
        }

        void AbrirCarpeta(string ruta)
        {
            try
            {
                if (Directory.Exists(ruta)) System.Diagnostics.Process.Start("explorer.exe", "\"" + ruta + "\"");
                else System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + ruta + "\"");
            }
            catch { }
        }

        // =================== proyecto ===================
        /// Ventana que muestra las hojas tal como saldrán de la impresora (mitades + fondo + base)
        void VerHojas(Diseno dis)
        {
            Toast("Preparando la vista de las hojas…", null, 30);
            List<KeyValuePair<string, Bitmap>> hojas;
            try { hojas = Exportar.VistaHojas(dis, Papel.Lista[papelSel], true, 4f); }
            catch (Exception ex) { Aviso("No se pudo preparar la vista:\n" + ex.Message); return; }
            Toast("Listo", null, 1);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            using (Form f = new Form
            {
                Text = "Así sale en " + Papel.Lista[papelSel].Nombre + " · imprime al 100%", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(Math.Min(area.Width - S(80), S(1300)), Math.Min(area.Height - S(80), S(860))),
                BackColor = Tema.Fondo, ForeColor = Tema.Texto, Font = Tema.F(10f), ShowInTaskbar = false, MinimizeBox = false
            })
            {
                f.HandleCreated += (s, e) => Tema.TituloOscuro(f);
                FlowLayoutPanel cont = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false, BackColor = Tema.Fondo, Padding = new Padding(S(16)) };
                f.Controls.Add(cont);
                Tema.ScrollOscuro(cont);
                int alto = f.ClientSize.Height - S(90);
                foreach (KeyValuePair<string, Bitmap> h in hojas)
                {
                    Bitmap img = h.Value;
                    int ancho = (int)(alto * (float)img.Width / img.Height);
                    Panel tarjeta = new Panel { Width = ancho + S(16), Height = alto + S(44), Margin = new Padding(0, 0, S(14), 0), BackColor = Tema.Tarjeta };
                    Label tit = new Label { Text = h.Key, Dock = DockStyle.Top, Height = S(32), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Tema.Texto, Font = new Font(Tema.F(10.5f), FontStyle.Bold) };
                    PictureBox pb = new PictureBox { Image = img, SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(S(8), S(36), ancho, alto), BackColor = Color.White };
                    tarjeta.Controls.Add(pb); tarjeta.Controls.Add(tit);
                    cont.Controls.Add(tarjeta);
                }
                f.ShowDialog(this);
            }
            foreach (KeyValuePair<string, Bitmap> h in hojas) h.Value.Dispose();
        }

        bool Confirmar(string t) { return MessageBox.Show(this, t, "Cajas Pop Studio", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }
        void Aviso(string t) { MessageBox.Show(this, t, "Cajas Pop Studio", MessageBoxButtons.OK, MessageBoxIcon.Information); }

        void Abrir()
        {
            using (OpenFileDialog o = new OpenFileDialog { Filter = "Proyecto de caja (*.cajapop)|*.cajapop" })
                if (o.ShowDialog(this) == DialogResult.OK) AbrirProyecto(o.FileName);
        }

        public void AbrirProyecto(string ruta)
        {
            if (sucio && !Confirmar("Hay cambios sin guardar. ¿Abrir otro proyecto de todos modos?")) return;
            try { NuevoDiseno(Diseno.Abrir(ruta), ruta); Toast("Proyecto abierto", null, 3); }
            catch (Exception ex) { Aviso("No se pudo abrir el proyecto:\n" + ex.Message); }
        }

        void Guardar()
        {
            if (rutaProyecto == null)
                using (SaveFileDialog s = new SaveFileDialog { Filter = "Proyecto de caja (*.cajapop)|*.cajapop", FileName = NombreArchivo(".cajapop") })
                {
                    if (s.ShowDialog(this) != DialogResult.OK) return;
                    rutaProyecto = s.FileName;
                }
            try { d.Guardar(rutaProyecto); sucio = false; Toast("Proyecto guardado", null, 3); }
            catch (Exception ex) { Aviso("No se pudo guardar:\n" + ex.Message); }
        }

        void Toast(string t, string ruta, int segundos = 4)
        {
            toast = t; ultimaRuta = ruta; toastHasta = DateTime.Now.AddSeconds(segundos);
            timerToast.Start();
            lienzo.Invalidate(); lienzo.Update();
        }

        // =================== vista previa ===================
        // primero una vista rápida (máx. cada 35 ms) y al soltar, la de alta calidad
        void Cambio()
        {
            RefrescarVista();
            sucio = true;
            timerHistorial.Stop(); timerHistorial.Start();
        }

        void RefrescarVista()
        {
            if (!timerRapido.Enabled) timerRapido.Start();
            timer.Stop(); timer.Start();
        }

        void Interaccion() { interactuando = true; timerInter.Stop(); timerInter.Start(); }

        List<KeyValuePair<Exportar.PiezaExtra, Bitmap>> extrasVista;
        const float SeparacionExtras = 25f;

        /// en el plano se muestra cómo queda dividida (2 mitades + fondo + base) cuando se imprime por partes
        bool VerDivision() { return d.Producto != Producto.Blister; }

        /// ancho y alto (mm) de lo que se ve en el plano: la caja y, a la derecha, las piezas extra
        SizeF TamVista(Troquel t)
        {
            float w = t.AnchoTotal, h = t.AltoTotal;
            if (VerDivision())
            {
                List<Exportar.PiezaExtra> ps = Exportar.PiezasExtra(d);
                if (ps.Count > 0)
                {
                    w += SeparacionExtras + ps.Max(p => p.W);
                    h = Math.Max(h, ps.Sum(p => p.H) + SeparacionExtras * (ps.Count - 1));
                }
            }
            return new SizeF(w, h);
        }

        /// esquina superior izquierda (px) donde va el plano
        PointF OrigenPlano(Troquel t, float s)
        {
            SizeF v = TamVista(t);
            return new PointF((lienzo.Width - v.Width * s) / 2 + pan.X, (lienzo.Height - t.AltoTotal * s) / 2 + pan.Y);
        }

        float EscalaPlano(Troquel t)
        {
            SizeF v = TamVista(t);
            float s = Math.Min((lienzo.Width - S(120)) / v.Width, (lienzo.Height - S(140)) / v.Height);
            return Math.Max(0.05f, s * zoomPlano);
        }

        /// Dibuja encima del plano la división (por partes o mosaico) y las piezas extra
        void PintarDivision(Graphics g, Troquel t, float x, float y, float s)
        {
            Papel papel = Papel.Lista[papelSel];
            Func<PointF, PointF> m = q => new PointF(x + q.X * s, y + q.Y * s);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Exportar.PorPartes)
            {
                Diseno dv = Exportar.ParaDosPartes(d, papel.W, papel.H);
                List<Exportar.Parte> partes = Exportar.Partes(dv, new Troquel(dv), papel.W, papel.H, Exportar.MargenCasa);
                Color corte = Color.FromArgb(255, 64, 129);
                if (partes != null && partes.Count > 1)
                {
                    float x0Base = d.Producto == Producto.Blister ? 0f : t.a0;
                    foreach (Exportar.Parte p in partes)
                    {
                        if (p.Pestana)
                        {
                            PointF[] tab = p.Pestanita().Select(m).ToArray();
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, corte))) g.FillPolygon(b, tab);
                            using (Pen pn = new Pen(corte, S(1.5f))) g.DrawPolygon(pn, tab);
                        }
                        if (p.PestanaInf)
                        {
                            PointF[] tab = p.PestanitaInf().Select(m).ToArray();
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, corte))) g.FillPolygon(b, tab);
                            using (Pen pn = new Pen(corte, S(1.5f))) g.DrawPolygon(pn, tab);
                        }
                        if (p.PestanaSup)
                        {
                            PointF[] tab = p.PestanitaSup().Select(m).ToArray();
                            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, corte))) g.FillPolygon(b, tab);
                            using (Pen pn = new Pen(corte, S(1.5f))) g.DrawPolygon(pn, tab);
                        }
                        if (p.Corte > x0Base + 0.05f && !p.PestanaInf && !p.PestanaSup)
                        {
                            PointF a = m(new PointF(p.Corte, p.Ys)), b2 = m(new PointF(p.Corte, p.Ye));
                            using (Pen pn = new Pen(corte, S(3f)) { DashPattern = new[] { 3f, 2f } }) g.DrawLine(pn, a, b2);
                            Pastilla(g, partes.Count == 2 ? "✂ aquí se separa en 2" : "✂ corte en doblez", new PointF(a.X, a.Y - S(38)), true);
                        }
                        if (p.CorteSup)
                        {
                            PointF a = m(new PointF(p.Corte, p.B0)), b2 = m(new PointF(p.Doblez, p.B0));
                            using (Pen pn = new Pen(corte, S(3f)) { DashPattern = new[] { 3f, 2f } }) g.DrawLine(pn, a, b2);
                        }
                        if (p.CorteInf)
                        {
                            PointF a = m(new PointF(p.Corte, p.B1)), b2 = m(new PointF(p.Doblez, p.B1));
                            using (Pen pn = new Pen(corte, S(3f)) { DashPattern = new[] { 3f, 2f } }) g.DrawLine(pn, a, b2);
                        }
                        float cx = (Math.Max(p.Xs, p.Corte > x0Base + 0.05f ? p.Corte : p.Xs) + Math.Min(p.Xe, p.Pestana ? p.Doblez : p.Xe)) / 2;
                        float cy = p.PestanaInf ? p.B0 - 12 : (p.PestanaSup ? p.B1 + 12 : t.b1);
                        PointF c = m(new PointF(cx, cy));
                        Pastilla(g, (partes.Count == 2 ? "MITAD " : "PARTE ") + p.Indice, new PointF(c.X, c.Y + (p.PestanaInf || p.PestanaSup ? 0 : S(10))), true);
                    }
                    Exportar.Parte pv = partes.FirstOrDefault(z => z.Pestana);
                    if (pv != null)
                    {
                        PointF ta = m(new PointF(pv.Doblez + Exportar.AnchoPestana / 2, (t.b0 + t.b1) / 2));
                        Pastilla(g, "PEGAR AQUÍ", new PointF(ta.X + S(10), ta.Y), false);
                    }
                }
            }
            else
            {
                RectangleF cont = new RectangleF(-d.SangradoMm, -d.SangradoMm, t.AnchoTotal + 2 * d.SangradoMm, t.AltoTotal + 2 * d.SangradoMm);
                List<Hoja> hojas = Exportar.Dividir(cont, papel.W, papel.H, 7f);
                if (hojas.Count > 1)
                {
                    Color azul = Color.FromArgb(66, 165, 245);
                    int idx = 1;
                    using (Pen pn = new Pen(azul, S(2f)) { DashPattern = new[] { 4f, 3f } })
                        foreach (Hoja h in hojas)
                        {
                            PointF p1 = m(h.Region.Location);
                            g.DrawRectangle(pn, p1.X, p1.Y, h.Region.Width * s, h.Region.Height * s);
                            Pastilla(g, "HOJA " + (idx++), new PointF(p1.X + S(8), p1.Y + S(8)), false);
                        }
                }
            }
            if (extrasVista != null)
            {
                float ey = 0, mg = Exportar.MargenPieza;
                foreach (KeyValuePair<Exportar.PiezaExtra, Bitmap> kv in extrasVista)
                {
                    PointF o = m(new PointF(t.AnchoTotal + SeparacionExtras, ey));
                    g.DrawImage(kv.Value, o.X - mg * s, o.Y - mg * s, (kv.Key.W + 2 * mg) * s, (kv.Key.H + 2 * mg) * s);
                    Pastilla(g, kv.Key.Arte.IsEmpty ? "BASE (sujeta al muñeco)" : "FONDO (va aparte)", new PointF(o.X, o.Y - S(34)), false);
                    ey += kv.Key.H + SeparacionExtras;
                }
            }
        }

        void RegenerarCache(bool alta = true)
        {
            try
            {
                Troquel t = new Troquel(d);
                if (modo3D)
                {
                    // resolución según lo que realmente se ve en pantalla
                    float px = lienzo.Height * 1.5f * Math.Max(1f, zoom3D) / Math.Max(10f, d.AltoMm + d.FondoMm);
                    px = Math.Max(2f, Math.Min(9f, px));
                    if (!alta) px = Math.Max(1.5f, px * 0.45f);
                    Bitmap nueva = Renderizador.Plano(d, px, true, false);
                    if (tex3D != null) tex3D.Dispose();
                    tex3D = nueva; texAlta = alta;
                    claveHq = null;
                }
                else
                {
                    // alta: supermuestreo 2x para bordes nítidos; rápida: 0.8x
                    float px = Math.Min(24f, EscalaPlano(t) * (alta ? 2f : 0.8f));
                    double pixeles = (double)t.AnchoTotal * px * t.AltoTotal * px;
                    if (pixeles > 40e6) px *= (float)Math.Sqrt(40e6 / pixeles);
                    if (cachePlano != null) cachePlano.Dispose();
                    Renderizador.Registro = new List<KeyValuePair<string, RectangleF>>();
                    // con "dividir en 2" el plano se ve tal cual se imprime (fondo aparte, aletas, etc.)
                    Diseno dv = VerDivision() ? Exportar.ParaDosPartes(d, Papel.Lista[papelSel].W, Papel.Lista[papelSel].H) : d;
                    Renderizador.PintarFondoPegado = false;
                    try { cachePlano = Renderizador.Plano(dv, px, true, true, false); }
                    finally { registro = Renderizador.Registro; Renderizador.Registro = null; Renderizador.PintarFondoPegado = true; }
                    if (alta)
                    {
                        if (extrasVista != null) foreach (KeyValuePair<Exportar.PiezaExtra, Bitmap> kv in extrasVista) kv.Value.Dispose();
                        extrasVista = VerDivision() ? Exportar.ImagenesExtras(d, Math.Min(8f, px)) : null;
                    }
                }
            }
            catch (Exception ex) { Toast("Error al dibujar: " + ex.Message, null, 6); }
        }

        bool errorPintado;
        void PintarLienzo(object sender, PaintEventArgs e)
        {
            // un error al dibujar nunca debe abrir mensajes en bucle
            try { PintarLienzoSeguro(e); errorPintado = false; }
            catch (Exception ex)
            {
                if (!errorPintado)
                {
                    errorPintado = true;
                    try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "errores.log"), DateTime.Now + " (dibujo)\r\n" + ex + "\r\n\r\n"); } catch { }
                    BeginInvoke((Action)(() => Toast("No se pudo dibujar la vista previa: " + ex.Message, null, 6)));
                }
            }
        }

        void PintarLienzoSeguro(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = lienzo.ClientRectangle;
            if (r.Width < 2 || r.Height < 2) return;
            // fondo (puntos + viñeta) guardado en memoria: solo se redibuja si cambia el tamaño
            if (fondoLienzo == null || fondoLienzo.Size != r.Size)
            {
                if (fondoLienzo != null) fondoLienzo.Dispose();
                fondoLienzo = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics gf = Graphics.FromImage(fondoLienzo))
                {
                    gf.Clear(Tema.Fondo);
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
                        for (int y = S(12); y < r.Height; y += S(24))
                            for (int x = S(12); x < r.Width; x += S(24))
                                gf.FillRectangle(pb, x, y, S(1.5f), S(1.5f));
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(-r.Width * 0.2f, -r.Height * 0.2f, r.Width * 1.4f, r.Height * 1.4f);
                        using (PathGradientBrush pg = new PathGradientBrush(gp)) { pg.CenterColor = Color.FromArgb(0, 0, 0, 0); pg.SurroundColors = new[] { Color.FromArgb(160, Tema.Fondo) }; gf.FillRectangle(pg, r); }
                    }
                }
            }
            g.DrawImageUnscaled(fondoLienzo, 0, 0);

            Troquel t = new Troquel(d);
            if (modo3D)
            {
                if (tex3D == null) RegenerarCache();
                if (tex3D != null)
                {
                    float px = tex3D.Width / t.AnchoTotal;
                    if (arrastrando || interactuando || !texAlta)
                        Vista3D.Dibujar(g, r, tex3D, px, t, yaw, pitch, zoom3D, true);
                    else
                    {
                        string clave = r.Size + "|" + yaw + "|" + pitch + "|" + zoom3D + "|" + tex3D.GetHashCode();
                        if (clave != claveHq || hq3D == null)
                        {
                            if (hq3D != null) hq3D.Dispose();
                            hq3D = new Bitmap(Math.Max(1, (int)(r.Width * 1.5f)), Math.Max(1, (int)(r.Height * 1.5f)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                            using (Graphics gh = Graphics.FromImage(hq3D))
                                Vista3D.Dibujar(gh, new Rectangle(0, 0, hq3D.Width, hq3D.Height), tex3D, px, t, yaw, pitch, zoom3D);
                            claveHq = clave;
                        }
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(hq3D, r);
                    }
                }
                Pistas(g, r, "Arrastra para girar · rueda para acercar · doble clic para centrar");
            }
            else
            {
                if (cachePlano == null) RegenerarCache();
                if (cachePlano != null)
                {
                    float s = EscalaPlano(t);
                    float w = t.AnchoTotal * s, h = t.AltoTotal * s;
                    PointF org = OrigenPlano(t, s);
                    float x = org.X, y = org.Y;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(cachePlano, x, y, w, h);
                    if (VerDivision()) PintarDivision(g, t, x, y, s);
                    // elemento seleccionado
                    if (capaSel != null)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        bool etiqueta = false;
                        foreach (KeyValuePair<string, RectangleF> kv in registro)
                        {
                            if (kv.Key != capaSel) continue;
                            RectangleF rs = new RectangleF(x + kv.Value.X * s, y + kv.Value.Y * s, kv.Value.Width * s, kv.Value.Height * s);
                            using (Pen p = new Pen(Tema.Acento, S(2)) { DashPattern = new[] { 4f, 2f } }) g.DrawRectangle(p, rs.X, rs.Y, rs.Width, rs.Height);
                            if (!etiqueta) { Pastilla(g, NombreCapa(capaSel) + "  ·  arrastra · Ctrl+rueda = tamaño · Supr = ocultar", new PointF(rs.X, Math.Max(S(4), rs.Y - S(38))), false); etiqueta = true; }
                        }
                    }
                }
                Pistas(g, r, "Clic en un texto o imagen para moverlo · rueda = zoom · arrastra el fondo para mover la vista");
            }
            // información de la caja
            string info = string.Format("{0}   {1:0} × {2:0} × {3:0} mm", d.TipoCajaNombre, d.AnchoMm, d.AltoMm, d.FondoMm);
            Pastilla(g, info, new PointF(S(20), S(18)), false);
            if (toast != null)
            {
                RectangleF rt = RectToast();
                Tema.Relleno(g, rt, rt.Height / 2, ultimaRuta != null ? Tema.Acento : Color.FromArgb(52, 52, 62));
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Font f = Tema.Semi(9.5f)) using (SolidBrush b = new SolidBrush(Color.White)) using (StringFormat sf = Tema.Centro())
                    g.DrawString(toast, f, b, rt, sf);
            }
        }

        RectangleF RectToast()
        {
            using (Graphics g = lienzo.CreateGraphics())
            using (Font f = Tema.Semi(9.5f))
            {
                float w = g.MeasureString(toast ?? "", f).Width + S(40);
                return new RectangleF((lienzo.Width - w) / 2, S(18), w, S(38));
            }
        }

        void Pastilla(Graphics g, string t, PointF p, bool centrar)
        {
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (Font f = Tema.F(8.5f))
            {
                SizeF s = g.MeasureString(t, f);
                RectangleF r = new RectangleF(centrar ? p.X - (s.Width + S(28)) / 2 : p.X, p.Y, s.Width + S(28), S(32));
                Tema.Relleno(g, r, r.Height / 2, Color.FromArgb(220, 30, 30, 36));
                using (SolidBrush b = new SolidBrush(Tema.Tenue)) using (StringFormat sf = Tema.Centro()) g.DrawString(t, f, b, r, sf);
            }
        }

        void Pistas(Graphics g, Rectangle r, string t) { Pastilla(g, t, new PointF(r.Width / 2f, r.Height - S(52)), true); }
    }
}
