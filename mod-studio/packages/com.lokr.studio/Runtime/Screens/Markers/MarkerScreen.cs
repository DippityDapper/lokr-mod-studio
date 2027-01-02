using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Drafts;
using Lokr.Studio.Markers;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The marker screen: one of a mod's node markers (marker.json, which a quest shows with "visual"): a live preview built by the game's own ModMarkers.Build on a stage of its own, fading in and switched to each state by the game's marker (ModMarkerVisual: "Plays first…" once, then "Then shows…"), its sound played by Mod Studio's player; each state in words (the game's default, solved and escaped, and its own), "Plays first…", "Then shows…" (a picture of the modder's, still or animated) and a sound; where it stands on its node and its size; the quests that show it; what the game's rules find. Every change one step of Undo; Save writes marker.json and its pictures into its folder.</summary>
	public sealed class MarkerScreen : DraftScreen
	{
		/// <summary>The side of a state's pictures in its card, in canvas units.</summary>
		public const float PictureSide = 72f;

		/// <summary>The preview's size, in canvas units.</summary>
		public static readonly Vector2 PreviewSize = new Vector2(420f, 300f);

		private static readonly Dictionary<string, MarkerDraft> kept = new Dictionary<string, MarkerDraft>(StringComparer.Ordinal);

		private readonly MarkerDraft draft;

		private PreviewStage stage;

		private RectTransform checks;

		private string showing = "default";

		/// <summary>The screen of a marker being changed (kept while the program runs).</summary>
		public MarkerScreen(MarkerDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The marker changed here.</summary>
		public MarkerDraft Draft => draft;

		/// <summary>The draft.</summary>
		public override JsonDraft Changing => draft;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("marker.title", ("marker", draft.Id));

		/// <summary>The marker built by the game's builder on the preview's stage, or null (none yet, or it can't be built).</summary>
		public ModMarkerVisual Built { get; private set; }

		/// <summary>The preview's stage, once laid out.</summary>
		public PreviewStage Stage => stage;

		/// <summary>The state the preview shows.</summary>
		public string Showing => showing;

		/// <summary>The marker's name.</summary>
		public override string NameShown()
		{
			return draft.Id;
		}

		/// <summary>The draft kept for one of a mod's markers, or null.</summary>
		public static MarkerDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(Key(modRoot, id), out MarkerDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's markers.</summary>
		public static IEnumerable<MarkerDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's markers by name (its kept draft, else read from its marker.json); one that can't be read is said on the bar instead (null).</summary>
		public static MarkerScreen Open(StudioApp app, string modRoot, string id)
		{
			MarkerDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = MarkerDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("marker.open_failed", ("marker", id), ("why", exception.Message)), true);
					return null;
				}
			}
			MarkerScreen screen = new MarkerScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Registers Save for tutorials.</summary>
		protected override void Registered(ThemedButton save)
		{
			UiAnchors.Register("marker.save", save);
		}

		/// <summary>Lays out the preview, the states, where it stands, the quests that show it and the checks.</summary>
		protected override void Cards(RectTransform column)
		{
			PreviewCard(column);
			StatesCard(column);
			PlaceCard(column);
			UsesCard(column);
			VerticalLayoutGroup card = WordsUi.Card(column, "Checks");
			UiAnchors.Register("marker.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("marker.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		/// <summary>After a change: the preview built again and the checks.</summary>
		protected override void Refresh()
		{
			BuildPreview();
			FillChecks();
		}

		/// <summary>Leaves the screen: its stage taken away.</summary>
		public override void Back()
		{
			stage?.Dispose();
			stage = null;
			base.Back();
		}

		/// <summary>Shows a state on the preview as the game's marker enters it (its "into" once, then its picture) and plays its sound by Mod Studio's player; whether the marker has it.</summary>
		public bool Show(string state)
		{
			showing = state;
			BuildPreview();
			if (Built == null || Built.CurrentState != state)
			{
				return false;
			}
			string sound = draft.State(state) != null && draft.State(state).HasKey("sound") ? draft.State(state)["sound"].Value : null;
			if (!string.IsNullOrEmpty(sound) && Application.isPlaying)
			{
				Sounds.SoundPlayer.Play(draft.ModRoot, sound);
			}
			stage?.Render();
			StudioEvents.Raise("marker.shown", ("state", state));
			return true;
		}

		/// <summary>Adds a look of the marker's own (or one of the game's three it lacks) and says so; whether it was added.</summary>
		public bool AddState(string name)
		{
			string typed = (name ?? "").Trim();
			if (!draft.AddState(typed))
			{
				return false;
			}
			Say(StudioText.Get("marker.said.state_added", ("state", typed)));
			StudioEvents.Raise("marker.changed", ("part", "state"));
			FillCards();
			return true;
		}

		/// <summary>Gives a state's "Then shows…" (picture) or "Plays first…" (into) a picture of the modder's file and says so; its name, or null.</summary>
		public string UseStatePicture(string state, string key, string path)
		{
			string name = null;
			UsePicturePath(path, (art, file) =>
			{
				name = draft.UseStatePicture(state, key, art, file);
				if (name != null)
				{
					Say(StudioText.Get("marker.said.picture", ("state", state), ("file", file)));
					StudioEvents.Raise("marker.changed", ("part", key));
				}
			});
			FillCards();
			return name;
		}

		private void PreviewCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Preview");
			UiAnchors.Register("marker.preview", card);
			WordsUi.Heading(card.transform, StudioText.Get("marker.section.preview"));
			RectTransform box = Ui.Node("Preview box", card.transform);
			Ui.Size(box, PreviewSize.x, PreviewSize.y).minWidth = PreviewSize.x;
			Ui.Stretch(Ui.Fill(box, "stage", 1f, "Back").rectTransform);
			stage?.Dispose();
			stage = PreviewStage.Make(box, "Marker preview " + draft.Id);
			BuildPreview();
			WordsUi.Note(card.transform, StudioText.Get("marker.preview_note"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Show a state");
			bool anchored = false;
			foreach (ModMarkers.State state in draft.States)
			{
				string named = state.name;
				ThemedButton chip = WordsUi.Choice(chips.transform, StudioText.Get("marker.show", ("state", StateName(named))), showing == named, () =>
				{
					Show(named);
					FillCards();
				});
				chip.name = "Show " + named;
				if (!anchored)
				{
					UiAnchors.Register("marker.show", chip);
					anchored = true;
				}
			}
		}

		private void BuildPreview()
		{
			if (stage == null)
			{
				return;
			}
			stage.Clear();
			Built = null;
			if (ModMarkers.Check(draft.Json).Count > 0)
			{
				return;
			}
			GameObject holder = new GameObject("Built");
			holder.transform.SetParent(stage.Root, false);
			holder.SetActive(false);
			GameObject made = ModMarkers.Build(draft.Shown(), draft.Id, draft.Pictures.Frames, new List<string>(), holder.transform);
			holder.SetActive(true);
			Built = made.GetComponent<ModMarkerVisual>();
			string state = Built.HasState(showing) ? showing : draft.States.Select(s => s.name).FirstOrDefault();
			if (state != null)
			{
				showing = state;
				Built.Reveal();
				Built.SetState(state);
			}
			stage.Render();
		}

		private void StatesCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "States");
			UiAnchors.Register("marker.states", card);
			WordsUi.Heading(card.transform, StudioText.Get("marker.section.states"));
			WordsUi.Note(card.transform, StudioText.Get("marker.states_note"));
			bool anchored = false;
			foreach (ModMarkers.State state in draft.States)
			{
				StateBox(card.transform, state, ref anchored);
			}
			FlowLayout adds = WordsUi.Chips(card.transform, "Add a state");
			foreach (string game in ModMarkers.GameStates.Where(g => draft.State(g) == null))
			{
				string named = game;
				WorkbenchUi.Small(adds.transform, StudioText.Get("marker.add_game_state", ("state", StateName(named))), () => AddState(named), ButtonKind.Plain, 200f, 40f).name = "Add " + named;
			}
			HorizontalLayoutGroup own = Ui.Row(card.transform, 10f, null, "Own state");
			own.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField typed = Ui.TextField(own.transform, StudioText.Get("marker.own_state_hint"), "", null);
			typed.name = "Own state name";
			Ui.Size(typed, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("marker.add_state", WorkbenchUi.Small(own.transform, StudioText.Get("marker.add_state"), () => AddState(typed.text), ButtonKind.Plain, 200f, 40f)).name = "Add own state";
			WordsUi.Note(card.transform, StudioText.Get("marker.own_state_note"));
		}

		private void StateBox(Transform parent, ModMarkers.State state, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "State " + state.name);
			HorizontalLayoutGroup head = Ui.Row(box.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(head.transform, StudioText.Get("marker.state_heading", ("state", StateName(state.name)), ("when", When(state.name))), WordsUi.TextSize + 2f, true, "text");
			heading.richText = false;
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			string named = state.name;
			WorkbenchUi.Small(head.transform, StudioText.Get("marker.remove_state"), () =>
			{
				if (draft.RemoveState(named))
				{
					Say(StudioText.Get("marker.said.state_removed", ("state", named)));
					FillCards();
				}
			}, ButtonKind.Plain, 130f, 38f).name = "Remove " + named;
			PictureRow(box.transform, named, "into", state.into, StudioText.Get("marker.into"), ref anchored);
			PictureRow(box.transform, named, "picture", state.picture, StudioText.Get("marker.then"), ref anchored);
			HorizontalLayoutGroup sound = Ui.Row(box.transform, 10f, null, "Sound");
			sound.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(sound.transform, state.sound == null ? StudioText.Get("marker.sound_none") : StudioText.Get("marker.sound", ("sound", state.sound)), WordsUi.TextSize, false, "text");
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(sound.transform, StudioText.Get("marker.pick_sound"), () => app?.ShowDialog(new SoundPickerDialog(draft.ModRoot, StudioText.Get("marker.sound_what", ("state", StateName(named))), state.sound, picked =>
			{
				draft.SetStateValue(named, "sound", picked);
				Say(StudioText.Get("marker.said.sound", ("state", named)));
				FillCards();
			})), ButtonKind.Plain, 150f, 38f).name = "Sound of " + named;
			if (state.sound != null)
			{
				WorkbenchUi.Small(sound.transform, StudioText.Get("marker.no_sound"), () =>
				{
					draft.SetStateValue(named, "sound", null);
					FillCards();
				}, ButtonKind.Plain, 110f, 38f).name = "No sound for " + named;
			}
		}

		private void PictureRow(Transform parent, string state, string key, string name, string label, ref bool anchored)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, (key == "into" ? "Plays first " : "Then shows ") + state);
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Picture(row.transform, name, PictureSide, "Picture");
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(words.transform, label, WordsUi.TextSize, true, "text");
			TextMeshProUGUI said = Ui.Text(words.transform, PictureWords(name), WordsUi.NoteSize, false, "muted");
			said.richText = false;
			ThemedButton pick = WorkbenchUi.Small(row.transform, StudioText.Get("marker.pick_picture"), () => PickPicture((art, file) =>
			{
				if (draft.UseStatePicture(state, key, art, file) != null)
				{
					Say(StudioText.Get("marker.said.picture", ("state", state), ("file", file)));
					StudioEvents.Raise("marker.changed", ("part", key));
				}
				FillCards();
			}), ButtonKind.Plain, 170f, 38f);
			pick.name = (key == "into" ? "Pick into " : "Pick picture ") + state;
			if (!anchored && key == "picture")
			{
				UiAnchors.Register("marker.pick_picture", pick);
				anchored = true;
			}
			if (name != null)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("marker.no_picture"), () =>
				{
					draft.SetStateValue(state, key, null);
					FillCards();
				}, ButtonKind.Plain, 90f, 38f).name = "No picture " + key + " " + state;
			}
		}

		private void PlaceCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Where it stands");
			WordsUi.Heading(card.transform, StudioText.Get("marker.section.place"));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Offset");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, StudioText.Get("marker.offset"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			TMP_InputField x = Ui.TextField(row.transform, "", Number(draft.Offset.x), null);
			x.name = "Offset x";
			Ui.Size(x, 100f, 40f);
			TMP_InputField y = Ui.TextField(row.transform, "", Number(draft.Offset.y), null);
			y.name = "Offset y";
			Ui.Size(y, 100f, 40f);
			void Offset(string _)
			{
				if (Parse(x.text, out float a) && Parse(y.text, out float b) && draft.SetOffset(new Vector2(a, b)))
				{
					Say(StudioText.Get("marker.said.place"));
				}
			}
			x.onEndEdit.AddListener(Offset);
			y.onEndEdit.AddListener(Offset);
			HorizontalLayoutGroup size = Ui.Row(card.transform, 10f, null, "Size");
			size.childAlignment = TextAnchor.MiddleLeft;
			size.childForceExpandWidth = false;
			Ui.Text(size.transform, StudioText.Get("marker.scale"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			TMP_InputField scale = Ui.TextField(size.transform, "", Number(draft.Scale), null);
			scale.name = "Scale";
			Ui.Size(scale, 100f, 40f);
			scale.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed) && typed > 0f && draft.SetScale(typed))
				{
					Say(StudioText.Get("marker.said.scale"));
				}
			});
			WordsUi.Note(card.transform, StudioText.Get("marker.place_note"));
		}

		private void UsesCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Which quests show it");
			WordsUi.Heading(card.transform, StudioText.Get("marker.section.uses"));
			List<string> quests = ContentPickers.QuestsNaming(draft.ModRoot, q => q.HasKey("visual") && q["visual"].IsString && q["visual"].Value == draft.Id);
			TextMeshProUGUI line = Ui.Text(card.transform, quests.Count == 0 ? StudioText.Get("marker.uses_none", ("marker", draft.Id)) : StudioText.Get("marker.uses", ("quests", StudioText.List(quests))), WordsUi.TextSize, false, "text");
			line.richText = false;
			line.name = "Quests showing it";
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			CheckLines(checks, draft.Problems(), StudioText.Get("marker.checks.none"));
		}

		/// <summary>A state's name in words (the game's three said as the game sets them).</summary>
		public static string StateName(string state)
		{
			switch (state)
			{
				case "default": return StudioText.Get("marker.state.default");
				case "solved": return StudioText.Get("marker.state.solved");
				case "escaped": return StudioText.Get("marker.state.escaped");
				default: return state ?? "";
			}
		}

		private static string When(string state)
		{
			switch (state)
			{
				case "default": return StudioText.Get("marker.when.default");
				case "solved": return StudioText.Get("marker.when.solved");
				case "escaped": return StudioText.Get("marker.when.escaped");
				default: return StudioText.Get("marker.when.own");
			}
		}

		private static string Number(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}

		private static bool Parse(string text, out float value)
		{
			return float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}
	}

	/// <summary>Makes a new node marker of a mod's own: its name (its folder's, which a quest's "visual" names; a letter, then letters, digits, _ and -; not a folder the mod's scenario has), opened empty on the marker screen (the game's default state, showing nothing until a picture is given), not written until saved.</summary>
	public sealed class NewMarkerDialog : StudioPage
	{
		private readonly string modRoot;

		private string id = "";

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private StudioApp app;

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>The dialog for a mod.</summary>
		public NewMarkerDialog(string modRoot)
		{
			this.modRoot = modRoot;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("marker.new.title");

		/// <summary>Whether it is the Example marker (ExampleThings.Marker: a camp that burns after a won fight), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && id.Length == 0)
				{
					Type(Examples.ExampleThings.FreeScenarioName(modRoot, StudioText.Get("examples.marker.name")));
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, the name, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("marker.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("map.new.name"));
			TMP_InputField nameField = UiAnchors.Register("marker.new.name", Ui.TextField(panel, StudioText.Get("marker.new.name_hint"), id, typed => Type(typed)));
			nameField.name = "Marker name";
			ReplaceRow(panel, app, this, QuestMarkers.Game, id, picked => { example = false; Type(picked); }, "marker");
			WordsUi.Heading(panel, StudioText.Get("examples.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			WordsUi.Choice(starts.transform, StudioText.Get("examples.new.empty"), !example, () =>
			{
				example = false;
				app.ShowDialog(this);
			}).name = "Empty";
			UiAnchors.Register("marker.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("marker.new.example_note") : StudioText.Get("marker.new.empty_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Marker problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("marker.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("map.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>A button picking one of the game's by name (the new one then takes its place), and what taking it means when the name typed is the game's.</summary>
		public static void ReplaceRow(RectTransform panel, StudioApp app, StudioPage dialog, IEnumerable<string> game, string id, Action<string> take, string kind)
		{
			List<string> names = game.ToList();
			FlowLayout row = WordsUi.Chips(panel, "Replacing");
			UiAnchors.Register(kind + ".new.replaces", WorkbenchUi.Small(row.transform, StudioText.Get("scenario.replace"), () => app.ShowDialog(new ContentPickDialog(StudioText.Get("scenario.replace.title"), StudioText.Get("scenario.replace.text"), names.Select(n => new PickChoice { Id = n, Words = n }).ToList(), picked =>
			{
				take(picked);
				app.ShowDialog(dialog);
			}, null)), ButtonKind.Plain, 260f, 40f)).name = "Take a game one's place";
			if (names.Contains(id, StringComparer.OrdinalIgnoreCase))
			{
				WordsUi.Note(panel, StudioText.Get("scenario.replacing", ("name", id)));
			}
		}

		/// <summary>Sets the name, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the marker (not saved yet; the Example made and saved) and opens it on the marker screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem(modRoot, id);
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleThings.Marker(modRoot, made), () => MarkerScreen.Open(app, modRoot, made), "marker.made", ("marker", made));
			}
			MarkerDraft draft = MarkerDraft.New(modRoot, id);
			app?.CloseDialog();
			app?.Show(new MarkerScreen(draft));
			StudioEvents.Raise("marker.made", ("marker", id));
			return null;
		}

		/// <summary>Why a name can't be a new marker's, in words, or null.</summary>
		public static string Problem(string modRoot, string id)
		{
			return ScenarioFiles.NameProblem(modRoot, id, MarkerScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id).Concat(ComicScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)));
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Problem(modRoot, id);
			if (problem != null)
			{
				problem.text = why == null ? "" : StudioText.Sentence(why);
			}
			if (make != null)
			{
				make.interactable = why == null;
			}
		}
	}
}
