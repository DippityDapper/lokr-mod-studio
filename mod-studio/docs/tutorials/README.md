# Mod Studio tutorials

Step-by-step guides for making characters and abilities for Legends of Kingdom Rush with **LoKR Mod Studio**, and
for trying them in the game. Each one makes one thing from start to finish, one small step at a time, with a picture
where a step needs one. You need no programming, and you never work in the Unity editor.

New to Mod Studio? Do tutorials 1, 2 and 3 in order. After that, pick what you want to make: the tutorials say at the
top which earlier ones they build on. The numbers are only names: each section lists its tutorials in the order to read
them.

## Getting started

| Tutorial | What you'll learn | Time |
|---|---|---|
| [1. Install Mod Studio and the game](01-install.md) | The installer: the moddable game and Mod Studio made on your computer in one go, and Steam's Play in developer mode (or the builder by hand) | 15 minutes, plus the build |
| [2. Your first mod](02-first-mod.md) | Opening Mod Studio, picking where your mods live, making a mod | 5 minutes |
| [44. Importing older mods](44-import-older-mods.md) | Heroes, enemies and abilities made for the older mods (the DLL mod's Mods folder, the BepInEx loader, the Lab) brought in many at once | 10 minutes |

## Characters

| Tutorial | What you'll learn | Time |
|---|---|---|
| [3. Your first character](03-first-character.md) | The workbench: a new hero (Proto Blade), the stage, the things to look at, saving; or an Example with free art | 10 minutes |
| [32. Start from a game hero](32-start-from-a-game-hero.md) | A character started from one of the game's heroes; **Guide me**; what you changed from it | 10 minutes |
| [4. A game unit's body, and size](04-game-body-and-size.md) | Borrowing the look of one of the game's units; how big your character is | 10 minutes |
| [5. Your own art from Aseprite](05-art-aseprite.md) | One Aseprite file, one tag per animation, live on the stage; a sprite sheet exported from Aseprite (Proto Arcanist) | 15 minutes, plus drawing |
| [6. Your own art from Krita](06-art-krita.md) | One Krita file per animation, or storyboard scenes in one file | 15 minutes, plus drawing |
| [26. Your own art from Photoshop](26-art-photoshop.md) | One Photoshop file, one group per animation, its layers the frames | 15 minutes, plus drawing |
| [7. Your own art from PNG frames](07-art-png-frames.md) | A folder of pictures from any paint program: a hero (Proto Marksman) and an enemy (Grub the Zombie) | 10 minutes, plus drawing |
| [29. The file picker](29-file-picker.md) | **Browse…** beside every path, Mod Studio's own picker with previews, or your computer's | 5 minutes |
| [28. Big art and Detail](28-big-art-and-detail.md) | Big art made smaller for the game, how much detail is kept, Size and Detail | 10 minutes |
| [48. Recolour a game body](48-recolour-a-game-body.md) | A game body's colours turned or tinted, and a glow, outline, dissolve or flash, with no painting | 10 minutes |
| [30. Repaint a game body](30-repaint-a-game-body.md) | A game unit's parts in one layered file to paint over, moving in all its animations | 15 minutes, plus painting |
| [8. Animations and stand-ins](08-animations.md) | Which animations the game plays, what happens when one is missing | 10 minutes |
| [27. Timing and points](27-timing-and-points.md) | The frame an attack hits on, where shots start, a shadow, feet on the ground, a picture of every animation | 15 minutes |
| [9. Stats and what they mean](09-stats.md) | Health, armor, damage, move and more, and the "meaning" lines | 10 minutes |
| [45. The unit file: every field](45-unit-file.md) | Every stat typed, always-on states, tags, configs and more, and the whole unit file as JSON | 10 minutes |
| [10. Levels, the basic attack and skill picks](10-levels-and-abilities.md) | A hero's three levels, its abilities and trying them on the stage | 15 minutes |
| [11. Hero or enemy](11-hero-or-enemy.md) | What changes for an enemy, and who your character is tried against | 10 minutes |
| [31. A hero's page: portraits, roster, story](31-hero-page.md) | Portraits for every place the game shows a hero, the roster, recruiting, its story | 15 minutes |
| [36. Sounds](36-sounds.md) | A character's and an ability's sounds: the game's, or files of your own | 10 minutes |
| [37. Words, icons and languages](37-words-icons-and-languages.md) | Names, stories and descriptions in other languages, an icon of your own, the mod's languages | 15 minutes |
| [52. Languages, a hero's words and a game sound](52-languages-recruits-and-replaced-sounds.md) | Writing in any language on every screen, a language of your mod's own and the letters its font lacks, a hero's lines and recruit offer, a game sound replaced by your own file | 20 minutes |
| [12. Saving, checks and leaving](12-saving.md) | Saving into your mod, fixing what the checks find, unsaved changes | 10 minutes |
| [47. Change the game's own](47-change-the-games-own.md) | The game's own heroes, enemies and abilities changed under their ids, saved as only what changes; Undo all; a variant inheriting a game ability | 15 minutes |

## Abilities

| Tutorial | What you'll learn | Time |
|---|---|---|
| [13. Your first ability](13-first-ability.md) | The ability sentence: an ability written as words you click to change | 15 minutes |
| [14. What it does and who it's used on](14-kinds-and-targets.md) | The kinds of ability and their targets (the further ones in [50](50-more-sentence-kinds.md)) | 10 minutes |
| [15. Reach and areas](15-reach-and-areas.md) | How far it reaches, circles, lines and cones, aiming on the board | 15 minutes |
| [16. Amounts and damage types](16-amounts-and-damage.md) | How much it deals or heals; physical, magic and true damage | 10 minutes |
| [17. Statuses and "then"](17-statuses-and-then.md) | Burns, stuns, shields and more; a second effect after the first | 10 minutes |
| [50. More kinds of ability](50-more-sentence-kinds.md) | Summons, cleanses, teleports and swaps; several times, ifs and one or the other at random; a formula of your own; always-on traits and statuses of your own on their cards | 20 minutes |
| [18. Cooldown, cost and the look](18-cooldown-cost-and-look.md) | When it can be used again, its action points, animation, name and icon | 10 minutes |
| [19. Trying an ability](19-trying-abilities.md) | Play it, aiming, and reading What happened | 10 minutes |
| [20. Checks and their fixes](20-ability-checks.md) | What the checks warn about, one-click fixes, abilities beyond the sentence | 10 minutes |
| [33. Copy a game ability](33-copy-a-game-ability.md) | One of the game's abilities copied into your mod to change; what you changed from it | 10 minutes |
| [34. The advanced ability editor](34-advanced-ability-editor.md) | Every part of an ability as the game reads it: events, actions, values, modifiers, formulas | 20 minutes |
| [53. Build with blocks](53-build-with-blocks.md) | The flow view: an ability as Scratch-style blocks, dragged in from a palette into lanes, values changed on the blocks, lanes added, blocks moved, copied and deleted, a cast stepped through one block at a time | 20 minutes |
| [35. How enemies fight](35-how-enemies-fight.md) | How the AI moves an enemy (retreating when weak too) and picks its abilities' targets, like the game's or shared between abilities, and watching it think (in a quick fight too: Why?) | 20 minutes |
| [46. Your own C# action](46-your-own-csharp-action.md) | An action the game hasn't, written in C#: its script made from a template and opened in your code editor, its mistakes shown at their line each time you save, new parameters as fields; other C# from New script… | 20 minutes |

## Effects

| Tutorial | What you'll learn | Time |
|---|---|---|
| [38. Effects and projectiles](38-effects-and-projectiles.md) | A projectile and a hit effect from your own art: an arcane bolt and its burst | 15 minutes |
| [39. Particles and copies of the game's effects](39-particles-and-variants.md) | Particle effects, and recoloured copies of the game's effects and projectiles | 15 minutes |
| [55. Rays, lightning and shots made of particles](55-rays-lightning-and-particle-shots.md) | A ray of your own picture from the caster to the target, a lightning in your colours, a particle effect flying alone, a projectile drawn once where the game's draws itself three times | 15 minutes |
| [56. Layered particle effects](56-layered-particles.md) | A particle effect of layers (a glow, sparks, smoke), sizes and colours over their life, a sprite sheet, and the glow as a stage | 20 minutes |
| [57. A shader of your own, with Unity](57-own-shader-with-unity.md) | A shader you write and build with Unity 2020.3.18f1 into your mod's bundles for Linux and Windows, picked on the effects screen (From your bundle) for a look, a particle layer or a body, its colours and numbers set | 30 minutes |
| [58. Building-block shaders, no Unity](58-building-block-shaders.md) | An effect drawn with the game's shader of stacked blocks (dissolve, colour ramps, rim glow, picture layers moving through it, masks, blends, warps): a ready stack, its blocks tuned, ordered and switched off, on a projectile, a particle layer or a body too | 15 minutes |

## Adventures and atlases

| Tutorial | What you'll learn | Time |
|---|---|---|
| [59. An atlas of your own](59-an-atlas-of-your-own.md) | The Adventures page and the atlas screen: an atlas of your own, polaroids dragged into place, the game's scene or a picture of your own on each, their sizes, Unlocked by, its brief and music, how far players zoom, its art and its size, checked and saved; the game's own atlas changed by patch | 20 minutes |
| [60. An adventure of your own](60-an-adventure-of-your-own.md) | The adventure screen: an adventure copied from the game's forest, where it starts and ends, its run's settings, a quest group made from the quest catalogue, the boss's quest, a seed previewed, played headless by the game's own code, checked and saved; a game adventure changed by patch | 20 minutes |
| [61. A map of your own](61-a-map-of-your-own.md) | The map screen: a copy of a game map drawn as the game draws it (or an Empty one on a plain surface), nodes moved and added, a road connected, bent on the game's curve and given a stop, the camera's box and how far players zoom, roads the game draws (plain ink or your picture), checked by the game's own builder and saved | 20 minutes |
| [64. Scenery on your map](64-scenery-on-your-map.md) | A map's own scenery drawn live by the game's builder: an animated picture of your own placed, a crow on a path, a click in words (a bounce, a counter, an event at 3) tried on the board, shown sometimes, one of a group, hidden, looks a quest switches to; a spawnable piece | 20 minutes |
| [62. Map buffs](62-map-buffs.md) | The Adventures page's map buffs: a buff of your own with its category, level, icon from your own picture, name and description, who gives it and what plays it in a fight, checked by the game's own reading code, saved and given to a hero in the running game; a game buff changed by patch | 10 minutes |
| [63. Quests of your own](63-quests-of-your-own.md) | The quest screen: an empty quest, its marker, node icon and fight on the map, a dialog as a graph of lines and replies (a reply that starts the fight, a dice challenge), rewards at the game's tiers, what happens after the fight, checked by the game's own rules and builder, played headless by the game's run code, saved and tried in the game; a game quest changed by patch | 20 minutes |
| [66. Markers and comics of your own](66-markers-and-comics.md) | A node marker of your own (a camp that burns after a won fight: each state's Plays first… and Then shows…, a look of its own, a sound), built and switched by the game's own code; a comic of your own, pages and panels dragged to order, played by the game's own comic player; checked by the game's rules and saved | 15 minutes |
| [67. Items, loot and achievements](67-items-loot-and-achievements.md) | An item of your own (an animated icon, one of the game's 14 behaviours with your numbers, its price), a store's loot table drawn twenty times by the game's own draw and shown as shelves, an achievement of your own (its icon, goal, hidden, what earns it), each checked by the game's rules and saved | 15 minutes |
| [68. Map steps in a quest](68-map-steps.md) | A quest's steps acting on the map: the camera moved to a node picked from the adventure's map, your cart put beside the quest's node and hidden after its fight, effects, sounds, comics and achievements named through pickers, where each acts shown on a still of the map, each checked by the game's own parser and tried one step at a time in the running game | 15 minutes |
| [69. A place to fight](69-a-place-to-fight.md) | The battlefield screen: a battlefield of your own drawn live by the game's builder (Empty, a copy of a game battlefield or on its art), its hexes painted walkable or blocked, the party's places, an enemy and a named position placed and dragged onto hexes, your own ground, a prop and an animated piece of scenery on the ground, among the units or over everything, edges of its own, checked by the game's own builder and saved | 15 minutes |
| [70. Fights of your own](70-fights.md) | The encounter screen: an empty fight on a place of its own, units put on its hexes (an orc chief, a wave, one a step brings in, a sleeping camp), how it ends, what happens as it begins and when the chief is hurt, a parley, its music and camera, each in words; checked by the game's own checks, played headless by the game's fight code, saved and tried in the game one step at a time | 20 minutes |
| [71. Fights in quests](71-fights-in-quests.md) | A quest's fights picked with where each comes from, a new one made from the quest screen, two rooms in order with the party walked into the second, played headless through both rooms by the game's run code and saved | 10 minutes |

## Trying it

| Tutorial | What you'll learn | Time |
|---|---|---|
| [40. A quick fight](40-quick-fight.md) | A short fight inside Mod Studio, with the game's rules and AI, no game needed | 10 minutes |
| [21. Connecting to the game](21-link-to-the-game.md) | Developer mode, Start the game, the **Game** button and Reload mods | 10 minutes |
| [22. Live changes and Send to game](22-live-changes.md) | Changes showing in the running game at once | 10 minutes |
| [23. Test fights and play tests](23-test-fights.md) | A quick test fight with your character, Swap in, saved play test setups | 15 minutes |
| [41. The Game button: fight controls and Click through](41-game-button.md) | Where the game is, what happened in a fight, win, lose, restart, units, Click through | 15 minutes |
| [42. Show in game and Try in game](42-show-and-try-in-game.md) | The game showing your character, or using your ability, in one click | 10 minutes |
| [24. Test profiles, Go to and Run](24-test-profiles.md) | Testing without touching your own saves; jumping around a run; snapshots | 15 minutes |
| [51. Add to the game's menus and settings](51-adds-to-the-game.md) | Title screen and pause menu buttons, Mods tab settings formulas read, screen lines, tooltip lines, hero panels, the credits; meeting a hero in a tavern, a level changed in a fight | 20 minutes |
| [54. Your own section in the developer menu](54-your-own-developer-menu.md) | Your mod's commands in the game's developer menu (the key under Escape) and a key for them, shown and run in the game from Mod Studio; the game's commands run from the Game panel | 15 minutes |

## Sharing

| Tutorial | What you'll learn | Time |
|---|---|---|
| [25. Sharing your mod](25-sharing.md) | Where your mod's files are, what to share and what never to share | 10 minutes |
| [49. Share this mod](49-share-this-mod.md) | Every check of everything in your mod, its name and version, capital letters that fail on Linux, and the zip with its README | 10 minutes |

## Help

| Tutorial | What you'll learn | Time |
|---|---|---|
| [43. Reporting a bug in Mod Studio](43-report-a-bug.md) | Sending what went wrong in Mod Studio, with its logs, and what goes with it | 5 minutes |

## How to read them

- Names in **bold** are what you see on screen: buttons, headings and labels. Text in `code` is what you type.
- The pictures were taken with Mod Studio's own capture mode. To keep the game's own art out of these public pages,
  the board in them is drawn as plain hexes, the game's characters are shown as stand-ins made from Kenney's free
  CC0 characters, skill and status icons are coloured placeholders, the game's own effects and projectiles aren't
  drawn (your own still are), and a picture of a screen full of the game's art shows only its words. The game's own
  writing is left out too: a game ability's description shows as a line saying where it would be, and each of the
  game's sounds is named **Stand-in sound**. In your Mod Studio you'll see the game's real tiles, characters, icons,
  effects, descriptions and sound names; the other words and the buttons are exactly the same.
- The pictures of the link to the game were taken with a stand-in answering for the game, so the names in them (a Bog
  Troll in a test fight, an ability called Ember Cut) can differ from the tutorial's own.
- The example art used in the tutorials is in [`art/`](art/README.md): the Pixel Prototype's heroes (free to change
  and use: Proto Blade as an Aseprite file, Krita files, a Photoshop file and big PNG frames, Proto Arcanist as a
  sprite sheet, Proto Marksman as PNG frames), Kenney's zombie Grub (CC0) and, for effects, an arcane bolt, an arcane
  burst and a laser beam from PVFX Foundry by Studio Deimos (CC0), the same art as Mod Studio's Examples. Use it to
  follow along, or use your own.
- Names such as `OrcWarrior` or `combat_swampInvaders` are the game's own units and fights, read from your own copy of
  the game. Use them by name; never copy the game's files into a mod ([tutorial 25](25-sharing.md)).

## Coming soon

These are being built now. They get their own tutorials once they are in Mod Studio:

- **Trying abilities a character uses on itself on the workbench's stage.** Until then, try them in a quick fight
  ([tutorial 40](40-quick-fight.md)) or in the game.

## In Mod Studio: the Tutorials menu

Forty-one guided tutorials run inside Mod Studio, step by step, each naming its written page here:

| Group | In Mod Studio | Written |
|---|---|---|
| Getting started | Your first mod | [2](02-first-mod.md) |
| | Import older mods | [44](44-import-older-mods.md) |
| Characters | Your first character | [3](03-first-character.md) |
| | Your own art: Krita, Aseprite, Photoshop, PNG frames | [6](06-art-krita.md), [5](05-art-aseprite.md), [26](26-art-photoshop.md), [7](07-art-png-frames.md) |
| | Start from a game hero | [32](32-start-from-a-game-hero.md) |
| | Timing and points | [27](27-timing-and-points.md) |
| | Repaint a game body | [30](30-repaint-a-game-body.md) |
| | A hero's page | [31](31-hero-page.md) |
| | Sounds and words | [36](36-sounds.md), [37](37-words-icons-and-languages.md) |
| Abilities | Your first ability | [13](13-first-ability.md) |
| | More kinds of ability | [50](50-more-sentence-kinds.md) |
| | Copy a game ability | [33](33-copy-a-game-ability.md) |
| | How enemies fight | [35](35-how-enemies-fight.md) |
| Effects | Effects: the arcane bolt | [38](38-effects-and-projectiles.md) |
| | Rays, lightning and particle shots | [55](55-rays-lightning-and-particle-shots.md) |
| | Effects: layered particles and stages | [56](56-layered-particles.md) |
| | Effects: building-block shaders | [58](58-building-block-shaders.md) |
| Adventures and atlases | An atlas of your own | [59](59-an-atlas-of-your-own.md) |
| | An adventure of your own | [60](60-an-adventure-of-your-own.md) |
| | A map of your own | [61](61-a-map-of-your-own.md) |
| | Scenery on your map | [64](64-scenery-on-your-map.md) |
| | Map buffs | [62](62-map-buffs.md) |
| | Quests of your own | [63](63-quests-of-your-own.md) |
| | Markers and comics of your own | [66](66-markers-and-comics.md) |
| | Items, loot and achievements | [67](67-items-loot-and-achievements.md) |
| | Map steps in a quest | [68](68-map-steps.md) |
| | A place to fight | [69](69-a-place-to-fight.md) |
| | Fights of your own | [70](70-fights.md) |
| | Fights in quests | [71](71-fights-in-quests.md) |
| Testing | A quick fight | [40](40-quick-fight.md) |
| | Try it in the game | [21](21-link-to-the-game.md) to [24](24-test-profiles.md) |
| | Add to the game's menus and settings | [51](51-adds-to-the-game.md) |
| | Your own section in the developer menu | [54](54-your-own-developer-menu.md) |
| Sharing | Get your mod ready to share | [25](25-sharing.md) |

- **Tutorials** (the bar) opens the menu: the groups (getting started, characters, abilities, effects, adventures and
  atlases, testing, sharing), each tutorial with its summary, how far you got, where its written page is (with **Open it**: the build
  copies these pages, their pictures and the example art into Mod Studio's folder, `docs/tutorials`), and **Start**,
  **Continue** or **Start again**.
- A running tutorial shows a card away from the part it points at (and from an open dialog), in a lower corner when it
  can; that part is framed and the rest of the window dimmed a little. Neither the frame nor the dimming catches clicks:
  you can use the whole program while a tutorial runs and come back to it. Drag the card if it is in your way.
- Where a screen leaves the card no free place (the workbench, the ability screen, a long list of mods), the card
  stands in a column of its own at the window's right edge and the screen is laid out beside it, so it covers nothing:
  on the workbench the column starts under the top bar and the status line, which keep their whole width, and while the
  stage would be too narrow for its buttons one side panel folds to a strip (the body, or the stats when the step is
  about the body); on the ability screen's advanced view the list of abilities folds (or the column on the right, when
  the step is about the list). Click a strip to open it again. **Hide** gives the screen its whole width back.
- While a window (a dialog such as Test profiles or Play test) or the Game panel is open, the card never covers it: it
  stands beside it in its column, the window moving left (narrower, if it must) to make room, or, beside a window too
  wide for that, it folds to its small button until the window closes (click the button to read the card anyway). A
  step whose part is on the page behind an open window frames nothing there and says to close the window first.
- A step that asks you to do something ticks itself off when you've done it (the program tells it: an event), and the
  next shows with a tick for the one done (it fades after a moment but stays, so nothing on the card moves). A step
  that is done already when you reach it (the game is running, the page or window it opens is open, a character is
  open for the step that makes one) ticks itself off at once. A step to read goes on with **Next**, or ticks with the
  step after it when you go on and do that one. **Skip this step**,
  **Back**, **Show me** (does the step for you: scrolls its part into view, clicks the button, types an example),
  **Hide** (folds the card to a small button) and **Close** are always there.
- When the part a step points at isn't on screen, the card says where to find it, and frames the way there when it
  can: with no mod yet, a step on a mod's page frames New mod; on another page, the page's back button; on the ability
  screen's advanced view, a step about the sentence opens the sentence (or frames Sentence; a copy the sentence can't
  say is changed in the advanced view itself, which is framed). Show me then acts on the way there, or says it can't
  from here; that line goes once the card points somewhere else (you found the way). On the page a step's part is on,
  the card never frames that page's back button (a part the page hides for now, such as the size of art that can't
  be used, says where it is instead).
- A step done by reading your art doesn't tick when the art was read but can't be used as it is (no idle animation):
  the card says why and what to do, and ticks once you save it usable (or pick other art).
- The frame and the dimming hide while a file picker covers the window (Mod Studio's own, or the note waiting for
  your system's).
- The card keeps clear of the framed part, of an open dialog or chip's list, and of the stage a step plays on; hidden,
  its small button sits at the right end of the strip under the bar, under the dimming of an open window or the Game
  panel, as the page is.
- A list scrolls to the step's part once (and again on a page opened anew); scrolled away by hand, it stays where you
  put it, and a part scrolled almost out of sight isn't framed.
- A finished tutorial's card offers the next one. Skipped steps aren't counted as done in the menu.
- A tutorial that builds on another (Try it in the game needs a character, for one) says so in the menu and on its first
  card, with a button that starts the one before.
- Progress is saved beside the program's settings (`studio-tutorials.json`): a tutorial closed, or the program closed,
  goes on where it was left.

## Writing a guided tutorial (developers)

A tutorial is a file, `packages/com.lokr.studio/Runtime/Resources/StudioTutorials/<id>.json`, plus its texts in the
language files and its written page here. The program's code: `Runtime/Tutorials/` (`Tutorial`, `Tutorials` the engine,
`TutorialOverlay`, `TutorialsDialog`, `TutorialProgress`, `UiAnchors`, `StudioEvents`).

```json
{
  "group": "characters",
  "order": 1,
  "title": "tutorial.first_character.title",
  "summary": "tutorial.first_character.summary",
  "written": "docs/tutorials/03-first-character.md",
  "next": "first_ability",
  "steps": [
    { "id": "intro", "title": "tutorial.first_character.intro.title", "text": "tutorial.first_character.intro.text" },
    {
      "id": "new",
      "title": "tutorial.first_character.new.title",
      "text": "tutorial.first_character.new.text",
      "words": { "new_character": "mod.new_character", "open": "common.open" },
      "anchor": "mod.new_character",
      "done": { "event": "dialog.shown", "with": { "dialog": "NewCharacterDialog" } },
      "show_me": true,
      "where": "tutorial.common.open_mod"
    }
  ]
}
```

- `group`: one of `getting_started`, `characters`, `abilities`, `effects`, `testing`, `sharing`; `order` its place.
- `next`: the tutorial the finished card offers to start next.
- `needs`: the tutorials it builds on (what they make, a mod or a character, this one uses). While one isn't finished,
  the menu says so with **Start** for it, and so does the tutorial's first card.
- Every text is a **key** of `Runtime/Resources/StudioText/en.json` (`tutorial.<id>.<step>.title`, `.text`), so
  translators translate tutorials with the rest of the program (`docs/translating.md`).
- `words`: each placeholder of the step's texts (title, text, `where`) and the key whose text fills it, shown in bold.
  Name buttons this way (`{new_character}` filled with `mod.new_character`), never in English inside the sentence, so
  the words always match the button in every language.
- `anchor`: the part of the screen the step points at, by the id its screen registers.
- `done`: the event that does the step, with details it must have; no `done` makes it a step to read. When what it
  waits for is true already as the step is reached going on (`game.connected` with the game connected; `page.shown` or
  `dialog.shown` with that page or dialog shown; `fight.started` with a test fight going on), the step ticks itself off
  at once (`Tutorials.AlreadyDone`, `TutorialOverlay.DoneAlready`); going Back to it doesn't.
- `show_me`: `true` (Show me clicks the anchor, or does what its screen registered for it), or `{"type": key}` to type
  that key's text into the anchor's field.
- `where`: a key saying how to reach the part when it isn't on screen.
- `where_anchors`: the parts that lead there, first on screen first: while the step's own part isn't on screen the card
  frames that one, and Show me acts on it (a step on a mod's page names `mods.open`, the Mods page's Open, then
  `mods.new_mod`, so a modder with no mod yet is led to make one, then `page.back`, the back button of whatever page
  is shown, so from the workbench it leads back to the mod's page). A step on the workbench names `mods.open`,
  `mod.open_character` (the first character's Open on a mod's page), `mod.new_character` and `page.back` (from a
  page past the workbench, a hero's page or the quick fight, it leads back); one about the body names
  `workbench.body.folded` first (the folded body panel opens); one about the sentence names
  `ability.view.sentence` (the Sentence button, only there while the advanced view shows an ability the sentence can
  say: reaching the step opens the sentence); one on the ability screen names `mods.open`, `mod.abilities` and
  `page.back`, so it leads back from the workbench, a hero's page or the Languages page; one in the Game panel names
  `bar.game_menu`; one done in a dialog its part opens names the dialog's part (`sounds.pick`, `sounds.file`), framed
  there while the dialog is open. `page.back` only counts while the page shown isn't the step's own (no other part
  named with its anchor's first word, `workbench.` or `ability.`, is on screen). `page.back`, `ability.view.sentence`,
  `words.hero_page` and `hero.add_language` have words of their own on the card (`TutorialOverlay.WayWords`); the
  others show the step's `where`.
- `copy`: a folder or file of the example art here (`docs/tutorials/art/arcane-bolt`,
  `docs/tutorials/art/proto-blade.aseprite`) the step offers: its card says where it is on this computer (beside the
  program, in its `docs/tutorials`), with **Copy it into <mod>** (while a mod's page, workbench, ability screen or
  effects screen is open: into its `source` folder, files already there kept, raising `tutorial.art_copied`) and
  **Show the folder**.
- `clear`: parts the card keeps clear of besides the framed one, such as the stage a step plays on (`ability.stage`).
  The card always keeps clear of an open dialog, the Game panel, an open popover (a chip's list) and a docked Sounds or
  Words panel; hidden, its small button sits at the right end of the game link's strip, where no page puts anything.
- Keep steps short and friendly, 5 to 12 to a tutorial, sentence case, one thing to do per step. Point `written` at the
  page here that covers the same thing, and keep both up to date when the feature changes.

**Anchors** are registered by the screens as they lay themselves out, by literal ids:
`UiAnchors.Register("workbench.save", saveButton)` (returns the part, so it can wrap where the part is made), with an
optional action for Show me. Those there now:

- the bar and the game link's strip: `bar.tutorials`, `bar.start_game`, `bar.reload`, `bar.game`, `bar.game_menu` (the
  Game button); the Game panel: `game.play_test`, `game.more` (Show me opens More, then Test profiles);
- the back button of the page shown, whichever it is: `page.back`;
- the first screens: `folder.choices`; the mods page `mods.folder`, `mods.change_folder`, `mods.new_mod`, `mods.import`,
  `mods.list`; New mod `new_mod.name`, `new_mod.id`, `new_mod.make`; a mod's page `mod.folder`, `mod.abilities`,
  `mod.effects`, `mod.languages`, `mod.new_character`, `mod.import`, `mod.open_character` (the first character's Open);
  New character `new_character.name`, `new_character.kind`, `new_character.make`, `new_character.start_from`,
  `new_character.examples`;
- the workbench: `workbench.stage`, `workbench.body.change`, `workbench.body.folded` (the folded body panel),
  `workbench.art.size`, `workbench.animations` (Show me plays the first),
  `workbench.timing`, `workbench.stats`, `workbench.abilities`, `workbench.ai` (an enemy's How it fights),
  `workbench.problems`, `workbench.save`, `workbench.send`, `workbench.hero`, `workbench.sounds`, `workbench.words`,
  `workbench.quick_fight`, `workbench.guide`, `workbench.differences`, `guide.strip`; a docked Sounds or Words panel
  `panel.docked`; in a character's Words panel, `words.add_language` (+ Language; an ability's Words panel has it too)
  and `words.hero_page` (a hero's way to its page); Pick a sound's list `sounds.pick`, a sound file's Use it (or its
  path's row before it has a file) `sounds.file`;
- the body's dialogs: `body.game`, `body.repaint`, `body.own`, `art.source`, `picker.list`, `repaint.aseprite`;
- Start from: `start_from.search`, `start_from.cards`, `start_from.side`;
- timing and points: `timing.stage`, `timing.timeline`, `timing.points`, `timing.shadow`, `timing.sheet`, `timing.try`,
  `timing.back`;
- a hero's page: `hero.portraits`, `hero.use_picture`, `hero.roster`, `hero.recruit`, `hero.story`, `hero.add_language`,
  `hero.save`;
- How it fights: `ai.fights`, `ai.watch`; How enemies use it: `ai.presets`, `ai.score`;
- the ability screen: `ability.new`, `ability.library`, `ability.sentence` (the sentence view, and the advanced view
  of an ability the sentence can't say), `ability.view.sentence` (its Sentence button, in the advanced view of one it
  can), `ability.chip.kind`, `.target`, `.reach`,
  `.area`, `.amount`, `.type`, `.status`, `.cooldown`, `.projectile`, `.hit_effect`, `.sounds`, `ability.then`,
  `ability.stage`, `ability.play`, `ability.quick_fight`, `ability.readout`, `ability.card`, `ability.save`,
  `ability.sounds`, `ability.words`, `ability.ai`, `ability.kinds`, `ability.copy`; the library: `library.search`,
  `library.list`, `library.details`, `library.preview`;
- the effects screen: `effects.new_projectile`, `effects.new_effect`, `effects.stage`, `effects.settings`,
  `effects.use`; New projectile or effect from art: `new_look.name`, `new_look.art`, `new_look.make`;
- the quick fight: `quick_fight.stage`, `quick_fight.cards`, `quick_fight.controls`, `quick_fight.units`,
  `quick_fight.happened`, `quick_fight.change`, `quick_fight.restart`;
- the languages page: `translations.languages`, `translations.texts`;
- importing older mods: `import.pick_folder`, `import.list`, `import.options`, `import.go`, `import.open_mod`,
  `import.done`;
- `playtest.go`, `profiles.throwaway`, and `tutorials.list`.

**Events** are raised where the modder's action is done, by literal ids with named details:
`StudioEvents.Raise("stat.changed", ("stat", stat))`. Those there now: `page.shown` (`page`: the page's class),
`dialog.shown` (`dialog`), `panel.shown` (`panel`: `character_sounds`, `character_words`, `ability_sounds`,
`ability_words`), `mod.created` (`id`), `character.created` (`kind`; a character started from a game unit too),
`body.chosen` (`from`: game, art or repaint), `art.imported` and `art.updated` (`format`: krita, aseprite, photoshop,
png; updated when the file was saved again; imported again when a save made art that couldn't be used usable),
`art.unusable` (`format`, `why`: art read that can't be used as it is), `animation.played` (`animation`), `stat.changed`
(`stat`), `ability.tried` (on the workbench), `character.saved` (`id`), `guide.started`, `sound.chosen` (`moment`),
`timing.marker_moved` (`marker`), `timing.point_moved` (`point`), `timing.sheet_made`, `ai.changed` (`what`: moves,
ability, preset), `ability.kind_chosen` (`kind`), `ability.changed` (`part`: the sentence's part, such as Reach, Amount,
Then; Advanced for a change in the advanced view), `ability.copied` (`id`), `ability.played`, `ability.saved` (`id`),
`look.made` (`kind`), `quick_fight.ordered` (`ability`), `import.read` (`packs`, `pieces`), `import.done` (`mods`,
`pieces`), and from the running game `game.connected`, `fight.started`,
`fight.ended`, `game.reloaded`, `live.refreshed`.

**Tests** (`Tests/Editor/TutorialTests.cs`) keep tutorials honest as the screens change: every tutorial reads, keeps to
its limits and names only texts and words there are; every anchor it names is registered by the code and by its screen
when laid out; every event it waits for is raised with the details it asks for; plus the engine, the progress, Show me,
the overlay and the menu. `UiPass3WorkbenchTests` and `UiPass4TutorialTests` check the card's place at a 1920x1080
window's canvas: docked under the workbench's head with a side panel folded, beside the ability screen's advanced view,
beside a dialog, steps done already, the ways there, Show me's scrolling, the finished card and a tall card. Pictures of
the menu and the overlay: `tools/run-studio.sh --capture DIR -capture-tutorial-overlay` (add `-lang qps` for the test
language).
