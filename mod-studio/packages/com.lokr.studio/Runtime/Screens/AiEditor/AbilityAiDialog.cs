using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Controller.Game.AI;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Ai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>"How enemies use it", an ability's AI editor (the kit's AbilityAI inspector in the program): on the left where it starts from (no AI, the kit's presets each in a line, or your own; a move skill's actions instead), then the ability's named brains (each edited here, + Add a named brain); in the middle what it goes for in a sentence, its problems, its weight and what it looks at (each part: on or off, its name, what it looks at with how that is measured, its curve as a graph you drag with its shape and curve type and its numbers, its parameters), and adding another; on the right Watch it think, the AI's reasoning in a little fight, again after every change. Over the ability screen its changes go into the ability there (saved with it); opened alone (from a character) it has Save and Cancel of its own.</summary>
	public sealed class AbilityAiDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units.</summary>
		public const float Width = 1500f;

		/// <summary>The dialog's height, in canvas units.</summary>
		public const float Height = 872f;

		/// <summary>The left column's width.</summary>
		public const float ChoicesWidth = 320f;

		/// <summary>The right column's width.</summary>
		public const float WatchWidth = 470f;

		/// <summary>The width the left column gives way to when the dialog is narrower than Width (beside a docked tutorial card at 1080), in canvas units.</summary>
		public const float ChoicesLeast = 250f;

		/// <summary>The width the right column gives way to when the dialog is narrower than Width, in canvas units.</summary>
		public const float WatchLeast = 360f;

		/// <summary>The middle column's (Its score's) width at the dialog's full Width, in canvas units; it takes any room past that.</summary>
		public const float ScoreWidth = 560f;

		/// <summary>The least width the middle column keeps, so its weight row, part names and curve words read whole (A4-17): the side columns give way first, in canvas units.</summary>
		public const float ScoreLeast = 440f;

		private const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		private const string Orc = "OrcWarrior";

		/// <summary>The value meaning the ability's own reach, as the kit's farthest-first preset writes it.</summary>
		private const string ReachExpression = "expr(%AbilityCastRange)";

		private readonly AbilityEditor editor;

		private readonly StudioContent content;

		private readonly bool alone;

		private readonly string caster;

		private readonly IReadOnlyDictionary<string, string> names;

		private readonly Action closed;

		private StudioApp app;

		private RectTransform left;

		private RectTransform middle;

		private ScrollRect middleScroll;

		private RectTransform layer;

		private TextMeshProUGUI status;

		private AiReasoningView watch;

		private Popover popover;

		private bool own;

		private float middleAt = 1f;

		private readonly HashSet<string> numbers = new HashSet<string>();

		private string measuredOn;

		private readonly Dictionary<string, AiPart> measuredParts = new Dictionary<string, AiPart>();

		private AiBrain ownBrain;

		private bool saved;

		private string thinker;

		private string standIn;

		private string field;

		private TextMeshProUGUI titleText;

		private TextMeshProUGUI introText;

		private readonly string shared;

		private string likeOf;

		private Dictionary<string, string> editsAtOpen;

		private bool handingOver;

		/// <summary>Whether it edits a move skill's named brain (AIBrain&lt;name&gt;), with what the move does on the left in place of the presets.</summary>
		public bool Move => field != AiAbility.Field;

		/// <summary>The mod's named brain it edits for every ability using it (Edit (all users)), or null.</summary>
		public string Shared => shared;

		/// <summary>The brain field it edits: AIConfigB, or a move skill's named brain.</summary>
		public string Field => field;

		/// <summary>The dialog for an editor's ability (its unsaved state read and changed), thought through by a caster in a content; alone gives it Save and Cancel; closed runs when it goes.</summary>
		public AbilityAiDialog(AbilityEditor editor, StudioContent content, string caster, bool alone, IReadOnlyDictionary<string, string> names = null, Action closed = null, string field = null, string shared = null)
		{
			this.editor = editor;
			this.content = content;
			this.caster = caster;
			this.alone = alone;
			this.names = names ?? new Dictionary<string, string>();
			this.closed = closed;
			this.field = field ?? AiAbility.Field;
			this.shared = shared;
			own = OwnAtOpen();
			if (shared != null && content != null)
			{
				editsAtOpen = content.Edits.ToDictionary(e => e.Key, e => e.Value);
			}
		}

		/// <summary>Whether what it edits counts as your own when it opens (a move skill's brain, the mod's brain edited for all, or an AI no preset is).</summary>
		private bool OwnAtOpen()
		{
			AiBrain brain = AiAbility.Of(editor.Draft, field);
			return Move || shared != null || brain != null && AiPresets.Which(brain) == null;
		}

		/// <summary>Opens the dialog over the ability screen: its editor's ability (a move skill with no AI of its own on the brain its moves are weighed with: OpensOn), thought through by its caster in its content, the screen's own replay off while it is open.</summary>
		public static AbilityAiDialog Over(StudioApp app, AbilitySentenceScreen screen)
		{
			bool replay = screen.Replay;
			screen.Replay = false;
			Dictionary<string, string> names = new Dictionary<string, string> { [screen.Editor.Caster.UnitId] = screen.Editor.Caster.Name };
			AbilityAiDialog dialog = new AbilityAiDialog(screen.Editor, screen.Live.Content, screen.Editor.Caster.UnitId, false, names, () => screen.Replay = replay, OpensOn(screen.Editor.Draft));
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>The brain an ability's AI editor opens on: its AI (AIConfigB) when it has one or isn't a move skill, else the named brain its moves are weighed with (MoveBrainOf), else the one its first move action names (made with + Add a named brain).</summary>
		public static string OpensOn(AbilityDraft draft)
		{
			OrderedJson json = draft == null ? null : draft.IsAdvanced ? draft.Original : AbilityJson.Write(draft);
			if (draft == null || AiAbility.Has(draft) || !AiMoves.IsMoveSkill(json))
			{
				return AiAbility.Field;
			}
			return MoveBrainOf(draft) ?? AiMoves.Actions(json).Select(a => a.BrainField).FirstOrDefault(f => f != null) ?? AiNamed.Field(AiNamed.NewName(json));
		}

		/// <summary>Opens the dialog over an editor's ability on one of its brains (AIConfigB or a named brain: the advanced view's Change in the AI editor), its changes going into the editor (saved with the ability), thought through by its caster in a content; null without the program's window.</summary>
		public static AbilityAiDialog ForField(StudioApp app, AbilityEditor editor, StudioContent content, string field)
		{
			if (app == null || editor == null)
			{
				return null;
			}
			string caster = editor.Caster?.UnitId;
			Dictionary<string, string> names = new Dictionary<string, string>();
			if (!string.IsNullOrEmpty(caster))
			{
				names[caster] = editor.Caster.Name ?? caster;
			}
			AbilityAiDialog dialog = new AbilityAiDialog(editor, content, caster, false, names, null, field);
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>Opens the dialog alone for a mod's ability (Save and Cancel of its own), thought through by a caster in a content; closed runs when it goes (saved or not).</summary>
		public static AbilityAiDialog Alone(StudioApp app, string modRoot, string abilityId, StudioContent content, string caster, IReadOnlyDictionary<string, string> names, Action closed)
		{
			AbilityCaster tries = AbilityCaster.Of(content, caster) ?? new AbilityCaster { UnitId = caster, Name = caster };
			AbilityEditor opened = AbilityEditor.Open(modRoot, abilityId, tries);
			if (opened == null)
			{
				return null;
			}
			AbilityAiDialog dialog = new AbilityAiDialog(opened, content, caster, true, names, closed);
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>Opens the editor of a mod's move skill alone (Save and Cancel): what its OnThink actions do with their parameters on the left, its named brain (the one its first action names, else its first; one it names but hasn't yet, made with + Add a named brain) in the middle, Watch it think with the unit (caster) given it; null when the mod has no such ability or it isn't a move skill.</summary>
		public static AbilityAiDialog MoveSkill(StudioApp app, string modRoot, string abilityId, StudioContent content, string caster, IReadOnlyDictionary<string, string> names, Action closed)
		{
			AbilityCaster tries = AbilityCaster.Of(content, caster) ?? new AbilityCaster { UnitId = caster, Name = caster };
			AbilityEditor opened = AbilityEditor.Open(modRoot, abilityId, tries);
			string brainField = opened == null ? null : MoveBrainOf(opened.Draft) ?? (AiMoves.IsMoveSkill(opened.Draft.Original) ? OpensOn(opened.Draft) : null);
			if (brainField == null || brainField == AiAbility.Field)
			{
				return null;
			}
			AbilityAiDialog dialog = new AbilityAiDialog(opened, content, caster, true, names, closed, brainField);
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>The named brain a move skill's AI weighs its moves with: the one its first OnThink action naming a brain names, else its first named brain; null when it has none.</summary>
		public static string MoveBrainOf(AbilityDraft draft)
		{
			List<string> named = AiAbility.Named(draft);
			string first = AiMoves.Actions(draft?.Original).Select(a => a.BrainField).FirstOrDefault(f => f != null && named.Contains(f));
			return first ?? named.FirstOrDefault();
		}

		/// <summary>Opens the editor of one of the mod's named brains alone ("Edit (all users)": Save writes it and every ability using it; Cancel changes nothing), tried as an ability using it (a copy of the editor's ability, its unsaved state kept) in a content by a caster; closed runs when it goes (saved or not, Saved says which).</summary>
		public static AbilityAiDialog SharedBrain(StudioApp app, AbilityEditor user, string name, StudioContent content, string caster, IReadOnlyDictionary<string, string> names, Action<AbilityAiDialog> closed)
		{
			AiBrain brain = ModBrains.Of(user.ModRoot, name);
			if (brain == null)
			{
				return null;
			}
			AbilityDraft draft = AiAbility.With(user.Draft, brain);
			draft.SharedBrain = name;
			AbilityEditor vehicle = new AbilityEditor(user.ModRoot, draft, user.Name, user.Caster, user.IsNew);
			AbilityAiDialog dialog = null;
			dialog = new AbilityAiDialog(vehicle, content, caster, true, names, () => closed?.Invoke(dialog), null, name);
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>The ability's name, as its screen shows it.</summary>
		private string Name => string.IsNullOrWhiteSpace(editor.Name) ? editor.Draft.Id : editor.Name;

		/// <summary>What the dialog is.</summary>
		public override string Title => shared != null ? StudioText.Get("ai.shared.title", ("brain", shared)) : Move && !AiMoves.IsMoveSkill(JsonNow) ? StudioText.Get("ai.named.title", ("brain", AiAbility.NameOfField(field)), ("ability", Name)) : Move ? StudioText.Get("ai.move_skill.title", ("skill", Name)) : StudioText.Get("ai.ability.title", ("ability", Name));

		/// <summary>The line under the title saying what it edits.</summary>
		private string Intro => shared != null ? StudioText.Get("ai.shared.intro", ("brain", shared)) : Move && !AiMoves.IsMoveSkill(JsonNow) ? StudioText.Get("ai.named.intro", ("brain", AiAbility.NameOfField(field)), ("ability", Name)) : Move ? StudioText.Get("ai.move_skill.intro", ("skill", Name)) : StudioText.Get("ai.ability.intro", ("ability", Name));

		/// <summary>The ability's JSON now (its draft's), or null when it can't be written.</summary>
		private OrderedJson JsonNow
		{
			get
			{
				try
				{
					return editor.Draft.IsAdvanced ? editor.Draft.Original : AbilityJson.Write(editor.Draft);
				}
				catch (Exception)
				{
					return null;
				}
			}
		}

		/// <summary>The brain it edits now (the ability's AI, a move skill's named brain, or the mod's brain through an ability using it), or null.</summary>
		public AiBrain Brain => AiAbility.Of(editor.Draft, field);

		/// <summary>The editor it changes.</summary>
		public AbilityEditor Editor => editor;

		/// <summary>Its Watch it think.</summary>
		public AiReasoningView Watch => watch;

		/// <summary>The popover open, or null.</summary>
		public Popover OpenPopover => popover != null && popover.Open ? popover : null;

		/// <summary>Whether it was saved (alone).</summary>
		public bool Saved => saved;

		/// <summary>The widest the note beside Done gets (its sentence on one line in English; cut with "…" in long translations, whole on hover), in canvas units.</summary>
		public const float StatusMost = 460f;

		private TextMeshProUGUI saveProblem;

		/// <summary>Lays the dialog out.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			AiUi.Big(panel, Width, Height);
			panel.gameObject.AddComponent<AiHook>().Gone = Gone;
			HorizontalLayoutGroup head = Ui.Row(panel, 12f, null, "Head");
			TextMeshProUGUI title = titleText = Ui.Text(head.transform, Title, 30f, true, "text", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement titleSize = Ui.Size(title, flexibleWidth: 1f);
			titleSize.minWidth = 0f;
			titleSize.minHeight = title.GetPreferredValues("Ag").y;
			status = Ui.Text(head.transform, alone ? "" : StudioText.Get("ai.ability.unsaved"), 16f, false, "muted", TextAlignmentOptions.MidlineRight);
			status.enableWordWrapping = false;
			status.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement statusSize = Ui.Size(status);
			statusSize.minWidth = statusSize.preferredWidth = Mathf.Min(status.preferredWidth + 4f, StatusMost);
			statusSize.minHeight = status.GetPreferredValues("Ag").y;
			if (alone)
			{
				Ui.Button(head.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 150f);
				Ui.Button(head.transform, StudioText.Get("ai.ability.save"), Save, ButtonKind.Primary, 170f);
			}
			else
			{
				Ui.Button(head.transform, StudioText.Get("ai.ability.close"), app.CloseDialog, ButtonKind.Primary, 150f);
			}
			introText = Ui.Text(panel, Intro, 17f, false, "muted");
			WholeText.On(introText);
			saveProblem = Ui.Text(panel, "", 17f, false, "error");
			saveProblem.name = "Not saved";
			WholeText.On(saveProblem);
			saveProblem.gameObject.SetActive(false);
			HorizontalLayoutGroup body = Ui.Row(panel, 18f, null, "Body");
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			Ui.Size(body, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup choices = UiAnchors.Register("ai.presets", Ui.Column(body.transform, 8f, null, "Choices"));
			Ui.Size(choices, ChoicesWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = ChoicesLeast;
			AiUi.Heading(choices.transform, Move ? StudioText.Get("ai.move_skill.what") : StudioText.Get("ai.ability.start_from"));
			ScrollRect choiceList = Ui.List(choices.transform, out left, 6f);
			AiUi.RoomForBar(left);
			Ui.Size(choiceList, flexibleHeight: 1f);
			VerticalLayoutGroup centre = UiAnchors.Register("ai.score", Ui.Column(body.transform, 8f, null, "Score"));
			LayoutElement centreSize = Ui.Size(centre, ScoreWidth, flexibleWidth: 1f, flexibleHeight: 1f);
			centreSize.minWidth = ScoreLeast;
			AiUi.Heading(centre.transform, StudioText.Get("ai.ability.score"));
			middleScroll = Ui.List(centre.transform, out middle, 10f);
			AiUi.RoomForBar(middle);
			Ui.Size(middleScroll, flexibleHeight: 1f);
			VerticalLayoutGroup right = Ui.Column(body.transform, 8f, null, "Watch");
			Ui.Size(right, WatchWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = WatchLeast;
			watch = watch ?? new AiReasoningView(Think, UnitName, AbilityName, Setup());
			watch.Build(right.transform);
			layer = AiUi.Layer(panel);
			FillChoices();
			FillScore();
		}

		private void Gone()
		{
			popover?.Close();
			if (handingOver)
			{
				return;
			}
			if (shared != null)
			{
				Restore(editsAtOpen);
			}
			else if (alone)
			{
				Restore();
			}
			closed?.Invoke();
		}

		/// <summary>The left column: for a move skill what it does (MoveActions); else the ability's choices (no AI, each preset, your own, Like the game's, the mod's named brains), the one it is highlighted; the mod's brain being edited for all has no "no AI" and no other brain to pick.</summary>
		private void FillChoices()
		{
			AiUi.Clear(left);
			if (Move)
			{
				MoveActions();
				NamedChoices();
				return;
			}
			AiBrain brain = Brain;
			AiPreset? preset = brain == null ? null : AiPresets.Which(brain);
			bool none = !AiAbility.Has(editor.Draft);
			string parent = AiAbility.Parent(editor.Draft);
			string usedBrain = shared == null ? UsingShared() : null;
			if (usedBrain != null)
			{
				none = false;
			}
			if (shared != null)
			{
				SharedUsers();
			}
			else if (parent != null)
			{
				AiUi.Choice(left, StudioText.Get("ai.choice.inherit"), StudioText.Get("ai.choice.inherit_text", ("parent", AbilityName(parent))), none, () => Use(null));
			}
			else
			{
				AiUi.Choice(left, StudioText.Get("ai.choice.none"), StudioText.Get("ai.choice.none_text"), none, () => Use(null), true);
			}
			bool atHex = AiAbility.AimsAtHex(editor.Draft);
			foreach (AiPreset each in AiPresets.Offered)
			{
				AiPreset picked = each;
				bool cannot = atHex && AiPresets.LooksAtTarget(each);
				bool isIt = !none && !own && usedBrain == null && preset == each;
				ThemedButton choice = AiUi.Choice(left, AiWords.Preset(each), cannot ? AiWords.PresetText(each) + " " + StudioText.Get("ai.choice.needs_unit", ("ability", Name)) : AiWords.PresetText(each), isIt, () => UsePreset(picked));
				choice.interactable = !cannot || isIt;
				Ui.WhyDisabled(choice, () => StudioText.Get("ai.choice.needs_unit", ("ability", Name)));
			}
			bool mine = !none && usedBrain == null && (own || preset == null);
			AiUi.Choice(left, StudioText.Get("ai.choice.custom"), StudioText.Get("ai.choice.custom_text"), mine, UseOwn);
			ThemedButton like = AiUi.Choice(left, StudioText.Get("ai.choice.like"), StudioText.Get("ai.choice.like_text"), false, null);
			like.name = "Like the game's";
			like.onClick.AddListener(() => OpenLike((RectTransform)like.transform));
			if (shared == null)
			{
				ModBrainChoices(usedBrain);
				NamedChoices();
			}
			int rows = AiPresets.Offered.Count + 2 + (shared == null ? ModBrains.All(editor.ModRoot).Count + 1 : 0);
			int chosen = shared != null ? 0 : usedBrain != null ? rows : none ? 0 : mine ? AiPresets.Offered.Count + 1 : AiPresets.Offered.ToList().IndexOf(preset.Value) + 1;
			ScrollRect scroll = left.GetComponentInParent<ScrollRect>();
			if (scroll != null)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(left);
				scroll.verticalNormalizedPosition = chosen <= 4 ? 1f : 1f - chosen / (float)rows;
			}
		}

		/// <summary>The ability's named brains (AIBrain&lt;name&gt;: those its move actions and RunThisSkillAI name by BrainId), each a choice editing it here with what it goes for and what names it, its AI (AIConfigB) as one while a named brain is edited, and + Add a named brain; none while the mod's brain is edited for all.</summary>
		private void NamedChoices()
		{
			if (shared != null)
			{
				return;
			}
			OrderedJson json = JsonNow;
			AiUi.Heading(left, StudioText.Get("ai.named.heading"));
			if (Move && (AiAbility.Has(editor.Draft) || !AiMoves.IsMoveSkill(json)))
			{
				ThemedButton its = AiUi.Choice(left, StudioText.Get("ai.named.its_ai"), StudioText.Get("ai.named.its_ai_text"), false, () => SwitchTo(AiAbility.Field));
				its.name = "Named AIConfigB";
			}
			bool helps = AiLookup.Helps(editor.Draft);
			foreach (string name in AiNamed.Names(json))
			{
				string brainField = AiNamed.Field(name);
				AiBrain brain = AiAbility.Of(editor.Draft, brainField);
				int users = AiNamed.Users(json, name).Count;
				string goes = brain == null ? StudioText.Get("ai.named.unreadable") : AiWords.Gist(AiSummary.Of(brain, helps), Name);
				string named = users == 0 ? StudioText.Get("ai.named.named_none") : StudioText.Plural("ai.named.named_by", users);
				ThemedButton choice = AiUi.Choice(left, StudioText.Get("ai.named.brain", ("brain", name)), StudioText.Get("common.two_sentences", ("first", goes), ("second", named)), field == brainField, () => SwitchTo(brainField));
				choice.name = "Named " + name;
			}
			ThemedButton add = AiUi.Choice(left, StudioText.Get("ai.named.add"), StudioText.Get("ai.named.add_text"), false, () => AddNamed());
			add.name = "Add a named brain";
		}

		/// <summary>Edits another of the ability's brains here (AIConfigB or a named brain), its changes kept in the ability as they were made; thinks again.</summary>
		public void SwitchTo(string brainField)
		{
			if (string.IsNullOrEmpty(brainField) || brainField == field || shared != null)
			{
				return;
			}
			popover?.Close();
			field = brainField;
			own = OwnAtOpen();
			ownBrain = null;
			likeOf = null;
			numbers.Clear();
			middleAt = 1f;
			if (titleText != null)
			{
				titleText.text = Title;
			}
			if (introText != null)
			{
				introText.text = Intro;
			}
			if (left != null)
			{
				FillChoices();
				FillScore();
			}
			Rethink();
		}

		/// <summary>+ Add a named brain: a brain of the ability's own (the one its move actions name and it hasn't yet, else the next free Custom), starting as AiNamed.Starting, named by the first move action naming none (BrainId), and edited here; one change on Undo. Returns its name.</summary>
		public string AddNamed(string typed = null)
		{
			OrderedJson json = JsonNow;
			if (json == null || shared != null)
			{
				return null;
			}
			string wanted = AiAbility.NameOfField(field);
			string name = typed != null ? AiNamed.NameFrom(typed) : wanted != null && !AiNamed.Has(json, wanted) ? wanted : AiNamed.NewName(json);
			if (!AiNamed.IsName(name) || AiNamed.Has(json, name))
			{
				return null;
			}
			string brainField = AiNamed.Field(name);
			AiMoveAction unnamed = AiNamed.Users(json).Count == 0 ? AiMoves.Actions(json).FirstOrDefault(a => a.BrainField == null && AdvancedFormat.Current?.Action(a.Type)?.Param(AiNamed.BrainParam) != null) : null;
			editor.Fix(new ScreenProblem
			{
				Fixed = draft =>
				{
					AbilityDraft copy = AiAbility.With(draft, AiNamed.Starting(), brainField);
					if (unnamed != null && copy.IsAdvanced)
					{
						copy.Original = OrderedJson.Parse(AiMoves.WithParam(copy.Original, unnamed.Index, AiNamed.BrainParam, OrderedJson.String("#" + name)).ToString());
					}
					return copy;
				}
			});
			saved = false;
			StudioEvents.Raise("ai.changed", ("what", "named"));
			if (brainField == field)
			{
				own = true;
				FillChoices();
				FillScore();
				Rethink();
			}
			else
			{
				SwitchTo(brainField);
			}
			return name;
		}

		/// <summary>The mod's named brain the ability's AI is a copy of (its SharedBrain), or null when its AI is its own or that brain is gone from the mod.</summary>
		private string UsingShared()
		{
			string name = editor.Draft.SharedBrain;
			return name != null && ModBrains.Of(editor.ModRoot, name) != null ? name : null;
		}

		/// <summary>The mod's named brains, each a choice (its name, what it goes for, the abilities using it), the one the ability uses highlighted; picking one makes the ability use it by name.</summary>
		private void ModBrainChoices(string usedBrain)
		{
			List<ModBrain> brains = ModBrains.All(editor.ModRoot);
			if (brains.Count == 0)
			{
				return;
			}
			AiUi.Heading(left, StudioText.Get("ai.choice.mod_brains"));
			bool helps = AiLookup.Helps(editor.Draft);
			foreach (ModBrain each in brains)
			{
				string name = each.Name;
				string goes = AiWords.Gist(AiSummary.Of(each.Brain, helps), Name);
				ThemedButton choice = AiUi.Choice(left, StudioText.Get("ai.choice.mod_brain", ("brain", name)), StudioText.Get("common.two_sentences", ("first", goes), ("second", UsedByWords(name))), usedBrain == name, () => UseShared(name));
				choice.name = "Brain " + name;
			}
		}

		/// <summary>Who uses a named brain, in a sentence (the mod's abilities whose notes name it, this one counted while it uses it unsaved).</summary>
		private string UsedByWords(string name)
		{
			List<string> users = Users(name).Select(AbilityName).ToList();
			return users.Count == 0 ? StudioText.Get("ai.shared.used_by_none") : StudioText.Get("ai.shared.used_by", ("abilities", StudioText.List(users)));
		}

		/// <summary>The ids of the abilities using a named brain: the mod's whose saved notes name it, with this ability while its unsaved state uses it (and without it while it no longer does).</summary>
		private List<string> Users(string name)
		{
			List<string> users = ModBrains.UsedBy(editor.ModRoot, name).Select(u => u.id).ToList();
			string id = editor.IsNew ? null : editor.Draft.Id;
			bool usesNow = editor.Draft.SharedBrain == name;
			if (id != null && !usesNow)
			{
				users.Remove(id);
			}
			if (usesNow && !users.Contains(id ?? editor.GameId))
			{
				users.Add(id ?? editor.GameId);
			}
			return users;
		}

		/// <summary>The mod's brain edited for all: who uses it, on the left above where it can start from, and taking it out of the mod (its users keep their copy as their own).</summary>
		private void SharedUsers()
		{
			VerticalLayoutGroup card = Ui.Card(left, Ui.Pad(14, 14, 10, 12), 4f, "input");
			card.name = "Used by";
			Ui.Text(card.transform, StudioText.Get("ai.shared.users_heading"), 17f, true, "text");
			Ui.Text(card.transform, UsedByWords(shared), 16f, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(card.transform, 8f);
			WorkbenchUi.Small(row.transform, StudioText.Get("ai.shared.remove"), RemoveShared, ButtonKind.Plain, 160f, 40f);
			Ui.Space(row.transform);
		}

		/// <summary>Takes the mod's brain edited for all out of the mod (ModBrains.Remove: the abilities using it keep their copy as their own) and closes; when the computer won't let its files be changed, nothing is, and the dialog says why.</summary>
		public void RemoveShared()
		{
			if (shared == null)
			{
				return;
			}
			try
			{
				List<string> users = ModBrains.Remove(editor.ModRoot, shared);
				Debug.Log("STUDIO_AI took the mod's brain " + shared + " out; its users keep their copy: " + string.Join(", ", users));
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				if (saveProblem != null)
				{
					saveProblem.text = ModChange.Said(failed, editor.ModRoot);
					saveProblem.gameObject.SetActive(true);
				}
				return;
			}
			StudioEvents.Raise("ai.changed", ("what", "shared"));
			app?.CloseDialog();
		}

		/// <summary>The middle: what it goes for, its problems, its weight, what it looks at, and adding another.</summary>
		private void FillScore()
		{
			float at = middleAt;
			if (middleScroll != null && middle.childCount > 0)
			{
				at = middleAt = middleScroll.verticalNormalizedPosition;
			}
			AiUi.Clear(middle);
			AiBrain brain = Brain;
			bool helps = AiLookup.Helps(editor.Draft);
			string inherited = brain == null && !Move ? AiAbility.Parent(editor.Draft) : null;
			AiGist gist = AiSummary.Of(brain ?? (inherited != null ? AiLookup.Of(content, inherited).Brain : null), helps);
			string usedBrain = shared == null && !Move ? UsingShared() : null;
			if (usedBrain != null)
			{
				SharedCard(usedBrain, brain);
			}
			if (!Move)
			{
				Ui.Text(middle, AiWords.Gist(gist, Name), 20f, true, gist.Focus == AiFocus.None || gist.Focus == AiFocus.Broken ? "error" : "accent");
			}
			if (likeOf != null && usedBrain == null)
			{
				Ui.Text(middle, StudioText.Get("ai.like.copied", ("ability", likeOf)), 16f, false, "muted");
			}
			if (brain == null)
			{
				Ui.Text(middle, inherited != null ? StudioText.Get("ai.ability.inherits", ("parent", AbilityName(inherited))) : Move ? StudioText.Get("ai.move_skill.no_brain") : StudioText.Get("ai.ability.none_note"), 17f, false, "muted");
				if (Move && shared == null)
				{
					HorizontalLayoutGroup make = Ui.Row(middle, 8f);
					ThemedButton addThis = WorkbenchUi.Small(make.transform, StudioText.Get("ai.named.add_this", ("brain", AiAbility.NameOfField(field))), () => AddNamed(), ButtonKind.Primary, 240f, 44f);
					addThis.name = "Add this brain";
					Ui.Space(make.transform);
				}
				Relayout(at);
				return;
			}
			if (usedBrain != null)
			{
				foreach (AiConsideration part in brain.Used)
				{
					Ui.Text(middle, AiWords.PartWords(part), 16f, false, "text");
				}
				Relayout(at);
				return;
			}
			if (shared == null && !Move)
			{
				ShareRow();
			}
			List<AiProblem> problems = AiTypes.Problems(brain, AiAbility.AimsAtHex(editor.Draft));
			if (problems.Count > 0)
			{
				VerticalLayoutGroup wrong = Ui.Card(middle, Ui.Pad(16, 16, 10, 12), 4f, "input");
				Ui.Text(wrong.transform, StudioText.Get("ai.ability.problems"), 17f, true, "error");
				foreach (AiProblem problem in problems)
				{
					Ui.Text(wrong.transform, AiWords.Problem(problem), 16f, false, problem.Breaks ? "error" : "text");
				}
			}
			Weight(brain);
			if (gist.Focus == AiFocus.Never)
			{
				Ui.Text(middle, StudioText.Get("ai.ability.never_note"), 16f, false, "muted");
			}
			Ui.Text(middle, StudioText.Get("ai.ability.looks_at"), 20f, true, "text");
			Ui.Text(middle, StudioText.Get("ai.ability.looks_at_text"), 16f, false, "muted");
			Dictionary<string, float> measured = Measured();
			foreach (AiConsideration consideration in brain.Considerations)
			{
				Consideration(consideration, measured);
			}
			HorizontalLayoutGroup add = Ui.Row(middle, 8f);
			ThemedButton adding = WorkbenchUi.Small(add.transform, StudioText.Get("ai.ability.add"), null, ButtonKind.Plain, 200f, 44f);
			adding.onClick.AddListener(() => PickType((RectTransform)adding.transform, null));
			Ui.Space(add.transform);
			Relayout(at);
		}

		private void Relayout(float at)
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate(middle);
			if (middleScroll != null)
			{
				middleScroll.verticalNormalizedPosition = at;
			}
		}

		/// <summary>The card of an ability using one of the mod's named brains: its name, who else uses it, Edit (all users) and Make my own copy; when its AI was changed apart from the brain (in its file), saying so with Use it again.</summary>
		private void SharedCard(string name, AiBrain brain)
		{
			VerticalLayoutGroup card = UiAnchors.Register("ai.shared", Ui.Card(middle, Ui.Pad(16, 16, 10, 12), 6f, "input"));
			card.name = "Uses the mod's brain";
			Ui.Text(card.transform, StudioText.Get("ai.shared.uses", ("brain", name)), 19f, true, "accent");
			Ui.Text(card.transform, UsedByWords(name), 16f, false, "muted");
			AiBrain theirs = ModBrains.Of(editor.ModRoot, name);
			if (theirs != null && brain != null && !theirs.SameAs(brain))
			{
				Ui.Text(card.transform, StudioText.Get("ai.shared.differs", ("brain", name)), 16f, false, "error");
			}
			FlowLayout buttons = SentenceView.Flow(card.transform, "Shared buttons");
			buttons.wordGap = 8f;
			buttons.lineGap = 6f;
			WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.shared.edit"), () => EditShared(name), ButtonKind.Primary, 160f, 42f);
			WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.shared.own_copy"), MakeOwnCopy, ButtonKind.Plain, 160f, 42f);
			if (theirs != null && brain != null && !theirs.SameAs(brain))
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.shared.again", ("brain", name)), () => UseShared(name), ButtonKind.Plain, 160f, 42f);
			}
		}

		/// <summary>Share it as…: a button opening a little form naming the AI as one of the mod's brains, which other abilities then use by name.</summary>
		private void ShareRow()
		{
			HorizontalLayoutGroup row = Ui.Row(middle, 8f, null, "Share");
			ThemedButton share = WorkbenchUi.Small(row.transform, StudioText.Get("ai.shared.share"), null, ButtonKind.Plain, 160f, 42f);
			share.onClick.AddListener(() => OpenShare((RectTransform)share.transform));
			TextMeshProUGUI note = Ui.Text(row.transform, StudioText.Get("ai.shared.share_text"), 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(note, flexibleWidth: 1f);
		}

		/// <summary>Opens Share it as… under a button: a name for the brain (made into one: ModBrains.NameFrom), why it can't be one, and Share (Return in the name presses it, not the dialog's main button).</summary>
		public void OpenShare(RectTransform chip)
		{
			popover?.Close();
			string typed = "";
			popover = Popover.Show(layer, chip, StudioText.Get("ai.shared.share_title"), (p, panel) =>
			{
				Ui.Text(panel, StudioText.Get("ai.shared.share_intro"), 16f, false, "muted");
				TextMeshProUGUI problem = null;
				TextMeshProUGUI shows = null;
				TMP_InputField name = Ui.TextField(panel, StudioText.Get("ai.shared.name_hint"), "", text =>
				{
					typed = text;
					string made = ModBrains.NameFrom(text);
					shows.text = made.Length == 0 ? "" : StudioText.Get("ai.shared.name_is", ("brain", made));
					problem.text = "";
				});
				Ui.Size(name, height: 48f, flexibleWidth: 1f);
				Ui.Focus(name);
				shows = Ui.Text(panel, "", 15f, false, "muted");
				problem = Ui.Text(panel, "", 15f, false, "error");
				HorizontalLayoutGroup buttons = Ui.Row(panel, 8f);
				Ui.Space(buttons.transform);
				WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.shared.share_go"), () =>
				{
					string refused = ShareAs(typed);
					if (refused != null)
					{
						problem.text = refused;
						return;
					}
					p.Close();
				}, ButtonKind.Primary, 120f, 42f);
				DialogKeys.OwnReturn(name, () =>
				{
					string refused = ShareAs(typed);
					if (refused != null)
					{
						problem.text = refused;
						return;
					}
					p.Close();
				});
			}, 440f);
		}

		/// <summary>Shares the AI as one of the mod's named brains under a typed name (written into the mod at once), this ability then using it by name (saved with it); null when shared, else why not in words.</summary>
		public string ShareAs(string typed)
		{
			AiBrain brain = Brain;
			if (brain == null)
			{
				return StudioText.Get("ai.shared.refused.none");
			}
			string refused = ModBrains.Refusal(editor.ModRoot, typed);
			if (refused == ModBrains.Refusals.Empty)
			{
				return StudioText.Get("ai.shared.refused.empty");
			}
			if (refused == ModBrains.Refusals.Taken)
			{
				return StudioText.Get("ai.shared.refused.taken", ("brain", ModBrains.NameFrom(typed)));
			}
			string name;
			try
			{
				name = ModBrains.Share(editor.ModRoot, typed, brain);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				return ModChange.Said(failed, editor.ModRoot);
			}
			Debug.Log("STUDIO_AI shared the AI of " + editor.Draft.Id + " as the mod's brain " + name);
			StudioEvents.Raise("ai.changed", ("what", "shared"));
			UseShared(name);
			return null;
		}

		/// <summary>Makes the ability use one of the mod's named brains by name: its AI a copy of it, noted (saved with the ability); one change on Undo.</summary>
		public void UseShared(string name)
		{
			AiBrain brain = ModBrains.Of(editor.ModRoot, name);
			if (brain == null)
			{
				return;
			}
			Remember();
			own = false;
			likeOf = null;
			Set(brain, name);
		}

		/// <summary>Make my own copy: the ability keeps the brain's copy as its own AI, no longer changed with the mod's brain; one change on Undo.</summary>
		public void MakeOwnCopy()
		{
			own = true;
			Set(Brain, null);
		}

		/// <summary>Edit (all users): opens the mod's brain in this editor for every ability using it (its own Save and Cancel), this dialog shown again when it goes, following the brain when it was saved.</summary>
		public void EditShared(string name)
		{
			if (app == null)
			{
				return;
			}
			popover?.Close();
			handingOver = true;
			AbilityAiDialog opened = SharedBrain(app, editor, name, content, caster, names, done =>
			{
				handingOver = false;
				app.ShowDialog(this);
				if (editor.Draft.SharedBrain == name && ModBrains.Of(editor.ModRoot, name) == null)
				{
					Set(Brain, null);
				}
				else if (done.Saved && editor.Draft.SharedBrain == name)
				{
					AiBrain now = ModBrains.Of(editor.ModRoot, name);
					if (now != null && !now.SameAs(Brain))
					{
						Set(now, name);
					}
				}
				else
				{
					Rethink();
				}
			});
			if (opened == null)
			{
				handingOver = false;
			}
		}

		/// <summary>For a move skill: what each of its OnThink actions does (the game's move AIs: walking closer, into range, away, retreating when hurt, using a skill), each parameter as the game's parser reads it in a field (its default as its hint), changed in the skill at once.</summary>
		private void MoveActions()
		{
			OrderedJson json = editor.Draft.Original;
			List<AiMoveAction> actions = AiMoves.Actions(json);
			if (actions.Count == 0)
			{
				Ui.Text(left, StudioText.Get("ai.move_skill.no_actions"), 16f, false, "muted");
				return;
			}
			foreach (AiMoveAction action in actions)
			{
				VerticalLayoutGroup card = Ui.Card(left, Ui.Pad(14, 14, 10, 12), 6f);
				card.name = "Action " + action.Type;
				Ui.Text(card.transform, AdvancedWords.Action(action.Type), 19f, true, "text");
				Ui.Text(card.transform, AiWords.MoveAction(action.Type), 15f, false, "muted");
				ActionSpec spec = AdvancedFormat.Current?.Action(action.Type);
				List<string> names = (spec?.Params ?? new ParamSpec[0]).Select(p => p.Name).Concat((action.Params?.Members ?? new KeyValuePair<string, OrderedJson>[0]).Select(m => m.Key)).Distinct().ToList();
				foreach (string param in names)
				{
					ParamSpec known = spec?.Param(param);
					int index = action.Index;
					string parameter = param;
					Ui.Text(card.transform, AdvancedWords.Param(action.Type, param), 15f, true, known != null && known.Required ? "text" : "muted");
					TMP_InputField value = Ui.TextField(card.transform, known?.Default ?? StudioText.Get("ai.param.empty"), action.Param(param) ?? "", null);
					value.name = "Param " + param;
					Ui.Size(value, height: 44f, flexibleWidth: 1f);
					value.onEndEdit.AddListener(typed => SetMoveParam(index, parameter, typed));
				}
			}
		}

		/// <summary>Sets one parameter of the move skill's OnThink action at index (empty: taken out, the game's default then), and thinks again.</summary>
		public void SetMoveParam(int index, string parameter, string typed)
		{
			OrderedJson json = editor.Draft.Original;
			if (json == null)
			{
				return;
			}
			OrderedJson changed = AiMoves.WithParam(json, index, parameter, string.IsNullOrWhiteSpace(typed) ? null : AiBrain.Value(typed));
			if (changed.SameAs(json))
			{
				return;
			}
			editor.Fix(new ScreenProblem
			{
				Fixed = draft =>
				{
					AbilityDraft copy = draft.Clone();
					copy.Original = OrderedJson.Parse(changed.ToString());
					return copy;
				}
			});
			saved = false;
			Rethink();
			FillChoices();
		}

		/// <summary>Opens Like the game's under its choice: the game's abilities with an AI, searched by name, the closest by kind and target first, each with what it goes for; the one clicked shows its AI in words (its weight and each part) with Use its AI, which copies it (one change on Undo).</summary>
		public void OpenLike(RectTransform chip)
		{
			popover?.Close();
			List<AiGameChoice> all = AiLikeGame.For(content, editor.Draft, "", AbilityName);
			List<PickerItem> items = all.Select(c => new PickerItem { Id = c.Id, Name = c.Name, Detail = AiWords.Gist(AiSummary.Of(c.Brain, c.Helps), c.Name) }).ToList();
			popover = Popover.Show(layer, chip, StudioText.Get("ai.like.title"), (p, panel) =>
			{
				Ui.Text(panel, StudioText.Get("ai.like.intro", ("ability", Name)), 16f, false, "muted");
				RectTransform preview = null;
				LookPicker.Rows(panel, items, null, item =>
				{
					LikePreview(preview, all.FirstOrDefault(c => c.Id == item.Id), p);
				});
				DialogKeys.OwnReturn(panel.GetComponentInChildren<TMP_InputField>(), null);
				preview = (RectTransform)Ui.Column(panel, 4f, null, "Preview").transform;
				LikePreview(preview, null, p);
			}, 520f);
			popover.Side = left;
		}

		/// <summary>What a game ability's AI does, in words (what it goes for, its weight, each part it looks at), with Use its AI; a line asking to pick one when none is.</summary>
		private void LikePreview(RectTransform preview, AiGameChoice choice, Popover p)
		{
			if (preview == null)
			{
				return;
			}
			AiUi.Clear(preview);
			if (choice == null)
			{
				Ui.Text(preview, StudioText.Get("ai.like.pick"), 15f, false, "muted");
				return;
			}
			VerticalLayoutGroup card = Ui.Card(preview, Ui.Pad(14, 14, 10, 12), 4f, "input");
			card.name = "Like preview";
			AiPreset? preset = AiPresets.Which(choice.Brain);
			Ui.Text(card.transform, preset.HasValue ? StudioText.Get("ai.like.is_preset", ("ability", choice.Name), ("preset", AiWords.Preset(preset.Value))) : StudioText.Get("ai.like.its", ("ability", choice.Name)), 17f, true, "text");
			Ui.Text(card.transform, AiWords.Gist(AiSummary.Of(choice.Brain, AiLookup.Helps(editor.Draft)), Name), 16f, false, "accent");
			Ui.Text(card.transform, StudioText.Get("ai.like.weight", ("weight", AiWords.Number(choice.Brain.Weight ?? 0))), 15f, false, "muted");
			foreach (AiConsideration part in choice.Brain.Used)
			{
				Ui.Text(card.transform, AiWords.PartWords(part), 15f, false, "text");
			}
			HorizontalLayoutGroup buttons = Ui.Row(card.transform, 8f);
			Ui.Space(buttons.transform);
			WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.like.use"), () =>
			{
				p.Close();
				UseLike(choice);
			}, ButtonKind.Primary, 150f, 42f);
		}

		/// <summary>Copies a game ability's AI onto this one, as the game's (its own status named where the game's names its own): one change on Undo.</summary>
		public void UseLike(AiGameChoice choice)
		{
			AiBrain copy = AiLikeGame.Copy(choice, AiAbility.ModifierOf(editor.Draft));
			if (copy == null)
			{
				return;
			}
			Remember();
			own = AiPresets.Which(copy) == null;
			likeOf = choice.Name;
			Set(copy, null);
			StudioEvents.Raise("ai.changed", ("what", "like"));
		}

		/// <summary>Sets the brain and which of the mod's named brains the ability uses (null: its own) in one change; thinks again and shows it.</summary>
		private void Set(AiBrain brain, string sharedName)
		{
			string edited = field;
			bool forAll = shared != null;
			editor.Fix(new ScreenProblem
			{
				Fixed = draft =>
				{
					AbilityDraft copy = AiAbility.With(draft, brain, edited);
					if (!forAll && edited == AiAbility.Field)
					{
						copy.SharedBrain = sharedName;
					}
					return copy;
				}
			});
			saved = false;
			if (alone && status != null)
			{
				status.text = "";
			}
			Rethink();
			FillChoices();
			FillScore();
		}

		/// <summary>The weight line: its name, − its value +, and what it means.</summary>
		private void Weight(AiBrain brain)
		{
			VerticalLayoutGroup card = Ui.Card(middle, Ui.Pad(16, 16, 10, 12), 6f);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 8f);
			TextMeshProUGUI label = Ui.Text(row.transform, StudioText.Get("ai.ability.weight"), 19f, true, "text", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			Ui.Size(label).minWidth = label.preferredWidth;
			double weight = brain.Weight ?? 0;
			WorkbenchUi.Small(row.transform, "-", () => Change(Brain.WithWeight(Math.Max(0, Math.Round((Brain.Weight ?? 0) - 0.1, 2)))), ButtonKind.Plain, 40f, 40f);
			TMP_InputField field = Ui.TextField(row.transform, "", AiWords.Number(weight), null);
			Ui.Size(field, 90f, 44f, 0f);
			field.onEndEdit.AddListener(text =>
			{
				if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double typed) && typed >= 0 && !double.IsInfinity(typed))
				{
					Change(Brain.WithWeight(typed));
				}
			});
			WorkbenchUi.Small(row.transform, "+", () => Change(Brain.WithWeight(Math.Round((Brain.Weight ?? 0) + 0.1, 2))), ButtonKind.Plain, 40f, 40f);
			Ui.Space(row.transform);
			Ui.Text(card.transform, StudioText.Get("ai.ability.weight_text"), 16f, false, "muted");
		}

		/// <summary>One part's card: on or off, its name, what it looks at, take out; its graph beside how it measures, its shape, curve and numbers, and its parameters.</summary>
		private void Consideration(AiConsideration consideration, Dictionary<string, float> measured)
		{
			string name = consideration.Name;
			VerticalLayoutGroup card = Ui.Card(middle, Ui.Pad(16, 16, 10, 14), 8f);
			if (!consideration.On)
			{
				card.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.6f);
			}
			HorizontalLayoutGroup head = Ui.Row(card.transform, 8f);
			RectTransform check = Ui.Node("On", head.transform);
			Ui.Size(check, 90f, 40f);
			HorizontalLayoutGroup checkRow = check.gameObject.AddComponent<HorizontalLayoutGroup>();
			checkRow.childControlWidth = true;
			checkRow.childControlHeight = true;
			checkRow.childForceExpandWidth = false;
			checkRow.childAlignment = TextAnchor.MiddleLeft;
			AiUi.Check(check, StudioText.Get("ai.ability.on"), consideration.On, on => Change(Brain.Switched(name, on)));
			TMP_InputField named = Ui.TextField(head.transform, StudioText.Get("ai.ability.name_hint"), name, null);
			named.onEndEdit.AddListener(text => Change(Brain.Renamed(name, text)));
			RectTransform takeOut = SentenceView.IconChip(head.transform, "icon_cross", () => Change(Brain.Without(name)));
			takeOut.gameObject.name = StudioText.Get("ai.ability.take_out");
			Ui.Size(takeOut, 44f, 44f);
			FlowLayout looks = SentenceView.Flow(card.transform, "Looks at");
			looks.wordGap = 8f;
			ThemedButton type = WorkbenchUi.Small(looks.transform, AiWords.Type(consideration.Type), null, consideration.On ? ButtonKind.Primary : ButtonKind.Plain, 120f, 42f);
			type.onClick.AddListener(() => PickType((RectTransform)type.transform, name));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 14f);
			row.childAlignment = TextAnchor.UpperLeft;
			AiCurve curve = consideration.Curve;
			VerticalLayoutGroup graphColumn = Ui.Column(row.transform, 2f);
			Ui.Size(graphColumn, 210f).minWidth = 210f;
			Ui.Text(graphColumn.transform, StudioText.Get("ai.ability.gives"), 15f, false, "muted");
			AiCurveGraph graph = AiCurveGraph.Make(graphColumn.transform, curve, 210f, 140f, changed => Change(Brain.WithCurve(name, changed)));
			bool marked = measured.TryGetValue(name, out float input);
			graph.Measured = marked ? input : float.NaN;
			Ui.Text(graphColumn.transform, StudioText.Get("ai.ability.measured"), 15f, false, "muted", TextAlignmentOptions.Right);
			VerticalLayoutGroup side = Ui.Column(row.transform, 6f);
			Ui.Size(side, flexibleWidth: 1f);
			Ui.Text(side.transform, AiWords.Measures(consideration.Type), 16f, false, "text");
			if (consideration.On && AiTypes.LooksAtTarget(consideration) && AiAbility.AimsAtHex(editor.Draft))
			{
				Ui.Text(side.transform, AiWords.Problem(new AiProblem { Code = AiProblems.NeedsTarget, Consideration = name, Value = consideration.Type, Breaks = true }), 15f, false, "error");
			}
			if (marked && measuredOn != null && measuredParts.TryGetValue(name, out AiPart part))
			{
				Ui.Text(side.transform, StudioText.Get("ai.ability.red_line", ("target", UnitName(measuredOn)), ("part", AiWords.Part(part))), 15f, false, "muted");
			}
			FlowLayout buttons = SentenceView.Flow(card.transform, "Curve");
			buttons.wordGap = 8f;
			buttons.lineGap = 6f;
			AiShape? shape = curve?.Shape;
			ThemedButton shapeButton = WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.ability.shape_is", ("shape", shape.HasValue ? AiWords.Shape(shape.Value) : StudioText.Get("ai.shape.own"))), null, ButtonKind.Plain, 100f, 40f);
			shapeButton.onClick.AddListener(() => PickShape((RectTransform)shapeButton.transform, name));
			ThemedButton typeButton = WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.ability.curve_is", ("curve", AiWords.CurveType(curve?.Type ?? ResponseCurveType.Linear))), null, ButtonKind.Plain, 100f, 40f);
			typeButton.onClick.AddListener(() => PickCurveType((RectTransform)typeButton.transform, name));
			bool numbersShown = numbers.Contains(name) || curve == null || !curve.Draggable;
			WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.ability.numbers"), () =>
			{
				if (!numbers.Remove(name))
				{
					numbers.Add(name);
				}
				FillScore();
			}, numbersShown ? ButtonKind.Primary : ButtonKind.Plain, 100f, 40f);
			if (numbersShown)
			{
				Numbers(card.transform, name, curve, consideration.CurveText);
			}
			Params(card.transform, consideration);
		}

		/// <summary>A curve's four numbers, each in a field under its name for the curve's type, with how they make what it gives and the curve as the file writes it under them; a curve the game can't read as its text, to mend.</summary>
		private void Numbers(Transform parent, string name, AiCurve curve, string written)
		{
			if (curve == null)
			{
				Ui.Text(parent, StudioText.Get("ai.numbers.unreadable"), 15f, false, "error");
				TMP_InputField text = Ui.TextField(parent, "", written ?? "", null);
				Ui.Size(text, height: 48f, flexibleWidth: 1f);
				text.onEndEdit.AddListener(typed =>
				{
					AiCurve parsed = AiCurve.Parse(typed.Trim());
					if (parsed != null)
					{
						Change(Brain.WithCurve(name, parsed));
					}
				});
				return;
			}
			GridLayoutGroup grid = Ui.Node("Numbers", parent).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(126f, 78f);
			grid.spacing = new Vector2(10f, 6f);
			grid.constraint = GridLayoutGroup.Constraint.Flexible;
			float[] values = { curve.M, curve.K, curve.B, curve.C };
			for (int i = 0; i < 4; i++)
			{
				int which = i;
				VerticalLayoutGroup cell = Ui.Column(grid.transform, 2f, null, "Number");
				TextMeshProUGUI label = Ui.Text(cell.transform, AiWords.CurveNumber(curve.Type, which), 15f, true, "text");
				label.enableWordWrapping = false;
				label.overflowMode = TextOverflowModes.Ellipsis;
				TMP_InputField field = Ui.TextField(cell.transform, "", AiCurve.Number(values[which]), null);
				Ui.Size(field, height: 44f, flexibleWidth: 1f);
				field.onEndEdit.AddListener(typed =>
				{
					if (!float.TryParse(typed.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float number) || float.IsNaN(number) || float.IsInfinity(number))
					{
						return;
					}
					AiCurve now = Brain?.Find(name)?.Curve ?? curve;
					float[] next = { now.M, now.K, now.B, now.C };
					next[which] = number;
					Change(Brain.WithCurve(name, new AiCurve(now.Type, next[0], next[1], next[2], next[3])));
				});
			}
			Ui.Text(parent, AiWords.CurveRule(curve.Type), 15f, false, "muted");
			Ui.Text(parent, StudioText.Get("ai.numbers.written", ("curve", curve.ToString())), 14f, false, "muted");
		}

		/// <summary>A part's parameters as the game reads them (each a label and a field, a needed one's hint saying so, a default as its hint; a team in words, picked from a list), then any others it has.</summary>
		private void Params(Transform parent, AiConsideration consideration)
		{
			string name = consideration.Name;
			List<AiParameter> known = AiTypes.ParametersOf(consideration.Type);
			List<string> extra = (consideration.Params?.Members ?? new KeyValuePair<string, OrderedJson>[0]).Select(m => m.Key).Where(k => known.All(p => p.Name != k)).ToList();
			if (known.Count == 0 && extra.Count == 0)
			{
				return;
			}
			GridLayoutGroup grid = Ui.Node("Params", parent).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(270f, 84f);
			grid.spacing = new Vector2(12f, 6f);
			grid.constraint = GridLayoutGroup.Constraint.Flexible;
			foreach ((string param, bool required, string fallback) in known.Select(p => (p.Name, p.Required, p.Default)).Concat(extra.Select(e => (e, false, (string)null))))
			{
				string parameter = param;
				VerticalLayoutGroup cell = Ui.Column(grid.transform, 2f);
				TextMeshProUGUI label = Ui.Text(cell.transform, AiWords.Param(param), 15f, true, required ? "text" : "muted");
				label.enableWordWrapping = false;
				label.overflowMode = TextOverflowModes.Ellipsis;
				string value = consideration.Param(param);
				if (param == "Owner" || param == "IncludeUnreachable")
				{
					bool yes = (value ?? fallback ?? "0").Trim() == "1";
					HorizontalLayoutGroup two = Ui.Row(cell.transform, 6f);
					WorkbenchUi.Small(two.transform, param == "Owner" ? StudioText.Get("ai.param.owner_target") : StudioText.Get("ai.param.no"), () => Change(Brain.WithParam(name, parameter, AiBrain.Number(0))), yes ? ButtonKind.Plain : ButtonKind.Primary, 80f, 40f);
					WorkbenchUi.Small(two.transform, param == "Owner" ? StudioText.Get("ai.param.owner_itself") : StudioText.Get("ai.param.yes"), () => Change(Brain.WithParam(name, parameter, AiBrain.Number(1))), yes ? ButtonKind.Primary : ButtonKind.Plain, 80f, 40f);
					continue;
				}
				if (param == "TeamFilter" && AiWords.Team(value ?? fallback) != null)
				{
					ThemedButton team = WorkbenchUi.Small(cell.transform, AiWords.Team(value ?? fallback), null, ButtonKind.Plain, 120f, 40f);
					team.onClick.AddListener(() => OpenChoices((RectTransform)team.transform, AiWords.Param(parameter), AiWords.Teams.Select(t => (AiWords.Team(t), (string)null, t == (value ?? fallback), (Action)(() => Change(Brain.WithParam(name, parameter, OrderedJson.String(t)))))).ToList(), 360f));
					continue;
				}
				if (value == ReachExpression)
				{
					HorizontalLayoutGroup reach = Ui.Row(cell.transform, 6f);
					WorkbenchUi.Small(reach.transform, StudioText.Get("ai.param.its_reach"), null, ButtonKind.Primary, 80f, 40f);
					int hexes = editor.Draft.Reach.Kind == ReachKind.Hexes ? editor.Draft.Reach.Hexes : 4;
					WorkbenchUi.Small(reach.transform, StudioText.Get("ai.param.type_number"), () => Change(Brain.WithParam(name, parameter, AiBrain.Number(hexes))), ButtonKind.Plain, 80f, 40f);
					continue;
				}
				TMP_InputField field = Ui.TextField(cell.transform, fallback ?? StudioText.Get("ai.param.empty"), value ?? "", null);
				Ui.Size(field, height: 48f, flexibleWidth: 1f);
				field.onEndEdit.AddListener(typed => Change(Brain.WithParam(name, parameter, string.IsNullOrWhiteSpace(typed) ? null : AiBrain.Value(typed))));
			}
		}

		/// <summary>The measure each part of the ability's best use gave in the last thinking, by the part's name.</summary>
		private Dictionary<string, float> Measured()
		{
			Dictionary<string, float> found = new Dictionary<string, float>();
			AiDecision decision = watch?.Last?.Thinkers.FirstOrDefault();
			AiOption best = decision?.options.Where(o => Move ? o.kind == AiOptionKind.Move && o.parts.Count > 0 : o.kind == AiOptionKind.Use && o.ability == editor.Draft.Id).OrderByDescending(o => o.score).FirstOrDefault();
			measuredOn = best?.target;
			measuredParts.Clear();
			foreach (AiPart part in best?.parts ?? new List<AiPart>())
			{
				found[part.name] = part.input;
				measuredParts[part.name] = part;
			}
			return found;
		}

		/// <summary>Shows a part's numbers, as its Its numbers button does.</summary>
		public void ShowNumbers(string part)
		{
			numbers.Add(part);
			FillScore();
		}

		/// <summary>Takes the AI out: enemies never use it.</summary>
		public void UseNone()
		{
			Use(null);
		}

		/// <summary>Takes the AI out (none: enemies never use it), or sets one.</summary>
		private void Use(AiBrain brain)
		{
			own = false;
			Remember();
			likeOf = null;
			Change(brain, true);
		}

		/// <summary>Starts from a preset (the buff's naming the ability's own modifier); none that looks at its target for an ability aimed at a hex, which has none (the game's AI would break on it).</summary>
		public void UsePreset(AiPreset preset)
		{
			if (AiPresets.LooksAtTarget(preset) && AiAbility.AimsAtHex(editor.Draft))
			{
				return;
			}
			Remember();
			own = false;
			likeOf = null;
			Change(AiPresets.Make(preset, AiAbility.ModifierOf(editor.Draft)), true);
			StudioEvents.Raise("ai.changed", ("what", "preset"));
		}

		/// <summary>Uses your own: the one made before a preset was picked, else the AI it has (or its kind's preset) to change.</summary>
		public void UseOwn()
		{
			own = true;
			likeOf = null;
			AiBrain brain = ownBrain ?? Brain ?? AiPresets.Make(AiPresets.For(editor.Draft), AiAbility.ModifierOf(editor.Draft));
			Change(brain, true);
		}

		private void Remember()
		{
			AiBrain brain = Brain;
			if (brain != null && UsingShared() == null && (own || AiPresets.Which(brain) == null))
			{
				ownBrain = brain;
			}
		}

		/// <summary>Adds a part of a type (or, with name, makes that part look at the type), from a popover of the types the game knows, each with how it measures.</summary>
		private void PickType(RectTransform chip, string name)
		{
			OpenChoices(chip, StudioText.Get("ai.ability.add_title"), AiTypes.All.Select(t => (AiWords.Type(t), AiWords.Measures(t), name != null && Brain?.Find(name)?.Type == t, (Action)(() =>
			{
				string modifier = AiAbility.ModifierOf(editor.Draft);
				AiBrain brain = Brain ?? AiBrain.New(2);
				Change(name == null ? brain.Added(t, brain.NewName(AiWords.Type(t)), modifier) : brain.WithType(name, t, modifier));
			}))).ToList(), 560f);
		}

		/// <summary>Sets a part's curve to one of the common shapes.</summary>
		private void PickShape(RectTransform chip, string name)
		{
			AiShape? now = Brain?.Find(name)?.Curve?.Shape;
			OpenChoices(chip, StudioText.Get("ai.ability.shape"), ((AiShape[])Enum.GetValues(typeof(AiShape))).Where(s => s != AiShape.OnlyWhenYes && s != AiShape.OnlyWhenNo).Select(s => (AiWords.Shape(s), AiWords.ShapeText(s), now == s, (Action)(() => Change(Brain.WithCurve(name, AiCurve.Of(s)))))).ToList(), 400f);
		}

		/// <summary>Sets a part's curve type (its numbers made to suit it).</summary>
		private void PickCurveType(RectTransform chip, string name)
		{
			AiCurve curve = Brain?.Find(name)?.Curve ?? AiCurve.Of(AiShape.Rises);
			OpenChoices(chip, StudioText.Get("ai.ability.curve"), AiCurve.Types.Select(t => (AiWords.CurveType(t), (string)null, curve.Type == t, (Action)(() => Change(Brain.WithCurve(name, curve.WithType(t)))))).ToList(), 360f);
		}

		private void OpenChoices(RectTransform chip, string title, IReadOnlyList<(string label, string note, bool current, Action pick)> choices, float width)
		{
			popover?.Close();
			popover = Popover.Show(layer, chip, title, (p, panel) => Popover.Choices(p, panel, choices, 520f), width);
		}

		/// <summary>Opens the "what it looks at" popover under the add button (for the pictures).</summary>
		public void OpenAdd()
		{
			ThemedButton adding = middle.GetComponentsInChildren<ThemedButton>().LastOrDefault(b => b.label != null && b.label.text == StudioText.Get("ai.ability.add"));
			if (adding != null)
			{
				PickType((RectTransform)adding.transform, null);
			}
		}

		/// <summary>Adds a part of a type, as the add popover does.</summary>
		public void Add(string type)
		{
			AiBrain brain = Brain ?? AiBrain.New(2);
			own = true;
			Change(brain.Added(type, brain.NewName(AiWords.Type(type)), AiAbility.ModifierOf(editor.Draft)));
		}

		/// <summary>Sets the brain it edits (a change by hand makes it your own unless picked whole; the ability no longer uses one of the mod's brains by name, unless that brain is what is edited), refreshes what shows it and thinks again.</summary>
		public void Change(AiBrain brain, bool picked = false)
		{
			if (!picked)
			{
				own = true;
			}
			AiBrain before = Brain;
			if (brain != null && before != null && brain.SameAs(before) && !picked)
			{
				return;
			}
			Set(brain, null);
		}

		private void Rethink()
		{
			watch?.Changed();
		}

		/// <summary>Saves the ability (alone) and closes; when the computer won't let its file be written, nothing is, and the dialog stays open saying why under its intro.</summary>
		public void Save()
		{
			string file;
			try
			{
				if (shared != null)
				{
					AiBrain brain = Brain;
					List<string> changed = brain == null ? new List<string>() : ModBrains.Save(editor.ModRoot, shared, brain);
					file = ModBrains.PathOf(editor.ModRoot);
					Debug.Log("STUDIO_AI saved the mod's brain " + shared + " and " + changed.Count + " abilities using it: " + string.Join(", ", changed));
					StudioEvents.Raise("ai.changed", ("what", "shared"));
				}
				else
				{
					file = AbilityFiles.Save(editor.ModRoot, editor.Draft);
					if (!AiMoves.IsMoveSkill(JsonNow))
					{
						ModBrains.WriteNote(editor.ModRoot, editor.Draft.Id, editor.Draft.SharedBrain);
					}
				}
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				if (saveProblem != null)
				{
					saveProblem.text = StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(StudioText.Get("ai.ability.not_saved"))), ("second", ModChange.Said(failed, editor.ModRoot)));
					saveProblem.gameObject.SetActive(true);
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)saveProblem.transform.parent);
				}
				return;
			}
			saved = true;
			if (shared == null)
			{
				Debug.Log("STUDIO_AI saved the AI of " + editor.Draft.Id + " into " + file);
			}
			app.CloseDialog();
		}

		/// <summary>Reads the ability's file into the content again as it is on disk (alone: the unsaved state laid over it while open goes), or as the edits given lay it over (the mod's brain edited for all: the content as it was when it opened, with what was saved meanwhile).</summary>
		private void Restore(Dictionary<string, string> kept = null)
		{
			if (content == null)
			{
				return;
			}
			(string file, string text) = AbilityFiles.Saved(editor.ModRoot, editor.Draft);
			Dictionary<string, string> edits = kept != null ? new Dictionary<string, string>(kept) : content.Edits.Where(e => !SamePath(e.Key, file)).ToDictionary(e => e.Key, e => e.Value);
			IEnumerable<string> files = new[] { file }.Concat(saved && shared != null ? ModBrains.UsedBy(editor.ModRoot, shared).Select(u => u.file) : Enumerable.Empty<string>()).Distinct();
			content.Reload(files.ToArray(), edits);
		}

		/// <summary>The little fight thought through: the content given the ability as it is now (unsaved), the thinker (the caster, or an orc warrior for a game hero) with it, facing Gerald and another hero (hurt), an orc of its own side beside it, hurt.</summary>
		private AiThinking Think(bool wholeFight)
		{
			if (content == null)
			{
				return new AiThinking { answer = AiAnswers.Failed, errors = { "no content" } };
			}
			(string file, string text) = AbilityFiles.Saved(editor.ModRoot, editor.Draft);
			Dictionary<string, string> edits = content.Edits.ToDictionary(e => e.Key, e => e.Value);
			edits[file] = text;
			content.Reload(new[] { file }, edits);
			AiThinkRequest request = AiThinkRequest.Usual(Thinker(), editor.Draft.Id, Gerald, OtherHero(), Orc);
			AiThinking thought = AiFight.Think(content, wholeFight ? request.Played(3) : request);
			Debug.Log("STUDIO_AI thought " + editor.Draft.Id + " by " + request.thinker + ": " + thought.answer + ", " + thought.decisions.Count + " decisions in " + thought.ms.ToString("F0") + " ms");
			return thought;
		}

		/// <summary>Who thinks: the caster, or an orc warrior standing in for a game hero (played by the player).</summary>
		private string Thinker()
		{
			if (thinker != null)
			{
				return thinker;
			}
			CatalogueUnit unit = content?.Catalogue.Unit(caster);
			bool gameHero = unit != null && unit.hero && unit.mod == null;
			thinker = string.IsNullOrEmpty(caster) || gameHero || content?.Unit(caster) == null ? Orc : caster;
			if (thinker == Orc && caster != Orc)
			{
				standIn = StudioText.Get("ai.watch.stand_in", ("caster", UnitName(caster)));
			}
			return thinker;
		}

		private string OtherHero()
		{
			return content?.Catalogue.Heroes.Where(h => h.mod == null && h.id != Gerald && h.id != Thinker()).Select(h => h.id).FirstOrDefault() ?? Gerald;
		}

		/// <summary>The fight's setup in a line (and who stands in for a hero).</summary>
		private string Setup()
		{
			string thinking = Thinker();
			string line = StudioText.Get("ai.watch.setup", ("thinker", UnitName(thinking)), ("near", UnitName(Gerald)), ("far", UnitName(OtherHero())), ("ally", UnitName(Orc)));
			return standIn == null ? line : standIn + " " + line;
		}

		private string UnitName(string label)
		{
			return AiWords.UnitName(content, label, names);
		}

		private string AbilityName(string id)
		{
			if (id == editor.Draft.Id)
			{
				return Name;
			}
			return WorkbenchAbilities.Name(content, id) ?? id;
		}

		private static bool SamePath(string a, string b)
		{
			try
			{
				return string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.Ordinal);
			}
			catch (Exception)
			{
				return a == b;
			}
		}
	}
}
