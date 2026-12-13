# Firma digital (quita el aviso azul "Windows protegió su PC").
# Necesitas un certificado de firma de código. Opciones:
#   - SignPath Foundation: gratis para proyectos de código abierto (hay que solicitarlo).
#   - Azure Trusted Signing: unos 10 $/mes.
#   - Un certificado OV/EV de una autoridad (Sectigo, DigiCert…): de 70 a 300 $/año.
# Cuando lo tengas, guarda el .pfx como  firma\certificado.pfx  y su contraseña en la variable de entorno HALO_PFX_CLAVE.
param([string]$archivo)
$pfx = Join-Path $PSScriptRoot 'firma\certificado.pfx'
if (-not (Test-Path $pfx)) { "Sin certificado: $archivo queda sin firmar"; return }
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $signtool) { "No se encuentra signtool.exe"; return }
& $signtool.FullName sign /f $pfx /p $env:HALO_PFX_CLAVE /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /d "Halo Browser" $archivo
