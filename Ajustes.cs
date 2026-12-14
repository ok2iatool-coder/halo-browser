using System.Linq;
﻿using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// ───────────────────────── Pantalla de configuración ─────────────────────────
class PanelAjustes : Control
{
    readonly Ventana v;
    Bitmap fondo;
    Rectangle rTarjeta;
    readonly List<Tuple<Rectangle, string>> zonas = new List<Tuple<Rectangle, string>>();
    string encima;
    int pasoBorrar; // 0 = normal, 1 = pide confirmar, 2 = hecho

    static readonly string[][] Buscadores = {
        new[] { "youtube", "YouTube" }, new[] { "google", "Google" }, new[] { "duck", "DuckDuckGo" } };
    // Minutos antes de dormir una pestaña (0 = al momento)
    static readonly string[][] TiemposDormir = {
        new[] { "1", "1 min" }, new[] { "5", "5 min" }, new[] { "15", "15 min" }, new[] { "0", "Ya" } };

    // La fila de Discord solo sale si hay enlace de invitación (Ventana.Discord)
    static string[][] Filas { get { return string.IsNullOrEmpty(Ventana.Discord) ? Todas.Where(f => f[0] != "discord").ToArray() : Todas; } }
    // Ordenadas por temas; las filas que empiezan por "#" son títulos de sección
    static readonly string[][] Todas = {
        new[] { "#", "Apariencia", "" },
        new[] { "oscuro", "Modo oscuro", "También en las webs que lo admiten", "\uE708" },
        new[] { "circulo", "Pestañas en círculo", "Cada pestaña es una porción de un círculo", "\uEA3A" },
        new[] { "iman", "Imán en el círculo", "El ratón se oculta y se clava en una pestaña", "\uE8B0" },
        new[] { "#", "Búsqueda y Gemini", "" },
        new[] { "buscador", "Buscador", "Al escribir en la caja", "\uE721" },
        new[] { "gemini", "Preguntas a Gemini", "Si escribes una pregunta, te responde en Google", "\uF4A5" },
        new[] { "geminiapi", "Clave de la API de Gemini", "Opcional: respuestas más rápidas y estables", "\uE8D7" },
        new[] { "#", "Anuncios y rendimiento", "" },
        new[] { "bloquear", "Bloquear anuncios", "También en YouTube, X e Instagram", "\uE733" },
        new[] { "videos", "Frenar vídeos automáticos", "Los vídeos y GIF sin sonido esperan a que los pulses", "\uE714" },
        new[] { "congelar", "Congelar pestañas sin usar", "Tras 5 minutos, si no están sonando", "\uE769" },
        new[] { "dormir", "Dormir pestañas", "Liberan su memoria", "\uE823" },
        new[] { "#", "Contraseñas", "" },
        new[] { "contrasenas", "Guardar contraseñas", "Te ofrece guardarlas y las rellena sola", "\uE72E" },
        new[] { "vercontrasenas", "Ver contraseñas", "Protegidas con el PIN de tu perfil", "\uE7B3" },
        new[] { "#", "Más", "" },
        new[] { "extensiones", "Extensiones", "Añade extensiones de la Chrome Web Store", "\uEA86" },
        new[] { "localhost", "Abrir los localhost de Claude", "Cuando Claude arranca un servidor, se abre solo", "\uE943" },
        new[] { "tutorial", "Tutorial de bienvenida", "Vuelve a dejar Hydrogen a tu gusto, paso a paso", "\uE7BE" },
        new[] { "borrar", "Borrar datos de navegación", "Cookies, historial y caché", "\uE74D" },
        new[] { "discord", "Comunidad de Discord", "Novedades, ideas y ayuda", "\uE8BD" } };

    public PanelAjustes(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Dock = DockStyle.Fill;
    }

    public void Reiniciar() { pasoBorrar = 0; encima = null; Invalidate(); }

    // true = vive en el desplegable de la tuerca: la tarjeta ocupa todo el control, sin fondo de montañas
    public bool Desplegable;
    // Medidas (en píxeles a 100 %): cada sección es una tarjeta redondeada con sus filas dentro
    const int FilaDip = 46, SeccionDip = 30, CabDip = 56, MargenDip = 14, PieDip = 14, AnchoDip = 470;
    static bool EsSeccion(string[] f) { return f[0] == "#"; }
    static int AltoFila(string[] f) { return Tema.P(EsSeccion(f) ? SeccionDip : FilaDip); }
    static int AltoLista { get { return Filas.Sum(f => AltoFila(f)); } }
    public Size TamanoDesplegable
    {
        get { return new Size(Tema.P(AnchoDip), Tema.P(CabDip) + AltoLista + Tema.P(PieDip)); }
    }

    // Fondo de la ventana de ajustes (un pelín distinto de las tarjetas, como en Ajustes de Windows 11)
    static Color FondoPanel { get { return Tema.Oscuro ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243); } }
    static Color FondoTarjeta { get { return Tema.Oscuro ? Color.FromArgb(43, 43, 43) : Color.White; } }
    static Color Acento { get { return Tema.Oscuro ? Color.FromArgb(138, 180, 248) : Color.FromArgb(11, 87, 208); } }

    string Zona(Point p)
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

    string pulsada;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) pulsada = Zona(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        string z = Zona(e.Location), p = pulsada;
        pulsada = null;
        if (e.Button != MouseButtons.Left || z != p) return; // el clic debe empezar y acabar en el mismo sitio
        if (z == "cerrar" || z == "fuera") { v.CerrarAjustes(); return; }
        // Lo que abre otra pantalla cierra antes el desplegable
        if (z == "tutorial") { v.MostrarTutorial(); return; }
        if (Desplegable && (z == "extensiones" || z == "discord" || z == "vercontrasenas" || (z == "geminiapi" && !ClaveApi.Hay)))
            v.CerrarDesplegable();
        if (z == "oscuro") v.CambiarTema(!Config.Oscuro);
        else if (z == "circulo") v.CambiarCabecera(!Config.Circulo);
        else if (z == "bloquear") v.CambiarBloqueo(!Config.Bloquear);
        else if (z == "videos") v.CambiarFreno(!Config.Videos);
        else if (z == "iman") { Config.Iman = !Config.Iman; Config.Guardar(); }
        else if (z == "congelar") { Config.Congelar = !Config.Congelar; Config.Guardar(); }
        else if (z == "localhost") { Config.AbrirLocalhost = !Config.AbrirLocalhost; Config.Guardar(); }
        else if (z == "extensiones") { v.AbrirExtensiones(); return; }
        else if (z == "discord") { v.AbrirDiscord(); return; }
        else if (z == "vercontrasenas") { v.AbrirContrasenas(); return; }
        else if (z == "geminiapi") { if (ClaveApi.Hay) ClaveApi.Quitar(); else v.PonerClaveGemini(); }
        else if (z == "gemini") { Config.Gemini = !Config.Gemini; Config.Guardar(); }
        else if (z == "contrasenas") { Config.Contrasenas = !Config.Contrasenas; Config.Guardar(); v.AplicarContrasenas(); }
        else if (z.StartsWith("bus:")) { Config.Buscador = z.Substring(4); Config.Guardar(); }
        else if (z.StartsWith("dor:")) { Config.Dormir = int.Parse(z.Substring(4)); Config.Guardar(); }
        else if (z == "borrar")
        {
            if (pasoBorrar == 0) pasoBorrar = 1;
            else if (pasoBorrar == 1) { pasoBorrar = 2; v.BorrarDatos(); }
        }
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (fondo != null) { fondo.Dispose(); fondo = null; }
    }

    public void Recolorear()
    {
        if (fondo != null) { fondo.Dispose(); fondo = null; }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (Width <= 0 || Height <= 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        zonas.Clear();
        int fila = Tema.P(FilaDip), cab = Tema.P(CabDip), w;

        if (Desplegable)
        {
            // Desplegable: la ventana es todo el control (Windows le pone las esquinas redondeadas y el borde)
            rTarjeta = ClientRectangle;
            w = Width;
            using (var b = new SolidBrush(FondoPanel)) g.FillRectangle(b, rTarjeta);
        }
        else
        {
            using (var b = new SolidBrush(Tema.Inicio)) g.FillRectangle(b, ClientRectangle);
            Tema.PintarFondo(g, Size, ref fondo);
            w = Math.Min(Tema.P(AnchoDip), Width - Tema.P(40));
            int h = cab + AltoLista + Tema.P(PieDip);
            rTarjeta = new Rectangle((Width - w) / 2, Math.Max(Tema.P(20), (Height - h) / 2 - Tema.P(30)), w, h);
            float radio = Tema.P(18);
            Tema.PintarSombra(g, rTarjeta, radio);
            using (var path = Tema.Redondo(rTarjeta, radio, false))
            {
                using (var b = new SolidBrush(FondoPanel)) g.FillPath(b, path);
                using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
            }
        }

        int margen = Tema.P(MargenDip);
        int izq = rTarjeta.X + margen, der = rTarjeta.Right - margen;
        // Cabecera: engranaje + "Configuración" + cerrar
        var rEngr = new Rectangle(izq + Tema.P(2), rTarjeta.Y + (cab - Tema.P(30)) / 2, Tema.P(30), Tema.P(30));
        Tema.Glifo(g, "\uE713", Tema.Iconos, rEngr, Tema.Texto);
        TextRenderer.DrawText(g, "Configuración", Tema.LetraTitulo, new Rectangle(rEngr.Right + Tema.P(8), rTarjeta.Y, w, cab), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        var rCerrar = new Rectangle(der - Tema.P(32), rTarjeta.Y + (cab - Tema.P(32)) / 2, Tema.P(32), Tema.P(32));
        if (encima == "cerrar") Tema.Circulo(g, rCerrar, rCerrar.Width, Tema.Hover);
        Tema.Glifo(g, "\uE711", Tema.IconosPeq, rCerrar, Tema.Icono);
        zonas.Add(Tuple.Create(rCerrar, "cerrar"));

        // Agrupa las filas por secciones y pinta cada sección como una tarjeta
        var filas = Filas;
        int y = rTarjeta.Y + cab;
        int xTexto = izq + Tema.P(58), dentroDer = der - Tema.P(14);
        using (var letraSeccion = new Font(Tema.LetraPeq, FontStyle.Bold))
        using (var letraFila = new Font(Tema.Letra.FontFamily, 9.75f))
        using (var letraIcono = new Font(Tema.Iconos.FontFamily, 11f))
        for (int i = 0; i < filas.Length; )
        {
            if (EsSeccion(filas[i]))
            {
                TextRenderer.DrawText(g, filas[i][1].ToUpperInvariant(), letraSeccion,
                    new Rectangle(izq + Tema.P(6), y, w, Tema.P(SeccionDip) - Tema.P(6)), Tema.Suave,
                    TextFormatFlags.SingleLine | TextFormatFlags.Bottom);
                y += AltoFila(filas[i]); i++;
                continue;
            }
            // Filas de esta sección
            int fin = i; while (fin < filas.Length && !EsSeccion(filas[fin])) fin++;
            var rGrupo = new Rectangle(izq, y, der - izq, (fin - i) * fila);
            using (var path = Tema.Redondo(rGrupo, Tema.P(12), false))
            {
                using (var b = new SolidBrush(FondoTarjeta)) g.FillPath(b, path);
                using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
            }
            for (int k = i; k < fin; k++, y += fila)
            {
                var f = filas[k];
                string id = f[0];
                var rFila = new Rectangle(izq, y, der - izq, fila);
                bool primera = k == i, ultima = k == fin - 1;
                // Resalte al pasar el ratón por la fila (respetando las esquinas de la tarjeta)
                if (encima == id || (encima != null && encima.Length > 4 && encima[3] == ':' && ((id == "buscador" && encima.StartsWith("bus:")) || (id == "dormir" && encima.StartsWith("dor:")))))
                {
                    var rr = Rectangle.Inflate(rFila, -1, 0);
                    using (var path = RedondoParcial(rr, Tema.P(11), primera, ultima))
                    using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
                }
                if (!primera) using (var p = new Pen(Tema.Linea)) g.DrawLine(p, xTexto, y, der, y);
                // Icono en un cuadradito redondeado
                var rIco = new Rectangle(izq + Tema.P(14), y + (fila - Tema.P(30)) / 2, Tema.P(30), Tema.P(30));
                bool peligro = id == "borrar";
                Color tinta = peligro ? Tema.Rojo : Acento;
                using (var path = Tema.Redondo(rIco, Tema.P(8), false))
                using (var b = new SolidBrush(Color.FromArgb(Tema.Oscuro ? 40 : 22, tinta))) g.FillPath(b, path);
                if (f.Length > 3) Tema.Glifo(g, f[3], letraIcono, rIco, tinta);
                // Título y explicación
                // El texto no se mete debajo del control de la derecha
                int reserva = id == "buscador" ? 240 : id == "dormir" ? 200 : id == "geminiapi" ? 110 : id == "borrar" ? 80 : 52;
                int anchoTexto = dentroDer - Tema.P(reserva) - Tema.P(10) - xTexto;
                TextRenderer.DrawText(g, f[1], letraFila, new Rectangle(xTexto, y + Tema.P(5), anchoTexto, Tema.P(20)), Tema.Texto,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, f[2], Tema.LetraPeq, new Rectangle(xTexto, y + Tema.P(24), anchoTexto, Tema.P(17)), Tema.Suave,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                if (id == "oscuro" || id == "circulo" || id == "bloquear" || id == "videos" || id == "iman" || id == "congelar" || id == "contrasenas" || id == "gemini" || id == "localhost")
                {
                    bool on = id == "oscuro" ? Config.Oscuro : id == "circulo" ? Config.Circulo : id == "bloquear" ? Config.Bloquear : id == "videos" ? Config.Videos : id == "iman" ? Config.Iman : id == "congelar" ? Config.Congelar : id == "gemini" ? Config.Gemini : id == "localhost" ? Config.AbrirLocalhost : Config.Contrasenas;
                    var r = new Rectangle(dentroDer - Tema.P(40), y + (fila - Tema.P(22)) / 2, Tema.P(40), Tema.P(22));
                    Interruptor(g, r, on, encima == id);
                    zonas.Add(Tuple.Create(rFila, id)); // toda la fila es pulsable
                }
                else if (id == "buscador") Selector(g, dentroDer, y, fila, Buscadores, Config.Buscador, "bus:", 240);
                else if (id == "dormir") Selector(g, dentroDer, y, fila, TiemposDormir, Config.Dormir.ToString(), "dor:", 200);
                else if (id == "borrar") BotonBorrar(g, dentroDer, y, fila);
                else if (id == "extensiones") Flecha(g, dentroDer, y, fila, rFila, "extensiones");
                else if (id == "discord") Flecha(g, dentroDer, y, fila, rFila, "discord");
                else if (id == "vercontrasenas") Flecha(g, dentroDer, y, fila, rFila, "vercontrasenas");
                else if (id == "tutorial") Flecha(g, dentroDer, y, fila, rFila, "tutorial");
                else if (id == "geminiapi") BotonGestionar(g, dentroDer, y, fila, "geminiapi", ClaveApi.Hay ? "Quitar clave" : "Poner clave");
            }
            i = fin;
        }
    }

    // Rectángulo con solo las esquinas de arriba y/o de abajo redondeadas
    static GraphicsPath RedondoParcial(Rectangle r, float radio, bool arriba, bool abajo)
    {
        var p = new GraphicsPath();
        float d = radio * 2;
        if (arriba) { p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); }
        else { p.AddLine(r.X, r.Y, r.Right, r.Y); }
        if (abajo) { p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); }
        else { p.AddLine(r.Right, r.Bottom, r.X, r.Bottom); }
        p.CloseFigure();
        return p;
    }

    // Filas que abren otra pantalla: una flecha ">" a la derecha y toda la fila pulsable
    void Flecha(Graphics g, int der, int y, int fila, Rectangle rFila, string zona)
    {
        var r = new Rectangle(der - Tema.P(20), y + (fila - Tema.P(20)) / 2, Tema.P(20), Tema.P(20));
        Tema.Glifo(g, "\uE76C", Tema.IconosPeq, r, Tema.Suave);
        zonas.Add(Tuple.Create(rFila, zona));
    }

    void Selector(Graphics g, int der, int y, int fila, string[][] opciones, string elegida, string prefijo, int anchoDip)
    {
        var Buscadores = opciones;
        int sw = Tema.P(anchoDip), sh = Tema.P(30);
        var r = new Rectangle(der - sw, y + (fila - sh) / 2, sw, sh);
        using (var path = Tema.Redondo(r, sh / 2f, false))
        using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
        int ancho = sw / Buscadores.Length;
        for (int k = 0; k < Buscadores.Length; k++)
        {
            var rs = new Rectangle(r.X + k * ancho, r.Y, ancho, sh);
            var ri = Rectangle.Inflate(rs, -Tema.P(3), -Tema.P(3));
            bool sel = elegida == Buscadores[k][0];
            using (var path = Tema.Redondo(ri, ri.Height / 2f, false))
            {
                if (sel)
                {
                    using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
                    using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
                }
                else if (encima == prefijo + Buscadores[k][0])
                    using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            }
            TextRenderer.DrawText(g, Buscadores[k][1], Tema.LetraPeq, rs, sel ? Tema.Texto : Tema.Suave,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            zonas.Add(Tuple.Create(rs, prefijo + Buscadores[k][0]));
        }
    }

    void BotonGestionar(Graphics g, int der, int y, int fila, string zona, string texto)
    {
        int bw = TextRenderer.MeasureText(texto, Tema.LetraPeq).Width + Tema.P(28), bh = Tema.P(30);
        var r = new Rectangle(der - bw, y + (fila - bh) / 2, bw, bh);
        using (var path = Tema.Redondo(r, bh / 2f, false))
        {
            using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
            if (encima == zona) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, texto, Tema.LetraPeq, r, Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        zonas.Add(Tuple.Create(new Rectangle(r.X - Tema.P(300), y, r.Right - r.X + Tema.P(300), fila), zona));
    }

    void BotonBorrar(Graphics g, int der, int y, int fila)
    {
        string texto = pasoBorrar == 0 ? "Borrar" : pasoBorrar == 1 ? "¿Seguro? Pulsa otra vez" : "Borrado ✓";
        int bw = TextRenderer.MeasureText(texto, Tema.LetraPeq).Width + Tema.P(28), bh = Tema.P(30);
        var r = new Rectangle(der - bw, y + (fila - bh) / 2, bw, bh);
        Color fondoBoton = pasoBorrar == 1 ? Tema.Rojo : Tema.Direccion;
        using (var path = Tema.Redondo(r, bh / 2f, false))
        {
            using (var b = new SolidBrush(fondoBoton)) g.FillPath(b, path);
            if (encima == "borrar" && pasoBorrar == 0) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
        }
        TextRenderer.DrawText(g, texto, Tema.LetraPeq, r, pasoBorrar == 1 ? Color.White : Tema.Texto,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (pasoBorrar < 2) zonas.Add(Tuple.Create(r, "borrar"));
    }

    static void Interruptor(Graphics g, Rectangle r, bool on, bool encima)
    {
        using (var path = Tema.Redondo(r, r.Height / 2f, false))
        {
            using (var b = new SolidBrush(on ? Acento : Tema.Direccion)) g.FillPath(b, path);
            if (!on) using (var p = new Pen(encima ? Tema.Suave : Tema.BordeCaja)) g.DrawPath(p, path);
        }
        int d = r.Height - Tema.P(8);
        int x = on ? r.Right - Tema.P(4) - d : r.X + Tema.P(4);
        using (var b = new SolidBrush(on ? (Tema.Oscuro ? Color.FromArgb(32, 32, 32) : Color.White) : Tema.Suave)) g.FillEllipse(b, x, r.Y + Tema.P(4), d, d);
    }
}
