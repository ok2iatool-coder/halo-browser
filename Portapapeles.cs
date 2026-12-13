using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;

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
