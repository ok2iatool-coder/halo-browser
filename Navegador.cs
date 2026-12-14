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
[assembly: AssemblyTitle("Hydrogen")]
[assembly: AssemblyProduct("Hydrogen")]
[assembly: AssemblyDescription("Hydrogen")]
[assembly: AssemblyCompany("Hydrogen")]
[assembly: AssemblyCopyright("Hydrogen")]
// Versión: súbela en cada publicación (las actualizaciones por internet comparan con la de GitHub)
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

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
    // Icono de la ventana: hydrogen.ico con todos sus tamaños (16…256 px), así la barra de tareas usa el logo nítido
    static Icon iconoVentana;
    public static Icon IconoVentana
    {
        get
        {
            if (iconoVentana == null)
                try { iconoVentana = new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("hydrogen.ico")); }
                catch { iconoVentana = Icon.FromHandle(new Bitmap(Logo, 32, 32).GetHicon()); }
            return iconoVentana;
        }
    }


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
        logoOscuro = logoClaro;   // el logo de Hydrogen es azul: sirve igual en los dos temas
    }

    // Fondo de la página principal (estilo Helium): blanco que se funde en azul, con manchas de luz suaves.
    // Se dibuja una vez por tamaño y tema, y se guarda en "cache" (cada pantalla tiene la suya)
    public static void PintarFondo(Graphics g, Size s, ref Bitmap cache)
    {
        if (s.Width <= 0 || s.Height <= 0) return;
        if (cache == null || cache.Size != s || (cache.Tag as string) != (Oscuro ? "o" : "c"))
        {
            if (cache != null) cache.Dispose();
            cache = new Bitmap(s.Width, s.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb) { Tag = Oscuro ? "o" : "c" };
            using (var gb = Graphics.FromImage(cache))
            {
                gb.SmoothingMode = SmoothingMode.AntiAlias;
                var todo = new Rectangle(Point.Empty, s);
                Color arriba = Oscuro ? C(0x16181D) : C(0xFFFFFF), abajo = Oscuro ? C(0x15223B) : C(0xD6E4FF);
                using (var b = new LinearGradientBrush(todo, arriba, abajo, 90f)) gb.FillRectangle(b, todo);
                int w = s.Width, h = s.Height;
                // Manchas de luz (abajo a la izquierda, arriba a la derecha y abajo a la derecha)
                Mancha(gb, new RectangleF(-w * 0.25f, h * 0.45f, w * 0.8f, h * 0.9f), Oscuro ? Color.FromArgb(70, 50, 100, 210) : Color.FromArgb(150, 165, 196, 255));
                Mancha(gb, new RectangleF(w * 0.55f, -h * 0.35f, w * 0.65f, h * 0.8f), Oscuro ? Color.FromArgb(45, 70, 120, 230) : Color.FromArgb(120, 205, 224, 255));
                Mancha(gb, new RectangleF(w * 0.6f, h * 0.6f, w * 0.6f, h * 0.7f), Oscuro ? Color.FromArgb(55, 40, 90, 200) : Color.FromArgb(130, 180, 208, 255));
            }
        }
        g.DrawImageUnscaled(cache, 0, 0);
    }

    static void Mancha(Graphics g, RectangleF r, Color centro)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(r);
            using (var b = new PathGradientBrush(path) { CenterColor = centro, SurroundColors = new[] { Color.FromArgb(0, centro) } })
                g.FillPath(b, path);
        }
    }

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

// ───────────────────────── Logos de las webs ─────────────────────────
// Todos los logos se ven "en PNG": sin el cuadrado de color de fondo que traen muchos (X, Discord…),
// recortados a su contenido para que todos ocupen lo mismo, y los que son de un solo color oscuro
// (o claro) se pintan del color que se vea bien con el tema.
static class Logos
{
    static int Dist(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); }

    public static Bitmap Limpiar(Image src)
    {
        var b = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, src.Width, src.Height); }
        int W = b.Width, H = b.Height;
        if (W < 4 || H < 4) return b;
        var px = new Color[W, H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) px[x, y] = b.GetPixel(x, y);

        // ¿El borde es un fondo liso? (casi todo opaco y del mismo color)
        var borde = new List<Point>();
        for (int x = 0; x < W; x++) { borde.Add(new Point(x, 0)); borde.Add(new Point(x, H - 1)); }
        for (int y = 1; y < H - 1; y++) { borde.Add(new Point(0, y)); borde.Add(new Point(W - 1, y)); }
        int opacos = 0; long sr = 0, sg = 0, sb = 0;
        foreach (var p in borde) { var c = px[p.X, p.Y]; if (c.A > 200) { opacos++; sr += c.R; sg += c.G; sb += c.B; } }
        // Fondo cuadrado (el borde casi entero es opaco): se quita sea del color que sea.
        // Fondo redondo o con esquinas (solo parte del borde): solo si es blanco, negro o gris, para no
        // comerse logos de color que llegan al borde (como el rectángulo rojo de YouTube).
        if (opacos >= borde.Count / 8)
        {
            var fondo = Color.FromArgb(255, (int)(sr / opacos), (int)(sg / opacos), (int)(sb / opacos));
            int parecidos = borde.Count(p => px[p.X, p.Y].A > 200 && Dist(px[p.X, p.Y], fondo) < 45);
            int lumF = (fondo.R * 299 + fondo.G * 587 + fondo.B * 114) / 1000;
            int satF = Math.Max(fondo.R, Math.Max(fondo.G, fondo.B)) - Math.Min(fondo.R, Math.Min(fondo.G, fondo.B));
            bool neutro = satF < 30 && (lumF > 215 || lumF < 45);
            if (parecidos >= opacos * 0.8 && (opacos >= borde.Count / 2 || neutro))
            {
                // Se borra el fondo desde los bordes hacia dentro (lo de dentro del logo del mismo color se respeta)
                var visto = new bool[W, H];
                var cola = new Queue<Point>();
                foreach (var p in borde) { visto[p.X, p.Y] = true; cola.Enqueue(p); }
                while (cola.Count > 0)
                {
                    var p = cola.Dequeue();
                    var c = px[p.X, p.Y];
                    if (c.A >= 40 && Dist(c, fondo) >= 70) continue; // ya es logo
                    px[p.X, p.Y] = Color.FromArgb(0, c);
                    foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                    {
                        int nx = p.X + d.X, ny = p.Y + d.Y;
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H || visto[nx, ny]) continue;
                        visto[nx, ny] = true;
                        cola.Enqueue(new Point(nx, ny));
                    }
                }
                // Borde suave: los píxeles del logo que tocan el fondo y se le parecen se vuelven semitransparentes
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        var c = px[x, y];
                        if (c.A == 0) continue;
                        int d = Dist(c, fondo);
                        if (d >= 140) continue;
                        bool toca = (x > 0 && px[x - 1, y].A == 0) || (x < W - 1 && px[x + 1, y].A == 0) || (y > 0 && px[x, y - 1].A == 0) || (y < H - 1 && px[x, y + 1].A == 0);
                        if (toca) px[x, y] = Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, (d - 70) / 70.0))), c);
                    }
            }
        }

        // Recorte al contenido y cuadrado con un pequeño margen: así todos los logos ocupan lo mismo
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (px[x, y].A > 24) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        if (x1 < 0) return b; // no quedó nada: mejor el original
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1, lado = Math.Max(cw, ch), m = Math.Max(1, lado / 14);
        var r = new Bitmap(lado + m * 2, lado + m * 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        int ox = m + (lado - cw) / 2, oy = m + (lado - ch) / 2;
        for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) r.SetPixel(ox + x, oy + y, px[x0 + x, y0 + y]);
        b.Dispose();
        return r;
    }

    // -1 = logo de un solo color oscuro, 1 = de un solo color claro, 0 = con colores
    static readonly Dictionary<Image, int> tonos = new Dictionary<Image, int>();
    static int Tono(Image img)
    {
        int t;
        if (tonos.TryGetValue(img, out t)) return t;
        long lum = 0; int n = 0, colores = 0;
        try
        {
            var b = img as Bitmap;
            if (b != null)
                for (int y = 0; y < b.Height; y++)
                    for (int x = 0; x < b.Width; x++)
                    {
                        var c = b.GetPixel(x, y);
                        if (c.A < 128) continue;
                        lum += (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
                        if (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 60) colores++;
                        n++;
                    }
        }
        catch { }
        t = 0;
        if (n > 0 && colores * 12 < n) t = lum / n < 80 ? -1 : lum / n > 185 ? 1 : 0; // casi sin colores
        if (tonos.Count > 400) tonos.Clear();
        tonos[img] = t;
        return t;
    }

    // Pinta el logo encajado (sin deformar) y del color que se vea bien con el tema
    public static void Dibujar(Graphics g, Image img, RectangleF r)
    {
        if (img == null) return;
        float k = Math.Min(r.Width / img.Width, r.Height / img.Height);
        var d = new RectangleF(r.X + (r.Width - img.Width * k) / 2f, r.Y + (r.Height - img.Height * k) / 2f, img.Width * k, img.Height * k);
        var calidad = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int t = img == Tema.Logo ? 0 : Tono(img);
        float color = t == -1 && Tema.Oscuro ? 0.92f : t == 1 && !Tema.Oscuro ? 0.13f : -1;
        if (color < 0) g.DrawImage(img, d);
        else
        {
            var cm = new System.Drawing.Imaging.ColorMatrix(new float[][] {
                new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 }, new float[] { color, color, color, 0, 1 } });
            using (var ia = new System.Drawing.Imaging.ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                g.DrawImage(img, new[] { d.Location, new PointF(d.Right, d.Y), new PointF(d.X, d.Bottom) }, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, ia);
            }
        }
        g.InterpolationMode = calidad;
    }
}

// ───────────────────────── Ajustes guardados (ajustes.txt) ─────────────────────────
static class Config
{
    static string archivo;
    public static bool Existe, Oscuro, Bloquear = true, Congelar = true, Contrasenas = true, Gemini = true, AbrirLocalhost = true, Circulo, Videos = true, Iman = true;
    public static string Buscador = "youtube", Perfil = "Default";
    public static int Dormir = 5; // minutos sin usar una pestaña antes de dormirla (0 = al momento)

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
                else if (k == "circulo") Circulo = v == "si";
                else if (k == "videos") Videos = v == "si";
                else if (k == "iman") Iman = v == "si";
                else if (k == "buscador") Buscador = v;
                else if (k == "dormir") { int m; if (int.TryParse(v, out m) && m >= 0) Dormir = m; }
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
                "bloquear=" + (Bloquear ? "si" : "no"), "congelar=" + (Congelar ? "si" : "no"), "contrasenas=" + (Contrasenas ? "si" : "no"), "gemini=" + (Gemini ? "si" : "no"), "localhost=" + (AbrirLocalhost ? "si" : "no"), "circulo=" + (Circulo ? "si" : "no"), "videos=" + (Videos ? "si" : "no"), "iman=" + (Iman ? "si" : "no"), "dormir=" + Dormir, "perfil=" + Perfil });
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
    public WebView2 Web;         // null = pantalla de inicio (no gasta nada)
    public string FrenoId;       // script de "Frenar vídeos automáticos" registrado en su web
    public string AnunciosId;    // script de "Bloquear anuncios" (YouTube, X, Instagram…) registrado en su web
    public bool Traducida;       // clic derecho → Traducir: sigue traduciendo las páginas que abras en ella
    public bool Cargando, Suspendida;
    public string Pregunta;      // pregunta pendiente de escribir en Gemini al cargar
    public DateTime OcultaDesde = DateTime.MaxValue;
    public Pestana Abridora;     // pestaña desde la que se abrió (inicios de sesión): al cerrar esta se vuelve a ella
    public bool Abriendo;        // está abriendo una pestaña nueva ahora mismo: no se congela
    public DateTime Creada = DateTime.Now;
    public string Dormida;       // pestaña descargada de memoria por no usarla: su web se vuelve a abrir al pulsarla
    public string Url { get { return Web != null && Web.CoreWebView2 != null ? Web.CoreWebView2.Source : Dormida ?? ""; } }
}

// ───────────────────────── Barra de pestañas + barra de herramientas ─────────────────────────
class Cabecera : Control
{
    readonly Ventana v;
    public readonly TextBox Dir = new TextBox();
    // Modo círculo (Configuración → Pestañas en círculo): las pestañas son porciones de un círculo
    // grande arriba a la izquierda, el centro es "+" y las flechas suben a la franja superior.
    bool Circulo { get { return Config.Circulo; } }
    public int AltoPestanas { get { return Tema.P(Circulo ? 40 : 38); } }
    public int Alto { get { return Tema.P(Circulo ? 92 : 84); } }

    readonly List<Rectangle> rPest = new List<Rectangle>();
    readonly ToolTip aviso = new ToolTip { InitialDelay = 300, ShowAlways = true };
    readonly Timer vigilaAviso = new Timer { Interval = 250 };
    string avisoActual;
    public void QuitarAviso() { vigilaAviso.Stop(); if (avisoActual != null) { avisoActual = null; aviso.Hide(this); } }
    Rectangle rCirculo, rTitulo, rTuercaBar, rDescargas, rExtensiones;
    Rectangle rActualizar;
    Rectangle rMas, rMin, rMax, rCerrar, rAtras, rAdelante, rRecargar, rDir, rEstrella, rMenu;
    string zonaRaton, zonaPulsada;
    int arrastrando = -1, xInicio, yInicio;   // pestaña que se está arrastrando
    FantasmaPestana fantasma;                 // la pestaña "de verdad" que sigue al ratón mientras la arrastras
    bool moviendo;

    public Cabecera(Ventana ventana)
    {
        vigilaAviso.Tick += (s, e) =>
        {
            if (!IsHandleCreated || !ClientRectangle.Contains(PointToClient(Cursor.Position)) || Form.ActiveForm == null) QuitarAviso();
        };
        v = ventana;
        // Descargas: el botón aparece con la primera y muestra el progreso
        bool habia = false;
        Descargas.Cambio += estado =>
        {
            if (IsDisposed) return;
            if (Descargas.Hay != habia) { habia = Descargas.Hay; Distribuir(); }
            else if (!rDescargas.IsEmpty) Invalidate(Rectangle.Inflate(rDescargas, 2, 2));
        };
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

    // Al cambiar de modo cambia la altura de la cabecera
    public void CambiarModo()
    {
        Height = Alto;
        Distribuir();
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

        if (Circulo) { DistribuirCirculo(); return; }
        rCirculo = Rectangle.Empty;
        rTitulo = Rectangle.Empty;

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
        rTuercaBar = new Rectangle(rMenu.X - Tema.P(2) - b, rAtras.Y, b, b);   // Configuración, junto a la estrella
        rDescargas = new Rectangle(rTuercaBar.X - Tema.P(2) - b, rAtras.Y, b, b);   // Descargas: siempre a la vista
        rExtensiones = new Rectangle(rDescargas.X - Tema.P(2) - b, rAtras.Y, b, b); // Extensiones (puzle), como en Chrome
        int finDir = rExtensiones.X;
        int hd = Tema.P(34);
        rDir = new Rectangle(Tema.P(136), y + (ht - hd) / 2, finDir - Tema.P(10) - Tema.P(136), hd);
        rEstrella = new Rectangle(rDir.Right - Tema.P(40), rDir.Y, Tema.P(34), hd);
        Dir.SetBounds(rDir.X + Tema.P(42), rDir.Y + (hd - Dir.PreferredHeight) / 2,
            rEstrella.X - rDir.X - Tema.P(48), Dir.PreferredHeight);
        Invalidate();
    }

    void DistribuirCirculo()
    {
        int w = Width, h = AltoPestanas, ht = Alto - h - 1;
        rPest.Clear();
        rMas = Rectangle.Empty;
        // Círculo grande arriba a la izquierda, ocupando las dos franjas
        int d = Alto - Tema.P(10);
        rCirculo = new Rectangle(Tema.P(10), Tema.P(5), d, d);
        int x0 = rCirculo.Right + Tema.P(12);
        // Flechas arriba, junto al círculo, y el título de la pestaña a su lado
        int b = Tema.P(32), yb = (h - b) / 2 + Tema.P(2);
        rAtras = new Rectangle(x0, yb, b, b);
        rAdelante = new Rectangle(rAtras.Right + Tema.P(4), yb, b, b);
        rRecargar = new Rectangle(rAdelante.Right + Tema.P(4), yb, b, b);
        int finTitulo = (v.HayActualizacion ? rActualizar.X : rMin.X) - Tema.P(80);
        rTitulo = new Rectangle(rRecargar.Right + Tema.P(14), 0, Math.Max(0, Math.Min(Tema.P(520), finTitulo - rRecargar.Right - Tema.P(14))), h);
        // Barra de direcciones abajo
        int hd = Tema.P(36), bm = Tema.P(36);
        rMenu = new Rectangle(w - Tema.P(14) - bm, h + (ht - bm) / 2, bm, bm);
        rTuercaBar = new Rectangle(rMenu.X - Tema.P(2) - bm, rMenu.Y, bm, bm);   // Configuración, junto a la estrella
        rDescargas = new Rectangle(rTuercaBar.X - Tema.P(2) - bm, rMenu.Y, bm, bm);   // Descargas: siempre a la vista
        rExtensiones = new Rectangle(rDescargas.X - Tema.P(2) - bm, rMenu.Y, bm, bm); // Extensiones (puzle), como en Chrome
        rDir = new Rectangle(x0, h + (ht - hd) / 2, rExtensiones.X - Tema.P(10) - x0, hd);
        rEstrella = new Rectangle(rDir.Right - Tema.P(40), rDir.Y, Tema.P(34), hd);
        Dir.SetBounds(rDir.X + Tema.P(42), rDir.Y + (hd - Dir.PreferredHeight) / 2,
            Math.Max(10, rEstrella.X - rDir.X - Tema.P(48)), Dir.PreferredHeight);
        Invalidate();
    }

    // ── Geometría del círculo ──
    float Radio { get { return rCirculo.Width / 2f; } }
    float RadioCentro { get { return Radio * 0.32f; } }
    PointF Centro { get { return new PointF(rCirculo.X + Radio, rCirculo.Y + Radio); } }

    // Qué porción hay en un punto (-1 = ninguna, -2 = el centro "+")
    int Porcion(Point p)
    {
        if (!Circulo || v.Pestanas.Count == 0) return -1;
        float dx = p.X - Centro.X, dy = p.Y - Centro.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > Radio) { iman = -1; return -1; }
        if (dist < RadioCentro) { iman = -1; return -2; }
        int n = v.Pestanas.Count;
        double ang = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360; // 0° arriba, sentido horario
        int cruda = Math.Min(n - 1, (int)(ang / (360.0 / n)));
        if (!Config.Iman || n < 2) return cruda;
        // Imán: se queda en la porción en la que está hasta que la pasas con margen (no salta en el borde)
        if (iman >= 0 && iman < n && cruda != iman && FueraConMargen(ang, iman, n)) iman = cruda;
        else if (iman < 0 || iman >= n) iman = cruda;
        return iman;
    }

    int iman = -1;          // porción en la que está clavado el ratón (modo imán)
    bool cursorOculto;

    // ¿El ángulo ha salido de la porción i con margen? (una cuarta parte de la porción, como mucho 14°)
    public static bool FueraConMargen(double ang, int i, int n)
    {
        double paso = 360.0 / n, margen = Math.Min(paso * 0.25, 14);
        double medio = (i + 0.5) * paso;
        double d = Math.Abs(((ang - medio) % 360 + 540) % 360 - 180); // distancia angular al centro de la porción
        return d > paso / 2 + margen;
    }

    void MostrarCursor() { if (cursorOculto) { cursorOculto = false; Cursor.Show(); } }

    // Porción bajo el punto sin imán, con algo de margen fuera del borde (para arrastrar con soltura); -1 si no hay
    int PorcionCruda(Point p)
    {
        int n = v.Pestanas.Count;
        if (!Circulo || n == 0) return -1;
        float dx = p.X - Centro.X, dy = p.Y - Centro.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist > Radio * 1.6 || dist < RadioCentro * 0.6) return -1;
        double ang = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
        return Math.Min(n - 1, (int)(ang / (360.0 / n)));
    }

    void SoltarFantasma() { if (fantasma != null) { fantasma.Close(); fantasma.Dispose(); fantasma = null; } }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && fantasma != null) { SoltarFantasma(); arrastrando = -1; moviendo = false; Invalidate(); }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Distribuir(); }

    // Qué hay bajo el ratón (null = zona vacía de la barra de título, sirve para arrastrar)
    public string Zona(Point p)
    {
        int porcion = Porcion(p);
        if (porcion == -2) return "mas";
        if (porcion >= 0) return "tab:" + porcion;
        if (rCerrar.Contains(p)) return "cerrar";
        if (rMax.Contains(p)) return "max";
        if (rMin.Contains(p)) return "min";
        if (rActualizar.Contains(p)) return "actualizar";
        if (rMas.Contains(p)) return "mas";
        for (int i = 0; i < rPest.Count; i++)
            if (rPest[i].Contains(p))
                return RectCerrarPestana(rPest[i]).Contains(p) && (i == v.Activa || zonaRaton == "tab:" + i || zonaRaton == "x:" + i)
                    ? "x:" + i : "tab:" + i;
        if (rAtras.Contains(p)) return "atras";          // (en modo círculo están en la franja superior)
        if (rAdelante.Contains(p)) return "adelante";
        if (rRecargar.Contains(p)) return "recargar";
        if (p.Y < AltoPestanas) return null;
        if (rEstrella.Contains(p)) return "estrella";
        if (rTuercaBar.Contains(p)) return "tuerca";
        if (rDescargas.Contains(p)) return "descargas";
        if (rExtensiones.Contains(p)) return "extensiones";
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
        if (arrastrando >= 0 && e.Button == MouseButtons.Left && arrastrando < v.Pestanas.Count)
        {
            if (!moviendo && Math.Max(Math.Abs(e.X - xInicio), Math.Abs(e.Y - yInicio)) > Tema.P(6))
            {
                moviendo = true;
                QuitarAviso();
                MostrarCursor();
                fantasma = new FantasmaPestana(v.Pestanas[arrastrando]);
                fantasma.Seguir();
            }
            if (moviendo)
            {
                if (fantasma != null) fantasma.Seguir();
                int destino = -1;
                if (Circulo) destino = PorcionCruda(e.Location);          // en el círculo: la porción sobre la que pasas
                else if (rPest.Count > 1)
                    destino = e.X < rPest[0].X ? 0 : e.X >= rPest[rPest.Count - 1].Right ? rPest.Count - 1 : rPest.FindIndex(r => e.X >= r.X && e.X < r.Right);
                if (destino >= 0 && destino != arrastrando) { v.MoverPestana(arrastrando, destino); arrastrando = destino; Invalidate(); }
                Cursor = Cursors.Default;
                return;
            }
        }
        string z = Zona(e.Location);
        if (z != zonaRaton) { zonaRaton = z; Invalidate(); }
        Cursor = z == "dir" ? Cursors.IBeam : Cursors.Default;
        // Imán: dentro del círculo el cursor desaparece; se ve la porción clavada
        bool enCirculo = Circulo && Config.Iman && z != null && (z == "mas" || z.StartsWith("tab:"));
        if (enCirculo && !cursorOculto) { cursorOculto = true; Cursor.Hide(); }
        else if (!enCirculo) MostrarCursor();

        // En modo círculo, el nombre de la pestaña aparece al pasar por su porción
        string texto = null;
        if (Circulo && z != null && z.StartsWith("tab:"))
        {
            int i = int.Parse(z.Substring(4));
            if (i < v.Pestanas.Count) texto = v.Pestanas[i].Titulo;
        }
        else if (Circulo && z == "mas") texto = "Nueva pestaña";
        if (texto != avisoActual)
        {
            avisoActual = texto;
            if (texto == null) aviso.Hide(this);
            else
            {
                // Se quita solo a los 2,5 s, y también en cuanto el ratón sale de la barra (antes se quedaba pegado encima de la web)
                var en = new Point(e.X + Tema.P(14), e.Y + Tema.P(18));
                if (cursorOculto) en = new Point(rCirculo.Right + Tema.P(6), rCirculo.Y + rCirculo.Height / 2); // junto al círculo
                aviso.Show(texto, this, en.X, en.Y, 2500);
                vigilaAviso.Start();
            }
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        MostrarCursor();
        iman = -1;
        zonaRaton = null;
        if (avisoActual != null) { avisoActual = null; aviso.Hide(this); }
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z == null) return;
        if (v.Bloqueado && z != "cerrar" && z != "min" && z != "max" && z != "actualizar") return;
        if (e.Button == MouseButtons.Middle && (z.StartsWith("tab:") || z.StartsWith("x:")))
        { v.CerrarPestana(int.Parse(z.Substring(z.IndexOf(':') + 1))); return; }
        if (e.Button == MouseButtons.Right && z.StartsWith("tab:")) { MostrarCursor(); v.MenuPestana(int.Parse(z.Substring(4)), this, e.Location); return; }
        if (e.Button != MouseButtons.Left) return;
        zonaPulsada = z;
        if (z.StartsWith("tab:")) { arrastrando = int.Parse(z.Substring(4)); xInicio = e.X; yInicio = e.Y; moviendo = false; v.Activar(arrastrando); }
        else if (z == "dir") { Dir.Focus(); }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        string z = Zona(e.Location), p = zonaPulsada;
        zonaPulsada = null;
        bool soltada = moviendo;
        int cual = arrastrando;
        arrastrando = -1; moviendo = false;
        SoltarFantasma();
        Invalidate();
        if (soltada)
        {
            // Terminó de arrastrar. Si la soltaste fuera de la ventana o bajando a la web, se va a otra ventana (como en Chrome)
            Cursor = Cursors.Default;
            var c = Cursor.Position;
            bool lejos = !v.Bounds.Contains(c) || e.Y > Height + Tema.P(50) || e.Y < -Tema.P(40);
            if (lejos && cual >= 0) v.SacarPestana(cual, c);
            return;
        }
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
        else if (z == "tuerca") v.AlternarAjustes();
        else if (z == "descargas") v.MostrarDescargas(true);
        else if (z == "extensiones") v.MostrarMenuExtensiones();
        else if (z == "menu") v.MostrarMenu(this, new Point(rMenu.Right, rMenu.Bottom + Tema.P(4)));
    }

    // Punto bajo el botón de descargas, donde cuelga su panel
    public Point PuntoDescargas { get { var r = rDescargas.IsEmpty ? rTuercaBar : rDescargas; return PointToScreen(new Point(r.Right + Tema.P(8), r.Bottom + Tema.P(6))); } }

    // Punto bajo el puzle, donde cuelga la lista de extensiones (y sus ventanitas)
    public Point PuntoExtensiones { get { return PointToScreen(new Point(rExtensiones.Right + Tema.P(8), rExtensiones.Bottom + Tema.P(6))); } }

    // Punto bajo la tuerca de la barra, donde cuelga el desplegable de Configuración
    public Point PuntoTuerca { get { return new Point(rTuercaBar.Right, rTuercaBar.Bottom + Tema.P(6)); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int h = AltoPestanas;

        using (var b = new SolidBrush(Tema.Titulo)) g.FillRectangle(b, 0, 0, Width, h);
        using (var b = new SolidBrush(Tema.Barra)) g.FillRectangle(b, 0, h, Width, Alto - h);
        if (Circulo)
        {
            // Modo círculo: la franja de arriba y la barra no se cortan en seco, se funden poco a poco
            int f = Tema.P(22);
            var rg = new Rectangle(0, h - f, Width, f * 2);
            using (var b = new LinearGradientBrush(new Rectangle(0, rg.Y - 1, Width, rg.Height + 2), Tema.Titulo, Tema.Barra, LinearGradientMode.Vertical))
            {
                var mezcla = new Blend { Positions = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }, Factors = new[] { 0f, 0.1f, 0.5f, 0.9f, 1f } };
                b.Blend = mezcla;
                g.FillRectangle(b, rg);
            }
        }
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

            int ic = Tema.P(16);
            var ri = new Rectangle(r.X + Tema.P(14), r.Y + (r.Height - ic) / 2, ic, ic);
            Logos.Dibujar(g, t.Icono ?? Tema.Logo, ri);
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

        if (Circulo) PintarCirculo(g);

        // + nueva pestaña (en modo círculo está en el centro del círculo)
        if (!Circulo && zonaRaton == "mas") Tema.Circulo(g, rMas, rMas.Width, zonaPulsada == "mas" ? Tema.Presion : Tema.Hover);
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

        Boton(g, "tuerca", rTuercaBar, "", true);
        if (!rDescargas.IsEmpty) PintarDescargas(g);
        if (!rExtensiones.IsEmpty) Boton(g, "extensiones", rExtensiones, "\uEA86", true);
        Boton(g, "menu", rMenu, "", true);
    }

    // Botón de descargas: flecha, anillo azul con el progreso y un punto si hay una terminada sin ver
    void PintarDescargas(Graphics g)
    {
        var r = rDescargas;
        Boton(g, "descargas", r, "\uE896", true);
        if (Descargas.Bajando)
        {
            float k = Descargas.Progreso;
            var ra = new RectangleF(r.X + Tema.P(5), r.Y + Tema.P(5), r.Width - Tema.P(10), r.Height - Tema.P(10));
            using (var p = new Pen(Color.FromArgb(50, Descargas.Azul), Tema.P(2.2f))) g.DrawEllipse(p, ra);
            using (var p = new Pen(Descargas.Azul, Tema.P(2.2f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(p, ra, -90, k < 0 ? 90 : Math.Max(6, k * 360));
        }
        else if (Descargas.SinVer)
        {
            int d = Tema.P(8);
            using (var b = new SolidBrush(Descargas.Azul)) g.FillEllipse(b, r.Right - Tema.P(9) - d / 2, r.Y + Tema.P(6), d, d);
        }
    }

    void Boton(Graphics g, string zona, Rectangle r, string glifo, bool activo)
    {
        if (activo && zonaRaton == zona) Tema.Circulo(g, r, r.Width, zonaPulsada == zona ? Tema.Presion : Tema.Hover);
        Tema.Glifo(g, glifo, Tema.Iconos, r, activo ? Tema.Icono : Tema.Apagado);
    }

    // ── Modo círculo: pestañas como porciones de una pizza ──
    void PintarCirculo(Graphics g)
    {
        int n = v.Pestanas.Count;
        if (n == 0) return;
        var c = Centro;
        float r = Radio, rc = RadioCentro;
        var caja = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        float paso = 360f / n;

        for (int i = 0; i < n; i++)
        {
            float inicio = -90 + i * paso;
            bool activa = i == v.Activa, encima = zonaRaton == "tab:" + i;
            using (var path = new GraphicsPath())
            {
                if (n == 1) path.AddEllipse(caja);
                else path.AddPie(caja.X, caja.Y, caja.Width, caja.Height, inicio, paso);
                using (var b = new SolidBrush(activa ? Tema.Caja : Tema.Direccion)) g.FillPath(b, path);
                if (encima && !activa) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            }
            // La porción activa lleva un arco en su borde
            if (activa && n > 1)
                using (var p = new Pen(Tema.Icono, Tema.P(2.5f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float m = Tema.P(1.5f);
                    g.DrawArc(p, new RectangleF(caja.X + m, caja.Y + m, caja.Width - m * 2, caja.Height - m * 2), inicio + 6, paso - 12);
                }
        }

        // Cortes entre porciones: no son una raya seca, se funden poco a poco con la porción de cada lado
        // (el mismo degradado suave que une la franja de las pestañas con la barra)
        if (n > 1)
        {
            var est = g.Save();
            using (var circ = new GraphicsPath()) { circ.AddEllipse(caja); g.SetClip(circ, CombineMode.Intersect); }
            float w = Tema.P(9);
            var colores = new[] { Color.FromArgb(0, Tema.Barra), Color.FromArgb(25, Tema.Barra), Color.FromArgb(128, Tema.Barra),
                Tema.Barra, Color.FromArgb(128, Tema.Barra), Color.FromArgb(25, Tema.Barra), Color.FromArgb(0, Tema.Barra) };
            var posiciones = new[] { 0f, 0.125f, 0.25f, 0.5f, 0.75f, 0.875f, 1f };
            for (int i = 0; i < n; i++)
            {
                double a = (-90 + i * paso) * Math.PI / 180;
                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a), nx = -dy * w / 2, ny = dx * w / 2;
                var p1 = new PointF(c.X - nx, c.Y - ny);
                var p2 = new PointF(c.X + nx, c.Y + ny);
                var pts = new[] { p1, p2, new PointF(p2.X + dx * (r + 2), p2.Y + dy * (r + 2)), new PointF(p1.X + dx * (r + 2), p1.Y + dy * (r + 2)) };
                using (var b = new LinearGradientBrush(p1, p2, colores[0], colores[0]))
                {
                    b.InterpolationColors = new ColorBlend { Colors = colores, Positions = posiciones };
                    b.WrapMode = WrapMode.TileFlipXY;
                    g.FillPolygon(b, pts);
                }
            }
            g.Restore(est);
        }
        using (var p = new Pen(Tema.BordeCaja)) g.DrawEllipse(p, caja);

        // Icono de cada pestaña en el centro de su porción, sin fondo (más pequeños si hay muchas)
        float ic = n <= 6 ? Tema.P(15) : n <= 10 ? Tema.P(12) : n <= 16 ? Tema.P(10) : 0;
        if (ic > 0)
        {
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            for (int i = 0; i < n; i++)
            {
                var t = v.Pestanas[i];
                double a = (-90 + (i + 0.5) * paso) * Math.PI / 180;
                float dist = (r + rc) / 2f + Tema.P(n == 1 ? 2 : 1);
                float cx = c.X + (float)Math.Cos(a) * dist, cy = c.Y + (float)Math.Sin(a) * dist;
                float tam = ic;
                if (cursorOculto && zonaRaton == "tab:" + i)
                {
                    // Imán: la porción clavada lleva un aro y su icono crece un poco
                    tam = ic * 1.18f;
                    float ra = tam * 0.95f;
                    using (var p = new Pen(Tema.Icono, Tema.P(1.8f))) g.DrawEllipse(p, cx - ra, cy - ra, ra * 2, ra * 2);
                }
                Logos.Dibujar(g, t.Icono ?? Tema.Logo, new RectangleF(cx - tam / 2f, cy - tam / 2f, tam, tam));
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }

        // Centro: botón "+"
        var rCentro = new RectangleF(c.X - rc, c.Y - rc, rc * 2, rc * 2);
        using (var b = new SolidBrush(Tema.Barra)) g.FillEllipse(b, rCentro);
        if (zonaRaton == "mas") using (var b = new SolidBrush(zonaPulsada == "mas" ? Tema.Presion : Tema.Hover)) g.FillEllipse(b, rCentro);
        using (var p = new Pen(cursorOculto && zonaRaton == "mas" ? Tema.Icono : Tema.BordeCaja, cursorOculto && zonaRaton == "mas" ? Tema.P(1.8f) : 1)) g.DrawEllipse(p, rCentro);
        Tema.Glifo(g, "", Tema.IconosPeq, Rectangle.Round(rCentro), Tema.Icono);

        // Título de la pestaña activa, junto a las flechas
        TextRenderer.DrawText(g, v.Actual.Titulo, Tema.Letra, rTitulo, Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

// ───────────────────────── Pantalla de inicio (nativa: no usa el motor web) ─────────────────────────
// La pestaña que va pegada al ratón mientras la arrastras: con su logo y su título, como una pestaña de verdad
class FantasmaPestana : Form
{
    readonly Pestana t;
    public FantasmaPestana(Pestana pestana)
    {
        t = pestana;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Tema.Barra;
        Opacity = 0.94;
        int ancho = Math.Min(Tema.P(240), Math.Max(Tema.P(150), TextRenderer.MeasureText(t.Titulo ?? "", Tema.Letra).Width + Tema.P(62)));
        Size = new Size(ancho, Tema.P(40));
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    // Sin foco, fuera de Alt-Tab, con sombra y dejando pasar el ratón
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.ExStyle |= 0x08000000 | 0x80 | 0x20; return cp; }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4); } catch { }
    }

    // Se coloca con el ratón agarrando la pestaña por la izquierda, como en Chrome
    public void Seguir()
    {
        var c = Cursor.Position;
        Location = new Point(c.X - Tema.P(24), c.Y - Height / 2);
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var p = new Pen(Tema.Linea)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        int ic = Tema.P(16);
        Logos.Dibujar(g, t.Icono ?? Tema.Logo, new Rectangle(Tema.P(14), (Height - ic) / 2, ic, ic));
        TextRenderer.DrawText(g, t.Titulo, Tema.Letra, new Rectangle(Tema.P(40), 0, Width - Tema.P(52), Height), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

class Inicio : Control
{
    public readonly TextBox Busca = new TextBox();
    public readonly TextBox Pregunta = new TextBox();
    readonly Charla charla = new Charla();
    public event Action<string> Buscar;
    public bool GeminiAbierto { get; private set; }
    Rectangle rCaja, rFlecha, rGemini, rTuerca, rHistorial, rCuentas, rCajaG, rEnviarG, rNuevaG, rCharla;
    // Al acabar el tutorial: globo que señala el botón de cuentas (se quita con cualquier clic)
    public bool AvisoCuentas;
    Rectangle rAviso;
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
        charla.Fondo = () => fondo; // deja ver el fondo azul de la página principal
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
        if (AvisoCuentas)
        {
            AvisoCuentas = false;
            Invalidate();
            if (rAviso.Contains(e.Location)) { v.AbrirCuentas(); return; } // pulsar el globo también lleva a Cuentas
        }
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
            TextRenderer.DrawText(g, "Hydrogen", Tema.LetraTitulo, new Rectangle(0, rCaja.Y - Tema.P(66), Width, Tema.P(30)), Tema.Texto,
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
        if (AvisoCuentas) PintarAvisoCuentas(g);
    }

    void PintarAvisoCuentas(Graphics g)
    {
        Color acento = Tema.Oscuro ? Color.FromArgb(138, 180, 248) : Color.FromArgb(11, 87, 208);
        Color letra = Tema.Oscuro ? Color.FromArgb(20, 20, 20) : Color.White;
        // Aro alrededor del botón de cuentas
        var aro = Rectangle.Inflate(rCuentas, Tema.P(5), Tema.P(5));
        using (var p = new Pen(acento, Tema.P(2.5f))) g.DrawEllipse(p, aro);
        // Globo encima, con un pico que apunta al botón
        int w = Tema.P(270), h = Tema.P(78), pico = Tema.P(10);
        int cx = rCuentas.X + rCuentas.Width / 2;
        int x = Math.Max(Tema.P(10), Math.Min(Width - w - Tema.P(10), cx - w / 2));
        rAviso = new Rectangle(x, aro.Y - Tema.P(8) - pico - h, w, h);
        Tema.PintarSombra(g, rAviso, Tema.P(14));
        using (var path = Tema.Redondo(rAviso, Tema.P(14), false))
        using (var b = new SolidBrush(acento))
        {
            g.FillPath(b, path);
            g.FillPolygon(b, new[] { new Point(cx - pico, rAviso.Bottom - 1), new Point(cx + pico, rAviso.Bottom - 1), new Point(cx, rAviso.Bottom + pico) });
        }
        using (var f = new Font(Tema.Letra, FontStyle.Bold))
            TextRenderer.DrawText(g, "Añade tu cuenta aquí", f, new Rectangle(rAviso.X + Tema.P(16), rAviso.Y + Tema.P(12), w - Tema.P(32), Tema.P(22)), letra, TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, "Entra con Google para tener tus sesiones, contraseñas y perfiles.", Tema.LetraPeq,
            new Rectangle(rAviso.X + Tema.P(16), rAviso.Y + Tema.P(36), w - Tema.P(32), Tema.P(36)), letra, TextFormatFlags.WordBreak);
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
            if (ico != null) Logos.Dibujar(g, ico, ri);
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
        "*youtube.com/api/stats/ads*", "*youtube.com/ptracking*", "*imasdk.googleapis.com*",
        // Rastreo de X/Twitter: manda un informe de cada cosa que haces y ves (cientos de peticiones)
        "*/1.1/jot/*", "*ads-twitter.com*", "*analytics.twitter.com*", "*ads-api.x.com*", "*ads-api.twitter.com*",
        // Rastreadores y anuncios comunes en otras webs
        "*scorecardresearch.com*", "*hotjar.com*", "*clarity.ms*", "*amazon-adsystem.com*", "*taboola.com*",
        "*outbrain.com*", "*criteo.com*", "*criteo.net*", "*adnxs.com*", "*quantserve.com*",
        // Redes de anuncios (subastas, banners, pop-ups, vídeo) y medición de anuncios
        "*.pubmatic.com/*", "*.rubiconproject.com/*", "*.openx.net/*", "*.adsrvr.org/*", "*.casalemedia.com/*",
        "*.smartadserver.com/*", "*.teads.tv/*", "*.moatads.com/*", "*.yieldmo.com/*", "*.sharethrough.com/*",
        "*.3lift.com/*", "*.indexww.com/*", "*.adform.net/*", "*.bidswitch.net/*", "*.zemanta.com/*",
        "*.mgid.com/*", "*.revcontent.com/*", "*.propellerads.com/*", "*.popads.net/*", "*.popcash.net/*",
        "*.exoclick.com/*", "*.juicyads.com/*", "*.adsterra.com/*", "*.hilltopads.net/*", "*.trafficjunky.net/*",
        "*.doubleverify.com/*", "*.adsafeprotected.com/*", "*.serving-sys.com/*", "*.flashtalking.com/*",
        "*.innovid.com/*", "*.spotxchange.com/*", "*.springserve.com/*", "*.gumgum.com/*", "*.33across.com/*",
        "*.lijit.com/*", "*.sovrn.com/*", "*.contextweb.com/*", "*.adcolony.com/*", "*.applovin.com/*",
        "*.advertising.com/*", "*.ads.yahoo.com/*", "*.media.net/*", "*.adition.com/*", "*.seedtag.com/*",
        "*.richaudience.com/*", "*.yieldlove.com/*", "*.adkernel.com/*", "*.sonobi.com/*", "*.e-planning.net/*",
        // Píxeles de seguimiento de anuncios de redes sociales
        "*connect.facebook.net/*/fbevents.js*", "*analytics.tiktok.com/*", "*ads.linkedin.com/*", "*ct.pinterest.com/*",
        "*bat.bing.com/*", "*static.ads-twitter.com/*"
    };

    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    public bool Maximizada { get { return IsHandleCreated && IsZoomed(Handle); } }

    public const string Nombre = "Hydrogen";
    // Invitación al servidor de Discord de Halo (novedades). Vacío = no se muestra.
    public const string Discord = "";

    public void AbrirDiscord() { if (Discord.Length > 0) AbrirUrl(Discord, true); }
    // Repositorio de GitHub donde se publican las versiones (Releases). El archivo publicado se llama "Halo.exe".
    public const string Repo = "ok2iatool-coder/hydrogen-browser";   // antes "halo-browser" (GitHub redirige el nombre viejo)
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
                w.Headers[System.Net.HttpRequestHeader.UserAgent] = "HydrogenBrowser/" + Version;
                json = await w.DownloadStringTaskAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
            }
            var d = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            Version nueva;
            if (!Version.TryParse(((d["tag_name"] as string) ?? "").TrimStart('v', 'V'), out nueva) || nueva <= Version) return;
            string url = null, urlFirma = null;
            foreach (var a in (System.Collections.IEnumerable)d["assets"])
            {
                var asset = a as Dictionary<string, object>;
                if (asset == null) continue;
                if (string.Equals(asset["name"] as string, "Halo.exe", StringComparison.OrdinalIgnoreCase)) url = asset["browser_download_url"] as string;
                if (string.Equals(asset["name"] as string, "Halo.exe.firma", StringComparison.OrdinalIgnoreCase)) urlFirma = asset["browser_download_url"] as string;
            }
            if (url == null || urlFirma == null) return;   // sin firma no se instala nada
            // ¿Ya está descargada esa versión?
            if (File.Exists(ExeNuevo))
            {
                Version ya;
                if (Version.TryParse(System.Diagnostics.FileVersionInfo.GetVersionInfo(ExeNuevo).FileVersion ?? "", out ya) && ya >= nueva) return;
            }
            string tmp = ExeNuevo + ".descarga", firma;
            using (var w = new System.Net.WebClient())
            {
                w.Headers[System.Net.HttpRequestHeader.UserAgent] = "HydrogenBrowser/" + Version;
                firma = await w.DownloadStringTaskAsync(urlFirma);
                await w.DownloadFileTaskAsync(url, tmp);
            }
            // Seguridad: solo vale si está firmado con nuestra clave (aunque alguien entrara en el GitHub, no podría colar otro programa)
            if (!FirmaValida(File.ReadAllBytes(tmp), firma)) { File.Delete(tmp); return; }
            // Comprobación: tiene que ser Halo y de esa versión
            var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(tmp);
            Version bajada;
            // (El nombre puede ser "Hydrogen" o el antiguo "Halo Browser": lo que de verdad vale es la firma de arriba)
            if ((vi.FileDescription != Nombre && vi.FileDescription != "Halo Browser") || !Version.TryParse(vi.FileVersion ?? "", out bajada) || bajada < nueva) { File.Delete(tmp); return; }
            File.Copy(tmp, ExeNuevo, true);
            File.Delete(tmp);
            File.SetLastWriteTimeUtc(ExeNuevo, DateTime.UtcNow); // más nuevo que el actual: sale "Actualizar"
            MirarVersion();
        }
        catch { }
    }

    void TomarPapel()
    {
        if (IsDisposed) return;
        Principal = true;
        Servidores.Cambio += (todos, nuevos) =>
        {
            if (IsDisposed || !Principal) return;
            inicio.Invalidate();
            if (!Config.AbrirLocalhost || Bloqueado) return;
            foreach (var srv in nuevos.Where(x => x.DeClaude))
                if (!Pestanas.Any(t => EsDelPuerto(t.Url, srv.Puerto))) NuevaPestana(srv.Url);
        };
        Servidores.CambiarVentana(this);
        vigilaVersion.Tick += (s, e) => MirarVersion();
        vigilaVersion.Start();
        MirarVersion();
        if (IsHandleCreated) AddClipboardFormatListener(Handle);
    }

    // Saca una pestaña a otra ventana: a la que haya bajo el ratón, o a una nueva
    public void SacarPestana(int i, Point donde)
    {
        if (Bloqueado || i < 0 || i >= Pestanas.Count) return;
        var t = Pestanas[i];
        string url = t.Url;
        var otra = Todas.FirstOrDefault(x => x != this && x.Visible && !x.Bloqueado && x.WindowState != FormWindowState.Minimized && x.Bounds.Contains(donde));
        if (otra != null) { otra.NuevaPestana(string.IsNullOrEmpty(url) ? null : url); otra.Activate(); }
        else if (Pestanas.Count > 1) Abrir(string.IsNullOrEmpty(url) ? null : url, donde);
        else return;   // es la única pestaña y no hay otra ventana debajo: se queda donde está
        if (Pestanas.Count > 1) CerrarPestana(Pestanas.IndexOf(t));
        else Close();  // era la única: la ventana se va con ella
    }

    // Clave pública de las actualizaciones. La privada está solo en el PC de quien publica (firma\actualizaciones.xml).
    const string ClaveModulo = "3mTf2QBCAotyCbce26cmJYNsM+fVypR5hphTSLHaxTE8RCmzIdJY1XIgMK+vSHOnBaF83x6GwKs+GIWif+Ygx8ntPJ8D9SPyrF4U+f6Qun4NdJlh/wd5A0qq6zFHWfB6rbKjDhgIB633CT7ZX188wWktqKrqvLCKdTcACfWZKlcDShGReq5eg8aXWlSElYsGraE0GMYSWLyMED/82cuqC1bpts709gYCkukJ2jyWRd+2/PHrJxey0yxJGbWC/N9t3y0+ehg5Fl5dALf/7m/Vl4kYZKTfvKG/VR7EVMvxEPwuF0W5EF4cdY5yt+2cSGS54GfYzRUFqxp8IhngW6o2oWtDzyYiBI/QncRJmubghEar19bjArdm//qAC5h6XzjlyxNvkjLY+41Ryloyx3RLKvKhda//ZsXPbWRQM4NRomtxk+majVRkaFxbFYEptYdKF4AfG4KeK64eRNJnGlXGagYlSov8y9A8DullSL25rWnqtbUcDEBFJSntGMKCTXbx";
    const string ClaveExponente = "AQAB";

    // ¿El archivo está firmado (RSA-SHA256) con nuestra clave?
    public static bool FirmaValida(byte[] datos, string firmaB64)
    {
        try
        {
            using (var rsa = new RSACng())
            {
                rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(ClaveModulo), Exponent = Convert.FromBase64String(ClaveExponente) });
                return rsa.VerifyData(datos, Convert.FromBase64String((firmaB64 ?? "").Trim()), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }
        catch { return false; }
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
            // Las pestañas de todas las ventanas (al volver quedan juntas en una)
            foreach (var t in Pestanas) l.Add("pestana=" + t.Url);
            foreach (var o in Todas.Where(x => x != this)) foreach (var t in o.Pestanas) if (!o.Bloqueado && !string.IsNullOrEmpty(t.Url)) l.Add("pestana=" + t.Url);
            File.WriteAllLines(Path.Combine(datos, "restaurar.txt"), l);
            // La versión nueva espera a que este se cierre, se copia encima y se abre
            var inst = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ExeNuevo,
                "--instalar " + System.Diagnostics.Process.GetCurrentProcess().Id + " " + token) { UseShellExecute = false });
            AllowSetForegroundWindow(inst.Id); // para que la ventana nueva salga delante, como la de ahora
        }
        catch { Actualizando = false; cab.Invalidate(); return; }
        foreach (var o in Todas.Where(x => x != this).ToList()) o.Close();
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

    // ── Varias ventanas ──
    // La primera es la "principal": vigila actualizaciones, servidores locales y el portapapeles.
    // Las demás (al sacar una pestaña o con Ctrl+N) comparten el mismo motor, cuentas y sesiones.
    public static readonly List<Ventana> Todas = new List<Ventana>();
    readonly bool secundaria;
    readonly string urlInicial;
    public bool Principal { get; private set; }

    public static Ventana Abrir(string url, Point? donde)
    {
        var w = new Ventana(url, donde);
        w.Show();
        w.Activate();
        return w;
    }

    public Ventana() : this(null, null) { }

    public Ventana(string url, Point? donde)
    {
        secundaria = Todas.Count > 0;
        urlInicial = url;
        Principal = !secundaria;
        Todas.Add(this);
        FormClosed += (s, e) =>
        {
            Todas.Remove(this);
            if (Todas.Count == 0) Application.ExitThread();
            else if (Principal) { Principal = false; Todas[0].TomarPapel(); }   // otra ventana pasa a ser la principal
        };
        var argv = Environment.GetCommandLineArgs();
        if (!secundaria && argv.Length > 2 && argv[1] == "--restaurar") restaurarToken = argv[2];
        Text = "Nueva pestaña - " + Nombre;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(Tema.P(1340), Tema.P(760));
        MinimumSize = new Size(Tema.P(500), Tema.P(300));
        KeyPreview = true;

        datos = Environment.GetEnvironmentVariable("NAV_DATOS");
        if (string.IsNullOrEmpty(datos)) datos = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NavegadorSimple");
        if (!secundaria) Claves.Copiar(Path.Combine(datos, "EBWebView")); // antes de arrancar el motor, que bloquea el archivo
        restaurar = secundaria ? null : LeerRestaurar();
        if (donde.HasValue)
        {
            // Ventana sacada de una pestaña: aparece donde la soltaste
            StartPosition = FormStartPosition.Manual;
            Size = new Size(Tema.P(1100), Tema.P(700));
            var area = Screen.FromPoint(donde.Value).WorkingArea;
            Location = new Point(Math.Max(area.X, Math.Min(donde.Value.X - Tema.P(60), area.Right - Width)),
                                 Math.Max(area.Y, Math.Min(donde.Value.Y - Tema.P(20), area.Bottom - Height)));
        }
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
        if (!secundaria)
        {
            primeraVez = !File.Exists(Path.Combine(datos, "ajustes.txt")) && !File.Exists(Path.Combine(datos, "perfiles.txt"));
            Config.Leer(datos);
            Perfiles.Leer(datos);
            Historial.Cargar(datos, Config.Perfil);
            Atajos.Cargar(datos);
            Portapapeles.Iniciar(datos);
            ClaveApi.Iniciar(datos);
        }
        FormClosing += (s, e) => CerrarConCuidado(e);
        Tema.Aplicar(LeerTema());
        BackColor = Tema.Barra;
        Icon = Tema.IconoVentana;   // el de la molécula, con todos sus tamaños (barra de tareas nítida)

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
            if (secundaria)
            {
                if (!string.IsNullOrEmpty(urlInicial)) Navegar(urlInicial);
                return;
            }
            // Servidores locales: se muestran en el inicio y los nuevos de Claude se abren solos
            Servidores.Cambio += (todos, nuevos) =>
            {
                if (IsDisposed || !Principal) return;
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
                foreach (var x in Pestanas) if (x != Actual) x.OcultaDesde = DateTime.Now;
                cab.Distribuir();
            }
            // Con PIN: se pide al abrir. La primera vez: bienvenida para elegir uno.
            else if (Perfiles.HayPin) Bloquear(null);
            else if (primeraVez) MostrarTutorial(); // la primera vez: tutorial de bienvenida (y al final, el PIN si lo quiere)
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && !args[1].StartsWith("--")) Navegar(args[1]);
#if PRUEBA
            Captura();
#endif
        };
        Deactivate += (s, e) =>
        {
            // Al irte a otro programa, Halo devuelve la memoria que no usa (la web que ves no se toca: iría a tirones al volver)
            var espera = new Timer { Interval = 3000 };
            espera.Tick += (s2, e2) => { espera.Stop(); espera.Dispose(); if (Form.ActiveForm == null) { ultimoRecorte = DateTime.MinValue; Recortar(); } };
            espera.Start();
            // Y si sigues en otro programa (jugando, por ejemplo), a los 10 s Halo pasa a segundo plano: cede procesador y memoria
            fueraDesde = DateTime.Now;
            var reposo = new Timer { Interval = 10000 };
            reposo.Tick += (s2, e2) => { reposo.Stop(); reposo.Dispose(); if (Form.ActiveForm == null) EntrarReposo(); };
            reposo.Start();
        };
        Activated += (s, e) => { fueraDesde = DateTime.MaxValue; SalirReposo(); RevisarMaximizada(); };
        Resize += (s, e) =>
        {
            var w = Actual.Web != null ? Actual.Web.CoreWebView2 : null;
            Servidores.Minimizado = WindowState == FormWindowState.Minimized;
            if (w != null) w.MemoryUsageTargetLevel = WindowState == FormWindowState.Minimized
                ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            if (WindowState == FormWindowState.Minimized)
            {
                // Minimizado: las pestañas que no ves se congelan ya (se duermen según los minutos elegidos)
                if (Config.Congelar) foreach (var t in Pestanas.ToList()) if (t != Actual) CongelarYa(t);
                // La web que se ve deja de dibujarse (0 de GPU), salvo si suena: la música sigue
                if (w != null && Actual.Web.Visible && !w.IsDocumentPlayingAudio) { Actual.Web.Visible = false; ocultaMinimizado = Actual; }
                bool ya = enReposo;
                EntrarReposo();
                if (ya) { var _ = DormitarActual(); }
                Recortar();
            }
            else if (ocultaMinimizado != null) DespertarActual();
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
        if (Todas.Any(x => x != this && !x.cerrandoMotor && !x.IsDisposed))
        {
            // Quedan otras ventanas: el motor sigue para ellas; esta solo guarda y suelta sus webs
            try { await Task.WhenAny(GuardarSesion(), Task.Delay(3000)); } catch { }
            QuitarMotorOculto();
            foreach (var t in Pestanas)
                if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
            motorCerrado = true;
            BeginInvoke((Action)Close);
            return;
        }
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
        if (!secundaria) AddClipboardFormatListener(Handle); // para guardar las imágenes que copies (Portapapeles)
        int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4);
        int oscuro = Tema.Oscuro ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref oscuro, 4);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0002 | 0x0001 | 0x0004);
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);

    // ── Maximizar sin quedar detrás de la barra de tareas ──
    // Windows a veces se queda creyendo que un monitor no tiene barra (p. ej. justo al salir de una pantalla completa)
    // y entonces la ventana maximizada se mete debajo. Halo mira él mismo dónde está la barra de ese monitor.
    [StructLayout(LayoutKind.Sequential)] struct MinMax { public Point Reservado, MaxTam, MaxPos, MinArrastre, MaxArrastre; }
    [StructLayout(LayoutKind.Sequential)] struct DatosBarra { public int Tam; public IntPtr Ventana; public uint Mensaje, Borde; public RECT Rect; public IntPtr Param; }
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref DatosBarra d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

    // Hueco útil de una pantalla: lo que dice Windows, MENOS el grosor de la barra de tareas de esa pantalla.
    // No se fía de Windows ni de que la barra esté visible: si Windows cree que hay algo a pantalla completa,
    // oculta la barra y da la pantalla entera como útil; entonces la ventana tapaba ese hueco y el error se repetía.
    static Rectangle AreaUtil(Screen pantalla)
    {
        var mon = pantalla.Bounds;
        var area = pantalla.WorkingArea;
        var d = new DatosBarra { Tam = Marshal.SizeOf(typeof(DatosBarra)) };
        int arriba = area.Top, abajo = area.Bottom, izq = area.Left, der = area.Right;
        if ((SHAppBarMessage(4, ref d).ToInt64() & 1) != 0)
        {
            // La barra se oculta sola: no ocupa sitio, pero se deja 1 píxel libre en su borde (como Chrome)
            // para que al llevar el ratón ahí la barra salga y luego se vuelva a esconder
            SHAppBarMessage(5, ref d); // ABM_GETTASKBARPOS: en qué borde está
            if (d.Borde == 0) izq = Math.Max(izq, mon.Left + 1);
            else if (d.Borde == 1) arriba = Math.Max(arriba, mon.Top + 1);
            else if (d.Borde == 2) der = Math.Min(der, mon.Right - 1);
            else abajo = Math.Min(abajo, mon.Bottom - 1);
            return Rectangle.FromLTRB(izq, arriba, der, abajo);
        }
        foreach (var clase in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, clase, null)) != IntPtr.Zero)
            {
                RECT r;
                if (!GetWindowRect(h, out r)) continue;
                var b = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                int grosor = Math.Min(b.Width, b.Height);
                if (grosor <= 0 || grosor > 200) continue;
                var centro = new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
                if (Screen.FromPoint(centro).Bounds != mon) continue; // es la barra de otra pantalla
                if (b.Width >= b.Height)
                {
                    if (centro.Y > mon.Top + mon.Height / 2) abajo = Math.Min(abajo, mon.Bottom - grosor);
                    else arriba = Math.Max(arriba, mon.Top + grosor);
                }
                else
                {
                    if (centro.X > mon.Left + mon.Width / 2) der = Math.Min(der, mon.Right - grosor);
                    else izq = Math.Max(izq, mon.Left + grosor);
                }
            }
        }
        return Rectangle.FromLTRB(izq, arriba, der, abajo);
    }

    // Dónde debe estar la ventana maximizada en esa pantalla (el hueco útil más los bordes invisibles)
    static Rectangle RectMaximizada(Screen pantalla)
    {
        var area = AreaUtil(pantalla);
        int bx = GetSystemMetrics(32) + GetSystemMetrics(92), by = GetSystemMetrics(33) + GetSystemMetrics(92);
        return new Rectangle(area.X - bx, area.Y - by, area.Width + bx * 2, area.Height + by * 2);
    }

    void AjustarMaximizada(IntPtr datos)
    {
        try
        {
            var mm = (MinMax)Marshal.PtrToStructure(datos, typeof(MinMax));
            var pantalla = Screen.FromHandle(Handle);
            var r = RectMaximizada(pantalla);
            var mon = pantalla.Bounds;
            mm.MaxPos = new Point(r.X - mon.Left, r.Y - mon.Top);
            mm.MaxTam = new Point(r.Width, r.Height);
            mm.MaxArrastre = new Point(Math.Max(mm.MaxArrastre.X, mm.MaxTam.X), Math.Max(mm.MaxArrastre.Y, mm.MaxTam.Y));
            Marshal.StructureToPtr(mm, datos, false);
        }
        catch { }
    }

    // Cada vez que Windows va a colocar la ventana maximizada (arrancar, maximizar, pasarla de pantalla,
    // cambiar la barra o la resolución…), se corrige ANTES de que se dibuje: nunca queda bajo la barra
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct PosVentana { public IntPtr Ventana, Detras; public int X, Y, Ancho, Alto; public uint Flags; }

    void CorregirPosicion(IntPtr datos)
    {
        try
        {
            var wp = (PosVentana)Marshal.PtrToStructure(datos, typeof(PosVentana));
            const uint SinTam = 0x0001, SinMover = 0x0002;
            if ((wp.Flags & (SinTam | SinMover)) == (SinTam | SinMover)) return; // solo cambia el orden: nada que corregir
            if ((wp.Flags & SinMover) == 0 && (wp.X <= -30000 || wp.Y <= -30000)) return; // minimizando: no tocar
            Screen pantalla;
            if ((wp.Flags & SinMover) == 0 && wp.Ancho > 0 && wp.Alto > 0)
                pantalla = Screen.FromRectangle(new Rectangle(wp.X, wp.Y, wp.Ancho, wp.Alto));
            else pantalla = Screen.FromHandle(Handle);
            var r = RectMaximizada(pantalla);
            wp.X = r.X; wp.Y = r.Y; wp.Ancho = r.Width; wp.Alto = r.Height;
            wp.Flags &= ~(SinTam | SinMover);
            Marshal.StructureToPtr(wp, datos, false);
        }
        catch { }
    }

    // Por si la barra cambia sin que la ventana se mueva: se comprueba y, si invade la barra, se recoloca
    public void RevisarMaximizada()
    {
        if (completa != null || !IsHandleCreated || !IsZoomed(Handle)) return;
        try
        {
            RECT a;
            if (!GetWindowRect(Handle, out a)) return;
            var r = RectMaximizada(Screen.FromHandle(Handle));
            if (a.Left == r.Left && a.Top == r.Top && a.Right == r.Right && a.Bottom == r.Bottom) return;
            SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x0004 | 0x0010); // NOZORDER | NOACTIVATE
        }
        catch { }
    }

    // ── Pantalla completa (la pide la web: el botón de pantalla completa de un vídeo) ──
    // La ventana pasa a ocupar el monitor entero, sin bordes ni título: así Windows esconde la barra de tareas,
    // igual que con Chrome. Al salir (Esc, el botón del vídeo, cambiar de pestaña) todo vuelve a como estaba.
    Pestana completa;
    bool antesMaximizada;
    Rectangle antesNormal;
    int antesEstilo;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);


    // Todo en un solo paso: la ventana no cambia de estado (si estaba maximizada, sigue maximizada): sin tirones.
    // (No congelar el dibujo con WM_SETREDRAW: deja la ventana "invisible" un instante y el motor web
    //  no se entera del tamaño nuevo; la web se quedaba desplazada hasta cambiar de pestaña.)
    void PantallaCompleta(Pestana t, bool si)
    {
        if (si == (completa != null)) return;
        const int Estilo = -16, Titulo = 0x00C00000, Borde = 0x00040000;
        const uint Cambio = 0x0020 | 0x0004 | 0x0010; // FRAMECHANGED | NOZORDER | NOACTIVATE
        var pantalla = Screen.FromHandle(Handle);
        try
        {
            if (si)
            {
                completa = t;
                CerrarDesplegable();
                cab.QuitarAviso();
                antesMaximizada = IsZoomed(Handle);
                antesNormal = Bounds;
                antesEstilo = GetWindowLong(Handle, Estilo);
                SetWindowLong(Handle, Estilo, antesEstilo & ~(Titulo | Borde));
                int sinEsquinas = 1; DwmSetWindowAttribute(Handle, 33, ref sinEsquinas, 4);
                cab.Visible = false;
                var b = pantalla.Bounds;
                SetWindowPos(Handle, IntPtr.Zero, b.X, b.Y, b.Width, b.Height, Cambio);
            }
            else
            {
                completa = null;
                SetWindowLong(Handle, Estilo, antesEstilo);
                int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4);
                cab.Visible = true;
                var r = antesNormal;
                if (antesMaximizada) r = RectMaximizada(pantalla); // vuelve a maximizada, justo encima de la barra
                SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Cambio);
            }
        }
        finally
        {
            cab.Invalidate();
        }
    }

    // Si te vas de la pestaña que está en pantalla completa (o se cierra), se sale
    void SalirPantallaCompleta()
    {
        if (completa == null) return;
        var t = completa;
        PantallaCompleta(t, false);
        if (t.Web != null && t.Web.CoreWebView2 != null && t.Web.CoreWebView2.ContainsFullScreenElement)
            try { var _ = t.Web.CoreWebView2.ExecuteScriptAsync("document.fullscreenElement&&document.exitFullscreen()"); } catch { }
    }

    protected override void WndProc(ref Message m)
    {
        // Ha cambiado el portapapeles: si fue copiando en el navegador (está delante) y es una imagen, se guarda
        if (m.Msg == 0x031D && Form.ActiveForm != null)
        {
            var espera = new Timer { Interval = 200 };
            espera.Tick += (s, e) => { espera.Stop(); espera.Dispose(); Portapapeles.Comprobar(); };
            espera.Start();
        }
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero && completa != null) { m.Result = IntPtr.Zero; return; } // pantalla completa: todo es contenido
        if (m.Msg == 0x46 && completa == null && IsZoomed(Handle) && !IsIconic(Handle)) // WM_WINDOWPOSCHANGING: maximizada, siempre en su hueco
        {
            CorregirPosicion(m.LParam);
            base.WndProc(ref m);
            return;
        }
        if ((m.Msg == 0x001A || m.Msg == 0x007E || m.Msg == 0x02E0) && IsHandleCreated) // cambian la barra, la resolución o el DPI
            BeginInvoke((Action)RevisarMaximizada);
        if (m.Msg == 0x24 && completa == null) // WM_GETMINMAXINFO: maximizada, justo hasta la barra de tareas
        {
            base.WndProc(ref m);
            AjustarMaximizada(m.LParam);
            return;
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
        if (m.Msg == 0x84 && completa != null) { m.Result = (IntPtr)1; return; } // pantalla completa: ni arrastrar ni bordes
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
        t.Dormida = null;
    }

    public void NuevaPestana(string url)
    {
        if (Bloqueado) return;
        Pestanas.Add(new Pestana());
        Activar(Pestanas.Count - 1);
        if (url != null) Navegar(url);
    }

    // ── Frenar vídeos automáticos (Configuración) ──
    async void AplicarFreno(Pestana t)
    {
        if (t.Web == null || t.Web.CoreWebView2 == null) return;
        var w = t.Web.CoreWebView2;
        try
        {
            if (t.FrenoId != null) { w.RemoveScriptToExecuteOnDocumentCreated(t.FrenoId); t.FrenoId = null; }
            t.FrenoId = await w.AddScriptToExecuteOnDocumentCreatedAsync(Freno.Script(Config.Videos));
            // En la página que ya está abierta se cambia al momento
            await w.ExecuteScriptAsync("window.__haloFreno&&(__haloFreno.on=" + (Config.Videos ? "true" : "false") + ")");
        }
        catch { }
    }

    async void AplicarAnuncios(Pestana t)
    {
        if (t.Web == null || t.Web.CoreWebView2 == null) return;
        var w = t.Web.CoreWebView2;
        try
        {
            if (t.AnunciosId != null) { w.RemoveScriptToExecuteOnDocumentCreated(t.AnunciosId); t.AnunciosId = null; }
            t.AnunciosId = await w.AddScriptToExecuteOnDocumentCreatedAsync(Anuncios.Script(Config.Bloquear));
            await w.ExecuteScriptAsync("window.__haloAnuncios&&__haloAnuncios.cambiar&&__haloAnuncios.cambiar(" + (Config.Bloquear ? "true" : "false") + ")");
        }
        catch { }
    }

    public void CambiarBloqueo(bool si)
    {
        Config.Bloquear = si;
        Config.Guardar();
        foreach (var t in Pestanas) AplicarAnuncios(t);
    }

    public void CambiarFreno(bool si)
    {
        Config.Videos = si;
        Config.Guardar();
        foreach (var t in Pestanas) AplicarFreno(t);
    }

    void OcultarLasDemas(Pestana actual)
    {
        foreach (var p in Pestanas)
        {
            if (p == actual || p.Web == null || !p.Web.Visible) continue;
            if (p == ocultaMinimizado) continue;
            p.OcultaDesde = DateTime.Now;
            p.Web.Visible = false;
            if (p.Web.CoreWebView2 != null)
                p.Web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            // Al segundo de dejarla se congela (o se duerme, si está elegido "Al momento")
            if (Config.Congelar)
            {
                var antes = p;
                var espera = new Timer { Interval = 1000 };
                espera.Tick += (s, e) => { espera.Stop(); espera.Dispose(); CongelarYa(antes); };
                espera.Start();
            }
        }
    }

    public void Activar(int i)
    {
        if (i < 0 || i >= Pestanas.Count) return;
        OcultarPaneles();
        if (completa != null && completa != Pestanas[i]) SalirPantallaCompleta();
        Activa = i;
        var t = Actual;
        // Se ocultan TODAS las demás, no solo "la de antes": al abrir o cerrar pestañas las posiciones se mueven
        // y una web podía quedarse visible detrás, dibujándose sin parar y sin poder congelarse
        OcultarLasDemas(t);
        t.OcultaDesde = DateTime.MaxValue;
        // Pestaña dormida: se vuelve a abrir su web
        if (t.Web == null && t.Dormida != null) AbrirEnPestana(t, t.Dormida);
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
        bool eraActiva = i == Activa;
        if (completa == t) PantallaCompleta(t, false);
        if (t.Web != null) { contenido.Controls.Remove(t.Web); t.Web.Dispose(); t.Web = null; }
        Pestanas.RemoveAt(i);
        foreach (var x in Pestanas) if (x.Abridora == t) x.Abridora = null;
        if (Pestanas.Count == 0) Pestanas.Add(new Pestana());
        int nueva = i < Activa ? Activa - 1 : Math.Min(Activa, Pestanas.Count - 1);
        // Si la cerrada se abrió desde otra pestaña (p. ej. "Iniciar sesión"), se vuelve a esa, como en Chrome
        if (eraActiva && t.Abridora != null && Pestanas.Contains(t.Abridora)) nueva = Pestanas.IndexOf(t.Abridora);
        Activa = -1;
        Activar(nueva);
    }

    // ── Motor web: solo se crea cuando hace falta ──
    public Task Preparar()
    {
        if (preparando == null) preparando = CrearEntorno();
        return preparando;
    }

    static Task<CoreWebView2Environment> entornoComun;   // un solo motor para todas las ventanas

    async Task CrearEntorno()
    {
        if (entornoComun == null) entornoComun = CrearEntornoComun(datos);
        entorno = await entornoComun;
    }

    static async Task<CoreWebView2Environment> CrearEntornoComun(string datos)
    {
        string flags = "--disable-sync --disable-background-networking " +
            "--disable-component-update --disable-default-apps --disable-breakpad " +
            // (Con menos procesos, sin la caché de "Atrás" o con un proceso por web gastaba algo menos,
            //  pero iba lento o fallaban los inicios de sesión en pestaña nueva.)
            "--renderer-process-limit=4 " +
            "--disable-features=Translate,msEdgeShoppingAssistant,msWebOOUI" +
            // Sin web de "reserva" precargada (un proceso entero esperando por si abres otra web)
            ",SpareRendererForSitePerProcess" +
            // Sin precargar en secreto páginas que quizá abras (gastan RAM y CPU aunque no las abras)
            ",Prerender2" +
            // Sin descargas ni cálculos de fondo que Halo no usa (modelos de "optimización", autorrelleno en la nube, enviar a TV)
            ",OptimizationGuideModelDownloading,OptimizationHintsFetching,OptimizationTargetPrediction,AutofillServerCommunication,MediaRouter" +
            // Sesiones atadas al equipo (Google): en este motor a veces no se renuevan al reabrir y cierran la sesión
            ",DeviceBoundSessions,EnableBoundSessionCredentials,EnableBoundSessionCredentialsSoftwareKeysForManualTesting";
        string puerto = Environment.GetEnvironmentVariable("NAV_PUERTO");
        if (!string.IsNullOrEmpty(puerto)) flags += " --remote-debugging-port=" + puerto;
        return await CoreWebView2Environment.CreateAsync(null, datos,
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

    // Google "Modo IA" (udm=50): la respuesta de Gemini con sus fuentes, en la propia página de Google
    public static string UrlModoIA(string texto)
    {
        return "https://www.google.com/search?udm=50&q=" + Uri.EscapeDataString(texto.Trim());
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
        // Una pregunta va a Google en "Modo IA": responde Gemini dentro de Google, como en Chrome
        string url = Config.Gemini && EsPregunta(texto) ? UrlModoIA(texto) : Resolver(texto);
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
        var abridora = Actual;
        abridora.Abriendo = true;
        string uri = e.Uri;
        try
        {
            var t = new Pestana { Abridora = abridora };
            Pestanas.Add(t);
            Activar(Pestanas.Count - 1);
            // La pestaña nueva queda unida a la web que la abrió: así funcionan los inicios de sesión
            if (await CrearWeb(t))
            {
                try { e.NewWindow = t.Web.CoreWebView2; }
                catch { if (uri != null && (uri.StartsWith("http://") || uri.StartsWith("https://"))) t.Web.CoreWebView2.Navigate(uri); }
                t.Web.Focus();
                // Por si el motor no llega a cargar nada en la pestaña nueva: se abre la dirección pedida
                var vigila = new Timer { Interval = 4000 };
                vigila.Tick += (s, a) =>
                {
                    vigila.Stop(); vigila.Dispose();
                    if (Pestanas.Contains(t) && t.Web != null && t.Web.CoreWebView2 != null && !string.IsNullOrEmpty(uri) &&
                        (uri.StartsWith("http://") || uri.StartsWith("https://")) &&
                        (string.IsNullOrEmpty(t.Web.CoreWebView2.Source) || t.Web.CoreWebView2.Source == "about:blank"))
                        t.Web.CoreWebView2.Navigate(uri);
                };
                vigila.Start();
            }
        }
        catch { }
        finally { aplazar.Complete(); abridora.Abriendo = false; }
    }

    void Configurar(Pestana t)
    {
        var w = t.Web.CoreWebView2;
        t.Web.GotFocus += (s, e) => CerrarDesplegable(); // pulsar en la web cierra el desplegable de Configuración
        // Pantalla completa de vídeos (YouTube, Twitch…): como en Chrome, solo el vídeo, sin pestañas ni barra de tareas
        w.ContainsFullScreenElementChanged += (s, e) => { if (t == Actual || completa == t) PantallaCompleta(t, w.ContainsFullScreenElement); };
        var a = w.Settings;
        a.IsStatusBarEnabled = false;
        // Contraseñas y correos: el motor los guarda cifrados en tu PC y los rellena solo
        a.IsPasswordAutosaveEnabled = Config.Contrasenas;
        a.IsGeneralAutofillEnabled = Config.Contrasenas;
        w.Profile.PreferredColorScheme = Tema.Oscuro ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;

        foreach (var patron in Bloqueados) w.AddWebResourceRequestedFilter(patron, CoreWebView2WebResourceContext.All);
        w.WebResourceRequested += (s, e) => { if (Config.Bloquear) e.Response = entorno.CreateWebResourceResponse(null, 204, "No Content", ""); };

        w.NewWindowRequested += (s, e) => VentanaNueva(e);
        w.DownloadStarting += (s, e) => EmpezarDescarga(e);
        // "Buscar en Google" al seleccionar texto: botoncito en la web y opción en el clic derecho
        w.DOMContentLoaded += (s, e) =>
        {
            try { w.ExecuteScriptAsync(ScriptSeleccion()); } catch { }
            if (t.Traducida) try { w.ExecuteScriptAsync("window.__haloTr&&__haloTr.activar()"); } catch { }
        };
        // Adjuntar archivos estilo Opera GX: se inyecta antes que los scripts de la web
        try { var _ = w.AddScriptToExecuteOnDocumentCreatedAsync(Adjuntar.Script); } catch { }
        // Traductor: solo prepara la función; no hace nada hasta que pulses "Traducir"
        try { var _ = w.AddScriptToExecuteOnDocumentCreatedAsync(Traductor.Script); } catch { }
        // Vídeos y GIF sin sonido: quietos hasta que los pulses (en X, YouTube… gastaban CPU, GPU y datos sin mirarlos)
        AplicarFreno(t);
        // Anuncios dentro de las webs (los de vídeo de YouTube, posts patrocinados de X e Instagram…)
        AplicarAnuncios(t);
        w.WebMessageReceived += async (s, e) =>
        {
            try
            {
                string m = e.TryGetWebMessageAsString();
                if (m == null || m.IndexOf("traduc", StringComparison.Ordinal) < 0) return;
                var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var d = json.Deserialize<Dictionary<string, object>>(m);
                object q;
                if (d.TryGetValue("traducir", out q) && q is Dictionary<string, object>)
                {
                    var pa = (Dictionary<string, object>)q;
                    object id, lista;
                    pa.TryGetValue("id", out id); pa.TryGetValue("textos", out lista);
                    var textos = (lista as System.Collections.IEnumerable ?? new object[0]).Cast<object>().Select(x => x as string ?? "").ToArray();
                    if (!t.Traducida) return;
                    var trad = await Traductor.Traducir(textos);
                    if (t.Traducida) w.PostWebMessageAsJson(json.Serialize(new Dictionary<string, object> { { "haloTr", true }, { "id", id }, { "textos", trad } }));
                }
                else if (d.TryGetValue("traducirTitulo", out q) && q is string)
                {
                    if (!t.Traducida) return;
                    var trad = await Traductor.Traducir(new[] { (string)q });
                    if (t.Traducida) w.PostWebMessageAsJson(json.Serialize(new Dictionary<string, object> { { "haloTr", true }, { "titulo", trad[0] } }));
                }
            }
            catch { }
        };
        w.WebMessageReceived += (s, e) =>
        {
            try
            {
                var d = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString());
                object q;
                if (d != null && d.TryGetValue("buscar", out q) && q is string && ((string)q).Trim().Length > 0) NuevaPestana(UrlBuscar((string)q));
                // La web quiere que elijas un archivo: menú con imágenes copiadas y descargas (estilo Opera GX)
                if (d != null && d.TryGetValue("adjuntar", out q) && q is Dictionary<string, object> && t == Actual && !Bloqueado)
                {
                    var pa = (Dictionary<string, object>)q;
                    object id, acc, mul;
                    pa.TryGetValue("id", out id); pa.TryGetValue("accept", out acc); pa.TryGetValue("multiple", out mul);
                    if (id is int) Adjuntar.Pedir(this, w, (int)id, acc as string ?? "", mul is bool && (bool)mul);
                }
            }
            catch { }
        };
        w.ContextMenuRequested += (s, e) =>
        {
            int pos = 0;
            string sel = e.ContextMenuTarget.HasSelection ? (e.ContextMenuTarget.SelectionText ?? "").Trim() : "";
            if (sel.Length > 0)
            {
                string corto = (sel.Length > 24 ? sel.Substring(0, 24).TrimEnd() + "…" : sel).Replace("&", "&&");
                var item = entorno.CreateContextMenuItem("Buscar «" + corto + "» en " + NombreBuscador, null, CoreWebView2ContextMenuItemKind.Command);
                item.CustomItemSelected += (s2, e2) => NuevaPestana(UrlBuscar(sel));
                e.MenuItems.Insert(pos++, item);
                var trSel = entorno.CreateContextMenuItem("Traducir «" + corto + "»", null, CoreWebView2ContextMenuItemKind.Command);
                trSel.CustomItemSelected += (s2, e2) => TraducirSeleccion(t, sel);
                e.MenuItems.Insert(pos++, trSel);
            }
            if (!e.ContextMenuTarget.IsEditable)
            {
                var tr = entorno.CreateContextMenuItem(t.Traducida ? "Mostrar original" : "Traducir página al español", null, CoreWebView2ContextMenuItemKind.Command);
                tr.CustomItemSelected += (s2, e2) => AlternarTraduccion(t);
                e.MenuItems.Insert(pos++, tr);
            }
            if (pos > 0) e.MenuItems.Insert(pos, entorno.CreateContextMenuItem("", null, CoreWebView2ContextMenuItemKind.Separator));
        };
        // Logo de la web (X, YouTube…) en la pestaña
        w.FaviconChanged += async (s, e) =>
        {
            try
            {
                using (var st = await w.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                using (var copia = new MemoryStream())
                {
                    // El flujo del motor no deja preguntar su tamaño ni saltar: se copia a memoria antes de leerlo
                    if (st != null) st.CopyTo(copia);
                    Image img = null;
                    if (copia.Length > 0) { copia.Position = 0; using (var tmp = Image.FromStream(copia)) img = new Bitmap(tmp); }
                    var antes = t.Icono;
                    if (img != null) { var limpio = Logos.Limpiar(img); img.Dispose(); img = limpio; }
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
    }

    // Pestañas que no ves:
    // - al segundo de dejarlas se congelan: 0 % de CPU y al volver están igual, al instante;
    // - tras los minutos elegidos en Configuración se duermen: se cierra su web (0 de memoria)
    //   y se vuelve a abrir al pulsar la pestaña, como en Chrome.
    // Las que suenan no se tocan nunca.
    // ¿Tiene abierta una pestaña hija (inicio de sesión) o la está abriendo? Entonces no se toca
    // (solo los 2 primeros minutos: lo que tarda un inicio de sesión; si no, una pestaña de la que abres enlaces no se congelaría nunca)
    bool EsAbridora(Pestana t) { return t.Abriendo || Pestanas.Any(x => x.Abridora == t && x.Web != null && (DateTime.Now - x.Creada).TotalMinutes < 2); }

    async void CongelarYa(Pestana t)
    {
        if (!Config.Congelar || t == Actual || !Pestanas.Contains(t) || t.Web == null || t.Web.CoreWebView2 == null || EsAbridora(t)) return;
        var w = t.Web.CoreWebView2;
        if (w.IsDocumentPlayingAudio) return;
        if (Config.Dormir == 0 && Dormir(t)) return;
        if (t.Suspendida) return;
        try { t.Suspendida = await w.TrySuspendAsync(); } catch { }
        if (t.Suspendida && t == Actual && t.Web != null && t.Web.CoreWebView2 != null) { try { t.Web.CoreWebView2.Resume(); } catch { } t.Suspendida = false; }
    }

    // Duerme una pestaña que no estás viendo. Devuelve true si la ha dormido.
    public bool Dormir(Pestana t)
    {
        if (t == Actual || t.Web == null || t.Web.CoreWebView2 == null || t.Cargando || EsAbridora(t)) return false;
        var w = t.Web.CoreWebView2;
        if (w.IsDocumentPlayingAudio) return false;
        // Siempre queda al menos una web abierta: el motor la necesita para guardar las sesiones
        if (Pestanas.Count(x => x.Web != null && x.Web.CoreWebView2 != null) <= 1) return false;
        string url = w.Source;
        if (string.IsNullOrEmpty(url) || url.StartsWith("about:")) return false;
        t.Dormida = url;
        t.Suspendida = false;
        contenido.Controls.Remove(t.Web);
        t.Web.Dispose();
        t.Web = null;
        cab.Invalidate();
        return true;
    }

    async void SuspenderOcultas()
    {
        // Red de seguridad: ninguna pestaña que no ves puede seguir "visible" detrás de la tuya
        OcultarLasDemas(Actual);
        // Ni la ventana maximizada metida bajo la barra de tareas
        RevisarMaximizada();
        if (!Config.Congelar) return;
        foreach (var t in Pestanas.ToList())
        {
            if (t == Actual || t.Web == null || t.Web.CoreWebView2 == null) continue;
            var w = t.Web.CoreWebView2;
            if (w.IsDocumentPlayingAudio || EsAbridora(t)) continue;
            // Si al PC le falta memoria (por ejemplo, con un juego abierto), se duermen ya, sin esperar
            if (((DateTime.Now - t.OcultaDesde).TotalMinutes >= Config.Dormir || faltaMemoria) && Dormir(t)) continue;
            if (t.Suspendida) continue;
            try { t.Suspendida = await w.TrySuspendAsync(); } catch { }
        }
        // Llevas más de 2 minutos en otro programa: la web que se ve también suelta sus cachés
        if (fueraDesde != DateTime.MaxValue && (DateTime.Now - fueraDesde).TotalMinutes >= 2
            && Actual.Web != null && Actual.Web.CoreWebView2 != null)
            Actual.Web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
        Recortar();
        // En segundo plano, la memoria que el motor vuelva a coger se devuelve cada minuto
        if (enReposo) RecortarMotor();
    }

    // ── Memoria del PC: ¿va justa? (más del 85 % ocupada) ──
    [StructLayout(LayoutKind.Sequential)]
    struct EstadoMemoria { public uint Tam, Carga; public ulong Total, Libre, PagTotal, PagLibre, VirtTotal, VirtLibre, Ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref EstadoMemoria m);
    static bool faltaMemoria
    {
        get
        {
            var m = new EstadoMemoria { Tam = (uint)Marshal.SizeOf(typeof(EstadoMemoria)) };
            return GlobalMemoryStatusEx(ref m) && m.Carga >= 85;
        }
    }

    // ── Segundo plano: mientras usas otro programa, Halo y su motor ceden el procesador ──
    // Modo eficiencia de Windows (EcoQoS: núcleos y frecuencias de bajo consumo) y prioridad baja.
    // Al volver a Halo, cada proceso recupera exactamente lo que tenía.
    // Las webs que suenan, la GPU y el audio no se tocan: la música y las llamadas siguen igual.
    DateTime fueraDesde = DateTime.MaxValue;
    Pestana ocultaMinimizado;
    bool enReposo;
    readonly Dictionary<int, Tuple<uint, uint, uint>> antesReposo = new Dictionary<int, Tuple<uint, uint, uint>>();

    [StructLayout(LayoutKind.Sequential)] struct Ahorro { public uint Version, Control, Estado; }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acceso, bool heredar, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int clase, ref Ahorro a, int tam);
    [DllImport("kernel32.dll")] static extern bool GetProcessInformation(IntPtr h, int clase, ref Ahorro a, int tam);
    [DllImport("kernel32.dll")] static extern uint GetPriorityClass(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint prioridad);
    const int ClaseAhorro = 4;                       // ProcessPowerThrottling
    const uint Velocidad = 1, PrioridadBaja = 0x4000; // EXECUTION_SPEED, BELOW_NORMAL_PRIORITY_CLASS

    static void Eco(IntPtr h, bool si)
    {
        var a = new Ahorro { Version = 1, Control = si ? Velocidad : 0, Estado = si ? Velocidad : 0 };
        SetProcessInformation(h, ClaseAhorro, ref a, Marshal.SizeOf(typeof(Ahorro)));
    }

    // Procesos del motor que se pueden tocar en segundo plano: (pid, tipo).
    // Si algo suena, se dejan en paz su web, la GPU, el audio y el proceso principal.
    async Task<List<Tuple<int, CoreWebView2ProcessKind>>> ProcesosTocables()
    {
        var res = new List<Tuple<int, CoreWebView2ProcessKind>>();
        var suenan = new HashSet<string>(Pestanas.Where(t => t.Web != null && t.Web.CoreWebView2 != null && t.Web.CoreWebView2.IsDocumentPlayingAudio)
            .Select(t => t.Web.CoreWebView2.Source));
        var infos = await entorno.GetProcessExtendedInfosAsync();
        foreach (var x in infos)
        {
            var k = x.ProcessInfo.Kind;
            if (suenan.Count > 0)
            {
                if (k != CoreWebView2ProcessKind.Renderer) continue;
                if (x.AssociatedFrameInfos.Any(f => suenan.Contains(f.Source))) continue;
            }
            res.Add(Tuple.Create(x.ProcessInfo.ProcessId, k));
        }
        return res;
    }

    // Devuelve a Windows la memoria que el motor no está usando (al volver, vuelve sola y al momento)
    async void RecortarMotor()
    {
        if (!enReposo || entorno == null) return;
        try
        {
            foreach (var x in await ProcesosTocables())
            {
                if (!enReposo) return;
                IntPtr h = OpenProcess(0x0100 | 0x0400, false, x.Item1); // SET_QUOTA | QUERY_INFORMATION
                if (h == IntPtr.Zero) continue;
                try { SetProcessWorkingSetSize(h, (IntPtr)(-1), (IntPtr)(-1)); } finally { CloseHandle(h); }
            }
        }
        catch { }
    }

    // ── La web que se ve, en segundo plano: se pone una foto suya en su lugar y se congela ──
    // (se ve igual, pero ni se anima ni se dibuja: 0 de CPU y de GPU). Al volver se despierta al instante.
    PictureBox foto;

    async Task DormitarActual()
    {
        var t = Actual;
        if (!enReposo || t.Web == null || t.Web.CoreWebView2 == null || t.Suspendida || t.Cargando) return;
        var w = t.Web.CoreWebView2;
        if (w.IsDocumentPlayingAudio) return;
        if (t.Web.Visible && WindowState != FormWindowState.Minimized)
        {
            Image img = null;
            try
            {
                var ms = new MemoryStream();
                await w.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
                ms.Position = 0;
                img = Image.FromStream(ms);
            }
            catch { }
            if (img == null || !enReposo || t != Actual || t.Web == null) { if (img != null) img.Dispose(); return; }
            QuitarFoto();
            foto = new PictureBox { Dock = DockStyle.Fill, Image = img, SizeMode = PictureBoxSizeMode.StretchImage, BackColor = FondoWeb() };
            contenido.Controls.Add(foto);
            foto.BringToFront();
            t.Web.Visible = false;
            ocultaMinimizado = t;
        }
        else if (WindowState == FormWindowState.Minimized && t.Web.Visible) { t.Web.Visible = false; ocultaMinimizado = t; }
        if (t.Web.Visible) return;
        try { t.Suspendida = await w.TrySuspendAsync(); } catch { }
        if (!enReposo) DespertarActual(); // has vuelto mientras se congelaba
    }

    void QuitarFoto()
    {
        if (foto == null) return;
        contenido.Controls.Remove(foto);
        if (foto.Image != null) foto.Image.Dispose();
        foto.Dispose();
        foto = null;
    }

    void DespertarActual()
    {
        var t = ocultaMinimizado;
        ocultaMinimizado = null;
        if (t != null && t == Actual && t.Web != null)
        {
            if (t.Suspendida && t.Web.CoreWebView2 != null) { try { t.Web.CoreWebView2.Resume(); } catch { } t.Suspendida = false; }
            t.Web.Visible = true;
            t.Web.BringToFront();
        }
        QuitarFoto();
    }

    async void EntrarReposo()
    {
        if (enReposo || entorno == null) return;
        enReposo = true;
        try { Eco(GetCurrentProcess(), true); } catch { }
        try
        {
            var lista = await ProcesosTocables();
            if (!enReposo) return; // has vuelto mientras tanto
            foreach (var x in lista)
            {
                var k = x.Item2;
                if (k != CoreWebView2ProcessKind.Renderer && k != CoreWebView2ProcessKind.Browser) continue;
                int pid = x.Item1;
                if (antesReposo.ContainsKey(pid)) continue;
                IntPtr h = OpenProcess(0x0200 | 0x0400, false, pid); // SET_INFORMATION | QUERY_INFORMATION
                if (h == IntPtr.Zero) continue;
                try
                {
                    var a = new Ahorro { Version = 1 };
                    GetProcessInformation(h, ClaseAhorro, ref a, Marshal.SizeOf(typeof(Ahorro)));
                    antesReposo[pid] = Tuple.Create(GetPriorityClass(h), a.Control, a.Estado);
                    Eco(h, true);
                    SetPriorityClass(h, PrioridadBaja);
                }
                finally { CloseHandle(h); }
            }
        }
        catch { }
        // La web que se ve: foto en su lugar y a congelar; luego, la memoria que sobra, de vuelta a Windows
        try { await DormitarActual(); } catch { }
        await Task.Delay(1500);
        RecortarMotor();
    }

    void SalirReposo()
    {
        if (!enReposo) return;
        enReposo = false;
        if (WindowState != FormWindowState.Minimized) DespertarActual();
        try { Eco(GetCurrentProcess(), false); } catch { }
        foreach (var kv in antesReposo)
        {
            IntPtr h = OpenProcess(0x0200 | 0x0400, false, kv.Key);
            if (h == IntPtr.Zero) continue;
            try
            {
                var a = new Ahorro { Version = 1, Control = kv.Value.Item2, Estado = kv.Value.Item3 };
                SetProcessInformation(h, ClaseAhorro, ref a, Marshal.SizeOf(typeof(Ahorro)));
                if (kv.Value.Item1 != 0) SetPriorityClass(h, kv.Value.Item1);
            }
            catch { }
            finally { CloseHandle(h); }
        }
        antesReposo.Clear();
        if (Actual.Web != null && Actual.Web.CoreWebView2 != null)
            Actual.Web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
    }

    // Clic derecho en una pestaña
    public void MenuPestana(int i, Control dueno, Point p)
    {
        if (i < 0 || i >= Pestanas.Count) return;
        var t = Pestanas[i];
        var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new ColoresMenu()), Font = Tema.Letra, ShowImageMargin = false, BackColor = Tema.Barra, ForeColor = Tema.Texto };
        m.Items.Add("Nueva pestaña", null, (s, e) => NuevaPestana(null));
        var mover = m.Items.Add("Mover a una ventana nueva", null, (s, e) => SacarPestana(Pestanas.IndexOf(t), new Point(Left + Tema.P(60), Top + Tema.P(60))));
        mover.Enabled = Pestanas.Count > 1 && !Bloqueado;
        m.Items.Add("Recargar", null, (s, e) =>
        {
            if (t.Web != null && t.Web.CoreWebView2 != null) t.Web.CoreWebView2.Reload();
            else if (t.Dormida != null) Activar(Pestanas.IndexOf(t));
        });
        m.Items.Add(new ToolStripSeparator());
        var dormir = m.Items.Add("Dormir pestaña (libera su memoria)", null, (s, e) => Dormir(t));
        dormir.Enabled = t != Actual && t.Web != null && t.Web.CoreWebView2 != null && !t.Web.CoreWebView2.IsDocumentPlayingAudio;
        m.Items.Add("Dormir las demás", null, (s, e) => { foreach (var x in Pestanas.ToList()) if (x != Actual) Dormir(x); Recortar(); });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Cerrar pestaña", null, (s, e) => CerrarPestana(Pestanas.IndexOf(t)));
        m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
        m.Show(dueno, p);
    }

    // Devuelve a Windows la memoria que el propio programa ya no usa (no toca las webs)
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proceso, IntPtr min, IntPtr max);
    DateTime ultimoRecorte;
    void Recortar()
    {
        if (Form.ActiveForm != null && WindowState != FormWindowState.Minimized) return; // solo si no lo estás usando
        if ((DateTime.Now - ultimoRecorte).TotalMinutes < 2) return;
        ultimoRecorte = DateTime.Now;
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
        }
        catch { }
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

    static bool propagandoTema;
    public void CambiarTema(bool oscuro)
    {
        if (!propagandoTema)
        {
            propagandoTema = true;
            try { foreach (var o in Todas.ToList()) if (o != this && !o.IsDisposed) o.CambiarTema(oscuro); }
            finally { propagandoTema = false; }
        }
        Tema.Aplicar(oscuro);
        Config.Oscuro = oscuro;
        Config.Guardar();
        int v = oscuro ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref v, 4);
        BackColor = Tema.Barra;
        contenido.BackColor = Tema.Inicio;
        cab.Recolorear();
        inicio.Recolorear();
        if (ajustes != null) ajustes.Recolorear();
        if (ajustesMenu != null) ajustesMenu.Recolorear();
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
        Icon = Tema.IconoVentana;   // el de la molécula, con todos sus tamaños (barra de tareas nítida)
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
        if (ajustesMenu != null) ajustesMenu.Invalidate();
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
        foreach (var o in Todas.Where(x => x != this).ToList()) o.Close();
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

    // ── Tutorial de bienvenida ──
    PanelTutorial tutorial;

    public void MostrarTutorial()
    {
        CerrarDesplegable();
        OcultarPaneles();
        if (tutorial == null) { tutorial = new PanelTutorial(this); contenido.Controls.Add(tutorial); }
        tutorial.Empezar();
        tutorial.Visible = true;
        tutorial.BringToFront();
        tutorial.Focus();
    }

    // completo = llegó al final ("Empezar a navegar"); si lo salta, solo se cierra
    public void TerminarTutorial(bool ponerPin, bool completo)
    {
        Config.Guardar(); // queda apuntado: no vuelve a salir al abrir
        if (tutorial != null) { tutorial.Visible = false; contenido.Controls.Remove(tutorial); tutorial.Dispose(); tutorial = null; }
        if (ponerPin) MostrarPin(p => p.MostrarCrear(Config.Perfil, true)); // y después del PIN, Cuentas
        else if (completo) MostrarAvisoCuentas(); // al acabar: un globo señala dónde se añade la cuenta, y ya
        else if (Actual.Web != null) Actual.Web.Focus(); else inicio.Busca.Focus();
    }

    // Fin de crear un PIN. Si se guardó, se abre Cuentas para añadir la cuenta de Google.
    public void TerminarPin(bool guardado, bool bienvenida)
    {
        if (pin != null) pin.Visible = false;
        if (bienvenida) MostrarAvisoCuentas(); // tras el tutorial: solo se señala dónde están las cuentas
        else AbrirCuentas();
    }

    // Página principal con un globo que señala el botón de cuentas (en una pestaña nueva si la actual tiene una web)
    void MostrarAvisoCuentas()
    {
        if (Actual.Web != null) NuevaPestana(null);
        inicio.AvisoCuentas = true;
        inicio.Invalidate();
        inicio.Busca.Focus();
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
        foreach (var o in Todas.Where(x => x != this).ToList()) o.Close();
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

    // ── Traductor (clic derecho) ──
    async void AlternarTraduccion(Pestana t)
    {
        var w = t.Web == null ? null : t.Web.CoreWebView2;
        if (w == null) return;
        t.Traducida = !t.Traducida;
        try
        {
            await w.ExecuteScriptAsync(Traductor.Script); // por si la página se abrió antes de actualizar Halo
            await w.ExecuteScriptAsync(t.Traducida ? "window.__haloTr&&__haloTr.activar()" : "window.__haloTr&&__haloTr.restaurar()");
        }
        catch { }
    }

    // Traduce solo el texto seleccionado y lo muestra en una tarjetita junto a él
    async void TraducirSeleccion(Pestana t, string sel)
    {
        var w = t.Web == null ? null : t.Web.CoreWebView2;
        if (w == null) return;
        try
        {
            var lineas = sel.Replace("\r", "").Split('\n');
            var trad = await Traductor.Traducir(lineas);
            string texto = string.Join("\n", trad);
            var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            await w.ExecuteScriptAsync(Traductor.Script);
            await w.ExecuteScriptAsync("window.__haloTr&&__haloTr.mostrar(" + json.Serialize(texto) + ")");
        }
        catch { }
    }

    // Pestañas normales o en círculo (Configuración → Pestañas en círculo)
    public void CambiarCabecera(bool circulo)
    {
        Config.Circulo = circulo;
        Config.Guardar();
        cab.CambiarModo();
    }

    // ── Configuración: desplegable que cuelga de la tuerca de la barra ──
    ToolStripDropDown desplegable;
    PanelAjustes ajustesMenu;
    DateTime desplegableCerrado;

    // ── Puzle de extensiones de la barra ──
    MenuExtensiones menuExtensiones;
    DateTime menuExtCerrado;
    public void MostrarMenuExtensiones()
    {
        // Pulsar el puzle con la lista abierta la cierra (al pulsar, la lista ya se cerró por perder el foco)
        if ((DateTime.Now - menuExtCerrado).TotalMilliseconds < 300) return;
        menuExtensiones = new MenuExtensiones(this);
        menuExtensiones.FormClosed += (s, e) => menuExtCerrado = DateTime.Now;
        menuExtensiones.Mostrar(cab.PuntoExtensiones);
    }

    // ── Descargas ──
    PanelDescargas panelDescargas;
    public void MostrarDescargas(bool conClic)
    {
        if (conClic && panelDescargas != null && !panelDescargas.IsDisposed && panelDescargas.Visible && panelDescargas.ContainsFocus) { panelDescargas.Close(); return; }
        if (!conClic && (WindowState == FormWindowState.Minimized || !Visible)) return;
        if (panelDescargas == null || panelDescargas.IsDisposed) panelDescargas = new PanelDescargas(this);
        panelDescargas.Mostrar(cab.PuntoDescargas, conClic);
    }

    public void EmpezarDescarga(CoreWebView2DownloadStartingEventArgs e)
    {
        // "Añadir a Chrome" en la Chrome Web Store descarga un .crx, que el motor no deja bajar:
        // se cancela esa descarga y Hydrogen instala la extensión él mismo (panel de Extensiones)
        string idExt = IdDeCrx(e.DownloadOperation.Uri, e.ResultFilePath);
        if (idExt != null)
        {
            e.Cancel = true;
            e.Handled = true;
            BeginInvoke((Action)(() => { AbrirExtensiones(); extensiones.InstalarDeTienda(idExt); }));
            return;
        }
        Descargas.Empezar(e);
        MostrarDescargas(false);
    }

    // Id de la extensión si la descarga es un paquete de la Chrome Web Store (si no, null)
    static string IdDeCrx(string url, string archivo)
    {
        url = url ?? ""; archivo = System.IO.Path.GetFileName(archivo ?? "");
        bool esCrx = archivo.EndsWith(".crx", StringComparison.OrdinalIgnoreCase) ||
                     url.IndexOf("/service/update2/crx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     url.IndexOf("/crx/blobs/", StringComparison.OrdinalIgnoreCase) >= 0;
        if (!esCrx) return null;
        var m = System.Text.RegularExpressions.Regex.Match(Uri.UnescapeDataString(url), @"id=([a-p]{32})");
        if (m.Success) return m.Groups[1].Value;
        m = System.Text.RegularExpressions.Regex.Match(archivo, @"^([a-p]{32})");
        return m.Success ? m.Groups[1].Value : null;
    }

    // La tuerca abre o cierra el desplegable
    public void AlternarAjustes()
    {
        // Al pulsar la tuerca con el desplegable abierto, el propio clic ya lo ha cerrado: no se vuelve a abrir
        if ((DateTime.Now - desplegableCerrado).TotalMilliseconds < 250) return;
        AbrirAjustes();
    }

    public void AbrirAjustes()
    {
        if (Bloqueado) return;
        OcultarPaneles();
        if (desplegable == null)
        {
            ajustesMenu = new PanelAjustes(this) { Desplegable = true, Dock = DockStyle.None, Margin = Padding.Empty };
            var host = new ToolStripControlHost(ajustesMenu) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false };
            desplegable = new ToolStripDropDown { Padding = Padding.Empty, AutoSize = false, DropShadowEnabled = true };
            desplegable.Items.Add(host);
            desplegable.Closed += (s, e) => { desplegableCerrado = DateTime.Now; ajustesMenu.Reiniciar(); };
            var h = desplegable.Handle;
            int esquinas = 2; DwmSetWindowAttribute(h, 33, ref esquinas, 4); // esquinas redondeadas (Windows 11)
        }
        if (desplegable.Visible) { desplegable.Close(); return; }
        var tam = ajustesMenu.TamanoDesplegable;
        ajustesMenu.Size = tam;
        desplegable.Items[0].Size = tam;
        desplegable.Size = tam;
        ajustesMenu.Reiniciar();
        desplegable.Show(cab, cab.PuntoTuerca, ToolStripDropDownDirection.BelowLeft);
        ajustesMenu.Focus();
    }

    public void CerrarDesplegable()
    {
        if (desplegable != null && desplegable.Visible) desplegable.Close();
    }

    public void CerrarAjustes()
    {
        CerrarDesplegable();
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
        var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new Ventana.ColoresMenu()) { RoundedEdges = false }, Font = Tema.Letra, ShowImageMargin = true, BackColor = Tema.Barra, ForeColor = Tema.Texto, ImageScalingSize = new Size(Tema.P(16), Tema.P(16)), Padding = new Padding(0, Tema.P(4), 0, Tema.P(4)) };
        var t = Actual;
        var w = t.Web != null ? t.Web.CoreWebView2 : null;
        bool web = w != null && !string.IsNullOrEmpty(t.Url);

        // Pestañas y ventanas
        m.Items.Add(Opcion("Nueva pestaña", "", "Ctrl+T", () => NuevaPestana(null)));
        m.Items.Add(Opcion("Nueva ventana", "\uE737", "Ctrl+N", () => Abrir(null, null)));
        m.Items.Add(Opcion("Duplicar pestaña", "", "", () => NuevaPestana(t.Url), web));
        m.Items.Add(Opcion("Cerrar pestaña", "", "Ctrl+W", () => CerrarPestana(Activa)));
        m.Items.Add(new ToolStripSeparator());

        // Tus cosas
        m.Items.Add(Opcion("Descargas", "", "Ctrl+J", () => MostrarDescargas(true)));
        m.Items.Add(Opcion("Historial", "", "Ctrl+H", () => AbrirHistorial()));
        var fav = Opcion("Favoritos", "", "", null);
        fav.DropDownItems.Add(Opcion(EsFavorito(t.Url) ? "Quitar esta página de favoritos" : "Añadir esta página a favoritos", EsFavorito(t.Url) ? "" : "", "Ctrl+D", () => AlternarFavorito(), web));
        if (favoritos.Count > 0) fav.DropDownItems.Add(new ToolStripSeparator());
        foreach (var f in favoritos)
        {
            var partes = f.Split('\t');
            if (partes.Length < 2) continue;
            string url = partes[1];
            string nombre = partes[0].Length > 45 ? partes[0].Substring(0, 45) + "…" : partes[0];
            fav.DropDownItems.Add(Opcion(nombre, "", "", () => Navegar(url)));
        }
        m.Items.Add(fav);
        m.Items.Add(Opcion("Portapapeles", "", "", () => AbrirPortapapeles()));
        m.Items.Add(Opcion("Extensiones", "", "", () => AbrirExtensiones()));
        m.Items.Add(new ToolStripSeparator());

        // Esta página
        int zoom = (int)Math.Round((t.Web != null ? t.Web.ZoomFactor : 1) * 100);
        var z = Opcion("Zoom", "", zoom + " %", null, web);
        z.DropDownItems.Add(Opcion("Acercar", "", "Ctrl++", () => Zoom(1)));
        z.DropDownItems.Add(Opcion("Alejar", "", "Ctrl+−", () => Zoom(-1)));
        z.DropDownItems.Add(Opcion("Tamaño normal (100 %)", "", "Ctrl+0", () => Zoom(0)));
        m.Items.Add(z);
        m.Items.Add(Opcion(t.Traducida ? "Mostrar original" : "Traducir página al español", "", "", () => AlternarTraduccion(t), web));
        m.Items.Add(Opcion("Imprimir o guardar como PDF…", "", "Ctrl+P", () => { try { w.ShowPrintUI(); } catch { } }, web));
        var mas = Opcion("Más herramientas", "", "", null);
        mas.DropDownItems.Add(Opcion("Copiar dirección de la página", "", "", () => { try { Clipboard.SetText(t.Url); } catch { } }, web));
        mas.DropDownItems.Add(Opcion("Ver código fuente", "", "Ctrl+U", () => VerCodigo(), web));
        mas.DropDownItems.Add(Opcion("Herramientas de desarrollo", "", "F12", () => { try { w.OpenDevToolsWindow(); } catch { } }, web));
        mas.DropDownItems.Add(Opcion("Abrir carpeta de descargas", "", "", () => Descargas.AbrirCarpeta()));
        m.Items.Add(mas);
        m.Items.Add(new ToolStripSeparator());

        // Hydrogen
        var oscuro = Opcion("Modo oscuro", "", "Ctrl+Shift+O", () => CambiarTema(!Tema.Oscuro));
        oscuro.Checked = Tema.Oscuro;
        m.Items.Add(oscuro);
        m.Items.Add(Opcion("Cuentas y perfiles", "", "", () => AbrirCuentas()));
        m.Items.Add(Opcion("Configuración", "", "", () => AbrirAjustes()));
        if (Discord.Length > 0) m.Items.Add(Opcion("Únete a Discord (novedades)", "", "", () => AbrirDiscord()));
        if (Perfiles.HayPin) m.Items.Add(Opcion("Bloquear", "", "Ctrl+Shift+L", () => Bloquear(null)));
        m.Items.Add(new ToolStripSeparator());
        var acerca = Opcion("Hydrogen " + Version.ToString(3), null, "", null, false);
        m.Items.Add(acerca);
        m.Items.Add(Opcion("Salir", "", "Alt+F4", () => Close()));

        foreach (var it in m.Items.OfType<ToolStripMenuItem>()) Submenu(it, m);
        m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
        m.Show(dueno, p, ToolStripDropDownDirection.BelowLeft);
    }

    // Una opción del menú: icono, texto y atajo alineado a la derecha
    ToolStripMenuItem Opcion(string texto, string glifo, string atajo, Action accion, bool activa = true)
    {
        var it = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atajo, ShowShortcutKeys = atajo.Length > 0, Enabled = activa, ForeColor = Tema.Texto, Padding = new Padding(0, Tema.P(3), 0, Tema.P(3)) };
        if (glifo != null) it.Image = IconoMenu(glifo, activa);
        if (accion != null) it.Click += (s, e) => accion();
        return it;
    }

    static Bitmap IconoMenu(string glifo, bool activa)
    {
        int t = Tema.P(16);
        var b = new Bitmap(t, t);
        using (var g = Graphics.FromImage(b))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Tema.Glifo(g, glifo, Tema.IconosPeq, new Rectangle(0, 0, t, t), activa ? Tema.Icono : Tema.Suave);
        }
        return b;
    }

    // Los submenús, con los mismos colores que el menú
    static void Submenu(ToolStripMenuItem it, ContextMenuStrip m)
    {
        if (!it.HasDropDownItems) return;
        it.DropDown.Renderer = m.Renderer;
        it.DropDown.BackColor = Tema.Barra;
        it.DropDown.ForeColor = Tema.Texto;
        it.DropDown.Font = m.Font;
        it.DropDown.ImageScalingSize = m.ImageScalingSize;
        it.DropDown.Padding = m.Padding;
        foreach (var hijo in it.DropDownItems.OfType<ToolStripMenuItem>()) Submenu(hijo, m);
    }

    static readonly double[] NivelesZoom = { .5, .67, .75, .8, .9, 1, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3 };
    // +1 acercar, -1 alejar, 0 tamaño normal
    public void Zoom(int paso)
    {
        var web = Actual.Web;
        if (web == null) return;
        double z = web.ZoomFactor;
        if (paso == 0) z = 1;
        else if (paso > 0) z = NivelesZoom.FirstOrDefault(n => n > z + .001) == 0 ? NivelesZoom.Last() : NivelesZoom.First(n => n > z + .001);
        else z = NivelesZoom.LastOrDefault(n => n < z - .001) == 0 ? NivelesZoom.First() : NivelesZoom.Last(n => n < z - .001);
        web.ZoomFactor = z;
    }

    void VerCodigo()
    {
        string u = Actual.Url;
        if (string.IsNullOrEmpty(u) || u.StartsWith("view-source:")) return;
        NuevaPestana("view-source:" + u);
    }

    internal class ColoresMenu : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Tema.Direccion; } }
        public override Color MenuItemBorder { get { return Tema.Direccion; } }
        public override Color MenuBorder { get { return Tema.Linea; } }
        public override Color ToolStripDropDownBackground { get { return Tema.Barra; } }
        public override Color SeparatorDark { get { return Tema.Linea; } }
        public override Color SeparatorLight { get { return Tema.Barra; } }
        public override Color ImageMarginGradientBegin { get { return Tema.Barra; } }
        public override Color ImageMarginGradientMiddle { get { return Tema.Barra; } }
        public override Color ImageMarginGradientEnd { get { return Tema.Barra; } }
        public override Color CheckBackground { get { return Tema.Direccion; } }
        public override Color CheckSelectedBackground { get { return Tema.Direccion; } }
        public override Color CheckPressedBackground { get { return Tema.Direccion; } }
        public override Color ButtonSelectedBorder { get { return Tema.Direccion; } }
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
        if (k == (Keys.Control | Keys.J)) { MostrarDescargas(true); return true; }
        if (w != null && k == (Keys.Control | Keys.P)) { try { w.ShowPrintUI(); } catch { } return true; }
        if (w != null && k == Keys.F12) { try { w.OpenDevToolsWindow(); } catch { } return true; }
        if (w != null && k == (Keys.Control | Keys.U)) { VerCodigo(); return true; }
        if (k == (Keys.Control | Keys.Oemplus) || k == (Keys.Control | Keys.Add)) { Zoom(1); return true; }
        if (k == (Keys.Control | Keys.OemMinus) || k == (Keys.Control | Keys.Subtract)) { Zoom(-1); return true; }
        if (k == (Keys.Control | Keys.D0) || k == (Keys.Control | Keys.NumPad0)) { Zoom(0); return true; }
        if (k == (Keys.Control | Keys.T)) { NuevaPestana(null); return true; }
        if (k == (Keys.Control | Keys.N)) { Abrir(null, null); return true; }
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
        var primera = new Ventana();
        primera.Show();
        Application.Run();   // termina cuando se cierra la última ventana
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
        w.DownloadStarting += (s, e) => principal.EmpezarDescarga(e);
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
