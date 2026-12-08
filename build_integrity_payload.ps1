$ErrorActionPreference = 'Stop'

function New-UzbIntegrityPayload([string]$PackageDirectory, [string]$ArchivePath, [int]$PreviewNumber) {
    $root = (Get-Item -LiteralPath $PackageDirectory).FullName.TrimEnd('\')
    $editor = Join-Path $root 'Builder.exe'
    $files = @(Get-ChildItem -LiteralPath $root -File -Force -Recurse |
        Where-Object { $_.FullName -ne $editor } | Sort-Object FullName)
    $names = @($files | ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\','/') })
    $utf8 = [Text.UTF8Encoding]::new($false)
    $list = $ArchivePath + '.list'
    $tar = $ArchivePath + '.tar'
    try {
        [IO.File]::WriteAllLines($list, $names, $utf8)
        # USTAR omits access and creation times, so packaging the same build twice produces the same repair data.
        & tar.exe --format=ustar -cf $tar -C $root -T $list
        if ($LASTEXITCODE -ne 0) { throw "Could not stage the UZB files ($LASTEXITCODE)." }
        & tar.exe --format=7zip --options '7zip:compression=lzma2' -cf $ArchivePath "@$tar"
        if ($LASTEXITCODE -ne 0) { throw "Could not create the UZB repair payload ($LASTEXITCODE)." }
    } finally {
        if (Test-Path -LiteralPath $list) { Remove-Item -LiteralPath $list }
        if (Test-Path -LiteralPath $tar) { Remove-Item -LiteralPath $tar }
    }

    $builder = [IO.File]::ReadAllBytes($editor)
    $baseSize = $builder.Length
    $footerSize = 44
    if ($builder.Length -gt $footerSize -and
        [Text.Encoding]::ASCII.GetString($builder, $builder.Length - $footerSize, 8) -ceq 'UZBCAT01') {
        $catalogSize = [BitConverter]::ToInt32($builder, $builder.Length - $footerSize + 8)
        if ($catalogSize -le 0 -or $catalogSize -ge $builder.Length - $footerSize) {
            throw 'The existing file integrity catalog is damaged.'
        }
        $baseSize = $builder.Length - $footerSize - $catalogSize
    }

    $version = [Reflection.AssemblyName]::GetAssemblyName($editor).Version
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $archiveHash = (Get-FileHash -LiteralPath $ArchivePath -Algorithm SHA256).Hash
        $baseHash = [BitConverter]::ToString($sha.ComputeHash($builder, 0, $baseSize)).Replace('-', '')
        $rows = [Collections.Generic.List[string]]::new()
        $rows.Add("$version$([char]9)$PreviewNumber$([char]9)$archiveHash")
        $rows.Add("$baseSize$([char]9)$baseHash$([char]9)Builder.exe")
        [long]$installedSize = $baseSize
        for ($index = 0; $index -lt $files.Count; $index++) {
            $file = $files[$index]
            $name = $names[$index]
            $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
            $rows.Add("$($file.Length)$([char]9)$hash$([char]9)$name")
            $installedSize += $file.Length
        }
        $catalog = $utf8.GetBytes(($rows -join [char]10))
        $digest = $sha.ComputeHash($catalog)
    } finally {
        $sha.Dispose()
    }

    $staged = Join-Path $root ('.builder-integrity-' + [guid]::NewGuid().ToString('N') + '.tmp')
    try {
        $stream = [IO.File]::Open($staged, [IO.FileMode]::CreateNew)
        $writer = [IO.BinaryWriter]::new($stream)
        try {
            $writer.Write($builder, 0, $baseSize)
            $writer.Write($catalog)
            $writer.Write([Text.Encoding]::ASCII.GetBytes('UZBCAT01'))
            $writer.Write([int]$catalog.Length)
            $writer.Write($digest)
        } finally {
            $writer.Dispose()
        }
        [IO.File]::Replace($staged, $editor, [NullString]::Value)
    } finally {
        if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    }
    [pscustomobject]@{
        UncompressedSize = $installedSize - $baseSize
        CatalogDigest = $digest
    }
}

function Add-UzbInstallerRepairIndex([string]$Installer, [string]$Archive, [string]$Editor, [byte[]]$CatalogDigest) {
    $bytes = [IO.File]::ReadAllBytes($Installer)
    $encoding = [Text.Encoding]::GetEncoding(28591)
    $data = $encoding.GetString($bytes)
    $sha = [Security.Cryptography.SHA256]::Create()

    function Find-EmbeddedFile([string]$path) {
        $expected = [IO.File]::ReadAllBytes($path)
        $head = $encoding.GetString($expected, 0, [Math]::Min($expected.Length, 4096))
        $digest = [Convert]::ToBase64String($sha.ComputeHash($expected))
        $offset = $data.IndexOf($head, [StringComparison]::Ordinal)
        while ($offset -ge 0 -and $offset -le $bytes.Length - $expected.Length) {
            if ([Convert]::ToBase64String($sha.ComputeHash($bytes, $offset, $expected.Length)) -ceq $digest) {
                return [long]$offset
            }
            $offset = $data.IndexOf($head, $offset + 1, [StringComparison]::Ordinal)
        }
        throw "The installer did not retain the original bytes of $([IO.Path]::GetFileName($path))."
    }

    try {
        [long]$archiveOffset = Find-EmbeddedFile $Archive
        [long]$editorOffset = Find-EmbeddedFile $Editor
        [long]$archiveSize = (Get-Item -LiteralPath $Archive).Length
        $writer = [IO.BinaryWriter]::new([IO.File]::Open($Installer, [IO.FileMode]::Append))
        try {
            $writer.Write([Text.Encoding]::ASCII.GetBytes('UZBPKG01'))
            $writer.Write($archiveOffset)
            $writer.Write($archiveSize)
            $writer.Write($editorOffset)
            $writer.Write($CatalogDigest)
        } finally {
            $writer.Dispose()
        }
    } finally {
        $sha.Dispose()
    }
}
