# Credits

Our own code and models are MIT, GIAMAT13. The supplied hazelnut archives contain no license notice, so their redistribution rights have not been verified.

## Engine & packages
- Unity 6 and Unity packages (URP, Input System, AI Navigation, Cinemachine, TextMeshPro, Localization, Timeline) – Unity Companion License.

- TextMesh Pro essentials: LiberationSans font (SIL OFL 1.1), EmojiOne sample sprites (CC BY 4.0, see `Assets/TextMesh Pro/Sprites/EmojiOne Attribution.txt`).

## Textures & HDRIs
Photo scans from Poly Haven (https://polyhaven.com), all CC0 1.0, processed by the scripts in `Tools/` and `Blender/tools/`:
- Ground, `Art/Textures/Ground/`: [forrest_ground_01](https://polyhaven.com/a/forrest_ground_01), [brown_mud_dry](https://polyhaven.com/a/brown_mud_dry), [aerial_rocks_02](https://polyhaven.com/a/aerial_rocks_02), [ganges_river_pebbles](https://polyhaven.com/a/ganges_river_pebbles), [snow_02](https://polyhaven.com/a/snow_02), [forest_leaves_02](https://polyhaven.com/a/forest_leaves_02), [forest_leaves_04](https://polyhaven.com/a/forest_leaves_04), [brown_mud_02](https://polyhaven.com/a/brown_mud_02), [aerial_grass_rock](https://polyhaven.com/a/aerial_grass_rock).
- Bark and trees, `Art/Textures/Trees/`, `Art/Models/Trees/`: [fir_tree_01](https://polyhaven.com/a/fir_tree_01), [pine_tree_01](https://polyhaven.com/a/pine_tree_01), [pine_bark](https://polyhaven.com/a/pine_bark), [sakura_bark](https://polyhaven.com/a/sakura_bark), [bark_willow](https://polyhaven.com/a/bark_willow).
- Grass and wild plants, `Art/Textures/Plants/`, `Art/Models/Plants/`: [grass_medium_01](https://polyhaven.com/a/grass_medium_01), [grass_medium_02](https://polyhaven.com/a/grass_medium_02), [shrub_04](https://polyhaven.com/a/shrub_04), [fern_02](https://polyhaven.com/a/fern_02), [weed_plant_02](https://polyhaven.com/a/weed_plant_02), [dandelion_01](https://polyhaven.com/a/dandelion_01), [celandine_01](https://polyhaven.com/a/celandine_01), [nettle_plant](https://polyhaven.com/a/nettle_plant).
- Rocks, `Art/Textures/Rocks/`, `Art/Models/Rocks/`: [rock_moss_set_02](https://polyhaven.com/a/rock_moss_set_02).
- Items, tools, hands and structures, `Art/Textures/Models/`: [brown_leather](https://polyhaven.com/a/brown_leather), [rough_wood](https://polyhaven.com/a/rough_wood), [sakura_bark](https://polyhaven.com/a/sakura_bark), [pine_bark](https://polyhaven.com/a/pine_bark), [seaside_rock](https://polyhaven.com/a/seaside_rock), [worn_rock_natural_01](https://polyhaven.com/a/worn_rock_natural_01), [burned_ground_01](https://polyhaven.com/a/burned_ground_01), [leather_white](https://polyhaven.com/a/leather_white), [brown_mud_03](https://polyhaven.com/a/brown_mud_03), [mud_cracked_dry_03](https://polyhaven.com/a/mud_cracked_dry_03).

From ambientCG (https://ambientcg.com), CC0 1.0:
- [LeafSet014](https://ambientcg.com/view?id=LeafSet014) – birch leaves, `Art/Textures/Trees/`; also the leaves of the fruit plants, `Art/Textures/Plants/`.
- [LeafSet009](https://ambientcg.com/view?id=LeafSet009) – hazel leaves, `Art/Textures/Plants/`.
- Items, tools and structures, `Art/Textures/Models/`: [Wood062](https://ambientcg.com/view?id=Wood062), [TreeEnd004](https://ambientcg.com/view?id=TreeEnd004), [Bark012](https://ambientcg.com/view?id=Bark012), [Rock050](https://ambientcg.com/view?id=Rock050), [Rock023](https://ambientcg.com/view?id=Rock023), [Moss001](https://ambientcg.com/view?id=Moss001), [Ivory001B](https://ambientcg.com/view?id=Ivory001B), [ThatchedRoof002A](https://ambientcg.com/view?id=ThatchedRoof002A).

Other:

- `T_Moon_Albedo.jpg` – moon map from Solar System Scope (https://www.solarsystemscope.com/textures/), based on NASA LRO data, CC BY 4.0.

## Data
- `Data/Sky/Stars_BSC5.txt` – Yale Bright Star Catalogue, 5th revised ed. (Hoffleit & Warren 1991, Yale University Observatory / NASA ADC), via http://tdc-www.harvard.edu/catalogs/bsc5.html. Converted by `Tools/make_stars.py` (positions moved 15,000 years back by each star's proper motion).

## Audio
Most sounds are generated in code (procedural). Recordings, in `Assets/_Game/Audio/Resources/Audio/`:
- `fire/A_Fire_Loop_PagDev.wav` - "Fireplace Sound Loop" by PagDev, CC0, https://opengameart.org/content/fireplace-sound-loop
- `wind/A_Wind_Loop_StormArwen.ogg` - cut (Tools/make_wind_loop.py) from "Storm Arwen 2022" by Tsorthan Grove, CC0, https://opengameart.org/content/storm-arwen-2022
- `birds/A_Birds_Day_Loop_isaiah658.ogg` - "Ambient Bird Sounds" by isaiah658, CC0, https://opengameart.org/content/ambient-bird-sounds
- `howl/A_Wolf_Howls_USFWS.ogg` - "Wolf howls", U.S. Fish and Wildlife Service, public domain (US government work), https://commons.wikimedia.org/wiki/File:Wolf_howls.ogg

## Models & animations
- Rocks, trees (Norway spruce, Scots pine, downy birch), grass and wild plants: built by our Blender scripts in `Blender/tools/` (scripts MIT, GIAMAT13) from the CC0 scans listed under Textures & HDRIs.
- Bilberry bush, deadwood pile and hand items (stick, river stone, flint flake, flint-tipped spear, bilberries, wolf hide, raw and cooked meat): own work, same Blender scripts (MIT, GIAMAT13). The hide's fur texture is painted procedurally in the script; no third-party images.
- Campfire (stone ring, charred pine branches, ash bed, glowing embers): own work in Blender (MIT, GIAMAT13). Flame flipbook texture generated in code (own work).
- Fire and smoke pictures (`Art/Textures/Fire/T_Flames_Sheet.png`, `T_Smoke_Sheet.png`): own work, made by `Tools/make_fire_textures.py` from a gas simulation.
- First-person arms (hand, hide sleeve, wolf-fur cuff), and the animals (reindeer, wolf, hare, bear, sabre-tooth cat, mammoth): own work in Blender
  (`Blender/tools/le_arms.py`, `le_beasts.py`; MIT, GIAMAT13). Fur and skin textures painted procedurally and baked.
- Terrain grass (3D grass patch mesh + blade colour strip, and a fallback flat tuft image): own work in Blender
  (`Blender/tools/le_grass.py`; MIT, GIAMAT13).
- Hazel bush (`Art/Models/Plants/Fruit/SM_Shrub_Hazel.fbx`): own model, built by `Blender/tools/le_wild.py` (MIT, GIAMAT13).
- Hazelnut shell model (and the old, no longer used shrub models): converted from the user-supplied `hazelnut_plant_two_variants.zip` and `Hazelnut_Realistic_Unity_Package.zip`. The archives contained no license file; redistribution rights have not been verified.

## Characters
- Human bodies, skins, eyes, eyebrows and hair (`Assets/_Game/Art/Characters`): MakeHuman system assets via MPFB (Blender), CC0 1.0. Fur clothes, shape sliders and animations made for Last Ember.
