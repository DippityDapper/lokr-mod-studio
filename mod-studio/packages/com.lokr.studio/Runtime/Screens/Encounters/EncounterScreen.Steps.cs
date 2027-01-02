using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Lokr.Studio.Encounters;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's How it ends and What happens sections: its rules in words (when the party wins, when it loses; the game's own when it lists none), each changed or taken out, one added of a kind; its events (when the fight starts, a round starts or ends, a unit's turn, a unit dies, joins, drops below a share of its health or reaches a place, the fight is won or lost), its sleeping groups' waking, its cinematics and its setup, each a list of steps in words, steps holding steps shown inside them; a step picked gets a typed field for every argument the game's method takes (EncounterSteps' kinds: a role, a position, a number, a text, yes or no, a choice, steps, a value), what the game finds wrong with it (EncounterSteps.Problem), and Try this step in the game (fightStep, in the running test fight).</summary>
	public sealed partial class EncounterScreen
	{
		/// <summary>How deep steps inside steps are laid out before the rest are only counted.</summary>
		public const int MostDepth = 6;

		/// <summary>How many steps of one list are laid out before the rest are only counted (a long game cinematic).</summary>
		public const int MostShownSteps = 60;

		private readonly Dictionary<string, TextMeshProUGUI> triedLines = new Dictionary<string, TextMeshProUGUI>(StringComparer.Ordinal);

		private readonly List<ThemedButton> tryStepButtons = new List<ThemedButton>();

		/// <summary>The step picked (its path in the file), or null.</summary>
		public StepPath PickedStep { get; private set; }

		/// <summary>What Try this step in the game said last, by the path of the step tried.</summary>
		public Dictionary<string, string> TriedSteps { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		private void EndsSection()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "How it ends");
			UiAnchors.Register("encounter.ends", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.ends.heading"));
			WordsUi.Note(card.transform, StudioText.Get("encounters.ends.note"));
			List<JSONNode> rules = draft.List("rules");
			if (rules.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.ends.games_own")).name = "The game's rule";
			}
			WordsUi.Heading(card.transform, StudioText.Get("encounters.ends.wins"));
			RuleLines(card.transform, rules, true);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.ends.loses"));
			RuleLines(card.transform, rules, false);
			WordsUi.Note(card.transform, StudioText.Get("encounters.ends.add"));
			FlowLayout adds = WordsUi.Chips(card.transform, "Add a rule");
			foreach (string kind in FightWords.RuleKinds)
			{
				string adding = kind;
				ThemedButton add = WorkbenchUi.Small(adds.transform, FightWords.RuleKindName(kind), () => AddRule(adding), ButtonKind.Plain, 200f, 38f);
				add.name = "Add rule " + kind;
				if (kind == "defeat")
				{
					UiAnchors.Register("encounter.add_defeat", add);
				}
			}
			WordsUi.Note(card.transform, StudioText.Get("encounters.ends.steps_note"));
		}

		private void RuleLines(Transform parent, List<JSONNode> rules, bool wins)
		{
			bool any = false;
			for (int i = 0; i < rules.Count; i++)
			{
				string kind = FightWords.RuleKind(rules[i]);
				if (kind != "sideWipedOut" && kind != "hook" && FightWords.Wins(kind) != wins || kind == "hook" && !wins)
				{
					continue;
				}
				any = true;
				RuleCard(parent, i, rules[i], kind, wins);
			}
			if (!any)
			{
				WordsUi.Note(parent, rules.Count > 0 ? StudioText.Get("encounters.ends.none") : wins ? StudioText.Get("encounters.ends.wins_default") : StudioText.Get("encounters.ends.loses_default")).name = wins ? "No win rule" : "No lose rule";
			}
		}

		private void RuleCard(Transform parent, int index, JSONNode rule, string kind, bool wins)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Rule " + index + (wins ? " win" : " lose"));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Rule row");
			row.childAlignment = TextAnchor.MiddleLeft;
			string words = kind == "sideWipedOut" ? (wins ? StudioText.Get("encounters.rule.wiped_win") : StudioText.Get("encounters.rule.wiped_lose")) : FightWords.RuleWords(rule);
			TextMeshProUGUI text = Ui.Text(row.transform, FightWords.RuleSentence(rule, words), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			text.richText = false;
			text.name = "Rule words";
			Ui.Size(text, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetItem("rules", index, null);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out rule " + index;
			if (kind == "sideWipedOut" && !wins)
			{
				return;
			}
			Action<JSONNode> set = changed =>
			{
				draft.SetItem("rules", index, changed);
				FillBody();
			};
			switch (kind)
			{
				case "surviveRounds":
				case "roundLimit":
					NumberRow(box.transform, StudioText.Get("encounters.rule.rounds"), FightWords.Number(rule, kind) ?? 1, 1, v => set(FightWords.With(rule, kind, Math.Max(1, (int)v))), "Rule rounds");
					break;
				case "defeat":
				case "protect":
					RoleField(box.transform, FightWords.Text(rule, kind), role => set(FightWords.With(rule, kind, new JSONString(role))));
					break;
				case "reach":
					JSONNode reach = rule["reach"];
					RoleField(box.transform, FightWords.Text(reach, "role"), role => set(FightWords.With(rule, "reach", FightWords.With(reach, "role", new JSONString(role)))));
					PositionChips(box.transform, FightWords.Text(reach, "position"), position => set(FightWords.With(rule, "reach", FightWords.With(reach, "position", new JSONString(position)))));
					break;
				case "hook":
					TMP_InputField hook = Ui.TextField(box.transform, StudioText.Get("encounters.rule.hook_hint"), FightWords.Text(rule, "hook") ?? "", null);
					hook.name = "Rule hook";
					hook.onEndEdit.AddListener(typed => set(FightWords.With(rule, "hook", new JSONString((typed ?? "").Trim()))));
					WorkbenchUi.Small(Buttons(box.transform, "Rule C#"), StudioText.Get("quest.advanced.csharp"), OpenCSharp, ButtonKind.Plain, 200f, 38f).name = "The mod's C#";
					break;
			}
		}

		/// <summary>Adds a rule of a kind (FightWords.RuleKinds); a fight listing none gets the game's own first, so listing one doesn't take it away; whether it was added.</summary>
		public bool AddRule(string kind)
		{
			JSONNode rule = FightWords.Rule(kind, kind == "defeat" ? FirstRole() : null, kind == "reach" ? Place.Positions.Select(p => p.Key).FirstOrDefault() : null);
			if (rule == null)
			{
				return false;
			}
			List<JSONNode> rules = draft.List("rules");
			if (rules.Count == 0 && kind != "sideWipedOut")
			{
				rules.Add(new JSONString("sideWipedOut"));
			}
			if (kind == "sideWipedOut" && rules.Any(r => FightWords.RuleKind(r) == "sideWipedOut"))
			{
				return false;
			}
			rules.Add(rule);
			bool added = draft.SetList("rules", rules);
			if (added)
			{
				Say(StudioText.Get("encounters.said.rule", ("rule", FightWords.RuleWords(rule))));
				StudioEvents.Raise("encounter.rule_added", ("kind", kind));
				FillBody();
			}
			return added;
		}

		/// <summary>The roles steps and rules can name in this fight: its spawns' names, its place's units' ids, the party's seats, the fight's own names; each once.</summary>
		public List<string> Roles()
		{
			List<string> roles = new List<string>();
			void Add(string role)
			{
				if (!string.IsNullOrEmpty(role) && !roles.Contains(role))
				{
					roles.Add(role);
				}
			}
			foreach (JSONNode spawn in AllSpawns())
			{
				Add(FightWords.Text(spawn, "role"));
			}
			foreach (string id in Place.Roles)
			{
				Add(id);
			}
			foreach (string name in FightWords.FightRoleNames)
			{
				Add(name);
			}
			return roles;
		}

		private IEnumerable<JSONNode> AllSpawns()
		{
			foreach (JSONNode item in draft.List("spawns"))
			{
				if (FightWords.IsGroup(item))
				{
					foreach (JSONNode inner in item["spawns"].Children)
					{
						yield return inner;
					}
				}
				else
				{
					yield return item;
				}
			}
			foreach (JSONNode group in draft.List("enemyGroups"))
			{
				if (group.HasKey("spawns") && group["spawns"].IsArray)
				{
					foreach (JSONNode inner in group["spawns"].Children)
					{
						yield return inner;
					}
				}
			}
		}

		private string FirstRole()
		{
			return AllSpawns().Select(s => FightWords.Text(s, "role")).FirstOrDefault(r => !string.IsNullOrEmpty(r)) ?? "boss";
		}

		private void RoleField(Transform parent, string now, Action<string> set)
		{
			FlowLayout chips = WordsUi.Chips(parent, "Roles");
			foreach (string role in Roles().Take(24))
			{
				string picked = role;
				ThemedButton chip = WordsUi.Choice(chips.transform, role, role == now, () => set(picked));
				chip.name = "Role " + role;
				chip.label.richText = false;
			}
			TMP_InputField field = Ui.TextField(parent, StudioText.Get("encounters.role_hint"), now ?? "", null);
			field.name = "Role";
			field.onEndEdit.AddListener(typed =>
			{
				string trimmed = (typed ?? "").Trim();
				if (trimmed.Length > 0 && trimmed != now)
				{
					set(trimmed);
				}
			});
		}

		private void PositionChips(Transform parent, string now, Action<string> set)
		{
			FlowLayout chips = WordsUi.Chips(parent, "Positions");
			foreach (KeyValuePair<string, Vector2> position in Place.Positions.Take(30))
			{
				string picked = position.Key;
				ThemedButton chip = WordsUi.Choice(chips.transform, picked, picked == now, () => set(picked));
				chip.name = "Position " + picked;
				chip.label.richText = false;
			}
			if (Place.Positions.Count == 0)
			{
				WordsUi.Note(parent, StudioText.Get("encounters.no_positions"));
			}
		}

		private void StepsSection()
		{
			triedLines.Clear();
			tryStepButtons.Clear();
			VerticalLayoutGroup head = WordsUi.Card(body, "What happens");
			UiAnchors.Register("encounter.steps", head);
			WordsUi.Heading(head.transform, StudioText.Get("encounters.steps.heading"));
			WordsUi.Note(head.transform, StudioText.Get("encounters.steps.note"));
			FlowLayout adds = WordsUi.Chips(head.transform, "Add an event");
			foreach (string on in FightWords.Events)
			{
				string adding = on;
				ThemedButton add = WorkbenchUi.Small(adds.transform, FightWords.EventAddName(on), () => AddEvent(adding), ButtonKind.Plain, 200f, 38f);
				add.name = "Add event " + on;
				if (on == EncounterEventHandler.RoundStart)
				{
					UiAnchors.Register("encounter.add_round_start", add);
				}
				if (on == EncounterEventHandler.HealthBelow)
				{
					UiAnchors.Register("encounter.add_health_below", add);
				}
			}
			WordsUi.Note(head.transform, StudioText.Get("encounters.steps.opening_note"));
			List<JSONNode> events = draft.List("events");
			for (int i = 0; i < events.Count; i++)
			{
				EventCard(i, events[i]);
			}
			List<JSONNode> camps = draft.List("enemyGroups");
			for (int i = 0; i < camps.Count; i++)
			{
				VerticalLayoutGroup card = WordsUi.Card(body, "Woke " + i);
				string name = FightWords.Text(camps[i], "group") ?? StudioText.Get("encounters.group.unnamed", ("n", i + 1));
				WordsUi.Heading(card.transform, StudioText.Get("encounters.event.woke", ("group", name)));
				StepList(card.transform, new StepPath("enemyGroups", i, "woke"), 0);
			}
			foreach (string name in draft.CinematicNames)
			{
				VerticalLayoutGroup card = WordsUi.Card(body, "Cinematic " + name);
				if (name == "OnStart")
				{
					UiAnchors.Register("encounter.cinematic.start", card);
				}
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Cinematic row");
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI heading = WordsUi.Heading(row.transform, FightWords.CinematicWords(name));
				Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
				string gone = name;
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
				{
					draft.SetAt(new StepPath("cinematics", gone), null);
					FillBody();
				}, ButtonKind.Plain, 120f, 38f).name = "Take out cinematic " + name;
				StepList(card.transform, new StepPath("cinematics", name), 0);
			}
			FlowLayout moments = WordsUi.Chips(body, "Add a cinematic");
			foreach (string name in new[] { "OnStart", "OnEnd", "OnLose" }.Where(n => !draft.CinematicNames.Contains(n)))
			{
				string adding = name;
				WorkbenchUi.Small(moments.transform, StudioText.Get("encounters.cinematic.add", ("when", FightWords.CinematicWords(name))), () =>
				{
					draft.SetAt(new StepPath("cinematics", adding), new JSONArray());
					FillBody();
				}, ButtonKind.Plain, 260f, 38f).name = "Add cinematic " + name;
			}
			JSONNode init = draft.Field("init");
			if (init != null)
			{
				VerticalLayoutGroup card = WordsUi.Card(body, "Setup");
				WordsUi.Heading(card.transform, StudioText.Get("encounters.steps.init"));
				foreach (JSONNode call in CinematicJson.Calls(init))
				{
					TextMeshProUGUI line = Ui.Text(card.transform, StudioText.Sentence(FightSteps.Words(call, draft)), WordsUi.NoteSize, false, "text");
					line.richText = false;
				}
				WordsUi.Note(card.transform, StudioText.Get("encounters.steps.init_note"));
			}
		}

		/// <summary>Adds an event handler (once, no steps yet; a unit's the fight's first named role) and picks it; whether it was added.</summary>
		public bool AddEvent(string on)
		{
			JSONObject handler = FightWords.Handler(on, on == EncounterEventHandler.HealthBelow || on == EncounterEventHandler.UnitDied ? FirstRole() : null);
			if (on == EncounterEventHandler.Reached)
			{
				handler["position"] = Place.Positions.Select(p => p.Key).FirstOrDefault() ?? "";
			}
			List<JSONNode> events = draft.List("events");
			events.Add(handler);
			bool added = draft.SetList("events", events);
			if (added)
			{
				PickedStep = null;
				Say(StudioText.Get("encounters.said.event", ("when", FightWords.HandlerWords(handler))));
				StudioEvents.Raise("encounter.event_added", ("on", on));
				FillBody();
			}
			return added;
		}

		private void EventCard(int index, JSONNode handler)
		{
			StepPath path = new StepPath("events", index);
			VerticalLayoutGroup card = WordsUi.Card(body, "Event " + index);
			if (index == 0)
			{
				UiAnchors.Register("encounter.event", card);
			}
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Event row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(row.transform, StudioText.Sentence(FightWords.HandlerWords(handler)));
			heading.richText = false;
			heading.name = "Event words";
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetItem("events", index, null);
				PickedStep = null;
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out event " + index;
			string on = FightWords.Text(handler, "on");
			Action<string, JSONNode> set = (key, value) =>
			{
				draft.SetAt(path.Child(key), value);
				FillBody();
			};
			if (on == EncounterEventHandler.RoundStart || on == EncounterEventHandler.RoundEnd)
			{
				double? round = FightWords.Number(handler, "round");
				FlowLayout every = WordsUi.Chips(card.transform, "Event rounds");
				WordsUi.Choice(every.transform, StudioText.Get("encounters.event.every_round"), !round.HasValue, () => set("round", null)).name = "Every round";
				WordsUi.Choice(every.transform, StudioText.Get("encounters.event.one_round"), round.HasValue, () => set("round", new JSONNumber(1))).name = "One round";
				if (round.HasValue)
				{
					NumberRow(card.transform, StudioText.Get("encounters.event.round"), round.Value, 1, v => set("round", new JSONNumber(Math.Max(1, (int)v))), "Event round");
				}
			}
			if (on == EncounterEventHandler.TurnStart || on == EncounterEventHandler.TurnEnd || on == EncounterEventHandler.UnitDied || on == EncounterEventHandler.UnitSpawned || on == EncounterEventHandler.HealthBelow || on == EncounterEventHandler.Reached)
			{
				RoleField(card.transform, FightWords.Text(handler, "role"), role => set("role", new JSONString(role)));
			}
			if (on == EncounterEventHandler.HealthBelow)
			{
				NumberRow(card.transform, StudioText.Get("encounters.event.fraction"), FightWords.Number(handler, "fraction") ?? 0.5, 0.05, v => set("fraction", FightSteps.NumberNode(Math.Max(0.05, Math.Min(0.95, v)))), "Event fraction");
			}
			if (on == EncounterEventHandler.Reached)
			{
				PositionChips(card.transform, FightWords.Text(handler, "position"), position => set("position", new JSONString(position)));
			}
			if (on == EncounterEventHandler.FightStart)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.event.fight_start_note")).name = "Opening note";
			}
			bool once = FightWords.Flag(handler, "once");
			FlowLayout times = WordsUi.Chips(card.transform, "Event once");
			WordsUi.Choice(times.transform, StudioText.Get("encounters.event.once_only"), once, () => set("once", new JSONBool(true))).name = "Once";
			WordsUi.Choice(times.transform, StudioText.Get("encounters.event.each_time"), !once, () => set("once", null)).name = "Each time";
			StepList(card.transform, path.Child("steps"), 0);
		}

		private void StepList(Transform parent, StepPath list, int depth)
		{
			JSONNode steps = draft.At(list);
			if (steps != null && !steps.IsArray)
			{
				StepRow(parent, list, steps, 0, depth, true);
				return;
			}
			int count = steps == null ? 0 : steps.Count;
			if (count == 0)
			{
				WordsUi.Note(parent, StudioText.Get("encounters.steps.none")).name = "No steps";
			}
			for (int i = 0; i < count && i < MostShownSteps; i++)
			{
				StepRow(parent, list.Child(i), steps[i], i, depth, false);
			}
			if (count > MostShownSteps)
			{
				WordsUi.Note(parent, StudioText.Plural("encounters.steps.more", count - MostShownSteps));
			}
			AddStepChips(parent, list, depth);
		}

		private void StepRow(Transform parent, StepPath path, JSONNode step, int index, int depth, bool single)
		{
			bool picked = PickedStep != null && PickedStep.Same(path);
			VerticalLayoutGroup box = WordsUi.Card(parent, "Step " + path);
			box.padding = Ui.Pad(12 + depth * 22, 10, 6, 6);
			Ui.Picked(box.GetComponent<Image>(), picked);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Step row");
			row.childAlignment = TextAnchor.MiddleLeft;
			string words = StudioText.Sentence(FightSteps.Words(step, draft, WritingLanguage.Current));
			TextMeshProUGUI text = Ui.Text(row.transform, single ? words : StudioText.Get("encounters.steps.numbered", ("number", index + 1), ("step", words)), WordsUi.TextSize, picked, FightSteps.Problem(step) == null ? "text" : "error", TextAlignmentOptions.MidlineLeft);
			text.richText = false;
			text.name = "Step words";
			Ui.Size(text, flexibleWidth: 1f).minWidth = 0f;
			text.raycastTarget = true;
			text.gameObject.AddComponent<Button>().onClick.AddListener(() => PickStep(picked ? null : path));
			if (picked && !single)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.up"), () => PickStep(draft.MoveAt(path, -1)), ButtonKind.Plain, 90f, 38f).name = "Step up";
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.down"), () => PickStep(draft.MoveAt(path, 1)), ButtonKind.Plain, 90f, 38f).name = "Step down";
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
				{
					draft.SetAt(path, null);
					PickStep(null);
				}, ButtonKind.Plain, 120f, 38f).name = "Take out step";
			}
			if (picked)
			{
				StepEditor(box.transform, path, step);
			}
			if (depth >= MostDepth)
			{
				return;
			}
			foreach ((List<object> parts, JSONNode node) in FightSteps.Holds(step))
			{
				StepPath inner = path;
				foreach (object part in parts)
				{
					inner = inner.Child(part);
				}
				StepList(box.transform, inner, depth + 1);
			}
		}

		/// <summary>Picks a step (null: none), laying the section out again with its editor.</summary>
		public void PickStep(StepPath path)
		{
			PickedStep = path;
			FillBody();
			if (path != null)
			{
				StudioEvents.Raise("encounter.step_picked", ("kind", FightSteps.Method(draft.At(path)) ?? ""));
			}
		}

		private void AddStepChips(Transform parent, StepPath list, int depth)
		{
			FlowLayout adds = WordsUi.Chips(parent, "Add a step");
			foreach (FightStepKind kind in FightSteps.Kinds)
			{
				FightStepKind adding = kind;
				ThemedButton add = WorkbenchUi.Small(adds.transform, kind.Name(), () => AddStep(list, adding.Id), ButtonKind.Plain, 120f, 36f);
				add.name = "Add step " + kind.Id;
				if (kind.Id == "say" && list.Parts.Count > 0 && Equals(list.Parts[0], "events"))
				{
					UiAnchors.Register("encounter.add_say", add);
				}
			}
			WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.step.any"), () => PickAnyStep(list), ButtonKind.Plain, 220f, 36f).name = "Any of the game's steps";
		}

		/// <summary>Adds a step of a kind (FightSteps.Kinds' id) at the end of a list of steps and picks it; whether it was added.</summary>
		public bool AddStep(StepPath list, string kind)
		{
			FightStepKind found = FightSteps.Kind(kind);
			if (found == null)
			{
				return false;
			}
			JSONNode step = found.Make(new FightStepMaking
			{
				Draft = draft,
				Role = kind == "bring" ? AllSpawns().Where(s => FightWords.Flag(s, "held")).Select(s => FightWords.Text(s, "role")).FirstOrDefault() : Ironhide.Legends.Model.Game.Fight.FightRoles.PartyLegend,
				Position = Place.Positions.Select(p => p.Key).FirstOrDefault(),
				Dialog = draft.DialogNames.FirstOrDefault(),
				Group = draft.List("enemyGroups").Select(g => FightWords.Text(g, "group")).FirstOrDefault(g => g != null),
				Piece = Place.Pieces.FirstOrDefault(),
				Spawnable = Maps.PieceFiles.Of(draft.ModRoot).Select(p => p.Id).FirstOrDefault()
			});
			return AddStepNode(list, step, kind);
		}

		private bool AddStepNode(StepPath list, JSONNode step, string kind)
		{
			JSONNode steps = draft.At(list);
			int at = steps != null && steps.IsArray ? steps.Count : 0;
			bool added = steps != null && !steps.IsArray ? false : draft.SetAt(list.Child(at), step);
			if (!added && steps == null)
			{
				JSONArray made = new JSONArray();
				made.Add(step);
				added = draft.SetAt(list, made);
				at = 0;
			}
			if (!added)
			{
				return false;
			}
			PickedStep = list.Child(at);
			Say(StudioText.Get("encounters.said.step", ("step", FightSteps.Words(step, draft))));
			StudioEvents.Raise("encounter.step_added", ("kind", kind));
			FillBody();
			return true;
		}

		/// <summary>Opens every step the game can play (EncounterSteps.All) to add one to a list, its arguments empty.</summary>
		public void PickAnyStep(StepPath list)
		{
			List<PickerItem> items = FightSteps.All.Select(call => new PickerItem
			{
				Id = call.name + "/" + call.parameters.Count,
				Name = EncounterWords.Spaced(call.name.StartsWith(CinematicJson.AbilitiesPrefix, StringComparison.Ordinal) ? call.name.Substring(CinematicJson.AbilitiesPrefix.Length) : call.name),
				Detail = call.parameters.Count == 0 ? StudioText.Get("encounters.step.takes_nothing") : StudioText.Get("encounters.step.takes", ("args", StudioText.List(call.parameters.Select(p => FightWords.ArgKindName(p.kind, EncounterWords.Spaced(p.name)))))),
				Also = call.name
			}).ToList();
			app?.ShowDialog(new CataloguePicker(StudioText.Get("encounters.step.any_title"), StudioText.Get("encounters.step.any_text"), items, item =>
			{
				EncounterSteps.Call call = FightSteps.All.FirstOrDefault(c => c.name + "/" + c.parameters.Count == item.Id);
				if (call != null)
				{
					AddStepNode(list, FightSteps.Blank(call), "any");
				}
			}));
		}

		private void StepEditor(Transform card, StepPath path, JSONNode step)
		{
			UiAnchors.Register("encounter.step_editor", card);
			string problem = FightSteps.Problem(step);
			if (problem != null)
			{
				Line(card, true, StudioText.Get("encounters.step.problem", ("problem", problem))).name = "Step problem";
			}
			Action<JSONNode> set = changed =>
			{
				draft.SetAt(path, changed);
				FillBody();
			};
			string method = FightSteps.Method(step);
			if (method == "hook")
			{
				TMP_InputField hook = Ui.TextField(card, StudioText.Get("encounters.step.hook_hint"), step["hook"].Value, null);
				hook.name = "C# step";
				hook.onEndEdit.AddListener(typed => set(FightSteps.One("hook", (typed ?? "").Trim())));
				WorkbenchUi.Small(Buttons(card, "C# buttons"), StudioText.Get("quest.advanced.csharp"), OpenCSharp, ButtonKind.Plain, 200f, 38f).name = "The mod's C#";
			}
			(EncounterSteps.Call call, List<JSONNode> args)? bound = FightSteps.Bound(step);
			if (bound != null)
			{
				for (int i = 0; i < bound.Value.call.parameters.Count; i++)
				{
					ArgField(card, step, method, bound.Value.call.parameters[i], i, i < bound.Value.args.Count ? bound.Value.args[i] : null, set);
				}
			}
			else if (method != "hook")
			{
				WordsUi.Note(card, StudioText.Get("encounters.step.raw_note"));
				TMP_InputField raw = WordsUi.TextBox(card, StudioText.Get("encounters.step.raw_hint"), step.ToString(), null);
				raw.name = "Step JSON";
				raw.onEndEdit.AddListener(typed => SetRaw(path, typed));
			}
			TryStepRow(card, path, step);
		}

		private void SetRaw(StepPath path, string typed)
		{
			JSONNode read = Characters.CharacterJson.Read(typed);
			if (Characters.CharacterJson.Missing(read))
			{
				Say(StudioText.Get("encounters.said.not_json"), true);
				return;
			}
			draft.SetAt(path, read);
			FillBody();
		}

		private void ArgField(Transform card, JSONNode step, string method, EncounterSteps.Parameter parameter, int index, JSONNode value, Action<JSONNode> set)
		{
			string label = FightWords.ArgKindName(parameter.kind, EncounterWords.Spaced(parameter.name));
			WordsUi.Note(card, StudioText.Get("encounters.arg.label", ("n", index + 1), ("what", label))).name = "Argument " + index;
			Action<JSONNode> setArg = changed => set(FightSteps.WithArg(step, index, changed));
			switch (parameter.kind)
			{
				case EncounterSteps.Role:
					if (parameter.list)
					{
						TextArg(card, parameter, value, setArg);
						break;
					}
					RoleField(card, FightSteps.NameIn(value), role => setArg(FightSteps.RoleFor(parameter, role)));
					break;
				case EncounterSteps.Position:
					PositionArg(card, parameter, value, setArg);
					break;
				case EncounterSteps.Number:
					double number = FightSteps.NumberOf(value) ?? 0;
					double by = number % 1 != 0 || parameter.type.Contains("Single") || parameter.type.Contains("Double") ? 0.1 : 1;
					NumberRow(card, StudioText.Get("encounters.arg.number"), number, by, v => setArg(FightSteps.NumberNode(v)), "Number " + index);
					break;
				case EncounterSteps.Flag:
					bool on = value != null && value.IsBoolean && value.AsBool;
					FlowLayout flags = WordsUi.Chips(card, "Flag " + index);
					WordsUi.Choice(flags.transform, StudioText.Get("encounters.value.yes"), on, () => setArg(new JSONBool(true))).name = "Yes";
					WordsUi.Choice(flags.transform, StudioText.Get("encounters.value.no"), !on, () => setArg(new JSONBool(false))).name = "No";
					break;
				case EncounterSteps.Choice:
					Chips(card, "Choice " + index, parameter.choices, value?.Value, c => c, c => setArg(new JSONString(c)));
					break;
				case EncounterSteps.Steps:
					WordsUi.Note(card, StudioText.Plural("encounters.arg.steps", value != null && value.IsArray ? value.Count : 1));
					break;
				case EncounterSteps.Text:
					TextArgByName(card, step, method, parameter, index, value, setArg);
					break;
				default:
					JsonArg(card, value, setArg, index);
					break;
			}
		}

		private void TextArgByName(Transform card, JSONNode step, string method, EncounterSteps.Parameter parameter, int index, JSONNode value, Action<JSONNode> setArg)
		{
			string name = parameter.name.ToLowerInvariant();
			if (method == "Scenery" && name == "action")
			{
				Chips(card, "Scenery action", EncounterScenery.Actions, value?.Value, FightWords.SceneryActionName, a => setArg(new JSONString(a)));
				return;
			}
			if (method == "Scenery" && name == "id" || method == "SpawnPiece" && name == "id")
			{
				PieceChips(card, value?.Value, setArg);
			}
			if (method == "SpawnPiece" && name == "name")
			{
				Chips(card, "Spawnable pieces", Maps.PieceFiles.Of(draft.ModRoot).Select(p => p.Id), value?.Value, p => p, p => setArg(new JSONString(p)));
			}
			if (method == "ShowDialog")
			{
				Chips(card, "Dialogs", draft.DialogNames, value?.Value, d => d, d => setArg(new JSONString(d)));
			}
			if (method == "WakeGroup")
			{
				Chips(card, "Camps", draft.List("enemyGroups").Select(g => FightWords.Text(g, "group")).Where(g => g != null), value?.Value, g => g, g => setArg(new JSONString(g)));
			}
			if (method == "PlayMusic")
			{
				WorkbenchUi.Small(Buttons(card, "Music buttons"), StudioText.Get("encounters.music.pick"), () => app?.ShowDialog(new FightMusicDialog(draft.ModRoot, value?.Value, picked => setArg(new JSONString(picked ?? "")))), ButtonKind.Plain, 200f, 38f).name = "Pick the music";
			}
			TextArg(card, parameter, value, setArg);
		}

		private void PieceChips(Transform card, string now, Action<JSONNode> setArg)
		{
			List<string> pieces = Place.Pieces.Concat(SpawnedPieceIds()).Distinct(StringComparer.Ordinal).ToList();
			if (pieces.Count == 0)
			{
				WordsUi.Note(card, StudioText.Get("encounters.no_pieces"));
				return;
			}
			Chips(card, "Pieces", pieces, now, p => p, p => setArg(new JSONString(p)));
		}

		private IEnumerable<string> SpawnedPieceIds()
		{
			foreach (JSONNode spawn in FightSteps.Calling(draft.Json, "SpawnPiece"))
			{
				JSONNode args = spawn["SpawnPiece"];
				if (args.IsArray && args.Count > 2 && args[2].IsString && args[2].Value.Length > 0)
				{
					yield return args[2].Value;
				}
				else if (args.IsArray && args.Count > 0 && args[0].IsString && args[0].Value.Length > 0)
				{
					yield return args[0].Value;
				}
			}
		}

		private void TextArg(Transform card, EncounterSteps.Parameter parameter, JSONNode value, Action<JSONNode> setArg)
		{
			bool line = value != null && value.IsObject && value.HasKey("loc");
			string shown = line ? draft.Line(value, WritingLanguage.Current) ?? "" : value == null || value.IsNull ? "" : value.IsString ? value.Value : value.ToString();
			TMP_InputField field = Ui.TextField(card, StudioText.Get("encounters.arg.text_hint"), shown, null);
			field.name = "Text " + parameter.name;
			field.onEndEdit.AddListener(typed =>
			{
				string text = typed ?? "";
				if (text == shown)
				{
					return;
				}
				if (line)
				{
					if (WritingLanguage.Current == TextLanguages.English)
					{
						JSONObject copy = (JSONObject)value.Clone();
						copy["en"] = text;
						setArg(copy);
					}
					else if (value.HasKey("id") && value["id"].IsNumber)
					{
						draft.SetText(draft.LineKey(value["id"].AsInt), WritingLanguage.Current, text);
						FillBody();
					}
					return;
				}
				bool said = parameter.name.ToLowerInvariant().Contains("comment") || parameter.name.ToLowerInvariant().Contains("text");
				setArg(said && text.Length > 0 ? (JSONNode)draft.NewLine("C", text) : new JSONString(text));
			});
		}

		private void PositionArg(Transform card, EncounterSteps.Parameter parameter, JSONNode value, Action<JSONNode> setArg)
		{
			string now = FightSteps.NameIn(value);
			PositionChips(card, now, position => setArg(FightSteps.PositionFor(parameter, position)));
			JSONNode point = value != null && value.IsArray && value.Count == 2 ? value : value != null && FightSteps.Method(value) == "RoomPosition" ? value["RoomPosition"] : null;
			FlowLayout other = WordsUi.Chips(card, "Point");
			WordsUi.Choice(other.transform, StudioText.Get("encounters.spawn.a_point"), point != null, () =>
			{
				Vector2 from = now != null && Place.PositionOf(now).HasValue ? Place.PositionOf(now).Value : Vector2.zero;
				setArg(FightSteps.PositionFor(parameter, null, FightWords.Point(from.x, from.y)));
			}).name = "A point";
			if (point != null && point.IsArray && point.Count == 2)
			{
				double x = point[0].AsDouble;
				double y = point[1].AsDouble;
				NumberRow(card, StudioText.Get("encounters.spawn.x"), x, 0.55, v => setArg(FightSteps.PositionFor(parameter, null, FightWords.Point((float)v, (float)y))), "Step point x");
				NumberRow(card, StudioText.Get("encounters.spawn.y"), y, 0.5, v => setArg(FightSteps.PositionFor(parameter, null, FightWords.Point((float)x, (float)v))), "Step point y");
			}
			if (parameter.name.ToLowerInvariant().Contains("where"))
			{
				RoleField(card, null, role => setArg(new JSONString(role)));
			}
		}

		private void JsonArg(Transform card, JSONNode value, Action<JSONNode> setArg, int index)
		{
			TMP_InputField field = Ui.TextField(card, StudioText.Get("encounters.arg.json_hint"), value == null || value.IsNull ? "" : value.ToString(), null);
			field.name = "Value " + index;
			field.onEndEdit.AddListener(typed =>
			{
				string text = (typed ?? "").Trim();
				if (text.Length == 0)
				{
					setArg(JSONNull.CreateOrGet());
					return;
				}
				JSONNode read = Characters.CharacterJson.Read(text);
				setArg(Characters.CharacterJson.Missing(read) ? new JSONString(text) : read);
			});
		}

		private void TryStepRow(Transform card, StepPath path, JSONNode step)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Try step row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			ThemedButton go = UiAnchors.Register("encounter.try_step", WorkbenchUi.Small(row.transform, StudioText.Get("encounters.try_step.button"), () => TryStep(path), ButtonKind.Go, 240f, 40f));
			go.name = "Try this step in the game";
			go.interactable = TryStepWhyNot(step) == null;
			Ui.WhyDisabled(go, () => StudioText.Sentence(TryStepWhyNot(draft.At(path)) ?? ""));
			tryStepButtons.Add(go);
			TextMeshProUGUI tried = Ui.Text(card, TriedSteps.TryGetValue(path.ToString(), out string was) ? was : StudioText.Get("encounters.try_step.note"), WordsUi.NoteSize, false, "muted");
			tried.name = "Tried step";
			tried.richText = false;
			triedLines[path.ToString()] = tried;
		}

		/// <summary>Why Try this step in the game can't run for a step, in words, or null: no game linked, a game older than protocol 7, or a step the game's binding can't read.</summary>
		public string TryStepWhyNot(JSONNode step)
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return StudioText.Get("atlas.try.no_game");
			}
			if (!link.KnowsFightSteps)
			{
				return GameLink.OldGameWhy;
			}
			return step == null || FightSteps.Problem(step) != null ? StudioText.Get("encounters.try_step.why.problem") : null;
		}

		/// <summary>Plays the step at a path in the game's running test fight (fightStep: a test fight of this or any fight, on the player's turn), saying what the game answered and when it has played; whether it was asked.</summary>
		public bool TryStep(StepPath path)
		{
			JSONNode step = draft.At(path);
			string why = TryStepWhyNot(step);
			if (why != null)
			{
				TriedStep(path, why, true);
				return false;
			}
			string key = path.ToString();
			app.Link.FightStep(step, answer =>
			{
				TriedStep(path, answer.Ok ? StudioText.Get("encounters.try_step.playing", ("number", answer.Playing), ("kind", answer.Kind ?? "")) : StudioText.Get("encounters.try_step.refused", ("why", answer.Why ?? "")), !answer.Ok);
			}, done =>
			{
				TriedStep(path, StudioText.Get("encounters.try_step.played", ("number", done.Playing), ("kind", done.Kind ?? "")), false);
			});
			StudioEvents.Raise("encounter.step_tried", ("kind", FightSteps.Method(step) ?? ""));
			return true;
		}

		private void TriedStep(StepPath path, string text, bool problem)
		{
			string key = path.ToString();
			TriedSteps[key] = text;
			if (triedLines.TryGetValue(key, out TextMeshProUGUI line) && line != null)
			{
				line.text = text;
				line.color = StudioTheme.Current.ColorOf(problem ? "error" : "text");
			}
		}

		private void RefreshTryStep()
		{
			foreach (ThemedButton button in tryStepButtons.Where(b => b != null))
			{
				button.interactable = PickedStep != null && TryStepWhyNot(draft.At(PickedStep)) == null;
			}
		}
	}
}
