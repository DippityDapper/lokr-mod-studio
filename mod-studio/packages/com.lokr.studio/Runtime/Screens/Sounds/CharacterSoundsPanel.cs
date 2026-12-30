using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's Sounds panel, docked over its stats beside the stage: the program's loudness (kept under the heading as the moments scroll), "Sounds like a game hero" (a hero's whole set copied), the sounds' problems with their fixes, and each moment the game plays a sound at (a hero's own ones only for a hero) as a card: what it is, the sound it plays (the game's, the mod's own with its files, the game's default, or none), ▶ playing it here with its animation on the stage, and Game sound..., My own file... and No sound. Each change is the character's (saved with it, live in a running game); own files go into the mod's sounds/ as they are added.</summary>
	public static class CharacterSoundsPanel
	{
		/// <summary>The panel's kind.</summary>
		public const string Kind = "character_sounds";

		/// <summary>Moments of the modder's own added by name for a character (by its id) that have no sound chosen yet, so their cards show until one is.</summary>
		private static readonly Dictionary<string, List<string>> added = new Dictionary<string, List<string>>();

		/// <summary>Opens the panel for the workbench's character over its stats column (WorkbenchPage.PanelArea; its root without one), its heading on one line ending in "…".</summary>
		public static DockedPanel Open(WorkbenchPage page, RectTransform root, StudioApp app)
		{
			WorkbenchSession session = page.Session;
			DockedPanel panel = null;
			RectTransform over = page.PanelArea ?? root;
			panel = DockedPanel.Open(over, Kind, StudioText.Get("sounds.character.title", ("name", WorkbenchPage.NameOf(session))), content => Fill(content, page, app, () => panel), over == root ? DockedPanel.WorkbenchTop(page) : 0f, DockedPanel.WorkbenchWidth, VolumeControl.Build);
			panel.Heading.enableWordWrapping = false;
			return panel;
		}

		private static void Fill(RectTransform content, WorkbenchPage page, StudioApp app, System.Func<DockedPanel> panel)
		{
			WorkbenchSession session = page.Session;
			CharacterDraft draft = session.Draft;
			WordsUi.Note(content, StudioText.Get("sounds.character.text"));
			SentenceView.WrapChip(content, StudioText.Get("sounds.character.like"), "text", () => PickHero(page, app, panel), 19f).name = "Sounds like";
			List<PanelProblem> problems = SoundChecks.Of(draft, session.Source);
			problems.AddRange(SoundChecks.Unused(session.ModRoot, Checks.GameCheckRun.ProgramEdits(session.ModsRoot)));
			foreach (PanelProblem problem in problems)
			{
				PanelProblem fixing = problem;
				WordsUi.Problem(content, problem, () => Fix(page, app, panel, fixing));
			}
			foreach (SoundMoment moment in CharacterSounds.For(draft.Kind))
			{
				Moment(content, page, app, panel, moment);
			}
			foreach (string own in OwnMoments(draft))
			{
				Moment(content, page, app, panel, new SoundMoment { Key = own, Animation = "Idle" });
			}
			WordsUi.Heading(content, StudioText.Get("sounds.character.own_moment"));
			WordsUi.Note(content, StudioText.Get("sounds.character.own_moment_note"));
			TypedBox.Text(content, "moment", null, "", typed => AddMoment(page.Session, typed, panel), -1f, WordsUi.TextSize, StudioText.Get("sounds.character.own_moment_hint"));
		}

		/// <summary>The character's moments of its own (soundConfig keys the game doesn't play by itself, which cinematics and mods play by name), those with a sound and those added without one yet, in order.</summary>
		public static List<string> OwnMoments(CharacterDraft draft)
		{
			List<string> own = draft.Sounds.Keys.Where(k => CharacterSounds.Moment(k) == null).OrderBy(k => k, System.StringComparer.Ordinal).ToList();
			if (added.TryGetValue(draft.Id ?? "", out List<string> waiting))
			{
				own.AddRange(waiting.Where(k => !own.Contains(k)));
			}
			return own;
		}

		/// <summary>Adds a moment of the modder's own by its name typed (OwnValues.Name; not one of the game's), shown as a card to choose its sound: null when added, else why not.</summary>
		public static string AddMoment(WorkbenchSession session, string typed, System.Func<DockedPanel> panel = null)
		{
			string name = OwnValues.Name(typed, out string problem);
			if (name == null)
			{
				return problem;
			}
			CharacterDraft draft = session.Draft;
			if (CharacterSounds.Moment(name) != null || OwnMoments(draft).Contains(name))
			{
				return StudioText.Sentence(StudioText.Get("sounds.character.own_moment_had", ("name", SoundWordsText.Moment(name))));
			}
			if (!added.TryGetValue(draft.Id ?? "", out List<string> waiting))
			{
				waiting = new List<string>();
				added[draft.Id ?? ""] = waiting;
			}
			waiting.Add(name);
			panel?.Invoke()?.Refill();
			return null;
		}

		private static void Moment(RectTransform content, WorkbenchPage page, StudioApp app, System.Func<DockedPanel> panel, SoundMoment moment)
		{
			WorkbenchSession session = page.Session;
			CharacterDraft draft = session.Draft;
			VerticalLayoutGroup card = WordsUi.Card(content, "Moment " + moment.Key);
			HorizontalLayoutGroup head = Ui.Row(card.transform, 8f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			WordsUi.Play(head.transform, () => Play(page, moment));
			TextMeshProUGUI label = Ui.Text(head.transform, SoundWordsText.Moment(moment.Key), 20f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(label, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(card.transform, Playing(session, moment), WordsUi.TextSize, false, draft.Sounds.ContainsKey(moment.Key) ? "text" : "muted");
			WordsUi.Note(card.transform, SoundWordsText.MomentNote(moment.Key));
			FlowLayout buttons = WordsUi.Chips(card.transform, "Buttons");
			string what = SoundWordsText.Moment(moment.Key);
			SentenceView.Chip(buttons.transform, StudioText.Get("sounds.game_sound"), "text", () => app.ShowDialog(new SoundPickerDialog(session.ModRoot, what, CharacterSounds.Played(draft, moment.Key), name => Set(page, panel, moment.Key, name))), 18f).name = "Game sound";
			string own = ModSoundGroups.OwnName(draft.Id, moment.Key);
			SentenceView.Chip(buttons.transform, StudioText.Get("sounds.own_file"), "text", () => app.ShowDialog(new SoundFileDialog(session.ModRoot, OwnOf(session, moment.Key) ?? own, what, name => Set(page, panel, moment.Key, name))), 18f).name = "Own file";
			if (CharacterSounds.Moment(moment.Key) == null)
			{
				SentenceView.Chip(buttons.transform, StudioText.Get("sounds.character.own_moment_remove"), "text", () => RemoveMoment(page.Session, panel, moment.Key), 18f).name = "Take it away";
			}
			else if (draft.Sounds.ContainsKey(moment.Key))
			{
				SentenceView.Chip(buttons.transform, StudioText.Get("sounds.no_sound"), "text", () => Set(page, panel, moment.Key, null), 18f).name = "No sound";
			}
		}

		/// <summary>Takes a moment of the modder's own away, its sound with it (the character's change when it had one).</summary>
		public static void RemoveMoment(WorkbenchSession session, System.Func<DockedPanel> panel, string moment)
		{
			if (added.TryGetValue(session.Draft.Id ?? "", out List<string> waiting))
			{
				waiting.Remove(moment);
			}
			if (session.Draft.Sounds.Remove(moment))
			{
				session.Touch(WorkbenchChange.Name);
			}
			panel?.Invoke()?.Refill();
		}

		/// <summary>What a moment plays, in words.</summary>
		public static string Playing(WorkbenchSession session, SoundMoment moment)
		{
			CharacterDraft draft = session.Draft;
			if (!draft.Sounds.TryGetValue(moment.Key, out string name))
			{
				return moment.Default != null ? StudioText.Get("sounds.plays_default", ("name", AbilityEditor.SoundWords(moment.Default))) : StudioText.Get("sounds.plays_nothing");
			}
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("sounds.plays_silence");
			}
			ModSoundGroup group = ModSoundGroups.Find(session.ModRoot, name);
			return group != null ? StudioText.Plural("sounds.plays_own", group.Files.Count, ("name", AbilityEditor.SoundWords(group.Name))) : StudioText.Get("sounds.plays_game", ("name", AbilityEditor.SoundWords(name)));
		}

		/// <summary>Sets a moment's sound (null: none), the character's change; the one it plays already, picked again, changes nothing but is still a sound chosen (sound.chosen, so a tutorial's step ticks).</summary>
		public static void Set(WorkbenchPage page, System.Func<DockedPanel> panel, string moment, string name)
		{
			CharacterDraft draft = page.Session.Draft;
			if (name == null)
			{
				if (!draft.Sounds.Remove(moment))
				{
					return;
				}
			}
			else
			{
				if (draft.Sounds.TryGetValue(moment, out string now) && now == name)
				{
					StudioEvents.Raise("sound.chosen", ("moment", moment));
					panel()?.Refill();
					return;
				}
				draft.Sounds[moment] = name;
			}
			page.Session.Touch(WorkbenchChange.Name);
			StudioEvents.Raise("sound.chosen", ("moment", moment));
			panel()?.Refill();
		}

		/// <summary>Plays a moment's animation on the stage and its sound with it.</summary>
		public static void Play(WorkbenchPage page, SoundMoment moment)
		{
			page.PlayAnimation(moment.Animation, WorkbenchAnimations.Label(moment.Animation));
			SoundPlayer.Play(page.Session.ModRoot, CharacterSounds.Played(page.Session.Draft, moment.Key));
		}

		/// <summary>The mod's own sound a moment plays now, if it plays one.</summary>
		private static string OwnOf(WorkbenchSession session, string moment)
		{
			return session.Draft.Sounds.TryGetValue(moment, out string name) && ModSoundGroups.Find(session.ModRoot, name) != null ? name : null;
		}

		private static void PickHero(WorkbenchPage page, StudioApp app, System.Func<DockedPanel> panel)
		{
			WorkbenchSession session = page.Session;
			List<PickerItem> items = new List<PickerItem>();
			ContentCatalogue catalogue = session.Content?.Catalogue;
			foreach (string hero in session.Source?.Heroes ?? new string[0])
			{
				Dictionary<string, string> sounds = GameSounds.OfUnit(hero);
				CatalogueUnit unit = catalogue?.Unit(hero);
				string name = unit != null ? catalogue.Text(unit.nameKey) : null;
				items.Add(new PickerItem { Id = hero, Name = string.IsNullOrEmpty(name) ? hero : name, Detail = StudioText.Plural("sounds.character.like_detail", sounds.Count(s => !string.IsNullOrWhiteSpace(s.Value))) });
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("sounds.character.like_title"), StudioText.Get("sounds.character.like_text"), items, item =>
			{
				Dictionary<string, string> sounds = GameSounds.OfUnit(item.Id);
				page.Session.Draft.Sounds.Clear();
				foreach (KeyValuePair<string, string> sound in sounds)
				{
					page.Session.Draft.Sounds[sound.Key] = sound.Value;
				}
				page.Session.Touch(WorkbenchChange.Name);
				panel()?.Refill();
			}));
		}

		private static void Fix(WorkbenchPage page, StudioApp app, System.Func<DockedPanel> panel, PanelProblem problem)
		{
			WorkbenchSession session = page.Session;
			switch (problem.Fix)
			{
				case PanelProblems.FixUseSound:
					foreach ((string given, string sound) in SoundChecks.Given(problem))
					{
						page.Session.Draft.Sounds[given] = sound;
					}
					page.Session.Touch(WorkbenchChange.Name);
					panel()?.Refill();
					break;
				case PanelProblems.FixPickSound:
					string moment = problem.FixValue("what");
					app.ShowDialog(new SoundPickerDialog(session.ModRoot, SoundWordsText.Moment(moment), null, name => Set(page, panel, moment, name)));
					break;
				case PanelProblems.FixRemoveFile:
					if (Fixed(app, session.ModRoot, problem.FixValue("name"), () => ModSoundGroups.Remove(session.ModRoot, problem.FixValue("name"), problem.FixValue("file"))))
					{
						session.Touch(WorkbenchChange.Name);
					}
					panel()?.Refill();
					break;
				case PanelProblems.FixSettings:
					Fixed(app, session.ModRoot, problem.FixValue("name"), () => DropSettings(session.ModRoot, problem.FixValue("name")));
					panel()?.Refill();
					break;
			}
		}

		/// <summary>Makes a fix to a sound's files (a file taken out, its settings dropped); whether it was made. When the computer won't let it (nothing changed), a dialog says so and why.</summary>
		internal static bool Fixed(StudioApp app, string modRoot, string sound, System.Action fix)
		{
			try
			{
				fix();
				return true;
			}
			catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
			{
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("sounds.fix_failed_title", ("name", NameLine.Marker)), AbilityEditor.SoundWords(sound), null, failed, modRoot));
				return false;
			}
		}

		/// <summary>Takes a sound's settings file away (the game's defaults then), whole or not at all.</summary>
		internal static void DropSettings(string modRoot, string sound)
		{
			ModSoundGroup group = ModSoundGroups.Find(modRoot, sound);
			if (group != null && System.IO.File.Exists(group.SettingsPath))
			{
				ModChange.Run(null, new[] { group.SettingsPath }, modRoot, change => change.Delete(group.SettingsPath));
			}
		}
	}
}
