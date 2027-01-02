# 44. Importing older mods

## What it's for

You made heroes, enemies and abilities for the older mods: the DLL mod's `Mods` folder (`RLHeroes`,
`EnemiesDefinitions`, `HeroRoster`, `NewAbilities`, `AbilityIcons`, `Portraits`, `Exoskeletons`, `Localization`,
`Sounds`), the BepInEx loader's further folders (`FXMega`, `Projectiles`, `Characters`, `Languages`) or the Lab's
projects. **Import older mods** brings them into Mod Studio, many at once: each hero and enemy becomes a character you
open on the workbench, each ability opens on the ability screen, and their portraits, sounds, icons, new looks, roster
entries and text come with them. The Lab's adventures and atlases come too, with the maps drawn in the Lab: they open
on your mod's **Adventures** page. You see what each piece becomes before anything is written.

## Before you start

- A mods folder picked in Mod Studio ([tutorial 2](02-first-mod.md)).
- The older mods somewhere on your computer: the Steam game's `legends_Data/Mods` folder, or a copy of it. Mod Studio
  only reads them; it never changes them.
- To try it without mods of your own, use the example beside Mod Studio: `docs/tutorials/art/older-mods/Mods` holds
  **Bog Pack**, a small older mod made for this tutorial (a hero, an ability, two portraits, three sounds, an icon and
  text in two languages).

## Open the importer

1. On the **Mods** page, click **Import older mods…**. On a mod's page, the same button imports everything into that
   mod instead of new ones.

   ![Import older mods on the Mods page](images/t44-mods.png)

2. Click **Pick a folder…** and pick a whole `Mods` folder, or one mod's folder in it. **Pick files…** takes single
   files too: one hero's units file, one ability, one portrait. You can also drag folders and files from Explorer (on
   Linux, your file manager) onto Mod Studio's window.

   ![Picking what to import](images/t44-pick.png)

## Read the list

3. Each older mod has a card: what it holds (its heroes by name, enemies, abilities, portraits, sounds, new looks,
   icons, text) and the mod it goes into. Click **Show its pieces** to see every piece:

   ![Bog Pack's pieces](images/t44-list.png)

   - A ticked piece says what it becomes: the hero's units file, the ability's file, the portrait's picture, the sound
     the hero plays at a moment, the text table of a language. Click a piece to untick it.
   - A piece that can't be taken is unticked and says why: a Lua script (the game no longer runs Lua), a file in a
     place the old mod never read, a file that is broken. Bog Pack's `bog_quest.lua` and `README.txt` are like that.
   - Names the game has renamed since (`oportunity_attack` is `opportunity_attack` now) get their new ones, and the
     piece says so.
4. Choose where it goes:
   - **A new mod for each** makes one mod per older mod, named after its folder (`Bog Pack` becomes `bog-pack`).
     **All into one mod** puts them all together; type its name.
   - **Ids the game already has**: an older mod could replace one of the game's own heroes or abilities by using its
     id. **Replace the game's, as the old mod did** keeps that: the game's unit or ability is changed wherever the game
     uses it. **Rename mine** keeps the game's and gives yours a new id (with a number after it) instead. An id another
     mod in your folder already has is always renamed, since a mod can't replace another mod's.

## Import

5. Click **Import**. A bar shows how far it is (hundreds of pieces take a few seconds), then Mod Studio checks every
   character and ability it brought in.
6. The report lists each mod: the files written, its characters with the problems the checks found, and its abilities
   with theirs. Each problem has its fix beside it, as on the workbench: a fix opens the character on the workbench with
   the fix done (or its picker open), and an ability's own fix changes its file at once. **The game reports** lists
   errors the game finds reading the imported mods: they come from the old mods' own files, such as two abilities
   defining one modifier.

   ![The report](images/t44-report.png)

7. Click **Open mod**. The hero is there like any character you made:

   ![Bog Pack's mod](images/t44-mod.png)

   Open it: its name, levels, portraits, sounds, roster entry and story are on the workbench and its hero page. Its
   ability is on the ability screen, with its icon and name. Most older abilities open in the advanced view, since the
   sentence only says the kinds it knows.

## What becomes what

| In the older mod | In Mod Studio |
|---|---|
| `RLHeroes`, `EnemiesDefinitions` (KeyValues text) | characters, in `units/` as the game's JSON |
| `NewAbilities` | abilities, in `abilities/` |
| `HeroRoster/legend_…` or `companion_…` | the hero's roster entry, `roster/<hero>.json` (a recruit offer of the BepInEx loader becomes the game's) |
| `Portraits/<hero>/<hero>_MINI.png`, `_BIG`, `_BANNER`, `_MAP`, `_MAPMINI`, `_CHALLENGE` | the hero's portraits, in `assets/images/` |
| `Sounds/<unit>/<unit>_<moment>.wav` (`-1`, `-2` … more versions) | sounds the character plays at that moment, in `sounds/` |
| `AbilityIcons/<icon>.png` | the icon of every ability whose icon is that name, in `art/` |
| `Exoskeletons/<atlas>.png` | a new look: the hero's own body, the game's body with the picture's parts (`assets/units/<hero>Rig/`) |
| `Localization/<name>_<language>.txt` | the mod's text in that language, `strings/<language>.json` |
| `FXMega`, `Projectiles`, `Characters` (BepInEx loader) | effects, projectiles and part rigs, in `assets/` |
| `Languages/<id>.json` (BepInEx loader) | a language of the mod's own, `languages/<id>.json` |
| The Lab's character and ability projects | the same, their `$names` made the game's |
| The Lab's adventure projects (`LokrAdventureLab/<id>`) | an adventure (`adventures/`, `assigners/`), the map drawn in the Lab (`assets/scenario/<id>Map/`) and its combat quests (`quests/`) |
| The Lab's atlas projects (`LokrAtlasLab/<id>`) | an atlas of your own (`atlases/<id>.json`), or polaroids on the game's atlas (`atlases/main.patch.json`) or on the Lab atlas they add to; their pictures in `art/atlases/`, the music in `music/` |
| The Lab's encounter projects (`LokrEncounterLab/<id>`) | a place to fight (`assets/templates/<id>/board.json`) and a fight on it (`encounters/<id>.json`), its music in `assets/music/` |

Not taken, with the reason in the list: Lua scripts (quests and fights), a Lab encounter project with nothing to
fight or on an arena the game doesn't have, the old mod's settings (`properties.txt`) and fallback pictures, and a new look for a body none
of the mod's characters is drawn in (the old mod changed every unit drawn with it, which a mod can't do).

## The Lab's adventures, atlases and fights

- An adventure keeps its quest groups, each node's group, extra quests and forced quest, its default quest, food,
  gold and items. Open it from the **Adventures** page: it is on the adventure screen like one you made
  ([tutorial 60](60-an-adventure-of-your-own.md)).
- A map drawn in the Lab becomes a map of your mod's, named after the adventure (`bog_roadMap`), with its nodes, its
  roads through the Lab's points and its picture at the size the Lab drew it. The game walks a road one way, so each
  road now leads away from the start. Open it on the map screen ([tutorial 61](61-a-map-of-your-own.md)) to check where
  its picture sits on the base map.
- A Lab combat quest becomes a quest of the game's kind on its fight, with the Lab's two reward tiers. When its fight's
  enemies come only with a quest setting (the wolf road's do), a small C# file of your mod sets it on arrival, as the
  Lab did. A Lab quest with a game quest's id is left to the game's, as in the Lab. One fighting a Lab encounter fights
  the fight that encounter becomes; when the encounter isn't there or can't be taken, the quest is left out (and taken
  off the groups and nodes naming it): the list says so.
- An atlas of the Lab's own becomes yours, its polaroids where the Lab stood them, their pictures, unlocks and briefs
  with them ([tutorial 59](59-an-atlas-of-your-own.md)). One that added polaroids to the game's atlas adds them to it.
- A Lab encounter becomes a place to fight and a fight of the same name, open on the battlefield screen
  ([tutorial 69](69-a-place-to-fight.md)) and the encounter screen ([tutorial 70](70-fights.md)):
  - the place is the Lab's arena with only the hexes the Lab opened walkable, the party's places (four, as the game
    seats the whole party), its units, decorations (units out of the fight) and the props the arena has, its painted
    floor as the game's floor tiles. The Lab's empty field isn't one of the game's places, so a forest field of the same
    size stands in;
  - the fight's weighted variants become groups of units, one taken by weight each fight; a unit that spawned only by a
    chance keeps its chance; a unit of a higher level is its unit of that level;
  - its exploration becomes sleeping groups, woken when the party comes near or steps on their hexes, with their
    music and cinematic played as they wake;
  - its music (a WAV of the project's, or a game song), its start cinematic (its comments as the fight's lines with the
    Lab's translations, moves, faces, waits, the camera and the bars) and its Play camera box (and Lock zoom) are kept.
  What can't be kept is in the list, piece by piece.
- The report lists what the game's checks find in the adventures, atlases, maps, fights and places it brought, each
  with **Open**. Share this mod lists the same.

## When the older mod changes

8. When the author updates an older mod, import it again, from its folder or from wherever you downloaded the new
   version (a folder of the same name): Mod Studio finds the mod it went into before, and its card says **again into**
   that mod. Only what changed is written, under the same ids as before (a hero renamed the first time keeps its new
   id, whatever **Ids the game already has** says now). A file or a text you changed in Mod Studio since is kept as you
   left it, never overwritten: the report counts what was kept and names the files. To take the author's version of
   one of them instead, delete that file and import again. A piece the author took out of the mod stays in yours.

The older folder itself is never loaded by the game: it isn't a mod of today (it has no `mod.json`), so nothing loads
twice. Once you are happy with the import, you can put the older mods away.
