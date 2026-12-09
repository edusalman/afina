# Downloads Intel PresentMon (MIT license) into tools\presentmon and checks its SHA-256.
# The Afina build copies it next to Afina.exe as tools\PresentMon.exe.
$ErrorActionPreference = 'Stop'

$version = '2.6.1'
$url = "https://github.com/GameTechDev/PresentMon/releases/download/v$version/PresentMon-$version-x64.exe"
$sha256 = '809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A'

$dir = Join-Path $PSScriptRoot '..\tools\presentmon'
$target = Join-Path $dir 'PresentMon.exe'
New-Item -ItemType Directory -Force $dir | Out-Null

if ((Test-Path $target) -and (Get-FileHash $target -Algorithm SHA256).Hash -eq $sha256) {
    Write-Host "PresentMon $version already at $target"
    exit 0
}

$tmp = "$target.download"
Invoke-WebRequest -Uri $url -OutFile $tmp -UseBasicParsing
$hash = (Get-FileHash $tmp -Algorithm SHA256).Hash
if ($hash -ne $sha256) {
    Remove-Item $tmp -Force
    throw "SHA-256 mismatch: expected $sha256, got $hash"
}
Move-Item $tmp $target -Force
Write-Host "PresentMon $version saved to $target"
