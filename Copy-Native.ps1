param([Parameter(Mandatory)][string]$DllPath)
$ErrorActionPreference = 'Stop'
$destination = Join-Path $PSScriptRoot 'Assets/Plugins/x86_64'
New-Item -ItemType Directory -Force -Path $destination | Out-Null
Copy-Item -LiteralPath $DllPath -Destination (Join-Path $destination 'Deadlock.dll') -Force
