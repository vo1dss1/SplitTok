$ErrorActionPreference = 'Stop'
if (!(Test-Path (Join-Path $PSScriptRoot 'SplitTok.ico')) -or !(Test-Path (Join-Path $PSScriptRoot 'SplitTok.png'))) {
    & (Join-Path $PSScriptRoot 'BuildIcon.ps1')
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$gac = Join-Path $env:WINDIR 'Microsoft.NET\assembly'
$refs = @(
    (Join-Path $gac 'GAC_64\PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll'),
    (Join-Path $gac 'GAC_MSIL\PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll'),
    (Join-Path $gac 'GAC_MSIL\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'),
    (Join-Path $framework 'System.Xaml.dll'),
    (Join-Path $framework 'System.Web.Extensions.dll'),
    (Join-Path $framework 'System.IO.Compression.dll'),
    (Join-Path $framework 'System.IO.Compression.FileSystem.dll'),
    (Join-Path $framework 'System.Core.dll'),
    (Join-Path $framework 'System.dll'),
    (Join-Path $framework 'System.Xml.dll')
)
$arguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',('/out:' + (Join-Path $PSScriptRoot 'SplitTok.exe')))
$arguments += '/win32icon:' + (Join-Path $PSScriptRoot 'SplitTok.ico')
$arguments += '/resource:' + (Join-Path $PSScriptRoot 'SplitTok.png') + ',SplitTok.png'
$arguments += $refs | ForEach-Object { '/reference:' + $_ }
$arguments += Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName }
& (Join-Path $framework 'csc.exe') $arguments
if ($LASTEXITCODE -ne 0) { throw "Компиляция завершилась с кодом $LASTEXITCODE" }
Write-Host 'Готово: SplitTok.exe'
