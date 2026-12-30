# The base game's developer tools: an inventory for our dev menu (E1)

Every command of Ironhide's tabbed debug panel (`DebugPanelController`) and of SRDebugger's options, read from the
source on game main `c2f89910e` (2026-12-28), with what each really does, the game calls behind it, whether it
changes the save, and a verdict for our own dev menu:

- **keep**: worth a command in ours (our plain name in bold);
- **merge**: covered by another command (named);
- **drop**: Ironhide's own testing (Apple TV focus mode, save slot tests, splash videos, polish toggles...), or
  something that can't work in the modded client.

The last part, **The first commands for ours**, turns the keep list into the menu's first commands, grouped as the
mock-up groups them, with the game method each one calls.

**Counts.** A count is one button, toggle or picker view the game shows (a picker view whose buttons are one
command's options, such as ITEMS' + and -, counts once), plus the keys. In all **244 commands: 57 keep, 82 merge,
105 drop.** Many keeps land on the same command of ours (the map's and the fight's "heal" are one "Heal the
party"), so the first commands come to about 60. SRDebugger's hidden cheat container (below) is counted apart:
about 100 members (54 properties, 47 methods), 7 worth keeping.

The **Save** column says what a command changes: **no** (nothing kept), **run** (the run in progress, kept at the
game's next save), **profile** (the player's progress beyond the run), **saves now** (it writes the save itself),
**settings** (the player's settings file, `UserSettings`, not the profile), **Steam** (reaches Steam's achievements
or leaderboards).

## What E3 built (2026-12-28)

The game's own developer menu, `game.dev` on the key under Escape (`hooks.md`, "The developer menu"; `DevMenu`,
`BuiltInCommands.*.cs`), for players too: 70 commands of ours beside E2's four (heal the party, add gold, game speed,
reload mods), 74 in all, every one with its words, where, save tag, cheat flag and pickers (the ids in `hooks.md`'s
"Built-in commands").

- **This screen** (27): fight: act on a unit, win, lose, beat the enemies, restart, skip this turn, extra turn, kill a
  unit, set a unit's health, give a modifier, give an ability, spawn a unit (rows for enemies and allies), control the
  enemies, AI plays my side, unlimited actions, play a fight cinematic, play an animation; map: start a quest here,
  fight the boss, replay this node, reveal the map, open a shop, restock the shop, offer these recruits (map, tavern);
  atlas: choose the arena fight, replay today's arena, arena twists.
- **The party** (8, with heal the party 9): refill, revive, act on a hero, clear injuries and stat changes, give a map
  modifier, change a hero's map stat, put a unit in the party, set a hero's level.
- **The run and the map** (16, with add gold 17): gems, food, fame, promotion orbs, give and take an item, upgrade
  levels, random events every step, skip fights, win fights without playing, pick challenge results, win the run, lose
  the run, switch region, restart the run, end the run (atlas).
- **The profile** (10): unlock every hero, unlock a hero, lock a hero, unlock every adventure, hero roster XP, max every
  hero's rank, difficulty (not a cheat: the game's own choice), complete and reset an achievement, save now.
- **The game** (9, with game speed and reload mods 11): hide the HUD, problems, console, saves off, language now (in
  place, the run kept), show text keys, show missing text, show ability text parts, log ability steps.

The link's tested handlers moved into a shared helper both call (`GameEdits`: a side healed or refilled, currencies,
items, a recruit, a level, a hero, an adventure or an achievement unlocked); `StudioLinkControls.SetUnlimited`,
`SetAIPlaysPlayer` and `BeatEnemies` serve both; the link's speed reset puts the menu's speed back.

**Left out, and why:**
- every one marked dangerous below: save wipes (Clear ALL, the container's `ClearSave`), the slot tests and slot fills,
  the cloud's achievement reset and first achievement, fake leaderboard scores, the loaders of scenes the client lacks,
  the scene-reloading language change (ours changes it in place), `UnloadEverything`;
- **Put a quest on a node** and **Make a unit use an ability** waited for a row with two pickers (a node and a quest;
  an ability and a target, the unit the one acted on): built in E5 (2026-12-28, content API 3.20, `game.putQuest`,
  `game.useAbility`, 76 commands in all); Mod Studio's Game panel lists and runs every one over its link (protocol 4);
- **Show hexes**, **Show FPS**, **Combat log**, **Outline text boxes**: they hang on SRDebugger's container, its
  profiler label, a window from the `scenario` bundle not checked yet, and a private method of the retired
  `LocalizationDebugPanel`; for E4 to move with the base tools (done: "What E4 did");
- **Give or remove a map modifier** gives only (clear injuries removes them all); a hero's level is set on the map
  only (the link's in-fight level stays the link's).

**Dangerous, as handled:** the cheated switch is `PlatformServices.CheatsKeepSteamOff` (on: once a cheat starts, Steam
hears nothing for the rest of the session; the menu's footer says so); every command marked cheat or changing the save
is recorded in the run's choices and replayed (`cheat ...`); the AI take-over goes through the link's reset; Fight the
boss refuses on a map without a boss node; Put a unit in the party gives no orbs; Offer these recruits opens the tavern
without Prepare PARTY's levels and orbs.

## What E4 did (2026-12-28): the base tools retired

The base game's contextual developer tools are off in our client (ours replaces them), in code, so the
no-Unity copy (Ironhide's own scenes and SRDebugger settings asset) is the same as a Unity build:

- **Ironhide's debug panel never opens.** `DebugPanelController` stays (the `DebugPanel` prefab is in six shipped
  scenes, so their screens still add their tabs to it) but its `Start` hides the faint button and shuts the panel, and
  `ToggleVisibility` only shuts it, whatever `DEBUG_PANEL_ENABLED` says. Developer mode no longer turns either of
  `CheatDebugController`'s switches on; nothing does.
- **SRDebugger's options panel can't open.** `SRDebugger.Settings` overrides its asset: no keyboard shortcuts
  (`KeyboardShortcuts` empty: Ctrl+Shift+F1 to F4, open to every player, are gone; the listener stays, so Escape still
  closes the panel), the corner trigger off (`EnableTrigger`, and `SRDebuggerTriggerHelper` sets it off in each scene),
  the options tab always switched off (`DisabledTabs`; `DefaultTab` falls back to the console). **F7** (developer mode)
  still opens SRDebugger on its console, with its system information and profiler tabs; our F8 problem list stays.
- **The old keys are gone** (they were behind `DEBUG_PANEL_ENABLED`, which nothing sets now, so the code was dead and
  is removed): Shift+H on the map (`MapDebugPanel.Update`), Space for speed and Shift, D or F with a portrait click in a
  fight (`UnitsDebugKillDestroy`, now an empty component kept for the fight's screens), Shift+M, Shift+N and Shift+B
  (`LocalizationDebugPanel.Update`). The every-player Shift+click on a greyed-out dialog reply stays (not ours).

**Kept, moved or guarded** (the list below, "For E4"):

| Piece | Now |
|---|---|
| `SROptionsDefaultContainer` | unchanged: the player's sound settings and the fight's, the views' and the map's option providers (never shown by SRDebugger); its `showDebugHexas` setter guarded (no board, a hex without a view) |
| `GetDebugPanel()` as coroutine host | moved: `UserReportGenerator` (form, native share) and `QPAUserReport` run on `ReportCoroutines.Host`, a host of their own kept across scenes |
| `StageControllerComponent.HideDebugTools` | kept: hides the (never shown) panel, harmless with none |
| `StudioLinkContext`'s layers | unchanged: `developer`/`SRDebugger` still reported for F7's console; `cheats` never, as the panel never shows |
| `PlayerSmokeTest`'s checks | rewritten: developer mode leaves both switches off; F7 opens the console tab without an options tab; no SRDebugger shortcut or trigger; the title's debug panel has no button and stays shut when pressed |
| `MapDebugPanel.ToggleUIShown` | moved (E3's `HudHider`): the old panel's Hud button calls it; the private copy is removed |
| `LocalizationDebugPanel.ShowLocaBounds` | moved: `TextOutlines` (drawn as edges, so text stays readable; outlines take no clicks); the LOCA tab's buttons call it |
| `UnitsDebugKillDestroy.CheatHitExecution` | moved: `HitExecution.Cheat` (the container's kills, the fight and Silveroak tabs call it) |
| SRDebugger's trigger canvas (a side effect) | the first scene (`MetaGameScene.Start`) hid the first canvas it found; in developer mode that had been the trigger's, so with the trigger gone it hid the hooks' overlay (the developer line vanished): it hides its own canvas now (`MetaGameScene.OwnCanvas`) |

**The four tools E3 left** are commands of the menu's game section (`BuiltInCommands.Debug.cs`; none changes the save,
none is a cheat): **Show hexes** (`game.showHexes`, fight: the container's `showDebugHexas` with
`showHexaItemPassableStatus`, green walkable, yellow an obstacle, red blocked, this session), **Show FPS**
(`game.showFps`, any: an overlay HUD line of our own, "FPS 60", instead of SRDebugger's label, which exists only in the
fight scene, behind an inactive object), **Combat log** (`game.combatLog`, fight: the container's `PrintCombatLog`, the
`CombatLogGUI` window from the `scenario` bundle, which ships, redrawn in the menu's look: dark, Noto Sans, lines wrapped, scrolled to the newest; as shipped its caps font ran off the window), **Outline text boxes** (`game.outlineTextBoxes`, any).
Their ids are `BuiltInCommands` constants (`ShowHexes`, `ShowFps`, `ShowCombatLog`, `OutlineTextBoxes`), in content API 3.20 with E5's.

**The Steam leak closed.** An achievement completed while progress stays on the profile only (a cheated session with
`PlatformServices.CheatsKeepSteamOff` on, or a Mod Studio test profile) is marked on the profile
(`AchievementState.profileOnly`, saved), and the platform is never told of it later either: not by its progress
(`AchievementManager.IncrementProgress`, which told Steam again on every step of a completed one) nor by the
achievements screen's sync of the completed ones (`UIAchievements.Init`, now `PlatformServices.TellUnlocked`, which also
skips everything while progress is held). Reset and completed cleanly, it is told. With the switch off, a cheated
session's progress goes to Steam as before and the marked ones are told again: today's behaviour.

## How the base tools switch on and open

(As E1 found them, before E4 retired them.)

- **The switches.** `CheatDebugController` holds two static flags, `SROPTIONS_ENABLED` and `DEBUG_PANEL_ENABLED`,
  both off. The shipped code that read them from a config file is gone (`READ_DATA`, `TOGGLE_CHEATS`, `SAVE_DATA`
  are empty). Our developer mode (`-dev`, `DeveloperMode.Enable`) turns both on, with the problems overlay.
- **The debug panel.** The `DebugPanel` prefab sits in six scenes: the title (`krlegendsmainmenu`), the atlas,
  `krlegendsmapscreens`, `krlegendsfightscreens`, and both victory scenes. Each screen adds its own tabs and buttons
  from a component's `Start` (or, for the hero screen, the store, the hero room and the arena, as their window
  opens), all after a `DebugPanelController.GetDebugPanel()` (a `GameObject.Find("DebugPanel")`). It opens from a
  faint button (10% opaque, draggable), shown only when `DEBUG_PANEL_ENABLED` is on; there is no key. It hides when
  the fight shows its lifebars (`StageControllerComponent.HideDebugTools`).
- **Boss tabs.** The four boss fights list a debug prefab in their encounter JSON (`combat_krumColiseum`,
  `combat_stormcloudMBF`, `combat_silveroakBF`, `combat_wastelandBFv2`), made with the fight.
- **SRDebugger.** Its settings (`Resources/srdebugger/Settings.asset`) have it enabled and loading itself in every
  build (`AutoInitialize`), with keyboard shortcuts on: **Ctrl+Shift+F1** system info, **F2** console, **F3**
  options, **F4** profiler, for every player, developer mode or not; Esc closes it. Its corner trigger (a double tap)
  shows only with `SROPTIONS_ENABLED` (`SRDebuggerTriggerHelper`). Developer mode's **F7** opens its console, and
  the map's and the fight's debug panels have an "SROptions" button.
- **Keys, with `DEBUG_PANEL_ENABLED` only:** Shift+H on the map, Space and portrait clicks in a fight,
  Shift+M/N/B for the language (each table below).
- **Keys for every player:** Shift+click on a greyed-out dialog reply takes it anyway
  (`DialogViewManagerMap.HandleNotEnabledResponse`; a dice challenge then counts every hero). Not developer-mode
  gated.
- **Only in code:** SRDebugger's option list shows only `SROptions`' own members (the four `_UserReporting` ones).
  Its big cheat container, `SROptions.Current.DefaultContainer`, is a field that is never added to SRDebugger
  (`SRDebuggerTriggerHelper.Start` keeps only an empty `if` on the build's `sroptions.enableCheats`, false in the
  Steam build, where it was added). Its toggles still back the game's
  `FightDebugOptions`, `FightViewOptions` and `MapDebugOptions`, so they stay at their defaults, and the map's debug
  toolbar and the dialogs' challenge cheats (which need `ChallengeCheats`) never show.
- **Deep links** (`UserReportLinkHandler`, mobile URL schemes): `debug/logAbility`, `logAI`, `fullCombatLog`, and
  links that unlock heroes at a rank. Not reachable on PC.

## Title (`UIMainScreen.AddCheats`, `SlotsDebugPanel`)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| SAVE DISABLED: False | Stops every save write for the session (the run, the roster and adventures are not written) | `SaveGameManager.disableFileAccess` (Mod Studio's test fights use it too) | no | keep: **Saves off** |
| TEST FONT | Loads a font test scene | `AssetBundleManager.LoadScene("scenes", "FontRegenerationBug")` | no | drop: the scene isn't in the client |
| TEST FONT2 | The same, a second scene | `"FontRegenerationBug2"` | no | drop: the scene isn't in the client |
| RESET SPLASH FIRST TIME FLAG | Shows the splash video again at the next start | `UserSettings.SplashScreenFirstWatch = true` | settings | drop |
| PLAY h264 | Plays the splash with H.264 | `SplashVideoController.UseH265 = false`, load `splashScreen` | no | drop |
| PLAY h265 | The same with H.265 | `UseH265 = true` | no | drop |
| Custom Splash (LOAD, SPLASH) | Plays one of Apple's splash videos | `Resources` `Videos/AppleSplashVideos/` | no | drop |
| SLOTS TEST: 27 buttons (L-EMPTY R-EMPTY, L-EMPTY R-VALID, L-EMPTY R-FORCE, L-EMPTY R-DELET, L-VALID R-EMPTY, L-VALID R-FORCE, L-VALID R-DELET NEW, L-VALID R-DELET OLD, L-FORCE R-EMPTY, L-FORCE R-VALID, L-FORCE R-FORCE, L-FORCE R-DELET NEW, L-FORCE R-DELET OLD, equal, session= L-new, L-better R-run, L-run R-better, both runs, L-run, R-run, mixed metagame, CONFL REMOTE NEWER, CONFL MERGE LOCAL, CONFL MERGE REMOTE, CONFL MERGE, CONFL MERGE_RECONCILE, CONFL RECONCILE) | Tests cloud save conflicts: writes mock saves (Gerald, the forest) over slot 1 or deletes it, local and cloud | `SaveGameManager.PutSlot`, `DeleteSlot`, the cloud service's `Push`, `DeleteSlot`, `DebugBreakETag` | saves now | drop (**dangerous**: overwrites or deletes the player's slot 1) |
| SLOTS MISC: LOCAL FILL, REMOTE REFRESH, REMOTE CLEAR | Fills slots 1 to 3 with mock saves; pings the cloud; deletes cloud slots 1 to 3 | `PutSlot(1..3, mock)`, cloud `Push("ping")`, cloud `DeleteSlot(1..3)` | saves now | drop (**dangerous**: replaces all three profiles; clears the cloud copies) |

Title: 37 (1 keep, 36 drop).

## Atlas

### The atlas itself (`AtlasDebugPanel`)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| Clear ALL | Deletes the profile in the current slot and starts the atlas again | `SaveGameManager.ClearSave()` (`DeleteSlot(SLOTIDX)`), `MetagameManager.instance = null`, load `atlasGame` | saves now | drop (**dangerous**: wipes the profile; the game's own slots screen deletes a profile, Mod Studio's test profiles cover testing) |
| Clear Run | Ends the run in progress without rewards, then the atlas again | `SaveGameManager.DeleteRun()` (saves), metagame dropped, load `atlasGame` | saves now | keep: **End the run** |
| Difficulty Normal (shows the current one) | Steps the chosen difficulty to the next | `Player.AdventureManager.SelectedAdventureDifficulty` (`AdventureDifficulty`) | profile | keep: **Difficulty** |
| Difficulty Choose | Opens the game's difficulty window | `Instantiate(DataHelper.LoadDifficultySelectionPopup())` | profile | merge: Difficulty |
| Unlock Skills | Gives every unlocked hero the most roster XP (every rank, so every skill), then the atlas again | `HeroRosterManager.GainXP(id, 1073741823)` | profile | keep: **Max every hero's rank** |
| Hero Random Progression | Sets each unlocked hero's roster XP to a random amount | `GainXP`, `Util.MegaBroadcastMessage("CHEATUpdatedHeroXP")`, `Save()` | saves now | drop |
| Unlock Adventures | Completes every adventure's unlock achievement, saves, the atlas again | `AchievementManager.IncrementProgress(adventure.unlockAchievement, 1000)` | saves now, Steam | keep: **Unlock every adventure** (achievements are the only way: see Dangerous) |
| TOGGLE FOCUS MODE False | Apple TV's focus navigation | `AppleTVFocusModeUtils.useFocusModeNavigation`, `UserSettings` | settings | drop |
| Unlock Heroes | Completes every hero's unlock achievement and marks it seen | `IncrementProgress(heroConfig.unlockAchievement, 1000)`, `Notify`, `Save()` | saves now, Steam | keep: **Unlock every hero** (by `HeroRosterManager.Unlock`) |
| Show Unlocks | Shows the unlock reveal when something new is waiting | `UIUnlockReward.OpenWindow()` | no | merge: Unlock every hero / adventure (the atlas shows the reveal itself) |
| CONFIG tab: FULLSCREEN, RESOLUTION (macOS only) | Full screen on or off; 1024x768 windowed | `Screen.fullScreen`, `Screen.SetResolution` | no | drop (2; the game's video options do it) |
| DEV tab: TEST PROJECTILE | Loads the projectile test scene | load `projectileTestScene` | no | drop: the scene isn't in the client |
| REQUEST REVIEW | Asks the platform for a store review | `PlatformManager.Instance.Utils.RequestReview()` | no | drop |
| FORCE SAVE | Saves now | `SaveGameManager.Save()` | saves now | keep: **Save now** |
| RELOAD SCENE | Reads the profile again and shows the atlas | metagame dropped, `TransitionToNextScene("scenes", atlasGame)` | no | merge: the link's `goto atlas` (ready in the link) |

Atlas: 16 (6 keep, 3 merge, 7 drop).

### The hero room (`UIHeroRoom`; a HERO tab while the room is open, on the hero shown)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| GainXP | +500 roster XP for this hero | `HeroRosterManager.GainXP(id, 500)`, `heroData.Refresh()` | profile | keep: **Hero roster XP** |
| ClearXP | Takes all its roster XP away | `GainXP(id, -GetXP(id))` | profile | merge: Hero roster XP |
| MaxXP | The most roster XP | `GainXP(id, 1073741823)` | profile | merge: Max every hero's rank |
| Lock Hero | Locks this hero | `HeroRosterManager.Lock(id)` | profile | keep: **Lock or unlock a hero** |
| Unlock Hero | Unlocks it | `Unlock(id)` | profile | merge: Lock or unlock a hero |
| Unlock ALL | Unlocks every hero | `Unlock` on `HeroIds()` | profile | merge: Unlock every hero |
| Lock ALL | Locks every hero, the starting ones too | `Lock` on `HeroIds()` | profile | drop (leaves no hero to play) |
| Skills Locked, Skills Unlock | Plays the skill icons' lock and unlock animations | `Animator.Play("Locked")`, `SetTrigger("Unlock")` | no | drop (2) |
| RankUp Anim | Plays the rank-up animation | `heroData.UnlockByRankUp()` | no | drop |
| Log Unlocks | Logs which skill each level unlocks | `GetSkillUnlockedAtLevel` | no | drop |

Hero room: 11 (2 keep, 4 merge, 5 drop).

### The arena (`UIArena`; ARENA and ARENADIV tabs while the arena window is open)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| Seed (Randomize, Update) | Rolls the arena's offer from a seed | `quickPlay.LoadData(seed)` | no | merge: Choose the arena fight |
| Show Skills, Show Lvl | Shows skills or level badges on the arena's heroes | `UIArena.SHOW_SKILLS`, `SHOW_LVL_BADGE` | no | drop (2) |
| Custom (one per category: CUSTOM, RANDOM) | Sets up the arena with a chosen (or random) fight of a category | `ArenaManager.SetupArena(ArenaDefinitionHelper.LoadData(combat))`, `quickPlay.RefreshView()` | profile | keep: **Choose the arena fight** |
| Leaderboard Info | Logs the daily and weekly leaderboards | `LoadLeaderboardInfo` | no | drop |
| Leaderboard Submit Score | Sends a random score (0 to 999) to the daily and weekly boards | `IServiceAchievements.SubmitScore` | Steam | drop (**dangerous**: a fake score on the real leaderboard) |
| Force Play | Starts the arena fight | `UIArena.StartCombat()` | no | merge: the arena's own Play |
| Fake Play Daily | Marks today's arena played | `FinishedStartedCombat()`, `ClearArena()` | profile | drop |
| Clear Play Daily | Lets today's arena be played again | `ArenaManager.ClearPlayedDaily()` | profile | keep: **Replay today's arena** |
| REMOTE CONFIG | Reads the daily set-up from Ironhide's server or not | `ArenaManager.USE_REMOTE_DAILY_CONFIG` | no | drop |
| Fake Status | Fakes the daily arena's state | `SetFakeDailyPlayableStatus` | no | drop |
| Fake Close | Makes the leaderboard close in 10 s | `LeaderboardInfo.nextStartDate` | no | drop |
| ARENADIV: one toggle per twist | Turns an arena twist (diversifier) on or off | `ArenaManager.ActiveDiversifiers` | profile | keep: **Arena twists** |

Arena: 13 (3 keep, 2 merge, 8 drop). Two labels (the daily state, the config's versions) aren't commands.

## Map

### The map's tabs (`MapDebugPanel`, in `krlegendsmapscreens`)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| DEFAULT: TOGGLE FOCUS MODE | Apple TV's focus navigation | as on the atlas | settings | drop |
| Hud True | Hides the map's windows and bars (and their clicks), and the panel's own button; again shows them. Also Shift+H | `MapDebugPanel.ToggleUIShown()` (private): `UIMapWindowsVisualController.canvasGroup` alpha, its canvas groups' `interactable` and `blocksRaycasts`, `UIManager.canvasWorldInputBlock` | no | keep: **Hide the HUD** |
| HEAL PARTY | Heals every hero in the party by 1000 | `Hero.DoHeal(1000f)` on `HeroManager.GetAllHeroes()` | run | keep: **Heal the party** |
| REFRESH PARTY | Undoes the heroes' map stat changes (armour, damage, speed, health back to base), removes every map modifier (injuries, blessings), heals | `ApplyStatOverrideLimited(stat, 100)` then `(stat, -100)` for `armor_max`, `baseDamage`, `walkSpeed`, `health_max`; `RemoveModifier` per `GetModifierCategories()`; `DoHeal(1000f)`; `UIHeroManage.RefreshPanels()` | run | keep: **Clear injuries and stat changes** |
| Prepare PARTY | Levels every hero to at least 2, gives 2 promotion orbs, and with fewer than 4 heroes opens the tavern with 4 random level-2 minions (greyed while the tavern is open) | `Hero.SetLevelUP(null)`, `GuildManager.GainXP(XpPerStar * 2)`, `UITeamManage.SetupUITeamManage`, `HeroManager.AfterRecruit` | run | merge: Set a hero's level, Offer these recruits |
| BOSS | Plays the region's boss quest here and now | `CinematicMapHelper.Node("boss").questDefinition.id`, `EnqueueEphemeralQuest(id)`, `ReenterNode()` | run | keep: **Fight the boss** (throws on a map without a `boss` node) |
| COOL FIGHTS (Fight, GO) | Plays a chosen fight from a short list here (`founders.coolFights`: SwampInvaders, CultAndOrcs, OrcBridge, ZogCamp3, WebTrap) | `EnqueueEphemeralQuest(quest)`, `ReenterNode()` | run | keep: **Start a quest here** (any quest) |
| MAP: WIN MAP | Ends the run won | `MapManager.RegisterFightResult(FightResult.WIN)`, `TransitionToNextScene("scenes", victory)` | run, profile | keep: **Win the run** |
| LOSE MAP | Ends the run lost | `RegisterFightResult(FightResult.LOSE)`, the same scene | run, profile | keep: **Lose the run** |
| CHANGE ADVENTURE (AdventureId, GO) | Moves the run to another region's map, its quests reset | `GameManager.CurrentAdventure = id`, `MapManager.ClearQuestStatuses()`, `SaveGameManager.Save()`, `NewMapManagerComponent.LoadMapSceneFromCinematic()` | saves now | keep: **Switch region** |
| BUFFSTORE (Buffs, Show) | Opens a chosen shop | `BuffStoreAssetList` (`scenario`), `UIBuffStorePanel.SetupStorePanel(new BuffStoreModelAdapter(store, PartySize))`, `OpenWindow()` | run (what is bought) | keep: **Open a shop** |
| SUMMARY | Logs the run's timers, shows the defeat summary window, writes a morgue dump file | `MorgueManager.Times`, `UIDefeatPanel`, `MorgueManager.SaveMorgueDump()` | no (a file) | drop |
| MAPDEV: DISTAANCE (Distance, Show) | Puts cubes on the nodes up to 1 to 12 steps away | `GenericDijkstra` over `MapNodeDataComponent` | no | drop |
| EMERGENT | A live label: the last random-event draw and its candidates | `MapManager.EmergentInterruptResult` | no | drop (Mod Studio's Game panel can show it later) |
| 100% EMERGENT | A random event on every step, for the session | `GameManager.LoadedAdventureConfig.emergentInterruptChance = 1f` | no | keep: **Random events every step** |
| EMERGENT CANDIDATES | Logs the selected node's event group | `EmergentEvents.GetEmergentGroup` | no | drop |
| FORCE REENTER | Plays the current node again (only while the map waits) | `MapLogicComponentNew.Reenter()` (`MapFlow.Reenter`) | run | keep: **Replay this node** |
| Change Quest Immediate: GO | Puts a chosen quest on a chosen node (or the selected one) | `MapManager.Flow.ReplaceQuest(node.model.questStatus, GetMapQuestDefinition(id))` | run | keep: **Put a quest on a node** |
| Change Quest Immediate: REVEAL | Reveals the chosen node | `node.model.RevealNode()` (`MapNodeState.Reveal`) | run | keep: **Reveal the map** (one node or all) |
| Change Quest Immediate: WITHRESTART | GO, then saves and loads the map again | `ReplaceQuest`, `Save()`, `MapLogicComponentNew.Restart()` | saves now | merge: Put a quest on a node |
| DistanceToNodes | Logs the path to every node | `GenericDijkstra` | no | drop |
| GUILD CONTEXT | A live label: the guild's context values | `GuildManager.context.datas` | no | drop |
| SROptions | Opens SRDebugger | `SRDebug.Instance.ShowDebugPanel()` | no | drop |
| UPGRADES (Mighty, Agility, Magic, Crafty, Party, World: 0 to 5, SET) | Sets the run's six upgrade categories | `Player.UpgradeManager.SetCategoryLevel(i, level, inRun: true)` | run | keep: **Upgrade levels** |
| POLISH: LOAD FIGHT (Fight, GO) | Plays a skill test fight (`founders.polishFights`: SkillTestForest1, SkillTestMountain1, SkillTestWasteland1) | `EnqueueEphemeralQuest`, `ReenterNode()` | run | merge: Start a quest here |
| RECRUIT UNIT 1 | Puts a chosen level-1 legend or minion in party slot 1 (or adds it), **and gives 100 promotion orbs** | `HeroManager.CreateHero(id)`, `GetAllHeroes()[i] = hero` or `Add`, `UpdateMapHeroBar()`, `GuildManager.GainXP(XpPerStar * 100)` | run | keep: **Put a unit in the party** (without the orbs) |
| RECRUIT UNIT 2, 3, 4 | The same for slots 2 to 4 | as above | run | merge: Put a unit in the party (3) |

Map: 29 (15 keep, 6 merge, 8 drop). Shift+H is counted with the keys.

### The guild (`GuildDebugPanel`, a GUILD tab on the map)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| LOG CONTEXT | Logs the guild's context | `Debug.Log(GuildManager.context)` | no | drop |
| ADD LOOT | +10 gold (Shift: +100) | `GuildManager.AddLoot(n)`, `UIInventoryPanel.lootPanel.ShowGainFX()` | run | keep: **Gold** |
| ADD BIG LOOT | +250 gold | `AddLoot(250)` | run | merge: Gold |
| ADD XP FRACTION | +300 guild XP | `GuildManager.GainXP(300)` | run | merge: Promotion orbs |
| ADD XP | One promotion orb (a star's worth of guild XP) | `GainXP(XpPerStar)` | run | keep: **Promotion orbs** |
| ADD XP CUSTOM | Guild XP typed in | `GainXP(n)` | run | merge: Promotion orbs |
| RECRUIT (Unit, GO) | Opens the tavern with 4 copies of a chosen legend, minion or placeholder | 4 x `HeroManager.CreateHero(id)`, `UITeamManage.SetupUITeamManage`, `AfterRecruit` | run | keep: **Offer these recruits** |
| ITEMS (Item, +, -, REFRESH) | Gives or takes a chosen item | `InventoryManager.AddItem(id)`, `ConsumeInventoryItem(id)`, `UIInventoryPanel.Refresh` | run | keep: **Give or take an item** |
| FILL INVENTORY | 99 of every item held | `ItemInstance.quantity = 99` | run | merge: Give or take an item |
| HERO ADVENTURE XP | Logs the roster XP each hero would get | config `roster.xpGained` | no | drop |
| HERO Gain ADVENTURE XP | +10 steps on every hero (more roster XP at the run's end) | `stats.IncreseStatValue("stepsTaken", 10)` | run | merge: Hero roster XP |
| SHOW XP | Logs the guild's XP and orbs | `GuildManager.Xp`, `Stars` | no | drop |

Guild: 12 (4 keep, 5 merge, 3 drop). Two labels (party level, luck total) aren't commands.

### The map's screens (`MapScreensDebugTabs`: our relocation of the tabs `UIHeroManage` and `UIStorePanel` added)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| STORE: ReRoll | New goods for the shop's price (greyed when it can't be paid) | `GuildManager.AddLoot(-store.ReRollPrice)`, `store.ReRoll()` | run | merge: Restock the shop |
| STORE: ReRoll CHEAT | New goods, free | `UIStorePanel.ReRoll()` | run | keep: **Restock the shop** |
| HERO: HEAL | Heals the hero shown by 1000 | `CurrentHero.DoHeal(1000f)`, `RefreshPanels()` | run | merge: Heal the party |
| HERO: DAMAGE | 1 damage | `CurrentHero.DoDamage(1f)` | run | merge: Set a unit's health |
| HERO: BUFF ADDER (Modifier, Duration, GO) | Gives the hero a map modifier for some steps | `CurrentHero.AddModifier(id, duration, null)` (`HeroManager.GetModifierDefinitions()`) | run | keep: **Give or remove a map modifier** |
| HERO: BUFF REMOVER (Modifier, GO) | Removes one | `CurrentHero.RemoveModifier(instance)` | run | merge: Give or remove a map modifier |
| HERO: STAT MOD (Stat, DOWN, UP, DOWN_0, UP_0) | Moves a map stat by 1 (the _0 buttons only back towards base) | `ApplyStatOverride(stat, ±1)`, `ApplyStatOverrideLimited(stat, ±1)` | run | keep: **Change a hero's map stat** |
| HERO: CONTEXT | A live label: the hero's context values | `heroDefinition.context.datas` | no | drop |

Map screens: 8 (3 keep, 4 merge, 1 drop).

### The map's debug toolbar and challenge cheats (need `ChallengeCheats`: never on in our client)

Not counted above (unreachable today); the toggle that shows them is kept below as **Pick challenge results**.

| Label | What it does | Game calls | Verdict |
|---|---|---|---|
| CleanStart | Restarts the run from its start | `MapLogicComponentNew.RestartCleanSave()` (`SaveGameManager.RestartRun()`, the map loaded again) | keep: **Restart the run** |
| RevealEncounters | Shows every node's icon (the view only) | `MapNodeVisual.Reveal()` on all | merge: Reveal the map |
| BuffStore | Opens the health shop | `BuffStoreHealthAsset` | merge: Open a shop |
| Force Reenter | As FORCE REENTER | `gameLogic.Reenter()` | merge: Replay this node |
| Orbs tutorial, Pointer Tutorial, Zoom Tutorial | Shows a map tutorial | `TutorialGuidedMap` | drop |
| Dice reroll button, a click on a resting die flips it, a challenge's result picker in dialogs | Rolls or decides a challenge | `DialogDiceChallengeCheatViewComponent`, `DiceController.OnMouseDown`, `DialogChallengeCheatViewComponent` | merge: Pick challenge results |

## Tavern (the recruit window on the map, `UITeamManage`)

Ironhide has no tavern tab. Two map commands open the tavern with chosen recruits: Prepare PARTY (4 random level-2
minions) and the guild's RECRUIT (4 copies of one unit), both through
`UITeamManage.SetupUITeamManage("The Prancing Yoni", heroes, (before, after) => HeroManager.AfterRecruit(before, after))`
and `OpenWindow()`. They are counted on the map. Ours puts **Offer these recruits** here.

## Fight (`FightDebugPanel`, in `krlegendsfightscreens`)

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| DEFAULT: RESTART | Starts the encounter again from its beginning | `SROptions...RestartRoom()`: `LevelManager.RestartEncounter()` (the fight scene again) | no | keep: **Restart the fight** |
| FASTER | Game speed x1.3 | `Time.timeScale *= 1.3f` | no | keep: **Game speed** |
| RESET SPEED | Speed back to 1 | `Time.timeScale = 1f` | no | merge: Game speed |
| SLOWER | Game speed /1.3 | `Time.timeScale /= 1.3f` | no | merge: Game speed |
| KILL ENEMIES | Kills every enemy (10,000 true damage each) | `KillAllEnemies()`: `Stage.instance.DoHit(UnitsDebugKillDestroy.CheatHitExecution(unit, active, 10000, DAMAGE_TRUE))` on the bad and own sides | run (the result) | keep: **Win the fight** |
| HEAL TEAM | Heals the party's living, targetable, non-summoned units by 10,000 | `unit.Heal(10000f)`, `Events.instance.Raise(new UnitStatsChangedEvent(unit))` | run (health after it) | keep: **Heal the party** |
| KILL TEAM | Kills the whole party | `KillAllHeroes()` (the same hit on the good side) | run (the result) | keep: **Lose the fight** |
| RESET TEAM COOLDOWNS | Every party skill usable again | `unit.ResetCooldowns()`, `Raise(new UnitEndedActivity(unit, ""))` | no | keep: **Refill the party** |
| TOGGLE FOCUS MODE | Apple TV's focus navigation | as on the atlas | settings | drop |
| AI: AI Log | Logs the AI's scored choices | `UnitController.aiExperiment.evaluationLogs` | no | drop (Mod Studio's AI page) |
| Influ Test2 (Unit, Map, REGEN, NORM) | Draws an AI influence map | `InfluenceMapManager` | no | drop |
| Influ Log | Draws a logged influence map | `InfluenceMapManager.influenceMapLogs` | no | drop |
| DEV: HUD ON/OFF | Hides or shows the fight HUD | `HUDOnOff()`: `CanvasHUDBars` and `ScreenHUD` canvas group alpha | no | merge: Hide the HUD |
| HEAL ACTIVE | Heals the unit whose turn it is by 10,000 | `initiative.ActiveUnit.Heal(10000f)` | run | keep: **Set a unit's health** |
| KILL ACTIVE | Kills the unit whose turn it is | `DoHit(CheatHitExecution(active, active, 10000, DAMAGE_TRUE))` | run | keep: **Kill a unit** |
| KILL NEXT ENEMY | Kills the next enemy in the turn order | `UnitsWithVisibleInitiativeFromActive()`, the same hit | run | merge: Kill a unit |
| KILL NEXT FRIEND | Kills the next party unit in the turn order | the same | run | merge: Kill a unit |
| SPAWN (Unit, GO) | Adds any unit, always on the enemy side, AI-played, on the hex last clicked | `new Unit(hex.position, false, "", UnitClass.Generic, UnitGroup.BadSide, def) { isAI = true }`, `states.Enable("SUMMONED")`, `Stage.instance.AddUnit`; the hex from `InterfaceDataRepository.instance.PointSelected` | run | keep: **Spawn a unit** |
| RUN CINEMATIC (Cinematic, GO) | Plays one of the encounter's cinematics | `EncounterLogic.GetCinematic(id)`, `queueCinematic = null`, `Stage.instance.Encounter.RunQueuedCinematic` | no | keep: **Play a fight cinematic** |
| STUN OTHERS | Stuns every unit but the active one | `states.Enable("STUNNED")` | no | merge: Give a modifier |
| NO COOLDOWN FOR CURRENT: NO | The active unit's skills come back at once | the `cheat_restore_cooldown` modifier added or removed | no | keep: **Unlimited actions** |
| RELOAD SKILLS | Reads the abilities again and reloads every unit's abilities and modifiers | `AbilitiesDefinitions.instance.Reset()`, `Load()`, `abilityInstance.Reload`, `modifier.Reload` | no | merge: Reload mods (LiveReload changes a fight's units in place) |
| BUFF (Unit, Buffs, GO) | Gives a unit any modifier, from itself | `unit.AddModifier(new ModifierInstance(mod, new AbilityContext()), unit, 0, "DEBUG")` | no | keep: **Give a modifier** |
| FIGHT TEST | Ironhide's fight tester cases (only with `FightTesterOverride`) | `FightTesterOverride.RestartCase()` | no | drop |
| FX StandAlone | Plays an effect on the clicked point | `FXManager.AddFXMegaIndependentToPosition` | no | drop (Mod Studio's effect preview) |
| FX On Unit | Plays an effect on a unit | `AddFXMegaIndependentToUnit` | no | drop (Mod Studio's effect preview) |
| Random Fight | Replaces the quest's encounter with a random one and restarts | `MapManager.LastQuestStatus.encounters`, `RestartRoom()` | run | drop |
| MoveNoise | Drifts the camera for 20 s and hides the encounter's decor | `GameplayCamera`, `DOPath` | no | drop |
| FOREVER TURN: NO | The active unit plays turn after turn | `states.Enable("REPEAT_TURN")` | no | keep: **Extra turn** |
| SROptions | Opens SRDebugger | `SRDebug.Instance.ShowDebugPanel()` | no | drop |
| GOLEMIZE | Scrambles a unit's sprite parts | `ExoSkeletonData.ReplacePart` | no | drop |
| FIX ORDER False | A projectile sorting fix | `ProjectileViewComponent.hardFixSorting` | no | drop |
| TUTORIAL New MASK True | The tutorial's mask style | `CheatDebugController.USE_NEW_TUTORIAL_MASK` | no | drop |
| TakeOverAI False | The player plays the enemies too | `Stage.TakeOverAICheat` | no | keep: **Control the enemies** |
| Anim NoLoop (Unit, Anims, GO) | Plays one of a unit's animations | `unit.View().masterAnimationController.GetAnimationNames()`, `View().PlayAnimation(name)` | no | keep: **Play an animation** |
| Zoom | A camera zoom slider | `CameraBase.SetOrthographicSize` | no | drop |
| DEV2: Popup (prefab, text, Units, Text, Icon) | Shows a text or icon popup over units near the clicked point | `FXTestbedUtils.GetAssetsWithComponent` (editor asset paths), `RaiseMessage`, `RaiseIconMessage` | no | drop |
| POPUPEPIC | The epic popup on the nearest unit | `PopupManager.RaiseEpicPopup` | no | drop |
| ARENA (arena fights only): SCORE | Logs the arena score | `ArenaManager.CalculateScore()` | no | drop |
| ARENA: one toggle per twist | As the arena's ARENADIV | `ArenaManager.ActiveDiversifiers` | profile | merge: Arena twists |
| ARENA: DIVINE TELEGRAPH, DIVINE Attack, FIREWORKS TELEGRAPH, FIREWORKS Attack | Forces the divine-intervention and fireworks twists' attacks | `UseSkill("arenaDiversifier_..._telegraph" / "_hit")` | no | drop (4) |

Fight: 44 (15 keep, 8 merge, 21 drop). The DEV tab's turn label isn't a command.

## Boss fights (their encounters' debug prefabs)

| Tab | Labels | What they do | Game calls | Verdict |
|---|---|---|---|---|
| KRUM (`KrumDebugPanel`) | KILL TELE, MARK, EXPLODE, TELEPORT | Kills the lightning targets; makes Krum mark, explode, teleport | `SetDeadState`, `Unit.UseSkill("krum_select_lightning_ability" / "krum_trigger_lightning_ability" / "krum_teleport", new ActivityOptionsAttack { units })` | merge (4): Kill a unit, Make a unit use an ability |
| | DOWN ITERATION +1, AUDIENCE | A boss stat +1 (Shift -1); plays a crowd cinematic | `stats.SetStatValue("downIteration")`, `KrumAudienceController.SendMessage("PlayAudience")` | drop (2) |
| MBF (`MountainBossFightDebugPanel`) | KILL Crystals, Spawn Crystals, Teleport, Snow Launch | Kills the crystals; the Harbinger summons or teleports; Ulguk-hai throws snow at a hero | `SetDeadState`, `UseSkill("mbf_harbinger_summon_crystals" / "mbf_harbinger_teleport" / "mbf_ulgukhai_snow_launch")` | merge (4): Kill a unit, Make a unit use an ability |
| | Tower Fire Ice, Unfreeze, Harbinger Cast, Harbinger Died | Plays the encounter's cinematics `TowerFireTest`, `UlgukUnfreeze`, `HarbingerDiedCast`, `HarbingerDied` | `FightDebugPanel.TriggerCinematicButton` | merge (4): Play a fight cinematic |
| BOSS (`SilveroakBossDebugPanel`) | 1HP, Kill Others, Kill SUMMONER / MAGIC / PHYSICAL | Aspects to 1 health; kills the rest; kills one aspect | `stats.SetStatValue("health", 1f)`, `DoHit(CheatHitExecution(...))` | merge (5): Set a unit's health, Kill a unit |
| | TELEPORT SUMMONER / MAGIC / PHYSICAL | An aspect teleports | `UseSkill("sbf_aspect_X_select_teleport")`, `UseSkill("sbf_aspect_teleport_with_target")` | merge (3): Make a unit use an ability |
| | Shield, EtherealActive | Flips a visual modifier on the aspects | `AddModifier` / `RemoveModifier("sbf_aspect_shield_trait_visual(_over_min)_modifier")` | merge (2): Give a modifier |
| | Play FinalDeath SUMMONER / MAGIC / PHYSICAL | An aspect's final death animation and sound | `PlaySimpleAnimationActivity("FinalDeath")`, `PlaySound("finalDeath")` | merge (3): Play an animation |
| WBF (`WastelandBossDebugPanel`) | PHASE2, PHASE3 | Puts Iriza and the Overseer in phase 2 or 3 | `AddModifier("wbf_iriza_phaseN_modifier" / "wbf_overseer_phaseN_modifier", -1, "CHEAT")` | merge (2): Give a modifier |
| | PHASE2 Attack, PHASE3 Attack, Tentacle Skill, Tentacle Attack, Eyes Skill, Eyes Attack, Iriza Telegraph | Forces the bosses' and their summons' attacks | `UseSkill("wbf_...")` | merge (7): Make a unit use an ability |
| | Tentacle (LEFT, RIGHT), Eye (LEFT, RIGHT) | Spawns a massive tentacle or a beam eye on the clicked hex, facing left or right | `new Unit(..., UnitGroup.BadSide, "WBFMassiveTentacle" / "WBFBeamEye")`, `addToInitiativeOrder` | merge (2): Spawn a unit |
| | Iriza Min Health, Kill Eyes Tentacles, Kill Clones | Iriza to 1 health; kills her summons or clones | `SetStatValue("health", 1f)`, `SetDeadState` | merge (3): Set a unit's health, Kill a unit |

Boss fights: 41 (39 merge, 2 drop). Their one real need, a boss made to use a given ability now, is the command
**Make a unit use an ability** below.

## Every screen

| Label | What it does | Game calls | Save | Verdict |
|---|---|---|---|---|
| Achievements: Modify (Id, +, 0, ++) | One more step of an achievement; resets it; completes it | `AchievementManager.IncrementProgress(id, 1)`; `status = Uncompleted`, `ClearCurrents()`, `IncrementProgress(id, 0)`; `IncrementProgress(id, i, 99999)` for each counter | profile, Steam | keep: **Complete or reset an achievement** (profile only: see Dangerous) |
| Show Hidden | Shows hidden achievements in the list | `UIAchievements.ShowHidden()` | no | drop |
| Make Toggable | A click on an achievement completes or resets it | `UIAchievementItem` click listeners | profile, Steam | drop |
| CLOUD: DELETE ALL | Resets every platform achievement | `IServiceAchievements.ResetAchievements()` | Steam | drop (**dangerous**: wipes the player's Steam achievements) |
| CLOUD: GET 1ST ACH | Unlocks the tutorial achievement on the platform | `UnlockAchievement("adventure_completed_tutorial")` | Steam | drop (**dangerous**) |
| CLOUD: SHOW NATIVE DIALOG, CLOUD: CACHE ACHS | The platform's achievements window; logs the cached ones | `ShowAchievementsNative()`, `CacheAchievements` | no | drop (2) |
| LOCA: LANG CHANGE | Loads a language, drops the metagame and loads the scene again | `LocalizationManager.instance.Load(code)`, `MetagameManager.instance = null`, `LoadScene(active scene)` | no | merge: Language now (**dangerous** in a fight or on the map: the scene comes back without its live state) |
| LANG DYNAMIC CHANGE | Loads a language and refreshes every text in place | `Load(code)`, `Util.MegaBroadcastMessage("RefreshLocalization")` | no | keep: **Language now** |
| FULL DEBUG False | Each text shows its key part first | `LocalizationManager.DEBUG_FULL` | no | keep: **Show text keys** |
| HIGHLIGHT MISSING False | Untranslated text in cyan | `LocalizationManager.DEBUG_HIGHLIGHT_MISSING` | no | keep: **Show missing text** |
| REAL LOCA DEBUG False | Fixed text orange, translated text red | `LocalizationComponent.DEBUG` | no | merge: Show text keys |
| AUTO False | Ironhide's machine-made `@AUTO@` strings | `LocalizationManager.USE_AUTO_LOCALIZATION` | no | drop |
| SKILL DEBUG False | Ability descriptions show the names of their parts | `LocalizationManager.DEBUG_SKILL_TOOLTIP_SHOW_PARTS` | no | keep: **Show ability text parts** |
| Show Bounds | Outlines every text box (red: its margins) | `LocalizationDebugPanel.ShowLocaBounds()` (private, each frame) | no | keep: **Outline text boxes** |
| Clear Bounds | Takes the outlines away | the same | no | merge: Outline text boxes |
| Clear Saved Language | Forgets the language chosen | `UserSettings.DebugClearLanguage()` | settings | drop |
| PERF: Frame Skips | Watches a performance profile | `PerformanceWatcher.Monitor(profile)` | no | drop |

Every screen: 18 (6 keep, 3 merge, 9 drop): Achievements 7 (on every screen but the title), LOCA 10, PERF 1.

## SRDebugger (Ctrl+Shift+F1 to F4 for everyone; F7 and the corner trigger in developer mode)

| Tab or option | What it does | Game calls | Verdict |
|---|---|---|---|
| System information | The device, build and the game's place (adventure, combat, quest), added by `SRDebuggerInfoAdder` | `SRDebug.Instance.AddSystemInfo` | merge: the menu's context line, Problems |
| Console | The Unity log | SRDebugger's console (our F7) | keep: **Console** (F7 stays, as decided) |
| Profiler | Frame times and memory | SRDebugger's profiler | merge: Show FPS |
| Options: Report Status, Debug User Name | The last report's state; a name for reports | `SROptions.ReportStatus`, `UserSettings "DEBUG_USER_NAME"` | drop (2) |
| Options: Report Issue | Posts a report form to the build's report address (empty in the Steam build, so it fails) | `UserReportGenerator.PostForm` | drop (our Report a bug dialog replaces it) |
| Options: Report Issue Native | Zips a report with every save slot and shares it (mobile) | `UserReportGenerator.NativeShareReport` | drop |

SRDebugger: 7 (1 keep, 2 merge, 4 drop). E4 retires the shortcuts and the trigger; F7 opens the console as now.

## Keys

| Key | Where | What it does | Verdict |
|---|---|---|---|
| Shift+H | map, developer mode | Hide the HUD | merge: Hide the HUD |
| Hold Space (Shift x10, Alt x0.3, Shift+Alt x100) | fight, developer mode | Game speed x3 while held, 1 on release (`UnitsDebugKillDestroy`) | merge: Game speed |
| Shift+click a portrait | fight, developer mode | Kills that unit | merge: Kill a unit |
| D+click a portrait | fight, developer mode | 1 physical damage | merge: Set a unit's health |
| F+click a portrait | fight, developer mode | The hidden container's `damageToDo` (0, as nothing sets it) | drop |
| Shift+M, Shift+N | every screen, developer mode | Next or previous language | merge: Language now |
| Shift+B | every screen, developer mode | `LocalizationComponent.DEBUG` | merge: Show text keys |
| Shift+click a greyed-out reply | map dialogs, every player | Takes the reply anyway | keep as the game has it (not ours to retire) |

Keys: 8 (1 keep, 6 merge, 1 drop).

Totals: title 37, atlas 16, hero room 11, arena 13, map 29, guild 12, map screens 8, fight 44, boss fights 41, every
screen 18, SRDebugger 7, keys 8: **244, of which 57 keep, 82 merge, 105 drop.**

## SRDebugger's hidden cheat container (`SROptionsDefaultContainer`, not shown anywhere)

About 100 members (54 properties, 47 methods). The game reads some of them (sound settings, option providers); the
FightDebugPanel calls four (`RestartRoom`, `KillAllEnemies`, `KillAllHeroes`, `HUDOnOff`). Worth keeping:

| Member | What it does | Verdict |
|---|---|---|
| `SkipFightCheat`, `SkipFightCheatAutoWin` | A fight node asks "Enter Fight?" and, if not, "Fight Result?" Win, Lose (or Leave), recorded as the run's `skipfight` choice (`MapFlow.ProcessNodeFight`); AutoWin wins at once | keep: **Skip fights** (it is kept in `UserSettings` today, so it would stay on across sessions: ours keeps it for the session) |
| `ChallengeCheats` | Shows the map's debug toolbar, the dice reroll button, flipping a resting die, and a challenge's result picker in dialogs | keep: **Pick challenge results** |
| `ReviveHeroes()` | Brings the party's dead back | keep: **Revive the party** (`Stage.instance.ReviveHeroes()`) |
| `PrintCombatLog()` | The fight's combat log in a window (`CombatLogGUI` from the `scenario` bundle) | keep: **Combat log** (check the window ships) |
| `LogBreadcrumbsL` | Logs each ability action as it runs | keep: **Log ability steps** (`AbilityActionDebugHelper.printBreadcrumbsOnExecute`) |
| `ShowFPS` | The FPS label | keep: **Show FPS** (`ProfilerFPSLabel`) |
| `showDebugHexas`, `showHexaItemPassableStatus` | Draws the fight's hexes and which are walkable | keep: **Show hexes** (read by `HexBoardViewComponent`) |
| `AddFame`, `AddLoot`, `AddFood`, `AddGems` (+5 each) | The run's currencies | merge: Gold, Gems, food and fame |
| `ReplaceQuest` with `replaceQuestCandidate` | The selected node's quest replaced, saved, the map again | merge: Put a quest on a node |
| `ForceHealthPercent`, `CheatPlayerLifeOnly`, `CheatEnemyLifeOnly` | Everyone's health to a share; 10,000 health for one side | merge: Set a unit's health |
| `UseNewAIForPlayers`, `LogAIThinking` | The AI plays the party; logs its thinking | merge: AI plays my side; Mod Studio's AI page |
| `UseFastForward`, `TimeScale` | Fast forward button; game speed | merge: Game speed |
| `Save()` | Saves | merge: Save now |
| `ClearSave()` | `File.Delete(persistentDataPath + "/savegame.json")`: a file the slots don't use | drop (**dangerous**: a raw delete of the wrong file) |
| `LoadSavegameExplorer`, `LoadSaveGameExplorerMap`, `LoadCharacterShowroom`, `LoadGridTestScene` | Load `SavegameExplorer`, `CharacterCleanup`, `HexGridTest` | drop (**the scenes aren't in the client**) |
| `UnloadEverything()` | Unloads every asset bundle and loads `KRLegendsMetaGame` | drop (**dangerous**) |
| Audio Setup (`IsSoundFXOn`, `SoundFXVolume`, `IsMusicOn`, `MusicVolume`, ...) | The player's sound settings (`OptionsModel`, `IngameOptionsUI` read them) | drop (the game's options; see E4 below) |
| The rest: RandomPeriodicSpawner, GRID, GRIDTEST, Dijkstra, Cinematics break, quest assignment strategy and party, IAP status, new map logic, variant, lifebar under 50%, ZZZ, ZZZZ paths and textures, FPS caps, vsync, shadows, z-blocker, FX preload, stats and distance logs, texture dumps, level PNGs, history screenshots | Ironhide's own tuning and capture | drop |

## Not in any scene of the client

Never reachable, so not counted, all drop: `CharactersShowroomDebugPanel` (SILHOUETTE, ANIMATIONS; its scene
`CharacterCleanup` isn't shipped), `GuildDebugPanelAdventure` and `AdventureMetagameManager.AddCheats` (STORE,
SORT, ZSORT; the old adventure metagame), and the dev scenes' controllers (`DialogTestSceneController`,
`ProjectileTestSceneController`, `SkillTooltipTesterController`, `ArabicFontTesterController`,
`NodeAssignerToolsController`, `HexGridTestController`). The client's scenes bundle holds only the title, splash,
atlas, metagame, map, map screens, fight, fight screens, both victory scenes and the transition.

## Dangerous

- **Steam achievements and leaderboards.** On the player's own profile, achievement progress goes to Steam as well
  (`PlatformServices.Progress`: only a Mod Studio test fight or test profile keeps it from Steam). So the base's
  Unlock Heroes, Unlock Adventures and the Achievements tab unlock real Steam achievements; CLOUD: DELETE ALL resets
  them all; Leaderboard Submit Score posts a fake score; and a cheated fight or arena run can earn achievements and
  scores too. Ours unlocks heroes through the roster (`HeroRosterManager.Unlock`), not achievements; adventures
  unlock only by achievements (the link's `unlock adventure` too: `AchievementManager.MarkComplete`), so the real
  answer is a "cheated" switch: once a cheat runs, achievements and scores stay on the profile only for the rest
  of the session (read by `PlatformServices.Progress`, as test profiles are). (E3 built the
  switch, on by default; E4 closed its leak into later sessions: "What E4 did".)
- **Wiping profiles.** Clear ALL deletes the current slot; the 30 slot tests overwrite or delete slots 1 to 3 and
  the cloud's copies; the container's `ClearSave` deletes a raw file. All dropped.
- **Scenes the client lacks.** TEST FONT, TEST FONT2, TEST PROJECTILE and the container's explorer, showroom and grid
  test loaders all load scenes that aren't shipped. All dropped.
- **LANG CHANGE** drops the metagame and loads the active scene again: in a fight or on the map the run's live state
  is gone (back to the last save). Ours changes the language in place.
- **Hidden gifts.** RECRUIT UNIT gives 100 promotion orbs a press, Prepare PARTY 2. Ours doesn't.
- **BOSS** throws on a map without a node named `boss`.
- **Run replays.** A bug report's run is replayed from its seed and choice log (`tools/replay-report.sh`). A cheat
  isn't in that log, so a cheated run's replay drifts from the cheat on; a spawned unit also uses up a unit id, which
  later fights depend on (why the link allows spawns only in test fights). Ours records each cheat as a run choice
  (`MetagameSession.RecordChoice("cheat", ...)`, as skip-fight already records `skipfight`), so a report says the
  run was cheated and where.
- **`Stage.TakeOverAICheat`** leaked player control into later fights before (2026-11-18); `StudioLinkControls.Reset`
  turns it off as each fight starts. Ours goes through the same reset.

## For E4 (retiring the base tools; done, see "What E4 did")

- `SROptionsDefaultContainer` must stay: it keeps the player's sound settings and is the provider behind
  `FightDebugOptions`, `FightViewOptions` and `MapDebugOptions`. Retire SRDebugger's shortcuts, trigger and options
  tab, not the container.
- `DebugPanelController.GetDebugPanel()` is also the coroutine host of `UserReportGenerator` (PostForm,
  NativeShareReport) and `QPAUserReport`, the target of `StageControllerComponent.HideDebugTools`, a layer
  `StudioLinkContext` reports (`developer`, `cheats`), and `PlayerSmokeTest` checks both switches. Each needs a new
  home or a guard before the `DebugPanel` prefab goes.
- Methods ours reuses that live inside the retired components move first: the map's `ToggleUIShown`
  (`MapDebugPanel`), the text outlines (`LocalizationDebugPanel.ShowLocaBounds`), and the cheat hit
  (`UnitsDebugKillDestroy.CheatHitExecution`, used by the container's kills).

## The first commands for ours

Grouped as the mock-up groups them. **JSON** marks the common cheats E2's command hook gives as JSON actions; the
others are a little C#. Many already exist in the Studio link (`docs/studio-link.md`), behind `notTestProfile` or
`notTestFight` guards; the link's handlers are the tested code, so their bodies move into shared helpers the link
and the menu both call, the menu without the test-profile guard (cheats may change real profiles). **Save** as above.

### This screen

| Command | Game call | Arguments and picker | Where | Save |
|---|---|---|---|---|
| Win the fight (JSON) | `FightControl.Current.Win()` (or the link's `BeatEnemies`, which plays the deaths) | | fight | run |
| Lose the fight (JSON) | `FightControl.Current.Lose()` | | fight | run |
| Restart the fight | `StudioLinkControls.StartAgain()` (Mod Studio's restart: a test fight from its first room; `LevelManager.RestartEncounter()`) | | fight | no |
| Skip this turn (JSON) | `FightControl.SkipTurn()` | | fight | no |
| Extra turn | `FightControl.GiveExtraTurns(unit, 1)` | fight unit (default: whose turn it is) | fight | no |
| Kill a unit | `FightControl.Kill(unit)` | fight unit | fight | run |
| Set a unit's health | `FightControl.SetHealth(unit, value)` | fight unit, number | fight | run |
| Give a modifier | `FightControl.ApplyModifier(unit, modifierId, turns)` (states such as STUNNED: `SetState`) | fight unit, modifier (`AbilitiesDefinitions.instance.ability_modifiers`), turns | fight | no |
| Give an ability (JSON; mock-up) | `FightControl.GiveAbility(unit, abilityId)` (the link's `unit giveAbility`) | fight unit, ability (`AbilitiesDefinitions.instance.abilities`) | fight | no |
| Make a unit use an ability | `unit.UseSkill(abilityId, new ActivityOptionsAttack { units = targets })` (as the boss tabs do) | fight unit, ability, target unit | fight | no |
| Spawn a unit (JSON; mock-up) | `FightControl.Spawn(definitionId, side, position, control)`; next to a unit: `StudioLinkControls.SpawnBeside` | unit (`UnityDefinitionsParser.instance.Definitions`), side (party, enemy, neutral), the hex last clicked (`InterfaceDataRepository.instance.PointSelected`) or beside the active unit | fight | run (see Run replays) |
| Control the enemies | `FightControl.SetControl(unit, UnitControl.Player)` on the enemy side (sets `Stage.TakeOverAICheat`) | toggle | fight | no |
| AI plays my side | the link's `aiPlaysPlayer` (`StudioLinkControls.SetAIPlaysPlayer`) | toggle | fight | no |
| Unlimited actions | the link's `unlimited` (`StudioLinkControls.Refresh` each frame: actions and cooldowns back) | toggle | fight | no |
| Play a fight cinematic | `EncounterLogic.GetCinematic(id)`, `queueCinematic = null`, `Stage.instance.Encounter.RunQueuedCinematic(cinematic)` | cinematic (`EncounterLogic.events.Keys`) | fight | no |
| Play an animation | `unit.View().PlayAnimation(name)` | fight unit, animation (`View().masterAnimationController.GetAnimationNames()`) | fight | no |
| Show hexes | the `showDebugHexas` option (`FightViewOptions.ShowDebugHexes`) | toggle | fight | no |
| Combat log | `SROptionsDefaultContainer.PrintCombatLog()` | | fight | no |
| Put a quest on a node | `MapManager.Flow.ReplaceQuest(node.questStatus, MapManager.GetMapQuestDefinition(id))` | node (`NewMapManagerComponent.map.nodes`, default the selected one), quest (`MapManager.GetAllQuestDefinitionIds()`) | map | run |
| Start a quest here | `CinematicMapHelper.EnqueueEphemeralQuest(id)`, `ReenterNode()` | quest | map | run |
| Fight the boss | the same with `Node("boss").questDefinition.id` | | map (with a boss node) | run |
| Replay this node | `MapLogicComponentNew.Reenter()` | | map, while it waits | run |
| Reveal the map (JSON) | `MapNode.RevealNode()` on each node (`MapManager.Flow.Graph`) | all, or one node | map | run |
| Open a shop | `UIBuffStorePanel.SetupStorePanel(new BuffStoreModelAdapter(store, PartySize), ...)`, `OpenWindow()` | shop (`BuffStoreAssetList` in `scenario`) | map | run |
| Restock the shop | `UIStorePanel.ReRoll()` | | map, a shop open | run |
| Offer these recruits | `UITeamManage.SetupUITeamManage(title, heroes, (before, after) => HeroManager.AfterRecruit(before, after))`, `OpenWindow()`; heroes from `HeroManager.CreateHero(id)` | units, 1 to 4 (legends and minions) | tavern (or map: opens it) | run |
| Choose the arena fight | `ArenaManager.SetupArena(ArenaDefinitionHelper.LoadData(combat))`, `quickPlay.RefreshView()` | category (`ArenaDefinitionHelper.Categories`), fight (`LoadCombatCandidates(category)`) | atlas, the arena open | profile |
| Replay today's arena | `ArenaManager.ClearPlayedDaily()` | | atlas | profile |
| Arena twists | `ArenaManager.ActiveDiversifiers` (add or remove) | twist (`ArenaDiversifiersConfig.diversifiers`) | atlas, arena fight | profile |

### The party

| Command | Game call | Arguments and picker | Where | Save |
|---|---|---|---|---|
| Heal the party (JSON) | map: `Hero.DoHeal(1000f)` on `HeroManager.GetAllHeroes()`; fight: `FightControl.SetHealth` and `SetArmor` to the maximum on the party (the link's `healAll`) | | map, fight | run |
| Refill the party (JSON) | `FightControl.SetActions(unit, actionsAvailableMax)`, `ResetCooldowns(unit)` (the link's `refill`) | | fight | no |
| Revive the party | `Stage.instance.ReviveHeroes()` (one unit: `FightControl.Revive`) | | fight | run |
| Clear injuries and stat changes | `Hero.ApplyStatOverrideLimited(stat, 100)` and `(stat, -100)` on the four map stats, `RemoveModifier` per `GetModifierCategories()`, `DoHeal(1000f)` | | map | run |
| Give or remove a map modifier | `Hero.AddModifier(id, duration, null)`, `RemoveModifier(instance)` | party hero, map modifier (`HeroManager.GetModifierDefinitions()`), steps | map | run |
| Change a hero's map stat | `Hero.ApplyStatOverride(stat, ±1)` | party hero, stat (`armor_max`, `baseDamage`, `walkSpeed`, `health_max`) | map | run |
| Put a unit in the party | the link's `run recruit` and `setParty` (`HeroManager.CreateHero`, `AddHero`, `UpdateMapHeroBar()`) | unit, slot (the link allows 3 heroes, Ironhide's button 4: settle on the game's `MostParty`) | map, tavern | run |
| Set a hero's level (JSON) | the link's `run setLevel` (`StudioLinkRun.SetLevel`, `HeroManager.ReplaceHero`); in a fight the link's `level` request | party hero, level, ability picks from level 2 | map, fight | run |

### The run and the map

| Command | Game call | Arguments and picker | Where | Save |
|---|---|---|---|---|
| Gold (JSON) | `GuildManager.SetLoot(value)` / `AddLoot(n)` | number | map | run |
| Gems, food and fame (JSON) | `AddGems`, `SetFood`, `AddFame` | numbers | map | run |
| Promotion orbs (JSON) | `GuildManager.GainXP(XpPerStar * n)` | number of orbs | map | run |
| Give or take an item | `InventoryManager.AddItem(id)` (when `HasRoom`), `ConsumeInventoryItem(id)`, `UIInventoryPanel.Refresh` | item (`InventoryManager.GetAllItemDefinitions()`), how many | map | run |
| Upgrade levels | `Player.UpgradeManager.SetCategoryLevel(i, level, inRun: true)` | six numbers 0 to 5 | map | run |
| Random events every step | `GameManager.LoadedAdventureConfig.emergentInterruptChance = 1f` | toggle | map | no |
| Skip fights | `SkipFightCheat`, `SkipFightCheatAutoWin` (`MapDebugOptions`) | toggle: ask, or always win | map | run |
| Pick challenge results | `ChallengeCheats` (`MapDebugOptions`) | toggle | map | run |
| Win the run, Lose the run (JSON) | `MapManager.RegisterFightResult(FightResult.WIN / LOSE)`, `TransitionToNextScene("scenes", SceneDB.GetScene("victory"))` | | map | run, profile |
| Switch region | `GameManager.CurrentAdventure = id`, `MapManager.ClearQuestStatuses()`, `SaveGameManager.Save()`, `LoadMapSceneFromCinematic()` | region (`GameManager.LoadedAssignerConfig.adventures`) | map | saves now |
| Restart the run | `MapLogicComponentNew.RestartCleanSave()` | | map | saves now |
| End the run | `SaveGameManager.DeleteRun()`, the atlas again | | atlas | saves now |

### The profile

| Command | Game call | Arguments and picker | Where | Save |
|---|---|---|---|---|
| Unlock every hero | `HeroRosterManager.Unlock(id)` on `HeroIds()` | | atlas, map | profile |
| Lock or unlock a hero | `HeroRosterManager.Lock(id)` / `Unlock(id)` (the link's `unlock hero`) | hero (`HeroRosterManager.HeroIds()`) | atlas, map | profile |
| Unlock every adventure | the link's `unlock adventure` (its unlock achievement and its gates won: `StudioLinkRun.Won`) | | atlas, map | profile (Steam, unless the cheated switch) |
| Hero roster XP | `HeroRosterManager.GainXP(id, n)` (negative takes it away) | hero, number | atlas, map | profile |
| Max every hero's rank | `GainXP(id, 1073741823)` on the unlocked heroes | | atlas, map | profile |
| Difficulty | `Player.AdventureManager.SelectedAdventureDifficulty` | choice (`AdventureDifficulty`) | atlas | profile |
| Complete or reset an achievement | `IncrementProgress(id, i, 99999)` on each counter; `status = Uncompleted`, `ClearCurrents()`, `IncrementProgress(id, 0)` | achievement (`AchievementDefinitionConfig.achievements`) | atlas, map | profile (never Steam: see Dangerous) |
| Save now | `SaveGameManager.Save()` | | atlas, map | saves now |

### The game

| Command | Game call | Arguments and picker | Where | Save |
|---|---|---|---|---|
| Game speed (JSON; mock-up) | `Time.timeScale` (as the link's `speed`, 0.25 to 4, back to 1 as a fight starts or ends: `StudioLinkControls.Reset`) | slider | any | no |
| Hide the HUD (mock-up) | fight: `SROptionsDefaultContainer.HUDOnOff()` (`CanvasHUDBars`, `ScreenHUD`); map: `MapDebugPanel.ToggleUIShown()` moved to a shared helper; and our own HUD lines (`HudWidgets`) | toggle | map, fight | no |
| Reload mods (mock-up) | `DeveloperMode.ReloadMods()` (`LiveReload.Reload`, as F5) | | any | no |
| Problems (mock-up) | `DeveloperErrors.Gather()`, shown in the menu (developer mode's F8 list, `UIDeveloperOverlay`, exists only with `-dev`) | | any | no |
| Console | `SRDebug.Instance.ShowDebugPanel(DefaultTabs.Console)` (as F7) | | any | no |
| Saves off | `SaveGameManager.disableFileAccess` (achievements still reach Steam unless the cheated switch above) | toggle | any | no |
| Language now | `LocalizationManager.instance.Load(code)`, `Util.MegaBroadcastMessage("RefreshLocalization")` | language (`LocalizationManager.instance.availableLanguages`) | any | no |
| Show text keys, Show missing text, Show ability text parts | `LocalizationManager.DEBUG_FULL` (with `LocalizationComponent.DEBUG`), `DEBUG_HIGHLIGHT_MISSING`, `DEBUG_SKILL_TOOLTIP_SHOW_PARTS`, then the refresh broadcast | toggles | any | no |
| Outline text boxes | `LocalizationDebugPanel.ShowLocaBounds()` moved to a helper | toggle | any | no |
| Show FPS | `ProfilerFPSLabel.enabled` | toggle | any | no |
| Log ability steps | `AbilityActionDebugHelper.printBreadcrumbsOnExecute` | toggle | any | no |

### The mock-up's commands the base lacks

- **Spawn a unit**: the base's SPAWN only adds enemies, AI-played, on the clicked hex. Ours picks the side and who
  plays it, through `FightControl.Spawn` (the link's `spawn`), and records the cheat (unit ids).
- **Give an ability**: not in the base. `FightControl.GiveAbility` in a fight. On the map a hero's abilities come
  from its picks, so there it is **Set a hero's level** with picks.
- **Game speed**: the base has x1.3 steps and a held Space. Ours is one slider on `Time.timeScale`, put back to 1 as
  each fight starts or ends.
- **Hide the HUD**: the base has two, one per screen (and Shift+H). Ours is one toggle on both screens.
- **Reload mods**: the base's RELOAD SKILLS reloads only abilities in a fight. Ours is `DeveloperMode.ReloadMods`,
  as F5 does, for players too.
- **Problems**: not in the base. Ours lists `DeveloperErrors.Gather()` in the menu, so players without `-dev` see
  them.

Also ready in the link, not in the base: next room, pause and step a turn (`fightcontrol`), go to a node (`goto
node`), the next tavern offering a given hero (`RecruitOffers.Try`), snapshots of a run.

### The pickers they need

Fight units (`FightControl.Units`, alive), party heroes (`HeroManager.GetAllHeroes()`), roster heroes
(`HeroRosterManager.HeroIds()`), units (`UnityDefinitionsParser.instance.Definitions`, filtered by tag for
recruits), abilities (`AbilitiesDefinitions.instance.abilities`), fight modifiers (`ability_modifiers`), map
modifiers (`HeroManager.GetModifierDefinitions()`), nodes (`NewMapManagerComponent.map.nodes`), quests
(`MapManager.GetAllQuestDefinitionIds()`), regions (`LoadedAssignerConfig.adventures`), items
(`InventoryManager.GetAllItemDefinitions()`), shops (`BuffStoreAssetList`), achievements
(`AchievementDefinitionConfig.achievements`), cinematics (`EncounterLogic.events.Keys`), animations (a unit's
`GetAnimationNames()`), languages, arena fights and twists.
