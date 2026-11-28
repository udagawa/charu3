# Windows 上でのビルド (PowerShell)
#   .\build.ps1            -> Debug ビルド
#   .\build.ps1 Release    -> Release ビルド
param([string]$Configuration = "Debug", [string]$Platform = "x64")
$ErrorActionPreference = "Stop"
dotnet build "$PSScriptRoot\src\Charu4.App\Charu4.App.csproj" -c $Configuration -p:Platform=$Platform
Write-Host "出力: $PSScriptRoot\src\Charu4.App\bin\Windows_NT\$Platform\$Configuration\net10.0-windows10.0.19041.0\win-$($Platform.ToLower())\Charu4.exe"
