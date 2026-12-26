[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$MakeAppx,
    [Parameter(Mandatory)][string]$PortableDirectory,
    [string]$OutputDirectory = 'artifacts/microsoft-store'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tool = (Resolve-Path -LiteralPath $MakeAppx).Path
$portable = (Resolve-Path -LiteralPath $PortableDirectory).Path
$project = [xml](Get-Content -Raw -LiteralPath (Join-Path $root 'src/Pinveil/Pinveil.csproj'))
$manifestPath = Join-Path $root 'packaging/AppxManifest.xml'
$manifest = [xml](Get-Content -Raw -LiteralPath $manifestPath)
$version = $project.Project.PropertyGroup.Version
if ($manifest.Package.Identity.Version -ne "$version.0") { throw 'MSIX and project versions differ.' }
$exe = Get-Item -LiteralPath (Join-Path $portable 'Pinveil.exe')
if ($exe.VersionInfo.ProductVersion -notmatch "^$([regex]::Escape($version))(\+|$)") {
    throw 'The portable executable version differs from the manifest.'
}
foreach ($file in 'Pinveil.dll','coreclr.dll','hostfxr.dll','WinRT.Runtime.dll','Microsoft.Windows.SDK.NET.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $portable $file) -PathType Leaf)) {
        throw "Missing self-contained payload: $file"
    }
}
if (Get-ChildItem -LiteralPath $portable -File -Recurse | Where-Object {
        $_.Name -match '^pinveil\.json($|\.)|\.(pdb|pfx|cer|tmp|appx|msix|zip)$'
    }) {
    throw 'The portable directory contains unexpected data, certificates, or build artifacts.'
}

$output = [IO.Path]::GetFullPath($OutputDirectory, $root)
New-Item -ItemType Directory -Force -Path $output | Out-Null
$stage = New-Item -ItemType Directory -Path (Join-Path $output "stage-$([guid]::NewGuid().ToString('N'))")
$archive = Join-Path $output "Pinveil-$version-win-x64.msix"
try {
    Copy-Item -Path (Join-Path $portable '*') -Destination $stage.FullName -Recurse
    Copy-Item -LiteralPath $manifestPath -Destination $stage.FullName
    Copy-Item -LiteralPath (Join-Path $root 'packaging/StoreAssets') -Destination $stage.FullName -Recurse
    # MakeAppx valida el manifiesto y crea el mapa de bloques del paquete.
    # Se conserva sin firma para que Microsoft Store aplique la definitiva.
    & $tool pack /d $stage.FullName /p $archive /o
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx failed: $LASTEXITCODE" }
    Write-Output $archive
}
finally {
    $resolved = Get-Item -LiteralPath $stage.FullName
    if ($resolved.Parent.FullName -ne (Resolve-Path -LiteralPath $output).Path -or
        ($resolved.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected staging path: $($resolved.FullName)"
    }
    Remove-Item -LiteralPath $resolved.FullName -Recurse -Force
}
