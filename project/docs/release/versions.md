# Versions

Five things carry versions, each for its own reason:

| What | Where it's set | Now | Changes when |
|---|---|---|---|
| The release | The repository's tag (`v0.1.0`) and the Releases page; [CHANGELOG.md](CHANGELOG.md) names each | 0.1.0 | Each release handed out: the minor number for new things, the last for fixes only, 1.0.0 once testers have had it |
| The game build the recipe is made for | `builder/lokr-build.py` `GAME_BUILDS` (the SHA-256 of the game's `Ironhide.Legends.dll`) | Steam build 20286593 | Steam updates the game: the recipe is made again for the new build, and the builder refuses a build it doesn't know (its check step) |
| The content API (`ContentApiVersion`: Major.Minor) | `Ironhide.Legends.Data/.../Model/Content/ContentApiVersion.cs`; every mod's `mod.json` records it as `gameApi` | 3.26 | Minor when the API gains something; Major when something mods use is removed or changed. A mod loads when its Major is the game's and its Minor at most the game's; otherwise it is reported and left out |
| The LoKR Moddable installer | Built from a release by `installer/build.sh`: it carries that release's builder and Mod Studio, and names itself after the release's commit (`lokr-modding <commit> <date>`; the first line it shows and logs, and on Windows its Settings > Apps entry) | each release | Every release: running the newer installer updates the modded game, rebuilding what changed ([players.md](players.md), "Updating") |

Mods have their own `version` in `mod.json`, which saves note ([sharing.md](sharing.md)).

The changes of each release are in [CHANGELOG.md](CHANGELOG.md).
