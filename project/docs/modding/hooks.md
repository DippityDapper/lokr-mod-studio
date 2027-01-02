# Extension hooks: menus, settings, HUDs, tooltips, messages, panels, commands and keys

The moddable game has extension points that mods (from C# or from a simple data file), the game's own
features and Mod Studio all use the same way. Everything they add is built by code, so nothing needs a prefab
or a scene: buttons on the game's own screens copy the game's buttons; windows, the MOD SETTINGS tab, panels and the
developer menu are in the game's own mod menus' look (Kenney's UI recoloured to the game's browns and golds, in
Noto Sans), and it works on both scene layouts (the shipped scenes holding the fight's and the map's screens,
and the split `krlegendsfightscreens` / `krlegendsmapscreens`).

| Hook | Where it shows | C# | Data file (`ui/*.json`) |
|---|---|---|---|
| Menu buttons | title screen menu, options window (pause menu), atlas bottom bar, map bar | `MenuButtons.Add` | `"buttons"` |
| Mod settings | the options window's **MOD SETTINGS** tab | `ModOptions.Toggle/Slider/Choice/Key` | `"settings"` |
| HUD widgets | title screen, atlas, map, fight HUDs; the overlay above everything | `HudWidgets.Indicator/Add` | `"indicators"` |
| Hero panels | a tab on the hero details (atlas hero room, map hero details) | `HeroPanels.Add` | `"heroPanels"` |
| Tooltip lines | ability tooltips (everywhere), the fight's unit details | `TooltipLines.Ability/Unit` | `"tooltips"` |
| Toasts, popups, windows | over any screen | `ModUI.Toast/Popup/Window` | as button actions |
| Commands | rows of panels, keys, other commands | `DevCommands.Register` | `"commands"` |
| Panels | dropped down from the top over any screen | `Panels.Add/AddSection` | `"panels"` |
| Keys | anywhere, rebindable in the **MOD SETTINGS** tab | `HookKeys.Add` | `"keys"` |
| Credits | the game's credits, first | (automatic from `mod.json`) | `"author"`, `"credits"` in `mod.json` |

The game's own features are on these hooks too: the title screen's **MODS** button, the options window's
**MOD SETTINGS** and **BUG REPORT**, developer mode's line along the top and Mod Studio's link status (both
on the overlay).

The older mod API stays as it was and is the base these hooks sit on: `[ModInit]` methods register things
once the mod's C# loads, `GameEvents` gives the game's events, `ContentHooks` names C# from JSON, and
`ModHotkeys` runs code on keys (`mod-csharp.md`). Every member of every type here is listed in
`content-api.md`.

## Order and crowding

Every hook keeps a stable order: **the game's own entries first, then each mod's entries together, the mods
in their load order, each mod's by `Order`, then in the order registered.** An id registered again replaces
the earlier entry (ids are shared by every mod: start them with your mod's id, `"my-mod.hello"`).

Each place has a number of slots; past them the rest fold under **MORE**, which opens a list window of the
folded entries under their mods' names:

| Place | Slots (MORE included) |
|---|---|
| Title screen menu | 2 (MODS and one more, or MODS and MORE) |
| Options window row | 3 |
| Atlas bar | 2 |
| Map bar | 3 |
| A HUD | 6 (the overlay never folds) |
| Hero detail tabs | 3 |

A mod's registrations are forgotten when the mods are configured again (a reload, live reload, F5 in
developer mode) and come back as its `[ModInit]` runs again and its `ui/*.json` files are read again; the
game's own last the whole session.

## Menu buttons (`MenuButtons`)

```csharp
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Hooks;

[ContentHooks]
public static class MyMod
{
	[ModInit]
	public static void Init()
	{
		MenuButtons.Add(ButtonPlace.MainMenu, "my-mod.news", "MY_MOD_NEWS", () => ModUI.Popup("MY_MOD_NEWS_TEXT"));
		MenuButtons.Add(ButtonPlace.Pause, new MenuButton("my-mod.stats", "MY_MOD_STATS", ShowStats) { Where = PauseWhere.Fight | PauseWhere.Map });
		MenuButtons.Add(ButtonPlace.AtlasBar, new MenuButton("my-mod.shop", "MY_MOD_SHOP", OpenShop) { IconFile = "ui/shop.png" });
		MenuButtons.Add(ButtonPlace.MapBar, new MenuButton("my-mod.dice", "MY_MOD_DICE", RollDice) { Visible = () => MyState.CanRoll });
	}
}
```

- **`ButtonPlace.MainMenu`**: a copy of the title screen's CREDITS under it; START and CREDITS move up a row for each.
- **`ButtonPlace.Pause`**: the options window, which is the title screen's settings and the pause menu on the
  atlas, the map and in fights; a row under RESUME's. `Where` names the windows (`PauseWhere.Title`, `Atlas`,
  `Map`, `Fight`, `Paused` for the three pause menus, `All`, the default).
- **`ButtonPlace.AtlasBar`**: a copy of the atlas's ACHIEVEMENTS button in its bottom bar: `Icon` (a sprite) or
  `IconFile` (a PNG of the mod, its path from the mod's folder) drawn whole as the button (about 140 x 130: draw its
  round backing too, as the game's icons have), else the encyclopedia's book; the words on its banner.
- **`ButtonPlace.MapBar`**: a row of the game's buttons along the bottom of the map, the icon beside the words.
- `Text` is a text key (the mod's `strings/<language>.json`) or the words themselves; `Order` sorts within
  your mod; `Visible` is asked each time the menu is drawn; a throwing `OnClick` or `Visible` is logged under
  your mod and never stops the menu. `MenuButtons.Remove(id)` takes one away.

## Mod settings (`ModOptions`)

```csharp
ModOption loud = ModOptions.Toggle("loud", "MY_MOD_LOUD", true);
ModOption power = ModOptions.Slider("power", "MY_MOD_POWER", 1f, 0f, 3f, 0.5f);
ModOption mode = ModOptions.Choice("mode", "MY_MOD_MODE", "calm", "calm", "wild");
ModOptions.Key("panel", "MY_MOD_PANEL_KEY", "Ctrl+Shift+F9", () => MyPanel.Toggle());

if (loud.On) { ... }
float damage = 10f * power.Number;
power.Changed += option => ModLog.Info("power is now " + option.Number);
```

- They show in the options window's **MOD SETTINGS** tab (the button shows once any mod has settings), each
  mod under its name, each setting as its kind's row: a toggle (`NAME: ON` / `OFF`), a slider, a choice
  (pressing steps to the next word), keys (pressing waits for the next keys; Escape keeps the old ones), with a
  **RESET TO DEFAULTS** row per mod. A setting's `Tip` shows as a line under it.
- Values are saved at once, per mod, in `<settings folder>/mod-options/<mod id>.json` (next to the game's
  `mod-settings.json`), and read back the next time the mod registers the setting. Values of settings a mod
  no longer registers stay in its file.
- Read them from C#: the `ModOption` returned (`On`, `Number`, `Word`, `Chord`, `Value`), or by name anywhere
  (`ModOptions.On("my-mod.loud")`, `ModOptions.Number("my-mod.power")`, `ModOptions.Word("my-mod.mode")`,
  `ModOptions.Find(id)`). `Value` can be set; it is clamped and stepped (sliders), checked (choices, keys) and saved.
- A key setting with an action is a hotkey (`ModHotkeys`, id `mod.key`) that follows the setting when the player changes it.
- **Content reads them too**: the ability expression `option(#key)` or `option(#mod, #key)` gives a setting as
  a number, read each time the expression is (a slider's value, 1 or 0 for a toggle, a choice's index; 0 when
  there's no such setting). Expressions can't write dashes, so `#my_mod` matches the mod `my-mod`; `#key` alone
  finds the first mod's setting with that key. For example `"MaxDamage": "stat(%CASTER, #attackDamage) * option(#my_mod, #power)"`.

## HUD widgets (`HudWidgets`)

```csharp
HudWidgets.Indicator(HudPlace.Fight, "my-mod.turn", () =>
{
	FightControl fight = FightControl.Current;
	return fight?.ActiveUnit == null ? null : "ROUND " + fight.Round + ": " + ModUIKit.Words(fight.ActiveUnit.NameKey);
});
HudWidgets.Add(HudPlace.Map, "my-mod.gold", holder =>
{
	RectTransform plate = ModUIKit.Panel(holder, new Vector2(300f, 46f));
	ModUIKit.Stretch(plate);
	ModUIKit.Label(plate, "", 20f);
}, holder => holder.GetComponentInChildren<TMPro.TextMeshProUGUI>().text = "Gold " + MyState.Gold);
```

- An **indicator** is a line of words on a plank of the game's list rows, read again every `Every` seconds
  (0.5 by default); returning null or empty hides it. `OnClick` makes it a button.
- A **built widget** gets a holder (300 x 46 by default; size it with its `sizeDelta` or a `LayoutElement`) to fill
  once in `Build`, then `Refresh` runs every `Every` seconds.
- Places: `HudPlace.Fight` (top left, under the help button; hidden with the fight's HUD in cinematics),
  `Atlas` and `Title` (top right, under the options button), `Map` (top right, left of the hero bar), `Overlay` (a canvas of its own above
  everything, kept across scenes, its lines plain text along the top right, as developer mode's line).
  Each sits in that HUD's own canvas, so it draws with it.
- `Visible` hides a widget while it says no; past six, one **MORE** line opens the rest in a list window.

## Hero panels (`HeroPanels`)

```csharp
HeroPanels.Add("my-mod.bio", "MY_MOD_BIO", (window, heroId) =>
{
	window.Label("MY_MOD_BIO_" + heroId.ToUpperInvariant());
	window.Button("MY_MOD_RENAME", () => Rename(heroId));
});
```

A tab (a game button) on the hero details' right edge, in the atlas's hero room and the map's hero details,
for every hero (or those `Visible(heroId)` says); pressing it opens a window in the game's look (below)
titled with the tab, which the panel fills for the hero shown.

## Tooltip lines (`TooltipLines`)

```csharp
TooltipLines.Ability("my-mod.combo", ability => MyCombos.Has(ability.AbilityId) ? "Starts a combo" : null);
TooltipLines.Unit("my-mod.bounty", unit => MyBounties.Of(unit) is int gold ? "Bounty: " + gold + " gold" : null);
```

Ability lines go at the end of every ability description the game shows (the fight's skill bar, the unit
details, the hero room, the arena); unit lines at the end of the fight's unit details window. A line comes from
a function of the ability (its `Ability`, `Owner`, `AbilityId`) or the unit; null or empty gives none; one
that throws is left out and logged once.

## Toasts, popups and windows (`ModUI`, `ModWindow`)

```csharp
ModUI.Toast("MY_MOD_SAVED");
ModUI.Toast("Gerald found a sword", 4f, "Loot");
ModUI.Popup("MY_MOD_RESET_ASK", new[] { "BUTTON_OK", "MY_MOD_CANCEL" }, i => { if (i == 0) Reset(); });

ModWindow window = ModUI.Window("MY_MOD_TITLE");
window.Label("MY_MOD_INTRO");
window.Button("MY_MOD_GO", Go);
window.Toggle("MY_MOD_LOUD", loud.On, on => loud.Value = on);
window.Slider("MY_MOD_POWER", power.Number, 0f, 3f, 0.5f, v => power.Value = v);
window.Choice("MY_MOD_MODE", new[] { "calm", "wild" }, mode.Word, w => mode.Value = w);
window.Key("MY_MOD_PANEL_KEY", "Ctrl+F9", keys => ...);
window.Option(power);
window.Custom(holder => ModUIKit.Button(holder, "MY_MOD_EXTRA", Extra, new Vector2(200f, 50f)));
window.Show();
```

- A **toast** is a short note at the top of the screen for a few seconds (in the achievement notice's look
  where the scene has it), stacked when there are several.
- A **popup** is the game's own modal dialog with buttons; `chosen` gets the button's index (-1 when cancelled).
- A **window** is a wood window of the mod menus' look over the dimmed screen, its title on a red ribbon, five rows a
  page with MORE for the next (buttons, toggles with a check box, sliders, choices and keys), the X and Escape closing
  it (`Closed` tells you).
  `Clear` and add again to redraw it; `Discard` destroys it.

## Panels, commands and keys (`Panels`, `DevCommands`, `HookKeys`; content API 3.18)

A **command** is something a player can do, named once: its words, one line saying what it does, where it applies
(`HookWhere`: the title screen, the atlas, the map, a tavern, a fight, or any screen), whether it changes the
player's save (the panel shows an amber **changes your save** tag), whether it counts as a cheat, its parameters, and
a run that returns its result's words. A **panel** is a drop-down window of commands, in sections of rows; a **key**
opens a panel or runs a command. Players reach panels and keys in every game, not only developer mode: a player who
wants to cheat may, and cheats may change real saved profiles.

```csharp
DevCommands.Register(new DevCommand("my-mod.armour", "Armour up", args =>
{
	Unit unit = PickerSources.FightUnit(args.Text("unit"));
	FightControl.Current.SetArmor(unit, args.Number("amount"));
	return ModUIKit.Words(unit.NameKey) + " has " + args.Int("amount") + " armour";
}) { Description = "Sets a unit's armour", Where = HookWhere.Fight, Cheat = true }
	.With(new CommandParameter("unit", ParameterKind.Choice) { Source = "fightUnits" })
	.With(new CommandParameter("amount", ParameterKind.Number) { Default = 10f, Min = 0f, Max = 999f, Step = 1f }));

Panels.Add(new HookPanel("my-mod.tools", "My tools")
	.Add(new PanelSection("my-mod.fight", "Fight")
		.Add(new PanelRow("my-mod.armour", RowControl.PickerNumber) { ButtonText = "Set" })
		.Add(new PanelRow(BuiltInCommands.HealParty))));
Panels.AddSection("game.dev", new PanelSection("my-mod.extra", "My mod"));
HookKeys.Add("openTools", "Open my tools", "Ctrl+F9", "my-mod.tools");
PickerSources.Add("my-mod.colours", () => new[] { new PickerChoice("red", "Red"), new PickerChoice("blue", "Blue") });
CommandResult result = DevCommands.Run("my-mod.armour", new Dictionary<string, object> { ["unit"] = "Gerald1", ["amount"] = 20f });
```

- **Running a command** (`DevCommands.Run(id, values)`, or a row, or a key) fills the values it isn't given with its
  parameters' defaults, clamps and steps numbers, reads toggles and choices, and refuses (a `CommandResult` that isn't
  `Ok`, with words saying why) where it doesn't apply, for a value its parameter can't take, for an unknown command,
  and when its run throws (logged under its mod). A run throws `CommandRefused("No fight to heal in")` to refuse with
  words of its own; a run returning nothing reads "done". `Value` gives a command's value now, for the rows showing
  it (a switch's on or off, a slider's number).
- **Cheats**: a command with `Cheat` set makes the session cheated when it runs (`DevCommands.Cheated`, `Cheats`; it
  lasts until the game quits), raising `DevCommands.Cheating` each time: the point where what a cheat turns off hangs
  (whether Steam achievements and scores stay off once cheated is decided later). A command's C# may call
  `DevCommands.MarkCheated(what)` for something it does that counts.
- **Rows** (`PanelRow`) run a command with a control: `Button` (a run button), `Switch` (on or off, the command's
  first toggle parameter, or `"on"`), `Number` (a number box and a button), `Slider`, `Picker` (a list of choices
  and a button), `PickerNumber` (both) or, since 3.20, `TwoPickers` (two lists side by side and a button: the
  command's first two choice parameters, such as a node and a quest; each picker shows its parameter's words until
  picked, "Quest...", and the row runs once both are picked). A row's words, description, where and save tag are its
  command's unless it says; `Args` are values it always gives; `Parameter`, `NumberParameter` and `SecondParameter`
  name the parameters its controls set; `Min`, `Max`, `Step`, `Choices` and `Source` override its parameter's,
  `SecondChoices` and `SecondSource` the second picker's.
- **Pickers** take their choices from the parameter's (or row's) words or a **source**, read when the picker opens:
  `party` (the run's heroes, in a fight your side), `fightUnits`, `heroes` (the roster), `abilities`, `modifiers` (the
  fight's), `mapModifiers`, `units`, `recruits` (legends and minions at their first level), `nodes` (the map's),
  `quests`, `regions` (the adventures, since 3.29 said locked or won), `mapRegions` (the regions this run's map can move
  to), `items`, `languages`, and since 3.19 `shops` (the buff shops), `achievements`, `cinematics` (the fight's
  encounter's), `animations` (the developer menu's unit acted on's), `arenaFights`, `arenaTwists`, since 3.20
  `unitAbilities` (the unit acted on's skill bar: its default attack and abilities), or a mod's own
  (`PickerSources.Add`). `PickerSources.FightUnit(code)` and `RunHero(id)` find what a picker of fight units or the
  party chose.
- **Mod Studio** reads and drives them over its link (`docs/studio-link.md`, protocol 4, content API 3.20): `commands`
  lists every panel, command and key with the pickers' choices for the screen now, `runCommand` runs a command (a
  cheat marks the session cheated as the menu does), `pressKey` does what a key does and `show panel` drops a panel
  down; its Hooks page edits a mod's panels, commands and keys, and its Game panel lists and runs the game's commands.
- **Panels** show only the rows whose where matches the screen (a tavern, its dialog or the recruit window open on the
  map, is the map too), their sections in the
  hooks' order (the game's, then each mod's, by `Order`), sections with none hidden. `Panels.Open(id)`, `Close()`,
  `Toggle(id)` and `Showing` drive them from C#. A mod adds its own section to another's panel with `AddSection`
  (the game's developer menu, `game.dev`, takes one per mod). A panel's `Favourites` (row keys) are its player's first
  favourites, and its `Footer` a line along its foot (3.19).
- **Keys** are key settings of their mod in the options window's **MOD SETTINGS** tab, so the player rebinds them;
  `"BackQuote"` (also written `"Grave"` or `` "`" ``) is the key under Escape, matched by its place on the keyboard as
  well as by Unity's name, so keyboards of other layouts (where it types `^`, `§` or `½`) work. A key acts only where
  it applies, never while a text box has the keyboard; a key on a panel opens it, and closes the panel showing.
  Two panels' keys on the same keys never open two: the first registered wins (the game's own first).

### The panel

All panels are drawn alike, dropped down from the top over the game (80% of the screen's height), in the game's own
mod menus' look: a wood window with metal corners, warm browns and gold, Kenney's buttons and boxes recoloured
(`tools/make-menu-look.py`, our own bundle), parchment-coloured text in Noto Sans (from the game's own bundle, under the
SIL Open Font License; the game's plain text font where it can't be made). Along the top: its title, a **context
line** ("Fight: Cave Wolves, round 2, your turn (Gerald)"; "Map: Forest, 120 gold, 3 heroes"), a **search** box and
a close button; under them the player's **favourites** (the rows they starred, greyed where they don't apply) and
**recent** commands, kept per panel in the player's settings folder (`mod-options/panels/prefs.json`); then the
sections, each row a star, the command's words, its line, the amber tag and its control. A short **toast** at the
bottom says what each command did (red when refused); where it would cover something there it rises or moves
aside (`ToastPlace`, fix20): developer mode's line, Mod Studio's and Show FPS's, the fight's portrait, skill bar and end
turn button (where they stand when shown, so it stays put as they slide), the game's controls along the bottom, and,
while a panel shows, the panel itself. Keys: `/` searches (Enter runs the best match; words starting
a command's name first, then words in it, then its line or section), Up and Down pick a row and Enter runs it,
Escape or the key that opened it closes it. The wheel scrolls the rows (and an open picker's choices) wherever the
pointer is over them, buttons, boxes and sliders included, three rows a step (`PanelView.WheelStep`; a click of the
wheel on Linux is half a step), and dragging a row scrolls them too (fix21). While it shows, the game reads none of
its own keys, buttons, mouse buttons or wheel.

### The developer menu (`game.dev`, content API 3.19)

The game's own developer menu is a panel like any mod's, built from these hooks (`DevMenu`, the commands in
`BuiltInCommands`): `game.dev`, titled **Developer menu**, on the key under Escape (the game's key setting
`devMenu` in the **MOD SETTINGS** tab, so players rebind it), in every game, players' too (a player who wants to cheat
may; cheats change the real saved profile, and the rows that do carry the amber tag). Its sections, in order: **This
screen** (the fight's, the map's, a tavern's, the atlas's), **The party**, **The run and the map**, **The profile**,
**The game**, then each mod's (`{"panel": "game.dev", "sections": [...]}`, or `Panels.AddSection(DevMenu.PanelId, ...)`
in C#). Its favourites start with heal the party, win the fight and the game's speed (`HookPanel.Favourites`) until
the player stars or unstars a row; recent fills as commands run. Once the session is cheated, a line along its foot
says so (`HookPanel.Footer`) and what the cheated switch holds.

**The cheated switch.** `PlatformServices.CheatsKeepSteamOff` (on by default):
from the moment the first command marked `Cheat` starts (`DevCommands.CheatRunning`, then `Cheated`), achievement
progress and arena scores stay on the profile only for the rest of the session (`PlatformServices.Progress` gives
`ProfileOnly`, as on a Mod Studio test profile), so nothing reaches Steam's achievements or leaderboards. An
achievement completed so is marked on the profile (`AchievementState.profileOnly`, in the save) and never reaches Steam
later either (E4): not when a clean session moves its progress again, nor when the achievements screen tells Steam of
the profile's completed ones (`PlatformServices.TellUnlocked`); reset and completed cleanly, it does. Off, a cheated
session's progress goes to Steam as any other, and so do achievements marked before (the game as it was).

**The base game's own tools are retired** (E4, `dev-menu-inventory.md` "What E4 did"): Ironhide's tabbed debug panel
never opens, SRDebugger's options tab, Ctrl+Shift+F1 to F4 shortcuts and corner trigger are off, and the old debug keys
(Shift+H, Space, portrait clicks, Shift+M, N and B) are gone, in developer mode or not; this menu replaces them.
Developer mode's F7 still opens SRDebugger's console, and F8 its list of problems. Escape closes either and nothing
under it (fix20): while one shows, and to the end of the frame it closes in, the game reads no Escape or Cancel
(`KeyboardFocus.EscapeTaken`, `Input.CancelHeld`), as with a panel showing, so the options window doesn't open behind.

**Run replays.** A command marked `Cheat` or `ChangesSave` that runs while a run is in progress is recorded among the
run's choices (`cheat <id> <place> name=value ... @draws`, `DevCommands.ChoiceKind`), so a bug report shows where the
run was cheated, and its replay (`tools/replay-report.sh`) runs the command again at the same point
(`DevCommands.RunAt`): on the map before the next question, in a fight before the party's next action (a command run
during an enemy's turn so replays a little later, and may drift there).

**Speed.** The menu's game speed stays across fights until changed; Mod Studio's link resets only a speed it set
itself, back to the menu's (`StudioLinkControls.HoldsSpeed`).

**Acting on a unit or hero.** Commands about one unit (an extra turn, a modifier, an ability, an animation) act on
the fight's unit picked with **Act on a unit** (else whose turn it is); those about one hero on the map (a map
modifier, a stat, a level) on the party's hero picked with **Act on a hero** (else the first). Kill a unit and set a
unit's health pick their unit themselves.

**Trying an adventure** (3.29). On the atlas: **Unlock an adventure** or **Win an adventure** (the atlas opens again
and plays what that unlocked, as after a real win), **Lock an adventure**, **Replay the unlocks**. On its map: **Show
node ids** (each node's and stop's id, its quest and where the quest came from), **Go to a node**, **Fight the boss**
(the adventure's `bossNode`), **Reward tier** (simple or complex rewards from every quest) and **New map** (the same
adventure on a new seed). Mod Studio's link does the same jump and unlock (`goto node`, `unlock adventure`) with the
same code (`GameEdits`).

### Built-in commands

The game's own, for any panel, key or command (`BuiltInCommands`, ids `game.*`), every one in the developer menu.
Where: F fight, M map, T tavern, A atlas, any. Save: changes the save (the run or the profile; **now**: saves at once).
Cheat: counts as a cheat. The commands' parameters are their pickers and number boxes (sources below).

| Command | What | Where | Save | Cheat |
|---|---|---|---|---|
| **This screen** | | | | |
| `game.actOnUnit` | the unit the unit commands act on (`unit`, fight units) | F | no | no |
| `game.winFight`, `game.loseFight` | the fight (in several rooms, this room) ends won or lost | F | yes | yes |
| `game.beatEnemies` | every enemy standing dies, their deaths shown (a wave still to come arrives) | F | yes | yes |
| `game.restartFight` | the fight from its beginning (a test fight from its first room, as Mod Studio's restart does) | F | no | yes |
| `game.skipTurn` | ends whoever's turn it is | F | no | yes |
| `game.extraTurn` | the unit acted on plays again after this turn | F | no | yes |
| `game.killUnit` | a unit dies (`unit`) | F | yes | yes |
| `game.setHealth` | a unit's health (`unit`, `health`, at most its full health) | F | yes | yes |
| `game.giveModifier` | a status on the unit acted on (`modifier`, `turns`, -1 until removed) | F | no | yes |
| `game.giveAbility` | an ability for the unit acted on, this fight (`ability`) | F | no | yes |
| `game.useAbility` | the unit acted on uses one of its abilities on a unit, now, from where it stands (`ability` of its skill bar, `target`; two pickers; 3.20) | F | yes | yes |
| `game.spawnUnit` | units next to that side's (`unit`, `count` 1 to 5, `side`: enemy, party, neutral); the menu's rows Spawn enemies and Spawn allies | F | yes | yes |
| `game.controlEnemies` | you play the enemies' turns too, this fight (`on`) | F | no | yes |
| `game.aiPlaysMySide` | the AI plays your side, this fight (`on`) | F | no | yes |
| `game.unlimitedActions` | your units' actions and cooldowns back each turn, this fight (`on`) | F | no | yes |
| `game.fightCinematic` | one of the encounter's cinematics, now (`cinematic`) | F | no | no |
| `game.playAnimation` | one of the unit acted on's animations (`animation`) | F | no | no |
| `game.startQuest` | any quest, on the node you're on (`quest`) | M | yes | yes |
| `game.putQuest` | any quest in place of a node's own, played when the party gets there (`node`, `quest`; two pickers; 3.20) | M | yes | yes |
| `game.goToNode` | the party put on a node of the map, its quest played from its arrival (`node`) (3.29) | M | now | yes |
| `game.fightBoss` | the adventure's boss quest (its boss node's, `bossNode` in its adventure file, else `boss`), here (refused on a map without that node) | M | yes | yes |
| `game.replayNode` | the node you're on plays again | M | yes | yes |
| `game.revealMap` | every node shown, with its quest | M | yes | yes |
| `game.openShop` | one of the buff shops, here (`shop`) | M | yes | yes |
| `game.restockShop` | new goods in the shop open, free | M | yes | yes |
| `game.offerRecruits` | the tavern offering copies of a legend or minion (`unit`, `count` 1 to 4) | M, T | yes | yes |
| `game.arenaFight` | the arena's fight (`fight`; the arena open) | A | yes | yes |
| `game.replayArena` | today's daily arena playable again | A | yes | yes |
| `game.arenaTwist` | an arena twist on, or off again (`twist`) | A | yes | yes |
| **The party** | | | | |
| `game.healParty` | every hero back to full health (in a fight, your side, armour too) | F, M, T | yes | yes |
| `game.refillParty` | your units' actions back, cooldowns ended | F | no | yes |
| `game.reviveParty` | your side's dead come back, each as it started the fight (a run's hero with the abilities picked in the run) | F | yes | yes |
| `game.actOnHero` | the hero the hero commands act on (`hero`, the party) | M, T | no | no |
| `game.clearInjuries` | injuries, blessings and map stat changes off; full health | M, T | yes | yes |
| `game.mapModifier` | an injury or blessing on the hero acted on (`modifier`, `steps`) | M, T | yes | yes |
| `game.heroStat` | a map stat of the hero acted on up or down (`stat`, `by`) | M, T | yes | yes |
| `game.addToParty` | a legend or minion joins (`unit`; at most the game's party size) | M, T | yes | yes |
| `game.setLevel` | the hero acted on at a level (`level`): the abilities it picked kept, those of new levels drawn as the game draws | M, T | yes | yes |
| **The run and the map** | | | | |
| `game.addGold` | gold for the run (`amount`, below 0 takes it away) | M, T | yes | yes |
| `game.setGems`, `game.setFood`, `game.setFame` | the run's gems, food or fame (`gems`, `food`, `fame`) | M, T | yes | yes |
| `game.addOrbs` | promotion orbs (`orbs`) | M, T | yes | yes |
| `game.giveItem`, `game.takeItem` | items into or out of the inventory (`item`, `count`) | M, T | yes | yes |
| `game.upgradeLevel` | an upgrade category's level for this run (`category`, `level` 0 to 5) | M, T | yes | yes |
| `game.randomEvents` | a random event on every step, this session (`on`) | M, T | no | yes |
| `game.skipFights` | a fight node asks whether to fight, and the result if not, this session (`on`) | M | no | yes |
| `game.autoWinFights` | every fight node won at once, this session (`on`) | M | no | yes |
| `game.pickChallenges` | dice rerolled and challenge results picked, this session (`on`) | M | no | yes |
| `game.rewardTier` | the rewards quests give, this session (`tier`: `played`, by the party's stars as the game does; `simple` or `complex`, every quest's) (3.29) | M | no | yes |
| `game.winRun`, `game.loseRun` | the run ends won or lost | M | yes | yes |
| `game.switchRegion` | the run goes on in another region's map (`region`) | M | now | yes |
| `game.restartRun` | the run from its beginning | M | now | yes |
| `game.newMap` | the run's adventure from its start on a new seed (said in the toast): its map's quests drawn anew, the party it set out with, the run's difficulty (3.29) | M | now | yes |
| `game.endRun` | the run in progress ends without rewards | A | now | yes |
| **The profile** | | | | |
| `game.unlockAllHeroes`, `game.unlockHero`, `game.lockHero` | heroes of the roster (`hero`) | A, M, T | yes | yes |
| `game.unlockAllAdventures` | every adventure (its unlock achievement and the adventures gating it won) | A, M, T | yes | yes |
| `game.unlockAdventure`, `game.lockAdventure` | one adventure (`adventure`, the picker saying which are locked or won): its unlock achievement and the adventures gating it (a polaroid's `unlockedBy`) won, or both undone; locking keeps the tutorial done, so one only the tutorial opens, or that nothing locks, is refused; on the atlas it opens again to show it (3.29) | A, M, T | yes | yes |
| `game.winAdventure` | one adventure noted won as a run's victory records it (its victory achievements, the win kept in the save), so what it unlocks opens; on the atlas it opens again and the unlocks play (`adventure`) (3.29) | A, M, T | yes | yes |
| `game.replayUnlocks` | the atlas's unlock reveal of every adventure unlocked plays again (on the atlas at once, else the next time it opens) (3.29) | A, M, T | yes | yes |
| `game.rosterXp` | a hero's roster XP (`hero`, `xp`, below 0 takes it away) | A, M, T | yes | yes |
| `game.maxRanks` | every unlocked hero at its highest rank | A, M, T | yes | yes |
| `game.difficulty` | the difficulty new adventures start at (`difficulty`) | A | yes | no |
| `game.completeAchievement`, `game.resetAchievement` | an achievement on the profile (`achievement`) | A, M, T | yes | yes |
| `game.saveNow` | the profile and run saved at once | A, M, T | now | no |
| **The game** | | | | |
| `game.speed` | how fast everything plays (`speed`, 0.25 to 4, 1 normal; kept across fights) | any | no | no |
| `game.hideHud` | the map's or the fight's bars and windows hidden, for pictures (`on`) | F, M, T | no | no |
| `game.reloadMods` | reads every mod again where you are (developer mode's F5) | any | no | no |
| `game.problems` | what went wrong with the mods and the game, in a window (as F8) | any | no | no |
| `game.console` | the game's log (as F7) | any | no | no |
| `game.savesOff` | no save written this session (`on`) | any | no | no |
| `game.language` | another language at once, the run kept (`language`) | any | no | no |
| `game.showTextKeys`, `game.showMissingText`, `game.showAbilityParts` | text debugging: keys first, untranslated in cyan, ability text parts (`on`) | any | no | no |
| `game.logAbilitySteps` | each ability step written to the log (`on`) | any | no | no |
| `game.showHexes` | the fight's hexes drawn, coloured by where units walk (green), an obstacle (yellow) or blocked (red), this session (`on`; `walkable` false: the grid only) (3.20) | F | no | no |
| `game.showNodes` | over the map, each node's and stop's id, its quest and where the quest came from in the adventure's quest assigner (`forced`, `group` and its name, `its own` list, `default`, or `put there` by a quest or a cheat; a stop with the default quest shows its id only), while the map waits for your next node, this session (`on`) (3.29) | M | no | no |
| `game.showFps` | the frames a second on the overlay's line: the top right of every screen, the bottom right in a fight (`on`) (3.20) | any | no | no |
| `game.combatLog` | the fight's combat log, line by line, newest at the bottom, in a window (the base game's, drawn in this menu's look; also written to the game's log) (3.20) | F | no | no |
| `game.outlineTextBoxes` | every text box's edges drawn (red: its margins), new ones too, until switched off (`on`) (3.20) | any | no | no |

Where a command can't run it refuses with words (the toast, red): "There's no fight going on", "There's no run in
progress", "The map is busy: try again when it waits for your next node", "Open the arena first", "This map has no boss
node \"boss\"", "Forest opens once the tutorial is done: locking it would send the profile back to the tutorial",
and so on. Left out of the menu on purpose (`dev-menu-inventory.md`, "What E3 built"): save wipes and slot tests,
the cloud's achievement reset, fake leaderboard scores, loaders of scenes the game lacks and the scene-reloading language
change. The two that needed two pickers at once came in 3.20 with the two-picker row: put a quest on a node, make a unit
use an ability on a target. The four E4 moved here
from the base game's debug tools (show hexes, show FPS, combat log, outline text boxes) came in 3.20 too. The adventure
commands (go to a node, show node ids, the reward tier, unlock, lock and win one adventure, replay the unlocks, a new
map) came in 3.29, for trying an adventure quickly; `game.fightBoss` follows the adventure's `bossNode` since then.

## The UI kit (`ModUIKit`)

For widgets and custom rows: `Label`, `Button` (a copy of the options window's RESUME), `RowButton` (a row of
its list window, with an on and an off look), `Toggle`, `Slider` (a copy of its sound slider), `Panel` (a
plank of its list rows), `Image`, `LoadSprite(mod, file)` (a PNG of a mod), `Words(textOrKey)` (a text key
in the player's language), `SetText(object, words)`. They copy the game's pieces from the options window of
the scene showing; where there is none (a test) they are plain pieces with the same behaviour.

## Settings, buttons, indicators, tooltip lines, hero panels, commands, panels and keys without C# (`ui/*.json`)

A mod can declare simple hooks in JSON files in its `ui/` folder (at its root, or in a package's own `ui/`);
every `*.json` there is read once per mod configuration:

```json
{
	"settings": [
		{ "key": "showPower", "type": "toggle", "text": "MY_MOD_SHOW_POWER", "default": true },
		{ "key": "power", "type": "slider", "text": "MY_MOD_POWER", "default": 2, "min": 0, "max": 10, "step": 1, "tip": "MY_MOD_POWER_TIP" },
		{ "key": "mode", "type": "choice", "text": "MY_MOD_MODE", "default": "calm", "choices": ["calm", "wild"] },
		{ "key": "toastKey", "type": "key", "text": "MY_MOD_TOAST_KEY", "default": "Ctrl+Shift+F11", "action": { "toast": "MY_MOD_HELLO" } }
	],
	"buttons": [
		{ "id": "news", "place": "mainMenu", "text": "MY_MOD_NEWS", "order": 5, "action": { "popup": "MY_MOD_NEWS_TEXT", "buttons": ["BUTTON_OK"] } },
		{ "id": "settings", "place": "pause", "text": "MY_MOD_SETTINGS", "where": ["fight", "map", "atlas"], "action": { "settings": true } },
		{ "id": "site", "place": "mapBar", "text": "MY_MOD_SITE", "icon": "ui/icon.png", "action": { "openUrl": "https://example.com" } },
		{ "id": "wild", "place": "atlasBar", "text": "MY_MOD_WILD", "icon": "ui/icon.png", "action": { "toggle": "mode" } }
	],
	"indicators": [
		{ "id": "power", "place": "fight", "text": "MY_MOD_POWER_LINE", "visibleWhen": "showPower" }
	],
	"tooltips": [
		{ "id": "combo", "on": "ability", "abilities": ["my_strike"], "text": "Starts a combo", "visibleWhen": "showPower" },
		{ "id": "bounty", "on": "unit", "units": ["OrcWarrior"], "text": "Bounty: {power} gold" }
	],
	"heroPanels": [
		{ "id": "story", "text": "MY_MOD_STORY", "heroes": ["gerald"], "lines": ["MY_MOD_STORY_{hero}"], "buttons": [ { "text": "MY_MOD_SAY_HI", "action": { "toast": "Hi" } } ] }
	]
}
```

Commands, a panel and its key (content API 3.18): a panel on Ctrl and the key under Escape (the key alone opens the
game's developer menu) with two sections and a row of each control (`MyMod.Spawn` is a `[ContentHooks]` method of the mod's C#; the panels fixture,
`ExportedProject/TestFixtures/ModsPanels/panels`, is much like it, with its C# too):

```json
{
	"settings": [ { "key": "loudSetting", "type": "toggle", "text": "Loud messages", "default": false } ],
	"commands": [
		{ "id": "colour", "text": "Pick a colour", "description": "One of three colours", "cheat": true,
			"parameters": [ { "name": "colour", "type": "choice", "choices": ["red", "green", "blue"] } ],
			"run": { "toast": "Colour: {colour}" }, "result": "The colour is {colour}" },
		{ "id": "loud", "text": "Loud messages", "parameters": [ { "name": "on", "type": "toggle" } ],
			"run": { "toggle": "loudSetting" }, "result": "Loud messages: {on}" },
		{ "id": "spawn", "text": "Spawn units", "where": "fight", "changesSave": true, "cheat": true,
			"parameters": [ { "name": "unit", "type": "choice", "source": "units" }, { "name": "count", "default": 1, "min": 1, "max": 5, "step": 1 } ],
			"run": { "hook": "MyMod.Spawn" }, "result": "Spawned {count} {unit}" },
		{ "id": "pair", "text": "Pair them up", "parameters": [ { "name": "colour", "type": "choice", "choices": ["red", "blue"] },
				{ "name": "hero", "type": "choice", "source": "party" } ], "run": { "toast": "{hero} wears {colour}" } },
		{ "id": "rich", "text": "Get rich", "run": [ { "command": "game.addGold", "args": { "amount": 1000 } }, { "toast": "Spend it well" } ] }
	],
	"panels": [
		{ "id": "tools", "title": "My tools", "sections": [
			{ "id": "party", "title": "The party", "rows": [
				{ "command": "game.healParty", "button": "Heal" },
				{ "command": "game.addGold", "control": "number", "button": "Add" },
				{ "command": "loud", "control": "switch" }
			] },
			{ "id": "game", "title": "The game", "rows": [
				{ "command": "game.speed", "control": "slider" },
				{ "command": "colour", "control": "picker", "button": "Pick" },
				{ "command": "spawn", "control": "pickerNumber", "button": "Spawn" },
				{ "command": "pair", "control": "twoPickers", "button": "Pair" },
				{ "command": "rich", "id": "rich", "where": ["map"] }
			] }
		] },
		{ "panel": "game.dev", "sections": [ { "id": "mine", "title": "My mod", "rows": [ { "command": "rich" } ] } ] }
	],
	"keys": [
		{ "key": "openTools", "text": "Open my tools", "default": "Ctrl+BackQuote", "panel": "tools" },
		{ "key": "heal", "text": "Heal the party", "default": "Ctrl+H", "command": "game.healParty", "where": ["fight", "map"] }
	]
}
```

- **settings**: `key` (letters, digits, `_`; how expressions name it), `type` (`toggle`, `slider`, `choice`,
  `key`), `text`, `default`, `tip`, `order`; sliders `min`, `max`, `step`; choices `choices`; keys an `action`
  run when they go down.
- **buttons**: `id` (your mod's id is put in front unless it has a dot), `place` (`mainMenu`, `pause`,
  `atlasBar`, `mapBar`), `text`, `action`, `order`, `icon` (a PNG of the mod, for the bars), `where` (pause
  buttons: `title`, `atlas`, `map`, `fight`), `visibleWhen` (a toggle setting's key: shown while it is on).
- **indicators**: `id`, `place` (`title`, `atlas`, `map`, `fight`, `overlay`), `text`, `order`,
  `visibleWhen`, `action` (pressing it).
- **tooltips** (2026-12-27, content API 3.17): `id`, `on` (`ability`, the default, or `unit`), `abilities` (ability
  ids, `on` `ability`) or `units` (unit ids or a hero's unique id, `on` `unit`): the line goes on those (one id or a
  list; none: every one), `text`, `visibleWhen`. Ability lines end every ability description the game shows; unit
  lines the fight's unit details, as `TooltipLines` does.
- **heroPanels** (2026-12-27, content API 3.17): `id`, `text` (the tab's words), `heroes` (roster ids it shows for;
  none: every hero), `lines` (the window's lines, `{hero}` the hero's roster id, so `"MY_MOD_STORY_{hero}"` names a
  text key per hero), `buttons` (each a `text` and an `action`), `order`, `visibleWhen`; it needs lines or buttons.
- **commands** (content API 3.18): `id`, `text`, `description`, `where` (`title`, `atlas`, `map`, `tavern`, `fight`,
  `any`: one word or a list; none: any), `changesSave`, `cheat`, `order`, `parameters` (each `name`, `type`: `number`,
  the default, `text`, `toggle` or `choice`; `text`, `default`; a number's `min`, `max`, `step`; a choice's `choices`
  or `source`), `run` (an action, or a list run in order: the actions below, their words' `{name}` filled from the
  command's values, and `{"command": id, "args": {...}}` running another command, the game's built-in ones too, a
  refusal refusing the whole command) and `result` (its result's words, `{name}` and `{key}` filled; else the last
  command run's words).
- **panels** (content API 3.18): `id`, `title`, `sections`; or `panel` (another mod's panel's id, `game.dev` for the
  game's developer menu) and `sections`, added to that panel as the mod's. Each section `id`, `title`, `order`, `rows`;
  each row `command` (an id of the mod's, or with a dot another's: `game.addGold`), `control` (`button`, the
  default, `switch`, `number`, `slider`, `picker`, `pickerNumber`, `twoPickers`), and as it needs: `id` (favourites
  keep rows by it), `text`, `description`, `where`, `changesSave`, `args`, `parameter`, `numberParameter`, `min`,
  `max`, `step`, `choices` (words, or `{"value": ..., "text": ...}`), `source`, `button` (its button's words); two
  pickers also `secondParameter`, `secondChoices` and `secondSource` (for its second picker, 3.20).
- **keys** (content API 3.18): `key` (the setting's key), `text`, `default` (its keys: `"BackQuote"`, the key under
  Escape, when none), `panel` or `command` (with `args`), `where`, `tip`.
- **actions**: `{"toast": text}`, `{"popup": text, "buttons": [...]}`, `{"openUrl": "https://..."}` (http or
  https only), `{"openFolder": "docs"}` (a folder inside the mod), `{"settings": true}` (opens the Mods tab),
  `{"toggle": key}` (flips a toggle setting or steps a choice), `{"hook": "MyMod.Hello"}` (a public static
  method with no parameters of a `[ContentHooks]` class).
- **Words** are text keys or the words themselves; `{key}` in a toast, popup, indicator, tooltip line or hero panel
  line is replaced by that setting of the mod as it reads now (`"Power {power} ({mode})"`).
- Mistakes (an unknown type, place, control, source or field; a missing key, id, action or run; a slider without a
  range; an address that isn't a web one; a game command that isn't there; a key with both a panel and a command) go
  into the content report under the mod, with the file and the entry
  (`my-mod: ui/menu.json buttons[1]: unknown place "roof"`), and count among the mod's errors in the Mods
  menu; everything else in the file still registers. Once every mod's files are read, rows naming a command that
  isn't there (or with no parameter for their control) and keys naming a panel or command that isn't there are
  reported under their mod too. `ModUIFiles.Check(mod, json, where)` reads a file the same way
  registering nothing and gives its mistakes (Mod Studio's Hooks page checks each change with it before saving).

## Credits

The game's credits list the loaded mods first: a **MODS** category with each mod's name, version and "by"
its `"author"`, then a category per mod with its `"credits"` lines, both from `mod.json`:

```json
{ "id": "my-mod", "name": "My mod", "version": "1.2.0", "gameApi": "3.15",
  "author": "Ada", "credits": ["Art: Grace", "Music: Alan", "Thanks to the testers"] }
```

## Testing your hooks

- `tools/check-content.sh --mods DIR` reads `ui/*.json` with the rest and prints their mistakes.
- The panels fixture mod `ExportedProject/TestFixtures/ModsPanels/panels` has JSON and C# commands, a panel on
  Ctrl and the key under Escape with a row of each control (two pickers from JSON and from C#), a section its C# adds and a key running a command; `HookPanelsTests`
  (EditMode) and `HookPanelsPlayTests` (PlayMode: the key over a fight and on the map) check it. The developer menu
  is checked by `DevMenuTests` (EditMode: every command's where, save and cheat, refusals, sources, the cheated switch,
  the speed, a cheated run replayed without a drift) and `DevMenuPlayTests` (PlayMode: the key over a fight and the map,
  a unit made to use its attack and a quest put on a node through their two-picker rows); the link's requests by
  `StudioLinkCommandsTests`.
- The hooks fixture mod `ExportedProject/TestFixtures/ModsHooks/hooks` uses every hook from C# and from
  `ui/menu.json`: a working example to copy. `GameHooksTests` (EditMode) and `GameHooksPlayTests` (PlayMode)
  check it, and the player smoke test (`tools/build-linux.sh smoke-mods`) plays it on the real screens
  (the `hooks ...` steps; with `-capture DIR` they are drawn to PNGs).
