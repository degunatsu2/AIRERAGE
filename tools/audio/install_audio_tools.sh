#!/bin/bash
# BGM と SE の制作に使う道具を導入する（Linux。クラウドのセッションで使う。tools/audio/README.md）。
# すでに入っているものは飛ばすので、何度実行してもよい。音源（サンプル）は合わせて約 5GB。
# 効果音だけを作り直すときは `--se` を付ける（曲の音源の約 5GB を取らない）。
#
# - シンセ: Surge XT（VST3、GPL）と Dexed（DX7 の再現、VST3、GPL）。リバーブ: Dragonfly Reverb（VST3、GPL）
# - 音源: sfzinstruments の 4 つ（ドラム 2 つ・ベースは CC0、ローズは「音楽を作るのに使うのは自由」）。曲の書き出しにだけ使い、音源そのものは配布しない
# - 効果音の素材: VCSL（打楽器・ハープなどの録音）・Sonic Pi の samples・Kenney の interface sounds。どれも CC0。重ねて加工してから使う
# - Python: DawDreamer（プラグインを画面なしで鳴らす）、pedalboard（エフェクト）、pyloudnorm（ラウドネス）ほか
set -euo pipefail

ONLY_SE=0
[ "${1:-}" = "--se" ] && ONLY_SE=1

AUDIO_DIR="${AIRERAGE_AUDIO_DIR:-/opt/airerage-audio}"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
DOWNLOADS="$AUDIO_DIR/downloads"
PLUGINS="$AUDIO_DIR/plugins"
SAMPLES="$AUDIO_DIR/samples"
mkdir -p "$DOWNLOADS" "$PLUGINS" "$SAMPLES"

log() { echo "[audio] $*" >&2; }

# ファイルを取得して、SHA-256 が合うか確かめる（合わなければ止める）。
fetch() {
  local url="$1" out="$2" sha="$3"
  if [ ! -f "$out" ] || ! echo "$sha  $out" | sha256sum -c --status; then
    log "取得: $url"
    curl -fsSL --retry 3 -o "$out.part" "$url"
    mv "$out.part" "$out"
  fi
  echo "$sha  $out" | sha256sum -c --status || { log "SHA-256 が合わない: $out"; exit 1; }
}

export DEBIAN_FRONTEND=noninteractive
if ! command -v sox >/dev/null 2>&1 || [ ! -d /usr/lib/vst3/DragonflyHallReverb.vst3 ]; then
  log "apt: sox, ffmpeg, Dragonfly Reverb"
  apt-get update -qq
  apt-get install -y -qq sox ffmpeg dragonfly-reverb-vst3 >/dev/null
fi

if [ ! -d "/usr/lib/vst3/Surge XT.vst3" ]; then
  fetch https://github.com/surge-synthesizer/releases-xt/releases/download/1.3.4/surge-xt-linux-x64-1.3.4.deb \
    "$DOWNLOADS/surge-xt.deb" a6e55064487f624147d515b9ae5fc79a568b69746675b2083abde628ca7bb151
  log "Surge XT 1.3.4"
  apt-get install -y -qq "$DOWNLOADS/surge-xt.deb" >/dev/null
fi

if [ ! -d "$PLUGINS/Dexed.vst3" ]; then
  fetch https://github.com/asb2m10/dexed/releases/download/v0.9.8/dexed-0.9.8-lnx.zip \
    "$DOWNLOADS/dexed.zip" 5d026f53504f9303ae2a4a635cf6fdfc50ab9c947cbc0a20ecb5c8f323402dab
  log "Dexed 0.9.8"
  rm -rf "$DOWNLOADS/dexed"
  mkdir -p "$DOWNLOADS/dexed"
  (cd "$DOWNLOADS/dexed" && unzip -q ../dexed.zip)
  cp -r "$(find "$DOWNLOADS/dexed" -type d -name 'Dexed.vst3' | head -1)" "$PLUGINS/"
fi

if [ ! -x "$AUDIO_DIR/bin/python" ]; then
  log "Python の仮想環境: $AUDIO_DIR"
  python3 -m venv "$AUDIO_DIR"
fi
if ! "$AUDIO_DIR/bin/pip" freeze 2>/dev/null | grep -q '^soxr=='; then
  log "Python のパッケージ"
  "$AUDIO_DIR/bin/pip" install -q -r "$SCRIPT_DIR/requirements.txt"
fi

# 音源。コミットを固定して、浅く取得する。4 つ目以降の引数を渡すと、そのフォルダだけを取る（sparse checkout）。
clone() {
  local name="$1" url="$2" commit="$3"
  shift 3
  if [ "$(git -C "$SAMPLES/$name" rev-parse HEAD 2>/dev/null || true)" = "$commit" ]; then
    return
  fi
  log "音源: $name"
  rm -rf "$SAMPLES/$name"
  git init -q "$SAMPLES/$name"
  git -C "$SAMPLES/$name" config gc.auto 0
  git -C "$SAMPLES/$name" remote add origin "$url"
  if [ "$#" -gt 0 ]; then
    git -C "$SAMPLES/$name" sparse-checkout init --no-cone
    printf '%s\n' "$@" > "$SAMPLES/$name/.git/info/sparse-checkout"
    git -C "$SAMPLES/$name" fetch -q --depth 1 --filter=blob:none origin "$commit"
  else
    git -C "$SAMPLES/$name" fetch -q --depth 1 origin "$commit"
  fi
  GIT_LFS_SKIP_SMUDGE=1 git -C "$SAMPLES/$name" checkout -q FETCH_HEAD
}

# 効果音の素材（使う楽器だけ。sounds/palette.py・menu.py・match.py が重ねて使う）。
STRUCK="/Idiophones/Struck Idiophones"
MEMBRANE="/Membranophones/Struck Membranophones"
clone vcsl https://github.com/sgossner/VCSL c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e /LICENSE /README.md \
  "$STRUCK/Anvil/" "$STRUCK/Bell Tree/" "$STRUCK/Brake Drum/" "$STRUCK/Claps/" "$STRUCK/Clash Cymbals 1/" "$STRUCK/Claves/" \
  "$STRUCK/Finger Cymbals/" "$STRUCK/Flexatone/" "$STRUCK/Glockenspiel/" "$STRUCK/Gong 1/" "$STRUCK/Hand Chimes/" "$STRUCK/Mark Trees/" \
  "$STRUCK/Ratchet/" "$STRUCK/Slapstick/" "$STRUCK/Suspended Cymbal 1/" "$STRUCK/Triangles/" "$STRUCK/Tubular Glockenspiel/" \
  "$STRUCK/Vibraphone/" "$STRUCK/Woodblock/" "$STRUCK/Cajon/" "/Idiophones/Friction Idiophones/Wine Glasses/" \
  "/Chordophones/Composite Chordophones/Concert Harp/" "/Chordophones/Composite Chordophones/Strumstick/" \
  "$MEMBRANE/Bass Drum 1/" "$MEMBRANE/Timpani 1/" "$MEMBRANE/Tom 1/" "$MEMBRANE/Frame Drum/" "$MEMBRANE/Snare Drum, Modern 1/"
clone sonic-pi https://github.com/sonic-pi-net/sonic-pi 68a38d07b8bd7e261e05649228f365635641b55c /LICENSE.md /etc/samples/
clone kenney-interface-sounds https://github.com/Calinou/kenney-interface-sounds 4596a49eaf5a533948d49a47467f606bcdea70ff
if [ "$ONLY_SE" = 1 ]; then
  log "完了: $AUDIO_DIR（効果音だけ。書き出しは tools/audio/README.md）"
  exit 0
fi

# 曲の音源。
clone virtuosity_drums https://github.com/sfzinstruments/virtuosity_drums 9f04cf9a734527edfbb0a4eee1f674e45bbf71bc
clone black_and_blue_basses https://github.com/sfzinstruments/karoryfer.black-and-blue-basses 6e7d674cdb41be7a54dbccb15472401ad01099b9
clone jRhodes3d https://github.com/sfzinstruments/jlearman.jRhodes3d aea5b8d3e11e2f7102593789a4e0a0e41b30271a
# シンバルとハイハットだけ（明るい音。CC0）
clone unruly_drums https://github.com/sfzinstruments/karoryfer.unruly-drums 9bf75c2a1392f190cd1c264645653629f0b3a097 \
  /LICENSE /Samples/c16/ /Samples/h14/ /Samples/r20/

log "完了: $AUDIO_DIR（曲の書き出しは tools/audio/README.md）"
