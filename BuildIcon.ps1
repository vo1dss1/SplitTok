$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$build = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $build | Out-Null
& (Join-Path $framework 'csc.exe') /nologo /target:exe /reference:System.Drawing.dll (('/out:' + (Join-Path $build 'MakeIcon.exe'))) (Join-Path $build 'MakeIcon.cs') (Join-Path $build 'WizardArt.cs')
if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать генератор иконки.' }
& (Join-Path $build 'MakeIcon.exe') $PSScriptRoot
if ($LASTEXITCODE -ne 0) { throw 'Не удалось создать иконку.' }
