using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// ───────────────────────── Servidores locales (localhost) en marcha ─────────────────────────
class Servidor
{
    public int Puerto;
    public string Proceso, Titulo;
    public bool DeClaude;  // lo arrancó Claude (cuelga de claude.exe)
    public string Url { get { return "http://localhost:" + Puerto + "/"; } }
}

static class Servidores
{
    public static List<Servidor> Lista = new List<Servidor>();
    // Se avisa en el hilo de la ventana: (todos, los que acaban de aparecer)
    public static event Action<List<Servidor>, List<Servidor>> Cambio;

    static System.Threading.Timer reloj;
    static Control ui;
    static int ocupado;
    static bool primera = true;
    static readonly HashSet<int> conocidos = new HashSet<int>();
    // Resultado de comprobar si un puerto habla HTTP (por puerto + proceso), para no preguntar cada vez
    static readonly Dictionary<string, Tuple<bool, string>> cache = new Dictionary<string, Tuple<bool, string>>();

    // Programas típicos de servidores de desarrollo
    static readonly HashSet<string> Desarrollo = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "node", "python", "pythonw", "py", "bun", "deno", "ruby", "php", "php-cgi", "java", "javaw", "dotnet", "go",
        "uvicorn", "gunicorn", "flask", "hugo", "jekyll", "caddy", "nginx", "httpd", "http-server", "esbuild", "vite" };
    // Nunca se muestran (el propio Claude, el motor del navegador, sistema…)
    static readonly HashSet<string> Excluidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "claude", "msedgewebview2", "msedge", "navegador", "svchost", "lsass", "wininit", "services", "system", "conhost",
        "cmd", "powershell", "pwsh", "bash", "explorer" };

    public static void Empezar(Control ventana)
    {
        ui = ventana;
        reloj = new System.Threading.Timer(_ => Escanear(), null, 300, 10000); // cada 10 s: casi no gasta
    }

    // Si se cierra la ventana principal y queda otra, los avisos pasan a esa
    public static void CambiarVentana(Control ventana) { ui = ventana; }

    public static volatile bool Minimizado;

    static void Escanear()
    {
        if (Minimizado) return; // con el navegador minimizado no hace falta mirar
        if (Interlocked.Exchange(ref ocupado, 1) == 1) return;
        try
        {
            var procesos = Procesos();
            var res = new List<Servidor>();
            foreach (var kv in Escuchando())
            {
                int puerto = kv.Key, pid = kv.Value;
                if (puerto < 1024 && puerto != 80) continue;
                Tuple<int, string> pr;
                if (!procesos.TryGetValue(pid, out pr)) continue;
                string nombre = pr.Item2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? pr.Item2.Substring(0, pr.Item2.Length - 4) : pr.Item2;
                if (Excluidos.Contains(nombre)) continue;
                bool deClaude = DeClaude(pid, procesos);
                if (!deClaude && !Desarrollo.Contains(nombre)) continue;
                string clave = puerto + ":" + pid;
                Tuple<bool, string> http;
                if (!cache.TryGetValue(clave, out http)) { string t; bool ok = Http(puerto, out t); http = Tuple.Create(ok, t); cache[clave] = http; }
                if (!http.Item1) continue;
                res.Add(new Servidor { Puerto = puerto, Proceso = nombre, DeClaude = deClaude, Titulo = http.Item2 });
            }
            res.Sort((a, b) => a.Puerto.CompareTo(b.Puerto));
            if (ui == null || !ui.IsHandleCreated) return;
            ui.BeginInvoke((Action)(() =>
            {
                var nuevos = primera ? new List<Servidor>() : res.Where(x => !conocidos.Contains(x.Puerto)).ToList();
                primera = false;
                conocidos.Clear();
                foreach (var x in res) conocidos.Add(x.Puerto); // si uno se apaga y vuelve, cuenta como nuevo
                bool cambio = res.Count != Lista.Count || res.Where((x, i) => x.Puerto != Lista[i].Puerto || x.Titulo != Lista[i].Titulo).Any();
                Lista = res;
                if ((cambio || nuevos.Count > 0) && Cambio != null) Cambio(res, nuevos);
            }));
        }
        catch { }
        finally { Interlocked.Exchange(ref ocupado, 0); }
    }

    // ¿Algún antepasado del proceso es claude.exe?
    static bool DeClaude(int pid, Dictionary<int, Tuple<int, string>> procesos)
    {
        var vistos = new HashSet<int>();
        Tuple<int, string> p;
        while (procesos.TryGetValue(pid, out p) && vistos.Add(pid) && vistos.Count < 25)
        {
            if (vistos.Count > 1 && p.Item2.Equals("claude.exe", StringComparison.OrdinalIgnoreCase)) return true;
            pid = p.Item1;
        }
        return false;
    }

    // ¿Responde como una web? Pide la página principal y mira si contesta "HTTP/…"; de paso saca el <title>
    static bool Http(int puerto, out string titulo)
    {
        titulo = null;
        foreach (var host in new[] { "127.0.0.1", "::1" })
        {
            try
            {
                using (var c = new TcpClient(host.Contains(":") ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork))
                {
                    var ar = c.BeginConnect(host, puerto, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(400) || !c.Connected) continue;
                    c.EndConnect(ar);
                    var s = c.GetStream();
                    s.ReadTimeout = 1200; s.WriteTimeout = 400;
                    var pedir = Encoding.ASCII.GetBytes("GET / HTTP/1.0\r\nHost: localhost:" + puerto + "\r\nAccept: text/html\r\n\r\n");
                    s.Write(pedir, 0, pedir.Length);
                    var buf = new byte[16384]; int n = 0, leidos;
                    try { while (n < buf.Length && (leidos = s.Read(buf, n, buf.Length - n)) > 0) n += leidos; } catch { }
                    string txt = Encoding.UTF8.GetString(buf, 0, n);
                    if (!txt.StartsWith("HTTP/")) return false;
                    var m = Regex.Match(txt, @"<title[^>]*>\s*([^<]{1,80}?)\s*</title>", RegexOptions.IgnoreCase);
                    if (m.Success) titulo = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value);
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    // ── Puertos en escucha con su proceso (IPv4 e IPv6) ──
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr tabla, ref int tam, bool ordenar, int familia, int clase, uint reservado);

    static Dictionary<int, int> Escuchando()
    {
        var r = new Dictionary<int, int>();
        foreach (var fam in new[] { 2, 23 }) // AF_INET, AF_INET6
        {
            int tam = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref tam, false, fam, 3, 0); // 3 = TCP_TABLE_OWNER_PID_LISTENER
            if (tam <= 0) continue;
            IntPtr mem = Marshal.AllocHGlobal(tam);
            try
            {
                if (GetExtendedTcpTable(mem, ref tam, false, fam, 3, 0) != 0) continue;
                int filas = Marshal.ReadInt32(mem), largo = fam == 2 ? 24 : 56, offPuerto = fam == 2 ? 8 : 20, offPid = fam == 2 ? 20 : 52;
                for (int i = 0; i < filas; i++)
                {
                    IntPtr f = mem + 4 + i * largo;
                    int p = Marshal.ReadInt32(f + offPuerto);
                    int puerto = ((p & 0xFF) << 8) | ((p >> 8) & 0xFF);
                    if (!r.ContainsKey(puerto)) r[puerto] = Marshal.ReadInt32(f + offPid);
                }
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
        return r;
    }

    // ── Lista de procesos: pid → (pid del padre, nombre) ──
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PROCESSENTRY32W
    {
        public uint dwSize, cntUsage, th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID, cntThreads, th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32W e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32W e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static Dictionary<int, Tuple<int, string>> Procesos()
    {
        var r = new Dictionary<int, Tuple<int, string>>();
        IntPtr snap = CreateToolhelp32Snapshot(2, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return r;
        try
        {
            var e = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W)) };
            if (Process32FirstW(snap, ref e))
                do r[(int)e.th32ProcessID] = Tuple.Create((int)e.th32ParentProcessID, e.szExeFile);
                while (Process32NextW(snap, ref e));
        }
        finally { CloseHandle(snap); }
        return r;
    }
}
