# 44. Importing older mods

## What it's for

You made heroes, enemies and abilities for the older mods: the DLL mod's `Mods` folder (`RLHeroes`,
`EnemiesDefinitions`, `HeroRoster`, `NewAbilities`, `AbilityIcons`, `Portraits`, `Exoskeletons`, `Localization`,
`Sounds`), the BepInEx loader's further folders (`FXMega`, `Projectiles`, `Characters`, `Languages`) or the Lab's
projects. **Import older mods** brings them into Mod Studio, many at once: each hero and enemy becomes a character you
open on the workbench, each ability opens on the ability screen, and their portraits, sounds, icons, new looks, roster
entries and text come with them. You see what each piece becomes before anything is written.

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

Not taken, with the reason in the list: Lua scripts (quests and fights), the Lab's encounter, adventure and atlas
projects, the old mod's settings (`properties.txt`) and fallback pictures, and a new look for a body none of the mod's
characters is drawn in (the old mod changed every unit drawn with it, which a mod can't do).

## When the older mod changes

8. When the author updates an older mod, import it again, from its folder or from wherever you downloaded the new
   version (a folder of the same name): Mod Studio finds the mod it went into before, and its card says **again into**
   that mod. Only what changed is written, under the same ids as before (a hero renamed the first time keeps its new
   id, whatever **Ids the game already has** says now). A file or a text you changed in Mod Studio since is kept as you
   left it, never overwritten: the report counts what was kept and names the files. To take the author's version of
   one of them instead, delete that file and import again. A piece the author took out of the mod stays in yours.

The older folder itself is never loaded by the game: it isn't a mod of today (it has no `mod.json`), so nothing loads
twice. Once you are happy with the import, you can put the older mods away.
