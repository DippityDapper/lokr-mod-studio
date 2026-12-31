# Particle effects from a file: particles/<name>.json

A mod can make a particle effect from one JSON file and, if it likes, a PNG. The game builds a real Unity particle
system from it when it first plays the effect. You need no Unity, no prefab and no asset bundle. The effect is
named after its file, and it plays wherever the game names an effect:

- an ability's `CastFXId`;
- an `AttachEffect` or a hit's `EffectName`;
- an encounter's `AddFxToPosition`;
- a sprite effect's `fx.json` (`"particles"`, below).

You can start with five settings and add Unity's particle modules by name later.

```
Mods/my-mod/
  particles/Sparkle.json          an effect named Sparkle
  particles/spark.png             an image it uses (any path from the file's folder)
  particles/fire/Embers.json      subfolders are for you; only the file name counts
```

`particles/` can also be in a package (`packages/my-hero/particles/...`). If two mods have a file of the same
name, the last mod in load order wins (the report notes the conflict). Two files of one name in one mod are an
error.

## The simple file

```json
{
	"texture": "spark.png",
	"color": "#ffe08a",
	"rate": 40,
	"lifetime": [0.4, 0.8],
	"speed": [0.6, 1.6],
	"size": [0.15, 0.35]
}
```

| Setting | What it does | Default |
|---|---|---|
| `texture` | the particle's image, a PNG or JPEG next to the file, or one of our bundle's pictures by name (below) | a soft white dot |
| `color` | the colour each particle starts with | white |
| `rate` | particles a second | 20, or 0 with a `burst` |
| `burst` | particles all at once when it starts | none |
| `lifetime` | how long each particle lives, in seconds | 1 |
| `speed` | how fast each particle leaves, in units a second | 1 |
| `size` | each particle's size, in units (a hero is about 1.5 units tall) | 0.3 |
| `duration` | how long it emits, in seconds | 1 |
| `loop` | emit again and again until the effect is removed | false |
| `gravity` | how much gravity pulls particles down (a negative number lifts them) | 0 |
| `blend` | `alpha` (the image as it is), `additive` (glows, adds light), `multiply` (darkens what is behind by the particle's colour: white leaves it, black blackens it, transparency softens it), `premultiplied` (an image whose colours are already multiplied by its alpha) | `alpha` |
| `fade` | `true`: each particle fades out over its life | false |
| `filter` | how its pictures (its `texture`, a sheet's `frames`, its trail's) are drawn: `"point"` sharp pixels, for pixel art, or `"smooth"` blended (content API 3.26, `mod-assets.md` "Sharp pixels") | as its file of layers says, else its mod's `mod.json`, else `smooth` |
| `sortingOrder` | where it draws among the board's units (content API 3.25, `mod-assets.md` "Draw order"): from -999 to 999 in front of (0 and up) or behind (below 0) the unit or place its effect is on, by depth, higher over lower among the effect's own systems and parts; 1000 and up over every unit, -1000 and down under every unit (a dim, a mark on the ground) | 20 (in front of the unit, as sprite effects) |

**Every blend in every copy** (content API 3.24): `alpha` and `additive` draw with the game's own particle shaders,
`multiply` and `premultiplied` with ours from our bundle (`LoKR Modding/Particles Multiply` and `Particles
Premultiplied`, `shader-presets.md`), which every copy of the moddable game has: no build of the game has Unity's own,
so before 3.24 a `multiply` drew a flat colour in the game (Mod Studio's "Darkening"). A trail draws with its system's
blend unless it names its own.

**Our bundle's pictures** (content API 3.23): a `texture` (a system's, a renderer's or a trail's) can name one of the
particle pictures in our own bundle (`lokr-modding`, `shader-presets.md`), Kenney's CC0 particle art, which every copy
of the moddable game has: `fx-soft-light` (a soft round light), `fx-star` (a star), `fx-spark` (a spark) and `fx-ring`
(a ring), each 128 pixels square. An image of that name next to the file comes first. A texture sheet's own `frames`
are images next to the file, not these.

The defaults suit the game's 2D view. The particles go out from a small circle in the screen's plane. The
system's own space is local, so particles move with the unit, and it grows with whatever it is attached to.

Every setting that varies can be:

- a number: `0.5`;
- `[min, max]`: a random pick between the two for each particle;
- a curve, `{ "curve": [[0, 1], [0.5, 2], [1, 0]], "multiplier": 1 }`: `[time, value]` keys. Time goes from 0 to
  1 over the particle's life (start values use the system's duration instead). There are straight lines between
  keys, and at most 16 keys. A key can also give its slopes in and out, `[time, value, in, out]` (the value's change
  per whole life, as Unity's tangents), for a smooth curve like Unity's own (content API 3.23);
- a random pick between two curves: `{ "between": [[[0, 0], [1, 1]], [[0, 0], [1, 2]]] }`.

Colours can be:

- `"#ff8800"`, `"#ff880080"` (with alpha), `"#f80"`, a name (`"white"`, `"red"`, `"orange"`, `"cyan"`, ...) or
  `[1, 0.5, 0]` / `[1, 0.5, 0, 0.5]`, with parts from 0 to 1;
- `{ "between": ["#ffd27a", "#ff7a3a"] }`: a random pick between two colours;
- a gradient over the particle's life, `{ "gradient": [[0, "#ffffff"], [1, "#ff4020"]], "alpha": [[0, 1], [1, 0]] }`.
  The alpha keys default to the colours' own alpha. Add `"mode": "fixed"` for steps instead of blending. Up to 8
  colour keys and 8 alpha keys;
- `{ "between": [gradient, gradient] }`, or `{ "random": gradient }` for a random colour from the gradient.

Vectors are `[x, y]` or `[x, y, z]`. A scale can also be one number.

## How the game plays it

These settings are about the whole effect, and work as in a sprite effect's `fx.json` (`mod-assets.md`):

| Setting | What it does | Default |
|---|---|---|
| `attachPoint` | the unit's attach point it shows at (`Chest`, `Head`, `CastPoint`, ...; a leading `#` is dropped) | `Chest` |
| `detached` | stays where it started when the unit moves | false |
| `createEvent` | the event that starts it (an independent effect gets `start`) | `start` |
| `castCreateEvent` | also starts it (a cast effect gets the unit's `AbilityAction`) | `AbilityAction` |
| `removeEvent` | stops its emitting; it ends when its last particle is gone | `AbilityEnd` |
| `finishEvent` | when the game counts the effect as done | `AbilityEnd` |
| `soundId` | a sound group it plays when it starts | none |
| `scale` | the whole effect's size: a number or `[x, y]` (a negative axis mirrors it, content API 3.23) | 1 |
| `shake` | shakes the fight's camera as it shows: `true` (the game's own shake) or `{ "strength": 1, "length": 0.3 }` (`mod-assets.md`) | none |
| `holdsTurn` | the fight waits for it while its particles live: `true` (at most 10 s) or a number of seconds at most | false |
| `systems` | several layers, each a system's own settings (below) | one system: the file itself |
| `filter` | in a file of layers, how its layers' pictures are drawn when a layer doesn't say (`"point"` or `"smooth"`, content API 3.26) | its mod's `mod.json`, else `smooth` |

An effect that doesn't loop ends on its own once its duration is over and its particles are gone. One that loops
keeps going until its `removeEvent` comes, or until the game stops it. Particle effects only change how a fight
looks: a headless fight doesn't play them, so they never change its outcome.

## Layers

```json
{
	"attachPoint": "Chest",
	"systems": [
		{ "name": "Embers", "texture": "ember.png", "burst": 20, "speed": [1.5, 3], "blend": "additive" },
		{ "name": "Glow", "texture": "spark.png", "burst": 1, "speed": 0, "size": 1.6, "fade": true, "sortingOrder": 21 }
	]
}
```

Each system can also have `name`, and `position` and `rotation` (a number turns it in the screen, or
`[x, y, z]`) from the attach point, and `scale` (a number, `[x, y]` or `[x, y, z]`; a negative axis mirrors it, as
`[-1, 1]` for a system facing the other way; content API 3.23). A file of one system has no `scale` of its own: its
`scale` is the whole effect's. With `systems`, the file's own level holds only the effect settings above.

## Unity's modules

A system can set any of Unity's particle modules by its name. Each takes the settings Unity's inspector shows,
with the inspector's names and units (degrees, frames). A simple setting stands for one module setting, so a system
sets one or the other, not both: `color` is `main.startColor`, `rate` is `emission.rateOverTime`, `burst` is
`emission.bursts`, `lifetime`, `speed`, `size`, `duration`, `loop` and `gravity` are `main.startLifetime`,
`main.startSpeed`, `main.startSize`, `main.duration`, `main.looping` and `main.gravityModifier`, `texture`, `blend`
and `sortingOrder` are the `renderer`'s, and `fade` is a `colorOverLifetime`.

| Module | Settings |
|---|---|
| `main` | `duration`, `looping`, `prewarm` (only with `looping`), `startDelay`, `startLifetime`, `startSpeed`, `startSize` (or `startSizeX`, `startSizeY`, `startSizeZ` apart), `startRotation` (degrees), `flipRotation` (0 to 1), `startColor`, `gravityModifier`, `simulationSpace` (`local`, `world`), `simulationSpeed`, `scalingMode` (`hierarchy`, `local`, `shape`), `maxParticles` (at most 10000) |
| `emission` | `enabled`, `rateOverTime`, `rateOverDistance`, `bursts`: `[{ "time": 0, "count": [10, 20], "cycles": 1, "interval": 0.1, "probability": 1 }]` (`count` is needed; `cycles` 0 repeats forever) |
| `shape` | `type`: `circle` (the default, in the screen's plane), `cone` and `coneVolume` (pointing up the screen), `sphere`, `hemisphere`, `box`, `boxShell`, `boxEdge`, `edge`, `donut`, `rectangle`; `radius`, `radiusThickness` (0 to 1: edge to filled), `angle` (a cone's, 0 to 90), `arc` (degrees), `arcMode` (`random`, `loop`, `pingPong`, `burstSpread`), `arcSpread`, `arcSpeed`, `length`, `boxThickness`, `donutRadius`, `position`, `rotation`, `scale` (a negative axis mirrors the shape: a cone pointing down), `alignToDirection`, `randomDirection`, `sphericalDirection`, `randomPosition` |
| `velocityOverLifetime` | `x`, `y`, `z`, `space`, `orbitalX`, `orbitalY`, `orbitalZ`, `orbitalOffset`, `radial`, `speedModifier` |
| `limitVelocityOverLifetime` | `limit` (or `x`, `y`, `z` apart), `dampen` (0 to 1), `drag`, `multiplyDragByParticleSize`, `multiplyDragByParticleVelocity`, `space` |
| `inheritVelocity` | `mode` (`initial`, `current`), `curve` |
| `forceOverLifetime` | `x`, `y`, `z`, `space`, `randomized` |
| `colorOverLifetime` | `color` (multiplies the start colour) |
| `colorBySpeed` | `color`, `range` `[slowest, fastest]` |
| `sizeOverLifetime` | `size` (a multiplier of the start size, usually a curve), or `x`, `y` and `z` apart (one left out is 1) |
| `sizeBySpeed` | `size` (or `x`, `y`, `z` apart), `range` |
| `rotationOverLifetime` | `angularVelocity` (degrees a second) |
| `rotationBySpeed` | `angularVelocity`, `range` |
| `noise` | `strength`, `frequency`, `scrollSpeed`, `damping`, `octaves` (1 to 4), `octaveMultiplier`, `octaveScale`, `quality` (`low`, `medium`, `high`), `positionAmount`, `rotationAmount`, `sizeAmount` |
| `textureSheetAnimation` | `tiles` `[columns, rows]` of the texture, or `frames`: a list of same-size PNGs put side by side for you (then leave `texture` out); `animation` (`wholeSheet`, `singleRow` with `row` or `randomRow`), `frameOverTime` (in frames), `startFrame` (a frame, `[min, max]`, or `"random"`), `cycles`, `fps` (frames a second instead of over the particle's life) |
| `trails` | `mode` (`particles`, `ribbon`), `ratio` (0 to 1), `lifetime` (a fraction of the particle's), `minVertexDistance`, `worldSpace`, `dieWithParticles`, `textureMode` (`stretch`, `tile`, `distributePerSegment`, `repeatPerSegment`), `sizeAffectsWidth`, `sizeAffectsLifetime`, `inheritParticleColor`, `colorOverLifetime`, `widthOverTrail`, `colorOverTrail`, `ribbonCount`, `texture` (default a soft line), `blend` (default the system's) |
| `renderer` | `texture`, `blend`, `shader` (a shader the game has, by name, instead of the blend's; or, since content API 3.27, one of your mod's own bundles, `{ "bundle": "my-glow", "_Color": "#FFD23F" }`, drawing the layer's `texture`: `shader-presets.md`, "Shaders from your own bundle"; or, since 3.28, our building blocks, `{ "blocks": [ { "block": "mask", "shape": "circle" } ] }`, with the layer's `blend` unless a `blend` block says otherwise and a `frames` block blending a `textureSheetAnimation`'s frames: "Building blocks"), `mode` (`billboard`, `stretched`, `horizontal`, `vertical`; the last two lie flat and are edge-on to the game's camera), `lengthScale`, `velocityScale`, `cameraVelocityScale`, `sortingOrder`, `sortingLayer`, `sortMode` (`none`, `distance`, `oldestFirst`, `youngestFirst`), `minParticleSize` (0 to 1), `maxParticleSize` (Unity's cap on a particle's drawn size, a share of the view's width: 0.5 by default, so no particle is drawn wider than half the screen; up to 10 since content API 3.24: at 1 a particle in the screen's middle can cover the whole 16:9 screen, at 2 one anywhere on it), `pivot`, `flip` `[x, y]` (0 to 1), `alignment` (`view`, `world`, `local`, `facing`, `velocity`) |
| `subEmitters` | `[{ "type": "death", "particles": "Sparkle", "inherit": ["color"], "probability": 0.5 }]`: `type` is `birth` or `death`; `particles` names another particle file (its first system), or `system` gives the settings here; `inherit` takes `color`, `size`, `rotation`, `lifetime`, `duration`, `everything`. A sub-emitter's particles live in world space unless it says otherwise |

Unity needs a module's axes (velocity's `x`, `y` and `z`) to be the same kind of value. An axis you leave out is
0 of that kind, and the format makes the others match: a number beside a curve becomes a flat curve.

Not covered: collisions and triggers (and their sub-emitters), lights, external forces, custom data, mesh
particles, and the renderer's own materials (a `shader` by name, our building blocks, or one of your bundles' shaders
and materials, is the way in).

## A full example

The test fixture `ExportedProject/TestFixtures/ModsParticleFiles/particle-files` uses most of it:

- `particles/FixtureSparkle.json`: the simple file above.
- `particles/FixtureEmbers.json`: two layers. One is embers with bursts, a cone, velocity, limit velocity, colour
  and size over lifetime, rotation, noise, a four-frame texture sheet made from separate PNGs, trails and a death
  sub-emitter that reuses FixtureSparkle. The other is a glow made from simple settings.
- `effects/FixtureCastGlow/fx.json`: a sprite effect with `"particles": "FixtureSparkle"`.
- `abilities/particle_fixture_fireball.json`: a fireball that inherits the game's. Its cast is FixtureCastGlow, and
  its hit shows FixtureEmbers and a variant of the fireball's explosion (`variants.md`).

## With a sprite effect

A sprite effect's `fx.json` can show particle effects with its frames: `"particles": "Sparkle"` or
`"particles": ["Sparkle", "Smoke"]`. They play at the sprite effect's attach point, on its events. The particle
file's own attach point, events, shake and holding the turn are not used then. A staged sprite effect's stage can be
particles alone (`"stages": [{ "particles": "Sparkle", ... }]`, `mod-assets.md`), so a particle effect can come in
stages with their own points and moments.

## Errors and checks

- Every problem names the mod, the file, where in it the value is and what was expected. The game then plays
  without that effect. For example:

  ```
  my-mod: particles/Sparkle.json: unknown setting "colour" (did you mean "color"?); known here: ...
  my-mod: particles/Sparkle.json: emission.bursts[0].count: a burst needs a count (how many particles)
  my-mod: particles/Sparkle.json: sizeOverLifetime.size.curve[2]: times must go up from one key to the next (0.8 then 0.5)
  my-mod: particles/Sparkle.json: rate and emission.rateOverTime set the same thing; keep one
  my-mod: particles/Sparkle.json: texture: no image "spark.png" next to the file (looked for ...)
  ```
- If the game lacks a blend's particle shader (only when our bundle is missing), Sprites/Default draws the effect
  instead, and you get a warning.
- `tools/check-content.sh --mods DIR` builds every particle file and reports them as the game would.

## How it's built

- `Model/Content/ModNamedFiles` indexes `particles/` and `variants/` in every loaded mod and its packages, once
  per content set, and reads each file as JSON when it is first asked for. `ModFolders` lists both folders, so
  the content layer leaves their files alone.
- `View/Game/FX/ParticleFormat` reads the settings (`Model/Content/ModSettingsReader`: values with defaults and
  plain errors) into `ParticleSystem`s. It makes the materials from the game's particle shaders
  (the game's `Mobile/Particles/*` for alpha and additive, found loaded or built in; ours for multiply and
  premultiplied, and for alpha and additive when the game's aren't there, found through our bundle's particle
  materials, `ParticleFormat.OwnBlendMaterials`) and the textures from the mod's PNGs.
- `View/Game/FX/ModParticleEffects` makes each file an FXMega under ModEffects' inactive holder. Its part is
  `FXComponentParticles`: it plays the systems on StartFX, stops their emitting on StopFX, and finishes when none
  is alive.
- `ModEffects.FxMega` asks for a sprite effect first, then a particle file, then a variant. `FXManager` and
  `DataHelper` already ask ModEffects first.
- `AttachEffectAction` takes any mod effect's name for an FXMega (`Model/Content/ModEffectNames`). The game tells
  its own effects by "Mega" in the name, and played any other name as a simple Resources effect, which threw.
  Effects built from files have an attach point container of their own (`AttachPointContainerAtSelf`), so they
  also play at a position (AttachEffect on a hex, AddFxToPosition). Both fixes also apply to sprite effects.
- No new prefab, scene or asset bundle is involved. A new MonoBehaviour is added only by code. The particle
  shaders are the game's own. So it works the same in the moddable game made without Unity.
- Tests: `ModParticlesTests` (EditMode) cover the format, its defaults, every module, the errors, the files as
  effects by name and the broken fixture `TestFixtures/ModsParticleFilesBroken`. The player's `-smoketest-mods`
  run has a "mod particles" step (`PlayerSmokeTest.Particles.cs`): the arcane mage casts the fixture's fireball in
  the quick fight, and the step sees each effect play and the embers end on their own. With `-capture`, it saves
  `mod-particles-cast`, `-projectile`, `-hit` and `-embers`.
