using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A mod's sounds (the page from its mod page): the game's sounds it plays its own files in place of (SoundReplacements), each with ▶ (the mod's file, as the game will play it) and ▶ the game's own, its files, Change files… and Undo (the game's own plays again; Put it back right after), Replace a game sound… (the game's sounds searched and played, then the mod's own file given) or a game sound's name typed (checked: a name the game has no sound of replaces nothing); then the mod's own new sounds with what plays them, and their files' problems.</summary>
	public sealed class ModSoundsPage : StudioPage, IModPage
	{
		private readonly StudioMod mod;

		private StudioApp app;

		private string said;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		/// <summary>The name the page's list is kept by while it is laid out again (KeptScrolls).</summary>
		public const string PageScroll = "page";

		/// <summary>The page of a mod's sounds.</summary>
		public ModSoundsPage(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("sounds.page.title", ("mod", mod.Name));

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => mod.Root;

		/// <summary>What the page said last about a change (a replacement made or taken away), or null.</summary>
		public string Said => said;

		/// <summary>Lays out the heading with Back, the game's sounds the mod replaces with Replace a game sound…, and its own sounds.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			ScrollRect scroll = Ui.List(page, out RectTransform column, 16f);
			scroll.name = "Sounds page";
			Ui.Stretch((RectTransform)scroll.transform);
			HorizontalLayoutGroup head = Ui.Row(column, 14f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(words.transform, StudioText.Get("sounds.page.heading", ("mod", mod.Name)), 36f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("sounds.page.text"), Ui.BodySize, false, "onBackgroundMuted");
			UiAnchors.Register("page.back", Ui.Button(head.transform, StudioText.Get("sounds.page.back"), () => app.Show(new ModPage(StudioMods.Read(mod.Root))), ButtonKind.Plain)).name = "Back to the mod";
			Replacements(column);
			Own(column);
			scrolls.Keep(PageScroll, scroll);
		}

		private void Replacements(RectTransform column)
		{
			VerticalLayoutGroup card = UiAnchors.Register("sounds.replacements", Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f));
			card.name = "Replacements";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Replacements heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("sounds.replace.heading"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("sounds.replace", Ui.Button(top.transform, StudioText.Get("sounds.replace.button"), PickGameSound, ButtonKind.Primary)).name = "Replace a game sound";
			Ui.Text(card.transform, StudioText.Get("sounds.replace.text"), WordsUi.TextSize, false, "muted");
			TypedBox.Text(card.transform, "game_sound", StudioText.Get("sounds.replace.typed"), "", Typed, 360f, WordsUi.TextSize, StudioText.Get("sounds.replace.typed_hint"));
			if (!string.IsNullOrEmpty(said))
			{
				TextMeshProUGUI line = Ui.Text(card.transform, said, WordsUi.TextSize, true, "accent");
				line.name = "Said";
			}
			List<ModSoundGroup> replacing = SoundReplacements.Of(mod.Root);
			if (replacing.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("sounds.replace.none"), WordsUi.TextSize, false, "text");
			}
			foreach (ModSoundGroup group in replacing)
			{
				Replacement(card.transform, group);
			}
			foreach (SoundReplacements.Taken gone in SoundReplacements.TakenFrom(mod.Root))
			{
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Taken " + gone.Name);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("sounds.replace.taken", ("name", WordsUi.Breakable(gone.Name))), WordsUi.TextSize, false, "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				string name = gone.Name;
				WorkbenchUi.Small(row.transform, StudioText.Get("sounds.replace.put_back"), () => PutBack(name), ButtonKind.Plain, 120f, 40f).name = "Put back " + name;
			}
		}

		private void Replacement(Transform card, ModSoundGroup group)
		{
			VerticalLayoutGroup box = WordsUi.Card(card, "Replacement " + group.Name);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			string name = group.Name;
			WordsUi.Play(row.transform, () => SoundPlayer.Play(mod.Root, name)).name = "Play own";
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, AbilityEditor.SoundWords(SoundReplacements.GameNameOf(name)), WordsUi.TextSize + 2f, true, "text");
			title.name = "Sound words";
			Ui.Text(words.transform, StudioText.Plural("sounds.replace.plays", group.Files.Count, ("name", WordsUi.Breakable(SoundReplacements.GameNameOf(name))), ("file", Path.GetFileName(group.Files[0]))), WorkbenchUi.NoteSize - 2f, false, "muted").richText = false;
			WorkbenchUi.Small(row.transform, StudioText.Get("sounds.replace.play_games"), () => SoundPlayer.Play(null, name), ButtonKind.Plain, 120f, 40f).name = "Play the game's";
			WorkbenchUi.Small(row.transform, StudioText.Get("sounds.replace.change"), () => GiveFiles(SoundReplacements.GameNameOf(name)), ButtonKind.Plain, 120f, 40f).name = "Change files " + name;
			WorkbenchUi.Small(row.transform, StudioText.Get("sounds.replace.undo"), () => Undo(name), ButtonKind.Danger, 90f, 40f).name = "Undo " + name;
			if (SoundReplacements.Check(name) == SoundReplacements.CaseDiffers)
			{
				Ui.Text(box.transform, StudioText.Get("sounds.replace.case_differs", ("name", name), ("game", SoundReplacements.GameNameOf(name))), WorkbenchUi.NoteSize - 2f, false, "muted");
			}
			foreach (PanelProblem problem in SoundChecks.OfGroup(group))
			{
				WordsUi.Problem(box.transform, problem, null);
			}
		}

		private void Own(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Own sounds";
			Ui.Text(card.transform, StudioText.Get("sounds.page.own_heading"), 26f, true);
			Ui.Text(card.transform, StudioText.Get("sounds.page.own_text"), WordsUi.TextSize, false, "muted");
			List<ModSoundGroup> own = SoundReplacements.Own(mod.Root);
			if (own.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("sounds.page.own_none"), WordsUi.TextSize, false, "text");
			}
			HashSet<string> unused = new HashSet<string>(SoundChecks.Unused(mod.Root).Select(p => p["name"]), StringComparer.OrdinalIgnoreCase);
			foreach (ModSoundGroup group in own)
			{
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Own " + group.Name);
				row.childAlignment = TextAnchor.MiddleLeft;
				string name = group.Name;
				WordsUi.Play(row.transform, () => SoundPlayer.Play(mod.Root, name));
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(words.transform, WordsUi.Breakable(name), WordsUi.TextSize, true, "text").richText = false;
				Ui.Text(words.transform, unused.Contains(name) ? StudioText.Plural("sounds.page.own_unused", group.Files.Count) : StudioText.Plural("sounds.page.own_files", group.Files.Count), WorkbenchUi.NoteSize - 2f, false, unused.Contains(name) ? "slotStatus" : "muted");
				foreach (PanelProblem problem in SoundChecks.OfGroup(group))
				{
					WordsUi.Problem(words.transform, problem, null);
				}
			}
		}

		/// <summary>Opens the game's sounds to pick one to replace (searched, each played as the game's own).</summary>
		public void PickGameSound()
		{
			app?.ShowDialog(new SoundPickerDialog(mod.Root, StudioText.Get("sounds.replace.pick_what"), null, picked =>
			{
				if (picked != null)
				{
					GiveFiles(picked);
				}
			}, null, true));
		}

		/// <summary>Replaces a game sound by its name typed: checked first (one the game has no sound of is refused, saying so), then its files given; null when the files are being given, else why not.</summary>
		public string Typed(string typed)
		{
			string name = (typed ?? "").Trim();
			string check = SoundReplacements.Check(name);
			if (name.Length == 0 || check == SoundReplacements.NoGameSound)
			{
				return StudioText.Sentence(StudioText.Get("sounds.replace.no_game_sound", ("name", name)));
			}
			GiveFiles(SoundReplacements.GameNameOf(name));
			return null;
		}

		/// <summary>Opens the files dialog for a game sound, its files played in the game's place once given (the tutorials' sound.replaced).</summary>
		public void GiveFiles(string gameName)
		{
			app?.ShowDialog(new SoundFileDialog(mod.Root, gameName, StudioText.Get("sounds.replace.what"), used =>
			{
				said = StudioText.Get("sounds.replace.made", ("name", used));
				app.Show(this);
				StudioEvents.Raise("sound.replaced", ("name", used));
			}, true));
		}

		/// <summary>Takes a replacement away (the game's own plays again; Put it back follows); why it couldn't, or null.</summary>
		public string Undo(string name)
		{
			try
			{
				SoundReplacements.Undo(mod.Root, name);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				said = ModChange.Said(failed, mod.Root);
				app?.Show(this);
				return said;
			}
			said = StudioText.Get("sounds.replace.undone", ("name", name));
			app?.Show(this);
			return null;
		}

		/// <summary>Puts a replacement taken away back; why it couldn't, or null.</summary>
		public string PutBack(string name)
		{
			try
			{
				SoundReplacements.PutBack(mod.Root, name);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				said = ModChange.Said(failed, mod.Root);
				app?.Show(this);
				return said;
			}
			said = StudioText.Get("sounds.replace.put_back_done", ("name", name));
			app?.Show(this);
			return null;
		}
	}
}
