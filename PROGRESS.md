# Progress

Phase 2 – Prototype ("is it fun?"). Updated 2026-12-02.

## Done
- **Hide covering (#173):** added a discoverable "Hide covering" insight to the technology tree. The Cover action is locked until the insight is learned; old saves that are already covered can still remove the hide. Existing inventory is re-checked on startup so a hide in an older save can trigger the idea.
- **World:** endless, seeded terrain streamed in chunks; river, slopes, rock/dirt/gravel layers; Blender trees (spruce, pine, birch, with LODs and billboards), rocks, bilberry bushes, deadwood, collectable tall grass, mud banks along the river; 3D Blender grass patches (GPU instanced); fog, day/night, wind, ambient sound.
- **Player:** first-person movement, look, sprint/stamina, Blender arms with the held item, pick up, harvest, throw, interact.
- **Debug commands:** in the Editor and Development Builds, press `/` to open the command box; `speed <x>` runs the whole game x times faster or slower (0.05-100, not saved; also multiplies the sleep time-lapse); `rest set|add <n>` sets tiredness; `give <itemId> [count]` adds an existing database item to the player's bag.
- **Survival:** health, hunger, thirst, warmth (cold at night, warmth by the fire), meat spoils, tools wear out, death screen.
- **Hide cover (#171):** the existing hide item can be toggled in the inventory; covering reduces both warmth gain and loss by a configurable 0.6 multiplier, and the state is saved. Losing the last hide, death, and respawn clear it. Added tests for cold loss, hot gain and save round-trip; Unity tests and Play Mode have not yet been run for this change.
- **Crafting & building:** inventory with slots and weight, recipes as data, "Ideas" (recipes appear when you hold the ingredients), build mode, campfire (Blender model, light, embers).
- **Animals:** hare (flees) and wolf (stalks, attacks), Blender models, carcasses to butcher.
- **UI:** round gauges around icons, hotbar, bag, ideas cards, skills panel (K; eight skills with individual level caps and progress bars), settings (4 quality levels + each option by hand), pause screen, main menu.
- **Quality:** Low / Medium / High / Ultra, adaptive render scale, FPS counter.
- **Tests:** 79 Edit Mode tests were previously confirmed passing. New tests now cover independent per-skill progression, Creativity save/load and hide-cover timing; they have not yet been run in Unity.
- **Save / load (2026-11-28):** "Save game" and "Export to file" in the pause menu, "Continue" and "Load from file" in the main menu. Versioned JSON (`.ember`), one slot with a backup. Saves the seed, time, player, what was picked up, broken or gathered, structures and fires, dropped items and bags, nearby animals. Autosaves every 10 real minutes, on leaving the game and after waking from death; a damaged file falls back to the backup.
- **Small fixes (2026-11-28):** small branches can be broken off trees for sticks (#10); animals wading in shallow water stand on the river bed instead of the surface (#17); drinking needs a long press and is offered only when thirsty (#19).
- **Animals avoid all water (#165):** the animal NavMesh excludes the water column up to the surface, including shallow water; sampled destinations below the surface are rejected.
- **Dehydration vision (#47):** low thirst adds a subtle, configurable Gaussian depth-of-field blur; the blur rises smoothly as thirst reaches zero.
- **Spoiled food (#48):** spoiled food is tinted green-brown in the inventory and hotbar, with a clear spoiled label in the item card; existing poisoning behavior is unchanged.
- **Surface footsteps (#57):** grass, stone, water and snow use distinct procedural step sounds. Snow is detected by a snow SurfaceTag or a terrain layer named Snow; the current terrain has no snow layer yet.
- **Underwater interactions (#167):** looking through the thin water-surface trigger now selects submerged interactables behind it (for example, dropped spears); water remains the drinking target when no submerged object is hit, and solid colliders still block the ray.
- **Hare chase (2026-11-28, #12):** the hare sprints in short bursts and then tires; the player sprints for about 15 s.
- **Fixed 2026-11-28:** campfire could not be placed (#8); sticks and stones are common everywhere and only exist near the player (#1); stones are bigger and paler, small rocks can be picked up (#3); the player no longer walks through trees (#2).
- **Windows build (2026-11-28):** `Tools/dev/buildwin.cs` builds into `Downloads\Last Ember` (no admin needed). The ground was invisible in the first build; terrain instancing shaders are now kept.
- **Grass, rope and mud (2026-11-28):** tall grass is gathered with E (2–3, grows back in 3 days); 4 grass make a rope (no use yet); mud is dug from heaps on the river banks (3 digs, refills in a day; no use yet). Models from Blender (`le_fiber.py`, `le_mud.py`). Checked in game: gathering, the Rope idea and crafting, three digs and then empty.
- **Fire burns (2026-11-28, #15):** standing within 0.9 m of a lit fire burns: 6 HP/s, message at most every 2 s.
- **Slopes (2026-11-28, #22):** walking uphill is slower (45% of the grade), downhill slightly slower (35%), never below 35% speed, changes smoothly. Checked in game on a dry slope of 26.6° (grade 0.5), no water: uphill 2.48 m/s (formula 2.46), downhill 2.64 m/s (formula 2.62); on a gentle 7.5° slope: uphill 3.05 m/s (formula 3.04), downhill 3.08 m/s (formula 3.07). An earlier steep walk near the river was slower than the formula (about 1.4 m/s instead of 2.5); the cause is not checked yet.
- **Swimming and underwater view (2026-11-28, #5, partly verified):** deep water (over 1.1 m at the feet) swims: Space rises, Ctrl sinks, the head floats about 10 cm above the water. Underwater: blue-green fog, tint, muffled sound. Checked in game: Space rises, Ctrl dives, the head floats at the surface, and the underwater tint turns on below the surface.
- **Settings (2026-11-28, #150, #149, #88):** "Invert vertical look" switch; "Sound effects" and "Ambience" sliders next to Volume; "World seed" box on the main menu (a number is used as is, other text becomes a fixed seed, empty means random). Checked in game: the text "hello" gave the same seed and the same ground heights in two runs; "other" gave a different world. The Ambience slider took the wind sound from 0.18 to 0; the Effects slider changed the value and was saved (its sound not heard yet). Invert: look moved up with mouse-up before, and down after the switch.
- **Skills and ideas (2026-11-29, #156–#161, partly verified):** eight skills grow by doing and change sprint, carry weight, swimming, throwing, crafting, gathering and noticing; no numbers on screen. Ideas come from cues (seeing, trying, combining, cold, hunger) with a per-recipe deadline. New: sticks falling from trees, pyrite, sparks, stick rubbing, scratch marks, hints in the world. Checked in game: delayed ideas, scratching a rock, sparks lighting a cold fire pit, hints appearing and the idea panel.

- **Ember carrier (2026-12-04, #96):** breaking a branch off a birch also gives 1–2 birch bark (Gathering: one more now and then) and sometimes a tinder fungus (25%). 2 bark + 1 fungus → ember carrier (idea after Campfire). E with it at a burning fire uses a fungus and takes a live ember; it stays alive in any bag slot (unlike the torch) for 8 game hours (up to +30% with Hands skill), says when it is getting weak (75%) and dies when swimming. E on a cold pit with a live ember anywhere in the bag lights it at once (the ember is used up). Held: faint glow and wisp of smoke, no fire damage, no wolf fear. The hand drill is unchanged (user). Lit state and burn time are saved like the torch. Model from Blender (`le_ember.py`). Verified in play by the user (2026-12-04).
- **Vision mushroom (2026-12-04):** fly agaric grows under trees (forest most, none on open steppe/tundra), seen and picked in summer/autumn like the flowers. Eating one: −5 health, 35% food poisoning (vomiting), and a 3-minute vision (1.5 game hours): colours swing, the world warps, colour fringes, the view breathes, a hum in the ears. At its height there is a 25% chance to faint (times the body's damage multiplier, −6 health, sleep on the ground). When it ends: 45% chance (+30% at full Creativity) of a new idea you could discover now. On Low quality post effects switch on only while the vision lasts. Not saved: a loaded game starts clear. Debug: `vision`. Model from Blender (`le_agaric.py`). Checked in play by me (effect, faint, idea, clean end).
- **Basket (2026-12-03, #23):** 3 rope → basket (idea after Rope). Any number of baskets: each in a bag slot adds 6 slots of its own, shown under its own label in the bag (which scrolls). Held by the handle; short reach, hits by its weight with what is in it; a basket and its contents count 25% lighter against carrying. Dropped (Q) it stands on the ground showing what is in it, weightless; E picks it up with everything back in its slots. Placed baskets and contents are saved. Model from Blender (`le_basket.py`). Stone pile: draw a shape to lay the stones in (or leave empty for a pile). Hold X to take apart a stone pile or a cold fire pit. Play-mode check left to the user.

- **Torch (2026-12-03, #21):** stick + 3 grass + rope (idea after Campfire and Rope). Lit at a burning campfire (E); a burning torch lights an unlit pit at once. Burns 90 game minutes in hand or on the ground, then leaves a charred stick (fuel). Goes out in deep water or when put away. Small light (shadows follow the shadow setting), a little heat, wolves keep back and flee when hit with it. Burn time and lit state are saved. Model from Blender (`le_torch.py`). Stone pile: draw a shape to lay the stones in (or leave empty for a pile). Hold X to take apart a stone pile or a cold fire pit. Play-mode check left to the user.
- 2026-12-03 World generator 2: six biomes (River, Steppe, Forest-steppe, Forest, Tundra, Mountains) chosen per ~640 m region by temperature, moisture and elevation, with neighbour rules; land shape and all content come from the biome. Shares (30 km, 3 seeds): Steppe 35%, Forest-steppe 17%, Forest 15%, Tundra 15%, Mountains 12%, River 6%. Old saves load (player and buildings moved onto the new ground). Debug: `biome visual [on|off]`, `health|warmth|hunger|thirst <n>|set <v>`.

- **Branch shelter (2026-12-04, #49):** new Leaves material: 1-2 with every branch broken off a tree (birch bare in winter; Gathering skill adds one now and then), 40% chance of 1-2 with berries (not in winter). Lean-to = 10 sticks + 15 leaves, tier 1, idea on a cold night with them in the bag, built with the ghost, can be taken apart. Under the roof: +5 °C (+2 more at top Hands skill), no wind chill, sleep without the "out in the open" penalty and a better chance of a sleep idea. A fur bed fits inside (build either first). Model: Blender/tools/le_shelter.py reusing the tree bark and foliage atlases, 3540/440/74 tris, 3.2 m wide, ridge 1.8 m, 2.4 m deep.
- **Sleep and fur bed (2026-12-04, #50, #55):** new Rest bar (moon icon, -4/h awake, x1.5 hard work, Sapiens x0.95, Neanderthal x1.1; Perception hears danger up to 60% further, Creativity up to 80% more sleep ideas; below 25 blurry eyes and slower stamina; at 0 you fall asleep where you stand). Fur bed = 2 hide + 8 grass (idea on a cold night with them in the bag, can be taken apart). Sleep depth comes from conditions, checked all night: bed (ground 50%), cold (down to 35%), hunger/thirst (70%), wet (60%), wounds (50%), out in the open with no fire/shelter (80%, lighter with high Perception), times a little luck (85-100%). Waking below 80 rest says what spoiled the night. E on the bed: you lie down and the world runs 40x faster as a time-lapse until sunrise (8 h by day, or until rested). Asleep: hunger/thirst half speed, healing 2.5x, cold still counts. Wakes: a hunting wolf or warning bear within 6 m (up to ~10 m with top Perception; far wolves across a river do not wake you; none while you sleep inside a burning fire's fear circle, only a bite), any damage, random in the night (3%/h), hunger/thirst/cold below 25 (60%/h), E/Space. On waking: chance of a new idea (12% per possible idea, at most one), and in a bed: autosave + it becomes the place you wake after dying.

- **Trail marks (2026-12-03, #98):** carve your own drawing into a tree (sharp stone in hand, E on a trunk opens a drawing screen; saved), and a stone pile from 5 stones (tier-1 idea, Blender model `le_cairn.py`, 3 LODs). Stone pile: draw a shape to lay the stones in (or leave empty for a pile). Hold X to take apart a stone pile or a cold fire pit. Play-mode check left to the user.
- **Bog biome and flowers (2026-12-04):** new Bog biome (flat wet lowland with pools, reeds, cattails, marsh marigold, stunted birch/pine, tall grass). Cattail: E digs roots (food). Flowers to pick: yarrow, mountain avens, marsh marigold (bloom summer/autumn). Models: `Blender/tools/le_bog.py` (cattail 1612/828/336 tris; flowers + blooms 300-3300 tris). World generator 4. Debug: `biome Bog tp`.
- **Woolly mammoth (2026-12-04):** new Blender model (le_creatures.py mammoth_parts, 32k tris, ~3.2 m at the hump, curved tusks, long hair skirt). Herds of 3-6 graze the steppe (biome chance: Steppe 1, Tundra 0.7, Forest-steppe 0.4, River 0.3, Lake 0.2, else 0; 2% per check, 5% in autumn, one herd at a time). Calm: watches and trumpets when you come within 22 m, walks off under 12 m, shoves (60 damage) under 4 m. Hurt: charges (3 strikes) while the herd runs; flees below 20% health; a fire turns it away. 1500 health = ~44 stone-spear hits: nearly impossible alone (waits for tribe/traps). Butcher (40 s): 30 meat, 4 hide, 8 bone, 2 ivory. Debug: `spawn mammoth`. Saved like other animals (kind "mammoth"); old saves load unchanged.
- **Wild fruit (2026-12-04):** 8 plants, each with its own Blender model (Blender/tools/le_fruit.py): wild apple, wild pear, wild cherry and rowan trees (3 LODs + billboard), blackthorn/sloe, raspberry, bramble shrubs and wild strawberry. 9 food items (raw rowan upsets the stomach, cooked on the fire it is safe). Fruit only in its seasons (new `Harvestable.seasons`), per-biome density, new scatter ids 7,000,000+ so old saves and worlds keep every old object and grow the new plants. 162 edit-mode tests passed (3 new). FPS Low 65 in the Editor next to all 8 plants. Fruit on plants is drawn 1.6x life size so it can be seen; apples are still small from the ground.

## Left (moved to phase 3)
- Grass and leaves swaying in the wind.

## Known bugs
- A thin seam in the ground texture can show where two terrain chunks meet.
- Grass and tree leaves do not sway in the wind yet.
- Animal paths may not go around tree trunks (not checked yet).
- Underwater muffled sound is not verified by ear.
- Not checked in game yet: sticks falling from trees, stick rubbing with the right mouse button, saving and loading ideas and scratches (unit tests only).
- Loose hints in the world are not saved; they appear again in new spots.
- Sleep (#50, #55) is checked by unit tests only; the time-lapse, waking up and the bed respawn need a play test.
- **Drowning (#153):** 30 seconds of breath underwater, shown by a circular HUD gauge; breath recovers above water, and running out causes damage over time plus a growing blue-green visual haze. Values are configurable in SurvivalSettings. Unity play-mode verification remains necessary.
- Rivers have no flow direction yet (#154).

## Placeholders
- All sounds are generated in code (no recorded audio yet).
- Ground textures are generated in code.
- Arms and animals move with code (no skeletal animation yet).
- Item icons are baked from the 3D models in the editor.
- The cooking idea is a knowledge card with no new action.
- Rope and mud have no use yet.
- Ivory on the ground uses the bone model, larger and ivory-tinted (no tusk model yet).
- Nettle has plain-colour materials (M_Nettle_Placeholder_*): no Blender textures baked yet (T_Nettle_*). Dry stems use M_Nettle_Dead.
- Scraps smell (#191) is not saved: after loading only the bone item is left.
- Worn paths only grow grass back when the land chunk is rebuilt.
- Seated hands do not reach to the fire yet (#187).
- Nettle gathering counts are not saved: a reload resets them (the growth stage itself is derived from the clock).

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

FPS was not measured again after the skills and ideas work (2026-11-29).
- **Hazelnuts (2026-12-01):** added a gatherable hazel shrub (3 per chunk, same setting count as berry bushes), a hazelnut food item and icon, seasonal fruiting, a no-nuts appearance while empty or out of season, and three mesh LODs. Old scatter IDs remain stable because hazelnuts are appended after existing chunk objects. Unity prototype build succeeded; 79 project edit-mode tests passed, and a pre-change save file opened successfully through `SaveStore.ReadFile`. The first Unity prefab assigned one material to multi-submesh FBXs, so Unity displayed only the branch submesh. Fixed material assignment for every submesh, enabled two-sided rendering to match the source model, and darkened the vertex-colour tint. Confirmed the leafy green shrub in Play Mode; FPS was not reprofiled after this addition.

- **Creativity (2026-12-02):** added as a separate K skill. Discovering a new recipe grants Creativity XP instead of Perception XP; Perception remains tied to noticing clues and still controls idea timing.

- 2026-12-04 Camp atmosphere: recorded fire crackle (#122) and far wolves at night (#121), breath vapor in the cold (#92), smoke and sparks drift with the wind (#188), stone seat by the fire (#187), worn paths (#190), bones and scraps after meals (#191). Fire flicker (#189) already existed.
- **Performance pass (2026-12-04):** profiled Low in Play Mode (`AgentScripts/Prof.cs`). The game is GPU-bound (Intel Graphics, ~11 ms GPU per frame, 38 SetPass calls, render settings already lean), so only invisible CPU work was cut: berry/plant `Harvestable.Update` ~4× cheaper per plant (cached shown state), nettle patches update their look once per game hour, and per-frame `LayerMask.GetMask` allocations were cached (dismantle, animal sight, crouch headroom, build ghost). No gameplay or visual change; 142 edit-mode tests pass.
- **Real night sky (#9) and fog sight (#129) (2026-12-04):** real Ice-Age stars (Yale catalogue + proper motion + precession), Milky Way, moon with real phase and rise/set; moonlight follows the moon. Animals see less in thick fog (`fog set <n>` / `fog reset`). 150 edit-mode tests pass; checked in Play Mode at full moon and new moon. FPS not reprofiled (3 extra draws at night only).
