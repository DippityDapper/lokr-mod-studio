# Shader presets and our own bundle

Ready shader effects a mod picks and tunes from its data, with no Unity and no shader of its own: a unit's
definition or a sprite effect's `fx.json` names a preset and its values, and the game draws it with our own
shaders. For more than one preset can do, stack the parts of our building-block shader ("Building blocks" below). A
modder with Unity can ship a shader of their own in the mod's bundles instead ("Shaders from your own bundle" below).
A `"shader"` is one of the three: `preset`, `blocks` or `bundle`. They work the same in the Unity build of the moddable game (the native Linux player) and in the no-Unity
copy of the Steam game.

```json
"shader": { "preset": "glow", "color": "#FFD23F", "width": 12, "intensity": 2, "speed": 1 }
```

## Where a preset goes

- **A unit**: `"shader"` in its definition (`balance/unitdefinitions/*.json`, a character's level, or a patch of
  either). Its view's rig draws the preset (not the hover outline the game draws around it, nor the effects playing
  on it). A unit inheriting one has its preset unless it names its own; `{ "preset": "none" }` turns an inherited
  one off. Live changes (Mod Studio's apply, F5) change it in place.
- **A sprite effect or projectile**: `"shader"` in its `fx.json` or `projectile.json` (`mod-assets.md`, "Sprite
  effects and projectiles"). Every sprite of it draws the preset. `warp` goes only here (it draws no picture of the
  sprite's own, so a unit with it would vanish: refused on a unit, the report saying so).
- **Mod C#**: `ShaderPresets.ApplyToUnitView(view, ShaderPresetSpec.Of("outline"))`, `ShaderPresets.ApplyToEffect`,
  `ShaderPresets.MaterialFor(spec)` for a material of your own renderers, `ShaderPresetSpec.Parse` for values
  (`content-api.md`).

## The presets

Every setting is optional except `preset`; a colour is `"#RRGGBB"` or `"#RRGGBBAA"` (alpha scales the effect), a
number is in its range. `speed` is cycles per second; 0 holds the effect still.

| Preset | What it draws | Settings (default, range) |
|---|---|---|
| `glow` | a soft halo of the colour around the silhouette, added to what is behind | `color` (#FFD966), `width` screen pixels (6, 0–32), `intensity` (1, 0–8), `speed` pulses (0) |
| `outline` | a solid line of the colour around the whole silhouette (one line round a character of many parts) | `color` (#FFFFFF), `width` screen pixels (2, 0–32), `speed` pulses (0) |
| `dissolve` | the sprite eaten away by noise, a glowing edge where it is going | `amount` dissolved (0.5, 0–1), `speed` (0: held at the amount; otherwise dissolving and back, up to the amount), `edgeColor` (#FF8C1A), `edgeWidth` (0.08, 0–0.5), `scale` noise cells per 100 pixels of the sprite's image (4, 0.1–100): the holes stay on the sprite as it animates |
| `tint` | the sprite recoloured: its light and dark kept, in the colour | `color` (#FF4D4D), `amount` (0.6, 0–1), `speed` pulses from none to the amount (0) |
| `flash` | the sprite flashing to the colour | `color` (#FFFFFF), `amount` at the peak (1, 0–1), `speed` flashes (2; 0 holds it at the amount) |
| `warp` (content API 3.24) | not the sprite but what is behind it, bent round the sprite's centre: the sprite's picture is only its mask (its alpha says where and how much, so a soft disc or a ring drawn in any colour drives it) | `pinch` (0.3, −1–1): what is behind pulled toward the centre (a black hole), negative pushed out from it (a bulge); `swirl` turns at the strongest (0, −1–1; negative the other way); `ripple` (0, 0–1): rings moving outward, their strength; `wavelength` units between the rings (0.5, 0.02–10); `speed` rings outward a second (1; 0 holds them still) |
| `none` | the game's own look | none |

**Warp** bends the battlefield, the units and the effects drawn before it (behind it in the drawing order: since content API 3.25 by depth, so a front part's warp bends its unit and the units further back but not the units nearer the camera, `mod-assets.md` "Draw order"): one grab of
the screen (`_LoKRWarpGrab`, taken once a frame by the first warp drawn and shared by every warp after it) drawn back
bent. The bend is strongest where the mask is opaque and fades with it, so a soft disc pinches smoothly and a ring's
alpha makes a ring of ripples; fading the effect (its colour's alpha) fades the warp. The bent copy replaces what is
behind wherever the mask isn't nearly clear (above 1/16), so nothing shows twice. Use it for a black hole pulling
the battlefield in (`pinch` 0.9, `swirl` 0.4), an impact's shock ring (a ring picture, `pinch` −0.6, `ripple` 1,
`wavelength` 0.6, `speed` 2.5), heat haze over a beam or fire (`pinch` 0.1, `ripple` 0.85–1, `wavelength` 0.3, `speed` 3,
its mask wider than the fire: inside a bright pillar a weaker haze doesn't show). These read clearly in a fight (the
Pixel Prototype mod's abilities, 2026-12-29); weaker values are hard to see under other layers. A warp's sprites
aren't batched (each keeps its own centre); warps drawn over one another bend the same grab, not each other.

A setting a preset doesn't take, an unknown preset, or a value out of range is an error: a unit with one draws as
the game does, the content report saying why (`unit X: "shader": "width" must be from 0 to 32, not 99`); an effect
with one is refused, as for any bad `fx.json` setting. Tint and flash leave a unit's faint ground shadow as it is; glow and outline go round
the body, not the shadow. The game still does what it did: hit flashes, fading a
dead unit, `SetAlpha` and the hover outline all work over a preset.

## Building blocks

One flexible shader of ours (content API 3.28) whose parts a mod switches on, orders and tunes from its data, with
no Unity:

```json
"shader": { "blocks": [
  { "block": "dissolve", "amount": 0.4 },
  { "block": "rim", "color": "#7FD3FF" }
] }
```

- **Where**: everything a preset goes on (a unit's definition, a sprite effect's `fx.json` and its stages, a
  `projectile.json`), and a particle layer's `renderer` (`"renderer": { "shader": { "blocks": [...] } }`,
  `particles.md`), where it draws the layer's `texture` with the layer's `blend` unless a `blend` block says otherwise.
- **A block** is an object with `"block"` naming it and its settings, each optional (defaults below). `"on": false`
  switches a block off and keeps its settings (Mod Studio writes it so).
- **The order** is the order the colour blocks (`layer`, `dissolve`, `ramp`, `rim`, `brightness`) are drawn in: a ramp
  after a layer recolours the layer too, before it not. `frames` comes first whatever its place, `mask` after the
  colour blocks, `blend` and `warp` as the picture is put on the screen.
- **How many**: two `layer`s, one of every other block.
- **Pictures** (`layer`, `mask`) are named, not given as paths: one of your mod's images (`art/` or `assets/images/`,
  by file name without `.png`, `mod-assets.md`), or one of ours: `fx-soft-light`, `fx-star`, `fx-spark`, `fx-ring`.

| Block | What it does | Settings (default, range) | Goes on |
|---|---|---|---|
| `layer` | a picture drawn on the sprite (inside its outline), repeated, moving if you like | `image` (needed), `mix` (`over`, `add`: adds light, `multiply`: darkens), `amount` (1, 0–1), `color` tint (#FFFFFF), `scale` (1, 0.05–20: 1 is the picture's own pixels), `scrollX`, `scrollY` (0, −20–20: pictures a second) | all |
| `dissolve` | eaten away by noise, a glowing edge where it goes | `amount` (0.5, 0–1), `speed` (0: held; else dissolving and back), `edgeColor` (#FF8C1A), `edgeWidth` (0.08, 0–0.5), `scale` (4, 0.1–100: noise cells per 100 pixels) | all |
| `ramp` | its light and dark mapped onto three colours | `dark` (#1B1035), `middle` (#C8502D), `light` (#FFE7A3), `amount` (1, 0–1) | all |
| `rim` | light along its edges, inside its outline | `color` (#7FD3FF), `width` (4, 0–32 pixels of its picture), `intensity` (1, 0–8), `speed` (0: steady; pulses a second) | all |
| `brightness` | lighter or darker, more or less contrast and colour | `amount` (1, 0–4), `contrast` (1, 0–4), `saturation` (1, 0–4: 0 is grey), `speed` (0: steady; else pulsing between 1 and the amount) | all |
| `mask` | parts of it hidden by a shape | `shape` (`circle`, `linear`: fading toward `angle`, `image`: a picture's light and alpha), `image`, `softness` (0.3, 0–1), `size` (1, 0–2), `angle` (90, −360–360 degrees: 90 fades toward the top), `invert` (false) | effects, projectiles, particle layers |
| `frames` | its frames fade into each other instead of jumping (a sprite effect's frames, a particle layer's texture sheet) | none | effects, projectiles, particle layers |
| `blend` | how it is put on what is behind it | `mode` (`normal`, `add`: light, `multiply`: darkening, `screen`: a softer add) | all |
| `warp` | what is behind it bent round its centre, as the warp preset; its picture (after the other blocks) is the mask | `pinch` (0.3, −1–1), `swirl` (0, −1–1), `ripple` (0, 0–1), `wavelength` (0.5, 0.02–10), `speed` (1, 0–30), `show` (0, 0–1: how much of its own picture shows over the bend) | effects, projectiles |

A short example of each:

```json
{ "block": "layer", "image": "my-flames", "mix": "add", "scrollY": 0.6 }
{ "block": "dissolve", "amount": 0.6, "speed": 0.5, "edgeColor": "#7FD3FF" }
{ "block": "ramp", "dark": "#0B1E3A", "middle": "#3D8FD1", "light": "#E6FBFF", "amount": 0.7 }
{ "block": "rim", "color": "#FFD23F", "width": 6, "speed": 1.5 }
{ "block": "brightness", "amount": 1.4, "saturation": 0.3 }
{ "block": "mask", "shape": "linear", "angle": 90, "softness": 0.5 }
{ "block": "frames" }
{ "block": "blend", "mode": "add" }
{ "block": "warp", "pinch": 0.1, "ripple": 0.9, "wavelength": 0.3, "speed": 3, "show": 0.3 }
```

Some stacks: burning away (`dissolve` with `speed`, an orange `edgeColor`, then a `ramp` to embers), a frozen edge
(a blue `ramp` at 0.6, a pale `rim`), ghostly (`brightness` with `saturation` 0.2, `blend` `add`, a `mask` fading
toward the top), heat haze (a soft disc's `warp` with `ripple` and a little `show`).

**When something is wrong** the rest is still drawn: a block that isn't one, a second `rim` or a third `layer`, a
layer without its picture or a picture no mod has, a block a target doesn't take (a unit's `warp`), a setting a
block doesn't take or a value it can't read (its default drawn instead) are each a line in the content report's
warnings (F8): `unit Frost: "shader": block 2 (rim): "width" must be from 0 to 32, not 99, so it is drawn with 4`.
Only naming two of `preset`, `blocks` and `bundle` in one `"shader"` is an error (an effect with it is refused).

**The shader** is `LoKR Modding/Blocks` in our bundle (`blocks-shader`), and `LoKR Modding/Blocks Warp`
(`blocks-shader-warp`) when a warp block is on (it grabs the screen as the warp preset does, so it is its own shader):
two variants in all, each block a branch on its values (no keywords), so a block left out costs next to nothing. On a
weak integrated GPU (Vulkan, two cores, 4 GB, 1920x1080) the test mod's five-block effect, particle layer, warp and
unit cost about 1 ms a frame (6.0 ms median without them, 7.0 with), the five-block effect six times as big (much of
the screen) about 4 ms (9.8 ms): well inside 60 frames a second. On a unit, the blocks follow its rig's picture
sheet: a `layer` repeats over each part at the picture's own size, a `rim` goes round each part.

**Mod C#**: `ShaderPresetSpec.ParseBlocks(blocks)` reads blocks from their settings, `spec.Blocks` and
`spec.Problems` say what it draws and what was left out, `spec.For(ShaderBlockTarget.Unit)` leaves out what a unit
doesn't take, `ShaderBlocks.SettingsOf("rim")` lists a block's settings (kind, default, range, choices) and
`ShaderPresets.BlocksMaterial(spec, target, texture, problem)` makes a material of them (`content-api.md`).

Mod Studio stacks the blocks on the Effects screen and the workbench's look ("Building blocks"); its tutorial 58 walks
through them.

**The test fixture** `ExportedProject/TestFixtures/ModsBlockShaders/block-shaders` (our own pictures) draws blocks on
a unit, a sprite effect, a warp, a projectile and a particle layer. `-blockshadershow` shows them in a fight and checks
each draws them (the effect's colours, the warp's bend), as `-presetshow` does the presets:

```bash
builds/linux/legends.x86_64 -batchmode -blockshadershow -mods ExportedProject/TestFixtures/ModsBlockShaders -capture DIR -logFile LOG
```

With `-blockshadershow-measure SECONDS` (and without `-batchmode`, so frames are shown) it also times the frames that
long before the effects, with them, and with the five-block effect six times as big, as `BLOCKSHADERSHOW frames` lines.

## Shaders from your own bundle

A modder with Unity can draw with a shader of their own (content API 3.27). Unity compiles shaders only in its
editor, never in a running game, so the shader ships built, in the mod's own asset bundles (`mod-bundles.md`), one
per platform:

```
my-mod/bundles/Linux/shaders.my-mod      the native Linux game
my-mod/bundles/Windows/shaders.my-mod    the moddable copy of the Steam game (and Windows)
```

Build both with Unity 2020.3.18f1 (`BuildTarget.StandaloneLinux64` and `StandaloneWindows64`), each holding the
shader and, if you like, materials of it. A bundle named `shaders.<your mod id>` holds only shaders and materials; the
shaders and materials in any of the mod's bundles can be named too. Then name one where a preset goes:

```json
"shader": { "bundle": "my-glow", "_Color": "#FFD23F", "_Speed": 2 }
```

- **`bundle`**: a material in the bundles by its file name (`my-glow` for `my-glow.mat`), else a shader by its file
  name or its own name (`"My Mod/Glow"`, as its `Shader "..."` line says), in any case. A material comes with the
  values it was saved with; a shader with its defaults. The last mod in load order wins.
- **Every other setting** sets the shader's property of that name (`_Color`, `_Speed`, as the shader's `Properties`
  block names them): a colour `"#RRGGBB"` or `"#RRGGBBAA"`, or a number. Textures can't be set; the picture drawn is
  the sprite's, the particle's or the unit's own (`_MainTex`).
- **Where**: a unit's definition, a sprite effect's `fx.json` and its stages, a `projectile.json` (as a preset), and a
  particle layer's `renderer` (`"renderer": { "shader": { "bundle": "my-glow" } }`, `particles.md`), where it draws
  the layer's `texture`.
- **When it can't draw**: a name the bundles don't have, a mod without bundles for the platform the game runs on, a
  shader the graphics card can't draw, or a property the shader hasn't (the rest still set): a line in the content
  report's warnings (F8) naming what draws it and why (`BundleShaderFx: "shader": no shader or material "my-glow"
  in the mods' bundles for Linux (they hold ...), so it draws without it`), and the look drawn as without it (a
  particle layer with its blend's shader). Build both platforms, or the players on the other one see the plain look.
- **Your shader** draws the picture it is given (`_MainTex`, sampled with the vertex colour, so the game's fading and
  hit flashes still work) in the transparent queue, as Unity's `Sprites/Default` does. A unit's rig sets its
  picture per renderer (`[PerRendererData] _MainTex`).
- **Mod C#**: `ModBundles.FindShading(name, out string problem)` finds one (`Shading`: its material or shader, mod and
  file), `ModBundles.Shadings()` lists them all, `ShaderPresets.BundleMaterial(spec, texture, report)` makes a material
  from a spec, and `ShaderPresets.PropertiesOf(shader)` lists the properties a spec may set.

Mod Studio lists the shaders and materials of your mod's bundles on the Effects screen and the workbench's look
("from your bundle"); its tutorial 57 walks through a shader from writing it to picking it.

**The test fixture** `ExportedProject/TestFixtures/ModsBundleShaders/bundle-shaders` draws diagonal stripes
(`LoKR Fixtures/Stripes`, our own, its sources in `ExportedProject/Assets/Tests/Fixtures/ModBundles/BundleShaders`,
built by `ModBundleFixtureBuild.RunShaders` into both platforms' bundles) on a unit, a sprite effect, a projectile and a
particle layer. `-bundleshadershow` shows it in a fight and checks each draws it, as `-presetshow` does the presets:

```bash
builds/linux/legends.x86_64 -batchmode -bundleshadershow -mods ExportedProject/TestFixtures/ModsBundleShaders -capture DIR -logFile LOG
```

## Our own bundle

The presets' shaders and materials live in **our own asset bundle**, `lokr-modding`, beside the game's bundles
(`StreamingAssets/AssetBundles/<Linux|Windows>/lokr-modding`). It holds only our own work: the shaders
(`LoKR Modding/Glow`, `Outline`, `Dissolve`, `Tint`, `Flash`, `Warp`, `Blocks`, `Blocks Warp`, and a particle shader for each of the particle
files' blends: `Particles Alpha`, `Particles Additive`, `Particles Multiply`, `Particles Premultiplied`), their
materials, two particle effects and interface pieces, from our art or Kenney's CC0 art (`CREDITS.md` in its
sources). It refers to the game's assets only by name, looked up at runtime, and never contains them.

The game loads it at start (`OwnBundle`); mod C# finds its assets by name, as lower-case file names:

| Name | What |
|---|---|
| `preset-glow`, `preset-outline`, `preset-dissolve`, `preset-tint`, `preset-flash`, `preset-warp` | the presets' materials (ShaderPresets copies them) |
| `blocks-shader`, `blocks-shader-warp` | the building-block shader's materials (ShaderPresets.BlocksMaterial copies them) |
| `particles-additive`, `particles-alpha`, `particles-multiply`, `particles-premultiplied`, `particles-star-additive` | particle materials (a soft light, a star), for particle systems mod C# builds; a particle file's `multiply` and `premultiplied` blends draw with the first two's shaders (`particles.md`) |
| `fx-sparkles`, `fx-glow-burst` | particle effect prefabs (a burst of gold stars, a blue glow) |
| `fx-star`, `fx-soft-light`, `fx-spark`, `fx-ring` | particle images (Texture2D) |
| `ui-panel-brown`, `ui-panel-grey`, `ui-button-brown`, `ui-button-grey` | interface sprites, nine-sliced |
| `ui-checkbox-empty`, `ui-checkbox-checked`, `ui-bar-fill`, `ui-bar-back` | interface sprites |

```csharp
Material additive = OwnBundle.Get<Material>("particles-additive");
Sprite panel = OwnBundle.Get<Sprite>("ui-panel-brown");
```

### Building and checking it

```bash
tools/own-bundle.sh build   # Unity (batch): OwnBundleBuild.Build, into own-bundle/Linux and own-bundle/Windows
tools/own-bundle.sh check   # every object listed into own-bundle/<platform>/contents.txt, checked against the game
```

- **Sources**: `ExportedProject/Assets/OwnBundle/` (shaders written by `tools/own-bundle-shaders.py` with
  `OwnPresets.cginc` and `OwnBlocks.cginc`; materials, effect prefabs and import settings made by `OwnBundleBuild.MakeSources`).
- **The build refuses** sources that are or use the game's: an asset they depend on outside the folder (the game's
  texture in a material would be copied into the bundle), a file whose bytes a file elsewhere under `Assets/` has, two
  assets with one name, a shader that doesn't compile or isn't named `LoKR Modding/...`.
- **The check** (the no-Unity patcher's `own-bundle-check`, so it runs without Unity) lists every object in the built
  bundle and fails on a reference into any file but Unity's built-in resources, a script (bundles name scripts by
  assembly), an object named like one in the game's files (its bundles, `resources.assets`, `sharedassets0.assets`,
  ...: 16,205 names), or a texture, sound, text or mesh whose data a game object of the same class and size has. Run
  on a game bundle it refuses thousands of objects; on ours it passes (60 objects).
- **Where it ships**: the built files are tracked in `own-bundle/` (about 1 MB each, most of it the interface font), so the builder ships them
  with no Unity: the no-Unity builder's copy step (`tools/lokr-game.py`) puts the Windows one (Direct3D 11) into the
  copy of the Steam game, `LinuxPlayerBuild` and `WindowsPlayerBuild` put theirs into the Unity players. Rebuild
  after changing the sources, then check.

### Proving it in a fight

`-presetshow` (ModTools `ShaderPresetShow`) starts a shipped arena fight, brings in the test mod's five units
(`TestFixtures/ModsShaderPresets`, one preset each), plays its six sprite effects (one preset each) on the
fight's own units, checks each draws its preset from our bundle, then (with graphics) draws the warp's close-up twice
in one frame, without and with it, and checks the battlefield inside its disc changed and nothing outside it did, and
plays the mod's darkening particle (`particles/PresetDarkenFx.json`, a `multiply` blend) and checks it is drawn with
our `Particles Multiply`, darkens its spot's middle and lightens nothing (an alpha-blended grey would lighten the dark
parts). With `-capture DIR` it saves the fight, close-ups, and the warp and the darkening without and with them
(`presets-warp-without`, `-with`, `presets-darken-without`, `-with`). It quits 0 when all of it holds:

```bash
builds/linux/legends.x86_64 -batchmode -presetshow -mods ExportedProject/TestFixtures/ModsShaderPresets -capture DIR -logFile LOG
```

In the no-Unity copy the same arguments go through `tools/unityless/run-copy.sh` (Windows paths, `Z:\...`).
