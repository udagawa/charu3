#!/usr/bin/env bash
# WSL から Windows 側の dotnet.exe でビルドする (UNC パスのまま)。
#   ./build-from-wsl.sh [Debug|Release]
# ビルドが終わったら出力一式を dist/ にコピーする (dist/ に置いた Charu4.ini・Charu4.duckdb・ログは残る)
set -euo pipefail
CONF="${1:-Debug}"
HERE="$(cd "$(dirname "$0")" && pwd)"
"/mnt/c/Program Files/dotnet/dotnet.exe" build "$(wslpath -w "$HERE/src/Charu4.App/Charu4.App.csproj")" -c "$CONF" -p:Platform=x64 -nologo
mkdir -p "$HERE/dist"
cp -rf "$HERE/src/Charu4.App/bin/Windows_NT/x64/$CONF/net10.0-windows10.0.19041.0/." "$HERE/dist/"
echo "出力: $(wslpath -w "$HERE/dist/Charu4.exe") ($CONF)"
