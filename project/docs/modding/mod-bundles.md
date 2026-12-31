# Unity asset bundles in mods

Most content needs no Unity: JSON, PNG and WAV files cover units, quests, maps, battlefields,
images, sounds, rigs and sprite effects (`README.md`). What a file can't express ships as a Unity
asset bundle:
- particle effects;
- unit models;
- animated scenery, new battlefield or map prefabs;
- any other prefab;
- shaders of your own (`shader-presets.md`, "Shaders from your own bundle").

```
Mods/my-mod/bundles/Linux/scenario.my-mod
Mods/my-mod/bundles/Linux/units.my-mod
Mods/my-mod/bundles/Windows/scenario.my-mod
```

`bundles/` can also be inside the mod's packages (`packages/my-knight/bundles/Linux/units.my-knight`).

## Names

- **Folder:** the platform the bundles were built for: `Linux`, `Windows`, `OSX` or `Android`.
  The game reads only its own platform's folder. A mod with bundles for other platforms only gets
  a warning, and its other content still loads.
- **File:** the game bundle its assets belong to, a dot, and a name of its own. Use your mod id:
  `scenario.my-mod`. The game bundles are `images`, `scenario`, `stuff`, `sounds`, `templates`,
  `units` and `spritesheets`; a bundle of only your own shaders and materials is `shaders.my-mod` (content API
  3.27, `shader-presets.md`, "Shaders from your own bundle").
  - The name must be the bundle's name in Unity (the name it was built with), not just the file
    name: two loaded bundles can't share one. A bundle named exactly like a game bundle
    (`scenario`) can't load beside the game's own, and is refused.
  - The `.manifest` files and the platform-named manifest bundle Unity writes beside the bundles
    are ignored, so a build folder can be copied as it is.

## What the game does with them

Every asset in `scenario.my-mod` is an asset of the game's `scenario` bundle, by its name (the
asset's file name in Unity, without the extension, ignoring case):
- a new name adds an asset: a unit definition's `Model`, an ability's effect or projectile, a quest
  assigner's `mapPrefab` or a quest's encounter can name it;
- a shipped name replaces the shipped asset everywhere the game loads it;
- if two mods have the same asset, the later mod in load order wins (a report conflict).

Loose files (`assets/`, `mod-assets.md`) come before bundles, and bundles before the game's own.

| Bundle | What a mod ships in it | Used by |
|---|---|---|
| `units` | unit prefabs (the model a unit definition's `Model` names) | fights, headless fights (timing read from the prefab) |
| `scenario` | effects (`...FXMega`), projectiles, adventure map prefabs | abilities, fights, headless projectiles (motion read from the prefab), quest assigners' `mapPrefab`, `map.json` `base` |
| `templates` | battlefield prefabs | quests' `encounters`, `board.json` `base` |
| `images`, `stuff`, `sounds`, `spritesheets` | sprites and other assets loaded by name | wherever the game loads them |

## Building

Build with Unity 2020.3.18f1, for the platform's standalone target, with the game's scripts in the
project, so the prefabs' components are the game's classes. The mod tools project will
set this up from your own copy of the game. Until then, the reconstruction builds the test
fixtures this way (`Assets/Editor/HeadlessTools/ModBundleFixtureBuild.cs`):

A bundle names each component's script by assembly, namespace and class. When the game moves a
class to another assembly, bundles built before can't find it ("missing script") and must be
rebuilt. That happened twice. On 2026-10-28 (content API 2.0) the fight rules moved to
`Ironhide.Legends.Rules`, among them the rig (`ExoSkeletonData`, `ExoSkeletonDataAsset`,
`ExoSkeletonAnimator`) and the battlefield components (`EncounterTemplate`, `EncounterDefinition`,
...). The game's own Linux bundles and the fixtures were rebuilt (`tools/build-linux.sh bundles`,
`mod-bundles`). On 2026-10-30 (content API 3.0) the fight's views moved to
`Ironhide.Legends.FightView`: unit views and outlines, effects, battlefield props and decorations,
the fight HUD pieces (portraits, skill and confirm buttons, their assets), cameras and the sprite
sheet loaders. Both projects' bundles were rebuilt again.

```csharp
BuildPipeline.BuildAssetBundles(output, new[]
{
	new AssetBundleBuild { assetBundleName = "scenario.my-mod", assetNames = new[] { "Assets/MyMod/MyEffectFXMega.prefab" } }
}, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneLinux64);
```

Assets the prefabs use (materials, textures, particle prefabs) are copied into the bundle.

**Made in the kit**: a particle effect in the mod's sources
(`source/effects/<name>/`: the effect prefab with its parts beside it) is built into the mod's
`scenario` bundle by the Mods window's "Build bundles for this Editor" (or its inspector's button,
which says when the bundles are out of date) and by the export, for each platform the Unity can
build. Start one from a game's effect (the Templates window, Effects: a variant of it and its parts,
so what you change is yours), from the kit's Example one (a burst of dots on Unity's built-in
particle shader, nothing of the game's in it) or from its Empty one (a part whose particles you set
up yourself; Assets > Create > LoKR > Particle effect). A variant of a game's effect copies what it uses of
the game's into the bundle (its particle atlas makes it about 3.6 MB); the Example one is about
50 KB. For now the reconstruction builds them; the tools project doesn't have the kit's bundles
module yet.

## Checking

```bash
tools/check-content.sh --mods default --units MyUnit --encounters combat_myFight
```

`--mods` opens every bundle and loads every asset in it. It reports:
- a misnamed or unreadable bundle;
- a second bundle with a name already loaded;
- a prefab with a missing script (a component whose class the game doesn't have).

`--units` accepts a model from a mod's `units` bundle, and fights the unit headless with its
timing. `--added` lists the battlefields a mod's bundles add.

## Limits

- Scenes can't come from mod bundles.
- A bundle refers to game assets by copying them in. It doesn't share them with the game's bundles.
