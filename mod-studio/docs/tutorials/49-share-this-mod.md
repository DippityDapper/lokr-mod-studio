# 49. Share this mod

## What you'll make

`bog-raiders-1.0.0.zip`: Bog Raiders checked from end to end and zipped the way players install it. **Share this
mod…** runs every check Mod Studio has on everything in your mod, lists what it found with the way to each, and makes
the zip only when nothing stops it.

In Mod Studio, **Tutorials** at the top, then **Get your mod ready to share**, walks you through it on your own mod.

## Before you start

- A mod with something in it (tutorials [3](03-first-character.md) to [20](20-ability-checks.md)), or an Example
  ([tutorial 3](03-first-character.md#start-from-an-example)).
- What a shared mod holds and what it must never hold: [tutorial 25](25-sharing.md).

## Open it

1. Open your mod's page (on the Mods page, **Open** beside it).
2. Click **Share this mod…** (top right, across from **Delete mod**). The share page opens and its checks start at
   once: a bar shows what they check now.

## Its name and version

3. **How players see it** has the two things players read in the game's Mods menu: its **Name** and its **Version**.
   Type in either and press Enter: it is written into `mod.json` at once. Anything the game can't read is refused
   under the box, with why, and nothing is written.
4. Raise the version each time you share a new one: **Raise to 1.0.1** does it for you. Under it, Mod Studio says the
   version you shared last; sharing the same version again is a warning, so players can tell the new zip from the old.
5. Its **id** (`bog-raiders`) never changes here: players' saves know your mod by it.

   ![How players see it, and the checks](images/t49-share.png)

## The checks

6. **Checks** runs the same checks the screens show, on your mod's files as saved (the zip holds them as saved):
   - your mod's `mod.json`, as the mod page's red card does (the game won't load it: a mod it needs is missing, or of
     the wrong version);
   - every character, as the workbench and the importer check it (its body, stats, abilities, roster and portraits,
     sounds and words, unit fields), and whether the art file it is drawn from is still there;
   - every ability, as its screen checks it, with its C# actions, its sounds, and the effects and projectiles it names;
   - your C#, compiled as the game compiles it, each error and warning at its file and line;
   - the game's own checks of every unit (its two short duels) and every ability, and anything the game says reading
     your mod;
   - your sounds' files;
   - **capital letters**: two files whose names differ only in capitals (`Banner.png` and `banner.png`), and a name in
     your mod's files written with other capitals than the file on disk (`sounds/Bell.wav` for `sounds/bell.wav`).
     Both work on Windows, which ignores capitals, and fail for players on Linux.
   - changes you haven't saved yet (save them first: the zip won't hold them).
7. What they found is listed with **errors first**, then warnings. Each says where it is (**Character Bog Brute ·
   Abilities**) and has its way there: **Open** takes you to its character (with its problems shown), its ability or
   its effect; a character's problem has its fix as a button (the same as on the workbench); a C# message has **Open in
   editor**; a file has **Show**.

   ![What the checks found](images/t49-checks.png)

8. Fix them, come back to the mod's page and click **Share this mod…** again, or click **Check again**.

## Make the zip

9. **The zip** says what goes in (the folder `bog-raiders`, so many files, its size) and what is left out: your art
   files and Mod Studio's notes in `source/`, and your C# project's build files. A short `README-bog-raiders.txt` goes
   in beside `mod.json`: what your mod adds, its version, the mods it needs (with their versions), how to install it,
   and the credits (the Examples' art packs, when an Example's art is in it). A `README.txt` of your own beside `mod.json` goes in as
   it is.
10. **Saved in** is where the zip goes (at first `LoKR Shared Mods` in your Documents). **Browse…** picks another
    folder (never your mod's own).
11. Click **Make the zip**. While an error is left it stays grey, and says why under it: a mod with an error isn't
    shared. With only warnings left, tick **Share it anyway with its warnings** if you are sure.
12. Mod Studio writes `bog-raiders-1.0.0.zip` and shows it in your file browser. Send that file to players.

    ![The zip made](images/t49-zip.png)

## How players install it

13. They unzip it into their LoKR Moddable's `Mods` folder (`LoKR Moddable/game/Mods`), so the folder `bog-raiders`
    (holding `mod.json`) sits directly in `Mods` ([tutorial 25](25-sharing.md#how-players-install-it)). The README in
    the zip tells them how too.

## If something goes wrong

- **Make the zip stays grey:** read the line under it. Fix the errors in the list, or tick **Share it anyway** when
  only warnings are left.
- **"You shared version 1.0.0 already":** click **Raise to 1.0.1** (or type the version you want).
- **"The zip can't be saved inside the mod's own folder":** pick another folder with **Browse…**.
- **A capital letters warning:** rename the file (or write the name as the file is on disk), then **Check again**.

## Where next

- [25. Sharing your mod](25-sharing.md): what a mod holds, what must never be in it, how players install it.
- Back to [the list of tutorials](README.md).
