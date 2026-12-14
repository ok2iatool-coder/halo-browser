using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

// ───────────────────────── Accesos directos del inicio (X, YouTube… y los que añadas) ─────────────────────────
class Atajo
{
    public string Nombre, Url;
    public string Dominio { get { try { return new Uri(Url).Host.ToLowerInvariant(); } catch { return Url; } } }
}

static class Atajos
{
    public static List<Atajo> Lista = new List<Atajo>();
    static string carpeta;
    static readonly Dictionary<string, Bitmap> iconos = new Dictionary<string, Bitmap>();
    static readonly HashSet<string> pidiendo = new HashSet<string>();
    public static event Action IconoListo;

    static string Archivo { get { return Path.Combine(carpeta, "atajos.txt"); } }

    public static void Cargar(string datos)
    {
        carpeta = datos;
        Lista.Clear();
        if (!File.Exists(Archivo))
        {
            Lista.Add(new Atajo { Nombre = "X", Url = "https://x.com/" });
            Lista.Add(new Atajo { Nombre = "YouTube", Url = "https://www.youtube.com/" });
            Lista.Add(new Atajo { Nombre = "Gmail", Url = "https://gmail.com/" });
            Guardar();
            return;
        }
        foreach (var l in File.ReadAllLines(Archivo))
        {
            var p = l.Split('\t');
            if (p.Length >= 2 && p[1].Length > 0) Lista.Add(new Atajo { Nombre = p[0], Url = p[1] });
        }
    }

    public static void Guardar()
    {
        try { File.WriteAllLines(Archivo, Lista.Select(a => a.Nombre + "\t" + a.Url)); } catch { }
    }

    // "twitch.tv" → Atajo { Twitch, https://twitch.tv/ }
    public static Atajo Anadir(string texto)
    {
        texto = (texto ?? "").Trim();
        if (texto.Length == 0) return null;
        string url = texto.Contains("://") ? texto : "https://" + texto;
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !u.Host.Contains(".") && u.Host != "localhost") return null;
        var a = new Atajo { Nombre = NombreDe(u), Url = u.ToString() };
        Lista.Add(a);
        Guardar();
        return a;
    }

    public static void Quitar(Atajo a) { Lista.Remove(a); Guardar(); }

    static string NombreDe(Uri u)
    {
        var partes = u.Host.Split('.').Where(x => x != "www" && x != "m").ToList();
        string n = partes.Count >= 2 ? partes[partes.Count - 2] : partes.FirstOrDefault() ?? u.Host;
        if (n.Length <= 2) return n.ToUpperInvariant();
        return char.ToUpperInvariant(n[0]) + n.Substring(1);
    }

    // Logo de la web: se descarga una vez y se guarda en datos\iconos
    public static Bitmap Icono(Atajo a)
    {
        string d = a.Dominio;
        Bitmap b;
        if (iconos.TryGetValue(d, out b)) return b;
        string f = Path.Combine(carpeta, "iconos", d + ".png");
        if (File.Exists(f))
        {
            try { using (var img = Image.FromFile(f)) b = Logos.Limpiar(img); iconos[d] = b; return b; } catch { }
        }
        if (pidiendo.Add(d)) Task.Run(() => Descargar(d, f));
        return null;
    }

    static void Descargar(string dominio, string archivo)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            using (var w = new WebClient())
            {
                w.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0";
                var bytes = w.DownloadData("https://www.google.com/s2/favicons?sz=64&domain=" + Uri.EscapeDataString(dominio));
                using (var ms = new MemoryStream(bytes)) using (var img = Image.FromStream(ms)) { }
                File.WriteAllBytes(archivo, bytes);
            }
            if (IconoListo != null) IconoListo();
        }
        catch { }
    }
}
