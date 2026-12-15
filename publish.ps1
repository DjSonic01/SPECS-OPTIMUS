# Builds the portable single-file SPECS.exe into .\publish\
param([string]$OutDir = "$PSScriptRoot\publish")

dotnet publish "$PSScriptRoot\src\SPECS\SPECS.csproj" -c Release -r win-x64 -o $OutDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Get-Item "$OutDir\SPECS.exe"
Write-Host ""
Write-Host "Portable build ready: $($exe.FullName) ($([math]::Round($exe.Length/1MB,1)) MB)"
