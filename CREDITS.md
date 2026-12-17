# Credits

## Game

Bór: Wieża Przetrwania. Design and code in this repository.

## External 3D models (included in the repository)

All 9 models below are **included in this repository** as glTF folder
sets under `Assets/Models/<slot>/` (and copied to
`Assets/StreamingAssets/Models/<slot>/` for builds), and are loaded at
runtime by `ModelSlots.cs` via glTFast. Each is licensed under
Creative Commons Attribution 4.0 (CC BY 4.0,
http://creativecommons.org/licenses/by/4.0/), which allows commercial
use with attribution. The original download archives are also kept in
the GitHub Release **models-v1** of this repository.

| Slot folder | Model | Author | Source |
| --- | --- | --- | --- |
| `tree-scene-nicholas/` | "Low Poly Tree Scene Free" | Nicholas-3D | https://sketchfab.com/3d-models/low-poly-tree-scene-free-89daa5e21f0d4f08a59dba0d566e88bd |
| `trees-djmaesen/` | "Trees" | DJMaesen (@bumstrum) | https://sketchfab.com/3d-models/trees-dbd3f20966de4cae9170413b9c6f891d |
| `stone-pack/` | "Stone Pack" | ashkan.fancy | https://sketchfab.com/3d-models/stone-pack-f3e0a67b9ca243b09119177649f21e17 |
| `hero-viking/` | "Viking - rigged for animation" | Andy Woodhead | https://sketchfab.com/3d-models/viking-rigged-for-animation-79321179bafb4d558f0cd6a4a014ba9a |
| `palisade/` | "Palisade" | adam127 | https://sketchfab.com/3d-models/palisade-c88f57eb0d734484b010c3f170e48d4a |
| `viking-house/` | "Viking House" | Roman_Nilikovskii | https://sketchfab.com/3d-models/viking-house-cea7cbebcd3842e5b08d72b237ca830a |
| `watchtower/` | "Low Poly Watchtower (Isometric)" | Pippa (@Planetrix23) | https://sketchfab.com/3d-models/low-poly-watchtower-isometric-239b874ebfb1474a8de0e0adb7c681e1 |
| `catapult/` | "Medieval Catapult" | DigitalBirb | https://sketchfab.com/3d-models/medieval-catapult-9b41be30f9fe4a48818201660704d1d0 |
| `fire-pit/` | "Medieval Fire Pit" | Lucho R. | https://sketchfab.com/3d-models/medieval-fire-pit-fogon-medieval-7bc5927cd7ec40ba8325199ca8d5d830 |

Attribution lines, as required by CC BY 4.0 (also shown in the game's
credits):

- "Low Poly Tree Scene Free" by Nicholas-3D is licensed under Creative
  Commons Attribution 4.0.
- "Trees" by DJMaesen (@bumstrum) is licensed under Creative Commons
  Attribution 4.0.
- "Stone Pack" by ashkan.fancy is licensed under Creative Commons
  Attribution 4.0.
- "Viking - rigged for animation" by Andy Woodhead is licensed under
  Creative Commons Attribution 4.0.
- "Palisade" by adam127 is licensed under Creative Commons Attribution
  4.0.
- "Viking House" by Roman_Nilikovskii is licensed under Creative
  Commons Attribution 4.0.
- "Low Poly Watchtower (Isometric)" by Pippa (@Planetrix23) is
  licensed under Creative Commons Attribution 4.0.
- "Medieval Catapult" by DigitalBirb is licensed under Creative
  Commons Attribution 4.0.
- "Medieval Fire Pit" by Lucho R. is licensed under Creative Commons
  Attribution 4.0.

Not used:

- "Long Trees Collection" by Nicholas-3D: paid royalty-free pack;
  only usable after purchase, not included here.
- "Viking Character" by YB on Sketchfab: not downloadable and carries
  no license, so it cannot be used.
- Any CC BY-NC, CC BY-ND or non-downloadable Sketchfab listing:
  incompatible with a commercial Google Play release.

## Textures

Ground textures are downloaded on first editor open by
`BorAutoFetch` (not stored in git) into `Assets/Resources/Textures/`:

- Grass: "Leafy Grass" by Charlotte Baglioni, Poly Haven,
  https://polyhaven.com/a/leafy_grass, CC0 1.0
  (https://creativecommons.org/publicdomain/zero/1.0/).
  Files: `leafy_grass_diff_1k.jpg`, `leafy_grass_nor_gl_1k.png`
  from https://dl.polyhaven.org/file/ph-assets/Textures/
- Sand: "Coast Sand 01" by Rob Tuytel, Poly Haven,
  https://polyhaven.com/a/coast_sand_01, CC0 1.0.
  Files: `coast_sand_01_diff_1k.jpg`, `coast_sand_01_nor_gl_1k.png`
  from https://dl.polyhaven.org/file/ph-assets/Textures/

- Poly Haven (https://polyhaven.com), CC0.
- ambientCG (https://ambientcg.com), CC0.
- Kenney (https://kenney.nl), CC0: nature and prop models used by the
  web version and as fallback reference.

## Libraries

- glTFast (`com.unity.cloud.gltfast`, Unity registry), Apache-2.0:
  runtime glTF loading in `ModelSlots.cs`.
- Google Play Games plugin for Unity (optional, not bundled): sign-in
  and Saved Games in `GoogleAuth.cs` behind the `BOR_PLAYGAMES`
  scripting define.
