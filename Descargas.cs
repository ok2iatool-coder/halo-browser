using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// ───────────────────────── Descargas: botón en la barra, progreso y panel propio (sin el de Edge) ─────────────────────────
class Descarga
{
    public CoreWebView2DownloadOperation Op;
    public string Ruta, Nombre;
    public long Total, Recibido;
    public string Estado = "bajando";      // bajando · pausa · hecha · fallida · cancelada
    public double Velocidad;               // bytes por segundo (suavizada)
    public long bytesAntes; public DateTime tAntes = DateTime.Now;

    static readonly string[] Apps = { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".appinstaller" };
    public bool EsApp { get { return Apps.Contains(Path.GetExtension(Nombre ?? "").ToLowerInvariant()); } }
    public bool Activa { get { return Estado == "bajando" || Estado == "pausa"; } }
}

static class Descargas
{
    public static readonly List<Descarga> Lista = new List<Descarga>();
    public static event Action<bool> Cambio;   // true = ha cambiado el estado (no solo el progreso)
    public static bool SinVer;                 // hay alguna terminada que aún no has mirado (punto azul)
    static DateTime ultimoAviso;

    public static readonly Color Azul = Color.FromArgb(41, 121, 255);

    public static bool Hay { get { return Lista.Count > 0; } }

    // Progreso de todas las que se están bajando (0..1), o -1 si no se sabe el tamaño
    public static float Progreso
    {
        get
        {
            var act = Lista.Where(d => d.Estado == "bajando").ToList();
            if (act.Count == 0) return 0;
            if (act.Any(d => d.Total <= 0)) return -1;
            return (float)act.Sum(d => (double)d.Recibido) / (float)act.Sum(d => (double)d.Total);
        }
    }
    public static bool Bajando { get { return Lista.Any(d => d.Estado == "bajando"); } }

    public static void Empezar(CoreWebView2DownloadStartingEventArgs e)
    {
        e.Handled = true;                              // sin el panel de Edge: usamos el nuestro
        var op = e.DownloadOperation;
        var d = new Descarga { Op = op, Ruta = e.ResultFilePath, Nombre = Path.GetFileName(e.ResultFilePath) };
        if (op.TotalBytesToReceive.HasValue) d.Total = (long)op.TotalBytesToReceive.Value;
        Lista.Insert(0, d);
        if (Lista.Count > 30) Lista.RemoveRange(30, Lista.Count - 30);

        op.BytesReceivedChanged += (s, x) =>
        {
            d.Recibido = op.BytesReceived;
            if (op.TotalBytesToReceive.HasValue) d.Total = (long)op.TotalBytesToReceive.Value;
            var ahora = DateTime.Now;
            double seg = (ahora - d.tAntes).TotalSeconds;
            if (seg >= 0.5)
            {
                double v = (d.Recibido - d.bytesAntes) / seg;
                d.Velocidad = d.Velocidad <= 0 ? v : d.Velocidad * 0.6 + v * 0.4;
                d.bytesAntes = d.Recibido; d.tAntes = ahora;
            }
            // El progreso llega muchas veces por segundo: repintamos como mucho 8 veces
            if ((ahora - ultimoAviso).TotalMilliseconds > 120) { ultimoAviso = ahora; Avisar(false); }
        };
        op.StateChanged += (s, x) =>
        {
            if (op.State == CoreWebView2DownloadState.Completed)
            {
                d.Estado = "hecha"; d.Recibido = d.Total = Math.Max(d.Total, op.BytesReceived);
                d.Ruta = op.ResultFilePath; d.Nombre = Path.GetFileName(d.Ruta);
                SinVer = true;
            }
            else if (op.State == CoreWebView2DownloadState.Interrupted)
                d.Estado = op.InterruptReason == CoreWebView2DownloadInterruptReason.UserCanceled ? "cancelada" : "fallida";
            else d.Estado = "bajando";
            Avisar(true);
        };
        Avisar(true);
    }

    // Al abrir el panel por primera vez: lo último de tu carpeta de Descargas, para que nunca salga vacío
    static bool cargadas;
    public static void CargarRecientes()
    {
        if (cargadas) return;
        cargadas = true;
        foreach (var f in Adjuntar.Descargas("", 6))
        {
            if (Lista.Any(d => string.Equals(d.Ruta, f, StringComparison.OrdinalIgnoreCase))) continue;
            long tam = 0; try { tam = new FileInfo(f).Length; } catch { }
            Lista.Add(new Descarga { Ruta = f, Nombre = Path.GetFileName(f), Estado = "hecha", Total = tam, Recibido = tam });
        }
    }

    static void Avisar(bool estado) { var c = Cambio; if (c != null) c(estado); }

    public static void Abrir(Descarga d)
    {
        if (d.Estado != "hecha" || !File.Exists(d.Ruta)) return;
        try { Process.Start(new ProcessStartInfo(d.Ruta) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(d.Ruta) }); } catch { }
    }

    public static void MostrarEnCarpeta(Descarga d)
    {
        try
        {
            if (File.Exists(d.Ruta)) Process.Start("explorer.exe", "/select,\"" + d.Ruta + "\"");
            else AbrirCarpeta();
        }
        catch { }
    }

    public static void AbrirCarpeta() { try { Process.Start("explorer.exe", "\"" + Adjuntar.CarpetaDescargas() + "\""); } catch { } }

    public static void Cancelar(Descarga d) { try { if (d.Activa) d.Op.Cancel(); } catch { } }

    public static void Quitar(Descarga d) { Lista.Remove(d); Avisar(true); }

    public static string Tam(long b)
    {
        if (b < 1024) return b + " B";
        if (b < 1024 * 1024) return (b / 1024.0).ToString("0") + " KB";
        if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString(b < 10 * 1048576 ? "0.0" : "0") + " MB";
        return (b / 1073741824.0).ToString("0.0") + " GB";
    }

    public static string Linea(Descarga d)
    {
        switch (d.Estado)
        {
            case "hecha": return d.EsApp ? "Lista · pulsa para instalar" : Tam(d.Total) + " · pulsa para abrir";
            case "fallida": return "No se pudo descargar";
            case "cancelada": return "Cancelada";
            case "pausa": return "En pausa · " + Tam(d.Recibido) + (d.Total > 0 ? " de " + Tam(d.Total) : "");
        }
        string s = d.Total > 0 ? Tam(d.Recibido) + " de " + Tam(d.Total) : Tam(d.Recibido);
        if (d.Velocidad > 1024)
        {
            s += " · " + Tam((long)d.Velocidad) + "/s";
            if (d.Total > 0)
            {
                double falta = (d.Total - d.Recibido) / d.Velocidad;
                s += " · " + (falta < 60 ? Math.Max(1, (int)falta) + " s" : (int)(falta / 60) + " min");
            }
        }
        return s;
    }

    // ── Iconos de archivo (el de la propia app si es un .exe ya descargado) ──
    static readonly Dictionary<string, Bitmap> iconos = new Dictionary<string, Bitmap>();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint dwAttributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public static Bitmap Icono(Descarga d)
    {
        string ext = Path.GetExtension(d.Nombre ?? "").ToLowerInvariant();
        bool propio = d.Estado == "hecha" && ext == ".exe" && File.Exists(d.Ruta);
        string clave = propio ? d.Ruta : ext;
        Bitmap b;
        if (iconos.TryGetValue(clave, out b)) return b;
        try
        {
            if (propio)
                using (var ic = Icon.ExtractAssociatedIcon(d.Ruta)) b = ic.ToBitmap();
            else
            {
                var info = new SHFILEINFO();
                // SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES: por extensión, aunque el archivo aún no exista
                SHGetFileInfo("x" + (ext.Length > 0 ? ext : ".bin"), 0x80, ref info, (uint)Marshal.SizeOf(info), 0x100 | 0x0 | 0x10);
                if (info.hIcon != IntPtr.Zero)
                {
                    using (var ic = Icon.FromHandle(info.hIcon)) b = ic.ToBitmap();
                    DestroyIcon(info.hIcon);
                }
            }
        }
        catch { b = null; }
        iconos[clave] = b;
        return b;
    }
}

// Panel que cuelga del botón de descargas
class PanelDescargas : Form
{
    readonly Ventana v;
    readonly List<Tuple<Rectangle, string, Descarga>> zonas = new List<Tuple<Rectangle, string, Descarga>>();
    string encima;
    bool activado;            // se abrió con un clic (se cierra al pulsar fuera); si no, se cierra solo
    readonly Timer cerrarSolo = new Timer { Interval = 5000 };
    const int Max = 6;

    int M { get { return Tema.P(10); } }
    int Fila { get { return Tema.P(58); } }
    int Cab { get { return Tema.P(44); } }

    public PanelDescargas(Ventana ventana)
    {
        v = ventana;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Tema.Caja;
        Font = Tema.Letra;
        Descargas.CargarRecientes();
        Ajustar();
        Descargas.Cambio += AlCambiar;
        cerrarSolo.Tick += (s, e) =>
        {
            if (activado || Bounds.Contains(Cursor.Position) || Descargas.Lista.Any(d => d.EsApp && d.Activa)) return;
            Close();
        };
    }

    protected override bool ShowWithoutActivation { get { return true; } }   // aparecer no te quita el foco de la web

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

    // Abierto con un clic: se queda hasta que pulses fuera. Abierto por una descarga nueva: se cierra solo.
    public void Mostrar(Point arribaDerecha, bool conClic)
    {
        activado = activado || conClic;
        Ajustar();
        var area = Screen.FromPoint(arribaDerecha).WorkingArea;
        Location = new Point(Math.Max(area.X, Math.Min(arribaDerecha.X - Width, area.Right - Width)), arribaDerecha.Y);
        if (!Visible) Show(v);
        if (conClic) Activate();
        cerrarSolo.Stop();
        if (!activado) cerrarSolo.Start();
        Descargas.SinVer = false;
        Invalidate();
    }

    void Ajustar()
    {
        int n = Math.Max(1, Math.Min(Max, Descargas.Lista.Count));
        Size = new Size(Tema.P(380), Cab + n * Fila + M);
    }

    void AlCambiar(bool estado)
    {
        if (IsDisposed) return;
        if (estado) { Ajustar(); Descargas.SinVer = false; }
        Invalidate();
    }

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); activado = true; cerrarSolo.Stop(); }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (activado) Close(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
    protected override void OnFormClosed(FormClosedEventArgs e) { Descargas.Cambio -= AlCambiar; cerrarSolo.Dispose(); base.OnFormClosed(e); }

    string ZonaEn(Point p, out Descarga d)
    {
        d = null;
        foreach (var z in zonas.Where(x => x.Item2 != "fila")) if (z.Item1.Contains(p)) { d = z.Item3; return z.Item2; }
        foreach (var z in zonas) if (z.Item1.Contains(p)) { d = z.Item3; return z.Item2; }
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Descarga d;
        string z = ZonaEn(e.Location, out d);
        string id = z == null ? null : z + ":" + (d != null ? Descargas.Lista.IndexOf(d) : -1);
        if (id != encima) { encima = id; Invalidate(); }
        Cursor = z != null && (z != "fila" || (d != null && d.Estado == "hecha")) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { if (encima != null) { encima = null; Invalidate(); } }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        Descarga d;
        string z = ZonaEn(e.Location, out d);
        if (z == "carpeta") { Descargas.AbrirCarpeta(); Close(); }
        else if (z == "mostrar" && d != null) { Descargas.MostrarEnCarpeta(d); Close(); }
        else if (z == "cancelar" && d != null) Descargas.Cancelar(d);
        else if (z == "quitar" && d != null) Descargas.Quitar(d);
        else if (z == "fila" && d != null && d.Estado == "hecha") { Descargas.Abrir(d); Close(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        zonas.Clear();
        using (var p = new Pen(Tema.BordeCaja)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

        // Cabecera: "Descargas" y el botón de la carpeta
        TextRenderer.DrawText(g, "Descargas", Tema.LetraTitulo, new Rectangle(Tema.P(16), 0, Width, Cab), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        var rc = new Rectangle(Width - Tema.P(12) - Tema.P(34), (Cab - Tema.P(34)) / 2 + Tema.P(2), Tema.P(34), Tema.P(34));
        if (encima != null && encima.StartsWith("carpeta:")) Tema.Circulo(g, rc, rc.Width, Tema.Hover);
        Tema.Glifo(g, "", Tema.Iconos, rc, Tema.Icono);
        zonas.Add(Tuple.Create(rc, "carpeta", (Descarga)null));

        if (Descargas.Lista.Count == 0)
        {
            TextRenderer.DrawText(g, "Aún no has descargado nada", Tema.Letra, new Rectangle(0, Cab, Width, Fila), Tema.Suave,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int y = Cab;
        for (int i = 0; i < Descargas.Lista.Count && i < Max; i++, y += Fila)
        {
            var d = Descargas.Lista[i];
            var r = new Rectangle(M, y, Width - M * 2, Fila - Tema.P(4));
            zonas.Add(Tuple.Create(r, "fila", d));
            if (encima == "fila:" + i && d.Estado == "hecha")
                using (var path = Tema.Redondo(r, Tema.P(10), false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);

            // Icono del archivo (el de la app si es un instalador ya descargado)
            int ic = Tema.P(32);
            var ri = new Rectangle(r.X + Tema.P(8), r.Y + (r.Height - ic) / 2, ic, ic);
            var img = Descargas.Icono(d);
            if (img != null) g.DrawImage(img, ri);
            else Tema.Glifo(g, "", Tema.Iconos, ri, Tema.Icono);
            if (d.Estado == "fallida" || d.Estado == "cancelada")
                using (var b = new SolidBrush(Color.FromArgb(150, Tema.Caja))) g.FillRectangle(b, ri);

            // Botón de la derecha: cancelar mientras baja; carpeta cuando ha terminado; quitar si falló
            var rb = new Rectangle(r.Right - Tema.P(6) - Tema.P(32), r.Y + (r.Height - Tema.P(32)) / 2, Tema.P(32), Tema.P(32));
            string accion = d.Activa ? "cancelar" : d.Estado == "hecha" ? "mostrar" : "quitar";
            string glifo = accion == "cancelar" ? "" : accion == "mostrar" ? "" : "";
            if (encima == accion + ":" + i) Tema.Circulo(g, rb, rb.Width, Tema.Hover);
            Tema.Glifo(g, glifo, Tema.IconosPeq, rb, Tema.Icono);
            zonas.Add(Tuple.Create(rb, accion, d));

            int xt = ri.Right + Tema.P(12), wt = rb.X - Tema.P(8) - xt;
            bool barra = d.Activa;
            int yNombre = r.Y + Tema.P(barra ? 6 : 10);
            TextRenderer.DrawText(g, d.Nombre, Tema.Letra, new Rectangle(xt, yNombre, wt, Tema.P(20)),
                d.Estado == "fallida" || d.Estado == "cancelada" ? Tema.Suave : Tema.Texto,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (barra)
            {
                // Barra de progreso fina
                var rp = new RectangleF(xt, yNombre + Tema.P(23), wt, Tema.P(4));
                using (var path = Tema.Redondo(rp, rp.Height / 2, false)) using (var b = new SolidBrush(Tema.BordeCaja)) g.FillPath(b, path);
                float k = d.Total > 0 ? Math.Min(1f, (float)d.Recibido / d.Total) : 0.15f;
                if (k > 0.005f)
                    using (var path = Tema.Redondo(new RectangleF(rp.X, rp.Y, Math.Max(rp.Height, rp.Width * k), rp.Height), rp.Height / 2, false))
                    using (var b = new SolidBrush(Descargas.Azul)) g.FillPath(b, path);
            }
            var ry = barra ? new Rectangle(xt, yNombre + Tema.P(30), wt, Tema.P(18)) : new Rectangle(xt, yNombre + Tema.P(21), wt, Tema.P(18));
            TextRenderer.DrawText(g, Descargas.Linea(d), Tema.LetraPeq, ry,
                d.Estado == "fallida" ? Tema.Rojo : d.Estado == "hecha" && d.EsApp ? Descargas.Azul : Tema.Suave,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
