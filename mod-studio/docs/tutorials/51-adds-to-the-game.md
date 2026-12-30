# 51. Add to the game's menus and settings

## What you'll make

Bog Raiders adding to the game itself: a **News** button on the title screen that shows a note, a **Raid power**
setting in the options window's Mods tab that the bog orcs' club reads in its damage formula, a tooltip line on the
club ("Hits harder in the rain"), all seen in the running game. Then you meet your hero in a tavern, and change a unit's
level in the middle of a fight.

In Mod Studio, **Tutorials** at the top, then **Add to the game's menus and settings**, walks you through it on your own
mod.

## Before you start

- A mod (tutorial [2](02-first-mod.md)); for the setting in a formula, an ability of your own
  ([tutorial 13](13-first-ability.md)); for the tavern, a hero ([tutorial 3](03-first-character.md)).
- For the parts in the game, the moddable game started from Mod Studio ([tutorial 21](21-link-to-the-game.md)).

## The page

1. Open your mod's page (on the Mods page, **Open** beside it) and click **Adds to the game** (beside **Share this
   mod…**, across from **Delete mod**).
2. The page lists what your mod adds to the game, one card each, saying in words what it does. Everything here is
   kept in your mod's `ui/` folder (`ui/hooks.json` for what you add here; any other `ui/*.json` of yours is read and
   changed in its own file), which the game reads each time it reads your mod: no C# needed.

## A button on the title screen

3. Click **+ Add to the game** and pick **A button on the title screen**. A card comes: **Title screen button
   "button1"**, a button reading "My button" that shows a note. It is written at once.

   ![+ Add to the game](images/t51-add.png)

4. In its fields:
   - **Id**: `news` (your mod's id goes in front for the game: `bog-raiders.news`);
   - **Where**: the title screen, the pause menu, the atlas's bar or the map's bar (the bars take a **Picture**, a PNG
     of your mod, such as `ui/icon.png`);
   - **Words**: `News` (words, or a text key of your mod's strings, which players read in their language);
   - **When pressed**: **A note** (at the top of the screen for a few seconds), **A message** (the game's own box with
     OK), **A web page**, **A folder** of your mod, **The Mods tab**, **Flip a setting** or **Your C#** (a method of a
     `[ContentHooks]` class); then its words, address, folder or method under it: `The raid season has begun!`.
   - A pause menu button also has **In the pause menu of**: the title screen's settings, the atlas, the map, fights.
   - **Shown**: always, or only while an on-or-off setting of yours is on. **Order** sorts your own buttons.

   ![The title screen button, News](images/t51-button.png)

5. Each change is checked as the game reads it before it is written: type a place the game hasn't, or a slider whose
   most isn't above its least, and it is refused under the box with the game's own reason; nothing changes. The card
   also lists what the game would say about the file as it is (**The game:** in red) and what Mod Studio notices
   (**Check:**: a `{key}` naming no setting, a picture that isn't in the mod).
6. **Advanced ▸** shows the button's JSON in the code box; typed and applied, it is checked the same way.

## A setting formulas read

7. Click **+ Add to the game** and pick **A setting in the Mods tab**. Set its **Key** to `raidPower` (letters, digits,
   `_`: formulas name it by this), its **Kind** to **Slider**, its **Words** to `Raid power`, **To begin with** `2`,
   **Least** `0`, **Most** `5`, **Steps of** `1`. The other kinds are **On or off**, **Choice** (its words, with
   commas between) and **Keys** (such as `Ctrl+Shift+F9`, with what pressing them does).
8. Under it: **Formulas read it as `option(#bog_raiders, #raidPower)`** (your mod's dashes written as `_`). **Copy**
   copies it. Open the club on its screen, **Advanced**, and type it into its damage: `stat(%CASTER, #attackDamage) *
   option(#bog_raiders, #raidPower)`. The game reads the setting each time the formula is read: the player's value,
   or 2 until they change it.

   ![Raid power, a setting formulas read](images/t51-setting.png)

## A tooltip line

9. **+ Add to the game**, **A tooltip line**: it starts on your mod's first ability. **On**: abilities (the line ends
   their description wherever the game shows one: the skill bar, the unit details, the hero room) or units (the
   fight's unit details); then which ones by id (with commas between; none: every one), or click the chips of yours
   under the box. Its **Words**: `Hits harder in the rain`.

   ![A tooltip line](images/t51-tooltip.png)

10. A **hero panel** (**+ Add to the game**, **A hero panel**) is a tab on the hero details on the atlas and the map:
    its tab's words, the heroes it shows for (none: every hero), and its window's lines (`{hero}` is the hero's id).
    Its buttons are typed in Advanced (`"buttons": [{"text": "Hi", "action": {"toast": "Hello"}}]`).

## See them in the game

11. Start the game (**Start the game**, in the bar). The page says the game is connected, and each card's **Show in
    the game** opens the screen it is on, with what it does said beside it:
    - a setting: the options window's Mods tab, at your mod's settings;
    - a pause menu button: the pause menu where the game is (the atlas, the map, a fight, or the title screen's
      settings) when it shows there;
    - a title screen or atlas button, or a screen line: that screen when the game is on it (on a test profile, Mod
      Studio takes the game there); else where to go;
    - a tooltip line, in a fight: the unit details of a unit that has one of its abilities;
    - a hero panel, on the atlas: the roster on its first hero.
12. **Press it** presses a button as a player would (`pressButton`): the note shows at the top of the game's screen.
    A setting's **In the game now** sets its value in the running game (`setOption`), saved as the Mods tab saves it.
13. Change anything on the page: it is saved and the game reads your mod again at once; the title screen draws its
    menu again, the Mods tab its settings.

## What needs C#

14. **Made in C#** lists what a file can't say: a HUD widget you draw, tooltip lines worked out for each ability or
    unit, a hero panel with toggles and sliders, windows and popups. Each chip opens **New script…**
    ([tutorial 46](46-your-own-csharp-action.md)) on its template (**Tooltip lines**, **A hero panel**, **A HUD
    widget**, **A menu button**). With the game connected, what your C# registers is listed there too.

## The credits

15. **In the game's credits** says how the game's credits list your mod: first, with its name, version and author, then
    its own lines. **Edit them on the mod page** opens your mod's page at its **Its settings** card, whose **In the
    game's credits** part has its **Author** and its lines (**+ Add a line**; an emptied line goes).

## Meet your hero in a tavern

16. In the Game panel (**Game**, top left), open **More…** and click **Meet in a tavern**. Pick your hero (the one
    open on the workbench comes first) and click **Meet it**.
17. On a test profile (the throwaway one, when the game was on your own saves; a test fight is left first), the game
    starts a new run of the forest whose first stop is its tavern, with your hero drawn first among the recruits: click
    **Ask for recruits.**, talk to it and recruit it, as players do. A hero with no recruit offer of its own gets one
    for this test, at no cost.

## Another level in a fight

18. In a fight (a test fight from **Play test**), open a unit's **Controls** in the Game panel. **Level** has a button
    for each level of its line (Gerald 1, 2, 3): click one, and the unit changes level where it stands, keeping the
    damage it took, its statuses, cooldowns and turn, as live changes do. An enemy with one level has no such row.

## When the game is older than Mod Studio

Meet in a tavern, changing a level and opening the Mods tab need a game of link protocol 3 (2026-12-27). An older
moddable copy says so ("the game is older than this Mod Studio"): run the LoKR Moddable installer again to update it.

## What's behind it

- The hooks: the game's `docs/modding/hooks.md` (every field of `ui/*.json`, what C# can do beyond it).
- The link's requests: `docs/link.md` (`tavern`, `level`, `show` `options`, `hooks`, `setOption`, `pressButton`).
