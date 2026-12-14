# Prepara una versión para publicar en GitHub (Releases). No abre nada.
#   1) Sube la versión en Navegador.cs (AssemblyVersion) y en instalador\Instalador.cs
#   2) Ejecuta:  .\publicar.ps1
# Deja en la carpeta "dist":  Halo.exe (para las actualizaciones automáticas), HydrogenSetup.exe (instalador) y Hydrogen-portable.zip
Set-Location $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$refs = '/r:Navegador\Microsoft.Web.WebView2.Core.dll','/r:Navegador\Microsoft.Web.WebView2.WinForms.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll'
$fuentes = 'Navegador.cs','Ajustes.cs','Paneles.cs','Pin.cs','Extensiones.cs','Localhost.cs','Gemini.cs','Atajos.cs','Contrasenas.cs','Portapapeles.cs','Traductor.cs','Freno.cs','Anuncios.cs','Descargas.cs','Tutorial.cs','MenuExtensiones.cs'

# 1. El navegador
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:x64 /win32icon:recursos\hydrogen.ico "/out:$dist\Halo.exe" @refs '/resource:recursos\logo.png,logo.png' @fuentes
if ($LASTEXITCODE -ne 0) { throw 'Error al compilar el navegador' }
Copy-Item Navegador\Microsoft.Web.WebView2.Core.dll, Navegador\Microsoft.Web.WebView2.WinForms.dll, Navegador\WebView2Loader.dll $dist -Force

# 2. Firma (solo si tienes certificado: ver firmar.ps1)
& (Join-Path $PSScriptRoot 'firmar.ps1') "$dist\Halo.exe"

# 3. El instalador, con el navegador dentro
$res = @("/resource:$dist\Halo.exe,Halo.exe", "/resource:$dist\Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Core.dll",
         "/resource:$dist\Microsoft.Web.WebView2.WinForms.dll,Microsoft.Web.WebView2.WinForms.dll", "/resource:$dist\WebView2Loader.dll,WebView2Loader.dll",
         '/resource:recursos\logo.png,logo.png')
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /win32icon:recursos\hydrogen.ico "/out:$dist\HydrogenSetup.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll @res instalador\Instalador.cs
if ($LASTEXITCODE -ne 0) { throw 'Error al compilar el instalador' }
& (Join-Path $PSScriptRoot 'firmar.ps1') "$dist\HydrogenSetup.exe"

# 4. Versión portable (sin instalar)
$zip = "$dist\Hydrogen-portable.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$dist\Halo.exe", "$dist\Microsoft.Web.WebView2.Core.dll", "$dist\Microsoft.Web.WebView2.WinForms.dll", "$dist\WebView2Loader.dll" -DestinationPath $zip

$v = (Get-Item "$dist\Halo.exe").VersionInfo.FileVersion
"Listo: versión $v en $dist"
"Para publicarla:  gh release create v$v dist\Halo.exe dist\HydrogenSetup.exe dist\Hydrogen-portable.zip --title ""Hydrogen $v"""
