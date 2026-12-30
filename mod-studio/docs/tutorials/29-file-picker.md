# 29. The file picker

## What you'll make

Proto Blade's art picked with **Browse…** instead of typing its path: in Mod Studio's own file picker, which shows each
art file's first frame and the animations in it, or in your computer's own file picker. Every box in Mod Studio that
asks for a file or a folder has **Browse…** beside it.

## Before you start

- Proto Blade on the workbench ([tutorial 3](03-first-character.md)), with `proto-blade.aseprite` and
  `proto-marksman` in Bog Raiders' `source` folder (tutorials [5](05-art-aseprite.md) and [7](07-art-png-frames.md)).

## Open the picker

1. Open Proto Blade on the workbench. Under **Body and animations**, press **Change**, then **My own art**.
2. Press **Browse…**, beside the box at the top of **Your own art**.

   If your computer has a file picker of its own, Browse opens that one instead, and Mod Studio dims and says
   **Choose in your system's file picker**. To follow along here, press **Use Mod Studio's picker** on that note (on
   Windows, first turn the system's picker off: see the end of this page).
3. **Choose your art** opens, at the art Proto Blade uses now (else the folder you last picked from, else the mod's
   `source` folder).

   ![Choose your art, with proto-blade.aseprite picked](images/t29-picker.png)

4. Look round it. On the left, places (those your computer has): **Home**, **Desktop**, **Documents**,
   **Downloads**, **Pictures**, **Mods folder**, **This mod**, then **Recent** (folders you picked from lately) and
   **Drives** (**Computer** and your drives). In the middle, the folder's entries: folders first, then only the files
   this box takes, each with its kind's icon and size. At the top, the path bar, with the back and up arrows. On the
   right, the preview.

## Pick Proto Blade's art

5. Click **This mod**, then open the `source` folder: double-click it, or click the arrow at the end of its line.
6. Click `proto-blade.aseprite`. The preview shows its first frame, with **Aseprite file**, **Canvas: 96 × 84
   pixels** and **Animations:** followed by the animations Mod Studio finds in it, in its own names.
7. The main button now says **Use “proto-blade.aseprite”**. Press it (or double-click the file, or press Enter). The
   picker closes and the art is used at once, as **Use** does: the stage draws Proto Blade from it.

## Frames in folders

8. Press **Change**, **My own art** and **Browse…** again. Open `proto-marksman`, then its `Idle` folder, and click
   `0.png`. The preview says **Frames are read by their folder, so “Idle” is used, with every frame in it.** and **To
   use every animation, pick “proto-marksman”.**

   ![A PNG frame picked: its folder is used](images/t29-png-frame.png)

9. Press the up arrow twice and click `proto-marksman`: **Folder with 9 animations**, and the button says **Use
   “proto-marksman”**. That's what you'd pick for Proto Marksman ([tutorial 7](07-art-png-frames.md)). Press
   **Cancel**, and **Cancel** again: Proto Blade keeps its art.

## Typing and the keyboard

10. Click the path bar (or press Ctrl+L) and type `blade`. The list keeps only the names holding it, and the line
    under the list says **Names with “blade”: ... of ...**. Typing anywhere in the picker types into the path bar too.

- In the path bar, `~` is your home folder, a path ending in `/` opens that folder, Tab completes a name, and Enter
  opens a folder or picks a file.
- Arrows, Page Up, Page Down, Home and End move in the list; Backspace or Alt+Up goes up a folder, Alt+Left goes back,
  Esc cancels.
- **Hidden files** (or Ctrl+H) shows hidden files and folders. The line under the list counts what it leaves out:
  hidden entries, and files this box doesn't take (**... files that aren't art not shown**).
- The picker remembers the last folder of each kind of box, the folders you picked from, and **Hidden files**.

The mods folder works the same way: on the **Mods folder** page (**Change folder** on your mods page), **Browse…** under
**Another folder** opens **Choose the mods folder**, folders only, and its preview says which mods a folder holds. A
folder typed in the path bar that isn't there yet can be picked too: the button says **Make “...” and use it**.

## The system's file picker

11. Press **Settings** at the top right, and scroll down to **Files**. **Use the system's file picker** is ticked when
    your computer has one Mod Studio can open: KDE's or the GNOME one on Linux, Windows' own on Windows. The line under
    it says which.

    ![Settings: the system's file picker](images/t29-settings.png)

12. Untick it to have **Browse…** open Mod Studio's own picker every time. The system's pickers show no previews of your
    art.

## If something goes wrong

- **Browse seems to do nothing:** the system's picker opened behind Mod Studio's window. Find it, or press **Use Mod
  Studio's picker** on the note.
- **The main button is grey:** what's selected can't be used here. A folder without art says **there is no Krita
  file, Aseprite file, Photoshop file or PNG frame in it**.
- **"There is nothing called “...” in ..."**: the name typed in the path bar isn't in that folder. Check its spelling.
- **"... can't be used here (...)."**: the file typed isn't a kind this box takes.
- **A file you expect isn't listed:** it's hidden (tick **Hidden files**), or not a kind this box takes.
- **The character has only an idle animation:** you picked a frame or the `Idle` folder. Pick the character's folder
  itself (`proto-marksman`).

## Where next

- [Your own art from Aseprite](05-art-aseprite.md), [Krita](06-art-krita.md), [Photoshop](26-art-photoshop.md) or
  [PNG frames](07-art-png-frames.md).
- [A hero's page](31-hero-page.md): pictures for its portraits, with **Browse…** too.
