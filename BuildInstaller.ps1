param([string]$Iscc = '')
$ErrorActionPreference = 'Stop'
if (!$Iscc) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $Iscc = $command.Source }
}
if (!$Iscc) {
    foreach ($candidate in @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    )) {
        if (Test-Path -LiteralPath $candidate) { $Iscc = $candidate; break }
    }
}
if (!$Iscc -or !(Test-Path -LiteralPath $Iscc)) { throw 'Укажите путь к ISCC.exe через параметр -Iscc.' }
& (Join-Path $PSScriptRoot 'BuildIcon.ps1')
& (Join-Path $PSScriptRoot 'Build.ps1')
& $Iscc (Join-Path $PSScriptRoot 'SplitTok.iss')
if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать движок установки.' }

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$gac = Join-Path $env:WINDIR 'Microsoft.NET\assembly'
$refs = @(
    (Join-Path $gac 'GAC_64\PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll'),
    (Join-Path $gac 'GAC_MSIL\PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll'),
    (Join-Path $gac 'GAC_MSIL\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'),
    (Join-Path $framework 'System.Xaml.dll'),
    (Join-Path $framework 'System.Windows.Forms.dll'),
    (Join-Path $framework 'System.Core.dll'),
    (Join-Path $framework 'System.dll'),
    (Join-Path $framework 'System.Xml.dll')
)
$arguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    ('/out:' + (Join-Path (Split-Path $PSScriptRoot -Parent) 'SplitTok-Setup.exe')),
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'installer\Setup.manifest')),
    ('/win32icon:' + (Join-Path $PSScriptRoot 'SplitTok.ico')))
$arguments += $refs | ForEach-Object { '/reference:' + $_ }
foreach ($resource in @(
    @('installer\Setup.xaml','Setup.xaml'),
    @('SplitTok.png','SplitTok.png'),
    @('WizardHero.png','WizardHero.png'),
    @('build\SplitTok-Engine.exe','SplitTok.Engine.exe')
)) {
    $arguments += '/resource:' + (Join-Path $PSScriptRoot $resource[0]) + ',' + $resource[1]
}
$arguments += Join-Path $PSScriptRoot 'installer\Setup.cs'
& (Join-Path $framework 'csc.exe') $arguments
if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать мастер Material 3.' }
Write-Host 'Готово: SplitTok-Setup.exe'
