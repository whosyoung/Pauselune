$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'Build.ps1')

$dist = Join-Path $PSScriptRoot 'dist'
$executable = Join-Path $dist 'Pauselune.exe'
$version = [Reflection.AssemblyName]::GetAssemblyName($executable).Version.ToString(3)
$zipName = "Pauselune-$version-windows-x64.zip"
$zip = Join-Path $dist $zipName

$files = @(
    $executable
    (Join-Path $dist 'Pauselune.exe.config')
    (Join-Path $PSScriptRoot 'README.md')
    (Join-Path $PSScriptRoot 'README.zh-CN.md')
    (Join-Path $PSScriptRoot 'README.ja.md')
)
Compress-Archive -Path $files -DestinationPath $zip -CompressionLevel Optimal -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $zipName" -Encoding ASCII
Write-Output "Packaged: $zip"
