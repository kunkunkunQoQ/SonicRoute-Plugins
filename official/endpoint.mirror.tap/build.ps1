[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64', 'all')][string]$Arch = 'all',
    [string]$OutputDir,
    [string]$DotnetPath,
    [string]$ToolCache,
    [switch]$RunFixture
)
$ErrorActionPreference = 'Stop'
$pluginDir = $PSScriptRoot
$repoRoot = [IO.Path]::GetFullPath((Join-Path $pluginDir '../..'))
if (!$OutputDir) { $OutputDir = Join-Path $repoRoot 'dist' }
$outRoot = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)).FullName

if (!$DotnetPath) {
    $userSdk = Join-Path $env:LOCALAPPDATA 'Microsoft/dotnet/dotnet.exe'
    $DotnetPath = if (Test-Path -LiteralPath $userSdk -PathType Leaf) { $userSdk } else { (Get-Command dotnet).Source }
}

if (!$ToolCache) {
    $envCache = $env:SONICROUTE_NATIVE_TOOLCACHE
    $workspaceCache = [IO.Path]::GetFullPath((Join-Path $repoRoot '../outputs/cache/toolchain'))
    if ($envCache -and (Test-Path -LiteralPath $envCache -PathType Container)) { $ToolCache = $envCache }
    elseif (Test-Path -LiteralPath $workspaceCache -PathType Container) { $ToolCache = $workspaceCache }
}

function Set-NativeToolchain([string]$TargetArch, [string]$CacheDir) {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
    $vsRoot = & $vswhere -latest -all -products '*' -property installationPath
    $sdkRoot = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits/10'
    $toolsets = Get-ChildItem "$vsRoot/VC/Tools/MSVC" -Directory | Sort-Object { [version]$_.Name } -Descending
    $msvc = $toolsets | Where-Object {
        (Test-Path "$($_.FullName)/bin/Hostx64/$TargetArch/link.exe") -and (Test-Path "$($_.FullName)/lib/$TargetArch/libcmt.lib")
    } | Select-Object -First 1
    if (!$msvc) { $msvc = $toolsets | Select-Object -First 1 }
    $kit = Get-ChildItem "$sdkRoot/Lib" -Directory | Where-Object {
        $_.Name -match '^\d+\.' -and (Test-Path "$($_.FullName)/um/$TargetArch/kernel32.lib")
    } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    $compilerBin = Join-Path $msvc.FullName "bin/Hostx64/$TargetArch"
    $runtimeLib = Join-Path $msvc.FullName "lib/$TargetArch"
    $supportLib = $null
    if ($TargetArch -eq 'arm64' -and (!(Test-Path "$compilerBin/link.exe") -or !(Test-Path "$runtimeLib/libcmt.lib"))) {
        if (!$CacheDir -or !(Test-Path -LiteralPath $CacheDir -PathType Container)) {
            throw 'Install Visual Studio MSVC ARM64 tools or supply -ToolCache.'
        }
        $link = Get-ChildItem $CacheDir -Filter link.exe -Recurse -File | Where-Object { $_.Directory.Name -eq 'arm64' -and $_.FullName -match ([regex]::Escape($msvc.Name)) } | Select-Object -First 1
        $crt = Get-ChildItem $CacheDir -Filter libcmt.lib -Recurse -File | Where-Object { $_.Directory.Name -eq 'arm64' -and $_.FullName -match ([regex]::Escape($msvc.Name)) } | Select-Object -First 1
        $oldnames = Get-ChildItem $CacheDir -Filter oldnames.lib -Recurse -File | Where-Object { $_.Directory.Name -eq 'arm64' -and $_.FullName -match ([regex]::Escape($msvc.Name)) } | Select-Object -First 1
        if (!$link -or !$crt -or !$oldnames) { throw "Missing ARM64 MSVC files for $($msvc.Name) in $CacheDir." }
        $compilerBin = $link.DirectoryName
        $runtimeLib = $crt.DirectoryName
        $supportLib = $oldnames.DirectoryName
    }
    if (!$kit -or !(Test-Path "$compilerBin/link.exe") -or !(Test-Path "$runtimeLib/libcmt.lib")) {
        throw "Missing MSVC/Windows SDK tools for $TargetArch."
    }
    $env:PATH = "$compilerBin;$($msvc.FullName)/bin/Hostx64/x64;$sdkRoot/bin/$($kit.Name)/x64;$env:PATH"
    $env:LIB = "$runtimeLib;$($kit.FullName)/um/$TargetArch;$($kit.FullName)/ucrt/$TargetArch"
    if ($supportLib) { $env:LIB += ";$supportLib" }
    $env:IlcUseEnvironmentalTools = 'true'
}

$manifestBase = Get-Content -LiteralPath (Join-Path $pluginDir 'plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$version = $manifestBase.version
$arches = if ($Arch -eq 'all') { @('x64', 'arm64') } else { @($Arch) }

function Assert-PeMachine([string]$ExePath, [string]$ExpectedArch) {
    $bytes = [IO.File]::ReadAllBytes($ExePath)
    if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) { throw "Invalid MZ header: $ExePath" }
    $pe = [BitConverter]::ToInt32($bytes, 60)
    if ($bytes[$pe] -ne 0x50 -or $bytes[$pe + 1] -ne 0x45 -or $bytes[$pe + 2] -ne 0 -or $bytes[$pe + 3] -ne 0) {
        throw "Invalid PE signature: $ExePath"
    }
    $machine = [BitConverter]::ToUInt16($bytes, $pe + 4)
    $want = if ($ExpectedArch -eq 'arm64') { 0xAA64 } else { 0x8664 }
    if ($machine -ne $want) { throw ("PE machine mismatch for {0}: got 0x{1:X4}, expected 0x{2:X4}" -f $ExePath, $machine, $want) }
}

$results = @()
foreach ($a in $arches) {
    $buildDir = Join-Path $outRoot "build-$a"
    $stageDir = Join-Path $outRoot "stage-$a"
    if (Test-Path -LiteralPath $buildDir) { Remove-Item -LiteralPath $buildDir -Recurse -Force }
    if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
    $null = New-Item -ItemType Directory -Path $buildDir, $stageDir -Force

    $prevPath, $prevLib, $prevIlc = $env:PATH, $env:LIB, $env:IlcUseEnvironmentalTools
    try {
        Set-NativeToolchain -TargetArch $a -CacheDir $ToolCache
        Write-Host "Publishing EndpointMirror $version (win-$a, Native AOT)..."
        & $DotnetPath publish (Join-Path $pluginDir 'Mirror.csproj') -c Release -r "win-$a" `
            "-p:ArtifactsPath=$(Join-Path $outRoot "obj-$a")" -p:IlcUseEnvironmentalTools=true -o $buildDir --nologo
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for win-$a" }
    } finally {
        $env:PATH, $env:LIB, $env:IlcUseEnvironmentalTools = $prevPath, $prevLib, $prevIlc
    }

    $exe = Join-Path $buildDir 'EndpointMirror.exe'
    Assert-PeMachine $exe $a

    if ($RunFixture -and $a -eq 'x64') {
        Write-Host "Running isolated Windows fixture against $exe..."
        & $DotnetPath run --project (Join-Path $pluginDir 'fixture/Fixture.csproj') -c Release `
            "-p:ArtifactsPath=$(Join-Path $outRoot 'obj-fixture')" -- $exe
        if ($LASTEXITCODE -ne 0) { throw 'Isolated fixture failed.' }
    }

    # Stage clean package folder with architecture stamped into plugin.json (UTF-8 without BOM).
    $manifest = Get-Content -LiteralPath (Join-Path $pluginDir 'plugin.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $manifest | Add-Member -NotePropertyName 'arch' -NotePropertyValue $a -Force
    $utf8NoBom = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $stageDir 'plugin.json'), ($manifest | ConvertTo-Json -Depth 12) + "`n", $utf8NoBom)
    Copy-Item -LiteralPath (Join-Path $pluginDir 'README.md') -Destination (Join-Path $stageDir 'README.md')
    Copy-Item -LiteralPath $exe -Destination (Join-Path $stageDir 'EndpointMirror.exe')
    $licDir = Join-Path $stageDir 'licenses'
    $null = New-Item -ItemType Directory -Path $licDir -Force
    Get-ChildItem -LiteralPath (Join-Path $pluginDir 'licenses') -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $licDir $_.Name)
    }

    # Pack to EndpointMirror-<version>-win-<arch>.srplugin using standard Deflate ZIP.
    $pkgPath = Join-Path $outRoot "EndpointMirror-$version-win-$a.srplugin"
    if (Test-Path -LiteralPath $pkgPath) { Remove-Item -LiteralPath $pkgPath -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::Open($pkgPath, 'Create')
    try {
        foreach ($rel in @('plugin.json', 'README.md', 'EndpointMirror.exe')) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $stageDir $rel), $rel)
        }
        Get-ChildItem -LiteralPath $licDir -File | Sort-Object Name | ForEach-Object {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, "licenses/$($_.Name)")
        }
    } finally { $zip.Dispose() }

    & node (Join-Path $repoRoot 'scripts/verify-plugin.mjs') $pkgPath
    if ($LASTEXITCODE -ne 0) { throw "verify-plugin.mjs failed for $pkgPath" }

    $hash = (Get-FileHash -LiteralPath $pkgPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $size = (Get-Item -LiteralPath $pkgPath).Length
    $results += [pscustomobject]@{ Arch = $a; Path = $pkgPath; Bytes = $size; Sha256 = $hash }
}

$results | Format-Table -AutoSize
