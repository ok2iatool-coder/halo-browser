# Lee cada frase con una voz española de Windows y guarda un WAV por frase.
# Uso: powershell -File voz.ps1 frases.txt carpeta [Pablo|Laura|Helena] [velocidad]
param([string]$frases, [string]$carpeta, [string]$voz = "Pablo", [double]$velocidad = 1.05)

Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
function Esperar($op, [Type]$tipo) { $t = $asTask.MakeGenericMethod($tipo).Invoke($null, @($op)); $t.Wait(-1) | Out-Null; $t.Result }

[Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime] | Out-Null
[Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime] | Out-Null

$s = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
$v = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices | Where-Object { $_.DisplayName -like "*$voz*" -and $_.Language -like 'es*' } | Select-Object -First 1
if (-not $v) { throw "No encuentro la voz $voz" }
$s.Voice = $v
$s.Options.SpeakingRate = $velocidad
New-Item -ItemType Directory -Force $carpeta | Out-Null

foreach ($linea in [IO.File]::ReadAllLines($frases, [Text.Encoding]::UTF8)) {
    $id, $texto = $linea -split "`t", 2
    $flujo = Esperar ($s.SynthesizeTextToStreamAsync($texto)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
    $lector = New-Object Windows.Storage.Streams.DataReader($flujo.GetInputStreamAt(0))
    $n = [uint32]$flujo.Size
    Esperar ($lector.LoadAsync($n)) ([uint32]) | Out-Null
    $bytes = New-Object byte[] $n
    $lector.ReadBytes($bytes)
    [IO.File]::WriteAllBytes((Join-Path $carpeta "$id.wav"), $bytes)
}
"Voz: $($v.DisplayName) - $((Get-ChildItem $carpeta -Filter *.wav).Count) frases"
