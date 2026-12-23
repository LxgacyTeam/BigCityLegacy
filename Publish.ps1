[CmdletBinding()]
param(
    [string]$GameDir = (Join-Path $PSScriptRoot '../prod_game'),
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'BigCityLegacy.csproj'
$game = (Resolve-Path -LiteralPath $GameDir).Path
$bin = Join-Path $root 'bin'
$version = (& dotnet msbuild $project '-getProperty:Version' "-p:Configuration=$Configuration" "-p:GameDir=$game" | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^[0-9][0-9A-Za-z.+-]*$') { throw "Cannot read BCL version: $version" }

$suffix = if ($Configuration -eq 'Debug') { '-debug' } else { '' }
$archive = Join-Path $bin "BigCityLegacy-$version$suffix.zip"
$work = Join-Path $bin ('publish-' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $work 'package'
try {
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    & dotnet build $project -c $Configuration "-p:GameDir=$game" -p:CopyToPlugins=true "-p:PluginInstallRoot=$stage"
    if ($LASTEXITCODE -ne 0) { throw 'BCL build failed' }

    $example = Join-Path $root 'config_example'
    $config = Join-Path $stage 'BigCityLegacy/config'
    New-Item -ItemType Directory -Force -Path $config,(Join-Path $stage 'BigCityLegacy/vehicles') | Out-Null
    Get-ChildItem -LiteralPath $example -File -Include '*.json','*.toml' | Copy-Item -Destination $config
    Copy-Item -LiteralPath (Join-Path $example 'events') -Destination (Join-Path $stage 'BigCityLegacy/events') -Recurse
    foreach ($script in @('runServer.cmd', 'runServer.sh')) {
        Copy-Item -LiteralPath (Join-Path $root "scripts/$script") -Destination $stage
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $tempZip = Join-Path $work 'package.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $tempZip, [IO.Compression.CompressionLevel]::Optimal, $false)
    $zip = [IO.Compression.ZipFile]::Open($tempZip, [IO.Compression.ZipArchiveMode]::Update)
    try { $zip.GetEntry('runServer.sh').ExternalAttributes = 0x81ED -shl 16 }
    finally { $zip.Dispose() }
    Move-Item -LiteralPath $tempZip -Destination $archive -Force
    Write-Output "Published: $archive"
}
finally {
    $location = [IO.Path]::GetFullPath($work)
    if ((Split-Path -Parent $location) -ne [IO.Path]::GetFullPath($bin) -or
        (Split-Path -Leaf $location) -notmatch '^publish-[0-9a-f]{32}$') { throw "Unsafe staging path: $location" }
    if (Test-Path -LiteralPath $location) { Remove-Item -LiteralPath $location -Recurse -Force }
}
