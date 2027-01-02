# 25. Sharing your mod

## What you'll make

A zip of Bog Raiders that other players can install and play in LoKR Moddable, the modded game the LoKR Moddable
installer makes ([tutorial 1](01-install.md)). You learn where your mod's files are, what goes in the zip, and what
must never go in it. **Share this mod…** on the mod's page checks it and makes the zip
([tutorial 49](49-share-this-mod.md)).

In Mod Studio, **Tutorials** at the top, then **Get your mod ready to share**, runs the checks as a guided tutorial.

## Before you start

- A mod with something in it (tutorials [3](03-first-character.md) to [20](20-ability-checks.md)), tried in the game
  ([tutorials 21 to 23](21-link-to-the-game.md)).

## Where your mod's files are

Your mod is a folder in your mods folder, named by its id: the path is on its page in Mod Studio, under its name
(`.../LoKR Mods/bog-raiders`). Mod Studio writes the game's own files straight into it as you save; there's no export
step. Inside:

```
bog-raiders/
  mod.json                  its id, name, version, the version of the game's mod support it was made for, the mods it needs
  units/                    your characters (one file each)
  roster/                   your heroes' places on the hero roster
  abilities/                your abilities
  strings/en.json           names, descriptions and stories, in English (other languages beside it: strings/fr.json)
  assets/units/<id>Body/    your characters' frames, made from your art (or the parts you repainted)
  assets/scenario/<Name>/   your projectiles and effects made from art (or effects/<Name>/, projectiles/<Name>/)
  particles/, variants/     your particle effects, and your copies of the game's effects
  sounds/                   your own sound files
  art/                      your own skill icons
  source/                   your art files, and Mod Studio's own notes (the game never reads this folder)
```

## Check it

1. On the mod's page, click **Share this mod…**: it runs every check of every character, ability, sound and file in
   your mod, the same ones the screens show, and lists what it found with the way to each
   ([tutorial 49](49-share-this-mod.md)).
2. On the mod's page, press **Languages**: each language says how much of the English it has. Fill in what's missing,
   or say in your notes which languages are complete ([tutorial 37](37-words-icons-and-languages.md)).
3. Play it through in the moddable game ([tutorial 23](23-test-fights.md)). With Play in developer mode, **F8** in the
   game lists the mods' problems.

## Set its version

4. On the share page (or the mod's page, under **Its settings**), type its **Version**, such as `1.0.0` (numbers joined
   by dots), then press Enter: it is written into `mod.json` at once. Raise it each time you share a new one (**Raise
   to 1.0.1** on the share page). Check its **Name** too: players read it in the game's Mods menu.
   - **Mods it needs** are kept for you. When you save something that uses another mod of your folder (a hero whose
     level 2 pick is one of the Pixel Prototype's abilities, an ability applying another mod's status, a look, a sound,
     a picture), Mod Studio adds that mod with the versions that work: the one you have now or newer, up to its next
     major version (Pixel Prototype 0.1.0 gets `>=0.1.0 <1`), so its compatible updates still load for players. Under
     each need the card says what uses it (**BogKnight's level 2 pick uses Earthshatter from Pixel Prototype**), and
     when nothing does any more (you put abilities of your own in place of the placeholders) the next save takes it
     out. Each change is said in a line with **Undo** beside it; a need you undo stays out until what you use of that
     mod changes, and the card offers **Add it back**. A need still in use can't be removed: the card says what uses
     it. To add one Mod Studio can't see (your C# needs it), click one of your other mods (**+ Swamp Art**) or type a
     mod's id: it says **Added by you** and stays until you remove it. Beside each, you can type the **version** it
     must have, such as `>=1.2 <2` (empty: any version). The game won't load your mod without them, and the card says
     so when one in your mods folder is missing or of another version.
   - **When a mod you need is updated**, the card says so: **Pixel Prototype is now 0.2.0; your mod was last checked
     with 0.1.0: try it and mark it checked.** Play your mod with the new version, then press **Checked** (or
     **Checked: needs 0.2.0 or newer**, when your mod now relies on what the update brought). A new major version
     outside the versions your mod says work is said in red: the game won't load your mod with it until you try it
     and press **Checked**, which lets it in. The workbench says the same beside a character using that mod.
   - Picking another mod's ability on the workbench works like one of yours: the checks count it while that mod is on,
     and say which mod is switched off or missing when it isn't. **Edit** on it offers **Make a copy** in your mod,
     which takes its place; once nothing else of yours uses that mod, the need goes.
   - **Loads after**: mods the game loads first when they are there (it still loads yours without them).
   - **Sharp pixels**: tick **All its pictures drawn with sharp pixels** for a mod of pixel art (`"filter": "point"`):
     its looks, particle pictures, bodies, portraits and icons keep each pixel a sharp square. A look or particle
     layer can still say otherwise on the effects screen.
   - When another mod that is on has a character, ability or look of the same id, the card lists them (**Character
     ProtoBlade: also in Pixel Prototype**): with both on the game uses the one that loads later. New ones Mod Studio
     makes are numbered past the other mods of your folder (**Proto Blade 2**), as a second copy in one mod is.
   - **Ids renamed for old saves**: if a new version renames a hero, unit, item, quest or adventure, type the old id
     and the new one and press **Add**: a player's save using the old id keeps its run.
   Anything the game can't read is refused under its box, with why, and nothing is written.
5. Never change its id (`"id"`, and the folder's name) between versions: players' saves know the mod by it.

## Make the zip

6. **Make the zip** on the share page writes `bog-raiders-1.0.0.zip` holding `bog-raiders/mod.json` and the rest, so a
   player unzips it straight into their `Mods` folder ([tutorial 49](49-share-this-mod.md)).
7. It leaves **`source/` out**: players don't need your art files, and Mod Studio's notes in it can hold the paths of
   files on your computer. A repainted body's paint file (`source/repaint/`) holds the game's own pictures, so it must
   never be shared ([tutorial 30](30-repaint-a-game-body.md)). To let others build on your work, share the rest of
   `source/` separately, after looking inside it. Your C# project's build files are left out too.
8. It writes a short `README-bog-raiders.txt` into the zip (named after your mod, so it never takes the place of a
   `README.txt` of your own, which goes in as it is): what it adds and its version, the mods it needs, how to install
   it, and credits. The Examples' art (the Pixel Prototype Player's heroes, PVFX Foundry's effects, Kenney's chime) and
   these tutorials' art (the same heroes and effects, and Kenney's Grub) are free to use, credit not needed but kind:
   the README gives it when an Example's art is in your mod (credit the tutorials' art yourself, as its
   [README](art/README.md) does); anyone else's work needs its own licence, so say so in a `README.txt` of your own
   beside `mod.json` if you use some.

## Never share anything from the game

9. A mod must **never** hold the game's own art, sounds, data or text copied out of the game: not its characters'
    pictures, not its icons, not its files. They belong to the game's makers.

    You don't need them: a mod names the game's content by its id (a body borrowed from one of the game's units, a game
    ability picked for a hero, a fight to test in), and each player's game loads it from their own copy. Mod Studio
    writes only names into your mod, never the game's files. Don't copy any in yourself, and don't use pictures taken
    from the game as "your own art".

## How players install it

10. **Players install LoKR Moddable once** with its installer (from the `lokr-mod-studio` repository's Releases page,
    https://github.com/DippityDapper/lokr-mod-studio/releases), as you did in [tutorial 1](01-install.md).
11. **They unzip your mod into its `Mods` folder** (`LoKR Moddable/game/Mods`), so the folder holding `mod.json` sits
    directly in `Mods`, and press Play in Steam.
12. **Turning it off:** the game's title screen has a **MODS** button listing the mods; select one to switch it off or
    on (from the next start).

Point players to the players' guide, `project/docs/release/players.md` in the `lokr-mod-studio` repository: it has all of
this, and what to do when something goes wrong.

## If something goes wrong

- **Players see nothing of the mod:** the folder is one level too deep (`Mods/bog-raiders/bog-raiders/mod.json`). The
  folder holding `mod.json` must sit directly in `Mods`.
- **The game says the mod needs a newer version:** the player's modded game is older than the one you made the mod
  with. Running the newer LoKR Moddable installer updates it.
- **A save breaks after the mod is removed:** the save uses things the mod added. Put the mod back to go on with it.
- **A player reports a problem:** the game's options window (and its pause menu) has a **BUG REPORT** button that
  writes one zip with the logs, the mods, the save and the fight in progress. Ask for that file; nothing is sent by
  itself.

## Where next

- Back to [the list of tutorials](README.md).
