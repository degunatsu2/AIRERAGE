#!/bin/bash
# 動物の形を彫り、絵を塗り、骨を付けて FBX にし、Unity のフォルダへ写す。
#   bash tools/animals/build.sh <deer|otter|heron|nut> 作業フォルダ [Python] [paint]
# 4 つ目に paint と書くと、形はそのままで、塗るところから。見るだけなら Assets へ写さずに作業フォルダの out・fbx を見る（COPY=0）。
set -euo pipefail
HERE=$(cd "$(dirname "$0")" && pwd); N=$1; W=$2; PY=${3:-python3}; FROM=${4:-}
declare -A FACES=([deer]=15000 [otter]=14000 [heron]=9000 [nut]=900) SIZE=([deer]=2048 [otter]=2048 [heron]=2048 [nut]=512)
NAME=${N^}; mkdir -p "$W/out" "$W/fbx"; cd "$HERE"
if [ "$FROM" != paint ]; then
  "$PY" carve.py "$N" "$W"
  blender -b -noaudio --python-exit-code 1 -P mesh.py -- "$W/body.npz" "$W/mesh.npz" "${FACES[$N]}" | grep MESH
fi
"$PY" paint.py "$N" "$W" "$W/out" "${SIZE[$N]}"
blender -b -noaudio --python-exit-code 1 -P rig.py -- "$N" "$W" "$W/fbx/$NAME.fbx" 9 | grep "^RIG"
if [ "${COPY:-1}" = 1 ]; then
  D="$HERE/../../Assets/_Project/Models/Animals/$NAME"; mkdir -p "$D"
  cp "$W/fbx/$NAME.fbx" "$W/out/T_${NAME}_"*.png "$D/"
  echo "写した: $D"
fi
