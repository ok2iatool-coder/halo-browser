using System;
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

    static readonly string[][] Filas = {
        new[] { "oscuro", "Modo oscuro", "También en las webs que lo admiten" },
        new[] { "buscador", "Buscador", "El que se usa al escribir en la caja" },
        new[] { "bloquear", "Bloquear anuncios", "Carga más rápido y gasta menos" },
        new[] { "congelar", "Congelar pestañas sin usar", "Tras 5 minutos, si no están sonando" },
        new[] { "contrasenas", "Guardar contraseñas", "Te ofrece guardarlas y las rellena sola" },
        new[] { "vercontrasenas", "Ver contraseñas", "Protegidas con el PIN de tu perfil" },
        new[] { "gemini", "Preguntas a Gemini", "Si escribes una pregunta, responde Gemini" },
        new[] { "geminiapi", "Clave de la API de Gemini", "Opcional: respuestas más rápidas y estables" },
        new[] { "localhost", "Abrir los localhost de Claude", "Cuando Claude arranca un servidor, se abre solo" },
        new[] { "extensiones", "Extensiones", "Añade extensiones de la Chrome Web Store" },
        new[] { "borrar", "Borrar datos de navegación", "Cookies, historial y caché" } };

    public PanelAjustes(Ventana ventana)
    {
        v = ventana;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Dock = DockStyle.Fill;
    }

    public void Reiniciar() { pasoBorrar = 0; encima = null; Invalidate(); }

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
        if (z == "oscuro") v.CambiarTema(!Config.Oscuro);
        else if (z == "bloquear") { Config.Bloquear = !Config.Bloquear; Config.Guardar(); }
        else if (z == "congelar") { Config.Congelar = !Config.Congelar; Config.Guardar(); }
        else if (z == "localhost") { Config.AbrirLocalhost = !Config.AbrirLocalhost; Config.Guardar(); }
        else if (z == "extensiones") { v.AbrirExtensiones(); return; }
        else if (z == "vercontrasenas") { v.AbrirContrasenas(); return; }
        else if (z == "geminiapi") { if (ClaveApi.Hay) ClaveApi.Quitar(); else v.PonerClaveGemini(); }
        else if (z == "gemini") { Config.Gemini = !Config.Gemini; Config.Guardar(); }
        else if (z == "contrasenas") { Config.Contrasenas = !Config.Contrasenas; Config.Guardar(); v.AplicarContrasenas(); }
        else if (z.StartsWith("bus:")) { Config.Buscador = z.Substring(4); Config.Guardar(); }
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
        using (var b = new SolidBrush(Tema.Inicio)) g.FillRectangle(b, ClientRectangle);
        Tema.PintarFondo(g, Size, ref fondo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        zonas.Clear();

        // Tarjeta centrada
        int fila = Tema.P(45), cab = Tema.P(62);
        int w = Math.Min(Tema.P(480), Width - Tema.P(40)), h = cab + fila * Filas.Length + Tema.P(10);
        rTarjeta = new Rectangle((Width - w) / 2, Math.Max(Tema.P(20), (Height - h) / 2 - Tema.P(30)), w, h);
        float radio = Tema.P(18);
        Tema.PintarSombra(g, rTarjeta, radio);
        using (var path = Tema.Redondo(rTarjeta, radio, false))
        {
            using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
            using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
        }

        int x = rTarjeta.X + Tema.P(24), der = rTarjeta.Right - Tema.P(24);
        TextRenderer.DrawText(g, "Configuración", Tema.LetraTitulo, new Rectangle(x, rTarjeta.Y, w, cab), Tema.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        var rCerrar = new Rectangle(rTarjeta.Right - Tema.P(52), rTarjeta.Y + (cab - Tema.P(34)) / 2, Tema.P(34), Tema.P(34));
        if (encima == "cerrar") Tema.Circulo(g, rCerrar, rCerrar.Width, Tema.Hover);
        Tema.Glifo(g, "", Tema.IconosPeq, rCerrar, Tema.Icono);
        zonas.Add(Tuple.Create(rCerrar, "cerrar"));

        for (int i = 0; i < Filas.Length; i++)
        {
            int y = rTarjeta.Y + cab + i * fila;
            string id = Filas[i][0];
            using (var p = new Pen(Tema.Linea)) g.DrawLine(p, x, y, der, y);
            TextRenderer.DrawText(g, Filas[i][1], Tema.Letra, new Rectangle(x, y + Tema.P(4), w, Tema.P(22)), Tema.Texto, TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, Filas[i][2], Tema.LetraPeq, new Rectangle(x, y + Tema.P(24), w, Tema.P(18)), Tema.Suave, TextFormatFlags.SingleLine);

            if (id == "oscuro" || id == "bloquear" || id == "congelar" || id == "contrasenas" || id == "gemini" || id == "localhost")
            {
                bool on = id == "oscuro" ? Config.Oscuro : id == "bloquear" ? Config.Bloquear : id == "congelar" ? Config.Congelar : id == "gemini" ? Config.Gemini : id == "localhost" ? Config.AbrirLocalhost : Config.Contrasenas;
                var r = new Rectangle(der - Tema.P(44), y + (fila - Tema.P(24)) / 2, Tema.P(44), Tema.P(24));
                Interruptor(g, r, on, encima == id);
                zonas.Add(Tuple.Create(new Rectangle(x, y, der - x, fila), id)); // toda la fila es pulsable
            }
            else if (id == "buscador") Selector(g, der, y, fila);
            else if (id == "borrar") BotonBorrar(g, der, y, fila);
            else if (id == "extensiones") BotonGestionar(g, der, y, fila, "extensiones", "Gestionar");
            else if (id == "vercontrasenas") BotonGestionar(g, der, y, fila, "vercontrasenas", "Ver");
            else if (id == "geminiapi") BotonGestionar(g, der, y, fila, "geminiapi", ClaveApi.Hay ? "Quitar clave" : "Poner clave");
        }
    }

    void Selector(Graphics g, int der, int y, int fila)
    {
        int sw = Tema.P(252), sh = Tema.P(34);
        var r = new Rectangle(der - sw, y + (fila - sh) / 2, sw, sh);
        using (var path = Tema.Redondo(r, sh / 2f, false))
        using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
        int ancho = sw / Buscadores.Length;
        for (int k = 0; k < Buscadores.Length; k++)
        {
            var rs = new Rectangle(r.X + k * ancho, r.Y, ancho, sh);
            var ri = Rectangle.Inflate(rs, -Tema.P(3), -Tema.P(3));
            bool sel = Config.Buscador == Buscadores[k][0];
            using (var path = Tema.Redondo(ri, ri.Height / 2f, false))
            {
                if (sel)
                {
                    using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
                    using (var p = new Pen(Tema.BordeCaja)) g.DrawPath(p, path);
                }
                else if (encima == "bus:" + Buscadores[k][0])
                    using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
            }
            TextRenderer.DrawText(g, Buscadores[k][1], Tema.LetraPeq, rs, sel ? Tema.Texto : Tema.Suave,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            zonas.Add(Tuple.Create(rs, "bus:" + Buscadores[k][0]));
        }
    }

    void BotonGestionar(Graphics g, int der, int y, int fila, string zona, string texto)
    {
        int bw = TextRenderer.MeasureText(texto, Tema.LetraPeq).Width + Tema.P(30), bh = Tema.P(34);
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
        int bw = TextRenderer.MeasureText(texto, Tema.LetraPeq).Width + Tema.P(30), bh = Tema.P(34);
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
            using (var b = new SolidBrush(on ? Tema.Icono : Tema.Direccion)) g.FillPath(b, path);
            if (!on) using (var p = new Pen(encima ? Tema.Suave : Tema.BordeCaja)) g.DrawPath(p, path);
        }
        int d = r.Height - Tema.P(8);
        int x = on ? r.Right - Tema.P(4) - d : r.X + Tema.P(4);
        using (var b = new SolidBrush(on ? Tema.Caja : Tema.Suave)) g.FillEllipse(b, x, r.Y + Tema.P(4), d, d);
    }
}
