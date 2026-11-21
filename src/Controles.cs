using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CajasPop
{
    // =====================================================================
    //  TEMA: colores, tipografía y utilidades de dibujo de la interfaz
    // =====================================================================
    public static class Tema
    {
        public static float E = 1f;
        public static int S(float v) { return (int)Math.Round(v * E); }

        public static readonly Color Fondo = Color.FromArgb(14, 14, 17);
        public static readonly Color Panel = Color.FromArgb(22, 22, 26);
        public static readonly Color Tarjeta = Color.FromArgb(29, 29, 34);
        public static readonly Color Campo = Color.FromArgb(38, 38, 45);
        public static readonly Color CampoHover = Color.FromArgb(48, 48, 57);
        public static readonly Color Borde = Color.FromArgb(56, 56, 66);
        public static readonly Color Texto = Color.FromArgb(236, 236, 241);
        public static readonly Color Tenue = Color.FromArgb(135, 135, 150);
        public static readonly Color Acento = Color.FromArgb(124, 92, 255);
        public static readonly Color AcentoHover = Color.FromArgb(146, 120, 255);

        static string familia, semi, iconos;
        static bool Existe(string n) { using (InstalledFontCollection f = new InstalledFontCollection()) return f.Families.Any(x => x.Name == n); }
        public static string Familia { get { if (familia == null) familia = Existe("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI"; return familia; } }
        public static string Iconos { get { if (iconos == null) iconos = Existe("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets"; return iconos; } }
        public static Font F(float tam) { return new Font(Familia, tam); }
        public static Font Semi(float tam)
        {
            if (semi == null) semi = Existe("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
            return new Font(semi, tam);
        }
        public static Font Icono(float tam) { return new Font(Iconos, tam); }

        public static GraphicsPath Redondo(RectangleF r, float rad)
        {
            GraphicsPath gp = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2);
            if (rad < 0.5f) { gp.AddRectangle(r); return gp; }
            float d = rad * 2;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static void Relleno(Graphics g, RectangleF r, float rad, Color c, Color borde = default(Color))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath gp = Redondo(r, rad))
            {
                using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp);
                if (borde.A > 0) using (Pen p = new Pen(borde, 1)) g.DrawPath(p, gp);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        public static void ScrollOscuro(Control c) { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }

        public static void TituloOscuro(Form f)
        {
            try
            {
                int si = 1; DwmSetWindowAttribute(f.Handle, 20, ref si, 4);
                int col = Fondo.R | (Fondo.G << 8) | (Fondo.B << 16); DwmSetWindowAttribute(f.Handle, 35, ref col, 4);
                int borde = Borde.R | (Borde.G << 8) | (Borde.B << 16); DwmSetWindowAttribute(f.Handle, 34, ref borde, 4);
                int esquinas = 2; DwmSetWindowAttribute(f.Handle, 33, ref esquinas, 4);
            }
            catch { }
        }

        public static StringFormat Centro() { return new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter }; }
        public static StringFormat Izq() { return new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter }; }
    }

    // Control base con doble búfer y fondo pintado por el padre
    public class Base : Control
    {
        protected bool hover;
        protected Point mouse;
        public Base()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Tema.Texto;
            Font = Tema.F(9.5f);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e) { mouse = e.Location; Invalidate(); base.OnMouseMove(e); }
    }

    // =====================================================================
    //  Tarjeta: contenedor redondeado que crece con su contenido
    // =====================================================================
    public class Tarjeta : FlowLayoutPanel
    {
        public Color Color = Tema.Tarjeta;
        public Tarjeta(int ancho)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlowDirection = FlowDirection.TopDown; WrapContents = false;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimumSize = new Size(ancho, 0); MaximumSize = new Size(ancho, 100000); Width = ancho;
            Padding = new Padding(Tema.S(14), Tema.S(10), Tema.S(14), Tema.S(14));
            Margin = new Padding(0, 0, 0, Tema.S(10));
            BackColor = Tema.Panel;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Tema.Panel);
            Tema.Relleno(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), Tema.S(14), Color);
        }
    }

    // =====================================================================
    //  Botón moderno
    // =====================================================================
    public class Btn : Base
    {
        public bool Primario, Fantasma, Activo;
        public string Icono;
        public event Action Pulsado;
        public Btn(string texto, string icono = null, bool primario = false)
        {
            Text = texto ?? ""; Icono = icono; Primario = primario;
            Height = Tema.S(38); Cursor = Cursors.Hand; Font = Tema.Semi(9.5f);
            Click += (s, e) => { if (Pulsado != null) Pulsado(); };
        }
        public Btn Ajustar()
        {
            using (Graphics g = CreateGraphics())
            {
                float w = Text == "" ? 0 : g.MeasureString(Text, Font).Width;
                if (Icono != null) w += Tema.S(Text == "" ? 18 : 26);
                Width = (int)w + Tema.S(Text == "" ? 20 : 30);
            }
            return this;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Color fondo = Primario ? (hover ? Tema.AcentoHover : Tema.Acento)
                        : Activo ? Tema.CampoHover
                        : Fantasma ? (hover ? Tema.Campo : Color.Transparent)
                        : (hover ? Tema.CampoHover : Tema.Campo);
            if (fondo.A > 0) Tema.Relleno(g, new RectangleF(0, 0, Width - 1, Height - 1), Tema.S(10), fondo);
            Color txt = Primario ? Color.White : (Fantasma && !hover && !Activo ? Tema.Tenue : Tema.Texto);
            SizeF st = Text == "" ? SizeF.Empty : g.MeasureString(Text, Font);
            float icoW = Icono == null ? 0 : Tema.S(16) + (Text == "" ? 0 : Tema.S(9));
            float x = (Width - icoW - st.Width) / 2;
            using (SolidBrush b = new SolidBrush(txt))
            {
                if (Icono != null)
                    using (Font fi = Tema.Icono(11f))
                    using (StringFormat sf = Tema.Centro())
                        g.DrawString(Icono, fi, b, new RectangleF(x - Tema.S(2), 0, Tema.S(20), Height + 1), sf);
                if (Text != "") g.DrawString(Text, Font, b, x + icoW, (Height - st.Height) / 2);
            }
        }
    }

    // =====================================================================
    //  Campo de texto redondeado
    // =====================================================================
    public class Campo : Base
    {
        public TextBox Caja;
        bool foco;
        public string Marca;
        public Campo(string valor, int lineas = 1)
        {
            Caja = new TextBox
            {
                BorderStyle = BorderStyle.None, BackColor = Tema.Campo, ForeColor = Tema.Texto, Font = Tema.F(10f),
                Multiline = lineas > 1, Text = (valor ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            if (lineas > 1) { Caja.AcceptsReturn = true; Caja.WordWrap = true; }
            Height = lineas > 1 ? Tema.S(21 * lineas + 18) : Tema.S(40);
            Controls.Add(Caja);
            Caja.GotFocus += (s, e) => { foco = true; Invalidate(); };
            Caja.LostFocus += (s, e) => { foco = false; Invalidate(); };
            Caja.TextChanged += (s, e) => Invalidate();
            Click += (s, e) => Caja.Focus();
            Cursor = Cursors.IBeam;
        }
        public string Valor { get { return Caja.Text.Replace("\r\n", "\n"); } }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Caja == null) return;
            int px = Tema.S(12);
            if (Caja.Multiline) Caja.SetBounds(px, Tema.S(9), Width - 2 * px, Height - Tema.S(18));
            else Caja.SetBounds(px, (Height - Caja.PreferredHeight) / 2 + 1, Width - 2 * px, Caja.PreferredHeight);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Tema.Relleno(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Tema.S(10), Tema.Campo, foco ? Tema.Acento : (hover ? Tema.Borde : Tema.Campo));
            if (Marca != null && Caja.Text == "" && !foco)
                using (SolidBrush b = new SolidBrush(Tema.Tenue))
                    e.Graphics.DrawString(Marca, Caja.Font, b, Caja.Left - 2, Caja.Top);
        }
    }

    // =====================================================================
    //  Deslizador con valor (para porcentajes)
    // =====================================================================
    public class Deslizador : Base
    {
        public float Valor, Min, Max; public string Sufijo;
        public event Action<float> Cambiado;
        bool arrastrando;
        public Deslizador(float v, float min, float max, string sufijo)
        {
            Min = min; Max = max; Sufijo = sufijo; Valor = Math.Max(min, Math.Min(max, v));
            Height = Tema.S(34); Cursor = Cursors.Hand; Font = Tema.Semi(9f);
        }
        RectangleF Pista { get { return new RectangleF(Tema.S(8), Height / 2f - Tema.S(2), Width - Tema.S(70), Tema.S(4)); } }
        void Desde(int x)
        {
            RectangleF p = Pista;
            float t = Math.Max(0, Math.Min(1, (x - p.X) / p.Width));
            float v = (float)Math.Round(Min + t * (Max - Min));
            if (Math.Abs(v - Valor) > 0.001f) { Valor = v; Invalidate(); if (Cambiado != null) Cambiado(v); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { arrastrando = true; Desde(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { arrastrando = false; }
        protected override void OnMouseMove(MouseEventArgs e) { if (arrastrando) Desde(e.X); base.OnMouseMove(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF p = Pista;
            float t = (Valor - Min) / (Max - Min);
            Tema.Relleno(g, p, p.Height / 2, Tema.Campo);
            Tema.Relleno(g, new RectangleF(p.X, p.Y, p.Width * t, p.Height), p.Height / 2, Tema.Acento);
            float r = Tema.S(hover || arrastrando ? 8 : 7);
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, p.X + p.Width * t - r, Height / 2f - r, r * 2, r * 2);
            RectangleF caja = new RectangleF(Width - Tema.S(56), Tema.S(4), Tema.S(56), Height - Tema.S(8));
            Tema.Relleno(g, caja, Tema.S(8), Tema.Campo);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = Tema.Centro())
                g.DrawString(Valor.ToString("0") + Sufijo, Font, b, caja, sf);
        }
    }

    // =====================================================================
    //  Campo numérico con  -  +  y rueda del mouse
    // =====================================================================
    public class NumCampo : Base
    {
        public float Valor, Min, Max, Paso; public int Decimales; public string Sufijo;
        public event Action<float> Cambiado;
        TextBox caja;
        Rectangle rMenos, rMas;
        public NumCampo(float v, float min, float max, float paso, int dec, string sufijo)
        {
            Min = min; Max = max; Paso = paso; Decimales = dec; Sufijo = sufijo; Valor = (float)Math.Round(Math.Max(min, Math.Min(max, v)), dec);
            Height = Tema.S(40);
            caja = new TextBox { BorderStyle = BorderStyle.None, BackColor = Tema.Campo, ForeColor = Tema.Texto, Font = Tema.F(10f) };
            caja.Text = Formato();
            caja.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Leer(); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Up) { Fijar(Valor + Paso); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Down) { Fijar(Valor - Paso); e.SuppressKeyPress = true; }
            };
            caja.LostFocus += (s, e) => Leer();
            caja.MouseWheel += (s, e) =>
            {
                if (!caja.Focused) return;
                Fijar(Valor + (e.Delta > 0 ? Paso : -Paso));
                HandledMouseEventArgs h = e as HandledMouseEventArgs; if (h != null) h.Handled = true;
            };
            Controls.Add(caja);
            Cursor = Cursors.Hand;
        }
        string Formato() { return Valor.ToString("F" + Decimales, CultureInfo.CurrentCulture); }
        void Leer()
        {
            float v;
            string t = caja.Text.Trim();
            if (float.TryParse(t, NumberStyles.Float, CultureInfo.CurrentCulture, out v) || float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) Fijar(v);
            else caja.Text = Formato();
        }
        void Fijar(float v)
        {
            v = (float)Math.Round(Math.Max(Min, Math.Min(Max, v)), Decimales);
            bool cambio = Math.Abs(v - Valor) > 1e-6;
            Valor = v; caja.Text = Formato(); Invalidate();
            if (cambio && Cambiado != null) Cambiado(v);
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (caja == null) return;
            int b = Tema.S(30);
            rMas = new Rectangle(Width - b - Tema.S(5), Tema.S(5), b, Height - Tema.S(10));
            rMenos = new Rectangle(rMas.X - b - Tema.S(2), Tema.S(5), b, Height - Tema.S(10));
            caja.SetBounds(Tema.S(12), (Height - caja.PreferredHeight) / 2 + 1, Math.Max(10, rMenos.X - Tema.S(60)), caja.PreferredHeight);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (rMas.Contains(e.Location)) Fijar(Valor + Paso);
            else if (rMenos.Contains(e.Location)) Fijar(Valor - Paso);
            else caja.Focus();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Tema.Relleno(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Tema.S(10), Tema.Campo, hover ? Tema.Borde : Tema.Campo);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            if (!string.IsNullOrEmpty(Sufijo))
                using (SolidBrush b = new SolidBrush(Tema.Tenue))
                using (Font f = Tema.F(9f))
                {
                    SizeF s = g.MeasureString(Sufijo, f);
                    g.DrawString(Sufijo, f, b, rMenos.X - s.Width - Tema.S(6), (Height - s.Height) / 2);
                }
            foreach (Rectangle r in new[] { rMenos, rMas })
            {
                bool h = hover && r.Contains(mouse);
                Tema.Relleno(g, r, Tema.S(7), h ? Tema.Borde : Tema.CampoHover);
                using (Pen p = new Pen(Tema.Texto, Tema.S(1.5f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, l = Tema.S(4.5f);
                    g.DrawLine(p, cx - l, cy, cx + l, cy);
                    if (r == rMas) g.DrawLine(p, cx, cy - l, cx, cy + l);
                }
            }
        }
    }

    // =====================================================================
    //  Interruptor (toggle)
    // =====================================================================
    public class Interruptor : Base
    {
        public bool Encendido;
        public event Action<bool> Cambiado;
        float anim;
        Timer t = new Timer { Interval = 15 };
        public Interruptor(string texto, bool v)
        {
            Text = texto; Encendido = v; anim = v ? 1 : 0;
            Height = Tema.S(36); Cursor = Cursors.Hand;
            t.Tick += (s, e) =>
            {
                float obj = Encendido ? 1 : 0;
                anim += (obj - anim) * 0.35f;
                if (Math.Abs(obj - anim) < 0.02f) { anim = obj; t.Stop(); }
                Invalidate();
            };
            Click += (s, e) => { Encendido = !Encendido; t.Start(); if (Cambiado != null) Cambiado(Encendido); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int w = Tema.S(40), h = Tema.S(22);
            RectangleF r = new RectangleF(Width - w - 1, (Height - h) / 2f, w, h);
            Color a = Tema.CampoHover, b2 = Tema.Acento;
            Color c = Color.FromArgb((int)(a.R + (b2.R - a.R) * anim), (int)(a.G + (b2.G - a.G) * anim), (int)(a.B + (b2.B - a.B) * anim));
            Tema.Relleno(g, r, h / 2f, c);
            float d = h - Tema.S(6);
            float x = r.X + Tema.S(3) + (w - d - Tema.S(6)) * anim;
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, x, r.Y + Tema.S(3), d, d);
            using (SolidBrush b = new SolidBrush(hover ? Tema.Texto : Color.FromArgb(215, 215, 222)))
            using (StringFormat sf = Tema.Izq())
                g.DrawString(Text, Font, b, new RectangleF(0, 0, r.X - Tema.S(8), Height), sf);
        }
    }

    // =====================================================================
    //  Selector con ventana emergente (buscable, con vista de fuentes)
    // =====================================================================
    public class Selector : Base
    {
        public List<string> Items;
        public int Indice;
        public bool VistaFuente;
        public event Action<int> Cambiado;
        public Selector(IEnumerable<string> items, int indice, bool vistaFuente = false)
        {
            Items = items.ToList(); Indice = indice; VistaFuente = vistaFuente;
            Height = Tema.S(vistaFuente ? 46 : 40); Cursor = Cursors.Hand;
        }
        public string Actual { get { return Indice >= 0 && Indice < Items.Count ? Items[Indice] : ""; } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            ListaEmergente l = new ListaEmergente(Items, Indice, VistaFuente, Width);
            Point p = PointToScreen(new Point(0, Height + Tema.S(4)));
            Rectangle pant = Screen.FromControl(this).WorkingArea;
            if (p.Y + l.Height > pant.Bottom) p.Y = Math.Max(pant.Top, PointToScreen(Point.Empty).Y - l.Height - Tema.S(4));
            l.Location = p;
            l.Elegido += i => { Indice = i; Invalidate(); if (Cambiado != null) Cambiado(i); };
            l.Show(FindForm());
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Tema.Relleno(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Tema.S(10), hover ? Tema.CampoHover : Tema.Campo);
            g.TextRenderingHint = VistaFuente ? TextRenderingHint.AntiAlias : TextRenderingHint.ClearTypeGridFit;
            Font f = VistaFuente ? ListaEmergente.FuenteDe(Actual, 14f) : Font;
            using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = Tema.Izq())
                g.DrawString(Actual, f, b, new RectangleF(Tema.S(12), 0, Width - Tema.S(44), Height), sf);
            using (Pen p = new Pen(Tema.Tenue, Tema.S(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = Width - Tema.S(20), cy = Height / 2f, l = Tema.S(4);
                g.DrawLines(p, new[] { new PointF(cx - l, cy - l / 2), new PointF(cx, cy + l / 2), new PointF(cx + l, cy - l / 2) });
            }
        }
    }

    public class ListaEmergente : Form
    {
        public event Action<int> Elegido;
        static Dictionary<string, Font> cache = new Dictionary<string, Font>();
        public static Font FuenteDe(string n, float tam)
        {
            string k = n + "|" + tam;
            Font f;
            if (!cache.TryGetValue(k, out f))
            {
                try { FontFamily fam = Fuentes.Familia(n); f = new Font(fam, tam, Fuentes.Estilo(fam, false)); }
                catch { f = Tema.F(10f); }
                cache[k] = f;
            }
            return f;
        }

        List<string> todos; List<int> visibles = new List<int>();
        ListBox lista; TextBox buscar;
        bool fuentes, cerrando;
        int marcado;

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // sombra
        }

        public ListaEmergente(List<string> items, int sel, bool vistaFuente, int ancho)
        {
            todos = items; fuentes = vistaFuente; marcado = sel;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            BackColor = Tema.Borde; Padding = new Padding(1); KeyPreview = true;
            int alto = vistaFuente ? 44 : 36;
            bool conBuscar = items.Count > 8;
            Width = Math.Max(ancho, Tema.S(260));
            Height = Math.Min(Tema.S(alto) * items.Count + Tema.S(conBuscar ? 62 : 14), Tema.S(480));

            Panel fondo = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Tarjeta, Padding = new Padding(Tema.S(6)) };
            Controls.Add(fondo);
            lista = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Tema.Tarjeta, ForeColor = Tema.Texto,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Tema.S(alto), IntegralHeight = false
            };
            lista.DrawItem += Dibujar;
            lista.MouseMove += (s, e) => { int i = lista.IndexFromPoint(e.Location); if (i >= 0 && i != lista.SelectedIndex) lista.SelectedIndex = i; };
            lista.MouseClick += (s, e) => Elegir();
            fondo.Controls.Add(lista);
            if (conBuscar)
            {
                Campo c = new Campo("") { Dock = DockStyle.Top, Marca = "Buscar..." };
                buscar = c.Caja;
                buscar.TextChanged += (s, e) => Filtrar();
                fondo.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Tema.S(6), BackColor = Tema.Tarjeta });
                fondo.Controls.Add(c);
                Shown += (s, e) => buscar.Focus();
            }
            Filtrar();
            int p = visibles.IndexOf(sel);
            if (p >= 0) { lista.SelectedIndex = p; lista.TopIndex = Math.Max(0, p - 3); }
            Deactivate += (s, e) => { if (!cerrando) { cerrando = true; Close(); } };
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
                if (e.KeyCode == Keys.Enter) { Elegir(); e.Handled = true; }
                if (e.KeyCode == Keys.Down && lista.SelectedIndex < lista.Items.Count - 1) { lista.SelectedIndex++; e.Handled = true; }
                if (e.KeyCode == Keys.Up && lista.SelectedIndex > 0) { lista.SelectedIndex--; e.Handled = true; }
            };
            Load += (s, e) => { Tema.ScrollOscuro(lista); Tema.TituloOscuro(this); };
        }

        void Filtrar()
        {
            string q = buscar == null ? "" : buscar.Text.Trim();
            visibles = Enumerable.Range(0, todos.Count).Where(i => q == "" || todos[i].IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            lista.BeginUpdate();
            lista.Items.Clear();
            foreach (int i in visibles) lista.Items.Add(todos[i]);
            lista.EndUpdate();
            if (lista.Items.Count > 0) lista.SelectedIndex = 0;
        }

        void Elegir()
        {
            if (lista.SelectedIndex < 0) return;
            int i = visibles[lista.SelectedIndex];
            cerrando = true;
            Close();
            if (Elegido != null) Elegido(i);
        }

        void Dibujar(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            Graphics g = e.Graphics;
            using (SolidBrush fb = new SolidBrush(Tema.Tarjeta)) g.FillRectangle(fb, e.Bounds);
            bool sel = (e.State & DrawItemState.Selected) != 0;
            if (sel) Tema.Relleno(g, new RectangleF(e.Bounds.X, e.Bounds.Y + 1, e.Bounds.Width - 1, e.Bounds.Height - 2), Tema.S(8), Tema.CampoHover);
            int real = visibles[e.Index];
            string n = todos[real];
            Font f = fuentes ? FuenteDe(n, 14f) : Tema.F(9.5f);
            g.TextRenderingHint = fuentes ? TextRenderingHint.AntiAlias : TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = Tema.Izq())
                g.DrawString(n, f, b, new RectangleF(e.Bounds.X + Tema.S(12), e.Bounds.Y, e.Bounds.Width - Tema.S(44), e.Bounds.Height), sf);
            if (real == marcado)
                using (Pen p = new Pen(Tema.AcentoHover, Tema.S(1.8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float cx = e.Bounds.Right - Tema.S(20), cy = e.Bounds.Y + e.Bounds.Height / 2f;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawLines(p, new[] { new PointF(cx - Tema.S(5), cy), new PointF(cx - Tema.S(1.5f), cy + Tema.S(3.5f)), new PointF(cx + Tema.S(5), cy - Tema.S(4)) });
                }
        }
    }

    // =====================================================================
    //  Control segmentado (Plano | 3D)
    // =====================================================================
    public class Segmentado : Base
    {
        public string[] Opciones; public int Indice;
        public event Action<int> Cambiado;
        public Segmentado(int ancho, params string[] op) { Opciones = op; Height = Tema.S(36); Width = ancho; Cursor = Cursors.Hand; Font = Tema.Semi(9f); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = Math.Max(0, Math.Min(Opciones.Length - 1, e.X * Opciones.Length / Math.Max(1, Width)));
            if (i != Indice) { Indice = i; Invalidate(); if (Cambiado != null) Cambiado(i); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Tema.Relleno(g, new RectangleF(0, 0, Width - 1, Height - 1), Tema.S(10), Tema.Campo);
            float w = (Width - Tema.S(8)) / (float)Opciones.Length;
            Tema.Relleno(g, new RectangleF(Tema.S(4) + Indice * w, Tema.S(4), w, Height - Tema.S(9)), Tema.S(7), Color.FromArgb(66, 66, 78));
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            for (int i = 0; i < Opciones.Length; i++)
                using (SolidBrush b = new SolidBrush(i == Indice ? Tema.Texto : Tema.Tenue))
                using (StringFormat sf = Tema.Centro())
                    g.DrawString(Opciones[i], Font, b, new RectangleF(Tema.S(4) + i * w, 0, w, Height), sf);
        }
    }

    // =====================================================================
    //  Muestra de color
    // =====================================================================
    public class ColorChip : Base
    {
        public Color Valor;
        public event Action<Color> Cambiado;
        public ColorChip(string texto, Color c)
        {
            Text = texto; Valor = c; Height = Tema.S(42); Cursor = Cursors.Hand; Font = Tema.F(9f);
            Click += (s, e) =>
            {
                using (ColorDialog cd = new ColorDialog { Color = Valor, FullOpen = true, AnyColor = true })
                    if (cd.ShowDialog(FindForm()) == DialogResult.OK) { Valor = cd.Color; Invalidate(); if (Cambiado != null) Cambiado(Valor); }
            };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Tema.Relleno(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Tema.S(10), hover ? Tema.CampoHover : Tema.Campo);
            int d = Height - Tema.S(16);
            using (SolidBrush b = new SolidBrush(Valor)) g.FillEllipse(b, Tema.S(9), Tema.S(8), d, d);
            using (Pen p = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawEllipse(p, Tema.S(9), Tema.S(8), d, d);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = Tema.Izq())
                g.DrawString(Text, Font, b, new RectangleF(d + Tema.S(16), 0, Width - d - Tema.S(20), Height), sf);
        }
    }

    // =====================================================================
    //  Botón de navegación lateral (ícono arriba, texto abajo)
    // =====================================================================
    public class NavBtn : Base
    {
        public string Icono; public bool Activo;
        public NavBtn(string icono, string texto) { Icono = icono; Text = texto; Size = new Size(Tema.S(76), Tema.S(56)); Cursor = Cursors.Hand; Font = Tema.F(7.5f); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            RectangleF pastilla = new RectangleF(Tema.S(16), Tema.S(2), Width - Tema.S(32), Tema.S(29));
            if (Activo) Tema.Relleno(g, pastilla, Tema.S(16), Color.FromArgb(55, Tema.Acento));
            else if (hover) Tema.Relleno(g, pastilla, Tema.S(16), Tema.Campo);
            using (SolidBrush b = new SolidBrush(Activo ? Tema.AcentoHover : (hover ? Tema.Texto : Tema.Tenue)))
            using (Font fi = Tema.Icono(12f))
            using (StringFormat sf = Tema.Centro())
            {
                g.DrawString(Icono, fi, b, new RectangleF(pastilla.X, pastilla.Y + 1, pastilla.Width, pastilla.Height), sf);
                using (SolidBrush bt = new SolidBrush(Activo ? Tema.Texto : Tema.Tenue))
                    g.DrawString(Text, Font, bt, new RectangleF(0, Tema.S(33), Width, Tema.S(19)), sf);
            }
        }
    }

    // =====================================================================
    //  Tarjeta de tamaño de caja: dibujo a escala + nombre + medidas
    // =====================================================================
    public class TamanoCard : Base
    {
        public TipoCaja Tipo; public bool Activo; public float W, H, D; public bool Blister;
        public TamanoCard(TipoCaja t, string nombre, float w, float h, float d, bool blister, bool activo, int ancho, int alto)
        {
            Tipo = t; Text = nombre; W = w; H = h; D = d; Blister = blister; Activo = activo;
            Size = new Size(ancho, alto); Cursor = Cursors.Hand; Font = Tema.Semi(8f);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF fondo = new RectangleF(1, 1, Width - 3, Height - 3);
            Tema.Relleno(g, fondo, Tema.S(10), Activo ? Color.FromArgb(46, Tema.Acento) : (hover ? Tema.CampoHover : Tema.Campo));
            if (Activo) using (GraphicsPath gp = Tema.Redondo(fondo, Tema.S(10))) using (Pen p = new Pen(Tema.Acento, Tema.S(2))) g.DrawPath(p, gp);
            // dibujo a escala (frente + lado en perspectiva)
            RectangleF zona = new RectangleF(Tema.S(10), Tema.S(10), Width - Tema.S(20), Height * 0.55f);
            float prof = Blister ? 0 : D * 0.45f;
            float s = Math.Min(zona.Width / (W + prof), zona.Height / (H + prof * 0.5f));
            float fw = W * s, fh = H * s, pw = prof * s;
            float x = zona.X + (zona.Width - fw - pw) / 2, y = zona.Bottom - fh;
            Color cara = Activo ? Tema.AcentoHover : Color.FromArgb(150, 150, 165);
            if (pw > 0)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Activo ? 140 : 90, cara)))
                    g.FillPolygon(b, new[] { new PointF(x + fw, y), new PointF(x + fw + pw, y - pw * 0.5f), new PointF(x + fw + pw, y + fh - pw * 0.5f), new PointF(x + fw, y + fh) });
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Activo ? 190 : 120, cara)))
                    g.FillPolygon(b, new[] { new PointF(x, y), new PointF(x + pw, y - pw * 0.5f), new PointF(x + fw + pw, y - pw * 0.5f), new PointF(x + fw, y) });
            }
            using (SolidBrush b = new SolidBrush(cara)) g.FillRectangle(b, x, y, fw, fh);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(200, 235, 235, 242)))
                g.FillRectangle(b, x + fw * 0.12f, y + fh * 0.24f, fw * 0.76f, fh * 0.56f);
            if (Blister) using (SolidBrush b = new SolidBrush(Tema.Campo)) g.FillEllipse(b, x + fw * 0.4f, y + fh * 0.04f, fw * 0.2f, fh * 0.07f);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter })
            {
                using (SolidBrush b = new SolidBrush(Tema.Texto))
                    g.DrawString(Text, Font, b, new RectangleF(Tema.S(4), Height * 0.62f, Width - Tema.S(8), Tema.S(30)), sf);
                using (Font f = Tema.F(7.5f)) using (SolidBrush b = new SolidBrush(Tema.Tenue))
                    g.DrawString(Blister ? string.Format("{0:0.#} × {1:0.#} cm", W / 10, H / 10) : string.Format("{0:0.#}×{1:0.#}×{2:0.#} cm", W / 10, H / 10, D / 10), f, b,
                                 new RectangleF(0, Height - Tema.S(20), Width, Tema.S(18)), sf);
            }
        }
    }

    // Etiqueta pintada (sin fondo gris de Windows)
    public class Rotulo : Base
    {
        public Rotulo(string t, Font f, Color c, int ancho, int alto) { Text = t; Font = f; ForeColor = c; Size = new Size(ancho, alto); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (SolidBrush b = new SolidBrush(ForeColor))
                e.Graphics.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), new StringFormat { LineAlignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter });
        }
    }

    // =====================================================================
    //  Tarjeta de fuente: muestra tu texto escrito con la fuente elegida
    // =====================================================================
    public class FuenteCard : Base
    {
        public string Etiqueta, Fuente, Muestra;
        public FuenteCard(string etiqueta, string fuente, string muestra)
        {
            Etiqueta = etiqueta; Fuente = fuente; Muestra = string.IsNullOrWhiteSpace(muestra) ? etiqueta : muestra.Replace("\n", " ");
            Height = Tema.S(92); Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Tema.Relleno(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Tema.S(12), hover ? Tema.CampoHover : Tema.Campo, hover ? Tema.Acento : Color.Empty);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (Font f = Tema.Semi(8f)) using (SolidBrush b = new SolidBrush(Tema.Tenue))
                g.DrawString(Etiqueta.ToUpper(), f, b, Tema.S(12), Tema.S(9));
            using (Font f = Tema.F(8.5f)) using (SolidBrush b = new SolidBrush(Tema.AcentoHover)) using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(Fuente + "   ›", f, b, new RectangleF(0, Tema.S(8), Width - Tema.S(12), Tema.S(20)), sf);
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            float tam = 24f;
            FontFamily fam = Fuentes.Familia(Fuente);
            FontStyle st = Fuentes.Estilo(fam, false);
            RectangleF zona = new RectangleF(Tema.S(12), Tema.S(30), Width - Tema.S(24), Height - Tema.S(36));
            for (int i = 0; i < 10; i++)
            {
                using (Font f = new Font(fam, tam, st))
                    if (g.MeasureString(Muestra, f).Width <= zona.Width) break;
                tam *= 0.85f;
            }
            using (Font f = new Font(fam, tam, st)) using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(Muestra, f, b, zona, sf);
        }
    }

    // =====================================================================
    //  Explorador de fuentes: categorías, buscador y vista previa en vivo
    // =====================================================================
    public class ExploradorFuentes : Form
    {
        public string Elegida;
        string original, muestra, categoria = "Todas";
        Action<string> vivo;
        ListBox lista; TextBox buscar;
        List<string> visibles = new List<string>();
        FlowLayoutPanel chips;

        public ExploradorFuentes(string titulo, string muestraTxt, string actual, Action<string> enVivo)
        {
            original = actual; Elegida = actual; vivo = enVivo;
            muestra = string.IsNullOrWhiteSpace(muestraTxt) ? "Tu texto aquí" : muestraTxt.Replace("\n", " ");
            Text = "Elegir fuente"; BackColor = Tema.Panel; ForeColor = Tema.Texto; Font = Tema.F(9.5f);
            FormBorderStyle = FormBorderStyle.Sizable; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Tema.S(600), Tema.S(700)); MinimumSize = new Size(Tema.S(480), Tema.S(500));
            Padding = new Padding(Tema.S(18), Tema.S(12), Tema.S(18), 0);
            HandleCreated += (s, e) => Tema.TituloOscuro(this);

            Rotulo t1 = new Rotulo(titulo, Tema.Semi(13f), Tema.Texto, Tema.S(500), Tema.S(32)) { Dock = DockStyle.Top };
            Rotulo t2 = new Rotulo("Toca una fuente: la caja cambia en vivo. Usa el buscador o las categorías.", Tema.F(8.5f), Tema.Tenue, Tema.S(500), Tema.S(26)) { Dock = DockStyle.Top };
            chips = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Tema.Panel, Padding = new Padding(0, Tema.S(8), 0, Tema.S(4)) };
            List<string> cats = new List<string> { "Todas" };
            cats.AddRange(Fuentes.Categorias());
            foreach (string c in cats)
            {
                string cc = c;
                Btn b = new Btn(c) { Height = Tema.S(30), Fantasma = c != categoria, Activo = c == categoria, Margin = new Padding(0, 0, Tema.S(6), Tema.S(6)), Font = Tema.Semi(8.5f) };
                b.Ajustar();
                b.Pulsado += () =>
                {
                    categoria = cc;
                    foreach (Control x in chips.Controls) { Btn bx = (Btn)x; bx.Activo = bx.Text == cc; bx.Fantasma = !bx.Activo; bx.Invalidate(); }
                    Filtrar();
                };
                chips.Controls.Add(b);
            }
            Campo cb = new Campo("") { Dock = DockStyle.Top, Marca = "Buscar fuente..." };
            buscar = cb.Caja;
            buscar.TextChanged += (s, e) => Filtrar();
            Panel sep = new Panel { Dock = DockStyle.Top, Height = Tema.S(10), BackColor = Tema.Panel };

            lista = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Tema.Panel, ForeColor = Tema.Texto,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Tema.S(74), IntegralHeight = false
            };
            lista.DrawItem += Dibujar;
            lista.SelectedIndexChanged += (s, e) => { if (lista.SelectedIndex >= 0) { Elegida = visibles[lista.SelectedIndex]; vivo(Elegida); } };
            lista.DoubleClick += (s, e) => { DialogResult = DialogResult.OK; };
            lista.HandleCreated += (s, e) => Tema.ScrollOscuro(lista);

            Panel pie = new Panel { Dock = DockStyle.Bottom, Height = Tema.S(64), BackColor = Tema.Panel };
            Btn ok = new Btn("Usar esta fuente", "", true) { Width = Tema.S(190) };
            Btn cancelar = new Btn("Cancelar") { Width = Tema.S(110), Fantasma = true };
            ok.Pulsado += () => DialogResult = DialogResult.OK;
            cancelar.Pulsado += () => DialogResult = DialogResult.Cancel;
            pie.Controls.Add(ok); pie.Controls.Add(cancelar);
            pie.Resize += (s, e) => { ok.Location = new Point(pie.Width - ok.Width, Tema.S(14)); cancelar.Location = new Point(ok.Left - cancelar.Width - Tema.S(8), Tema.S(14)); };

            Controls.Add(lista); Controls.Add(sep); Controls.Add(cb); Controls.Add(chips); Controls.Add(t2); Controls.Add(t1); Controls.Add(pie);
            lista.BringToFront();
            FormClosed += (s, e) => { if (DialogResult != DialogResult.OK) vivo(original); };
            Shown += (s, e) => buscar.Focus();
            Filtrar();
        }

        void Filtrar()
        {
            string q = buscar.Text.Trim();
            IEnumerable<string> fuente = categoria == "Windows" ? Fuentes.Windows
                                       : categoria == "Todas" ? Fuentes.Incluidas
                                       : Fuentes.Incluidas.Where(n => Fuentes.Categoria[n] == categoria);
            visibles = fuente.Where(n => q == "" || n.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            lista.BeginUpdate();
            lista.Items.Clear();
            foreach (string n in visibles) lista.Items.Add(n);
            lista.EndUpdate();
            int i = visibles.IndexOf(Elegida);
            if (i >= 0) { lista.SelectedIndex = i; lista.TopIndex = Math.Max(0, i - 2); }
        }

        void Dibujar(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            Graphics g = e.Graphics;
            using (SolidBrush fb = new SolidBrush(Tema.Panel)) g.FillRectangle(fb, e.Bounds);
            string n = visibles[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            RectangleF r = new RectangleF(e.Bounds.X, e.Bounds.Y + Tema.S(3), e.Bounds.Width - Tema.S(4), e.Bounds.Height - Tema.S(6));
            Tema.Relleno(g, r, Tema.S(12), sel ? Color.FromArgb(50, Tema.Acento) : Tema.Tarjeta, sel ? Tema.Acento : Color.Empty);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (Font f = Tema.F(8f)) using (SolidBrush b = new SolidBrush(sel ? Tema.AcentoHover : Tema.Tenue))
                g.DrawString(n + (Fuentes.Categoria.ContainsKey(n) ? "  ·  " + Fuentes.Categoria[n] : ""), f, b, r.X + Tema.S(12), r.Y + Tema.S(6));
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            Font ff = ListaEmergente.FuenteDe(n, 20f);
            using (SolidBrush b = new SolidBrush(Tema.Texto))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(muestra, ff, b, new RectangleF(r.X + Tema.S(12), r.Y + Tema.S(22), r.Width - Tema.S(24), r.Height - Tema.S(24)), sf);
        }
    }
}
