# Last Ember – design spec (condensed from the user's full prompt)

All numbers are starting values and live in ScriptableObjects, never in code.

## Controls (Input System)
WASD move · Shift sprint (stamina) · Ctrl crouch/sneak (quieter) · Space jump · E interact/pick up ·
LMB hit/use · RMB aim/draw bow/ready spear throw · Tab inventory · C crafting · B build mode ·
1–6 / wheel switch held item · Esc menu.

## Vitals (0–100). HUD shows a bar only when it changes or is low.
| Vital | Drain per game hour | Restored by | Below 25 | At 0 |
| --- | --- | --- | --- | --- |
| Hunger | 4, x2 sprinting / hard work | food | stamina regen slow | health -3/h |
| Thirst | 6, x1.5 when hot | river or hot spring 3% sickness, lake 12%, bog 30% and twice as long (#195; less with fast healing and Perception), boiled water safe | slight blur | health -6/h |
| Warmth | by temperature | fire, shelter, clothes, sun | shivering, unsteady hands | health -5/h (hypothermia) |
| Health | damage, injuries, empty vitals | rest when vitals > 50, healing herbs | limp, vignette | death |
| Stamina | sprint, jump, hits, hunting | rest (fast), slow when hungry | can't sprint | — |
| Rest | 4 awake, x1.5 hard work | sleep (bed best, bare ground half) | blurry eyes, slow stamina | fall asleep where you stand |

## Temperature
Ambient = season base + zone + time of day + weather. e.g. winter -15°C, night -6, height -0.1 per metre above the water (highest peaks about -8), strong wind -5, snow -4.
Fire: up to +25°C within 4 m, falling off with distance. Shelter +5 and blocks wind. Cave +8.
Clothing insulation (#43, #110), worn from the bag with WEAR, one piece for the body and one for the head, lifts a cold temperature (never past comfort): none 0, hide tunic +6, fur coat +12, double fur coat +16, hide hat +4 (best set +20). Wet clothes insulate half. Sewn with a bone needle from hide, bear fur and sinew (tier 4).
Skinning (#53): a carcass is skinned first (hold E with a stone knife, 35% of the butcher time; a plain sharp stone works too, 1.6x as long), which gives the hide or fur; the second hold butchers the rest.
An active hide cover reduces the rate of warmth change to 0.6× in both directions (configurable); it does not change the effective air temperature.
Wetness rises in water / rain, dries near fire or in sun.

## Food
| Food | Hunger | Notes | Spoils after |
| --- | --- | --- | --- |
| Berries | +5 | summer & autumn only | 3 days |
| Roots | +8 | must dig | 10 days |
| Raw meat | +10 | 40% food poisoning | 1 day |
| Cooked meat | +30 | — | 3 days |
| Dried meat | +20 | needs drying rack | 20 days |
| Cooked fish | +20 | — | 2 days |
Food poisoning: vomiting, thirst drops fast, health -15 over 2 h. Spoiled food looks different and poisons.

## Tea
Cup (bark cup tier 2, dried mud cup tier 3, fired clay cup) + water (river 4°C, ice 0.5°C, hot spring 52°C) + up to 3 ingredients from the bag, in order. Brewed at a burning fire: hot stones go into a bark/mud cup, a clay cup goes on the fire; ingredients fall in, stir, raise. The same ingredient twice makes it stronger; each extra kind counts less (x1, x0.75, x0.6). Hot (>60°C) burns, 45–60 perfect, 30–45 warm, below that cold (half the warmth). Steeping 5 min to full strength; some turn bitter if left too long. Cools by air temperature and wind (bark fastest, clay slowest), RMB blows on it; freezes in frost, thaws by warmth. A dropped cup spills. Wet mud cup dries in a day (faster near fire), fired 60 min in a fire becomes a clay cup (may crack; Hands skill lowers it); a wet one in fire bursts.
| Ingredient | Effect | Bitter after |
| --- | --- | --- |
| Yarrow | treats wounds, cures infection, health +4 | 10 min |
| Plantain | health +6 | — |
| Nettle (raw, cooked, dried) | hunger +4, health +3 | — |
| Mountain avens | calms the stomach 6 h | — |
| Heather | rest +8, health +2 | — |
| Juniper berries | warmth +6, calms the stomach 3 h | 12 min |
| Marsh marigold | keeps its poison | — |
| Birch bark | health +2, warmth +4 | 15 min |
| Willow bark | eases pain: health +8, rest +4 | 8 min |
| Cattail root | hunger +5 | — |
| Wild root | hunger +5 | — |
| Berries, blackberries, raspberries, wild strawberries, wild cherries | thirst +8, stamina +15 | — |
| Rowan berries (raw, cooked), sloes | thirst +8, stamina +15 | 12 min |
| Wild apple, wild pear | thirst +8, hunger +3 | — |
| Edible mushrooms (all) | broth: hunger = half its food value | — |
| Poisonous / vision mushrooms (all) | keep their poison or visions | — |
Blends: yarrow + plantain = wound tea (health +10, treats wounds, cures infection). Any nettle + berries/blackberries/raspberries/wild strawberries = evening tea (rest +15, warmth +6). Plain hot water: thirst +30, warmth +18.

## Injuries
| Injury | Cause | Effect | Treatment |
| --- | --- | --- | --- |
| Bleeding | predator hits | health -2/min | bandage (hide or leaves) |
| Broken leg | fall > 4 m | no sprint, slow walk | splint (sticks), then 3 game days |
| Infection | wound untreated 1 day | unstable warmth | healing herb |
| Hypothermia | warmth 0 | blur, slow movement | fire + dry clothes |

## Time, seasons, weather
Game day = 48 real minutes (30 day + 18 night), configurable. Season = 6 game days: spring, summer, autumn, winter.
Start at end of summer. Nights are truly dark: without fire/torch only moon silhouettes; moonless = almost nothing.
Weather: clear, cloudy, rain, fog, strong wind, snow, blizzard (winter). Rain puts out a fire without a roof. Fog shortens sight for player and animals.

## Materials & progression
World: sticks, branches, leaves, plant fibre (rope), logs (axe), stone, flint (river & mountains, and now and then with a stone taken from stony ground), berries, roots. Flint nodules become flint blades (lasting sharp stones).
Animals: hide, fur, sinew, bone, ivory (mammoth), fat.
| Tier | Unlocks | Recipes |
| --- | --- | --- |
| 1 Bare hands | gather, drink, eat berries | — |
| 2 First tools | sharp stone, digging stick, wooden spear, fibre rope | sharp stone = 2 flint · wooden spear = long stick + sharp stone |
| 3 Fire & shelter | fire drill, campfire, torch, branch shelter | fire drill = 2 sticks + rope · campfire = 5 sticks + dry leaves + 4 stones · shelter = 10 branches + 15 leaves |
| 4 Polished stone | stone axe, knife, stone-tipped spear, hide & fur clothes, bandage, splint | axe = flint + stick + sinew · knife = sharp stone + stick + string · fur clothes = 3 fur + sinew + bone (needle) |
| 5 Big hunt & tribe | bow & arrows, traps, hide tent, drying rack, storage, village | bow = 2 sticks + 2 sinew + string (cutting tool) · 4 arrows = 2 sticks + sinew + sharp stone or flint blade + 2 feathers (3 from every bird) · tent = 4 hides + 6 poles |
Tools wear and break; stone outlasts wood. Recipes are learned: holding the right materials makes the idea "come to mind" and it is added. No full list up front.

## Building
Ghost preview, green = OK, red = blocked, rotate with wheel. Campfire, branch shelter, hide tent (#72: 4 hides + 6 sticks, +7 °C, taken apart to move), drying rack, storage pile, fur bed (sleep & save).

## Animals (state machine: rest, graze/wander, suspicious, flee, chase, attack, eat)
Senses: sight cone (shorter at night/fog), hearing (sprint loud, sneak quiet), smell (wind direction; upwind approach = unsmelled).
| Animal | Habitat | Behaviour | Strong sense | Drops |
| --- | --- | --- | --- | --- |
| Hare | grass, forest edge | flees at once, fast | hearing | small meat, small fur |
| Deer | forest, steppe, herds 3–6 | herd flees together, one watches | smell, hearing | meat, hide, sinew, bone |
| Wolf | forest, packs 3–5 | hunts at night, circles, fears fire & torches | smell | fur |
| Cave bear | caves, forest | territorial, hibernates in winter | smell | lots of meat, thick fur, free cave |
| Mammoth | steppe herds | calm, attacks when hurt; needs tribe or trap | hearing | huge meat, ivory, fur |
| Sabre-tooth cat (Smilodon, #65) | anywhere, one at a time, a bit more at night | stalks you: creeps closer, freezes when you look at it, pounces from ~7 m with one heavy strike (40), backs off; hunts reindeer and hares; fears fire; pit trap catches it | sight | meat, pelt, 2 sabre fangs, sinew, fat, bone |
NavMesh movement. Fixed population per zone; respawn only far away and out of sight. Predators hunt other animals.

## Hunting & combat
Melee spear/axe; thrown spear (hold RMB, press LMB); bow (#68: hold LMB to draw ~1 s, let go to shoot, RMB lets down; 48 m/s and 40 damage at full draw, a short draw is weaker, arrows arc). Rain slackens the string (up to -30% speed), cold and tired arms shake, throwing skill steadies, strength and a strong body draw faster. A missed arrow can be picked up (5% break in earth, 35% on stone); one that hits stays in the animal (15% break) and comes back when it is butchered. Head/heart hits are more lethal.
Wounded animals flee and leave a blood trail. Skinning: hold E with a knife, takes a few seconds (or with a sharp stone, slower).

## Tribe (phase 5)
Meet hurt or hungry people; help (safe food / a healing herb) → they join. Roles: gather wood, guard fire, cook. Group mammoth hunt is the peak event.
Built in stages (issues in brackets):
1. **People** (#70, #81), first part built 2026-12-25: a stranger in need calls out now and then; each has a name, a face, a kind of person, a talent, and is brave or careful. Food given in the swap window is feeding them (they eat it there while hungry). With E: live here (they come with you when you whistle). Now and then a stray wolf pup turns up by the camp; someone with no wolf feeds it on 2-3 days and it is theirs. They get hungry and cold, eat from a basket nearby, sleep by the fire, fight or run from predators, die for good, and leave after long hunger or cold. Tuning: `TribeSettings`. At home they make and set down up to three baskets (once the recipe is known); with a full bag they put things by at camp first, then go back for the rest. Someone hungry, or with a hungry one in their camp and no food to spare, goes for food: a basket first, then plants, the hunt or the river. One with no weapon takes a spear from a basket or gathers for one and makes it; the armed keep a spare spear in the baskets. A passing tribe can be asked to join yours: the one you ask talks with each of theirs, then they all answer (usually yes, always if you fed that one), up to the camp's limit of people.
2. **Roles** (#71, #131, #132), built 2026-12-25: jobs Any, Wood, Cook, Hunt, Gather, Fish, Make, Rest; people use the same recipes, tools, traps and butchering as the player, hunt alone or together, and trade in a window. Still to do: wood, fire, cooking; the work goes on by elapsed hours while you are away.
3. **Village** (#75, #72, #74, #73): hide tent, shared store, dried meat.
4. **Events** (#76, #146, #147, #142): mammoth hunt together, hungry wolf pack, passing tribe and trade, abandoned camp.
5. **Swaps** (2026-12-25): person ↔ player, player ↔ player and person ↔ person, also a tame wolf; every agreed swap is shown from the side. **A shared wolf**: tame to everyone who fed it on enough days, led by who fed it most.
5. **Bigger village** (#136, #194, #84, #135): mammoth-bone hut, winter store, hide working, jewellery.
   - Jewellery (#84): shell and tooth necklaces; a gift that raises a tribe person's trust and shows on their neck.
Built 2026-12-26: gestures (whistle answer, warning and pointing, wave), trust (Newcomer, Friend, Kin: food, care, shared hunts, swaps; close ones hold out longer, stand by you, leave you food), a passing tribe with a fire and goods for a day. A given job ends after a day; a whistle calls your people. They remember home and go back after a day with you or when left far behind, and gather for and build the camp (fire, lean-to) themselves. Everyone looks after the fire, fetching wood for it, and they keep busy between short rests. At your side they bring you a herb when wounded, food when hungry and the materials they gather, and meet predators that come close. They notice what you pick up and look for more of it for you. At home they build a tribe store and keep it stocked with food, fuel and materials. Living together: each shows what they are busy with; one of a camp of two or more keeps watch each night (a new one every night, sees danger further); they bring each other a herb or food; over the evening meal they teach each other a recipe or a food; the careful sit out heavy rain under a lean-to, the brave work on; they keep a few spare of each useful thing off the land in the store; when food or fuel is nearly gone they drop everything else; by day they are never idle. For now there are no fixed jobs to give: they decide themselves and share the work out. You can ask one of them to bring a thing (food, sticks, stone, flint, hide...): they drop the rest, take it from the store, the land or the hunt, and hand it to you.
No quests: people only say what is missing (#135). At most 8 people.

## Death & save (default)
Save when sleeping in a bed/shelter + autosave every 10 real minutes. On death: respawn at last sleep spot; inventory stays at the death spot.

## UI
No map, no compass. HUD: small crosshair dot, vitals only when needed, item name when looking up close.
Inventory: slots + max weight; heavy = slower. Screens: crafting (category tabs, name search, "can make now" filter, compact rows that open on click; craftable first, then tier, then name), main menu, settings (graphics, audio, controls, mouse sensitivity), pause.
English first, through Unity Localization; Hebrew later (RTL in TMP).

## Audio
Ambience: wind, river, birds by day, wolves at night. Footsteps by surface (snow, grass, stone, water).
Fire crackle, hits, heavy breathing at low stamina, teeth chattering when cold. Rare quiet music for key moments.
Free licensed sources only (CC0 etc.), all in CREDITS.md.

## Long-term (phase 6)
Small/medium/large goals always. Cave paintings instead of achievements (some hinted), on the wall of the one cave you mark as yours (#77: mammoth, winter, tamed wolf, bear, sabre-tooth, first person joined). Wolf taming (orphan pup).
Legendary animals (white mammoth, scarred old cave bear, black sabre-tooth) with signs. Seasonal migrations
(mammoths on steppe only in autumn; fish run in spring). Year 2 harder. Village grows: named people with traits who
make requests generated from village state; new buildings unlock. Bone/antler tools, needles, fishing; jewellery;
ochre & charcoal paints, figurines. Points of interest: deep caves, mammoth skeleton, abandoned camp, hot spring.
World events: summer forest fire, spring flood, 3-day blizzard, hungry wolf pack near the village, passing tribe (trade).
Expeditions to new valleys (#87): a rare far valley in a ring of mountains, one freezing pass with blizzards; woolly rhinoceros (charges up close), obsidian (brittle, very sharp knife and spear); seen from high ground by its steam and birds. Random seed. Difficulty (chosen per world, #148): easy, normal, hard, true survival (one death, the world is deleted).

## Rare prizes
Real-world sky and long play, never crafted (details: DECISIONS 2026-12-17). New Year midnight: a star falls, crater + Star stone (fire ×1.15 heat, ×0.85 fuel). Double full moon (real + game): the moon grows 3× inside a huge ice halo, a wolf brings the Moon amulet (Neck slot, wolves wait 2.5× longer at night). Real lunar eclipse: red moon, red handprint on a rock (two hands + black moon if the game moon is full too). 100 unbroken fire days: a polished hearth stone (up to 5, golden flame). Items show their rarity in the inventory (Common / Rare / Very rare / Legendary).

## World
~2×2 km. River valley centre, forest one side, open steppe other side, mountain ridge with caves at the edge.
Borders: unclimbable mountains, deep freezing water; no invisible walls.
Zones: river valley (water, fish, flint, berries; predators drink at dawn/dusk; spring floods), dense forest (wood,
herbs, deer, wolves, bears; darker), steppe (mammoths, deer, sabre-tooth at edge; no wind shelter),
mountains & caves (good stone, caves to live in, coldest, cave bears).
Details: tracks in snow & mud, old mammoth skeleton, old cave paintings, river freezes in winter (walkable, ice can break).

## Graphics quality
| Setting | Low | Medium | High | Ultra |
| --- | --- | --- | --- | --- |
| Render scale | 0.7 | 0.85 | 1.0 | 1.0 |
| Shadows | near only, low res | 2 cascades | 4 cascades | 4 cascades, high res |
| View distance | 300 m | 600 m | 1000 m | 1500 m |
| Grass density | 25% | 50% | 80% | 100% |
| Fog | regular | regular | volumetric | volumetric |
| SSAO | off | low | medium | high |
| Textures | half | full | full | full |
| AA | FXAA | SMAA | MSAA 2x | MSAA 4x / TAA |
Every option is also manually adjustable.

## Phase 2 – prototype ("is it fun?")
300×300 m valley with river, trees, rocks (simple shapes). FP movement (walk, sprint, sneak, jump, stamina).
Pick up sticks, stones, berries; basic inventory; drink from river. Hunger, thirst, warmth, health per tables.
Fast day/night for testing. Recipes: sharp stone, wooden spear, campfire (warms + lights). Hare that flees; wolf that fears fire.
Simple menu: start, quit, 3 graphics presets.
Done when: 15 minutes playable, survive one night by a fire, die from no water / food / warmth.
