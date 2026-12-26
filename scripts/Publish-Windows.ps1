[CmdletBinding()]
param(
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/Pinveil/Pinveil.csproj'
$version = ([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
$artifacts = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory, $root) }
             else { Join-Path $root 'artifacts' }
$distribution = Join-Path $artifacts "Pinveil-$version-win-x64"
$archive = "$distribution.zip"
$staging = Join-Path $artifacts "publish-$([Guid]::NewGuid().ToString('N'))"
New-Item -Path $staging -ItemType Directory -Force | Out-Null

function Remove-PublishDirectory([string]$path) {
    $directory = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
    if ($null -eq $directory) { return }
    if ($directory.Parent.FullName -ne (Resolve-Path -LiteralPath $artifacts).Path -or
        ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected publish directory: $path"
    }
    Remove-Item -LiteralPath $directory.FullName -Recurse -Force
}

try {
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:DebugType=None -o $staging
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $staging
    Copy-Item -LiteralPath (Join-Path $root 'src/Pinveil/Assets/OCTICONS-LICENSE.txt') -Destination $staging
    [IO.Compression.ZipFile]::CreateFromDirectory($staging, "$staging.zip")
    Remove-PublishDirectory $distribution
    Move-Item -LiteralPath $staging -Destination $distribution
    Move-Item -LiteralPath "$staging.zip" -Destination $archive -Force
    Write-Output (Join-Path $distribution 'Pinveil.exe')
    Write-Output $archive
}
finally {
    Remove-PublishDirectory $staging
    if (Test-Path -LiteralPath "$staging.zip") { Remove-Item -LiteralPath "$staging.zip" }
}
