#!/usr/bin/env bash
# WSL から Windows 側の dotnet.exe でビルドする (UNC パスのまま)。
#   ./build-from-wsl.sh [Debug|Release]
set -euo pipefail
CONF="${1:-Debug}"
HERE="$(cd "$(dirname "$0")" && pwd)"
"/mnt/c/Program Files/dotnet/dotnet.exe" build "$(wslpath -w "$HERE/src/Charu4.App/Charu4.App.csproj")" -c "$CONF" -p:Platform=x64 -nologo
echo "出力: $(wslpath -w "$HERE/src/Charu4.App/bin/Windows_NT/x64/$CONF/net10.0-windows10.0.19041.0/win-x64/Charu4.exe")"
