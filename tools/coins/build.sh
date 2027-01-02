#!/usr/bin/env bash
# コインの導線の台本（tools/coins/routes）を本物のシミュレーションで動かし、Editor/Stages/StageCoins.cs を作り直す。
# 使い方:
#   bash tools/coins/build.sh                 全ステージの表を書く
#   bash tools/coins/build.sh plan Stage_Lab  1 つのステージだけ動かし、地図の絵を Logs/CoinRoutes に描く（表は書かない）
# 地形・仕掛けを変えたときは、先に Unity で Logs/StageGeometry を書き出す:
#   Unity -batchmode -nographics -quit -projectPath . -executeMethod Airerage.Editor.StageGeometryExport.Export
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
geometry=Logs/StageGeometry
out=Logs/CoinRoutes
[ -d "$geometry" ] || { echo "$geometry がない。Unity で StageGeometryExport.Export を実行する" >&2; exit 1; }
dotnet build -c Release -v q tools/coins/CoinRoutes.csproj | grep -E "error|warning" || true
run() { dotnet tools/coins/bin/Release/net8.0/coinroutes.dll "$@"; }
if [ "${1:-}" = plan ]; then
    run plan "$geometry" tools/coins/routes "$out" "$2" || true
    python3 -I tools/coins/draw.py "$geometry/$2.json" "$out/$2.png" "$out/$2.plan.json"
    exit 0
fi
run write "$geometry" tools/coins/routes "$out" Assets/_Project/Scripts/Editor/Stages/StageCoins.cs | grep -E "^==|^  !|^wrote"
