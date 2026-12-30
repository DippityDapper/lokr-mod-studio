# 37. Words, icons and languages

## What you'll make

The words players read, in more than one language: Grub the Zombie's name in German, Proto Blade's story, and Fire
Slash's name and description in your own words, with the game's numbers in them. Then Fire Slash's icon from a picture
of your own, and the mod's **Languages** page, where all of Bog Raiders' text is translated side by side with the
English.

In Mod Studio, **Tutorials** at the top, then **Sounds and words**, runs these steps as a guided tutorial. (It starts
with [sounds](36-sounds.md).)

## Before you start

- Grub the Zombie, an enemy ([tutorial 7](07-art-png-frames.md)), and Proto Blade, a hero
  ([tutorial 3](03-first-character.md)), both saved.
- Fire Slash ([tutorial 13](13-first-ability.md)).

## A character's name in another language

1. Open Grub the Zombie on the workbench. In the row of buttons under the top bar, at the right, press **Words**.
2. **Words of Grub the Zombie** opens over its stats. Its first line says **Writing in English**. Under **Name**, its
   name, and **Its English name is the one typed at the top of the workbench.**
3. Click **Writing in: English ▾** (beside **Undo**, under the top bar). **Write the mod's text in** lists the game's
   languages, each named in itself, and the languages your mod adds. Press **Deutsch**. Every screen now writes German
   ([tutorial 52](52-languages-recruits-and-replaced-sounds.md)).
4. Type `Grub der Zombie` in the box. Under it: **In English: Grub the Zombie**; while the box is empty, **Not
   translated: players see the English.**

   ![Grub's name in German](images/t37-enemy-words.png)

   (In these pictures the game's characters and tiles are shown as stand-ins; in Mod Studio you see the game's own.)
5. Press **Save**. Players with the game in German read **Grub der Zombie**; a language with nothing of its own shows
   the English.

Under its name, **More names** gives it others the game picks among at random each time it shows its name (handy for a
crowd of zombies): type one beside **Add a name:** and press Enter, in the language being written. **Remove** takes one
away from every language.

## A hero's name and story

6. Open Proto Blade on the workbench and press **Words**. A hero's text is written in one place, its page
   ([tutorial 31](31-hero-page.md)): press **Portraits, roster, story**.
7. On its page, **Writing in** is at the top (in the in-program tutorial, the **Another language** step frames it).
   With **English** picked, type its story in **Its story: the hero room's description**:
   `A blade from the bogs that never leaves a friend behind.` **Its hero card** shows it as the hero room will.
8. Pick **Deutsch** with **Writing in**, and type its name in **Its name** and its story in German. Under each box,
   its English. Press **Save**.

## An ability's words

9. Back on the workbench, click Fire Slash's card and press **Edit**. Under the abilities in this mod, press **Words**.
   **Words of Fire Slash** opens over the skill card, in the language picked with **Writing in** (under **Words** in
   the side column: pick **English** for now), and its **Name**.
10. Under **Description**, **Written for you** is picked: the description is written from the sentence and changes
    with it. Press **My own words**.
11. The box starts with the words written for you. Under it, a chip for each number, such as **{damage} is 8**.
    Click in the box where the number goes, then click the chip: it puts in `{damage}`, and the game fills in each
    hero's own number at each level. Write, for example:
    `A burning blade: {damage} magic damage, and the enemy burns for 2 turns.`

    ![Fire Slash in your own words, with its value chips](images/t37-ability-words.png)

12. Under **More of the tooltip**, **Epic paragraph**, **Numbers paragraph** and **Extra paragraph** each add a
    paragraph after the description. Leave them empty for none.
13. Scroll down: **In the game's tooltip** shows it as players read it, with Proto Blade's numbers in it.

    ![In the game's tooltip, with Proto Blade's numbers](images/t37-tooltip.png)

14. Pick **Deutsch** with **Writing in** and write its name and description in German. The English is under each box.
    Leave out `{damage}` and **What's left** says the Deutsch description lost it, so the game shows no number there.

## Its own icon

15. Under the skill card, press **Change icon**. **Pick an icon** opens: press **My own picture...** under the icons.
16. **My own picture for its icon**: a PNG, or the first frame of an Aseprite, Krita or Photoshop file. Press
    **Browse…** and pick one, such as `6.png` from the example art's [`arcane-burst`](art/arcane-burst) folder, a burst
    of arcane fire. (A
    picture in your mod's `source` folder is listed under **In the mod's source folder**, with **Show it**.)
17. It is cut to what is drawn and made square, and shown as it looks in the **Skill bar** and on the **Skill card**:
    **It goes into the mod at 144 pixels.** Press **Use this picture**. The skill card under **In the game** shows
    the new icon.

    ![Fire Slash's skill card with its own icon](images/t37-icon-card.png)

    Your mod's own pictures are listed first in **Pick an icon** from now on.
18. Press **Save**.

## All the mod's text, side by side

19. On Bog Raiders' page, press **Languages**. **The mod's languages**: on the left each language, with how much of the
    English it has (such as **English · 4 texts** and **Deutsch · 1 of 4**: the counts depend on what your mod has),
    **All languages**, **+ Language** and **+ A new language…** (a language the game doesn't have:
    [tutorial 52](52-languages-recruits-and-replaced-sounds.md)).
20. Click **Deutsch** (the **Writing in** switch at the top follows). On the right, **Deutsch beside English**: each
    text says what it is (**Fire Slash: description**), shows the English, and has a box **In Deutsch**, with **Not
    translated** while it's empty and any letters the language's font lacks. **Only what's missing** shows what has no
    German yet; **Everything** shows all.

    ![The mod's languages: German beside English](images/t37-languages.png)

21. Type in the boxes. Keep everything between `< >` and `{ }` as it is: the game puts numbers and colours there.
22. Press **Save**. The strip under the top bar says **1 language file saved.**

Each language is its own file in your mod: `strings/en.json`, `strings/de.json` and so on. Fire Slash's icon is
`art/skill_icon_fire_slash.png`.

## If something goes wrong

- **"Leave without saving?" on the Languages page:** you pressed **Back** with text not saved. **Save and go back**
  keeps it; **Don't save** throws it away.
- **"Still missing in Deutsch: name; players see the English there":** a note, not an error. Its fix, **Write it in
  Deutsch**, opens the words in German.
- **"... isn't a picture the program reads (PNG, Aseprite, Krita or Photoshop)":** pick a PNG or an art program's file.
- **"... has nothing drawn in its first frame":** draw on the first frame, or pick another picture.
- **Written for you and My own words aren't there:** they show only in the language Mod Studio is in; in other
  languages the description is always your own words.
- **"The … font lacks these letters"**: the game shows a box for each letter named. Write without them, or (for a
  language of your mod's own) borrow another font.
- **The Words panel shows no name box for Proto Blade:** a hero's name and story are on its page (step 6).

## Where next

- [Sounds](36-sounds.md), if you skipped them.
- [Effects and projectiles](38-effects-and-projectiles.md).
- [Sharing your mod](25-sharing.md): the `strings` folder goes with it.
