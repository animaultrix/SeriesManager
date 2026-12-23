$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Force .tools/sdk,.tools/player | Out-Null
function Get-VerifiedArchive($url,$file,$hash,$algo,$target){
if(!(Test-Path $file)){curl.exe -fsSL --retry 2 -o $file $url}
if((Get-FileHash $file -Algorithm $algo).Hash -ne $hash){throw "Hash incorrecto: $file"}
tar.exe -xmf $file -C $target
if($LASTEXITCODE){throw 'Error al extraer'}
}
Get-VerifiedArchive https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261210/mpv-x86_64-20261210-git-afd386480c.7z .tools/mpv.7z f91b579ecbbf620c7dcd4de100e5a79589fb5ea224e9d2e95c78c792d5eea63a SHA256 .tools/player
Get-VerifiedArchive https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip .tools/sdk.zip 0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282 SHA512 .tools/sdk

foreach($name in 'Copyright','LICENSE.GPL','LICENSE.LGPL'){
    curl.exe -fsSL "https://raw.githubusercontent.com/mpv-player/mpv/afd386480c/$name" -o ".tools/mpv-$name.txt"
    if ($LASTEXITCODE) { throw "No se pudo obtener $name de MPV" }
}
$env:DOTNET_CLI_HOME="$PWD\.tools"; $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; $env:DOTNET_NOLOGO='1'; $env:NUGET_PACKAGES="$PWD\.tools\nuget"; $ErrorActionPreference='Stop'; 
.tools/sdk/dotnet restore Tests -p:NuGetAudit=false
if ($LASTEXITCODE) { throw 'No se pudo restaurar .NET' }

New-Item -ItemType Directory -Force .tools/paquetes | Out-Null
Get-ChildItem .tools/nuget -File -Recurse -Filter *.nupkg | Copy-Item -Destination .tools/paquetes