using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The whole program against the real game, end to end (-capture DIR -capture-game-e2e, the game started with -dev, -mods the folder -capture-mods names and -studio-port the program's): the Game button at the title, the atlas and a fight; a hero made on the workbench and sent live; the throwaway test profile (on its atlas the unlock reveal waiting for a click, Show in game's Close it and show); Try in game for an atlas of the mod's own (sent live unsaved, its page shown, a polaroid moved live, its first adventure won and the next polaroid's unlock seen in the reveal, the game's check); Go to an adventure (what waits for a click given with the Game button's Click through), the run followed (runStarted, nodeReached, its map for the map screen) and the run's gold set; a saved Play test setup played (a level and a pick); the fight's controls (pause, step, a unit's health, the AI playing the player's side with its moves worded in the feed, heal, win: the result said from fightEnded, the victory sign clicked through) and its actions; a stat changed live reaching the hero in the fight; Try in game (a quick test fight with a new ability, then aimed and cast on the player's turn; the won fight's answer gone in it); Go to the atlas and Show in game opening the roster on the hero; each a picture (the game's own beside some, through screenshot) and a STUDIO_E2E line, a step not done in time a STUDIO_E2E_FAILED.</summary>
	public static class GameEndToEnd
	{
		/// <summary>The command-line option that runs these steps (and only these).</summary>
		public const string Option = "-capture-game-e2e";

		/// <summary>How long one step with the game may take, in seconds.</summary>
		public const float StepSeconds = 150f;

		/// <summary>The saved Play test setup the steps play.</summary>
		public const string SetupName = "E2E caves";

		/// <summary>The seed the steps' adventure and play test use.</summary>
		public const int Seed = 4242;

		/// <summary>Runs the steps in a mod made in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			GameLink link = app.Link;
			LiveChanges live = app.Live;
			PlayTestOpening.Open = PlayTestDialog.Open;
			StudioMod mod = StudioMods.Read(Path.Combine(mods, "e2e-raiders")) ?? StudioMods.Create(mods, "e2e-raiders", "E2E Raiders");
			link.Start();
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			bool ok = false;
			yield return Until(() => link.Connected && link.SendsContext && link.Context.Place == GameState.Title, r => ok = r);
			if (!Step(ok, "connected at the title (" + link.State.Game + " " + link.State.Version + ", reading " + link.State.ModsFolder + "); the Game button: " + Button(app), failures))
			{
				link.Stop();
				yield break;
			}
			yield return Shot(folder, "e01-title", failures);
			GamePanel panel = GamePanel.Of(app);
			panel.Open();
			yield return Frames(3);
			yield return Shot(folder, "e02-panel-title", failures);
			panel.Close();

			GameReply reloaded = null;
			link.Reload(r => reloaded = r);
			yield return Until(() => reloaded != null && link.Context.Place == GameState.Title, r => ok = r);
			Step(ok && reloaded.Ok, "the game read the mods again, the new mod with them" + Why(reloaded), failures);

			int answers = live.Answers;
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ana);
			app.Show(page);
			yield return Until(() => live.Answers > answers && live.StatusOf(mod.Root).State != LiveState.Sending, r => ok = r);
			Step(ok, "a new hero on the workbench sent live: " + Live(live, mod.Root), failures);
			string heroId = ana.Draft.UniqueId ?? ana.Draft.Id;
			string anaUnit = ana.Draft.Levels[0].UnitId;

			ProfilesDialog.Open(app);
			yield return Frames(3);
			yield return Shot(folder, "e03-profiles", failures);
			GameReply used = null;
			link.UseThrowawayProfile(r => used = r);
			yield return Until(() => used != null && (!used.Ok || (link.Context.Place == GameState.Atlas && link.RunSetup.Profile.Kind == ProfileKinds.Throwaway)), r => ok = r);
			app.CloseDialog();
			app.Show(page);
			yield return Frames(3);
			Step(ok && used.Ok, "the throwaway test profile in use, at the atlas" + Why(used) + "; the Game button: " + Button(app), failures);
			yield return Shot(folder, "e04-atlas-throwaway", failures);

			ShowInGameButton show = app.GetComponentsInChildren<ShowInGameButton>().FirstOrDefault(b => b.Note == null);
			yield return ShowInTheRoster(app, link, show, heroId, folder, "e05", failures);
			yield return TheAtlas(app, link, live, mod, folder, failures);
			app.Show(page);
			yield return Frames(3);

			GoToDialog.Open(app);
			yield return Frames(3);
			yield return Shot(folder, "e06-goto", failures);
			string adventure = StudioContent.Load(mods).Catalogue.Adventures.Where(a => !a.tutorial && a.mod == null).Select(a => a.id).FirstOrDefault();
			GameReply went = null;
			link.StartAdventure(adventure, Seed, null, r => went = r);
			yield return Skipping(app, link, () => went != null && (!went.Ok || (link.Context.Place == GameState.Map && link.Context.Waiting == null && link.Context.Map?.Waiting == true)), r => ok = r);
			app.CloseDialog();
			yield return Settle(2f);
			Step(ok && went.Ok, "Go to: a run of " + adventure + " with seed " + Seed + Why(went) + ", its comic and book clicked through with the Game button's Click through, the map " + (link.Context.Map?.Waiting == true ? "waiting for the player" : "showing " + string.Join(", ", link.Context.Layers.Where(l => l.Kind != GameLayerKinds.Window).Select(l => l.Kind + " " + (l.Name ?? l.Class)))) + "; the Game button: " + Button(app), failures);
			yield return Settle(1f);
			yield return Shot(folder, "e07-map", failures);
			yield return GameShot(link, folder, "e07-game-map", failures);
			RunEvent started = link.RunEvents.LastOrDefault(e => e.Kind == RunEventKinds.Started);
			RunEvent reached = link.RunEvents.LastOrDefault(e => e.Kind == RunEventKinds.Reached);
			Step(started != null && started.Adventure == adventure && started.Seed == Seed.ToString(System.Globalization.CultureInfo.InvariantCulture), "the run followed: runStarted " + (started == null ? "none" : started.Adventure + " seed " + started.Seed + " at " + started.Node) + ", nodeReached " + (reached == null ? "none" : reached.Node + " (" + reached.Quest + (reached.Plays ? ", plays" : "") + ")") + "; the Game panel says \"" + GameWords.RunEvent(started) + "\"", failures);
			RunFollow follow = RunFollow.Of(link);
			System.Action drawn = () => { };
			follow.Changed += drawn;
			yield return Until(() => follow.Map != null, r => ok = r);
			Step(ok && follow.Map.Adventure == adventure && follow.Map.Nodes.Count > 0 && follow.Map.Party != null, "the run's map for the map screen (RunFollow, map): " + (follow.Map == null ? "none" + Why(follow.Refused) : follow.Map.Nodes.Count + " nodes, " + follow.Map.Roads.Count + " roads, the party on " + follow.Map.Party + ", start " + follow.Map.Start + ", boss " + follow.Map.Boss), failures);
			follow.Changed -= drawn;
			panel.Open();
			yield return Frames(3);
			yield return Shot(folder, "e07-panel-run", failures);
			panel.Close();

			GameReply gold = null;
			link.SetRunAmount("setGold", 999, r => gold = r);
			yield return Until(() => gold != null && (!gold.Ok || link.Context.Run?.Gold == 999), r => ok = r);
			RunDialog.Open(app);
			yield return Frames(3);
			Step(ok && gold.Ok, "Run: gold set to 999" + Why(gold) + " (the context says " + link.Context.Run?.Gold + ")", failures);
			yield return Shot(folder, "e08-run-gold", failures);
			app.CloseDialog();

			GameReply titled = null;
			link.GoToTitle(r => titled = r);
			yield return Skipping(app, link, () => titled != null && (!titled.Ok || link.Context.Place == GameState.Title), r => ok = r);
			Step(ok && titled.Ok, "Go to: the title (the play test starts from there)" + Why(titled) + "; the Game button: " + Button(app), failures);
			yield return Settle(6f);

			PlayTestDialog.Open(app);
			PlayTestDialog dialog = PlayTestDialog.Last;
			PlayTestMember gerald = new PlayTestMember { Unit = PlayTestChoices.DefaultHero, Level = 2 };
			string pick = dialog.Choices.Unit(gerald.Unit)?.ChoicesAt(2).Skip(1).FirstOrDefault()?.Id ?? dialog.Choices.Unit(gerald.Unit)?.ChoicesAt(2).FirstOrDefault()?.Id;
			gerald.Pick(2, pick);
			PlayTestSetup setup = new PlayTestSetup { Name = SetupName, Encounter = PlayTestChoices.DefaultEncounter, Seed = Seed, Party = { gerald, new PlayTestMember { Unit = anaUnit } } };
			PlayTestSetups.Save(setup);
			dialog.Load(SetupName);
			PlayTestDialog.Show(app, dialog);
			yield return Frames(3);
			yield return Shot(folder, "e09-playtest-saved", failures);
			int setupIndex = PlayTestSetups.All().FindIndex(s => s.Name == SetupName);
			ThemedButton playSaved = setupIndex >= 0 && setupIndex < dialog.SetupPlayButtons.Count ? dialog.SetupPlayButtons[setupIndex] : dialog.PlayButton;
			Debug.Log("STUDIO_E2E Play test: " + setup.Encounter + ", Gerald at level 2 with " + (pick ?? "no pick") + " at level 2, " + anaUnit + ", seed " + Seed + "; played from its saved setup's Play");
			playSaved.onClick.Invoke();
			string waiting = StudioText.Get("playtest.waiting", ("seconds", PlayTestDialog.WaitSeconds));
			yield return Until(() => dialog.UsedSeed.HasValue || (dialog.Said.Length > 0 && dialog.Said != waiting), r => ok = r);
			Step(ok && dialog.UsedSeed.HasValue, "the play test started: \"" + dialog.Said + "\"", failures);
			yield return Shot(folder, "e10-playtest-started", failures);
			app.CloseDialog();
			yield return Skipping(app, link, () => Fighting(link) && link.Context.Chosen?.TurnUnit != null, r => ok = r);
			FightContext fight = link.Context.Fight;
			Step(ok, "in the fight: " + (fight == null ? "none" : fight.Encounter + ", seed " + fight.Seed + ", units " + string.Join(", ", fight.Units.Select(u => u.Def + "#" + u.Unit))) + "; the Game button: " + Button(app), failures);
			yield return Shot(folder, "e11-fight-button", failures);
			yield return GameShot(link, folder, "e11-game-fight", failures);

			panel.Open();
			yield return Frames(3);
			yield return Shot(folder, "e12-panel-fight", failures);
			yield return Press(app, panel, StudioText.Get("game.controls.pause"), () => link.Context.Fight != null && link.Context.Fight.Paused, "paused", failures);
			yield return Frames(3);
			yield return Shot(folder, "e13-paused", failures);
			string turnBefore = link.Context.Chosen?.TurnUnit;
			int actionsBefore = link.Actions.Count;
			yield return Press(app, panel, StudioText.Get("game.controls.step"), () => link.Context.Fight != null && link.Context.Fight.Paused && (link.Context.Chosen?.TurnUnit != turnBefore || link.Actions.Count > actionsBefore), "stepped to the next turn (" + turnBefore + " to " + link.Context.Chosen?.TurnUnit + ")", failures);
			yield return Press(app, panel, StudioText.Get("game.controls.go_on"), () => link.Context.Fight != null && !link.Context.Fight.Paused, "going on again", failures);

			FightUnit enemy = link.Context.Fight?.Units.FirstOrDefault(u => u.Side == FightSides.Enemy && !u.Defeated);
			if (Step(enemy != null, "an enemy to change: " + (enemy == null ? "none" : enemy.Def + "#" + enemy.Unit + " health " + enemy.Health), failures))
			{
				int before = enemy.Health;
				panel.Expand(enemy.Unit);
				yield return Frames(3);
				ThemedButton less = RowButton(app, StudioText.Get("game.unit.health_label"), StudioText.Get("game.unit.less"));
				less?.onClick.Invoke();
				yield return Until(() => link.Context.Fight?.Unit(enemy.Unit)?.Health < before, r => ok = r);
				Step(ok && less != null, "the unit card's health − : " + enemy.Def + " " + before + " to " + link.Context.Fight?.Unit(enemy.Unit)?.Health + " (\"" + panel.Answer + "\")", failures);
				yield return Frames(3);
				yield return Shot(folder, "e14-unit-card", failures);
				panel.Expand(enemy.Unit);
			}
			panel.Close();

			FightUnit anaInFight = link.Context.Fight?.Units.FirstOrDefault(u => ana.Is(u.Def));
			if (Step(anaInFight != null, "the workbench's hero in the fight: " + (anaInFight == null ? "no" : anaInFight.Def + "#" + anaInFight.Unit + " health " + anaInFight.Health + "/" + anaInFight.HealthMax), failures))
			{
				int most = anaInFight.HealthMax;
				app.Show(page);
				answers = live.Answers;
				page.StepStat(CharacterStats.Health, 3);
				yield return Until(() => live.Answers > answers && live.StatusOf(mod.Root).State != LiveState.Sending && link.Context.Fight?.Unit(anaInFight.Unit)?.HealthMax > most, r => ok = r);
				GameRefresh refresh = live.StatusOf(mod.Root).Refresh;
				Step(ok && refresh != null && refresh.Fight.Count > 0, "a live change reached the fight: health most " + most + " to " + link.Context.Fight?.Unit(anaInFight.Unit)?.HealthMax + "; " + Live(live, mod.Root), failures);
				yield return Frames(3);
				yield return Shot(folder, "e15-live-in-fight", failures);
			}

			panel.Open();
			yield return Frames(3);
			string aiLabel = StudioText.Get("game.controls.switch_off", ("what", StudioText.Get("game.controls.ai_plays")));
			yield return Press(app, panel, aiLabel, () => link.Context.Fight != null && link.Context.Fight.AiPlaysPlayer, "the AI plays the player's side", failures);
			yield return Settle(4f);
			yield return Until(() => link.Actions.Any(a => a.Kind == GameActionKinds.Moved), r => ok = r);
			string[] moves = Feed(link).Where(l => l.kind == GameActionKinds.Moved && l.words != null).Select(l => l.words).ToArray();
			Step(ok && moves.Length > 0 && moves.All(m => !System.Text.RegularExpressions.Regex.IsMatch(m, "\\d+#|\\bunit \\d+")), "the feed words the moves: " + string.Join(" | ", moves.Take(6)), failures);
			yield return Shot(folder, "e16-ai-plays", failures);
			yield return Press(app, panel, StudioText.Get("game.controls.switch_on", ("what", StudioText.Get("game.controls.ai_plays"))), () => link.Context.Fight != null && !link.Context.Fight.AiPlaysPlayer, "the player's side back to the player", failures);
			yield return Press(app, panel, StudioText.Get("game.controls.heal_all"), () => panel.Answer.Length > 0 && !panel.Answer.StartsWith(StudioText.Get("game.controls.asking", ("what", StudioText.Get("game.controls.heal_all"))), StringComparison.Ordinal), "healed all", failures);
			Step(!panel.AnswerProblem, "heal all answered: \"" + panel.Answer + "\"", failures);
			int wonFight = link.FightNumber;
			yield return Press(app, panel, StudioText.Get("game.controls.win"), () => true, "asked", failures);
			yield return Until(() => link.LastEnd != null && link.LastEnd.Fight == wonFight && !panel.Answer.StartsWith(StudioText.Get("game.controls.win"), StringComparison.Ordinal), r => ok = r);
			Step(ok && link.LastEnd.Result == "victory" && panel.Answer == StudioText.Get("game.controls.ended_won"), "fightEnded said " + link.LastEnd?.Result + " before the closing cinematic; the fight controls say \"" + panel.Answer + "\"; the context's result " + link.Context.Fight?.Result, failures);
			yield return Until(() => link.Context.Waiting != null || link.Context.Place == GameState.AfterFight, r => ok = r);
			Debug.Log("STUDIO_E2E after Win: place " + link.Context.Place + ", result " + link.Context.Fight?.Result + ", layers " + string.Join(", ", link.Context.Layers.Select(l => l.Kind + ":" + l.Class + (l.WaitsForClick ? " waiting" : ""))) + "; the Game button: " + Button(app));
			yield return Frames(3);
			yield return Shot(folder, "e17-won-waiting", failures);
			yield return GameShot(link, folder, "e17-game-won-waiting", failures);
			ThemedButton through = ClickThroughButton(app);
			bool offered = through != null;
			Step(offered || link.Context.Place == GameState.AfterFight, "the Game panel offers Click through for " + (link.Context.Waiting == null ? "nothing" : GameClicks.Words(link.Context, link.Context.Waiting)), failures);
			if (offered)
			{
				through.onClick.Invoke();
			}
			yield return Skipping(app, link, () => link.Context.Waiting == null && (link.Context.Place == GameState.AfterFight || link.Context.Fight?.Result == "victory"), r => ok = r);
			Step(ok, "won: the end reached, the victory sign clicked through (\"" + panel.Answer + "\"); place " + link.Context.Place + ", result " + link.Context.Fight?.Result + "; the Game button: " + Button(app), failures);
			yield return Settle(2f);
			yield return Shot(folder, "e17-won", failures);
			yield return GameShot(link, folder, "e17-game-won", failures);
			Debug.Log("STUDIO_E2E the fight's actions (" + link.Actions.Count + "): " + string.Join(" | ", Feed(link).Skip(Math.Max(0, Feed(link).Count - 12)).Select(l => l.words ?? l.kind)));
			panel.Close();

			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => { });
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, r => ok = r);
			ThemedButton shoot = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Kind" && b.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(t => t.text == Lokr.Studio.Abilities.AbilityWords.KindLabel(Lokr.Studio.Abilities.AbilityKind.Shoot)));
			if (shoot != null)
			{
				shoot.onClick.Invoke();
			}
			else
			{
				app.CloseDialog();
			}
			yield return Frames(2);
			screen.Editor.SetName("E2E Bolt");
			yield return Frames(3);
			ShowInGameButton tryIt = app.GetComponentsInChildren<ShowInGameButton>().FirstOrDefault(b => b.Note != null);
			yield return Until(() => tryIt != null && tryIt.Offer != null && tryIt.Offer.Kind == ShowOfferKind.QuickFight, r => ok = r);
			Step(ok, "Try in game offers a quick test fight: " + tryIt?.Offer?.Note, failures);
			yield return Shot(folder, "e18-try-offer", failures);
			if (ok)
			{
				tryIt.Click();
				yield return Until(() => !tryIt.IsAsking, r => ok = r);
				Step(ok && !tryIt.SaidProblem, "Try in game's quick test fight (" + screen.Editor.GameId + " sent live, unsaved: " + screen.Editor.IsNew + "): \"" + tryIt.Said + "\"", failures);
				yield return Skipping(app, link, () => tryIt.Offer != null && tryIt.Offer.Kind == ShowOfferKind.Aim, r => ok = r);
				Step(ok, "on the player's turn Try in game aims: " + tryIt.Offer?.Note + " (turn " + link.Context.Chosen?.TurnUnit + ", input " + link.Context.Chosen?.Input + ")", failures);
				if (ok)
				{
					tryIt.Click();
					yield return Until(() => !tryIt.IsAsking, r => ok = r);
					Step(ok && !tryIt.SaidProblem && tryIt.Offer.Kind == ShowOfferKind.Cast, "aimed: \"" + tryIt.Said + "\" (the game aims " + link.Context.Chosen?.AimAbility + " at " + link.Context.Chosen?.AimUnit + ")", failures);
					yield return Settle(1f);
					yield return Shot(folder, "e19-aimed", failures);
					yield return GameShot(link, folder, "e19-game-aimed", failures);
					int before = link.Actions.Count(a => a.Kind == GameActionKinds.AbilityUsed && a.Ability == screen.Editor.GameId);
					tryIt.Click();
					yield return Until(() => !tryIt.IsAsking, r => ok = r);
					string cast = tryIt.Said;
					bool castRefused = tryIt.SaidProblem;
					yield return Frames(2);
					yield return Shot(folder, "e20-cast", failures);
					yield return Until(() => link.Actions.Count(a => a.Kind == GameActionKinds.AbilityUsed && a.Ability == screen.Editor.GameId) > before, r => ok = r);
					Step(ok && !castRefused, "cast: \"" + cast + "\"; the game's action: " + (link.Actions.LastOrDefault(a => a.Kind == GameActionKinds.AbilityUsed) == null ? "none" : GameWords.Action(link.Actions.Last(a => a.Kind == GameActionKinds.AbilityUsed), link.Context)), failures);
					yield return Settle(1.5f);
					yield return GameShot(link, folder, "e20-game-cast", failures);
				}
			}
			panel.Open();
			yield return Frames(3);
			Step(link.FightNumber > wonFight && !panel.Answer.StartsWith(StudioText.Get("game.controls.win"), StringComparison.Ordinal) && panel.Answer != StudioText.Get("game.controls.ended_won"), "in the next fight the won fight's answer is gone (the controls say \"" + panel.Answer + "\")", failures);
			Step(link.Actions.Count > 0, "the action feed: " + link.Actions.Count + " actions, the last: " + string.Join(" | ", Feed(link).Skip(Math.Max(0, Feed(link).Count - 6)).Select(l => l.words ?? l.kind)), failures);
			yield return Shot(folder, "e21-feed", failures);
			panel.Close();

			GameReply left = null;
			link.Send("leave", null, r => left = r);
			yield return Until(() => left != null && (!left.Ok || link.Context.Place == GameState.Title), r => ok = r);
			Step(ok && left.Ok, "the test fight left for the title" + Why(left), failures);
			GameReply atlas = null;
			link.GoToAtlas(r => atlas = r);
			yield return Skipping(app, link, () => atlas != null && (!atlas.Ok || link.Context.Place == GameState.Atlas), r => ok = r);
			Step(ok && atlas.Ok, "Go to: the atlas" + Why(atlas) + "; the Game button: " + Button(app), failures);
			app.Show(page);
			yield return Settle(3f);
			show = app.GetComponentsInChildren<ShowInGameButton>().FirstOrDefault(b => b.Note == null);
			yield return ShowInTheRoster(app, link, show, heroId, folder, "e22", failures);
			GameReply own = null;
			link.UseGameProfile(r => own = r);
			yield return Until(() => own != null, r => ok = r);
			Step(ok && own.Ok, "back on the game's own profile" + Why(own), failures);
			link.Stop();
		}

		/// <summary>Try in game for an atlas of the mod's own (two of the game's adventures, the second unlocked by winning the first): made on the atlas screen and sent live unsaved, Show it in the game (its page shown), a polaroid moved live (dropped, the game's atlas drawn again), saved, its first adventure won in the game (the atlas opened again, the reveal showing the second unlocking, clicked through, the page shown again), the game's check of it; pictures of the program and the game's own.</summary>
		private static IEnumerator TheAtlas(StudioApp app, GameLink link, LiveChanges live, StudioMod mod, string folder, Action<int> failures)
		{
			bool ok = false;
			Lokr.Studio.Adventures.AtlasDraft draft = Lokr.Studio.Adventures.AtlasDraft.New(mod.Root, AtlasId, false, "E2E Isles");
			draft.Add(FirstAdventure, new Vector2(-2f, 0f), FirstAdventure);
			draft.Add(NextAdventure, new Vector2(2f, 0.5f), NextAdventure);
			draft.SetUnlockedBy(NextAdventure, FirstAdventure);
			draft.FitBounds();
			AtlasScreen screen = new AtlasScreen(draft);
			int answers = live.Answers;
			app.Show(screen);
			yield return Until(() => live.Answers > answers && live.StatusOf(mod.Root).State != LiveState.Sending, r => ok = r);
			Step(ok, "a new atlas of the mod's own on the atlas screen, sent live unsaved: " + Live(live, mod.Root), failures);
			yield return Frames(3);
			yield return Shot(folder, "e23-atlas-screen", failures);
			AtlasTryDialog dialog = screen.TryInGame();
			yield return Frames(3);
			yield return Shot(folder, "e24-atlas-try", failures);
			Lokr.Studio.Adventures.AtlasTry tryer = dialog.Try;
			tryer.Show();
			yield return Until(() => !tryer.Busy, r => ok = r);
			yield return Until(() => link.Context.Atlas?.Page == AtlasId, r => ok = r && !tryer.LastProblem);
			Step(ok, "Show it in the game: \"" + tryer.Last + "\"; the game's atlas shows " + link.Context.Atlas?.Page + " of " + string.Join(", ", link.Context.Atlas?.Pages ?? new string[0]), failures);
			yield return Settle(2f);
			yield return Shot(folder, "e24-atlas-shown", failures);
			yield return GameShot(link, folder, "e24-game-atlas-page", failures);
			app.CloseDialog();
			yield return Frames(2);
			answers = live.Answers;
			GameRefresh drawn = null;
			Action<GameRefresh> heard = refresh =>
			{
				if (refresh.Screens.Contains("atlas"))
				{
					drawn = refresh;
				}
			};
			link.Refreshed += heard;
			draft.Move(NextAdventure, new Vector2(1f, -1f));
			yield return Until(() => live.Answers > answers && live.StatusOf(mod.Root).State != LiveState.Sending, r => ok = r);
			LiveStatus moved = live.StatusOf(mod.Root);
			bool now = moved.Refresh != null && moved.Refresh.Screens.Contains("atlas");
			if (!now)
			{
				yield return Until(() => drawn != null, r => ok = r);
			}
			link.Refreshed -= heard;
			Step(ok && (now || drawn != null), "a polaroid moved on the board went live once, at its drop: " + Live(live, mod.Root) + (now ? " (drawn at once)" : drawn != null ? " (drawn later at rest: refreshed later)" : " (not drawn)"), failures);
			yield return Settle(2f);
			yield return Shot(folder, "e25-moved", failures);
			yield return GameShot(link, folder, "e25-game-moved", failures);
			Step(screen.Save() == null, "the atlas saved into the mod: " + Live(live, mod.Root), failures);
			yield return Until(() => live.StatusOf(mod.Root).State != LiveState.Sending, r => ok = r);
			dialog = screen.TryInGame();
			dialog.ShowSection(AtlasTryDialog.WinsSection);
			yield return Frames(3);
			yield return Shot(folder, "e26-atlas-wins", failures);
			tryer.Win(FirstAdventure, true);
			yield return Until(() => link.Context.Waiting != null && link.Context.Waiting.Unlocks && link.Context.Waiting.Adventures.Count > 0 || !tryer.Busy && tryer.LastProblem, r => ok = r);
			GameLayer reveal = link.Context.Waiting;
			Step(ok && reveal != null && reveal.Adventures.Contains(NextAdventure), "won " + FirstAdventure + " in the game: the atlas opened again, its reveal shows " + (reveal == null ? "nothing" : string.Join(", ", reveal.Adventures)) + " (\"" + tryer.Last + "\")", failures);
			yield return Settle(2f);
			yield return Shot(folder, "e27-atlas-reveal", failures);
			yield return GameShot(link, folder, "e27-game-reveal", failures);
			ThemedButton through = ClickThroughButton(app);
			if (through != null)
			{
				through.onClick.Invoke();
			}
			else
			{
				link.ClickThrough(null);
			}
			yield return Until(() => !tryer.Busy, r => ok = r);
			Step(ok && !tryer.LastProblem && link.Context.Atlas?.Page == AtlasId, "clicked through; then the atlas's page shown again with " + NextAdventure + " unlocked: \"" + tryer.Last + "\" (the page " + link.Context.Atlas?.Page + ")", failures);
			yield return Settle(3f);
			yield return Shot(folder, "e28-atlas-unlocked", failures);
			yield return GameShot(link, folder, "e28-game-unlocked", failures);
			dialog.ShowSection(AtlasTryDialog.CheckSection);
			tryer.Check();
			yield return Until(() => !tryer.Busy, r => ok = r);
			Step(ok && tryer.Checked != null, "the game's check of the atlas: \"" + tryer.Last + "\"" + (tryer.Checked == null ? "" : " (" + string.Join(" | ", tryer.Checked.Findings.Select(f => f.Severity + ": " + f.Message)) + ")"), failures);
			yield return Frames(3);
			yield return Shot(folder, "e29-atlas-check", failures);
			app.CloseDialog();
		}

		/// <summary>The id of the atlas the steps make.</summary>
		public const string AtlasId = "e2eIsles";

		/// <summary>The first polaroid's adventure (the game's, open on a fresh test profile).</summary>
		public const string FirstAdventure = "forest";

		/// <summary>The second polaroid's adventure, unlocked by winning the first.</summary>
		public const string NextAdventure = "mountain";

		/// <summary>Show in game on the workbench at the atlas: offered the roster, clicked, the game's answer and the roster's hero in its context; a picture of the program and the game's own (named by the step's prefix).</summary>
		private static IEnumerator ShowInTheRoster(StudioApp app, GameLink link, ShowInGameButton show, string heroId, string folder, string prefix, Action<int> failures)
		{
			bool ok = false;
			yield return Until(() => show != null && show.Offer != null && show.Offer.Kind == ShowOfferKind.RosterHero, r => ok = r);
			if (ok && show.Offer.CloseFirst)
			{
				Debug.Log("STUDIO_E2E Show in game offers \"" + show.Offer.Label + "\" while the atlas waits for a click: \"" + show.Offer.Note + "\"; the Game button: " + Button(app));
				yield return Frames(3);
				yield return Shot(folder, prefix + "-show-close", failures);
				yield return GameShot(link, folder, prefix + "-game-waiting", failures);
			}
			if (!Step(ok, "Show in game offers the roster: \"" + show?.Offer?.Label + "\", " + (show?.Offer?.Note ?? "no button"), failures))
			{
				yield return GameShot(link, folder, prefix + "-game-blocked", failures);
				yield break;
			}
			bool refused = true;
			string said = null;
			for (int tries = 0; tries < 4 && refused; tries++)
			{
				if (tries > 0)
				{
					yield return Settle(5f);
					show.Refresh();
				}
				if (show.Offer.Kind != ShowOfferKind.RosterHero)
				{
					Debug.Log("STUDIO_E2E Show in game turned off as the game's context changed: \"" + show.Offer.Note + "\"; the game's layers: " + string.Join(", ", link.Context.Layers.Select(l => l.Kind + ":" + l.Class)));
					yield return Shot(folder, prefix + "-show-blocked", failures);
					break;
				}
				show.Click();
				yield return Until(() => !show.IsAsking, r => ok = r);
				refused = show.SaidProblem;
				said = show.Said ?? said;
			}
			if (refused)
			{
				Debug.Log("STUDIO_E2E Show in game refused 4 times, said on the workbench: \"" + said + "\"; the game's layers: " + string.Join(", ", link.Context.Layers.Select(l => l.Kind + ":" + l.Class)));
				yield return Settle(1f);
				yield return Shot(folder, prefix + "-show-refused", failures);
				yield return GameShot(link, folder, prefix + "-game-refused", failures);
				Step(false, "Show in game at the atlas: the game refused (" + said + ")", failures);
				yield break;
			}
			yield return Until(() => link.Context.Atlas?.RosterHero?.Id == heroId, r => ok = r);
			Step(ok && link.Context.Waiting == null, "Show in game: \"" + said + "\"; nothing waits for a click; the game's roster shows " + (link.Context.Atlas?.RosterHero?.Id ?? "nothing") + "; the Game button: " + Button(app), failures);
			yield return Settle(1.5f);
			yield return Shot(folder, prefix + "-show-roster", failures);
			yield return GameShot(link, folder, prefix + "-game-roster", failures);
		}

		/// <summary>Waits as Until does, giving the click the game waits for once it has waited a moment (the Game button's Click through, as a player would press it; for a comic or cinematic that doesn't say it waits, cinematic skip), each thing waiting clicked once, so the wait isn't for a click no one makes.</summary>
		private static IEnumerator Skipping(StudioApp app, GameLink link, Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			float since = 0f;
			string seen = null;
			string clicked = null;
			while (!SafelyTrue(condition) && Time.realtimeSinceStartup < deadline)
			{
				GameLayer waiting = link.Context.Waiting;
				GameLayer playing = waiting ?? link.Context.Layers.LastOrDefault(l => l.Kind == GameLayerKinds.Comic || l.Kind == GameLayerKinds.Cinematic);
				string key = playing == null ? null : GameClicks.Key(playing) + "|" + playing.WaitsForClick;
				if (key != seen)
				{
					seen = key;
					since = Time.realtimeSinceStartup;
				}
				else if (key != null && key != clicked && Time.realtimeSinceStartup - since > 1.5f)
				{
					clicked = key;
					string what = GameClicks.Words(link.Context, playing) + " (" + playing.Kind + " " + (playing.Name ?? playing.Dialog ?? playing.Class) + ")";
					ThemedButton through = ClickThroughButton(app);
					if (waiting != null && through != null && GameClicks.CanClickThrough(waiting))
					{
						Debug.Log("STUDIO_E2E " + (through == app.LinkBar?.ClickThroughButton ? "the Game button's" : "the Game panel's") + " Click through for " + what);
						through.onClick.Invoke();
					}
					else
					{
						link.SkipCutscene(reply => Debug.Log("STUDIO_E2E skipped " + what + ": " + (reply.Ok ? "done" : "refused, " + reply.Why)));
					}
				}
				yield return null;
			}
			result(SafelyTrue(condition));
		}

		/// <summary>The Click through a player would press now: the one beside the Game button, else (while the Game panel is dropped) the panel's; null when neither shows.</summary>
		private static ThemedButton ClickThroughButton(StudioApp app)
		{
			ThemedButton strip = app.LinkBar?.ClickThroughButton;
			if (strip != null && strip.gameObject.activeInHierarchy && strip.interactable)
			{
				return strip;
			}
			GamePanel panel = GamePanel.Of(app);
			return panel != null && panel.IsOpen ? panel.Panel.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Click through" && b.interactable) : null;
		}

		/// <summary>The fight's actions as the Game panel's feed words them (a move on its unit's own turn a walk), each with its kind.</summary>
		private static System.Collections.Generic.List<(string kind, string words)> Feed(GameLink link)
		{
			System.Collections.Generic.List<(string kind, string words)> lines = new System.Collections.Generic.List<(string, string)>();
			string turn = null;
			foreach (GameAction action in link.Actions)
			{
				if (action.Kind == GameActionKinds.TurnStarted)
				{
					turn = action.Unit;
				}
				lines.Add((action.Kind, GameWords.Action(action, link.Context, turn)));
			}
			return lines;
		}

		/// <summary>Whether the fight proper is going on.</summary>
		private static bool Fighting(GameLink link)
		{
			FightContext fight = link.Context.Fight;
			return link.Context.Place == GameState.Fight && fight != null && (fight.Fighting ?? fight.Round > 0) && !fight.Over;
		}

		/// <summary>The Game button's words now.</summary>
		private static string Button(StudioApp app)
		{
			return app.LinkBar == null ? "" : "\"" + app.LinkBar.Shown + "\"";
		}

		/// <summary>A refusal's words for the log (nothing when it was done or there is no answer).</summary>
		private static string Why(GameReply reply)
		{
			return reply == null ? " (no answer)" : reply.Ok ? "" : " (refused: " + reply.Why + ")";
		}

		/// <summary>What a mod's live changes last did, for the log.</summary>
		private static string Live(LiveChanges live, string modRoot)
		{
			LiveStatus status = live.StatusOf(modRoot);
			GameRefresh refresh = status.Refresh;
			return status.State + (status.Why != null ? " (" + status.Why + ")" : "") + (refresh == null ? "" : " [fight " + string.Join(",", refresh.Fight) + "; roster " + string.Join(",", refresh.Roster) + "; party " + string.Join(",", refresh.Party) + "; next time " + string.Join(",", refresh.NextTime.Select(n => n.What + ":" + n.Why)) + "]");
		}

		/// <summary>Presses one of the Game panel's buttons by its label, then waits for what it should do.</summary>
		private static IEnumerator Press(StudioApp app, GamePanel panel, string label, Func<bool> done, string what, Action<int> failures)
		{
			ThemedButton button = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == label && b.interactable);
			if (button == null)
			{
				Step(false, "the Game panel's button \"" + label + "\" to press", failures);
				yield break;
			}
			button.onClick.Invoke();
			bool ok = false;
			yield return Until(done, r => ok = r);
			Step(ok, "\"" + label + "\": " + what + " (\"" + panel.Answer + "\")", failures);
		}

		/// <summary>The button labelled so in the row a label starts (a unit card's), or null.</summary>
		private static ThemedButton RowButton(StudioApp app, string rowLabel, string label)
		{
			foreach (ThemedButton button in app.GetComponentsInChildren<ThemedButton>().Where(b => b.label != null && b.label.text == label))
			{
				Transform row = button.transform.parent;
				if (row != null && row.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Any(t => t.text == rowLabel))
				{
					return button;
				}
			}
			return null;
		}

		/// <summary>Asks the game for a picture of its screen and copies it into the folder (a failure counted when it can't).</summary>
		private static IEnumerator GameShot(GameLink link, string folder, string name, Action<int> failures)
		{
			ScreenshotAnswer shot = null;
			link.Screenshot(1600, 900, a => shot = a);
			bool ok = false;
			yield return Until(() => shot != null, r => ok = r);
			if (ok && shot.Ok && File.Exists(shot.File))
			{
				string to = Path.Combine(folder, name + ".png");
				File.Copy(shot.File, to, true);
				Debug.Log("STUDIO_E2E the game's own picture " + to);
				yield break;
			}
			Step(false, "the game's picture " + name + (shot == null ? "" : Why(shot.Reply)), failures);
		}

		/// <summary>Takes a picture, counting a failure.</summary>
		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, r => failures(r ? 0 : 1));
		}

		/// <summary>Logs a step done, or failed (counted); whether it was done.</summary>
		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_E2E " : "STUDIO_E2E_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		/// <summary>Waits a few frames, for layouts to settle.</summary>
		private static IEnumerator Frames(int count)
		{
			for (int i = 0; i < count; i++)
			{
				yield return null;
			}
		}

		/// <summary>Waits a while, in real seconds.</summary>
		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		/// <summary>Waits until a condition holds, at most StepSeconds; result says whether it did.</summary>
		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (!SafelyTrue(condition) && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(SafelyTrue(condition));
		}

		/// <summary>A condition's answer, false when reading it threw.</summary>
		private static bool SafelyTrue(Func<bool> condition)
		{
			try
			{
				return condition();
			}
			catch (Exception)
			{
				return false;
			}
		}
	}
}
