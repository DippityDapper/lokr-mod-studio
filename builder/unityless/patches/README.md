# Data fixes as patches, project-only content as loose files (no-Unity package 3, 2026-12-24)

The moddable copy made without Unity plays the Steam game's own data (its scenes, bundles and `resources.assets`)
with our code compiled into it. This folder holds what the builder applies to that data after the text step
(`add-text`), and records why the list is what it is.

## The builder's step

```bash
unityless-patcher apply-patches tools/unityless/patches/patches.json "$GAME/legends_Data" "$COPY/legends_Data"
unityless-patcher check-patches tools/unityless/patches/patches.json "$GAME/legends_Data"   # writes nothing
```

`apply-patches` finds every patch's object in the copy's bundle, checks the values the patch expects, sets the
patch's values and writes the bundle back (uncompressed; Unity loads that as it is), only in the copy: it refuses a
folder inside a Steam library. Any patch it can't find or whose expected values differ fails the step (exit 1), so a
game update that moved or changed an object stops the build instead of patching the wrong thing; `check-patches`
runs the same finding and checking against the Steam game alone, for a new game version. The game's files are read,
never written.

## The format (format 1)

```json
{
	"format": 1,
	"patches": [
		{
			"id": "credits-tint",
			"why": "one line: what it fixes and where the reconstruction fixed it (commit)",
			"bundle": "scenes",
			"scene": "krlegendsmainmenu",
			"object": "CanvasMainMenu/SafeArea/MainScreen/Content/Root/ButtonPanel/MainButtons/Credits",
			"component": "Image",
			"expect": { "m_Color.r": 1, "m_Type": 0 },
			"set": { "m_Color.g": 0.5, "m_Sprite": { "class": "Sprite", "name": "Skipicon" } }
		}
	]
}
```

| Key | Meaning |
|---|---|
| `id`, `why` | a short name, and one line saying what it fixes (and the reconstruction's commit that fixed it there) |
| `bundle` | a file of `StreamingAssets/AssetBundles/Windows` (`scenes`, `scenario`, `templates`, `stuff`, `units`, ...) |
| `scene` | in the `scenes` bundle, the scene holding the object (its `m_SceneHashes` name the file) |
| `object` | the GameObject's path from its root, names joined by `/`; the second and later of same-named siblings are `Name[1]`, `Name[2]` |
| `component` | the component to patch: a Unity class (`RectTransform`) or a script's class, short (`Image`) or full (`UnityEngine.UI.Image`); left out, the GameObject itself |
| `asset` | instead of `object`: an asset by `{ "class": ..., "name": ... }` (a Sprite, a Material, a ScriptableObject) |
| `index` | which one, when several match (counted from 0); several without it fail |
| `expect` | field paths and the values the shipped object must have; a reference is `{ "class", "name" }` (or `null`) |
| `set` | field paths (`m_Color.g`, `m_AnchoredPosition.x`, as the bundle's type tree names them) and values: numbers, `true`/`false`, text, or a reference to an object of the same bundle by `{ "class", "name" }` (in the object's file or one it already names), or `null` |

A patch holds only our values and references to the game's objects by path and name, never the game's data, so the
release's quote check passes over it. Finding an object and its fields: `unityless-patcher objects BUNDLE CLASS
FILTER` lists objects with their GameObject paths, `dump BUNDLE PATHID [FILE]` prints one's fields.
Not supported yet (nothing needs them): files without type trees (`level0`, `sharedassets0.assets`,
`resources.assets`), adding or removing objects, references to another bundle.

## The inventory: what the reconstruction changed against the shipped data (2026-12-24)

`git diff base-game-export` compares two exports with different GUIDs, script references and Unity
re-serialization, so it was compared with GUIDs replaced by the referenced file's name, script references, export
numbering and the editor's re-save differences (document order, number formats, material and controller layouts)
normalised: about 12,700 of the project's data files are the shipped ones, moved; the rest differ as listed here.

| Change in the project | Needed in the copy | How |
|---|---|---|
| Continue arrows of the 8 comics, the fight's tap-to-continue arrow and skip icon on their full-texture sprites (`c37422521`) | no | the shipped sprites keep their full rect (the comic arrow 112×109, the skip icon 128×128) around a trimmed texture rect; only the ripped sprite assets had lost that padding, so only the rebuilt bundles stretched them |
| Font materials' shader and keywords, TMP's Mobile Distance Field, Alpha8 atlases (`fbf5308aa`), ExoSkeleton shaders (`866e7d390`), the rebuilt shaders (`4d5a2fd12`), Resources shaders, TMP scale ratios | no | they bring the rebuilt (OpenGL) data back to what the Steam game ships; the copy plays the shipped materials and Direct3D shaders |
| UnityEvent targets' assembly names (`Ironhide.Legends` to `Ironhide.Legends.FightView`, in prefabs and scenes) | no | the copy compiles one `Ironhide.Legends.dll`, the name the shipped data uses; `events` resolves all 2,371 shipped persistent calls exactly as the shipped DLL does (the same 6 shipped calls miss with both) |
| Fight and map screens split into `krlegendsfightscreens` / `krlegendsmapscreens` (AB16e), the map's settings button calling `OptionsWindowButton.Open` | no patch: code (package 2) | the shipped scenes still hold their screens, and their own calls resolve |
| `combatTest_Quick`, the smoke test's battlefield (`Assets/Game/Battlefields/Dev`) | yes | loose: `Resources/builtin/templates/combatTest_Quick/board.json` (below) |
| Input Manager: the D-pad as `Horizontal`/`Vertical` on joystick axes 7 and 8 (L5) | no | Linux's hat axes, wrong on Windows; the gamepad override is on for Linux players only |
| Root canvases' scale 0 to 1 (main menu, metagame), animation curve tangent modes, controller states inline, particle labels, mixer parameter ids, the splash screen setting | no | the editor's re-save of exported data; the runtime sets a screen canvas's scale, and the copy keeps the shipped `globalgamemanagers` |
| Serialized fields dropped (`LevelManager.currEncounterIndex`, `RewardViewConfigAsset.darknessConfig`) or added (`EncounterTemplate.things`) | no | `fields` compares every script the bundles serialize with our code; no project data sets the added ones on shipped objects |
| `SaveGameScriptableHolder` layout in the type-tree-less `resources.assets` | no | its 2 instances are never loaded (`layouts`, unchanged since the spike) |
| WAV headers, case-collision copies, sprite renumbering, the ~5,700 ExoSkeleton sprites rebuilt from their atlases (`Recovered/ExoSprites`), TMP font assets' editor character lists, lighting data (extraction repairs and editor data) | no | the copy uses the shipped data as it is |
| The text content (`Resources` JSON) | yes | `add-text` (the spike) |
| The kit fixtures smoke-mods plays (`TestFixtures/*`) | already loose | they are mod folders; a fixture's bundles need their Windows build (`bundles/Windows`, built with Unity by the kit, `ModBundleFixtureBuild`), and the forwarding assemblies below |

So `patches.json` starts empty: no data change the moddable game relies on needs a field patch. The engine is here
for the next one (it was proven on a scratch list: a button tinted, a sprite reference found by name in another
file of the bundle).

## Project-only content: the game's own loose assets

`BuiltInAssets` (Rules, `Model/Content`) serves assets no shipped bundle has from spec files in
`Resources/builtin/<bundle>/<name>/` (`board.json`, as a mod's `assets/` folder has it), built at load by the view's
builder (`BuiltInBoards`, registered in `FightViewServices`) and kept. `AssetBundleManager` asks it after the game's
bundles (a bundle's asset of the same name wins, so the Unity build keeps its prefab), and mods still replace it.
Resources text reaches the copy through `add-text` with nothing more to do. A built-in variant may name one of its
base's variants in `"from"` and give only what it changes, so the file holds our values and none of the base's:

```json
{ "base": "combatArena_L1_1", "variants": [ { "name": "Encounter_01", "from": "Encounter_01",
  "enemies": [ { "unit": "OrcWarrior", "position": [13.2, -5.823125] }, { "unit": "OrcArcher", "position": [11, -5.823125], "flipped": true } ] } ] }
```

`BuiltInAssetsTests` keeps it the prefab of the same name (`ModBoards.Describe` of both, settings in any order):
change the prefab's lineup and the board.json together.

## Mods' bundles: forwarding assemblies (`../facades.py`)

A bundle built with Unity from the reconstruction (the kit's mod bundles, the fixtures') names each script's assembly
as the project splits them (`Ironhide.Legends.FightView.dll`, `.Rules.dll`, ...), while the copy has them all in
`Ironhide.Legends.dll`; without help every such component is a missing script there (smoke-mods: "kitdots.prefab has
a missing script"). The copy needs no runtime code: `tools/unityless/facades.py --game GAME --build BUILD --patcher PATCHER --copy COPY` writes one
assembly per split name holding only type forwarders to `Ironhide.Legends.dll` (every public top-level type) and lists
them in the copy's `ScriptingAssemblies.json`. With them smoke-mods' "mod assets" step (every asset of the fixture
mods' Windows bundles loaded and checked) passes in the copy; without them it fails. A builder step after `make-copy.sh`.

## Checks for the builder

After compiling, `unityless-patcher events GAME_DATA OURS_DIR` (every persistent call of the shipped bundles against
our code; exit 1 on a miss the shipped DLL doesn't have too is the thing to look at: compare with OURS_DIR set to
`GAME_DATA/Managed`), `fields GAME_DATA OURS_DIR` (serialized fields of every bundled script, ours against shipped)
and `layouts` (the type-tree-less files) show a code change that would silently lose or break shipped data.
