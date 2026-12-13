using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// ───────────────────────── Perfiles (cada uno con sus cuentas, cookies e historial) ─────────────────────────
class Perfil { public string Id, Nombre, Pin; public int Color; } // Pin = "sal:huella" (nunca el PIN en claro)

static class Perfiles
{
    public static readonly List<Perfil> Lista = new List<Perfil>();
    static string archivo;
    public const string Principal = "Default"; // el perfil que WebView2 usa por defecto: conserva las sesiones de antes

    static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
    public static readonly Color[] Colores = { C(0x6B6B6B), C(0x8C8C8C), C(0x4D4D4D), C(0x9E9E9E), C(0x5C5C5C), C(0x7A7A7A) };

    public static void Leer(string carpeta)
    {
        archivo = Path.Combine(carpeta, "perfiles.txt");
        Lista.Clear();
        try
        {
            foreach (var l in File.ReadAllLines(archivo))
            {
                var p = l.Split('\t');
                if (p.Length < 3 || p[0].Length == 0 || Lista.Any(x => x.Id == p[0])) continue;
                int c; int.TryParse(p[2], out c);
                Lista.Add(new Perfil { Id = p[0], Nombre = p[1], Color = c, Pin = p.Length > 3 && p[3].Contains(":") ? p[3] : null });
            }
        }
        catch { }
        if (!Lista.Any(p => p.Id == Principal)) Lista.Insert(0, new Perfil { Id = Principal, Nombre = "Principal", Color = 0 });
        if (!Lista.Any(p => p.Id == Config.Perfil)) Config.Perfil = Principal;
    }

    public static void Guardar()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            File.WriteAllLines(archivo, Lista.Select(p => p.Id + "\t" + p.Nombre.Replace("\t", " ") + "\t" + p.Color + "\t" + (p.Pin ?? "")));
        }
        catch { }
    }

    public static Perfil Activo { get { return Lista.FirstOrDefault(p => p.Id == Config.Perfil) ?? Lista[0]; } }

    public static Perfil Crear(string nombre)
    {
        var p = new Perfil { Id = "p" + DateTime.Now.Ticks.ToString("x"), Nombre = nombre, Color = Lista.Count % Colores.Length };
        Lista.Add(p);
        Guardar();
        return p;
    }

    public static bool HayPin { get { return Lista.Any(p => p.Pin != null); } }

    // El PIN se guarda como huella con sal (PBKDF2): del archivo no se puede sacar el PIN
    static byte[] Huella(string pin, byte[] sal)
    {
        using (var k = new System.Security.Cryptography.Rfc2898DeriveBytes(pin, sal, 20000)) return k.GetBytes(32);
    }

    public static void PonerPin(Perfil p, string pin)
    {
        var sal = new byte[16];
        using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(sal);
        p.Pin = pin == null ? null : Convert.ToBase64String(sal) + ":" + Convert.ToBase64String(Huella(pin, sal));
        Guardar();
    }

    public static bool Comprobar(Perfil p, string pin)
    {
        if (p.Pin == null) return false;
        try
        {
            var partes = p.Pin.Split(':');
            byte[] esperada = Convert.FromBase64String(partes[1]), h = Huella(pin, Convert.FromBase64String(partes[0]));
            int dif = esperada.Length ^ h.Length;
            for (int i = 0; i < Math.Min(h.Length, esperada.Length); i++) dif |= esperada[i] ^ h[i];
            return dif == 0;
        }
        catch { return false; }
    }

    public static string Inicial(Perfil p) { return p.Nombre.Length > 0 ? p.Nombre.Substring(0, 1).ToUpper() : "?"; }
}

// ───────────────────────── Historial (historial.txt, uno por perfil) ─────────────────────────
class Entrada { public DateTime Fecha; public string Url, Titulo; }

static class Historial
{
    public static readonly List<Entrada> Lista = new List<Entrada>(); // de más antigua a más reciente
    const int Maximo = 5000;
    static string archivo;
    static Timer guardar;

    public static void Cargar(string carpeta, string perfil)
    {
        Lista.Clear();
        archivo = Path.Combine(carpeta, perfil == Perfiles.Principal ? "historial.txt" : "historial-" + perfil + ".txt");
        try
        {
            foreach (var l in File.ReadAllLines(archivo))
            {
                var p = l.Split(new[] { '\t' }, 3);
                long ticks;
                if (p.Length < 3 || !long.TryParse(p[0], out ticks)) continue;
                Lista.Add(new Entrada { Fecha = new DateTime(ticks), Url = p[1], Titulo = p[2] });
            }
        }
        catch { }
        var ordenada = Lista.OrderBy(e => e.Fecha).ToList();
        Lista.Clear();
        Lista.AddRange(ordenada);
    }

    public static string Archivo(string carpeta, string perfil)
    {
        return Path.Combine(carpeta, perfil == Perfiles.Principal ? "historial.txt" : "historial-" + perfil + ".txt");
    }

    public static void Visita(string url)
    {
        if (string.IsNullOrEmpty(url) || !(url.StartsWith("http://") || url.StartsWith("https://"))) return;
        var u = Lista.Count > 0 ? Lista[Lista.Count - 1] : null;
        if (u != null && u.Url == url) u.Fecha = DateTime.Now;
        else Lista.Add(new Entrada { Fecha = DateTime.Now, Url = url, Titulo = url });
        if (Lista.Count > Maximo) Lista.RemoveRange(0, Lista.Count - Maximo);
        Programar();
    }

    // El título llega después que la dirección: se lo ponemos a la visita reciente con esa dirección
    public static void Titulo(string url, string titulo)
    {
        if (string.IsNullOrEmpty(titulo)) return;
        for (int i = Lista.Count - 1; i >= 0 && i >= Lista.Count - 10; i--)
            if (Lista[i].Url == url) { Lista[i].Titulo = titulo; Programar(); return; }
    }

    public static void Quitar(Entrada e) { Lista.Remove(e); Programar(); }
    public static void BorrarTodo() { Lista.Clear(); Guardar(); }

    static void Programar()
    {
        if (guardar == null)
        {
            guardar = new Timer { Interval = 1500 };
            guardar.Tick += (s, e) => { guardar.Stop(); Guardar(); };
        }
        guardar.Stop();
        guardar.Start();
    }

    public static void Guardar()
    {
        if (guardar != null) guardar.Stop();
        if (archivo == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            File.WriteAllLines(archivo, Lista.Select(e => e.Fecha.Ticks + "\t" + e.Url + "\t" +
                e.Titulo.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")));
        }
        catch { }
    }
}

// ───────────────────────── Base de las pantallas con tarjeta (configuración, historial, cuentas) ─────────────────────────
abstract class PanelTarjeta : Control
{
    protected readonly Ventana v;
    Bitmap fondo;
    protected Rectangle rTarjeta;
    protected readonly List<Tuple<Rectangle, string>> zonas = new List<Tuple<Rectangle, string>>();
    protected string encima;
    string pulsada;

    protected PanelTarjeta(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Dock = DockStyle.Fill;
    }

    protected string Zona(Point p)
    {
        foreach (var z in zonas) if (z.Item1.Contains(p)) return z.Item2;
        return rTarjeta.Contains(p) ? "" : "fuera";
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z != encima) { encima = z; Invalidate(); }
        Cursor = z != "" && z != "fuera" ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { encima = null; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle) pulsada = Zona(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        string z = Zona(e.Location), p = pulsada;
        pulsada = null;
        if (z != p || z == null) return; // el clic debe empezar y acabar en el mismo sitio
        if (e.Button == MouseButtons.Left && (z == "cerrar" || z == "fuera")) { AlCerrar(z); return; }
        Pulsar(z, e.Button == MouseButtons.Middle);
        Invalidate();
    }

    protected abstract void Pulsar(string zona, bool central);
    protected virtual void AlCerrar(string zona) { v.CerrarAjustes(); }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (fondo != null) { fondo.Dispose(); fondo = null; }
    }

    public virtual void Recolorear()
    {
        if (fondo != null) { fondo.Dispose(); fondo = null; }
        Invalidate();
    }

    // Fondo con montañas, tarjeta, título y botón de cerrar. Devuelve el alto de la cabecera.
    protected int PintarTarjeta(Graphics g, Rectangle r, string titulo, bool conCerrar = true)
    {
        rTarjeta = r;
        zonas.Clear();
        using (var b = new SolidBrush(Tema.Inicio)) g.FillRectangle(b, ClientRectangle);
        Tema.PintarFondo(g, Size, ref fondo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float radio = Tema.P(18);
        Tema.PintarSombra(g, r, radio);
        using (var path = Tema.Redondo(r, radio, false))
        {
            using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
        }
        int cab = Tema.P(66);
        TextRenderer.DrawText(g, titulo, Tema.LetraTitulo, new Rectangle(r.X + Tema.P(24), r.Y, r.Width, cab), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (!conCerrar) return cab;
        var rCerrar = RectCerrar();
        if (encima == "cerrar") Tema.Circulo(g, rCerrar, rCerrar.Width, Tema.Hover);
        Tema.Glifo(g, "", Tema.IconosPeq, rCerrar, Tema.Icono);
        zonas.Add(Tuple.Create(rCerrar, "cerrar"));
        return cab;
    }

    protected Rectangle RectCerrar()
    {
        return new Rectangle(rTarjeta.Right - Tema.P(52), rTarjeta.Y + (Tema.P(66) - Tema.P(34)) / 2, Tema.P(34), Tema.P(34));
    }

    // Botón redondeado con texto, alineado a la derecha en 'der'. Devuelve su rectángulo.
    protected Rectangle Boton(Graphics g, string texto, string zona, int der, int centroY, bool rojo)
    {
        int bw = TextRenderer.MeasureText(texto, Tema.LetraPeq).Width + Tema.P(30), bh = Tema.P(34);
        var r = new Rectangle(der - bw, centroY - bh / 2, bw, bh);
        using (var path = Tema.Redondo(r, bh / 2f, false))
        {
            using (var b = new SolidBrush(rojo ? Tema.Rojo : Tema.Direccion)) g.FillPath(b, path);
            if (encima == zona && !rojo) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, texto, Tema.LetraPeq, r, rojo ? Color.White : Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        zonas.Add(Tuple.Create(r, zona));
        return r;
    }

    protected static void CajaTexto(Graphics g, Rectangle r)
    {
        using (var path = Tema.Redondo(r, r.Height / 2f, false))
        using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
    }

    protected static void PrepararTexto(TextBox t)
    {
        t.BorderStyle = BorderStyle.None;
        t.BackColor = Tema.Direccion;
        t.ForeColor = Tema.Texto;
        t.Font = Tema.Letra;
    }
}

// ───────────────────────── Pantalla de historial ─────────────────────────
class PanelHistorial : PanelTarjeta
{
    readonly TextBox busca = new TextBox();
    readonly List<object> filas = new List<object>(); // string = cabecera de día, Entrada = visita
    int desplazamiento, altoTotal;
    Rectangle rLista, rBusca;
    int pasoBorrar;
    static readonly CultureInfo Es = new CultureInfo("es-ES");

    int AltoDia { get { return Tema.P(36); } }
    int AltoFila { get { return Tema.P(48); } }

    public PanelHistorial(Ventana ventana) : base(ventana)
    {
        PrepararTexto(busca);
        Tema.TextoGuia(busca, "Buscar en el historial");
        Controls.Add(busca);
        busca.TextChanged += (s, e) => { desplazamiento = 0; Rellenar(); Invalidate(); };
        busca.MouseWheel += (s, e) => Desplazar(e.Delta);
        busca.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            var primera = filas.OfType<Entrada>().FirstOrDefault();
            if (primera != null) v.AbrirUrl(primera.Url, false);
        };
    }

    public void Reiniciar()
    {
        pasoBorrar = 0; encima = null; desplazamiento = 0;
        busca.Text = "";
        Rellenar();
        PerformLayout();
        Invalidate();
    }

    public void Enfocar() { busca.Focus(); }

    public override void Recolorear() { PrepararTexto(busca); base.Recolorear(); }

    void Rellenar()
    {
        filas.Clear();
        string q = busca.Text.Trim().ToLowerInvariant();
        DateTime dia = DateTime.MinValue;
        int n = 0;
        for (int i = Historial.Lista.Count - 1; i >= 0 && n < 1500; i--)
        {
            var e = Historial.Lista[i];
            if (q.Length > 0 && !e.Titulo.ToLowerInvariant().Contains(q) && !e.Url.ToLowerInvariant().Contains(q)) continue;
            if (e.Fecha.Date != dia) { dia = e.Fecha.Date; filas.Add(NombreDia(dia)); }
            filas.Add(e);
            n++;
        }
        altoTotal = filas.Sum(f => f is string ? AltoDia : AltoFila);
    }

    static string NombreDia(DateTime d)
    {
        if (d == DateTime.Today) return "Hoy";
        if (d == DateTime.Today.AddDays(-1)) return "Ayer";
        string s = d.ToString(d.Year == DateTime.Today.Year ? "dddd, d 'de' MMMM" : "dddd, d 'de' MMMM 'de' yyyy", Es);
        return char.ToUpper(s[0]) + s.Substring(1);
    }

    static string Dominio(string url)
    {
        try { var h = new Uri(url).Host; return h.StartsWith("www.") ? h.Substring(4) : h; } catch { return url; }
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int w = Math.Min(Tema.P(700), Width - Tema.P(40));
        int h = Math.Max(Tema.P(260), Height - Tema.P(60));
        rTarjeta = new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
        int x = rTarjeta.X + Tema.P(24), der = rTarjeta.Right - Tema.P(24);
        rBusca = new Rectangle(x, rTarjeta.Y + Tema.P(66), der - x, Tema.P(38));
        busca.SetBounds(rBusca.X + Tema.P(42), rBusca.Y + (rBusca.Height - busca.PreferredHeight) / 2,
            rBusca.Width - Tema.P(56), busca.PreferredHeight);
        rLista = new Rectangle(rTarjeta.X + Tema.P(12), rBusca.Bottom + Tema.P(10),
            rTarjeta.Width - Tema.P(24), rTarjeta.Bottom - Tema.P(12) - rBusca.Bottom - Tema.P(10));
        Limitar();
    }

    void Limitar() { desplazamiento = Math.Max(0, Math.Min(desplazamiento, altoTotal - rLista.Height)); }

    void Desplazar(int delta)
    {
        int antes = desplazamiento;
        desplazamiento -= delta * AltoFila * 3 / 120;
        Limitar();
        if (desplazamiento != antes) { encima = Zona(PointToClient(Cursor.Position)); Invalidate(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e) { Desplazar(e.Delta); }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (!busca.Focused) Focus(); }

    protected override void Pulsar(string z, bool central)
    {
        if (z.StartsWith("e:") || z.StartsWith("x:"))
        {
            int i = int.Parse(z.Substring(2));
            var e = i < filas.Count ? filas[i] as Entrada : null;
            if (e == null) return;
            if (z.StartsWith("x:")) { if (!central) { Historial.Quitar(e); Rellenar(); Limitar(); } }
            else v.AbrirUrl(e.Url, central);
        }
        else if (z == "borrar" && !central)
        {
            if (pasoBorrar == 0) pasoBorrar = 1;
            else { pasoBorrar = 0; Historial.BorrarTodo(); Rellenar(); desplazamiento = 0; }
        }
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        var g = pe.Graphics;
        if (Width <= 0 || Height <= 0) return;
        PintarTarjeta(g, rTarjeta, "Historial");
        int der = rTarjeta.Right - Tema.P(24);

        if (Historial.Lista.Count > 0)
            Boton(g, pasoBorrar == 1 ? "¿Borrar todo? Pulsa otra vez" : "Borrar todo", "borrar",
                RectCerrar().X - Tema.P(8), rTarjeta.Y + Tema.P(33), pasoBorrar == 1);

        CajaTexto(g, rBusca);
        Tema.Glifo(g, "", Tema.Iconos, new Rectangle(rBusca.X + Tema.P(6), rBusca.Y, Tema.P(36), rBusca.Height), Tema.Suave);

        if (filas.Count == 0)
        {
            string t = Historial.Lista.Count == 0 ? "Aún no hay nada en el historial" : "No hay resultados";
            TextRenderer.DrawText(g, t, Tema.Letra, rLista, Tema.Suave,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }

        var estado = g.Save();
        g.SetClip(rLista);
        int y = rLista.Y - desplazamiento;
        for (int i = 0; i < filas.Count; i++)
        {
            bool esDia = filas[i] is string;
            int h = esDia ? AltoDia : AltoFila;
            if (y + h >= rLista.Y && y <= rLista.Bottom)
            {
                var r = new Rectangle(rLista.X, y, rLista.Width - Tema.P(8), h);
                if (esDia)
                    TextRenderer.DrawText(g, (string)filas[i], Tema.LetraPeq, new Rectangle(r.X + Tema.P(12), r.Y + Tema.P(10), r.Width, r.Height - Tema.P(10)),
                        Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                else PintarFila(g, (Entrada)filas[i], r, i);
            }
            y += h;
        }
        g.Restore(estado);

        // Barra de desplazamiento fina
        if (altoTotal > rLista.Height)
        {
            int hb = Math.Max(Tema.P(30), rLista.Height * rLista.Height / altoTotal);
            int yb = rLista.Y + (rLista.Height - hb) * desplazamiento / Math.Max(1, altoTotal - rLista.Height);
            using (var path = Tema.Redondo(new Rectangle(rLista.Right - Tema.P(5), yb, Tema.P(4), hb), Tema.P(2), false))
            using (var b = new SolidBrush(Color.FromArgb(70, Tema.Suave))) g.FillPath(b, path);
        }
    }

    void PintarFila(Graphics g, Entrada e, Rectangle r, int i)
    {
        var visible = Rectangle.Intersect(r, rLista);
        bool sobre = encima == "e:" + i || encima == "x:" + i;
        if (sobre)
            using (var path = Tema.Redondo(r, Tema.P(10), false))
            using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);

        TextRenderer.DrawText(g, e.Fecha.ToString("HH:mm"), Tema.LetraPeq, new Rectangle(r.X + Tema.P(12), r.Y, Tema.P(44), r.Height),
            Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        Tema.Glifo(g, "", Tema.Iconos, new Rectangle(r.X + Tema.P(58), r.Y, Tema.P(28), r.Height), Tema.Suave);

        var rx = new Rectangle(r.Right - Tema.P(42), r.Y + (r.Height - Tema.P(30)) / 2, Tema.P(30), Tema.P(30));
        int ancho = (sobre ? rx.X : r.Right) - r.X - Tema.P(100);
        TextRenderer.DrawText(g, e.Titulo, Tema.Letra, new Rectangle(r.X + Tema.P(94), r.Y + Tema.P(5), ancho, Tema.P(22)), Tema.Texto,
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, Dominio(e.Url), Tema.LetraPeq, new Rectangle(r.X + Tema.P(94), r.Y + Tema.P(26), ancho, Tema.P(18)), Tema.Suave,
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (sobre)
        {
            if (encima == "x:" + i) Tema.Circulo(g, rx, rx.Width, Tema.Presion);
            Tema.Glifo(g, "", Tema.IconosPeq, rx, Tema.Icono);
        }
        if (visible.Height > 0)
        {
            zonas.Add(Tuple.Create(Rectangle.Intersect(rx, rLista), "x:" + i)); // la X va antes: tiene prioridad
            zonas.Add(Tuple.Create(visible, "e:" + i));
        }
    }
}

// ───────────────────────── Pantalla de cuentas y perfiles ─────────────────────────
class PanelCuentas : PanelTarjeta
{
    readonly TextBox nombre = new TextBox();
    bool creando;
    string borrarId;
    bool quitarPin;

    public PanelCuentas(Ventana ventana) : base(ventana)
    {
        PrepararTexto(nombre);
        nombre.MaxLength = 24;
        nombre.Visible = false;
        Tema.TextoGuia(nombre, "Nombre del perfil");
        Controls.Add(nombre);
        nombre.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Crear(); }
        };
    }

    public void Reiniciar()
    {
        creando = false; borrarId = null; encima = null; quitarPin = false;
        nombre.Visible = false;
        nombre.Text = "";
        Invalidate();
    }

    // Esc dentro de la caja de nombre: cancela la creación en vez de cerrar la pantalla
    public bool Cancelar()
    {
        if (!creando) return false;
        creando = false; nombre.Visible = false; Focus(); Invalidate();
        return true;
    }

    public override void Recolorear() { PrepararTexto(nombre); base.Recolorear(); }

    void Crear()
    {
        string n = nombre.Text.Trim();
        if (n.Length == 0) { nombre.Focus(); return; }
        var p = Perfiles.Crear(n);
        creando = false;
        nombre.Visible = false;
        v.CambiarPerfil(p.Id);
    }

    protected override void Pulsar(string z, bool central)
    {
        if (central) return;
        if (z != "borrar:" + borrarId && !z.StartsWith("del:")) borrarId = null;
        if (z != "quitarpin") quitarPin = false;
        if (z.StartsWith("usar:")) v.UsarPerfil(z.Substring(5));
        else if (z == "ponerpin") v.PonerPin();
        else if (z == "quitarpin")
        {
            if (!quitarPin) quitarPin = true;
            else { quitarPin = false; Perfiles.PonerPin(Perfiles.Activo, null); }
        }
        else if (z.StartsWith("del:")) borrarId = z.Substring(4);
        else if (z.StartsWith("borrar:")) { string id = z.Substring(7); borrarId = null; v.EliminarPerfil(id); }
        else if (z == "nuevo") { creando = true; nombre.Text = ""; nombre.Visible = true; Invalidate(); BeginInvoke((Action)(() => nombre.Focus())); }
        else if (z == "crear") Crear();
        else if (z == "cancelar") Cancelar();
        // Google recuerda las cuentas en las que ya entraste: elegir una no pide contraseña
        else if (z == "elegir") v.AbrirUrl("https://accounts.google.com/AccountChooser?continue=https%3A%2F%2Fwww.youtube.com%2F", true);
        else if (z == "anadir") v.AbrirUrl("https://accounts.google.com/AddSession?continue=https%3A%2F%2Fwww.youtube.com%2F", true);
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        var g = pe.Graphics;
        if (Width <= 0 || Height <= 0) return;
        bool caben = Perfiles.Lista.Count < 8;
        int fila = Tema.P(58), nota = Tema.P(30), sec = Tema.P(40);
        int filasPerfil = Perfiles.Lista.Count + (caben ? 1 : 0);
        int w = Math.Min(Tema.P(500), Width - Tema.P(40));
        int h = Tema.P(66) + nota + fila * filasPerfil + sec + Tema.P(62) + Tema.P(14);
        var r = new Rectangle((Width - w) / 2, Math.Max(Tema.P(20), (Height - h) / 2 - Tema.P(30)), w, h);
        int cab = PintarTarjeta(g, r, "Cuentas");
        int x = r.X + Tema.P(24), der = r.Right - Tema.P(24);

        TextRenderer.DrawText(g, "Cada perfil guarda sus propias cuentas, cookies e historial.", Tema.LetraPeq,
            new Rectangle(x, r.Y + cab - Tema.P(14), der - x, nota), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        int y = r.Y + cab + nota - Tema.P(6);
        foreach (var p in Perfiles.Lista)
        {
            using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, y, der, y);
            bool activo = p.Id == Config.Perfil;
            var ra = new Rectangle(x, y + (fila - Tema.P(36)) / 2, Tema.P(36), Tema.P(36));
            Avatar(g, ra, p);
            int cy = y + fila / 2;
            // A la derecha: papelera (o confirmación) y "Usar"
            int borde = der;
            if (p.Id != Perfiles.Principal)
            {
                if (borrarId == p.Id) borde = Boton(g, "¿Borrar? Pulsa otra vez", "borrar:" + p.Id, borde, cy, true).X - Tema.P(8);
                else
                {
                    var rd = new Rectangle(borde - Tema.P(34), cy - Tema.P(17), Tema.P(34), Tema.P(34));
                    if (encima == "del:" + p.Id) Tema.Circulo(g, rd, rd.Width, Tema.Hover);
                    Tema.Glifo(g, "", Tema.Iconos, rd, Tema.Suave);
                    zonas.Add(Tuple.Create(rd, "del:" + p.Id));
                    borde = rd.X - Tema.P(8);
                }
            }
            if (!activo && borrarId != p.Id) borde = Boton(g, "Usar", "usar:" + p.Id, borde, cy, false).X - Tema.P(8);
            if (activo)
            {
                if (p.Pin == null) borde = Boton(g, "Poner PIN", "ponerpin", borde, cy, false).X - Tema.P(8);
                else borde = Boton(g, quitarPin ? "¿Quitar PIN? Pulsa otra vez" : "Quitar PIN", "quitarpin", borde, cy, quitarPin).X - Tema.P(8);
            }

            int tx = ra.Right + Tema.P(14);
            TextRenderer.DrawText(g, p.Nombre, Tema.Letra, new Rectangle(tx, y + Tema.P(10), borde - tx, Tema.P(22)), Tema.Texto,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            string estado = (activo ? "En uso" : p.Id == Perfiles.Principal ? "Perfil principal" : "Perfil") + (p.Pin != null ? "  ·  con PIN" : "");
            TextRenderer.DrawText(g, estado,
                Tema.LetraPeq, new Rectangle(tx, y + Tema.P(32), borde - tx, Tema.P(18)), activo ? Tema.Texto : Tema.Suave, TextFormatFlags.SingleLine);
            y += fila;
        }

        if (caben)
        {
            using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, y, der, y);
            int cy = y + fila / 2;
            if (!creando)
            {
                var rn = new Rectangle(x, y + Tema.P(4), der - x, fila - Tema.P(8));
                if (encima == "nuevo") using (var path = Tema.Redondo(rn, Tema.P(10), false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
                var ra = new Rectangle(x, cy - Tema.P(18), Tema.P(36), Tema.P(36));
                using (var pen = new Pen(Tema.BordeCaja) { DashStyle = DashStyle.Dash }) g.DrawEllipse(pen, ra);
                Tema.Glifo(g, "", Tema.IconosPeq, ra, Tema.Icono);
                TextRenderer.DrawText(g, "Añadir perfil", Tema.Letra, new Rectangle(ra.Right + Tema.P(14), y, der - x, fila), Tema.Texto,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                zonas.Add(Tuple.Create(rn, "nuevo"));
            }
            else
            {
                int bx = Boton(g, "Cancelar", "cancelar", der, cy, false).X - Tema.P(8);
                bx = Boton(g, "Crear", "crear", bx, cy, false).X - Tema.P(10);
                var rc = new Rectangle(x, cy - Tema.P(17), bx - x, Tema.P(34));
                CajaTexto(g, rc);
                nombre.SetBounds(rc.X + Tema.P(16), rc.Y + (rc.Height - nombre.PreferredHeight) / 2, rc.Width - Tema.P(30), nombre.PreferredHeight);
                if (!nombre.Visible) nombre.Visible = true;
            }
            y += fila;
        }

        // Cuenta de Google del perfil en uso
        using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, y, der, y);
        TextRenderer.DrawText(g, "Cuentas de Google en " + Perfiles.Activo.Nombre, Tema.LetraPeq, new Rectangle(x, y + Tema.P(12), der - x, Tema.P(20)),
            Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        y += sec;
        var rg = new Rectangle(x, y + (Tema.P(62) - Tema.P(36)) / 2, Tema.P(36), Tema.P(36));
        using (var b = new SolidBrush(Tema.Direccion)) g.FillEllipse(b, rg);
        TextRenderer.DrawText(g, "G", Tema.LetraTitulo, rg, Tema.Texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int cyg = y + Tema.P(31);
        int bg = Boton(g, "Añadir cuenta", "anadir", der, cyg, false).X - Tema.P(8);
        bg = Boton(g, "Elegir cuenta", "elegir", bg, cyg, false).X - Tema.P(8);
        int gx = rg.Right + Tema.P(14);
        TextRenderer.DrawText(g, "Cuenta de Google", Tema.Letra, new Rectangle(gx, y + Tema.P(11), bg - gx, Tema.P(22)), Tema.Texto, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, "Contraseña solo la primera vez", Tema.LetraPeq, new Rectangle(gx, y + Tema.P(33), bg - gx, Tema.P(18)), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    public static void Avatar(Graphics g, Rectangle r, Perfil p)
    {
        using (var b = new SolidBrush(Perfiles.Colores[Math.Abs(p.Color) % Perfiles.Colores.Length])) g.FillEllipse(b, r);
        TextRenderer.DrawText(g, Perfiles.Inicial(p), Tema.Letra, r, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
