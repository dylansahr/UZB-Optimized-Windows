param([string]$BuildDirectory)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) { $BuildDirectory = Join-Path $repository 'Build' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work = Join-Path $temporaryRoot ('uzb-fof-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

try {
    Copy-Item -LiteralPath (Join-Path $BuildDirectory 'Builder.exe') -Destination $work
    $tests = @('FOFTextureRefreshIntegration', 'BatchNodebuildIntegration')
    foreach ($name in $tests) {
        $output = Join-Path $work ($name + '.exe')
        $source = Join-Path $PSScriptRoot ($name + '.cs')
        & $compiler /nologo /platform:x64 "/out:$output" "/r:$BuildDirectory/Builder.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll $source
        if ($LASTEXITCODE -ne 0) { throw "Could not compile $name" }
    }
    & (Join-Path $work 'FOFTextureRefreshIntegration.exe') (Join-Path $BuildDirectory 'Plugins/BuilderModes.dll')
    if ($LASTEXITCODE -ne 0) { throw 'FOF alignment/refresh regression failed.' }
    & (Join-Path $work 'BatchNodebuildIntegration.exe') (Join-Path $work 'batch') (Join-Path $BuildDirectory 'Compilers/Nodebuilders/zdbsp.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Batch node rebuild regression failed.' }
}
finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if (-not $resolved.StartsWith($temporaryRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or
        -not ([IO.Path]::GetFileName($resolved)).StartsWith('uzb-fof-tests-')) {
        throw "Refusing to remove an unexpected test directory: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
