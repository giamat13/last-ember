# Last Ember

*The last ember is all that stands between you and the Ice Age night.*

Last Ember is a realistic first-person survival game set at the end of the last Ice Age, about 15,000 years ago.
You wake up by a river in a frozen valley with nothing. You are hungry, cold, and night is coming.
Every skill you learn – a sharp stone, fire, a spear, a shelter, fur clothing – is a real step that changes what you can do.
In the end you gather a tribe, build a village and survive the winter.

- First person, hands and tools visible
- Realistic rules: food spoils, injuries take time, nights are truly dark, no map markers
- Hunger, thirst, body warmth, stamina and health
- Animals with sight, hearing and smell (wind matters)
- Progress by crafting and building – no skill tree

## Status
Early development. See [PROGRESS.md](PROGRESS.md).

## Opening the project
You need:
- **Unity 6000.3.29f1** (Unity 6 LTS) with Windows Build Support, installed from Unity Hub. Sign in to Unity Hub with a free Unity Personal account.
- **Git** and **[Git LFS](https://git-lfs.com)**. The big files (models, textures, sounds) are stored with Git LFS.
- **Blender 5.3** (only needed to edit the 3D models in `Blender/`).
- **Visual Studio Code** with the **C# Dev Kit** extension (for editing code). Visual Studio also works.

Steps:
1. Install the tools above.
2. Clone the project: `git clone https://github.com/GIAMAT13/last-ember.git`. Git LFS downloads the big files.
3. Open the cloned folder in Unity Hub (Add → Add project from disk, or `unity open .`).
4. The first open takes several minutes. Unity imports all assets and packages and creates the `Library` folder, which is not stored in git.
5. Optional, once: in Unity, Edit → Preferences → External Tools → External Script Editor → Visual Studio Code. Scripts then open in VS Code.
6. To launch from VS Code, install its recommended extensions and press **F5**, then choose **Open Last Ember in Unity**. This opens the `MainMenu` scene and starts Play Mode; Unity CLI (`unity`) must be available.
7. Or open `Assets/_Game/Scenes/MainMenu.unity` and press Play in Unity.
8. To run the automatic tests: Window → General → Test Runner → EditMode → Run All.

## Controls
WASD move · Shift sprint · Ctrl sneak · Space jump · E interact · Left mouse use · Right mouse aim ·
Tab inventory · C crafting · T technology tree · K skills · B build · 1–6 / wheel switch item · Esc menu

## Learn Ember
Automatic, game-triggered study exercises can be enabled in Settings. Choose topics and set the balance between learning and uninterrupted play. Each event creates a fresh question with randomized values rather than selecting from a small fixed list.

## Tech
Unity 6 + URP, new Input System, AI Navigation, Cinemachine, TextMeshPro, Localization. Models made in Blender.

## License
MIT © 2026 GIAMAT13 – see [LICENSE](LICENSE). The license covers the code and the models made for this project.
Third-party assets keep their own licenses, listed in [CREDITS.md](CREDITS.md).
