using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// ───────────────────────── Pantalla del PIN: entrar, crear un PIN y bienvenida ─────────────────────────
class PanelPin : PanelTarjeta
{
    readonly TextBox entrada = new TextBox(); // invisible a la vista: recoge las teclas
    string modo = "abrir";                    // "abrir", "crear" o "bienvenida"
    string perfilId, pista, primero, error;
    int paso, fallos, pasoOlvido;
    DateTime esperaHasta = DateTime.MinValue;
    readonly Timer cuenta = new Timer { Interval = 1000 };

    public PanelPin(Ventana ventana) : base(ventana)
    {
        entrada.MaxLength = 8;
        entrada.ShortcutsEnabled = false;
        entrada.SetBounds(-2000, -2000, 50, 20);
        Controls.Add(entrada);
        entrada.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && e.KeyChar != '\b') e.Handled = true; };
        entrada.TextChanged += (s, e) => { if (entrada.Text.Length > 0) error = null; Invalidate(); };
        entrada.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Enviar(); } };
        cuenta.Tick += (s, e) => { if (DateTime.Now >= esperaHasta) { cuenta.Stop(); error = null; } Invalidate(); };
    }

    public bool Creando { get { return modo != "abrir"; } }

    public void MostrarAbrir(string nombre)
    {
        modo = "abrir"; pista = nombre; Limpiar();
    }

    public void MostrarCrear(string id, bool bienvenida)
    {
        modo = bienvenida ? "bienvenida" : "crear"; perfilId = id; paso = 1; primero = null; Limpiar();
    }

    void Limpiar() { entrada.Text = ""; error = null; pasoOlvido = 0; encima = null; Invalidate(); }

    public void Enfocar() { entrada.Focus(); }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); entrada.Focus(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); entrada.Focus(); }

    // Pulsar fuera o la X: en "abrir" no se puede salir; al crear, se cancela
    protected override void AlCerrar(string zona) { if (Creando) Cancelar(); }

    public void Cancelar() { if (Creando) v.TerminarPin(false, modo == "bienvenida"); }

#if PRUEBA
    public void Escribir(string pin) { entrada.Text = pin; Enviar(); }
#endif

    void Enviar()
    {
        string pin = entrada.Text;
        if (modo == "abrir")
        {
            if (DateTime.Now < esperaHasta) return;
            if (pin.Length == 0) return;
            var p = Perfiles.Lista.FirstOrDefault(x => x.Pin != null && Perfiles.Comprobar(x, pin));
            entrada.Text = "";
            if (p != null) { fallos = 0; v.Desbloquear(p.Id); return; }
            fallos++;
            error = "PIN incorrecto";
            if (fallos >= 5) { fallos = 0; esperaHasta = DateTime.Now.AddSeconds(30); cuenta.Start(); }
        }
        else
        {
            if (pin.Length < 4) { error = "Usa entre 4 y 8 números"; Invalidate(); return; }
            entrada.Text = "";
            if (paso == 1) { primero = pin; paso = 2; error = null; }
            else if (pin != primero) { paso = 1; primero = null; error = "No coinciden. Escríbelo otra vez"; }
            else
            {
                var p = Perfiles.Lista.FirstOrDefault(x => x.Id == perfilId);
                if (p != null) Perfiles.PonerPin(p, pin);
                v.TerminarPin(true, modo == "bienvenida");
                return;
            }
        }
        Invalidate();
    }

    protected override void Pulsar(string z, bool central)
    {
        if (central) return;
        if (z != "olvido") pasoOlvido = 0;
        if (z == "enviar") Enviar();
        else if (z == "cancelar") Cancelar();
        else if (z.StartsWith("sinpin:")) v.Desbloquear(z.Substring(7));
        else if (z == "olvido")
        {
            if (pasoOlvido == 0) pasoOlvido = 1;
            else { pasoOlvido = 0; v.OlvidePin(); }
        }
        entrada.Focus();
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        var g = pe.Graphics;
        if (Width <= 0 || Height <= 0) return;
        var sinPin = modo == "abrir" ? Perfiles.Lista.Where(p => p.Pin == null).ToList() : new System.Collections.Generic.List<Perfil>();
        int w = Math.Min(Tema.P(420), Width - Tema.P(40));
        int h = Tema.P(380) + (sinPin.Count > 0 ? Tema.P(52) : 0);
        var r = new Rectangle((Width - w) / 2, Math.Max(Tema.P(20), (Height - h) / 2 - Tema.P(20)), w, h);
        PintarTarjeta(g, r, "", Creando);
        int cx = r.X + r.Width / 2, y = r.Y + Tema.P(34);

        // Icono: candado, o el avatar del perfil al crear su PIN
        var ri = new Rectangle(cx - Tema.P(28), y, Tema.P(56), Tema.P(56));
        var perfil = Perfiles.Lista.FirstOrDefault(p => p.Id == perfilId);
        if (Creando && perfil != null) PanelCuentas.Avatar(g, ri, perfil);
        else
        {
            using (var b = new SolidBrush(Tema.Direccion)) g.FillEllipse(b, ri);
            Tema.Glifo(g, "", Tema.IconosCaja, ri, Tema.Icono);
        }
        y = ri.Bottom + Tema.P(18);

        string titulo, sub;
        if (modo == "abrir")
        {
            titulo = "Introduce tu PIN";
            sub = pista != null ? "PIN de " + pista : "Entrarás en tu perfil con tus cuentas";
        }
        else
        {
            titulo = paso == 1 ? (modo == "bienvenida" ? "Bienvenido a Hydrogen" : "Elige un PIN") : "Repite el PIN";
            sub = paso == 1 ? "Elige un PIN de 4 a 8 números para entrar" + (perfil != null && modo == "crear" ? " en " + perfil.Nombre : "")
                            : "Para comprobar que es el mismo";
        }
        var centrado = TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, titulo, Tema.LetraTitulo, new Rectangle(r.X, y, r.Width, Tema.P(30)), Tema.Texto, centrado);
        TextRenderer.DrawText(g, sub, Tema.LetraPeq, new Rectangle(r.X + Tema.P(16), y + Tema.P(32), r.Width - Tema.P(32), Tema.P(20)), Tema.Suave, centrado);
        y += Tema.P(70);

        // Puntos del PIN
        int n = Math.Max(4, entrada.Text.Length), d = Tema.P(14), sep = Tema.P(16);
        int ancho = n * d + (n - 1) * sep;
        var caja = new Rectangle(cx - ancho / 2 - Tema.P(22), y, ancho + Tema.P(44), Tema.P(50));
        using (var path = Tema.Redondo(caja, caja.Height / 2f, false))
        {
            using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
            if (error != null) using (var p = new Pen(Tema.Rojo)) g.DrawPath(p, path);
        }
        for (int i = 0; i < n; i++)
        {
            var rd = new Rectangle(cx - ancho / 2 + i * (d + sep), y + (caja.Height - d) / 2, d, d);
            if (i < entrada.Text.Length) using (var b = new SolidBrush(Tema.Icono)) g.FillEllipse(b, rd);
            else using (var p = new Pen(Tema.Suave, Tema.P(1.5f))) g.DrawEllipse(p, rd);
        }
        y = caja.Bottom + Tema.P(10);

        string aviso = error;
        if (DateTime.Now < esperaHasta) aviso = "Demasiados intentos. Espera " + (int)Math.Ceiling((esperaHasta - DateTime.Now).TotalSeconds) + " s";
        if (aviso != null)
            TextRenderer.DrawText(g, aviso, Tema.LetraPeq, new Rectangle(r.X, y, r.Width, Tema.P(20)), Tema.Rojo, centrado);
        y += Tema.P(34);

        // Botones
        string principal = modo == "abrir" ? "Entrar" : paso == 1 ? "Siguiente" : "Guardar PIN";
        int cyb = y + Tema.P(17);
        if (Creando)
        {
            int wb = TextRenderer.MeasureText(principal, Tema.LetraPeq).Width + Tema.P(30);
            int wc = TextRenderer.MeasureText(modo == "bienvenida" ? "Ahora no" : "Cancelar", Tema.LetraPeq).Width + Tema.P(30);
            int x0 = cx - (wb + wc + Tema.P(10)) / 2;
            Boton(g, modo == "bienvenida" ? "Ahora no" : "Cancelar", "cancelar", x0 + wc, cyb, false);
            Boton(g, principal, "enviar", x0 + wc + Tema.P(10) + wb, cyb, false);
        }
        else
        {
            int wb = TextRenderer.MeasureText(principal, Tema.LetraPeq).Width + Tema.P(30);
            Boton(g, principal, "enviar", cx + wb / 2, cyb, false);
            y += Tema.P(50);
            // Perfiles sin PIN: se puede entrar en ellos directamente
            if (sinPin.Count > 0)
            {
                int x = cx;
                var textos = sinPin.Select(p => "Entrar en " + p.Nombre + " (sin PIN)").ToList();
                int total = textos.Sum(t => TextRenderer.MeasureText(t, Tema.LetraPeq).Width + Tema.P(30)) + (textos.Count - 1) * Tema.P(8);
                x = cx - total / 2;
                for (int i = 0; i < sinPin.Count; i++)
                {
                    int wt = TextRenderer.MeasureText(textos[i], Tema.LetraPeq).Width + Tema.P(30);
                    Boton(g, textos[i], "sinpin:" + sinPin[i].Id, x + wt, y + Tema.P(17), false);
                    x += wt + Tema.P(8);
                }
                y += Tema.P(52);
            }
            string olvido = pasoOlvido == 0 ? "¿Has olvidado el PIN?" : "Se cerrarán las sesiones de los perfiles con PIN. Pulsa otra vez";
            var ro = new Rectangle(r.X + Tema.P(16), y, r.Width - Tema.P(32), Tema.P(24));
            TextRenderer.DrawText(g, olvido, Tema.LetraPeq, ro, pasoOlvido == 1 ? Tema.Rojo : encima == "olvido" ? Tema.Texto : Tema.Suave, centrado);
            zonas.Add(Tuple.Create(ro, "olvido"));
        }
    }
}
