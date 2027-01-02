using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using Lokr.Studio.Import;
using Lokr.Studio.Share;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Importing older mods (the DLL mod's packs, the BepInEx loader's folders, the Lab's projects) into the mods folder, reached from the mods page (each pack a new mod, or all into one) or a mod's page (all into that mod): pick a whole Mods folder, one pack or single files (FilePicker, or dropped on the window: FileDrop); the list then shows each pack with what it holds and the mod it goes into, each piece ticked with what it becomes and what can't be taken unticked with why (ImportScan, ImportDecide); the options choose one mod or a new one per pack and what happens to an id the game already has; Import writes it a step a frame under a progress bar (ImportRun), checks every character and ability it brought in, and reports each mod's files with the problems found and their fixes (opening the workbench or the ability screen).</summary>
	public sealed class ImportPage : StudioPage
	{
		private enum Stage
		{
			Pick,
			Reading,
			List,
			Running,
			Report
		}

		private readonly string folder;

		private readonly string into;

		private readonly List<string> sources = new List<string>();

		private readonly HashSet<string> open = new HashSet<string>(StringComparer.Ordinal);

		private readonly ImportOptions options;

		private readonly List<ImportChecked> checkedCharacters = new List<ImportChecked>();

		private readonly List<ImportChecked> checkedAbilities = new List<ImportChecked>();

		private Stage stage = Stage.Pick;

		private ImportPlan plan;

		private ImportRun run;

		private ImportReport report;

		private StudioApp app;

		private ScrollRect list;

		private float scroll = 1f;

		private RectTransform bar;

		private TextMeshProUGUI doing;

		private TextMeshProUGUI count;

		private ThemedButton importButton;

		private bool showNotTaken;

		/// <summary>The page importing into a mods folder: into a mod of it (its folder) when given, else into new mods (or one).</summary>
		public ImportPage(string folder, string into = null)
		{
			this.folder = folder;
			this.into = into;
			options = new ImportOptions { ModsFolder = folder, Into = into };
		}

		/// <summary>The page with these files and folders picked already (dropped on the window, a capture).</summary>
		public ImportPage(string folder, string into, IEnumerable<string> picked) : this(folder, into)
		{
			sources.AddRange(picked.Where(p => !string.IsNullOrWhiteSpace(p)));
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("import.title");

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>What it found, once read (null before).</summary>
		public ImportPlan Plan => plan;

		/// <summary>What the import did, once done (null before).</summary>
		public ImportReport Report => report;

		/// <summary>Whether it is reading, importing or checking now.</summary>
		public bool Busy => stage == Stage.Reading || stage == Stage.Running;

		/// <summary>The mods folder imported into.</summary>
		public string ModsFolder => folder;

		/// <summary>Lays out the heading and what the stage shows: picking, reading, the list with its options, the progress, or the report.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			FileDrop.Taker = Take;
			if (stage == Stage.Pick && sources.Count > 0)
			{
				if (Application.isPlaying)
				{
					stage = Stage.Reading;
					app.StartCoroutine(Read());
				}
				else
				{
					ReadNow();
				}
			}
			VerticalLayoutGroup column = Ui.Column(page, 16f, null, "Import page");
			Ui.Stretch((RectTransform)column.transform);
			Heading(column.transform);
			switch (stage)
			{
				case Stage.Pick:
					Pick(column.transform);
					break;
				case Stage.Reading:
					Waiting(column.transform, StudioText.Get("import.reading"), false);
					break;
				case Stage.List:
					Listed(column.transform);
					break;
				case Stage.Running:
					Waiting(column.transform, StudioText.Get("import.running"), true);
					break;
				case Stage.Report:
					Reported(column.transform);
					break;
			}
		}

		/// <summary>The heading: what the page is, where it imports to, and the way back.</summary>
		private void Heading(Transform column)
		{
			HorizontalLayoutGroup head = Ui.Row(column, 16f, null, "Heading");
			head.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("import.heading"), 40f, true, "onBackground");
			StudioMod target = into == null ? null : StudioMods.Read(into);
			TextLines.Cap(Ui.Text(words.transform, target != null ? StudioText.Get("import.into_mod", ("mod", target.Name)) : StudioText.Get("import.into_folder", ("folder", folder)), Ui.BodySize, false, "onBackgroundMuted"), 2);
			if (!Busy)
			{
				UiAnchors.Register("page.back", Ui.Button(head.transform, target != null ? StudioText.Get("import.back_mod") : StudioText.Get("mod.all_mods"), Back, ButtonKind.Plain));
			}
		}

		/// <summary>Goes back where it came from (the mod's page, or the mods), or to the mods once an import is done.</summary>
		private void Back()
		{
			FileDrop.Taker = null;
			StudioMod target = into == null ? null : StudioMods.Read(into);
			app.Show(target != null ? (StudioPage)new ModPage(target) : new ModsPage(folder));
		}

		/// <summary>The first stage: what can be imported, and the pickers (a folder, or files), with dropping on the window when the system allows it.</summary>
		private void Pick(Transform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, null, 10f);
			card.gameObject.name = "Pick";
			Ui.Text(card.transform, StudioText.Get("import.pick.heading"), 28f, true);
			Ui.Text(card.transform, StudioText.Get("import.pick.text"), Ui.BodySize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(card.transform, 12f, null, "Pick buttons");
			UiAnchors.Register("import.pick_folder", Ui.Button(buttons.transform, StudioText.Get("import.pick.folder"), () => PickWith(FilePickKind.Folder), ButtonKind.Primary)).name = "Pick a folder";
			Ui.Button(buttons.transform, StudioText.Get("import.pick.files"), () => PickWith(FilePickKind.FileOrFolder), ButtonKind.Plain).name = "Pick a file";
			Ui.Space(buttons.transform);
			if (FileDrop.Supported)
			{
				Ui.Text(card.transform, StudioText.Get("import.pick.drop"), Ui.BodySize - 2f, false, "muted");
			}
			VerticalLayoutGroup what = Ui.Card(column, null, 8f);
			what.gameObject.name = "What it takes";
			Ui.Text(what.transform, StudioText.Get("import.what.heading"), 26f, true);
			Ui.Text(what.transform, StudioText.Get("import.what.text"), Ui.BodySize - 2f, false, "muted");
		}

		/// <summary>Opens a picker for a folder (a Mods folder or one pack) or a file or folder; what is picked is added and read.</summary>
		private void PickWith(FilePickKind kind)
		{
			FileUse use = new FileUse
			{
				Id = "older-mods",
				Title = kind == FilePickKind.Folder ? StudioText.Get("import.picker.folder_title") : StudioText.Get("import.picker.title"),
				Kind = kind,
				FilterWords = StudioText.Get("import.picker.filter"),
				FilterName = StudioText.Get("import.picker.filter"),
				Default = sources.Count > 0 ? Path.GetDirectoryName(sources.Last()) : null
			};
			FilePicker.Pick(app, use, picked => Take(new[] { picked }));
		}

		/// <summary>Adds files and folders (picked, or dropped on the window) and reads them all again.</summary>
		public void Take(IEnumerable<string> picked)
		{
			if (Busy || stage == Stage.Report)
			{
				return;
			}
			foreach (string path in picked.Where(p => !string.IsNullOrWhiteSpace(p)))
			{
				string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
				if (!sources.Contains(full))
				{
					sources.Add(full);
				}
			}
			if (sources.Count == 0)
			{
				return;
			}
			stage = Stage.Reading;
			app.Show(this);
			Begin(Read());
		}

		/// <summary>Runs work a step a frame on the app (in Play), or all at once (outside it, where nothing runs coroutines: tests).</summary>
		private void Begin(IEnumerator work)
		{
			if (Application.isPlaying)
			{
				app.StartCoroutine(work);
				return;
			}
			while (work.MoveNext())
			{
			}
		}

		/// <summary>Reads what is picked a frame later (so "reading" shows first), then lists it.</summary>
		private IEnumerator Read()
		{
			yield return null;
			yield return null;
			ReadNow();
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Reads what is picked and decides it with the options; the list is next.</summary>
		private void ReadNow()
		{
			try
			{
				plan = ImportScan.Find(sources);
				ImportDecide.Decide(plan, options);
				StudioEvents.Raise("import.read", ("packs", plan.Packs.Count), ("pieces", plan.TakenCount));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogError("STUDIO_IMPORT reading failed: " + exception);
				plan = new ImportPlan();
				plan.Unknown.Add(new ImportItem { Kind = ImportKind.NotTaken, Name = StudioText.List(sources.Select(Path.GetFileName)), Source = "", Problem = exception.Message, Ticked = false });
			}
			stage = Stage.List;
			scroll = 1f;
		}

		/// <summary>A stage waiting on work: its words, and for the import a progress bar with what it does now.</summary>
		private void Waiting(Transform column, string words, bool progress)
		{
			VerticalLayoutGroup card = Ui.Card(column, null, 12f);
			card.gameObject.name = "Working";
			Ui.Text(card.transform, words, 28f, true);
			if (!progress)
			{
				return;
			}
			RectTransform track = Ui.Fill(card.transform, "shade", 1f, "Progress").rectTransform;
			Ui.Size(track, -1f, 28f).minHeight = 28f;
			bar = Ui.Fill(track, "accent", 1f, "Done").rectTransform;
			bar.anchorMin = Vector2.zero;
			bar.anchorMax = new Vector2(run != null ? run.Progress : 0f, 1f);
			bar.offsetMin = bar.offsetMax = Vector2.zero;
			doing = Ui.Text(card.transform, run?.Doing ?? "", Ui.BodySize - 2f, false, "muted");
			TextLines.Cap(doing, 2);
		}

		/// <summary>The list, scrolling as a whole: what was picked (Add more, Start over), the options, each pack's card and what can't be taken; under it, staying in view, how many pieces go into how many mods, Cancel and Import.</summary>
		private void Listed(Transform column)
		{
			list = UiAnchors.Register("import.list", Ui.List(column, out RectTransform content, 12f));
			list.viewport.pivot = new Vector2(0f, 1f);
			Ui.Size(list, flexibleHeight: 1f);
			HorizontalLayoutGroup from = Ui.Row(content, 12f, null, "Picked");
			from.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI picked = Ui.Text(from.transform, StudioText.Get("import.picked", ("files", StudioText.List(Picked()))), Ui.BodySize - 2f, false, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(picked, flexibleWidth: 1f);
			TextLines.Cap(picked, 2);
			WorkbenchUi.Small(from.transform, StudioText.Get("import.add_more"), () => PickWith(FilePickKind.FileOrFolder), ButtonKind.Plain, 120f, 42f).name = "Add more";
			WorkbenchUi.Small(from.transform, StudioText.Get("import.start_over"), () =>
			{
				sources.Clear();
				plan = null;
				open.Clear();
				stage = Stage.Pick;
				app.Show(this);
			}, ButtonKind.Plain, 120f, 42f).name = "Start over";
			Options(content);
			foreach (ImportPack pack in plan.Packs)
			{
				PackCard(content, pack);
			}
			if (plan.Unknown.Count > 0)
			{
				VerticalLayoutGroup unknown = Ui.Card(content, null, 6f);
				unknown.gameObject.name = "Not known";
				Ui.Text(unknown.transform, StudioText.Get("import.unknown"), 24f, true, "error");
				foreach (ImportItem item in plan.Unknown)
				{
					PieceRow(unknown.transform, null, item);
				}
			}
			if (plan.Packs.Count == 0 && plan.Unknown.Count == 0)
			{
				VerticalLayoutGroup none = Ui.Card(content, null, 6f);
				Ui.Text(none.transform, StudioText.Get("import.nothing"), 24f, true);
			}
			HorizontalLayoutGroup act = Ui.Row(column, 12f, null, "Import row");
			act.childAlignment = TextAnchor.MiddleLeft;
			count = Ui.Text(act.transform, "", Ui.BodySize - 2f, false, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(count, flexibleWidth: 1f);
			Ui.Button(act.transform, StudioText.Get("common.cancel"), Back, ButtonKind.Plain, 150f);
			importButton = UiAnchors.Register("import.go", Ui.Button(act.transform, StudioText.Get("import.go"), Import, ButtonKind.Primary, 220f));
			importButton.name = "Import";
			Ui.WhyDisabled(importButton, () => StudioText.Get("import.why_nothing"));
			Counted();
			RestoreScroll();
		}

		/// <summary>What was picked, each by its name, with the folder it is in when another picked has the same name (two Mods folders).</summary>
		private IEnumerable<string> Picked()
		{
			return sources.Select(p => sources.Count(o => Path.GetFileName(o) == Path.GetFileName(p)) > 1 ? Path.GetFileName(Path.GetDirectoryName(p)) + "/" + Path.GetFileName(p) : Path.GetFileName(p));
		}

		/// <summary>Says how many pieces go into how many mods, and greys Import when none is ticked.</summary>
		private void Counted()
		{
			int pieces = plan.TakenCount;
			int mods = plan.Packs.Where(p => p.Items.Any(i => i.Taken)).Select(p => p.Target).Distinct().Count();
			count.text = StudioText.Get("import.count", ("pieces", StudioText.Plural("import.pieces", pieces)), ("mods", StudioText.Plural("import.mods", mods)));
			importButton.interactable = pieces > 0;
		}

		/// <summary>The options: where it goes (a new mod for each pack, or all into one, its name typed; or the mod it was opened from) and what happens to an id the game already has.</summary>
		private void Options(Transform column)
		{
			VerticalLayoutGroup card = UiAnchors.Register("import.options", Ui.Card(column, Ui.Pad(20, 20, 12, 14), 8f));
			card.gameObject.name = "Options";
			if (into == null)
			{
				Ui.Text(card.transform, StudioText.Get("import.where"), 22f, true);
				FlowLayout where = SentenceView.Flow(card.transform, "Where");
				where.wordGap = 10f;
				where.lineGap = 10f;
				Choice(where.transform, StudioText.Get("import.where.each"), !options.OneMod, () => options.OneMod = false).name = "A mod for each";
				Choice(where.transform, StudioText.Get("import.where.one"), options.OneMod, () => options.OneMod = true).name = "All into one";
				if (options.OneMod)
				{
					TMP_InputField name = Ui.TextField(card.transform, StudioText.Get("import.where.one_name"), options.OneModName ?? StudioText.Get("import.one_mod_default"), null);
					name.onEndEdit.AddListener(text =>
					{
						options.OneModName = text;
						Decided();
					});
				}
			}
			Ui.Text(card.transform, StudioText.Get("import.taken"), 22f, true);
			FlowLayout taken = SentenceView.Flow(card.transform, "Taken ids");
			taken.wordGap = 10f;
			taken.lineGap = 10f;
			Choice(taken.transform, StudioText.Get("import.taken.replace"), !options.RenameTaken, () => options.RenameTaken = false).name = "Replace the game's";
			Choice(taken.transform, StudioText.Get("import.taken.rename"), options.RenameTaken, () => options.RenameTaken = true).name = "Rename mine";
			Ui.Text(card.transform, StudioText.Get("import.taken.text"), Ui.BodySize - 4f, false, "muted");
		}

		/// <summary>A choice's button: picked (blue) when chosen, else choosing it (and deciding the plan again) when clicked.</summary>
		private ThemedButton Choice(Transform row, string text, bool chosen, Action choose)
		{
			return Ui.Button(row, text, () =>
			{
				if (!chosen)
				{
					choose();
					Decided();
				}
			}, chosen ? ButtonKind.Primary : ButtonKind.Plain);
		}

		/// <summary>Decides the plan again (an option or a tick changed) and lays the list out again where it was scrolled to.</summary>
		private void Decided()
		{
			ImportDecide.Decide(plan, options);
			KeepScroll();
			app.Show(this);
		}

		private void KeepScroll()
		{
			scroll = list != null ? list.verticalNormalizedPosition : 1f;
		}

		private void RestoreScroll()
		{
			if (list == null)
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			list.verticalNormalizedPosition = scroll;
		}

		/// <summary>A pack's card: its name and the mod it goes into, what it holds, how many pieces can't be taken, Tick all, and its pieces when shown.</summary>
		private void PackCard(Transform content, ImportPack pack)
		{
			VerticalLayoutGroup card = Ui.Card(content, null, 6f);
			card.gameObject.name = "Pack " + Path.GetFileName(pack.Folder);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f);
			row.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup about = Ui.Column(row.transform, 2f);
			Ui.Size(about, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(about.transform, Path.GetFileName(pack.Folder), 26f, true), 2);
			string goes = !pack.Items.Any(i => i.Taken) ? StudioText.Get("import.pack.nothing_taken") : pack.NewMod ? StudioText.Get("import.pack.new_mod", ("mod", ImportDecide.ModName(pack))) : pack.Earlier != null ? StudioText.Get("import.pack.again", ("mod", ImportDecide.ModName(pack))) : StudioText.Get("import.pack.into", ("mod", ImportDecide.ModName(pack)));
			TextLines.Cap(Ui.Text(about.transform, StudioText.Get("import.pack.line", ("format", Format(pack.Format)), ("goes", goes)), Ui.BodySize - 4f, false, "muted"), 2);
			bool shown = open.Contains(pack.Folder);
			int pieces = pack.Items.Count;
			WorkbenchUi.Small(row.transform, shown ? StudioText.Get("import.pack.hide") : StudioText.Plural("import.pack.show", pieces), () =>
			{
				if (!open.Remove(pack.Folder))
				{
					open.Add(pack.Folder);
				}
				KeepScroll();
				app.Show(this);
			}, ButtonKind.Plain, 120f, 40f).name = "Show pieces";
			TextLines.Cap(Ui.Text(card.transform, Holds(pack), Ui.BodySize - 2f, false, "text"), 3);
			int left = pack.Items.Count(i => i.Problem != null);
			int unticked = pack.Items.Count(i => i.Problem == null && !i.Ticked);
			if (left > 0 && unticked > 0)
			{
				Ui.Text(card.transform, StudioText.Get("import.pack.left", ("left", StudioText.Plural("import.pack.cant", left)), ("unticked", StudioText.Plural("import.pack.unticked", unticked))), Ui.BodySize - 4f, false, "error");
			}
			else if (left > 0)
			{
				Ui.Text(card.transform, StudioText.Sentence(StudioText.Plural("import.pack.cant", left)), Ui.BodySize - 4f, false, "error");
			}
			else if (unticked > 0)
			{
				Ui.Text(card.transform, StudioText.Sentence(StudioText.Plural("import.pack.unticked", unticked)), Ui.BodySize - 4f, false, "muted");
			}
			if (!shown)
			{
				return;
			}
			HorizontalLayoutGroup ticks = Ui.Row(card.transform, 10f, null, "Ticks");
			WorkbenchUi.Small(ticks.transform, StudioText.Get("import.pack.tick_all"), () => TickAll(pack, true), ButtonKind.Plain, 100f, 38f);
			WorkbenchUi.Small(ticks.transform, StudioText.Get("import.pack.untick_all"), () => TickAll(pack, false), ButtonKind.Plain, 100f, 38f);
			Ui.Space(ticks.transform);
			foreach (ImportItem item in pack.Items.OrderBy(i => i.Problem != null ? 1 : 0).ThenBy(i => (int)i.Kind))
			{
				PieceRow(card.transform, pack, item);
			}
		}

		/// <summary>A pack's format in words.</summary>
		public static string Format(ImportFormat format)
		{
			switch (format)
			{
				case ImportFormat.Shared:
					return StudioText.Get("import.pack.format_shared");
				case ImportFormat.LabProjects:
					return StudioText.Get("import.pack.format_lab");
				case ImportFormat.LabProject:
					return StudioText.Get("import.pack.format_lab_project");
				case ImportFormat.Loose:
					return StudioText.Get("import.pack.format_loose");
				default:
					return StudioText.Get("import.pack.format_old");
			}
		}

		/// <summary>What a pack holds, in words: its heroes by name, enemies, abilities, portraits, sounds, new looks, text tables, adventures, atlases and other pieces, those it has none of left out.</summary>
		public static string Holds(ImportPack pack)
		{
			List<string> parts = new List<string>();
			List<string> heroes = pack.Heroes.ToList();
			if (heroes.Count > 0)
			{
				parts.Add(StudioText.Plural("import.holds.heroes", heroes.Count, ("names", StudioText.List(heroes))));
			}
			Add(parts, "import.holds.enemies", pack.Enemies);
			Add(parts, "import.holds.abilities", pack.Abilities);
			Add(parts, "import.holds.portraits", pack.Count(ImportKind.Portrait));
			Add(parts, "import.holds.sounds", pack.Count(ImportKind.Sounds));
			Add(parts, "import.holds.reskins", pack.Count(ImportKind.Reskin));
			Add(parts, "import.holds.icons", pack.Count(ImportKind.Icon));
			Add(parts, "import.holds.texts", pack.Count(ImportKind.Text));
			Add(parts, "import.holds.adventures", pack.Count(ImportKind.Adventure));
			Add(parts, "import.holds.atlases", pack.Count(ImportKind.Atlas));
			Add(parts, "import.holds.encounters", pack.Count(ImportKind.Encounter));
			Add(parts, "import.holds.others", pack.Count(ImportKind.Roster) == 0 ? pack.Items.Count(i => i.Problem == null && (i.Kind == ImportKind.Effect || i.Kind == ImportKind.Projectile || i.Kind == ImportKind.Rig || i.Kind == ImportKind.Language)) : pack.Items.Count(i => i.Problem == null && (i.Kind == ImportKind.Roster || i.Kind == ImportKind.Effect || i.Kind == ImportKind.Projectile || i.Kind == ImportKind.Rig || i.Kind == ImportKind.Language)));
			return parts.Count == 0 ? StudioText.Get("import.holds.nothing") : StudioText.List(parts);
		}

		private static void Add(List<string> parts, string key, int count)
		{
			if (count > 0)
			{
				switch (key)
				{
					case "import.holds.enemies":
						parts.Add(StudioText.Plural("import.holds.enemies", count));
						break;
					case "import.holds.abilities":
						parts.Add(StudioText.Plural("import.holds.abilities", count));
						break;
					case "import.holds.portraits":
						parts.Add(StudioText.Plural("import.holds.portraits", count));
						break;
					case "import.holds.sounds":
						parts.Add(StudioText.Plural("import.holds.sounds", count));
						break;
					case "import.holds.reskins":
						parts.Add(StudioText.Plural("import.holds.reskins", count));
						break;
					case "import.holds.icons":
						parts.Add(StudioText.Plural("import.holds.icons", count));
						break;
					case "import.holds.texts":
						parts.Add(StudioText.Plural("import.holds.texts", count));
						break;
					case "import.holds.encounters":
						parts.Add(StudioText.Plural("import.holds.encounters", count));
						break;
					case "import.holds.adventures":
						parts.Add(StudioText.Plural("import.holds.adventures", count));
						break;
					case "import.holds.atlases":
						parts.Add(StudioText.Plural("import.holds.atlases", count));
						break;
					default:
						parts.Add(StudioText.Plural("import.holds.others", count));
						break;
				}
			}
		}

		/// <summary>Ticks or unticks every piece of a pack that can be taken.</summary>
		private void TickAll(ImportPack pack, bool ticked)
		{
			foreach (ImportItem item in pack.Items.Where(i => i.Problem == null))
			{
				item.Ticked = ticked;
			}
			Decided();
		}

		/// <summary>A piece's row: its tick (only one that can be taken), its kind and name, and under them what it becomes or why it can't be taken (a Lab adventure's or atlas's on up to ten lines: its files and what isn't kept).</summary>
		private void PieceRow(Transform parent, ImportPack pack, ImportItem item)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 10f, Ui.Pad(4, 4, 2, 2), "Piece " + item.Source);
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			Image box = Ui.Image(row.transform, item.Problem != null ? "check_off" : item.Ticked ? "check_on" : "check_off", null, "Check");
			LayoutElement boxSize = Ui.Size(box, 26f, 26f);
			boxSize.minWidth = boxSize.minHeight = 26f;
			box.color = item.Problem != null ? new Color(1f, 1f, 1f, 0.3f) : Color.white;
			VerticalLayoutGroup words = Ui.Column(row.transform, 1f);
			Ui.Size(words, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(words.transform, StudioText.Get("import.piece", ("kind", Kind(item.Kind)), ("name", item.Name)), Ui.BodySize - 4f, true, item.Problem != null ? "muted" : "text"), 2);
			TextLines.Cap(Ui.Text(words.transform, item.Source, 16f, false, "muted"), 1);
			string under = item.Problem != null ? StudioText.Sentence(item.Problem) : item.Becomes != null ? StudioText.Get("import.becomes", ("becomes", item.Becomes)) : null;
			if (under != null)
			{
				TextLines.Cap(Ui.Text(words.transform, under, 17f, false, item.Problem != null ? "error" : "muted"), item.Kind == ImportKind.Adventure || item.Kind == ImportKind.Atlas || item.Kind == ImportKind.Encounter ? 10 : 4);
			}
			if (item.Problem != null || pack == null)
			{
				return;
			}
			Button toggle = row.gameObject.AddComponent<Button>();
			toggle.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			toggle.targetGraphic = catcher;
			toggle.onClick.AddListener(() =>
			{
				item.Ticked = !item.Ticked;
				box.sprite = StudioTheme.Current.SpriteOf(item.Ticked ? "check_on" : "check_off");
				StudioSound.Play("switch");
				ImportDecide.Decide(plan, options);
				Counted();
			});
		}

		/// <summary>A piece's kind in words.</summary>
		public static string Kind(ImportKind kind)
		{
			switch (kind)
			{
				case ImportKind.Units:
					return StudioText.Get("import.kind.units");
				case ImportKind.Abilities:
					return StudioText.Get("import.kind.abilities");
				case ImportKind.Roster:
					return StudioText.Get("import.kind.roster");
				case ImportKind.Icon:
					return StudioText.Get("import.kind.icon");
				case ImportKind.Portrait:
					return StudioText.Get("import.kind.portrait");
				case ImportKind.Sounds:
					return StudioText.Get("import.kind.sounds");
				case ImportKind.Reskin:
					return StudioText.Get("import.kind.reskin");
				case ImportKind.Text:
					return StudioText.Get("import.kind.text");
				case ImportKind.Language:
					return StudioText.Get("import.kind.language");
				case ImportKind.Effect:
					return StudioText.Get("import.kind.effect");
				case ImportKind.Projectile:
					return StudioText.Get("import.kind.projectile");
				case ImportKind.Rig:
					return StudioText.Get("import.kind.rig");
				case ImportKind.Script:
					return StudioText.Get("import.kind.script");
				case ImportKind.Adventure:
					return StudioText.Get("import.kind.adventure");
				case ImportKind.Atlas:
					return StudioText.Get("import.kind.atlas");
				case ImportKind.Encounter:
					return StudioText.Get("import.kind.encounter");
				case ImportKind.Project:
					return StudioText.Get("import.kind.project");
				default:
					return StudioText.Get("import.kind.other");
			}
		}

		/// <summary>Shows a pack's pieces in the list (its folder, as found), the list from its top.</summary>
		public void ShowPieces(string packFolder)
		{
			open.Add(packFolder);
			scroll = 1f;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Starts the import (Import's button): the progress shows, the work runs a step a frame (ImportRun), then the checks, then the report.</summary>
		public void Import()
		{
			if (plan == null || plan.TakenCount == 0 || Busy)
			{
				return;
			}
			ImportDecide.Decide(plan, options);
			run = new ImportRun(plan, options);
			stage = Stage.Running;
			app.Show(this);
			Begin(Running());
		}

		/// <summary>Runs the import and the checks a step a frame, moving the bar, then shows the report (the content read again, so every screen sees the new mods).</summary>
		private IEnumerator Running()
		{
			IEnumerator steps = run.Steps();
			while (true)
			{
				bool more;
				try
				{
					more = steps.MoveNext();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogError("STUDIO_IMPORT failed: " + exception);
					run.Report.Problems.Add(exception.Message);
					more = false;
				}
				Moved(run.Progress * 0.85f, run.Doing);
				if (!more)
				{
					break;
				}
				yield return null;
			}
			report = run.Report;
			IEnumerator checks = ImportChecks.Run(report, checkedCharacters, checkedAbilities, (progress, words) => Moved(0.85f + progress * 0.15f, words));
			while (true)
			{
				bool more;
				try
				{
					more = checks.MoveNext();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogError("STUDIO_IMPORT checks failed: " + exception);
					more = false;
				}
				if (!more)
				{
					break;
				}
				yield return null;
			}
			ForgetDrafts(report);
			Debug.Log("STUDIO_IMPORT done: " + report.Imported + " pieces into " + report.Mods.Count + " mod(s), " + report.Mods.Sum(m => m.Written.Count) + " files written, " + report.Mods.Sum(m => m.Kept.Count) + " kept, " + report.Problems.Count + " problem(s)");
			StudioEvents.Raise("import.done", ("mods", report.Mods.Count), ("pieces", report.Imported));
			stage = Stage.Report;
			scroll = 1f;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Moves the progress bar and says what is done now.</summary>
		private void Moved(float progress, string words)
		{
			if (bar != null)
			{
				bar.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
			}
			if (doing != null)
			{
				doing.text = words ?? "";
			}
		}

		/// <summary>Forgets the drafts the adventure, atlas, map, encounter and battlefield screens keep of what an import wrote again, when they hold no change of the modder's (so the screens read the files the import wrote; one with unsaved changes stays as it is).</summary>
		public static void ForgetDrafts(ImportReport report)
		{
			foreach (ImportModResult mod in report.Mods)
			{
				foreach (string id in mod.Adventures.Where(a => AdventureScreen.Kept(mod.Root, a) is AdventureDraft draft && !draft.Unsaved))
				{
					AdventureScreen.Forget(mod.Root, id);
				}
				foreach (string id in mod.Atlases.Where(a => AtlasScreen.Kept(mod.Root, a) is AtlasDraft draft && !draft.Unsaved))
				{
					AtlasScreen.Forget(mod.Root, id);
				}
				foreach (string id in mod.Maps.Where(m => MapScreen.Kept(mod.Root, m) is Lokr.Studio.Maps.MapDraft draft && !draft.Unsaved))
				{
					MapScreen.Forget(mod.Root, id);
				}
				foreach (string id in mod.Encounters.Where(e => EncounterScreen.Kept(mod.Root, e, false) is Encounters.EncounterDraft draft && !draft.Unsaved))
				{
					EncounterScreen.Forget(mod.Root, id, false);
				}
				foreach (string id in mod.Encounters.Where(b => BattlefieldScreen.Kept(mod.Root, b) is Battlefields.BattlefieldDraft draft && !draft.Unsaved))
				{
					BattlefieldScreen.Forget(mod.Root, id);
				}
			}
		}

		/// <summary>The report: what was imported into which mods (their files, what was kept), each character with its problems and their fixes and Open, the abilities with theirs, what went wrong, and the pieces not taken; Import more and Done.</summary>
		private void Reported(Transform column)
		{
			list = Ui.List(column, out RectTransform content, 12f);
			list.name = "Import report";
			list.viewport.pivot = new Vector2(0f, 1f);
			Ui.Size(list, flexibleHeight: 1f);
			VerticalLayoutGroup summary = Ui.Card(content, null, 6f);
			summary.gameObject.name = "Summary";
			Ui.Text(summary.transform, StudioText.Get("import.report.heading"), 28f, true);
			Ui.Text(summary.transform, StudioText.Get("import.report.summary", ("pieces", StudioText.Plural("import.pieces", report.Imported)), ("mods", StudioText.Plural("import.mods", report.Mods.Count)), ("written", StudioText.Plural("import.report.files", report.Mods.Sum(m => m.Written.Count))), ("unchanged", report.Mods.Sum(m => m.Unchanged.Count))), Ui.BodySize - 2f, false, "muted");
			int kept = report.Mods.Sum(m => m.Kept.Count + m.KeptText);
			if (kept > 0)
			{
				Ui.Text(summary.transform, StudioText.Plural("import.report.kept", kept), Ui.BodySize - 2f, false, "muted");
			}
			foreach (ImportModResult mod in report.Mods)
			{
				ModCard(content, mod);
			}
			if (report.GameErrors.Count > 0)
			{
				VerticalLayoutGroup game = Ui.Card(content, null, 4f);
				game.gameObject.name = "The game says";
				Ui.Text(game.transform, StudioText.Plural("import.report.game_errors", report.GameErrors.Count), 24f, true, "error");
				Ui.Text(game.transform, StudioText.Get("import.report.game_errors_text"), 18f, false, "muted");
				foreach (string error in report.GameErrors.Take(40))
				{
					TextLines.Cap(Ui.Text(game.transform, error, 17f, false, "text"), 3);
				}
			}
			if (report.Problems.Count > 0)
			{
				VerticalLayoutGroup problems = Ui.Card(content, null, 4f);
				problems.gameObject.name = "Problems";
				Ui.Text(problems.transform, StudioText.Plural("import.report.problems", report.Problems.Count), 24f, true, "error");
				foreach (string problem in report.Problems.Take(60))
				{
					TextLines.Cap(Ui.Text(problems.transform, StudioText.Sentence(problem), 18f, false, "text"), 3);
				}
			}
			List<ImportItem> notTaken = report.NotTaken.Where(i => i.Problem != null).ToList();
			if (notTaken.Count > 0)
			{
				VerticalLayoutGroup left = Ui.Card(content, null, 4f);
				left.gameObject.name = "Not taken";
				HorizontalLayoutGroup head = Ui.Row(left.transform, 12f);
				Ui.Size(Ui.Text(head.transform, StudioText.Plural("import.report.not_taken", notTaken.Count), 24f, true), flexibleWidth: 1f);
				WorkbenchUi.Small(head.transform, showNotTaken ? StudioText.Get("import.pack.hide") : StudioText.Get("import.report.show"), () =>
				{
					showNotTaken = !showNotTaken;
					KeepScroll();
					app.Show(this);
				}, ButtonKind.Plain, 100f, 40f);
				if (showNotTaken)
				{
					foreach (ImportItem item in notTaken)
					{
						PieceRow(left.transform, null, item);
					}
				}
			}
			HorizontalLayoutGroup act = Ui.Row(column, 12f, null, "Report buttons");
			Ui.Space(act.transform);
			Ui.Button(act.transform, StudioText.Get("import.more"), () =>
			{
				sources.Clear();
				plan = null;
				report = null;
				open.Clear();
				checkedCharacters.Clear();
				checkedAbilities.Clear();
				stage = Stage.Pick;
				app.Show(this);
			}, ButtonKind.Plain, 200f).name = "Import more";
			UiAnchors.Register("import.done", Ui.Button(act.transform, StudioText.Get("import.done"), Back, ButtonKind.Primary, 180f)).name = "Done";
			RestoreScroll();
		}

		/// <summary>A mod's card in the report: its name (new or not), its files, the files kept as the modder changed them since an earlier import, Open mod and Abilities; each character it got with its problems (errors and warnings, each with its fix) and Open; its abilities' problems with their fixes; the adventures, atlases and maps it got with what the game's checks found in them.</summary>
		private void ModCard(Transform content, ImportModResult mod)
		{
			VerticalLayoutGroup card = Ui.Card(content, null, 6f);
			card.gameObject.name = "Mod " + Path.GetFileName(mod.Root);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f);
			row.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup about = Ui.Column(row.transform, 2f);
			Ui.Size(about, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(about.transform, mod.Name, 26f, true), 2);
			string files = StudioText.Plural("import.report.files", mod.Written.Count);
			string characters = StudioText.Plural("mods.characters", mod.Characters.Count);
			string abilityCount = StudioText.Plural("import.holds.abilities", mod.Abilities.Count);
			Ui.Text(about.transform, mod.Made ? StudioText.Get("import.report.mod_new", ("written", files), ("characters", characters), ("abilities", abilityCount)) : StudioText.Get("import.report.mod_again", ("written", files), ("kept", mod.Kept.Count + mod.KeptText), ("characters", characters), ("abilities", abilityCount)), Ui.BodySize - 4f, false, "muted");
			if (mod.Replaces.Count > 0)
			{
				TextLines.Cap(Ui.Text(about.transform, StudioText.Get("import.report.replaces", ("ids", StudioText.List(mod.Replaces.Distinct()))), Ui.BodySize - 4f, false, "muted"), 3);
			}
			if (mod.Kept.Count > 0)
			{
				TextLines.Cap(Ui.Text(about.transform, StudioText.Get("import.report.kept_files", ("files", StudioText.List(mod.Kept))), Ui.BodySize - 4f, false, "muted"), 3);
			}
			string root = mod.Root;
			WorkbenchUi.Small(row.transform, StudioText.Get("mod.abilities"), () => AbilitySentenceScreen.Open(app, root, mod.Abilities.FirstOrDefault() ?? AbilityFiles.List(root).Select(a => a.id).FirstOrDefault(), null, null), ButtonKind.Plain, 120f, 42f).name = "Abilities";
			ThemedButton openMod = WorkbenchUi.Small(row.transform, StudioText.Get("import.report.open_mod"), () =>
			{
				FileDrop.Taker = null;
				StudioMod opened = StudioMods.Read(root);
				if (opened != null)
				{
					app.Show(new ModPage(opened));
				}
			}, ButtonKind.Primary, 140f, 42f);
			openMod.name = "Open mod";
			UiAnchors.Register("import.open_mod", openMod);
			foreach (ImportChecked character in checkedCharacters.Where(c => c.ModRoot == root))
			{
				CharacterRow(card.transform, character);
			}
			List<ImportChecked> abilities = checkedAbilities.Where(a => a.ModRoot == root && a.Problems > 0).ToList();
			if (abilities.Count > 0)
			{
				Ui.Text(card.transform, StudioText.Plural("import.report.ability_problems", abilities.Count), 20f, true, "text");
				foreach (ImportChecked ability in abilities)
				{
					AbilityRow(card.transform, ability);
				}
			}
			if (mod.GotAdventures)
			{
				AdventuresRow(card.transform, mod);
			}
		}

		/// <summary>The adventures, atlases, maps and fights a mod got, in the report: how many of each with Adventures (its Adventures page), then what the game's checks found in them (ModAdventureChecks), each with where it is and Open (its screen), or that they found nothing.</summary>
		private void AdventuresRow(Transform card, ImportModResult mod)
		{
			VerticalLayoutGroup box = Ui.Column(card, 2f, Ui.Pad(14, 4, 6, 6), "Adventures");
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f);
			row.childAlignment = TextAnchor.MiddleLeft;
			List<string> things = new List<string>();
			if (mod.Adventures.Count > 0)
			{
				things.Add(StudioText.Plural("import.holds.adventures", mod.Adventures.Count));
			}
			if (mod.Atlases.Count > 0)
			{
				things.Add(StudioText.Plural("import.holds.atlases", mod.Atlases.Count));
			}
			if (mod.Maps.Count > 0)
			{
				things.Add(StudioText.Plural("import.report.maps", mod.Maps.Count));
			}
			if (mod.Encounters.Count > 0)
			{
				things.Add(StudioText.Plural("import.holds.encounters", mod.Encounters.Count));
			}
			TextMeshProUGUI said = Ui.Text(row.transform, StudioText.Get("import.report.adventures", ("things", StudioText.List(things))), Ui.BodySize - 2f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f);
			TextLines.Cap(said, 2);
			string root = mod.Root;
			WorkbenchUi.Small(row.transform, StudioText.Get("import.report.adventures_open"), () =>
			{
				FileDrop.Taker = null;
				StudioMod opened = StudioMods.Read(root);
				if (opened != null)
				{
					app.Show(new AdventuresPage(opened));
				}
			}, ButtonKind.Plain, 140f, 40f).name = "Adventures";
			if (mod.AdventureFindings.Count == 0)
			{
				Ui.Text(box.transform, StudioText.Get("import.report.adventures_clean"), 18f, false, "ok");
				return;
			}
			Ui.Text(box.transform, StudioText.Plural("import.report.adventure_problems", mod.AdventureFindings.Count), 20f, true, "text");
			foreach (ModAdventureFinding finding in mod.AdventureFindings.Take(20))
			{
				HorizontalLayoutGroup line = Ui.Row(box.transform, 10f, Ui.Pad(12, 0, 0, 0));
				line.childAlignment = TextAnchor.MiddleLeft;
				ShareFinding shown = new ShareFinding { Where = ShareChecks.WhereOf(finding.Kind), Id = finding.Id, Name = finding.Id, Text = finding.Text };
				TextMeshProUGUI words = Ui.Text(line.transform, StudioText.Get("import.report.adventure_finding", ("thing", SharePage.Where(shown)), ("text", StudioText.Sentence(finding.Text))), 18f, false, finding.Error ? "error" : "text", TextAlignmentOptions.MidlineLeft);
				Ui.Size(words, flexibleWidth: 1f);
				TextLines.Cap(words, 3);
				if (finding.Kind != AdventureThing.Quest)
				{
					ModAdventureFinding opening = finding;
					WorkbenchUi.Small(line.transform, StudioText.Get("common.open"), () => OpenThing(root, opening), ButtonKind.Plain, 100f, 38f).name = "Open " + finding.Kind + " " + finding.Id;
				}
			}
		}

		/// <summary>Opens an imported adventure, atlas, map, encounter or battlefield on its screen.</summary>
		private void OpenThing(string root, ModAdventureFinding finding)
		{
			FileDrop.Taker = null;
			switch (finding.Kind)
			{
				case AdventureThing.Atlas:
					AtlasScreen.Open(app, root, finding.Id);
					break;
				case AdventureThing.Map:
					MapScreen.Open(app, root, finding.Id);
					break;
				case AdventureThing.Encounter:
					EncounterScreen.Open(app, root, finding.Id, Encounters.EncounterFiles.Of(root).FirstOrDefault(e => e.Id == finding.Id)?.ChangesGame ?? false);
					break;
				case AdventureThing.Battlefield:
					BattlefieldScreen.Open(app, root, finding.Id);
					break;
				default:
					AdventureScreen.Open(app, root, finding.Id);
					break;
			}
		}

		/// <summary>A character's row in the report: its name, kind and id, Open, and each problem the checks found with its fix (the workbench opened on it, the fix applied there).</summary>
		private void CharacterRow(Transform card, ImportChecked character)
		{
			VerticalLayoutGroup box = Ui.Column(card, 2f, Ui.Pad(14, 4, 6, 6), "Character " + character.Id);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, StudioText.Get("import.report.character", ("name", character.Name), ("kind", character.Kind), ("id", character.Id)), Ui.BodySize - 2f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(name, flexibleWidth: 1f);
			TextLines.Cap(name, 2);
			if (character.Problems == 0)
			{
				Ui.Text(row.transform, StudioText.Get("import.report.clean"), 18f, false, "ok", TextAlignmentOptions.MidlineRight);
			}
			string root = character.ModRoot;
			string id = character.Id;
			WorkbenchUi.Small(row.transform, StudioText.Get("common.open"), () => OpenCharacter(root, id, null), ButtonKind.Plain, 100f, 40f).name = "Open " + id;
			if (character.Unreadable != null)
			{
				Ui.Text(box.transform, StudioText.Sentence(character.Unreadable), 18f, false, "error");
			}
			foreach (CharacterProblem problem in character.CharacterProblems)
			{
				HorizontalLayoutGroup line = Ui.Row(box.transform, 10f, Ui.Pad(12, 0, 0, 0));
				line.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(line.transform, StudioText.Sentence(CharacterWords.Problem(problem)), 18f, false, problem.Severity == ProblemSeverity.Error ? "error" : problem.Severity == ProblemSeverity.Warning ? "text" : "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(said, flexibleWidth: 1f);
				TextLines.Cap(said, 3);
				string fix = CharacterWords.Fix(problem);
				if (!string.IsNullOrEmpty(fix))
				{
					CharacterProblem fixing = problem;
					WorkbenchUi.Small(line.transform, fix, () => OpenCharacter(root, id, fixing), ButtonKind.Plain, 100f, 38f).name = "Fix " + problem.Code;
				}
			}
		}

		/// <summary>An ability's row in the report: its id, each problem with its own fix when the checks give one (the file changed at once), and Open.</summary>
		private void AbilityRow(Transform card, ImportChecked ability)
		{
			VerticalLayoutGroup box = Ui.Column(card, 2f, Ui.Pad(14, 4, 4, 4), "Ability " + ability.Id);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, ability.Name, Ui.BodySize - 4f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(name, flexibleWidth: 1f);
			string root = ability.ModRoot;
			string id = ability.Id;
			WorkbenchUi.Small(row.transform, StudioText.Get("common.open"), () =>
			{
				FileDrop.Taker = null;
				AbilitySentenceScreen.Open(app, root, id, null, null);
			}, ButtonKind.Plain, 100f, 38f).name = "Open " + id;
			foreach (AbilityProblem problem in ability.AbilityProblems)
			{
				HorizontalLayoutGroup line = Ui.Row(box.transform, 10f, Ui.Pad(12, 0, 0, 0));
				line.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(line.transform, StudioText.Sentence(AbilityWords.Problem(problem)), 17f, false, problem.Level == ProblemLevel.Error ? "error" : "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(said, flexibleWidth: 1f);
				TextLines.Cap(said, 3);
				if (problem.Fixed != null)
				{
					AbilityProblem fixing = problem;
					WorkbenchUi.Small(line.transform, StudioText.Get("import.report.fix"), () =>
					{
						if (ImportChecks.FixAbility(root, id, fixing))
						{
							ImportChecks.Again(ability);
						}
						KeepScroll();
						app.Show(this);
					}, ButtonKind.Plain, 90f, 36f).name = "Fix " + problem.Code;
				}
			}
		}

		/// <summary>Opens a character on the workbench, a problem's fix applied there when given (its picker or field opened for one done by hand).</summary>
		private void OpenCharacter(string root, string id, CharacterProblem fix)
		{
			WorkbenchSession session = WorkbenchSession.Of(root, id, ContentCharacterSource.Game);
			if (session == null)
			{
				return;
			}
			FileDrop.Taker = null;
			WorkbenchPage page = new WorkbenchPage(session);
			app.Show(page);
			if (fix != null)
			{
				page.FixProblem(fix);
			}
		}
	}
}
