# Native Linux player

How the Linux version is built and checked, and what in the code depends on the platform.

## Building and checking it

```bash
tools/build-linux.sh            # bundles, player, smoke boot (about 5 minutes)
tools/build-linux.sh bundles    # only the asset bundles, with the parity report
tools/build-linux.sh player     # only the player (needs the bundles)
tools/build-linux.sh smoke      # only the smoke test of builds/linux
tools/play-linux.sh             # play it in a 1600x900 window (--log-buttons logs gamepad buttons)
```

- **Bundles** (`Editor/HeadlessTools/LinuxBundleBuild`): builds the 8 bundles for StandaloneLinux64
  (LZ4) into `StreamingAssets/AssetBundles/Linux`, from the project's bundle labels plus the 9 scenes
  the shipped `scenes` bundle holds. The game loads bundle assets by lower-cased short name, so every
  shipped name is given to the project asset most like the shipped one: same short name, or the name
  with an extraction collision suffix (`wulf_0` for `wulf`), picked by type, then size (texture and
  sprite dimensions, audio samples, text content hash). Other labelled assets keep their short name
  when it is unique, otherwise their full path. Plan and match notes: `test-output/bundles/plan/`.
- **Parity** (`test-output/bundles/parity.txt`): every name in the shipped Windows bundles must be in
  the built one. As of 2026-10-13, 5 of 8,080 are missing, all unloadable from the shipped bundle in
  the Editor too, so the Editor never had them either: `krl-music`, `krl-sfx`, `krl-va` (sounds) and
  `forestpropsdbdataasset`, `hexabrush` (scenario).
  Since workstream N (2026-10-18) the list also has content removed on purpose: 278 battlefield
  templates (unreached ones, the darker Zog camp variants, the cut `pagras` campaign scenes).
  The printed total (561 as of 2026-10-28) counts those 283 names
  plus the type check's 278 template pairs. A name beyond those is a real gap.
  Four of the 278 template gaps are shipped short names the project doesn't have (`combat_orcambush`,
  `combat_orcambush2`, `combat_orclooters`, `combat_villageperil`): the project's `_1` battlefields
  carry their own shipped names (`combat_orclooters_1`), which the quests use (fixed 2026-10-30; the
  `_1` was taken for an extraction suffix before, and the player couldn't load those four).
  The type check loads each shipped asset by type from the Windows bundles, which name their
  scripts by the shipped assemblies: a ScriptableObject whose class moved assembly (the rules,
  2026-10-28; the fight's views, 2026-10-30) no longer loads from them, so it is checked by name
  only (2026-10-30: 2,398 scenario and 1,806 stuff pairs, from 2,462 and 1,856).
  The scenes bundle also holds two scenes the shipped one doesn't: `krlegendsfightscreens` (the
  game's screens over a fight, split from the fight scene 2026-10-29) and `krlegendsmapscreens` (the
  game's screens over the map, split from the map scene 2026-11-16; `LinuxBundleBuild.AddedScenes`).
  The shipped scenes still hold those screens, and the copy made without Unity plays them: the loaders load a screens
  scene only over a scene without an options window of its own (`ScreensOver.Load`; `docs/testing.md`, 2026-12-23).
- **Parity by type:** the game loads by name and type, and one shipped name can hold several types
  (the tutorial comic's prefab and its animator controller). Every (name, type) pair the shipped
  bundle returns an object of that name for must come back from the Linux bundle too; all do as of
  2026-10-13. A name-only check missed the comic, which left the tutorial stuck on its map.
- **Extraction fixes the build needed.** The Editor had never used the extracted project assets for
  bundle content (it loads the shipped Windows bundles), so these only showed in the Linux player:
  - every `.wav` had zero RIFF and data sizes, so none imported (`tools/fix-wav-headers.py`);
  - three textures missing from the extraction were read back from the shipped bundle
    (`LinuxBundleBuild.RecoverMissingTextures`);
  - **ExoSkeleton part sprites** were renamed on name collisions (`Asst_Head01_394`), so
    `ExoSkeletonDataAsset.FindSprite` dropped those parts and skeletons drew the wrong parts in
    the wrong places (and threw in `ExoSkeletonRenderer.LateUpdate`). `ExoSkeletonSpriteRepair`
    gave 5,449 sprites their shipped names back (moved to `Assets/Recovered/ExoSprites/<skeleton>/`,
    GUIDs kept) and rebuilt 136 lost ones from the shipped rect, pivot and mesh.
    `BundleAssetComparison` checks all 355 skeletons load the same parts and UVs as the shipped
    ones and all 374 prefabs use matching skeletons;
  - 13 textures the shipped bundles hold as whole-texture sprites import as sprites again
    (`LinuxBundleBuild.RepairSpriteImports`, which also stops power-of-two rescaling where it
    changed a texture's size);
  - 173 files differing from another only in case were never imported (Unity's asset database is
    case-insensitive); one of each group moved to `Assets/Recovered/CaseCollisions/caseN/`. Two
    more pairs (`Asst_Weapon01`/`Asst_weapon01`, `Asst_Weapon03`/`Asst_weapon03`, part sprites of
    different rigs) were moved the same way on 2026-10-25; none are left.
  - **Shaders extracted only as Direct3D programs** have no OpenGL version, so the Linux player
    draws them with the error shader (solid magenta). `UI/Hole` and `UI/HoleSoft` (the tutorial
    spotlight: a full-screen overlay with a hole at `_CenterPosition`, screen pixels with a top-left
    origin, radius `_HoleRadius` or `_HoleRadiusInside`/`_HoleRadiusOutside`) are now source
    shaders in `Assets/Game/Shaders/*.shader` (`Assets/Shader/` until 2026-10-27) under the extracted assets' GUIDs, so materials still find
    them. Every used shader that existed only as Direct3D programs is now source (2026-10-13):
    `UI/Hole`, `UI/HoleSoft` (tutorial spotlight), `UI/Additive` (UI glow, `Blend One One`),
    `UI/ShinyCustom` (UI/Default plus a `_GrayscaleAmount` blend; the shine itself is the existing
    `Hidden/UI/ShinyCustom (UIShiny)` variant), `Custom/Vignette` (edge darkening on the mountain
    map image, `pow(16·u·v·(1-u)·(1-v), _VignettePower·0.1)`), `Custom/LightningBoltShaderMesh`
    (Digital Ruby lightning: glow and line passes sharing `LightningBoltShaderMesh.cginc`, which
    widens each line into a ribbon by its radius, fades it over the lifetime in TEXCOORD1 against
    `_LightningTime.y`, with jitter and turbulence) and `UI/Particles/Hidden` (draws nothing, for
    `UIParticleSystem`). Their structure (passes, blend, depth, stencil, queues, keywords) comes from
    the shipped shaders exported with AssetStudioModCLI (run with
    `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0`). Their programs were first inferred; since 2026-12-23
    they follow the shipped Direct3D programs, disassembled with Wine's own d3dcompiler
    (`tools/disassemble-shaders.py`): the vignette is `tex * (1 - _VignettePower * |1.25 (uv - 0.5)|²)`,
    the lightning passes fade, flicker, jitter and widen as the shipped ones do, and every rebuilt
    shader (ExoSkeleton's tint, `Sprites/Opaque`, `Ironhide/*`, the UI ones, tk2d) has the shipped
    blend, depth state and colour maths. TextMeshPro's shaders are stock TMP 3.0.6, the Mobile
    Distance Field one too (until then the desktop shader under its name), and the game's font
    materials keep their shipped shader and keywords; the font atlases import as uncompressed Alpha8,
    as shipped. Unused compiled-only shaders (no material, scene, prefab or code
    reference) were left alone: `Hidden/ColorMaskShader`, `Hidden/ColorMaskShaderAlpha`,
    `IronMarines/TeleportShader`, `IronMarines/UIFlashShader`, `Sector12/SpriteSkewShader`,
    `Custom/Mobile/UnlitColor`.
  - **Replacing an asset with another file type under the same GUID** needs two more steps, or the
    bundle build silently swaps in the error shader: force a reimport
    (`BundleAssetComparison.Reimport -paths list`; otherwise "File may be corrupted"), and change
    references to it from `type: 2` (native asset) to `type: 3` (imported file) in the materials
    using it. `BundleAssetComparison.CheckBundleMaterials` lists every bundled material whose
    shader is missing, the error shader or unsupported.
  - **Emptied animator controllers:** `AdventureUnlock` (the atlas adventure markers),
    `UnlockRewardUnlockHero` and `HeroUnlockSkill` had empty state machines; the extraction
    wrote their states as loose `Assets/AnimatorState/*.state` files and lost the transitions. So
    `animator.Play("Locked")` did nothing and every atlas marker showed the unlocked sword (the
    Editor too: the atlas scene is a project scene). `AnimatorControllerRepair` rebuilds them from
    the loose states with the transitions the code relies on (`Unlocking` runs on into `Unlocked`;
    the `Close` trigger goes to `Closing`); each one's clips match the shipped controller's.
  - Backups: `backups/assets-before-exo-repair-2026-10-13.tar.zst` (every top-level `.asset`
    and `.meta` before the sprite repair), `backups/case-collision-moves-2026-10-13.tsv` and
    `backups/shader-assets-2026-10-13/` (the replaced compiled shader assets and the three emptied
    controllers).
- **Player** (`Editor/HeadlessTools/LinuxPlayerBuild`): `builds/linux/legends.x86_64`, Mono, the one
  boot scene the shipped player has (`Assets/Scenes/GameScenes/KRLegendsMetaGame.unity`, which loads
  everything else from the `scenes` bundle); the Windows bundles are removed from the output. 661 MB.
- **Our own bundle** (2026-12-24, `OwnBundle`; `docs/modding/shader-presets.md`): `lokr-modding`, only our work
  (the shader presets' and building-block shader's shaders and materials, particle materials, effect prefabs, interface pieces), built by
  `tools/own-bundle.sh build` into the tracked `own-bundle/Linux` and `own-bundle/Windows` and checked against the
  game's files by `tools/own-bundle.sh check`. The player build copies the Linux one in beside the game's bundles
  (`StreamingAssets/AssetBundles/Linux/lokr-modding`) and the game loads it at start; the no-Unity copy gets the
  Windows one (the no-Unity builder's copy step, `tools/lokr-game.py`). `-presetshow` (with `-mods` the test mod
  `TestFixtures/ModsShaderPresets` and `-capture DIR`) plays a fight with every preset on a unit and an effect (warp
  only on an effect), and sees the warp bend the battlefield and a multiply particle darken it; `-blockshadershow`
  (with `TestFixtures/ModsBlockShaders`) does the same for the building-block shader.
- **Saves (L7):** the player is built with product name "Legends Linux"
  (`LinuxPlayerBuild.ProductName`; the project setting stays "Legends"), so its saves and settings
  are in `~/.config/unity3d/IronhideGameStudio/Legends Linux`, apart from the Editor's
  `.../Legends`. Progress from the earlier `builds/linux-config` launches was copied there on
  2026-10-13 (the old folder is kept).
- **The game's own log** (2026-11-01, `GameLog`): each session writes
  `~/.config/unity3d/IronhideGameStudio/Legends Linux/logs/game-<date>-<time>.log` (the last 10
  kept), with the versions, the platform, the mods, each run's and fight's start and end, and every
  message, beside Unity's own player log (`-logFile`; `tools/play-linux.sh` puts it in
  `test-output/linux-play.log`). The smoke runs write theirs in their throwaway config folder.
  Every line has a level and a category (`info [content] ...`); `-log-debug fight,ai` (or `mods`,
  `mod:<id>`, `all`) adds those categories' debug lines.
- **Bug reports** (2026-11-01, `BugReport`; sent to the report server since 2026-12-25): the options window's BUG REPORT button (the window is the pause menu too) logs the
  fight's tick sources for two frames, takes a screenshot without the window and opens the **Report a bug** dialog
  (`UIBugReport`, `UIBugReportDialog`) in the window's list window place: a "What happened?" box (needed to send), a
  contact box (a Discord name or an email, optional), the ticks of what goes (summary and logs always; mod list and
  screenshot ticked; save file and the enabled mods' own files not: at most 8 MiB of them, none over 2 MiB, the others
  named in the summary), and SEND, SAVE ONLY and LOOK AT IT FIRST (writes the zip and opens its folder). Every button
  writes `~/.config/unity3d/IronhideGameStudio/Legends Linux/reports/bug-report-<date>-<time>.zip` (the last 10 kept;
  the summary, this session's and the session before's game log, Unity's logs, the fight in progress and what the
  ticks add, the home folder written as `~`; the zip is written off the main thread). SEND then posts it
  (`BugReportUpload`, multipart with `X-LoKR-Report: 1` and the game's user agent) to
  `https://lokr-reports.dippd.app/api/report`, with progress and CANCEL, gives up when nothing has moved for 30 s or
  after 60 s plus 15 s per MiB, and says "Sent, report <id>" (COPY ID puts the id on the clipboard) or why not in plain
  words (each 400 code, 408, 413, 429 with its wait, 503, no network, unreachable, timed out), with where the zip is
  either way; a zip over 16 MiB isn't sent, and the dialog says what to untick. The words and ticks are kept for the
  session until a report is sent; Escape closes the dialog first; a text box with the keyboard holds the game's buttons
  back (`Input.Typing`: E, Q, 1 to 5, Tab, Return; the mods' hotkeys too). `-reports-url URL` (or `LOKR_REPORTS_URL`)
  sends elsewhere. **Test runs never send to the real address:** in the editor, a batch-mode player or a smoke test
  (`-smoketest`) reports go only to a loopback address an override names
  (`BugReportUpload.TestAddress`, `-reports-url`, `LOKR_REPORTS_URL`), else nowhere; the smoke step and the tests use a
  local test server (`BugReportTestServer`). Test runs never open a folder either. SRDebugger's own online bug reporter
  (it posted to stompyrobot.uk) is switched off.
- **Developer mode** (2026-11-03, `DeveloperMode`): `tools/play-linux.sh -dev` (or
  `-dev` on any launch) shows a line along the top with the mods' and the game's problem counts; F8
  lists the problems (the mods' first, each named by its mod), F7 opens SRDebugger's console (Escape closes either,
  and nothing under it), and F5 reloads the mods without a restart, where the game is (live reload: at the title screen as a
  new start, the Mods menu's choices applied; in a run keeping it, what changed shown at once, see below). The
  game's shipped debug tools (SRDebugger's corner button, options and Ctrl+Shift+F1 to F4, Ironhide's debug panels and
  keys) are retired since E4 (2026-12-28), developer mode or not: the game's developer menu, on the key under Escape,
  replaces them (`docs/modding/dev-menu-inventory.md`). Developer mode also opens the link to Mod Studio (127.0.0.1, port 47615 or `-studio-port N`): every request,
  event, field and reason code of it is in **`docs/studio-link.md`** (protocol 2, 2026-12-24: one way to refuse,
  `why` a code with `whyValues` and `whyText`; `unit` a runtime id and hexes `[q, r]` of the room everywhere).
- **Mod Studio's play tests and fight controls** (2026-12-23, `StudioLinkPlaytest`, `StudioLinkControls`): in
  developer mode the link to
  Mod Studio (127.0.0.1, port 47615 or `-studio-port N`; protocol in `docs/studio-link.md`) takes `playtest`
  (an encounter or a list of rooms, a party of unit ids or `{"def", "level", "picks": {"1": [id], "2": [id], "3":
  [id]}}`, a seed): each member is played at its level (the unit its next-level chain names, `PartyLevels`) with one
  skill a level, the one picked or else that level's first choice, and the answer gives the seed used, which plays
  the same fight again (`fight` is the same request, answering unit ids). `fightcontrol` (restartFight, restartRoom,
  win, lose, beatEnemies, nextRoom, healAll, refill, unlimited, aiPlaysPlayer, pause, step, speed 0.25 to 4), `unit`
  (by runtime id: kill, revive, setHealth, setArmor, addStatus, removeStatus, control, giveAbility) and `spawn` (test
  fights only; a hex is `[q, r]` of the room as its board.json gives hexes, by default next to the unit whose turn it
  is) go through `FightControl`. A refusal's `why` is a reason code with `whyValues` and `whyText` (Mod Studio words
  the codes; the English also goes to the game log as `studio: <request> refused (<code>): ...`). Unlimited actions, the AI's takeover, the AI playing the
  party, pause and speed are reset when the fight is left and at each new fight. Tests: `StudioLinkControlsTests`
  (headless test fights), `StudioLinkGameTests`; in a running player, `tools/link-controls-check.py PORT CONFIG`
  (`--rooms` with the two-room fixture mod in its mods folder; how to start the player is in its help).
- **Extension hooks** (2026-12-24, `View/Hooks`, `docs/modding/hooks.md`): menu buttons, the options window's
  hook row and Mods tab (mod settings saved in `.../Legends Linux/mod-options/<mod>.json`), HUD columns, the atlas's
  and map's bars, hero detail tabs, tooltip lines, toasts, popups and the mods in the credits, built by code from
  the game's own pieces on whichever scene layout is loaded (`GameHooks` finds the screens by their components). The
  game's own features are on them: the title's MODS, the options window's MOD SETTINGS and BUG REPORT (in a row under
  RESUME's, the window grown by it), developer mode's line and, in developer mode with the link listening, Mod
  Studio's link status (`Mod Studio: connected (port N)`), both on the overlay along the top right, moved left of any
  of the game's controls they would cover (the title's, atlas's and map's options gear; checked four times a second at
  any screen size, 2026-12-24, play test V3) (in a fight, whose
  turn order and options gear fill the top, along the bottom between the skill bar and the end turn button; once a
  Mod Studio test fight is over, staying on its battlefield without the HUD, the line says so, and the game's end panel over it offers
  Restart, the same fight with a new seed, and Exit, to the atlas of the save loaded before it or the main menu: `docs/studio-link.md`). Mod Studio's link
  reaches them with `hooks` (everything registered, every setting with its value), `setOption` (`"option"`: a
  setting's id, `"value"`) and `pressButton` (`"button"`: a menu button's id) (`StudioLinkHooks`; fields and reason
  codes in `docs/studio-link.md`).
- **Live reload** (2026-11-16, `LiveReload`; **in place since 2026-12-23**, `LiveRefresh`): in
  any mode, the game looks twice a second at the mod kit's note in its mods folder (`.kit-sent`, written by Export to
  game and Send to game on save) and reloads what the kit sent; F5 in developer mode reloads everything, and Mod
  Studio's link can `reload` a mod or `apply` its unsaved files (laid over the mod's files in memory only, never
  written, replacing earlier ones of the same paths, `removed` paths treated as gone; dropped when the program
  disconnects, the mod then read again from disk). At the title screen the title opens again with the mods read anew.
  A notice says what it did for a few seconds along the bottom of the screen, moved up past the game's controls it
  would cover (a fight's skill buttons; 2026-12-24, play test RC N8). Anywhere else what changed shows **at once**:
  - **In a fight** every live unit whose definition, abilities, name or art changed takes them in place
    (`LiveUnits`): the same unit with its stats moved by what the definition changed, the health and armour it had
    lost still lost (at least 1 health left), its kit rebuilt (an unchanged ability keeps its instance and cooldown, a
    changed one is a fresh instance with its cooldown, removed ones go, new ones come ready, abilities the fight gave
    it stay, a hero's level picks follow its levels: `LiveReload.Picks`), its name and states; its view swaps its rig or
    flipbook in place (`UnitViewRefresh`; a new template makes the view again), with its turn order portrait, health
    bar, skill bar, action points bar, the player's selection on its turn and the unit details window. A unit busy
    with an action, a turn change or the AI deciding its move takes the change as soon as that settles, in the same
    fight (`LiveUnits.Settled`).
  - **On the atlas and the map** the roster is read again (`HeroRosterManager.Refresh`: a new hero is in it at once,
    a changed one changed, one taken out gone, the party without it), the party's heroes take their new definitions,
    and the hero room (its bar always, its panels when open), the adventure brief's party and the map's hero bar draw
    again.
  - **Later, with why** (`LiveReload.Later`, the link's `nextTime`): a fight's encounter, battlefield and scripts when
    the fight starts again or the next one starts (`fightStarted`), a run's quests, maps, adventures and items from
    the next run (`runStarted`), a fight's unit whose definition is gone keeps its own (`unitGone`), a hero taken out
    of the roster stays in the run going on until it ends (`heroInRun`).
  The link answers `apply` and `reload` with what was refreshed and sends a `refreshed` event after every in-place
  refresh, whoever caused it (mod-studio/docs/link.md). A line along the bottom says what it did (`UILiveReload`); its
  lines for Mod Studio and for what changed now are English until the game's text has keys for them. The game log
  notes each unit changed in place and each rig swapped. Without `LiveReload.InPlace` (the Steam game's loader) a
  fight starts again unless only text changed, as before.
- **Mod Studio shows things in the game** (2026-12-23, `StudioLinkShow`; developer mode's link to Mod
  Studio, `-studio-port N`, protocol in `docs/studio-link.md`): `show` opens, as
  the player's own clicks do, the roster on a hero (`what: rosterHero, hero`: the atlas's menu opens
  the roster first, `UIHeroRoom.ShowHero`), an adventure's brief (`adventureBrief, adventure`: its
  atlas page shown and the camera on its polaroid), a party hero's details on the map (`heroDetails,
  hero`), a map node (`node, node`: the camera centred on it) or a unit's details in a fight
  (`unitDetails, unit`: a runtime id); `aim` (the player's turn only) chooses an ability in the skill
  bar and aims it at a unit or a hex (`[q, r]` of the room, as its board.json gives hexes), `cast`
  confirming it as a second click does, and answers the chance and the units it would hit; `answer`
  clicks a reply of the open dialog (`choice`: its index, -1 the continue). Refusals are codes as
  every request's (`notOnAtlas`, `notOnMap`, `notPlayersTurn`, `cantReach`, ...: `docs/studio-link.md`).
  They wait while scenes change (and a unit's details while the turn order moves). Showing a hero in
  the roster records it as seen at its level, as a click does. Tests: `StudioLinkShowTests` (EditMode)
  and `StudioLinkShowPlayTests` (PlayMode: each on its screen; batch mode's mouse rests in a corner,
  so the map's edge scrolling is turned off there for the node check).
- **Test profiles and run controls** (2026-12-23, `StudioProfiles`, `StudioLinkRun`; Mod Studio's link in developer
  mode, protocol in `docs/studio-link.md`): Mod Studio plays on a **test profile**, never the
  player's own saves: the throwaway one (`profile` `use` `throwaway`, wiped each use) or a saved one a modder returns
  to (`use` `saved` with a name: letters, digits, spaces, `-`, `_`). Each is a folder of its own,
  `StudioProfiles/<name>/` in the game's data folder (`slot_1_steam.json`, the save system's own slot file, a note
  `profile.json` with its kind and last use, `snapshots/`). Using one points the save system there
  (`Storage.SlotsFolder`, which also turns the cloud copies off: `PlatformManager.GetService` gives no cloud save while
  the slots are redirected) and reads the metagame from it (a fresh one with the tutorial done), then opens its atlas;
  `profile` `game` points it back at the player's slot and folder, saving as it was, and opens the title with the
  player's save read from disk. The switch itself is made once the scene left is gone (the transition scene), saving
  held off meanwhile, so the old scene's last frames never see or save the new profile. `profile` also lists, deletes
  (not the one in use) and copies (a test profile, or one of the player's slots, only read). Each change to the
  profiles is whole or nothing (2026-12-26): what it writes and takes away is checked first, and when the computer won't
  let the game change a folder (`StudioProfiles/` or the profile's own, read-only) it is refused with `cantWrite`
  before anything changes, a switch before the scene is left; a delete moves the profile's folder aside under a hidden
  name (`.<name>.deleting`) before taking it away, a copy is made under a hidden name (`.<name>.copying`) and moved to
  its name once whole, and a switch that fails on the way puts the profile it was on back. On a test profile only
  (else refused, `why` `notTestProfile`; also refused during a test fight, `inTestFight`): `goto` (title, atlas,
  adventure with `seed`/`difficulty`/`party` made as the adventure brief makes a run and then seeded, so the same seed
  lays out the same map; node: the party put there and its quest played from its arrival, as the kit's map sandboxes
  jump), `run` (gold, gems, food, fame, items, a hero's level with its picks, XP, the party, a recruit; each saved and
  marked `studio` in the run's choices, so it won't replay), `unlock` (a hero, an adventure with its gates, an
  achievement; `on` false undoes it: a test profile's achievements move in its own save only, Steam's achievements and
  leaderboards are never told, and a Mod Studio test fight moves none at all, `PlatformServices.Progress`), `snapshot` (take, restore, list: copies of the profile's slot file), `cinematic`
  (skip a fight cinematic or a comic, play a quest's cinematics on the party's node) and `screenshot` (a PNG in
  `StudioScreenshots/`, its path answered); `unlock` names the thing by its kind (`hero`, `adventure`,
  `achievement`), `cinematic play` by `quest`. A refusal's `why` is a code (`whyValues`, `whyText` the English, also
  in the game log; `docs/studio-link.md`). Tests: `StudioProfilesTests` (a stand-in player's three slots hashed before and after every
  operation); the player check `tools/studio-profiles-check.py --game DIR [--graphics]` (headless, throwaway config:
  makes the player's saves, switches to a saved profile, the same seeded map twice, gold, a screenshot, a node jump,
  back to the game's profile with the player's slots, settings and cloud copies byte for byte untouched).
- **The link's context and actions** (2026-12-23, `Services/Diagnostics/StudioLinkContext.cs`,
  `StudioLinkContextFight.cs`, `StudioLinkActions.cs`; protocol `docs/studio-link.md`): in
  developer mode the link to Mod Studio (`StudioLink`,
  127.0.0.1, `-studio-port N`) sends, beside `state`, a `context` event on connecting and whenever it
  changed (read 4 times a second on the main thread), and `hello` and `where` answer with it too:
  - `place`, `scene`; `layers`, bottom to top: UIManager's windows polled with `IsWindowOpen` (class
    and id), the fight's unit details, the options (`context` where they were opened, `panel`
    language, video or controller), modal dialogs, a dialog (`dialog`, `node`, `answers`), a comic
    (`name`), a cinematic (`name`, `skippable`), `loading` (`next` scene), the mods menu, a bug report
    being made, the developer overlays; `top`, the map's or the fight's navigation state (the fight's
    is disabled unless a gamepad drives it, so left out then).
  - `select` by place: title (`slot`, `modsMenu`); atlas (`roster`, `rosterHero`, its `slotFor`,
    `choosingSlot`, `party`, `brief` with adventure and difficulty, `arena`, `achievements`); map
    (`node`, `waiting`, `ways`, `clicked`, `heroDetails`, `skillPicker`, `usingItem`); fight (`turn`,
    `aiming` with ability, target unit, hex, `wouldHit`, `chance`, `details`, `input`).
  - `fight` (encounter, room of rooms, round counted from 1 in each room, turn order, seed, result,
    each unit's runtime and unit ids, name, side, control, health, armour, action points, cooldowns,
    statuses, hex `[q, r]` of the room; a test fight's play test as asked; the fight controls'
    switches as `StudioLinkControls` keeps them: `aiPlaysPlayer`, `unlimited`, `paused`, `stepping`,
    `speed`, and the game's `timeScale`), `run` (adventure, in progress, seed, choices, node, ways,
    gold, gems, food, fame, stars, XP, difficulty, party, items; the `run` request answers the same)
    and `profile` (`StudioProfiles.Active`: kind, name, the game's own slot, a switch waiting, the
    roster); `overlaid`, the mods with unsaved files laid over them.
  - `action` events while a fight goes on (not its setup or opening cinematic; the turn marker left
    out), as they happen: roundStarted, turnStarted, turnEnded, abilityUsed, damage, heal, statusOn,
    statusOff, died, revived, added, removed, replaced, each with its round ("unit" acts, "target" is
    acted on).
  - Reading has no side effects: singletons are read only when they exist (`IsInstanceValid`), private
    fields by reflection (the stage's fight control, the aiming data, the hero room's model and slot
    choice, the brief's adventure, the options' context, the unit details' unit, the item in use); no
    metagame, stage, fight control, aiming data, UI manager, event bus or debug service is made, and no
    game class changed for it. Screens UIManager doesn't know are found with `FindObjectOfType`, kept
    while they live and looked for again at most once a second. Turns are seen from the initiative and
    the end-of-turn sequence (no fight control needed); the actions listen to the game's event bus,
    which each fight scene's end drops (`Stage.ClearFight`), so they take each new one from the link's
    next pump on. Tests: EditMode `StudioLinkContextTests`, `StudioLinkGameTests`; PlayMode
    `StudioLinkContextPlayTests` (title, atlas, map, fight).
- **Seeing the game without a window:** run the player with `-batchmode -smoketest -capture DIR`,
  without `-nographics`. After each smoke step it writes `DIR/<step>.png` (1600x900), rendered
  offscreen (`Utils/ScreenImage`, which the bug report's screenshot uses too): each camera, then the
  overlay UI alone (everything else hidden for that pass, so nothing draws twice), stacked by sort
  order as the game does. Nothing appears on screen; use a
  throwaway `XDG_CONFIG_HOME`. This is how the Mods menu was checked:

  ```
  XDG_CONFIG_HOME=$(mktemp -d) builds/linux/legends.x86_64 -batchmode -smoketest -capture "$PWD/test-output/captures" -logFile test-output/linux-capture.log
  ```
- **Smoke test (L8):** `-smoketest` (`ModTools/PlayerSmokeTest`) waits for the main menu (then lets
  it settle: its save-slot sync calls back a moment after it opens), loads the roguelike map on a
  fresh seeded profile, a fresh tutorial run's map (its intro comic), the quick test fight, and the atlas screen
  opening on an unlock (the tutorial skipped, saves on in throwaway slot 90; it checks the
  achievement listener registered, the shipped atlas NRE), and quits 0 only if every step got there without exceptions (beyond `ShippedErrors`). The script runs
  it windowless (`-batchmode -nographics`, about 15 s) with a throwaway `XDG_CONFIG_HOME` and also
  requires all 8 Linux bundles loaded. Rendering, input and audio are not checked (shader "not
  supported" errors are expected without a GPU).

## Gamepads (L5)

The shipped PC build had gamepad support compiled out: `UnityInputOverride.Init()` only logged
that it was disabled, so the game's `Input` wrapper dropped every joystick input and gamepads only
worked for the Apple builds. On the Linux player (or anywhere with `LOKR_GAMEPAD=1`, e.g. the
Editor) it is now on, with mappings for how Linux numbers controller buttons (in evdev code order):

| Action | Xbox layout (xpad, xpadneo, most pads) | PlayStation (hid-playstation, hid-sony) |
|---|---|---|
| Submit | A (0) | Cross (0) |
| Cancel | B (1) | Circle (1) |
| Pause / options | Y (3), Menu (7) | Triangle (2), Options (9) |
| More info (keyboard Q) | X (2) | Square (3) |
| End turn (keyboard E) | View (6) | Create (8) |
| Move focus | left stick, D-pad | left stick, D-pad |
| Map zoom | right stick up/down | right stick up/down |

- The layout is picked from the controller's name (Sony, PlayStation, DualSense, DualShock,
  "Wireless Controller" mean PlayStation) and re-checked about once a second, so plugging in or
  swapping a controller works.
- The D-pad is two extra Input Manager entries named `Horizontal` and `Vertical` on the 7th and 8th
  joystick axes (Linux's hat axes); the left stick entries were already there. They'd be the wrong
  axes on Windows, which this project doesn't build.
- `LOKR_GAMEPAD_LOG=1` logs every button press as `JOYSTICK <name> BUTTON <n>` (the game's own
  unused debug method), to check or adjust a mapping. Mappings are in `UnityInputOverride.cs`.
- Confirmed working with a real controller, 2026-10-13.

## Platform inventory

What in the code depends on the platform, found for roadmap step L1, 2026-10-12. The scripts were decompiled from the **Windows** build, so no `#if` platform blocks
survive: every compile-time platform choice is already resolved for Windows (for example
Steamworks.NET binds `steam_api64`). Only runtime checks of `Application.platform` remain.

## Runtime platform checks that matter for a Linux player

| Where | What it does | On `LinuxPlayer` | Step |
|---|---|---|---|
| `MetaGameScene.usingPackedAssets`, set in 7 places: `MetaGameScene`, `LoadMainMenuScene`, `LoadAtlasScene`, `PopulateQuestAssignerSelector`, `UIOptions`, `FullMetagameSessionData`, `MetagameManager` | true unless the platform is a desktop player or Editor; read by `QuestSpritesheetLoader` and `AdventureMetagameManager` | **fixed 2026-10-13**: the copies had `LinuxEditor` but not `LinuxPlayer`; all 7 now use `MetaGameScene.UsesPackedAssets`, which includes it | L3 done |
| `Ironhide/AssetBundles/Utility.GetPlatformForAssetBundles` | bundle folder per platform | `Linux` (Editors use `Windows`, except the Linux Editor, which loads the project's `Linux` bundles when built, since 2026-10-28; `LOKR_BUNDLE_PLATFORM` overrides) | L2 |
| `Services/Platform/PlatformManager` | Steam services (`SteamPlatformUtils`, `SteamAchievements`, `SteamCloudSave`) on every desktop player and Editor; dummies when `LEGENDSKR_DEV_SERVICES_MODE=dummy` (or `FORCE_DUMMY`), and in the Editor for anything missing | **fixed 2026-10-13**: Steam was chosen, and with no `steam_api` library `SteamManager.Init` calls `Application.Quit()`. The Linux player now gets the Editor's dummies (achievements, cloud save in `_dummy_cloud_save/`, platform utils). **Fixed 2026-12-23**: the dummy utils' UI scale was the HUD scaler settings' default multiplier (1), so every `HUDScaler` without its own `SteamCustomScale` (atlas screen, victory screen, fight HUD bars and tips, popups) drew 1.4x larger than the Steam game; `DummyPlatformUtils.UIScalerFactor` now returns the Steam multiplier (1.4), as every shipped desktop player did | L4 done |
| `InputOverride/UnityInputOverride.SetInputMappings` | gamepad button mapping: Xbox 360 on Windows, Apple layouts on macOS, iOS and tvOS | **fixed 2026-10-13**: Xbox-layout and PlayStation mappings, picked by controller name; and the whole override, compiled out of the PC build, is turned on for Linux (see Gamepads) | L5 done |
| `Services/Persistence/Storage` | macOS `NSUserDefaults` (`kuserdefaults-mac`), iOS and tvOS special cases; otherwise `persistentDataPath/<slot>_steam.json` | the file path, as in the Editor today (`~/.config/unity3d/IronhideGameStudio/Legends`) | L7 |
| `Services/Platform/DailyConfigInfo` | picks a column of the daily-challenge config per platform | column 1, same as Windows | none |
| `UIMainScreen` (line 137), `UIOptions` (line 206) | show the gamepad achievements button on some platforms | not shown (Windows players don't show it either) | none |
| `Ironhide.Legends.Plugins/tk2dCamera` (line 443) | half-texel offset for Direct3D 9 on Windows and WebGL | no offset, correct for OpenGL and Vulkan | L6 check |
| `AssetBundleManager.GetStreamingAssetsPath` | `file://` + `streamingAssetsPath` on desktop | same as Windows | none |

Apple-only, never reached on Linux: `AppleAchievements`, `AppleCloudSave`, `ApplePlatformUtils`
(`kapplecloud-mac` imports), `AppleTVFocusModeUtils`, `UISlotsScreen` and `UIGameControllerSettingsDialog`
tvOS branches, `AtlasDebugPanel`'s macOS branch.

## Native code

- Steamworks.NET (`com.rlabrecque.steamworks.net/Steamworks/NativeMethods.cs`): 941 imports from
  `steam_api64`. The Linux library is `libsteam_api.so`, which Steamworks.NET selects at compile
  time. Without it every Steam call throws `DllNotFoundException`; the Editor logs
  "Error loading SteamWorks.NET dll" and carries on.
- macOS-only: `kapplecloud-mac`, `kuserdefaults-mac`.
- `Assets/Plugins` holds only managed DLLs (`System.IO.Compression.FileSystem.dll`); no native
  plugins to port.

## Paths

- Everything goes through `Application.persistentDataPath`, `dataPath` or `streamingAssetsPath`
  with `Path.Combine` or `/`. No hardcoded Windows paths or backslashes were found.
- `Screenshot` writes to `<dataPath minus "/Assets">/Screenshots`, which assumes the Editor layout;
  in a player that's the folder above `<game>_Data`.
- Saves: `persistentDataPath/<slot>_steam.json`, plus `ExtraSaves/` from `SaveGameManager`, and
  `_dummy_cloud_save/` when the dummy cloud save is in use.
- Mods: `ContentFileSystem.DefaultModsRoot` is `Mods/` next to `<game>_Data`, unless the Mods menu
  picked another folder or the player was started with `-mods <folder>` (`ModsFolder`). Linux file
  names are case-sensitive, but the content file system matches lower-cased keys, so a mod's file
  case doesn't matter.
- The build marks the player as the moddable game: `legends_Data/moddable-game.json` (`ModdableGame`,
  its content API version and platform), which the mod kit looks for before it sends mods to a game,
  so it never takes the original game for it.

## Mod C# in the player

`tools/build-linux.sh smoke-mods` copies two fixture C# mods (`TestFixtures/ModsCSharp/good`,
`uses-good`) into a throwaway folder for one smoke run with `-smoketest-mods -mods <that folder>`
(since 2026-11-16, AB9b: the run proves the launch option and leaves the player's folder alone).
They must compile in the player (Roslyn from `Assets/Plugins/Roslyn` ships in
`legends_Data/Managed`, about 9 MB). The folder is removed afterwards. Measured 2026-10-17: the first mod took 478 ms, which includes
loading Roslyn; the second took 66 ms.

The same run copies the fixture image mod `TestFixtures/ModsAssets/portraits`. Its "mod assets"
step reads every loose image and checks that Gerald's mini portrait is the mod's 64x64 PNG, loaded
over the Linux bundles. Its "mod sounds" step plays the mod's sounds through MasterAudio: a shipped
group with the mod's clip and a new group on `UISoundsFX`. Its "mod rig" step checks, after the
quick fight, that Gerald's unit view and hero rig are the mod's one-part rig. Its "mod fx" step plays the
mod's sprite effect on a unit and checks its projectile is built from the arrow (`modding/mod-assets.md`). Its "mod particles" step has the arcane mage cast the
fixture `particle-files` mod's fireball (particle effects from files and variants of the game's fireball and
explosion, `modding/particles.md`, `modding/variants.md`) and checks each effect plays and ends; with `-capture` it
saves a PNG of each moment. Its "mod text" step checks that the mod's `strings/en.json` reached the game's text at boot.
