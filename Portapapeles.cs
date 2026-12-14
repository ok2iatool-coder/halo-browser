using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// ───────────────────────── Portapapeles de imágenes ─────────────────────────
// Cada imagen que copias en el navegador se guarda en datos\portapapeles (las últimas 60),
// para poder volver a copiarla más tarde aunque hayas copiado otra cosa después.
static class Portapapeles
{
    const int Maximo = 60;
    static string carpeta;
    static string ultimaHuella;
    public static bool IgnorarSiguiente; // al volver a copiar una de la lista, no se guarda otra vez
    public static event Action Cambio;

    public static void Iniciar(string datos) { carpeta = Path.Combine(datos, "portapapeles"); }

    public static List<string> Lista()
    {
        if (carpeta == null || !Directory.Exists(carpeta)) return new List<string>();
        return Directory.GetFiles(carpeta, "*.png").OrderByDescending(f => Path.GetFileName(f)).ToList();
    }

    // Se llama cuando cambia el portapapeles de Windows estando el navegador delante
    public static void Comprobar()
    {
        try
        {
            if (IgnorarSiguiente) { IgnorarSiguiente = false; return; }
            if (!Clipboard.ContainsImage()) return;
            using (var img = Clipboard.GetImage())
            {
                if (img == null) return;
                byte[] png;
                using (var ms = new MemoryStream()) { img.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
                string huella;
                using (var sha = SHA1.Create()) huella = BitConverter.ToString(sha.ComputeHash(png));
                if (huella == ultimaHuella) return;
                ultimaHuella = huella;
                Directory.CreateDirectory(carpeta);
                File.WriteAllBytes(Path.Combine(carpeta, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png"), png);
                foreach (var viejo in Lista().Skip(Maximo)) try { File.Delete(viejo); } catch { }
            }
            if (Cambio != null) Cambio();
        }
        catch { }
    }

    public static bool EsSuya(string archivo)
    {
        return carpeta != null && string.Equals(Path.GetDirectoryName(Path.GetFullPath(archivo)), Path.GetFullPath(carpeta), StringComparison.OrdinalIgnoreCase);
    }

    public static void Copiar(string archivo)
    {
        try
        {
            using (var img = Image.FromFile(archivo))
            using (var b = new Bitmap(img))
            {
                IgnorarSiguiente = true;
                Clipboard.SetImage(b);
            }
        }
        catch { IgnorarSiguiente = false; }
    }

    public static void Quitar(string archivo) { try { File.Delete(archivo); } catch { } if (Cambio != null) Cambio(); }

    public static void Vaciar() { foreach (var f in Lista()) try { File.Delete(f); } catch { } if (Cambio != null) Cambio(); }
}

// Pantalla con las imágenes copiadas: pulsar una la vuelve a copiar
class PanelPortapapeles : PanelTarjeta
{
    List<string> archivos = new List<string>();
    readonly Dictionary<string, Bitmap> miniaturas = new Dictionary<string, Bitmap>();
    int desplazamiento, altoTotal, pasoVaciar;
    string copiada;
    Rectangle rLista;

    public PanelPortapapeles(Ventana ventana) : base(ventana)
    {
        Portapapeles.Cambio += () => { if (Visible) Reiniciar(); };
    }

    public void Reiniciar()
    {
        archivos = Portapapeles.Lista();
        foreach (var k in miniaturas.Keys.Where(k => !archivos.Contains(k)).ToList()) { miniaturas[k].Dispose(); miniaturas.Remove(k); }
        pasoVaciar = 0; copiada = null;
        Invalidate();
    }

    Bitmap Miniatura(string f, int lado)
    {
        Bitmap b;
        if (miniaturas.TryGetValue(f, out b)) return b;
        try
        {
            using (var img = Image.FromFile(f))
            {
                float k = Math.Min(1f, Math.Min((float)lado / img.Width, (float)lado / img.Height));
                b = new Bitmap(Math.Max(1, (int)(img.Width * k)), Math.Max(1, (int)(img.Height * k)));
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
            }
        }
        catch { b = null; }
        miniaturas[f] = b;
        return b;
    }

    Rectangle Tarjeta()
    {
        int w = Math.Min(Tema.P(680), Width - Tema.P(40)), h = Math.Min(Tema.P(560), Height - Tema.P(40));
        return new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        desplazamiento = Math.Max(0, Math.Min(Math.Max(0, altoTotal - rLista.Height), desplazamiento - e.Delta / 2));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = Tarjeta();
        int cab = PintarTarjeta(g, r, "Portapapeles");
        int x = r.X + Tema.P(24), w = r.Width - Tema.P(48);
        TextRenderer.DrawText(g, copiada != null ? "Imagen copiada ✓  Ya puedes pegarla donde quieras." : "Las imágenes que copias se guardan aquí. Pulsa una para copiarla otra vez.",
            Tema.LetraPeq, new Rectangle(x, r.Y + cab - Tema.P(14), w, Tema.P(20)), copiada != null ? Tema.Texto : Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        rLista = new Rectangle(x, r.Y + cab + Tema.P(16), w, r.Bottom - Tema.P(64) - (r.Y + cab + Tema.P(16)));

        if (archivos.Count == 0)
        {
            TextRenderer.DrawText(g, "Todavía no has copiado ninguna imagen.\nEn una web: clic derecho sobre una imagen → Copiar imagen.", Tema.Letra,
                new Rectangle(rLista.X, rLista.Y + Tema.P(40), rLista.Width, Tema.P(60)), Tema.Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }
        else
        {
            int col = 4, sep = Tema.P(12), lado = (rLista.Width - sep * (col - 1)) / col;
            altoTotal = ((archivos.Count + col - 1) / col) * (lado + sep);
            desplazamiento = Math.Max(0, Math.Min(desplazamiento, Math.Max(0, altoTotal - rLista.Height)));
            var estado = g.Save();
            g.SetClip(rLista);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < archivos.Count; i++)
            {
                var c = new Rectangle(rLista.X + (i % col) * (lado + sep), rLista.Y + (i / col) * (lado + sep) - desplazamiento, lado, lado);
                if (c.Bottom < rLista.Y || c.Y > rLista.Bottom) continue;
                string f = archivos[i];
                bool sobre = encima == "img:" + i || encima == "quitar:" + i;
                using (var path = Tema.Redondo(c, Tema.P(12), false))
                {
                    using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
                    if (sobre || copiada == f) using (var p = new Pen(Tema.Texto, Tema.P(2))) g.DrawPath(p, path);
                }
                var mini = Miniatura(f, lado - Tema.P(16));
                if (mini != null) g.DrawImage(mini, c.X + (lado - mini.Width) / 2, c.Y + (lado - mini.Height) / 2, mini.Width, mini.Height);
                if (c.Y >= rLista.Y && c.Bottom <= rLista.Bottom + lado) zonas.Add(Tuple.Create(Rectangle.Intersect(c, rLista), "img:" + i));
                if (sobre)
                {
                    // Papelera en la esquina
                    var rq = new Rectangle(c.Right - Tema.P(34), c.Y + Tema.P(6), Tema.P(28), Tema.P(28));
                    using (var b = new SolidBrush(Color.FromArgb(220, Tema.Caja))) g.FillEllipse(b, rq);
                    Tema.Glifo(g, "", Tema.IconosPeq, rq, encima == "quitar:" + i ? Tema.Rojo : Tema.Icono);
                    if (rLista.Contains(rq)) zonas.Insert(0, Tuple.Create(rq, "quitar:" + i));
                }
            }
            g.Restore(estado);
            string tv = pasoVaciar == 1 ? "¿Seguro? Pulsa otra vez" : "Vaciar";
            Boton(g, tv, "vaciar", r.Right - Tema.P(24), r.Bottom - Tema.P(34), pasoVaciar == 1);
        }
        Boton(g, "Abrir carpeta", "carpeta", r.X + Tema.P(24) + TextRenderer.MeasureText("Abrir carpeta", Tema.LetraPeq).Width + Tema.P(30), r.Bottom - Tema.P(34), false);
    }

    protected override void Pulsar(string zona, bool central)
    {
        if (zona.StartsWith("img:"))
        {
            int i = int.Parse(zona.Substring(4));
            if (i < archivos.Count) { Portapapeles.Copiar(archivos[i]); copiada = archivos[i]; }
        }
        else if (zona.StartsWith("quitar:"))
        {
            int i = int.Parse(zona.Substring(7));
            if (i < archivos.Count) Portapapeles.Quitar(archivos[i]);
        }
        else if (zona == "vaciar")
        {
            if (pasoVaciar == 0) pasoVaciar = 1;
            else { Portapapeles.Vaciar(); pasoVaciar = 0; }
        }
        else if (zona == "carpeta")
        {
            var f = archivos.FirstOrDefault();
            string dir = f != null ? Path.GetDirectoryName(f) : null;
            if (dir != null && Directory.Exists(dir)) System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
        }
        if (zona != "vaciar") pasoVaciar = 0;
    }
}

// ───────────────────────── Adjuntar archivos (como Opera GX) ─────────────────────────
// Cuando una web abre "Subir archivo" (ChatGPT, Gmail…), en vez de ir directo al explorador
// sale un menú con las imágenes que has copiado y tus descargas recientes: un clic y se adjunta.
static class Adjuntar
{
    // Se inyecta en cada página antes que sus propios scripts
    public const string Script = @"(function(){
  if (window.top !== window || window.__haloAdjuntar) return;
  window.__haloAdjuntar = 1;
  var wv = window.chrome && window.chrome.webview; if (!wv) return;
  var pend = {}, sig = 0, ultimo = 0;
  function esArchivo(el){ return el && el.tagName === 'INPUT' && String(el.type).toLowerCase() === 'file'; }
  function pedir(inp){
    if (inp.disabled || inp.webkitdirectory) return false;
    var ahora = Date.now(); if (ahora - ultimo < 400) return true; ultimo = ahora;
    var id = ++sig; pend[id] = inp;
    wv.postMessage(JSON.stringify({ adjuntar: { id: id, accept: inp.accept || '', multiple: !!inp.multiple } }));
    return true;
  }
  var P = HTMLInputElement.prototype, clic = P.click, picker = P.showPicker;
  P.click = function(){ if (esArchivo(this) && pedir(this)) return; return clic.apply(this, arguments); };
  if (picker) P.showPicker = function(){ if (esArchivo(this) && pedir(this)) return; return picker.apply(this, arguments); };
  window.addEventListener('click', function(e){
    var t = e.composedPath ? e.composedPath()[0] : e.target;
    if (esArchivo(t) && !e.defaultPrevented && pedir(t)) e.preventDefault();
  }, true);
  // Los archivos llegan a trozos (así sirven también los grandes, como vídeos)
  var llegando = {};
  wv.addEventListener('message', function(e){
    var d = e.data; if (!d || d.halo !== 'adjuntar') return;
    var inp = pend[d.id]; if (!inp) return;
    var r = llegando[d.id] || (llegando[d.id] = { archivos: [], actual: null });
    if (d.archivo) { r.actual = { nombre: d.archivo.nombre, tipo: d.archivo.tipo, partes: [] }; return; }
    if (d.trozo !== undefined) {
      if (!r.actual) return;
      var bin = atob(d.trozo), u = new Uint8Array(bin.length);
      for (var i = 0; i < bin.length; i++) u[i] = bin.charCodeAt(i);
      r.actual.partes.push(u); return;
    }
    if (d.cerrar) { if (r.actual) r.archivos.push(new File(r.actual.partes, r.actual.nombre, { type: r.actual.tipo, lastModified: Date.now() })); r.actual = null; return; }
    if (!d.fin) return;
    delete pend[d.id]; delete llegando[d.id];
    if (!r.archivos.length) { inp.dispatchEvent(new Event('cancel', { bubbles: false })); return; }
    var dt = new DataTransfer();
    r.archivos.forEach(function(f){ dt.items.add(f); });
    inp.files = dt.files;
    inp.dispatchEvent(new Event('input', { bubbles: true }));
    inp.dispatchEvent(new Event('change', { bubbles: true }));
  });
})();";

    static readonly Dictionary<string, string> Tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
        {".png","image/png"},{".jpg","image/jpeg"},{".jpeg","image/jpeg"},{".gif","image/gif"},{".webp","image/webp"},{".bmp","image/bmp"},
        {".svg","image/svg+xml"},{".ico","image/x-icon"},{".heic","image/heic"},{".avif","image/avif"},
        {".pdf","application/pdf"},{".txt","text/plain"},{".csv","text/csv"},{".json","application/json"},{".html","text/html"},{".htm","text/html"},
        {".zip","application/zip"},{".rar","application/vnd.rar"},{".7z","application/x-7z-compressed"},
        {".doc","application/msword"},{".docx","application/vnd.openxmlformats-officedocument.wordprocessingml.document"},
        {".xls","application/vnd.ms-excel"},{".xlsx","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"},
        {".ppt","application/vnd.ms-powerpoint"},{".pptx","application/vnd.openxmlformats-officedocument.presentationml.presentation"},
        {".mp4","video/mp4"},{".webm","video/webm"},{".mov","video/quicktime"},{".mkv","video/x-matroska"},{".avi","video/x-msvideo"},
        {".mp3","audio/mpeg"},{".wav","audio/wav"},{".ogg","audio/ogg"},{".m4a","audio/mp4"},{".flac","audio/flac"},
    };
    public static readonly string[] Imagenes = { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp" };

    public static string Tipo(string archivo)
    {
        string t;
        return Tipos.TryGetValue(Path.GetExtension(archivo), out t) ? t : "application/octet-stream";
    }

    // ¿Admite la web este archivo? (atributo accept: "image/*", ".pdf", "image/png"…)
    public static bool Acepta(string archivo, string accept)
    {
        if (string.IsNullOrWhiteSpace(accept)) return true;
        string ext = Path.GetExtension(archivo).ToLowerInvariant(), tipo = Tipo(archivo);
        foreach (var crudo in accept.Split(','))
        {
            string a = crudo.Trim().ToLowerInvariant();
            if (a.Length == 0) continue;
            if (a == "*" || a == "*/*") return true;
            if (a.StartsWith(".")) { if (a == ext) return true; }
            else if (a.EndsWith("/*")) { if (tipo.StartsWith(a.Substring(0, a.Length - 1))) return true; }
            else if (a == tipo) return true;
        }
        return false;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr ruta);

    public static string CarpetaDescargas()
    {
        try
        {
            IntPtr p;
            if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0)
            {
                string s = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                if (Directory.Exists(s)) return s;
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    public static List<string> Descargas(string accept, int cuantas)
    {
        try
        {
            var dir = new DirectoryInfo(CarpetaDescargas());
            if (!dir.Exists) return new List<string>();
            var fuera = new[] { ".crdownload", ".tmp", ".partial", ".part", ".ini", ".lnk" };
            return dir.GetFiles()
                .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !fuera.Contains(f.Extension.ToLowerInvariant()))
                .Where(f => f.Length > 0 && Acepta(f.Name, accept))
                .OrderByDescending(f => f.LastWriteTime).Take(cuantas).Select(f => f.FullName).ToList();
        }
        catch { return new List<string>(); }
    }

    // Filtro del explorador de Windows a partir del accept de la web
    public static string Filtro(string accept)
    {
        if (string.IsNullOrWhiteSpace(accept)) return "Todos los archivos|*.*";
        var exts = new List<string>();
        foreach (var crudo in accept.Split(','))
        {
            string a = crudo.Trim().ToLowerInvariant();
            if (a.StartsWith(".")) exts.Add("*" + a);
            else if (a.EndsWith("/*") || a.Contains("/"))
                exts.AddRange(Tipos.Where(kv => a.EndsWith("/*") ? kv.Value.StartsWith(a.Substring(0, a.Length - 1)) : kv.Value == a).Select(kv => "*" + kv.Key));
        }
        exts = exts.Distinct().ToList();
        if (exts.Count == 0) return "Todos los archivos|*.*";
        return "Archivos admitidos|" + string.Join(";", exts) + "|Todos los archivos|*.*";
    }

    static DateTime ultimaVez;

    // La web pide un archivo: menú con las imágenes copiadas, descargas recientes y "Examinar"
    public static void Pedir(Form ventana, CoreWebView2 web, int id, string accept, bool multiple)
    {
        if ((DateTime.Now - ultimaVez).TotalMilliseconds < 500 || MenuAdjuntar.Abierto) return;
        ultimaVez = DateTime.Now;
        Portapapeles.Comprobar(); // la imagen que tengas copiada ahora mismo (aunque sea de otro programa)
        var copiadas = Acepta("x.png", accept) ? Portapapeles.Lista().Take(8).ToList() : new List<string>(); // se guardan en PNG
        var descargas = Descargas(accept, 5);
        Action<List<string>> enviar = archivos => Enviar(web, id, archivos);
        if (copiadas.Count == 0 && descargas.Count == 0) { Examinar(ventana, accept, multiple, enviar); return; }
        var m = new MenuAdjuntar(copiadas, descargas, archivo =>
        {
            if (archivo == null) enviar(null);
            else if (archivo == "") Examinar(ventana, accept, multiple, enviar);
            else enviar(new List<string> { archivo });
        });
        m.Show(ventana);
    }

    static void Examinar(Form ventana, string accept, bool multiple, Action<List<string>> enviar)
    {
        using (var d = new OpenFileDialog { Multiselect = multiple, Filter = Filtro(accept), Title = "Adjuntar archivo" })
            enviar(d.ShowDialog(ventana) == DialogResult.OK ? d.FileNames.ToList() : null);
    }

    // Los archivos se leen aparte (no congela el navegador) y se mandan a trozos de 3 MB:
    // así se puede adjuntar cualquier tamaño sin llenar la memoria
    static void Enviar(CoreWebView2 web, int id, List<string> archivos)
    {
        var ui = System.Threading.SynchronizationContext.Current;
        System.Threading.Tasks.Task.Run(() =>
        {
            var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            Action<Dictionary<string, object>> mandar = m =>
            {
                m["halo"] = "adjuntar"; m["id"] = id;
                string texto = json.Serialize(m);
                ui.Send(_ => { try { web.PostWebMessageAsJson(texto); } catch { } }, null);
            };
            if (archivos != null)
                foreach (var f in archivos)
                {
                    try
                    {
                        // Las del portapapeles se suben con un nombre normal, no con la fecha interna
                        string nombre = Path.GetFileName(f);
                        if (Portapapeles.EsSuya(f)) nombre = "imagen_" + Path.GetFileNameWithoutExtension(f) + ".png";
                        using (var fs = File.OpenRead(f))
                        {
                            mandar(new Dictionary<string, object> { { "archivo", new Dictionary<string, object> { { "nombre", nombre }, { "tipo", Tipo(f) } } } });
                            var buf = new byte[3 * 1024 * 1024];
                            int n;
                            while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                                mandar(new Dictionary<string, object> { { "trozo", Convert.ToBase64String(buf, 0, n) } });
                            mandar(new Dictionary<string, object> { { "cerrar", true } });
                        }
                    }
                    catch { } // archivo borrado o bloqueado: se salta
                }
            mandar(new Dictionary<string, object> { { "fin", true } });
        });
    }
}

// Menú flotante junto al ratón, estilo Opera GX
class MenuAdjuntar : Form
{
    public static bool Abierto;
    readonly List<string> copiadas, descargas;
    readonly Action<string> elegir; // null = cancelar, "" = examinar, ruta = archivo
    readonly Dictionary<string, Bitmap> minis = new Dictionary<string, Bitmap>();
    readonly List<Tuple<Rectangle, string>> zonas = new List<Tuple<Rectangle, string>>();
    string encima;
    bool hecho;
    const int Col = 4;

    int M { get { return Tema.P(12); } }
    int Lado { get { return Tema.P(78); } }
    int Sep { get { return Tema.P(8); } }
    int Fila { get { return Tema.P(40); } }

    public MenuAdjuntar(List<string> copiadas, List<string> descargas, Action<string> elegir)
    {
        this.copiadas = copiadas; this.descargas = descargas; this.elegir = elegir;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Tema.Caja;
        Font = Tema.Letra;
        int ancho = M * 2 + Col * Lado + (Col - 1) * Sep;
        int alto = M;
        if (copiadas.Count > 0) alto += Tema.P(26) + ((copiadas.Count + Col - 1) / Col) * (Lado + Sep);
        if (descargas.Count > 0) alto += Tema.P(30) + descargas.Count * Fila;
        alto += Tema.P(8) + Fila + M;
        Size = new Size(ancho, alto);
        var pos = Cursor.Position;
        var area = Screen.FromPoint(pos).WorkingArea;
        Location = new Point(Math.Max(area.X, Math.Min(pos.X, area.Right - Width)), Math.Max(area.Y, Math.Min(pos.Y + Tema.P(4), area.Bottom - Height)));
        Abierto = true;
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // sombra
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int esquinas = 2; DwmSetWindowAttribute(Handle, 33, ref esquinas, 4); } catch { }
    }

    void Terminar(string archivo)
    {
        if (hecho) return;
        hecho = true;
        Abierto = false;
        Hide();
        BeginInvoke(new Action(() => { try { elegir(archivo); } finally { Close(); } }));
    }

    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!hecho) Terminar(null); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Terminar(null); base.OnKeyDown(e); }
    protected override void OnFormClosed(FormClosedEventArgs e) { Abierto = false; foreach (var b in minis.Values) if (b != null) b.Dispose(); base.OnFormClosed(e); }

    Bitmap Mini(string f, int lado)
    {
        Bitmap b;
        if (minis.TryGetValue(f, out b)) return b;
        try
        {
            using (var img = Image.FromFile(f))
            {
                float k = Math.Min(1f, Math.Min((float)lado / img.Width, (float)lado / img.Height));
                b = new Bitmap(Math.Max(1, (int)(img.Width * k)), Math.Max(1, (int)(img.Height * k)));
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
            }
        }
        catch { b = null; }
        minis[f] = b;
        return b;
    }

    static string Hace(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return "ahora";
        if (d.TotalHours < 1) return "hace " + (int)d.TotalMinutes + " min";
        if (d.TotalDays < 1) return "hace " + (int)d.TotalHours + " h";
        if (d.TotalDays < 2) return "ayer";
        return t.ToString("d MMM");
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        zonas.Clear();
        using (var p = new Pen(Tema.BordeCaja)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        int y = M, x = M, w = Width - M * 2;
        if (copiadas.Count > 0)
        {
            TextRenderer.DrawText(g, "Imágenes copiadas", Tema.LetraPeq, new Rectangle(x, y, w, Tema.P(20)), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            y += Tema.P(26);
            for (int i = 0; i < copiadas.Count; i++)
            {
                var c = new Rectangle(x + (i % Col) * (Lado + Sep), y + (i / Col) * (Lado + Sep), Lado, Lado);
                string z = "f:" + copiadas[i];
                using (var path = Tema.Redondo(c, Tema.P(10), false))
                {
                    using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
                    var mini = Mini(copiadas[i], Lado - Tema.P(10));
                    if (mini != null) g.DrawImage(mini, c.X + (Lado - mini.Width) / 2, c.Y + (Lado - mini.Height) / 2, mini.Width, mini.Height);
                    if (encima == z) using (var pen = new Pen(Tema.Texto, Tema.P(2))) g.DrawPath(pen, path);
                }
                zonas.Add(Tuple.Create(c, z));
            }
            y += ((copiadas.Count + Col - 1) / Col) * (Lado + Sep);
        }
        if (descargas.Count > 0)
        {
            y += Tema.P(4);
            TextRenderer.DrawText(g, "Descargas recientes", Tema.LetraPeq, new Rectangle(x, y, w, Tema.P(20)), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            y += Tema.P(26);
            foreach (var f in descargas)
            {
                var r = new Rectangle(x - Tema.P(4), y, w + Tema.P(8), Fila);
                Fila_(g, r, "f:" + f, f);
                y += Fila;
            }
        }
        y += Tema.P(4);
        using (var p = new Pen(Tema.Linea)) g.DrawLine(p, x, y, x + w, y);
        y += Tema.P(4);
        Fila_(g, new Rectangle(x - Tema.P(4), y, w + Tema.P(8), Fila), "examinar", null);
    }

    void Fila_(Graphics g, Rectangle r, string zona, string archivo)
    {
        if (encima == zona) using (var path = Tema.Redondo(r, Tema.P(8), false)) using (var b = new SolidBrush(Tema.Hover)) g.FillPath(b, path);
        var ri = new Rectangle(r.X + Tema.P(6), r.Y + Tema.P(4), Fila - Tema.P(8), Fila - Tema.P(8));
        string texto, detalle = null;
        if (archivo == null) { Tema.Glifo(g, "", Tema.Iconos, ri, Tema.Icono); texto = "Examinar en el PC…"; }
        else
        {
            var mini = Adjuntar.Imagenes.Contains(Path.GetExtension(archivo).ToLowerInvariant()) ? Mini(archivo, ri.Width) : null;
            if (mini != null) g.DrawImage(mini, ri.X + (ri.Width - mini.Width) / 2, ri.Y + (ri.Height - mini.Height) / 2, mini.Width, mini.Height);
            else Tema.Glifo(g, "", Tema.Iconos, ri, Tema.Icono);
            texto = Path.GetFileName(archivo);
            try { detalle = Hace(File.GetLastWriteTime(archivo)); } catch { }
        }
        int dw = detalle != null ? TextRenderer.MeasureText(detalle, Tema.LetraPeq).Width + Tema.P(8) : 0;
        TextRenderer.DrawText(g, texto, Tema.Letra, new Rectangle(ri.Right + Tema.P(10), r.Y, r.Right - ri.Right - Tema.P(16) - dw, r.Height), Tema.Texto,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (detalle != null)
            TextRenderer.DrawText(g, detalle, Tema.LetraPeq, new Rectangle(r.Right - dw - Tema.P(6), r.Y, dw, r.Height), Tema.Suave, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        zonas.Add(Tuple.Create(r, zona));
    }

    string Zona(Point p) { var z = zonas.FirstOrDefault(t => t.Item1.Contains(p)); return z != null ? z.Item2 : null; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var z = Zona(e.Location);
        if (z != encima) { encima = z; Cursor = z != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { if (encima != null) { encima = null; Invalidate(); } }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        var z = Zona(e.Location);
        if (z == "examinar") Terminar("");
        else if (z != null && z.StartsWith("f:")) Terminar(z.Substring(2));
    }
}
