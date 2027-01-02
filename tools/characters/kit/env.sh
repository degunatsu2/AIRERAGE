# 道具の場所。source して使う（setup.sh が入れる先。変えるときは、先に環境変数を決めておく）
export AIRERAGE_MODEL_TOOLS=${AIRERAGE_MODEL_TOOLS:-$HOME/.cache/airerage-model}
export AIRERAGE_BLENDER=${AIRERAGE_BLENDER:-$AIRERAGE_MODEL_TOOLS/blender/blender}
export AIRERAGE_MODEL_PYTHON=${AIRERAGE_MODEL_PYTHON:-$AIRERAGE_MODEL_TOOLS/venv/bin/python}
export BLENDER_USER_SCRIPTS=${BLENDER_USER_SCRIPTS:-$AIRERAGE_MODEL_TOOLS/scripts}
