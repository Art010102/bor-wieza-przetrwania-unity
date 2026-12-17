#!/usr/bin/env bash
# Downloads the 9 CC BY model archives from the GitHub Release models-v1
# and installs them into Assets/Models/<slot>/ plus the StreamingAssets
# copies Android builds need, then downloads the 14 synthesized sound
# effects from the GitHub Release audio-v1 into Assets/Resources/Audio/
# (with a mirror in Assets/Audio/). Run from the unity/ project folder.
# One run of this script is the only step between a fresh clone and the
# complete game assets.
set -euo pipefail
cd "$(dirname "$0")"
BASE="https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/models-v1"
SLOTS=(tree-scene-nicholas trees-djmaesen stone-pack hero-viking palisade viking-house watchtower catapult fire-pit)
for slot in "${SLOTS[@]}"; do
  if [ -f "Assets/Models/$slot/scene.gltf" ] && [ -f "Assets/StreamingAssets/Models/$slot/scene.gltf" ]; then
    echo "$slot already installed, skipping"
    continue
  fi
  echo "Downloading $slot.zip"
  tmp="$(mktemp -d)"
  curl -fL "$BASE/$slot.zip" -o "$tmp/$slot.zip"
  mkdir -p "Assets/Models/$slot" "Assets/StreamingAssets/Models/$slot"
  unzip -o -q "$tmp/$slot.zip" -d "Assets/Models/$slot"
  cp -R "Assets/Models/$slot/." "Assets/StreamingAssets/Models/$slot/"
  rm -rf "$tmp"
  echo "$slot installed"
done
echo "All 9 models are in Assets/Models and Assets/StreamingAssets/Models."
AUDIO_BASE="https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/audio-v1"
SOUNDS=(build catapult catch chop click craft day_chime eat hit hurt levelup place splash wolf_hit)
mkdir -p "Assets/Resources/Audio" "Assets/Audio"
for sound in "${SOUNDS[@]}"; do
  if [ -f "Assets/Resources/Audio/$sound.wav" ] && [ -f "Assets/Audio/$sound.wav" ]; then
    echo "$sound.wav already installed, skipping"
    continue
  fi
  echo "Downloading $sound.wav"
  curl -fL "$AUDIO_BASE/$sound.wav" -o "Assets/Resources/Audio/$sound.wav"
  cp "Assets/Resources/Audio/$sound.wav" "Assets/Audio/$sound.wav"
  echo "$sound.wav installed"
done
echo "All 14 sounds are in Assets/Resources/Audio and Assets/Audio."
mkdir -p "Assets/Resources/Textures"
download_tex() {
  if [ ! -f "Assets/Resources/Textures/$1" ]; then
    curl -fL "$2" -o "Assets/Resources/Textures/$1"
  fi
}
download_tex "leafy_grass_diff_1k.jpg" "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/leafy_grass/leafy_grass_diff_1k.jpg"
download_tex "leafy_grass_nor_gl_1k.png" "https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/leafy_grass/leafy_grass_nor_gl_1k.png"
download_tex "coast_sand_01_diff_1k.jpg" "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/coast_sand_01/coast_sand_01_diff_1k.jpg"
download_tex "coast_sand_01_nor_gl_1k.png" "https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/coast_sand_01/coast_sand_01_nor_gl_1k.png"
echo "Ground textures are in Assets/Resources/Textures."
echo "Done. Models, sounds and ground textures are installed; open the project in Unity."
