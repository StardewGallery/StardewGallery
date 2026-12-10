param(
    [Parameter(Mandatory = $true)]
    [string] $Destination
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sourceManifest = Get-Content -LiteralPath (Join-Path $repoRoot 'manifest.json') -Raw | ConvertFrom-Json
$version = $sourceManifest.Version
$uniqueId = $sourceManifest.UniqueID
$entryDll = $sourceManifest.EntryDll
if ([string]::IsNullOrWhiteSpace($version) -or [string]::IsNullOrWhiteSpace($uniqueId) -or
    [string]::IsNullOrWhiteSpace($entryDll) -or $entryDll.Contains('/') -or $entryDll.Contains('\') -or $entryDll.Contains('..')) {
    throw 'Source manifest is missing a valid Version, UniqueID or EntryDll.'
}
$builtZip = Join-Path $repoRoot "bin/Release/net6.0/StardewGallery $version.zip"
$outputZip = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $outputZip) { throw "Archive the existing destination first: $outputZip" }

$documents = @('README.md', 'CHANGELOG.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md')
$licensesPath = Join-Path $repoRoot 'licenses'
if (Test-Path -LiteralPath $licensesPath -PathType Container) {
    $documents += @(Get-ChildItem -LiteralPath $licensesPath -File | ForEach-Object { 'licenses/' + $_.Name })
}
foreach ($document in $documents) {
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $document) -PathType Leaf)) { throw "Missing document: $document" }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = [IO.Compression.ZipFile]::OpenRead($builtZip)
try {
    foreach ($entry in $source.Entries) {
        if (-not $entry.FullName.StartsWith('StardewGallery/', [StringComparison]::Ordinal) -or
            $entry.FullName -match '(?i)^StardewGallery/assets/pic(/|$)' -or
            $entry.FullName -match '(?i)\.(jpg|jpeg)$' -or
            $entry.FullName.Contains('..') -or $entry.FullName.Contains('\') -or
            $entry.FullName -match '(?i)(^|/)(config\.json|ai-mod-exclusion\.json|exclusion-cache|event-photos|user-data|diagnostics|backups|catalog-latest\.json|\.env)(/|$)' -or
            $entry.FullName -match '(?i)\.(cs|pdb|db|sqlite|sqlite3)(-wal|-shm)?$' -or
            $entry.FullName -match '(?i)(^|/)(Microsoft\.Data\.Sqlite|SQLitePCLRaw|(?:lib)?e_sqlite3)[^/]*$') {
            throw "Unexpected build entry: $($entry.FullName)"
        }
    }
    if (@($source.Entries | Where-Object { $_.FullName -match '^StardewGallery/i18n/[^/]+\.json$' }).Count -ne 12) {
        throw 'The archive must contain all 12 maintained locales.'
    }
    $manifestEntry = $source.GetEntry('StardewGallery/manifest.json')
    if ($null -eq $manifestEntry) { throw 'Missing packaged manifest.' }
    $reader = [IO.StreamReader]::new($manifestEntry.Open())
    try { $packagedManifest = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    if ($packagedManifest.Version -ne $version) { throw 'Build archive version does not match source.' }
    if ($packagedManifest.UniqueID -ne $uniqueId) { throw 'Build archive UniqueID does not match source.' }
    if ($packagedManifest.EntryDll -ne $entryDll) { throw 'Build archive EntryDll does not match source.' }
    $dllEntry = $source.GetEntry("StardewGallery/$entryDll")
    if ($null -eq $dllEntry -or $dllEntry.Length -le 0) { throw "Missing or empty entry assembly: StardewGallery/$entryDll" }
} finally { $source.Dispose() }

New-Item -ItemType Directory -Path (Split-Path $outputZip -Parent) -Force | Out-Null
Copy-Item -LiteralPath $builtZip -Destination $outputZip
$archive = [IO.Compression.ZipFile]::Open($outputZip, [IO.Compression.ZipArchiveMode]::Update)
try {
    foreach ($document in $documents) {
        $entryName = 'StardewGallery/' + $document
        if ($null -ne $archive.GetEntry($entryName)) { throw "Duplicate document entry: $entryName" }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $repoRoot $document), $entryName) | Out-Null
    }
} finally { $archive.Dispose() }

Get-FileHash -LiteralPath $outputZip -Algorithm SHA256
