# Progress

Phase 2 – Prototype ("is it fun?"). Updated 2026-11-28.

## Done
- **World:** endless, seeded terrain streamed in chunks; river, slopes, rock/dirt/gravel layers; Blender trees (spruce, pine, birch, with LODs and billboards), rocks, bilberry bushes, deadwood; 3D Blender grass patches (GPU instanced); fog, day/night, wind, ambient sound.
- **Player:** first-person movement, look, sprint/stamina, Blender arms with the held item, pick up, harvest, throw, interact.
- **Survival:** health, hunger, thirst, warmth (cold at night, warmth by the fire), meat spoils, tools wear out, death screen.
- **Crafting & building:** inventory with slots and weight, recipes as data, "Ideas" (recipes appear when you hold the ingredients), build mode, campfire (Blender model, light, embers).
- **Animals:** hare (flees) and wolf (stalks, attacks), Blender models, carcasses to butcher.
- **UI:** round gauges around icons, hotbar, bag, ideas cards, settings (4 quality levels + each option by hand), pause screen, main menu.
- **Quality:** Low / Medium / High / Ultra, adaptive render scale, FPS counter.
- **Tests:** 40 edit-mode tests pass (inventory, recipes, vitals, save files, ground scatter, animal endurance, tree trunks).
- **Save / load (2026-11-28):** "Save game" and "Export to file" in the pause menu, "Continue" and "Load from file" in the main menu. Versioned JSON (`.ember`), one slot with a backup. Saves the seed, time, player, what was picked up, broken or gathered, structures and fires, dropped items and bags, nearby animals. Autosaves every 10 real minutes, on leaving the game and after waking from death; a damaged file falls back to the backup.
- **Small fixes (2026-11-28):** small branches can be broken off trees for sticks (#10); animals wading in shallow water stand on the river bed instead of the surface (#17); drinking needs a long press and is offered only when thirsty (#19).
- **Hare chase (2026-11-28, #12):** the hare sprints in short bursts and then tires; the player sprints for about 15 s.
- **Fixed 2026-11-28:** campfire could not be placed (#8); sticks and stones are common everywhere and only exist near the player (#1); stones are bigger and paler, small rocks can be picked up (#3); the player no longer walks through trees (#2).
- **Windows build (2026-11-28):** `Tools/dev/buildwin.cs` builds into `Downloads\Last Ember` (no admin needed). The ground was invisible in the first build; terrain instancing shaders are now kept.

## Left (moved to phase 3)
- Grass and leaves swaying in the wind.

## Known bugs
- A thin seam in the ground texture can show where two terrain chunks meet.
- Grass and tree leaves do not sway in the wind yet.
- Animal paths may not go around tree trunks (not checked yet).

## Placeholders
- All sounds are generated in code (no recorded audio yet).
- Ground textures are generated in code.
- Arms and animals move with code (no skeletal animation yet).
- Item icons are baked from the 3D models in the editor.

## FPS (Editor Game view ~1470×720, user's PC: Core Ultra 5, integrated GPU, adaptive scale off)
| Quality | FPS |
| --- | --- |
| Low | 93 |
| Medium | 62 |
| High | 30 |
| Ultra | 13 |

Target: Low ≥ 30 @1080p on this PC – met with room to spare. High/Ultra are meant for RTX cards.
Editor numbers are a rough guide; a Windows build is usually faster.

2026-11-28, with the new sticks and stones (Editor Game view 2560×1248, other spot in the world): Low 100, Medium 67, High 51, Ultra 29.
