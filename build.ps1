param(
    [Parameter(Mandatory = $true)][string]$GameDirectory,
    [Parameter(Mandatory = $true)][string]$Compiler
)

$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDirectory 'Probably Stolen_Data\Managed'
$sourceFolder = Join-Path $PSScriptRoot 'mods\BatchLabeler'
$outputFolder = Join-Path $PSScriptRoot 'dist\BatchLabeler'
$assemblies = @(
    'Assembly-CSharp.dll',
    '0Harmony.dll',
    'UnityEngine.CoreModule.dll',
    'UnityEngine.UI.dll',
    'UnityEngine.UIModule.dll',
    'UnityEngine.AudioModule.dll',
    'Unity.TextMeshPro.dll',
    'netstandard.dll'
)

$references = foreach ($assembly in $assemblies) {
    $reference = Get-Item -LiteralPath (Join-Path $managed $assembly)
    "/reference:$($reference.FullName)"
}

New-Item -ItemType Directory -Force -Path $outputFolder | Out-Null
$output = Join-Path $outputFolder 'BatchLabeler.dll'
$source = Join-Path $sourceFolder 'BatchLabeler.cs'
& $Compiler /nologo /target:library /deterministic /optimize+ /codepage:65001 "/out:$output" @references $source
if ($LASTEXITCODE -ne 0) {
    throw "BatchLabeler compilation failed with exit code $LASTEXITCODE."
}
Copy-Item -LiteralPath (Join-Path $sourceFolder 'manifest.xml') -Destination $outputFolder
