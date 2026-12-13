using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// ───────────────────────── Contraseñas guardadas por el motor ─────────────────────────
// El motor las guarda en "Login Data" (una base SQLite) cifradas con una clave que solo tu usuario de Windows puede abrir.
// Mientras el motor está en marcha ese archivo está bloqueado, así que se toma una copia al arrancar el navegador.
class Clave
{
    public string Sitio, Usuario, Contrasena;
}

static class Claves
{
    static readonly Dictionary<string, byte[]> copias = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    static string estadoLocal;

    // Antes de arrancar el motor: copia "Local State" y el "Login Data" de cada perfil
    public static void Copiar(string carpetaMotor)
    {
        try
        {
            string ls = Path.Combine(carpetaMotor, "Local State");
            if (File.Exists(ls)) estadoLocal = File.ReadAllText(ls);
            if (!Directory.Exists(carpetaMotor)) return;
            foreach (var d in Directory.GetDirectories(carpetaMotor))
            {
                string n = Path.GetFileName(d);
                if (n != "Default" && !n.StartsWith("WV2Profile_")) continue;
                string f = Path.Combine(d, "Login Data");
                try { if (File.Exists(f)) copias[n] = File.ReadAllBytes(f); } catch { }
            }
        }
        catch { }
    }

    // carpetaPerfil = "Default" o "WV2Profile_xxx". Devuelve null si no hay copia (el motor ya estaba abierto al arrancar).
    public static List<Clave> Leer(string carpetaPerfil)
    {
        byte[] db;
        if (!copias.TryGetValue(carpetaPerfil, out db)) return null;
        byte[] clave = ClaveMaestra();
        string tmp = Path.Combine(Path.GetTempPath(), "nav_" + Guid.NewGuid().ToString("N") + ".db");
        var r = new List<Clave>();
        try
        {
            File.WriteAllBytes(tmp, db);
            foreach (var fila in Sqlite.Consulta(tmp, "SELECT origin_url, username_value, password_value FROM logins WHERE blacklisted_by_user = 0"))
            {
                string pass = Descifrar((byte[])fila[2], clave);
                if (pass == null) continue;
                r.Add(new Clave { Sitio = (string)fila[0] ?? "", Usuario = (string)fila[1] ?? "", Contrasena = pass });
            }
        }
        finally { try { File.Delete(tmp); } catch { } }
        return r.OrderBy(x => Sitio(x.Sitio)).ThenBy(x => x.Usuario).ToList();
    }

    public static string Sitio(string url)
    {
        try { var h = new Uri(url).Host; return h.StartsWith("www.") ? h.Substring(4) : h; } catch { return url; }
    }

    static byte[] ClaveMaestra()
    {
        if (estadoLocal == null) return null;
        var m = Regex.Match(estadoLocal, "\"encrypted_key\"\\s*:\\s*\"([^\"]+)\"");
        if (!m.Success) return null;
        var b = Convert.FromBase64String(m.Groups[1].Value);
        if (b.Length < 5 || Encoding.ASCII.GetString(b, 0, 5) != "DPAPI") return null;
        return ProtectedData.Unprotect(b.Skip(5).ToArray(), null, DataProtectionScope.CurrentUser);
    }

    public static string Descifrar(byte[] v, byte[] clave)
    {
        if (v == null || v.Length == 0) return "";
        try
        {
            if (v.Length > 3 && v[0] == 'v' && v[1] == '1' && (v[2] == '0' || v[2] == '1'))
            {
                if (clave == null || v.Length < 3 + 12 + 16) return null;
                var nonce = new byte[12]; Buffer.BlockCopy(v, 3, nonce, 0, 12);
                int n = v.Length - 3 - 12 - 16;
                var datos = new byte[n]; Buffer.BlockCopy(v, 15, datos, 0, n);
                var tag = new byte[16]; Buffer.BlockCopy(v, v.Length - 16, tag, 0, 16);
                var plano = AesGcm.Descifrar(clave, nonce, datos, tag);
                return plano == null ? null : Encoding.UTF8.GetString(plano);
            }
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(v, null, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }
}

// AES-256-GCM con la API de Windows (bcrypt.dll): .NET Framework no lo trae
static class AesGcm
{
    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern uint BCryptOpenAlgorithmProvider(out IntPtr h, string alg, string impl, uint flags);
    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern uint BCryptSetProperty(IntPtr h, string prop, byte[] input, int size, uint flags);
    [DllImport("bcrypt.dll")] static extern uint BCryptGenerateSymmetricKey(IntPtr alg, out IntPtr key, IntPtr obj, int objSize, byte[] secret, int secretLen, uint flags);
    [DllImport("bcrypt.dll")] static extern uint BCryptDecrypt(IntPtr key, byte[] input, int inLen, ref Info info, byte[] iv, int ivLen, byte[] output, int outLen, out int result, uint flags);
    [DllImport("bcrypt.dll")] static extern uint BCryptDestroyKey(IntPtr key);
    [DllImport("bcrypt.dll")] static extern uint BCryptCloseAlgorithmProvider(IntPtr h, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    struct Info
    {
        public int cbSize, dwInfoVersion;
        public IntPtr pbNonce; public int cbNonce;
        public IntPtr pbAuthData; public int cbAuthData;
        public IntPtr pbTag; public int cbTag;
        public IntPtr pbMacContext; public int cbMacContext;
        public int cbAAD; public long cbData; public int dwFlags;
    }

    public static byte[] Descifrar(byte[] clave, byte[] nonce, byte[] datos, byte[] tag)
    {
        IntPtr alg, key = IntPtr.Zero;
        if (BCryptOpenAlgorithmProvider(out alg, "AES", null, 0) != 0) return null;
        var hn = GCHandle.Alloc(nonce, GCHandleType.Pinned);
        var ht = GCHandle.Alloc(tag, GCHandleType.Pinned);
        try
        {
            if (BCryptSetProperty(alg, "ChainingMode", Encoding.Unicode.GetBytes("ChainingModeGCM\0"), 32, 0) != 0) return null;
            if (BCryptGenerateSymmetricKey(alg, out key, IntPtr.Zero, 0, clave, clave.Length, 0) != 0) return null;
            var info = new Info
            {
                cbSize = Marshal.SizeOf(typeof(Info)), dwInfoVersion = 1,
                pbNonce = hn.AddrOfPinnedObject(), cbNonce = nonce.Length,
                pbTag = ht.AddrOfPinnedObject(), cbTag = tag.Length
            };
            var salida = new byte[datos.Length];
            int n;
            if (BCryptDecrypt(key, datos, datos.Length, ref info, null, 0, salida, salida.Length, out n, 0) != 0) return null;
            if (n != salida.Length) Array.Resize(ref salida, n);
            return salida;
        }
        finally
        {
            hn.Free(); ht.Free();
            if (key != IntPtr.Zero) BCryptDestroyKey(key);
            BCryptCloseAlgorithmProvider(alg, 0);
        }
    }

#if PRUEBA
    [DllImport("bcrypt.dll")] static extern uint BCryptEncrypt(IntPtr key, byte[] input, int inLen, ref Info info, byte[] iv, int ivLen, byte[] output, int outLen, out int result, uint flags);
    public static byte[] Cifrar(byte[] clave, byte[] nonce, byte[] datos, byte[] tag)
    {
        IntPtr alg, key;
        BCryptOpenAlgorithmProvider(out alg, "AES", null, 0);
        BCryptSetProperty(alg, "ChainingMode", Encoding.Unicode.GetBytes("ChainingModeGCM\0"), 32, 0);
        BCryptGenerateSymmetricKey(alg, out key, IntPtr.Zero, 0, clave, clave.Length, 0);
        var hn = GCHandle.Alloc(nonce, GCHandleType.Pinned); var ht = GCHandle.Alloc(tag, GCHandleType.Pinned);
        var info = new Info { cbSize = Marshal.SizeOf(typeof(Info)), dwInfoVersion = 1, pbNonce = hn.AddrOfPinnedObject(), cbNonce = 12, pbTag = ht.AddrOfPinnedObject(), cbTag = 16 };
        var salida = new byte[datos.Length]; int n;
        BCryptEncrypt(key, datos, datos.Length, ref info, null, 0, salida, salida.Length, out n, 0);
        hn.Free(); ht.Free(); BCryptDestroyKey(key); BCryptCloseAlgorithmProvider(alg, 0);
        return salida;
    }
#endif
}

// Lectura de SQLite con la librería que trae Windows (winsqlite3.dll)
static class Sqlite
{
    [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] nombre, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr stmt, IntPtr cola);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_column_type(IntPtr stmt, int i);
    [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int i);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_column_bytes(IntPtr stmt, int i);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll")] public static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr cb, IntPtr arg, IntPtr err);

    static byte[] U8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

    // Cada fila: texto → string, blob → byte[]
    public static List<object[]> Consulta(string archivo, string sql)
    {
        var r = new List<object[]>();
        IntPtr db, st;
        if (sqlite3_open_v2(U8(archivo), out db, 1 /* SOLO LECTURA */, IntPtr.Zero) != 0) { sqlite3_close(db); return r; }
        try
        {
            if (sqlite3_prepare_v2(db, U8(sql), -1, out st, IntPtr.Zero) != 0) return r;
            try
            {
                while (sqlite3_step(st) == 100 /* SQLITE_ROW */)
                {
                    int n = sqlite3_column_count(st);
                    var fila = new object[n];
                    for (int i = 0; i < n; i++)
                    {
                        int tipo = sqlite3_column_type(st, i), len = sqlite3_column_bytes(st, i);
                        IntPtr p = sqlite3_column_blob(st, i);
                        var b = new byte[len];
                        if (len > 0 && p != IntPtr.Zero) Marshal.Copy(p, b, 0, len);
                        fila[i] = tipo == 4 /* BLOB */ ? (object)b : tipo == 5 /* NULL */ ? null : Encoding.UTF8.GetString(b);
                    }
                    r.Add(fila);
                }
            }
            finally { sqlite3_finalize(st); }
        }
        finally { sqlite3_close(db); }
        return r;
    }

#if PRUEBA
    public static void Ejecutar(string archivo, string sql)
    {
        IntPtr db; sqlite3_open_v2(U8(archivo), out db, 2 | 4, IntPtr.Zero);
        sqlite3_exec(db, U8(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        sqlite3_close(db);
    }
#endif
}

// ───────────────────────── Pantalla "Contraseñas": primero el PIN del perfil, luego la lista ─────────────────────────
class PanelContrasenas : PanelTarjeta
{
    readonly TextBox pin = new TextBox();      // fuera de la vista: recoge las teclas del PIN
    readonly TextBox busca = new TextBox();
    List<Clave> lista;                          // null = aún no se ha puesto el PIN
    readonly HashSet<int> visibles = new HashSet<int>();
    string error, aviso;
    int fallos, desplazamiento, altoTotal;
    DateTime esperaHasta = DateTime.MinValue;
    Rectangle rLista, rBusca;
    readonly Timer reloj = new Timer { Interval = 1000 };

    int AltoFila { get { return Tema.P(54); } }

    public PanelContrasenas(Ventana ventana) : base(ventana)
    {
        pin.MaxLength = 8;
        pin.ShortcutsEnabled = false;
        pin.SetBounds(-2000, -2000, 50, 20);
        Controls.Add(pin);
        pin.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && e.KeyChar != '\b') e.Handled = true; };
        pin.TextChanged += (s, e) => { if (pin.Text.Length > 0) error = null; Invalidate(); };
        pin.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Comprobar(); } };
        PrepararTexto(busca);
        Tema.TextoGuia(busca, "Buscar web o usuario");
        busca.Visible = false;
        Controls.Add(busca);
        busca.TextChanged += (s, e) => { desplazamiento = 0; visibles.Clear(); Invalidate(); };
        busca.MouseWheel += (s, e) => Desplazar(e.Delta);
        reloj.Tick += (s, e) => { if (DateTime.Now >= esperaHasta) { reloj.Stop(); error = null; } Invalidate(); };
    }

    // Cada vez que se abre se vuelve a pedir el PIN
    public void Reiniciar()
    {
        lista = null; visibles.Clear(); error = null; aviso = null; desplazamiento = 0;
        pin.Text = ""; busca.Text = ""; busca.Visible = false;
        Invalidate();
    }

    public void Enfocar() { if (lista == null) pin.Focus(); else busca.Focus(); }

    public override void Recolorear() { PrepararTexto(busca); base.Recolorear(); }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); BeginInvoke((Action)Enfocar); }
    protected override void OnMouseWheel(MouseEventArgs e) { Desplazar(e.Delta); }

    void Desplazar(int delta)
    {
        if (lista == null) return;
        desplazamiento = Math.Max(0, Math.Min(Math.Max(0, altoTotal - rLista.Height), desplazamiento - delta / 2));
        Invalidate();
    }

    void Comprobar()
    {
        if (DateTime.Now < esperaHasta || pin.Text.Length < 4) return;
        var p = Perfiles.Activo;
        if (!Perfiles.Comprobar(p, pin.Text))
        {
            pin.Text = "";
            fallos++;
            if (fallos >= 5) { fallos = 0; esperaHasta = DateTime.Now.AddSeconds(30); reloj.Start(); }
            error = "PIN incorrecto";
            Invalidate();
            return;
        }
        fallos = 0;
        pin.Text = "";
        lista = Claves.Leer(v.CarpetaMotorPerfil(p.Id));
        if (lista == null) { aviso = "Cierra el navegador del todo y vuelve a abrirlo para ver tus contraseñas."; lista = new List<Clave>(); }
        busca.Visible = true;
        PerformLayout();
        Invalidate();
        busca.Focus();
    }

    List<Clave> Filtradas()
    {
        string q = busca.Text.Trim().ToLowerInvariant();
        return q.Length == 0 ? lista : lista.Where(x => x.Sitio.ToLowerInvariant().Contains(q) || x.Usuario.ToLowerInvariant().Contains(q)).ToList();
    }

    Rectangle Tarjeta()
    {
        int w = Math.Min(Tema.P(620), Width - Tema.P(40));
        int h = lista == null ? Tema.P(300) : Math.Min(Tema.P(560), Height - Tema.P(40));
        return new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var r = Tarjeta();
        rBusca = new Rectangle(r.X + Tema.P(24), r.Y + Tema.P(66) + Tema.P(26), r.Width - Tema.P(48), Tema.P(38));
        busca.SetBounds(rBusca.X + Tema.P(16), rBusca.Y + (rBusca.Height - busca.PreferredHeight) / 2, rBusca.Width - Tema.P(32), busca.PreferredHeight);
        rLista = new Rectangle(r.X + Tema.P(12), rBusca.Bottom + Tema.P(12), r.Width - Tema.P(24), r.Bottom - rBusca.Bottom - Tema.P(24));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = Tarjeta();
        int cab = PintarTarjeta(g, r, "Contraseñas");
        var p = Perfiles.Activo;
        int x = r.X + Tema.P(24), w = r.Width - Tema.P(48);

        if (p.Pin == null)
        {
            TextRenderer.DrawText(g, "Para ver tus contraseñas, este perfil (" + p.Nombre + ") necesita un PIN.", Tema.Letra,
                new Rectangle(x, r.Y + cab + Tema.P(20), w, Tema.P(50)), Tema.Texto, TextFormatFlags.WordBreak);
            Boton(g, "Poner PIN", "ponerpin", r.Right - Tema.P(24), r.Bottom - Tema.P(40), false);
            return;
        }

        if (lista == null)
        {
            TextRenderer.DrawText(g, "Pon el PIN de " + p.Nombre, Tema.Letra, new Rectangle(r.X, r.Y + cab + Tema.P(16), r.Width, Tema.P(24)), Tema.Texto,
                TextFormatFlags.HorizontalCenter);
            // Puntos del PIN
            int n = Math.Max(4, pin.Text.Length), d = Tema.P(14), sep = Tema.P(14);
            int total = n * d + (n - 1) * sep, x0 = r.X + (r.Width - total) / 2, y0 = r.Y + cab + Tema.P(70);
            for (int i = 0; i < n; i++)
            {
                var rp = new Rectangle(x0 + i * (d + sep), y0, d, d);
                if (i < pin.Text.Length) using (var b = new SolidBrush(Tema.Texto)) g.FillEllipse(b, rp);
                else using (var pen = new Pen(Tema.Suave, Tema.P(1.5f))) g.DrawEllipse(pen, rp);
            }
            string msg = DateTime.Now < esperaHasta ? "Demasiados intentos. Espera " + (int)Math.Ceiling((esperaHasta - DateTime.Now).TotalSeconds) + " s"
                : error ?? "Escribe el PIN y pulsa Enter";
            TextRenderer.DrawText(g, msg, Tema.LetraPeq, new Rectangle(r.X, y0 + Tema.P(40), r.Width, Tema.P(20)), error != null ? Tema.Rojo : Tema.Suave,
                TextFormatFlags.HorizontalCenter);
            Boton(g, "Entrar", "entrar", r.X + r.Width / 2 + Tema.P(40), r.Bottom - Tema.P(44), false);
            return;
        }

        CajaTexto(g, rBusca);
        var filas = Filtradas();
        altoTotal = filas.Count * AltoFila;
        var estado = g.Save();
        g.SetClip(rLista);
        if (filas.Count == 0)
            TextRenderer.DrawText(g, aviso ?? (lista.Count == 0 ? "No hay contraseñas guardadas en este perfil." : "No hay resultados."), Tema.Letra,
                new Rectangle(rLista.X, rLista.Y + Tema.P(20), rLista.Width, Tema.P(60)), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        for (int i = 0; i < filas.Count; i++)
        {
            int y = rLista.Y + i * AltoFila - desplazamiento;
            if (y + AltoFila < rLista.Y || y > rLista.Bottom) continue;
            var c = filas[i];
            int idx = lista.IndexOf(c);
            if (i > 0) using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, rLista.X + Tema.P(12), y, rLista.Right - Tema.P(12), y);
            int der = rLista.Right - Tema.P(12);
            var rc = Boton(g, "Copiar", "copiar:" + idx, der, y + AltoFila / 2, false);
            var rv = Boton(g, visibles.Contains(idx) ? "Ocultar" : "Ver", "ver:" + idx, rc.X - Tema.P(6), y + AltoFila / 2, false);
            int ancho = rv.X - rLista.X - Tema.P(24);
            TextRenderer.DrawText(g, Claves.Sitio(c.Sitio), Tema.Letra, new Rectangle(rLista.X + Tema.P(12), y + Tema.P(7), ancho / 2, Tema.P(22)), Tema.Texto,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, c.Usuario.Length > 0 ? c.Usuario : "(sin usuario)", Tema.LetraPeq, new Rectangle(rLista.X + Tema.P(12), y + Tema.P(29), ancho / 2, Tema.P(18)), Tema.Suave,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            string pass = visibles.Contains(idx) ? c.Contrasena : new string('•', Math.Min(12, Math.Max(8, c.Contrasena.Length)));
            TextRenderer.DrawText(g, pass, Tema.Letra, new Rectangle(rLista.X + Tema.P(12) + ancho / 2, y, ancho / 2, AltoFila), Tema.Texto,
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        g.Restore(estado);
        // Las zonas de botones fuera de la lista visible no cuentan
        zonas.RemoveAll(z => (z.Item2.StartsWith("ver:") || z.Item2.StartsWith("copiar:")) && !rLista.Contains(z.Item1.X + z.Item1.Width / 2, z.Item1.Y + z.Item1.Height / 2));
    }

    protected override void Pulsar(string zona, bool central)
    {
        if (zona == "ponerpin") { v.PonerPin(); return; }
        if (zona == "entrar") { Comprobar(); return; }
        if (lista == null) return;
        if (zona.StartsWith("ver:")) { int i = int.Parse(zona.Substring(4)); if (!visibles.Remove(i)) visibles.Add(i); }
        else if (zona.StartsWith("copiar:"))
        {
            int i = int.Parse(zona.Substring(7));
            if (i < lista.Count) try { Clipboard.SetText(lista[i].Contrasena); } catch { }
        }
    }

    protected override void AlCerrar(string zona) { Reiniciar(); v.CerrarAjustes(); }
}
