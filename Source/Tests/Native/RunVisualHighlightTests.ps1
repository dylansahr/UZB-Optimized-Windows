param([string]$BuildDirectory)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) { $BuildDirectory = Join-Path $repository 'Build' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work = Join-Path $temporaryRoot ('uzb-highlight-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    & robocopy $BuildDirectory $work /E /XD ResourceIndexCache Restore /XF *.pdb UZBuilder.log UZBuilder.cfg UZBCrash.txt /NFL /NDL /NJH /NJS /NP
    if ($LASTEXITCODE -ge 8) { throw 'Could not stage the disposable editor.' }
    $testExe = Join-Path $work 'VisualHighlightIntegration.exe'
    & $compiler /nologo /platform:x64 "/out:$testExe" "/r:$work/Builder.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'VisualHighlightIntegration.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Could not compile the Visual Mode highlight tests.' }
    Copy-Item -LiteralPath (Join-Path $work 'Builder.exe.config') -Destination ($testExe + '.config')
    $cases = @(
        @{ Name = 'Visual Mode highlight'; Count = 37 },
        @{ Name = 'Visual Mode selection sync'; Count = 11; Arguments = 'selection-sync' },
        @{ Name = 'Dark startup theme switch'; Count = 4; Arguments = 'theme-switch' }
    )
    foreach ($case in $cases) {
        $start = @{ FilePath = $testExe; WindowStyle = 'Hidden'; PassThru = $true }
        if ($case.Arguments) { $start.ArgumentList = $case.Arguments }
        $testProcess = Start-Process @start
        if (!$testProcess.WaitForExit(45000)) {
            $testProcess.Kill()
            $testProcess.WaitForExit()
            throw "$($case.Name) tests timed out."
        }
        $report = Get-Content -LiteralPath (Join-Path $work 'highlight-report.txt')
        Write-Output $report
        if ($case.Arguments -eq 'theme-switch' -and $report -contains 'SKIP Dark theme is unavailable while Windows High Contrast is enabled.') {
            continue
        }
        if ($report[-1] -ne "DONE $($case.Count) checks" -or $report -match '^FAIL ') {
            throw "$($case.Name) tests failed."
        }
    }
}
finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if (-not $resolved.StartsWith($temporaryRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or
        -not ([IO.Path]::GetFileName($resolved)).StartsWith('uzb-highlight-tests-')) {
        throw "Refusing to remove an unexpected test directory: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
