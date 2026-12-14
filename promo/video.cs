// Vídeo promocional de Halo (55 s, 1920×1080, 30 fps, blanco y negro).
// Dibuja cada fotograma igual que el programa (mismos colores, medidas, iconos y textos que Navegador.cs)
// y los une en un MP4 con el codificador H.264 que trae Windows (Media Foundation). No abre ninguna ventana.
//   video.exe salida.mp4                 → vídeo completo
//   video.exe --fotos carpeta 3.5 12 ... → solo esos instantes, como PNG (para revisarlos)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

// ───────────────────────── Tema: los mismos colores y letras que Halo ─────────────────────────
static class Tm
{
    public static Color Titulo, Barra, Direccion, Linea, Inicio, Texto, Icono, BordeCaja, Caja, Sombra, Hover, Presion, Suave, Web, Bloque, TextoWeb;
    public static bool Oscuro;
    public static Font Letra, LetraTitulo, LetraPeq, LetraDir, LetraGrande, Iconos, IconosCaja, IconosPeq, IconosVentana, LetraCharla, LetraCharlaB;
    public static Bitmap LogoClaro, LogoOscuro, LogoBlanco;
    public static Image Logo { get { return Oscuro ? LogoOscuro : LogoClaro; } }
    public static string Display = "Segoe UI";

    public static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

    public static void Aplicar(bool oscuro)
    {
        Oscuro = oscuro;
        if (!oscuro)
        {
            Titulo = C(0xEDEDED); Barra = Color.White; Direccion = C(0xF1F1F1); Linea = C(0xE3E3E3);
            Inicio = C(0xF5F5F5); Texto = C(0x1F1F1F); Icono = C(0x262626);
            BordeCaja = C(0xE2E2E2); Caja = Color.White; Sombra = Color.FromArgb(4, 0, 0, 0);
            Hover = Color.FromArgb(16, 0, 0, 0); Presion = Color.FromArgb(28, 0, 0, 0); Suave = C(0x737373);
            Web = Color.White; Bloque = C(0xECECEC); TextoWeb = C(0x202122);
        }
        else
        {
            Titulo = C(0x1A1A1A); Barra = C(0x262626); Direccion = C(0x333333); Linea = C(0x3A3A3A);
            Inicio = C(0x1F1F1F); Texto = C(0xECECEC); Icono = C(0xE6E6E6);
            BordeCaja = C(0x3A3A3A); Caja = C(0x2B2B2B); Sombra = Color.FromArgb(10, 0, 0, 0);
            Hover = Color.FromArgb(22, 255, 255, 255); Presion = Color.FromArgb(38, 255, 255, 255); Suave = C(0xA3A3A3);
            Web = C(0x161616); Bloque = C(0x2C2C2C); TextoWeb = C(0xE8E8E8);
        }
    }

    static Bitmap Matriz(Image img, float r, float g, float b, float sr, float sg, float sb)
    {
        var bmp = new Bitmap(img.Width, img.Height);
        var cm = new ColorMatrix(new float[][] {
            new float[] { r, 0, 0, 0, 0 }, new float[] { 0, g, 0, 0, 0 }, new float[] { 0, 0, b, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 }, new float[] { sr, sg, sb, 0, 1 } });
        using (var ia = new ImageAttributes())
        using (var gr = Graphics.FromImage(bmp))
        {
            ia.SetColorMatrix(cm);
            gr.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
        }
        return bmp;
    }

    public static void Cargar(string recursos)
    {
        var fam = FontFamily.Families.Select(f => f.Name).ToList();
        string texto = fam.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        string iconos = fam.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        Display = fam.Contains("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
        Letra = new Font(texto, 10f); LetraTitulo = new Font(texto, 13f, FontStyle.Bold); LetraPeq = new Font(texto, 8.5f);
        LetraDir = new Font(texto, 10.5f); LetraGrande = new Font(texto, 14f);
        Iconos = new Font(iconos, 12f); IconosCaja = new Font(iconos, 14f); IconosPeq = new Font(iconos, 8f); IconosVentana = new Font(iconos, 7.5f);
        LetraCharla = new Font(texto, 11f); LetraCharlaB = new Font(texto, 11f, FontStyle.Bold);
        LogoClaro = new Bitmap(Path.Combine(recursos, "logo.png"));
        LogoOscuro = Matriz(LogoClaro, 1, 1, 1, 0.86f, 0.85f, 0.83f);
        // Logo grande (entrada y final): se calca el contorno de los pétalos del PNG de 256 del icono
        // y se dibuja como forma vectorial, para que salga nítido a cualquier tamaño
        LogoForma = Calcar(Png256(Path.Combine(recursos, "halo.ico")) ?? LogoClaro);
    }

    public static GraphicsPath LogoForma;

    // La imagen más grande del .ico (guardada como PNG; la clase Icon no sabe leerla)
    static Bitmap Png256(string ico)
    {
        try
        {
            var b = File.ReadAllBytes(ico);
            int n = BitConverter.ToUInt16(b, 4), mejor = -1, lado = 0;
            for (int i = 0; i < n; i++) { int w = b[6 + 16 * i]; if (w == 0) w = 256; if (w > lado) { lado = w; mejor = i; } }
            int len = BitConverter.ToInt32(b, 6 + 16 * mejor + 8), off = BitConverter.ToInt32(b, 6 + 16 * mejor + 12);
            return new Bitmap(new MemoryStream(b, off, len));
        }
        catch { return null; }
    }

    // Contorno de cada mancha opaca (vecindad de Moore), suavizado y convertido en curvas cerradas
    static GraphicsPath Calcar(Bitmap img)
    {
        int W = img.Width + 2, H = img.Height + 2;
        var lleno = new bool[W, H];
        for (int y = 0; y < img.Height; y++)
            for (int x = 0; x < img.Width; x++)
            {
                // Pétalos = píxeles opacos y oscuros (el PNG del icono lleva un fondo blanco)
                var c = img.GetPixel(x, y);
                lleno[x + 1, y + 1] = c.A >= 128 && (c.R + c.G + c.B) / 3 < 128;
            }
        var visto = new bool[W, H];
        var forma = new GraphicsPath(FillMode.Winding);
        int[] dx = { 1, 1, 0, -1, -1, -1, 0, 1 }, dy = { 0, 1, 1, 1, 0, -1, -1, -1 };
        for (int y0 = 1; y0 < H - 1; y0++)
            for (int x0 = 1; x0 < W - 1; x0++)
            {
                if (!lleno[x0, y0] || visto[x0, y0] || lleno[x0 - 1, y0]) continue;
                // Marca la mancha entera (para no calcarla dos veces)
                var pila = new Stack<Point>(); pila.Push(new Point(x0, y0)); visto[x0, y0] = true; int area = 0;
                while (pila.Count > 0)
                {
                    var p = pila.Pop(); area++;
                    for (int k = 0; k < 8; k += 2)
                    {
                        int nx = p.X + dx[k], ny = p.Y + dy[k];
                        if (lleno[nx, ny] && !visto[nx, ny]) { visto[nx, ny] = true; pila.Push(new Point(nx, ny)); }
                    }
                }
                if (area < 30) continue;
                // Recorre el borde: empieza en el píxel más arriba a la izquierda, viniendo desde el oeste
                var borde = new List<PointF>();
                int cx = x0, cy = y0, dir = 0;
                do
                {
                    borde.Add(new PointF(cx - 1 + 0.5f, cy - 1 + 0.5f));
                    int ini = (dir + 6) % 8, k2 = 0;
                    for (; k2 < 8; k2++)
                    {
                        int d = (ini + k2) % 8;
                        if (lleno[cx + dx[d], cy + dy[d]]) { cx += dx[d]; cy += dy[d]; dir = d; break; }
                    }
                    if (k2 == 8 || borde.Count > 20000) break;
                } while (!(cx == x0 && cy == y0));
                if (borde.Count < 8) continue;
                // Suavizado circular y menos puntos
                int m = borde.Count, v = 4;
                var suave = new List<PointF>();
                for (int i = 0; i < m; i += 2)
                {
                    float sx = 0, sy = 0;
                    for (int j = -v; j <= v; j++) { var q = borde[((i + j) % m + m) % m]; sx += q.X; sy += q.Y; }
                    suave.Add(new PointF(sx / (2 * v + 1), sy / (2 * v + 1)));
                }
                forma.AddClosedCurve(suave.ToArray(), 0.5f);
            }
        return forma;
    }
}

// ───────────────────────── Dibujo básico ─────────────────────────
static class D
{
    public static GraphicsPath Redondo(RectangleF r, float radio, bool soloArriba)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radio * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        if (soloArriba) p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        else { p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); }
        p.CloseFigure();
        return p;
    }

    public static void Relleno(Graphics g, RectangleF r, float radio, Color c, Color? borde = null)
    {
        using (var p = Redondo(r, radio, false))
        {
            using (var b = new SolidBrush(c)) g.FillPath(b, p);
            if (borde.HasValue) using (var pen = new Pen(borde.Value)) g.DrawPath(pen, p);
        }
    }

    public static void Sombra(Graphics g, RectangleF r, float radio)
    {
        for (int i = 10; i >= 1; i--)
            using (var path = Redondo(new RectangleF(r.X - i, r.Y - i + 4, r.Width + i * 2, r.Height + i * 2), radio + i, false))
            using (var b = new SolidBrush(Tm.Sombra)) g.FillPath(b, path);
    }

    public static void Sombra2(Graphics g, RectangleF r, float radio, int alfa)
    {
        for (int i = 12; i >= 1; i -= 2)
            using (var path = Redondo(new RectangleF(r.X - i, r.Y - i + 6, r.Width + i * 2, r.Height + i * 2), radio + i, false))
            using (var b = new SolidBrush(Color.FromArgb(alfa, 0, 0, 0))) g.FillPath(b, path);
    }

    static readonly StringFormat baseF = StringFormat.GenericTypographic;

    public static void Txt(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near,
        StringAlignment v = StringAlignment.Center, bool unaLinea = true)
    {
        if (string.IsNullOrEmpty(s) || r.Width <= 0) return;
        using (var sf = (StringFormat)baseF.Clone())
        using (var b = new SolidBrush(c))
        {
            sf.Alignment = h; sf.LineAlignment = v;
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            if (unaLinea) { sf.FormatFlags |= StringFormatFlags.NoWrap; sf.Trimming = StringTrimming.EllipsisCharacter; }
            g.DrawString(s, f, b, r, sf);
        }
    }

    public static SizeF Medir(Graphics g, string s, Font f, float ancho = 100000)
    {
        using (var sf = (StringFormat)baseF.Clone())
        {
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            return g.MeasureString(s, f, (int)ancho, sf);
        }
    }

    public static void Glifo(Graphics g, string glifo, Font f, RectangleF r, Color c)
    {
        Txt(g, glifo, f, c, r, StringAlignment.Center, StringAlignment.Center);
    }

    public static void Circulo(Graphics g, RectangleF centro, float d, Color c)
    {
        using (var b = new SolidBrush(c))
            g.FillEllipse(b, centro.X + (centro.Width - d) / 2, centro.Y + (centro.Height - d) / 2, d, d);
    }

    public static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }

    // Estrella de Gemini (la misma curva que Inicio.Estrella)
    public static void Estrella(Graphics g, float cx, float cy, float r, Color color)
    {
        float k = r * 0.22f;
        using (var e = new GraphicsPath())
        {
            e.AddBezier(new PointF(cx, cy - r), new PointF(cx + k, cy - k), new PointF(cx + k, cy - k), new PointF(cx + r, cy));
            e.AddBezier(new PointF(cx + r, cy), new PointF(cx + k, cy + k), new PointF(cx + k, cy + k), new PointF(cx, cy + r));
            e.AddBezier(new PointF(cx, cy + r), new PointF(cx - k, cy + k), new PointF(cx - k, cy + k), new PointF(cx - r, cy));
            e.AddBezier(new PointF(cx - r, cy), new PointF(cx - k, cy - k), new PointF(cx - k, cy - k), new PointF(cx, cy - r));
            using (var b = new SolidBrush(color)) g.FillPath(b, e);
        }
    }

    // Iconos de las webs, en blanco y negro
    public static void IconoWeb(Graphics g, string id, RectangleF r, Color tinta, Color fondo)
    {
        if (id == "halo") { g.DrawImage(Tm.Logo, r); return; }
        float w = r.Width;
        if (id == "yt")
        {
            var c = new RectangleF(r.X, r.Y + w * 0.16f, w, w * 0.68f);
            Relleno(g, c, w * 0.18f, tinta);
            using (var b = new SolidBrush(fondo))
                g.FillPolygon(b, new[] { new PointF(r.X + w * 0.40f, r.Y + w * 0.33f), new PointF(r.X + w * 0.40f, r.Y + w * 0.67f), new PointF(r.X + w * 0.68f, r.Y + w * 0.50f) });
        }
        else if (id == "x")
        {
            using (var p = new Pen(tinta, w * 0.14f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
            {
                g.DrawLine(p, r.X + w * 0.12f, r.Y + w * 0.1f, r.X + w * 0.88f, r.Y + w * 0.9f);
                p.Width = w * 0.08f;
                g.DrawLine(p, r.X + w * 0.86f, r.Y + w * 0.1f, r.X + w * 0.14f, r.Y + w * 0.9f);
            }
        }
        else if (id == "mail")
        {
            var c = new RectangleF(r.X + w * 0.04f, r.Y + w * 0.2f, w * 0.92f, w * 0.6f);
            using (var p = new Pen(tinta, w * 0.11f) { LineJoin = LineJoin.Round })
            {
                g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height);
                g.DrawLines(p, new[] { new PointF(c.X, c.Y), new PointF(c.X + c.Width / 2, c.Y + c.Height * 0.55f), new PointF(c.Right, c.Y) });
            }
        }
        else if (id == "wiki")
        {
            using (var f = new Font("Georgia", w * 0.78f, FontStyle.Regular, GraphicsUnit.Pixel))
                Txt(g, "W", f, tinta, new RectangleF(r.X - w, r.Y - w * 0.04f, w * 3, w), StringAlignment.Center);
        }
        else if (id == "twitch")
        {
            using (var p = new Pen(tinta, w * 0.1f) { LineJoin = LineJoin.Miter })
            {
                g.DrawLines(p, new[] { new PointF(r.X + w * 0.2f, r.Y + w * 0.08f), new PointF(r.X + w * 0.88f, r.Y + w * 0.08f), new PointF(r.X + w * 0.88f, r.Y + w * 0.56f),
                    new PointF(r.X + w * 0.66f, r.Y + w * 0.78f), new PointF(r.X + w * 0.44f, r.Y + w * 0.78f), new PointF(r.X + w * 0.28f, r.Y + w * 0.94f),
                    new PointF(r.X + w * 0.28f, r.Y + w * 0.78f), new PointF(r.X + w * 0.12f, r.Y + w * 0.78f), new PointF(r.X + w * 0.12f, r.Y + w * 0.24f), new PointF(r.X + w * 0.2f, r.Y + w * 0.08f) });
                g.DrawLine(p, r.X + w * 0.48f, r.Y + w * 0.28f, r.X + w * 0.48f, r.Y + w * 0.5f);
                g.DrawLine(p, r.X + w * 0.68f, r.Y + w * 0.28f, r.X + w * 0.68f, r.Y + w * 0.5f);
            }
        }
    }
}

// ───────────────────────── Estado de la ventana en un instante ─────────────────────────
class Pest { public string Titulo, Ico, Url; public Pest(string t, string i, string u) { Titulo = t; Ico = i; Url = u; } }

class Estado
{
    public bool Oscuro, Circulo;
    public List<Pest> Tabs = new List<Pest>();
    public float[] Pop;
    public int Activa;
    public string Vista = "inicio";        // inicio, web
    public bool Gemini, Charlando, Pensando, Terminado, Caret;
    public string Escrito = "", Pregunta = "", Respuesta = "";
    public float Giro;                       // círculo de "pensando"
    public float Desplegable;                // 0..1
    public float TogOscuro, TogCirculo;      // 0..1
    public float Menu; public int MenuHover = -1; public PointF MenuEn;
    public float[] Trad = new float[0];
    public PointF Raton; public float RatonAlfa; public float Clic = -1;
    public string Hover;
    public string Aviso; public PointF AvisoEn;
}

// ───────────────────────── La ventana de Halo ─────────────────────────
static class Halo
{
    public const float W = 1280, H = 720;

    // Medidas de la cabecera (Cabecera.Distribuir / DistribuirCirculo)
    public class Cab
    {
        public List<RectangleF> Pest = new List<RectangleF>();
        public RectangleF Mas, Min, Max, Cerrar, Atras, Adelante, Recargar, Dir, Estrella, Tuerca, Menu, Circulo, Titulo;
        public float AltoP, Alto;
    }

    public static Cab Cabecera(Estado st)
    {
        var c = new Cab();
        c.AltoP = st.Circulo ? 40 : 38; c.Alto = st.Circulo ? 92 : 84;
        float h = c.AltoP, bw = 46;
        c.Cerrar = new RectangleF(W - bw, 0, bw, h); c.Max = new RectangleF(W - bw * 2, 0, bw, h); c.Min = new RectangleF(W - bw * 3, 0, bw, h);
        if (!st.Circulo)
        {
            float x0 = 18; int n = st.Tabs.Count;
            float disponible = c.Min.X - x0 - 110;
            float ancho = Math.Max(80, Math.Min(216, disponible / Math.Max(1, n)));
            float x = x0;
            for (int i = 0; i < n; i++)
            {
                float k = st.Pop != null && i < st.Pop.Length ? st.Pop[i] : 1;
                c.Pest.Add(new RectangleF(x, 4, ancho * k, h - 4));
                x += ancho * k;
            }
            c.Mas = new RectangleF(x + 8, 5, 30, 30);
            float y = h, ht = c.Alto - h - 1, b = 36;
            c.Atras = new RectangleF(11, y + (ht - b) / 2, b, b);
            c.Adelante = new RectangleF(49, c.Atras.Y, b, b);
            c.Recargar = new RectangleF(87, c.Atras.Y, b, b);
            c.Menu = new RectangleF(W - 14 - b, c.Atras.Y, b, b);
            c.Tuerca = new RectangleF(c.Menu.X - 2 - b, c.Atras.Y, b, b);
            float hd = 34;
            c.Dir = new RectangleF(136, y + (ht - hd) / 2, c.Tuerca.X - 10 - 136, hd);
        }
        else
        {
            float ht = c.Alto - h - 1, d = c.Alto - 10;
            c.Circulo = new RectangleF(10, 5, d, d);
            float x0 = c.Circulo.Right + 12, b = 32, yb = (h - b) / 2 + 2;
            c.Atras = new RectangleF(x0, yb, b, b);
            c.Adelante = new RectangleF(c.Atras.Right + 4, yb, b, b);
            c.Recargar = new RectangleF(c.Adelante.Right + 4, yb, b, b);
            float fin = c.Min.X - 80;
            c.Titulo = new RectangleF(c.Recargar.Right + 14, 0, Math.Max(0, Math.Min(520, fin - c.Recargar.Right - 14)), h);
            float hd = 36, bm = 36;
            c.Menu = new RectangleF(W - 14 - bm, h + (ht - bm) / 2, bm, bm);
            c.Tuerca = new RectangleF(c.Menu.X - 2 - bm, c.Menu.Y, bm, bm);
            c.Dir = new RectangleF(x0, h + (ht - hd) / 2, c.Tuerca.X - 10 - x0, hd);
        }
        c.Estrella = new RectangleF(c.Dir.Right - 40, c.Dir.Y, 34, c.Dir.Height);
        return c;
    }

    public static PointF CentroCirculo(Cab c) { return new PointF(c.Circulo.X + c.Circulo.Width / 2, c.Circulo.Y + c.Circulo.Height / 2); }

    public static PointF CentroPorcion(Estado st, Cab c, int i)
    {
        var ce = CentroCirculo(c); float r = c.Circulo.Width / 2, rc = r * 0.32f; int n = st.Tabs.Count;
        double a = (-90 + (i + 0.5) * 360.0 / n) * Math.PI / 180;
        float dist = (r + rc) / 2 + 1;
        return new PointF(ce.X + (float)Math.Cos(a) * dist, ce.Y + (float)Math.Sin(a) * dist);
    }

    static void Boton(Graphics g, Estado st, string zona, RectangleF r, string glifo)
    {
        if (st.Hover == zona) D.Circulo(g, r, r.Width, st.Clic >= 0 && st.Clic < 0.5f ? Tm.Presion : Tm.Hover);
        D.Glifo(g, glifo, Tm.Iconos, r, Tm.Icono);
    }

    public static void PintarCabecera(Graphics g, Estado st, Cab c)
    {
        float h = c.AltoP;
        using (var b = new SolidBrush(Tm.Titulo)) g.FillRectangle(b, 0, 0, W, h);
        using (var b = new SolidBrush(Tm.Barra)) g.FillRectangle(b, 0, h, W, c.Alto - h);
        using (var p = new Pen(Tm.Linea)) g.DrawLine(p, 0, c.Alto - 1, W, c.Alto - 1);

        for (int i = 0; i < c.Pest.Count; i++)
        {
            var r = c.Pest[i]; var t = st.Tabs[i];
            if (r.Width < 4) continue;
            bool activa = i == st.Activa, encima = st.Hover == "tab:" + i;
            var estado = g.Save();
            g.SetClip(new RectangleF(r.X, 0, r.Width + 1, h));
            if (activa)
                using (var path = D.Redondo(new RectangleF(r.X, r.Y, r.Width, r.Height + 1), 11, true))
                using (var b = new SolidBrush(Tm.Barra)) g.FillPath(b, path);
            else if (encima)
                using (var path = D.Redondo(new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 6), 9, false))
                using (var b = new SolidBrush(Tm.Hover)) g.FillPath(b, path);
            else if (i + 1 != st.Activa && i + 1 < c.Pest.Count)
                using (var p = new Pen(Color.FromArgb(Tm.Oscuro ? 60 : 40, Tm.Oscuro ? 255 : 0, Tm.Oscuro ? 255 : 0, Tm.Oscuro ? 255 : 0)))
                    g.DrawLine(p, r.Right, r.Y + 9, r.Right, r.Bottom - 9);
            float ic = 17;
            var ri = new RectangleF(r.X + 14, r.Y + (r.Height - ic) / 2, ic, ic);
            D.IconoWeb(g, t.Ico, ri, Tm.Icono, activa ? Tm.Barra : Tm.Titulo);
            bool conX = activa || encima;
            var rx = new RectangleF(r.Right - 12 - 22, r.Y + (r.Height - 22) / 2, 22, 22);
            D.Txt(g, t.Titulo, Tm.Letra, Tm.Texto, new RectangleF(r.X + 41, r.Y, (conX ? rx.X : r.Right - 10) - r.X - 45, r.Height));
            if (conX) D.Glifo(g, "", Tm.IconosPeq, rx, Tm.Icono);
            g.Restore(estado);
        }

        if (st.Circulo) PintarCirculo(g, st, c);
        else
        {
            if (st.Hover == "mas") D.Circulo(g, c.Mas, c.Mas.Width, st.Clic >= 0 && st.Clic < 0.5f ? Tm.Presion : Tm.Hover);
            D.Glifo(g, "", Tm.Iconos, c.Mas, Tm.Icono);
        }

        D.Glifo(g, "", Tm.IconosVentana, c.Min, Tm.Icono);
        D.Glifo(g, "", Tm.IconosVentana, c.Max, Tm.Icono);
        D.Glifo(g, "", Tm.IconosVentana, c.Cerrar, Tm.Icono);

        Boton(g, st, "atras", c.Atras, "");
        Boton(g, st, "adelante", c.Adelante, "");
        Boton(g, st, "recargar", c.Recargar, "");

        using (var path = D.Redondo(c.Dir, c.Dir.Height / 2, false))
        using (var b = new SolidBrush(Tm.Direccion)) g.FillPath(b, path);
        D.Glifo(g, "", Tm.Iconos, new RectangleF(c.Dir.X + 8, c.Dir.Y, 34, c.Dir.Height), Tm.Icono);
        var act = st.Tabs.Count > 0 ? st.Tabs[st.Activa] : null;
        string url = act != null ? act.Url : "";
        D.Txt(g, url, Tm.LetraDir, Tm.Texto, new RectangleF(c.Dir.X + 42, c.Dir.Y, c.Estrella.X - c.Dir.X - 48, c.Dir.Height));
        D.Glifo(g, "", Tm.Iconos, c.Estrella, Tm.Icono);
        Boton(g, st, "tuerca", c.Tuerca, "");
        Boton(g, st, "menu", c.Menu, "");
    }

    // Cabecera.PintarCirculo
    static void PintarCirculo(Graphics g, Estado st, Cab cab)
    {
        int n = st.Tabs.Count;
        var c = CentroCirculo(cab);
        float r = cab.Circulo.Width / 2, rc = r * 0.32f;
        var caja = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        float paso = 360f / n;
        for (int i = 0; i < n; i++)
        {
            float ini = -90 + i * paso;
            bool activa = i == st.Activa, encima = st.Hover == "tab:" + i;
            using (var path = new GraphicsPath())
            {
                if (n == 1) path.AddEllipse(caja); else path.AddPie(caja.X, caja.Y, caja.Width, caja.Height, ini, paso);
                using (var b = new SolidBrush(activa ? Tm.Caja : Tm.Direccion)) g.FillPath(b, path);
                if (encima && !activa) using (var b = new SolidBrush(Tm.Hover)) g.FillPath(b, path);
            }
            if (activa && n > 1)
                using (var p = new Pen(Tm.Icono, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, new RectangleF(caja.X + 1.5f, caja.Y + 1.5f, caja.Width - 3, caja.Height - 3), ini + 6, paso - 12);
        }
        if (n > 1)
            using (var p = new Pen(Tm.Barra, 2.5f))
                for (int i = 0; i < n; i++)
                {
                    double a = (-90 + i * paso) * Math.PI / 180;
                    g.DrawLine(p, c.X, c.Y, c.X + (float)Math.Cos(a) * (r + 1), c.Y + (float)Math.Sin(a) * (r + 1));
                }
        using (var p = new Pen(Tm.BordeCaja)) g.DrawEllipse(p, caja);
        float ic = n <= 6 ? 18 : n <= 10 ? 14 : 11;
        for (int i = 0; i < n; i++)
        {
            var pc = CentroPorcion(st, cab, i);
            D.IconoWeb(g, st.Tabs[i].Ico, new RectangleF(pc.X - ic / 2, pc.Y - ic / 2, ic, ic), Tm.Icono, i == st.Activa ? Tm.Caja : Tm.Direccion);
        }
        var rCentro = new RectangleF(c.X - rc, c.Y - rc, rc * 2, rc * 2);
        using (var b = new SolidBrush(Tm.Barra)) g.FillEllipse(b, rCentro);
        using (var p = new Pen(Tm.BordeCaja)) g.DrawEllipse(p, rCentro);
        D.Glifo(g, "", Tm.IconosPeq, rCentro, Tm.Icono);
        if (st.Tabs.Count > 0) D.Txt(g, st.Tabs[st.Activa].Titulo, Tm.Letra, Tm.Texto, cab.Titulo);
    }

    // ── Pantalla de inicio (Inicio.OnLayout / OnPaint) ──
    public class Ini { public RectangleF Caja, Flecha, Gemini, CajaG, EnviarG, NuevaG, Tuerca, Historial, Cuentas, Charla; public float Top; }

    public static Ini Inicio(Estado st, float top)
    {
        var L = new Ini(); L.Top = top;
        float Wc = W, Hc = H - top, h = 53, sepG = 12;
        float w = Math.Min(628, Wc - 48 - h - sepG);
        float x0 = (int)((Wc - (w + sepG + h)) / 2);
        float y = st.Charlando ? 28 : st.Gemini ? (int)(Hc * 0.40f) - h / 2 : (int)(Hc * 0.47f) - h / 2;
        y += top;
        L.Caja = new RectangleF(x0, y, w, h);
        L.Flecha = new RectangleF(L.Caja.Right - 54, y, 44, h);
        L.Gemini = new RectangleF(L.Caja.Right + sepG, y, h, h);
        L.CajaG = new RectangleF(L.Caja.X, L.Caja.Bottom + 14, w, h);
        L.EnviarG = new RectangleF(L.CajaG.Right - 54, L.CajaG.Y, 44, h);
        L.NuevaG = new RectangleF(L.EnviarG.X - 40, L.CajaG.Y, 40, h);
        float t = 44, sep = 14;
        L.Tuerca = new RectangleF((Wc - t) / 2, top + Hc - t - 26, t, t);
        L.Historial = new RectangleF(L.Tuerca.X - sep - t, L.Tuerca.Y, t, t);
        L.Cuentas = new RectangleF(L.Tuerca.Right + sep, L.Tuerca.Y, t, t);
        L.Charla = new RectangleF(L.CajaG.X + 8, L.CajaG.Bottom + 22, w - 16, Math.Max(40, L.Tuerca.Y - 18 - L.CajaG.Bottom - 22));
        return L;
    }

    static readonly string[][] Atajos = { new[] { "yt", "YouTube" }, new[] { "x", "X" }, new[] { "mail", "Gmail" }, new[] { "wiki", "Wikipedia" }, new[] { "twitch", "Twitch" } };

    public static void PintarInicio(Graphics g, Estado st, Ini L)
    {
        using (var b = new SolidBrush(Tm.Inicio)) g.FillRectangle(b, 0, L.Top, W, H - L.Top);
        if (!st.Charlando)
        {
            float l = 52;
            g.DrawImage(Tm.Logo, (W - l) / 2, L.Caja.Y - 104 - l / 2, l, l);
            D.Txt(g, "Halo", Tm.LetraTitulo, Tm.Texto, new RectangleF(0, L.Caja.Y - 66, W, 30), StringAlignment.Center);
        }
        D.Sombra(g, L.Caja, L.Caja.Height / 2);
        D.Relleno(g, L.Caja, L.Caja.Height / 2, Tm.Caja, Tm.BordeCaja);
        D.Glifo(g, "", Tm.IconosCaja, new RectangleF(L.Caja.X + 16, L.Caja.Y, 40, L.Caja.Height), Tm.Icono);
        D.Glifo(g, "", Tm.IconosCaja, L.Flecha, Tm.Icono);
        D.Txt(g, "Busca o pregunta lo que quieras", Tm.LetraGrande, Tm.Suave, new RectangleF(L.Caja.X + 60, L.Caja.Y, L.Flecha.X - L.Caja.X - 64, L.Caja.Height));

        D.Sombra(g, L.Gemini, L.Gemini.Height / 2);
        bool abierta = st.Gemini;
        using (var b = new SolidBrush(abierta ? Tm.Icono : st.Hover == "gemini" ? Tm.Direccion : Tm.Caja)) g.FillEllipse(b, L.Gemini);
        if (!abierta) using (var p = new Pen(Tm.BordeCaja)) g.DrawEllipse(p, L.Gemini);
        D.Estrella(g, L.Gemini.X + L.Gemini.Width / 2, L.Gemini.Y + L.Gemini.Height / 2, 11, abierta ? Tm.Caja : Tm.Icono);

        if (st.Gemini)
        {
            D.Sombra(g, L.CajaG, L.CajaG.Height / 2);
            D.Relleno(g, L.CajaG, L.CajaG.Height / 2, Tm.Caja, Tm.BordeCaja);
            D.Estrella(g, L.CajaG.X + 36, L.CajaG.Y + L.CajaG.Height / 2, 8.5f, Tm.Icono);
            float finTexto = (st.Charlando ? L.NuevaG.X : L.EnviarG.X) - 4;
            var rt = new RectangleF(L.CajaG.X + 60, L.CajaG.Y, finTexto - L.CajaG.X - 60, L.CajaG.Height);
            if (st.Escrito.Length == 0) D.Txt(g, "Pregunta a Gemini", Tm.LetraGrande, Tm.Suave, rt);
            else D.Txt(g, st.Escrito, Tm.LetraGrande, Tm.Texto, rt);
            if (st.Caret)
            {
                float cx = rt.X + (st.Escrito.Length > 0 ? D.Medir(g, st.Escrito, Tm.LetraGrande).Width + 1 : 0);
                using (var p = new Pen(Tm.Texto, 1.2f)) g.DrawLine(p, cx, rt.Y + 16, cx, rt.Bottom - 16);
            }
            if (st.Pensando)
                using (var p = new Pen(Tm.Suave, 2f)) g.DrawArc(p, L.EnviarG.X + L.EnviarG.Width / 2 - 8, L.EnviarG.Y + L.EnviarG.Height / 2 - 8, 16, 16, st.Giro, 270);
            else D.Glifo(g, "", Tm.IconosCaja, L.EnviarG, Tm.Icono);
            if (st.Charlando) D.Glifo(g, "", Tm.IconosCaja, L.NuevaG, Tm.Suave);
            if (st.Charlando) PintarCharla(g, st, L.Charla);
        }
        else PintarAtajos(g, st, L);

        foreach (var bt in new[] { Tuple.Create(L.Historial, "", "historial"), Tuple.Create(L.Tuerca, "", "tuercaini"), Tuple.Create(L.Cuentas, "", "cuentas") })
        {
            bool s = st.Hover == bt.Item3;
            using (var b = new SolidBrush(Color.FromArgb(s ? 245 : 200, Tm.Caja))) g.FillEllipse(b, bt.Item1);
            using (var p = new Pen(Color.FromArgb(s ? 255 : 160, Tm.BordeCaja))) g.DrawEllipse(p, bt.Item1);
            D.Glifo(g, bt.Item2, Tm.Iconos, bt.Item1, Tm.Icono);
        }
    }

    static void PintarAtajos(Graphics g, Estado st, Ini L)
    {
        float w = 84, h = 82, c = 48;
        int n = Atajos.Length + 1;
        int porFila = Math.Max(1, Math.Min(n, (int)(L.Caja.Width / w)));
        float y0 = L.Caja.Bottom + 30;
        float x0 = L.Caja.X + (L.Caja.Width - Math.Min(porFila, n) * w) / 2;
        for (int i = 0; i < n; i++)
        {
            var r = new RectangleF(x0 + i * w, y0, w, h);
            var circ = new RectangleF(r.X + (w - c) / 2, r.Y + 4, c, c);
            using (var b = new SolidBrush(Tm.Caja)) g.FillEllipse(b, circ);
            using (var p = new Pen(Tm.BordeCaja)) g.DrawEllipse(p, circ);
            if (i == n - 1)
            {
                D.Glifo(g, "", Tm.Iconos, circ, Tm.Icono);
                D.Txt(g, "Añadir", Tm.LetraPeq, Tm.Suave, new RectangleF(r.X, circ.Bottom + 6, w, 20), StringAlignment.Center);
                continue;
            }
            float t = 24;
            D.IconoWeb(g, Atajos[i][0], new RectangleF(circ.X + (c - t) / 2, circ.Y + (c - t) / 2, t, t), Tm.Icono, Tm.Caja);
            D.Txt(g, Atajos[i][1], Tm.LetraPeq, Tm.Texto, new RectangleF(r.X + 2, circ.Bottom + 6, w - 4, 20), StringAlignment.Center);
        }
    }

    // Charla.OnPaint: tu pregunta a la derecha, la respuesta a la izquierda
    static void PintarCharla(Graphics g, Estado st, RectangleF R)
    {
        float ancho = R.Width - 14, maxB = ancho * 0.82f, pad = 14, padV = 10;
        float maxT = maxB - pad * 2;
        var sp = D.Medir(g, st.Pregunta, Tm.LetraCharla, maxT);
        string resp = st.Respuesta.Length > 0 ? st.Respuesta : "Pensando…";
        var sr = D.Medir(g, resp, Tm.LetraCharla, maxT);
        float y = R.Y + 4;
        var bp = new RectangleF(R.X + ancho - sp.Width - pad * 2, y, sp.Width + pad * 2, sp.Height + padV * 2);
        D.Relleno(g, bp, Math.Min(18, bp.Height / 2), Tm.Direccion);
        D.Txt(g, st.Pregunta, Tm.LetraCharla, Tm.Texto, new RectangleF(bp.X + pad, bp.Y + padV, sp.Width + 2, sp.Height), StringAlignment.Near, StringAlignment.Near, false);
        y = bp.Bottom + 8;
        var br = new RectangleF(R.X, y, sr.Width + pad * 2, sr.Height + padV * 2);
        D.Relleno(g, br, Math.Min(18, br.Height / 2), Tm.Caja, Tm.BordeCaja);
        D.Txt(g, resp, Tm.LetraCharla, st.Respuesta.Length == 0 ? Tm.Suave : Tm.Texto, new RectangleF(br.X + pad, br.Y + padV, sr.Width + 2, sr.Height + 2), StringAlignment.Near, StringAlignment.Near, false);
        if (st.Terminado) D.Txt(g, "Copiar", Tm.LetraPeq, Tm.Suave, new RectangleF(R.X + 8, br.Bottom + 4, 100, 20));
    }

    // ── Páginas web de ejemplo (dibujos sencillos, como se verían en el motor) ──
    public static readonly string[][] Articulo = {
        new[] { "Mountain", "Montaña" },
        new[] { "From Wikipedia, the free encyclopedia", "De Wikipedia, la enciclopedia libre" },
        new[] { "A mountain is an elevated portion of the Earth's crust,", "Una montaña es una parte elevada de la corteza terrestre," },
        new[] { "generally with steep sides that show exposed bedrock.", "normalmente con laderas empinadas y roca al descubierto." },
        new[] { "Mountains are formed by tectonic forces or volcanism.", "Las montañas se forman por fuerzas tectónicas o volcanes." },
        new[] { "Many of the world's rivers start in the mountains.", "Muchos de los ríos del mundo nacen en las montañas." },
        new[] { "Read", "Leer" }, new[] { "Edit", "Editar" }, new[] { "View history", "Ver historial" } };

    public static void PintarWeb(Graphics g, Estado st, float top)
    {
        var area = new RectangleF(0, top, W, H - top);
        using (var b = new SolidBrush(Tm.Web)) g.FillRectangle(b, area);
        string ico = st.Tabs[st.Activa].Ico;
        var est = g.Save();
        g.SetClip(area);
        if (ico == "yt") PaginaVideos(g, top);
        else if (ico == "x") PaginaFeed(g, top);
        else if (ico == "wiki") PaginaArticulo(g, st, top);
        else PaginaVideos(g, top);
        g.Restore(est);
    }

    static void Linea(Graphics g, float x, float y, float w, float h, Color c) { D.Relleno(g, new RectangleF(x, y, w, h), h / 2, c); }

    static void PaginaVideos(Graphics g, float top)
    {
        Color bl = Tm.Bloque, bl2 = Tm.Oscuro ? Tm.C(0x3A3A3A) : Tm.C(0xDADADA);
        D.IconoWeb(g, "yt", new RectangleF(28, top + 16, 30, 30), Tm.TextoWeb, Tm.Web);
        D.Txt(g, "YouTube", new Font(Tm.Letra.FontFamily, 13f, FontStyle.Bold), Tm.TextoWeb, new RectangleF(64, top + 16, 120, 30));
        D.Relleno(g, new RectangleF(360, top + 14, 520, 36), 18, Tm.Web, bl2);
        for (int i = 0; i < 6; i++) { D.Circulo(g, new RectangleF(30, top + 90 + i * 52, 24, 24), 24, bl); Linea(g, 66, top + 98 + i * 52, 70, 9, bl); }
        float x0 = 190, wc = 252, gap = 18;
        for (int f = 0; f < 3; f++)
            for (int k = 0; k < 4; k++)
            {
                float x = x0 + k * (wc + gap), y = top + 76 + f * 214;
                D.Relleno(g, new RectangleF(x, y, wc, wc * 9 / 16), 12, bl);
                D.Circulo(g, new RectangleF(x, y + 152, 30, 30), 30, bl2);
                Linea(g, x + 40, y + 154, wc - 60, 10, bl2);
                Linea(g, x + 40, y + 172, wc - 120, 9, bl);
            }
    }

    static void PaginaFeed(Graphics g, float top)
    {
        Color bl = Tm.Bloque, bl2 = Tm.Oscuro ? Tm.C(0x3A3A3A) : Tm.C(0xDADADA), lin = Tm.Oscuro ? Tm.C(0x2F2F2F) : Tm.C(0xEFEFEF);
        float x0 = 380, w = 560;
        using (var p = new Pen(lin)) { g.DrawLine(p, x0, top, x0, H); g.DrawLine(p, x0 + w, top, x0 + w, H); }
        D.IconoWeb(g, "x", new RectangleF(250, top + 20, 26, 26), Tm.TextoWeb, Tm.Web);
        D.Txt(g, "Para ti", new Font(Tm.Letra.FontFamily, 11f, FontStyle.Bold), Tm.TextoWeb, new RectangleF(x0, top + 14, w, 34), StringAlignment.Center);
        using (var p = new Pen(lin)) g.DrawLine(p, x0, top + 56, x0 + w, top + 56);
        float y = top + 72;
        for (int i = 0; i < 4; i++)
        {
            D.Circulo(g, new RectangleF(x0 + 18, y, 40, 40), 40, bl2);
            Linea(g, x0 + 70, y + 4, 150, 10, bl2);
            Linea(g, x0 + 70, y + 24, w - 110, 9, bl);
            Linea(g, x0 + 70, y + 40, w - 180, 9, bl);
            float alto = i % 2 == 0 ? 150 : 0;
            if (alto > 0) D.Relleno(g, new RectangleF(x0 + 70, y + 60, w - 90, alto), 14, bl);
            y += 80 + alto + (alto > 0 ? 14 : 0);
            using (var p = new Pen(lin)) g.DrawLine(p, x0, y - 8, x0 + w, y - 8);
        }
    }

    static void PaginaArticulo(Graphics g, Estado st, float top)
    {
        Color bl = Tm.Bloque, lin = Tm.Oscuro ? Tm.C(0x333333) : Tm.C(0xC8CCD1);
        D.IconoWeb(g, "wiki", new RectangleF(40, top + 18, 40, 40), Tm.TextoWeb, Tm.Web);
        D.Txt(g, "WIKIPEDIA", new Font("Georgia", 12f), Tm.TextoWeb, new RectangleF(90, top + 18, 200, 40));
        D.Relleno(g, new RectangleF(420, top + 20, 440, 36), 4, Tm.Web, lin);
        for (int i = 0; i < 6; i++) Linea(g, 40, top + 110 + i * 34, 120, 9, bl);
        float x = 230, y = top + 96;
        // Pestañitas Leer · Editar · Ver historial (arriba a la derecha)
        float xt = 1240;
        for (int k = 8; k >= 6; k--)
        {
            string s = Mezcla(st, k);
            float ancho = D.Medir(g, s, Tm.Letra).Width;
            xt -= ancho + 18;
            TextoTraducido(g, st, k, Tm.Letra, Tm.TextoWeb, new RectangleF(xt, y, ancho + 20, 24));
        }
        TextoTraducido(g, st, 0, new Font("Georgia", 24f), Tm.TextoWeb, new RectangleF(x, y + 26, 700, 44));
        using (var p = new Pen(lin)) g.DrawLine(p, x, y + 76, 1240, y + 76);
        TextoTraducido(g, st, 1, Tm.LetraPeq, Tm.Suave, new RectangleF(x, y + 84, 700, 22));
        var f = new Font(Tm.Letra.FontFamily, 12f);
        for (int k = 2; k <= 5; k++) TextoTraducido(g, st, k, f, Tm.TextoWeb, new RectangleF(x, y + 120 + (k - 2) * 32, 720, 30));
        D.Relleno(g, new RectangleF(980, y + 120, 260, 190), 4, bl);
        for (int k = 0; k < 6; k++) Linea(g, x, y + 270 + k * 28, k % 3 == 2 ? 520 : 700, 9, bl);
    }

    static string Mezcla(Estado st, int k) { return st.Trad.Length > k && st.Trad[k] >= 0.5f ? Articulo[k][1] : Articulo[k][0]; }

    // Cada línea sube y cambia al español
    static void TextoTraducido(Graphics g, Estado st, int k, Font f, Color c, RectangleF r)
    {
        float p = st.Trad.Length > k ? st.Trad[k] : 0;
        var est = g.Save();
        g.SetClip(new RectangleF(r.X - 4, r.Y - 2, r.Width + 300, r.Height + 4));
        if (p < 1) D.Txt(g, Articulo[k][0], f, D.A(c, 1 - p), new RectangleF(r.X, r.Y - p * r.Height, r.Width + 300, r.Height));
        if (p > 0) D.Txt(g, Articulo[k][1], f, D.A(c, p), new RectangleF(r.X, r.Y + (1 - p) * r.Height, r.Width + 300, r.Height));
        g.Restore(est);
    }

    // ── Desplegable de Configuración (PanelAjustes en modo desplegable) ──
    public static readonly string[][] Filas = {
        new[] { "oscuro", "Modo oscuro", "También en las webs que lo admiten" },
        new[] { "buscador", "Buscador", "El que se usa al escribir en la caja" },
        new[] { "circulo", "Pestañas en círculo", "Cada pestaña es una porción de un círculo" },
        new[] { "bloquear", "Bloquear anuncios", "Carga más rápido y gasta menos" },
        new[] { "congelar", "Congelar pestañas sin usar", "Tras 5 minutos, si no están sonando" },
        new[] { "contrasenas", "Guardar contraseñas", "Te ofrece guardarlas y las rellena sola" },
        new[] { "vercontrasenas", "Ver contraseñas", "Protegidas con el PIN de tu perfil" },
        new[] { "gemini", "Preguntas a Gemini", "Si escribes una pregunta, responde Gemini" },
        new[] { "geminiapi", "Clave de la API de Gemini", "Opcional: respuestas más rápidas y estables" },
        new[] { "localhost", "Abrir los localhost de Claude", "Cuando Claude arranca un servidor, se abre solo" },
        new[] { "extensiones", "Extensiones", "Añade extensiones de la Chrome Web Store" },
        new[] { "borrar", "Borrar datos de navegación", "Cookies, historial y caché" } };

    public static RectangleF Tarjeta(Cab c) { return new RectangleF(c.Tuerca.Right - 440, c.Tuerca.Bottom + 6, 440, 62 + 45 * Filas.Length + 10); }
    public static RectangleF Interruptor(Cab c, int fila)
    {
        var t = Tarjeta(c); float der = t.Right - 24, y = t.Y + 62 + fila * 45;
        return new RectangleF(der - 44, y + (45 - 24) / 2, 44, 24);
    }

    public static void PintarDesplegable(Graphics g, Estado st, Cab c)
    {
        if (st.Desplegable <= 0) return;
        var t = Tarjeta(c);
        float k = Anim.Back(st.Desplegable);
        var est = g.Save();
        g.TranslateTransform(t.Right, t.Y);
        g.ScaleTransform(0.96f + 0.04f * k, 0.3f + 0.7f * k);
        g.TranslateTransform(-t.Right, -t.Y);
        float a = Math.Min(1, st.Desplegable * 2.5f);
        D.Sombra2(g, t, 8, (int)(10 * a));
        D.Relleno(g, t, 8, D.A(Tm.Caja, a), D.A(Tm.BordeCaja, a));
        if (a > 0.6f)
        {
            float x = t.X + 24, der = t.Right - 24, w = t.Width;
            D.Txt(g, "Configuración", Tm.LetraTitulo, Tm.Texto, new RectangleF(x, t.Y, w, 62));
            D.Glifo(g, "", Tm.IconosPeq, new RectangleF(t.Right - 52, t.Y + 14, 34, 34), Tm.Icono);
            for (int i = 0; i < Filas.Length; i++)
            {
                float y = t.Y + 62 + i * 45; string id = Filas[i][0];
                using (var p = new Pen(Tm.Linea)) g.DrawLine(p, x, y, der, y);
                D.Txt(g, Filas[i][1], Tm.Letra, Tm.Texto, new RectangleF(x, y + 4, w, 22));
                D.Txt(g, Filas[i][2], Tm.LetraPeq, Tm.Suave, new RectangleF(x, y + 24, w, 18));
                if (id == "oscuro" || id == "circulo" || id == "bloquear" || id == "congelar" || id == "contrasenas" || id == "gemini" || id == "localhost")
                {
                    float on = id == "oscuro" ? st.TogOscuro : id == "circulo" ? st.TogCirculo : 1;
                    PintarInterruptor(g, new RectangleF(der - 44, y + (45 - 24) / 2, 44, 24), on);
                }
                else if (id == "buscador") Selector(g, der, y);
                else
                {
                    string texto = id == "vercontrasenas" ? "Ver" : id == "geminiapi" ? "Poner clave" : id == "extensiones" ? "Gestionar" : "Borrar";
                    float bw = D.Medir(g, texto, Tm.LetraPeq).Width + 30, bh = 34;
                    var r = new RectangleF(der - bw, y + (45 - bh) / 2, bw, bh);
                    D.Relleno(g, r, bh / 2, Tm.Direccion);
                    D.Txt(g, texto, Tm.LetraPeq, Tm.Texto, r, StringAlignment.Center);
                }
            }
        }
        g.Restore(est);
    }

    static void Selector(Graphics g, float der, float y)
    {
        string[] n = { "YouTube", "Google", "DuckDuckGo" };
        float sw = 252, sh = 34;
        var r = new RectangleF(der - sw, y + (45 - sh) / 2, sw, sh);
        D.Relleno(g, r, sh / 2, Tm.Direccion);
        float ancho = sw / 3;
        for (int k = 0; k < 3; k++)
        {
            var rs = new RectangleF(r.X + k * ancho, r.Y, ancho, sh);
            bool sel = k == 1;
            if (sel) D.Relleno(g, RectangleF.Inflate(rs, -3, -3), (sh - 6) / 2, Tm.Caja, Tm.BordeCaja);
            D.Txt(g, n[k], Tm.LetraPeq, sel ? Tm.Texto : Tm.Suave, rs, StringAlignment.Center);
        }
    }

    static void PintarInterruptor(Graphics g, RectangleF r, float on)
    {
        bool encendido = on >= 0.5f;
        using (var path = D.Redondo(r, r.Height / 2, false))
        {
            using (var b = new SolidBrush(encendido ? Tm.Icono : Tm.Direccion)) g.FillPath(b, path);
            if (!encendido) using (var p = new Pen(Tm.BordeCaja)) g.DrawPath(p, path);
        }
        float d = r.Height - 8, k = Anim.Back(on);
        float x = r.X + 4 + (r.Width - 8 - d) * k;
        using (var b = new SolidBrush(encendido ? Tm.Caja : Tm.Suave)) g.FillEllipse(b, x, r.Y + 4, d, d);
    }

    // ── Menú del clic derecho (con "Traducir página al español" arriba) ──
    static readonly string[] Opciones = { "Traducir página al español", "-", "Atrás", "Adelante", "Volver a cargar", "-", "Guardar como", "Imprimir", "-", "Inspeccionar" };
    public static RectangleF OpcionMenu(Estado st, int i)
    {
        float y = st.MenuEn.Y + 6;
        for (int k = 0; k < i; k++) y += Opciones[k] == "-" ? 9 : 32;
        return new RectangleF(st.MenuEn.X + 4, y, 272, 32);
    }

    public static void PintarMenu(Graphics g, Estado st)
    {
        if (st.Menu <= 0) return;
        float alto = 12 + Opciones.Sum(o => o == "-" ? 9 : 32);
        var r = new RectangleF(st.MenuEn.X, st.MenuEn.Y, 280, alto);
        var est = g.Save();
        float k = 0.92f + 0.08f * Anim.Out(st.Menu);
        g.TranslateTransform(r.X, r.Y); g.ScaleTransform(k, k); g.TranslateTransform(-r.X, -r.Y);
        D.Sombra2(g, r, 8, (int)(12 * st.Menu));
        D.Relleno(g, r, 8, D.A(Tm.Caja, st.Menu), D.A(Tm.BordeCaja, st.Menu));
        for (int i = 0; i < Opciones.Length; i++)
        {
            var o = OpcionMenu(st, i);
            if (Opciones[i] == "-") { using (var p = new Pen(D.A(Tm.Linea, st.Menu))) g.DrawLine(p, r.X + 8, o.Y + 4, r.Right - 8, o.Y + 4); continue; }
            if (st.MenuHover == i) D.Relleno(g, o, 4, D.A(Tm.Oscuro ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0), st.Menu));
            Color col = (i == 3) ? Tm.Suave : Tm.Texto;
            D.Txt(g, Opciones[i], Tm.Letra, D.A(col, st.Menu), new RectangleF(o.X + 34, o.Y, o.Width - 40, o.Height));
        }
        g.Restore(est);
    }

    // ── Ventana completa ──
    public static void Pintar(Graphics g, Estado st)
    {
        Tm.Aplicar(st.Oscuro);
        var c = Cabecera(st);
        if (st.Vista == "inicio") PintarInicio(g, st, Inicio(st, c.Alto)); else PintarWeb(g, st, c.Alto);
        PintarCabecera(g, st, c);
        PintarMenu(g, st);
        PintarDesplegable(g, st, c);
        if (st.Aviso != null)
        {
            var s = D.Medir(g, st.Aviso, Tm.LetraPeq);
            var r = new RectangleF(st.AvisoEn.X, st.AvisoEn.Y, s.Width + 16, s.Height + 10);
            D.Sombra2(g, r, 4, 8);
            D.Relleno(g, r, 4, Tm.Caja, Tm.BordeCaja);
            D.Txt(g, st.Aviso, Tm.LetraPeq, Tm.Texto, r, StringAlignment.Center);
        }
        // Ratón
        if (st.RatonAlfa > 0)
        {
            var p = st.Raton;
            if (st.Clic >= 0 && st.Clic <= 1)
            {
                float rr = 6 + 22 * Anim.Out(st.Clic);
                using (var pen = new Pen(D.A(Tm.Oscuro ? Color.White : Color.Black, (1 - st.Clic) * 0.55f * st.RatonAlfa), 2.5f))
                    g.DrawEllipse(pen, p.X - rr, p.Y - rr, rr * 2, rr * 2);
            }
            var pts = new[] { new PointF(0, 0), new PointF(0, 17), new PointF(4.4f, 13), new PointF(7.4f, 19.6f), new PointF(10, 18.6f), new PointF(7.1f, 12.2f), new PointF(12.6f, 12.2f) };
            float esc = st.Clic >= 0 && st.Clic < 0.3f ? 0.88f : 1f;
            var q = pts.Select(v => new PointF(p.X + v.X * esc, p.Y + v.Y * esc)).ToArray();
            using (var b = new SolidBrush(D.A(Color.White, st.RatonAlfa))) g.FillPolygon(b, q);
            using (var pen = new Pen(D.A(Color.Black, st.RatonAlfa), 1.1f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, q);
        }
    }
}

// ───────────────────────── Tiempos y suavizados ─────────────────────────
static class Anim
{
    public static float Cl(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    public static float Seg(float t, float a, float b) { return Cl((t - a) / (b - a)); }
    public static float Out(float x) { x = Cl(x); return 1 - (1 - x) * (1 - x) * (1 - x); }
    public static float InOut(float x) { x = Cl(x); return x < 0.5f ? 4 * x * x * x : 1 - (float)Math.Pow(-2 * x + 2, 3) / 2; }
    public static float Back(float x)
    {
        x = Cl(x); const float c1 = 1.70158f, c3 = c1 + 1;
        return 1 + c3 * (float)Math.Pow(x - 1, 3) + c1 * (float)Math.Pow(x - 1, 2);
    }
    public static float L(float a, float b, float k) { return a + (b - a) * k; }
    public static PointF L(PointF a, PointF b, float k) { return new PointF(L(a.X, b.X, k), L(a.Y, b.Y, k)); }
    public static PointF Centro(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }
}

// ───────────────────────── Guion del vídeo ─────────────────────────
// Cámara fija: la ventana de Halo se ve entera y quieta. Debajo, un título y una frase que explican
// lo que pasa. El ratón va despacio y se para antes de pulsar. Entre escenas, un fundido suave a negro.
static class Guion
{
    public const float Total = 55f;
    const int FW = 1920, FH = 1080;
    const float VX = 240, VY = 34, VS = 1.125f;          // la ventana: 1440×810, arriba y centrada
    static readonly float[] Cortes = { 3f, 13f, 36f, 45f, 51f };
    static readonly Color Fondo = Color.FromArgb(255, 10, 10, 10);

    static List<Pest> Cinco()
    {
        return new List<Pest> { new Pest("YouTube", "yt", "youtube.com"), new Pest("Inicio / X", "x", "x.com/home"),
            new Pest("Recibidos - Gmail", "mail", "mail.google.com"), new Pest("Mountain - Wikipedia", "wiki", "en.wikipedia.org/wiki/Mountain"),
            new Pest("Twitch", "twitch", "twitch.tv") };
    }

    static PointF Ruta(float t, float t0, float t1, PointF a, PointF b) { return Anim.L(a, b, Anim.InOut(Anim.Seg(t, t0, t1))); }
    static float Clic(float t, float tc) { return t >= tc && t <= tc + 0.5f ? (t - tc) / 0.5f : -1; }

    // ── 1. Inicio y Gemini (3–13 s) ──
    const string PreguntaG = "¿Qué ceno hoy en 10 minutos?";
    const string RespuestaG = "Tres ideas rápidas:\n1. Tortilla francesa con queso y tomate.\n2. Pasta con ajo, aceite y un poco de guindilla.\n3. Quesadillas de pollo con aguacate.";

    static Estado EscenaGemini(float t)
    {
        var st = new Estado();
        st.Tabs.Add(new Pest("Nueva pestaña", "halo", ""));
        st.Gemini = t >= 5.05f;
        st.Charlando = t >= 7.8f;
        var c = Halo.Cabecera(st);
        var L = Halo.Inicio(st, c.Alto);
        var Lg = Halo.Inicio(new Estado { Gemini = true }, c.Alto);
        PointF estrella = Anim.Centro(L.Gemini);
        st.Raton = t < 5.05f ? Ruta(t, 3.9f, 4.8f, new PointF(1100, 650), estrella) : Ruta(t, 5.3f, 5.8f, estrella, new PointF(Lg.CajaG.X + 320, Lg.CajaG.Y + 36));
        st.RatonAlfa = Anim.Seg(t, 3.6f, 3.9f) * (1 - Anim.Seg(t, 6.0f, 6.4f));
        st.Clic = Clic(t, 4.95f);
        if (t >= 4.6f && t < 5.05f) st.Hover = "gemini";
        if (!st.Charlando)
        {
            st.Escrito = PreguntaG.Substring(0, (int)(PreguntaG.Length * Anim.Seg(t, 5.8f, 7.4f)));
            st.Caret = st.Gemini && ((int)(t * 2.2f) % 2 == 0 || (t > 5.8f && t < 7.5f));
        }
        else
        {
            st.Pregunta = PreguntaG;
            st.Pensando = t < 8.5f;
            st.Giro = t * 480 % 360;
            st.Respuesta = RespuestaG.Substring(0, (int)(RespuestaG.Length * Anim.Seg(t, 8.5f, 10.8f)));
            st.Terminado = t >= 10.9f;
            st.Caret = (int)(t * 2.2f) % 2 == 0;
        }
        return st;
    }

    // ── 2. Pestañas (13–21 s) ──
    static Estado EscenaPestanas(float t)
    {
        var st = new Estado { Tabs = Cinco(), Vista = "web", Pop = new float[5] };
        float[] tiempos = { 0, 14.8f, 15.6f, 16.4f, 17.2f };
        st.Pop[0] = 1;
        for (int i = 1; i < 5; i++) st.Pop[i] = Anim.Out(Anim.Seg(t, tiempos[i], tiempos[i] + 0.3f));
        st.Activa = t >= 18.85f ? 1 : 0;
        var c = Halo.Cabecera(st);
        var mas = Anim.Centro(c.Mas);
        if (t < 14.7f) st.Raton = Ruta(t, 13.6f, 14.5f, new PointF(700, 420), mas);
        else if (t < 17.8f) st.Raton = mas;
        else st.Raton = Ruta(t, 17.8f, 18.6f, mas, Anim.Centro(c.Pest[1]));
        st.RatonAlfa = Anim.Seg(t, 13.4f, 13.6f);
        st.Clic = -1;
        for (int i = 1; i < 5; i++) { float k = Clic(t, tiempos[i] - 0.06f); if (k >= 0) st.Clic = k; }
        float kx = Clic(t, 18.8f); if (kx >= 0) st.Clic = kx;
        if (t >= 14.5f && t < 17.8f) st.Hover = "mas";
        if (t >= 18.5f) st.Hover = "tab:1";
        return st;
    }

    // ── 3, 4 y 5. Tuerca, círculo y modo oscuro (21–36 s) ──
    static Estado EscenaTuerca(float t, bool circulo, bool oscuro)
    {
        var st = new Estado { Oscuro = oscuro, Circulo = circulo, Tabs = Cinco(), Vista = "web", Activa = 1 };
        var cNormal = Halo.Cabecera(new Estado());
        var eCirc = new Estado { Circulo = true, Tabs = Cinco() };
        var cCirc = Halo.Cabecera(eCirc);
        st.Desplegable = Anim.Seg(t, 22.65f, 22.95f) * (1 - Anim.Seg(t, 34.5f, 34.65f));
        st.TogCirculo = Anim.Seg(t, 24.8f, 25.05f);
        st.TogOscuro = Anim.Seg(t, 31.6f, 31.85f);
        PointF tuerca = Anim.Centro(cNormal.Tuerca);
        PointF togC = Anim.Centro(Halo.Interruptor(cNormal, 2));
        PointF porcion = Halo.CentroPorcion(eCirc, cCirc, 3);
        PointF togO = Anim.Centro(Halo.Interruptor(cCirc, 0));
        PointF web = new PointF(520, 520);
        if (t < 23.0f) st.Raton = Ruta(t, 21.6f, 22.4f, new PointF(600, 400), tuerca);
        else if (t < 25.5f) st.Raton = Ruta(t, 23.6f, 24.6f, tuerca, togC);
        else if (t < 30.0f) st.Raton = Ruta(t, 26.0f, 26.8f, togC, porcion);
        else if (t < 33.5f) st.Raton = Ruta(t, 30.3f, 31.3f, porcion, togO);
        else st.Raton = Ruta(t, 33.6f, 34.3f, togO, web);
        st.RatonAlfa = 1;
        st.Clic = Math.Max(Math.Max(Clic(t, 22.55f), Clic(t, 24.75f)), Math.Max(Clic(t, 31.55f), Clic(t, 34.45f)));
        if (t >= 22.2f && t < 22.9f) st.Hover = "tuerca";
        if (circulo && t >= 26.8f && t < 29.9f) { st.Hover = "tab:3"; st.Aviso = "Mountain - Wikipedia"; st.AvisoEn = new PointF(porcion.X + 14, porcion.Y + 18); }
        return st;
    }

    // ── 6. Traductor (36–45 s) ──
    static Estado EscenaTraductor(float t)
    {
        var st = new Estado { Oscuro = true, Circulo = true, Tabs = Cinco(), Vista = "web", Activa = 3 };
        st.Tabs[3].Titulo = t >= 39.6f ? "Montaña - Wikipedia" : "Mountain - Wikipedia";
        st.MenuEn = new PointF(560, 330);
        st.Menu = Anim.Seg(t, 37.62f, 37.8f) * (1 - Anim.Seg(t, 39.2f, 39.3f));
        var op = Halo.OpcionMenu(st, 0);
        PointF clic = new PointF(556, 326), destino = new PointF(op.X + 120, op.Y + 16);
        st.Raton = t < 37.8f ? Ruta(t, 36.5f, 37.4f, new PointF(820, 560), clic) : Ruta(t, 38.1f, 38.8f, clic, destino);
        st.RatonAlfa = 1 - Anim.Seg(t, 42.0f, 42.4f);
        st.Clic = Math.Max(Clic(t, 37.55f), Clic(t, 39.15f));
        if (t >= 38.7f && t < 39.25f) st.MenuHover = 0;
        st.Trad = new float[Halo.Articulo.Length];
        int[] orden = { 6, 7, 8, 0, 1, 2, 3, 4, 5 };
        for (int k = 0; k < orden.Length; k++) st.Trad[orden[k]] = Anim.Out(Anim.Seg(t, 39.35f + k * 0.14f, 39.35f + k * 0.14f + 0.35f));
        return st;
    }

    // ── La ventana, quieta y entera ──
    static void Ventana(Graphics g, Estado st)
    {
        g.Clear(Fondo);
        var r = new RectangleF(VX, VY, Halo.W * VS, Halo.H * VS);
        for (int i = 24; i >= 2; i -= 2)
            using (var b = new SolidBrush(Color.FromArgb(6, 0, 0, 0))) g.FillRectangle(b, r.X - i, r.Y - i + 8, r.Width + i * 2, r.Height + i * 2);
        var est = g.Save();
        g.SetClip(r);
        g.TranslateTransform(VX, VY);
        g.ScaleTransform(VS, VS);
        Halo.Pintar(g, st);
        g.Restore(est);
        using (var p = new Pen(Color.FromArgb(255, 48, 48, 48))) g.DrawRectangle(p, r.X - 0.5f, r.Y - 0.5f, r.Width + 1, r.Height + 1);
    }

    static Bitmap tmpA, tmpB;
    static void Fundido(Graphics g, Action<Graphics> a, Action<Graphics> b, float k)
    {
        if (k <= 0) { a(g); return; }
        if (k >= 1) { b(g); return; }
        if (tmpA == null) { tmpA = new Bitmap(FW, FH, PixelFormat.Format32bppPArgb); tmpB = new Bitmap(FW, FH, PixelFormat.Format32bppPArgb); }
        using (var ga = Graphics.FromImage(tmpA)) { Calidad(ga); a(ga); }
        using (var gb = Graphics.FromImage(tmpB)) { Calidad(gb); b(gb); }
        g.DrawImageUnscaled(tmpA, 0, 0);
        using (var ia = new ImageAttributes())
        {
            ia.SetColorMatrix(new ColorMatrix { Matrix33 = k });
            g.DrawImage(tmpB, new Rectangle(0, 0, FW, FH), 0, 0, FW, FH, GraphicsUnit.Pixel, ia);
        }
    }

    public static void Calidad(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.CompositingQuality = CompositingQuality.HighQuality;
    }

    // ── Explicación debajo de la ventana: título y una frase ──
    static void Explica(Graphics g, float t, float a, float b, string titulo, string texto)
    {
        if (t < a || t > b) return;
        float p = Anim.Out(Anim.Seg(t, a, a + 0.45f)), q = Anim.Seg(t, b - 0.35f, b);
        float alfa = p * (1 - q);
        if (alfa <= 0) return;
        float sube = 14 * (1 - p);
        using (var f1 = new Font(Tm.Display, 50, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var f2 = new Font(Tm.Display, 32, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            D.Txt(g, titulo, f1, D.A(Color.White, alfa), new RectangleF(0, 878 + sube, FW, 64), StringAlignment.Center);
            D.Txt(g, texto, f2, D.A(Color.FromArgb(255, 178, 178, 178), alfa), new RectangleF(0, 946 + sube, FW, 48), StringAlignment.Center);
        }
    }

    // ── Escenas en negro: entrada, cifras y final ──
    static void Negro(Graphics g) { g.Clear(Fondo); }

    static void Centrado(Graphics g, string s, float tam, FontStyle estilo, Color c, float y, float alfa = 1, float esc = 1)
    {
        if (alfa <= 0) return;
        using (var f = new Font(Tm.Display, tam, estilo, GraphicsUnit.Pixel))
        {
            var est = g.Save();
            g.TranslateTransform(FW / 2f, y); g.ScaleTransform(esc, esc);
            D.Txt(g, s, f, D.A(c, alfa), new RectangleF(-FW, -tam, FW * 2, tam * 2), StringAlignment.Center);
            g.Restore(est);
        }
    }

    // Logo vectorial: 'tam' es lo que ocupa el cuadro del icono
    static void Logo(Graphics g, float cx, float cy, float tam, float esc, float alfa)
    {
        if (esc <= 0 || alfa <= 0 || Tm.LogoForma == null) return;
        var b = Tm.LogoForma.GetBounds();
        float k = tam * 0.9f / Math.Max(b.Width, b.Height);
        var est = g.Save();
        g.TranslateTransform(cx, cy); g.ScaleTransform(esc * k, esc * k);
        g.TranslateTransform(-(b.X + b.Width / 2), -(b.Y + b.Height / 2));
        using (var br = new SolidBrush(D.A(Color.White, alfa))) g.FillPath(br, Tm.LogoForma);
        g.Restore(est);
    }

    static float Aparece(float t, float a) { return Anim.Seg(t, a, a + 0.4f); }
    static float Crece(float t, float a) { return 0.92f + 0.08f * Anim.Out(Anim.Seg(t, a, a + 0.5f)); }

    static void Entrada(Graphics g, float t)
    {
        Negro(g);
        Logo(g, FW / 2f, 390, 230, Crece(t, 0.1f), Aparece(t, 0.1f));
        Centrado(g, "Halo", 140, FontStyle.Bold, Color.White, 610, Aparece(t, 0.6f), Crece(t, 0.6f));
        Centrado(g, "Un navegador ligero para Windows", 48, FontStyle.Regular, Color.FromArgb(255, 178, 178, 178), 760, Aparece(t, 1.2f));
    }

    static void Cifras(Graphics g, float t)
    {
        Negro(g);
        Color gris = Color.FromArgb(255, 160, 160, 160), nota = Color.FromArgb(255, 115, 115, 115);
        if (t < 48f)
        {
            int kb = (int)Math.Round(310 * Anim.Out(Anim.Seg(t, 45.1f, 46.1f)));
            Centrado(g, kb + " KB", 260, FontStyle.Bold, Color.White, 440, Aparece(t, 45.05f), Crece(t, 45.05f));
            Centrado(g, "es lo que pesa el programa de Halo", 46, FontStyle.Regular, gris, 660, Aparece(t, 45.7f));
        }
        else
        {
            Centrado(g, "Más de 2.000 veces más pequeño que Edge", 66, FontStyle.Bold, Color.White, 300, Aparece(t, 48.05f), Crece(t, 48.05f));
            float x = 420, w = 1100;
            using (var f = new Font(Tm.Display, 40, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fp = new Font(Tm.Display, 34, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                float a1 = Aparece(t, 48.4f), a2 = Aparece(t, 48.6f);
                D.Txt(g, "Halo", f, D.A(Color.White, a1), new RectangleF(160, 500, 240, 60));
                D.Txt(g, "1,1 MB", fp, D.A(gris, a1), new RectangleF(160, 550, 240, 50));
                D.Relleno(g, new RectangleF(x, 510, 16, 50), 8, D.A(Color.White, a1));
                D.Txt(g, "Edge", f, D.A(Color.White, a2), new RectangleF(160, 640, 240, 60));
                D.Txt(g, "2,3 GB", fp, D.A(gris, a2), new RectangleF(160, 690, 240, 50));
                float k = Anim.Out(Anim.Seg(t, 48.8f, 49.8f));
                if (k > 0) D.Relleno(g, new RectangleF(x, 650, Math.Max(50, w * k), 50), 25, Color.FromArgb(255, 90, 90, 90));
            }
            Centrado(g, "Medido en un PC con Windows 11. Halo usa el motor web que ya trae Windows.", 28, FontStyle.Regular, nota, 880, Aparece(t, 49.2f));
        }
    }

    static void Final(Graphics g, float t)
    {
        Negro(g);
        Logo(g, FW / 2f, 390, 200, Crece(t, 51.1f), Aparece(t, 51.1f));
        Centrado(g, "Halo", 130, FontStyle.Bold, Color.White, 590, Aparece(t, 51.5f), Crece(t, 51.5f));
        Centrado(g, "Navegador para Windows  ·  310 KB", 44, FontStyle.Regular, Color.FromArgb(255, 160, 160, 160), 720, Aparece(t, 51.9f));
        float fin = Anim.Seg(t, 54.3f, 55f);
        if (fin > 0) using (var b = new SolidBrush(Color.FromArgb((int)(255 * fin), Fondo))) g.FillRectangle(b, 0, 0, FW, FH);
    }

    // ── Un fotograma ──
    public static void Fotograma(Graphics g, float t)
    {
        Calidad(g);
        if (t < 3f) Entrada(g, t);
        else if (t < 13f)
        {
            Ventana(g, EscenaGemini(t));
            Explica(g, t, 3.4f, 12.8f, "Pregunta a Gemini", "Pulsa la estrella, escribe tu pregunta y la respuesta sale en la misma pantalla.");
        }
        else if (t < 21f)
        {
            Ventana(g, EscenaPestanas(t));
            Explica(g, t, 13.4f, 20.9f, "Tus pestañas", "Ábrelas con el + y pulsa una para ir a ella. Cada una lleva el logo de su web.");
        }
        else if (t < 36f)
        {
            float kCirc = Anim.Seg(t, 24.9f, 25.3f), kOsc = Anim.Seg(t, 31.7f, 32.2f);
            if (kCirc > 0 && kCirc < 1)
            {
                var a = EscenaTuerca(t, false, false); var b = EscenaTuerca(t, true, false);
                Fundido(g, gg => Ventana(gg, a), gg => Ventana(gg, b), kCirc);
            }
            else if (kOsc > 0 && kOsc < 1)
            {
                var a = EscenaTuerca(t, true, false); var b = EscenaTuerca(t, true, true);
                Fundido(g, gg => Ventana(gg, a), gg => Ventana(gg, b), kOsc);
            }
            else Ventana(g, EscenaTuerca(t, t >= 25.1f, t >= 31.95f));
            Explica(g, t, 21.1f, 24.8f, "Configuración", "La tuerca abre todos los ajustes en un desplegable, encima de la web.");
            Explica(g, t, 24.9f, 30.2f, "Pestañas en círculo", "Actívalo y cada pestaña es una porción. Pasa el ratón para ver su nombre.");
            Explica(g, t, 30.3f, 35.8f, "Modo oscuro", "Un clic y todo Halo pasa a oscuro, también las webs que lo admiten.");
        }
        else if (t < 45f)
        {
            Ventana(g, EscenaTraductor(t));
            Explica(g, t, 36.4f, 44.8f, "Traductor", "Clic derecho → «Traducir página al español». La página entera, al momento.");
        }
        else if (t < 51f) Cifras(g, t);
        else Final(g, t);

        // Fundido suave a negro en cada cambio de escena
        foreach (var c in Cortes)
        {
            float k = 1 - Math.Abs(t - c) / 0.3f;
            if (k > 0) using (var b = new SolidBrush(Color.FromArgb((int)(255 * k), Fondo))) g.FillRectangle(b, 0, 0, FW, FH);
        }
    }
}

// ───────────────────────── Codificador H.264 de Windows (Media Foundation) ─────────────────────────
[ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMFMediaType
{
    void A00(); void A01(); void A02(); void A03(); void A04(); void A05(); void A06(); void A07(); void A08(); void A09();
    void A10(); void A11(); void A12(); void A13(); void A14(); void A15(); void A16(); void A17();
    [PreserveSig] int SetUINT32([In] ref Guid k, int v);
    [PreserveSig] int SetUINT64([In] ref Guid k, long v);
    void A20();
    [PreserveSig] int SetGUID([In] ref Guid k, [In] ref Guid v);
}

[ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMFSample
{
    void A00(); void A01(); void A02(); void A03(); void A04(); void A05(); void A06(); void A07(); void A08(); void A09();
    void A10(); void A11(); void A12(); void A13(); void A14(); void A15(); void A16(); void A17(); void A18(); void A19();
    void A20(); void A21(); void A22(); void A23(); void A24(); void A25(); void A26(); void A27(); void A28(); void A29();
    void B0(); void B1(); void B2();
    [PreserveSig] int SetSampleTime(long t);
    void B4();
    [PreserveSig] int SetSampleDuration(long d);
    void B6(); void B7(); void B8();
    [PreserveSig] int AddBuffer(IMFMediaBuffer b);
}

[ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMFMediaBuffer
{
    [PreserveSig] int Lock(out IntPtr buf, out int max, out int cur);
    [PreserveSig] int Unlock();
    void C2();
    [PreserveSig] int SetCurrentLength(int n);
}

[ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMFSinkWriter
{
    [PreserveSig] int AddStream(IMFMediaType t, out int i);
    [PreserveSig] int SetInputMediaType(int i, IMFMediaType t, IntPtr enc);
    [PreserveSig] int BeginWriting();
    [PreserveSig] int WriteSample(int i, IMFSample s);
    void D4(); void D5(); void D6(); void D7();
    [PreserveSig] int Finalize_();
}

class Mp4 : IDisposable
{
    [DllImport("mfplat.dll")] static extern int MFStartup(int v, int f);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType t);
    [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int n, out IMFMediaBuffer b);
    [DllImport("mfplat.dll")] static extern int MFCreateSample(out IMFSample s);
    [DllImport("mfreadwrite.dll")] static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr bs, IntPtr attr, out IMFSinkWriter w);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Copiar(IntPtr d, IntPtr s, IntPtr n);

    static Guid MT_MAJOR = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), MT_SUB = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    static Guid VIDEO = new Guid("73646976-0000-0010-8000-00AA00389B71"), H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"), RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71");
    static Guid BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), INTERLACE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    static Guid SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    static Guid PAR = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    static Guid PROFILE = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");

    static Guid AUDIO = new Guid("73647561-0000-0010-8000-00AA00389B71"), AAC = new Guid("00001610-0000-0010-8000-00AA00389B71"), PCM = new Guid("00000001-0000-0010-8000-00AA00389B71");
    static Guid A_CANALES = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), A_TASA = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), A_BITS = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
    static Guid A_BYTES = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731"), A_BLOQUE = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");

    readonly IMFSinkWriter w; readonly int ancho, alto, fps, flujo; long n;
    readonly int flujoAudio = -1, tasaAudio; long muestras;

    static void Ok(int hr, string que) { if (hr < 0) throw new Exception(que + " falló: 0x" + hr.ToString("X8")); }

    public Mp4(string ruta, int ancho, int alto, int fps, int bitrate, int audio = 0)
    {
        this.ancho = ancho; this.alto = alto; this.fps = fps;
        Ok(MFStartup(0x20070, 0), "MFStartup");
        if (File.Exists(ruta)) File.Delete(ruta);
        Ok(MFCreateSinkWriterFromURL(ruta, IntPtr.Zero, IntPtr.Zero, out w), "SinkWriter");
        IMFMediaType sal; Ok(MFCreateMediaType(out sal), "tipo salida");
        Ok(sal.SetGUID(ref MT_MAJOR, ref VIDEO), "major"); Ok(sal.SetGUID(ref MT_SUB, ref H264), "h264");
        Ok(sal.SetUINT32(ref BITRATE, bitrate), "bitrate"); Ok(sal.SetUINT32(ref INTERLACE, 2), "interlace");
        Ok(sal.SetUINT32(ref PROFILE, 100), "perfil");
        Ok(sal.SetUINT64(ref SIZE, ((long)ancho << 32) | (uint)alto), "tamaño"); Ok(sal.SetUINT64(ref RATE, ((long)fps << 32) | 1), "fps");
        Ok(sal.SetUINT64(ref PAR, (1L << 32) | 1), "par");
        Ok(w.AddStream(sal, out flujo), "AddStream");
        IMFMediaType ent; Ok(MFCreateMediaType(out ent), "tipo entrada");
        Ok(ent.SetGUID(ref MT_MAJOR, ref VIDEO), "major"); Ok(ent.SetGUID(ref MT_SUB, ref RGB32), "rgb32");
        Ok(ent.SetUINT32(ref INTERLACE, 2), "interlace"); Ok(ent.SetUINT32(ref STRIDE, ancho * 4), "stride");
        Ok(ent.SetUINT64(ref SIZE, ((long)ancho << 32) | (uint)alto), "tamaño"); Ok(ent.SetUINT64(ref RATE, ((long)fps << 32) | 1), "fps");
        Ok(ent.SetUINT64(ref PAR, (1L << 32) | 1), "par");
        Ok(w.SetInputMediaType(flujo, ent, IntPtr.Zero), "SetInputMediaType");
        if (audio > 0)
        {
            tasaAudio = audio;
            IMFMediaType aSal; Ok(MFCreateMediaType(out aSal), "audio salida");
            Ok(aSal.SetGUID(ref MT_MAJOR, ref AUDIO), "a major"); Ok(aSal.SetGUID(ref MT_SUB, ref AAC), "aac");
            Ok(aSal.SetUINT32(ref A_BITS, 16), "a bits"); Ok(aSal.SetUINT32(ref A_TASA, audio), "a tasa");
            Ok(aSal.SetUINT32(ref A_CANALES, 1), "a canales"); Ok(aSal.SetUINT32(ref A_BYTES, 24000), "a bitrate");
            Ok(w.AddStream(aSal, out flujoAudio), "AddStream audio");
            IMFMediaType aEnt; Ok(MFCreateMediaType(out aEnt), "audio entrada");
            Ok(aEnt.SetGUID(ref MT_MAJOR, ref AUDIO), "a major"); Ok(aEnt.SetGUID(ref MT_SUB, ref PCM), "pcm");
            Ok(aEnt.SetUINT32(ref A_BITS, 16), "a bits"); Ok(aEnt.SetUINT32(ref A_TASA, audio), "a tasa");
            Ok(aEnt.SetUINT32(ref A_CANALES, 1), "a canales"); Ok(aEnt.SetUINT32(ref A_BLOQUE, 2), "a bloque");
            Ok(aEnt.SetUINT32(ref A_BYTES, audio * 2), "a bytes");
            Ok(w.SetInputMediaType(flujoAudio, aEnt, IntPtr.Zero), "SetInputMediaType audio");
        }
        Ok(w.BeginWriting(), "BeginWriting");
    }

    public void Escribir(Bitmap bmp)
    {
        int bytes = ancho * alto * 4;
        IMFMediaBuffer buf; Ok(MFCreateMemoryBuffer(bytes, out buf), "buffer");
        IntPtr p; int max, cur; Ok(buf.Lock(out p, out max, out cur), "lock");
        var d = bmp.LockBits(new Rectangle(0, 0, ancho, alto), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        for (int y = 0; y < alto; y++) Copiar(p + y * ancho * 4, d.Scan0 + y * d.Stride, (IntPtr)(ancho * 4));
        bmp.UnlockBits(d);
        buf.Unlock(); buf.SetCurrentLength(bytes);
        IMFSample s; Ok(MFCreateSample(out s), "sample");
        Ok(s.AddBuffer(buf), "AddBuffer");
        long dur = 10000000L / fps;
        Ok(s.SetSampleTime(n * 10000000L / fps), "tiempo"); Ok(s.SetSampleDuration(dur), "duración");
        Ok(w.WriteSample(flujo, s), "WriteSample");
        Marshal.ReleaseComObject(s); Marshal.ReleaseComObject(buf);
        n++;
    }

    public void EscribirAudio(short[] pcm, int ini, int cuantos)
    {
        int bytes = cuantos * 2;
        IMFMediaBuffer buf; Ok(MFCreateMemoryBuffer(bytes, out buf), "a buffer");
        IntPtr p; int max, cur; Ok(buf.Lock(out p, out max, out cur), "a lock");
        Marshal.Copy(pcm, ini, p, cuantos);
        buf.Unlock(); buf.SetCurrentLength(bytes);
        IMFSample s; Ok(MFCreateSample(out s), "a sample");
        Ok(s.AddBuffer(buf), "a AddBuffer");
        Ok(s.SetSampleTime(muestras * 10000000L / tasaAudio), "a tiempo"); Ok(s.SetSampleDuration((long)cuantos * 10000000L / tasaAudio), "a duración");
        Ok(w.WriteSample(flujoAudio, s), "a WriteSample");
        Marshal.ReleaseComObject(s); Marshal.ReleaseComObject(buf);
        muestras += cuantos;
    }

    public void Dispose() { Ok(w.Finalize_(), "Finalize"); Marshal.ReleaseComObject(w); MFShutdown(); }
}

// ───────────────────────── Programa ─────────────────────────
static class Programa
{
    [STAThread]
    static int Main(string[] args)
    {
        // Prioridad baja: que no le quite potencia a lo que el usuario esté haciendo
        System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        Tm.Cargar(Path.Combine(dir, "..", "recursos"));
        const int fps = 30;
        using (var bmp = new Bitmap(1920, 1080, PixelFormat.Format32bppRgb))
        {
            if (args.Length > 0 && args[0] == "--fotos")
            {
                Directory.CreateDirectory(args[1]);
                foreach (var a in args.Skip(2))
                {
                    float t = float.Parse(a, System.Globalization.CultureInfo.InvariantCulture);
                    using (var g = Graphics.FromImage(bmp)) Guion.Fotograma(g, t);
                    bmp.Save(Path.Combine(args[1], "t" + a.Replace('.', '_') + ".png"), ImageFormat.Png);
                }
                Console.WriteLine("Fotos guardadas en " + args[1]);
                return 0;
            }
            string salida = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(dir, "halo.mp4");
            int total = (int)(Guion.Total * fps);
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            using (var mp4 = new Mp4(salida, 1920, 1080, fps, 14000000))
                for (int i = 0; i < total; i++)
                {
                    using (var g = Graphics.FromImage(bmp)) Guion.Fotograma(g, i / (float)fps);
                    mp4.Escribir(bmp);
                    if (i % 150 == 0) Console.WriteLine("fotograma " + i + "/" + total + "  (" + reloj.Elapsed.TotalSeconds.ToString("0") + " s)");
                }
            Console.WriteLine("Hecho: " + salida + "  " + (new FileInfo(salida).Length / 1024) + " KB en " + reloj.Elapsed.TotalSeconds.ToString("0") + " s");
        }
        return 0;
    }
}
