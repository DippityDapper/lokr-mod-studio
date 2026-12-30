# 36. Sounds

## What you'll make

Proto Blade's sounds: what it plays when it is hurt, when it dies, as it walks and at the other moments the
game gives a character a sound, from the game's own sounds or from sound files of your own. Then Fire Slash's sounds:
one as Proto Blade uses it, one as it strikes. You hear each one in Mod Studio, with its animation on the stage.

In Mod Studio, **Tutorials** at the top, then **Sounds and words**, runs these steps as a guided tutorial. (It goes on
with [words, icons and languages](37-words-icons-and-languages.md).)

## Before you start

- Proto Blade, saved ([tutorial 3](03-first-character.md)), with its own art ([tutorial 5](05-art-aseprite.md)).
- Fire Slash ([tutorial 13](13-first-ability.md)), for the second half.
- A short sound of your own, as a WAV or OGG file: a cry, a grunt, a swish. Record one, or use one you're free to use
  (Kenney's free CC0 sound packs at kenney.nl have many). Put it in your mod's `source` folder.

## Open its sounds

1. Open Proto Blade on the workbench. In the row of buttons under the top bar, at the right, press **Sounds**.
2. **Sounds of Proto Blade** opens over its stats, beside the stage. At its top, **Volume in Mod Studio**: **On**
   (press it for **Muted**) and how loud, with **−** and **+**. That is only how loud Mod Studio plays to you; your mod
   doesn't change.

   ![The Sounds panel beside the stage](images/t36-character-sounds.png)

   (In these pictures the game's characters and tiles are shown as stand-ins, and each of the game's sounds is named
   **Stand-in sound**; in Mod Studio you see the game's own.)
3. Below it, a card for each moment the game plays a sound at: **When hurt**, **When its armor is hit**, **When it
   dies**, **When its turn starts**, **While it walks**, **Each step**, and for a hero **When picked for the team**,
   **When promoted**, **On victory** and **When it dies for good**. Each says what it plays now, and when.
4. Press the arrow beside **When hurt**. Proto Blade plays its hurt animation on the stage, with its sound.

## A game sound

5. On **When hurt**, press **Game sound...**. **Pick a sound** opens.
6. Type part of a name in the box, such as `hit`: the list keeps the sounds with every word typed. Press the arrow
   beside one to hear it.
7. Press **Use** beside the one you like. The card says **Plays the game's “...”** with its name.

To give it a whole hero's set at once, press **Sounds like a game hero...** at the top of the panel and click one of
the game's heroes, such as Gerald: every moment takes that hero's sound, and you can change any of them after.

## A sound of your own

8. On **When it dies**, press **My own file...**. **My own sound** opens. It says the sound your files go into the mod
   as: **Proto blade death** (its id and the moment, `ProtoBlade_death`, in words).
9. Under **Add a WAV or OGG file**, press **Browse…** and pick your file, then **Add**. (Or press **Add** beside it
   under **In the mod's source folder**.) Mod Studio checks it first: an MP3, or a file the game can't read, is refused,
   saying why.
10. It is listed under **File**, copied into the mod under the sound's name, with its length:
    **ProtoBlade_death.wav: 0.8 s, mono**, say. Press its arrow to hear it.

    ![My own sound, with one file added](images/t36-sound-file.png)

11. Add one or two more if you like. Several files are variations: the game picks one at random each time, so it
    doesn't sound the same every time. **Take out** removes one.
12. Under **Which of the game's volume sliders it follows**, leave **Effects** (a voice could follow **Voices**).
    **How loud** makes it quieter or louder, with **−** and **+**, or type a percent from 0 to 100 in **Type a %**
    beside them and press Enter.
13. Press **Use it**. The card says **Plays “Proto blade death”, the mod's own sound (1 file).** (With more
    files, it says how many the game picks from.)

**No sound** on a card takes its sound away again; the card then says what plays without it.

At the end of the cards, **A moment of your own** adds a sound the game doesn't play by itself, kept with the character
under a name you type (**battleCry**: a letter, then letters, digits and _): a cinematic, a dialog or another mod plays
it by that name. It gets a card like the others; **Take it away** removes it.

14. Press **Close** on the panel, then **Save**. Its sounds are saved with it; with a game connected, they change in it
    at once ([tutorial 22](22-live-changes.md)).

## Fire Slash's sounds

15. Click Fire Slash's card and press **Edit**. On the ability screen, under the abilities in this mod, press
    **Sounds**. **Sounds of Fire Slash** opens over the skill card.
16. It has two cards: **As it is used** (as the ability starts, before its animation) and **As it strikes** (the moment
    its animation strikes). A shot has **As the shot lands** instead. Each has **Game sound...**, **My own file...**
    and, once it has one, **No sound**, as for Proto Blade.
17. Give **As it is used** a game sound, and **As it strikes** your own file (it goes in as `fire_slash_hit`, shown as
    **Fire slash hit**).
18. Press **Play it with its sounds**. Proto Blade uses Fire Slash on the stage, and each sound plays at its moment.

    ![Fire Slash's sounds, and the look line's sound chip](images/t36-ability-sounds.png)

19. Under the sentence, the look line now ends **It plays ...** with the sounds' names in a box. That box opens the
    same panel: before, it said **no sound**.
20. Press **Save**.

The game reads what you saved: Proto Blade's moments in `units/ProtoBlade.json` (only what differs from what it
starts with), Fire Slash's two sounds in `abilities/fire_slash.json`, and your own sound files in the mod's `sounds`
folder, put there as you add them: `ProtoBlade_death.wav`, or `.1.wav`, `.2.wav` ... for variations, with a
small settings file beside them when you change its slider or loudness.

## If something goes wrong

- **"... is an MP3, which the game doesn't read; save it as WAV or OGG":** save it again from your sound program as
  WAV or OGG.
- **"... isn't a sound file the game reads (WAV or OGG)" or "the game can't read ...":** the file is damaged, or not
  what its name says (an OGG must be Vorbis, not Opus). Save it again as WAV.
- **"... plays for 12 seconds; a moment's sound is usually a second or two ...":** a warning. It plays whole each
  time; cut it shorter.
- **Use it is grey:** no file has been added yet.
- **"Nothing plays When hurt: neither the game nor a mod has a sound called ...":** the name isn't a sound any more
  (its mod was removed, or its files taken out). Press its fix, **Pick a sound**.
- **You hear nothing:** look at **Volume in Mod Studio**: it may say **Muted**.
- **"Each step plays no sound, where the game's Bravebark plays one"** (or **"When hurt, When its armor is hit, When
  it dies and 5 more play no sound, where the game's heroes play one"**): a note: the game's heroes (or enemies, for an
  enemy) have sounds there and it has none. Press **Use Bravebark's sounds** (or **Use the game's sounds**) to give
  each of those moments the game's own, or pick others. A moment you set to **No sound** isn't said.
- **"nothing in this mod plays its sound ...":** a note on the Sounds panel: one of your mod's own sounds that no
  character, ability or other file of the mod names. Use it for a moment, or take its files out of the mod.
- **The running game doesn't play a sound file you just added:** press **Reload mods**
  ([tutorial 21](21-link-to-the-game.md)), or save again.

## Where next

- [Words, icons and languages](37-words-icons-and-languages.md): names and descriptions in every language.
- [Effects and projectiles](38-effects-and-projectiles.md): how an ability looks as it flies and lands.
