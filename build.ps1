param(
    [Parameter(Mandatory = $true)][string]$GameDirectory,
    [Parameter(Mandatory = $true)][string]$Compiler,
    [string[]]$Mods = @('BatchLabeler', 'InstantAppraisal', 'PagedWarehouse')
)

$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDirectory 'Probably Stolen_Data\Managed'
$assemblies = @(
    'Assembly-CSharp.dll',
    '0Harmony.dll',
    'UnityEngine.CoreModule.dll',
    'UnityEngine.InputLegacyModule.dll',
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

$helpText = (& $Compiler '/?' 2>&1) -join "`n"
$commonFlags = @('/nologo', '/target:library', '/optimize+', '/codepage:65001')
if ($helpText -match '/deterministic') {
    $commonFlags += '/deterministic'
}

foreach ($mod in $Mods) {
    $sourceFolder = Join-Path $PSScriptRoot "mods\$mod"
    $outputFolder = Join-Path $PSScriptRoot "dist\$mod"
    New-Item -ItemType Directory -Force -Path $outputFolder | Out-Null
    $output = Join-Path $outputFolder "$mod.dll"
    $source = Join-Path $sourceFolder "$mod.cs"
    & $Compiler @commonFlags "/out:$output" @references $source
    if ($LASTEXITCODE -ne 0) {
        throw "$mod compilation failed with exit code $LASTEXITCODE."
    }
    Copy-Item -LiteralPath (Join-Path $sourceFolder 'manifest.xml') -Destination $outputFolder -Force
    Write-Host "Built $mod -> $output"
}
