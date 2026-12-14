// ───────────────────────── Frenar vídeos automáticos ─────────────────────────
// Los vídeos y GIF SIN SONIDO que una web reproduce sola (el feed de X, las vistas previas de YouTube,
// fondos animados…) se quedan quietos hasta que los pulses. Se descargan, decodifican y dibujan
// aunque no los mires: es lo que más CPU, GPU y datos gasta en esas webs.
// La web recibe el mismo "no" que da un navegador cuando no permite la reproducción automática
// (NotAllowedError): las webs ya saben qué hacer y muestran su botón de play.
// Los vídeos con sonido no se tocan, y al pulsar uno se reproduce normal.
static class Freno
{
    public static string Script(bool activo)
    {
        // Solo en la página principal: dentro de marcos de otras webs (captchas, pagos, inicios de sesión)
        // no se toca nada; el captcha de Google comprueba que las funciones del navegador sean las originales
        return "(function(){if(window.top!==window||window.__haloFreno)return;var F=window.__haloFreno={on:" + (activo ? "true" : "false") + "};" + Cuerpo + "})();";
    }

    const string Cuerpo = @"
var ok=new WeakSet(),play=HTMLMediaElement.prototype.play;
function frenar(v){return F.on&&v instanceof HTMLVideoElement&&v.muted&&!ok.has(v);}
HTMLMediaElement.prototype.play=function(){
  if(frenar(this)){try{this.autoplay=false;}catch(e){}
    return Promise.reject(new DOMException('Halo: vídeo sin sonido en pausa hasta que lo pulses','NotAllowedError'));}
  return play.apply(this,arguments);
};
// Los que arrancan solos por el atributo autoplay
document.addEventListener('play',function(e){var v=e.target;if(frenar(v)){try{v.pause();}catch(x){}}},true);
// Pulsar un vídeo (aunque lo tape otra capa de la web) lo deja reproducirse
function permitir(e){
  if(!F.on)return;
  var els=document.elementsFromPoint?document.elementsFromPoint(e.clientX,e.clientY):[];
  for(var i=0;i<els.length;i++){
    var v=els[i] instanceof HTMLVideoElement?els[i]:(els[i].querySelector?els[i].querySelector('video'):null);
    if(v&&!ok.has(v)){var r=v.getBoundingClientRect();
      if(e.clientX>=r.left&&e.clientX<=r.right&&e.clientY>=r.top&&e.clientY<=r.bottom){ok.add(v);break;}}
  }
};
document.addEventListener('pointerdown',permitir,true);
document.addEventListener('keydown',function(e){var a=document.activeElement;if(a&&a.querySelector){var v=a instanceof HTMLVideoElement?a:a.querySelector('video');if(v)ok.add(v);}},true);
";
}
