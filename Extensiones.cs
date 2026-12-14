using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// ───────────────────────── Extensiones: instalar desde la Chrome Web Store o desde una carpeta ─────────────────────────
class Extension
{
    public string Id, Nombre, Carpeta, Pagina; // Pagina = ventana de la extensión (popup u opciones), si tiene
    public bool Activa;
    public Image Icono;
}

static class Extensiones
{
    static string Raiz(string datos) { return Path.Combine(datos, "extensiones"); }
    static string Indice(string datos) { return Path.Combine(Raiz(datos), "indice.txt"); }

    // id de la tienda: 32 letras de la a a la p (sirve el enlace entero o solo el id)
    public static string IdTienda(string texto)
    {
        var m = Regex.Match(texto ?? "", @"(?<![a-p])([a-p]{32})(?![a-p])");
        return m.Success ? m.Groups[1].Value : null;
    }

    static Dictionary<string, string> LeerIndice(string datos)
    {
        var d = new Dictionary<string, string>();
        try
        {
            foreach (var l in File.ReadAllLines(Indice(datos)))
            {
                var p = l.Split('\t');
                if (p.Length == 2) d[p[0]] = p[1];
            }
        }
        catch { }
        return d;
    }

    static void Apuntar(string datos, string id, string carpeta)
    {
        var d = LeerIndice(datos);
        d[id] = carpeta;
        Directory.CreateDirectory(Raiz(datos));
        File.WriteAllLines(Indice(datos), d.Select(kv => kv.Key + "\t" + kv.Value));
    }

    public static async Task<List<Extension>> Listar(CoreWebView2Profile perfil, string datos)
    {
        var indice = LeerIndice(datos);
        var lista = new List<Extension>();
        foreach (var e in await perfil.GetBrowserExtensionsAsync())
        {
            // Solo las que has añadido tú (el motor trae alguna interna de Microsoft que no se toca)
            string carpeta;
            if (!indice.TryGetValue(e.Id, out carpeta)) continue;
            var x = new Extension { Id = e.Id, Nombre = e.Name, Activa = e.IsEnabled };
            if (Directory.Exists(carpeta)) { x.Carpeta = carpeta; LeerManifiesto(x); }
            lista.Add(x);
        }
        return lista.OrderBy(x => x.Nombre).ToList();
    }

    // Del manifest.json: la página que abre su botón (o la de opciones) y el icono más grande
    static void LeerManifiesto(Extension x)
    {
        try
        {
            var m = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(x.Carpeta, "manifest.json")));
            foreach (var clave in new[] { "action", "browser_action", "page_action" })
            {
                object o; Dictionary<string, object> a;
                if (m.TryGetValue(clave, out o) && (a = o as Dictionary<string, object>) != null && a.ContainsKey("default_popup"))
                { x.Pagina = a["default_popup"] as string; break; }
            }
            if (x.Pagina == null)
            {
                object o;
                if (m.TryGetValue("options_page", out o)) x.Pagina = o as string;
                else if (m.TryGetValue("options_ui", out o) && o is Dictionary<string, object> && ((Dictionary<string, object>)o).ContainsKey("page"))
                    x.Pagina = ((Dictionary<string, object>)o)["page"] as string;
            }
            object iconos;
            if (m.TryGetValue("icons", out iconos) && iconos is Dictionary<string, object>)
            {
                var mejor = ((Dictionary<string, object>)iconos)
                    .Select(kv => { int t; int.TryParse(kv.Key, out t); return Tuple.Create(t, kv.Value as string); })
                    .Where(t => t.Item2 != null).OrderByDescending(t => t.Item1).FirstOrDefault();
                if (mejor != null)
                {
                    string f = Path.Combine(x.Carpeta, mejor.Item2.TrimStart('/').Replace('/', '\\'));
                    if (File.Exists(f)) using (var img = Image.FromFile(f)) x.Icono = new Bitmap(img, 64, 64);
                }
            }
        }
        catch { }
    }

    // Descarga la extensión de la Chrome Web Store, la descomprime y la añade al perfil
    public static async Task<string> InstalarDeTienda(CoreWebView2Profile perfil, string datos, string id)
    {
        string carpeta = Path.Combine(Raiz(datos), id);
        await Task.Run(() =>
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            byte[] crx;
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
                crx = wc.DownloadData("https://clients2.google.com/service/update2/crx?response=redirect&prodversion=131.0&acceptformat=crx2,crx3&x=id%3D" + id + "%26uc");
            }
            Descomprimir(crx, carpeta);
        });
        return await Añadir(perfil, datos, carpeta);
    }

    // Copia una carpeta de extensión (con manifest.json) a la carpeta del navegador y la añade
    public static async Task<string> InstalarDeCarpeta(CoreWebView2Profile perfil, string datos, string origen)
    {
        if (!File.Exists(Path.Combine(origen, "manifest.json"))) throw new Exception("Esa carpeta no tiene manifest.json");
        string carpeta = Path.Combine(Raiz(datos), "local-" + Path.GetFileName(origen.TrimEnd('\\')));
        await Task.Run(() =>
        {
            if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
            Copiar(origen, carpeta);
        });
        return await Añadir(perfil, datos, carpeta);
    }

    static async Task<string> Añadir(CoreWebView2Profile perfil, string datos, string carpeta)
    {
        var e = await perfil.AddBrowserExtensionAsync(carpeta);
        Apuntar(datos, e.Id, carpeta);
        return e.Name;
    }

    static void Copiar(string de, string a)
    {
        Directory.CreateDirectory(a);
        foreach (var f in Directory.GetFiles(de)) File.Copy(f, Path.Combine(a, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(de)) Copiar(d, Path.Combine(a, Path.GetFileName(d)));
    }

    // Un .crx es un zip con una cabecera delante: se salta la cabecera y se descomprime
    static void Descomprimir(byte[] crx, string carpeta)
    {
        if (crx.Length < 16 || crx[0] != 'C' || crx[1] != 'r' || crx[2] != '2' || crx[3] != '4')
            throw new Exception("La tienda no ha devuelto una extensión");
        int version = BitConverter.ToInt32(crx, 4), inicio;
        if (version == 3) inicio = 12 + BitConverter.ToInt32(crx, 8);
        else inicio = 16 + BitConverter.ToInt32(crx, 8) + BitConverter.ToInt32(crx, 12);
        if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        Directory.CreateDirectory(carpeta);
        using (var ms = new MemoryStream(crx, inicio, crx.Length - inicio))
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            string raiz = Path.GetFullPath(carpeta) + "\\";
            foreach (var e in zip.Entries)
            {
                string destino = Path.GetFullPath(Path.Combine(carpeta, e.FullName.Replace('/', '\\')));
                if (!destino.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) continue; // nada fuera de la carpeta
                if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(destino); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(destino));
                e.ExtractToFile(destino, true);
            }
        }
        // Chrome reserva los nombres que empiezan por "_" (salvo _locales): si se dejan, la extensión no carga
        foreach (var d in Directory.GetDirectories(carpeta))
            if (Path.GetFileName(d).StartsWith("_") && Path.GetFileName(d) != "_locales") Directory.Delete(d, true);
    }

    public static void BorrarCarpeta(string datos, string id, string carpeta)
    {
        try
        {
            if (carpeta != null && Path.GetFullPath(carpeta).StartsWith(Path.GetFullPath(Raiz(datos)), StringComparison.OrdinalIgnoreCase) && Directory.Exists(carpeta))
                Directory.Delete(carpeta, true);
            var d = LeerIndice(datos);
            if (d.Remove(id)) File.WriteAllLines(Indice(datos), d.Select(kv => kv.Key + "\t" + kv.Value));
        }
        catch { }
    }
}

// ───────────────────────── Pantalla de extensiones ─────────────────────────
class PanelExtensiones : PanelTarjeta
{
    readonly TextBox enlace = new TextBox();
    List<Extension> lista = new List<Extension>();
    string estado, borrarId;
    bool trabajando, cargada;

    public PanelExtensiones(Ventana ventana) : base(ventana)
    {
        PrepararTexto(enlace);
        Tema.TextoGuia(enlace, "Pega el enlace de la Chrome Web Store");
        Controls.Add(enlace);
        enlace.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DeTienda(); } };
    }

    public override void Recolorear() { PrepararTexto(enlace); base.Recolorear(); }

    public async void Reiniciar(string sugerencia)
    {
        borrarId = null; encima = null; estado = null;
        enlace.Text = Extensiones.IdTienda(sugerencia) != null ? sugerencia : "";
        cargada = false;
        Invalidate();
        await Recargar();
    }

    async Task Recargar()
    {
        try
        {
            var perfil = await v.PerfilMotor();
            lista = await Extensiones.Listar(perfil, v.Datos);
        }
        catch (Exception ex) { estado = "No se pudieron leer las extensiones: " + ex.Message; }
        cargada = true;
        Invalidate();
    }

    async void DeTienda()
    {
        if (trabajando) return;
        string id = Extensiones.IdTienda(enlace.Text);
        if (id == null) { estado = "Pega el enlace de una extensión de la Chrome Web Store"; Invalidate(); return; }
        await Trabajar("Instalando…", async p => "Instalada: " + await Extensiones.InstalarDeTienda(p, v.Datos, id));
        enlace.Text = "";
    }

    // Desde el botón "Añadir a Chrome" de la tienda (Hydrogen intercepta la descarga del paquete)
    public async void InstalarDeTienda(string id)
    {
        if (trabajando) return;
        await Trabajar("Instalando la extensión…", async p => "Instalada: " + await Extensiones.InstalarDeTienda(p, v.Datos, id));
    }

    async void DeCarpeta()
    {
        if (trabajando) return;
        string carpeta;
        using (var d = new FolderBrowserDialog { Description = "Elige la carpeta de la extensión (la que tiene manifest.json)" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            carpeta = d.SelectedPath;
        }
        await Trabajar("Instalando…", async p => "Instalada: " + await Extensiones.InstalarDeCarpeta(p, v.Datos, carpeta));
    }

    async Task Trabajar(string mensaje, Func<CoreWebView2Profile, Task<string>> accion)
    {
        trabajando = true; estado = mensaje; Invalidate();
        try { estado = await accion(await v.PerfilMotor()); }
        catch (Exception ex) { estado = "No se pudo: " + (ex.InnerException ?? ex).Message; }
        trabajando = false;
        await Recargar();
    }

    async Task Cambiar(Extension x, Func<CoreWebView2BrowserExtension, Task> accion)
    {
        try
        {
            var perfil = await v.PerfilMotor();
            var e = (await perfil.GetBrowserExtensionsAsync()).FirstOrDefault(y => y.Id == x.Id);
            if (e != null) await accion(e);
        }
        catch (Exception ex) { estado = "No se pudo: " + ex.Message; }
        await Recargar();
    }

    protected override async void Pulsar(string z, bool central)
    {
        if (central) return;
        if (!z.StartsWith("del:") && !z.StartsWith("quitar:")) borrarId = null;
        var x = z.Contains(":") ? lista.FirstOrDefault(e => e.Id == z.Substring(z.IndexOf(':') + 1)) : null;
        if (z == "anadir") DeTienda();
        else if (z == "carpeta") DeCarpeta();
        else if (z == "tienda") v.AbrirUrl("https://chromewebstore.google.com/", true);
        else if (x == null) return;
        else if (z.StartsWith("onoff:")) await Cambiar(x, e => e.EnableAsync(!x.Activa));
        else if (z.StartsWith("abrir:")) v.AbrirUrl("chrome-extension://" + x.Id + "/" + x.Pagina.TrimStart('/'), true);
        else if (z.StartsWith("del:")) borrarId = x.Id;
        else if (z.StartsWith("quitar:"))
        {
            borrarId = null;
            await Cambiar(x, e => e.RemoveAsync());
            Extensiones.BorrarCarpeta(v.Datos, x.Id, x.Carpeta);
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pe)
    {
        var g = pe.Graphics;
        if (Width <= 0 || Height <= 0) return;
        int fila = Tema.P(58), nota = Tema.P(30), pie = Tema.P(120);
        int filas = Math.Max(1, lista.Count);
        int w = Math.Min(Tema.P(560), Width - Tema.P(40));
        int h = Math.Min(Height - Tema.P(40), Tema.P(66) + nota + fila * filas + pie);
        var r = new Rectangle((Width - w) / 2, Math.Max(Tema.P(20), (Height - h) / 2 - Tema.P(20)), w, h);
        int cab = PintarTarjeta(g, r, "Extensiones");
        int x = r.X + Tema.P(24), der = r.Right - Tema.P(24);
        var izq = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        TextRenderer.DrawText(g, "Se añaden al perfil " + Perfiles.Activo.Nombre + ". Las que tienen ventana se abren con \"Abrir\".",
            Tema.LetraPeq, new Rectangle(x, r.Y + cab - Tema.P(14), der - x, nota), Tema.Suave, izq);
        int y = r.Y + cab + nota - Tema.P(6);
        int finLista = r.Bottom - pie;

        if (lista.Count == 0)
        {
            using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, y, der, y);
            TextRenderer.DrawText(g, cargada ? "Aún no tienes extensiones" : "Cargando…", Tema.Letra, new Rectangle(x, y, der - x, fila),
                Tema.Suave, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
            y += fila;
        }
        foreach (var e in lista)
        {
            if (y + fila > finLista) break;
            using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, y, der, y);
            int cy = y + fila / 2;
            var ri = new Rectangle(x, cy - Tema.P(16), Tema.P(32), Tema.P(32));
            if (e.Icono != null) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(e.Icono, ri); }
            else
            {
                using (var b = new SolidBrush(Tema.Direccion)) g.FillEllipse(b, ri);
                Tema.Glifo(g, "", Tema.Iconos, ri, Tema.Icono);
            }
            int borde = der;
            if (borrarId == e.Id) borde = Boton(g, "¿Quitar? Pulsa otra vez", "quitar:" + e.Id, borde, cy, true).X - Tema.P(8);
            else
            {
                var rd = new Rectangle(borde - Tema.P(34), cy - Tema.P(17), Tema.P(34), Tema.P(34));
                if (encima == "del:" + e.Id) Tema.Circulo(g, rd, rd.Width, Tema.Hover);
                Tema.Glifo(g, "", Tema.Iconos, rd, Tema.Suave);
                zonas.Add(Tuple.Create(rd, "del:" + e.Id));
                borde = rd.X - Tema.P(8);
                // Interruptor activar / desactivar
                var rs = new Rectangle(borde - Tema.P(44), cy - Tema.P(12), Tema.P(44), Tema.P(24));
                using (var path = Tema.Redondo(rs, rs.Height / 2f, false))
                {
                    using (var b = new SolidBrush(e.Activa ? Tema.Icono : Tema.Direccion)) g.FillPath(b, path);
                    if (!e.Activa) using (var p = new Pen(encima == "onoff:" + e.Id ? Tema.Suave : Tema.BordeCaja)) g.DrawPath(p, path);
                }
                int d = rs.Height - Tema.P(8), bx = e.Activa ? rs.Right - Tema.P(4) - d : rs.X + Tema.P(4);
                using (var b = new SolidBrush(e.Activa ? Tema.Caja : Tema.Suave)) g.FillEllipse(b, bx, rs.Y + Tema.P(4), d, d);
                zonas.Add(Tuple.Create(Rectangle.Inflate(rs, Tema.P(4), Tema.P(6)), "onoff:" + e.Id));
                borde = rs.X - Tema.P(10);
                if (e.Pagina != null && e.Activa) borde = Boton(g, "Abrir", "abrir:" + e.Id, borde, cy, false).X - Tema.P(8);
            }
            int tx = ri.Right + Tema.P(14);
            TextRenderer.DrawText(g, e.Nombre, Tema.Letra, new Rectangle(tx, y + Tema.P(10), borde - tx, Tema.P(22)), Tema.Texto, izq);
            TextRenderer.DrawText(g, e.Activa ? "Activada" : "Desactivada", Tema.LetraPeq, new Rectangle(tx, y + Tema.P(32), borde - tx, Tema.P(18)), Tema.Suave, izq);
            y += fila;
        }

        // Pie: añadir desde la tienda o desde una carpeta
        int py = finLista;
        using (var pen = new Pen(Tema.Linea)) g.DrawLine(pen, x, py, der, py);
        int cyp = py + Tema.P(32);
        int bx2 = Boton(g, trabajando ? "Instalando…" : "Añadir", "anadir", der, cyp, false).X - Tema.P(8);
        var rc = new Rectangle(x, cyp - Tema.P(17), bx2 - x, Tema.P(34));
        CajaTexto(g, rc);
        enlace.SetBounds(rc.X + Tema.P(16), rc.Y + (rc.Height - enlace.PreferredHeight) / 2, rc.Width - Tema.P(30), enlace.PreferredHeight);
        int cy2 = py + Tema.P(80);
        int ax = Boton(g, "Desde una carpeta…", "carpeta", der, cy2, false).X - Tema.P(8);
        ax = Boton(g, "Abrir la tienda", "tienda", ax, cy2, false).X - Tema.P(8);
        if (estado != null)
            TextRenderer.DrawText(g, estado, Tema.LetraPeq, new Rectangle(x, cy2 - Tema.P(10), ax - x - Tema.P(6), Tema.P(20)),
                estado.StartsWith("No ") ? Tema.Rojo : Tema.Suave, izq);
    }
}
