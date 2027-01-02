using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Achievements;
using Lokr.Studio.Drafts;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The achievement screen: one of a mod's own achievements (achievements/&lt;id&gt;.json, in the game only: Steam never hears of them): its icon beside its name and description (Writing in), its icon (empty until picked: a picture of the modder's, still or animated), its goal and whether it is hidden until earned, what earns it (found by reading the mod's maps, spawnable pieces, quests and C#), and what the game's ModAchievements.Check finds. Every change one step of Undo; Save writes it as the game reads it.</summary>
	public sealed class AchievementScreen : DraftScreen
	{
		/// <summary>The side of the achievement's icon beside its name, in canvas units.</summary>
		public const float IconSide = 96f;

		private static readonly Dictionary<string, AchievementDraft> kept = new Dictionary<string, AchievementDraft>(StringComparer.Ordinal);

		private readonly AchievementDraft draft;

		private RectTransform checks;

		/// <summary>The screen of an achievement being changed (kept while the program runs).</summary>
		public AchievementScreen(AchievementDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The achievement changed here.</summary>
		public AchievementDraft Draft => draft;

		/// <summary>The draft.</summary>
		public override JsonDraft Changing => draft;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("achievement.title", ("achievement", NameShown()));

		/// <summary>What the checks found last.</summary>
		public List<(bool error, string text)> Found { get; private set; } = new List<(bool, string)>();

		/// <summary>What earns it, as found last.</summary>
		public List<AchievementUse> Uses { get; private set; } = new List<AchievementUse>();

		/// <summary>Its name in the language written in, else in English, else its id.</summary>
		public override string NameShown()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? draft.Id;
		}

		/// <summary>The draft kept for one of a mod's achievements, or null.</summary>
		public static AchievementDraft Kept(string modRoot, string id)
		{
			return modRoot != null && kept.TryGetValue(Key(modRoot, id), out AchievementDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's achievements.</summary>
		public static IEnumerable<AchievementDraft> KeptOf(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return new List<AchievementDraft>();
			}
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's achievements (its kept draft, else read from its file); one that can't be read is said on the bar instead (null).</summary>
		public static AchievementScreen Open(StudioApp app, string modRoot, string id)
		{
			AchievementDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = AchievementDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("achievement.open_failed", ("achievement", id), ("why", exception.Message)), true);
					return null;
				}
			}
			AchievementScreen screen = new AchievementScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Registers Save for tutorials.</summary>
		protected override void Registered(ThemedButton save)
		{
			UiAnchors.Register("achievement.save", save);
		}

		/// <summary>Lays out the achievement, its icon, its goal, what earns it and the checks.</summary>
		protected override void Cards(RectTransform column)
		{
			NameCard(column);
			IconCard(column);
			GoalCard(column);
			EarnsCard(column);
			VerticalLayoutGroup card = WordsUi.Card(column, "Checks");
			UiAnchors.Register("achievement.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("achievement.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		/// <summary>After a change: the checks.</summary>
		protected override void Refresh()
		{
			FillChecks();
		}

		/// <summary>Gives it an icon of its own from a picture of the modder's file and says so; whether it was given.</summary>
		public bool UseIcon(string path)
		{
			bool given = false;
			UsePicturePath(path, (art, file) =>
			{
				given = draft.UseIconPicture(art) != null;
				if (given)
				{
					Say(StudioText.Get("achievement.said.icon", ("file", file)));
					StudioEvents.Raise("achievement.changed", ("part", "icon"));
				}
			});
			FillCards();
			return given;
		}

		private void NameCard(RectTransform column)
		{
			string language = WritingLanguage.Current;
			VerticalLayoutGroup card = WordsUi.Card(column, "This achievement");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("achievement.section.achievement"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillCards);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 18f, null, "Icon and name");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			Picture(row.transform, draft.Icon, IconSide, "Icon");
			VerticalLayoutGroup texts = Ui.Column(row.transform, 6f, null, "Texts");
			Ui.Size(texts, flexibleWidth: 1f).minWidth = 0f;
			WordsUi.Note(texts.transform, StudioText.Get("achievement.name"));
			TMP_InputField name = UiAnchors.Register("achievement.name", Ui.TextField(texts.transform, StudioText.Get("achievement.name_hint"), draft.Text(draft.NameKey, language), text => draft.SetText(draft.NameKey, language, text)));
			name.name = "Achievement name field";
			WordsUi.Note(texts.transform, StudioText.Get("achievement.description"));
			TMP_InputField description = UiAnchors.Register("achievement.description", WordsUi.TextBox(texts.transform, StudioText.Get("achievement.description_hint"), draft.Text(draft.DescriptionKey, language), text => draft.SetText(draft.DescriptionKey, language, text)));
			description.name = "Achievement description field";
			WordsUi.Note(texts.transform, StudioText.Get("achievement.texts_note", ("name", draft.NameKey), ("description", draft.DescriptionKey)));
		}

		private void IconCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Its icon");
			WordsUi.Heading(card.transform, StudioText.Get("achievement.section.icon"));
			TextMeshProUGUI said = Ui.Text(card.transform, draft.Icon == null ? StudioText.Get("achievement.icon.none", ("name", draft.OwnIconName)) : PictureWords(draft.Icon), WordsUi.TextSize, true, "text");
			said.name = "Icon words";
			said.richText = false;
			FlowLayout buttons = WordsUi.Chips(card.transform, "Icon buttons");
			UiAnchors.Register("achievement.own_icon", WorkbenchUi.Small(buttons.transform, StudioText.Get("achievement.icon.own"), () => PickPicture((art, file) =>
			{
				if (draft.UseIconPicture(art) != null)
				{
					Say(StudioText.Get("achievement.said.icon", ("file", file)));
					StudioEvents.Raise("achievement.changed", ("part", "icon"));
				}
				FillCards();
			}), ButtonKind.Plain, 180f, 40f)).name = "My own picture";
			if (draft.Icon != null)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("achievement.icon.remove"), () =>
				{
					draft.RemoveIcon();
					FillCards();
				}, ButtonKind.Plain, 130f, 40f).name = "No icon";
			}
			WordsUi.Note(card.transform, StudioText.Get("achievement.icon_note"));
		}

		private void GoalCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Its goal");
			WordsUi.Heading(card.transform, StudioText.Get("achievement.section.goal"));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f, null, "Goal row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, StudioText.Get("achievement.goal"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			TextMeshProUGUI shown = WordsUi.Stepper(row.transform, draft.Goal.ToString(CultureInfo.InvariantCulture), step =>
			{
				if (draft.SetGoal(draft.Goal + step))
				{
					Say(StudioText.Get("achievement.said.goal", ("goal", draft.Goal)));
					StudioEvents.Raise("achievement.changed", ("part", "goal"));
				}
				FillCards();
			});
			shown.name = "Goal";
			UiAnchors.Register("achievement.goal", (RectTransform)shown.transform.parent);
			Ui.Text(row.transform, StudioText.Plural("achievement.goal_words", draft.Goal), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft).name = "Goal words";
			WordsUi.Note(card.transform, StudioText.Get("achievement.hidden"));
			FlowLayout hidden = WordsUi.Chips(card.transform, "Hidden");
			WordsUi.Choice(hidden.transform, StudioText.Get("achievement.hidden.no"), !draft.Hidden, () =>
			{
				draft.SetHidden(false);
				FillCards();
			}).name = "Shown";
			UiAnchors.Register("achievement.hidden", WordsUi.Choice(hidden.transform, StudioText.Get("achievement.hidden.yes"), draft.Hidden, () =>
			{
				draft.SetHidden(true);
				Say(StudioText.Get("achievement.said.hidden"));
				FillCards();
			})).name = "Hidden";
			WordsUi.Note(card.transform, StudioText.Get("achievement.in_game_note"));
		}

		private void EarnsCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "What earns it");
			UiAnchors.Register("achievement.earns", card);
			WordsUi.Heading(card.transform, StudioText.Get("achievement.section.earns"));
			Uses = AchievementUses.Of(draft.ModRoot, draft.Id);
			if (Uses.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("achievement.uses.none"), WordsUi.TextSize, false, "text").name = "Nothing earns it";
			}
			foreach (AchievementUse use in Uses)
			{
				TextMeshProUGUI line = Ui.Text(card.transform, StudioText.Get("achievement.uses.line", ("where", use.Where), ("what", use.What)), WordsUi.TextSize, false, "text");
				line.richText = false;
				line.name = "Earned by " + use.Kind;
			}
			WordsUi.Note(card.transform, StudioText.Get("achievement.uses.note", ("id", draft.Id)));
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			Found = draft.Problems(Content);
			CheckLines(checks, Found, StudioText.Get("achievement.checks.none"));
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}
	}

	/// <summary>Makes a new achievement of a mod's own: its name (in English; its id made from it until typed: not one of the game's, nor one the mod has), earned once, shown, its icon empty until one is picked. Opened on the achievement screen, not written until saved.</summary>
	public sealed class NewAchievementDialog : StudioPage
	{
		private readonly string modRoot;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private HashSet<string> gameIds;

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>The dialog for a mod.</summary>
		public NewAchievementDialog(string modRoot)
		{
			this.modRoot = modRoot;
		}

		/// <summary>Whether it is the Example achievement (ExampleThings.Achievement: the miller, an animated star), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && string.IsNullOrWhiteSpace(name))
				{
					(string usual, string _) = Examples.ExampleThings.FreeAchievement(modRoot, StudioText.Get("examples.achievement.name"));
					Type(usual);
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("achievement.new.title");

		/// <summary>Lays out the heading, the name, the id, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("achievement.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("achievement.new.name"));
			TMP_InputField nameField = UiAnchors.Register("achievement.new.name", Ui.TextField(panel, StudioText.Get("achievement.new.name_hint"), name, typed =>
			{
				name = typed ?? "";
				if (!idTyped && idField != null)
				{
					idField.SetTextWithoutNotify(Items.ItemFiles.IdFrom(name, "myAchievement"));
					id = idField.text;
				}
				Check();
			}));
			nameField.name = "Achievement name";
			WordsUi.Heading(panel, StudioText.Get("achievement.new.id"));
			idField = Ui.TextField(panel, StudioText.Get("achievement.new.id_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				idTyped = id.Length > 0;
				Check();
			});
			idField.name = "Achievement id";
			WordsUi.Note(panel, StudioText.Get("achievement.new.note"));
			WordsUi.Heading(panel, StudioText.Get("examples.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			WordsUi.Choice(starts.transform, StudioText.Get("examples.new.empty"), !example, () =>
			{
				example = false;
				app.ShowDialog(this);
			}).name = "Empty";
			UiAnchors.Register("achievement.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("achievement.new.example_note") : StudioText.Get("achievement.new.empty_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Achievement problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("achievement.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("achievement.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name (and the id made from it, unless one is given), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? Items.ItemFiles.IdFrom(name, "myAchievement");
			idTyped = typedId != null;
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the achievement (not saved yet) and opens it on its screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id, typed = name;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleThings.Achievement(modRoot, typed, made), () => AchievementScreen.Open(app, modRoot, made), "achievement.made", ("achievement", made));
			}
			AchievementDraft draft = AchievementDraft.New(modRoot, id, name);
			app?.CloseDialog();
			app?.Show(new AchievementScreen(draft));
			StudioEvents.Raise("achievement.made", ("achievement", id));
			return null;
		}

		private string Problem()
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("achievement.new.name_empty");
			}
			if (gameIds == null)
			{
				gameIds = AchievementFiles.GameIds(WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar)), null));
			}
			string key = AchievementFiles.IdProblem(modRoot, id, gameIds);
			if (key == null && AchievementScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id))
			{
				key = "achievement.new.id_taken";
			}
			switch (key)
			{
				case null: return null;
				case "achievement.new.id_empty": return StudioText.Get("achievement.new.id_empty");
				case "achievement.new.id_letters": return StudioText.Get("achievement.new.id_letters");
				case "achievement.new.id_game": return StudioText.Get("achievement.new.id_game");
				default: return StudioText.Get("achievement.new.id_taken");
			}
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Problem();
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
