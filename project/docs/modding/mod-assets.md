# Mod assets: loose images, sounds, music, rigs, effects and projectiles

A mod can add or replace the game's images (PNG or JPEG), sounds and music (WAV or OGG), character
rigs (`rig.json` plus part PNGs, or `repaint.json` and the parts it paints over a game rig), sprite effects and
projectiles (a folder of frames with `fx.json` or `projectile.json`). No Unity and no asset bundles are needed. Map
and board data follow. Particle effects can be one JSON file each (`particles.md`), and a game effect, projectile or
unit view can be copied with changes from one file (`variants.md`).

```
Mods/my-mod/
  assets/images/Asst_MiniPortraitMyHero.png         a new hero's mini portrait
  assets/images/Asst_BigPortraitGerald.png          replaces Gerald's big portrait
  assets/images/icons/skill_icon_MyAbility.png      subfolders are for the modder; only the name counts
  assets/images/icons/skill_icon_MyAbility.json     optional sprite settings
```

`assets/` can also be inside the mod's packages, beside the thing it belongs to
(`packages/my-knight/assets/images/Asst_MiniPortraitMyKnight.png`); every `assets/` folder of a mod
is read the same way, the mod's own first.

Instead of `assets/<bundle>/`, a folder can be named for what it holds, at the mod's root or in a
package; each stands for one of the game's bundles, and the rules below are the same:

| Folder | Holds | Same as |
|---|---|---|
| `art/` | images: portraits, banners, icons, any sprite | `assets/images/` |
| `rig/` | rigs: `rig/<rig>/rig.json` and its parts | `assets/units/` |
| `sounds/` | sounds and sound groups | `assets/sounds/` |
| `music/` | music tracks | `assets/music/` |
| `effects/` | sprite effects: `effects/<name>/fx.json` | `assets/scenario/` |
| `projectiles/` | projectiles: `projectiles/<name>/projectile.json` | `assets/scenario/` |
| `maps/` | adventure maps: `maps/<Map>/map.json` | `assets/scenario/` |
| `battlefields/` | battlefields: `battlefields/<encounter>/board.json` | `assets/templates/` |

## Names

- **The path is `assets/<bundle>/**/<asset name>.png`.** The folder under `assets` is the asset
  bundle the game loads the image from, which is `images` for every sprite listed below. The file
  name is the asset's name, ignoring case.
- **Same name as a shipped image: it replaces it everywhere the game loads it.** A new name adds
  an image, used wherever the game asks for that name. A modded hero `MyHero`, for example, gets
  its portraits from `Asst_MiniPortraitMyHero`, `Asst_BigPortraitMyHero` and `Asst_Banner_MyHero`.
- **Two mods with the same image:** the later one in load order wins, and the conflict is
  reported, as for text content; the Mods menu marks both mods and says which wins.
- To find a shipped image's name, look in `ExportedProject/Assets` (the extracted bundle assets
  keep their names, e.g. `Asst_MiniPortraitGerald.png`) or at the loader below.

What uses mod images (every sprite the game loads by name):

| Image | Name |
|---|---|
| Hero mini and big portraits, banner | `Asst_MiniPortrait<heroId>`, `Asst_BigPortrait<heroId>`, `Asst_Banner_<heroId>` |
| A hero's own picture in the map hero bar; as a reward's target, in the buff store and in a dialog's replies and dice challenges (below) | `Asst_MapPortrait<heroId>`; `Asst_ChallengePortrait<heroId>` |
| A hero's own figure on the adventure map (below) | `Asst_MapMiniPortrait<heroId>` |
| Ability (skill) icons | `skill_icon_<icon>` (the ability's icon field; in the kit, the ability's Icon's picture writes it) |
| Achievement icons | `achievement_icon_<id>` |
| Arena modifier icons | `arena_diversifier_icon_<id>` |
| Adventure map previews and slot art (without them: the polaroid's art, `atlas-json.md`) | `Asst_MapPreview_<adventure>`, `Asst_SlotAdventure_<adventure>` |
| Victory screen hero art and icons | `VictoryScreen<map>_<heroId>`, `Asst_VictoryScreenIcon_<name>` |
| Localized victory and defeat banners | `Asst_LocalizedVictoryCombat_...`, `Asst_LocalizedVictoryScreen_...` |
| Dialog choice icons | the dialog node's `icon` |
| Item icons, map modifier icons, node flags, quest category icons (sprite lists) | the sprite's name, e.g. the item's `icon` field |
| Attack type icons (keyed sprite lists) | the listed sprite's name (replacing only; keys can't be added) |

**A hero's six portraits**. `<heroId>` is the hero's unit's `UniqueId`.
- The mini and big portraits and the banner are pictures only: a hero without them shows the game's
  empty ones (`Asst_MiniPortraitEmpty`, `Asst_BigPortraitEmpty`, the clear `Asst_Banner_None`; Lab
  parity CL37). A skill without an icon shows none.
- The map hero bar and the challenge portraits draw the hero's rig in its `Portrait` pose (`StandStatic`
  when it has none), alive, inside a mask. The map hero bar, the fight's initiative bar and its turn
  portrait each draw their own pose first when the rig has one (`PortraitMap`, `PortraitInitiative`,
  `PortraitTurn`; frame 0, as `Portrait`), so a hero can be placed apart in each: a flipbook gives
  one a folder of that name, a rig a clip (the kit's portrait panels make it, AB11n). A rig with
  none of them draws `Portrait` in all three, as before. `Asst_MapPortrait<heroId>` or `Asst_ChallengePortrait<heroId>`
  is shown in its place instead, filling the mask (its shape kept; the hero bar's mask shows about 84 by
  90 pixels, the challenge masks are round).
- The hero's figure on the map is a part of the party token's rig that its unit's `UnitOnMap` names
  (`Asst_Party_Gerald`, ...); a name the token hasn't leaves the token's own figure, with a warning.
  `Asst_MapMiniPortrait<heroId>` is drawn instead, standing where the figures stand, a pixel of it for a
  pixel of theirs (theirs are 60 to 120 pixels tall).
- The game's heroes have none of the three new images, so they show as before; a mod can give one of
  them its own (`Asst_MapPortraitGerald`).
- The kit draws a new hero's mini and big portraits and banner from its rig's `Portrait` pose when it
  has no picture for them.

Not covered yet:
- sprites that prefabs reference directly (most UI chrome);
- tk2d sprite sheets;
- asynchronous loads (`LoadAssetAsync`, used for unit prefabs).

## Size and settings

- **A replacement shows at the original's size.** It keeps the original sprite's pivot, and its
  pixels per unit and nine-slice border are scaled by the width ratio. So a portrait drawn at
  twice the resolution looks the same size, only sharper.
- **A new image** has a centred pivot and 100 pixels per unit.
- **An optional settings file** next to the image, with the same name and `.json`, overrides
  these:

  ```json
  { "pixelsPerUnit": 50, "pivot": [0.5, 0], "border": [4, 4, 4, 4] }
  ```

  - `pivot` runs from 0 to 1 (`[0, 0]` is bottom left).
  - `border` is left, bottom, right, top in pixels, for nine-slice UI images.
  - `filter` (content API 3.26): `"point"` draws its pixels sharp, `"smooth"` blends them; without it, as its
    mod says ("Sharp pixels" below).
  - Any other key is an error.

## Animated pictures

Content API 3.30. Where an atlas names a picture (a polaroid's pictures, the atlas's own parts: `atlas-json.md`), it
may be animated: a folder named for the picture, among the mod's images, holding its frames. Since 3.31 so may a
map's scenery and roads (`map-json.md`), which also find a picture in the map's own folder first, and since 3.32
every picture a battlefield names (its background, props, things' looks and scenery, but not its floor images:
`board-json.md`, Pictures), found in the battlefield's own folder first.

```
Mods/my-mod/
  art/camp_fire/0.png ... 5.png     the picture camp_fire, six frames played in a loop
  art/camp_fire/flipbook.json       optional: { "fps": 8, "filter": "point" }
```

- **The folder is the picture.** It is in `art/` or `assets/images/` (any depth, the mod's own or a package's), and
  its name is the picture's name, as a still image's file name is. It holds `0.png` to `<N-1>.png` (leading zeros
  read the same, as the flipbook units' frames), all one size, and no `Stand` folder (that is a flipbook unit). Its
  frames are never pictures of their own, so two animated pictures can both have a `0.png`.
- **Settings, all optional** (`flipbook.json`): `fps`, frames a second (12), and `filter` (`"point"` or `"smooth"`;
  without it, as the mod says: "Sharp pixels"). Any other key is an error.
- A frame missing, two files of one number and frames of different sizes are errors naming them (the content report,
  and the atlas check on the atlas naming it). Where only one picture can show (an adventure's brief and save slot
  falling back to its polaroid's art), its first frame is shown.
- A still picture and an animated one of the same name in one mod are two files with the same name: an error.

## Sharp pixels

Content API 3.26. A picture shown bigger or smaller than it is drawn is blended by default: each screen pixel mixes
the picture's pixels round it, as the game draws its own art. Pixel art drawn one picture pixel to a few screen pixels
then looks soft. `"filter": "point"` draws every picture pixel as a sharp square of its own colour instead;
`"smooth"` keeps the blending. It is read, first found first:

- a picture's own file: a sprite effect's stage (`stages`), its `fx.json`, a `projectile.json`, a particle system
  (or a particle file of layers, for its layers: `particles.md`), a flipbook's `flipbook.json`, an image's settings
  file (`name.json` beside it);
- the mod's `mod.json` `"filter"`, the default of all its pictures (a rig's atlas follows it too);
- else smooth.

So `{"filter": "point"}` in mod.json makes a whole pixel-art mod sharp, and one blended picture in it says
`"smooth"`. A word other than these two is refused, naming both (a look or particle file with it isn't built; a
mod.json's is reported and its pictures drawn smooth). Our bundle's particle pictures (`fx-star`, ...) and a repaint's
game parts keep their own filtering. The pictures are drawn without mipmaps, as before: a sharp picture drawn much
smaller than it is can shimmer as it moves, so draw pixel art near the size it shows at (a whole number of screen
pixels to a picture pixel looks best).

## Sounds

```
Mods/my-mod/
  assets/sounds/button_select.wav                   replaces a shipped sound group's clips
  assets/sounds/myhero/krl_sfx_myHero_attack.1.wav  a new sound group with two variations
  assets/sounds/myhero/krl_sfx_myHero_attack.2.wav
  assets/sounds/myhero/krl_sfx_myHero_attack.json   optional: { "bus": "CharactersVA", "volume": 0.8 }
```

- **Sounds play by MasterAudio sound group name.** That's the name the game passes to
  `MasterAudio.PlaySound`: a unit's `soundConfig` entries, a cinematic's sound, a UI button's.
  Shipped names look like `krl_sfx_combatGerald_attack` and `button_select`. The extracted assets
  keep them: the sound group prefabs in the `sounds` bundle, and the clips in
  `ExportedProject/Assets`.
- **`group.wav` is one clip; `group.1.wav`, `group.2.wav`, ... are variations,** one picked at
  random by the group's own rules. Each file can be a WAV or an OGG (`group.ogg`, `group.2.ogg`).
  Subfolders are free. A group comes whole from the last mod in load order that has any of its
  files; variations from two mods never mix.
- **Replacing a shipped group:** each of its variations plays the mod's clips in turn. It keeps
  the group's volume, pitch randomization, voice limits and bus, so the game's volume sliders
  still apply.
- **A new group** (a name the game doesn't have) is created on first play: 2D, on the bus its
  `group.json` names (`SkillsSoundsFX` by default; also `UISoundsFX`, `UIComicFX`,
  `CharactersVA`), at its `volume` (default 1). Any other key is an error.
- **A modded unit** names its sounds in `soundConfig` as usual and gets them from the mod. Its
  `assetId` (the sound group prefabs to load) can stay empty; a name that isn't in the `sounds`
  bundle only logs a warning now.
- **Format:** WAV, PCM at 8, 16, 24 or 32 bits or 32-bit float, any rate and channel count; or OGG
  Vorbis, any rate and channel count (decoded whole by Unity's own decoder, so a long OGG takes as
  much memory as its WAV would). MP3 isn't read.
- **Timing:** a clip is read when its group first plays (a few ms for a short effect), then kept.
- **Made in the kit**: every sound content plays is a field in its prefab
  (a unit's moments in its Sounds part): drag a sound file of the mod's sources into it, in any
  format Unity imports (WAV, OGG, MP3, AIFF), and ▶ plays it. The first file gives the sound a name
  of its own (the content's id and the moment: `MyKnight_attack`), so it doesn't replace the game's;
  type a name the game has to replace that sound everywhere instead (the field says so). More files
  are variations. Saving the prefab exports them here as above: a WAV the game reads and an OGG as
  they are, anything else as a 16-bit WAV. Don't edit the exported files by hand; one changed by
  hand is kept, and the export says so, until it's written over. A sound of the mod's own folds out
  its **Volume slider** (Effects, Voices, Interface, Comics: the buses above) and **Volume**, saved
  as its `group.json` when not the defaults (AB21); one replacing a game sound keeps the game's. The
  field's ▾ suggests the game's sound groups too, and a field naming one without files plays the
  game's clips with ▶. A sound several pieces of content play, or one of the game's replaced on its
  own (a button's, the map's), is a **Sound group** prefab (Assets > Create > LoKR > Sound group:
  Empty, Example, or one of the game's from the Templates window's Sounds side), which exports the
  same way.
- **Music** isn't a sound group: it has its own folder (below).

## Music

```
Mods/my-mod/
  assets/music/krl_music_map_forest.ogg      replaces the forest map's song wherever it plays
  assets/music/my_boss_theme.ogg             a track of the mod's own, played by name
```

- **A track is a file under `assets/music/`** (or a `music/` folder at the mod's root or in a
  package), WAV or OGG as for sounds, named for the track: its file name without the extension.
  Subfolders are free. A track comes from the last mod in load order that has it.
- **Same name as one of the game's songs: it replaces that song** wherever a playlist plays it,
  keeping the song's volume and looping. The game's songs: `krl_music_main_menu`,
  `krl_music_atlas`, `krl_music_metagame`, the maps' (`krl_music_map_forest`, `_mountain`,
  `_silveroak`, `_wasteland`, `_tutorial`), the fights' (`krl_music_combat_<region>_outside`,
  `_inside` and `_bossfight` for forest, mountain, silveroak and wasteland,
  `krl_music_combat_wasteland_bossfight_phase1` to `phase3`, `krl_music_combat_tutorial`,
  `krl_music_combat_quick_play_arena_1` to `3`, `krl_music_combat_win_bossfight`) and the comics'
  (`krl_music_comic_forest`, `krl_music_comic_post_credits`).
- **A new name is a track of the mod's own,** played by name: the cinematic step
  `"PlayMusic": "my_boss_theme"` (in an encounter's `init`, the music the fight starts with; in any
  later event, at once) plays it, looping. The step plays the game's songs by name too, any of
  them (AB15: also those of a music prefab the scene hasn't loaded). What it changes lasts as long
  as its scene: a fight's track ends with the fight (`encounter-json.md`, Camera and music).
- **OGG keeps music small;** a track is read whole when it first plays.
- **Made in the kit**: a music field (`KitMusic`) takes a music file of the
  mod's sources and ▶ plays it; saving its prefab exports it here. It suggests the game's songs by
  name and ▶ plays the one named (AB15); an encounter's `PlayMusic` step has one.

## Every sound the game plays

Measured 2026-11-16. Every sound below but music and the splash screen's plays
through MasterAudio by sound group name, so a mod's file of that name (`assets/sounds/<name>.wav`)
replaces it everywhere it plays; where content names the sound in a data field, a new name plus the
mod's file gives that content a sound of its own. Any of the game's sounds plays wherever content
names it (2026-11-16, the Lab's row CL45): when no prefab in the scene holds its group (an effect of
a hero who isn't in the fight, reused by a mod's hero), the game loads the prefab that holds it
(`balance/sounds/soundgroups.json`, the game's index of its sound group prefabs).

| Where | The sound is named by | Content's own sound |
|---|---|---|
| Unit events | the unit's `soundConfig.sounds`, by moment: `receiveDamage`, `receiveArmorDamage`, `death`, `walk` (default `krl_sfx_combatGeneric_softFootsteps_dirt`), `startTurn`, `selectHero` (hero room, team), `promote`, `victory`, `finalDeath`, `step`; and any moment an ability's `PlaySound` with `Unit` or an encounter's `PlayUnitSound` names (`useSkill`, `defeat` are never played) | a new name in the moment (a unit's patch adds a moment a shipped unit lacks); in the kit, a file beside the moment |
| Abilities | `"PlaySound": {"Sound": "#name"}` (with `"Unit"`, a moment of the unit's `soundConfig`), `"StopSound"`; knockback plays `krl_sfx_combatGeneric_knockback` | a new name in `Sound`; in the kit, the PlaySound action's Sound field (a game sound, or files dragged in) |
| Effects | an FXMega action's `soundId` (on its create event, stopped on its remove event; on a unit, first looked up as a moment of the unit's `soundConfig`); a mod effect's `fx.json` `soundId` | a new name in `soundId`; in the kit, a sprite effect's Sound field |
| Animation frames | no event plays a sound itself: an effect's `createEvent` with its `soundId` does | an effect on the event |
| Fights | encounter steps: `PlaySound`, `PlayUnitSound`, `PlayLoopableSound` / `StopLoopableSound`; the fight's signs: `krl_sfx_combatGeneric_shieldsClash`, `_victoryTrumpets`, `_defeatSound`; the HUD's hex selection (`_hexSelect`, `_hexSelectError`), heals and bleeds (`_receiveHeal`, `_bleedEffect`), the end-turn and skill buttons, `krl_sfx_genericCombat_epicPopup`, Krum's crowd (`krl_sfx_combatKrum_crowdCheer`) | a new name in a step |
| The adventure map | `krl_sfx_mapGeneric_*` in code (nodes, the party walking, ambushes, the hero bar, stars, inventory, rewards, skills); the maps' scenery (`krl_sfx_mapForest_ambient_*`, touches on props: 186 calls, 34 names in the map prefabs) | replaced only (a map's scenery is its base map's) |
| The atlas, hero room, unlocks, achievements | `krl_sfx_mapGeneric_*` (`padUnlock_v1`, `adventureUnlock`, `heroUnlock`, `heroPromote`, `skillPulsePH`, `rewardIcon`, ...), `krl_sfx_achievement_showNotification` | replaced only |
| Dialogs | `krl_sfx_mapGeneric_openBook`, `_openBookAnswer`, `_rewardIcon`; fight balloons name none (their assets' sounds are empty) | replaced only |
| Dice | `krl_sfx_mapGeneric_rollingDice`, `_success`, `_failure` | replaced only |
| Stores | `krl_sfx_mapGeneric_openWoodPanel`, `_loot`, `_storePurchase_op1_v1`, and the buttons' | replaced only |
| UI buttons | MasterAudio's EventSounds on the screens' prefabs (553 components, 20 names: `krl_sfx_mapGeneric_metalButtonPress`, `_metalButtonBack`, `_tooltipSlide`, `_skillIcon`, ...); `button_select` (focus, the options' volume preview) | replaced only |
| Comics, victory and defeat | `krl_sfx_mapGeneric_comicNext`, `_comicSkip`; `krl_sfx_victoryScreen_victory`, `_defeat`, the hero's `victory` moment, the progress bar's `krl_sfx_bar_charging` | replaced only |
| Music | playlist songs by name (Music above): the menu's, the atlas', the maps' (their prefabs), the fights' (an encounter's `InstantiateDynamicSoundGroup` init step names its music prefab), the comics', victory and credits | a track of its own, played by `PlayMusic` |
| The splash screen | the studio's video and logo sound, Unity's own components, not MasterAudio | not replaceable |

Found while listing: three of the game's effects (`GeraldMartyrsPrayerHitFXMega`, `RuptureHitFXMega`,
`WulfRuptureHitFXMega`) name `krl_sfx_combatGeneric_fleshCut ` with a space at its end, which matches no
sound group, so they were silent in the shipped game. Fixed (AB20, 2026-11-16): an effect plays its
sound by its name without the spaces around it (`FXMegaComponentAction.SoundGroup`), so they play
the flesh-cut sound, and a mod replacing `krl_sfx_combatGeneric_fleshCut` reaches them too.

## Rigs

```
Mods/my-mod/
  assets/units/ExoSkeletonMyHero_MetaDataAsset/rig.json        the rig, named after its folder
  assets/units/ExoSkeletonMyHero_MetaDataAsset/sprites/head.png  one PNG per part (any subfolder)
  assets/units/ExoSkeletonMyHero_MetaDataAsset/sprites/body.png
```

- **A rig is a folder under `assets/units/` with a `rig.json`.** Its name is the folder's name,
  and a unit uses it through its `MetaExo` (unit definitions). Named like a shipped rig, e.g.
  `ExoSkeletonHumanGeraldLightSeeker_MetaDataAsset`, it replaces it.
- **Made in the kit**: a rig prefab in the mod's sources (a folder of its own,
  `source/rigs/<rig>/`, with its controller, clips and images) is baked into this folder whenever
  anything in its folder is saved: `rig.json` and one image per part, named after the part. Don't
  edit the baked files by hand; the kit keeps a file changed by hand and stops exporting the rig
  until it's written over from the rig's inspector.
- **It's used everywhere the game draws that rig:**
  - every hero UI that draws it: map, hero bar, portraits, stores, rewards, dialogs, victory
    progress;
  - in combat, the unit's view. The unit's `Model` prefab is the template, keeping its
    components, attach points and effects, and the rig is swapped in (`UnitViewManager.UseModRig`).
    So a new unit's `Model` must name a shipped unit prefab.
- **Files:**
  - `rig.json` is the format the game's `ExoSkeletonDataAsset.ReloadData` reads: `parts` (name,
    offsetX, offsetY) and `animations` (name, frames with duration, parts with a 6-number matrix
    and optional alpha, events, attachPoints), plus optional `partScaleCompensation` and
    `pixelsToUnits` (default 100, as every shipped rig).
  - Every PNG in the folder is a part image, named after its part. A `#` prefix is ignored, as the
    game does (`001#head.png` is `head`).
  - The images are packed into one atlas, since the renderer draws a whole rig from one texture.
- **Animations:**
  - every rig needs `Stand` (the loader refuses one without; 30 of the game's own 155 rigs, props
    and summons such as the spiker floor's, have none, so they can't be replaced as they are);
  - a hero's rig also needs `Portrait` or `StandStatic` for the map UI (without one, it loads
    with a warning);
  - combat plays the names its unit's animation controllers ask for (`Attack0`, `Attack45`, ...,
    `SpellCastA`, `TakeDamage`, `Death`, `Walk`, `Run` and so on), and waits for the
    `AbilityAction` and `AbilityEnd` events in attacks;
  - a missing `Speak` (map cinematics) plays `Stand`.
- **Headless fights** (tests, `check-content`) time a unit with a mod rig by that rig. Its
  timelines are extracted from the template prefab with the mod rig swapped in
  (`UnitAnimationTimelines.For`), not read from the exported file, so they match the scene.
- **The prototype's placeholder rig** (one `body` part, every animation the game uses) is the
  test fixture, and a working starting point:
  `TestFixtures/ModsAssets/portraits/assets/units/ExoSkeletonHumanGeraldLightSeeker_MetaDataAsset`.

## Repainting a game rig

```
Mods/my-mod/
  assets/units/MyKnightBody/repaint.json        the repaint: which game rig it borrows
  assets/units/MyKnightBody/Asst_Head01.png     the parts it paints, named after the rig's parts
  assets/units/MyKnightBody/Asst_Body.png
```

- **A repaint keeps every animation of a game rig and draws some of its parts with the mod's
  pictures.** A folder under `assets/units/` (or `rig/`) with a `repaint.json` is one; its name is
  the folder's, and a unit uses it through its `MetaExo` (its `Model` names the shipped unit whose
  view draws it), as any rig. Named like a shipped rig (Gerald's `MetaExo`,
  `ExoSkeletonHumanGeraldLightSeeker_MetaDataAsset`), it replaces that rig everywhere.
- **`repaint.json`:**

  ```json
  { "rig": "ExoSkeletonHumanGeraldLightSeekerDataAsset",
    "parts": { "Asst_Head01": { "rect": [-4, -6, 72, 80] } } }
  ```

  - `rig` (needed): the game rig whose motion it borrows: its parts' places, every animation, their
    events and attach points, exactly the game's. Name the rig of the unit's **view** (the one its
    `Model` prefab draws, in the `stuff` bundle; Gerald's is
    `ExoSkeletonHumanGeraldLightSeekerDataAsset`), which has every animation a fight plays and the
    menus' too (`Portrait`, `StandStatic`). A hero's `MetaExo` rig (in the `units` bundle) has only
    the menus' few animations; borrowing one is a warning, since a fight plays others.
  - `parts` (optional): a part's picture placed other than over the game's (`rect`, below).
  - Any other key is an error.
- **Pictures:** each PNG (or JPEG) in the folder, any subfolder, is the picture of the part it is
  named after (any case; a `#` prefix is ignored, as the game finds parts). The parts without a
  picture are the game's own: their pixels are read from the player's game when the rig is built
  (its atlas read back through the GPU, as the shipped atlases are compressed), never from the mod,
  so a repaint carries only the parts it paints.
- **How a picture is placed:**
  - by default it covers the game part's rectangle exactly: the same place, pivot and size on
    screen, whatever its own size, so a picture drawn at twice the game's resolution is only sharper,
    and the part moves, turns and fades in every frame as the game's did;
  - `rect: [left, top, width, height]`, in the game picture's own pixels (its rectangle on the
    game's atlas) from its top left, places it elsewhere: a hat grown 4 pixels each side and 6 up is
    `[-4, -6, W + 8, H + 10]` for a game picture W by H. The picture is stretched over that rectangle.
  - Mod Studio's "Repaint a game body" writes the pictures and rects (a layer painted past the game's
    picture grows its rect).
- **Everything else stays the game's:** the triangles, draw order, colours, alpha and the rig's scale.
  All pictures and the game's atlas go in one atlas (4096 pixels a side at full size; past it, an
  error).
- **Headless fights** time it by the borrowed rig's animations, which are the game's.
- **With a unit variant** (`variants.md`): a variant changes a whole unit view (its `kind`: hue, tint, size, or
  one texture of the same layout as the game's atlas); a repaint changes parts of a rig (its `MetaExo`). A unit can
  have both: the repaint is swapped into the variant's view and the variant's look applies to it (its size and tint,
  and its hue as a recoloured copy of the repaint's own atlas, painted parts included). A variant's `texture` and
  `textures` name the game's atlas, so they don't apply to a repaint's.
- **Not covered:** a repaint of a mod's own rig (`rig` names the game's only); the Steam game's
  loader: its project lists `ModRepaints.cs` beside `ModAssets.cs`, but repaints aren't tried in the
  Steam game yet (the moddable game only).
- **Tests:** `ModRepaintsTests` (EditMode: Gerald's rig repainted, its pictures in place, the rest the
  game's pixels, a new name, broken repaints) and `ModRepaintPlayTests` (PlayMode: a fight with
  Gerald repainted plays his animations with it to its third round), with mods made in a temporary
  folder from our own flat-coloured pictures.

## Flipbook units

```
Mods/my-mod/
  assets/units/MyBlob/Stand/0.png ... 3.png     one folder per animation, named as the game plays it
  assets/units/MyBlob/Attack/0.png ... 5.png    its frames, 0 to N-1, played in order
  assets/units/MyBlob/flipbook.json             optional settings
```

- **A flipbook is a rig made of whole frames**, for characters drawn frame by frame in any tool
  rather than as limbs. A folder under `assets/units/` holding a `Stand/` folder of
  numbered frames is one; its name is the folder's, and a unit uses it through its `MetaExo` as any
  rig (`Model` names the shipped unit whose view it's drawn in).
- **Frames:** an animation's folder holds `0.png` to `<N-1>.png`; leading zeros read the same
  (`07.png` is frame 7). A gap, two files of one number, or frames of different sizes are errors
  naming them. Frames face right, as the game's rigs do (the game mirrors units toward their
  targets). Each frame is trimmed of its empty border and a frame drawn again is stored once, so
  only distinct pixels count toward the one atlas a rig is drawn from (4096 pixels a side at full
  size; past it, an error).
- **Settings, all optional** (`flipbook.json`): `fps` (12), `pixelsPerUnit` (100), `pivot` ([0.5,
  0], the frame's bottom centre: the unit's feet), `attachPoints` (`{"Head": [0.5, 0.85], ...}`;
  by default Base at the feet, Chest at 45% of the height, Head at 85%, CastPoint ahead at 75% of
  the width and 55% of the height), `filter` (`"point"`: its pixels drawn sharp, for pixel art;
  `"smooth"` blends them; without it, as its mod's `mod.json` says, else smooth: "Sharp pixels"), and per animation `fps` and `events`
  (`{"animations": {"Attack": {"events": {"AbilityAction": 3}}}}`, a frame or a list of frames;
  given, they replace the defaults). Pivot and attach points are fractions of the frame from its
  bottom left.
- **Default events:** an animation the game loops (Stand, Idle, Walk, Run, Angry, Crippled,
  Victory, Frozen, Fear, Vanilla, StandStatic, Portrait and the portraits' own poses) fires none; any other starts with
  `AbilityStart` and ends with `AbilityEnd` (the fight waits for its end), and an attack or cast
  (not TakeDamage, Death, Dodge, Speak, Spawn, a teleport or Enraged) fires `AbilityAction`, which
  its damage lands on, on its middle frame.
- **One frame is enough:** an attack or cast drawn as one picture plays as that picture twice for the
  same time, its hit and end on the second, so the fight hears them (the game's animator fires a clip's
  first frame's events as it starts it).
- **Missing animations fall back:** each animation the game's unit views play that the flipbook
  lacks plays the nearest it has, with its own default events: an angled attack (`Attack45`) its
  `Attack`, an angled special attack its `SpecialAttack`, `SpecialAttack` and `SpellCastA` `Attack`,
  another cast `SpellCastA`, `Run` `Walk`, `Death02` `Death`, anything else `Stand`. A view's own name for
  one of its main actions plays as that action (`ModFlipbooks.StandsFor`, 2026-12-26: Asra's and the Dwarf's views
  attack as `AttackH`, `AttackDown`, `AttackDD`, `AttackDU` and `AttackUp`, so they play `Attack`; a prop's
  `IdleBase` plays `Idle`, looping; a wall's `TakeDamage01` plays `TakeDamage`), measured on the controllers of the
  game's animation timelines, so a mod character with its own art attacks, idles and dies on any of the game's
  views. So does a view's name for one of its abilities' own moves (2026-12-26, A5-02: every Exo controller's sequence
  of the timelines now): Asra's `AttackMelee` (Spider Bite, Shiv, Hit 'n' Run) and Regson's `Uppercut` play `Attack`,
  Gerald's `SpecialAttackA` to `C` `SpecialAttack`, Bruxa's `VoodooRitual`, Tesla's `ChainLighting` and the
  Sorceress's `Trebuchet` `SpellCastA`, the Barbarian's landing `JumpIn` `TeleportIn`, Regson's `EldritchFuryLoop`
  stance `Idle`. Each stands in for the main animation whose default events are the ones the game's own sequence
  fires (a hit only where it hits; none for a stance), so an ability waits for nothing that never comes and a move
  played in passing (Regson's `LaungeOut`) doesn't hit twice; before, a flipbook on such a view stood for them (or,
  played in passing, threw). A short warning
  counts them and names only those the abilities of its units (the units whose `MetaExo` it is) play, each ability
  with what of its own it plays instead (`Spider Bite, Shiv and Hit 'n' Run play its Attack (it has no
  AttackMelee)`), and an ability's animation neither it nor its unit's view has (a mod's own name: the unit stands for
  it, `Moon Slam: the unit stands for it (neither it nor its view OrcWarrior has a MoonSlam)`, below); the game log
  lists them all (2026-12-24, play test N7). Since 2026-12-28 (F1a) the warning reads its units' views
  (`GameParts.ViewAnimations`, their exported timelines): what it names is what plays. It counts as one of the
  mod's warnings (developer mode's `mods: 0 errors, 1 warning`) only when it names such an ability; with every
  animation its units' abilities play drawn (`its abilities' animations are all drawn`), the rest playing the nearest
  as meant, the same line is a note in the game log, not counted (2026-12-30: Mod Studio's Proto Blade Example showed
  "1 warning" for it). So a folder
  with only `Stand/` already works, and `Stand` is all a flipbook needs.
- **A mod body's own animations on a game view** (F1a, 2026-12-28; a test mod's hero, a flipbook on Gerald's
  view, stood for the Arcane Ray and its ray left at once, as Gerald's view has `SpecialAttackA` to `C` and no
  `SpecialAttack`): when a mod's rig, flipbook or repaint goes onto a view, the view gets a controller for each
  animation the game asks (`ModViewAnimations.Asked`: the names the game's views play, `ModFlipbooks.Played`, the
  still pose `IdleStatic`, and every ability's `AnimationID` read, the game's and the mods') that the body has and the
  view has no controller of that name for. It plays the body's animation of that name (for a flipbook, drawn or
  falling back as above), made like the view's controller of the animation it stands in for (`StandsFor`, then the
  fallbacks: Gerald's `Attack` for `SpecialAttack`, his `SpellCastA` for `SpellCastC`; its angles the body's of the
  same names, looping only for an animation the game loops), and the headless fight times it the same way
  (`AnimationTimelineExtractor`), so the ability plays the body's animation and its effects and shots follow its
  events: that hero's Arcane Ray plays its `SpecialAttack` (its `Attack`'s frames, none being drawn) and the ray leaves
  on its `AbilityAction` from its cast point. So any of the game's abilities plays on a mod body whatever its view, from
  an animation of the body named as the ability's `AnimationID`. A view's own controllers are never replaced (Gerald's
  `SpecialAttackA` still plays the body's `SpecialAttackA`), a game view with its own rig gets none (the game's units
  are unchanged), and the controllers go when the body is swapped in place (`UnitViewRefresh.SwapRig`). A rig
  (`rig.json`) or repaint none of whose units' views can play one of their abilities' animations is warned of at load
  (`ModFlipbooks.StandsWarning`: `Abyssal Blast: the unit stands for it (neither it nor its view
  HumanGeraldLightSeeker has a SpellCastC)`). Not in the Steam game's loader (its views keep their own controllers).
  Since F1b (2026-12-28) the list also holds the names an ability's steps play on a unit by a name written out
  (`PlayActivityAnimation`'s `Animation`: the game's Bloom, Spawn, CloneSpawn; `ModViewAnimations.StepAnimations`) and
  those its modifiers put in place of Idle (`AnimationOverride`: Alert, Spent, SummonCasting;
  `OverrideAnimations`), so a mod body drawing them plays them on a view without them: a step's made like the view's
  animation it stands in for (Bloom like its SpellCastA), an override's like its Idle, looping. A name worked out in
  the fight (`%anim`) or a switched-off step isn't asked.
- **An ability's animation the unit's view hasn't** (AB11q): the animations a unit can play are its
  view's, its kind's (`Model`), with a mod body's own its view lacks (above): the arcane mage's are Angry, Attack, Crippled,
  Death, Dodge, Fear, Frozen, Idle, IdleStatic, Run, Speak, SpecialAttack, SpellCastA, SpellCastB,
  TakeDamage, Victory and Walk. An ability naming one its unit's view hasn't is still used: the
  unit stands (Idle, else IdleStatic, Stand or StandStatic) and the ability's action and end
  follow at once, as for `NOANIMATION`, with a warning once per kind and animation. The kit's
  unit and ability checks say so before you play, listing the view's animations. The same goes for
  an animation an ability's step plays on a unit (`PlayActivityAnimation`, as the game's Bloom asks
  the unit it blooms for `Bloom`): one its view hasn't ends at once, its `AbilityAction` and
  `AbilityEnd` handed to the step's events, with the warning (2026-12-24, play test N2: the fight
  waited for it for good). Since 2026-12-28 (fix23, play test: the Arcane Ray on a test mod's hero, a flipbook on Gerald's
  view, which has no `SpecialAttack`) the unit's effects get that animation's `AbilityStart`, `AbilityAction` and
  `AbilityEnd` too, so the ability's cast effect (`CastFXId`) shows at the cast point with its action and ends with it;
  before, it waited on the unit and showed on its next animation that fires `AbilityStart` (every hurt does) and
  stayed. Any ability's cast effect whose finish event the body never fired (a rig without the ability's events, an
  effect with no finish event) ends with the ability: it shows nothing later, and its parts still waiting for their
  remove event stop (`UnitViewComponent.EndCastEffects`, `FXMegaComponent.EndWithAbility`).
- **An ability's attach point the body lacks** (fix23, 2026-12-28): `unitPosition(%SOURCE, #RayPoint)` (the Arcane
  Mage's own point) on a body without it is the body's `CastPoint`, else its `Chest`, else its feet, with a warning
  once per kind, body and point (`Unit.GetAbilityAttachPoint`); so a game ability on a mod character, or given in the
  developer menu, starts from where the unit casts. `Base`, `Chest`, `Head` and `CastPoint` a body lacks keep the feet,
  as the game always placed them.
- **Imported in the kit**: frames drawn in any program, a folder for each
  animation (`idle/`, `walk/`, `attack/`, `hurt/`, `die/`, ...: named as the game plays it, case,
  spaces and marks aside, or by those usual names; the images in each in number order, `frame2`
  before `frame10`), or one folder of frames for one animation. On a unit, Import flipbook... in its
  inspector (by its rig buttons) picks the folder with Unity's folder picker and asks only the frames
  a second; the frames are copied into its own flipbook rig in the mod's sources (made when it has
  none), all one size, on their feet, sized to the game's heroes, with its attach points and the
  default events above, and exported. Assets > Create > LoKR > Flipbook character > From a folder of
  frames... makes a new character of them (the Example's stats and attack). Importing again from the
  folder updates the frames and keeps the events you added in the Animation window.
- **Made in the kit**: a flipbook rig is a rig prefab of one part whose
  sprite each clip swaps frame by frame, a clip per animation at its frames a second with the events
  above. Frames from anywhere come in with Import flipbook... or From a folder of frames... (above);
  a mod's flipbook folder already in this format (`assets/units/<name>/`, its `flipbook.json` and
  events kept) becomes one with the Mods window's Make prefabs of its rigs, units, ... (or the
  kit's Import...). Edit the clips in the Animation window
  (which frame each one shows, the events). Saving anything in the rig's folder exports it into
  `assets/units/<name>/` in the format above: each frame's image as its file, and a
  `flipbook.json` that names every animation's events. As with any rig the kit bakes, a file
  changed by hand is kept until it's written over from the rig's inspector. To start from frames
  that already work, make a unit from the kit's Example flipbook character (Assets > Create > LoKR >
  Flipbook character > Example, or the Templates window): it gets a copy of the kit's drawn blob of
  its own, frames to draw over; the Empty one has the animations with no frames, to key your own.

## Sprite effects and projectiles

```
Mods/my-mod/
  assets/scenario/MySpark/fx.json             a sprite effect named MySpark
  assets/scenario/MySpark/spark_1.png         its frames, in file name order
  assets/scenario/MySpark/spark_2.png
  assets/scenario/MyBolt/projectile.json      a projectile named MyBolt
  assets/scenario/MyBolt/bolt.png             its image (or frames)
```

Abilities name effects and projectiles as they name the shipped ones: an `AttachEffect` or
cast effect names an FXMega, and a projectile action names a projectile kind. A mod effect's name
needs no "Mega" in it, though the game's own effects have one. A mod one with a
shipped name replaces it.

- **A sprite effect** is built as an FXMega, the prototype's design plus frame animation:
  - its frames are shown at an attach point;
  - it's created on `createEvent` (default `start`) and `castCreateEvent` (default
    `AbilityAction`), removed on `removeEvent`, and done on `finishEvent` (both default
    `AbilityEnd`);
  - it animates at `fps` (default 12) for `duration` seconds (default: frames / fps, or 0.6
    for one image), looping if `loops`.

  `fx.json` settings, all optional: `attachPoint` (default `Chest`; a leading `#` is dropped),
  `detached`, `duration`, `loops`, `fps`, `pixelsPerUnit` (default 100), `sortingOrder`
  (default 20: in front of the unit it is on, "Draw order" below), `createEvent`, `castCreateEvent`, `removeEvent`, `finishEvent`, `soundId`, `shader` (a shader
  preset, building blocks or a bundle's shader its sprites draw with: `shader-presets.md`), `particles` (a particle effect's name, or a list of them,
  shown with the frames at the same attach point and events: `particles.md`), `shake` and `holdsTurn` (below),
  `stages` (below), `filter` (`"point"` or `"smooth"`: "Sharp pixels"; without it, as its mod says).
  - A looping effect ends once its `removeEvent` comes (before 2026-12-28 its last frame stayed on the unit).
- **Draw order** (`"sortingOrder"`, content API 3.25): where a part draws among the board's units. The game draws its
  units by depth, one lower on the screen (nearer the camera) over one further up, and its own effects' parts at the
  depth of the unit they are on. A mod's part does the same: a draw order from -999 to 999 says how far in front of
  or behind the unit it is on it draws, at that unit's depth (`EffectDepth`):
  - **0 and up: in front of it**, over it and over the units further back, under the units nearer the camera
    (a slash, a burst, the front half of an aura);
  - **below 0: behind it**, under it and under the units nearer the camera, over the units further back (wings, a
    halo, the back half of an aura);
  - among one effect's own parts (and a particle file's systems) **higher draws over lower**, so an effect's numbers
    keep their order. Before 3.25 the number was a place for the whole board: 20 drew over every unit on the board,
    -20 under every unit, whatever their depth (an ally standing in front of a hero was covered by the hero's aura).
  - **What it is on**: a part of an effect on a unit (`AttachEffect` on a unit, a cast effect, a hit's) draws at
    that unit's depth and follows it; an effect put on a place (`AttachEffect` on a hex, `AddFxToPosition`) at the
    depth a unit standing there would have. An area spread over several hexes is one effect put on one unit or
    place, so it draws at that depth, its centre's: the units nearer the camera than the centre cover it, the units
    further back are covered. A `detached` part keeps the depth it started at.
  - **Over or under every unit: 1000 and up, -1000 and down.** A part this far from 0 keeps the old meaning, a place
    for the whole board: 1000 and up draws over every unit (a flash, a screen warp, a full-screen frame), -1000 and
    down under every unit (a dim of the battlefield, a scorch mark, ice or a ring lying on the ground wider than the
    unit's hex, so units standing on it further back aren't covered), still over the board's floor, which the game
    draws first. Their order among themselves still counts (-1040 under -1030). A particle system on another
    sorting layer (`renderer.sortingLayer`) keeps it too.
  - **A projectile in flight** draws as its template, a game projectile, does (`ProjectileViewComponent`: most fly over
    every unit, on the game's bullets layer, a few at the depth of where they are over the board, their shadows on the
    ground; the pieces of one in their own order, the particle effects it flies with among them), and a variant of a
    game effect (`variants/`) as the game's effect does: their draw orders aren't changed by this. What a projectile
    starts on its target (a hit's effect) is an effect on that unit or place, drawn by depth.
  - The `warp` shader preset bends what is drawn before it (`shader-presets.md`): now what is behind its part by
    depth (its unit and the units further back, for a front part), not every part with a lower number.
  - Mod Studio's stages draw with the game's code, so they show the same; its **Draw order** box says what the number
    means.
- **Camera shake** (`"shake"`, content API 3.21): `true` shakes the fight's camera as the game's own effects do
  (`FXMegaShakeCamera`: a unit sideways and a fifth of one up and down, 0.3 s) when the frames show;
  `{ "strength": 0.5, "length": 0.2 }` shakes it that share of the game's strength (at most 5) for that many seconds
  (at most 10), either left out being the game's. A shake already going isn't shaken over. A particle file's
  `"shake"` is the same (`particles.md`), and a projectile's shakes as it is thrown.
- **The fight waits for it** (`"holdsTurn"`, 3.21): `true` gives the effect's parts the game's turn ticker
  (`TurnActionTickerComponent`, as the game's hit, heal and status effects have): while one plays, the fight's turn
  doesn't move on (the next unit doesn't act), at most 10 s; a number of seconds (at most 10) sets another most.
  Without it the fight goes on while the effect plays, as before.
- **Stages** (`"stages"`, 3.21): an effect made of several parts, each with its own frames or particles, point,
  sound and moments, as the game's own effects are (`FXMegaComponent`'s actions). The Arcane Mage's cast glow is
  a charge at its cast point from the cast's start until it strikes, with its charging sound, then a release from
  the strike on with another:

  ```
  assets/scenario/ArcaneGlow/fx.json
  assets/scenario/ArcaneGlow/charge/charge_1.png ...   the charge's frames
  assets/scenario/ArcaneGlow/release/release_1.png ... the release's frames
  ```

  ```json
  {
  	"attachPoint": "CastPoint",
  	"stages": [
  		{ "name": "charge", "frames": "charge", "castCreateEvent": "AbilityStart", "removeEvent": "AbilityAction",
  		  "loops": true, "soundId": "krl_sfx_combatArcaneMage_spellCharge" },
  		{ "name": "release", "frames": "release", "castCreateEvent": "AbilityAction", "removeEvent": "AbilityEnd",
  		  "soundId": "krl_sfx_combatArcaneMage_arcaneRay_loopStart", "shake": true }
  	]
  }
  ```

  - Each stage is one part. `frames` names a folder of its frames inside the effect's folder (its images in file
    name order); `particles` a particle effect (or a list) shown at the stage's point and moments. A stage with
    neither shows nothing but still plays its `soundId` and its `shake` on its moment.
  - A stage's settings are the one-part file's: `attachPoint`, `detached`, `duration`, `loops`, `fps`,
    `pixelsPerUnit`, `sortingOrder`, `createEvent`, `castCreateEvent`, `removeEvent`, `soundId`, `shader`,
    `particles`, `shake`, `holdsTurn`, `filter`, and `name` (for the error messages and Mod Studio) and `delay`. A setting a
    stage leaves out is the file's own (so `"attachPoint": "CastPoint"` beside `stages` puts every stage there),
    else the game's default. The file's own level also holds `finishEvent` (default `AbilityEnd`): when the game
    counts the effect as done.
  - **Starting**: on `createEvent` (default `start`: an effect put on a unit or a place, a hit's) and on
    `castCreateEvent` (default `AbilityAction`: a cast effect's moment, its caster's animation event:
    `AbilityStart`, `AbilityAction`, `AbilityEnd` or an event of the body's own); `""` leaves one out. `delay`
    shows it that many seconds after its event (at most 10), its sound then too.
  - **Stopping**: on `removeEvent` (default `AbilityEnd`; the game's `stop` takes an independent effect off).
    `""` gives it none: it plays its own time (its frames once, or `duration` seconds) and ends. Frames that
    `loops` repeat until it stops; with no `removeEvent` they repeat for its `duration`. A stage that loops with
    neither would never end, so it is refused.
  - A cast effect's stage still waiting for a moment the body never gives (an event of its own a body lacks) stops
    when the ability ends, as a one-part cast effect does (fix23).
  - `shake` on a stage shakes as that stage shows; `holdsTurn` holds the turn while its parts play.
- **A projectile** is a copy of a shipped projectile, its `template`. The template supplies the
  motion (parabola, timed or force), trail and components; the mod supplies the image, or frames
  played at `fps`.
  - The frames go on the template's flying picture only (what its `projectileTransform` holds; the
    whole template without one), so a shadow beside it stays the template's. Where a rig or mesh
    draws that picture (the troll axes), the rig is switched off and one sprite takes its place on
    the part the template spins, in its sorting: the mod's art spins and arcs as the axe did, with
    the template's trail (2026-12-24).
  - `trail` says what becomes of the template's particles (2026-12-24, re-play finding N1): `own` (the
    default) has the particles that draw a picture of the template itself (the troll axes' and
    shieldarang's ghost copies, the barbarian's roll, the bruxa's skull, the grase bomb, or any particle
    drawing one of the template's own flying sprites) draw the mod's first frame instead, in the frame's
    own colours with the particles' fade, so the art leaves a trail of itself; the template's other
    particles (glows, sparks, smoke) stay. `template` keeps every particle as the template has it (the
    ghost axes too); `none` leaves all the template's particles out. Any other value is refused, as an
    unknown setting is. A variant of the projectile has its base's trail.
  - The template defaults to the projectile itself when it replaces a shipped one, otherwise to
    `SimpleArrowProjectile`.
  - Headless fights fly it with the template's motion entry, so headless and scene match.
  - `projectile.json` settings: `template`, `pixelsPerUnit`, `fps`, `shader` (`shader-presets.md`),
    `trail` (`own`, `template` or `none`), `shake`, `filter` ("Sharp pixels"), and its kinds (below): `particles`,
    `ray`, `lightning`, `start`, `end`, `copies`.
  - **The template's copies** (`"copies"`, content API 3.22): where the template draws its picture several times
    (the arcane magic missile three times at three sizes, the bull rush's two pictures, the kebab shot's three), the
    frames go on its first sprite only, the others hidden (`"hidden"`, the default since 2026-12-29); `"drawn"` draws
    them on each, as before.
- **Projectile kinds** (content API 3.22, F6): a projectile can be more than frames on its template.
  - **Particles** (`"particles"`: a particle effect's name, or a list, `particles.md`): the mod's particle effects fly
    with the projectile, on the part its picture flies on (with its frames: on the sprite drawing them), started as it
    is thrown; they stop emitting as it lands. A folder with `particles` and **no images** is its particles alone,
    as the game's magic bolt is: the template's picture is hidden and nothing is drawn in its place (with
    `"trail": "none"` the template's own particles are left out too, so only the mod's fly):

    ```
    assets/scenario/MagicBoltProjectile/projectile.json   { "particles": "MySparks", "trail": "none" }
    particles/MySparks.json
    ```

  - **A ray** (`"ray": { ... }`): the frames are a ray's picture, drawn on the game's ray line from where the shot
    starts (the ability's source point, the caster's `RayPoint` or `CastPoint`) to its target, in the picture's own
    colours, for the ray's time; the template must be one of the game's rays (`ArcaneMageRayProjectile`, the default
    when the file names none and replaces none, `TelekinesisRayProjectile`, `BeamEyesRayProjectile`, ...), which gives
    the timing (the rules fly it with the template's motion). A projectile whose template is a ray is a ray even
    without `"ray"` (before 2026-12-29 its frames showed at the caster beside the game's own line). Settings, all
    optional:
    - `width`: the ray's width in the game's units (a hero stands about one tall), at most 20; the template ray's
      when left out. The game's growing beams (the glare tower's super beam) still grow and shrink over it.
    - `scroll`: how many times its picture's length the picture moves along the ray a second, toward the target
      (below 0 back toward the caster); 0, still, when left out. At most 100 either way.
    - `repeats`: `true` repeats the picture along the ray, each copy as long as the picture is for the ray's width
      (as the game's rays tile theirs); `false` (the default) stretches it once from start to target.
    - The frames play at `fps`; `pixelsPerUnit` isn't used (the width is the ray's).
    - The template's own pieces at the ray's ends (the arcane ray's charge glows at its start and its target) are
      left out unless `"trail": "template"`; `"start"` and `"end"` put the mod's own there (below).
  - **A lightning** (`"lightning": { ... }`): a lightning bolt from where the shot starts to its target, as the
    game's chain lightning draws it (`LightningBoltPrefabScript`), in the mod's settings; the template must be one of
    the game's lightnings (`ChainLightningProjectile`, the default). It draws no pictures: images in its folder are
    not used. Settings, all optional (each the template's when left out):
    - `color`: the bolt's colour (`"#ff80c0"`, `particles.md`'s colours); `glowColor`: its glow's.
    - `width`: the bolt's width in the game's units, at most 20.
    - `jitter`: how far it zigzags from a straight line, as a share of its length, 0 to 1 (the game's 0.15; its
      forks' in proportion).
    - The template's charge and end particles are left out unless `"trail": "template"`.
  - **`"start"` and `"end"`** (a particle effect's name, or a list): a ray's or lightning's particle effects at the
    point it starts from and at its target, for as long as it is on, as the game's rays have glows there. On any
    other projectile they are refused (its start moves with it).
  - Refused, with the mod and file: a ray that is a lightning too, `start` or `end` on what is neither, `particles`
    on a ray or lightning (put them at its `start` or `end`), a ray or lightning whose template isn't one (the game's
    are named), a ray without images, a particle effect no loaded mod has, an unknown setting in a `ray` or
    `lightning` (with the closest known), and values out of range.
  - The Arcane Mage's ray in three parts, each the mod's own: the glow on the caster is the ability's cast effect
    (`fx.json` in stages, above), the ray its projectile, the glow on the target its hit effect (or the ray's
    `"end"`):

    ```json
    {
    	"template": "ArcaneMageRayProjectile",
    	"fps": 12,
    	"ray": { "width": 0.4, "scroll": 3, "repeats": true },
    	"start": "MyRayGlow",
    	"end": "MyRayGlow"
    }
    ```
- Effects are presentation only: headless fights don't play them (no FX presenter), so they never
  change a fight's outcome.
- **Particle effects** are files of their own (`particles/<name>.json`, `particles.md`). Changed copies of
  the game's effects and projectiles are variants (`variants/<name>.json`, `variants.md`). A particle effect
  can also come in a `scenario` bundle (`mod-bundles.md`).
- **Not covered:** motion settings of the projectile's own (a bundled projectile flies as its prefab is set
  up), and a ray's or lightning's own timing (the template's).
- **Made in the kit**: start from the kit's Example burst or bolt,
  or an Empty one with no frames yet (Assets > Create > LoKR > Sprite effect or Projectile, or the
  Templates window, Effects), or pick a folder of frames anywhere (Assets > Create > LoKR > Sprite
  effect or Projectile > From a folder of frames..., or Import flipbook... in its inspector: the
  images in number order, copied into its folder's `frames/`; importing again updates them); a
  mod's folders already in `assets/scenario/` become prefabs with the Mods window's Make prefabs of
  its rigs, units, ... (or the kit's Import...). That makes a prefab holding the frames in the order
  they play and the settings; its inspector says what each setting does, and the effect plays (a
  projectile flies on its template) in its scene without Play mode. Saving anything in its folder exports it into
  `assets/scenario/<name>/` in the format above; a setting the game doesn't read stops the export,
  as the game would refuse the folder. A file changed by hand is kept until it's written over from
  the inspector.

## Errors and checks

- **These are reported with the mod and file, and the game keeps its own image:**
  - a file that isn't a PNG or JPEG;
  - a bad settings file;
  - an image outside a bundle folder (`assets/x.png`);
  - a WAV or OGG it can't read (not one, or an unsupported encoding), which is left out of its
    group;
  - a sound group settings file with an unknown key;
  - a rig: a part without a PNG (left out, the rest builds), no `Stand` (refused), no PNGs, or a
    `rig.json` not in its own folder;
  - a repaint: no `rig`, a rig the game hasn't, or an unknown key (refused: the game's rig is
    drawn); pictures named after no part of the rig (listed with the rig's parts), a second picture
    of a part, settings for no part, an unknown part setting or a bad `rect` (left out, the rest
    builds); warnings: no pictures at all (the game's rig as it is), a rect for a part without a
    picture, a menus'-only rig;
  - an effect or projectile: an unknown setting, no images (a projectile of particles alone and a lightning need
    none), or (for a projectile) a template that isn't a shipped projectile, a kind it can't be (a ray or lightning
    whose template isn't one, particles naming no particle effect, `ModProjectileKinds`' refusals above); a staged effect's stage with an unknown setting, a `frames` folder that isn't
    there (or is outside the effect's), frames looping for ever, nothing to show, play or shake; a `delay` outside a
    stage; a `shake` or `holdsTurn` that isn't one;
  - an animated picture's frames: one missing, two of one number, two sizes, or an unknown setting in its
    `flipbook.json`;
  - two files with the same bundle and name in one mod.
- **`tools/check-content.sh --mods DIR`** reads every image (against the loaded bundles, so the
  report tells replacements from additions), every WAV, OGG and sound group settings file, builds every
  rig, and reads every effect's and projectile's settings and frames (and checks a projectile's
  template). It exits 1 on any of these. Warnings, like a rig without `Portrait`, are listed but
  don't fail it.

## How it's built

- **`Model/Content/ModAssets`** indexes each loaded mod's `assets/` folder when first needed,
  and again after `ContentFileSystem.Configure`. It creates each texture and sprite once.
- **`AssetBundleManager.LoadAsset<T>`** asks `ModAssets` first, for `Sprite`, `Texture2D` and
  `Texture`. The bundle's own asset (`LoadCoreAsset`) gives a replacement its size. A mod image
  works even when its bundle isn't loaded.
- **The sprite lists** (`SpriteListAsset`, `MapEventsIcon`, `NamedSpriteListAsset`) ask
  `ModAssets` with the `images` bundle. Their type names and fields can't change (they are
  serialized in the prebuilt bundles); only method bodies changed.
- **Sounds:**
  - `WavFile` reads WAVs; `OggFile` reads OGGs with Unity's own decoder (a local file's
    `UnityWebRequest`, waited for, at most 10 s).
  - `ModAssets.SoundGroupClips` gives a group's clips.
  - `View/Audio/ModSounds` applies them through `MasterAudio.BeforePlaySound`, a hook called
    before MasterAudio looks a group up. It does this once per group instance, as a scene's
    dynamic groups come and go. It replaces clips on every variation object, weighted copies
    included (MasterAudio's own variation list drops repeated names). New groups are built as a
    `DynamicSoundGroup` and created with `MasterAudio.CreateSoundGroup`.
- **Music:**
  - `ModAssets.MusicClip` gives a track's clip (`assets/music/`, the index's last mod).
  - `View/Audio/ModMusic` fills `PlaylistController.SongClip`, a hook asked for the clip of every
    song a playlist plays from a clip: a mod's track of the song's name (its alias, else its song
    name) is played instead.
  - `ModMusic.Play` (the `PlayMusic` step, through `ICinematicPresenter.PlayMusic`; headless it does
    nothing) puts the track first in the playlist `Music`, making the playlist if the scene has none
    yet, so a fight starting its playlist after its init starts with it, and plays it at once when the
    playlist has started. A game's song no loaded playlist has is found in the music prefabs of the
    sounds bundle (`ModMusic.GameSong`, read once, not instantiated). What it changed is undone when
    the scene playing it goes (`ModMusicScene`, an object of that scene: a playlist it made taken
    away, one it changed given its songs back), since MasterAudio outlives scenes.
- **Rigs:**
  - `ModAssets` indexes folders with a `rig.json`, keeping their files out of the image and sound
    index, and builds a rig once: packed atlas, parts without a PNG filtered out before
    `ReloadData` (which would crash on them), `Speak` alias. It is served through
    `AssetBundleManager.LoadAsset<ExoSkeletonDataAsset>`, which `Hero.exoSkeletonDataAsset`
    and `HeroProgressWindow` use.
  - A `repaint.json` folder is built by `ModRepaints`: the game rig (`ModRepaints.GameRig`: the
    `units` bundle, then `stuff`, through `CoreAssets`, so never a mod's), its atlas read back
    (`ModRepaints.ReadBack`; transparent without a graphics device) and packed with the pictures by
    `PackTextures` (refused when it would scale them), each part a full-rectangle sprite whose
    corners its vertices follow (the game part's corners for its own pixels, the picture's rectangle
    for a painted one), the game's animations shared as they are.
  - In combat, `UnitViewManager.InstantiateUnitView` calls `UseModRig` (`ExoSkeletonData.UpdateAsset`,
    then `PreloadAnimationIds` on the view's controllers).
  - `AnimationTimelineExtractor.Extract` takes the rig for the headless timelines.
- **Effects and projectiles:**
  - `ModAssets` indexes `fx.json`/`projectile.json` folders like rigs and checks their settings.
    `TryGetFolder` caches them, because the projectile lookup runs for every shot.
  - `View/Game/FX/ModEffects` builds the prefabs under an inactive holder.
    `View/Game/FX/SpriteFrameAnimation` plays frames.
  - `Model/Content/ModEffectStages` reads and checks a staged `fx.json` (each stage its own settings, else the
    file's) and the `shake` and `holdsTurn` settings; `ModEffects.BuildStagedFx` makes each stage's parts (its
    frames' `FXComponentSimple`, its particle files' parts, or a part of nothing) and an action per start event;
    `FXComponentDelayed` holds a delayed stage's part switched off until its delay is over; `FXShakeCamera` shakes
    the camera as its part shows (the game's `CameraBase.ShakeCamera` at the game's strength and length, else the
    same tween its own); the game's `TurnActionTickerComponent` holds the turn.
  - `Model/Content/ModProjectileKinds` reads and checks a projectile.json's kinds (`particles`, `ray`, `lightning`,
    `start`, `end`, `copies`; the Rules side, so check-content reports a bad file) and gives a ray's or lightning's
    default template; `ModEffects.BuildProjectile` builds each kind: `DrawnWith` (frames on the template's first
    sprite, its copies hidden or drawn, or nothing drawn for particles alone, the mod's particle parts flown on the
    picture's part with `autoPlay`), `RayWith` (the template's line drawing the frames on a `Sprites/Default`
    material of its own, `View/Game/Projectiles/ModRayPicture` playing them and moving them along it, the
    template's `LineRendererUVAnimation` switched off, its pieces at the ends switched off and the mod's put there),
    `LightningWith` (the template's `LightningBoltPrefabScript` given the mod's colours, width and chaos, its pieces
    likewise); `ModEffects.CheckProjectiles`, registered with `ModAssets.CheckAll`, builds every projectile of a kind
    only the view can check.
  - The hooks are `FXManager.LoadFXMega`, `DataHelper.LoadFXMega` and `LoadProjectile`, and
    `ProjectileMotionTable.CreateMotion` for the template's motion.
- **Tests:**
  - `ModAssetsTests` and `WavFileTests`, with fixture mods in `TestFixtures/ModsAssets`:
    `portraits`, `portraits-late` and `broken`.
  - `tools/build-linux.sh smoke-mods` copies `portraits` next to the Linux player.
    - Its "mod assets" step checks that Gerald's mini portrait is the mod's.
    - Its "mod rig" step checks, in the fight, that Gerald's unit view and hero rig are the
      fixture's one-part rig.
  - `ModProjectileKindsTests` (EditMode; `TestFixtures/ModsProjectileKinds`: each kind read and refused, particles
    alone and with frames, a ray's picture, width, scroll and ends, a ray template alone a ray, a lightning's colours,
    the copies hidden and drawn, the wrong ones reported by check-content) and `ProjectileKindsPlayTests` (the
    fixture's ray thrown by the Arcane Mage's Arcane Ray, its lightning by the tesla's chain lightning and its
    particles alone by Gerald's magic bolt in the fight scene: each shows as set, lands and hurts).
  - `ModEffectStagesTests` (EditMode; `TestFixtures/ModsEffectStages` and `ModsEffectStagesBroken`) and
    `EffectStagesPlayTests` (the fixture's staged Arcane Ray cast glow cast by the Arcane Mage and by Gerald in the
    fight scene: each stage on its moments, the shake, the turn held, nothing left after; an effect holding the turn).
    - Its "mod fx" step plays the fixture sprite effect on a unit through `FXManager` (running,
      animating its frames), and checks the fixture projectile is built from the arrow with its
      motion.
    - Its "mod sounds" step plays `button_select` (it must play the mod's clip),
      `fixture_new_sound` (it must be created with two variations on `UISoundsFX`) and
      `fixture_ogg_sound` (an OGG, which the player must decode) through MasterAudio.
    - Its "mod music" step checks the main menu plays the mod's `krl_music_main_menu` (an OGG of
      half a second) and that the mod's `fixture_track` plays by name (`ModMusic.Play`).
