param([switch]$Naruto)
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_HOME="$PWD\.tools"; $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $env:DOTNET_NOLOGO='1'; $env:NUGET_PACKAGES="$PWD\.tools\nuget"; $ErrorActionPreference='Stop'; 
$out='dist/SeriesManager'
if ($Naruto -and (Test-Path "$out/Datos")) { throw 'La carpeta Datos ya existe. Se evita sobrescribir la biblioteca.' }
.tools/sdk/dotnet publish App -c Release -o $out -p:PublishSingleFile=true -p:DebugType=None --no-restore
if ($LASTEXITCODE) { throw 'No se pudo publicar' }
New-Item -ItemType Directory -Force "$out/MPV/portable_config","$out/Licencias" | Out-Null
Copy-Item .tools/player/mpv.exe,.tools/player/d3dcompiler_43.dll,.tools/player/mpv/fonts.conf "$out/MPV"
Copy-Item .tools/mpv-*.txt,.tools/sdk/LICENSE.txt,.tools/sdk/ThirdPartyNotices.txt "$out/Licencias"
Copy-Item .tools/nuget/microsoft.windowsdesktop.app.runtime.win-x64/10.0.16/LICENSE "$out/Licencias/WindowsDesktop.txt"
Copy-Item README.md "$out/LEEME.txt"
if ($Naruto) {
    .tools/sdk/dotnet run --project Tests --no-restore -c Release -- --real --seed
    if ($LASTEXITCODE) { throw 'No se completó la carga de Naruto' }
}
Write-Output "Aplicación lista en $out/SeriesManager.exe"
