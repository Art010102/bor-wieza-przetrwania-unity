# Prefabs

No binary prefab assets are stored in this repository yet: every object in
the game is currently built at runtime from code, so the project stays fully
text based and pushable through text-only channels.

Runtime-built objects that act as prefabs:

- Trees, palms, bushes and grass: `TreeFactory` in `Assets/Scripts/`
- Player (Borys): built by `PlayerController.BuildVisual()`
- Wolves: built by `WolfAI.CreateWolf()`
- Buildings (floor, wall, door, bed, campfire, catapult): built by
  `BuildingSystem.BuildPieceVisual()`

When real `.glb` models land in `Assets/Models/`, convert the most used
runtime objects into prefabs here (drag the loaded model into this folder in
the Unity Editor) and keep the procedural builders as fallbacks.
