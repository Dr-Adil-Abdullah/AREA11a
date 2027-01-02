[CmdletBinding()]
param(
    [string]$Folder = (Join-Path $env:LOCALAPPDATA ("Area11-Test-Data\" + [Guid]::NewGuid().ToString('N'))),
    [string]$ExePath = '',
    [switch]$NoSeed,
    [switch]$Launch
)

$ErrorActionPreference = 'Stop'

if ($Launch -and [string]::IsNullOrWhiteSpace($ExePath)) {
    throw 'Pass -ExePath with the Area11.exe to launch, or omit -Launch.'
}
if ($Launch -and -not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
    throw 'Area11.exe was not found: ' + $ExePath
}
if ([string]::IsNullOrWhiteSpace($Folder)) { throw 'Choose a new TEST DATA folder.' }
if (-not [System.IO.Path]::IsPathRooted($Folder)) { throw 'TEST DATA needs a fully qualified local folder.' }
$full = [System.IO.Path]::GetFullPath($Folder)
if ($full.StartsWith('\\', [System.StringComparison]::Ordinal)) { throw 'TEST DATA cannot use a UNC/network folder.' }
$root = [System.IO.Path]::GetPathRoot($full)
if ($root -and $full.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar) -eq $root.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)) {
    throw 'TEST DATA cannot use a drive or filesystem root.'
}

$realRoots = @()
foreach ($base in @($env:ProgramData, $env:LOCALAPPDATA, $env:TEMP)) {
    if (-not [string]::IsNullOrWhiteSpace($base)) { $realRoots += (Join-Path $base 'Area11') }
}
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$realRoots += $repoRoot
foreach ($realRoot in $realRoots) {
    $cleanRoot = [System.IO.Path]::GetFullPath($realRoot).TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    $cleanFull = $full.TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    if ($cleanFull -eq $cleanRoot -or $cleanFull.StartsWith($cleanRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "TEST DATA cannot be inside the real shop, diagnostics, temp, or repository folder: $cleanRoot"
    }
}

if (Test-Path -LiteralPath $full) {
    $item = Get-Item -LiteralPath $full -Force
    if (-not $item.PSIsContainer) { throw 'TEST DATA path is not a folder.' }
    if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'TEST DATA refuses a junction, symlink or other reparse-point folder.' }
    if (@(Get-ChildItem -LiteralPath $full -Force).Count -ne 0) { throw 'TEST DATA folder must be empty and new; an existing database is never opened.' }
}
else {
    New-Item -ItemType Directory -Path $full -Force | Out-Null
}

# Do not create shop.ini, area11.db, or any other application file here. The app creates those
# only after it has validated these two sentinels and selected the test folder.
$marker = Join-Path $full 'AREA11-TEST-DATA.txt'
$identity = Join-Path $full 'test-data.id'
[System.IO.File]::WriteAllText($marker, 'AREA11 SYNTHETIC TEST DATA - NOT REAL SHOP DATA', [System.Text.UTF8Encoding]::new($false))
[System.IO.File]::WriteAllText($identity, [Guid]::NewGuid().ToString(), [System.Text.UTF8Encoding]::new($false))

$seedArgument = if ($NoSeed) { @() } else { @('--seed-test-data') }
$arguments = @('--test-data', $full) + $seedArgument
if ($Launch) {
    & $ExePath @arguments
    exit $LASTEXITCODE
}

$shownExe = if ([string]::IsNullOrWhiteSpace($ExePath)) { 'Area11.exe' } else { $ExePath }
Write-Host ''
Write-Host 'Fresh synthetic TEST DATA folder created. No shop database was read or changed.'
Write-Host "Folder: $full"
Write-Host "Start with: & `"$shownExe`" $($arguments -join ' ')"
Write-Host 'Use a new folder for each session; an existing database is deliberately refused.'
