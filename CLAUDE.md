# Last Ember – project instructions

First-person realistic survival game. The player is a prehistoric human at the end of the Ice Age (~15,000 years ago).
The fire is the heart of the game ("Last Ember"). Models are made in Blender or SolidCraft (whichever fits), the game in Unity 6 (URP).
Original design doc: https://claude.ai/artifact/VWssXkKiaHs7ezjtSttUjm (the full prompt the user gave wins on conflicts).

## Working with the user
- The user does not use Blender, SolidCraft or Unity at all. Do all the work there yourself (Unity CLI / Pipeline, Blender MCP, SolidCraft MCP).
  Ask the user to click only when nothing else works (e.g. account sign-in), step by step.
- Talk to the user in simple Hebrew. Ask only questions only they can answer, one at a time, with a recommendation.
  Log every other decision in `DECISIONS.md`.
- Ask before installing anything new.
- At the end of each phase: stop, report (what was built, how to try it, screenshots, what's next), wait for "תמשיך".
- Keep `PROGRESS.md` (done / left / known bugs / placeholder list / FPS per quality level) up to date.
- Small ideas: just add them, log in `IDEAS.md` under "נוסף". Big ideas: log under "הצעות", show up to 3 at phase end.

## Locked decisions (do not change without asking)
| Topic | Decision |
| --- | --- |
| Era | End of the Ice Age, ~15,000 years ago |
| View | First person, hands and held tool visible |
| Graphics | Realistic: real textures, natural light, fog, atmosphere |
| Quality | Low / Medium / High / Ultra + manual control of each option |
| World | Realistic, no easy/hard zones; danger by time, season, behaviour. Infinite, generated from a seed as you walk (new world each new game) |
| Story | None. Pure sandbox freedom: no quests, no missions, no story (user, 2026-11-27). Only the freedom idea, nothing else from Minecraft (no blocks) |
| Rules | Realistic: meat spoils, injuries take time, no map markers, no floating markers (except a health bar over animals in sight, only once they are hurt, user 2026-12-12 and 2026-12-17) |
| Progress | 5 tiers unlocked by building and gathering. No skill tree |
| Engine | Unity 6 (LTS) + URP |
| Models | Blender or SolidCraft, whichever fits the model; FBX export to Unity (user, 2026-12-12) |

Realism: no magic, no metal, no animals that did not exist then. No idea may hurt Low-quality performance.

## Model rules (Blender / SolidCraft)
- Pick the tool per model: SolidCraft for precise, hard-surface parts with exact dimensions; Blender for organic shapes, textures, UVs, LODs, rigs and animation. A SolidCraft part goes through Blender for materials and FBX export.
- 1 unit = 1 m. Human is 1.70 m.
- FBX: Apply Transforms, Forward = -Z, Up = Y, scale 1 in Unity.
- Names: `SM_` static mesh, `SK_` skinned, `T_` texture, `M_` material, `_LOD0/_LOD1/_LOD2`. e.g. `SM_Rock_Large_A_LOD0`.
- 3 LODs for anything repeated (trees, rocks, bushes); billboard for far trees.
- Triangle budget (LOD0): FP hands 15–25k, full body 20–30k, big animal 20–35k, small animal 3–6k, tree 8–15k, rock 1–5k, held tool 2–6k.
- Textures: 2K hands/tools/big animals, 1K most things, 512 small details. Low quality halves them.
- Colliders: primitives (box/capsule), never the full mesh.
- After each model: screenshot in Blender and check it before it goes to Unity.
- Humans: Humanoid rig, Mixamo where possible; FP hand anims built in Blender. Animals: rig + anims in Blender
  (idle, walk, run, eat, attack for predators, death).

## Code rules
- Layout: `Assets/_Game/{Art,Audio,Data,Prefabs,Scenes,Scripts/{Core,Player,Survival,Crafting,Building,World,AI,UI},Settings}`.
- Data separate from code: every item, recipe, animal and tuning value is a ScriptableObject
  (`ItemDefinition`, `RecipeDefinition`, `AnimalDefinition`, `SurvivalSettings`, ...). No magic numbers in code.
- Systems don't reference each other directly; they talk through events (`GameEvents`: `OnTimeOfDayChanged`, `OnPlayerDamaged`, ...).
- Save: versioned JSON (position, vitals, inventory, built structures, time & season, nearby animals).
- Performance: pooling for arrows/VFX/animals, GPU instancing for vegetation, far animals sleep (no AI).
- Clean C#, clear English names, Unity Test Framework tests for vitals, inventory, recipes, save.
- New Input System only (gamepad later). UI text through Unity Localization (English first, Hebrew later, RTL in TMP).
- Online co-op (host + friends, see DECISIONS 2026-12-05). The host is the authority: guests send requests, the host decides and replicates. Single player must keep working offline.
- Each MonoBehaviour in its own file named after the class.
- Gameplay numbers (rates, chances, distances, durations) are not the same for everyone: each new number should, where it makes sense, change with the kind of person you are (`HumanTypes` in `HumanType.cs`) and with the skills on the K screen (`SkillModel`). Decide for every new number which body trait or skill moves it.
- On-screen text must match the game: when a change adds or alters a cause, source, animal, item or key, update every message that mentions it in `Loc.cs` (never name one species, item or place in a message shared by several).
- Every vital/need gets a debug command like the others (`health|warmth|hunger|thirst|rest set|add <n>`).
- Every new in-game debug command (or new argument, e.g. a `find` target) also goes into the console autocomplete list in `UIRoot.cs`.
- Tea ingredients (#28): keep the list of what can go into tea always up to date. Every item that could realistically go into a tea (herb, flower, berry, fruit, mushroom, root, bark, needles...) is in the tea ingredient list (`TeaSettings` asset) with its effect, and in the "Tea" table in `docs/DESIGN.md`. When you add, change or remove such an item, update both, plus its `Loc.cs` text and its look in the brewing animation (colour, how it falls into the cup).

## Saves (rule for every update)
- Saves are forever: every update must keep loading old save files. Never remove or rename a saved field without a migration; new fields get defaults.
- Old worlds also receive the new updates (new items, recipes, fixes and tuning apply to loaded saves, not only new games).
- Test: load a save from before the change.

## Git
- MIT license, 2026, GIAMAT13. Third-party assets keep their license, listed in `CREDITS.md`. Nothing that can't be redistributed.
- Never leave work uncommitted: at the end of every task, `git status` must be clean. Anything left is committed and pushed, or added to `.gitignore` (user, 2026-12-15).
- Small commits after every working piece. Never commit with compile errors.
- Messages: English, `feat:`, `fix:`, `art:`, `audio:`, `docs:`, `perf:`, `refactor:`.
- `main` always works. Each phase on its own branch (`phase-2-prototype`, ...), merged when done and tested.
- Every release: set `bundleVersion` to the tag number before building, and name the asset `LastEmber-<tag>-windows.zip` (auto update needs both). Also upload `LastEmber-<tag>-windows.files.txt`, made from the final zip with `python Tools/release_list.py <zip>`: with it installed games download only the files that changed.
- Players get an installer, not the zip (user, 2026-12-25): `python Tools/installer/build.py <tag>` makes `LastEmber-<tag>-windows-setup.exe` from `Builds/Release/<tag>/win`. Upload it before publishing, with the zips and the apk. The windows zip and `files.txt` MUST stay on every release: they are the update package of every installed game. The site, the notes and itch.io point people only to the installer. `itch.yml` makes `LastEmber-<tag>-mac.dmg` from the mac zip and adds it to the release a few minutes after publishing. When the game's build folder gets a new top-level file or folder, add it to `[UninstallDelete]` in `Tools/installer/LastEmber.iss`.
- Release notes are written like v0.3.0's (`gh release view v0.3.0`): intro line "Everything added since `<last tag>`.", a download line (**Windows:** the setup exe, install or portable; **Mac:** the dmg; **Android:** the apk), then topic sections ("(new)" for big features) in plain words, with issue numbers like (#78). Never one line per commit: merge commits that did the same thing, and leave out a fix to something added in the same release. End with a Fixes section and `**All commits:** <compare link>`. Do not list commit hashes. Check the itch.io run passed after publishing, after the zip is uploaded (a run started before the asset exists fails). Make the zip with Python `zipfile` (PowerShell `Compress-Archive` makes a zip itch.io rejects).
- Every release also goes to itch.io: `.github/workflows/itch.yml` does it when a GitHub release is published (secret `BUTLER_API_KEY`); check the run passed. Channels: `windows` and `osx` = the game folder, for the itch app; `installer` and `dmg` = the installers, for people on the website; `android` = the apk. Never put win/mac/osx/linux in the installer channels' names and never tick a platform for them on the itch page: the app would then ask players which file to install. Ask before publishing or saving a public itch page (user, 2026-12-12). Public page: https://giamat13.itch.io/last-ember ; its images are in `docs/press/`.
- Website: https://lastember.giamat13.com/ (`site/index.html`, images in `site/img/` = JPGs of the `AgentScripts/SiteShots.cs` captures), hosted on Cloudflare (`wrangler.jsonc`, deploy = `npx wrangler deploy`, auto on push to `main` once Builds is connected). The old github.io address only redirects (`redirect/`, `.github/workflows/pages.yml`). Every update (every release) also updates `site/index.html`: new features, version, downloads, images (user, 2026-12-15).
- Website screenshots and FAQ are part of every release (user, 2026-12-24): retake or add pictures of what is new, and go over every question in the FAQ of `site/index.html` (add, fix, remove). Pick the season, weather, hour, moon, place and angle that make each picture's subject look best (sunset, night light, snow, mist; not flat noon), Ultra with advanced shaders (`AgentScripts/SiteShots.cs`). Choose by what people like to see (atmosphere, big animals, danger, the fire, friends, collections of many items). The pictures are prominent on the page; their number, order, size and way of showing are free.
- Every release attaches screenshots of what is new as release assets `news-1.jpg`, `news-2.jpg`, … (1920×1080, taken with the same care as the website pictures), each with a short caption as its asset label (`gh release upload <tag> "news-1.jpg#Caption"`). They show only what is new in that release, never general pretty shots: anything else confuses the player. Nothing new to see = no pictures (user, 2026-12-24). Something that is better in motion also gets a short silent video: `news-2.mp4` (H.264, 1280×720, 4-10 s, under 10 MB) next to `news-2.jpg`, which stays required (older games and phones show it). In the notes, under each new thing that needs explaining, a line `- Try it: <how to get to it>`: the game shows it as a "Try it now" button. After an update the game shows a "What's new" screen with these pictures and the release notes read from GitHub, so write the notes for players (user, 2026-12-24). Every news picture also appears in the release notes under its topic, as `![caption](https://github.com/GIAMAT13/last-ember/releases/download/<tag>/news-N.jpg)` (the game skips these lines) (user, 2026-12-26).
- Version format `0.<big>.<regular>.<fix>` (user, 2026-12-15): big = the phase (v0.2 prototype, v0.3 first version, v0.4 expansion, ...); regular = a normal update inside a phase; fix = a small fix or one-feature patch (v0.3.1.1). A phase ends with `v0.<phase>.0.0`. Old 3-part tags (v0.3.1) count as fix 0. Mac builds ship as `LastEmber-<tag>-mac.zip` next to the windows zip (itch channel `osx`).
- GitHub (`GIAMAT13/last-ember`): ask the user once whether to push and public/private. If yes, push at the end of each work day.

## Phases
1. Setup  2. Prototype ("is it fun?")  3. First version ("looks like a game")  4. Expansion (seasons, mountains/caves, bear, mammoth, sabre-tooth, bow, traps)
5. Tribe & village  6. Long-term content (cave paintings, wolf taming, legendary animals, migrations, events, journeys, seeds, difficulty)
7. Polish & Windows build.
After each phase: polish day, full playthrough with checklist, before/after screenshots, Profiler FPS in PROGRESS.md, merge, tag, report.

## Performance targets
- User's PC (Intel Core Ultra 5, 16 GB, integrated GPU): ≥30 FPS Low @1080p.
- RTX 2060: Medium @60. RTX 5060: High @60.

## Tooling notes
- Unity editor: `C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe`. Driven with the Unity CLI (`unity`).
- Every command that can wait or hang (Unity CLI, builds, tests, editor start, game runs) runs with a timeout
  (`timeout <s> ...` and the tool's timeout). Never wait without a limit; on timeout, check state and retry or report.
- Blender 5.3: `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe` (Blender MCP).
- Full design spec (vitals tables, food, injuries, animals, etc.) lives in `docs/DESIGN.md`.
