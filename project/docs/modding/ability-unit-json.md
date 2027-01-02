# Abilities, units and stats as JSON

Abilities, modifiers, traits and AI brains (`balance/abilitiesscript`), unit definitions
(`balance/unitdefinitions`) and unit stats (`balance/unitstats/UnitStats.json`) are JSON. Until
2026-10-19 they were Valve-style KeyValues text, and the JSON keeps the same names and nesting.
The game reads them into the same trees as before (`Model/Content/KeyValuesJson`), so every
field means what it did.

Where they are: shared abilities (common attacks, traits, AI) stay in `balance/abilitiesscript`;
each hero's, and each enemy family's own abilities and units, are in its content package
(`Resources/packages/heroes/<hero>/`, `packages/mountain/trolls/`, ...: `units/` and
`abilities/`). In a mod, put them in `units/` and `abilities/` (the mod is a package) or the old
`balance/...` folders; files and patches match by name either way (`README.md`).

Every field, event, action (with its parameters), AI consideration, expression function and flag
value the parsers read is listed in `ability-unit-reference.md`, generated from the code.

Comments (`//`, `/* */`) are allowed, as in the game's other JSON. A mod's file in these folders
must be JSON: KeyValues text is refused with an error naming the converter.

## The shape

```json
{
	"my_fireball": {
		"AbilityBehavior": "POINT_TARGET | AOE",
		"Icon": "Fireball",
		"AbilityCooldown": 3,
		"AbilitySpecial": {
			"01": { "var_type": "FIELD_FLOAT", "aoeRadius": 1 },
			"02": { "var_type": "FIELD_EXPRESSION", "damage": "ceil(stat(%CASTER,#attackDamage)/2)" }
		},
		"OnAbilityAction": [
			{ "TrackingProjectile": {
				"SourcePos": "unitPosition(%SOURCE, #CastPoint)",
				"TargetPos": "%TARGET",
				"Model": "FireballProjectile"
			} },
			{ "ApplyModifier": { "Target": "%TARGET", "ModifierName": "burning" } }
		],
		"Modifiers": {
			"burning": { "Icon": "Burn", "OnAdded": [] }
		}
	}
}
```

- **One object per file.** Each top-level key is an ability (or, for unit files, `"units"`
  holding one object per unit; for stats, `"stats"`). A file may hold several abilities.
- **Action lists are arrays.** An event (`OnAbilityAction`, `OnAdded`, `OnProjectileHitUnit`, …)
  and any parameter holding actions (`Actions`, `OnSpawn`, …) is an array of one-key objects,
  each `{ "ActionName": { parameters } }`. Order matters and an action may repeat. An action
  whose name starts with `#` is switched off (kept, not run).
- **Name lists are arrays.** A unit's `skills` and `skillPool`, and each level of its
  `skillProgression`, are arrays of ability ids:
  `"skillProgression": { "1": ["shield_of_retribution"], "2": ["a", "b", "c"] }`.
- **Everything else is an object**, and a key appears once in it. A unit id given twice in one
  file (under `units` and as a character's level, say) keeps the first and logs an error for the
  other, as one given in two files does; it used to stop the whole file loading. A skill a unit
  lists twice (or its default attack among its skills) is added once, with a warning.
- **Values.** A number is a JSON number. Flags stay one string (`"UNIT_TARGET | PASSIVE"`), as do
  expressions (`"stat(%CASTER, #rangedAttackRange)"`, `"%aoeRadius"`). `true`/`false` read as
  `1`/`0`.
- **Text that looks like a number.** A few shipped values keep their exact text as a string
  (`"1.0"`, a stray `"1\""` in `mine.json`), because some fields are read as whole numbers from
  text and `"1.0"` reads as 0 there. Write new numbers as plain JSON numbers.

## Inheritance

An ability can inherit another: `"InheritsFrom": "heavy_strike"`, then only what differs. A
variant is a few lines:

```json
{
	"heavy_strike_plus": {
		"InheritsFrom": "heavy_strike",
		"Icon": "HeavyStrikePlus",
		"AbilitySpecial": { "01": { "var_type": "FIELD_FLOAT", "damage": 6 } }
	}
}
```

- A field it sets replaces the parent's whole, an event's action list included.
- `AbilitySpecial` values merge **by name**: its `damage` replaces the parent's `damage` whatever
  the entry key (`"01"`), and names the parent hasn't are added.
- Modifiers are shared, not copied (modifier ids are global): it can apply its parent's modifiers
  by name, a child of a trait has its parent's passive modifiers, and its own `"Modifiers"` add to
  them (with new ids).
- Parents can inherit in turn (in any file, mods included). An unknown parent or a circle is an
  `ERROR PARSING` in the log, and the ability isn't loaded.
- `tools/check-content.sh --abilities heavy_strike_plus` shows its parents and modifiers, and
  reports modifiers its actions name that no ability defines and `AbilitySpecial` values nothing
  uses.

## Characters

A unit file can hold `"characters"` beside (or instead of) `"units"`: a character is all its levels
in one place, each level a unit definition of its own id, as the game uses them.

```json
{
	"characters": {
		"myKnight": {
			"base": "Hero",
			"levels": {
				"MyKnightLvl1": { "UniqueId": "MyKnight", "Model": "HumanGeraldLightSeeker", "defaultSkill": "gerald_swing", "stats": { "health_max": 8 } },
				"MyKnightLvl2": { "stats": { "health_max": 10 } },
				"MyKnightLvl3": { "stats": { "health_max": 12 } }
			}
		}
	}
}
```

- Levels are in order. Each inherits the one before it (the first inherits `base`), leads to the
  next (`nextLevelArchetype`), and has its place as its `level` stat (1, 2, 3), unless it sets
  any of these itself.
- Everything else is a unit definition's fields, so a level lists only what changes.
- The first level needs its own `UniqueId`: one inherited from a hero's level 1 would make two
  level-1 units with the same id, which the game refuses.
- A hero has three levels, as the shipped ones do: it is promoted on the map up to its last, and its
  abilities are picked at levels 1 to 3 (`skillProgression` needs all three; the hero room shows
  them). The hero panels (the roster's room, the map's hero details) have **1 slot at level 1 and 3 at
  levels 2 and 3**, as every shipped hero fits: a choice beyond them shows nowhere in those grids (the
  map's level pickers offer up to 3 a level), though it never breaks them (2026-12-24). A level choice
  must be a skill the player uses, with an `AbilityAPCost`: an always-on trait there is left as an
  empty slot, offered by no picker, and named in developer mode's problems; traits go in `skills`. The game drops a next level whose id ends in 4 (`...Lvl4`), and a hero promoted to level 4
  stops with an error. In the kit, a unit's Ranks add and remove levels as prefab variants, and its
  checks say what a hero's ranks lack (AB11i).
- **The shipped heroes and companions are written this way**, one file each in
  `balance/unitdefinitions/Characters/` (`RLHumanGeraldLightSeeker.json`, `MinionRanger.json`, ...):
  20 characters, moved out of `RLHeroes_new.json` on 2026-10-26. Every unit definition the game
  builds from them is the same as before, field by field (`CharacterFileTests`, the
  `units/definitions` golden).
- `tools/character-export.sh RLHumanGeraldLightSeekerLvl1 out.json` writes a character's file (to
  copy, rename and change for a new one).
- **A hero's tags** (`cinematicTags`, `|` between them) are how quests, dice challenges and fights find
  it: every hero has `Hero`; a legend `Legend` and `ct_legend` (with the `LEGEND` state,
  `"states": {"LEGEND": 1}`, its legend frame in fights and what the run's end looks for); a companion
  `Minion` and `ct_minion` (the party's level counts them); its own name tag (`Gerald`); and its
  **challenge skills**, which dice challenges ask for (`"requirements": {"any": ["ct_social",
  "ct_legend"]}`) and quests look for (`{"heroByTag": "ct_craft"}`): `ct_might`, `ct_magic`,
  `ct_athletics`, `ct_craft`, `ct_survival`, `ct_ranged`, `ct_social`, `ct_stealth`, `ct_perception`,
  `ct_knowledge`, `ct_wisdom`, `ct_holy`, `ct_unholy` (by how often the game's quests ask; its heroes
  have two to four). A hero with no challenge skill takes part in no dice challenge:
  `tools/check-content.sh --units <its first level>` and Mod Studio's hero screen warn of it.
- **A roster hero gets its place's tags when its files leave them out** (since 2026-12-28, fix22;
  `HeroRoles`): `Hero`; `Legend`, `ct_legend` and the `LEGEND` state for a hero its roster file marks
  `"legend": true`; `Minion` and `ct_minion` for a companion; at every level, and the log's
  `[content] Heroes: given ...` line says what each got. Before, a mod legend whose file had no tags (a
  character Mod Studio made before then) was no legend to the game: the forest's Roadside Quarrel
  (`MorningQuarrel`, "Try to calm down the party", for a hero with `ct_social` or `ct_legend`) was
  greyed with no other reply, and the player was stuck. The game's own heroes carry them all already,
  so they are given nothing (`HeroRolesTests`).
- **Patches find units by id.** A mod patches a character's file like any other
  (`Characters/RLHumanGeraldLightSeeker.patch.json`, with `{"characters": {"RLHumanGeraldLightSeeker":
  {"levels": {"RLHumanGeraldLightSeekerLvl2": {...}}}}}`). A patch still written against the old
  file (`RLHeroes_new.patch.json` with `{"units": {"RLHumanGeraldLightSeekerLvl2": {...}}}`) keeps
  working: the part naming a unit another file defines is applied to that file, and the log says
  so.

## Shader presets

- `shader` draws the unit's view with one of our shader presets (`shader-presets.md`):
  `"shader": { "preset": "outline", "color": "#FF3B3B", "width": 3 }`. A unit inheriting one keeps it unless it
  names its own (`{ "preset": "none" }` turns it off); a bad one is reported and the unit draws as the game does.

## Sounds and the skill bar

- `soundConfig` holds `assetId` (the sound groups the unit loads, `|` between them) and `sounds` (a
  sound for each moment: `death`, `receiveDamage`, `startTurn`, ...). A unit inheriting one may give
  only `assetId`, keeping its base's sounds (since 2026-11-16: before, a `soundConfig` without
  `sounds` stopped every unit from reading).
- The skill bar shows every skill a unit can use at once: its default attack, then its abilities
  that aren't passive (traits). The keys 1 to 5 reach the first five; a unit with more gets more
  slots in the bar's row, without a key (since 2026-11-16: the bar had five slots and threw past
  them). The kit's checks say when a unit has more than five.
- A hero's roster entry, portraits and lore: `../content-checks.md` ("Adventures and the roster"),
  `mod-assets.md` ("A hero's six portraits"); its lore is the text key `UNIT_<its Name>_LORE`.

## Areas, events and hit tags

- **An ability's area** (`AOE` in its flags) has a shape, `AbilityAOEKind`: `RANGE_CIRCLE` (the hexes
  up to `AbilityAOERange` from the hex aimed at, or from the caster with `AbilityAOECenterOnCaster`),
  `RANGE_TUNNEL` (a line from the caster through the hex aimed at) or `RANGE_CONE` (since 2026-11-16:
  the game declared cones but filled no hex). A cone spreads from its caster toward the hex aimed at:
  the hexes 1 to `AbilityAOERange` away (and at least `AbilityAOEMinRange`) within half its angle of
  that line. Its angle is `AbilityAOEWidth`, in degrees; 60 when it has none, which takes one side
  of the hexagon around the caster: 1 hex next to it, then 3, 3, 5 further out. Directions are taken
  on the hex grid, so a cone is the same on every board. The area only shows the player what the
  ability reaches; its actions pick who it touches, with the same shapes: a target helper's `Kind`
  (`ActOnTargets`' `Target`: `{"Kind": "RANGE_CONE", "Center": "%TARGET", "Radius": 3, "Width":
  60, "Teams": "TEAM_ENEMY"}`, its cone from `SourcePos`, else from its `Source` unit) and
  `ActOnHexas`' `Kind` (`RANGE_CONE` from `Origin` toward `End`, its angle `Width`). No shipped
  ability uses a cone.
- **Events the game never sends.** The parser takes three ability events and ten modifier events
  that nothing in the game sends, so actions under them never run: an ability's `OnAttackStart`,
  `OnAttackAction` and `OnAttacked`; a modifier's `OnAbilityEnd`, `OnAttackStart`,
  `OnAttackAction`, `OnAttackEnd`, `OnAttacked`, `OnPreAttack`, `OnPostAttack`, `OnAttack`,
  `OnUnitMoved` and `OnHitPreResultGlobal`. The ability check warns of each, naming what to use
  instead (`OnAbilityStart`, `OnAbilityAction`, `OnPreHit`, `OnHitStart`, `OnPostHit` on the unit
  hit, `OnUnitEnteredNode` for each hex a unit steps on). One shipped modifier has one
  (`modifier_opportunity_attack_miss_move_return`'s `OnAttacked`); it never ran, and still doesn't.
- **A hit's tags.** `Hit`'s and `QueueHit`'s `Tags` take the game's own: `MELEE`, `TARGETED`,
  `PROJECTILE`, `MAGICAL`, `AOE`, `MODIFIER`, `ENVIRONMENTAL`, `RAY`, `REFLECTED`, `INTERNAL`,
  `FREEZEDAMAGE`, `BURNDAMAGE`, `CANTBEBLOCKED`, `CANTBEDODGED`, `CANTBESHIELDED`,
  `GLARE_SUPER_RAY`, `GLARE_TOWER_OR_CRYSTAL` and `HEX_BLAST_FIRST_TIME`. Any other stops the ability
  loading, and the error names these. A tag of a mod's own (for its modifiers to test with
  `hasTags(hitTags(%HIT), #MYTAG)`) is added in the hit's `InitActions` with `AddHitTag`, which
  takes any. A ranged hit is `#PROJECTILE`, not `#RANGED`.

## Testing an ability

`tools/check-content.sh --abilities id` checks how an ability is written (above). To see what it
does, write an NUnit test with `AbilityTest` (`Assets/Scripts/Ironhide.Legends.Checks`, Editor
only; in the game project or the mod tools project, where the kit readies the editor for it). It puts a caster and targets on a bare board headless (nobody acts on their own), has the
caster use the ability on its turn, and reports what happened:

```csharp
AbilityTest.Result arrow = AbilityTest.Of("ranger_poison_arrow").By("MinionRanger").On("OrcWarrior").AtDistance(3).ThenRounds(2).Run();
Assert.IsTrue(arrow.Got("OrcWarrior", "modifier_new_poison"));
Assert.Greater(arrow.Damage("OrcWarrior"), 0f);
Assert.IsEmpty(arrow.Errors);
```

- **Builder:** `Of(ability)` or `OfModifier(id)` (a modifier alone, on the first target, `For(turns)`),
  `By(caster)`, `On(targets...)` (the first in front at `AtDistance(hexes)`, default 1, the others
  beside it), `AtItsHex()` (aim at the hex), `Times(n)`, `ThenRounds(n)` (effects over turns),
  `WithLoadout(json)` (a change to the caster's kit, as a spawn's `loadout`), `WithSeed(n)`.
- **Result:** `Used` ("unit: ability"), `Damage(unit)` and `ArmorBroken(unit)`, `HealthBefore` /
  `HealthAfter`, `ModifiersAdded` / `ModifiersRemoved` and `Got(unit, modifier)`, `Misses`,
  `Events` (the fight's last events in words), `CombatLog`, `Errors`, and `Warnings` (an ability
  that didn't finish, or that was used but did nothing: often a caster whose rig can't play the
  ability's animation, so its action never fires).

C# mods and tests can also follow abilities as they happen: `GameEvents.On<AbilityUsedEvent>`,
`ModifierAddedEvent`, `ModifierRemovedEvent`, `DamageTakenEvent` (every hit, `Damage` action and
health removal), `KitChangedEvent`, or the fight API's events of the same names
(`Stage.Control`).

## Converting KeyValues

```bash
tools/kv-to-json.sh --mod path/to/my-mod --write
```

This converts a mod's KeyValues files in these folders. Without `--write` it only checks them, and
the JSON goes to `test-output/kv-json/` for a look. It proves each file reads back as the same
tree before replacing anything. A block that repeats a key outside an action list can't be JSON;
the tool names it so you can keep the one you mean (the game reads repeats differently per block:
some take the first, some the last, `AbilitySpecial` takes them all).

KeyValues patches (`name.patch.txt`) are not converted: write them as JSON patches
(`content-checks.md`, "Patches"). In a JSON patch an action list is an array, so it is replaced
whole.

## Effect names

`CastFXId` and `EffectName` name an effect of the game's or a mod's. Leave the line out for none. A name nothing has
is left out in the fight and reported once; `check-content --abilities` warns of it and of an empty one. An action
that fails for another reason is ended and logged, and the fight goes on.
