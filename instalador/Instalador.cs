using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Hydrogen - Instalador")]
[assembly: AssemblyProduct("Hydrogen")]
[assembly: AssemblyDescription("Instalador de Hydrogen")]
[assembly: AssemblyCompany("Hydrogen")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

// ───────────────────────── Instalador de Hydrogen ─────────────────────────
// Un solo archivo (HydrogenSetup.exe) con el programa dentro. Instala en tu usuario, sin pedir administrador:
//   %LOCALAPPDATA%\Programs\Hydrogen   (o la carpeta de "Halo Browser" si ya estaba instalado con el nombre antiguo)
// Uso:  HydrogenSetup.exe               → ventana de instalación
//       HydrogenSetup.exe /silencioso      → instala sin preguntar  (/dir:"ruta"  /sinaccesos  para pruebas)
//       Desinstalar.exe /desinstalar   → lo quita (tus datos y cuentas se conservan)
static class Instalador
{
    public const string Nombre = "Hydrogen";
    const string NombreAntiguo = "Halo Browser";
    const string ClaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HaloBrowser";
    static readonly string[] Archivos = { "Halo.exe", "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll" };

    public static string CarpetaPorDefecto
    {
        get
        {
            string programas = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
            // Si ya estaba instalado con el nombre antiguo, se actualiza ahí mismo (no queda instalado dos veces)
            string antigua = Path.Combine(programas, NombreAntiguo);
            return Directory.Exists(antigua) ? antigua : Path.Combine(programas, Nombre);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool silencioso = args.Any(a => a.Equals("/silencioso", StringComparison.OrdinalIgnoreCase));
        bool sinAccesos = args.Any(a => a.Equals("/sinaccesos", StringComparison.OrdinalIgnoreCase));
        string dir = args.Where(a => a.StartsWith("/dir:", StringComparison.OrdinalIgnoreCase)).Select(a => a.Substring(5).Trim('"')).FirstOrDefault() ?? CarpetaPorDefecto;

        if (args.Any(a => a.Equals("/desinstalar", StringComparison.OrdinalIgnoreCase)))
            return Desinstalar(silencioso) ? 0 : 1;

        if (silencioso)
        {
            string error = Instalar(dir, !sinAccesos, !sinAccesos);
            if (error != null) { Console.Error.WriteLine(error); return 1; }
            return 0;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new VentanaInstalar(dir));
        return 0;
    }

    // Devuelve null si todo fue bien, o el mensaje de error
    public static string Instalar(string dir, bool escritorio, bool registrar)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var asm = Assembly.GetExecutingAssembly();
            foreach (var f in Archivos)
            {
                using (var r = asm.GetManifestResourceStream(f))
                {
                    if (r == null) return "Falta " + f + " dentro del instalador.";
                    string destino = Path.Combine(dir, f);
                    try
                    {
                        using (var w = File.Create(destino)) r.CopyTo(w);
                    }
                    catch (IOException)
                    {
                        return "Hydrogen está abierto. Ciérralo y vuelve a intentarlo.";
                    }
                }
            }
            // El propio instalador se queda como desinstalador
            string desinst = Path.Combine(dir, "Desinstalar.exe");
            try { File.Copy(Application.ExecutablePath, desinst, true); } catch { }

            string exe = Path.Combine(dir, "Halo.exe");
            if (registrar)
            {
                QuitarAccesosAntiguos();
                string menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Nombre + ".lnk");
                Acceso(menu, exe, dir);
                if (escritorio) Acceso(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Nombre + ".lnk"), exe, dir);
                using (var k = Registry.CurrentUser.CreateSubKey(ClaveDesinstalar))
                {
                    var v = FileVersionInfo.GetVersionInfo(exe);
                    k.SetValue("DisplayName", Nombre);
                    k.SetValue("DisplayVersion", v.FileVersion ?? "1.0.0");
                    k.SetValue("Publisher", Nombre);
                    k.SetValue("DisplayIcon", exe);
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("UninstallString", "\"" + desinst + "\" /desinstalar");
                    k.SetValue("QuietUninstallString", "\"" + desinst + "\" /desinstalar /silencioso");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    long kb = Directory.GetFiles(dir).Sum(x => new FileInfo(x).Length) / 1024;
                    k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                }
            }
            return null;
        }
        catch (Exception ex) { return "No se pudo instalar: " + ex.Message; }
    }

    // Accesos con el nombre antiguo ("Halo Browser.lnk"), en el menú Inicio y en el escritorio
    static void QuitarAccesosAntiguos()
    {
        foreach (var f in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), NombreAntiguo + ".lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), NombreAntiguo + ".lnk") })
            try { File.Delete(f); } catch { }
    }

    // Acceso directo (.lnk) con WScript.Shell, sin librerías extra
    static void Acceso(string lnk, string destino, string carpeta)
    {
        try
        {
            var tipo = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(tipo);
            object a = tipo.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            var t = a.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, a, new object[] { destino });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, a, new object[] { carpeta });
            t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, a, new object[] { destino + ",0" });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, a, new object[] { Nombre });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
        }
        catch { }
    }

    // ¿Está el motor WebView2 (viene con Windows 10/11 actualizados)?
    public static bool HayMotor()
    {
        const string id = @"\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        foreach (var raiz in new[] { Registry.LocalMachine, Registry.CurrentUser })
            foreach (var ruta in new[] { @"SOFTWARE\WOW6432Node" + id, @"SOFTWARE" + id })
                using (var k = raiz.OpenSubKey(ruta))
                {
                    var pv = k != null ? k.GetValue("pv") as string : null;
                    if (!string.IsNullOrEmpty(pv) && pv != "0.0.0.0") return true;
                }
        return false;
    }

    static bool Desinstalar(bool silencioso)
    {
        string dir = Path.GetDirectoryName(Application.ExecutablePath);
        if (!silencioso && MessageBox.Show("¿Quitar Hydrogen de este equipo?\n\nTus cuentas, contraseñas e historial se conservan por si lo vuelves a instalar.",
                Nombre, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
        if (Process.GetProcessesByName("Halo").Any(p => { try { return p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase); } catch { return false; } }))
        {
            if (!silencioso) MessageBox.Show("Cierra Hydrogen antes de desinstalarlo.", Nombre, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        foreach (var lnk in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Nombre + ".lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Nombre + ".lnk") })
            try { File.Delete(lnk); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(ClaveDesinstalar, false); } catch { }
        foreach (var f in Archivos.Concat(new[] { "Halo.nuevo.exe" })) try { File.Delete(Path.Combine(dir, f)); } catch { }
        QuitarAccesosAntiguos();
        // El desinstalador no puede borrarse a sí mismo mientras corre: lo borra una consola oculta al terminar
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + dir + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
        }
        catch { }
        if (!silencioso) MessageBox.Show("Hydrogen se ha desinstalado.", Nombre, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return true;
    }
}

// Ventana sencilla, gris y blanca como el navegador
class VentanaInstalar : Form
{
    readonly string dir;
    readonly CheckBox escritorio = new CheckBox();
    readonly Button boton = new Button();
    readonly Label estado = new Label();
    readonly Image logo;
    bool instalado;

    public VentanaInstalar(string carpeta)
    {
        dir = carpeta;
        Text = "Instalar " + Instalador.Nombre;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        try { logo = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")); } catch { }
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(245, 245, 245);
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(440, 300);
        DoubleBuffered = true;

        escritorio.Text = "Crear acceso directo en el escritorio";
        escritorio.Checked = true;
        escritorio.AutoSize = true;
        escritorio.Location = new Point(40, 178);

        boton.Text = "Instalar";
        boton.FlatStyle = FlatStyle.Flat;
        boton.FlatAppearance.BorderSize = 0;
        boton.BackColor = Color.FromArgb(38, 38, 38);
        boton.ForeColor = Color.White;
        boton.Font = new Font("Segoe UI Semibold", 10.5f);
        boton.SetBounds(40, 222, 360, 44);
        boton.Cursor = Cursors.Hand;
        boton.Click += (s, e) => Pulsar();

        estado.AutoSize = false;
        estado.SetBounds(40, 150, 360, 24);
        estado.ForeColor = Color.FromArgb(110, 110, 110);
        estado.Text = Instalador.HayMotor() ? "Se instala en tu usuario. Ocupa 1 MB." : "Falta el motor WebView2 de Microsoft: se te ofrecerá instalarlo.";

        Controls.AddRange(new Control[] { escritorio, boton, estado });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int l = (int)(56 * AutoScaleFactor.Width);
        if (logo != null) g.DrawImage(logo, (ClientSize.Width - l) / 2, (int)(26 * AutoScaleFactor.Height), l, l);
        using (var f = new Font("Segoe UI Semibold", 16f))
            TextRenderer.DrawText(g, Instalador.Nombre, f, new Rectangle(0, (int)(92 * AutoScaleFactor.Height), ClientSize.Width, (int)(40 * AutoScaleFactor.Height)),
                Color.FromArgb(31, 31, 31), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    void Pulsar()
    {
        if (instalado)
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "Halo.exe")) { WorkingDirectory = dir }); } catch { }
            Close();
            return;
        }
        if (!Instalador.HayMotor())
        {
            if (MessageBox.Show(this, "Hydrogen necesita el motor WebView2 de Microsoft (el mismo de Edge). ¿Descargarlo e instalarlo ahora?",
                    Instalador.Nombre, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703"); } catch { }
            estado.Text = "Cuando termine de instalarse el motor, pulsa Instalar otra vez.";
            return;
        }
        boton.Enabled = false;
        boton.Text = "Instalando…";
        Refresh();
        string error = Instalador.Instalar(dir, escritorio.Checked, true);
        boton.Enabled = true;
        if (error != null) { boton.Text = "Instalar"; estado.Text = error; estado.ForeColor = Color.FromArgb(200, 50, 50); return; }
        instalado = true;
        escritorio.Visible = false;
        estado.Text = "¡Listo! Hydrogen está instalado.";
        boton.Text = "Abrir Hydrogen";
    }
}
