# Replay files (BETA)

Recorded only when "Replay recording (BETA)" is on in Settings (off by default). Nothing in the game reads them yet; they are kept for a future video editor.

- Where: `<persistentDataPath>/Replays/<local date_time>.jsonl.gz` (Windows: `%USERPROFILE%\AppData\LocalLow\Giamat13\Last Ember\Replays`).
- Format: gzip, one JSON object per line, told apart by `type`. A file cut short by a crash is readable up to the cut.
- `t` is seconds since the recording started (it stands still while the game is paused). Positions and `rot`/`look` (Euler degrees) are Unity world values.

| type | when | holds |
| --- | --- | --- |
| `header` | first line | `format`, `version`, `game`, `world`, `seed`, `startedUtc`, `frameSeconds` |
| `key` | 30 s | `data`: the whole world as a normal save (`SaveStore.Parse` reads it) |
| `self` | on change | `data`: the player part of a save: inventory, chosen slot, vitals, what is worn, recipes, skills |
| `player` | with each key | a friend online: `id`, `name`, `look` |
| `frame` | 0.1 s | `hours` (game clock), `me` (body, camera, held item, open screen), `sky` (weather), `animals` (within 200 m), `players`, `thrown`, `birds`, `fish` |
| `event` | as it happens | `name` and `data`, see below |

Events: `swing` (`flag` = thrust, `value` = seconds, `n` = friend id, 0 = the player), `call`, `heard`, `gained`, `crafted`, `fire`, `ate`, `drank`, `damaged`, `died`, `respawned`, `dealt`, `killed`, `message` (text shown on screen), `noise`, `cue`, `track`, `blood`, `built`, `structure`, `removed`, `dropped`, `taken`, `bag`, `world` (the generated world changed).

Ids of animals, friends, birds, fish and thrown things are only good within one file. Not recorded: a friend's inventory between saves, sounds, the animation poses themselves.
Change the meaning of a field only with a new `version`.
