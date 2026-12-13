# Windows 上でのビルド (PowerShell)
#   .\build.ps1            -> Debug ビルド
#   .\build.ps1 Release    -> Release ビルド
#   .\build.ps1 Release ARM64
# 単一ファイルの exe に発行し (dotnet publish)、dist\Charu4.exe にコピーする
# (dist\ に置いた Charu4.toml・Charu4.duckdb・ログ・plugins\ は残る)
param([string]$Configuration = "Debug", [string]$Platform = "x64")
$ErrorActionPreference = "Stop"
$rid = if ($Platform -eq "ARM64") { "win-arm64" } else { "win-x64" }
dotnet publish "$PSScriptRoot\src\Charu4.App\Charu4.App.csproj" -c $Configuration -r $rid -p:Platform=$Platform
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$out = "$PSScriptRoot\src\Charu4.App\bin\Windows_NT\$Platform\$Configuration\net10.0-windows10.0.19041.0\$rid\publish"
$dist = "$PSScriptRoot\dist"
if (Get-Process Charu4 -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dist\*" }) {
    Write-Error "dist\Charu4.exe が起動中です。終了してからもう一度ビルドしてください。"
}
New-Item -ItemType Directory -Force $dist | Out-Null
Copy-Item "$out\Charu4.exe" $dist -Force

# 単一ファイルにする前の出力 (dll 一式) が残っていれば消す。利用者のファイル (設定・データ・ログ・plugin\ plugins\) は消さない
$old = @(Get-ChildItem $dist -File | Where-Object { $_.Extension -in ".dll", ".pdb" -or $_.Name -like "Charu4.deps.json" -or $_.Name -like "Charu4.runtimeconfig*.json" })
$old += @(Get-ChildItem $dist -Directory | Where-Object {
    $_.Name -in "Assets", "runtimes" -or ($_.Name -match '^[a-z]{2}(-[A-Za-z]{2,4})?$' -and (Get-ChildItem $_.FullName -File | Where-Object { $_.Name -notlike "*.resources.dll" }).Count -eq 0)
})
foreach ($f in $old) {
    Write-Host "古い出力を削除: $($f.Name)"
    Remove-Item -Recurse -Force $f.FullName
}
Write-Host "出力: $dist\Charu4.exe ($Configuration, $rid)"
