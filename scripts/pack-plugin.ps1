[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)][string]$BuildDir,
    [ValidateSet('x64','arm64','any')][string]$Arch = 'any',
    [string]$OutputDir = "$PSScriptRoot/../dist",
    [switch]$UpdateEntry, [switch]$Official, [switch]$IncludeNodeModules,
    [string]$Repo, [string]$Author, [string]$License, [string]$Summary,
    [string]$Category, [string]$MinHostVersion, [string]$Notes,
    [string[]]$Editions, [string[]]$Tags
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = Get-Item -LiteralPath $BuildDir
if (!$source.PSIsContainer) { throw 'BuildDir must be a directory' }
if ($source.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Link: $source" }
if (!(Test-Path -LiteralPath (Join-Path $source.FullName 'plugin.json') -PathType Leaf)) {
    throw 'BuildDir must directly contain plugin.json'
}

# Walk only the build directory. Never follow links or bundle previous packages.
function Add-PluginFiles($directory, $prefix) {
    foreach ($item in Get-ChildItem -LiteralPath $directory -Force) {
        if (!$IncludeNodeModules -and $item.Name -eq 'node_modules') { continue }
        if ($item.Name -match '^(\.|__pycache__$|obj$|Thumbs\.db$|desktop\.ini$)|\.(pdb|ilk|lib|obj|exp|log|tmp|bak|swp|crdownload|user|suo|py[co]|zip|srplugin|7z|rar|c|h|cpp|cs|csproj|slnx?)$') { continue }
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Link: $item" }
        $name = $prefix + $item.Name
        if ($item.PSIsContainer) {
            Add-PluginFiles $item.FullName "$name/"
        } else {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.FullName, $name)
        }
    }
}

$out = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir))
$temp = Join-Path $out.FullName ('.' + [guid]::NewGuid() + '.tmp')
try {
    $archive = [IO.Compression.ZipFile]::Open($temp, 'Create')
    try { Add-PluginFiles $source.FullName '' } finally { $archive.Dispose() }
    $OutputEncoding = [Text.UTF8Encoding]::new($false)
    @{
        arch = $Arch.ToLowerInvariant(); update = $UpdateEntry.IsPresent; official = $Official.IsPresent
        repo = $Repo; author = $Author; license = $License; summary = $Summary
        category = $Category; minHostVersion = $MinHostVersion; notes = $Notes
        editions = $Editions; tags = $Tags
    } | ConvertTo-Json -Compress | & node "$PSScriptRoot/pack.mjs" $temp
    if ($LASTEXITCODE) { throw 'Plugin packaging failed' }
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}
