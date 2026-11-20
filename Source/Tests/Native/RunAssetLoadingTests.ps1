param([string]$BuildDirectory)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) { $BuildDirectory = Join-Path $repository 'Build' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work = Join-Path $temporaryRoot ('uzb-asset-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    & robocopy $BuildDirectory $work /E /XD ResourceIndexCache Restore /XF *.pdb UZBuilder.log UZBuilder.cfg UZBCrash.txt /NFL /NDL /NJH /NJS /NP *> (Join-Path $work 'copy.log')
    if ($LASTEXITCODE -ge 8) { throw 'Could not stage the disposable editor.' }
    $fixtureTool = Join-Path $work 'MapPackageIntegration.exe'
    & $compiler /nologo /platform:x64 "/out:$fixtureTool" "/r:$work/Builder.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll (Join-Path $PSScriptRoot 'MapPackageIntegration.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the map fixture generator.' }
    & $fixtureTool --fixture (Join-Path $work 'fixture') | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the disposable map.' }
    $output = Join-Path $work 'AssetLoadingIntegration.exe'
    & $compiler /nologo /platform:x64 "/out:$output" "/r:$work/Builder.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'AssetLoadingIntegration.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the asset loading tests.' }
    Copy-Item -LiteralPath (Join-Path $work 'Builder.exe.config') -Destination ($output + '.config')
    # The fixture terminates only its own isolated editor process after writing its report.
    Start-Process -FilePath $output -ArgumentList '--expect-fixed' -WindowStyle Hidden -Wait
    $report = Get-Content -LiteralPath (Join-Path $work 'asset-load-report.txt') -Raw
    Write-Output $report
    if ($report -notmatch '(?m)^DONE 24 checks\r?$' -or $report -match '(?m)^FAIL ') {
        throw 'Asset loading/render regression failed.'
    }
}
finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if (-not $resolved.StartsWith($temporaryRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or
        -not ([IO.Path]::GetFileName($resolved)).StartsWith('uzb-asset-tests-')) {
        throw "Refusing to remove an unexpected test directory: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}



