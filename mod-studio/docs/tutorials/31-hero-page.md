# 31. A hero's page: portraits, roster, story

## What you'll make

Proto Blade's own page, where it becomes a finished hero: its portraits in every place the game shows a hero, drawn from
its body or from a picture of yours; its place on the hero roster; the skills quests' dice challenges ask it for; how
players meet it as a recruit; and its story.

In Mod Studio, **Tutorials** at the top, then **A hero's page**, runs these steps as a guided tutorial.

## Before you start

- Proto Blade drawn from its Aseprite file ([tutorial 5](05-art-aseprite.md)). A game unit's body works too, with less
  to place.

## Open its page

1. Open Proto Blade on the workbench. Under the top bar, press **Portraits, roster, story**.
2. Its page opens. Across the top: the back arrow, its name, a button saying what's left to look at (**Nothing to look
   at here**, or how many things), and **Save** (it says **Saved** while there's nothing new to save). On the left,
   **Portraits**. On the right, a column to scroll: **To look at**, **On the hero roster**, **Challenge skills**, **Met
   as a recruit**, **Name and story** and **Its hero card**.

   ![Proto Blade's page, its portraits drawn from its body](images/t31-hero-page.png)

## Its portraits

3. **Portraits** shows the eight places the game shows a hero, each in its own frame: **Party bar**, **Hero screen**,
   **Banner**, **Map hero bar**, **Turn order**, **Its turn**, **Rewards, dialogues** and **On the map**. Under each,
   what it's made from: **drawn from its body**. **Banner** is the exception: the game shows an emblem there (a badge
   like its heroes' shields), not a portrait, so it says **none: an emblem's picture** and stays empty until you give
   it a picture of your own ([below](#a-picture-of-your-own)).
4. **Places without a picture:** **From its body** is picked, so Mod Studio draws every place from its body when you
   save. (**The game's own** leaves them to the game, which shows its empty portraits.)
5. **Drawn from** says which pose they're drawn from: at first the game's pick (**... (the game's pick)**). Click it,
   pick **Victory** in **Draw the portraits from**, then use the arrows beside it to pick its best frame (**frame ...
   of ...**). Every place but **On the map**, where it always stands, follows.
6. Click **Party bar**. The line under the places says **Party bar: the small portrait of each hero in the party** and
   **178 × 194 pixels**: the size it's written at.
7. Drag Proto Blade inside the Party bar's frame to move it, and turn the mouse wheel (or press **−** and **+**) to
   bring it closer. The zoom shows beside **Reset**, which puts it back.
8. Press **Bigger…** to place it in a bigger view, then **Done**.
9. Click **Its turn**: **a pose, not a picture**. You place it the same way, and saving adds that pose to its frames
   (your art file isn't changed), so the fight shows it as you placed it. **Turn order** works the same.
10. Click **On the map**: its whole figure, as it walks with the party. **−** and **+** make it smaller or bigger.
11. Beside **Colour behind it:**, click a colour. It's drawn behind it in the map's hero bar and the fight's portraits,
    softly behind the party bar and hero screen portraits, and as the banner's shield. For a colour of your own, press
    **…** after the colours: **A colour of your own** takes its hex typed (**#7a3d8c**) or a pick from its colours;
    **Use** sets it, and it joins the colours beside **Colour behind it:**.

## A picture of your own

12. Click **Hero screen** and press **Use a picture…**. **A picture for: Hero screen** opens: a PNG, or an Aseprite,
    Krita or Photoshop file (its first frame), cut to the place's shape and written at **560 × 756 pixels** when you
    save.

    ![A picture for the hero screen](images/t31-picture-dialog.png)

13. Under **Pictures in the mod's source folder**, press **Use** beside `source/proto-blade.aseprite`. (A portrait you
    draw goes there too; **Browse…** finds one anywhere: [tutorial 29](29-file-picker.md).)
14. The card says **picture: proto-blade.aseprite**. Place it as before. Each time you save the file in Aseprite, the
    picture follows. **Use its body** goes back to drawing the place from its body.

## The roster, challenge skills and recruiting

15. **On the hero roster**, **Players can pick it** is **Yes** for a new hero. Leave **It is** on **A companion** (a
    legend leads a party; companions join one) and **Unlocked** on **From the start**. **By an achievement** keeps it
    behind a padlock until a player wins the achievement you pick with **Pick an achievement…**, or whose id you
    type under it in **or type an id of your own:** (an achievement your mod adds: letters, digits and _).
16. **Challenge skills**, under the roster, has a button for each skill the game's quests ask a hero for in their dice
    challenges: **Might**, **Magic**, **Athletics**, **Craft**, **Survival**, **Ranged**, **Social**, **Stealth**,
    **Perception**, **Knowledge**, **Wisdom**, **Holy** and **Unholy**. Only a hero with the skill a challenge asks for
    rolls its dice (the game's heroes have two to four each), so while it has none it says **It has no challenge
    skills, so it can't take part in dice challenges.**, and **To look at** says so too. Press **Social** and
    **Athletics**: they turn blue, and the card says **It rolls in dice challenges that ask for Athletics, Social.**
    Press one again to take it off. (They're written as its tags, `ct_social` and `ct_athletics`, beside the tags of
    its place on the roster: a new hero has `Hero`, `Minion` and `ct_minion`, and **A legend** swaps the last two for
    `Legend` and `ct_legend` with the legend's `LEGEND` state: the unit file page shows them all,
    [tutorial 45](45-unit-file.md).)
17. Under **Met as a recruit**, press **Yes** for **Met in taverns and on the road**. It's offered beside the game's
    own heroes, free at first: **Price in gold** and **Price in gems** go up with **+**, or type any price in the box
    between **−** and **+** and press Enter.
18. **How often** says it in words: at **1**, **About 1 tavern in 3, for a party of three. As often as each of the
    game's heroes.** (type **0.25** or **3** between its buttons for any other). A party hero's tag or an achievement
    can hold it back (leave **No tag** and **No achievement**; each also takes an id typed under it). **Where it's met**
    is everywhere recruits are met; the game's three taverns are suggested under it (**+ Silveroak's tavern**), **Only
    in some places…** picks taverns and road meetings, and **or a quest's id of your own** adds a quest the list doesn't
    show, such as your mod's own tavern. A typed number or id the game can't take is refused with the reason under its
    box.
19. Under **Its lines, in English**, in the dialog as players see it (its portrait and name over what it says, then
    the party's replies), type what's said when it's met: **Your reply that talks to it** `Who goes there?`,
    **What it says** `Proto Blade, a sword for hire. Gold first.`, **Your reply that recruits it** `You're hired.`

    ![Proto Blade met as a recruit](images/t31-recruit.png)

## Its name and story

20. Under **Name and story**, **Writing in** has **English** picked. In **Its story: the hero room's description**,
    type `A swordfighter from the bogs, quick and quiet.`
21. **Its hero card**, at the end, shows its party bar portrait, name and story as the hero room shows them, and **To
    look at** no longer says **It has no story yet.**
22. *Optional:* **Writing in** at the top of its page writes its name, story and lines in another of the game's
    languages, or one your mod adds (**+ A new language…**), with the English shown beneath and **Not translated**
    where it has none ([tutorial 52](52-languages-recruits-and-replaced-sounds.md)). A language with nothing of its own
    shows the English.
23. *Optional:* under its name, **More names** adds names the game picks among at random with the first each time it
    shows its own (written as `UNIT_..._NAME_0002` and on, in the language being written). **Remove** takes one away.

## Save it

24. Press **Save**. The line under the top says **Proto Blade is saved**. Its portraits are
    written as pictures at the game's sizes (in `assets/images/`), its roster place in `roster/`, and its story and
    lines in `strings/en.json`.
25. Press the back arrow. The workbench has the same Proto Blade: changes on either page are one set of changes, saved
    together.

## If something goes wrong

- **There's no Portraits, roster, story button:** the character is an enemy. Press **Hero** at the top of the workbench.
- **"It has no party bar portrait"** (or hero screen portrait, or banner): **The game's own** is picked and that place
  has no picture. Press its fix (**Add a picture for its party bar portrait, or draw it from its portrait pose**) or
  **From its body**.
- **"It is locked with no achievement to unlock it, so no one can ever pick it"**: press **Pick an achievement…** or
  **Unlock it from the start**.
- **"It is met as a recruit, but never: how often is 0"**: press **Meet it as often as the game's heroes**.
- **"It has no challenge skills, so it can't take part in dice challenges"**: press **Pick its challenge skills**, then
  two to four skills under **Challenge skills**. A quest whose only reply is a dice challenge no hero of the party can
  take is rolled by the whole party with plain dice in the game, which reports it in developer mode's problems (F8).
- **"Its unit file leaves out the tags of its place on the roster (Hero, Legend, ct_legend, LEGEND)"**: a hero made
  before Mod Studio wrote them (its unit file has no tags). The game gives them anyway; **Write them in** puts them in
  the file, so it says what the game does.
- **Turn order says "The game draws its body's own portrait pose here."**: it has a game unit's body, whose fight
  portraits are the game's. Your own art can be placed.
- **A card says "can't read ..."**: the picture was moved, renamed or isn't finished saving. Pick it again.

## Where next

- [Saving, checks and leaving](12-saving.md), and seeing it in the game: [test fights](23-test-fights.md).
