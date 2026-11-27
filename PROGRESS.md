# Progress

Phase 2 – Prototype ("is it fun?"). Updated 2026-11-27.

## Done
- **World:** endless, seeded terrain streamed in chunks; river, slopes, rock/dirt/gravel layers; Blender trees (spruce, pine, birch, with LODs and billboards), rocks, bilberry bushes, deadwood; 3D Blender grass patches (GPU instanced); fog, day/night, wind, ambient sound.
- **Player:** first-person movement, look, sprint/stamina, Blender arms with the held item, pick up, harvest, throw, interact.
- **Survival:** health, hunger, thirst, warmth (cold at night, warmth by the fire), meat spoils, tools wear out, death screen.
- **Crafting & building:** inventory with slots and weight, recipes as data, "Ideas" (recipes appear when you hold the ingredients), build mode, campfire (Blender model, light, embers).
- **Animals:** hare (flees) and wolf (stalks, attacks), Blender models, carcasses to butcher.
- **UI:** round gauges around icons, hotbar, bag, ideas cards, settings (4 quality levels + each option by hand), pause screen, main menu.
- **Quality:** Low / Medium / High / Ultra, adaptive render scale, FPS counter.
- **Tests:** 18 edit-mode tests pass (inventory, recipes, vitals).

## Left (before the end of the phase)
- Save / load (versioned JSON) and its tests.
- Full playthrough with checklist, merge, tag `v0.2-prototype`.

## Known bugs
- A thin seam in the ground texture can show where two terrain chunks meet.
- Grass and tree leaves do not sway in the wind yet.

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
