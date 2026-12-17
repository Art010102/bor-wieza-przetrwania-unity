# Downloads the 9 CC BY model archives from the GitHub Release models-v1
# and installs them into Assets/Models/<slot>/ plus the StreamingAssets
# copies Android builds need, then downloads the 14 synthesized sound
# effects from the GitHub Release audio-v1 into Assets/Resources/Audio/
# (with a mirror in Assets/Audio/). One run of this script is the only
# step between a fresh clone and the complete game assets.
# Run from the project root folder:
#   powershell -ExecutionPolicy Bypass -File .\fetch-models.ps1
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$Base = "https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/models-v1"
$Slots = @("tree-scene-nicholas", "trees-djmaesen", "stone-pack", "hero-viking", "palisade", "viking-house", "watchtower", "catapult", "fire-pit")
foreach ($Slot in $Slots) {
    $ModelDir = "Assets/Models/$Slot"
    $StreamDir = "Assets/StreamingAssets/Models/$Slot"
    if ((Test-Path "$ModelDir/scene.gltf") -and (Test-Path "$StreamDir/scene.gltf")) {
        Write-Host "$Slot already installed, skipping"
        continue
    }
    Write-Host "Downloading $Slot.zip"
    $Zip = Join-Path $env:TEMP "$Slot.zip"
    Invoke-WebRequest -Uri "$Base/$Slot.zip" -OutFile $Zip
    New-Item -ItemType Directory -Force -Path $ModelDir, $StreamDir | Out-Null
    Expand-Archive -Path $Zip -DestinationPath $ModelDir -Force
    Copy-Item -Path "$ModelDir/*" -Destination $StreamDir -Recurse -Force
    Remove-Item $Zip -Force
    Write-Host "$Slot installed"
}
Write-Host "All 9 models are in Assets/Models and Assets/StreamingAssets/Models."
$AudioBase = "https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/audio-v1"
$Sounds = @("build", "catapult", "catch", "chop", "click", "craft", "day_chime", "eat", "hit", "hurt", "levelup", "place", "splash", "wolf_hit")
New-Item -ItemType Directory -Force -Path "Assets/Resources/Audio", "Assets/Audio" | Out-Null
foreach ($Sound in $Sounds) {
    if ((Test-Path "Assets/Resources/Audio/$Sound.wav") -and (Test-Path "Assets/Audio/$Sound.wav")) {
        Write-Host "$Sound.wav already installed, skipping"
        continue
    }
    Write-Host "Downloading $Sound.wav"
    Invoke-WebRequest -Uri "$AudioBase/$Sound.wav" -OutFile "Assets/Resources/Audio/$Sound.wav"
    Copy-Item -Path "Assets/Resources/Audio/$Sound.wav" -Destination "Assets/Audio/$Sound.wav" -Force
    Write-Host "$Sound.wav installed"
}
Write-Host "All 14 sounds are in Assets/Resources/Audio and Assets/Audio."
Write-Host "Done. Models and sounds are installed; open the project in Unity."
