# Variants of game assets: variants/<name>.json

A variant is "this game asset, but different": a game effect, projectile or unit view, copied with your changes.
"The fireball, green and 20% bigger" is one small file, with no Unity, no prefab and no bundle. The game copies
the asset when it first needs the variant, applies the file's changes, and uses the copy by the variant's name,
as it uses its own assets:

- an effect: an ability's `CastFXId`, `AttachEffect`, a hit's `EffectName`, `AddFxToPosition`;
- a projectile: a projectile action's `Model`;
- a unit view: a unit definition's `kind`.

```
Mods/my-mod/
  variants/GreenFireball.json      a variant named GreenFireball
  variants/green_blur.png          an image it swaps in (any path from the file's folder)
```

`variants/` can also be in a package. Subfolders are for you; only the file name counts. If two mods have a
variant of the same name, the last mod in load order wins.

```json
{
	"base": "FireballProjectile",
	"hue": 95,
	"scale": 1.2
}
```

## Settings

| Setting | What it does | For |
|---|---|---|
| `base` (needed) | the asset to copy: a game effect, projectile or unit view by the name the game uses (`FireballExplosionFXMega`, `FireballProjectile`, `OrcWarrior`), or a mod's (its sprite effect, particle effect, projectile, bundled prefab or another variant) | all |
| `kind` | `effect`, `projectile` or `unit`; leave it out and the base's kind is found (an effect is looked for first, then a projectile, then a unit view) | all |
| `hue` | degrees to turn every colour it has by, on the colour wheel: its images (recoloured copies of its own sprites, texture sheets, particle textures and a unit's rig, frames its animations switch to as well), its particles' colours, its sprite and line colours. 95 turns the game's orange fire green, 200 blue, -30 red | all |
| `saturation`, `brightness` | multipliers for the same (0 grey or black, 1 as it is, above 1 stronger) | all |
| `tint` | a colour that multiplies everything it draws, after the hue: sprites (as its animations change them too), particles' start colours, lines, a unit's rig. A multiply only darkens towards the colour, so orange tinted green goes brown: use `hue` to change a colour, `tint` to shade one | all |
| `scale` | its size: a number or `[x, y]`. An effect's parts, a projectile, a unit's drawing (its place on the board, its bars and its attach points' rules stay) | all |
| `speed` | how fast it plays: animators, frame animations, particles, and an effect's own timings (0.5 is half speed) | effects, projectiles |
| `texture` | one PNG that every sprite and particle image it shows is drawn from instead (a unit: its rig's texture, which must have the same layout) | all |
| `textures` | `{ "the image's name": "my.png" }`: a sprite, a sprite's texture or a particle texture, by name, swapped for your PNG. The pivot is kept and it shows at the same size | all |
| `sound` | a sound group in place of every sound it plays (an effect without a sound gets it) | all |
| `sounds` | `{ "its sound group": "yours" }` | all |
| `particles` | multipliers for every particle system it has: `color`, `size`, `rate` (bursts too), `speed`, `lifetime`, `gravity` | all |
| `hide` | `["a part's name", ...]`: switches those parts (its children) off | all |
| `attachPoint` | moves the effect to another of the unit's attach points | effects |

Colours, vectors and the rest are written as in particle files (`particles.md`): `"#ff8800"`, `"orange"`,
`[1, 0.5, 0]`; `[x, y]` or one number for a scale. The images `texture` and `textures` swap in are drawn as they
are, without the hue. Recoloured copies are made once, when the variant is first used. A run without graphics
(a headless check) only recolours the colours.

## What a variant never changes

- **How a fight goes.** A projectile variant flies as its base does: the rules take the base's motion. A unit
  variant's animations are timed as its base's are. Headless fights and replays give the same results with or
  without variants. This is why a unit's variant has no `speed`; a unit with other animations needs its own rig
  (`mod-assets.md`). To change some parts of a unit's drawing, not its whole look, repaint its rig
  (`mod-assets.md`, "Repainting a game rig"); a unit can use both, the variant's look applying to the repaint.
- **The base itself.** The variant is a copy, and the parts its effects show are copied too. Materials it swaps
  images on are copies. The game's own fireball is unchanged unless you name the variant after it.

## Replacing the game's asset

A variant named as its base replaces it everywhere. `variants/FireballExplosionFXMega.json` with
`"base": "FireballExplosionFXMega"` copies the game's explosion and is used in its place. The report lists it as a
replacement. Another variant of it then builds on the replaced one: its tint and speed multiply.

## Finding names

The names are the ones the game's content uses. Effects are the `EffectName`s and `CastFXId`s in the shipped
abilities (`ExportedProject/Assets/Resources/packages/*/*/abilities/`). Projectiles are the `Model`s, and unit views are unit
definitions' `kind`s. When `textures`, `sounds` or `hide` names something the asset doesn't have, the warning lists
what it has (its images, sounds and parts), for example:

```
my-mod: variants/GreenBurst.json: hide: it has no part "Smoke" (its parts: Charred, FireCenter, FireFlames, ...)
my-mod: variants/GreenBurst.json: sounds: it plays no "boom" (it plays: krl_sfx_combatArcaneMage_fireballExplosion)
```

## Errors and checks

Every problem names the mod and the file, and the game goes on without the variant:

```
my-mod: variants/X.json: "base" is missing: name the game's (or a mod's) effect, projectile or unit view this is a variant of
my-mod: variants/X.json: base "Firebal" isn't an effect, projectile or unit view the game or a loaded mod has ...
my-mod: variants/X.json: speed: a unit's variant can't change its speed ...
my-mod: variants/A.json: its bases go round: A -> B -> A
my-mod: variants/X.json: tint: "greenish" isn't a colour (write "#ff8800", ...)
```

`tools/check-content.sh --mods DIR` builds every variant and reports them as the game would.

## Example

`ExportedProject/TestFixtures/ModsParticleFiles/particle-files` has three variants:

- `variants/FixtureGreenFireball.json`: the fireball projectile, turned green (`"hue": 95`), 1.2 times as big,
  with bigger particles.
- `variants/FixtureGreenBurst.json`: the fireball's explosion, turned green the same way, 1.2 times as big, at
  0.8 speed, with 1.5 times as many particles, its blur image swapped for the mod's `green_blur.png`.
- `variants/units/FixtureGreenOrc.json`: the orc warrior, tinted and drawn 1.25 times as big.

Its ability `particle_fixture_fireball` flies the first and shows the second at the hit.

## How it's built

- `Model/Content/ModVariants` (rules) reads a variant's `base` and `kind`. It follows a variant to the asset it is
  made from (`Root`), which `ProjectileMotionTable.CreateMotion` and `UnitAnimationTimelines.For` use. It serves
  the variants to `AssetBundleManager.FindAsset` before mods' loose files and bundles and the game's own.
  `ModVariants.Builder` is registered by the view (`FightViewServices`).
- `View/Game/FX/ModVariantLooks` makes each variant once per content set, under ModEffects' inactive holder. It
  copies the base, and the effect parts the base shows (FXMega actions' parts), then applies the overrides. A
  particle system that ignored its parents' scale grows with the copy: it scales by hierarchy when its parents
  aren't scaled, or by its sizes otherwise.
- `View/Game/FX/VariantLook`, on each copy, does what an animation would undo. It sets the animators' speed,
  recolours and tints colours that animations set, swaps or recolours sprites that animations switch to, and swaps
  a unit rig's texture each frame, after the game's scripts. Recoloured copies of the game's images are read
  through the graphics card, since the game's textures aren't readable (`VariantLook.Recoloured`). A sprite
  is unpacked from the atlas it is packed in (the game packs its effect sprites tightly into 4096 px atlases) into
  an image of its own size, drawn from its mesh, before it is recoloured (`VariantLook.SpriteImage`). A texture
  sheet's frames are then packed into one texture, as Unity needs. A variant of a
  variant starts again from the game's own images (`VariantLook.OriginOf`).
- `ModEffects.FxMega` and `ModEffects.Projectile` ask for variants after a mod's own sprite effects, particle
  effects and projectiles.
- It needs no new prefab, scene or bundle, so it works the same in the moddable game made without Unity.
- Tests: `ModVariantsTests` (EditMode) check each kind's overrides applied with the base unchanged, the motion
  and the timelines, a replacing variant and a variant of it. `ModParticlesTests.BrokenFilesAreReportedWithTheirModAndFile`
  checks the errors and warnings. The player's "mod particles" smoke step flies and shows two variants in a fight.
