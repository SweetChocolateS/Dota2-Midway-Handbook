param([string]$App=(Join-Path $PSScriptRoot '..\bin\迷乱奇境手册.exe'))
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$out=Join-Path $PSScriptRoot '..\bin\ContinuityChecks.exe'
& "$fx\csc.exe" /nologo /codepage:65001 /target:exe "/out:$out" /r:System.Drawing.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\System.Xaml.dll" (Join-Path $PSScriptRoot 'ContinuityChecks.cs') (Join-Path $PSScriptRoot 'ScanPreviewChecks.cs') (Join-Path $PSScriptRoot 'CatalogChecks.cs')
if($LASTEXITCODE -ne 0){throw 'test build failed'}
& $out ([IO.Path]::GetFullPath($App))
if($LASTEXITCODE -ne 0){throw 'checks failed'}
