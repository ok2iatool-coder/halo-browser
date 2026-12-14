using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// ───────────────────────── Tutorial de bienvenida ─────────────────────────
// Sale la primera vez que se abre Hydrogen (y desde la tuerca → "Tutorial de bienvenida").
// Pocos pasos, una pregunta por paso: lo que eliges se aplica al momento y se guarda en los ajustes.
class PanelTutorial : Control
{
    readonly Ventana v;
    Bitmap fondo;
    int paso;
    bool conPin;
    string encima;
    readonly List<Tuple<Rectangle, string>> zonas = new List<Tuple<Rectangle, string>>();

    const int Pasos = 7;
    static Font letraGrande, letraOpcion;
    static Color Acento { get { return Tema.Oscuro ? Color.FromArgb(138, 180, 248) : Color.FromArgb(11, 87, 208); } }
    static Color FondoTarjeta { get { return Tema.Oscuro ? Color.FromArgb(43, 43, 43) : Color.White; } }

    public PanelTutorial(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Dock = DockStyle.Fill;
        if (letraGrande == null)
        {
            letraGrande = new Font(Tema.LetraTitulo.FontFamily, 19f, FontStyle.Bold);
            letraOpcion = new Font(Tema.Letra.FontFamily, 10f, FontStyle.Bold);
        }
    }

    public void Empezar() { paso = 0; conPin = false; encima = null; Invalidate(); }

    // ── Ratón y teclado ──
    string Zona(Point p) { foreach (var z in zonas) if (z.Item1.Contains(p)) return z.Item2; return null; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        string z = Zona(e.Location);
        if (z != encima) { encima = z; Invalidate(); }
        Cursor = z != null ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseLeave(EventArgs e) { encima = null; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        string z = Zona(e.Location);
        if (z == null) return;
        if (z == "siguiente") Siguiente();
        else if (z == "atras") { if (paso > 0) paso--; }
        else if (z == "saltar") { v.TerminarTutorial(false, false); return; }
        else if (z == "claro") v.CambiarTema(false);
        else if (z == "oscuro") v.CambiarTema(true);
        else if (z == "fila") v.CambiarCabecera(false);
        else if (z == "circulo") v.CambiarCabecera(true);
        else if (z.StartsWith("bus:")) { Config.Buscador = z.Substring(4); Config.Guardar(); }
        else if (z == "gemini") { Config.Gemini = !Config.Gemini; Config.Guardar(); }
        else if (z == "bloquear") v.CambiarBloqueo(!Config.Bloquear);
        else if (z == "videos") v.CambiarFreno(!Config.Videos);
        else if (z == "congelar") { Config.Congelar = !Config.Congelar; Config.Guardar(); }
        else if (z == "conpin") conPin = true;
        else if (z == "sinpin") conPin = false;
        Invalidate();
    }

    void Siguiente()
    {
        if (paso < Pasos - 1) paso++;
        else v.TerminarTutorial(conPin, true);
    }

    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Right) { Siguiente(); Invalidate(); }
        else if ((e.KeyCode == Keys.Left || e.KeyCode == Keys.Back) && paso > 0) { paso--; Invalidate(); }
        else if (e.KeyCode == Keys.Escape) v.TerminarTutorial(false, false);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

    // ── Dibujo ──
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width <= 0 || Height <= 0) return;
        zonas.Clear();
        Tema.PintarFondo(g, Size, ref fondo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Tarjeta central
        int w = Math.Min(Tema.P(600), Width - Tema.P(40)), h = Math.Min(Tema.P(450), Height - Tema.P(40));
        var r = new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
        Tema.PintarSombra(g, r, Tema.P(22));
        using (var path = Tema.Redondo(r, Tema.P(22), false))
        {
            using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 235 : 225, FondoTarjeta))) g.FillPath(b, path);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
        }

        // "Saltar" arriba a la derecha de la tarjeta
        string saltar = paso == Pasos - 1 ? "" : "Saltar";
        if (saltar.Length > 0)
        {
            var sz = TextRenderer.MeasureText(saltar, Tema.LetraPeq);
            var rs = new Rectangle(r.Right - sz.Width - Tema.P(40), r.Y + Tema.P(16), sz.Width + Tema.P(24), Tema.P(28));
            if (encima == "saltar") using (var path = Tema.Redondo(rs, rs.Height / 2f, false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            TextRenderer.DrawText(g, saltar, Tema.LetraPeq, rs, Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            zonas.Add(Tuple.Create(rs, "saltar"));
        }

        // Puntos de progreso
        int dp = Tema.P(7), sep = Tema.P(8), totalP = Pasos * dp + (Pasos - 1) * sep + Tema.P(14);
        int px = r.X + (r.Width - totalP) / 2, py = r.Y + Tema.P(28);
        for (int i = 0; i < Pasos; i++)
        {
            int ancho = i == paso ? dp + Tema.P(14) : dp;
            var rp = new Rectangle(px, py - dp / 2, ancho, dp);
            using (var path = Tema.Redondo(rp, dp / 2f, false))
            using (var b = new SolidBrush(i <= paso ? Acento : Color.FromArgb(Tema.Oscuro ? 70 : 45, Tema.Texto))) g.FillPath(b, path);
            px += ancho + sep;
        }

        // Contenido del paso
        var rc = new Rectangle(r.X + Tema.P(36), r.Y + Tema.P(52), r.Width - Tema.P(72), r.Height - Tema.P(52) - Tema.P(84));
        switch (paso)
        {
            case 0: PasoBienvenida(g, rc); break;
            case 1: PasoTema(g, rc); break;
            case 2: PasoPestanas(g, rc); break;
            case 3: PasoBuscador(g, rc); break;
            case 4: PasoRapido(g, rc); break;
            case 5: PasoPin(g, rc); break;
            case 6: PasoListo(g, rc); break;
        }

        // Botones de abajo: Atrás y Siguiente
        int bh = Tema.P(42), by = r.Bottom - Tema.P(28) - bh;
        string sig = paso == 0 ? "Empezar" : paso == Pasos - 1 ? "Empezar a navegar" : "Siguiente";
        int bw = TextRenderer.MeasureText(sig, letraOpcion).Width + Tema.P(52);
        var rSig = new Rectangle(paso == 0 || paso == Pasos - 1 ? r.X + (r.Width - bw) / 2 : r.Right - Tema.P(36) - bw, by, bw, bh);
        using (var path = Tema.Redondo(rSig, bh / 2f, false))
        {
            using (var b = new SolidBrush(Acento)) g.FillPath(b, path);
            if (encima == "siguiente") using (var b = new SolidBrush(Color.FromArgb(30, Tema.Oscuro ? Color.Black : Color.White))) g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, sig, letraOpcion, rSig, Tema.Oscuro ? Color.FromArgb(20, 20, 20) : Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        zonas.Add(Tuple.Create(rSig, "siguiente"));
        if (paso > 0 && paso < Pasos - 1)
        {
            int aw = TextRenderer.MeasureText("Atrás", Tema.Letra).Width + Tema.P(36);
            var rAt = new Rectangle(r.X + Tema.P(36), by, aw, bh);
            if (encima == "atras") using (var path = Tema.Redondo(rAt, bh / 2f, false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            TextRenderer.DrawText(g, "Atrás", Tema.Letra, rAt, Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            zonas.Add(Tuple.Create(rAt, "atras"));
        }
    }

    // Título grande y una frase debajo; devuelve dónde empieza lo de abajo
    int Cabecera(Graphics g, Rectangle rc, int y, string titulo, string texto)
    {
        TextRenderer.DrawText(g, titulo, letraGrande, new Rectangle(rc.X, y, rc.Width, Tema.P(40)), Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        y += Tema.P(42);
        TextRenderer.DrawText(g, texto, Tema.Letra, new Rectangle(rc.X + Tema.P(20), y, rc.Width - Tema.P(40), Tema.P(44)), Tema.Suave,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak);
        return y + Tema.P(56);
    }

    void PasoBienvenida(Graphics g, Rectangle rc)
    {
        int l = Tema.P(112), y = rc.Y + Tema.P(30);
        g.DrawImage(Tema.Logo, rc.X + (rc.Width - l) / 2, y, l, l);
        Cabecera(g, rc, y + l + Tema.P(26), "Bienvenido a Hydrogen",
            "Un navegador ligero, rápido y sin anuncios. Déjalo a tu gusto en menos de un minuto.");
    }

    void PasoTema(Graphics g, Rectangle rc)
    {
        int y = Cabecera(g, rc, rc.Y + Tema.P(18), "¿Claro u oscuro?", "Se aplica al momento. También a las webs que lo admiten.");
        var cartas = Cartas(rc, y, 2);
        Carta(g, cartas[0], "claro", "Claro", !Config.Oscuro, (gg, rr) => MiniVentana(gg, rr, false));
        Carta(g, cartas[1], "oscuro", "Oscuro", Config.Oscuro, (gg, rr) => MiniVentana(gg, rr, true));
    }

    void PasoPestanas(Graphics g, Rectangle rc)
    {
        int y = Cabecera(g, rc, rc.Y + Tema.P(18), "¿Cómo quieres las pestañas?", "En círculo, cada pestaña es una porción: pasas el ratón y eliges.");
        var cartas = Cartas(rc, y, 2);
        Carta(g, cartas[0], "fila", "En fila", !Config.Circulo, MiniFila);
        Carta(g, cartas[1], "circulo", "En círculo", Config.Circulo, MiniCirculo);
    }

    void PasoBuscador(Graphics g, Rectangle rc)
    {
        int y = Cabecera(g, rc, rc.Y + Tema.P(10), "¿Con qué buscas?", "Lo que escribas en la caja de arriba se buscará aquí.");
        var cartas = Cartas(rc, y - Tema.P(6), 3, Tema.P(118));
        Carta(g, cartas[0], "bus:google", "Google", Config.Buscador == "google", (gg, rr) => Letra(gg, rr, "G", Color.FromArgb(66, 133, 244)));
        Carta(g, cartas[1], "bus:youtube", "YouTube", Config.Buscador == "youtube", MiniYoutube);
        Carta(g, cartas[2], "bus:duck", "DuckDuckGo", Config.Buscador == "duck", (gg, rr) => Letra(gg, rr, "D", Color.FromArgb(222, 88, 51)));
        Interruptores(g, rc, cartas[0].Bottom + Tema.P(14), new[] {
            new[] { "gemini", "Preguntas a Gemini", "Si escribes una pregunta, te responde Gemini" } });
    }

    void PasoRapido(Graphics g, Rectangle rc)
    {
        int y = Cabecera(g, rc, rc.Y + Tema.P(18), "Rápido y sin anuncios", "Viene todo activado. Quita lo que no quieras.");
        Interruptores(g, rc, y, new[] {
            new[] { "bloquear", "Bloquear anuncios", "También en YouTube, X e Instagram" },
            new[] { "videos", "Frenar vídeos automáticos", "Los vídeos sin sonido esperan a que los pulses" },
            new[] { "congelar", "Congelar pestañas sin usar", "Gastan menos memoria y batería" } });
    }

    void PasoPin(Graphics g, Rectangle rc)
    {
        int y = Cabecera(g, rc, rc.Y + Tema.P(18), "¿Proteges tus cuentas?", "Con un PIN, nadie más puede entrar en tus cuentas ni ver tus contraseñas.");
        var cartas = Cartas(rc, y, 2);
        Carta(g, cartas[0], "conpin", "Con PIN", conPin, (gg, rr) => Icono(gg, rr, ""));
        Carta(g, cartas[1], "sinpin", "Ahora no", !conPin, (gg, rr) => Icono(gg, rr, ""));
    }

    void PasoListo(Graphics g, Rectangle rc)
    {
        int d = Tema.P(84), y = rc.Y + Tema.P(26);
        var rCheck = new Rectangle(rc.X + (rc.Width - d) / 2, y, d, d);
        using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 50 : 30, Acento))) g.FillEllipse(b, rCheck);
        using (var f = new Font(Tema.Iconos.FontFamily, 26f)) Tema.Glifo(g, "", f, rCheck, Acento);
        int y2 = Cabecera(g, rc, rCheck.Bottom + Tema.P(20), "¡Todo listo!",
            conPin ? "Ahora eliges tu PIN y después añades tu cuenta." : "Ahora te enseñamos dónde añadir tu cuenta.");
        // Dónde se cambia todo después
        var rTip = new Rectangle(rc.X + Tema.P(40), y2 - Tema.P(4), rc.Width - Tema.P(80), Tema.P(52));
        using (var path = Tema.Redondo(rTip, Tema.P(14), false))
        using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 40 : 22, Acento))) g.FillPath(b, path);
        Tema.Glifo(g, "", Tema.Iconos, new Rectangle(rTip.X + Tema.P(12), rTip.Y, Tema.P(32), rTip.Height), Acento);
        TextRenderer.DrawText(g, "Puedes cambiar todo esto cuando quieras en la tuerca de la página principal.", Tema.LetraPeq,
            new Rectangle(rTip.X + Tema.P(50), rTip.Y, rTip.Width - Tema.P(62), rTip.Height), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    // ── Piezas ──
    Rectangle[] Cartas(Rectangle rc, int y, int n, int alto = 0)
    {
        int sep = Tema.P(14), ancho = Math.Min(Tema.P(200), (rc.Width - sep * (n - 1)) / n);
        if (alto == 0) alto = Tema.P(150);
        int x = rc.X + (rc.Width - (ancho * n + sep * (n - 1))) / 2;
        var res = new Rectangle[n];
        for (int i = 0; i < n; i++) res[i] = new Rectangle(x + i * (ancho + sep), y, ancho, alto);
        return res;
    }

    void Carta(Graphics g, Rectangle r, string zona, string texto, bool elegida, Action<Graphics, Rectangle> dibujo)
    {
        using (var path = Tema.Redondo(r, Tema.P(16), false))
        {
            using (var b = new SolidBrush(FondoTarjeta)) g.FillPath(b, path);
            if (encima == zona && !elegida) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            using (var p = new Pen(elegida ? Acento : Tema.BordeCaja, elegida ? Tema.P(2.5f) : 1f)) g.DrawPath(p, path);
        }
        var rDib = new Rectangle(r.X + Tema.P(16), r.Y + Tema.P(14), r.Width - Tema.P(32), r.Height - Tema.P(54));
        dibujo(g, rDib);
        TextRenderer.DrawText(g, texto, letraOpcion, new Rectangle(r.X, r.Bottom - Tema.P(38), r.Width, Tema.P(28)), Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (elegida)
        {
            int d = Tema.P(22);
            var rv = new Rectangle(r.Right - d - Tema.P(8), r.Y + Tema.P(8), d, d);
            using (var b = new SolidBrush(Acento)) g.FillEllipse(b, rv);
            Tema.Glifo(g, "", Tema.IconosPeq, rv, Tema.Oscuro ? Color.FromArgb(20, 20, 20) : Color.White);
        }
        zonas.Add(Tuple.Create(r, zona));
    }

    void Interruptores(Graphics g, Rectangle rc, int y, string[][] filas)
    {
        int fila = Tema.P(54), x = rc.X + Tema.P(30), w = rc.Width - Tema.P(60);
        var rGrupo = new Rectangle(x, y, w, fila * filas.Length);
        using (var path = Tema.Redondo(rGrupo, Tema.P(14), false))
        {
            using (var b = new SolidBrush(FondoTarjeta)) g.FillPath(b, path);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
        }
        for (int i = 0; i < filas.Length; i++, y += fila)
        {
            string id = filas[i][0];
            var rf = new Rectangle(x, y, w, fila);
            if (i > 0) using (var p = new Pen(Tema.Linea)) g.DrawLine(p, x + Tema.P(18), y, x + w - Tema.P(18), y);
            TextRenderer.DrawText(g, filas[i][1], Tema.Letra, new Rectangle(x + Tema.P(18), y + Tema.P(8), w - Tema.P(90), Tema.P(22)), Tema.Texto, TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, filas[i][2], Tema.LetraPeq, new Rectangle(x + Tema.P(18), y + Tema.P(29), w - Tema.P(90), Tema.P(18)), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            bool on = id == "gemini" ? Config.Gemini : id == "bloquear" ? Config.Bloquear : id == "videos" ? Config.Videos : Config.Congelar;
            var ri = new Rectangle(x + w - Tema.P(18) - Tema.P(42), y + (fila - Tema.P(24)) / 2, Tema.P(42), Tema.P(24));
            using (var path = Tema.Redondo(ri, ri.Height / 2f, false))
            {
                using (var b = new SolidBrush(on ? Acento : Tema.Direccion)) g.FillPath(b, path);
                if (!on) using (var p = new Pen(encima == id ? Tema.Suave : Tema.BordeCaja)) g.DrawPath(p, path);
            }
            int d = ri.Height - Tema.P(8), cx = on ? ri.Right - Tema.P(4) - d : ri.X + Tema.P(4);
            using (var b = new SolidBrush(on ? (Tema.Oscuro ? Color.FromArgb(32, 32, 32) : Color.White) : Tema.Suave)) g.FillEllipse(b, cx, ri.Y + Tema.P(4), d, d);
            zonas.Add(Tuple.Create(rf, id));
        }
    }

    // Dibujitos de las cartas
    static void MiniVentana(Graphics g, Rectangle r, bool oscuro)
    {
        var rv = new Rectangle(r.X + Tema.P(8), r.Y + Tema.P(6), r.Width - Tema.P(16), r.Height - Tema.P(10));
        Color fondoV = oscuro ? Color.FromArgb(31, 31, 31) : Color.FromArgb(250, 250, 250), barra = oscuro ? Color.FromArgb(48, 48, 48) : Color.FromArgb(232, 232, 232);
        Color linea = oscuro ? Color.FromArgb(80, 80, 80) : Color.FromArgb(210, 210, 210);
        using (var path = Tema.Redondo(rv, Tema.P(8), false))
        {
            using (var b = new SolidBrush(fondoV)) g.FillPath(b, path);
            using (var p = new Pen(linea)) g.DrawPath(p, path);
        }
        using (var path = Tema.Redondo(new Rectangle(rv.X, rv.Y, rv.Width, Tema.P(18)), Tema.P(8), true))
        using (var b = new SolidBrush(barra)) g.FillPath(b, path);
        var caja = new Rectangle(rv.X + rv.Width / 6, rv.Y + rv.Height / 2 - Tema.P(4), rv.Width * 2 / 3, Tema.P(14));
        using (var path = Tema.Redondo(caja, caja.Height / 2f, false))
        using (var b = new SolidBrush(oscuro ? Color.FromArgb(56, 56, 56) : Color.White))
        using (var p = new Pen(linea)) { g.FillPath(b, path); g.DrawPath(p, path); }
    }

    static void MiniFila(Graphics g, Rectangle r)
    {
        int y = r.Y + r.Height / 2 - Tema.P(14), w = (r.Width - Tema.P(16)) / 3;
        for (int i = 0; i < 3; i++)
        {
            var rt = new Rectangle(r.X + i * (w + Tema.P(8)), y, w, Tema.P(28));
            using (var path = Tema.Redondo(rt, Tema.P(8), false))
            using (var b = new SolidBrush(i == 0 ? Acento : Color.FromArgb(Tema.Oscuro ? 70 : 40, Acento))) g.FillPath(b, path);
        }
    }

    static void MiniCirculo(Graphics g, Rectangle r)
    {
        int d = Math.Min(r.Width, r.Height) - Tema.P(4);
        var rc = new Rectangle(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        for (int i = 0; i < 4; i++)
            using (var b = new SolidBrush(i == 0 ? Acento : Color.FromArgb(Tema.Oscuro ? 60 + i * 20 : 40 + i * 25, Acento)))
                g.FillPie(b, rc, -90 + i * 90, 90);
        using (var p = new Pen(FondoTarjeta, Tema.P(3)))
            for (int i = 0; i < 4; i++)
            {
                double a = (-90 + i * 90) * Math.PI / 180;
                g.DrawLine(p, rc.X + d / 2f, rc.Y + d / 2f, rc.X + d / 2f + (float)Math.Cos(a) * d / 2f, rc.Y + d / 2f + (float)Math.Sin(a) * d / 2f);
            }
    }

    static void MiniYoutube(Graphics g, Rectangle r)
    {
        int w = Math.Min(Tema.P(52), r.Width), h = w * 7 / 10;
        var ry = new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        using (var path = Tema.Redondo(ry, h / 3.5f, false)) using (var b = new SolidBrush(Color.FromArgb(255, 0, 51))) g.FillPath(b, path);
        float cx = ry.X + ry.Width / 2f, cy = ry.Y + ry.Height / 2f, t = h / 4.2f;
        using (var b = new SolidBrush(Color.White))
            g.FillPolygon(b, new[] { new PointF(cx - t * 0.8f, cy - t), new PointF(cx - t * 0.8f, cy + t), new PointF(cx + t, cy) });
    }

    static void Letra(Graphics g, Rectangle r, string letra, Color c)
    {
        int d = Math.Min(Tema.P(48), Math.Min(r.Width, r.Height));
        var rl = new Rectangle(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        using (var b = new SolidBrush(c)) g.FillEllipse(b, rl);
        using (var f = new Font(Tema.LetraTitulo.FontFamily, 17f, FontStyle.Bold))
            TextRenderer.DrawText(g, letra, f, rl, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    static void Icono(Graphics g, Rectangle r, string glifo)
    {
        int d = Math.Min(Tema.P(64), Math.Min(r.Width, r.Height));
        var ri = new Rectangle(r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 45 : 25, Acento))) g.FillEllipse(b, ri);
        using (var f = new Font(Tema.Iconos.FontFamily, 20f)) Tema.Glifo(g, glifo, f, ri, Acento);
    }
}
