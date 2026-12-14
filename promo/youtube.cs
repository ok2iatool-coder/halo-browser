// Animaciones para el vídeo de YouTube "Hice mi propio navegador con IA" (ver youtube\GUION.md).
// Cada clip es un MP4 aparte (1920×1080, 30 fps, sin audio) para montarlo entre las grabaciones.
// Se compila junto con video.cs (usa su codificador MP4, sus suavizados y sus letras). No abre ninguna ventana.
//   youtube.exe carpeta                       → todos los clips
//   youtube.exe carpeta --fotos clip t1 t2…   → solo esos instantes de un clip, como PNG (para revisarlos)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

static class Youtube
{
    const int FW = 1920, FH = 1080, Fps = 30;
    static readonly Color Azul = Color.FromArgb(255, 61, 139, 255), AzulClaro = Color.FromArgb(255, 138, 180, 248);
    static readonly Color Gris = Color.FromArgb(255, 170, 182, 204), GrisOscuro = Color.FromArgb(255, 110, 122, 146);
    static readonly Color Rojo = Color.FromArgb(255, 255, 92, 92), Verde = Color.FromArgb(255, 70, 214, 140);
    static readonly Color Tarjeta = Color.FromArgb(235, 20, 30, 56), BordeT = Color.FromArgb(255, 44, 62, 104);
    static Bitmap fondo, logo, grano;
    static string iconos;

    class Clip { public string Nombre; public float Dur; public Action<Graphics, float> Pintar; }

    static readonly List<Clip> Clips = new List<Clip> {
        new Clip { Nombre = "A1-intro", Dur = 5.5f, Pintar = Intro },
        new Clip { Nombre = "A2-pregunta", Dur = 4.5f, Pintar = Pregunta },
        new Clip { Nombre = "A3-como-funciona", Dur = 11f, Pintar = ComoFunciona },
        new Clip { Nombre = "A4-cap1", Dur = 3f, Pintar = (g, t) => Capitulo(g, t, 1, "Primera impresión") },
        new Clip { Nombre = "A5-cap2", Dur = 3f, Pintar = (g, t) => Capitulo(g, t, 2, "Las pestañas en círculo") },
        new Clip { Nombre = "A6-cap3", Dur = 3f, Pintar = (g, t) => Capitulo(g, t, 3, "Gemini y sin anuncios") },
        new Clip { Nombre = "A7-cap4", Dur = 3f, Pintar = (g, t) => Capitulo(g, t, 4, "¿Cuánto gasta?") },
        new Clip { Nombre = "A8-cifras", Dur = 10f, Pintar = Cifras },
        new Clip { Nombre = "A9-cap5", Dur = 3f, Pintar = (g, t) => Capitulo(g, t, 5, "Lo que salió mal") },
        new Clip { Nombre = "A10-fallos", Dur = 10f, Pintar = Fallos },
        new Clip { Nombre = "A11-final", Dur = 9f, Pintar = Final },
    };

    // ── Piezas comunes ──
    static void Fondo(Graphics g, float t)
    {
        if (fondo == null)
        {
            fondo = new Bitmap(FW, FH, PixelFormat.Format32bppPArgb);
            using (var gb = Graphics.FromImage(fondo))
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, FW, FH), Color.FromArgb(255, 6, 9, 20), Color.FromArgb(255, 12, 24, 52), 90f))
                gb.FillRectangle(b, 0, 0, FW, FH);
        }
        g.DrawImageUnscaled(fondo, 0, 0);
        // Dos brillos azules que se mueven muy despacio
        Mancha(g, 300 + 120 * (float)Math.Sin(t * 0.35), 900 + 60 * (float)Math.Cos(t * 0.3), 1100, Color.FromArgb(70, 40, 100, 255));
        Mancha(g, 1650 + 90 * (float)Math.Cos(t * 0.28), 160 + 70 * (float)Math.Sin(t * 0.33), 900, Color.FromArgb(55, 90, 150, 255));
        // Grano muy fino: evita los "escalones" de los degradados al comprimir el vídeo
        if (grano == null)
        {
            grano = new Bitmap(FW, FH, PixelFormat.Format32bppArgb);
            var rnd = new Random(7);
            var d = grano.LockBits(new Rectangle(0, 0, FW, FH), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var px = new int[FW * FH];
            for (int i = 0; i < px.Length; i++) { int v = rnd.Next(2) * 255; px[i] = (rnd.Next(4) << 24) | (v << 16) | (v << 8) | v; }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, d.Scan0, px.Length);
            grano.UnlockBits(d);
        }
        g.DrawImageUnscaled(grano, 0, 0);
    }

    static void Mancha(Graphics g, float cx, float cy, float d, Color c)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(cx - d / 2, cy - d / 2, d, d);
            using (var b = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } }) g.FillPath(b, p);
        }
    }

    static Font F(float px, FontStyle s = FontStyle.Regular) { return new Font(Tm.Display, px, s, GraphicsUnit.Pixel); }
    static Font Ico(float px) { return new Font(iconos, px, FontStyle.Regular, GraphicsUnit.Pixel); }

    // Texto centrado en (cx, cy) que aparece subiendo un poco
    static void Texto(Graphics g, string s, float px, FontStyle estilo, Color c, float cx, float cy, float a, float esc = 1)
    {
        if (a <= 0 || string.IsNullOrEmpty(s)) return;
        using (var f = F(px, estilo))
        {
            var est = g.Save();
            g.TranslateTransform(cx, cy + 22 * (1 - a)); g.ScaleTransform(esc, esc);
            D.Txt(g, s, f, D.A(c, a), new RectangleF(-FW, -px, FW * 2, px * 2), StringAlignment.Center);
            g.Restore(est);
        }
    }

    static void Logo(Graphics g, float cx, float cy, float tam, float a, float esc = 1)
    {
        if (a <= 0 || esc <= 0) return;
        float l = tam * esc;
        using (var ia = new ImageAttributes())
        {
            ia.SetColorMatrix(new ColorMatrix { Matrix33 = Anim.Cl(a) });
            g.DrawImage(logo, new Rectangle((int)(cx - l / 2), (int)(cy - l / 2), (int)l, (int)l), 0, 0, logo.Width, logo.Height, GraphicsUnit.Pixel, ia);
        }
    }

    static float Ap(float t, float a, float dur = 0.5f) { return Anim.Out(Anim.Seg(t, a, a + dur)); }
    static float Sale(float t, float total) { return 1 - Anim.Seg(t, total - 0.35f, total); } // todo se desvanece al final

    static void Pastilla(Graphics g, RectangleF r, Color fondoP, Color letra, string texto, float px, float a, string glifo = null)
    {
        if (a <= 0) return;
        D.Relleno(g, r, r.Height / 2, D.A(fondoP, a));
        using (var f = F(px, FontStyle.Bold))
        {
            float ancho = D.Medir(g, texto, f).Width + (glifo != null ? px * 1.5f : 0);
            float x = r.X + (r.Width - ancho) / 2;
            if (glifo != null)
            {
                using (var fi = Ico(px * 1.05f)) D.Glifo(g, glifo, fi, new RectangleF(x, r.Y, px * 1.1f, r.Height), D.A(letra, a));
                x += px * 1.5f;
            }
            D.Txt(g, texto, f, D.A(letra, a), new RectangleF(x, r.Y, ancho + 4, r.Height));
        }
    }

    // ── A1 · Intro ──
    static void Intro(Graphics g, float t)
    {
        Fondo(g, t);
        float s = Sale(t, 5.5f);
        // Anillo de luz que se expande detrás del logo
        float k = Anim.Seg(t, 0.15f, 1.4f);
        if (k > 0 && k < 1)
            using (var p = new Pen(D.A(AzulClaro, (1 - k) * 0.7f), 6 * (1 - k) + 1)) { float d = 200 + 520 * Anim.Out(k); g.DrawEllipse(p, FW / 2f - d / 2, 330 - d / 2, d, d); }
        Logo(g, FW / 2f, 330, 230, Ap(t, 0.1f, 0.4f) * s, 0.5f + 0.5f * Anim.Back(Anim.Seg(t, 0.1f, 0.7f)));
        Texto(g, "Hice mi propio", 92, FontStyle.Bold, Color.White, FW / 2f, 560, Ap(t, 0.7f) * s);
        Texto(g, "navegador con IA", 132, FontStyle.Bold, AzulClaro, FW / 2f, 680, Ap(t, 1.05f) * s, 0.94f + 0.06f * Ap(t, 1.05f));
        Texto(g, "…y me sorprendió", 62, FontStyle.Italic, Gris, FW / 2f, 820, Ap(t, 2.4f, 0.7f) * s);
    }

    // ── A2 · La pregunta ──
    static void Pregunta(Graphics g, float t)
    {
        Fondo(g, t);
        float s = Sale(t, 4.5f);
        Texto(g, "¿Se puede hacer un navegador", 96, FontStyle.Bold, Color.White, FW / 2f, 450, Ap(t, 0.15f) * s);
        Texto(g, "sin ser programador?", 120, FontStyle.Bold, AzulClaro, FW / 2f, 600, Ap(t, 0.55f) * s);
        // Subrayado que se dibuja debajo de la segunda línea
        float k = Anim.InOut(Anim.Seg(t, 1.2f, 2f));
        if (k > 0) D.Relleno(g, new RectangleF(FW / 2f - 520, 690, 1040 * k, 12), 6, D.A(Azul, s));
    }

    // ── A3 · Cómo está hecho ──
    static void Caja(Graphics g, RectangleF r, float a, string glifo, string titulo, string texto, Color tinta, bool conLogo = false)
    {
        if (a <= 0) return;
        var est = g.Save();
        g.TranslateTransform(0, 26 * (1 - a));
        D.Sombra2(g, r, 28, (int)(40 * a));
        D.Relleno(g, r, 28, D.A(Tarjeta, a), D.A(BordeT, a));
        var ri = new RectangleF(r.X + (r.Width - 110) / 2, r.Y + 34, 110, 110);
        D.Relleno(g, ri, 55, D.A(Color.FromArgb(50, tinta), a));
        if (conLogo) Logo(g, ri.X + 55, ri.Y + 55, 84, a);
        else using (var fi = Ico(52)) D.Glifo(g, glifo, fi, ri, D.A(tinta, a));
        using (var f1 = F(46, FontStyle.Bold)) D.Txt(g, titulo, f1, D.A(Color.White, a), new RectangleF(r.X, r.Y + 166, r.Width, 56), StringAlignment.Center);
        using (var f2 = F(30)) D.Txt(g, texto, f2, D.A(Gris, a), new RectangleF(r.X + 20, r.Y + 224, r.Width - 40, 44), StringAlignment.Center);
        g.Restore(est);
    }

    static void Flecha(Graphics g, float x1, float x2, float y, float k, float a)
    {
        if (k <= 0 || a <= 0) return;
        float x = Anim.L(x1, x2, Anim.InOut(k));
        using (var p = new Pen(D.A(AzulClaro, a), 7) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, x1, y, x, y);
        if (k > 0.85f)
            using (var b = new SolidBrush(D.A(AzulClaro, a * Anim.Seg(k, 0.85f, 1))))
                g.FillPolygon(b, new[] { new PointF(x + 4, y), new PointF(x - 22, y - 18), new PointF(x - 22, y + 18) });
    }

    static void ComoFunciona(Graphics g, float t)
    {
        Fondo(g, t);
        float s = Sale(t, 11f);
        Texto(g, "Cómo está hecho", 78, FontStyle.Bold, Color.White, FW / 2f, 120, Ap(t, 0.1f) * s);
        // Primera parte: Yo → Claude → Hydrogen
        float parte1 = s * (1 - Anim.Seg(t, 5.2f, 5.7f));
        float w = 420, h = 300, y = 260, gap = 150, x0 = (FW - (w * 3 + gap * 2)) / 2;
        Caja(g, new RectangleF(x0, y, w, h), Ap(t, 0.4f) * parte1, "", "Yo", "le pido lo que quiero", AzulClaro);
        Flecha(g, x0 + w + 20, x0 + w + gap - 20, y + h / 2, Anim.Seg(t, 1.1f, 1.7f), parte1);
        Caja(g, new RectangleF(x0 + w + gap, y, w, h), Ap(t, 1.6f) * parte1, "", "Claude", "escribe el código", AzulClaro);
        Flecha(g, x0 + w * 2 + gap + 20, x0 + w * 2 + gap * 2 - 20, y + h / 2, Anim.Seg(t, 2.4f, 3f), parte1);
        Caja(g, new RectangleF(x0 + (w + gap) * 2, y, w, h), Ap(t, 2.9f) * parte1, null, "Hydrogen", "el navegador", AzulClaro, true);
        Texto(g, "Yo pruebo, le digo qué falla… y vuelta a empezar", 40, FontStyle.Regular, Gris, FW / 2f, 680, Ap(t, 3.6f) * parte1);

        // Segunda parte: qué es mío y qué es el motor de Windows (capas)
        float a2 = Ap(t, 5.6f, 0.6f) * s;
        if (a2 <= 0) return;
        var exterior = new RectangleF(360, 250 + 26 * (1 - a2), 1200, 560);
        D.Sombra2(g, exterior, 40, (int)(40 * a2));
        D.Relleno(g, exterior, 40, D.A(Color.FromArgb(255, 22, 52, 112), a2), D.A(Azul, a2));
        using (var f = F(50, FontStyle.Bold)) D.Txt(g, "Hecho con Claude", f, D.A(Color.White, a2), new RectangleF(exterior.X, exterior.Y + 36, exterior.Width, 60), StringAlignment.Center);
        using (var f = F(32)) D.Txt(g, "pestañas · barra · inicio · ajustes · bloqueador · tutorial…", f, D.A(Color.FromArgb(255, 200, 216, 245), a2),
            new RectangleF(exterior.X, exterior.Y + 100, exterior.Width, 44), StringAlignment.Center);
        float a3 = Ap(t, 6.6f, 0.6f) * s;
        if (a3 <= 0) return;
        var nucleo = new RectangleF(560, exterior.Y + 190 + 20 * (1 - a3), 800, 300);
        D.Relleno(g, nucleo, 30, D.A(Color.FromArgb(255, 14, 20, 36), a3), D.A(Color.FromArgb(255, 70, 80, 100), a3));
        using (var fi = Ico(56)) D.Glifo(g, "", fi, new RectangleF(nucleo.X, nucleo.Y + 34, nucleo.Width, 70), D.A(Gris, a3));
        using (var f = F(46, FontStyle.Bold)) D.Txt(g, "Motor web: WebView2", f, D.A(Color.White, a3), new RectangleF(nucleo.X, nucleo.Y + 116, nucleo.Width, 56), StringAlignment.Center);
        using (var f = F(30)) D.Txt(g, "el de Edge, que ya viene en Windows", f, D.A(Gris, a3), new RectangleF(nucleo.X, nucleo.Y + 176, nucleo.Width, 44), StringAlignment.Center);
        Texto(g, "Por eso pesa tan poco: no trae otro motor dentro", 40, FontStyle.Regular, Gris, FW / 2f, 920, Ap(t, 7.8f) * s);
    }

    // ── Capítulos ──
    static void Capitulo(Graphics g, float t, int n, string titulo)
    {
        Fondo(g, t);
        float s = Sale(t, 3f);
        Texto(g, n.ToString("00"), 150, FontStyle.Bold, Color.FromArgb(255, 60, 90, 150), FW / 2f, 400, Ap(t, 0.05f) * s);
        Texto(g, titulo, 104, FontStyle.Bold, Color.White, FW / 2f, 560, Ap(t, 0.3f) * s);
        float k = Anim.InOut(Anim.Seg(t, 0.5f, 1.2f));
        if (k > 0) D.Relleno(g, new RectangleF(FW / 2f - 220 * k, 660, 440 * k, 8), 4, D.A(Azul, s));
    }

    // ── A8 · Cifras ──
    static void Cifra(Graphics g, RectangleF r, float t, float a0, float valor, int dec, string unidad, string titulo, string texto, float s)
    {
        float a = Ap(t, a0, 0.6f) * s;
        if (a <= 0) return;
        var est = g.Save();
        g.TranslateTransform(0, 30 * (1 - a));
        D.Sombra2(g, r, 32, (int)(40 * a));
        D.Relleno(g, r, 32, D.A(Tarjeta, a), D.A(BordeT, a));
        float v = valor * Anim.Out(Anim.Seg(t, a0 + 0.1f, a0 + 1.4f));
        string num = v.ToString(dec == 0 ? "0" : "0.0", new System.Globalization.CultureInfo("es-ES"));
        using (var f = F(150, FontStyle.Bold))
        using (var fu = F(60, FontStyle.Bold))
        {
            float wn = D.Medir(g, num, f).Width, wu = D.Medir(g, unidad, fu).Width;
            float x = r.X + (r.Width - wn - wu - 12) / 2;
            D.Txt(g, num, f, D.A(Color.White, a), new RectangleF(x, r.Y + 30, wn + 40, 240), StringAlignment.Near, StringAlignment.Center, false);
            D.Txt(g, unidad, fu, D.A(AzulClaro, a), new RectangleF(x + wn + 12, r.Y + 110, wu + 40, 120), StringAlignment.Near, StringAlignment.Center, false);
        }
        using (var f = F(40, FontStyle.Bold)) D.Txt(g, titulo, f, D.A(Color.White, a), new RectangleF(r.X, r.Y + 260, r.Width, 54), StringAlignment.Center);
        using (var f = F(30)) D.Txt(g, texto, f, D.A(Gris, a), new RectangleF(r.X + 20, r.Y + 314, r.Width - 40, 44), StringAlignment.Center);
        g.Restore(est);
    }

    static void Cifras(Graphics g, float t)
    {
        Fondo(g, t);
        float s = Sale(t, 10f);
        Texto(g, "¿Cuánto gasta Hydrogen?", 78, FontStyle.Bold, Color.White, FW / 2f, 150, Ap(t, 0.1f) * s);
        float w = 500, h = 400, gap = 60, x0 = (FW - (w * 3 + gap * 2)) / 2, y = 300;
        Cifra(g, new RectangleF(x0, y, w, h), t, 0.6f, 1.2f, 1, "MB", "El instalador", "se descarga en un segundo", s);
        Cifra(g, new RectangleF(x0 + w + gap, y, w, h), t, 2.2f, 0.1f, 1, "%", "de procesador", "en segundo plano", s);
        Cifra(g, new RectangleF(x0 + (w + gap) * 2, y, w, h), t, 3.8f, 18, 0, "MB", "de memoria", "en segundo plano", s);
        Texto(g, "Medido en mi PC con Windows 11. Las webs abiertas gastan aparte, como en cualquier navegador.", 28, FontStyle.Regular, GrisOscuro, FW / 2f, 820, Ap(t, 5.4f) * s);
    }

    // ── A10 · Lo que salió mal ──
    static void Fallos(Graphics g, float t)
    {
        Fondo(g, t);
        float s = Sale(t, 10f);
        Texto(g, "Lo que salió mal", 78, FontStyle.Bold, Color.White, FW / 2f, 140, Ap(t, 0.1f) * s);
        string[] fallos = { "La barra de tareas tapaba la web", "El captcha de Instagram no salía", "Las extensiones no se descargaban", "X se comía el procesador" };
        float w = 830, h = 170, gx = 40, gy = 50, x0 = (FW - (w * 2 + gx)) / 2, y0 = 290;
        for (int i = 0; i < 4; i++)
        {
            var r = new RectangleF(x0 + (i % 2) * (w + gx), y0 + (i / 2) * (h + gy), w, h);
            float a = Ap(t, 0.5f + i * 0.45f, 0.5f) * s;
            if (a <= 0) continue;
            float arreglo = Anim.Out(Anim.Seg(t, 5f + i * 0.55f, 5.45f + i * 0.55f)); // de fallo a arreglado
            var est = g.Save();
            g.TranslateTransform(0, 26 * (1 - a));
            D.Sombra2(g, r, 28, (int)(40 * a));
            Color borde = Color.FromArgb(255, (int)Anim.L(Rojo.R, Verde.R, arreglo), (int)Anim.L(Rojo.G, Verde.G, arreglo), (int)Anim.L(Rojo.B, Verde.B, arreglo));
            D.Relleno(g, r, 28, D.A(Tarjeta, a), D.A(Color.FromArgb(150, borde), a));
            var rc = new RectangleF(r.X + 34, r.Y + (h - 84) / 2, 84, 84);
            float pulso = arreglo > 0 && arreglo < 1 ? 1 + 0.18f * (float)Math.Sin(arreglo * Math.PI) : 1;
            var rcp = new RectangleF(rc.X - rc.Width * (pulso - 1) / 2, rc.Y - rc.Height * (pulso - 1) / 2, rc.Width * pulso, rc.Height * pulso);
            D.Relleno(g, rcp, rcp.Width / 2, D.A(Color.FromArgb(55, borde), a));
            using (var fi = Ico(40)) D.Glifo(g, arreglo < 0.5f ? "" : "", fi, rcp, D.A(borde, a));
            using (var f = F(38, FontStyle.Bold)) D.Txt(g, fallos[i], f, D.A(Color.White, a), new RectangleF(rc.Right + 30, r.Y, r.Width - rc.Width - 90, h), StringAlignment.Near, StringAlignment.Center, false);
            g.Restore(est);
        }
        Texto(g, "Cada fallo: una captura, buscar la causa y arreglarlo", 40, FontStyle.Regular, Gris, FW / 2f, 800, Ap(t, 7.6f) * s);
    }

    // ── A11 · Final ──
    static void Final(Graphics g, float t)
    {
        Fondo(g, t);
        Logo(g, FW / 2f, 250, 210, Ap(t, 0.1f), 0.6f + 0.4f * Anim.Back(Anim.Seg(t, 0.1f, 0.7f)));
        Texto(g, "Hydrogen", 130, FontStyle.Bold, Color.White, FW / 2f, 440, Ap(t, 0.5f));
        Texto(g, "Gratis para Windows · enlace en la descripción", 44, FontStyle.Regular, Gris, FW / 2f, 568, Ap(t, 0.9f));
        float a = Ap(t, 1.5f);
        Pastilla(g, new RectangleF(FW / 2f - 400, 640 + 20 * (1 - a), 370, 96), Color.FromArgb(255, 245, 245, 244), Color.FromArgb(255, 11, 11, 12), "Descargar", 38, a, "");
        float b = Ap(t, 1.8f);
        Pastilla(g, new RectangleF(FW / 2f + 30, 640 + 20 * (1 - b), 370, 96), Color.FromArgb(255, 88, 101, 242), Color.White, "Discord", 38, b, "");
        // Botón de suscribirse con un "clic"
        float c = Ap(t, 3.2f), clic = Anim.Seg(t, 5.2f, 5.5f);
        bool suscrito = t >= 5.35f;
        float esc = clic > 0 && clic < 1 ? 1 - 0.08f * (float)Math.Sin(clic * Math.PI) : 1;
        var rs = new RectangleF(FW / 2f - 230 * esc, 820 + 20 * (1 - c), 460 * esc, 100 * esc);
        Pastilla(g, rs, suscrito ? Color.FromArgb(255, 60, 66, 82) : Color.FromArgb(255, 255, 0, 51), Color.White, suscrito ? "Suscrito" : "Suscríbete", 40, c, suscrito ? "" : "");
        // Puntero que va al botón
        float pk = Anim.InOut(Anim.Seg(t, 4.2f, 5.2f));
        if (pk > 0 && t < 7.4f)
        {
            float px = Anim.L(FW / 2f + 520, FW / 2f + 120, pk), py = Anim.L(1010, 880, pk);
            var q = new[] { new PointF(px, py), new PointF(px, py + 46), new PointF(px + 12, py + 35), new PointF(px + 21, py + 55), new PointF(px + 29, py + 51), new PointF(px + 20, py + 32), new PointF(px + 35, py + 32) };
            using (var br = new SolidBrush(Color.White)) g.FillPolygon(br, q);
            using (var pen = new Pen(Color.Black, 2f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, q);
        }
        float fin = Anim.Seg(t, 8.3f, 9f);
        if (fin > 0) using (var br = new SolidBrush(Color.FromArgb((int)(255 * fin), 0, 0, 0))) g.FillRectangle(br, 0, 0, FW, FH);
    }

    // ── Vídeo completo: animaciones y huecos para tus clips, en el orden del guion ──
    class Hueco { public string Id, Titulo, Que, Voz; public float Dur; }
    static Hueco H(string id, string titulo, float dur, string que, string voz) { return new Hueco { Id = id, Titulo = titulo, Dur = dur, Que = que, Voz = voz }; }

    // Cada elemento es el nombre de un clip (A…) o un hueco (G…)
    static readonly object[] Montaje = {
        H("G1", "El círculo de pestañas", 10, "Círculo con 5 webs abiertas. Pasa el ratón despacio por las porciones, sin pulsar.",
          "«Esto es un navegador. Las pestañas son porciones de un círculo, pesa 1 MB… y lo he hecho yo. Bueno, yo y una IA.»"),
        "A1-intro", "A2-pregunta",
        H("G2", "Claude Code (o tu cara)", 15, "Claude Code abierto: escribe un mensaje y deja que empiece a responder.",
          "«Le fui pidiendo cosas a Claude en español, como a un compañero. Yo probaba, le decía qué fallaba, y vuelta a empezar.»"),
        "A3-como-funciona", "A4-cap1",
        H("G3", "Instalar Hydrogen", 15, "Abre HydrogenSetup.exe y deja que se instale y se abra (con el aviso de SmartScreen si sale).",
          "«Se instala en un segundo, sin pedir permisos de administrador.»"),
        H("G4", "El tutorial de bienvenida", 40, "Haz todos los pasos: Oscuro → En círculo → Google → Ahora no → Empezar a navegar. Acaba en el globo de Cuentas.",
          "«La primera vez te sale un tutorial muy rápido… y al final te señala dónde añadir tu cuenta.»"),
        "A5-cap2",
        H("G5", "El círculo y el imán", 40, "Sin imán: pasa por las porciones y abre 2 o 3 pestañas. Activa el imán en la tuerca y repite.",
          "«Pasas el ratón, se ilumina la porción y la eliges. Y con el imán, el ratón se clava en la pestaña: no fallas nunca.»"),
        "A6-cap3",
        H("G6", "Una pregunta a Gemini", 20, "En la página principal escribe «¿qué ceno hoy en 10 minutos?», Enter, y espera la respuesta.",
          "«Si escribes una pregunta, en vez de buscar te responde Gemini directamente, como en Chrome.»"),
        H("G7", "Sin anuncios", 30, "Abre un vídeo de YouTube que suela tener anuncios y deja que empiece. Luego baja por el inicio de X.",
          "«Trae bloqueador de anuncios de serie, también en YouTube y en los posts patrocinados de X e Instagram.»"),
        "A7-cap4", "A8-cifras",
        H("G8", "Administrador de tareas", 15, "Deja Hydrogen 15 s en segundo plano y señala su fila en el Administrador de tareas (CPU y memoria).",
          "«Cuando te vas a otro programa, Hydrogen se echa a dormir y suelta la memoria.»"),
        "A9-cap5", "A10-fallos",
        H("Tú", "Conclusión a cámara", 30, "Habla a cámara (o pon G1 de fondo).",
          "«¿Merece la pena? Para aprender, muchísimo. Es mío, es ligero y hace justo lo que yo quería.»"),
        "A11-final",
    };

    // ── Narración: lo que dice la voz en cada parte (una frase por elemento del array) ──
    static readonly Dictionary<string, string[]> Narracion = new Dictionary<string, string[]> {
        { "G1", new[] { "Esto es un navegador. Las pestañas no van en fila: van en un círculo.", "Pesa un mega. Y lo he hecho yo… bueno, yo y una inteligencia artificial." } },
        { "A1-intro", new[] { "Hice mi propio navegador con Claude. Y me sorprendió." } },
        { "A2-pregunta", new[] { "La pregunta era sencilla: ¿se puede hacer sin ser programador?" } },
        { "G2", new[] { "No escribí el código a mano. Le fui pidiendo cosas a Claude en español, como a un compañero.", "Yo lo probaba, le decía qué fallaba, y vuelta a empezar." } },
        { "A3-como-funciona", new[] { "Funciona así: yo pido, Claude programa, y sale Hydrogen.", "Para ser sinceros: el motor que dibuja las webs es WebView2, el mismo de Edge. Todo lo de alrededor lo hicimos nosotros." } },
        { "A4-cap1", new[] { "Capítulo uno: la primera impresión." } },
        { "G3", new[] { "El instalador pesa poco más de un mega.", "Se instala en un segundo, y sin pedir permisos de administrador." } },
        { "G4", new[] { "La primera vez que lo abres, te recibe un tutorial muy corto.", "Eliges el tema claro u oscuro, las pestañas en fila o en círculo, y tu buscador.", "Puedes activar el bloqueador de anuncios y ponerle un PIN, o dejarlo para luego.", "Y al terminar, en vez de abrirte mil ventanas, solo te señala dónde añadir tu cuenta. Sin agobios." } },
        { "A5-cap2", new[] { "Capítulo dos: las pestañas en círculo." } },
        { "G5", new[] { "Esta es la parte más rara, y la que más me gusta.", "Pasas el ratón por el círculo, se ilumina la porción, y entras en esa pestaña.", "Al principio cuesta acertar. Por eso tiene un imán.", "Con el imán activado, el ratón se queda pegado a la pestaña más cercana, y ya no fallas nunca." } },
        { "A6-cap3", new[] { "Capítulo tres: Gemini, y adiós a los anuncios." } },
        { "G6", new[] { "Si en la página de inicio escribes una pregunta, en vez de buscarla te responde Gemini directamente.", "Sin abrir otra web." } },
        { "G7", new[] { "Y trae bloqueador de anuncios de serie.", "Funciona en casi todas las webs, también en los vídeos de YouTube.", "Y en X e Instagram esconde las publicaciones patrocinadas." } },
        { "A7-cap4", new[] { "Capítulo cuatro: ¿cuánto gasta?" } },
        { "A8-cifras", new[] { "El instalador ocupa uno coma dos megas.", "Y en segundo plano usa una décima de procesador y unos dieciocho megas de memoria." } },
        { "G8", new[] { "Cuando te vas a otro programa, Hydrogen se echa a dormir.", "Congela las pestañas que no usas y suelta la memoria." } },
        { "A9-cap5", new[] { "Capítulo cinco: lo que salió mal." } },
        { "A10-fallos", new[] { "No todo salió a la primera.", "La barra de tareas tapaba la web, el captcha de Instagram no salía, las extensiones no se descargaban, y X se comía el procesador.", "Cada fallo era igual: una captura, buscar la causa, y arreglarlo." } },
        { "Tú", new[] { "¿Merece la pena? Si buscas el navegador más rápido del mundo, quédate con Chrome.", "Pero para aprender, muchísimo. Es mío, es ligero, y hace justo lo que yo quería.", "Y lo mejor: no hace falta saber programar para empezar." } },
        { "A11-final", new[] { "Hydrogen es gratis para Windows. Tienes el enlace en la descripción, y el Discord para contarme qué le falta.", "Nos vemos en el próximo." } },
    };

    // Cómo debe pronunciarlo la voz de Windows (el subtítulo mantiene la escritura normal)
    static string Pronunciar(string t)
    {
        return t.Replace("Claude", "Clod").Replace("WebView2", "Web Viú dos").Replace("Gemini", "Yémini").Replace("Hydrogen", "Jáidroyen")
                .Replace("Edge", "Ech").Replace("Chrome", "Crom").Replace("YouTube", "Yutub").Replace("Discord", "Díscord").Replace(" X ", " equis ").Replace("X se", "Equis se").Replace("…", ",");
    }

    static string Clave(object e) { return e is Hueco ? ((Hueco)e).Id : (string)e; }
    static float DurBase(object e) { return e is Hueco ? ((Hueco)e).Dur : Clips.First(c => c.Nombre == (string)e).Dur; }

    class Frase { public string Texto; public double Ini, Fin; public short[] Pcm; }

    // Lee un WAV PCM de 16 bits y lo pasa a 48 kHz mono
    static short[] LeerWav(string ruta)
    {
        var b = File.ReadAllBytes(ruta);
        int canales = 1, tasa = 16000, pos = 12; byte[] datos = null; int ini = 0, largo = 0;
        while (pos + 8 <= b.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(b, pos, 4); int n = BitConverter.ToInt32(b, pos + 4);
            if (id == "fmt ") { canales = BitConverter.ToInt16(b, pos + 10); tasa = BitConverter.ToInt32(b, pos + 12); }
            if (id == "data") { datos = b; ini = pos + 8; largo = Math.Min(n, b.Length - ini); break; }
            pos += 8 + n + (n & 1);
        }
        int muestras = largo / 2 / canales;
        var orig = new float[muestras];
        for (int i = 0; i < muestras; i++) { float v = 0; for (int c = 0; c < canales; c++) v += BitConverter.ToInt16(datos, ini + (i * canales + c) * 2); orig[i] = v / canales; }
        int m = (int)((long)muestras * 48000 / tasa);
        var r = new short[m];
        for (int i = 0; i < m; i++)
        {
            double x = (double)i * tasa / 48000; int k = (int)x; double f = x - k;
            double v = k + 1 < muestras ? orig[k] * (1 - f) + orig[k + 1] * f : orig[Math.Min(k, muestras - 1)];
            r[i] = (short)Math.Max(-32768, Math.Min(32767, v));
        }
        // Quita el silencio del principio y del final
        int a = 0, z = r.Length - 1;
        while (a < z && Math.Abs((int)r[a]) < 300) a++;
        while (z > a && Math.Abs((int)r[z]) < 300) z--;
        a = Math.Max(0, a - 1200); z = Math.Min(r.Length - 1, z + 2400);
        var rec = new short[z - a + 1]; Array.Copy(r, a, rec, 0, rec.Length);
        return rec;
    }

    static string Srt(double s) { var ts = TimeSpan.FromSeconds(s); return string.Format("{0:00}:{1:00}:{2:00},{3:000}", (int)ts.TotalHours, ts.Minutes, ts.Seconds, ts.Milliseconds); }

    static Bitmap baseHueco;

    // Fondo oscuro con un marco discontinuo y lo que va ahí; solo cambia la cuenta atrás de abajo
    static void PintarHueco(Graphics g, Hueco h, float t, float dur, string frase)
    {
        if (baseHueco == null) baseHueco = new Bitmap(FW, FH, PixelFormat.Format32bppPArgb);
        if (!h.Equals(baseHueco.Tag))
        {
            baseHueco.Tag = h;
            using (var gb = Graphics.FromImage(baseHueco))
            {
                Guion.Calidad(gb);
                gb.Clear(Color.FromArgb(255, 12, 13, 17));
                var marco = new RectangleF(90, 80, FW - 180, FH - 160);
                using (var path = D.Redondo(marco, 36, false))
                using (var p = new Pen(Color.FromArgb(255, 58, 64, 80), 4) { DashPattern = new[] { 4f, 3f } }) gb.DrawPath(p, path);
                // Etiqueta con el número de toma
                var et = new RectangleF(FW / 2f - 120, 190, 240, 64);
                D.Relleno(gb, et, 32, Color.FromArgb(255, 30, 52, 100));
                using (var f = F(34, FontStyle.Bold)) D.Txt(gb, h.Id == "Tú" ? "TÚ" : "TOMA " + h.Id, f, AzulClaro, et, StringAlignment.Center);
                using (var fi = Ico(84)) D.Glifo(gb, "\uE714", fi, new RectangleF(0, 290, FW, 110), Color.FromArgb(255, 90, 100, 122));
                using (var f = F(96, FontStyle.Bold)) D.Txt(gb, "Pon aquí tu clip", f, Color.White, new RectangleF(0, 410, FW, 120), StringAlignment.Center);
                using (var f = F(48, FontStyle.Bold)) D.Txt(gb, h.Titulo, f, AzulClaro, new RectangleF(0, 530, FW, 70), StringAlignment.Center);
                using (var f = F(32)) D.Txt(gb, h.Que, f, Gris, new RectangleF(260, 610, FW - 520, 100), StringAlignment.Center, StringAlignment.Near, false);
                // Lo que dices en esta parte
                var rv = new RectangleF(260, 740, FW - 520, 150);
                D.Relleno(gb, rv, 24, Color.FromArgb(255, 22, 25, 33), Color.FromArgb(255, 44, 50, 64));
                using (var f = F(26, FontStyle.Bold)) D.Txt(gb, "LA VOZ DICE", f, GrisOscuro, new RectangleF(rv.X + 32, rv.Y + 20, 400, 36));
            }
        }
        g.DrawImageUnscaled(baseHueco, 0, 0);
        if (!string.IsNullOrEmpty(frase))
            using (var f = F(32, FontStyle.Italic)) D.Txt(g, "«" + frase + "»", f, Color.FromArgb(255, 220, 226, 236), new RectangleF(292, 798, FW - 584, 84), StringAlignment.Near, StringAlignment.Near, false);
        // Cuenta atrás de lo que queda de hueco
        int quedan = (int)Math.Ceiling(dur - t);
        using (var f = F(30, FontStyle.Bold)) D.Txt(g, "≈ " + quedan + " s", f, GrisOscuro, new RectangleF(FW - 400, FH - 150, 280, 44), StringAlignment.Far);
        // Barra de progreso fina abajo del marco
        D.Relleno(g, new RectangleF(140, FH - 104, (FW - 280) * Anim.Cl(t / dur), 6), 3, Color.FromArgb(255, 50, 80, 140));
    }

    // Exporta las frases para que la voz de Windows las lea: "índice<TAB>texto"
    static void ExportarFrases(string ruta)
    {
        var l = new List<string>(); int i = 0;
        foreach (var e in Montaje) { string[] fr; if (!Narracion.TryGetValue(Clave(e), out fr)) continue; foreach (var f in fr) l.Add((i++).ToString("000") + "\t" + Pronunciar(f)); }
        File.WriteAllLines(ruta, l, new System.Text.UTF8Encoding(false));
    }

    static void RenderCompleto(string ruta, string carpetaVoz)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        const double Pausa = 0.35, Entrada = 0.45, Cola = 0.7;
        // 1) Coloca cada frase en el tiempo y alarga la parte si la voz no cabe
        var frases = new List<Frase>(); var inicio = new List<double>(); var dur = new List<double>();
        double T = 0; int k = 0;
        foreach (var e in Montaje)
        {
            inicio.Add(T); double c = T + Entrada; string[] fr;
            if (Narracion.TryGetValue(Clave(e), out fr))
                foreach (var f in fr)
                {
                    var pcm = LeerWav(Path.Combine(carpetaVoz, (k++).ToString("000") + ".wav"));
                    var x = new Frase { Texto = f, Ini = c, Fin = c + pcm.Length / 48000.0, Pcm = pcm };
                    frases.Add(x); c = x.Fin + Pausa;
                }
            double d = Math.Max(DurBase(e), c - Pausa + Cola - T);
            d = Math.Ceiling(d * Fps) / Fps;
            dur.Add(d); T += d;
        }
        Console.WriteLine("Duración total: " + ((int)T / 60) + ":" + ((int)T % 60).ToString("00"));
        // 2) Pista de voz completa (normalizada) + subtítulos + narración con tiempos
        int total = (int)Math.Ceiling(T * 48000) + 4800;
        var pista = new float[total];
        foreach (var f in frases) { int o = (int)(f.Ini * 48000); for (int i = 0; i < f.Pcm.Length && o + i < total; i++) pista[o + i] += f.Pcm[i]; }
        float pico = 1; foreach (var v in pista) pico = Math.Max(pico, Math.Abs(v));
        float gan = 29000f / pico;
        var audio = new short[total]; for (int i = 0; i < total; i++) audio[i] = (short)(pista[i] * gan);
        string dir = Path.GetDirectoryName(ruta);
        EscribirWav(Path.Combine(dir, "voz-completa.wav"), audio, 0, total);
        var srt = new System.Text.StringBuilder();
        for (int i = 0; i < frases.Count; i++) srt.AppendFormat("{0}\r\n{1} --> {2}\r\n{3}\r\n\r\n", i + 1, Srt(frases[i].Ini), Srt(frases[i].Fin), frases[i].Texto);
        File.WriteAllText(Path.Combine(dir, "subtitulos.srt"), srt.ToString(), new System.Text.UTF8Encoding(false));
        var md = new System.Text.StringBuilder("# Narración de Hydrogen (con tiempos)\n\nLa misma voz está en `voz-completa.wav`, partida por tramos en `voz/`, y como subtítulos en `subtitulos.srt`.\n\n");
        Directory.CreateDirectory(Path.Combine(dir, "voz"));
        for (int j = 0; j < Montaje.Length; j++)
        {
            var e = Montaje[j]; var h = e as Hueco;
            string nombre = (j + 1).ToString("00") + "-" + (h != null ? (h.Id == "Tú" ? "Tu-conclusion" : h.Id + "-tu-clip") : Clave(e));
            md.AppendFormat("## {0}  ·  {1} – {2}\n\n", h != null ? (h.Id == "Tú" ? "TÚ: " : "Toma " + h.Id + ": ") + h.Titulo : Clave(e), Srt(inicio[j]).Substring(3, 5), Srt(inicio[j] + dur[j]).Substring(3, 5));
            string[] fr; if (Narracion.TryGetValue(Clave(e), out fr)) foreach (var f in fr) md.Append("> " + f + "\n>\n");
            md.Append("\n");
            EscribirWav(Path.Combine(dir, "voz", nombre + ".wav"), audio, (int)(inicio[j] * 48000), (int)(dur[j] * 48000));
        }
        File.WriteAllText(Path.Combine(dir, "NARRACION.md"), md.ToString(), new System.Text.UTF8Encoding(false));
        // 3) Vídeo con la voz
        int hechos = 0, porFoto = 48000 / Fps;
        using (var bmp = new Bitmap(FW, FH, PixelFormat.Format32bppRgb))
        using (var mp4 = new Mp4(ruta, FW, FH, Fps, 12000000, 48000))
            for (int j = 0; j < Montaje.Length; j++)
            {
                var e = Montaje[j]; var h = e as Hueco;
                var clip = h == null ? Clips.First(c => c.Nombre == (string)e) : null;
                int n = (int)Math.Round(dur[j] * Fps); double extra = dur[j] - DurBase(e);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Fps;
                    using (var g = Graphics.FromImage(bmp))
                    {
                        Guion.Calidad(g);
                        if (h != null)
                        {
                            double ahora = inicio[j] + t;
                            var fr = frases.LastOrDefault(f => f.Ini - 0.2 <= ahora && f.Ini >= inicio[j] && f.Ini < inicio[j] + dur[j]);
                            PintarHueco(g, h, t, (float)dur[j], fr != null ? fr.Texto : null);
                        }
                        else
                        {
                            // Si la voz es más larga, se congela justo antes del desvanecido final
                            float tt = extra <= 0 ? t : (t <= clip.Dur - 0.4f ? t : (t >= dur[j] - 0.4f ? t - (float)extra : clip.Dur - 0.4f));
                            clip.Pintar(g, tt);
                        }
                    }
                    mp4.Escribir(bmp);
                    int o = (hechos + i) * porFoto;
                    mp4.EscribirAudio(audio, Math.Min(o, total - porFoto), porFoto);
                }
                hechos += n;
                Console.WriteLine(Clave(e) + "  hasta " + (hechos / Fps / 60) + ":" + (hechos / Fps % 60).ToString("00") + "  (" + reloj.Elapsed.TotalSeconds.ToString("0") + " s)");
            }
        Console.WriteLine("Hecho: " + ruta + "  " + (new FileInfo(ruta).Length / 1024 / 1024) + " MB");
    }

    static void EscribirWav(string ruta, short[] a, int ini, int n)
    {
        n = Math.Max(0, Math.Min(n, a.Length - ini));
        using (var w = new BinaryWriter(File.Create(ruta)))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write(a[ini + i]);
        }
    }

    // ── Programa ──
    [STAThread]
    static int Main(string[] args)
    {
        System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
        string dir = AppDomain.CurrentDomain.BaseDirectory, recursos = Path.Combine(dir, "..", "recursos");
        Tm.Cargar(recursos);
        iconos = FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        using (var grande = new Bitmap(Path.Combine(recursos, "logo-grande.png")))
        {
            logo = new Bitmap(512, 512, PixelFormat.Format32bppPArgb);
            using (var gl = Graphics.FromImage(logo)) { Guion.Calidad(gl); gl.DrawImage(grande, 0, 0, 512, 512); }
        }
        if (args.Length > 1 && args[1] == "--frases") { ExportarFrases(Path.GetFullPath(args[0])); return 0; }
        if (args.Length > 2 && args[1] == "--completo") { RenderCompleto(Path.GetFullPath(args[0]), Path.GetFullPath(args[2])); return 0; }
        if (args.Length > 2 && args[1] == "--hueco")
        {
            var hu = Montaje.OfType<Hueco>().First(x => x.Id == args[2]);
            using (var b = new Bitmap(FW, FH, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(b)) { Guion.Calidad(g); PintarHueco(g, hu, 3, hu.Dur, Narracion[hu.Id][0]); }
                b.Save(Path.GetFullPath(args[0]), ImageFormat.Png);
            }
            return 0;
        }
        string salida = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(dir, "youtube"));
        Directory.CreateDirectory(salida);
        using (var bmp = new Bitmap(FW, FH, PixelFormat.Format32bppRgb))
        {
            if (args.Length > 2 && args[1] == "--fotos")
            {
                var clip = Clips.First(c => c.Nombre == args[2]);
                foreach (var a in args.Skip(3))
                {
                    float t = float.Parse(a, System.Globalization.CultureInfo.InvariantCulture);
                    using (var g = Graphics.FromImage(bmp)) { Guion.Calidad(g); clip.Pintar(g, t); }
                    bmp.Save(Path.Combine(salida, clip.Nombre + "_" + a.Replace('.', '_') + ".png"), ImageFormat.Png);
                }
                return 0;
            }
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            foreach (var clip in Clips)
            {
                string ruta = Path.Combine(salida, clip.Nombre + ".mp4");
                int total = (int)Math.Round(clip.Dur * Fps);
                using (var mp4 = new Mp4(ruta, FW, FH, Fps, 12000000))
                    for (int i = 0; i < total; i++)
                    {
                        using (var g = Graphics.FromImage(bmp)) { Guion.Calidad(g); clip.Pintar(g, i / (float)Fps); }
                        mp4.Escribir(bmp);
                    }
                Console.WriteLine(clip.Nombre + ".mp4  " + (new FileInfo(ruta).Length / 1024) + " KB  (" + reloj.Elapsed.TotalSeconds.ToString("0") + " s)");
            }
        }
        return 0;
    }
}
