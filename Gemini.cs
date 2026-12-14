using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// ───────────────────────── Gemini dentro del inicio ─────────────────────────
// Usa la web de Gemini sin enseñarla: escribe la pregunta, lee la respuesta y la muestra el propio navegador.
class Turno
{
    public string Pregunta, Respuesta = "";
    public bool Terminado, Error;
}

class MotorGemini
{
    const string Url = "https://gemini.google.com/app";
    readonly Ventana v;
    readonly Control contenedor;
    WebView2 web;
    Task preparando;
    int generacion; // cambia al empezar conversación nueva o cerrar: las lecturas viejas se descartan

    public readonly List<Turno> Turnos = new List<Turno>();
    public bool Ocupado { get; private set; }
    public event Action Cambio;

    public MotorGemini(Ventana ventana, Control donde) { v = ventana; contenedor = donde; }

    void Avisar() { if (Cambio != null) Cambio(); }

    async Task Crear()
    {
        // Fuera de la zona visible (a la izquierda): no tapa nada pero el motor la sigue considerando "visible"
        web = new WebView2 { Dock = DockStyle.None, Location = new Point(-6000, 0), Size = new Size(900, 700), TabStop = false };
        contenedor.Controls.Add(web);
        web.SendToBack();
        await v.Iniciar(web, Config.Perfil);
        web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        web.CoreWebView2.NewWindowRequested += (s, e) => { e.Handled = true; v.AbrirUrl(e.Uri, true); };
        await Cargar();
    }

    Task Cargar() { return Cargar(Url); }

    async Task Cargar(string url)
    {
        var listo = new TaskCompletionSource<bool>();
        EventHandler<CoreWebView2NavigationCompletedEventArgs> h = null;
        h = (s, e) => { web.CoreWebView2.NavigationCompleted -= h; listo.TrySetResult(true); };
        web.CoreWebView2.NavigationCompleted += h;
        web.CoreWebView2.Navigate(url);
        await Task.WhenAny(listo.Task, Task.Delay(20000));
    }

    public async void Preguntar(string q)
    {
        q = (q ?? "").Trim();
        if (q.Length == 0 || Ocupado) return;
        var t = new Turno { Pregunta = q };
        Turnos.Add(t);
        Ocupado = true;
        int gen = generacion;
        Avisar();
        try
        {
            // Con clave de la API oficial: se pregunta directamente a Google (más rápido y estable)
            if (ClaveApi.Hay) { await PreguntarApi(t, gen); return; }
            reposo.Stop();
            if (preparando == null) preparando = Crear();
            await preparando;
            web.Visible = true; // despierta (si estaba en pausa)
            if (gen != generacion) return;
            // Para seguir la conversación se recarga su página: la web de Gemini no acepta otro mensaje sin recargar
            if (Turnos.Count > 1 && web.CoreWebView2.Source.Contains("/app/")) await Cargar(web.CoreWebView2.Source);
            int antes = 0;
            for (int i = 0; i < 40; i++)
            {
                antes = Convert.ToInt32(await web.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('model-response').length"));
                if (Turnos.Count <= 1 || antes > 0) break;
                await Task.Delay(250);
            }
            string mandar = q.Replace("\r", " ").Replace("\n", " ");
            if (Turnos.Count > 1 && antes == 0)
            {
                // Gemini no recuerda lo hablado (sin sesión de Google no guarda las conversaciones): se le recuerda
                var sb = new StringBuilder("(Conversación hasta ahora — ");
                for (int i = 0; i < Turnos.Count - 1; i++)
                {
                    string r = Turnos[i].Respuesta;
                    if (r.Length > 1500) r = r.Substring(0, 1500) + "…";
                    sb.Append("Yo: ").Append(Turnos[i].Pregunta).Append(" / Tú: ").Append(r).Append(" // ");
                }
                sb.Append(") Responde siguiendo la conversación: ").Append(q);
                // En una sola línea: un salto de línea en la caja de Gemini enviaría el mensaje a medias
                mandar = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s*\n+\s*", " · ");
            }
            await Enviar(mandar, gen);
            var json = new JavaScriptSerializer();
            int iguales = 0;
            var inicio = DateTime.Now;
            while (true)
            {
                await Task.Delay(400);
                if (gen != generacion || web == null) return;
                var d = json.Deserialize<Dictionary<string, object>>(await web.CoreWebView2.ExecuteScriptAsync(ScriptLeer));
                int n = Convert.ToInt32(d["n"]);
                string texto = Limpiar(d["texto"] as string ?? "");
                bool generando = d["gen"] is bool && (bool)d["gen"];
                if (n > antes && texto.Length > 0)
                {
                    if (texto != t.Respuesta) { t.Respuesta = texto; iguales = 0; Avisar(); }
                    else iguales++;
                    if ((!generando && iguales >= 2) || iguales >= 10) break; // ha terminado de escribir
                }
                double seg = (DateTime.Now - inicio).TotalSeconds;
                if (n <= antes && seg > 4 && await web.CoreWebView2.ExecuteScriptAsync(ScriptCookies) == "true")
                {
                    await Task.Delay(800);
                    await Enviar(mandar, gen);
                    inicio = DateTime.Now;
                }
                if ((n <= antes && seg > 35) || seg > 150)
                {
                    if (t.Respuesta.Length == 0)
                    {
                        t.Error = true;
                        t.Respuesta = "Gemini no ha respondido. Si es la primera vez, ábrelo una vez en una pestaña (gemini.google.com) por si pide aceptar algo, y vuelve a preguntar.";
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            t.Error = true;
            t.Respuesta = "No se pudo preguntar a Gemini: " + ex.Message;
        }
        finally
        {
            if (gen == generacion) { t.Terminado = true; Ocupado = false; Avisar(); Reposar(); }
        }
    }

#if PRUEBA
    public async void Foto(string archivo)
    {
        if (web == null || web.CoreWebView2 == null) return;
        using (var f = System.IO.File.Create(archivo)) await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
    }
    public Task<string> Volcar()
    {
        if (web == null || web.CoreWebView2 == null) return Task.FromResult("sin motor");
        return web.CoreWebView2.ExecuteScriptAsync(@"(function(){
  var ed=document.querySelector('rich-textarea .ql-editor');
  var b=Array.prototype.map.call(document.querySelectorAll('button[aria-label]'),function(x){return x.getAttribute('aria-label')+(x.disabled?'(off)':'');}).join(' / ');
  var c=Array.prototype.map.call(document.querySelectorAll('button.send-button, button[aria-label*=""Enviar""]'),function(x){return '{'+x.getAttribute('aria-label')+' cls='+x.className.slice(0,60)+' dis='+x.disabled+' ad='+x.getAttribute('aria-disabled')+' vis='+(x.offsetParent!==null)+'}';}).join(' ');
  var dl=Array.prototype.map.call(document.querySelectorAll('[role=dialog], mat-dialog-container, .cdk-overlay-pane'),function(x){return x.innerText.slice(0,300);}).join(' ## ');
  var bd=Array.prototype.map.call(document.querySelectorAll('.cdk-overlay-pane button, [role=dialog] button, .cdk-overlay-pane [role=button], .cdk-overlay-pane a'),function(x){return '<'+x.tagName+' '+(x.innerText||x.getAttribute('aria-label')||'').trim().slice(0,40)+' vis='+(x.offsetParent!==null)+'>';}).join(' ');
  var ifr=Array.prototype.map.call(document.querySelectorAll('iframe'),function(x){return x.src.slice(0,80);}).join(' ');
  c = c + ' BOTONESDIALOGO[' + bd + '] IFRAMES[' + ifr + '] DIALOGOS[' + dl.slice(0,200) + ']';
  var u=document.querySelectorAll('model-response'); u=u[u.length-1];
  var md=u?u.querySelector('.markdown'):null; var info='';
  if(md){ var w=document.createTreeWalker(md, NodeFilter.SHOW_TEXT); var nd; while(nd=w.nextNode()){ var t=nd.textContent.trim(); if(/Caja|Vivir|^Sí$|Wikipedia|Clinic|fuente/i.test(t)||t.length<25&&t.length>1){ var ch=[]; var e=nd.parentElement; for(var k=0;k<6&&e&&e!==md;k++){ ch.push(e.tagName.toLowerCase()+(e.className&&typeof e.className==='string'?'.'+e.className.split(' ').slice(0,2).join('.'):'')); e=e.parentElement;} info+=' {'+t.slice(0,30)+' <- '+ch.join(' < ')+'}'; } } }
  c = 'TEXTOS' + info + ' | ' + c;
  return 'CAND '+c+' n='+document.querySelectorAll('model-response').length+' url='+location.href+' editor=['+(ed?ed.innerText:'NO')+'] botones: '+b;
})()");
    }
#endif

    // ── API oficial de Gemini (si has puesto tu clave en Configuración) ──
    const string ModeloApi = "gemini-flash-latest";

    async Task PreguntarApi(Turno t, int gen)
    {
        var contenidos = new List<object>();
        foreach (var x in Turnos)
        {
            contenidos.Add(new Dictionary<string, object> { { "role", "user" }, { "parts", new[] { new Dictionary<string, object> { { "text", x.Pregunta } } } } });
            if (x != t && x.Respuesta.Length > 0 && !x.Error)
                contenidos.Add(new Dictionary<string, object> { { "role", "model" }, { "parts", new[] { new Dictionary<string, object> { { "text", x.Respuesta } } } } });
        }
        var json = new JavaScriptSerializer();
        string cuerpo = json.Serialize(new Dictionary<string, object> {
            { "contents", contenidos },
            { "systemInstruction", new Dictionary<string, object> { { "parts", new[] { new Dictionary<string, object> { { "text",
                "Responde en el idioma del usuario, de forma clara y natural, como en un chat. Usa texto normal: nada de tablas ni formato complicado." } } } } } } });
        try
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            string res;
            using (var w = new System.Net.WebClient { Encoding = Encoding.UTF8 })
            {
                w.Headers[System.Net.HttpRequestHeader.ContentType] = "application/json";
                w.Headers["x-goog-api-key"] = ClaveApi.Leer();
                res = await w.UploadStringTaskAsync("https://generativelanguage.googleapis.com/v1beta/models/" + ModeloApi + ":generateContent", cuerpo);
            }
            if (gen != generacion) return;
            var d = json.Deserialize<Dictionary<string, object>>(res);
            var sb = new StringBuilder();
            foreach (var c in (System.Collections.IEnumerable)d["candidates"])
            {
                var contenido = ((Dictionary<string, object>)c)["content"] as Dictionary<string, object>;
                if (contenido == null) continue;
                foreach (var parte in (System.Collections.IEnumerable)contenido["parts"])
                {
                    object txt;
                    if (((Dictionary<string, object>)parte).TryGetValue("text", out txt)) sb.Append(txt as string);
                }
                break;
            }
            t.Respuesta = SinMarkdown(sb.ToString());
            if (t.Respuesta.Length == 0) { t.Error = true; t.Respuesta = "Gemini no ha dado respuesta. Prueba a preguntarlo de otra forma."; }
        }
        catch (System.Net.WebException ex)
        {
            t.Error = true;
            string detalle = "";
            try { using (var r = new System.IO.StreamReader(ex.Response.GetResponseStream())) detalle = r.ReadToEnd(); } catch { }
            var m = System.Text.RegularExpressions.Regex.Match(detalle, "\"message\"\\s*:\\s*\"([^\"]+)\"");
            t.Respuesta = "La API de Gemini ha dado un error" + (m.Success ? ": " + m.Groups[1].Value : ".") +
                " Revisa la clave en Configuración (o quítala para usar Gemini sin clave).";
        }
    }

    // Quita el formato Markdown (**negrita**, # títulos, * listas) para verlo como texto normal
    static string SinMarkdown(string r)
    {
        var lineas = r.Replace("\r", "").Split('\n');
        for (int i = 0; i < lineas.Length; i++)
        {
            string l = lineas[i].Replace("**", "").Replace("__", "");
            string sinEsp = l.TrimStart();
            if (sinEsp.StartsWith("#")) l = sinEsp.TrimStart('#').Trim();
            else if (sinEsp.StartsWith("* ") || sinEsp.StartsWith("- ")) l = l.Substring(0, l.Length - sinEsp.Length) + "• " + sinEsp.Substring(2);
            lineas[i] = l;
        }
        return string.Join("\n", lineas).Trim();
    }

    // Las tarjetas de Gemini (el tiempo…) llegan como muchas líneas cortas: "3 a. m." / "5 %" / "10°"…
    // Se quita la lista por horas y las líneas cortas seguidas se juntan en una sola: "Domingo • Barcelona · Mayormente nublado · …"
    static readonly System.Text.RegularExpressions.Regex Hora = new System.Text.RegularExpressions.Regex(
        @"^(\d{1,2}(:\d\d)?\s*(a|p)\.?\s*m\.?|\d{1,2}:\d\d|\d{1,2}\s*h|ahora|now)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex Dato = new System.Text.RegularExpressions.Regex(
        @"^-?\d+([.,]\d+)?\s*(%|°|º|°C|°F|km/h|mm)?$|^\|$");

    public static string Limpiar(string texto)
    {
        var bloques = texto.Replace("\r", "").Split('\n').Select(x => x.Trim()).ToList();
        // 1) Fuera la lista por horas: desde una hora, todas las líneas que sean horas o datos sueltos
        var sin = new List<string>();
        bool tarjeta = bloques.Count(x => Dato.IsMatch(x)) >= 3;
        for (int i = 0; i < bloques.Count; i++)
        {
            if (Hora.IsMatch(bloques[i]))
            {
                int j = i;
                while (j < bloques.Count && (bloques[j].Length == 0 || Hora.IsMatch(bloques[j]) || Dato.IsMatch(bloques[j]))) j++;
                if (j - i >= 3) { i = j - 1; tarjeta = true; continue; } // era una lista por horas
            }
            sin.Add(bloques[i]);
        }
        // Una respuesta normal (sin tarjeta) se deja tal cual
        if (!tarjeta) return texto.Trim();
        // Datos sueltos que quedan (un "11" o una "|" de la tarjeta) fuera
        sin = sin.Where(x => !Dato.IsMatch(x) || x.Length == 0).ToList();
        // 2) Líneas cortas seguidas (3 o más, cada una corta y sin punto final) → una sola línea
        var res = new List<string>();
        var corto = new List<string>();
        Action volcar = () =>
        {
            if (corto.Count >= 3) res.Add(string.Join(" · ", corto));
            else res.AddRange(corto.SelectMany(x => new[] { x, "" }));
            corto.Clear();
        };
        foreach (var l in sin)
        {
            if (l.Length == 0) continue;
            bool esCorta = l.Length <= 45 && !l.EndsWith(".") && !l.EndsWith(":") && !l.EndsWith("?") && !l.StartsWith("• ") && !l.Contains("   ·   ");
            if (esCorta) { corto.Add(l); continue; }
            volcar();
            res.Add(l); res.Add("");
        }
        volcar();
        // Párrafos separados por una línea en blanco; los puntos de una lista, seguidos
        var sb = new StringBuilder();
        for (int i = 0; i < res.Count; i++)
        {
            if (res[i].Length == 0) continue;
            if (sb.Length > 0) sb.Append(res[i].StartsWith("• ") && i > 0 && PrevEsLista(res, i) ? "\n" : "\n\n");
            sb.Append(res[i]);
        }
        return sb.ToString().Trim();
    }

    static bool PrevEsLista(List<string> r, int i)
    {
        for (int k = i - 1; k >= 0; k--) if (r[k].Length > 0) return r[k].StartsWith("• ");
        return false;
    }

    // Empieza de cero (Gemini olvida lo hablado)
    public void Nueva()
    {
        generacion++;
        Turnos.Clear();
        Ocupado = false;
        if (web != null && web.CoreWebView2 != null) preparando = Cargar();
        Avisar();
    }

    // Se cierra el motor (al cambiar de perfil, bloquear o salir)
    // Sin preguntas: la web de Gemini se pausa (no dibuja ni gasta procesador) y a los 10 minutos se cierra del todo
    readonly Timer reposo = new Timer { Interval = 10 * 60 * 1000 };
    bool reposoListo;

    void Reposar()
    {
        if (web != null) web.Visible = false;
        if (!reposoListo) { reposoListo = true; reposo.Tick += (s, e) => { reposo.Stop(); if (!Ocupado) Apagar(); }; }
        reposo.Stop();
        reposo.Start();
    }

    // Cierra la web escondida pero conserva la conversación en pantalla (la próxima pregunta le recuerda lo hablado)
    void Apagar()
    {
        generacion++;
        preparando = null;
        if (web != null) { contenedor.Controls.Remove(web); web.Dispose(); web = null; }
    }

    public void Cerrar()
    {
        generacion++;
        Turnos.Clear();
        Ocupado = false;
        preparando = null;
        if (web != null) { contenedor.Controls.Remove(web); web.Dispose(); web = null; }
        Avisar();
    }

    // Lee la última respuesta: número de respuestas, su texto y si sigue escribiendo
    const string ScriptLeer = @"(function(){
  // Se esconden las fichas de fuentes y botones dentro de la respuesta, para que no salgan en el texto
  if (!document.getElementById('nav-sin-fichas')) {
    var st = document.createElement('style'); st.id = 'nav-sin-fichas';
    st.textContent = 'model-response sources-carousel-inline, model-response source-inline-chip, model-response .markdown button, model-response .markdown [role=button] { display: none !important; }';
    document.head.appendChild(st);
  }
  var r = document.querySelectorAll('model-response'); var u = r[r.length - 1];
  var md = u ? (u.querySelector('.markdown') || u.querySelector('message-content')) : null;
  var gen = !!document.querySelector('button[aria-label*=""Detener""], button[aria-label*=""detener""], button[aria-label*=""Stop""]');
  return { n: r.length, texto: md ? Texto(md) : '', gen: gen };

  // Solo el texto de verdad: párrafos, títulos, listas, código y filas de tablas.
  // Las tarjetas de Gemini (el tiempo, mapas, etc.) no son párrafos y se resumen aparte.
  function Texto(md) {
    var trozos = [], prev = null;
    var els = md.querySelectorAll('p, li, h1, h2, h3, h4, h5, h6, pre, blockquote, tr');
    for (var i = 0; i < els.length; i++) {
      var e = els[i], tag = e.tagName, t;
      if (tag !== 'PRE' && e.closest('pre')) continue;
      if (tag === 'P' && (e.closest('li') || e.closest('blockquote') || e.closest('td') || e.closest('th'))) continue;
      if (tag === 'LI') {
        var c = e.cloneNode(true);
        var sub = c.querySelectorAll('ul, ol');
        for (var k = 0; k < sub.length; k++) sub[k].remove();
        t = c.textContent.replace(/\s+/g, ' ').trim();
        if (t) t = '• ' + t;
      } else if (tag === 'TR') {
        t = Array.prototype.map.call(e.cells, function(x){ return x.innerText.replace(/\s+/g, ' ').trim(); }).join('   ·   ');
      } else t = e.innerText.trim();
      if (!t) continue;
      var junto = (tag === 'LI' && prev === 'LI') || (tag === 'TR' && prev === 'TR');
      trozos.push((trozos.length ? (junto ? '\n' : '\n\n') : '') + t);
      prev = tag;
    }
    var texto = trozos.join('');
    if (texto) return texto;
    // Sin párrafos (una tarjeta sola): las primeras líneas útiles en una sola línea, sin la lista por horas
    var lineas = md.innerText.split('\n').map(function(x){ return x.trim(); })
      .filter(function(x){ return x.length > 1 && x !== '|'; });
    var res = [];
    for (var j = 0; j < lineas.length && res.length < 6; j++) {
      if (/^\d{1,2}(:\d\d)?\s*(a|p)\.?\s*m\.?$/i.test(lineas[j]) || /^\d{1,2}:\d\d$/.test(lineas[j])) break;
      res.push(lineas[j]);
    }
    return res.join(' · ');
  }
})()";

    static string Js_(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '\\' || c == '"') sb.Append('\\').Append(c);
            else if (c < 32 || c == (char)0x2028 || c == (char)0x2029 || c == '<') sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    async Task<string> Js(string script) { return await web.CoreWebView2.ExecuteScriptAsync(script); }

    // Escribe la pregunta en la caja de Gemini y la envía con un Enter de teclado real (si no, pulsa el botón de enviar)
    async Task Enviar(string q, int gen)
    {
        string sel = Js_(EditorSel);
        await Js(ScriptCookies);
        for (int i = 0; i < 60; i++)
        {
            if (await Js("!!document.querySelector(" + sel + ")") == "true") break;
            await Task.Delay(250);
            if (gen != generacion) return;
        }
        await Js("(function(){ var ed = document.querySelector(" + sel + "); if (!ed) return; ed.focus();" +
                 " document.execCommand('selectAll', false, null); document.execCommand('delete', false, null);" +
                 " document.execCommand('insertText', false, " + Js_(q) + "); })()");
        for (int intento = 0; intento < 3; intento++)
        {
            await Task.Delay(intento == 0 ? 300 : 900);
            if (gen != generacion) return;
            if (intento == 1) await Js(ScriptCookies);
            await ClicEnviar();
            await Task.Delay(1000);
            string queda = await Js("(function(){ var ed = document.querySelector(" + sel + "); return ed ? ed.innerText.trim() : ''; })()");
            if (queda.Length <= 2) return; // la caja se vació: enviado
        }
        await Tecla("Enter");
    }

    // Clic de ratón "real" en el centro del botón de enviar
    async Task ClicEnviar()
    {
        string pos = await Js(@"(function(){
  var b = Array.prototype.filter.call(document.querySelectorAll('button.send-button, button[aria-label*=""Enviar""], button[aria-label*=""Send""]'), function(x){ return x.offsetParent !== null; })[0];
  if (!b) return '';
  var r = b.getBoundingClientRect(); return Math.round(r.left + r.width / 2) + ',' + Math.round(r.top + r.height / 2);
})()").ConfigureAwait(true);
        pos = pos.Trim('"');
        if (pos.Length == 0) return;
        string xy = "\"x\":" + pos.Split(',')[0] + ",\"y\":" + pos.Split(',')[1];
        await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseMoved\"," + xy + "}");
        await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mousePressed\",\"button\":\"left\",\"clickCount\":1," + xy + "}");
        await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", "{\"type\":\"mouseReleased\",\"button\":\"left\",\"clickCount\":1," + xy + "}");
    }

    async Task Tecla(string k)
    {
        await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
            "{\"type\":\"keyDown\",\"key\":\"Enter\",\"code\":\"Enter\",\"windowsVirtualKeyCode\":13,\"nativeVirtualKeyCode\":13,\"text\":\"\\r\",\"unmodifiedText\":\"\\r\"}");
        await web.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",
            "{\"type\":\"keyUp\",\"key\":\"Enter\",\"code\":\"Enter\",\"windowsVirtualKeyCode\":13,\"nativeVirtualKeyCode\":13}");
    }

    // Si Google enseña su aviso de cookies, se elige "Rechazar todo" (lo más privado). Devuelve true si había aviso.
    const string ScriptCookies = @"(function(){
  var b = Array.prototype.filter.call(document.querySelectorAll('button, [role=button]'), function(x){
    var t = (x.innerText || x.getAttribute('aria-label') || '').trim();
    return x.offsetParent !== null && /^(Rechazar todo|Rechazarlo todo|Reject all)$/i.test(t);
  })[0];
  if (b) { b.click(); return true; }
  return false;
})()";

    const string EditorSel = "rich-textarea .ql-editor, div.ql-editor[contenteditable=\"true\"], [contenteditable=\"true\"][role=\"textbox\"]";
}

// Conversación dibujada a mano: pregunta en negrita, respuesta debajo, "Copiar" bajo cada respuesta. Rueda para desplazar.
class Charla : Control
{
    public Func<Bitmap> Fondo; // fondo de quien la contiene (se pinta el trozo que queda detrás)
    List<Turno> turnos = new List<Turno>();
    int desplazamiento, altoTotal;
    bool pegadoAbajo = true;
    readonly List<Tuple<Rectangle, string>> copiar = new List<Tuple<Rectangle, string>>();
    string sobreCopiar, copiado;

    public Charla()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    Font Normal { get { return Font; } }
    Font negrita;
    Font Negrita { get { if (negrita == null || negrita.Size != Font.Size) negrita = new Font(Font, FontStyle.Bold); return negrita; } }

    public void Poner(List<Turno> t)
    {
        turnos = t.ToList();
        Invalidate();
    }

    // Las tablas llegan con tabuladores entre columnas: se separan con un punto para que se lean bien
    static string Texto(Turno t) { return t.Respuesta.Length > 0 ? t.Respuesta.Replace("\t", "   ·   ") : "Pensando…"; }

    const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

    // Como un chat: tu mensaje en una burbuja a la derecha, la respuesta de Gemini en otra a la izquierda
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var f = Fondo != null ? Fondo() : null;
        if (f != null) g.DrawImageUnscaled(f, -Left, -Top); else g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int ancho = Width - Tema.P(14);           // deja sitio a la barra de desplazamiento
        if (ancho < 80) return;
        int maxBurbuja = (int)(ancho * 0.82), pad = Tema.P(14), padV = Tema.P(10), sep = Tema.P(14);
        int maxTexto = maxBurbuja - pad * 2;
        // Medir
        var medidas = new List<Tuple<Size, Size>>();
        int y = Tema.P(4);
        foreach (var t in turnos)
        {
            var sp = TextRenderer.MeasureText(g, t.Pregunta, Normal, new Size(maxTexto, int.MaxValue), Flags);
            var sr = TextRenderer.MeasureText(g, Texto(t), Normal, new Size(maxTexto, int.MaxValue), Flags);
            medidas.Add(Tuple.Create(sp, sr));
            y += sp.Height + padV * 2 + Tema.P(8) + sr.Height + padV * 2 + (t.Terminado && !t.Error ? Tema.P(26) : 0) + sep;
        }
        altoTotal = y;
        int max = Math.Max(0, altoTotal - Height);
        if (pegadoAbajo) desplazamiento = max;
        desplazamiento = Math.Max(0, Math.Min(desplazamiento, max));
        copiar.Clear();
        y = Tema.P(4) - desplazamiento;
        for (int i = 0; i < turnos.Count; i++)
        {
            var t = turnos[i];
            var sp = medidas[i].Item1; var sr = medidas[i].Item2;
            // Tu mensaje (derecha)
            var bp = new Rectangle(ancho - sp.Width - pad * 2, y, sp.Width + pad * 2, sp.Height + padV * 2);
            using (var path = Tema.Redondo(bp, Math.Min(Tema.P(18), bp.Height / 2f), false))
            using (var b = new SolidBrush(Tema.Direccion)) g.FillPath(b, path);
            TextRenderer.DrawText(g, t.Pregunta, Normal, new Rectangle(bp.X + pad, bp.Y + padV, sp.Width, sp.Height), Tema.Texto, Flags);
            y = bp.Bottom + Tema.P(8);
            // Respuesta (izquierda)
            var br = new Rectangle(0, y, sr.Width + pad * 2, sr.Height + padV * 2);
            using (var path = Tema.Redondo(br, Math.Min(Tema.P(18), br.Height / 2f), false))
            {
                using (var b = new SolidBrush(Tema.Caja)) g.FillPath(b, path);
                using (var pen = new Pen(Tema.BordeCaja)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Texto(t), Normal, new Rectangle(br.X + pad, br.Y + padV, sr.Width, sr.Height),
                t.Respuesta.Length == 0 || t.Error ? Tema.Suave : Tema.Texto, Flags);
            y = br.Bottom;
            if (t.Terminado && !t.Error)
            {
                string id = i.ToString();
                string txt = copiado == id ? "Copiado" : "Copiar";
                var sz = TextRenderer.MeasureText(txt, Tema.LetraPeq);
                var rc = new Rectangle(Tema.P(8), y + Tema.P(4), sz.Width + Tema.P(4), sz.Height + Tema.P(4));
                TextRenderer.DrawText(g, txt, Tema.LetraPeq, rc, sobreCopiar == id ? Tema.Texto : Tema.Suave, TextFormatFlags.VerticalCenter);
                copiar.Add(Tuple.Create(rc, id));
                y += Tema.P(26);
            }
            y += sep;
        }
        // Barra de desplazamiento fina
        if (max > 0)
        {
            int h = Math.Max(Tema.P(30), Height * Height / altoTotal);
            int yb = (Height - h) * desplazamiento / max;
            using (var b = new SolidBrush(Color.FromArgb(90, Tema.Suave))) g.FillRectangle(b, Width - Tema.P(5), yb, Tema.P(3), h);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        int max = Math.Max(0, altoTotal - Height);
        desplazamiento = Math.Max(0, Math.Min(max, desplazamiento - e.Delta / 2));
        pegadoAbajo = desplazamiento >= max;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Focus(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var c = copiar.FirstOrDefault(x => x.Item1.Contains(e.Location));
        string id = c != null ? c.Item2 : null;
        Cursor = id != null ? Cursors.Hand : Cursors.Default;
        if (id != sobreCopiar) { sobreCopiar = id; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var c = copiar.FirstOrDefault(x => x.Item1.Contains(e.Location));
        if (c == null) return;
        int i = int.Parse(c.Item2);
        if (i < turnos.Count) { try { Clipboard.SetText(turnos[i].Respuesta); } catch { } }
        copiado = c.Item2;
        Invalidate();
    }
}


// Clave de la API de Gemini: se guarda cifrada (solo tu usuario de Windows puede leerla)
static class ClaveApi
{
    static string archivo;
    public static void Iniciar(string datos) { archivo = System.IO.Path.Combine(datos, "gemini_api.bin"); }
    public static bool Hay { get { return archivo != null && System.IO.File.Exists(archivo); } }

    public static string Leer()
    {
        try
        {
            return Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(System.IO.File.ReadAllBytes(archivo), null,
                System.Security.Cryptography.DataProtectionScope.CurrentUser));
        }
        catch { return ""; }
    }

    public static void Guardar(string clave)
    {
        clave = (clave ?? "").Trim();
        if (clave.Length == 0) { Quitar(); return; }
        System.IO.File.WriteAllBytes(archivo, System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(clave), null,
            System.Security.Cryptography.DataProtectionScope.CurrentUser));
    }

    public static void Quitar() { try { System.IO.File.Delete(archivo); } catch { } }
}

// Ventanita para poner la clave (se abre solo cuando tú pulsas "Poner clave" en Configuración)
class DialogoClave : Form
{
    readonly TextBox caja = new TextBox();
    public string Clave { get { return caja.Text.Trim(); } }

    public DialogoClave(Action<string> abrirUrl)
    {
        Text = "Clave de la API de Gemini";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Tema.Caja;
        ForeColor = Tema.Texto;
        Font = Tema.Letra;
        ClientSize = new Size(Tema.P(460), Tema.P(190));
        var texto = new Label
        {
            Text = "Pega tu clave de Google AI Studio. Es gratis y se guarda cifrada en tu PC.",
            Location = new Point(Tema.P(20), Tema.P(18)), Size = new Size(Tema.P(420), Tema.P(40)), ForeColor = Tema.Suave
        };
        caja.SetBounds(Tema.P(20), Tema.P(64), Tema.P(420), Tema.P(30));
        caja.UseSystemPasswordChar = true;
        caja.BackColor = Tema.Direccion;
        caja.ForeColor = Tema.Texto;
        caja.BorderStyle = BorderStyle.FixedSingle;
        var enlace = new LinkLabel { Text = "Conseguir una clave gratis", Location = new Point(Tema.P(20), Tema.P(104)), AutoSize = true, LinkColor = Tema.Texto };
        enlace.LinkClicked += (s, e) => { abrirUrl("https://aistudio.google.com/apikey"); Close(); };
        var guardar = new Button { Text = "Guardar", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = Tema.Direccion, ForeColor = Tema.Texto };
        var cancelar = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, BackColor = Tema.Caja, ForeColor = Tema.Texto };
        guardar.SetBounds(Tema.P(240), Tema.P(140), Tema.P(96), Tema.P(32));
        cancelar.SetBounds(Tema.P(344), Tema.P(140), Tema.P(96), Tema.P(32));
        Controls.AddRange(new Control[] { texto, caja, enlace, guardar, cancelar });
        AcceptButton = guardar;
        CancelButton = cancelar;
    }
}
