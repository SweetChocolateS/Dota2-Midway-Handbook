param([string]$App=(Join-Path $PSScriptRoot '..\bin\迷乱奇境手册.exe'))
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$out=Join-Path $PSScriptRoot '..\bin\ContinuityChecks.exe'
& "$fx\csc.exe" /nologo /codepage:65001 /target:exe "/out:$out" /r:System.Drawing.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\System.Xaml.dll" (Join-Path $PSScriptRoot 'ContinuityChecks.cs') (Join-Path $PSScriptRoot 'ScanPreviewChecks.cs') (Join-Path $PSScriptRoot 'CatalogChecks.cs') (Join-Path $PSScriptRoot 'PartyChecks.cs')
if($LASTEXITCODE -ne 0){throw 'test build failed'}
& $out ([IO.Path]::GetFullPath($App))
if($LASTEXITCODE -ne 0){throw 'checks failed'}

# Run the deterministic simulation and in-process WPF checks against a private copy.
$simDir=Join-Path ([IO.Path]::GetTempPath()) ('MidwaySimAssembly-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($simDir) | Out-Null
$simOut=Join-Path $simDir 'SimChecks.exe'
$testApp=Join-Path $simDir ([Reflection.AssemblyName]::GetAssemblyName([IO.Path]::GetFullPath($App)).Name+'.exe')
try {
    Copy-Item -LiteralPath $App -Destination $testApp
    & "$fx\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe "/out:$simOut" "/r:$testApp" /r:System.Web.Extensions.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\UIAutomationProvider.dll" "/r:$fx\System.Xaml.dll" (Join-Path $PSScriptRoot 'SimChecks.cs') (Join-Path $PSScriptRoot 'SimWindow.cs')
    if($LASTEXITCODE -ne 0){throw 'simulation test build failed'}
    & $simOut
    if($LASTEXITCODE -ne 0){throw 'simulation checks failed'}
} finally {
    [IO.File]::Delete($simOut)
    [IO.File]::Delete($testApp)
    [IO.Directory]::Delete($simDir)
}
