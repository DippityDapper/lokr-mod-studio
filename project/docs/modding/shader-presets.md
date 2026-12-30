# Shader presets and our own bundle

Ready shader effects a mod picks and tunes from its data, with no Unity and no shader of its own: a unit's
definition or a sprite effect's `fx.json` names a preset and its values, and the game draws it with our own
shaders. They work the same in the Unity build of the moddable game (the native Linux player) and in the no-Unity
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

## Our own bundle

The presets' shaders and materials live in **our own asset bundle**, `lokr-modding`, beside the game's bundles
(`StreamingAssets/AssetBundles/<Linux|Windows>/lokr-modding`). It holds only our own work: the shaders
(`LoKR Modding/Glow`, `Outline`, `Dissolve`, `Tint`, `Flash`, `Warp`, and a particle shader for each of the particle
files' blends: `Particles Alpha`, `Particles Additive`, `Particles Multiply`, `Particles Premultiplied`), their
materials, two particle effects and interface pieces, from our art or Kenney's CC0 art (`CREDITS.md` in its
sources). It refers to the game's assets only by name, looked up at runtime, and never contains them.

The game loads it at start (`OwnBundle`); mod C# finds its assets by name, as lower-case file names:

| Name | What |
|---|---|
| `preset-glow`, `preset-outline`, `preset-dissolve`, `preset-tint`, `preset-flash`, `preset-warp` | the presets' materials (ShaderPresets copies them) |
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
  `OwnPresets.cginc`; materials, effect prefabs and import settings made by `OwnBundleBuild.MakeSources`).
- **The build refuses** sources that are or use the game's: an asset they depend on outside the folder (the game's
  texture in a material would be copied into the bundle), a file whose bytes a file elsewhere under `Assets/` has, two
  assets with one name, a shader that doesn't compile or isn't named `LoKR Modding/...`.
- **The check** (the no-Unity patcher's `own-bundle-check`, so it runs without Unity) lists every object in the built
  bundle and fails on a reference into any file but Unity's built-in resources, a script (bundles name scripts by
  assembly), an object named like one in the game's files (its bundles, `resources.assets`, `sharedassets0.assets`,
  ...: 16,205 names), or a texture, sound, text or mesh whose data a game object of the same class and size has. Run
  on a game bundle it refuses thousands of objects; on ours it passes (56 objects).
- **Where it ships**: the built files are tracked in `own-bundle/` (about 150 KB each), so the builder ships them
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
