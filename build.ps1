[CmdletBinding()]
param(
    [string] $OutFile,
    [string] $IconDir
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $OutFile) { $OutFile = Join-Path $root 'bin\迷乱奇境手册.exe' }
$OutFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutFile)

if ($IconDir) {
    $IconDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($IconDir)
} else {
    # Keep artwork together in the source distribution and refresh the cache on change.
    $archive = Join-Path $root 'icons.zip'
    if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'Missing icons.zip' }
    $digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
    $IconDir = Join-Path $root ('bin\icons-' + $digest.Substring(0,16))
    if (-not (Test-Path -LiteralPath $IconDir -PathType Container)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $staging = Join-Path $root ('bin\icons-' + [Guid]::NewGuid().ToString('N'))
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $staging)
        [IO.Directory]::Move($staging, $IconDir)
    }
}
if (-not (Test-Path -LiteralPath $IconDir -PathType Container)) { throw "Missing icon directory: $IconDir" }
$icons = @(Get-ChildItem -LiteralPath $IconDir -Filter '*.png' -File | Sort-Object Name)
if ($icons.Count -eq 0) { throw "No PNGs found in $IconDir" }

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
}
$csc = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw 'The Windows .NET Framework 4.x C# compiler is required.' }

$sources = @(
    'Simulation.cs','SimulationMath.cs','SimulationLinks.cs','SimConditions.cs','SimScenarios.cs','SimSynergies.cs',
    'SimHudData.cs','SimVitals.cs','SimArt.cs','SimHud.cs','SimOverview.cs','SimStage.cs','SimTooltip.cs','SimPicker.cs',
    'SimPage.cs','SimInventory.cs','SimGems.cs','SimReport.cs','SimOptions.cs',
    'Atlas.cs','PartyMatcher.cs','PartyReader.cs','PartyPanel.cs','ShuffleCapture.cs','ShuffleDuplication.cs','ShuffleEngine.cs','ShuffleLive.cs','ShufflePage.cs',
    'ShotScanner.cs','ScanPage.cs','Augments.cs','Collection.cs','CollectionStore.cs','Details.cs','Souvenirs.cs'
)
foreach ($file in ($sources + @('Catalog.json','Simulation.json','SimHud.json','hud.zip','PartyLooks.txt','Theme.xaml','app.ico','app.manifest'))) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) { throw "Missing project input: $file" }
}

$catalog = [IO.File]::ReadAllText((Join-Path $root 'Catalog.json'),[Text.Encoding]::UTF8) | ConvertFrom-Json
foreach ($property in $catalog.icons.PSObject.Properties) {
    if (-not (Test-Path -LiteralPath (Join-Path $IconDir $property.Value) -PathType Leaf)) {
        throw "Missing catalog artwork: $($property.Value)"
    }
}

$lines = [Collections.Generic.List[string]]::new()
foreach ($line in '/nologo','/target:winexe','/platform:anycpu','/optimize+','/debug-','/codepage:65001') {
    $lines.Add($line)
}
$lines.Add('/out:"' + $OutFile + '"')
$lines.Add('/win32icon:"' + (Join-Path $root 'app.ico') + '"')
$lines.Add('/win32manifest:"' + (Join-Path $root 'app.manifest') + '"')
foreach ($lib in 'System.dll','System.Core.dll','System.IO.Compression.dll','System.Drawing.dll','System.Xml.dll','System.Xaml.dll','System.Web.Extensions.dll',
                     'WPF\WindowsBase.dll','WPF\PresentationFramework.dll','WPF\PresentationCore.dll',
                     'WPF\UIAutomationTypes.dll','WPF\UIAutomationProvider.dll','WPF\UIAutomationClient.dll') {
    $file = Join-Path $framework $lib
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing .NET Framework assembly: $file" }
    $lines.Add('/reference:"' + $file + '"')
}
foreach ($file in 'Catalog.json','Simulation.json','SimHud.json','hud.zip','PartyLooks.txt','Theme.xaml','app.ico') {
    $lines.Add('/resource:"' + (Join-Path $root $file) + '",' + $file.ToLowerInvariant())
}
foreach ($png in $icons) {
    $lines.Add('/resource:"' + $png.FullName + '",art.' + $png.Name)
}
foreach ($file in $sources) { $lines.Add('"' + (Join-Path $root $file) + '"') }

[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($OutFile)) | Out-Null
# A UTF-8 response file also avoids the command-line length limit on Windows.
$responseFile = [IO.Path]::GetTempFileName()
try {
    [IO.File]::WriteAllLines($responseFile,$lines.ToArray(),[Text.UTF8Encoding]::new($true))
    & $csc ('@' + $responseFile)
    if ($LASTEXITCODE -ne 0) { throw "C# compiler exited with code $LASTEXITCODE." }
    Write-Output "Built $OutFile ($($icons.Count) embedded PNGs)."
} finally {
    [IO.File]::Delete($responseFile)
}
