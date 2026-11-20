param([string]$BuildDirectory)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) { $BuildDirectory = Join-Path $repository 'Build' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work = Join-Path $temporaryRoot ('uzb-slope-texture-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    Copy-Item -LiteralPath (Join-Path $BuildDirectory 'Builder.exe') -Destination $work
    $output = Join-Path $work 'SlopeTextureUsageIntegration.exe'
    & $compiler /nologo /platform:x64 "/out:$output" "/r:$BuildDirectory/Builder.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'SlopeTextureUsageIntegration.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile slope texture integration tests.' }
    & $output $BuildDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Slope texture integration regression failed.' }
}
finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if (-not $resolved.StartsWith($temporaryRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or
        -not ([IO.Path]::GetFileName($resolved)).StartsWith('uzb-slope-texture-tests-')) {
        throw "Refusing to remove an unexpected test directory: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
