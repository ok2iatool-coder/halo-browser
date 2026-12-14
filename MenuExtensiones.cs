using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

// ───────────────────────── Puzle de extensiones de la barra (como en Chrome) ─────────────────────────
// Lista tus extensiones; al pulsar una, su ventanita se abre colgando del botón.
class MenuExtensiones : Form
{
    readonly Ventana v;
    List<Extension> lista;
    string estado = "Cargando…";
    string encima;
    readonly List<Tuple<Rectangle, string>> zonas = new List<Tuple<Rectangle, string>>();
    Point ancla;

    int Fila { get { return Tema.P(44); } }
    int Cab { get { return Tema.P(46); } }
    int Ancho { get { return Tema.P(320); } }
    static Color Acento { get { return Tema.Oscuro ? Color.FromArgb(138, 180, 248) : Color.FromArgb(11, 87, 208); } }

    public MenuExtensiones(Ventana ventana)
    {
        v = ventana;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Tema.Caja;
        Deactivate += (s, e) => Close();
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.ExStyle |= 0x80; return cp; } // sombra · sin Alt-Tab
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4); } catch { }
    }

    // Filas que se pintan: las extensiones (o un aviso) y, abajo, las dos acciones
    int Filas { get { return (lista != null && lista.Count > 0 ? lista.Count : 1) + 2; } }

    public async void Mostrar(Point arribaDerecha)
    {
        ancla = arribaDerecha;
        Colocar();
        Show(v);
        Activate();
        try { lista = await Extensiones.Listar(await v.PerfilMotor(), v.Datos); estado = null; }
        catch (Exception ex) { estado = "No se pudieron leer: " + ex.Message; }
        if (IsDisposed) return;
        Colocar();
        Invalidate();
    }

    void Colocar()
    {
        var tam = new Size(Ancho, Cab + Fila * Filas + Tema.P(14));
        var area = Screen.FromPoint(ancla).WorkingArea;
        Bounds = new Rectangle(Math.Max(area.X, Math.Min(ancla.X - tam.Width, area.Right - tam.Width)), ancla.Y, tam.Width, tam.Height);
    }

    string Zona(Point p) { foreach (var z in zonas) if (z.Item1.Contains(p)) return z.Item2; return null; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z != encima) { encima = z; Invalidate(); }
        Cursor = z != null ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { encima = null; Invalidate(); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z == null || e.Button != MouseButtons.Left) return;
        var punto = ancla;
        Close();
        if (z == "gestionar") v.AbrirExtensiones();
        else if (z == "tienda") v.AbrirUrl("https://chromewebstore.google.com/category/extensions", true);
        else if (z.StartsWith("ext:"))
        {
            var x = lista.FirstOrDefault(i => i.Id == z.Substring(4));
            if (x == null) return;
            if (x.Pagina != null && x.Activa) new VentanaExtension(v, x).Mostrar(punto);
            else v.AbrirExtensiones(); // sin ventana propia (o apagada): se gestiona en el panel
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        zonas.Clear();
        int m = Tema.P(8), x = m, w = Width - m * 2;
        using (var b = new SolidBrush(Tema.Caja)) g.FillRectangle(b, ClientRectangle);
        using (var f = new Font(Tema.Letra, FontStyle.Bold))
            TextRenderer.DrawText(g, "Extensiones", f, new Rectangle(Tema.P(18), 0, w, Cab), Tema.Texto, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        int y = Cab;

        if (lista == null || lista.Count == 0)
        {
            TextRenderer.DrawText(g, estado ?? "Aún no tienes extensiones", Tema.LetraPeq, new Rectangle(Tema.P(18), y, w - Tema.P(20), Fila), Tema.Suave,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            y += Fila;
        }
        else
            foreach (var ext in lista)
            {
                var r = new Rectangle(x, y, w, Fila);
                string id = "ext:" + ext.Id;
                if (encima == id) using (var path = Tema.Redondo(r, Tema.P(10), false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
                var ri = new Rectangle(r.X + Tema.P(10), r.Y + (Fila - Tema.P(26)) / 2, Tema.P(26), Tema.P(26));
                if (ext.Icono != null) g.DrawImage(ext.Icono, ri);
                else Tema.Glifo(g, "", Tema.Iconos, ri, Tema.Icono);
                bool usable = ext.Pagina != null && ext.Activa;
                TextRenderer.DrawText(g, ext.Nombre, Tema.Letra, new Rectangle(ri.Right + Tema.P(12), r.Y, r.Width - Tema.P(60), Fila),
                    usable ? Tema.Texto : Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (!ext.Activa)
                    TextRenderer.DrawText(g, "Apagada", Tema.LetraPeq, new Rectangle(r.Right - Tema.P(70), r.Y, Tema.P(60), Fila), Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                zonas.Add(Tuple.Create(r, id));
                y += Fila;
            }

        // Separador y acciones
        using (var p = new Pen(Tema.Linea)) g.DrawLine(p, Tema.P(16), y + Tema.P(4), Width - Tema.P(16), y + Tema.P(4));
        y += Tema.P(8);
        Accion(g, new Rectangle(x, y, w, Fila - Tema.P(4)), "gestionar", "", "Gestionar extensiones"); y += Fila - Tema.P(4);
        Accion(g, new Rectangle(x, y, w, Fila - Tema.P(4)), "tienda", "", "Añadir desde la Chrome Web Store");
    }

    void Accion(Graphics g, Rectangle r, string zona, string glifo, string texto)
    {
        if (encima == zona) using (var path = Tema.Redondo(r, Tema.P(10), false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
        Tema.Glifo(g, glifo, Tema.Iconos, new Rectangle(r.X + Tema.P(10), r.Y, Tema.P(26), r.Height), Acento);
        TextRenderer.DrawText(g, texto, Tema.Letra, new Rectangle(r.X + Tema.P(48), r.Y, r.Width - Tema.P(56), r.Height), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        zonas.Add(Tuple.Create(r, zona));
    }
}

// Ventanita de una extensión (su "popup"), colgando del puzle; se cierra al pulsar fuera, como en Chrome
class VentanaExtension : Form
{
    readonly Ventana v;
    readonly Extension ext;
    readonly WebView2 web;
    Point ancla;

    public VentanaExtension(Ventana ventana, Extension e)
    {
        v = ventana; ext = e;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        BackColor = Tema.Caja;
        web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Tema.Caja };
        Controls.Add(web);
        Deactivate += (s, x) => { if (!ContainsFocus) Close(); };
        KeyDown += (s, x) => { if (x.KeyCode == Keys.Escape) Close(); };
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.ExStyle |= 0x80; return cp; }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4); } catch { }
    }

    public async void Mostrar(Point arribaDerecha)
    {
        ancla = arribaDerecha;
        Tamano(Tema.P(360), Tema.P(480));
        Show(v);
        Activate();
        try
        {
            await v.Iniciar(web, Config.Perfil);
            var w = web.CoreWebView2;
            w.Settings.AreDefaultContextMenusEnabled = true;
            w.WindowCloseRequested += (s, e) => Close();               // window.close() de la extensión
            w.NewWindowRequested += (s, e) => { e.Handled = true; v.AbrirUrl(e.Uri, true); Close(); }; // sus enlaces: en una pestaña
            w.NavigationCompleted += async (s, e) =>
            {
                // Como Chrome: la ventanita toma el tamaño de lo que muestra la extensión (con límites)
                try
                {
                    await Task.Delay(150);
                    string r = await w.ExecuteScriptAsync("(function(){var d=document.documentElement,b=document.body;return [Math.max(d.scrollWidth,b?b.scrollWidth:0),Math.max(d.scrollHeight,b?b.scrollHeight:0)].join(',');})()");
                    var p = r.Trim('"').Split(',');
                    int ancho, alto;
                    if (p.Length == 2 && int.TryParse(p[0], out ancho) && int.TryParse(p[1], out alto) && ancho > 0 && alto > 0)
                        Tamano(Math.Max(Tema.P(220), Math.Min(Tema.P(800), Tema.P(ancho))), Math.Max(Tema.P(120), Math.Min(Tema.P(600), Tema.P(alto))));
                }
                catch { }
                web.Focus();
            };
            w.Navigate("chrome-extension://" + ext.Id + "/" + ext.Pagina.TrimStart('/'));
        }
        catch { Close(); v.AbrirExtensiones(); }
    }

    void Tamano(int ancho, int alto)
    {
        var area = Screen.FromPoint(ancla).WorkingArea;
        alto = Math.Min(alto, area.Bottom - ancla.Y - Tema.P(10));
        Bounds = new Rectangle(Math.Max(area.X, Math.Min(ancla.X - ancho, area.Right - ancho)), ancla.Y, ancho, alto);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        try { web.Dispose(); } catch { }
    }
}
