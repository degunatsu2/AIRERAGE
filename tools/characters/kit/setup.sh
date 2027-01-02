#!/bin/bash
# キャラクターの 3D モデルを作る道具を入れる（Blender 4.5 LTS・VRM の書き出しの道具・Python の部品）。約 2 分・1.5 GB。
# 入っている物は、そのまま使う。 bash tools/characters/kit/setup.sh
set -e
. "$(dirname "$0")/env.sh"
BV=4.5.18; VV=4.10.7; VSHA=7ff779e615dba3d67ca1f095d4011f4c9af3653f2c1ea9224cda25fc835e90ff; T=$AIRERAGE_MODEL_TOOLS; mkdir -p "$T"
if [ ! -x "$AIRERAGE_BLENDER" ]; then
  curl -fL --retry 4 -o "$T/blender.tar.xz" "https://download.blender.org/release/Blender4.5/blender-$BV-linux-x64.tar.xz"
  curl -fsL --retry 4 -o "$T/blender.sha256" "https://download.blender.org/release/Blender4.5/blender-$BV.sha256"
  want=$(awk -v f="blender-$BV-linux-x64.tar.xz" '$2==f||$2=="*"f{print $1}' "$T/blender.sha256"); got=$(sha256sum "$T/blender.tar.xz" | cut -d' ' -f1)
  [ -n "$want" ] && [ "$want" = "$got" ] || { echo "Blender のファイルが公式の値と一致しない"; exit 1; }
  mkdir -p "$T/blender"; tar -xf "$T/blender.tar.xz" -C "$T/blender" --strip-components=1; rm "$T/blender.tar.xz"
fi
if [ ! -f "$BLENDER_USER_SCRIPTS/addons/io_scene_vrm/__init__.py" ]; then             # GitHub のソースの書庫（tar.gz）は中身がお知らせだけなので、配布の zip を使う
  curl -fL --retry 4 -o "$T/vrm.zip" "https://github.com/saturday06/VRM-Addon-for-Blender/releases/download/v$VV/VRM_Addon_for_Blender-Extension-${VV//./_}.zip"
  echo "$VSHA  $T/vrm.zip" | sha256sum -c --quiet || { echo "VRM の道具のファイルが、確かめた版と違う"; exit 1; }
  mkdir -p "$BLENDER_USER_SCRIPTS/addons/io_scene_vrm"
  python3 -I -c "import sys, zipfile; z = zipfile.ZipFile(sys.argv[1]); z.extractall(sys.argv[2], [n for n in z.namelist() if not n.startswith('documentation/')])" "$T/vrm.zip" "$BLENDER_USER_SCRIPTS/addons/io_scene_vrm"
  rm "$T/vrm.zip"
fi
if [ ! -x "$AIRERAGE_MODEL_PYTHON" ]; then
  python3 -m venv "$T/venv"; "$T/venv/bin/pip" install -q numpy scipy pillow opencv-python-headless scikit-image
fi
command -v xvfb-run > /dev/null || { [ "$(id -u)" = 0 ] && apt-get install -y -q xvfb > /dev/null; }
"$AIRERAGE_BLENDER" -b --version | head -1
"$AIRERAGE_MODEL_PYTHON" -c "import cv2, numpy, scipy, PIL; print('numpy', numpy.__version__, 'opencv', cv2.__version__, 'scipy', scipy.__version__, 'pillow', PIL.__version__)"
ls "$BLENDER_USER_SCRIPTS/addons"
