# Halo Browser

Un navegador para Windows ligero y minimalista. Ocupa **1 MB**.

![Logo](recursos/logo.png)

## Descargar

Ve a **[Releases](../../releases/latest)** y descarga **HaloSetup.exe**. Se instala en tu usuario, sin pedir permisos de administrador.

¿Sin instalar? Descarga **Halo-portable.zip**, descomprímelo y abre `Halo.exe`.

> Windows puede mostrar "Windows protegió su PC" porque el programa aún no está firmado. Pulsa **Más información → Ejecutar de todas formas**.

## Qué tiene

- **Muy ligero**: usa el motor WebView2 de Microsoft que ya viene con Windows, así que el programa ocupa 1 MB y gasta poca memoria.
- **Gemini en el inicio**: pulsa la estrella y pregunta sin salir de la página. Opcional: pon tu clave gratis de Google AI Studio en Configuración para respuestas más rápidas.
- **Perfiles con PIN**: varias cuentas separadas, cada una con su PIN.
- **Contraseñas**: ves las guardadas, protegidas con el PIN de tu perfil.
- **Buscar lo que seleccionas**: selecciona texto y pulsa "Buscar en Google" (o tu buscador).
- **Portapapeles de imágenes**: las imágenes que copias se guardan para volver a usarlas.
- **Bloqueo de anuncios**, extensiones de Chrome, tema claro y oscuro.
- **Pestañas que se congelan** cuando no las usas, para ahorrar memoria.
- **Para programadores**: abre solo los servidores `localhost` de Claude Code.
- **Se actualiza solo**: cuando hay una versión nueva aparece el botón "Actualizar" y se reabre con tus mismas pestañas.

## Requisitos

Windows 10 u 11 con el [motor WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) (ya viene instalado en casi todos los equipos; el instalador lo comprueba).

## Compilar

Solo hace falta Windows (usa el compilador `csc.exe` de .NET Framework 4, que viene con Windows):

```powershell
.\compilar.ps1     # para probar
.\publicar.ps1     # crea Halo.exe, HaloSetup.exe y Halo-portable.zip en dist\
```

## Licencia

MIT. Halo Browser no tiene relación con Microsoft, Google ni la saga Halo.
