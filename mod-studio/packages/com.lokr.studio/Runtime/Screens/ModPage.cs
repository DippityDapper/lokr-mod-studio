using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>One mod, read again from its folder each time it is laid out (so its problems are in the language in use and its characters current): its name, id, version and folder, any problem the game would have with it, and its characters (and the way to its abilities and its effects and projectiles), each by its name, a picture of it as the stage draws it (ModCharacterPictures) and whether it is a hero or an enemy, tried in the running game (Fight with it opening Play test with it in the party, Swap in, through the app's GameLink) and opened on the workbench (Open; one with changes not saved says so) or deleted (Delete, asked first: DeleteDialogs), new ones not saved yet among them, with New character (NewCharacterDialog), Import older mods into it (ImportPage), its languages (TranslationsPage), sounds (ModSoundsPage: the game's sounds it replaces) and adventures (AdventuresPage: its atlases, adventures and maps), Share this mod (SharePage: every check, then the zip players install), Adds to the game (HooksPage: menu buttons, settings, HUD lines, tooltip lines, hero panels), Delete mod (to the computer's trash) and the way back to all mods.</summary>
	public sealed class ModPage : StudioPage, IModPage
	{
		private StudioMod mod;

		/// <summary>The page of a mod.</summary>
		public ModPage(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the bar says: the mod's name.</summary>
		public override string Title => mod.Name;

		/// <summary>Its lines keep a width they read well at in a large window (StudioApp.ReadingWidth).</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>A tutorial's card docks beside a mod page with characters from its first frame: their cards fill the page's width, so wherever it floated it stood over them, and until the page was looked at it stood over the list while the page laid out at its whole width (A8-02).</summary>
		public override bool DocksCard => mod.Characters.Count > 0 || WorkbenchSession.Kept(mod.Root).Any(s => !s.Draft.Saved);

		/// <summary>The mod's folder.</summary>
		public string ModRoot => mod.Root;

		/// <summary>The width a character card keeps for its name beside its buttons; with less, the buttons go under the name on every card alike.</summary>
		public const float CardNameWidth = 380f;

		/// <summary>The most lines the mod's name takes in the heading before it ends in "…".</summary>
		public const int NameLines = 2;

		/// <summary>Lays out, in one column scrolling as a whole, the heading (name, id and version, folder; All mods, Abilities, Effects, Languages and Sounds beside it, or under it when the name needs the width), then Delete mod with Adventures, Adds to the game and Share this mod in its row, a problem card when the game wouldn't load it, then its characters as cards (or a card saying it has none) under their heading with New character, then the card of its mod.json's settings (ModSettingsCard: version, mods it needs with their version ranges, kept first from what it uses: ModNeeds.Keep, loads after, ids renamed for old saves); each card's Fight with it and Swap in work while a game is connected (Swap in saying under New character what happened, or why the game's test fight can't take it). Long names end in "…" on two lines rather than squeezing the cards.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			ModNeeds.Keep(mod.Root);
			mod = StudioMods.In(Path.GetDirectoryName(mod.Root)).FirstOrDefault(m => m.Root == mod.Root) ?? mod;
			ScrollRect scroll = Ui.List(page, out RectTransform column, 18f);
			scroll.name = "Mod page";
			Ui.Stretch((RectTransform)scroll.transform);
			scroll.viewport.pivot = new Vector2(0f, 1f);
			SideOrUnder head = SideOrUnder.Make(column, 16f, 14f, "Heading");
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f, null, "Words");
			TextMeshProUGUI title = Ui.Text(words.transform, mod.Name, 40f, true, "onBackground");
			title.name = "Mod name";
			TextLines.Cap(title, NameLines);
			TextMeshProUGUI details = Ui.Text(words.transform, StudioText.Get("mod.details", ("id", mod.Id), ("version", StudioText.Get("common.version", ("version", mod.Version)))), Ui.BodySize, false, "onBackgroundMuted");
			details.name = "Mod details";
			TextLines.Cap(details, 2);
			head.measured = new[] { title.rectTransform, details.rectTransform };
			TextMeshProUGUI where = Ui.Text(words.transform, mod.Root, 20f, false, "onBackgroundMuted");
			where.name = "Mod folder";
			TextLines.Cap(where, 2);
			UiAnchors.Register("mod.folder", where);
			HorizontalLayoutGroup buttons = Ui.Row(head.transform, 16f, null, "Buttons");
			buttons.childAlignment = TextAnchor.UpperLeft;
			string folder = Path.GetDirectoryName(mod.Root);
			UiAnchors.Register("page.back", Ui.Button(buttons.transform, StudioText.Get("mod.all_mods"), () => app.Show(new ModsPage(folder)), ButtonKind.Plain));
			string root = mod.Root;
			UiAnchors.Register("mod.abilities", Ui.Button(buttons.transform, StudioText.Get("mod.abilities"), () => AbilitySentenceScreen.Open(app, root, AbilityFiles.List(root).Select(a => a.id).FirstOrDefault(), null, id => Saved(app, root, id)), ButtonKind.Plain));
			StudioMod effectsOf = mod;
			UiAnchors.Register("mod.effects", Ui.Button(buttons.transform, StudioText.Get("mod.effects"), () => EffectsScreen.Open(app, root, null, FirstHero(effectsOf)), ButtonKind.Plain));
			StudioMod languagesOf = mod;
			UiAnchors.Register("mod.languages", Ui.Button(buttons.transform, StudioText.Get("translations.open"), () => app.Show(new TranslationsPage(languagesOf)), ButtonKind.Plain)).name = "Languages";
			UiAnchors.Register("mod.sounds", Ui.Button(buttons.transform, StudioText.Get("sounds.page.open"), () => app.Show(new ModSoundsPage(languagesOf)), ButtonKind.Plain)).name = "Sounds";
			StudioMod deleting = mod;
			HorizontalLayoutGroup deleteRow = Ui.Row(column, 8f, null, "Delete mod row");
			WorkbenchUi.Small(deleteRow.transform, StudioText.Get("mod.delete"), () => DeleteDialogs.AskMod(app, deleting), ButtonKind.Danger, 120f, 38f).name = "Delete mod";
			Ui.Space(deleteRow.transform);
			UiAnchors.Register("mod.adventures", WorkbenchUi.Small(deleteRow.transform, StudioText.Get("mod.adventures"), () => app.Show(new AdventuresPage(deleting)), ButtonKind.Plain, 160f, 38f)).name = "Adventures";
			UiAnchors.Register("mod.hooks", WorkbenchUi.Small(deleteRow.transform, StudioText.Get("hooks.open"), () => app.Show(new HooksPage(deleting)), ButtonKind.Plain, 160f, 38f)).name = "Adds to the game";
			UiAnchors.Register("mod.share", WorkbenchUi.Small(deleteRow.transform, StudioText.Get("share.button"), () => app.Show(new SharePage(deleting)), ButtonKind.Primary, 160f, 38f)).name = "Share this mod";
			Share.PublishRecord sent = Share.PublishRecord.Read(mod.Root);
			if (sent != null)
			{
				TMPro.TextMeshProUGUI state = Ui.Text(column, StudioText.Get("publish.on_mod_page", ("version", sent.Version), ("state", Share.PublishWords.State(sent.State))), Ui.BodySize - 4f, false, "muted");
				state.richText = false;
				state.name = "Upload on the mod page";
			}
			VerticalLayoutGroup problem = Ui.Card(column, null, 6f);
			problem.name = "Mod problem";
			Ui.Text(problem.transform, StudioText.Get("mod.wont_load"), 24f, true, "error");
			problemWords = Ui.Text(problem.transform, StudioText.Sentence(mod.Problem ?? ""), Ui.BodySize, false, "text");
			problem.gameObject.SetActive(mod.Problem != null);
			HorizontalLayoutGroup section = Ui.Row(column, 16f);
			section.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup sectionWords = Ui.Column(section.transform, 2f);
			Ui.Size(sectionWords, flexibleWidth: 1f);
			Ui.Text(sectionWords.transform, StudioText.Get("mod.characters"), 30f, true, "onBackground");
			Ui.Text(sectionWords.transform, StudioText.Get("mod.characters_text", ("fight", StudioText.Get("mod.fight")), ("swap", StudioText.Get("mod.swap"))), Ui.BodySize, false, "onBackgroundMuted");
			VerticalLayoutGroup sectionSide = Ui.Column(section.transform, 6f, null, "New character and answer");
			sectionSide.childAlignment = TextAnchor.UpperRight;
			sectionSide.childForceExpandWidth = false;
			StudioMod shown = mod;
			UiAnchors.Register("mod.new_character", Ui.Button(sectionSide.transform, StudioText.Get("mod.new_character"), () => app.ShowDialog(new NewCharacterDialog(shown)), ButtonKind.Primary));
			UiAnchors.Register("mod.import", Ui.Button(sectionSide.transform, StudioText.Get("import.button"), () => app.Show(new ImportPage(Path.GetDirectoryName(shown.Root), shown.Root)), ButtonKind.Plain)).name = "Import older mods";
			TextMeshProUGUI said = Ui.Text(sectionSide.transform, "", Ui.BodySize - 2f, true, "onBackground", TextAlignmentOptions.TopRight);
			said.name = "Swap answer";
			RunSetupUi.AtMost(said, SwapLines);
			LayoutElement saidSize = Ui.Size(said, SwapWidth);
			saidSize.minWidth = SwapWidth;
			saidSize.minHeight = said.GetPreferredValues(string.Join("\n", Enumerable.Repeat("Ag", SwapKeptLines))).y;
			said.gameObject.SetActive(false);
			List<WorkbenchSession> kept = WorkbenchSession.Kept(mod.Root).ToList();
			List<WorkbenchSession> keptNew = kept.Where(s => !s.Draft.Saved).ToList();
			if (mod.Characters.Count == 0 && keptNew.Count == 0)
			{
				VerticalLayoutGroup empty = Ui.Card(column, null, 8f);
				Ui.Text(empty.transform, StudioText.Get("mod.no_characters"), 26f, true);
				Ui.Text(empty.transform, StudioText.Get("mod.no_characters_text"), Ui.BodySize, false, "muted");
				GameContentUi.ModPageList(column, app, mod);
				Settings(column, app, details);
				return;
			}
			RectTransform content = column;
			List<ThemedButton> fights = new List<ThemedButton>();
			List<ThemedButton> swaps = new List<ThemedButton>();
			Dictionary<string, RawImage> pictures = new Dictionary<string, RawImage>(StringComparer.Ordinal);
			HashSet<string> anchored = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
			foreach (WorkbenchSession unsaved in keptNew)
			{
				(RectTransform about, RectTransform actions) = CharacterCard(content, "New character " + unsaved.Draft.Id, out RawImage _);
				CharacterName(about, WorkbenchPage.NameOf(unsaved));
				CharacterLine(about, StudioText.Get("mod.character_new_line", ("kind", CharacterWords.Kind(unsaved.Draft.Kind))), "error");
				WorkbenchSession pending = unsaved;
				Ui.Button(actions, StudioText.Get("character.delete.button"), () => DeleteDialogs.AskCharacter(app, shown, pending.Draft.Id, pending), ButtonKind.Plain).name = "Delete " + pending.Draft.Id;
				ThemedButton open = Ui.Button(actions, StudioText.Get("common.open"), () => app.Show(new WorkbenchPage(pending)), ButtonKind.Primary, 150f);
				OpenAnchors(open, unsaved.Draft, unsaved.Draft.Kind, anchored);
			}
			foreach (string character in mod.Characters)
			{
				(RectTransform about, RectTransform actions) = CharacterCard(content, "Character " + character, out RawImage picture);
				WorkbenchSession opened = WorkbenchSession.Opened(mod.Root, character);
				CharacterDraft saved = Summary(mod.Root, character);
				string name = opened != null ? WorkbenchPage.NameOf(opened) : saved != null && !string.IsNullOrWhiteSpace(saved.Name.InEnglish) ? saved.Name.InEnglish : character;
				CharacterName(about, name);
				bool changed = kept.Any(s => s.Draft.Saved && s.Draft.Id == character);
				CharacterKind kind = opened?.Draft.Kind ?? saved?.Kind ?? CharacterKind.Enemy;
				string line = saved == null && opened == null ? StudioText.Get("mod.character_unread", ("id", character)) : changed ? StudioText.Get("mod.character_changed_line", ("kind", CharacterWords.Kind(kind)), ("id", character)) : StudioText.Get("mod.character_line", ("kind", CharacterWords.Kind(kind)), ("id", character));
				CharacterLine(about, line, changed ? "error" : "muted");
				string unit = saved != null && saved.Levels.Count > 0 ? saved.Levels[0].UnitId : null;
				if (!string.IsNullOrEmpty(unit) && picture != null)
				{
					pictures[unit] = picture;
				}
				string id = character;
				string member = string.IsNullOrEmpty(unit) ? character : unit;
				fights.Add(Ui.Button(actions, StudioText.Get("mod.fight"), () => PlayTestDialog.Open(app, new[] { member }), ButtonKind.Go));
				swaps.Add(Ui.Button(actions, StudioText.Get("mod.swap"), () => Swap(app, id, opened != null ? WorkbenchPage.NameOf(opened) : GameNames.Unit(id, null) ?? id, said), ButtonKind.Plain));
				Ui.WhyDisabled(fights[fights.Count - 1], () => StudioText.Sentence(StudioText.Get("mod.swap_why.no_game")));
				Ui.WhyDisabled(swaps[swaps.Count - 1], () => StudioText.Sentence(StudioText.Get("mod.swap_why.no_game")));
				Ui.Button(actions, StudioText.Get("character.delete.button"), () => DeleteDialogs.AskCharacter(app, shown, id), ButtonKind.Plain).name = "Delete " + id;
				ThemedButton duplicate = GameContentUi.DuplicateBeside(about, () => GameContentUi.Duplicate(app, shown, id));
				duplicate.name = "Duplicate " + id;
				if (taken.Add("mod.duplicate_character"))
				{
					UiAnchors.Register("mod.duplicate_character", duplicate);
				}
				ThemedButton open = Ui.Button(actions, StudioText.Get("common.open"), () => Open(app, shown, id), ButtonKind.Primary, 150f);
				OpenAnchors(open, opened?.Draft ?? saved, kind, anchored);
			}
			if (pictures.Count > 0 && Application.isPlaying)
			{
				ModCharacterPictures.Draw((RectTransform)scroll.transform, Path.GetDirectoryName(Path.GetFullPath(mod.Root).TrimEnd(Path.DirectorySeparatorChar)), pictures);
			}
			GameContentUi.ModPageList(column, app, mod);
			Settings(column, app, details);
			Follow(app.Link, fights, swaps, said);
		}

		/// <summary>Whether the page opens scrolled to its Mod settings card (the Hooks page's Edit credits).</summary>
		public bool ShowSettings { get; set; }

		/// <summary>Whether the page opens scrolled to its C# section (a map buff's events, written as C# hooks).</summary>
		public bool ShowScripts { get; set; }

		/// <summary>The card of what the game reads from its mod.json (ModSettingsCard), under the characters; a new version written shows in the heading at once; scrolled to when ShowSettings.</summary>
		private void Settings(RectTransform column, StudioApp app, TextMeshProUGUI details)
		{
			string id = mod.Id;
			string root = mod.Root;
			ModSettingsCard card = ModSettingsCard.Build(column, app, mod.Root, version =>
			{
				if (details != null)
				{
					details.text = StudioText.Get("mod.details", ("id", id), ("version", StudioText.Get("common.version", ("version", version))));
				}
			});
			card.Written = () => ProblemNow(root);
			ModScriptsCard scripts = ModScriptsCard.Build(column, app, root, id);
			if (ShowSettings && Application.isPlaying)
			{
				ShowSettings = false;
				app.StartCoroutine(ScrollTo(column, card.Holder));
			}
			else if (ShowScripts && Application.isPlaying)
			{
				ShowScripts = false;
				app.StartCoroutine(ScrollTo(column, (RectTransform)scripts.transform));
			}
		}

		/// <summary>Scrolls the page's list to a card once the layout has settled.</summary>
		private static IEnumerator ScrollTo(RectTransform column, RectTransform card)
		{
			yield return null;
			if (column == null || card == null)
			{
				yield break;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(column);
			ScrollRect list = column.GetComponentInParent<ScrollRect>();
			if (list != null)
			{
				ScrollPlace.Keep(list, Mathf.Max(0f, -card.anchoredPosition.y - 12f), _ => { });
			}
		}

		private TextMeshProUGUI problemWords;

		/// <summary>Shows the problem card again as the mod is now (after its mod.json changed): the game's reason it wouldn't load it, or no card.</summary>
		private void ProblemNow(string root)
		{
			if (problemWords == null)
			{
				return;
			}
			string full = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
			string now = StudioMods.In(System.IO.Path.GetDirectoryName(full)).FirstOrDefault(m => m.Root == full)?.Problem;
			problemWords.text = StudioText.Sentence(now ?? "");
			problemWords.transform.parent.gameObject.SetActive(now != null);
		}

		/// <summary>Registers a card's Open as each of the tutorials' ways to a character of the sort a step needs that its character is the first of on the page (taken: the ones registered already), so a step frames an Open that leads to what it asks for (A8-03: A hero's page framed the first card's Open, an enemy's, which has no hero page): any character, a hero, an enemy, one drawn from own art, a repainted one, one started from a game unit.</summary>
		private static void OpenAnchors(ThemedButton open, CharacterDraft draft, CharacterKind kind, HashSet<string> taken)
		{
			bool known = draft != null;
			BodyKind body = draft?.Body?.Kind ?? BodyKind.None;
			if (taken.Add("mod.open_character"))
			{
				UiAnchors.Register("mod.open_character", open);
			}
			if (known && kind == CharacterKind.Hero && taken.Add("mod.open_hero"))
			{
				UiAnchors.Register("mod.open_hero", open);
			}
			if (known && kind == CharacterKind.Enemy && taken.Add("mod.open_enemy"))
			{
				UiAnchors.Register("mod.open_enemy", open);
			}
			if (DrawnFromOwnArt(draft?.Body) && taken.Add("mod.open_own_art"))
			{
				UiAnchors.Register("mod.open_own_art", open);
			}
			if (body == BodyKind.Repaint && taken.Add("mod.open_repaint"))
			{
				UiAnchors.Register("mod.open_repaint", open);
			}
			if (!string.IsNullOrEmpty(draft?.StartedFrom) && taken.Add("mod.open_started"))
			{
				UiAnchors.Register("mod.open_started", open);
			}
		}

		/// <summary>Whether a character's body is drawn from the modder's own art (art read live, the mod's own frames or part rig), whose timing and points can be changed; not a game body, repainted or not.</summary>
		public static bool DrawnFromOwnArt(CharacterBody body)
		{
			BodyKind kind = body?.Kind ?? BodyKind.None;
			return kind == BodyKind.Krita || kind == BodyKind.Flipbook || kind == BodyKind.Rig;
		}

		/// <summary>The most lines a swap's answer takes under New character (a longer one ends in "…", whole on hover).</summary>
		public const int SwapLines = 4;

		/// <summary>The lines kept for a swap's answer before one comes (beside the characters' intro, which is usually as tall), so the usual answer never moves the cards; a longer one (a longer language) takes up to SwapLines beside the taller intro it has.</summary>
		public const int SwapKeptLines = 2;

		/// <summary>The width Swap in's answer takes under New character, in canvas units: beside the characters' intro (usually taller than New character and the answer's lines together), so its room never leaves an empty band above the cards.</summary>
		public const float SwapWidth = 520f;

		/// <summary>A character's card: its picture, then what is said about it (returned in about) with its buttons (returned in actions) beside it, or under it at the card's right end when the card is short of room for its name (CardNameWidth), wrapping onto more lines there when even the card's width is short of room for them (a long translation beside a docked tutorial card).</summary>
		private static (RectTransform about, RectTransform actions) CharacterCard(RectTransform content, string name, out RawImage picture)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(14, 22, 12, 12));
			card.gameObject.name = name;
			HorizontalLayoutGroup row = Ui.Row(card.transform, 16f);
			picture = ModCharacterPictures.Box(row.transform);
			SideOrUnder split = SideOrUnder.Make(row.transform, 16f, 10f, "Name and buttons");
			split.childAlignment = TextAnchor.MiddleLeft;
			split.leadWidth = CardNameWidth;
			split.underRight = true;
			Ui.Size(split, flexibleWidth: 1f);
			VerticalLayoutGroup about = Ui.Column(split.transform, 4f, null, "About");
			FlowLayout actions = SentenceView.Flow(split.transform, "Buttons");
			actions.OneLine = true;
			actions.wordGap = 16f;
			actions.lineGap = 10f;
			actions.childAlignment = TextAnchor.MiddleRight;
			return ((RectTransform)about.transform, (RectTransform)actions.transform);
		}

		/// <summary>A character's name on its card, ending in "…" past two lines.</summary>
		private static void CharacterName(RectTransform about, string name)
		{
			TextMeshProUGUI title = Ui.Text(about, name, 26f, true);
			title.gameObject.name = "Character name";
			TextLines.Cap(title, 2);
		}

		/// <summary>The line under a character's name (hero or enemy, its id), on one line ending in "…" (a long id is shortened beside the kind rather than dropped to a line of its own); a red one (its changes kept unsaved, never saved) wraps onto a second line before it ends in "…", as it says why the card is red (A5-17: "its changes aren…" at 133%).</summary>
		private static void CharacterLine(RectTransform about, string line, string color)
		{
			TextMeshProUGUI said = Ui.Text(about, line, Ui.BodySize, false, color);
			said.gameObject.name = "Character line";
			said.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(said).minWidth = 0f;
			if (color == "error")
			{
				TextLines.Cap(said, 2);
			}
			else
			{
				said.enableWordWrapping = false;
			}
		}

		/// <summary>The first level's unit of the mod's first hero (as saved), which the effects screen opened from the mod page shows its looks on; null for a mod without one (Gerald then).</summary>
		public static string FirstHero(StudioMod mod)
		{
			foreach (string character in mod.Characters)
			{
				CharacterDraft saved = Summary(mod.Root, character);
				if (saved != null && saved.Kind == CharacterKind.Hero)
				{
					return saved.Levels.Count > 0 && !string.IsNullOrEmpty(saved.Levels[0].UnitId) ? saved.Levels[0].UnitId : character;
				}
			}
			return null;
		}

		/// <summary>A character of the mod as saved (its name, hero or enemy, its first level's unit), or null when its files can't be read.</summary>
		private static CharacterDraft Summary(string modRoot, string id)
		{
			try
			{
				return CharacterFiles.Load(modRoot, id, ContentCharacterSource.Game);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_MOD " + id + " couldn't be read for its card: " + exception.Message);
				return null;
			}
		}

		/// <summary>Opens a character of the mod on the workbench (its unsaved changes kept from before, if any).</summary>
		private static void Open(StudioApp app, StudioMod mod, string id)
		{
			WorkbenchSession session = WorkbenchSession.Of(mod.Root, id, ContentCharacterSource.Game);
			if (session != null)
			{
				app.Show(new WorkbenchPage(session));
			}
		}

		/// <summary>Back from the ability screen: the mod's page again, the bar saying which ability was saved (none when it was left without saving).</summary>
		internal static void Saved(StudioApp app, string root, string id)
		{
			StudioMod mod = StudioMods.Read(root);
			app.Show(new ModPage(mod));
			if (id != null)
			{
				app.LinkBar?.Say(StudioText.Get("ability_screen.saved_note", ("ability", AbilityFiles.NameOf(root, id, StudioText.Current.Code)), ("mod", mod.Name)), false);
			}
		}

		/// <summary>Keeps the characters' Fight with it and Swap in working while a game is connected (a Swap in that can't swap now says why when clicked, on the page's answer line, whose room is kept while a game is connected), as the link's events tell, until the buttons are gone.</summary>
		private static void Follow(GameLink link, List<ThemedButton> fights, List<ThemedButton> swaps, TextMeshProUGUI said)
		{
			Action update = null;
			update = () =>
			{
				if (fights.Count == 0 || fights[0] == null)
				{
					if (link != null)
					{
						link.ConnectionChanged -= update;
						link.StateChanged -= update;
					}
					return;
				}
				bool connected = link != null && link.Connected;
				foreach (ThemedButton fight in fights)
				{
					fight.interactable = connected;
				}
				foreach (ThemedButton swap in swaps)
				{
					swap.interactable = connected;
				}
				if (said != null && swaps.Count > 0 && said.gameObject.activeSelf != connected)
				{
					said.gameObject.SetActive(connected);
				}
			};
			if (link != null)
			{
				link.ConnectionChanged += update;
				link.StateChanged += update;
			}
			update();
		}

		/// <summary>Puts a character into the test fight going on in place of the party's first member, or says why it can't now (no game, no test fight, the fight not begun or over); what happened said on the page under New character, always (the bar goes on saying where the game is).</summary>
		private static void Swap(StudioApp app, string id, string name, TextMeshProUGUI said)
		{
			if (app == null)
			{
				return;
			}
			GameLink link = app.Link;
			string why = SwapProblem(link, name);
			if (why != null)
			{
				SaySwap(app, said, StudioText.Get("mod.cant_swap", ("why", why)), true);
				return;
			}
			SaySwap(app, said, StudioText.Get("mod.swapping", ("name", name)), false);
			string turn = link.Context.Chosen?.TurnUnit;
			link.Swap(id, null, reply =>
			{
				string outName = GameNames.Unit(reply["out"].Value, null) ?? reply["out"].Value;
				string words = !reply.Ok ? StudioText.Get("mod.cant_swap", ("why", GameReasons.Words(reply, null, name))) : GameLink.EndedTurn(reply.Json, turn) ? StudioText.Get("mod.swapped_turn", ("id", name), ("out", outName)) : StudioText.Get("mod.swapped", ("id", name), ("out", outName));
				SaySwap(app, said, words, !reply.Ok);
			});
		}

		/// <summary>Why a character can't be swapped into the game now, in words, or null when it can be asked: no game, no fight, a fight that isn't a test fight, a test fight not begun yet or over.</summary>
		public static string SwapProblem(GameLink link, string name)
		{
			if (link == null || !link.Connected)
			{
				return StudioText.Get("mod.swap_why.no_game");
			}
			if (!link.InTestFight)
			{
				return link.State.InFight || link.Context.Place == GameState.Fight ? StudioText.Get("mod.swap_why.not_test") : StudioText.Get("mod.swap_why.no_fight", ("fight", StudioText.Get("mod.fight")));
			}
			if (link.TestFightOver)
			{
				return StudioText.Get("mod.swap_why.over");
			}
			FightContext fight = link.Context.Fight;
			bool begun = fight != null ? fight.Fighting ?? fight.Round > 0 : link.State.Fighting;
			return begun ? null : StudioText.Get("mod.swap_why.not_begun");
		}

		/// <summary>Says what a swap did on the page's line, when it is still there (in bold on the window's background, where the theme's error colour can't be read), else on the bar.</summary>
		private static void SaySwap(StudioApp app, TextMeshProUGUI said, string text, bool problem)
		{
			if (said != null)
			{
				said.text = text;
				said.color = StudioTheme.Current.ColorOf("onBackground");
				said.gameObject.SetActive(true);
				return;
			}
			app?.LinkBar?.Say(text, problem);
		}
	}

	/// <summary>The pictures on the mod page's character cards: each character's first level drawn by a stage once (StartFromStage, eight at a time) with the mods folder's content as the workbench reads it, kept as still pictures, then the stage closed, so the page costs nothing to show afterwards.</summary>
	public sealed class ModCharacterPictures : MonoBehaviour
	{
		/// <summary>A picture's side on a card.</summary>
		public const float Side = 96f;

		/// <summary>How tall each still is drawn, in pixels.</summary>
		public const int Pixels = 192;

		/// <summary>How many frames a stage of units is left to draw them before their stills are taken.</summary>
		public const int Settle = 6;

		private readonly List<Texture2D> made = new List<Texture2D>();

		/// <summary>A card's picture box: the stage's dark colour behind a picture kept to its shape inside it.</summary>
		public static RawImage Box(Transform row)
		{
			Image back = Ui.Fill(row, "shade", 1f, "Picture");
			back.color = StudioStage.Background;
			LayoutElement size = Ui.Size(back, Side, Side);
			size.minWidth = Side;
			size.minHeight = Side;
			RawImage picture = new GameObject("Still", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(back.transform, false);
			Ui.Stretch(picture.rectTransform);
			picture.color = new Color(1f, 1f, 1f, 0f);
			picture.raycastTarget = false;
			AspectRatioFitter fit = picture.gameObject.AddComponent<AspectRatioFitter>();
			fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fit.aspectRatio = 1f;
			return picture;
		}

		/// <summary>Draws the units' pictures (unit id to its card's picture) on an object of the page, a frame after it is laid out.</summary>
		public static void Draw(RectTransform owner, string modsRoot, Dictionary<string, RawImage> pictures)
		{
			ModCharacterPictures drawer = owner.gameObject.AddComponent<ModCharacterPictures>();
			drawer.StartCoroutine(drawer.Drawing(modsRoot, pictures));
		}

		private IEnumerator Drawing(string modsRoot, Dictionary<string, RawImage> pictures)
		{
			yield return null;
			StudioContent content = WorkbenchSession.ContentOf(modsRoot, pictures.Keys);
			StartFromStage stage = content == null ? null : StartFromStage.Make(transform, content);
			if (stage == null)
			{
				yield break;
			}
			List<string> units = pictures.Keys.ToList();
			for (int start = 0; start < units.Count; start += StartFromStage.Slots.Length)
			{
				List<string> batch = units.Skip(start).Take(StartFromStage.Slots.Length).ToList();
				stage.Show(batch);
				for (int i = 0; i < Settle; i++)
				{
					yield return null;
				}
				foreach (string unit in batch)
				{
					RawImage picture = pictures[unit];
					Texture2D still = stage.ActorOf(unit) == null ? null : stage.Still(unit, Pixels);
					if (still == null || picture == null)
					{
						continue;
					}
					made.Add(still);
					picture.texture = still;
					picture.color = Color.white;
					picture.GetComponent<AspectRatioFitter>().aspectRatio = (float)still.width / Mathf.Max(1, still.height);
				}
			}
			Destroy(stage);
		}

		private void OnDestroy()
		{
			foreach (Texture2D texture in made.Where(t => t != null))
			{
				Destroy(texture);
			}
			made.Clear();
		}
	}
}
