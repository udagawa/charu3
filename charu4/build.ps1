# Windows 上でのビルド (PowerShell)
#   .\build.ps1            -> Debug ビルド
#   .\build.ps1 Release    -> Release ビルド
# ビルドが終わったら出力一式を dist\ にコピーする (dist\ に置いた Charu4.ini・Charu4.duckdb・ログは残る)
param([string]$Configuration = "Debug", [string]$Platform = "x64")
$ErrorActionPreference = "Stop"
dotnet build "$PSScriptRoot\src\Charu4.App\Charu4.App.csproj" -c $Configuration -p:Platform=$Platform
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$out = "$PSScriptRoot\src\Charu4.App\bin\Windows_NT\$Platform\$Configuration\net10.0-windows10.0.19041.0"
$dist = "$PSScriptRoot\dist"
if (Get-Process Charu4 -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dist\*" }) {
    Write-Error "dist\Charu4.exe が起動中です。終了してからもう一度ビルドしてください。"
}
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item "$out\*" $dist -Recurse -Force
Write-Host "出力: $dist\Charu4.exe ($Configuration)"
