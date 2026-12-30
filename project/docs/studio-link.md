# The link to Mod Studio: protocol reference (protocol 4)

The game's side of the link between the moddable game and Mod Studio (`mod-studio/`, which mirrors this page in
its `docs/link.md`). Code: `ExportedProject/Assets/Scripts/Ironhide.Legends/Ironhide/Legends/Services/Diagnostics/`
(`StudioLink.cs` the connection, `StudioLinkProtocol.cs` what every part shares, `StudioLinkRequests.cs` the
dispatch and the first requests, `StudioLinkPlaytest.cs`, `StudioLinkControls.cs`, `StudioLinkShow.cs`,
`StudioLinkRun.cs` (and `StudioLinkRun.Tavern.cs`) with `StudioProfiles.cs`, `StudioLinkControls.Level.cs`, `StudioLinkHooks.cs`, `StudioLinkCommands.cs`, `StudioLinkState.cs`, `StudioLinkContext*.cs`,
`StudioLinkActions.cs`;
live changes in `Model/Content/LiveReload.cs`, `LiveRefresh.cs`). How developer mode, live reload and test profiles
behave for the player: `docs/linux.md`.

## Connection

- Only in developer mode (`-dev`, `DeveloperMode`), in a player (never the Editor), on 127.0.0.1 only, port
  **47615** or `-studio-port N`.
- **One program at a time, first come** (since 2026-12-28; until then every new connection replaced the old one, so
  two programs that both reconnect every 2 s threw each other off every 2 s): a program that said `hello` keeps the
  game. A newcomer's first request decides at once: it takes the game when none has it, when it is **the same program
  come back** (its `hello` gives the `instance` of the one connected: that connection ends quietly and the files it
  laid stay, the new one's), or when the one connected never said `hello` (an old program or a probe, replaced as
  before); otherwise it is refused with **`taken`** (`program`, `version`: who has the game), its side of the
  connection ended after the answer, and the program connected is untouched. Only the program that has the game is
  answered and told the events; requests left by a program that lost it are dropped unanswered.
- **When the program that has the game leaves**, its unsaved files (laid over the mods by `apply`) are kept
  `StudioLink.ComeBackSeconds` (10 s) for it to come back (its `hello`'s `instance` again): then they stay, nothing
  read again. Another program taking the game first, or the time running out, drops them and reads those mods again
  from disk. A program that gave no `instance` has them dropped at once.
- The game's log says who connects and why each connection ends (`studio link: program #N connected from ...`,
  `#N is <program> <version>, pid P (instance I)`, `#N left (...)`, `#N dropped: <why>`, `hello refused (taken)`,
  `program #N left; its unsaved files are kept 10 s`, `came back as #M`, `didn't come back`).
- UTF-8, one JSON object per line (`\n`), each with a `"type"`.
- **Requests** (program to game) carry a number `"id"`. The game answers each exactly once, in order, on its main
  thread, with the same `"type"` and `"id"` and `"ok"`. `"id"` in an answer is always the request's own; no request
  names a thing `"id"` (each names it by its kind: `hero`, `adventure`, `node`, `unit`, `quest`, ...).
- **Events** (game to program) carry no `"id"`.
- A request that can't be carried out yet waits (at most 20 s, `StudioLink.WaitAtMost`, holding back the requests
  after it), then is carried out or refused as the game is: `playtest`, `fight`, `reload` and `apply` while scenes
  change and until the title has shown 5 s (`StudioLinkRequests.TitleSettles`: its save-slot sync touches the title
  when it finishes; `playtest` and `fight` also while the map moves, until it waits for the player's next node or for
  a click); `show`, `aim` and `answer` while scenes change (`show unitDetails` also while the turn order moves,
  `show` and `answer` while the atlas's unlock reveal is coming); `goto`, `profile use`/`game` and `snapshot restore`
  while scenes change, a switch waits or the title settles; `goto node`, `run`, `unlock`, `snapshot take` and
  `cinematic play` on the map until it waits for the player; `cinematic skip` while the unlock reveal is coming or a
  book opens; `fightcontrol` `win`, `lose`, `beatEnemies`, `nextRoom`, `step` and `aiPlaysPlayer` on while the game's
  options menu over the fight is opening or closing; nothing while a profile switch waits for its scene to go. The rest at once.
- **The context comes first**: when a request changed the context, the game sends the new context right before the
  request's answer, so the program's context is the one the request left when the answer comes.

## Conventions (every request and event)

- **Refusals.** `"ok": false` with:
  - `"why"`: a reason code (camelCase, listed in "Reason codes" below; Mod Studio words it in its language files),
  - `"whyValues"`: an object of the values the words name (always an object, `{}` when none),
  - `"whyText"`: the English words, also written to the game's log as `studio: <type> refused (<why>): <words>`,
  - (`"words"`, the same English words for Mod Studio builds of protocol 1, was left out in protocol 3.)
  An answer also gives back what was asked for (`what`, `hero`, `unit`, ...) whether it worked or not.
- **`unit`** is always a fight's runtime id (`Unit.unitId`, a number): in requests, answers, the context and the
  actions. A unit definition is **`def`** (its unit id, as `units/*.json` names it). In a fight a unit's `def` is
  the unit it is at its level (Gerald at level 2: `RLHumanGeraldLightSeekerLvl2`).
- **`hero`** is a roster id (`HeroRosterConfig`, the unit's `uniqueId`); the run controls also take a hero's unit id
  (or guid) for a party hero.
- **Hexes** are `[q, r]` of the current room, as its `board.json` gives hexes (`Scripting.Board`'s `Hex`: the whole
  board's coordinate less the room's `BoardOrigin`), everywhere: `spawn`, `aim`, the context's units and aiming, the
  `abilityUsed` action. A hex that isn't two whole numbers is `badHex`; one off the board `unknownHex`.
- **Seeds**: every request that starts a fight or a run answers the seed used (`playtest`, `fight`, `restart`,
  `fightcontrol restartFight`/`restartRoom` in a test fight, `goto adventure`); `fightStarted` carries it when known,
  and the context's `fight.seed` and `run.seed` say it. A test fight's seed seeds its fight in the fight scene (the
  stage's random, the turn order's rolls, the room) as its headless fight is, also while the profile has a run in
  progress (whose own fights draw their seeds from the run's random; a test fight draws nothing from it and records
  nothing in it), so a test fight started again, by Mod Studio or the developer menu, plays the same opening.
- **Picks** (a hero's skills by level) are an object by level, `{"2": [ability]}` (a single id is taken too).
- Reading (the context, `where`, `hello`) has no side effects: no singleton, metagame, stage, fight control, aiming
  data or event bus is made by reading.

## Versions

`hello` answers `"protocol": 4` (since 2026-12-28). What 4 added to 3 (Mod Studio's E5: the Hooks page's panels,
commands and keys, the Game panel's commands):

- the `commands` request (every panel, its sections and rows, every command with its parameters, every key, and the
  choices of each picker source they name for the screen now);
- the `runCommand` request (a command run with its values: its result's words, or `commandRefused` with them;
  `notHere`, `unknownCommand`, `needsCommand`);
- the `pressKey` request (a key's panel opened, or its command run; `unknownKey`, `notHere`);
- `show` `panel` (a panel dropped down in the game, its search filled; `unknownPanel`).

A game of protocol 3 answers these `unknownRequest` (`show panel` `unknownWhat`); Mod Studio of protocol 4 doesn't send
them to it and answers `oldGame` itself, as below.

What 3 added to 2 (Mod Studio's B10: Meet it in a tavern, a level
swapped in a running fight, the hooks shown in the game):

- the `tavern` request (a test profile's run whose start node is a recruit quest, the hero drawn first);
- the `level` request (a fight unit's level changed in place, as the live refresh changes a unit);
- `show` `options` (the options window where the game is, its Mods tab with `tab` `mods`);
- the context's fight units' `level` and `levels`;
- ui files' `tooltips` and `heroPanels` (`docs/modding/hooks.md`), listed by `hooks` as before (`tooltipLines`,
  `heroPanels`);
- refusals without protocol 1's `words` (only `whyText`).

**Old and new together.** A game of protocol 2 answers the new requests `unknownRequest` (and `show options`
`unknownWhat`); Mod Studio of protocol 3 reads `hello`'s `protocol` and doesn't send them to an older game, answering
for it with its own code `oldGame` ("this game is older than Mod Studio: update the moddable copy"), so nothing
half-works. A Mod Studio of protocol 2 never sends them and reads `whyText`, so a game of protocol 3 answers it as
before. Mod Studio says its own `protocol` in its `hello` too (the game reads nothing from it yet).

Protocol 1 (before 2026-12-24) was the first requests' plain words in `why`, the
show requests' codes with values as answer fields and `words`, and the others' codes with `whyValues` or
`whyText`. Kept for protocol 1 builds: a play test member's `unit` (read
when `def` isn't given, and answered beside `def`); the `fight` request; the `state` event (`words` until protocol 3). A protocol 1 build shows
the code where it showed words for `reload`, `apply`, `swap`, `restart`, `leave` and unknown requests (the codes read
as words: `busy`, `notInFight`, ...). What changed in 2:

| protocol 1 | protocol 2 |
|---|---|
| reload, apply, swap, restart, leave, broken, unknown request: `why` plain words | `why` a code (`busy`, `needsMod`, `unknownMod`, `outsideMod`, `notInFight`, `notTestFight`, `needsIn`, `notInParty`, `cantSwap`, `unknownUnit`, `badRequest`, `unknownRequest`, `failed`) |
| show, aim, answer: values as answer fields (`place`, `turn`, `cooldown`, `run`), words in `words` | values in `whyValues`, words in `whyText` |
| `noSuchUnit`, `noSuchStatus`, `noSuchAbility`, `noSuchHex`, `noSuchEncounter` | `unknownUnit`, `unknownStatus`, `unknownAbility`, `unknownHex`, `unknownEncounter` |
| `noSuchLevel`, `speedOutOfRange` | `badLevel`, `badValue` |
| show's `unknown` | `unknownWhat`, `unknownHero`, `unknownAdventure`, `unknownNode`, `unknownUnit`, `unknownHex`, `unknownAnswer` |
| aim's `noTarget`; show's `busy` on a busy map; show's `notInFight` in a fight not begun | `needsTarget`; `mapBusy`; `fightNotGoingOn` |
| `unlock` `id`; `cinematic play` `id` (answered as `id`, overwriting the request's) | `hero` / `adventure` / `achievement`; `quest` (answered as `quest`) |
| `snapshot restore` answers `run` (a bool) | `hasRun` |
| playtest member `unit`; answer member `unit`, `level`, `def` (the rank), `abilities` | `def`; `def` (as asked), `level`, `rank`, `abilities` (and `unit`, as asked) |
| `run` answer's party `hero` (the unit), `unique`; items `item`, `count` | the context's run: party `hero` (roster id), `def`, `level`, `abilities`; items `item`, `count` |
| context: hexes `[x, y]` points; statuses `id`; run party `unit`, `picks`; run items ids; profile always the game's (`name` "slot N"); fight switches read from the units and `Time.timeScale` | `[q, r]` of the room; `status`; `def`, `abilities`; `{item, count}`; `StudioProfiles.Active` (`slot` for the game's own); `StudioLinkControls`' switches, `stepping`, `timeScale`, `playtest` |
| `abilityUsed` `hex` a point | `[q, r]` of the room |
| | new: `hello.protocol`; `swap` by `unit`, answering `was`; `restart` and `restartFight`/`restartRoom` answer `seed`; `fightStarted.seed`; `answer` without a choice is `needsChoice`; context `overlaid`, `profile.switching`, `run.inProgress` |

Added within protocol 2 after Mod Studio's end-to-end run (2026-12-24): the context sent before an answer that
changed it; `waitsForClick` on layers and as a refusal (`show` on the atlas's unlock reveal or a message, where it
was `busy`; `playtest` on a map's book or comic, where it was `mapBusy`); `cinematic skip` closing the unlock reveal
and a book (`needsAnswer` for a choice) and pressing a fight cinematic's continue; `answer -1` closing the reveal
and pressing a book's only reply; `fightEnded` and the context's `result` once the end is decided (before the
closing cinematic, which waited for a click); the `moved` action.

Added within protocol 2 after the real-player play test (2026-12-24): the book's `replies` (the context's `dialog`
layer, `answer`'s answer and `needsAnswer`'s values: each reply's `index`, its `text` in the game's current language
and whether it is `available`); `playtest`'s `quickStart`; the fight controls that start something closing the game's
own options menu first; Mod Studio's test fights and test profiles moving no achievement (below); a unit's
`control` `neutral`. Within protocol 3 (2026-12-27): `playtest` and `fight` close the game's options menu first too (open
on the map it holds the game still, `Time.timeScale` 0, and the test fight's opening never ended), refused `busy` while
it can't close (a dialog of its open over it).

## Requests

Every request may also be refused with `badRequest` (a line that isn't a JSON object; answered with type `broken`,
`whyValues.line`), `unknownRequest` (`whyValues.request`) or `failed` (the game threw doing it; `whyValues.reason`;
the exception is in the player log).

### Where the game is, and live changes

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `hello` | `program`, `version`, `protocol` (the program's), `instance` (the same for one program's every connection: Mod Studio makes one for each link it runs; the game knows the same program coming back by it), `pid` (its process, for the log) | `game` (`moddable` or `steam`), `protocol` (3), `version` (the game's), `contentApi`, `modsFolder`, `port`, `state`, `context` | `taken` (`program`, `version`: a newcomer while another program has the game, see Connection) |
| `where` | | `state`, `context` | |
| `reload` | `mod` (a mod folder; none: every mod), `files` (paths in it; none: all of it) | `place` (`title`, `fight`, `run`), `fightAgain`, `notLoaded` (mod ids), `refreshed`, `nextTime`, `problems` (as `apply`) | `busy` |
| `apply` | `mod` (the mod's folder name), `files` ({path: whole text}, laid over the mod's files in memory only), `touched` (paths rewritten on disk: read again), `removed` (paths treated as gone) | as `reload`: `refreshed` {`fight`: unit ids, `roster`: hero ids, `party`: unit ids, `screens`: names}, `nextTime` [{`what`, `why`: a nextTime code}], `problems` (as the event) | `busy`, `needsMod`, `unknownMod` (`mod`, `modsFolder`), `outsideMod` (`mod`, `path`) |

### Test fights (`StudioLinkPlaytest`, `StudioLinkRequests`)

A test fight is an encounter session (`EncounterSession`) of any encounter with any party, from wherever the game is
(the map only while it waits for the player); saving is off until it is left; the fight controls are reset at each.
A test fight started from outside a fight or again in place (`restart`, `fightcontrol` `restartFight`, a play test asked in
a fight, a live reload's fight started again: `LevelManager.RestartEncounter`), `leave` and the switches the link makes
(`profile`, `goto`, `tavern`, `run`, a snapshot's restore) change scenes behind the game's loading screen, as a fight from
the map does
(`TransitionSceneComponent.FadeToNextScene`): the loading screen fades in over the scene left, its tips and loading text
showing, at the game's own pace whatever the time scale, and only then does the transition scene load (the game reads as
busy meanwhile; the map's heroes let go of their views and the duel state is reset once it covers the map). Until
2026-12-30 they went straight to the transition scene, whose camera clears to red: a red screen showed for 2 s before a
test fight, 1.8 s as one started again, 0.6 s before the title and 3.5 s before a test profile's atlas (`TransitionFadePlayTests`,
`StudioLinkClicksPlayTests.APlayTestAndLeavingItGoBehindTheLoadingScreen`).
One asked in a fight starts the fight again in place (`LiveReload.RestartFight`), whatever the fight is doing, also while
its scene is still making its units (Play pressed twice quickly): the old fight's unit views are switched off first, so
none starts into the HUD and board the restart resets (`StudioLinkPlayAgainPlayTests`, 2026-12-29).
No achievement or leaderboard score moves during a test fight, the profile's or the platform's (`PlatformServices.Progress`:
nowhere), on any profile; on a test profile only the profile's own achievements move (its saves are its own, so
`unlock achievement` and a run played there test them), the platform (Steam's achievements and leaderboards) never
told. A test fight stays on its battlefield once its end is decided and its victory or defeat sign pressed (no HUD:
the fight is over); `leave` takes it back to the title from there, as from any moment of it.
`quickStart` (true): the fight's opening cinematic is skipped as the player's skip does and the game runs at 8x
(`StudioLinkQuickStart.QuickSpeed`, 4x until 2026-12-24) from the fight scene's start, so what comes before the cinematic,
the rest of it once its skip ends (the battle banner) and the fight's first steps are quick too (the skip's own faster
time is left alone), through the turns before the party's first (the fight plays the same at 8x as at 1x:
`StudioLinkQuickStartPlayTests`), back to the speed it had once a unit
the player plays starts its turn (or the fight ends, is left or started again, or `fightcontrol` sets the time:
`pause`, `step` or `speed` end it, so a step stops at the next turn); not kept by `restartFight`.

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `playtest` | `encounter` (an id, or several rooms' ids), `party` [a def, or {`def`, `level` (1 to the unit's levels, default 1), `picks` {"1": [ability], "2": [...], "3": [...]}}], `seed` (a whole number; none: a new one), `quickStart` (true: above) | `encounter` (as asked), `party` [{`def` (as asked), `level`, `rank` (the def it plays as), `abilities` (its ability slots, keys 2 on), `unit` (protocol 1: `def`)}], `seed`, `quickStart` (whether it starts quick) | `busy`, `mapBusy`, `needsEncounter`, `needsParty`, `unknownUnit` (`def`), `badLevel` (`def`, `level`, `levels`), `badPicks` (`def`, `level`), `onePickALevel` (`def`, `level`), `noSlotAtLevel` (`def`, `level`, `slots`), `unknownAbility` (`ability`, `def`), `passiveAbility` (`ability`, `def`), `defaultAttack` (`ability`, `def`), `abilityTwice` (`ability`, `def`), `twoLoadouts` (`def`), `badSeed` (`seed`), `unknownEncounter` (`encounter`), `tooManyInParty` (`encounter`, `seats`, `party`), `cantStart` (`reason`), `waitsForClick` (`layer`: the map's `dialog`, `comic` or `rewards`) |
| `fight` | protocol 1's `playtest`: `encounter`, `party` [defs], `seed` | `encounter`, `party` [ranks], `seed` | as `playtest` |
| `swap` | `in` (a def), and the party member out: `unit` (its runtime id), else `out` (its def), else the first | `out` (def), `in` (def), `was` (the runtime id replaced; the new unit comes in the `replaced` action) | `notInFight`, `notTestFight`, `needsIn`, `notInParty` (`unit` or `def`), `cantSwap` (`def`, `reason`), `unknownUnit` (`def`) |
| `restart` | | `seed` (a test fight's) | `notInFight` |
| `leave` | | (back to the title, the save read again, saving back) | `notTestFight`, `busy` |

### Fight controls (`StudioLinkControls`, through `FightControl`)

What they switch on (the AI's takeover, unlimited actions, pause, speed) is reset when the fight is left and at each
new fight (a speed the link set goes back to the game's developer menu's, 1 unless the player set one there; a speed
only the menu set stays across fights). The game's developer menu (`modding/hooks.md`) calls the same handlers for
its fight and run commands (`GameEdits`, `StudioLinkControls.SetUnlimited`, `SetAIPlaysPlayer`, `BeatEnemies`). `level` (protocol 3) gives a unit another level of its chain in place, as the live refresh changes a unit
(`LiveUnits`: the health and armour it lost still lost, its cooldowns, statuses, place and turn kept; its art swapped);
the chain is the units its first level names as next (`nextLevelArchetype`; `PartyLevels.FirstOf` walks back to the
first), so an enemy without ranks has one level; a hero keeps its picks, and a test fight's hero keeps the level for
later live changes (its hero definition's archetype), a run's hero for this fight only (the run's level unchanged). All are refused with `busy` while scenes change and `notInFight` without a fight; those that act on the
fight proper with `fightNotGoingOn` (`result`) before it begins or once it is over. With the game's own options menu
open over the fight (it holds the game still: `timeScale` 0), `win`, `lose`, `beatEnemies`, `nextRoom`, `step` and
`aiPlaysPlayer` on close it first, as its Resume does, so what they start plays on (they wait while the menu is still
opening or closing, then are refused with `busy` if it still is). `aiPlaysPlayer` switched on as a player's turn opens
gives that turn to the AI too (2026-12-24: it waited for the player's input for good), and a fight won or left while
the player has a skill selected leaves no error behind (play test RC N3: the fight's input controller made a stray
empty stage in its last frames).

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `fightcontrol` | `do`: `restartFight`, `restartRoom` (test fights), `win`, `lose`, `beatEnemies`, `nextRoom`, `healAll`, `refill` (`side`: `player` default, `enemy`, `neutral`, `all`), `unlimited`, `aiPlaysPlayer`, `pause` (`on`: true or false), `step` (runs to the next unit's turn, then pauses), `speed` (`value` 0.25 to 4) | `unlimited`, `aiPlaysPlayer`, `paused`, `stepping`, `speed` (the switches now); `count` (beatEnemies, healAll, refill: units); `seed` (restartFight, restartRoom in a test fight) | `noFightScene`, `notTestFight`, `noNextRoom` (`room`, `rooms`), `unknownSide` (`side`), `needsOn` (`do`), `needsValue` (`do`), `badValue` (`do`, `value`, `min`, `max`), `unknownDo` (`do`) |
| `unit` | `unit` (runtime id), `do`: `kill`, `revive`, `setHealth`, `setArmor` (`value`), `addStatus` (`status`, `turns`: -1 until removed), `removeStatus` (`status`), `control` (`control`: `player`, `ai`, `passive`), `giveAbility` (`ability`) | `unit` | `needsUnit` (`do`), `unknownUnit` (`unit`), `unitDead` (`unit`), `notDead` (`unit`), `needsValue` (`do`), `unknownStatus` (`status`), `hasNoStatus` (`unit`, `status`), `unknownControl` (`control`), `unknownAbility` (`ability`), `hasAbility` (`unit`, `ability`), `unknownDo` (`do`) |
| `spawn` | `def`, `side` (`player`, `enemy` default, `neutral`), `hex` ([q, r]: the free hex nearest it; none: next to a unit of its side, the one whose turn it is when it's that side's, else the side's first in the turn order; a side with none standing: next to the unit whose turn it is), `control` (default `player` on the player's side, else `ai`) | `unit` (the new runtime id), `hex` | `notTestFight` (spawns use up unit ids), `unknownUnit` (`def`), `unknownSide` (`side`), `unknownControl` (`control`), `badHex` (`hex`), `unknownHex` (`hex`), `needsHex`, `noFreeHex` |
| `level` | `unit` (runtime id), `level` (1 to the unit's levels) | `unit`, `level`, `levels`, `def` (the unit it is now, that level's rank of its chain), `was` (the one before), `waits` (true: it changes once what the unit is doing settles) | `needsUnit` (`do`), `unknownUnit` (`unit`), `unitDead` (`unit`), `badLevel` (`unit`, `level`, `levels`) |

### Showing things in the game (`StudioLinkShow`, as the player's own clicks)

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `show` | `what`: `rosterHero` (`hero`; the roster opened from the atlas first), `adventureBrief` (`adventure`; its atlas page and polaroid shown), `heroDetails` (`hero`: a party hero's roster id, unit id or archetype; on the map), `node` (`node`; the map's camera on it), `unitDetails` (`unit`), `options` (protocol 3: the options window where the game is, as its options button opens it: the title's settings, the pause menu on the atlas, the map or in a fight; `tab` `mods` its Mods tab, at `mod`'s settings when given), `panel` (protocol 4: a panel of the hooks, `panel` its id, dropped down as its key opens it, the panel showing replaced; `search` fills its search box, as typing it does) | `what` and its field (`hero` the roster id or unique id found; options: `tab`, `where`: `title`, `atlas`, `map`, `fight`; panel: `panel`, `search`, `rows`: the words of the rows it draws, at most 40) | `notOnAtlas` (`place`), `notOnMap` (`place`), `notInFight` (`place`), `fightNotGoingOn` (`place`, `result`), `unknownWhat` (`what`), `unknownHero` (`hero`), `unknownAdventure` (`adventure`), `locked` (`adventure`), `runInProgress` (`adventure`, `run`), `notInParty` (`hero`), `unknownNode` (`node`), `unknownUnit` (`unit`), `cantReach` (`hero`, or none), `waitsForClick` (`layer`: the atlas's `unlock` reveal or a `modal` message), `busy`, `mapBusy`; options: `unknownTab` (`tab`), `noOptions` (`place`); panel: `unknownPanel` (`panel`) |
| `aim` | `ability` (none: the one chosen now), `unit` or `hex` (a unit, for an ability aimed at hexes such as an area heal: the hex it stands on, the caster's own too), `cast` (true: confirm it as a second click) | `ability`, `caster` (runtime id), `unit` and/or `hex` aimed at, `chance`, `wouldHit` [runtime ids], `cast` | `notInFight`, `fightNotGoingOn`, `notPlayersTurn` (`turn`: whose turn, 0 for no one's), `unknownAbility` (`ability`, `unit`), `cantUse` (`ability`, `unit`, `cooldown`), `unknownUnit` (`unit`), `badHex` (`hex`), `unknownHex` (`hex`), `needsTarget`, `ownHex` (`ability`, `unit`, `hex`), `cantReach` (`ability`, `unit` or `hex`); refused after the ability was chosen, it is left armed afresh (as chosen again in the skill bar), nothing half aimed |
| `answer` | `choice` (a reply's index, -1 the continue: a book's continue, else its only reply; on the atlas -1 closes the unlock reveal) | `choice`, `answers` (replies shown), `replies` (as the dialog layer's, before the choice; given with a refusal too), `dialog`, `ended`, `node` (the dialog's node now); the reveal: `closed` (`unlock`), `ended` | `needsChoice`, `noDialog`, `unknownAnswer` (`choice`, `answers`, `continue`), `notEnabled` (`choice`), `busy` |

### Test profiles and run setup (`StudioLinkRun`, `StudioProfiles`)

Never the player's own saves. A change to the test profiles (`profile` `use`, `delete`, `copy`; `snapshot` `take`,
`restore`) is whole or nothing: the folders and files it writes or takes things out of are checked first, and when the
computer won't let the game change one (a read-only `StudioProfiles/` or profile folder) it is refused with `cantWrite`
before anything changes (a switch before the scene is left); a delete moves the folder aside under a hidden name before
taking it away, a copy is made under a hidden name and moved to its own once whole (`StudioProfiles`, `docs/linux.md`).
`tavern` (protocol 3, Mod Studio's Meet it in a tavern) starts a new seeded run as `goto adventure` does whose start node
plays the recruit quest as the run begins (`AdventureStart.FirstQuest`, put once on the new map's start node), the hero
drawn first among its recruits (`RecruitOffers.Favoured`; a hero whose roster entry has no recruit offer, as the game's
own heroes, gets one for the test: `RecruitOffers.Trial`, no cost, met everywhere), until the next switch, goto or tavern
(forgotten then, and on the game's own profile).
Everything but `profile` is refused with `notTestProfile` on the game's own profile;
`goto`, `tavern`, `run`, `unlock` and `snapshot` also with `inTestFight` during a test fight. `run` and `unlock` are refused
with `busy` while scenes change, `inFight` in a fight and `mapBusy` on a map that doesn't wait for the player.

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `profile` | `do`: `list`; `use` (`kind`: `throwaway`, wiped each use, or `saved` with `name`, made if new; opens its atlas); `game` (back to the player's own profile, read from disk; opens the title); `delete` (`name`); `copy` (`from`: a test profile, or `game` with `slot` 1 to 3 or 0 for the last played, only read; `name`) | `active` {`kind`, `name`}; `profiles` [{`name`, `kind`, `lastUsed`}] (list); `fresh` (use); `changed` (game) | `busy`, `inTestFight`, `unknownKind` (`kind`), `badName` (`name`), `unknownProfile` (`name`), `profileInUse` (`name`), `profileExists` (`name`), `cantWrite` (`folder`, `folders`: use, delete, copy), `unknownDo` (`do`) |
| `goto` | `where`: `title`, `atlas` (its tutorial done), `adventure` (`adventure`, `seed`, `difficulty`, `party` [hero ids]: a new seeded run), `node` (`node`: the party put there, its quest played from its arrival) | `adventure`, `seed`, `difficulty`, `party` (adventure); `node` (node) | `busy`, `unknownAdventure` (`adventure`), `unknownDifficulty` (`difficulty`), `unknownHero` (`hero`), `notOnMap`, `mapBusy`, `unknownNode` (`node`), `unknownWhere` (`where`) |
| `tavern` | `hero` (the hero to meet: its roster id, or a unit id of it), `seed`, `party` [hero ids] (none: the roster's party without the hero, else the roster's first other hero), `quest` (default `TavernNew`, the forest's tavern), `adventure` (default `forest`) | `hero` (its roster id), `quest`, `adventure`, `seed`, `party`, `offer` (`own`: its roster entry's recruit offer; `trial`: one made for this test, at no cost) | `busy`, `inTestFight`, `needsHero`, `unknownHero` (`hero`), `unknownQuest` (`quest`), `unknownAdventure` (`adventure`), `heroInParty` (`hero`), `badParty` (`count`, `most`) |
| `run` | `do`: `setGold`, `setGems`, `setFood`, `setFame` (`value` 0 or more), `addItem`, `removeItem` (`item`, `value` how many, default 1), `setLevel` (`hero`, `level`, `picks` from level 2 as an array, or by level from 1 as an object), `addXp` (`value`; `hero`: a roster hero's, else the run's), `setParty` (`party` [hero ids], 1 to 3), `recruit` (`hero`, `level`, `picks`) | `run` (as the context's), `saved` (false while a map window holds the flow: the game's own next save takes it) | `noRun`, `badValue` (`value`), `unknownItem` (`item`), `inventoryFull` (`item`), `notInParty` (`hero`), `badLevel` (`level`), `unknownPick` (`level`), `unknownHero` (`hero`), `badParty` (`count`, `most`), `partyFull` (`hero`), `mapBusy`, `unknownDo` (`do`) |
| `unlock` | `what`: `hero`, `adventure` (its gates won too), `achievement`, and the thing under its kind's name (`"hero": "..."`); `on` (default true; false undoes it) | `what` and its field, `unlocked`, `saved` | `unknownHero` (`hero`), `unknownAdventure` (`adventure`), `unknownAchievement` (`achievement`), `unknownWhat` (`what`) |
| `snapshot` | `do`: `take`, `restore` (`name`; restore opens the map with a run in progress, else the atlas), `list` | `name`, `saved` (take); `name`, `hasRun` (restore); `snapshots` [{`name`, `taken`}] (list) | `badName` (`name`), `nothingSaved`, `unknownSnapshot` (`name`), `cantWrite` (`folder`, `folders`: take, restore), `busy`, `unknownDo` (`do`) |
| `cinematic` | `do`: `skip` (gives the click the game waits for: "Waiting for a click" below), `play` (`quest`: its cinematics on the node the party is on) | `skipped` (`unlock`, `comic`, `rewards`, `dialog` with its `dialog` and `through`, or `fight`); `quest` (play) | `nothingToSkip`, `needsAnswer` (`dialog`, `answers`, `replies`), `notOnMap`, `mapBusy`, `unknownQuest` (`quest`), `unknownDo` (`do`) |
| `screenshot` | `width`, `height` (64 to 4096; default 1600x900) | `file` (absolute path of the PNG, in `StudioScreenshots/`, the last 20 kept), `width`, `height` | `badSize` (`width`, `height`) |

### Extension hooks (`StudioLinkHooks`, `docs/modding/hooks.md`)

What mods registered on the hooks, as the game draws them, and the mods' settings, changed as the options window's
Mods tab changes them (saved in `mod-options/<mod>.json`). Each entry is named by its kind, never `id`.

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `hooks` | | `hooks` {`buttons` {by place: `mainMenu`, `pause`, `atlasBar`, `mapBar`: [{`button`, `mod`, `text`, `order`, `shown`, `where` (pause: its windows as `PauseWhere` words them)}]}, `widgets` {by HUD: `title`, `atlas`, `map`, `fight`, `overlay`: [{`widget`, `mod`, `shown`, `text`}]}, `heroPanels` [{`panel`, `mod`, `text`}], `tooltipLines` [line ids], `options` [{`option` (mod.key), `mod`, `key`, `kind` (`toggle`, `slider`, `choice`, `key`), `text`, `value`, `default`, `min`, `max`, `step` (slider), `choices` (choice)}]} | |
| `setOption` | `option` (a setting's id, mod.key), `value` (true/false, a number, a choice's word or keys) | `option` (as asked), `value` (the value now), `setting` (as `hooks` lists it) | `unknownOption` (`option`), `needsValue` (`do`, `option`), `badValue` (`option`, `value`, `kind`) |
| `pressButton` | `button` (a menu button's id, as `hooks` lists it) | `button` (as asked; its action run as if pressed, a mod's exception logged) | `unknownButton` (`button`) |

### Panels, commands and keys (`StudioLinkCommands`, protocol 4, `docs/modding/hooks.md`)

The game's commands as its developer menu (`game.dev`) and every mod's panels have them, so Mod Studio lists and runs
them as a player does: a command run here is the same run as a row's (its where, its values filled and checked, its
refusals); a command marked `Cheat` that runs marks the session cheated (`DevCommands.Cheated`, the menu's footer line,
Steam's achievements and scores held while `PlatformServices.CheatsKeepSteamOff`), and one marked `Cheat` or
`ChangesSave` run during a run is recorded among its choices, exactly as from the menu. Each entry is named by its kind
(`panel`, `section`, `row`, `command`, `key`), never `id`. Words (`text`, `description`, `title`) are the game's in its
language now; `where` is a list of `title`, `atlas`, `map`, `tavern`, `fight` or `["any"]`, and `here` says whether it
applies where the game is now.

| type | fields | answer (ok) | refused |
|---|---|---|---|
| `commands` | | `place` (where the game is: `title`, `atlas`, `map`, `tavern`, `fight` or `none`), `context` (the panels' context line), `cheated`, `cheats` [command ids, oldest first]; `panels` [{`panel`, `mod`, `title`, `showing`, `favourites` [row keys], `sections` [{`section`, `mod`, `title`, `rows` [{`row` (its key, as favourites and recent name it), `command`, `control` (`button`, `switch`, `number`, `slider`, `picker`, `pickerNumber`, `twoPickers`), `text`, `description`, `changesSave`, `where`, `here`, `args` {its own values}, `parameter`, `numberParameter`, `secondParameter` (the parameters its controls set), `choices`, `secondChoices` ([{`value`, `text`}], its own), `source`, `secondSource` (its own), `button`, `problem` (why it can't run, when it can't)}]}]}]; `commands` [{`command`, `mod`, `text`, `description`, `where`, `here`, `changesSave`, `cheat`, `order`, `value` (its value now, for a switch, slider or number box, when it has one), `parameters` [{`name`, `kind` (`number`, `text`, `toggle`, `choice`), `text`, `default`, `min`, `max`, `step` (numbers), `choices` [{`value`, `text`}] or `source`}]}]; `keys` [{`key` (its id, mod.key, as its Mods-tab setting's), `mod`, `text`, `keys` (as the player has them now), `default`, `panel` or `command` (with `args`), `where`, `here`}]; `sources` {each source a parameter or row names: [{`value`, `text`}], read now (a fight's units in a fight, the map's nodes on the map, empty where it can't be read)} | |
| `runCommand` | `command` (its id), `args` {values by parameter name: true or false, numbers, words; missing ones take their defaults} | `command`, `result` (its result's words, as the panel's toast says them), `cheat` (whether it counts as one), `cheated`, `cheats` | `needsCommand`, `unknownCommand` (`command`), `notHere` (`command`, `where`, `place`: it applies elsewhere), `commandRefused` (`command`, `result`: the command refused, a value didn't fit its parameter, or it threw; the game's words, also `whyText`) |
| `pressKey` | `key` (its id, mod.key, as `commands` lists it) | `key`; a panel's: `panel` (opened, the one showing replaced); a command's: `command`, `result` (shown as the panel's toast too), `cheated`, `cheats` | `unknownKey` (`key`), `notHere` (`key`, `where`, `place`), `unknownPanel` (`panel`), `commandRefused` (`command`, `result`) |

## Events

| type | fields | when |
|---|---|---|
| `context` | below | on connecting, then whenever it changed (read 4 times a second) |
| `action` | below | in a fight going on (not its setup or opening cinematic), as each happens |
| `state` | `place`, `scene`; map: `adventure`, `node`, `waiting`; fight: `encounter`, `room`, `rooms`, `fighting`, `round`, `result`, `testFight`; `party` (defs) | protocol 1's snapshot, kept until Mod Studio reads only `context`: on connecting, then whenever it changed |
| `fightStarted` | `encounter`, `party` (defs), `testFight`, `seed` (when known) | a fight's first room starts |
| `fightEnded` | `encounter`, `result` (`victory`, `defeat`, `leftToMap`, `stopped`), `testFight` | a fight's end is decided (its last room's fight over, before its closing cinematic: the victory or defeat sign), or its scene is left without a result |
| `reloaded` | `place`, `fightAgain`, `mods`, `notLoaded` | any reload finished (the program's, the kit's or F5) |
| `refreshed` | `cause` (`apply`, `reload`, `F5`, `kit`), `refreshed`, `nextTime`, `problems` | after every in-place refresh, whoever caused it |
| `problems` | `problems` [{`mod` (null: the game's), `source`, `text`, `warning`}] | developer mode's list changed (read once a second) |

`place` is `busy` (starting up or changing scenes), `title`, `atlas`, `map`, `fight`, `afterFight` (the victory or
defeat screen) or `other`.

### The context

Each part is left out when it doesn't apply (a part that fails to read is left out, its problem logged once).

- `place`, `scene`.
- `layers`, bottom to top: each {`kind`, `class`, `id` (its UIManager id, when it has one)} with, by kind: `window`
  (the atlas's unlock reveal, class `UIUnlockReward`, from the moment the atlas opens on unlocks not seen yet:
  `unlocks` true, `adventures` and `heroes` once it shows; the map's rewards panel, class `UIRewardsPanel`, waiting
  for its button); `options` (`context`: where it was opened, `panel`:
  `language`, `video` or `controller`); `modal` (`buttons` for the game's simple modal); `dialog` (`dialog`, `node`,
  `answers`, and while its buttons show `continue`: whether a continue shows, and `replies` [{`index` (the reply's,
  as `answer` takes it), `text` (its words as its button shows them, in the game's current language, without text
  styling), `available` (false when the game greys it out: a reply needing an item, loot or a check it can't pass), and for an unavailable reply `needs` when the game knows what it needs (2026-12-24, play test RC: {`kind`: `item` with `item` (its id) and `name` (in the game's language), `gold` with `amount` and `have` (the run's gold), or `hero` (no hero in the party can roll its dice)}; left out when it is greyed by its own condition)}]);
  `comic` (`name`); `cinematic` (`name`, `skippable`, `continue`:
  its continue arrow shows); `loading` (`next`: the scene); `modsMenu`; `bugReport` (the Report a bug dialog open, or a report being made or sent, 2026-12-25); `developer` (`id`: `problems`,
  `console`, `cheats`). A layer that waits for the player's click says `waitsForClick: true` ("Waiting for a click").
- `top`: the map's or the fight's navigation state, lower case (left out when it doesn't follow the screens).
- `select`, by place: title {`slot`, `modsMenu`}; atlas {`roster`, `rosterHero`, `slotFor` (`legend`, `left`,
  `right`), `choosingSlot`, `party` [hero ids], `brief` {`adventure`, `difficulty`}, `arena`, `achievements`}; map
  {`node`, `waiting`, `ways` [node ids], `clicked`, `heroDetails` (hero id), `skillPicker`, `usingItem` {`item`}};
  fight {`turn` {`unit`, `def`}, `input`, `aiming` {`ability`, `unit`, `hex`, `wouldHit` [units], `chance`},
  `details` (unit)}.
- `fight`: `encounter` (a test fight's as asked), `room`, `rooms`, `round` (from 1 in each room), `fighting`,
  `order` [units, from whose turn it is], `testFight`, `seed`, `playtest` (a test fight's request as `playtest`
  answered it), `result` (`none`, `victory`, `defeat`, `leftToMap`: as soon as the end is decided, while the closing
  cinematic still plays), `units` [{`unit`, `def`, `level` and `levels` (protocol 3: its level in its chain and how many
  the chain has; left out for a unit the content hasn't), `name`, `side`
  (`player`, `enemy`, `neutral`), `control` (`player`, `ai`, `passive`, or `neutral`: a neutral side's unit neither the
  AI nor the player plays, as villagers, until `unit` `control` hands it to someone), `health`, `healthMax`, `armor`,
  `armorMax`, `ap`, `apMax`, `cooldowns` {ability: turns, only those cooling down}, `skills` [{`ability`, `active`
  (used from the skill bar: the default attack and abilities; false for traits and other passives), `default` (true on
  the default attack only, else left out), `cooldown` (turns left, 0 when ready)}: every skill the unit has now, in its
  kit's order; since 2026-12-25, so a Mod Studio reading an older game finds no `skills`], `statuses` [{`status`,
  `turns`}], `hex`, `dead`}], and the
  fight controls (`StudioLinkControls`): `aiPlaysPlayer`, `unlimited`, `paused`, `stepping`, `speed`; `timeScale`
  (the game's now: 0 in its own pause menu too).
- `run`: `adventure`, `inProgress`, `seed`, `choices` (how far its choice log got), `node`, `ways` (map), `gold`,
  `gems`, `food`, `fame`, `stars`, `xp`, `difficulty`, `party` [{`hero`, `def`, `level`, `abilities`}], `items`
  [{`item`, `count`}]. The `run` request answers the same object.
- `profile`: `kind` (`game`, `throwaway`, `saved`), `name` (empty for the game's own), `slot` (the game's own),
  `switching` (true while a switch waits for the scene left to go), `roster` [{`hero`, `unlocked`, `level`}].
- `overlaid`: the mods with unsaved files laid over them (`apply`), when any.

### Actions

Each {`type`: `action`, `kind`, `round`} and by kind ("unit" acts, "target" is acted on, both runtime ids):
`roundStarted`; `turnStarted`, `turnEnded` (`unit`, `def`); `abilityUsed` (`unit`, `ability`, `target`, `targets`,
`hex`); `damage` (`unit`, `target`, `ability`, `amount`, `healthLost`, `armorBroken`, `health`, `damageType`:
`physical`, `magic`, `true`, `armor`); `heal` (`unit`, `target`, `amount`); `statusOn` (`unit`, `target`,
`status`, `turns`); `statusOff` (`target`, `status`); `moved` (`unit`, `def`, `from`, `to`: hexes [q, r] of the room;
every unit's move, once it is over: a walk, a push, a jump or a teleport, a move by the fight controls; a fight's or
room's setup is no move); `died` (`unit`, `def`); `revived`, `replaced` (`unit`, `def`, `was`); `added` (`unit`,
`def`, `side`); `removed` (`unit`).

### Waiting for a click

What the game shows and waits for the player's click on before it goes on (`StudioLinkClicks.cs`); each is a layer
with `waitsForClick: true`, and `cinematic skip` gives the click as the player would:

- the atlas's **unlock reveal** (a fresh profile's first atlas, or after an unlock: once per profile, as for a
  player): closed at once, every unlock it shows seen (the atlas saves them); `answer -1` closes it too. It is a
  layer as soon as the atlas opens on unlocks (`waitsForClick` false until it shows); `show` waits until it shows,
  then is refused with `waitsForClick` (`layer`: `unlock`) until it is closed.
- a **comic**: completed (`skipped: comic`).
- the map's **rewards panel** (its battle results, "Battle Results!", after a fight; a quest's rewards; 2026-12-25): the
  window layer of class `UIRewardsPanel` (`map_reward_screen`) says `waitsForClick: true` while it shows; its button
  pressed, the rewards taken as the player's click takes them (`skipped: rewards`), the map's step after it going on.
- a **book** (a map quest's dialog, such as an adventure's "Begin the adventure!"): its continue, or its only reply,
  pressed (`skipped: dialog`; `answer -1` the same); a book asking to choose among several replies is refused with
  `needsAnswer` (pick one with `answer`). `cinematic skip` then clicks the book through (answering `through: true`;
  2026-12-24, play test RC C19: a two-page book needed a second click): each next page's continue, or its only reply,
  once it can be pressed, until the book closes or asks to choose (left for `answer`, or a skip's `needsAnswer`), at
  most 10 s a page; meanwhile every request after it waits (but `hello`, `where` and `screenshot`), so a `show` sent
  right after it is carried out once the book is through. Once it closes the map goes on and waits for the player (`waiting` true).
  `playtest` on a map waiting for a click is refused with `waitsForClick` (`layer`: `dialog`, `comic` or `rewards`).
- a **fight cinematic**: its continue arrow pressed when it shows (the victory or defeat sign after `fightcontrol
  win`/`lose`, a room's end), else skipped as the player's skip does, its continue pressed for it whenever it shows
  until the cinematic ends: a run's fight then leaves for its victory or defeat screen, a test fight stays with its
  result. `fightEnded` and the context's `result` say the result as soon as it is decided, before this click. A
  cinematic already skipped isn't skipped again, also once its skip ended and it plays on (an opening cinematic's
  battle banner): a second skip there was waited for forever, the game fast-forwarded (2026-12-24).

## Reason codes

Every `why` a request gives (`StudioLinkGameTests.EveryReasonCodeIsListedInTheDocs` checks this table against the
code). The values are `whyValues`' fields. Mod Studio's link has codes of its own, never from the game:
`notRunning` (no game connected), `lost` (the game went before answering) and, since protocol 3, `oldGame` (the game's
`hello` said an older protocol than a request needs: Mod Studio didn't send it).

| code | meaning | values | given by |
|---|---|---|---|
| `abilityTwice` | the same ability in two of a member's slots | `ability`, `def` | playtest |
| `badHex` | a hex that isn't [q, r], two whole numbers | `hex` | spawn, aim |
| `badLevel` | a level the unit (hero) hasn't | `def`, `level`, `levels`; run: `level`; level: `unit`, `level`, `levels` | playtest, run, level |
| `badName` | a profile or snapshot name that can't be one (letters, digits, spaces, `-`, `_`, at most 40) | `name` | profile, snapshot |
| `badParty` | a party of not 1 to 3 heroes | `count`, `most` | run, tavern |
| `badPicks` | picks that aren't by level | `def`, `level` | playtest |
| `badRequest` | a line that isn't a JSON object | `line` | any |
| `badSeed` | a seed that isn't a whole number | `seed` | playtest |
| `badSize` | a screenshot not 64 to 4096 pixels a side | `width`, `height` | screenshot |
| `badValue` | a value out of its range (setOption: not one for the setting's kind) | `value` (fightcontrol: `do`, `min`, `max`; setOption: `option`, `kind`) | fightcontrol, run, setOption |
| `busy` | the game is changing scenes (or the atlas's pages, a dialog, the turn order or the game's options menu is moving): try again | | most |
| `cantReach` | what was asked can't be reached or didn't open | `hero`; aim: `ability`, `unit` or `hex` | show, aim |
| `cantStart` | the encounter session wouldn't start | `reason` | playtest |
| `cantSwap` | the unit can't join the party | `def`, `reason` | swap |
| `cantUse` | the unit can't use the ability now (cooldown, action points, its condition) | `ability`, `unit`, `cooldown` | aim |
| `cantWrite` | the computer doesn't let the game change a folder or file of the test profiles (read-only), so nothing was changed | `folder` (the first, full path; a folder ends in `/`), `folders` (every one) | profile, snapshot |
| `commandRefused` | the command didn't run: it refused, a value didn't fit its parameter, or it threw (its words are the game's) | `command`, `result` (the words) | runCommand, pressKey |
| `defaultAttack` | a pick is the unit's default attack (key 1) | `ability`, `def` | playtest |
| `failed` | the game threw doing it | `reason` | any |
| `fightNotGoingOn` | the fight hasn't begun yet or is over | `result` (show, aim: `place` too) | fightcontrol, unit, spawn, level, show, aim |
| `hasAbility` | the unit has the ability already | `unit`, `ability` | unit |
| `hasNoStatus` | the unit hasn't the status | `unit`, `status` | unit |
| `heroInParty` | the party asked for holds the hero to meet, so no tavern offers it | `hero` | tavern |
| `inFight` | the run can't change during a fight | | run, unlock |
| `inTestFight` | leave the test fight first | | profile, goto, tavern, run, unlock, snapshot |
| `inventoryFull` | the inventory is full | `item` | run |
| `locked` | the adventure is locked on this profile | `adventure` | show |
| `mapBusy` | the map is moving or playing a cinematic: try again when it waits for the player | | playtest, show, goto, run, unlock, cinematic |
| `needsAnswer` | the book asks to choose among several replies (skip presses only a continue or a single reply) | `dialog`, `answers`, `replies` | cinematic |
| `needsChoice` | answer without a choice | | answer |
| `needsCommand` | a runCommand without the command's id | | runCommand |
| `needsEncounter` | a play test without an encounter | | playtest |
| `needsHero` | a tavern without the hero to meet | | tavern |
| `needsHex` | no unit's turn to spawn next to: name a hex | | spawn |
| `needsIn` | a swap without the unit to put in | | swap |
| `needsMod` | an apply without the mod's folder name | `mod` | apply |
| `needsOn` | a switch without `on` | `do` | fightcontrol |
| `needsParty` | a play test without a party | | playtest |
| `needsTarget` | an aim without a unit or a hex | | aim |
| `needsUnit` | a unit or level request without the unit's runtime id | `do` | unit, level |
| `needsValue` | a request without its `value` | `do` (setOption: `option` too) | fightcontrol, unit, setOption |
| `noDialog` | no dialog is open with answers | | answer |
| `noFightScene` | the fight isn't shown in the fight scene, so it can't start again | | fightcontrol |
| `noFreeHex` | no free hex near there | | spawn |
| `noNextRoom` | the room is the last | `room`, `rooms` | fightcontrol |
| `noOptions` | the game shows no options window where it is (a loading screen, after a fight) | `place` | show |
| `noRun` | the profile has no run in progress | | run |
| `noSlotAtLevel` | a pick above the member's skill slots | `def`, `level`, `slots` | playtest |
| `notDead` | revive of a living unit | `unit` | unit |
| `notEnabled` | the reply can't be picked now | `choice` | answer |
| `notHere` | the command or key applies elsewhere than where the game is | `command` or `key`, `where` (its places), `place` (the game's) | runCommand, pressKey |
| `notInFight` | there's no fight | `place` (show, aim) | fightcontrol, unit, spawn, level, swap, restart, show, aim |
| `notInParty` | the party has no such hero or unit | `hero`; swap: `unit` or `def` | show, run, swap |
| `notOnAtlas` | it opens on the atlas | `place` | show |
| `notOnMap` | it works on the map | `place` (show) | show, goto, cinematic |
| `notPlayersTurn` | aiming waits for the player's turn | `turn` | aim |
| `notTestFight` | it works in a test fight only | | swap, leave, fightcontrol, spawn |
| `notTestProfile` | it works on a test profile only, never the player's own saves | | goto, tavern, run, unlock, snapshot, cinematic, screenshot |
| `nothingSaved` | the test profile has nothing saved to snapshot | | snapshot |
| `nothingToSkip` | nothing waits for a click: no unlock reveal, comic, rewards panel, book or fight cinematic shows | | cinematic |
| `onePickALevel` | more than one pick at a level | `def`, `level` | playtest |
| `outsideMod` | a path outside the mod's folder | `mod`, `path` | apply |
| `ownHex` | an ability aimed at hexes can't be aimed at the hex its caster stands on (it needs a free hex, or one other than its own): aim it at a hex beside the caster | `ability`, `unit` (the caster), `hex` | aim |
| `partyFull` | the party has 3 heroes already | `hero` | run |
| `passiveAbility` | a pick is a passive trait (no slot to use it from) | `ability`, `def` | playtest |
| `profileExists` | a test profile of that name exists | `name` | profile |
| `profileInUse` | the test profile is in use | `name` | profile |
| `runInProgress` | another adventure's run is in progress (the atlas briefs only it) | `adventure`, `run` | show |
| `taken` | another program has the game (it said `hello`; the game takes one at a time, see Connection): the newcomer's first request refused and its connection ended | `program`, `version` (the program that has it) | any newcomer's first request |
| `tooManyInParty` | more members than the battlefield seats | `encounter`, `seats`, `party` | playtest |
| `twoLoadouts` | the same unit twice with other skills | `def` | playtest |
| `unitDead` | the unit is dead | `unit` | unit, level |
| `unknownAbility` | no such ability (aim: the unit hasn't it) | `ability` (`def`, `unit`) | playtest, unit, aim |
| `unknownAchievement` | no such achievement | `achievement` | unlock |
| `unknownAdventure` | no such adventure | `adventure` | show, goto, tavern, unlock |
| `unknownAnswer` | the dialog shows no such reply | `choice`, `answers`, `continue` | answer |
| `unknownButton` | no menu button of that id is registered | `button` | pressButton |
| `unknownCommand` | the game has no command of that id (`commands` lists them) | `command` | runCommand |
| `unknownControl` | who controls a unit is `player`, `ai` or `passive` | `control` | unit, spawn |
| `unknownDifficulty` | no such difficulty | `difficulty` | goto |
| `unknownDo` | no such `do` for that request | `do` | fightcontrol, unit, profile, run, snapshot, cinematic |
| `unknownEncounter` | no such encounter (battlefield) | `encounter` | playtest |
| `unknownHero` | no such hero (roster, or the game's) | `hero` | show, goto, tavern, run, unlock |
| `unknownHex` | the room's board has no such hex | `hex` | spawn, aim |
| `unknownItem` | no such item | `item` | run |
| `unknownKey` | the game has no key of that id (mod.key) | `key` | pressKey |
| `unknownKind` | a test profile is `throwaway` or `saved` | `kind` | profile |
| `unknownMod` | the mods folder has no such mod folder | `mod`, `modsFolder` | apply |
| `unknownNode` | the map has no such node | `node` | show, goto |
| `unknownOption` | no mod setting of that id is registered | `option` | setOption |
| `unknownPanel` | the game has no panel of that id | `panel` | show, pressKey |
| `unknownPick` | the level's choices haven't that ability | `level` | run |
| `unknownProfile` | no such test profile | `name` | profile |
| `unknownQuest` | no such quest | `quest` | cinematic, tavern |
| `unknownRequest` | the game doesn't know the request | `request` | any |
| `unknownSide` | a side is `player`, `enemy`, `neutral` (refill, healAll: or `all`) | `side` | fightcontrol, spawn |
| `unknownSnapshot` | the profile has no such snapshot | `name` | snapshot |
| `unknownStatus` | no such status (modifier) | `status` | unit |
| `unknownTab` | the options window's tab is `mods` (none: its main page) | `tab` | show |
| `unknownUnit` | no such unit: in the fight (`unit`) or the game (`def`) | `unit` or `def` | unit, level, spawn, swap, playtest, show, aim |
| `unknownWhat` | no such `what` | `what` | show, unlock |
| `unknownWhere` | goto goes to `title`, `atlas`, `adventure`, `node` | `where` | goto |
| `waitsForClick` | the game waits for a click on what it shows: close it first (`cinematic skip`, `answer`) | `layer` (`unlock`, `modal`, `dialog`, `comic`, `rewards`) | show, playtest |

`nextTime` entries (in `apply`'s and `reload`'s answers and the `refreshed` event) have their own `why` codes
(`LiveReload.Later`): `fightStarted` (read when a fight starts: encounters, battlefields, scripts), `runStarted`
(read when a run starts: quests, maps, adventures, items), `unitGone` (a fight's unit whose definition is gone
keeps its own), `heroInRun` (a hero taken off the roster stays in the run until it ends), `titleAgain` (the title
opens again with the content read anew).

## Tests and checks

- EditMode: `StudioLinkCommandsTests` (protocol 4: `commands`, `runCommand` with its result, a refusal and the cheated
  mark, `pressKey`, `show panel`), `StudioLinkGameTests` (the connection: one program at a time, `taken`, the same program coming back without a fight, its files kept for it and dropped for another or after the wait; every request refusing the same way, every code listed here),
  `StudioLinkControlsTests` (`ALevelIsChangedInPlaceInTheRunningFight`: the level request), `StudioProfilesTests`
  (`ATavernPlaysOnTheStartNodeWithTheHeroDrawnFirst`: the tavern request), `StudioLinkShowTests`, `StudioLinkContextTests`, `StudioProfilesTests`,
  `LiveReloadTests`, `LiveRefreshTests`, `GameHooksTests.TheLinkListsAndDrivesTheHooks` (hooks, setOption,
  pressButton with the hooks fixture), `StudioLinkEndToEndTests` (one run start, the context before the answer, the
  moved action, a decided end); PlayMode: `StudioLinkContextPlayTests`, `StudioLinkShowPlayTests`,
  `StudioLinkClicksPlayTests` (the unlock reveal, the map's comic and book, win's victory sign and skip; a quick test
  fight, win and the AI's takeover with the game's options menu open, leave after the victory sign),
  `StudioTestProgressTests` (EditMode: no achievement moved by a test fight, only the profile's on a test profile),
  `LiveReloadPlayTests` (`tools/run-tests.sh editmode|playmode "StudioLink|StudioProfiles|LiveRe"`).
- In a headless player: `tools/studio-link-check.py --game DIR` drives every request once over a real socket and
  checks every refusal's shape and the game log for exceptions; `tools/link-controls-check.py` (the fight controls
  in depth) and `tools/studio-profiles-check.py` (the player's own saves untouched) go further on their parts;
  `tools/studio-e2e-check.py --game DIR` replays the steps Mod Studio's end-to-end run found wrong (a fresh profile's
  atlas and its reveal, goto adventure's map and its book, a play test from there, win and its victory sign), with
  graphics on the private display, and fails on any exception or "Screen position out of view frustum" line.
