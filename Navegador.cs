using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Nombre que se ve en el Administrador de tareas y en las propiedades del programa
[assembly: AssemblyTitle("Halo Browser")]
[assembly: AssemblyProduct("Halo Browser")]
[assembly: AssemblyDescription("Halo Browser")]
[assembly: AssemblyCompany("Halo Browser")]
[assembly: AssemblyCopyright("Halo Browser")]
// Versión: súbela en cada publicación (las actualizaciones por internet comparan con la de GitHub)
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

// ───────────────────────── Colores, letras e imágenes ─────────────────────────
static class Tema
{
    public static float S = 1f;
    public static int P(float v) { return (int)Math.Round(v * S); }

    static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
    public static readonly Color Rojo = C(0xC42B1C);
    public static Color Titulo, Barra, Direccion, Linea, Inicio, Texto, Icono, Apagado, BordeCaja, Caja, Sombra, Hover, Presion, Suave;
    public static bool Oscuro;

    public static Font LetraTitulo, LetraPeq, Letra, LetraDir, LetraGrande, Iconos, IconosPeq, IconosVentana, IconosCaja;
    static Image logoClaro, logoOscuro;
    public static Image Logo { get { return Oscuro ? logoOscuro : logoClaro; } }

    public static void Aplicar(bool oscuro)
    {
        Oscuro = oscuro;
        if (!oscuro)
        {
            // Blanco y grises neutros
            Titulo = C(0xEDEDED); Barra = Color.White; Direccion = C(0xF1F1F1); Linea = C(0xE3E3E3);
            Inicio = C(0xF5F5F5); Texto = C(0x1F1F1F); Icono = C(0x262626); Apagado = C(0x262626);
            BordeCaja = C(0xE2E2E2); Caja = Color.White; Sombra = Color.FromArgb(4, 0, 0, 0);
            Hover = Color.FromArgb(16, 0, 0, 0); Presion = Color.FromArgb(28, 0, 0, 0); Suave = C(0x737373);
        }
        else
        {
            // Grises oscuros neutros
            Titulo = C(0x1A1A1A); Barra = C(0x262626); Direccion = C(0x333333); Linea = C(0x3A3A3A);
            Inicio = C(0x1F1F1F); Texto = C(0xECECEC); Icono = C(0xE6E6E6); Apagado = C(0xE6E6E6);
            BordeCaja = C(0x3A3A3A); Caja = C(0x2B2B2B); Sombra = Color.FromArgb(10, 0, 0, 0);
            Hover = Color.FromArgb(22, 255, 255, 255); Presion = Color.FromArgb(38, 255, 255, 255); Suave = C(0xA3A3A3);
        }
    }

    // Versión de una imagen con cada canal multiplicado (para teñir el logo o "anochecer" el fondo)
    static Bitmap Matriz(Image img, float r, float g, float b, float sumaR, float sumaG, float sumaB)
    {
        var bmp = new Bitmap(img.Width, img.Height);
        var cm = new System.Drawing.Imaging.ColorMatrix(new float[][] {
            new float[] { r, 0, 0, 0, 0 }, new float[] { 0, g, 0, 0, 0 }, new float[] { 0, 0, b, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 }, new float[] { sumaR, sumaG, sumaB, 0, 1 } });
        using (var ia = new System.Drawing.Imaging.ImageAttributes())
        using (var gr = Graphics.FromImage(bmp))
        {
            ia.SetColorMatrix(cm);
            gr.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
        }
        return bmp;
    }

    public static void Cargar()
    {
        var familias = FontFamily.Families.Select(f => f.Name).ToList();
        string texto = familias.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        string iconos = familias.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        Letra = new Font(texto, 10f);
        LetraTitulo = new Font(texto, 13f, FontStyle.Bold);
        LetraPeq = new Font(texto, 8.5f);
        LetraDir = new Font(texto, 10.5f);
        LetraGrande = new Font(texto, 14f);
        Iconos = new Font(iconos, 12f);
        IconosCaja = new Font(iconos, 14f);
        IconosPeq = new Font(iconos, 8f);
        IconosVentana = new Font(iconos, 7.5f);
        var asm = Assembly.GetExecutingAssembly();
        logoClaro = new Bitmap(asm.GetManifestResourceStream("logo.png"));
        // Logo claro para el modo oscuro (el original es casi negro: le sumamos color)
        logoOscuro = Matriz(logoClaro, 1, 1, 1, 0.86f, 0.85f, 0.83f);
    }

    // Sin imagen de fondo: solo color liso (el control ya pinta su color de fondo)
    public static void PintarFondo(Graphics g, Size s, ref Bitmap cache) { }

    public static void PintarSombra(Graphics g, Rectangle r, float radio)
    {
        for (int i = 10; i >= 1; i--)
        {
            var rs = new RectangleF(r.X - i, r.Y - i + P(4), r.Width + i * 2, r.Height + i * 2);
            using (var path = Redondo(rs, radio + i, false))
            using (var b = new SolidBrush(Tema.Sombra)) g.FillPath(b, path);
        }
    }

    public static GraphicsPath Redondo(RectangleF r, float radio, bool soloArriba)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radio * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        if (soloArriba) { p.AddLine(r.Right, r.Bottom, r.X, r.Bottom); }
        else
        {
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        }
        p.CloseFigure();
        return p;
    }

    public static void Glifo(Graphics g, string glifo, Font f, Rectangle r, Color c)
    {
        TextRenderer.DrawText(g, glifo, f, r, c,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    public static void Circulo(Graphics g, Rectangle centro, int diametro, Color c)
    {
        using (var b = new SolidBrush(c))
            g.FillEllipse(b, centro.X + (centro.Width - diametro) / 2, centro.Y + (centro.Height - diametro) / 2, diametro, diametro);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    public static void TextoGuia(TextBox t, string texto)
    {
        t.HandleCreated += (s, e) => SendMessage(t.Handle, 0x1501, (IntPtr)1, texto);
    }
}

// ───────────────────────── Ajustes guardados (ajustes.txt) ─────────────────────────
static class Config
{
    static string archivo;
    public static bool Existe, Oscuro, Bloquear = true, Congelar = true, Contrasenas = true, Gemini = true, AbrirLocalhost = true;
    public static string Buscador = "youtube", Perfil = "Default";

    public static void Leer(string carpeta)
    {
        archivo = Path.Combine(carpeta, "ajustes.txt");
        try
        {
            foreach (var l in File.ReadAllLines(archivo))
            {
                int i = l.IndexOf('=');
                if (i < 0) continue;
                string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                if (k == "oscuro") Oscuro = v == "si";
                else if (k == "bloquear") Bloquear = v == "si";
                else if (k == "congelar") Congelar = v == "si";
                else if (k == "contrasenas") Contrasenas = v == "si";
                else if (k == "gemini") Gemini = v == "si";
                else if (k == "localhost") AbrirLocalhost = v == "si";
                else if (k == "buscador") Buscador = v;
                else if (k == "perfil" && v.Length > 0) Perfil = v;
            }
            Existe = true;
        }
        catch { }
    }

    public static void Guardar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            File.WriteAllLines(archivo, new[] {
                "oscuro=" + (Oscuro ? "si" : "no"), "buscador=" + Buscador,
                "bloquear=" + (Bloquear ? "si" : "no"), "congelar=" + (Congelar ? "si" : "no"), "contrasenas=" + (Contrasenas ? "si" : "no"), "gemini=" + (Gemini ? "si" : "no"), "localhost=" + (AbrirLocalhost ? "si" : "no"), "perfil=" + Perfil });
            Existe = true;
        }
        catch { }
    }
}

// ───────────────────────── Una pestaña ─────────────────────────
class Pestana
{
    public string Titulo = "Nueva pestaña";
    public Image Icono;          // null = logo
    public bool IconoOscuro;     // logo casi negro (como el de X): en modo oscuro lleva un fondo claro
    public WebView2 Web;         // null = pantalla de inicio (no gasta nada)
    public bool Cargando, Suspendida;
    public string Pregunta;      // pregunta pendiente de escribir en Gemini al cargar
    public DateTime OcultaDesde = DateTime.MaxValue;
    public string Url { get { return Web != null && Web.CoreWebView2 != null ? Web.CoreWebView2.Source : ""; } }
}

// ───────────────────────── Barra de pestañas + barra de herramientas ─────────────────────────
class Cabecera : Control
{
    readonly Ventana v;
    public readonly TextBox Dir = new TextBox();
    public int AltoPestanas { get { return Tema.P(38); } }
    public int Alto { get { return Tema.P(84); } }

    readonly List<Rectangle> rPest = new List<Rectangle>();
    Rectangle rActualizar;
    Rectangle rMas, rMin, rMax, rCerrar, rAtras, rAdelante, rRecargar, rDir, rEstrella, rMenu;
    string zonaRaton, zonaPulsada;
    int arrastrando = -1, xInicio;   // pestaña que se está arrastrando
    bool moviendo;

    public Cabecera(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Dock = DockStyle.Top;
        Height = Alto;
        BackColor = Tema.Barra;

        Dir.BorderStyle = BorderStyle.None;
        Dir.BackColor = Tema.Direccion;
        Dir.ForeColor = Tema.Texto;
        Dir.Font = Tema.LetraDir;
        Controls.Add(Dir);
        Dir.GotFocus += (s, e) => BeginInvoke((Action)(() => Dir.SelectAll()));
        Dir.TextChanged += (s, e) => { if (Dir.Focused) v.Preparar(); };
        Dir.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; v.Navegar(Dir.Text); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Dir.Text = v.Actual.Url; Dir.SelectAll(); }
        };
    }

    public void Recolorear()
    {
        BackColor = Tema.Barra;
        Dir.BackColor = Tema.Direccion;
        Dir.ForeColor = Tema.Texto;
        Invalidate();
    }

    public void Distribuir()
    {
        int w = Width, h = AltoPestanas;
        // Botones de ventana
        int bw = Tema.P(46);
        rCerrar = new Rectangle(w - bw, 0, bw, h);
        rMax = new Rectangle(w - bw * 2, 0, bw, h);
        rMin = new Rectangle(w - bw * 3, 0, bw, h);
        // "Actualizar", a la izquierda de minimizar (solo si hay versión nueva)
        if (v.HayActualizacion)
        {
            int aw = TextRenderer.MeasureText("Actualizar", Tema.LetraPeq).Width + Tema.P(44);
            rActualizar = new Rectangle(rMin.X - Tema.P(8) - aw, Tema.P(6), aw, h - Tema.P(12));
        }
        else rActualizar = Rectangle.Empty;

        // Pestañas
        rPest.Clear();
        int x0 = Tema.P(18), n = v.Pestanas.Count;
        int disponible = (v.HayActualizacion ? rActualizar.X : rMin.X) - x0 - Tema.P(110);
        int ancho = Math.Max(Tema.P(80), Math.Min(Tema.P(216), disponible / Math.Max(1, n)));
        for (int i = 0; i < n; i++)
            rPest.Add(new Rectangle(x0 + i * ancho, Tema.P(4), ancho, h - Tema.P(4)));
        int finPest = x0 + n * ancho;
        rMas = new Rectangle(finPest + Tema.P(8), Tema.P(5), Tema.P(30), Tema.P(30));

        // Barra de herramientas
        int y = h, ht = Alto - h - 1, b = Tema.P(36);
        rAtras = new Rectangle(Tema.P(11), y + (ht - b) / 2, b, b);
        rAdelante = new Rectangle(Tema.P(49), rAtras.Y, b, b);
        rRecargar = new Rectangle(Tema.P(87), rAtras.Y, b, b);
        rMenu = new Rectangle(w - Tema.P(14) - b, rAtras.Y, b, b);
        int hd = Tema.P(34);
        rDir = new Rectangle(Tema.P(136), y + (ht - hd) / 2, rMenu.X - Tema.P(14) - Tema.P(136), hd);
        rEstrella = new Rectangle(rDir.Right - Tema.P(40), rDir.Y, Tema.P(34), hd);
        Dir.SetBounds(rDir.X + Tema.P(42), rDir.Y + (hd - Dir.PreferredHeight) / 2,
            rEstrella.X - rDir.X - Tema.P(48), Dir.PreferredHeight);
        Invalidate();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Distribuir(); }

    // Qué hay bajo el ratón (null = zona vacía de la barra de título, sirve para arrastrar)
    public string Zona(Point p)
    {
        if (rCerrar.Contains(p)) return "cerrar";
        if (rMax.Contains(p)) return "max";
        if (rMin.Contains(p)) return "min";
        if (rActualizar.Contains(p)) return "actualizar";
        if (rMas.Contains(p)) return "mas";
        for (int i = 0; i < rPest.Count; i++)
            if (rPest[i].Contains(p))
                return RectCerrarPestana(rPest[i]).Contains(p) && (i == v.Activa || zonaRaton == "tab:" + i || zonaRaton == "x:" + i)
                    ? "x:" + i : "tab:" + i;
        if (p.Y < AltoPestanas) return null;
        if (rAtras.Contains(p)) return "atras";
        if (rAdelante.Contains(p)) return "adelante";
        if (rRecargar.Contains(p)) return "recargar";
        if (rEstrella.Contains(p)) return "estrella";
        if (rMenu.Contains(p)) return "menu";
        if (rDir.Contains(p)) return "dir";
        return "barra";
    }

#if PRUEBA
    // Simula coger la pestaña 'de' y soltarla encima de la pestaña 'a'
    public void SimularArrastre(int de, int a)
    {
        int y = rPest[de].Y + rPest[de].Height / 2, x0 = rPest[de].X + Tema.P(30), x1 = rPest[a].X + rPest[a].Width / 2;
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x0, y, 0));
        for (int x = x0; x != x1; x += Math.Sign(x1 - x0) * Math.Min(Tema.P(10), Math.Abs(x1 - x)))
            OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, x, y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, x1, y, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x1, y, 0));
    }
#endif

    Rectangle RectCerrarPestana(Rectangle t)
    {
        int d = Tema.P(22);
        return new Rectangle(t.Right - Tema.P(12) - d, t.Y + (t.Height - d) / 2, d, d);
    }

    protected override void WndProc(ref Message m)
    {
        // Deja pasar a la ventana las zonas de arrastre y el borde superior (para mover/redimensionar)
        if (m.Msg == 0x84)
        {
            long lp = m.LParam.ToInt64();
            var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            if ((p.Y < Tema.P(5) && !v.Maximizada) || (p.Y < AltoPestanas && Zona(p) == null))
            { m.Result = (IntPtr)(-1); return; }
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        // Arrastrar una pestaña: se recoloca en cuanto el ratón pasa sobre otra
        if (arrastrando >= 0 && e.Button == MouseButtons.Left && rPest.Count > 1)
        {
            if (!moviendo && Math.Abs(e.X - xInicio) > Tema.P(6)) moviendo = true;
            if (moviendo)
            {
                int destino = e.X < rPest[0].X ? 0 : e.X >= rPest[rPest.Count - 1].Right ? rPest.Count - 1 : rPest.FindIndex(r => e.X >= r.X && e.X < r.Right);
                if (destino >= 0 && destino != arrastrando) { v.MoverPestana(arrastrando, destino); arrastrando = destino; }
                Cursor = Cursors.SizeWE;
                return;
            }
        }
        string z = Zona(e.Location);
        if (z != zonaRaton) { zonaRaton = z; Invalidate(); }
        Cursor = z == "dir" ? Cursors.IBeam : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { zonaRaton = null; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z == null) return;
        if (v.Bloqueado && z != "cerrar" && z != "min" && z != "max" && z != "actualizar") return;
        if (e.Button == MouseButtons.Middle && (z.StartsWith("tab:") || z.StartsWith("x:")))
        { v.CerrarPestana(int.Parse(z.Substring(z.IndexOf(':') + 1))); return; }
        if (e.Button != MouseButtons.Left) return;
        zonaPulsada = z;
        if (z.StartsWith("tab:")) { arrastrando = int.Parse(z.Substring(4)); xInicio = e.X; moviendo = false; v.Activar(arrastrando); }
        else if (z == "dir") { Dir.Focus(); }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        string z = Zona(e.Location), p = zonaPulsada;
        zonaPulsada = null;
        bool soltada = moviendo;
        arrastrando = -1; moviendo = false;
        Invalidate();
        if (soltada) { Cursor = Cursors.Default; return; } // terminó de arrastrar: no es un clic
        if (z == null || z != p) return;
        if (v.Bloqueado && z != "cerrar" && z != "min" && z != "max" && z != "actualizar") return;
        var w = v.Actual.Web != null ? v.Actual.Web.CoreWebView2 : null;
        if (z.StartsWith("x:")) v.CerrarPestana(int.Parse(z.Substring(2)));
        else if (z == "mas") v.NuevaPestana(null);
        else if (z == "actualizar") v.Actualizar();
        else if (z == "cerrar") v.Close();
        else if (z == "min") v.WindowState = FormWindowState.Minimized;
        else if (z == "max") v.WindowState = v.Maximizada ? FormWindowState.Normal : FormWindowState.Maximized;
        else if (z == "atras" && w != null && w.CanGoBack) w.GoBack();
        else if (z == "adelante" && w != null && w.CanGoForward) w.GoForward();
        else if (z == "recargar" && w != null) { if (v.Actual.Cargando) w.Stop(); else w.Reload(); }
        else if (z == "estrella") v.AlternarFavorito();
        else if (z == "menu") v.MostrarMenu(this, new Point(rMenu.Right, rMenu.Bottom + Tema.P(4)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int h = AltoPestanas;

        using (var b = new SolidBrush(Tema.Titulo)) g.FillRectangle(b, 0, 0, Width, h);
        using (var b = new SolidBrush(Tema.Barra)) g.FillRectangle(b, 0, h, Width, Alto - h);
        using (var p = new Pen(Tema.Linea)) g.DrawLine(p, 0, Alto - 1, Width, Alto - 1);

        // Pestañas
        for (int i = 0; i < rPest.Count && i < v.Pestanas.Count; i++)
        {
            var r = rPest[i];
            var t = v.Pestanas[i];
            bool activa = i == v.Activa, encima = zonaRaton == "tab:" + i || zonaRaton == "x:" + i;
            if (activa)
                using (var path = Tema.Redondo(new RectangleF(r.X, r.Y, r.Width, r.Height + 1), Tema.P(11), true))
                using (var b = new SolidBrush(Tema.Barra)) g.FillPath(b, path);
            else if (encima)
                using (var path = Tema.Redondo(new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - Tema.P(6)), Tema.P(9), false))
                using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            else if (i + 1 != v.Activa && i + 1 < rPest.Count)
                using (var p = new Pen(Color.FromArgb(40, 0, 0, 0)))
                    g.DrawLine(p, r.Right, r.Y + Tema.P(9), r.Right, r.Bottom - Tema.P(9));

            int ic = Tema.P(17);
            var ri = new Rectangle(r.X + Tema.P(14), r.Y + (r.Height - ic) / 2, ic, ic);
            if (t.Icono != null && t.IconoOscuro && Tema.Oscuro)
                using (var b = new SolidBrush(Color.FromArgb(235, 235, 235))) g.FillEllipse(b, Rectangle.Inflate(ri, Tema.P(3), Tema.P(3)));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(t.Icono ?? Tema.Logo, ri);
            var rx = RectCerrarPestana(r);
            bool conX = activa || encima;
            var rt = new Rectangle(r.X + Tema.P(41), r.Y, (conX ? rx.X : r.Right - Tema.P(10)) - r.X - Tema.P(45), r.Height);
            TextRenderer.DrawText(g, t.Titulo, Tema.Letra, rt, Tema.Texto,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if (conX)
            {
                if (zonaRaton == "x:" + i) Tema.Circulo(g, rx, rx.Width, Tema.Hover);
                Tema.Glifo(g, "", Tema.IconosPeq, rx, Tema.Icono);
            }
        }

        // + nueva pestaña
        if (zonaRaton == "mas") Tema.Circulo(g, rMas, rMas.Width, zonaPulsada == "mas" ? Tema.Presion : Tema.Hover);
        Tema.Glifo(g, "", Tema.Iconos, rMas, Tema.Icono);

        // Botón "Actualizar": píldora oscura (clara en modo oscuro) con una flecha
        if (v.HayActualizacion)
        {
            using (var path = Tema.Redondo(rActualizar, rActualizar.Height / 2f, false))
            using (var b = new SolidBrush(zonaRaton == "actualizar" ? Color.FromArgb(220, Tema.Texto) : Tema.Texto)) g.FillPath(b, path);
            var ri = new Rectangle(rActualizar.X + Tema.P(10), rActualizar.Y, Tema.P(18), rActualizar.Height);
            Tema.Glifo(g, v.Actualizando ? "\uE895" : "\uE896", Tema.IconosPeq, ri, Tema.Caja);
            TextRenderer.DrawText(g, v.Actualizando ? "Actualizando…" : "Actualizar", Tema.LetraPeq,
                new Rectangle(ri.Right + Tema.P(4), rActualizar.Y, rActualizar.Right - ri.Right - Tema.P(8), rActualizar.Height), Tema.Caja,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        // Minimizar, maximizar, cerrar
        foreach (var par in new[] { Tuple.Create("min", rMin, ""),
                                    Tuple.Create("max", rMax, v.Maximizada ? "" : ""),
                                    Tuple.Create("cerrar", rCerrar, "") })
        {
            bool enc = zonaRaton == par.Item1;
            if (enc) using (var b = new SolidBrush(par.Item1 == "cerrar" ? Tema.Rojo : Tema.Hover)) g.FillRectangle(b, par.Item2);
            Tema.Glifo(g, par.Item3, Tema.IconosVentana, par.Item2, enc && par.Item1 == "cerrar" ? Color.White : Tema.Icono);
        }

        // Atrás, adelante, recargar
        var w = v.Actual.Web != null ? v.Actual.Web.CoreWebView2 : null;
        Boton(g, "atras", rAtras, "", w != null && w.CanGoBack);
        Boton(g, "adelante", rAdelante, "", w != null && w.CanGoForward);
        Boton(g, "recargar", rRecargar, v.Actual.Cargando ? "" : "", w != null);

        // Barra de direcciones
        using (var path = Tema.Redondo(rDir, rDir.Height / 2f, false))
        using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
        Tema.Glifo(g, "", Tema.Iconos, new Rectangle(rDir.X + Tema.P(8), rDir.Y, Tema.P(34), rDir.Height), Tema.Icono);
        bool fav = v.EsFavorito(v.Actual.Url);
        if (zonaRaton == "estrella") Tema.Circulo(g, rEstrella, Tema.P(28), Tema.Hover);
        Tema.Glifo(g, fav ? "" : "", Tema.Iconos, rEstrella, Tema.Icono);

        Boton(g, "menu", rMenu, "", true);
    }

    void Boton(Graphics g, string zona, Rectangle r, string glifo, bool activo)
    {
        if (activo && zonaRaton == zona) Tema.Circulo(g, r, r.Width, zonaPulsada == zona ? Tema.Presion : Tema.Hover);
        Tema.Glifo(g, glifo, Tema.Iconos, r, activo ? Tema.Icono : Tema.Apagado);
    }
}

// ───────────────────────── Pantalla de inicio (nativa: no usa el motor web) ─────────────────────────
class Inicio : Control
{
    public readonly TextBox Busca = new TextBox();
    public readonly TextBox Pregunta = new TextBox();
    readonly Charla charla = new Charla();
    public event Action<string> Buscar;
    public bool GeminiAbierto { get; private set; }
    Rectangle rCaja, rFlecha, rGemini, rTuerca, rHistorial, rCuentas, rCajaG, rEnviarG, rNuevaG, rCharla;
    readonly List<Tuple<Rectangle, Atajo>> rAtajos = new List<Tuple<Rectangle, Atajo>>();
    Rectangle rMas, rNuevo;
    readonly TextBox nuevoAtajo = new TextBox();
    Bitmap fondo;
    string sobre;
    readonly Ventana v;

    public Inicio(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        BackColor = Tema.Inicio;
        Busca.BorderStyle = BorderStyle.None;
        Busca.BackColor = Tema.Caja;
        Busca.ForeColor = Tema.Texto;
        Busca.Font = Tema.LetraGrande;
        Tema.TextoGuia(Busca, "Busca o pregunta lo que quieras");
        Controls.Add(Busca);
        // Caja de Gemini (aparece al pulsar la estrella)
        Pregunta.BorderStyle = BorderStyle.None;
        Pregunta.BackColor = Tema.Caja;
        Pregunta.ForeColor = Tema.Texto;
        Pregunta.Font = Tema.LetraGrande;
        Pregunta.Visible = false;
        Tema.TextoGuia(Pregunta, "Pregunta a Gemini");
        Controls.Add(Pregunta);
        Pregunta.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CerrarGemini(); return; }
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            EnviarGemini();
        };
        // Caja para añadir un acceso directo (sale al pulsar "+")
        nuevoAtajo.BorderStyle = BorderStyle.None;
        nuevoAtajo.BackColor = Tema.Caja;
        nuevoAtajo.ForeColor = Tema.Texto;
        nuevoAtajo.Font = Tema.Letra;
        nuevoAtajo.Visible = false;
        Tema.TextoGuia(nuevoAtajo, "Escribe una web, p. ej. twitch.tv");
        Controls.Add(nuevoAtajo);
        nuevoAtajo.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CerrarNuevo(); }
            else if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (Atajos.Anadir(nuevoAtajo.Text) != null) CerrarNuevo();
                else nuevoAtajo.SelectAll();
            }
        };
        nuevoAtajo.LostFocus += (s, e) => { if (nuevoAtajo.Text.Trim().Length == 0) CerrarNuevo(); };
        Atajos.IconoListo += () => { if (IsHandleCreated) BeginInvoke((Action)Invalidate); };

        // Conversación con Gemini
        charla.BackColor = Tema.Inicio;
        charla.Font = new Font(Tema.Letra.FontFamily, 11f);
        charla.Visible = false;
        charla.TabStop = false;
        Controls.Add(charla);
        Busca.TextChanged += (s, e) => v.Preparar();
        Busca.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Enviar();
        };
    }

    public void Recolorear()
    {
        BackColor = Tema.Inicio;
        Busca.BackColor = Tema.Caja;
        Busca.ForeColor = Tema.Texto;
        Pregunta.BackColor = Tema.Caja;
        Pregunta.ForeColor = Tema.Texto;
        nuevoAtajo.BackColor = Tema.Caja;
        nuevoAtajo.ForeColor = Tema.Texto;
        charla.BackColor = Tema.Inicio;
        MostrarCharla();
        if (fondo != null) { fondo.Dispose(); fondo = null; }
        Invalidate();
    }

    void Enviar() { if (Busca.Text.Trim().Length > 0 && Buscar != null) Buscar(Busca.Text); }

    void AbrirNuevo() { nuevoAtajo.Text = ""; nuevoAtajo.Visible = true; Invalidate(); nuevoAtajo.Focus(); }
    void CerrarNuevo() { if (!nuevoAtajo.Visible) return; nuevoAtajo.Visible = false; Invalidate(); }

    // ── Gemini ──
    public void AbrirGemini(string pregunta)
    {
        if (!GeminiAbierto)
        {
            GeminiAbierto = true;
            Pregunta.Visible = true;
            PerformLayout();
            MostrarCharla();
            Invalidate();
        }
        Pregunta.Focus();
        if (!string.IsNullOrWhiteSpace(pregunta)) { Pregunta.Text = pregunta.Trim(); EnviarGemini(); }
    }

    public void CerrarGemini()
    {
        if (!GeminiAbierto) return;
        GeminiAbierto = false;
        Pregunta.Visible = false;
        charla.Visible = false;
        PerformLayout();
        Invalidate();
        Busca.Focus();
    }

    void EnviarGemini()
    {
        string q = Pregunta.Text.Trim();
        if (q.Length == 0 || v.Gemini.Ocupado) return;
        Pregunta.Text = "";
        v.Gemini.Preguntar(q);
    }

    // Pinta la conversación en el cuadro de texto (se llama cada vez que llega más respuesta)
    public void MostrarCharla()
    {
        var turnos = v.Gemini.Turnos;
        bool hay = GeminiAbierto && turnos.Count > 0;
        if (charla.Visible != hay) { charla.Visible = hay; PerformLayout(); Invalidate(); }
        if (!hay) return;
        charla.Poner(turnos);
        Invalidate(rEnviarG);
    }


    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int h = Tema.P(53), sepG = Tema.P(12);
        int w = Math.Min(Tema.P(628), Width - Tema.P(48) - h - sepG);
        // Caja + estrella a su derecha, el conjunto centrado
        int x0 = (Width - (w + sepG + h)) / 2;
        bool charlando = GeminiAbierto && v.Gemini.Turnos.Count > 0;
        int y = charlando ? Tema.P(28) : GeminiAbierto ? (int)(Height * 0.40f) - h / 2 : (int)(Height * 0.47f) - h / 2;
        rCaja = new Rectangle(x0, y, w, h);
        rFlecha = new Rectangle(rCaja.Right - Tema.P(54), rCaja.Y, Tema.P(44), h);
        rGemini = new Rectangle(rCaja.Right + sepG, rCaja.Y, h, h);
        Busca.SetBounds(rCaja.X + Tema.P(60), rCaja.Y + (h - Busca.PreferredHeight) / 2,
            rFlecha.X - rCaja.X - Tema.P(64), Busca.PreferredHeight);
        // Caja de Gemini debajo, del mismo ancho
        rCajaG = new Rectangle(rCaja.X, rCaja.Bottom + Tema.P(14), w, h);
        rEnviarG = new Rectangle(rCajaG.Right - Tema.P(54), rCajaG.Y, Tema.P(44), h);
        rNuevaG = new Rectangle(rEnviarG.X - Tema.P(40), rCajaG.Y, Tema.P(40), h);
        Pregunta.SetBounds(rCajaG.X + Tema.P(60), rCajaG.Y + (h - Pregunta.PreferredHeight) / 2,
            (charlando ? rNuevaG.X : rEnviarG.X) - rCajaG.X - Tema.P(64), Pregunta.PreferredHeight);
        // Historial · configuración · cuentas, abajo en el centro (la tuerca en medio)
        int t = Tema.P(44), sep = Tema.P(14);
        rTuerca = new Rectangle((Width - t) / 2, Height - t - Tema.P(26), t, t);
        rHistorial = new Rectangle(rTuerca.X - sep - t, rTuerca.Y, t, t);
        rCuentas = new Rectangle(rTuerca.Right + sep, rTuerca.Y, t, t);
        // Conversación entre la caja de Gemini y los botones de abajo
        rCharla = new Rectangle(rCajaG.X + Tema.P(8), rCajaG.Bottom + Tema.P(22), w - Tema.P(16), Math.Max(Tema.P(40), rTuerca.Y - Tema.P(18) - rCajaG.Bottom - Tema.P(22)));
        charla.Bounds = rCharla;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (rFlecha.Contains(e.Location)) Enviar();
        else if (rGemini.Contains(e.Location)) { if (GeminiAbierto) CerrarGemini(); else AbrirGemini(null); }
        else if (GeminiAbierto && rEnviarG.Contains(e.Location)) EnviarGemini();
        else if (GeminiAbierto && v.Gemini.Turnos.Count > 0 && rNuevaG.Contains(e.Location)) v.Gemini.Nueva();
        else if (GeminiAbierto && rCajaG.Contains(e.Location)) Pregunta.Focus();
        else if (!GeminiAbierto && AtajoEn(e.Location) != null)
        {
            var a = AtajoEn(e.Location);
            if (e.Button == MouseButtons.Right)
            {
                var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new Ventana.ColoresMenu()), Font = Tema.Letra, ShowImageMargin = false, BackColor = Tema.Barra, ForeColor = Tema.Texto };
                m.Items.Add("Abrir en otra pestaña", null, (s, x) => v.NuevaPestana(a.Url));
                m.Items.Add("Quitar \"" + a.Nombre + "\"", null, (s, x) => { Atajos.Quitar(a); Invalidate(); });
                m.Show(this, e.Location);
            }
            else v.Navegar(a.Url);
        }
        else if (!GeminiAbierto && rMas.Contains(e.Location)) AbrirNuevo();
        else if (rCaja.Contains(e.Location)) Busca.Focus();
        else if (rTuerca.Contains(e.Location)) v.AbrirAjustes();
        else if (rHistorial.Contains(e.Location)) v.AbrirHistorial();
        else if (rCuentas.Contains(e.Location)) v.AbrirCuentas();
    }

    Atajo AtajoEn(Point p)
    {
        var t = rAtajos.FirstOrDefault(x => x.Item1.Contains(p));
        return t != null ? t.Item2 : null;
    }

    string BotonEn(Point p)
    {
        if (!GeminiAbierto)
        {
            var a = AtajoEn(p);
            if (a != null) return "atajo:" + Atajos.Lista.IndexOf(a);
            if (rMas.Contains(p)) return "mas";
        }
        if (GeminiAbierto && v.Gemini.Turnos.Count > 0 && rNuevaG.Contains(p)) return "nueva";
        if (GeminiAbierto && rEnviarG.Contains(p)) return "enviarg";
        return rTuerca.Contains(p) ? "tuerca" : rHistorial.Contains(p) ? "historial" : rCuentas.Contains(p) ? "cuentas" : rGemini.Contains(p) ? "gemini" : null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        string b = BotonEn(e.Location);
        if (b != sobre) { sobre = b; Invalidate(); }
        Cursor = rFlecha.Contains(e.Location) || b != null ? Cursors.Hand : rCaja.Contains(e.Location) || (GeminiAbierto && rCajaG.Contains(e.Location)) ? Cursors.IBeam : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { if (sobre != null) { sobre = null; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width <= 0 || Height <= 0) return;

        Tema.PintarFondo(g, Size, ref fondo);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Logo (se quita cuando la conversación sube la caja arriba)
        int l = Tema.P(52);
        if (!(GeminiAbierto && v.Gemini.Turnos.Count > 0))
        {
            g.DrawImage(Tema.Logo, (Width - l) / 2, rCaja.Y - Tema.P(104) - l / 2, l, l);
            TextRenderer.DrawText(g, "Halo", Tema.LetraTitulo, new Rectangle(0, rCaja.Y - Tema.P(66), Width, Tema.P(30)), Tema.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // Sombra suave de la caja
        Tema.PintarSombra(g, rCaja, rCaja.Height / 2f);
        using (var path = Tema.Redondo(rCaja, rCaja.Height / 2f, false))
        {
            using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
        }
        Tema.Glifo(g, "", Tema.IconosCaja, new Rectangle(rCaja.X + Tema.P(16), rCaja.Y, Tema.P(40), rCaja.Height), Tema.Icono);
        Tema.Glifo(g, "\uE72A", Tema.IconosCaja, rFlecha, Tema.Icono);

        // Estrella de Gemini: botón redondo fuera de la caja, a la derecha (oscuro cuando está abierto)
        Tema.PintarSombra(g, rGemini, rGemini.Height / 2f);
        bool abierta = GeminiAbierto;
        using (var b = new SolidBrush(abierta ? Tema.Icono : sobre == "gemini" ? Tema.Direccion : Tema.Caja)) g.FillEllipse(b, rGemini);
        if (!abierta) using (var p = new Pen(Tema.BordeCaja)) g.DrawEllipse(p, rGemini);
        Estrella(g, rGemini.X + rGemini.Width / 2f, rGemini.Y + rGemini.Height / 2f, Tema.P(11f), abierta ? Tema.Caja : Tema.Icono);

        if (GeminiAbierto)
        {
            Tema.PintarSombra(g, rCajaG, rCajaG.Height / 2f);
            using (var path = Tema.Redondo(rCajaG, rCajaG.Height / 2f, false))
            {
                using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
                using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
            }
            Estrella(g, rCajaG.X + Tema.P(36), rCajaG.Y + rCajaG.Height / 2f, Tema.P(8.5f), Tema.Icono);
            // Enviar (o un círculo de "pensando" mientras responde)
            if (v.Gemini.Ocupado)
                using (var p = new Pen(Tema.Suave, Tema.P(2f))) g.DrawArc(p, rEnviarG.X + rEnviarG.Width / 2 - Tema.P(8), rEnviarG.Y + rEnviarG.Height / 2 - Tema.P(8), Tema.P(16), Tema.P(16), 0, 270);
            else Tema.Glifo(g, "\uE72A", Tema.IconosCaja, rEnviarG, sobre == "enviarg" ? Tema.Texto : Tema.Icono);
            // Nueva conversación
            if (v.Gemini.Turnos.Count > 0) Tema.Glifo(g, "\uE710", Tema.IconosCaja, rNuevaG, sobre == "nueva" ? Tema.Texto : Tema.Suave);
        }
        else PintarAtajos(g);

        // Historial, tuerca de configuración y cuentas, abajo en el centro
        BotonRedondo(g, rHistorial, "historial", "\uE81C");
        BotonRedondo(g, rTuerca, "tuerca", "\uE713");
        var perfil = Perfiles.Activo;
        if (perfil.Id == Perfiles.Principal) BotonRedondo(g, rCuentas, "cuentas", "\uE77B");
        else
        {
            BotonRedondo(g, rCuentas, "cuentas", null);
            int d = rCuentas.Width - Tema.P(10);
            PanelCuentas.Avatar(g, new Rectangle(rCuentas.X + Tema.P(5), rCuentas.Y + Tema.P(5), d, d), perfil);
        }
    }

    // Accesos directos debajo del buscador: círculo con el logo y el nombre debajo; el último es "+"
    void PintarAtajos(Graphics g)
    {
        rAtajos.Clear();
        int w = Tema.P(84), h = Tema.P(82), c = Tema.P(48);
        int n = Atajos.Lista.Count + 1;
        int porFila = Math.Max(1, Math.Min(n, rCaja.Width / w));
        int filas = Math.Min(2, (n + porFila - 1) / porFila);
        int y0 = rCaja.Bottom + Tema.P(30);
        rMas = Rectangle.Empty;
        for (int i = 0; i < n && i < porFila * filas; i++)
        {
            int fila = i / porFila, col = i % porFila;
            int enFila = Math.Min(porFila, n - fila * porFila);
            int x0 = rCaja.X + (rCaja.Width - enFila * w) / 2;
            var r = new Rectangle(x0 + col * w, y0 + fila * h, w, h);
            var circulo = new Rectangle(r.X + (w - c) / 2, r.Y + Tema.P(4), c, c);
            bool esMas = i == n - 1;
            string id = esMas ? "mas" : "atajo:" + i;
            bool s = sobre == id;
            if (s) using (var p = Tema.Redondo(r, Tema.P(12), false)) using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 40 : 14, Tema.Texto))) g.FillPath(b, p);
            using (var b = new SolidBrush(Tema.Caja)) g.FillEllipse(b, circulo);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawEllipse(p, circulo);
            if (esMas)
            {
                Tema.Glifo(g, "\uE710", Tema.Iconos, circulo, Tema.Icono);
                TextRenderer.DrawText(g, "Añadir", Tema.LetraPeq, new Rectangle(r.X, circulo.Bottom + Tema.P(6), w, Tema.P(20)), Tema.Suave,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                rMas = r;
                continue;
            }
            var a = Atajos.Lista[i];
            var ico = Atajos.Icono(a);
            int t = Tema.P(24);
            var ri = new Rectangle(circulo.X + (c - t) / 2, circulo.Y + (c - t) / 2, t, t);
            if (ico != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(ico, ri); }
            else TextRenderer.DrawText(g, a.Nombre.Substring(0, 1).ToUpperInvariant(), Tema.Letra, circulo, Tema.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, a.Nombre, Tema.LetraPeq, new Rectangle(r.X + Tema.P(2), circulo.Bottom + Tema.P(6), w - Tema.P(4), Tema.P(20)), Tema.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            rAtajos.Add(Tuple.Create(r, a));
        }
        // Caja para añadir uno nuevo, debajo de los atajos
        int yN = y0 + filas * h + Tema.P(10);
        rNuevo = new Rectangle(rCaja.X + (rCaja.Width - Tema.P(340)) / 2, yN, Tema.P(340), Tema.P(40));
        if (nuevoAtajo.Visible)
        {
            using (var p = Tema.Redondo(rNuevo, rNuevo.Height / 2f, false))
            {
                using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, p);
                using (var pen = new Pen(Tema.BordeCaja)) g.DrawPath(pen, p);
            }
            var pos = new Rectangle(rNuevo.X + Tema.P(18), rNuevo.Y + (rNuevo.Height - nuevoAtajo.PreferredHeight) / 2, rNuevo.Width - Tema.P(36), nuevoAtajo.PreferredHeight);
            if (nuevoAtajo.Bounds != pos) nuevoAtajo.Bounds = pos;
        }
    }

    // Estrella de cuatro puntas (curvas que se doblan hacia el centro: puntas finas, cuerpo lleno)
    static void Estrella(Graphics g, float cx, float cy, float r, Color color)
    {
        float k = r * 0.22f;
        using (var estrella = new GraphicsPath())
        {
            estrella.AddBezier(new PointF(cx, cy - r), new PointF(cx + k, cy - k), new PointF(cx + k, cy - k), new PointF(cx + r, cy));
            estrella.AddBezier(new PointF(cx + r, cy), new PointF(cx + k, cy + k), new PointF(cx + k, cy + k), new PointF(cx, cy + r));
            estrella.AddBezier(new PointF(cx, cy + r), new PointF(cx - k, cy + k), new PointF(cx - k, cy + k), new PointF(cx - r, cy));
            estrella.AddBezier(new PointF(cx - r, cy), new PointF(cx - k, cy - k), new PointF(cx - k, cy - k), new PointF(cx, cy - r));
            using (var b = new SolidBrush(color)) g.FillPath(b, estrella);
        }
    }

    void BotonRedondo(Graphics g, Rectangle r, string id, string glifo)
    {
        bool s = sobre == id;
        using (var b = new SolidBrush(Color.FromArgb(s ? 245 : 200, Tema.Caja))) g.FillEllipse(b, r);
        using (var p = new Pen(Color.FromArgb(s ? 255 : 160, Tema.BordeCaja))) g.DrawEllipse(p, r);
        if (glifo != null) Tema.Glifo(g, glifo, Tema.Iconos, r, Tema.Icono);
    }
}

// ───────────────────────── Ventana principal ─────────────────────────
class Ventana : Form
{
    public readonly List<Pestana> Pestanas = new List<Pestana>();
    public int Activa;
    public Pestana Actual { get { return Pestanas[Activa]; } }

    readonly Cabecera cab;
    readonly Inicio inicio;
    public MotorGemini Gemini;
    PanelAjustes ajustes;
    PanelHistorial historial;
    PanelCuentas cuentas;
    PanelPin pin;
    PanelExtensiones extensiones;
    PanelContrasenas contrasenas;
    PanelPortapapeles portapapeles;
    WebView2 motorOculto; // motor sin pestaña, para gestionar extensiones cuando no hay ninguna web abierta
    public string Datos { get { return datos; } }
    public bool Bloqueado;
    bool primeraVez;
    readonly Panel contenido;
    CoreWebView2Environment entorno;
    Task preparando;
    readonly string datos;
    readonly List<string> favoritos = new List<string>();
    readonly Timer reloj = new Timer { Interval = 60000 };

    static readonly string[] Bloqueados = {
        "*doubleclick.net*", "*googlesyndication.com*", "*googleadservices.com*", "*google-analytics.com*",
        "*googletagmanager.com*", "*googletagservices.com*", "*adservice.google.*", "*youtube.com/pagead/*",
        "*youtube.com/api/stats/ads*", "*youtube.com/ptracking*", "*imasdk.googleapis.com*"
    };

    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    public bool Maximizada { get { return IsHandleCreated && IsZoomed(Handle); } }

    public const string Nombre = "Halo Browser";
    // Repositorio de GitHub donde se publican las versiones (Releases). El archivo publicado se llama "Halo.exe".
    public const string Repo = "ok2iatool-coder/halo-browser";
    public static Version Version { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

    // Mira en GitHub si hay una versión más nueva; si la hay, la descarga al lado como ".nuevo.exe"
    // y entonces aparece el botón "Actualizar" de siempre. No molesta: todo en segundo plano.
    async void BuscarEnInternet()
    {
        try
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            string json;
            using (var w = new System.Net.WebClient())
            {
                w.Headers[System.Net.HttpRequestHeader.UserAgent] = "HaloBrowser/" + Version;
                json = await w.DownloadStringTaskAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
            }
            var d = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            Version nueva;
            if (!Version.TryParse(((d["tag_name"] as string) ?? "").TrimStart('v', 'V'), out nueva) || nueva <= Version) return;
            string url = null;
            foreach (var a in (System.Collections.IEnumerable)d["assets"])
            {
                var asset = a as Dictionary<string, object>;
                if (asset != null && string.Equals(asset["name"] as string, "Halo.exe", StringComparison.OrdinalIgnoreCase)) url = asset["browser_download_url"] as string;
            }
            if (url == null) return;
            // ¿Ya está descargada esa versión?
            if (File.Exists(ExeNuevo))
            {
                Version ya;
                if (Version.TryParse(System.Diagnostics.FileVersionInfo.GetVersionInfo(ExeNuevo).FileVersion ?? "", out ya) && ya >= nueva) return;
            }
            string tmp = ExeNuevo + ".descarga";
            using (var w = new System.Net.WebClient())
            {
                w.Headers[System.Net.HttpRequestHeader.UserAgent] = "HaloBrowser/" + Version;
                await w.DownloadFileTaskAsync(url, tmp);
            }
            // Comprobación: tiene que ser Halo y de esa versión
            var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(tmp);
            Version bajada;
            if (vi.FileDescription != Nombre || !Version.TryParse(vi.FileVersion ?? "", out bajada) || bajada < nueva) { File.Delete(tmp); return; }
            File.Copy(tmp, ExeNuevo, true);
            File.Delete(tmp);
            File.SetLastWriteTimeUtc(ExeNuevo, DateTime.UtcNow); // más nuevo que el actual: sale "Actualizar"
            MirarVersion();
        }
        catch { }
    }

    // ── Actualizaciones ──
    // Una versión nueva se deja al lado como "Navegador.nuevo.exe". Entonces sale "Actualizar" arriba a la derecha:
    // se guardan las pestañas, se cierra con cuidado, la versión nueva se instala sola y se vuelve a abrir igual que estaba.
    public bool HayActualizacion { get; private set; }
    public bool Actualizando { get; private set; }
    readonly Timer vigilaVersion = new Timer { Interval = 4000 };
    string restaurarToken;

    static string ExeNuevo
    {
        get { string yo = Application.ExecutablePath; return Path.Combine(Path.GetDirectoryName(yo), Path.GetFileNameWithoutExtension(yo) + ".nuevo.exe"); }
    }

    void MirarVersion()
    {
        bool hay = false;
        try
        {
            var f = new FileInfo(ExeNuevo);
            if (f.Exists && f.Length > 0 && f.LastWriteTimeUtc > File.GetLastWriteTimeUtc(Application.ExecutablePath))
                using (File.Open(f.FullName, FileMode.Open, FileAccess.Read, FileShare.None)) hay = true; // no se está escribiendo
        }
        catch { }
        if (hay != HayActualizacion) { HayActualizacion = hay; cab.Distribuir(); }
    }

    public void Actualizar()
    {
        if (Actualizando || !HayActualizacion) return;
        Actualizando = true;
        cab.Invalidate();
        try
        {
            // Lo que hay abierto, para dejarlo igual al volver
            string token = Guid.NewGuid().ToString("N");
            var l = new List<string> { "token=" + token, "activa=" + Activa, "perfil=" + Config.Perfil, "bloqueado=" + (Bloqueado ? "1" : "0") };
            var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            l.Add("ventana=" + (Maximizada ? "1" : "0") + "," + r.X + "," + r.Y + "," + r.Width + "," + r.Height);
            foreach (var t in Pestanas) l.Add("pestana=" + t.Url);
            File.WriteAllLines(Path.Combine(datos, "restaurar.txt"), l);
            // La versión nueva espera a que este se cierre, se copia encima y se abre
            var inst = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ExeNuevo,
                "--instalar " + System.Diagnostics.Process.GetCurrentProcess().Id + " " + token) { UseShellExecute = false });
            AllowSetForegroundWindow(inst.Id); // para que la ventana nueva salga delante, como la de ahora
        }
        catch { Actualizando = false; cab.Invalidate(); return; }
        Close(); // cierre con cuidado: guarda sesiones y espera al motor
    }

    // Al abrir tras actualizar: ¿venimos de "Actualizar"? (el token lo pasa la versión nueva)
    Dictionary<string, string> LeerRestaurar()
    {
        string f = Path.Combine(datos, "restaurar.txt");
        if (restaurarToken == null || !File.Exists(f)) return null;
        var d = new Dictionary<string, string>();
        var pestanas = new List<string>();
        foreach (var x in File.ReadAllLines(f))
        {
            int i = x.IndexOf('=');
            if (i < 0) continue;
            string k = x.Substring(0, i), val = x.Substring(i + 1);
            if (k == "pestana") pestanas.Add(val); else d[k] = val;
        }
        try { File.Delete(f); } catch { }
        string tk;
        if (!d.TryGetValue("token", out tk) || tk != restaurarToken) return null;
        d["pestanas"] = string.Join("\n", pestanas);
        return d;
    }

    Dictionary<string, string> restaurar;

    public Ventana()
    {
        var argv = Environment.GetCommandLineArgs();
        if (argv.Length > 2 && argv[1] == "--restaurar") restaurarToken = argv[2];
        Text = "Nueva pestaña - " + Nombre;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(Tema.P(1340), Tema.P(760));
        MinimumSize = new Size(Tema.P(500), Tema.P(300));
        KeyPreview = true;

        datos = Environment.GetEnvironmentVariable("NAV_DATOS");
        if (string.IsNullOrEmpty(datos)) datos = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NavegadorSimple");
        Claves.Copiar(Path.Combine(datos, "EBWebView")); // antes de arrancar el motor, que bloquea el archivo
        restaurar = LeerRestaurar();
        if (restaurar != null)
        {
            // Misma posición y tamaño que antes de actualizar
            try
            {
                var p = restaurar["ventana"].Split(',').Select(int.Parse).ToArray();
                StartPosition = FormStartPosition.Manual;
                Bounds = new Rectangle(p[1], p[2], p[3], p[4]);
                if (p[0] == 1) WindowState = FormWindowState.Maximized;
            }
            catch { }
            // Ya instalada: se borra el archivo de la versión nueva (cuando el instalador termine)
            System.Threading.Tasks.Task.Run(() =>
            {
                // Solo si es el mismo que se acaba de instalar (no uno más nuevo compilado después)
                for (int i = 0; i < 40; i++)
                {
                    try
                    {
                        if (File.Exists(ExeNuevo) && File.GetLastWriteTimeUtc(ExeNuevo) <= File.GetLastWriteTimeUtc(Application.ExecutablePath)) File.Delete(ExeNuevo);
                        return;
                    }
                    catch { }
                    System.Threading.Thread.Sleep(500);
                }
            });
        }
        try { favoritos.AddRange(File.ReadAllLines(Path.Combine(datos, "favoritos.txt"))); } catch { }
        primeraVez = !File.Exists(Path.Combine(datos, "ajustes.txt")) && !File.Exists(Path.Combine(datos, "perfiles.txt"));
        Config.Leer(datos);
        Perfiles.Leer(datos);
        Historial.Cargar(datos, Config.Perfil);
        Atajos.Cargar(datos);
        Portapapeles.Iniciar(datos);
        ClaveApi.Iniciar(datos);
        FormClosing += (s, e) => CerrarConCuidado(e);
        Tema.Aplicar(LeerTema());
        BackColor = Tema.Barra;
        Icon = Icon.FromHandle(new Bitmap(Tema.Logo, 32, 32).GetHicon());

        contenido = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Inicio };
        Gemini = new MotorGemini(this, contenido);
        inicio = new Inicio(this);
        Gemini.Cambio += () => { inicio.PerformLayout(); inicio.MostrarCharla(); inicio.Invalidate(); };
        inicio.Buscar += t => Navegar(t);
        contenido.Controls.Add(inicio);
        cab = new Cabecera(this);
        Controls.Add(contenido);
        Controls.Add(cab);

        Pestanas.Add(new Pestana());
        reloj.Tick += (s, e) => SuspenderOcultas();
        reloj.Start();

        Shown += (s, e) =>
        {
            Activar(0);
            // Servidores locales: se muestran en el inicio y los nuevos de Claude se abren solos
            Servidores.Cambio += (todos, nuevos) =>
            {
                inicio.Invalidate();
                if (!Config.AbrirLocalhost || Bloqueado) return;
                foreach (var srv in nuevos.Where(x => x.DeClaude))
                    if (!Pestanas.Any(t => EsDelPuerto(t.Url, srv.Puerto))) NuevaPestana(srv.Url);
            };
            Servidores.Empezar(this);
            vigilaVersion.Tick += (s2, e2) => MirarVersion();
            // Internet: a los 20 segundos de abrir y luego cada 6 horas
            var internet = new Timer { Interval = 20000 };
            internet.Tick += (s2, e2) => { internet.Interval = 6 * 3600 * 1000; BuscarEnInternet(); };
            internet.Start();
            vigilaVersion.Start();
            MirarVersion();
            if (restaurar != null && restaurar.ContainsKey("bloqueado") && restaurar["bloqueado"] == "1") restaurar = null; // estaba en el PIN: se pide otra vez
            if (restaurar != null)
            {
                // Volvemos de "Actualizar": mismas pestañas, sin pedir el PIN otra vez
                var urls = restaurar["pestanas"].Split('\n');
                for (int i = 0; i < urls.Length; i++)
                {
                    if (i > 0) Pestanas.Add(new Pestana());
                    if (urls[i].Length > 0) AbrirEnPestana(Pestanas[i], urls[i]);
                }
                int act;
                int.TryParse(restaurar["activa"], out act);
                Activa = -1;
                Activar(Math.Max(0, Math.Min(act, Pestanas.Count - 1)));
                cab.Distribuir();
            }
            // Con PIN: se pide al abrir. La primera vez: bienvenida para elegir uno.
            else if (Perfiles.HayPin) Bloquear(null);
            else if (primeraVez) MostrarPin(p => p.MostrarCrear(Config.Perfil, true));
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && !args[1].StartsWith("--")) Navegar(args[1]);
#if PRUEBA
            Captura();
#endif
        };
        Resize += (s, e) =>
        {
            var w = Actual.Web != null ? Actual.Web.CoreWebView2 : null;
            Servidores.Minimizado = WindowState == FormWindowState.Minimized;
            if (w != null) w.MemoryUsageTargetLevel = WindowState == FormWindowState.Minimized
                ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            cab.Invalidate();
        };
    }

#if PRUEBA
    // Modo de prueba: la ventana se abre fuera de la pantalla, sin quitar el foco, se captura y se cierra
    static readonly string captura = Environment.GetEnvironmentVariable("NAV_CAPTURA");
    protected override bool ShowWithoutActivation { get { return captura != null; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; if (captura != null) p.ExStyle |= 0x80 | 0x08000000; return p; } // ventana de herramientas, sin activar
    }
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    void Captura()
    {
        if (captura == null) return;
        Location = new Point(-30000, -30000);
        var pasos = (Environment.GetEnvironmentVariable("NAV_PASOS") ?? "").Split(',');
        int n = 0;
        var tm = new Timer { Interval = 700 };
        tm.Tick += (s, e) =>
        {
            if (n < pasos.Length)
            {
                string p = pasos[n++];
                if (p == "historial") AbrirHistorial();
                else if (p == "cuentas") AbrirCuentas();
                else if (p == "ajustes") AbrirAjustes();
                else if (p == "cerrar") CerrarAjustes();
                else if (p.StartsWith("ir:")) Navegar(p.Substring(3));
                else if (p == "esperar") { }
                else if (p == "gemini-texto") File.AppendAllText(Path.Combine(captura, "gemini.txt"), "ocupado=" + Gemini.Ocupado + " | " +
                    string.Join(" || ", Gemini.Turnos.Select(x => x.Pregunta + " => " + x.Respuesta.Replace("\n", " / "))) + "\r\n");
                else if (p == "estrella") inicio.AbrirGemini(null);
                else if (p.StartsWith("gemini-foto:")) Gemini.Foto(Path.Combine(captura, p.Substring(12) + ".png"));
                else if (p == "gemini-dom") Gemini.Volcar().ContinueWith(r => File.AppendAllText(Path.Combine(captura, "gemini.txt"), "DOM: " + r.Result + "\r\n"));
                else if (p == "extensiones") AbrirExtensiones();
                else if (p == "dom-gemini" && Actual.Web != null && Actual.Web.CoreWebView2 != null)
                    Actual.Web.CoreWebView2.ExecuteScriptAsync(@"(function(){
  var r=document.querySelectorAll('model-response'); var u=r[r.length-1];
  var mc=u?u.querySelector('message-content'):null; var md=u?u.querySelector('.markdown'):null;
  var hijos=u?Array.prototype.map.call(u.querySelectorAll('*'),function(e){return e.tagName.toLowerCase()+(e.className&&e.className.baseVal===undefined?'.'+String(e.className).split(' ').slice(0,2).join('.'):'');}).slice(0,40).join(' '):'';
  var botones=Array.prototype.map.call(document.querySelectorAll('button[aria-label]'),function(b){return b.getAttribute('aria-label')+(b.disabled?'(off)':'');}).join(' / ');
  return JSON.stringify({n:r.length, mc: mc?mc.innerText.slice(0,200):null, md: md?md.innerText.slice(0,200):null, botones: botones.slice(0,900), hijos: hijos.slice(0,900)});
})()").ContinueWith(r => File.AppendAllText(Path.Combine(captura, "dom.txt"), r.Result + "\r\n"));
                else if (p.StartsWith("pestana:")) NuevaPestana(p.Substring(8));
                else if (p.StartsWith("arrastrar:")) { var ab = p.Substring(10).Split(';'); cab.SimularArrastre(int.Parse(ab[0]), int.Parse(ab[1])); }
                else if (p == "orden") File.AppendAllText(Path.Combine(captura, "orden.txt"), "activa=" + Activa + " " + string.Join(" , ", Pestanas.Select(x => x.Url)) + "\r\n");
                else if (p.StartsWith("ext-instalar:"))
                {
                    string id = p.Substring(13);
                    PerfilMotor().ContinueWith(pf => Extensiones.InstalarDeTienda(pf.Result, datos, id), TaskScheduler.FromCurrentSynchronizationContext()).Unwrap()
                        .ContinueWith(r => File.AppendAllText(Path.Combine(captura, "ext.txt"), "instalar: " + (r.IsFaulted ? "ERROR " + r.Exception.GetBaseException().Message : r.Result) + "\r\n"));
                }
                else if (p == "ext-listar")
                    PerfilMotor().ContinueWith(pf => Extensiones.Listar(pf.Result, datos), TaskScheduler.FromCurrentSynchronizationContext()).Unwrap()
                        .ContinueWith(r => File.AppendAllText(Path.Combine(captura, "ext.txt"), "lista: " + (r.IsFaulted ? "ERROR " + r.Exception.GetBaseException().Message :
                            string.Join(" | ", r.Result.Select(x => x.Nombre + (x.Activa ? " (activa)" : " (off)") + " pagina=" + x.Pagina + " icono=" + (x.Icono != null)))) + "\r\n"));
                else if (p == "servidores") File.AppendAllText(Path.Combine(captura, "servidores.txt"),
                    string.Join(" | ", Servidores.Lista.Select(x => x.Puerto + " " + x.Proceso + (x.DeClaude ? " [Claude]" : "") + " " + x.Titulo)) + "  ##pestanas: " + string.Join(", ", Pestanas.Select(x => x.Url)) + "\r\n");
                else if (p.StartsWith("js:") && Actual.Web != null && Actual.Web.CoreWebView2 != null) Actual.Web.CoreWebView2.ExecuteScriptAsync(p.Substring(3));
                else if (p == "galleta" && Actual.Web != null && Actual.Web.CoreWebView2 != null)
                    Actual.Web.CoreWebView2.ExecuteScriptAsync("document.cookie").ContinueWith(r => File.AppendAllText(Path.Combine(captura, "galleta.txt"), r.Result + "\r\n"));
                else if (p.StartsWith("gemini:")) PreguntarGemini(p.Substring(7));
                else if (p.StartsWith("navegar:")) Navegar(p.Substring(8));
                else if (p == "volcar" && Actual.Web != null && Actual.Web.CoreWebView2 != null)
                {
                    var wv = Actual.Web.CoreWebView2;
                    wv.ExecuteScriptAsync(@"(function(){var ed=document.querySelector('rich-textarea .ql-editor, [contenteditable=""true""]');
                        var r=document.querySelectorAll('message-content, model-response, .model-response-text');
                        return location.href+' | titulo='+document.title+' | caja='+(ed?ed.innerText.slice(0,80):'NO')+' | respuestas='+r.length+' | texto='+document.body.innerText.replace(/\s+/g,' ').slice(0,400);})()")
                        .ContinueWith(r => File.AppendAllText(Path.Combine(captura, "volcado.txt"), r.Result + "\r\n"));
                }
                else if (p == "bloquear") Bloquear(null);
                else if (p == "contar") File.AppendAllText(Path.Combine(captura, "pestanas.txt"), "pestanas=" + Pestanas.Count + " ventanas=" + Application.OpenForms.Count + "\r\n");
                else if (p.StartsWith("clic:") && Actual.Web != null && Actual.Web.CoreWebView2 != null)
                {
                    // Clic "de verdad" (cuenta como pulsado por el usuario) a través del protocolo de depuración
                    var xy = p.Substring(5).Split(';');
                    foreach (var tipo in new[] { "mousePressed", "mouseReleased" })
                        Actual.Web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                            "{\"type\":\"" + tipo + "\",\"x\":" + xy[0] + ",\"y\":" + xy[1] + ",\"button\":\"left\",\"clickCount\":1}");
                }
                else if (p == "ponerpin") PonerPin();
                else if (p.StartsWith("teclear:")) pin.Escribir(p.Substring(8));
                else if (p.StartsWith("perfil:")) CambiarPerfil(p.Substring(7));
                else if (p.StartsWith("buscar:")) { historial.Controls[0].Text = p.Substring(7); }
                else if (p.StartsWith("visita:")) { Historial.Visita(p.Substring(7)); Historial.Titulo(p.Substring(7), "Página " + n); }
                else if (p.StartsWith("foto:"))
                {
                    Control c = new Control[] { pin, ajustes, historial, cuentas, extensiones, contrasenas, portapapeles }.FirstOrDefault(x => x != null && x.Visible) ?? (Control)contenido;
                    using (var bmp = new Bitmap(c.Width, c.Height))
                    {
                        c.DrawToBitmap(bmp, new Rectangle(Point.Empty, c.Size));
                        // El cuadro de texto enriquecido no sale con DrawToBitmap: se copia aparte con PrintWindow
                        foreach (var rt in c.Controls.OfType<Control>().SelectMany(x => new[] { x }.Concat(x.Controls.OfType<Control>())).OfType<RichTextBox>().Where(x => x.Visible))
                            using (var b2 = new Bitmap(rt.Width, rt.Height))
                            using (var g2 = Graphics.FromImage(b2))
                            {
                                IntPtr hdc = g2.GetHdc(); PrintWindow(rt.Handle, hdc, 0); g2.ReleaseHdc(hdc);
                                using (var g = Graphics.FromImage(bmp)) g.DrawImage(b2, c.PointToClient(rt.PointToScreen(Point.Empty)));
                            }
                        bmp.Save(Path.Combine(captura, p.Substring(5) + ".png"));
                    }
                }
                return;
            }
            tm.Stop();
            Close();
        };
        tm.Start();
    }
#endif

    // ── Cierre: antes de salir se espera a que el motor web guarde cookies y sesiones ──
    // (si el programa se cierra de golpe, las últimas sesiones iniciadas pueden no llegar al disco)
    bool cerrandoMotor, motorCerrado;

    async void CerrarConCuidado(FormClosingEventArgs e)
    {
        Historial.Guardar();
        if (motorCerrado || entorno == null) return;
        e.Cancel = true;
        if (cerrandoMotor) return;
        cerrandoMotor = true;
        Hide();
        // Primero se guardan las cookies de sesión (como mucho 3 segundos)
        try { await Task.WhenAny(GuardarSesion(), Task.Delay(3000)); } catch { }
        Action salir = () => { if (motorCerrado) return; motorCerrado = true; BeginInvoke((Action)Close); };
        entorno.BrowserProcessExited += (s, a) => salir();
        foreach (var f in Application.OpenForms.OfType<VentanaEmergente>().ToList()) f.Close();
        QuitarMotorOculto();
        foreach (var t in Pestanas)
            if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
        // Por si el motor tarda demasiado: como mucho 10 segundos
        var reserva = new Timer { Interval = 10000 };
        reserva.Tick += (s, a) => { reserva.Stop(); salir(); };
        reserva.Start();
    }

    // ── Barra de título propia: quitamos la de Windows pero conservamos bordes, sombra y "snap" ──
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AddClipboardFormatListener(Handle); // para guardar las imágenes que copies (Portapapeles)
        int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4);
        int oscuro = Tema.Oscuro ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref oscuro, 4);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0002 | 0x0001 | 0x0004);
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);

    protected override void WndProc(ref Message m)
    {
        // Ha cambiado el portapapeles: si fue copiando en el navegador (está delante) y es una imagen, se guarda
        if (m.Msg == 0x031D && Form.ActiveForm != null)
        {
            var espera = new Timer { Interval = 200 };
            espera.Tick += (s, e) => { espera.Stop(); espera.Dispose(); Portapapeles.Comprobar(); };
            espera.Start();
        }
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero) // WM_NCCALCSIZE
        {
            var r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
            int arriba = r.Top;
            base.WndProc(ref m);
            r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
            r.Top = arriba + (IsZoomed(Handle) ? GetSystemMetrics(33) + GetSystemMetrics(92) : 0);
            Marshal.StructureToPtr(r, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == 0x84) // WM_NCHITTEST
        {
            base.WndProc(ref m);
            if (m.Result.ToInt32() == 1)
            {
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int b = Tema.P(5);
                if (!Maximizada && p.Y < b)
                    m.Result = (IntPtr)(p.X < b * 3 ? 13 : p.X > ClientSize.Width - b * 3 ? 14 : 12);
                else if (p.Y < cab.AltoPestanas && cab.Zona(p) == null)
                    m.Result = (IntPtr)2; // arrastrar la ventana
            }
            return;
        }
        base.WndProc(ref m);
    }

    // ── Pestañas ──
    // ¿La imagen es casi toda oscura? (media de los píxeles que no son transparentes)
    static bool EsOscura(Bitmap b)
    {
        long suma = 0; int n = 0;
        for (int y = 0; y < b.Height; y += 2)
            for (int x = 0; x < b.Width; x += 2)
            {
                var c = b.GetPixel(x, y);
                if (c.A < 128) continue;
                suma += (c.R * 299 + c.G * 587 + c.B * 114) / 1000; n++;
            }
        return n > 0 && suma / n < 70;
    }

    // Carga una web en una pestaña concreta (sin cambiar a ella)
    async void AbrirEnPestana(Pestana t, string url)
    {
        if (t.Web == null && !await CrearWeb(t)) return;
        t.Web.CoreWebView2.Navigate(url);
    }

    public void NuevaPestana(string url)
    {
        if (Bloqueado) return;
        Pestanas.Add(new Pestana());
        Activar(Pestanas.Count - 1);
        if (url != null) Navegar(url);
    }

    public void Activar(int i)
    {
        if (i < 0 || i >= Pestanas.Count) return;
        OcultarPaneles();
        if (i != Activa && Activa >= 0 && Activa < Pestanas.Count)
        {
            var antes = Pestanas[Activa];
            antes.OcultaDesde = DateTime.Now;
            if (antes.Web != null)
            {
                antes.Web.Visible = false;
                if (antes.Web.CoreWebView2 != null)
                    antes.Web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            }
        }
        Activa = i;
        var t = Actual;
        t.OcultaDesde = DateTime.MaxValue;
        if (t.Web != null)
        {
            t.Web.Visible = true;
            t.Web.BringToFront();
            inicio.Visible = false;
            var w = t.Web.CoreWebView2;
            if (w != null)
            {
                if (t.Suspendida) { w.Resume(); t.Suspendida = false; }
                w.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
            }
            cab.Dir.Text = t.Url;
            t.Web.Focus();
        }
        else
        {
            inicio.Visible = true;
            inicio.BringToFront();
            inicio.Busca.Text = "";
            cab.Dir.Text = "";
            inicio.Busca.Focus();
        }
        Text = t.Titulo + " - " + Nombre;
        cab.Distribuir();
        if (Bloqueado && pin != null) { pin.Visible = true; pin.BringToFront(); pin.Enfocar(); }
    }

    // Cambia una pestaña de sitio sin perder cuál está activa
    public void MoverPestana(int de, int a)
    {
        if (de == a || de < 0 || a < 0 || de >= Pestanas.Count || a >= Pestanas.Count) return;
        var activa = Actual;
        var t = Pestanas[de];
        Pestanas.RemoveAt(de);
        Pestanas.Insert(a, t);
        Activa = Pestanas.IndexOf(activa);
        cab.Distribuir();
    }

    public void CerrarPestana(int i)
    {
        if (i < 0 || i >= Pestanas.Count) return;
        var t = Pestanas[i];
        if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
        Pestanas.RemoveAt(i);
        if (Pestanas.Count == 0) Pestanas.Add(new Pestana());
        int nueva = i < Activa ? Activa - 1 : Math.Min(Activa, Pestanas.Count - 1);
        Activa = -1;
        Activar(nueva);
    }

    // ── Motor web: solo se crea cuando hace falta ──
    public Task Preparar()
    {
        if (preparando == null) preparando = CrearEntorno();
        return preparando;
    }

    async Task CrearEntorno()
    {
        string flags = "--disable-sync --disable-background-networking " +
            "--disable-component-update --disable-default-apps --disable-breakpad " +
            "--renderer-process-limit=4 --disable-features=Translate,msEdgeShoppingAssistant,msWebOOUI" +
            // Sesiones atadas al equipo (Google): en este motor a veces no se renuevan al reabrir y cierran la sesión
            ",DeviceBoundSessions,EnableBoundSessionCredentials,EnableBoundSessionCredentialsSoftwareKeysForManualTesting";
        string puerto = Environment.GetEnvironmentVariable("NAV_PUERTO");
        if (!string.IsNullOrEmpty(puerto)) flags += " --remote-debugging-port=" + puerto;
        entorno = await CoreWebView2Environment.CreateAsync(null, datos,
            new CoreWebView2EnvironmentOptions(flags) { AreBrowserExtensionsEnabled = true });
    }

    // Arranca el motor de una vista con el perfil indicado (cada perfil tiene sus propias cookies y sesiones)
    public async Task Iniciar(WebView2 web, string perfil)
    {
        await Preparar();
        // ¡NO CAMBIAR! El perfil principal usa la carpeta de siempre ("Default"), donde están tus sesiones.
        // Cambiar cómo se nombra un perfil hace que una actualización "pierda" las cuentas.
        // (Ponerle nombre crearía otra carpeta vacía y parecería que se cerraron las sesiones.)
        if (perfil == Perfiles.Principal) await web.EnsureCoreWebView2Async(entorno);
        else
        {
            var o = entorno.CreateCoreWebView2ControllerOptions();
            o.ProfileName = perfil;
            await web.EnsureCoreWebView2Async(entorno, o);
        }
        try { await RecuperarSesion(web.CoreWebView2, perfil); } catch { }
    }

    // ── Cookies de sesión ──
    // Las cookies "de sesión" (sin fecha de caducidad) el motor las borra al cerrar, y muchas webs guardan ahí
    // la cuenta elegida. Al cerrar se guardan cifradas (solo tu usuario de Windows puede leerlas) y al abrir se devuelven.
    readonly HashSet<string> sesionRecuperada = new HashSet<string>();
    string ArchivoSesion(string perfil) { return Path.Combine(datos, "sesion_" + perfil + ".bin"); }
    static string B64(string x) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(x ?? "")); }
    static string DeB64(string x) { return Encoding.UTF8.GetString(Convert.FromBase64String(x)); }

    async Task GuardarSesion()
    {
        var t = Pestanas.FirstOrDefault(x => x.Web != null && x.Web.CoreWebView2 != null);
        if (t == null) return;
        var lista = await t.Web.CoreWebView2.CookieManager.GetCookiesAsync("");
        var sb = new StringBuilder();
        foreach (var c in lista)
            if (c.IsSession)
                sb.Append(B64(c.Name)).Append('\t').Append(B64(c.Value)).Append('\t').Append(c.Domain).Append('\t').Append(B64(c.Path)).Append('\t')
                  .Append(c.IsSecure ? "1" : "0").Append('\t').Append(c.IsHttpOnly ? "1" : "0").Append('\t').Append((int)c.SameSite).Append('\n');
        File.WriteAllBytes(ArchivoSesion(Config.Perfil), ProtectedData.Protect(Encoding.UTF8.GetBytes(sb.ToString()), null, DataProtectionScope.CurrentUser));
    }

    async Task RecuperarSesion(CoreWebView2 w, string perfil)
    {
        if (!sesionRecuperada.Add(perfil)) return;
        string f = ArchivoSesion(perfil);
        if (!File.Exists(f)) return;
        string txt = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), null, DataProtectionScope.CurrentUser));
        var hay = new HashSet<string>((await w.CookieManager.GetCookiesAsync("")).Select(c => c.Name + "|" + c.Domain + "|" + c.Path));
        foreach (var l in txt.Split('\n'))
        {
            var p = l.Split('\t');
            if (p.Length < 7) continue;
            try
            {
                string nombre = DeB64(p[0]), ruta = DeB64(p[3]);
                if (hay.Contains(nombre + "|" + p[2] + "|" + ruta)) continue;
                var c = w.CookieManager.CreateCookie(nombre, DeB64(p[1]), p[2], ruta);
                c.IsSecure = p[4] == "1";
                c.IsHttpOnly = p[5] == "1";
                c.SameSite = (CoreWebView2CookieSameSiteKind)int.Parse(p[6]);
                w.CookieManager.AddOrUpdateCookie(c);
            }
            catch { }
        }
    }

    public static string Resolver(string texto)
    {
        texto = texto.Trim();
        if (texto.StartsWith("http://") || texto.StartsWith("https://") || texto.StartsWith("about:") || texto.StartsWith("file:") || texto.StartsWith("chrome-extension:")) return texto;
        // localhost:5173, 127.0.0.1:3000…  → servidor local
        if (Regex.IsMatch(texto, @"^(localhost|127\.0\.0\.1|\[::1\])(:\d+)?(/.*)?$", RegexOptions.IgnoreCase)) return "http://" + texto;
        if (!texto.Contains(" ") && texto.Contains(".")) return "https://" + texto;
        return UrlBuscar(texto);
    }

    // Búsqueda con el buscador elegido en Configuración
    public static string UrlBuscar(string texto)
    {
        string q = Uri.EscapeDataString(texto.Trim());
        if (Config.Buscador == "google") return "https://www.google.com/search?q=" + q;
        if (Config.Buscador == "duck") return "https://duckduckgo.com/?q=" + q;
        return "https://www.youtube.com/results?search_query=" + q;
    }

    public static string NombreBuscador
    {
        get { return Config.Buscador == "google" ? "Google" : Config.Buscador == "duck" ? "DuckDuckGo" : "YouTube"; }
    }

    // Al seleccionar texto en una web sale un botoncito "Buscar en Google" debajo de la selección.
    // Va dentro de un "shadow DOM" cerrado para que la web no le cambie el aspecto.
    static string ScriptSeleccion()
    {
        return @"(function(){
  window.__navEtiqueta = " + Js("Buscar en " + NombreBuscador) + @";
  if (window.__navBuscar) return; window.__navBuscar = true;
  var host = null;
  function quitar(){ if (host) { host.remove(); host = null; } }
  document.addEventListener('mouseup', function(ev){
    if (host && ev.target === host) return;
    setTimeout(function(){
      var sel = window.getSelection(); var t = sel ? sel.toString().trim() : '';
      quitar();
      if (!t || t.length > 400 || sel.rangeCount === 0) return;
      var r = sel.getRangeAt(0).getBoundingClientRect();
      if (!r.width && !r.height) return;
      host = document.createElement('div');
      var x = Math.max(8, Math.min(window.innerWidth - 200, r.left + r.width / 2 - 80));
      var y = r.bottom + 8 > window.innerHeight - 44 ? r.top - 42 : r.bottom + 8;
      host.style.cssText = 'position:fixed;z-index:2147483647;left:' + x + 'px;top:' + Math.max(4, y) + 'px;';
      var sh = host.attachShadow({ mode: 'closed' });
      sh.innerHTML = '<style>button{font:13px ""Segoe UI"",sans-serif;background:#262626;color:#fff;border:1px solid #444;border-radius:18px;padding:7px 14px 7px 12px;' +
        'box-shadow:0 4px 14px rgba(0,0,0,.28);cursor:pointer;display:flex;align-items:center;gap:7px;white-space:nowrap}button:hover{background:#3a3a3a}' +
        'svg{width:14px;height:14px}</style><button><svg viewBox=""0 0 24 24"" fill=""none"" stroke=""#fff"" stroke-width=""2.4"" stroke-linecap=""round"">' +
        '<circle cx=""10.5"" cy=""10.5"" r=""6.5""/><path d=""M15.5 15.5L21 21""/></svg><span></span></button>';
      sh.querySelector('span').textContent = window.__navEtiqueta;
      var b = sh.querySelector('button');
      b.addEventListener('mousedown', function(e){ e.preventDefault(); e.stopPropagation(); });
      b.addEventListener('mouseup', function(e){ e.stopPropagation(); });
      b.addEventListener('click', function(e){
        e.stopPropagation();
        window.chrome.webview.postMessage(JSON.stringify({ buscar: t }));
        quitar();
      });
      document.documentElement.appendChild(host);
    }, 10);
  }, true);
  document.addEventListener('mousedown', function(ev){ if (host && ev.target !== host) quitar(); }, true);
  window.addEventListener('scroll', quitar, true);
  document.addEventListener('keydown', quitar, true);
})();";
    }

    public async void Navegar(string texto)
    {
        if (Bloqueado || texto.Trim().Length == 0) return;
        if (Config.Gemini && EsPregunta(texto)) { PreguntarGemini(texto); return; }
        string url = Resolver(texto);
        var t = Actual;
        if (t.Web == null && !await CrearWeb(t)) return;
        t.Web.CoreWebView2.Navigate(url);
        if (t == Actual) t.Web.Focus();
    }

    static bool EsDelPuerto(string url, int puerto)
    {
        return Regex.IsMatch(url ?? "", @"^https?://(localhost|127\.0\.0\.1|\[::1\]):" + puerto + @"(/|$)", RegexOptions.IgnoreCase);
    }

    // ── Gemini ──
    const string UrlGemini = "https://gemini.google.com/app";
    static readonly string[] PalabrasPregunta = {
        "qué", "que", "cómo", "como", "por", "porqué", "cuál", "cual", "cuáles", "cuales", "quién", "quien", "quiénes",
        "dónde", "donde", "cuándo", "cuando", "cuánto", "cuanto", "cuánta", "cuántos", "cuántas", "explica", "explícame",
        "explicame", "dime", "puedes", "podrías", "sabes", "es", "son", "hay", "debo", "deberia", "debería", "recomiendame", "recomiéndame",
        "what", "how", "why", "who", "where", "when", "which", "can", "is", "are", "should" };

    // ¿Parece una pregunta? (lleva ? o ¿, o empieza por una palabra de pregunta y tiene varias palabras)
    public static bool EsPregunta(string texto)
    {
        texto = texto.Trim();
        if (texto.StartsWith("http://") || texto.StartsWith("https://") || texto.StartsWith("file:") || texto.StartsWith("about:")) return false;
        if (!texto.Contains(" ") && (texto.Contains(".") || texto.StartsWith("localhost"))) return false; // es una dirección web
        if (texto.Contains("?") || texto.Contains("¿")) return true;
        var palabras = texto.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return palabras.Length >= 3 && PalabrasPregunta.Contains(palabras[0]);
    }

    // Pregunta a Gemini en la zona de Gemini del inicio (si la pestaña tiene una web abierta, en una pestaña nueva)
    public void PreguntarGemini(string texto)
    {
        if (Bloqueado) return;
        if (Actual.Web != null) NuevaPestana(null);
        inicio.AbrirGemini(texto);
    }

    static string Js(string s)
    {
        var sb = new System.Text.StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '\\' || c == '"') sb.Append('\\').Append(c);
            else if (c < 32 || c == '\u2028' || c == '\u2029' || c == '<') sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    // Busca la caja de Gemini, escribe la pregunta y pulsa enviar (lo reintenta mientras la página termina de montarse)
    static string ScriptGemini(string pregunta)
    {
        return @"(function(q){
  var n = 0;
  var iv = setInterval(function(){
    n++;
    var ed = document.querySelector('rich-textarea .ql-editor, div.ql-editor[contenteditable=""true""], [contenteditable=""true""][role=""textbox""], textarea');
    if (!ed) { if (n > 80) clearInterval(iv); return; }
    clearInterval(iv);
    ed.focus();
    if (ed.tagName === 'TEXTAREA') { ed.value = q; ed.dispatchEvent(new Event('input', {bubbles:true})); }
    else document.execCommand('insertText', false, q);
    var m = 0;
    var iv2 = setInterval(function(){
      m++;
      var b = document.querySelector('button.send-button, button[aria-label*=""Enviar""], button[aria-label*=""Send""], button[data-test-id=""send-button""]');
      if (b && !b.disabled && b.getAttribute('aria-disabled') !== 'true') { clearInterval(iv2); b.click(); }
      else if (m > 20) { clearInterval(iv2); ed.dispatchEvent(new KeyboardEvent('keydown', {key:'Enter', code:'Enter', keyCode:13, which:13, bubbles:true})); }
    }, 150);
  }, 250);
})(" + Js(pregunta) + ");";
    }

    // Crea el motor web de una pestaña. Devuelve false si la pestaña se cerró mientras arrancaba.
    async Task<bool> CrearWeb(Pestana t)
    {
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = FondoWeb(), Visible = t == Actual };
        t.Web = web;
        contenido.Controls.Add(web);
        if (t == Actual) { web.BringToFront(); inicio.Visible = false; }
        t.Cargando = true;
        cab.Invalidate();
        await Iniciar(web, Config.Perfil);
        if (t.Web != web) return false; // se cerró (o se cambió de perfil) mientras cargaba
        Configurar(t);
        return true;
    }

    string ultimaVentana;
    DateTime horaVentana;

    // Una web pide abrir una ventana nueva (enlace en pestaña nueva, ventana de "Iniciar sesión con Google"...)
    public async void VentanaNueva(CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        // Las que la web abre sola, sin que hayas pulsado nada, se bloquean (como hace Chrome)
        if (!e.IsUserInitiated || Bloqueado) return;
        // Algunas webs piden la misma ventana dos veces seguidas: solo se abre una
        if (e.Uri == ultimaVentana && (DateTime.Now - horaVentana).TotalSeconds < 2) return;
        ultimaVentana = e.Uri;
        horaVentana = DateTime.Now;
        var aplazar = e.GetDeferral();
        // Ventanitas con tamaño (como "Iniciar sesión con Google"): ventana pequeña aparte que se cierra sola al acabar
        if (e.WindowFeatures != null && (e.WindowFeatures.HasSize || e.WindowFeatures.HasPosition))
        {
            try
            {
                var f = new VentanaEmergente(this, e.WindowFeatures);
                f.Show(this);
                await Iniciar(f.Web, Config.Perfil);
                f.Configurar();
                e.NewWindow = f.Web.CoreWebView2;
            }
            catch { }
            finally { aplazar.Complete(); }
            return;
        }
        try
        {
            var t = new Pestana();
            Pestanas.Add(t);
            Activar(Pestanas.Count - 1);
            // La pestaña nueva queda unida a la web que la abrió: así funcionan los inicios de sesión
            if (await CrearWeb(t)) { e.NewWindow = t.Web.CoreWebView2; t.Web.Focus(); }
        }
        catch { }
        finally { aplazar.Complete(); }
    }

    void Configurar(Pestana t)
    {
        var w = t.Web.CoreWebView2;
        var a = w.Settings;
        a.IsStatusBarEnabled = false;
        // Contraseñas y correos: el motor los guarda cifrados en tu PC y los rellena solo
        a.IsPasswordAutosaveEnabled = Config.Contrasenas;
        a.IsGeneralAutofillEnabled = Config.Contrasenas;
        w.Profile.PreferredColorScheme = Tema.Oscuro ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;

        foreach (var patron in Bloqueados) w.AddWebResourceRequestedFilter(patron, CoreWebView2WebResourceContext.All);
        w.WebResourceRequested += (s, e) => { if (Config.Bloquear) e.Response = entorno.CreateWebResourceResponse(null, 204, "No Content", ""); };

        w.NewWindowRequested += (s, e) => VentanaNueva(e);
        // "Buscar en Google" al seleccionar texto: botoncito en la web y opción en el clic derecho
        w.DOMContentLoaded += (s, e) => { try { w.ExecuteScriptAsync(ScriptSeleccion()); } catch { } };
        w.WebMessageReceived += (s, e) =>
        {
            try
            {
                var d = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString());
                object q;
                if (d != null && d.TryGetValue("buscar", out q) && q is string && ((string)q).Trim().Length > 0) NuevaPestana(UrlBuscar((string)q));
            }
            catch { }
        };
        w.ContextMenuRequested += (s, e) =>
        {
            if (!e.ContextMenuTarget.HasSelection) return;
            string sel = e.ContextMenuTarget.SelectionText.Trim();
            if (sel.Length == 0) return;
            string corto = sel.Length > 24 ? sel.Substring(0, 24).TrimEnd() + "…" : sel;
            var item = entorno.CreateContextMenuItem("Buscar «" + corto.Replace("&", "&&") + "» en " + NombreBuscador, null, CoreWebView2ContextMenuItemKind.Command);
            item.CustomItemSelected += (s2, e2) => NuevaPestana(UrlBuscar(sel));
            e.MenuItems.Insert(0, item);
            e.MenuItems.Insert(1, entorno.CreateContextMenuItem("", null, CoreWebView2ContextMenuItemKind.Separator));
        };
        // Logo de la web (X, YouTube…) en la pestaña
        w.FaviconChanged += async (s, e) =>
        {
            try
            {
                using (var st = await w.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                {
                    Image img = null;
                    if (st != null && st.Length > 0) using (var tmp = Image.FromStream(st)) img = new Bitmap(tmp);
                    var antes = t.Icono;
                    t.IconoOscuro = img != null && EsOscura((Bitmap)img);
                    t.Icono = img; // null = se vuelve a ver el logo del navegador
                    if (antes != null) antes.Dispose();
                    cab.Invalidate();
                }
            }
            catch { }
        };
        // Una web que se cierra sola (window.close): se cierra su pestaña en vez de quedarse en blanco
        w.WindowCloseRequested += (s, e) => { int i = Pestanas.IndexOf(t); if (i >= 0) CerrarPestana(i); };
        w.SourceChanged += (s, e) =>
        {
            Historial.Visita(w.Source);
            if (t == Actual && !cab.Dir.Focused) cab.Dir.Text = w.Source;
            cab.Invalidate();
        };
        w.NavigationStarting += (s, e) => { t.Cargando = true; cab.Invalidate(); };
        w.NavigationCompleted += async (s, e) =>
        {
            t.Cargando = false;
            cab.Invalidate();
            if (t.Pregunta != null && w.Source.StartsWith("https://gemini.google.com/"))
            {
                string q = t.Pregunta;
                t.Pregunta = null;
                try { await w.ExecuteScriptAsync(ScriptGemini(q)); } catch { }
            }
        };
        w.HistoryChanged += (s, e) => cab.Invalidate();
        w.DocumentTitleChanged += (s, e) =>
        {
            t.Titulo = string.IsNullOrEmpty(w.DocumentTitle) ? w.Source : w.DocumentTitle;
            Historial.Titulo(w.Source, w.DocumentTitle);
            if (t == Actual) Text = t.Titulo + " - " + Nombre;
            cab.Invalidate();
        };
        w.FaviconChanged += async (s, e) =>
        {
            try
            {
                using (var st = await w.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                {
                    if (st == null || st.Length == 0) { t.Icono = null; }
                    else using (var img = Image.FromStream(st)) t.Icono = new Bitmap(img);
                }
            }
            catch { t.Icono = null; }
            cab.Invalidate();
        };
    }

    // Pestañas ocultas más de 5 minutos se congelan (casi 0 CPU). Las que suenan no se congelan.
    async void SuspenderOcultas()
    {
        if (!Config.Congelar) return;
        foreach (var t in Pestanas.ToList())
        {
            if (t == Actual || t.Web == null || t.Web.CoreWebView2 == null || t.Suspendida) continue;
            if ((DateTime.Now - t.OcultaDesde).TotalMinutes < 5 || t.Web.CoreWebView2.IsDocumentPlayingAudio) continue;
            try { t.Suspendida = await t.Web.CoreWebView2.TrySuspendAsync(); } catch { }
        }
    }

    // ── Modo oscuro ──
    bool LeerTema()
    {
        if (Config.Existe) return Config.Oscuro;
        // Primera vez: el mismo tema que Windows
        try
        {
            object v = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return v is int && (int)v == 0;
        }
        catch { return false; }
    }

    Color FondoWeb() { return Tema.Oscuro ? Tema.Inicio : Color.White; }

    public void CambiarTema(bool oscuro)
    {
        Tema.Aplicar(oscuro);
        Config.Oscuro = oscuro;
        Config.Guardar();
        int v = oscuro ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref v, 4);
        BackColor = Tema.Barra;
        contenido.BackColor = Tema.Inicio;
        cab.Recolorear();
        inicio.Recolorear();
        if (ajustes != null) ajustes.Recolorear();
        if (historial != null) historial.Recolorear();
        if (cuentas != null) cuentas.Recolorear();
        if (pin != null) pin.Recolorear();
        if (extensiones != null) extensiones.Recolorear();
        if (contrasenas != null) contrasenas.Recolorear();
        if (portapapeles != null) portapapeles.Recolorear();
        foreach (var t in Pestanas)
        {
            if (t.Web == null) continue;
            t.Web.DefaultBackgroundColor = FondoWeb();
            var w = t.Web.CoreWebView2;
            if (w == null) continue;
            w.Profile.PreferredColorScheme = oscuro ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
            // Webs como YouTube solo cambian de tema al recargar; las que están sonando no se tocan
            if (!w.IsDocumentPlayingAudio && !t.Suspendida) w.Reload();
        }
        Icon = Icon.FromHandle(new Bitmap(Tema.Logo, 32, 32).GetHicon());
    }

    // ── Configuración ──
    public void AplicarContrasenas()
    {
        foreach (var t in Pestanas)
            if (t.Web != null && t.Web.CoreWebView2 != null)
            {
                t.Web.CoreWebView2.Settings.IsPasswordAutosaveEnabled = Config.Contrasenas;
                t.Web.CoreWebView2.Settings.IsGeneralAutofillEnabled = Config.Contrasenas;
            }
    }

    void OcultarPaneles()
    {
        foreach (var c in new Control[] { ajustes, historial, cuentas, pin, extensiones, contrasenas, portapapeles }) if (c != null) c.Visible = false;
        if (contrasenas != null) contrasenas.Reiniciar(); // al salir, se vuelve a pedir el PIN
    }

    bool PanelAbierto
    {
        get { return new Control[] { ajustes, historial, cuentas, extensiones, contrasenas, portapapeles }.Any(c => c != null && c.Visible); }
    }

    public void AbrirHistorial()
    {
        OcultarPaneles();
        if (historial == null) { historial = new PanelHistorial(this); contenido.Controls.Add(historial); }
        historial.Reiniciar();
        historial.Visible = true;
        historial.BringToFront();
        historial.Enfocar();
    }

    // Contraseñas guardadas: pide el PIN del perfil con el que has entrado
    public void AbrirContrasenas()
    {
        OcultarPaneles();
        if (contrasenas == null) { contrasenas = new PanelContrasenas(this); contenido.Controls.Add(contrasenas); }
        contrasenas.Reiniciar();
        contrasenas.Visible = true;
        contrasenas.BringToFront();
        contrasenas.Focus();
        contrasenas.Enfocar();
    }

    public void PonerClaveGemini()
    {
        using (var d = new DialogoClave(url => AbrirUrl(url, true)))
            if (d.ShowDialog(this) == DialogResult.OK && d.Clave.Length > 0) ClaveApi.Guardar(d.Clave);
        if (ajustes != null) ajustes.Invalidate();
    }

    public void AbrirPortapapeles()
    {
        OcultarPaneles();
        if (portapapeles == null) { portapapeles = new PanelPortapapeles(this); contenido.Controls.Add(portapapeles); }
        portapapeles.Reiniciar();
        portapapeles.Visible = true;
        portapapeles.BringToFront();
        portapapeles.Focus();
    }

    public string CarpetaMotorPerfil(string id) { return id == Perfiles.Principal ? "Default" : "WV2Profile_" + id; }

    public void AbrirExtensiones()
    {
        string actual = Actual.Url;
        OcultarPaneles();
        if (extensiones == null) { extensiones = new PanelExtensiones(this); contenido.Controls.Add(extensiones); }
        extensiones.Visible = true;
        extensiones.BringToFront();
        extensiones.Focus();
        extensiones.Reiniciar(actual); // si estás en la página de una extensión de la tienda, ya viene puesta
    }

    // Perfil del motor web (para extensiones): el de cualquier pestaña abierta o uno oculto
    public async Task<CoreWebView2Profile> PerfilMotor()
    {
        var t = Pestanas.FirstOrDefault(x => x.Web != null && x.Web.CoreWebView2 != null);
        if (t != null) return t.Web.CoreWebView2.Profile;
        if (motorOculto == null)
        {
            motorOculto = new WebView2 { Visible = false };
            contenido.Controls.Add(motorOculto);
            await Iniciar(motorOculto, Config.Perfil);
        }
        return motorOculto.CoreWebView2.Profile;
    }

    void QuitarMotorOculto()
    {
        if (Gemini != null) Gemini.Cerrar();
        if (motorOculto == null) return;
        contenido.Controls.Remove(motorOculto);
        motorOculto.Dispose();
        motorOculto = null;
    }

    public void AbrirCuentas()
    {
        OcultarPaneles();
        if (cuentas == null) { cuentas = new PanelCuentas(this); contenido.Controls.Add(cuentas); }
        cuentas.Reiniciar();
        cuentas.Visible = true;
        cuentas.BringToFront();
        cuentas.Focus();
    }

    // Abre una dirección del historial o de cuentas: en la pestaña actual, o en una nueva
    public void AbrirUrl(string url, bool nueva)
    {
        CerrarAjustes();
        if (nueva && Actual.Web != null) NuevaPestana(url); else Navegar(url);
    }

    // ── PIN ──
    void MostrarPin(Action<PanelPin> preparar)
    {
        OcultarPaneles();
        if (pin == null) { pin = new PanelPin(this); contenido.Controls.Add(pin); }
        preparar(pin);
        pin.Visible = true;
        pin.BringToFront();
        pin.Enfocar();
    }

    // Cierra todas las pestañas y pide el PIN. Al acertarlo se entra en el perfil de ese PIN.
    public void Bloquear(string pista)
    {
        Historial.Guardar();
        QuitarMotorOculto();
        foreach (var t in Pestanas)
            if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
        Pestanas.Clear();
        Pestanas.Add(new Pestana());
        Bloqueado = true;
        cab.Dir.Enabled = false;
        Activa = -1;
        Activar(0);
        MostrarPin(p => p.MostrarAbrir(pista));
        cab.Invalidate();
    }

    public void Desbloquear(string id)
    {
        Bloqueado = false;
        cab.Dir.Enabled = true;
        if (pin != null) pin.Visible = false;
        if (id != Config.Perfil)
        {
            QuitarMotorOculto();
            Config.Perfil = id;
            Config.Guardar();
            Historial.Cargar(datos, id);
        }
        inicio.Invalidate();
        cab.Invalidate();
        inicio.Busca.Focus();
    }

    // "Usar" un perfil: si tiene PIN, hay que escribirlo
    public void UsarPerfil(string id)
    {
        var p = Perfiles.Lista.FirstOrDefault(x => x.Id == id);
        if (p == null) return;
        if (p.Pin != null) Bloquear(p.Nombre); else CambiarPerfil(id);
    }

    public void PonerPin() { MostrarPin(p => p.MostrarCrear(Config.Perfil, false)); }

    // Fin de crear un PIN. Si se guardó, se abre Cuentas para añadir la cuenta de Google.
    public void TerminarPin(bool guardado, bool bienvenida)
    {
        if (pin != null) pin.Visible = false;
        if (guardado || !bienvenida) AbrirCuentas();
        else inicio.Busca.Focus();
    }

    // PIN olvidado: por seguridad se cierran las sesiones (cookies, contraseñas, historial) de los perfiles con PIN
    public async void OlvidePin()
    {
        var conPin = Perfiles.Lista.Where(p => p.Pin != null).ToList();
        foreach (var p in conPin)
        {
            try { File.Delete(Historial.Archivo(datos, p.Id)); } catch { }
            try
            {
                if (entorno == null)
                {
                    string carpeta = CarpetaPerfil(p.Id);
                    if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
                }
                else
                {
                    var tmp = new WebView2 { Visible = false };
                    contenido.Controls.Add(tmp);
                    await Iniciar(tmp, p.Id);
                    await tmp.CoreWebView2.Profile.ClearBrowsingDataAsync();
                    contenido.Controls.Remove(tmp);
                    tmp.Dispose();
                }
            }
            catch { }
            p.Pin = null;
        }
        Perfiles.Guardar();
        Historial.Cargar(datos, Config.Perfil);
        Desbloquear(Config.Perfil);
        AbrirCuentas();
    }

    // ── Perfiles ──
    public void CambiarPerfil(string id)
    {
        if (id == Config.Perfil) return;
        Historial.Guardar();
        QuitarMotorOculto();
        foreach (var t in Pestanas)
            if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
        Pestanas.Clear();
        Pestanas.Add(new Pestana());
        Config.Perfil = id;
        Config.Guardar();
        Historial.Cargar(datos, id);
        Activa = -1;
        Activar(0);
        inicio.Invalidate();
        AbrirCuentas();
    }

    // Carpeta de datos del motor para un perfil (WebView2 nombra así las que no son la principal)
    string CarpetaPerfil(string id)
    {
        return Path.Combine(datos, "EBWebView", id == Perfiles.Principal ? "Default" : "WV2Profile_" + id);
    }

    public async void EliminarPerfil(string id)
    {
        if (id == Perfiles.Principal) return;
        if (Config.Perfil == id) CambiarPerfil(Perfiles.Principal);
        Perfiles.Lista.RemoveAll(p => p.Id == id);
        Perfiles.Guardar();
        try { File.Delete(Historial.Archivo(datos, id)); } catch { }
        if (cuentas != null) cuentas.Invalidate();
        // Borra también sus cookies y sesiones
        try
        {
            if (entorno == null)
            {
                string carpeta = CarpetaPerfil(id);
                if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
                return;
            }
            var tmp = new WebView2 { Visible = false };
            contenido.Controls.Add(tmp);
            await Iniciar(tmp, id);
            tmp.CoreWebView2.Profile.Delete();
            contenido.Controls.Remove(tmp);
            tmp.Dispose();
        }
        catch { }
    }

    public void AbrirAjustes()
    {
        OcultarPaneles();
        if (ajustes == null) { ajustes = new PanelAjustes(this); contenido.Controls.Add(ajustes); }
        ajustes.Reiniciar();
        ajustes.Visible = true;
        ajustes.BringToFront();
        ajustes.Focus();
    }

    public void CerrarAjustes()
    {
        if (!PanelAbierto) return;
        OcultarPaneles();
        if (Actual.Web != null) Actual.Web.Focus(); else inicio.Busca.Focus();
    }

    // Borra cookies, historial y caché (no toca favoritos ni ajustes)
    public async void BorrarDatos()
    {
        Historial.BorrarTodo();
        try { File.Delete(ArchivoSesion(Config.Perfil)); } catch { }
        try
        {
            var conWeb = Pestanas.FirstOrDefault(t => t.Web != null && t.Web.CoreWebView2 != null);
            if (conWeb != null) { await conWeb.Web.CoreWebView2.Profile.ClearBrowsingDataAsync(); return; }
            if (entorno == null)
            {
                // El motor no está en marcha: basta con borrar su carpeta
                string carpeta = CarpetaPerfil(Config.Perfil);
                if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
                return;
            }
            var tmp = new WebView2 { Visible = false };
            contenido.Controls.Add(tmp);
            await Iniciar(tmp, Config.Perfil);
            await tmp.CoreWebView2.Profile.ClearBrowsingDataAsync();
            contenido.Controls.Remove(tmp);
            tmp.Dispose();
        }
        catch { }
    }

    // ── Favoritos y menú ──
    public bool EsFavorito(string url) { return url.Length > 0 && favoritos.Any(f => f.EndsWith("\t" + url)); }

    public void AlternarFavorito()
    {
        string url = Actual.Url;
        if (url.Length == 0) return;
        if (EsFavorito(url)) favoritos.RemoveAll(f => f.EndsWith("\t" + url));
        else favoritos.Add(Actual.Titulo.Replace("\t", " ") + "\t" + url);
        try { Directory.CreateDirectory(datos); File.WriteAllLines(Path.Combine(datos, "favoritos.txt"), favoritos); } catch { }
        cab.Invalidate();
    }

    public void MostrarMenu(Control dueno, Point p)
    {
        var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new Ventana.ColoresMenu()), Font = Tema.Letra, ShowImageMargin = false, BackColor = Tema.Barra, ForeColor = Tema.Texto };
        m.Items.Add("Nueva pestaña          Ctrl+T", null, (s, e) => NuevaPestana(null));
        m.Items.Add("Cerrar pestaña         Ctrl+W", null, (s, e) => CerrarPestana(Activa));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem((Tema.Oscuro ? "✓  " : "     ") + "Modo oscuro   Ctrl+Shift+O", null, (s, e) => CambiarTema(!Tema.Oscuro)));
        m.Items.Add("     Historial               Ctrl+H", null, (s, e) => AbrirHistorial());
        m.Items.Add("     Cuentas y perfiles", null, (s, e) => AbrirCuentas());
        m.Items.Add("     Extensiones", null, (s, e) => AbrirExtensiones());
        m.Items.Add("     Portapapeles", null, (s, e) => AbrirPortapapeles());
        m.Items.Add("     Configuración", null, (s, e) => AbrirAjustes());
        if (Perfiles.HayPin) m.Items.Add("     Bloquear                Ctrl+Shift+L", null, (s, e) => Bloquear(null));
        if (favoritos.Count > 0)
        {
            m.Items.Add(new ToolStripSeparator());
            foreach (var f in favoritos)
            {
                var partes = f.Split('\t');
                if (partes.Length < 2) continue;
                string url = partes[1];
                string nombre = partes[0].Length > 45 ? partes[0].Substring(0, 45) + "…" : partes[0];
                m.Items.Add("★  " + nombre, null, (s, e) => Navegar(url));
            }
        }
        m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
        m.Show(dueno, p, ToolStripDropDownDirection.BelowLeft);
    }

    internal class ColoresMenu : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Tema.Direccion; } }
        public override Color MenuItemBorder { get { return Tema.Direccion; } }
        public override Color MenuBorder { get { return Tema.Linea; } }
        public override Color ToolStripDropDownBackground { get { return Tema.Barra; } }
        public override Color SeparatorDark { get { return Tema.Linea; } }
        public override Color SeparatorLight { get { return Tema.Barra; } }
    }

    // ── Atajos de teclado ──
    protected override bool ProcessCmdKey(ref Message msg, Keys k)
    {
        if (Bloqueado) return base.ProcessCmdKey(ref msg, k); // con la pantalla del PIN no hay atajos
        if (k == Keys.Escape && pin != null && pin.Visible) { pin.Cancelar(); return true; }
        var w = Actual.Web != null ? Actual.Web.CoreWebView2 : null;
        if (k == (Keys.Control | Keys.Shift | Keys.L) && Perfiles.HayPin) { Bloquear(null); return true; }
        if (k == Keys.Escape && PanelAbierto)
        {
            if (cuentas == null || !cuentas.Visible || !cuentas.Cancelar()) CerrarAjustes();
            return true;
        }
        if (k == (Keys.Control | Keys.H)) { AbrirHistorial(); return true; }
        if (k == (Keys.Control | Keys.T)) { NuevaPestana(null); return true; }
        if (k == (Keys.Control | Keys.W)) { CerrarPestana(Activa); return true; }
        if (k == (Keys.Control | Keys.Tab)) { Activar((Activa + 1) % Pestanas.Count); return true; }
        if (k == (Keys.Control | Keys.Shift | Keys.Tab)) { Activar((Activa + Pestanas.Count - 1) % Pestanas.Count); return true; }
        if (k == (Keys.Control | Keys.L) || k == Keys.F6) { cab.Dir.Focus(); cab.Dir.SelectAll(); return true; }
        if (k == (Keys.Control | Keys.D)) { AlternarFavorito(); return true; }
        if (k == (Keys.Control | Keys.Shift | Keys.O)) { CambiarTema(!Tema.Oscuro); return true; }
        if (w != null && k == (Keys.Alt | Keys.Left)) { if (w.CanGoBack) w.GoBack(); return true; }
        if (w != null && k == (Keys.Alt | Keys.Right)) { if (w.CanGoForward) w.GoForward(); return true; }
        if (w != null && k == Keys.F5) { w.Reload(); return true; }
        return base.ProcessCmdKey(ref msg, k);
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "--instalar") { Instalar(int.Parse(args[1]), args[2]); return; }
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Tema.S = g.DpiX / 96f;
        Tema.Cargar();
        Application.Run(new Ventana());
    }

    // Lo ejecuta la versión nueva (Navegador.nuevo.exe): espera a que se cierre la vieja, se copia encima y la abre
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    static void Instalar(int pid, string token)
    {
        try { System.Diagnostics.Process.GetProcessById(pid).WaitForExit(60000); } catch { }
        string yo = Application.ExecutablePath;
        string destino = Path.Combine(Path.GetDirectoryName(yo), Path.GetFileNameWithoutExtension(yo).Replace(".nuevo", "") + ".exe");
        for (int i = 0; i < 60; i++)
        {
            try { File.Copy(yo, destino, true); break; }
            catch { System.Threading.Thread.Sleep(500); }
        }
        AllowSetForegroundWindow(-1);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(destino, "--restaurar " + token) { UseShellExecute = false });
    }
}

// ───────────────────────── Ventanita emergente (inicios de sesión y similares) ─────────────────────────
class VentanaEmergente : Form
{
    public readonly WebView2 Web;
    readonly Ventana principal;

    public VentanaEmergente(Ventana v, CoreWebView2WindowFeatures f)
    {
        principal = v;
        Text = "Cargando…";
        Icon = v.Icon;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        int w = f.HasSize ? (int)f.Width : 500, h = f.HasSize ? (int)f.Height : 600;
        w = Math.Max(Tema.P(320), Math.Min(Tema.P(1000), Tema.P(w)));
        h = Math.Max(Tema.P(320), Math.Min(Tema.P(800), Tema.P(h)));
        ClientSize = new Size(w, h);
        // Centrada sobre la ventana del navegador
        StartPosition = FormStartPosition.Manual;
        var b = v.Bounds;
        Location = new Point(b.X + (b.Width - Width) / 2, b.Y + (b.Height - Height) / 2);
        Web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Tema.Oscuro ? Tema.Inicio : Color.White };
        Controls.Add(Web);
    }

    public void Configurar()
    {
        var w = Web.CoreWebView2;
        w.Settings.IsStatusBarEnabled = false;
        w.Settings.IsPasswordAutosaveEnabled = Config.Contrasenas;
        w.Settings.IsGeneralAutofillEnabled = Config.Contrasenas;
        w.Profile.PreferredColorScheme = Tema.Oscuro ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
        w.DocumentTitleChanged += (s, e) => Text = w.DocumentTitle;
        w.WindowCloseRequested += (s, e) => Close();       // la web avisa de que ha terminado
        w.NewWindowRequested += (s, e) => principal.VentanaNueva(e);
        Web.Focus();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int oscuro = Tema.Oscuro ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref oscuro, 4);
    }

#if PRUEBA
    protected override bool ShowWithoutActivation { get { return Environment.GetEnvironmentVariable("NAV_CAPTURA") != null; } }
#endif

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
}
