$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = $PSScriptRoot
$downloads = Join-Path $root '.downloads'
$tools = Join-Path $root 'tools'
New-Item -ItemType Directory -Force $downloads,$tools | Out-Null

function Get-VerifiedFile([string]$Url, [string]$Name, [string]$Hash) {
    $file = Join-Path $downloads $Name
    if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Hash) {
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $file
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Hash) { throw "Неверная контрольная сумма $Name" }
    return $file
}
function Get-Wheel([string]$Package, [string]$Version, [string]$Name, [string]$Hash) {
    $meta = Invoke-RestMethod -Uri "https://pypi.org/pypi/$Package/$Version/json"
    $asset = $meta.urls | Where-Object filename -EQ $Name | Select-Object -First 1
    if (!$asset) { throw "Не найден пакет $Name" }
    return Get-VerifiedFile $asset.url $Name $Hash
}

$python = Join-Path $tools 'python'
$deno = Join-Path $tools 'deno.exe'
$ffmpeg = Join-Path $tools 'ffmpeg'
if ((Test-Path (Join-Path $python 'python.exe')) -and (Test-Path $deno) -and
    (Test-Path (Join-Path $ffmpeg 'ffmpeg.exe')) -and (Test-Path (Join-Path $ffmpeg 'ffprobe.exe')) -and
    (Test-Path (Join-Path $python 'Lib/site-packages/yt_dlp/__main__.py'))) {
    Write-Host 'Компоненты уже подготовлены.'
    return
}
$stage = Join-Path $downloads ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null
$pyZip = Get-VerifiedFile 'https://api.nuget.org/v3-flatcontainer/python/3.13.17/python.3.13.17.nupkg' 'python.zip' 'dce409744b088f94c6e37ba41f8100c384c27e029e843237364c602d30d475e5'
$denoZip = Get-VerifiedFile 'https://registry.npmjs.org/@deno/win32-x64/-/win32-x64-2.9.10.tgz' 'deno.tgz' '16075444f8f2e0a6a2d8b4774d26d19c16bc2117555ec7360820c3737458e582'
$ffZip = Get-VerifiedFile 'https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip' 'ffmpeg.zip' 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'
$wheel = Get-Wheel 'yt-dlp' '2026.12.12' 'yt_dlp-2026.12.12-py3-none-any.whl' '76b13e5485f34841bf10807be1103bb9d8e0551c0aef9aedbfd0e8eb69d9d974'
$ejs = Get-Wheel 'yt-dlp-ejs' '0.9.0' 'yt_dlp_ejs-0.9.0-py3-none-any.whl' '26645e3c6ef8cf9fe1ecd99fbbc56c4e2571ee00d0e405bf042b8ceeed55659b'
[IO.Compression.ZipFile]::ExtractToDirectory($pyZip,(Join-Path $stage 'py'))
[IO.Compression.ZipFile]::ExtractToDirectory($ffZip,(Join-Path $stage 'ff'))
& tar.exe -xf $denoZip -C $stage
if ($LASTEXITCODE -ne 0) { throw 'Не удалось распаковать Deno.' }
New-Item -ItemType Directory -Force $python,$ffmpeg | Out-Null
Copy-Item -Path (Join-Path $stage 'py/tools/*') -Destination $python -Recurse -Force
Copy-Item -LiteralPath (Join-Path $stage 'package/deno.exe') -Destination $deno -Force
Copy-Item -LiteralPath (Join-Path $stage 'package/README.md') -Destination (Join-Path $tools 'deno-README.md') -Force
$ffRoot = Get-ChildItem (Join-Path $stage 'ff') -Directory | Select-Object -First 1
foreach ($name in 'ffmpeg.exe','ffprobe.exe') { Copy-Item -LiteralPath (Join-Path $ffRoot.FullName "bin/$name") -Destination $ffmpeg -Force }
Copy-Item -LiteralPath (Join-Path $ffRoot.FullName 'LICENSE') -Destination $ffmpeg -Force
$site = Join-Path $python 'Lib/site-packages'
New-Item -ItemType Directory -Force $site | Out-Null
foreach ($file in $wheel,$ejs) { [IO.Compression.ZipFile]::ExtractToDirectory($file,$site) }
Copy-Item -LiteralPath (Join-Path $root 'ThirdPartyNotices.txt') -Destination (Join-Path $tools 'THIRD-PARTY-NOTICES.txt') -Force
& (Join-Path $python 'python.exe') -m yt_dlp --version
if ($LASTEXITCODE -ne 0) { throw 'Не удалось запустить yt-dlp.' }
Write-Host "Компоненты готовы. Временные архивы находятся в $downloads."
