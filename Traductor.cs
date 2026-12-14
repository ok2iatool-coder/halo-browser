using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// ───────────────────────── Traductor de páginas ─────────────────────────
// Clic derecho → "Traducir página al español". La página manda sus textos a Halo en trozos,
// Halo los traduce con Google (el mismo motor que usa Chrome) y se los devuelve ya traducidos.
// Las peticiones las hace Halo, no la web, así que ninguna página puede bloquearlas.
static class Traductor
{
    public const string Destino = "es";
    const int MaxLote = 3500;        // caracteres por petición
    const int Simultaneas = 4;       // peticiones a la vez
    static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
    static readonly SemaphoreSlim turno = new SemaphoreSlim(Simultaneas);

    // Traduce varios textos. Si algo falla, ese texto se queda como estaba.
    public static async Task<string[]> Traducir(string[] textos)
    {
        var res = new string[textos.Length];
        var pendientes = new List<int>();
        lock (cache)
            for (int i = 0; i < textos.Length; i++)
            {
                string t;
                if (string.IsNullOrWhiteSpace(textos[i])) res[i] = textos[i] ?? "";
                else if (cache.TryGetValue(textos[i], out t)) res[i] = t;
                else pendientes.Add(i);
            }

        // Se agrupan en lotes de hasta MaxLote caracteres (una línea por texto)
        var lotes = new List<List<int>>();
        var actual = new List<int>();
        int largo = 0;
        foreach (int i in pendientes)
        {
            if (actual.Count > 0 && largo + textos[i].Length + 1 > MaxLote) { lotes.Add(actual); actual = new List<int>(); largo = 0; }
            actual.Add(i);
            largo += textos[i].Length + 1;
        }
        if (actual.Count > 0) lotes.Add(actual);

        await Task.WhenAll(lotes.Select(l => Lote(textos, l, res)));
        return res;
    }

    static async Task Lote(string[] textos, List<int> indices, string[] res)
    {
        string[] trad = null;
        await turno.WaitAsync();
        try { trad = await Pedir(indices.Select(i => textos[i]).ToArray()); }
        catch { }
        finally { turno.Release(); }

        if (trad != null && trad.Length == indices.Count)
        {
            lock (cache)
                for (int k = 0; k < indices.Count; k++)
                {
                    res[indices[k]] = trad[k];
                    if (cache.Count > 20000) cache.Clear();
                    cache[textos[indices[k]]] = trad[k];
                }
            return;
        }
        // Si las líneas no cuadran (raro), se parte el lote en dos y se reintenta
        if (indices.Count == 1) { res[indices[0]] = textos[indices[0]]; return; }
        int mitad = indices.Count / 2;
        await Task.WhenAll(Lote(textos, indices.Take(mitad).ToList(), res), Lote(textos, indices.Skip(mitad).ToList(), res));
    }

    // Cada texto va aparte (q=…&q=…): Google detecta el idioma de cada uno, así una página que mezcla
    // inglés, francés y japonés (X, comentarios de YouTube…) se traduce bien entera.
    static async Task<string[]> Pedir(string[] textos)
    {
        string cuerpo = string.Join("&", textos.Select(x => "q=" + Uri.EscapeDataString(x)));
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        string r;
        using (var wc = new WebClient { Encoding = Encoding.UTF8 })
        {
            wc.Headers[HttpRequestHeader.ContentType] = "application/x-www-form-urlencoded;charset=utf-8";
            r = await wc.UploadStringTaskAsync("https://translate.googleapis.com/translate_a/t?client=gtx&sl=auto&tl=" + Destino, cuerpo);
        }
        // Respuesta: [["traducción","idioma"], ...] (o ["traducción", ...] si el idioma ya se sabe)
        var raiz = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(r) as object[];
        if (raiz == null) return null;
        return raiz.Select(x =>
        {
            var par = x as object[];
            return (par != null && par.Length > 0 ? par[0] as string : x as string) ?? "";
        }).ToArray();
    }

    // Script que se mete en la página: recoge textos, los cambia por la traducción y vigila lo nuevo que aparece
    public const string Script = @"(function(){
if (window.__haloTr) return;
var wv = window.chrome && window.chrome.webview; if (!wv) return;
var orig = new Map(), puesto = new Map(), attrs = [], tituloOrig = null;
var activo = false, obs = null, cola = [], reloj = null, sig = 1, esperando = {};
var SALTAR = {SCRIPT:1,STYLE:1,NOSCRIPT:1,CODE:1,PRE:1,TEXTAREA:1,KBD:1,SAMP:1,VAR:1,SVG:1,MATH:1,TEMPLATE:1,IFRAME:1,CANVAS:1};
var LETRA = /[A-Za-zÀ-ɏͰ-ϿЀ-ӿ֐-ۿऀ-ॿ฀-๿぀-ヿ㐀-鿿가-힯]/;
var ATRS = ['placeholder','title','aria-label','alt'];
function saltar(el){
  for (; el && el.nodeType === 1; el = el.parentNode) {
    if (SALTAR[el.nodeName.toUpperCase()] || el.isContentEditable || el.id === '__halo_trpop') return true;
    if (el.getAttribute('translate') === 'no' || (el.classList && el.classList.contains('notranslate'))) return true;
  }
  return false;
}
function partir(v){ var m = /^(\s*)([\s\S]*?)(\s*)$/.exec(v); return { pre: m[1] ? ' ' : '', t: m[2].replace(/\s+/g, ' '), post: m[3] ? ' ' : '' }; }
function recoger(raiz, lista){
  if (!raiz) return;
  if (raiz.nodeType === 3) { nodo(raiz, lista); return; }
  if (raiz.nodeType !== 1 && raiz.nodeType !== 9 && raiz.nodeType !== 11) return;
  if (raiz.nodeType === 1 && saltar(raiz)) return;
  var w = document.createTreeWalker(raiz, NodeFilter.SHOW_TEXT, null), n;
  while ((n = w.nextNode())) nodo(n, lista);
  var els = raiz.querySelectorAll ? raiz.querySelectorAll('[placeholder],[title],[aria-label],img[alt],input[type=submit],input[type=button]') : [];
  for (var i = 0; i < els.length; i++) {
    var e = els[i]; if (saltar(e)) continue;
    var lista2 = ATRS.slice(); if (e.nodeName === 'INPUT' && (e.type === 'submit' || e.type === 'button')) lista2.push('value');
    for (var k = 0; k < lista2.length; k++) {
      var a = lista2[k], v = e.getAttribute(a);
      if (!v || !LETRA.test(v) || e['__haloTr_' + a] === v) continue;
      lista.push({ e: e, a: a, t: v.replace(/\s+/g, ' ').trim(), o: v });
    }
  }
}
function nodo(n, lista){
  if (orig.has(n) || !n.nodeValue || !LETRA.test(n.nodeValue) || saltar(n.parentNode)) return;
  var p = partir(n.nodeValue); if (!p.t) return;
  orig.set(n, n.nodeValue);
  lista.push({ n: n, pre: p.pre, t: p.t, post: p.post });
}
function prioridad(x){
  var el = x.n ? x.n.parentNode : x.e;
  if (!el || !el.getBoundingClientRect) return 2;
  var r = el.getBoundingClientRect();
  if (r.bottom >= 0 && r.top <= innerHeight) return 0;
  return r.top < innerHeight * 3 ? 1 : 2;
}
function enviar(items){
  if (!items.length) return;
  items.forEach(function(x){ x.p = prioridad(x); });
  items.sort(function(a, b){ return a.p - b.p; });
  for (var i = 0; i < items.length; i += 120) {
    var trozo = items.slice(i, i + 120), id = sig++;
    esperando[id] = trozo;
    wv.postMessage(JSON.stringify({ traducir: { id: id, textos: trozo.map(function(x){ return x.t; }) } }));
  }
}
wv.addEventListener('message', function(ev){
  var d = ev.data; if (!d || !d.haloTr) return;
  if (d.titulo !== undefined) { if (activo) { if (tituloOrig === null) tituloOrig = document.title; document.title = d.titulo; } return; }
  var trozo = esperando[d.id]; delete esperando[d.id];
  if (!trozo || !activo) return;
  for (var i = 0; i < trozo.length; i++) {
    var x = trozo[i], tr = d.textos[i]; if (tr == null || tr === '') continue;
    if (x.n) { if (!x.n.isConnected) continue; var v = x.pre + tr + x.post; puesto.set(x.n, v); x.n.nodeValue = v; }
    else { attrs.push([x.e, x.a, x.o]); x.e['__haloTr_' + x.a] = tr; x.e.setAttribute(x.a, tr); }
  }
});
function programar(){ if (reloj) return; reloj = setTimeout(function(){ reloj = null; var l = []; cola.splice(0).forEach(function(n){ recoger(n, l); }); enviar(l); }, 350); }
function vigilar(){
  obs = new MutationObserver(function(ms){
    if (!activo) return;
    for (var i = 0; i < ms.length; i++) {
      var m = ms[i];
      if (m.type === 'characterData') {
        var n = m.target;
        if (puesto.get(n) === n.nodeValue) continue;   // es nuestro propio cambio
        orig.delete(n); puesto.delete(n); cola.push(n);
      } else for (var k = 0; k < m.addedNodes.length; k++) cola.push(m.addedNodes[k]);
    }
    if (cola.length) programar();
  });
  obs.observe(document.documentElement, { childList: true, subtree: true, characterData: true });
}
window.__haloTr = {
  activar: function(){
    if (activo) return; activo = true;
    var l = []; recoger(document.body, l); enviar(l); vigilar();
    if (document.title && LETRA.test(document.title)) wv.postMessage(JSON.stringify({ traducirTitulo: document.title }));
  },
  restaurar: function(){
    activo = false; if (obs) obs.disconnect(); obs = null; esperando = {}; cola = [];
    orig.forEach(function(v, n){ if (puesto.has(n) && n.nodeValue === puesto.get(n)) n.nodeValue = v; });
    for (var i = attrs.length - 1; i >= 0; i--) { var a = attrs[i]; a[0].setAttribute(a[1], a[2]); delete a[0]['__haloTr_' + a[1]]; }
    if (tituloOrig !== null) document.title = tituloOrig;
    orig.clear(); puesto.clear(); attrs = []; tituloOrig = null;
  },
  mostrar: function(texto){
    var viejo = document.getElementById('__halo_trpop'); if (viejo) viejo.remove();
    var s = getSelection(), r = s && s.rangeCount ? s.getRangeAt(0).getBoundingClientRect() : null;
    var osc = matchMedia('(prefers-color-scheme: dark)').matches;
    var c = document.createElement('div'); c.id = '__halo_trpop'; c.textContent = texto;
    c.style.cssText = 'position:fixed;z-index:2147483647;max-width:420px;padding:12px 14px;border-radius:12px;font:14px/1.45 Segoe UI,system-ui,sans-serif;white-space:pre-wrap;box-shadow:0 6px 24px rgba(0,0,0,.18);' +
      (osc ? 'background:#2b2b2b;color:#ececec;border:1px solid #3a3a3a;' : 'background:#fff;color:#1f1f1f;border:1px solid #e6e6e6;');
    document.documentElement.appendChild(c);
    var x = r ? r.left : 20, y = r ? r.bottom + 8 : 20;
    if (y + c.offsetHeight > innerHeight - 8) y = Math.max(8, (r ? r.top : innerHeight) - c.offsetHeight - 8);
    c.style.left = Math.max(8, Math.min(x, innerWidth - c.offsetWidth - 8)) + 'px'; c.style.top = y + 'px';
    var cerrar = function(e){ if (e.type === 'keydown' && e.key !== 'Escape') return; if (e.type === 'mousedown' && c.contains(e.target)) return; c.remove(); document.removeEventListener('mousedown', cerrar, true); document.removeEventListener('keydown', cerrar, true); };
    setTimeout(function(){ document.addEventListener('mousedown', cerrar, true); document.addEventListener('keydown', cerrar, true); }, 0);
  }
};
})();";
}
