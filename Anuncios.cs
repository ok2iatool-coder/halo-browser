// ───────────────────────── Quitar anuncios dentro de las webs ─────────────────────────
// Lo que no se puede cortar desde la red (vienen del mismo servidor que el contenido):
// - YouTube: se quitan los anuncios de la respuesta del reproductor antes de que la lea; si alguno se cuela,
//   se salta solo. Se ocultan los huecos de anuncios de la portada, las búsquedas y la página del vídeo.
// - X e Instagram: se ocultan los posts marcados como anuncio / promocionado / patrocinado.
// - En cualquier web: se ocultan los huecos típicos de anuncios de Google.
// Solo en la página principal (nunca dentro de marcos de otras webs: captchas, pagos, inicios de sesión).
static class Anuncios
{
    public static string Script(bool activo)
    {
        return "(function(){if(window.top!==window||window.__haloAnuncios)return;var A=window.__haloAnuncios={on:" + (activo ? "true" : "false") + "};" + Cuerpo + "})();";
    }

    const string Cuerpo = @"
var host=location.hostname.replace(/^www\.|^m\./,'');
function css(t){var s=document.createElement('style');s.textContent=t;s.setAttribute('data-halo','anuncios');
  (document.head||document.documentElement).appendChild(s);A.estilos=(A.estilos||[]).concat(s);}
function aplicarCss(){if(A.estilos)A.estilos.forEach(function(s){s.disabled=!A.on;});}
// Huecos de anuncios de Google en cualquier web
var generico='ins.adsbygoogle,[id^=""google_ads_iframe""],[id^=""div-gpt-ad""],iframe[src*=""doubleclick.net""],iframe[src*=""googlesyndication.com""],iframe[id^=""aswift_""]{display:none!important}';

if(host==='youtube.com'||host.slice(-12)==='.youtube.com'){
  // 1) Fuera los anuncios de la respuesta del reproductor (antes de que YouTube la lea)
  var claves=['adPlacements','playerAds','adSlots','adBreakHeartbeatParams'];
  function limpiar(o,n){if(!A.on||!o||typeof o!=='object'||n>3)return o;
    for(var i=0;i<claves.length;i++)if(claves[i] in o)try{delete o[claves[i]];}catch(e){}
    if(o.playerResponse)limpiar(o.playerResponse,n+1);if(o.response)limpiar(o.response,n+1);return o;}
  var parse=JSON.parse;JSON.parse=function(){return limpiar(parse.apply(this,arguments),0);};
  var rjson=Response.prototype.json;Response.prototype.json=function(){return rjson.apply(this,arguments).then(function(o){return limpiar(o,0);});};
  var guardado;try{Object.defineProperty(window,'ytInitialPlayerResponse',{configurable:true,get:function(){return guardado;},set:function(v){guardado=limpiar(v,0);}});}catch(e){}
  // 2) Si alguno se cuela: silenciado, al final y 'Saltar'
  setInterval(function(){
    if(!A.on||document.hidden)return;
    var p=document.querySelector('#movie_player.ad-showing,.html5-video-player.ad-showing');
    var b=document.querySelector('.ytp-skip-ad-button,.ytp-ad-skip-button,.ytp-ad-skip-button-modern,.videoAdUiSkipButton');
    if(b)try{b.click();}catch(e){}
    if(p){var v=p.querySelector('video');if(v){v.muted=true;if(isFinite(v.duration)&&v.duration>0)v.currentTime=v.duration;}}
  },300);
  // 3) Huecos de anuncios de la portada, búsquedas y página del vídeo
  css(generico+'ytd-ad-slot-renderer,ytd-in-feed-ad-layout-renderer,ytd-promoted-sparkles-web-renderer,ytd-display-ad-renderer,'+
    'ytd-promoted-video-renderer,ytd-banner-promo-renderer,ytd-statement-banner-renderer,ytd-companion-slot-renderer,'+
    'ytd-action-companion-ad-renderer,ytd-player-legacy-desktop-watch-ads-renderer,#masthead-ad,#player-ads,'+
    '.ytd-rich-item-renderer:has(> ytd-ad-slot-renderer),ytd-rich-item-renderer:has(ytd-ad-slot-renderer),'+
    'ytd-rich-section-renderer:has(ytd-statement-banner-renderer),.ytp-ad-overlay-container,.ytp-ad-text-overlay,'+
    'ytm-promoted-sparkles-web-renderer,ad-slot-renderer{display:none!important}');
}
else if(host==='x.com'||host==='twitter.com'||host==='instagram.com'){
  // Posts marcados como anuncio: se mira la etiqueta pequeña de la cabecera del post
  var marcas=/^(Ad|Ads|Anuncio|Promocionado|Promoted|Patrocinado|Sponsored|Publicidad|Pubblicità|Anzeige|Sponsorisé)$/;
  var X=host!=='instagram.com',sel=X?'article[data-testid=""tweet""]':'article';
  function esAnuncio(a){
    if(X&&a.querySelector('[data-testid=""placementTracking""]')&&!a.querySelector('time'))return true;
    var sp=a.querySelectorAll(X?'span':'header span, header a, header div');
    for(var i=0;i<sp.length&&i<60;i++){var t=sp[i].childElementCount?'':(sp[i].textContent||'').trim();if(t&&t.length<16&&marcas.test(t))return true;}
    return false;}
  var pend=false;
  function revisar(){pend=false;if(!A.on)return;var as=document.querySelectorAll(sel);
    for(var i=0;i<as.length;i++){var a=as[i];if(a.__haloVisto)continue;a.__haloVisto=1;
      if(esAnuncio(a)){var c=X?(a.closest('[data-testid=""cellInnerDiv""]')||a):a;c.style.setProperty('display','none','important');c.setAttribute('data-halo-anuncio','1');}}}
  new MutationObserver(function(){if(!pend){pend=true;setTimeout(revisar,250);}}).observe(document.documentElement,{childList:true,subtree:true});
  A.mostrar=function(){document.querySelectorAll('[data-halo-anuncio]').forEach(function(c){c.style.removeProperty('display');c.removeAttribute('data-halo-anuncio');});
    document.querySelectorAll(sel).forEach(function(a){a.__haloVisto=0;});};
}
else css(generico);
A.cambiar=function(si){A.on=si;aplicarCss();if(!si&&A.mostrar)A.mostrar();};
";
}
