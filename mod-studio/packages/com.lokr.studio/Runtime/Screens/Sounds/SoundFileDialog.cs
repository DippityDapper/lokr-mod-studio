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
	/// <summary>A sound of the mod's own made from the modder's files: its files (each with its length, ▶ and Take out; several are variations the game picks among), a WAV or OGG typed or pasted and Add (checked first: an MP3 or a file the game can't read is refused, saying why), sound files found in the mod's source folder, its volume slider and loudness (a sound in place of one of the game's plays at the game's own volume instead, which it says); Use it gives its name back. Files go into the mod's sounds/ folder as they are added; Cancel takes a sound away that the dialog made.</summary>
	public sealed class SoundFileDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly string name;

		private readonly string what;

		private readonly Action<string> used;

		private readonly bool existed;

		private readonly bool replacing;

		private string typed = "";

		private string problem;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		/// <summary>The name the list of files is kept by (KeptScrolls).</summary>
		public const string FilesScroll = "files";

		/// <summary>The dialog for the mod's own sound of a name, for a use (a moment's name), used given the name once it has files and Use it is pressed; replacing for files played in place of the game's sound of that name.</summary>
		public SoundFileDialog(string modRoot, string name, string what, Action<string> used, bool replacing = false)
		{
			this.replacing = replacing;
			this.modRoot = modRoot;
			this.name = name;
			this.what = what;
			this.used = used;
			existed = ModSoundGroups.Find(modRoot, name) != null;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("sounds.file.title");

		/// <summary>The sound's name in the mod.</summary>
		public string Name => name;

		/// <summary>What the file picker picks here: a WAV or OGG file, starting at the file typed, else the mod's source folder.</summary>
		public static FileUse Use(string modRoot, string typed)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = "sound",
				Title = StudioText.Get("sounds.file.pick_title"),
				Kind = FilePickKind.File,
				Extensions = SoundFile.Extensions,
				FilterWords = StudioText.Get("sounds.file.filter", ("extensions", StudioText.List(SoundFile.Extensions))),
				FilterName = StudioText.Get("sounds.file.filter_name"),
				Start = string.IsNullOrWhiteSpace(typed) ? null : typed,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot
			};
		}

		/// <summary>Adds a file as one of its variations: checked first (why it can't, in words, or null when added).</summary>
		public string Add(string path)
		{
			path = (path ?? "").Trim().Trim('"', '\'');
			if (path.Length == 0)
			{
				return StudioText.Get("sounds.file.type_first");
			}
			string full;
			try
			{
				full = FilePaths.Typed(path, modRoot);
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			SoundFileInfo info = SoundFile.Inspect(full);
			if (!info.Plays)
			{
				return StudioText.Sentence(SoundWordsText.FileProblem(info.Problem, Path.GetFileName(full), info.Why, "0"));
			}
			return Changing(() => ModSoundGroups.Add(modRoot, name, full));
		}

		/// <summary>Makes a change to the sound's files; why it couldn't (in Mod Studio's words: nothing was changed, the files the computer wouldn't let it change, and how to let it), or null when it was made.</summary>
		private string Changing(Action change)
		{
			try
			{
				change();
				return null;
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				return ModChange.Said(failed, modRoot);
			}
		}

		/// <summary>Lays out the explanation, its files and the files found (scrolling when there are more than three), the path field with Add, the volume slider and loudness, and Cancel and Use it (the tutorials' way on, sounds.file: Use it once it has a file, the path field before).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, replacing ? StudioText.Get("sounds.replace.file_title") : StudioText.Get("sounds.file.title"), 32f, true);
			Ui.Text(panel, replacing ? StudioText.Get("sounds.replace.file_text", ("name", name)) : StudioText.Get("sounds.file.text", ("what", what), ("name", AbilityEditor.SoundWords(name))), WordsUi.TextSize, false, "muted");
			ModSoundGroup group = ModSoundGroups.Find(modRoot, name);
			List<string> found = ModSoundGroups.InSource(modRoot);
			int rows = (group?.Files.Count ?? 0) + Math.Min(4, found.Count);
			Transform lists = panel;
			if (rows > 3)
			{
				ScrollRect scroll = Ui.List(panel, out RectTransform content, 8f);
				Ui.Size(scroll, height: 250f);
				scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
				scroll.viewport.offsetMax = new Vector2(-26f, 0f);
				lists = content;
				scrolls.Keep(FilesScroll, scroll);
			}
			if (group != null)
			{
				WordsUi.Heading(lists, StudioText.Plural("sounds.file.files", group.Files.Count));
				foreach (string file in group.Files)
				{
					HorizontalLayoutGroup row = Ui.Row(lists, 8f, null, "File " + Path.GetFileName(file));
					row.childAlignment = TextAnchor.MiddleLeft;
					string playing = file;
					WordsUi.Play(row.transform, () => SoundPlayer.PlayFile(playing, name, group.Volume));
					SoundFileInfo info = SoundChecks.Inspect(file);
					TextMeshProUGUI line = Ui.Text(row.transform, SoundWordsText.FileLine(info), WordsUi.TextSize, false, info.Problem == null ? "text" : info.Plays ? "slotStatus" : "error", TextAlignmentOptions.MidlineLeft);
					Ui.Size(line, flexibleWidth: 1f).minWidth = 0f;
					WorkbenchUi.Small(row.transform, StudioText.Get("sounds.file.remove"), () =>
					{
						problem = Changing(() => ModSoundGroups.Remove(modRoot, name, playing));
						app.ShowDialog(this);
					}, ButtonKind.Plain, 90f, 40f);
					if (info.Problem == SoundProblems.Long)
					{
						WordsUi.Note(lists, StudioText.Sentence(SoundWordsText.FileProblem(info.Problem, Path.GetFileName(file), info.Why, System.Math.Round(info.Seconds).ToString(System.Globalization.CultureInfo.InvariantCulture))));
					}
				}
			}
			if (found.Count > 0)
			{
				WordsUi.Heading(lists, StudioText.Get("sounds.file.found"));
				foreach (string file in found.Take(4))
				{
					HorizontalLayoutGroup row = Ui.Row(lists, 8f, null, "Found " + Path.GetFileName(file));
					row.childAlignment = TextAnchor.MiddleLeft;
					string chosen = file;
					WordsUi.Play(row.transform, () => SoundPlayer.PlayFile(chosen));
					TextMeshProUGUI path = Ui.Text(row.transform, Path.GetFileName(file), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
					Ui.Size(path, flexibleWidth: 1f).minWidth = 0f;
					WorkbenchUi.Small(row.transform, StudioText.Get("sounds.file.add"), () =>
					{
						problem = Add(chosen);
						app.ShowDialog(this);
					}, ButtonKind.Plain, 90f, 40f);
				}
			}
			Ui.Text(panel, StudioText.Get("sounds.file.path"), WordsUi.TextSize, true, "text");
			TMP_InputField pathField = Ui.TextField(panel, StudioText.Get("sounds.file.hint"), typed, text => typed = text);
			HorizontalLayoutGroup add = Ui.Row(panel, 12f);
			Ui.Space(add.transform);
			FilePicker.Browse(add.transform, app, () => Use(modRoot, typed), path =>
			{
				problem = Add(path);
				app.ShowDialog(this);
			});
			TypedFirst.Needs(Ui.Button(add.transform, group == null ? StudioText.Get("sounds.file.add_first") : StudioText.Get("sounds.file.add"), () =>
			{
				problem = Add(typed);
				if (problem == null)
				{
					typed = "";
				}
				app.ShowDialog(this);
			}, ButtonKind.Primary, 140f), pathField, StudioText.Get("sounds.file.type_first"));
			if (!string.IsNullOrEmpty(problem))
			{
				Ui.Text(panel, problem, WordsUi.TextSize, false, "error");
			}
			if (group != null && !replacing)
			{
				Loudness(panel, app, group);
			}
			else if (replacing)
			{
				WordsUi.Note(panel, StudioText.Get("sounds.replace.volume_note"));
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				if (!existed)
				{
					string why = Changing(() => ModSoundGroups.Delete(modRoot, name));
					if (why != null)
					{
						problem = why;
						app.ShowDialog(this);
						return;
					}
				}
				app.CloseDialog();
			}, ButtonKind.Plain, 170f);
			ThemedButton use = Ui.Button(buttons.transform, StudioText.Get("sounds.file.use"), () =>
			{
				app.CloseDialog();
				used?.Invoke(name);
			}, ButtonKind.Primary, 170f);
			use.interactable = group != null && group.Files.Count > 0;
			Ui.WhyDisabled(use, () => StudioText.Sentence(StudioText.Get("sounds.why.no_file")));
			UiAnchors.Register("sounds.file", use.interactable ? (RectTransform)use.transform : (RectTransform)pathField.transform);
		}

		/// <summary>Its volume slider as chips and its loudness as a stepper, each change written at once.</summary>
		private void Loudness(RectTransform panel, StudioApp app, ModSoundGroup group)
		{
			WordsUi.Heading(panel, StudioText.Get("sounds.file.bus"));
			FlowLayout buses = WordsUi.Chips(panel, "Buses");
			foreach (string bus in SoundBuses.All)
			{
				string chosen = bus;
				WordsUi.Choice(buses.transform, SoundWordsText.Bus(bus), group.Bus == bus, () =>
				{
					problem = Changing(() => ModSoundGroups.SetSettings(modRoot, name, chosen, group.Volume));
					app.ShowDialog(this);
				});
			}
			HorizontalLayoutGroup row = Ui.Row(panel, 12f, null, "Loudness");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI label = Ui.Text(row.transform, StudioText.Get("sounds.file.volume"), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			WordsUi.Stepper(row.transform, StudioText.Get("sounds.percent", ("percent", Mathf.RoundToInt(group.Volume * 100f))), step =>
			{
				problem = Changing(() => ModSoundGroups.SetSettings(modRoot, name, group.Bus, Mathf.Clamp01(group.Volume + step * 0.1f)));
				app.ShowDialog(this);
			});
			OwnValues.NumberBox(row.transform, "loudness", StudioText.Get("sounds.file.volume_typed"), Mathf.RoundToInt(group.Volume * 100f), OwnValues.Loudness, percent =>
			{
				string why = TypeLoudness(percent);
				if (why == null)
				{
					app.ShowDialog(this);
				}
				return why;
			}, 80f, WordsUi.TextSize, "%");
		}

		/// <summary>Sets its loudness to a typed percent (OwnValues.Loudness, written as the game's volume from 0 to 1): null when written, else why not.</summary>
		public string TypeLoudness(double percent)
		{
			double? read = TypedNumber.Read(percent.ToString("R", System.Globalization.CultureInfo.InvariantCulture), OwnValues.Loudness, out string why);
			if (!read.HasValue)
			{
				return why;
			}
			ModSoundGroup group = ModSoundGroups.Find(modRoot, name);
			if (group == null)
			{
				return StudioText.Sentence(StudioText.Get("sounds.why.no_file"));
			}
			problem = Changing(() => ModSoundGroups.SetSettings(modRoot, name, group.Bus, (float)(read.Value / 100.0)));
			return problem;
		}
	}
}
