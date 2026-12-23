# Vuelve a resolver todas las rutas desde esta carpeta al cambiar de unidad.
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_ROOT="$PSScriptRoot\.tools\sdk"
$env:DOTNET_CLI_HOME="$PSScriptRoot\.tools"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:DOTNET_NOLOGO='1'
$env:NUGET_PACKAGES="$PSScriptRoot\.tools\nuget"
$env:DOTNET_CLI_USE_MSBUILD_SERVER='0'
$env:UseSharedCompilation='false'
$env:MSBUILDDISABLENODEREUSE='1'
$env:TEMP="$PSScriptRoot\.tools\temp"
$env:TMP=$env:TEMP
New-Item -ItemType Directory -Force -Path $env:TEMP | Out-Null
if (!(Test-Path '.tools/sdk/dotnet.exe') -or !(Test-Path '.tools/paquetes/*.nupkg')) {
    throw 'Faltan las herramientas locales. Para preparar una copia recién clonada usa Preparar.ps1 y Publicar.ps1.'
}
.tools/sdk/dotnet restore Tests --source "$PSScriptRoot\.tools\paquetes" --force -p:NuGetAudit=false
if ($LASTEXITCODE) {throw 'No se pudo restaurar desde los paquetes del disco.'}
& ./Publicar.ps1
if ($LASTEXITCODE) {throw 'Error al compilar.'}
