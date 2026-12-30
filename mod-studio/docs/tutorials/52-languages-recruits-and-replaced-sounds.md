# 52. Languages, a hero's words and a game sound replaced

## What you'll make

Proto Marksman's mod in more than one language: its name and story in French, a language of the mod's own
(Ukrainian, which the game doesn't have), its three recruit lines and its recruit offer, and Gerald's "hurt" cry in
every fight replaced by a sound file of your own.

In Mod Studio, **Tutorials** at the top, then **Languages, a hero's words and a game sound**, walks you through it on
your own mod.

## Before you start

- A mod with a hero in it ([tutorial 3](03-first-character.md)), saved. Here it is Bog Raiders' Proto Marksman
  ([tutorial 7](07-art-png-frames.md)), with its story in English: `A gunslinger from the bogs who never misses twice.`
- A short WAV or OGG file of your own for the sound (any recording or a sound you made; never a file copied out of the
  game).
- Words, icons and the Languages page's basics: [tutorial 37](37-words-icons-and-languages.md).

## Writing in another language

Every screen with your mod's text has a **Writing in** switch: the workbench (beside **Undo**), a hero's page (at the
top), the ability screen (under **Words**) and the mod's **Languages** page. It is apart from the language Mod Studio
itself is in (Settings): the program can stay in English while you write French.

1. Open Proto Marksman on the workbench and click **Portraits, roster, story**.
2. At the top of its page, click **Writing in: English ▾**. **Write the mod's text in** lists the game's sixteen
   languages, each named in itself (once your mod has text in one, with how much: **Français · 2 of 5**), then the
   languages your mod adds.

   ![Write the mod's text in](images/t52-writing-in.png)

3. Click **Français**. The switch now says **Writing in: Français** on every screen, and **Name and story** says it
   too.
4. Type its name in **Its name**: `Proto-Tireur`, and its story in **Its story**:
   `Un tireur des marais qui ne rate jamais deux fois.` Under each box: **In English: …**, what it translates.
5. A text that has English but nothing in French yet says **Not translated: players see the English.** in orange.
   Type it and the line goes.

   ![Proto Marksman's name and story in French](images/t52-french.png)

6. Press **Save**. The French goes into `strings/fr.json`; players with the game in French read it, and the English
   wherever it has none.

## A language of your mod's own

The game has sixteen languages. A mod can add another: players then pick it in the game's options.

7. On your mod's page, click **Languages**, then **+ A new language…** (or, in **Writing in**, the same chip under
   **Languages this mod adds**).
8. **A new language**:
   - **Its id**: `uk`. Lower-case letters, digits and `-`; its text is kept in `strings/uk.json`. One of the game's own
     codes (`de`) is refused: write in it with **Writing in**, no new language needed.
   - **Its name, in itself**: `Українська`, as players read it in the options.
   - **Its letters are drawn with the font of**: **Русский**. A mod's language borrows the font, pictures and text
     direction of one of the game's. Pick one whose font has your letters.
   - Under its name: **The Русский font lacks these letters of its name, shown as boxes: ї**. The game draws a box for
     a letter its font hasn't. Here that is one letter of Ukrainian; for a language with many, pick another font.
   - **It starts in it on devices set to**: `uk, uk-UA`. A player whose computer is set to one of these sees it from
     the start, until they pick a language. Left empty, devices set to its id (`uk`).

   ![A new language: Ukrainian](images/t52-new-language.png)

9. Click **Make it**. `languages/uk.json` is written with its name, the font it borrows and the devices, and an empty
   `strings/uk.json` beside it. You now write in Ukrainian.

## Every text, in every language

10. The **Languages** page lists, on the left, each of your mod's languages with how much of its English it has. A
    language of the mod's own says which font it borrows and where it is the default, with **Change…**, and any
    letters its font lacks in all of its text.
11. Click a language to write in it (the **Writing in** switch at the top follows), or **All languages** to see each
    one under every English text.
12. On the right, every text of your mod: its characters' names and stories, its heroes' recruit lines, its
    abilities' names and descriptions, its statuses' names and descriptions. **Only what's missing** shows the texts a
    language still lacks; **Everything** shows them all.

    ![The Languages page, writing in Ukrainian](images/t52-languages.png)

13. Type in place under each English text. Under each box: **Not translated** while it's empty, the letters its font
    lacks, and a `{value}` your translation lost (keep everything between `< >` and `{ }` as it is).
14. Press **Save**.

## A hero's lines and recruit offer

15. On Proto Marksman's page, under **Met as a recruit**, click **Yes**: it is met beside the game's own heroes, three
    in a tavern to talk to, one on the road.
16. **Price in gold** and **Price in gems**: `20` and `2` with **+**, or typed.
17. **How often**: at `1`, **About 1 tavern in 3, for a party of three. As often as each of the game's heroes.** At
    `0.5`: about 1 tavern in 6. The game draws a tavern's three from its twelve heroes not in your party, one at a
    time by weight; the words say how often that puts Proto Marksman among them.

    ![Proto Marksman met as a recruit](images/t52-recruit.png)

18. **A hero in the party must have this tag** and **This achievement must be won first** hold it back until then.
19. **Where it's met**: everywhere recruits are met, or only some places. The game's three taverns are suggested
    under it: **+ Silveroak's tavern** puts it only there.
20. **Its lines** are in the dialog as players see it: its portrait and name over **What it says**, then the replies
    the party picks, **Your reply that talks to it** and **Your reply that recruits it** (its price after it), and the
    game's own reply back to the other recruits. Type each in place, in the language being written:
    `Need a sharpshooter?`, `I never miss twice, and I know my price.`, `Welcome aboard.`
21. Press **Save**. Its offer goes into `roster/ProtoMarksman.json` and its lines into the strings tables, as
    `RECRUIT_<id>_TALK`, `_TEXT` and `_JOIN`.

## Replace a game sound

22. On your mod's page, click **Sounds**. **Sounds of …** lists the game's sounds your mod replaces, then its own new
    sounds (with **nothing in the mod plays it** for one nothing names).
23. Click **Replace a game sound…**. Search the game's sounds (`gerald hit`), press ▶ to hear one, and click **Use**
    beside Gerald's hit.
24. **Your file in place of the game's**: type or browse to your WAV or OGG file and click **Add** (several take
    turns), then **Use it**. It goes into your mod as `sounds/krl_va_combatGerald_hit.wav`, the game's own name, so the
    game plays it wherever it played its own: in every fight, at the game's own volume for it.
25. You can also type a game sound's name under **or type a game sound's name:**. A name the game has no sound of is
    refused: a sound of that name would replace nothing.
26. Each replaced sound is listed with ▶ (yours), **Hear the game's**, **Change files…** and **Undo**. **Undo** puts
    the game's own back; **Put it back** brings yours back again.

    ![Gerald's hurt cry replaced](images/t52-sounds.png)

In a quick fight Mod Studio plays your file whenever the game would play its own. In a run with no sound (a picture
run), Mod Studio's log names it: `STUDIO_SOUNDS the fight plays krl_va_combatGerald_hit as the mod's own … in place of
the game's`.

## If something goes wrong

- **"… is the game's own …"** when making a language: it is one of the game's sixteen; pick it in **Writing in**.
- **Letters shown as boxes in the game:** the font your language borrows lacks them (named under the text). Pick
  another font for the language (**Change…** on the Languages page), or write without those letters.
- **"the game has no sound named …"**: check the name's spelling, or pick the sound with **Replace a game sound…**.
- **My recruit lines don't show:** they show only while **Met as a recruit** is **Yes**; without lines the game shows
  plain ones with the hero's name.

## Where next

- [Sharing your mod](49-share-this-mod.md): its checks name a status with no words and texts a language still lacks.
- [Sounds](36-sounds.md): a character's and an ability's own sounds.
