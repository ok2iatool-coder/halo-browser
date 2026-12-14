# Compila el navegador para probarlo en tu PC.
# Si Halo está abierto, deja la versión nueva al lado (Navegador.nuevo.exe) y sale el botón "Actualizar".
Set-Location $PSScriptRoot
$abierto = [bool](Get-Process Navegador -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $PSScriptRoot 'Navegador\Navegador.exe') })
$out = if ($abierto) { 'Navegador\Navegador.nuevo.exe' } else { 'Navegador\Navegador.exe' }
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:recursos\hydrogen.ico "/out:$out" /r:Navegador\Microsoft.Web.WebView2.Core.dll /r:Navegador\Microsoft.Web.WebView2.WinForms.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:System.Security.dll /resource:recursos\logo.png,logo.png /resource:recursos\hydrogen.ico,hydrogen.ico Navegador.cs Ajustes.cs Paneles.cs Pin.cs Extensiones.cs Localhost.cs Gemini.cs Atajos.cs Contrasenas.cs Portapapeles.cs Traductor.cs Freno.cs Anuncios.cs Descargas.cs Tutorial.cs MenuExtensiones.cs
"Compilado en $out"
