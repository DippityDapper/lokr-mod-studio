using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The adventure screen's Try in game (J8): the adventure being changed a live source (its unsaved files go to a running game, so a run started from Mod Studio has them); the side column's In the game card (Play it in the game, From a node, the game's own check with what it found); and beside Preview a seed, the same seed laid out by the running game (assign) and where it differs from Mod Studio's own preview.</summary>
	public sealed partial class AdventureScreen
	{
		private static readonly Dictionary<AdventureDraft, AdventureLiveSource> live = new Dictionary<AdventureDraft, AdventureLiveSource>();

		private AdventureTry tryer;

		private RectTransform gameChecks;

		private RectTransform gamePreview;

		/// <summary>The steps of Try in game for the mod's adventures (AdventureTry), once laid out.</summary>
		public AdventureTry Try => tryer;

		/// <summary>The live source of a draft (its unsaved files going into a running game; one per draft), or null for none yet.</summary>
		public static AdventureLiveSource LiveOf(AdventureDraft draft)
		{
			return draft != null && live.TryGetValue(draft, out AdventureLiveSource source) ? source : null;
		}

		/// <summary>Opens Try in game for the adventure at a section (AdventureTryDialog: Play it, From a node, Preview a seed, Check it).</summary>
		public AdventureTryDialog TryInGame(string section = null)
		{
			return AdventureTryDialog.Open(app, draft.ModRoot, draft.Id, NameShown(), section);
		}

		/// <summary>Asks the running game for its check of the adventure (the unsaved changes sent first), its findings shown in the In the game card once it answers.</summary>
		public void CheckInGame()
		{
			tryer?.Check(draft.Id, answer => FillGameChecks(), NameShown());
		}

		/// <summary>Lays the seed Preview a seed shows out in the running game too (assign, the unsaved changes sent first), saying where the game's layout differs from Mod Studio's.</summary>
		public void PreviewInGame()
		{
			tryer?.Preview(draft.Id, previewSeed, answer => FillGamePreview(), NameShown());
		}

		private static void ForgetLive()
		{
			foreach (AdventureLiveSource source in live.Values)
			{
				LiveSources.Remove(source);
			}
			live.Clear();
		}

		private void WatchInGame()
		{
			if (!live.ContainsKey(draft))
			{
				live[draft] = new AdventureLiveSource(draft);
			}
			LiveSources.Add(live[draft]);
			tryer = AdventureTry.Of(app, draft.ModRoot);
			tryer.Said -= TrySaid;
			tryer.Said += TrySaid;
		}

		private void TrySaid(string text, bool problem)
		{
			if (app != null && app.Page != this)
			{
				return;
			}
			Say(text, problem);
		}

		private void GoLive()
		{
			if (live.TryGetValue(draft, out AdventureLiveSource source))
			{
				LiveSources.Change(source);
			}
		}

		private void SavedInGame(List<string> written)
		{
			if (live.TryGetValue(draft, out AdventureLiveSource source))
			{
				LiveSources.Save(source, written);
			}
		}

		private void InGameCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "In the game");
			UiAnchors.Register("adventure.in_game", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.in_game.heading"));
			WordsUi.Note(card.transform, StudioText.Get("adventure.in_game.note"));
			Transform buttons = Buttons(card.transform, "In the game buttons");
			GameLink link = app?.Link;
			bool usable = link != null && link.KnowsAdventures && (tryer == null || !tryer.Busy);
			ThemedButton play = UiAnchors.Register("adventure.try_play", WorkbenchUi.Small(buttons, StudioText.Get("adventure.in_game.play"), () => TryInGame(AdventureTryDialog.PlaySection), ButtonKind.Go, 170f, 40f));
			play.name = "Play it in the game";
			WorkbenchUi.Small(buttons, StudioText.Get("adventure.in_game.node"), () => TryInGame(AdventureTryDialog.NodeSection), ButtonKind.Plain, 150f, 40f).name = "From a node";
			ThemedButton check = WorkbenchUi.Small(buttons, StudioText.Get("adventure.in_game.check"), CheckInGame, ButtonKind.Plain, 170f, 40f);
			check.name = "Check in the game";
			check.interactable = usable;
			Ui.WhyDisabled(check, () => link == null || !link.Connected ? StudioText.Sentence(StudioText.Get("atlas.try.no_game")) : !link.KnowsAdventures ? GameLink.OldGameWhy : StudioText.Sentence(StudioText.Get("atlas.try.why.busy")));
			gameChecks = (RectTransform)Ui.Column(card.transform, 4f, null, "Game check lines").transform;
			FillGameChecks();
		}

		private void FillGameChecks()
		{
			if (gameChecks == null)
			{
				return;
			}
			Clear(gameChecks);
			CheckAnswer report = tryer?.Checked;
			if (report == null || report.Id != draft.Id)
			{
				return;
			}
			WordsUi.Note(gameChecks, report.Findings.Count == 0 ? StudioText.Get("adventure.try.checked_clean", ("adventure", NameShown())) : StudioText.Get("adventure.try.checked", ("adventure", NameShown()), ("errors", report.Errors), ("warnings", report.Warnings)));
			foreach (CheckLine line in report.Findings.OrderBy(f => f.IsError ? 0 : 1))
			{
				TryLines.Finding(gameChecks, line);
			}
		}

		private void PreviewInGameButton(Transform row)
		{
			GameLink link = app?.Link;
			ThemedButton inGame = UiAnchors.Register("adventure.preview_in_game", WorkbenchUi.Small(row, StudioText.Get("adventure.in_game.preview"), PreviewInGame, ButtonKind.Plain, 120f, 42f));
			inGame.name = "Preview in the game";
			inGame.interactable = link != null && link.KnowsAdventures && (tryer == null || !tryer.Busy);
			Ui.WhyDisabled(inGame, () => link == null || !link.Connected ? StudioText.Sentence(StudioText.Get("atlas.try.no_game")) : !link.KnowsAdventures ? GameLink.OldGameWhy : StudioText.Sentence(StudioText.Get("atlas.try.why.busy")));
		}

		private void PreviewInGameLines(Transform card)
		{
			gamePreview = (RectTransform)Ui.Column(card, 4f, null, "Game preview lines").transform;
			FillGamePreview();
		}

		/// <summary>Where the running game's layout of the seed differs from Mod Studio's own preview of it (each node's quest in both), or null when either is missing.</summary>
		public List<(string node, string here, string there)> GameDifferences()
		{
			LayoutAnswer game = tryer?.Layout;
			if (game == null || game.Adventure != draft.Id || Previewed == null || Previewed.Problem != null || GameLink.SeedOf(game.Seed) != Previewed.Seed)
			{
				return null;
			}
			Dictionary<string, string> ours = new Dictionary<string, string>();
			foreach (SeedLine line in Previewed.Lines.Where(l => l.Node != null))
			{
				ours[line.Node] = line.Quest;
			}
			return AdventureTry.Differences(game, ours);
		}

		private void FillGamePreview()
		{
			if (gamePreview == null)
			{
				return;
			}
			Clear(gamePreview);
			LayoutAnswer game = tryer?.Layout;
			if (game == null || game.Adventure != draft.Id)
			{
				return;
			}
			List<(string node, string here, string there)> differences = GameDifferences();
			if (differences == null)
			{
				WordsUi.Note(gamePreview, StudioText.Plural("adventure.try.laid_out", game.Nodes.Count(n => n.Quest != null), ("adventure", NameShown()), ("seed", game.Seed ?? "")));
				foreach (LaidNode node in game.Nodes)
				{
					TryLines.Laid(gamePreview, node);
				}
				return;
			}
			if (differences.Count == 0)
			{
				WordsUi.Note(gamePreview, StudioText.Get("adventure.in_game.same", ("seed", game.Seed ?? ""))).name = "Same in the game";
				return;
			}
			WordsUi.Note(gamePreview, StudioText.Plural("adventure.in_game.differs", differences.Count, ("seed", game.Seed ?? ""))).name = "Differs in the game";
			foreach ((string node, string here, string there) in differences)
			{
				TextMeshProUGUI line = Ui.Text(gamePreview, StudioText.Get("adventure.in_game.difference", ("node", node), ("game", here ?? StudioText.Get("adventure.try.no_quest")), ("studio", there ?? StudioText.Get("adventure.try.no_quest"))), WordsUi.NoteSize, false, "slotStatus");
				line.name = "Difference " + node;
			}
		}
	}
}
