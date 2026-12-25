#!/bin/bash
# キャラクターの 3D モデルを作る・撮る・確かめる入口。 bash tools/characters/kit/model.sh storm_runner face out（使い方は kit.py の頭）
. "$(dirname "$0")/env.sh"
export PYTHONDONTWRITEBYTECODE=1
exec "$AIRERAGE_MODEL_PYTHON" "$(dirname "$0")/kit.py" "$@"
