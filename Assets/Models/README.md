# Model slots (CC BY external models)

Project editor: Unity 7000.0.0b1 (Unity 7 beta). Models load at
runtime via glTFast `com.unity.cloud.gltfast` 6.21.0.

The 9 model archives are binary files, so they are **not in git**.
They live in this repository's GitHub Release **models-v1**, one zip
per slot, named exactly like the slot. Run `fetch-models.ps1`
(Windows) or `./fetch-models.sh` (macOS / Linux) from the `unity/`
folder once after cloning: it downloads all 9 and installs them into
both folders below. Each installed slot is a glTF folder set:

```
Assets/Models/<slot>/scene.gltf
Assets/Models/<slot>/scene.bin
Assets/Models/<slot>/textures/*
Assets/Models/<slot>/license.txt
```

The same folders are copied to `Assets/StreamingAssets/Models/<slot>/`
so they survive into device builds. On editor / desktop `ModelSlots`
looks in `Application.dataPath/Models` first and in
`StreamingAssets/Models` second, and loads `<slot>/scene.gltf` from a
file path with glTFast (`com.unity.cloud.gltfast`, declared in
`Packages/manifest.json`). On Android the StreamingAssets copies are
packed inside the APK, where file paths cannot reach them, so
`ModelSlots` loads them from `Application.streamingAssetsPath` as
URLs instead: glTFast fetches `scene.gltf` via UnityWebRequest and
resolves the relative `scene.bin` / `textures/` itself. A single binary `<slot>.glb` file placed
next to the folders is still accepted as a fallback form, and if a
slot were ever emptied the game falls back to its procedural models
(`TreeFactory`, `PlayerController`, `BuildingSystem`), so the game
runs identically with zero, some, or all slots present.

How the loaded models are used:

- trees and rocks are spawned from the loaded scenes variant by variant
  (`IslandGenerator`),
- the hero model replaces Borys's procedural body
  (`PlayerController.TryApplyExternalHero`),
- wall / campfire / catapult / watchtower / smokehouse use their model
  as the placed building's visual (`BuildingSystem.SlotFileFor`).

## Slots

| Slot folder | Used for | Source | License |
| --- | --- | --- | --- |
| `tree-scene-nicholas/` | Island trees (scene is split into single trees at load) | Sketchfab, "Low Poly Tree Scene Free" by Nicholas-3D, https://sketchfab.com/3d-models/low-poly-tree-scene-free-89daa5e21f0d4f08a59dba0d566e88bd | CC BY 4.0 |
| `trees-djmaesen/` | Extra tree variants | Sketchfab, "Trees" by DJMaesen (@bumstrum), https://sketchfab.com/3d-models/trees-dbd3f20966de4cae9170413b9c6f891d | CC BY 4.0 |
| `stone-pack/` | Rocks / stone nodes | Sketchfab, "Stone Pack" by ashkan.fancy, https://sketchfab.com/3d-models/stone-pack-f3e0a67b9ca243b09119177649f21e17 | CC BY 4.0 |
| `hero-viking/` | Borys hero model (rigged) | Sketchfab, "Viking - rigged for animation" by Andy Woodhead, https://sketchfab.com/3d-models/viking-rigged-for-animation-79321179bafb4d558f0cd6a4a014ba9a | CC BY 4.0 |
| `palisade/` | Wall building piece | Sketchfab, "Palisade" by adam127, https://sketchfab.com/3d-models/palisade-c88f57eb0d734484b010c3f170e48d4a | CC BY 4.0 |
| `viking-house/` | Smokehouse building | Sketchfab, "Viking House" by Roman_Nilikovskii, https://sketchfab.com/3d-models/viking-house-cea7cbebcd3842e5b08d72b237ca830a | CC BY 4.0 |
| `watchtower/` | Watchtower building | Sketchfab, "Low Poly Watchtower (Isometric)" by Pippa (@Planetrix23), https://sketchfab.com/3d-models/low-poly-watchtower-isometric-239b874ebfb1474a8de0e0adb7c681e1 | CC BY 4.0 |
| `catapult/` | Catapult building | Sketchfab, "Medieval Catapult" by DigitalBirb, https://sketchfab.com/3d-models/medieval-catapult-9b41be30f9fe4a48818201660704d1d0 | CC BY 4.0 |
| `fire-pit/` | Campfire building | Sketchfab, "Medieval Fire Pit" by Lucho R., https://sketchfab.com/3d-models/medieval-fire-pit-fogon-medieval-7bc5927cd7ec40ba8325199ca8d5d830 | CC BY 4.0 |

Full attribution for every model is in `CREDITS.md` in the project
root. The archives in the GitHub Release **models-v1** are the
original Sketchfab downloads, so a slot can always be restored from
scratch by rerunning the fetch script.

Do not add models under CC BY-NC, CC BY-ND, or "editorial only"
licenses: they cannot be used in a commercial Google Play release.

## Notes

- Android: never resolve StreamingAssets model files with
  `File.Exists` / `File.ReadAllBytes`; inside an APK those APIs see
  nothing and every slot would silently fall back to procedural
  models. The Android branch of `ModelSlots.PreloadAll` goes through
  UnityWebRequest / glTFast URL loading for this reason.
- The rigged hero model is swapped in as a static visual: the project
  ships no Animator controller for it, so its own walk/row animations
  are not driven yet. Movement and turning work through the player
  root transform either way.
- glTF scenes keep their authored scale. If a model is far off the
  procedural footprint (about 2 world units per building, 3-5 units
  per tree), rescale it in Blender before export rather than in code.
