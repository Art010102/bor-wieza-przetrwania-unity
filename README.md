# Bór: Wieża Przetrwania

Survival game on a round forest island. You are Borys the forester:
gather wood and food, build a base, survive the wolf sieges that
double every minute, craft a boat and explore the neighbour islands.

Unity project, editor version **7000.0.0b1** (Unity 7.0 Beta), URP.

## How to open the game

1. Install Unity Hub and editor 7000.0.0b1 with Android Build Support,
   Android SDK and NDK Tools, and OpenJDK.
2. In Unity Hub: Projects, Add, **Add from repository**.
3. Paste this link: https://github.com/Art010102/bor-wieza-przetrwania-unity
4. Open the project. On first open it downloads the models and
   sounds automatically from GitHub Releases. Just wait for the
   Console message that everything is installed.
5. Menu **Bor**, **Build Main Scene**.
6. Press **Play**.

That is all. No commands, no manual scripts.

## Updates

The project checks GitHub for updates every time the editor opens
and pulls them automatically. You can also force it any time with
menu **Bor**, **Update From GitHub**. After an update that changes
the scene layout, run **Bor**, **Build Main Scene** once more.

## Notes

- Models (9 CC BY archives, see CREDITS.md) and sounds live in the
  GitHub Releases `models-v1` and `audio-v1`, not in git. The editor
  fetches them on first open; `fetch-models.ps1` is only a fallback.
- Bundle id: `com.bor.wiezaprzetrwania`.
