param([string]$BuildDirectory)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ([string]::IsNullOrWhiteSpace($BuildDirectory)) { $BuildDirectory = Join-Path $PSScriptRoot '../../../Build' }
$editor = (Resolve-Path -LiteralPath (Join-Path $BuildDirectory 'Builder.exe')).Path
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
$work = Join-Path $temporaryRoot ('uzb-batch-check-tests-' + [guid]::NewGuid().ToString('N'))

function Write-FixtureWad([string]$Path, [string[]]$Maps, [string]$ExtraVertex, [bool]$MissingWall) {
    $lumps = [Collections.Generic.List[object]]::new()
    $ascii = [Text.Encoding]::ASCII
    foreach ($map in $Maps) {
        $text = @'
namespace = "srb2";
vertex { x = 0.0; y = 0.0; }
vertex { x = 0.0; y = 128.0; }
vertex { x = 128.0; y = 128.0; }
vertex { x = 128.0; y = 0.0; }
sector { heightfloor = 0; heightceiling = 256; texturefloor = "TESTFLAT"; textureceiling = "TESTFLAT"; }
thing { x = 64.0; y = 64.0; type = 1; }
'@
        $text += "`n$ExtraVertex`n"
        for ($index = 0; $index -lt 4; $index++) {
            $texture = if ($MissingWall -and $index -eq 0) { '-' } else { 'TESTFLAT' }
            $text += 'sidedef { sector = 0; texturemiddle = "' + $texture + '"; }' + "`n"
            $text += 'linedef {{ v1 = {0}; v2 = {1}; sidefront = {0}; blocking = true; }}' -f $index, (($index + 1) % 4)
            $text += "`n"
        }
        $lumps.Add(@{ Name = $map; Data = [byte[]]::new(0) })
        $lumps.Add(@{ Name = 'TEXTMAP'; Data = $ascii.GetBytes($text) })
        $lumps.Add(@{ Name = 'ENDMAP'; Data = [byte[]]::new(0) })
    }

    $lumps.Add(@{ Name = 'PLAYPAL'; Data = [byte[]]::new(768) })
    $lumps.Add(@{ Name = 'COLORMAP'; Data = [byte[]]::new(8704) })
    $lumps.Add(@{ Name = 'F_START'; Data = [byte[]]::new(0) })
    $lumps.Add(@{ Name = 'TESTFLAT'; Data = [byte[]]::new(4096) })
    $lumps.Add(@{ Name = 'F_END'; Data = [byte[]]::new(0) })

    $stream = [IO.File]::Create($Path)
    $writer = [IO.BinaryWriter]::new($stream)
    try {
        $writer.Write($ascii.GetBytes('PWAD'))
        $writer.Write([int]$lumps.Count)
        $writer.Write([int]0)
        foreach ($lump in $lumps) {
            $lump.Offset = [int]$stream.Position
            $writer.Write([byte[]]$lump.Data)
        }
        $directoryOffset = [int]$stream.Position
        foreach ($lump in $lumps) {
            $writer.Write([int]$lump.Offset)
            $writer.Write([int]$lump.Data.Length)
            $writer.Write($ascii.GetBytes($lump.Name.PadRight(8, [char]0)))
        }
        $stream.Position = 8
        $writer.Write($directoryOffset)
    } finally { $writer.Dispose() }
}

function Invoke-MapChecks([string]$Directory, [object[]]$Maps, [string]$Settings) {
    New-Item -ItemType Directory -Path $Directory | Out-Null
    $encoding = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $Directory 'UZBuilder.cfg'), $Settings, $encoding)
    [IO.File]::WriteAllText((Join-Path $Directory 'request.json'), (@{ Maps = $Maps } | ConvertTo-Json -Depth 5), $encoding)
    $process = Start-Process -FilePath $editor -ArgumentList ('-batchcheck "' + $Directory + '"') -PassThru -WindowStyle Hidden
    try {
        if (!$process.WaitForExit(60000)) {
            $process.Kill()
            $process.WaitForExit()
            throw 'The batch checker did not finish in one minute.'
        }
        $failure = Join-Path $Directory 'failure.txt'
        if (Test-Path -LiteralPath $failure) { throw (Get-Content -LiteralPath $failure -Raw) }
        if ($process.ExitCode -ne 0) { throw "Batch analysis exited with code $($process.ExitCode)." }
        for ($index = 0; $index -lt $Maps.Count; $index++) {
            Get-Content -LiteralPath (Join-Path $Directory "map-$index.json") -Raw | ConvertFrom-Json
        }
    } finally { $process.Dispose() }
}

New-Item -ItemType Directory -Path $work | Out-Null
try {
    $inputs = Join-Path $work 'inputs'
    New-Item -ItemType Directory -Path $inputs | Out-Null
    $wad = Join-Path $inputs 'Two maps.wad'
    $package = Join-Path $inputs 'Same map names.pk3'
    $looseWad = Join-Path $work 'Stray vertex.wad'
    $missingWad = Join-Path $work 'Missing texture.wad'
    Write-FixtureWad $wad @('MAP01', 'MAP02') '' $false
    Write-FixtureWad $looseWad @('MAP01') 'vertex { x = 96.0; y = 96.0; }' $false
    Write-FixtureWad $missingWad @('MAP01') '' $true
    $archive = [IO.Compression.ZipFile]::Open($package, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $looseWad, 'Maps/First/MAP01.wad') | Out-Null
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $missingWad, 'Maps/Second/MAP01.wad') | Out-Null
    } finally { $archive.Dispose() }
    Set-Content -LiteralPath ([IO.Path]::ChangeExtension($wad, '.dbs')) -Value 'gameconfig = "SRB2_22UDMF.cfg";' -Encoding Ascii

    $before = @(Get-ChildItem -LiteralPath $inputs -File | Get-FileHash | ForEach-Object { $_.Path + ' ' + $_.Hash })
    $options = Get-Content -LiteralPath (Join-Path $BuildDirectory 'UZBuilder.default.cfg') -Raw
    $orderedMaps = @(
        @{ Path = $wad; Name = 'MAP01'; Entry = $null; IsUdmf = $true },
        @{ Path = $package; Name = 'MAP01'; Entry = 'Maps/First/MAP01.wad'; IsUdmf = $true },
        @{ Path = $wad; Name = 'MAP99'; Entry = $null; IsUdmf = $true },
        @{ Path = $package; Name = 'MAP01'; Entry = 'Maps/Second/MAP01.wad'; IsUdmf = $true },
        @{ Path = $wad; Name = 'MAP02'; Entry = $null; IsUdmf = $true }
    )
    $reports = @(Invoke-MapChecks (Join-Path $work 'checks') $orderedMaps $options)
    foreach ($index in @(0, 1, 3, 4)) {
        if ($reports[$index].Error -or $reports[$index].Checks -lt 10) {
            throw "Map ${index} ran $($reports[$index].Checks) checks. $($reports[$index].Error)"
        }
    }
    if ($reports[0].Issues.Count -ne 0 -or $reports[4].Issues.Count -ne 0) {
        throw "Clean WAD maps showed issues: $($reports[0].Issues.Title) $($reports[4].Issues.Title)"
    }
    if ($reports[1].Issues.Count -ne 1 -or $reports[1].Issues[0].Title -notlike '*not connected to any linedef*') {
        throw "The first MAP01 in the PK3 did not report just the stray vertex: $($reports[1].Issues.Title)"
    }
    if (!$reports[2].Error -or $reports[2].Checks -ne 0) { throw 'A missing map should produce an incomplete report.' }
    if ($reports[3].Issues.Count -ne 1 -or $reports[3].Issues[0].Title -notlike '*missing middle texture*') {
        throw "The second MAP01 in the PK3 did not report just the missing wall texture: $($reports[3].Issues.Title)"
    }

    $filtered = @(Invoke-MapChecks (Join-Path $work 'filtered') @($orderedMaps[1]) ($options + @'

plugins { buildermodes { errorchecks { checkstrayvertices = false; } } }
'@))
    if ($filtered[0].Error -or $filtered[0].Issues.Count -ne 0 -or $filtered[0].Checks -ne $reports[1].Checks - 1) {
        throw "The worker ignored the disabled Map Analysis check. $($filtered[0].Error) $($filtered[0].Issues.Title)"
    }
    $after = @(Get-ChildItem -LiteralPath $inputs -File | Get-FileHash | ForEach-Object { $_.Path + ' ' + $_.Hash })
    if (Compare-Object $before $after) { throw 'Map Analysis changed a WAD, PK3, or map settings file.' }
    Write-Output 'Batch Map Analysis verified WADs, duplicate PK3 map names, saved check settings, load failure isolation, and read-only inputs.'
} finally {
    $resolved = [IO.Path]::GetFullPath($work)
    if (!$resolved.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase) -or
        !([IO.Path]::GetFileName($resolved)).StartsWith('uzb-batch-check-tests-')) {
        throw "Refusing to remove an unexpected test directory: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
