using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Effects;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quest screen's map steps (K7): the editors of the camera, scenery, a piece put on the map, an effect, a sound, a shake, a wait, a comic, a store, an achievement and the marker's state, each naming what the adventure's map (picked beside, under Play it headless) and the mod offer through pickers (the map's nodes and scenery pieces with their looks, the mod's pieces and pictures, effects, sounds, and K6's comics, stores, achievements and markers); a step picked showing on a small still of the map what it acts on (QuestStepPreview); Try this step in the game (mapStep, protocol 6: the game's answer and its mapStepDone said) and a scenery piece's look shown in the game (show scenery).</summary>
	public sealed partial class QuestScreen
	{
		/// <summary>The most names a step's chips offer before only its picker does.</summary>
		public const int MostChips = 8;

		/// <summary>How far one click of an offset's or a view height's stepper moves it, in map units.</summary>
		public const double UnitStep = 0.25;

		private QuestStepNames stepNames;

		private string pickedMoment;

		private int pickedIndex = -1;

		private string triedMoment;

		private int triedIndex = -1;

		private readonly Dictionary<string, TextMeshProUGUI> triedLines = new Dictionary<string, TextMeshProUGUI>(StringComparer.Ordinal);

		private readonly List<(ThemedButton button, string moment, int index, bool show)> tryButtons = new List<(ThemedButton, string, int, bool)>();

		private bool linked;

		/// <summary>What the quest's map steps can name now: the map of the adventure picked beside (read once a session), the quest's spawn steps and the mod's pieces and pictures (read again at each layout).</summary>
		public QuestStepNames StepNames => stepNames != null && stepNames.Adventure == Adventure ? stepNames : (stepNames = QuestStepNames.For(draft, Adventure));

		/// <summary>The step picked (its moment and place), or null.</summary>
		public (string moment, int index)? PickedStep => pickedIndex < 0 || pickedMoment == null ? ((string, int)?)null : (pickedMoment, pickedIndex);

		/// <summary>What Try this step in the game (or Show it in the game) said last, or null.</summary>
		public string StepTried { get; private set; }

		/// <summary>The step of a moment at a place, or null.</summary>
		public JSONNode StepAt(string moment, int index)
		{
			JSONArray steps = draft.Steps(moment);
			return index >= 0 && index < steps.Count ? steps[index] : null;
		}

		/// <summary>Picks a step (its editor framed; a map step's place shown on the map's still) and lays the section out again.</summary>
		public void PickStep(string moment, int index)
		{
			JSONNode step = StepAt(moment, index);
			if (step == null)
			{
				return;
			}
			pickedMoment = moment;
			pickedIndex = index;
			StudioEvents.Raise("quest.step_picked", ("kind", QuestSteps.KindOf(step).Id));
			FillBody();
		}

		/// <summary>Gives a camera, spawn or effect step a node of the map (null: none: the camera stays where it is, a piece or effect goes on the quest's own node); whether it changed.</summary>
		public bool SetStepNode(string moment, int index, string node)
		{
			JSONNode step = StepAt(moment, index);
			JSONNode changed = null;
			switch (QuestMapSteps.GameKind(step))
			{
				case "camera":
					JSONNode zoom = QuestMapSteps.ZoomOf(step);
					changed = QuestMapSteps.Camera(node, string.IsNullOrEmpty(node) && zoom == null ? new JSONString("in") : zoom, QuestMapSteps.TimeOf(step));
					break;
				case "spawn":
					changed = QuestMapSteps.Spawn(QuestMapSteps.Text(step, "spawn"), node, QuestMapSteps.OffsetOf(step), QuestMapSteps.Text(step, "id"));
					break;
				case "effect":
					changed = QuestMapSteps.Effect(QuestMapSteps.Text(step, "effect"), node, QuestMapSteps.OffsetOf(step));
					break;
			}
			return Change(moment, index, changed, "node");
		}

		/// <summary>Gives a step the thing it names: a scenery step's piece, a spawn's piece or picture, an effect, a sound, a comic, a store's loot table or an achievement (the old helper forms written in the new ones); whether it changed.</summary>
		public bool SetStepName(string moment, int index, string name)
		{
			JSONNode step = StepAt(moment, index);
			if (step == null || name == null)
			{
				return false;
			}
			JSONNode changed = null;
			string kind = QuestSteps.KindOf(step).Id;
			switch (kind)
			{
				case "scenery":
					string action = QuestMapSteps.Text(step, "do");
					string state = QuestMapSteps.Text(step, "state");
					changed = QuestMapSteps.Scenery(name, action, action == "state" && StepNames.StatesOf(name).Contains(state) ? state : "default");
					break;
				case "spawn":
					string id = QuestMapSteps.Text(step, "id");
					changed = QuestMapSteps.Spawn(name, QuestMapSteps.NodeOf(step), QuestMapSteps.OffsetOf(step), id == name ? null : id);
					break;
				case "effect":
					changed = QuestMapSteps.Effect(name, QuestMapSteps.NodeOf(step), QuestMapSteps.OffsetOf(step));
					break;
				case "sound":
				case "comic":
					changed = QuestMapSteps.Named(kind, name);
					break;
				case "store":
					JSONNode price = QuestSteps.Arg(step, 1);
					changed = QuestSteps.Helper("ShowStoreOfTable", name, price != null && price.IsNumber ? price.AsInt : -1);
					break;
				case "achievement":
					JSONNode amount = QuestSteps.Arg(step, 1);
					changed = QuestMapSteps.Achievement(name, amount != null && amount.IsNumber ? amount.AsInt : 1);
					break;
			}
			return Change(moment, index, changed, "name");
		}

		/// <summary>Opens the map's nodes to pick where a camera, spawn or effect step goes (a node's id can be typed too; the step's own chips leave it at the camera's place or the quest's node).</summary>
		public void PickStepNode(string moment, int index)
		{
			JSONNode step = StepAt(moment, index);
			QuestStepNames names = StepNames;
			List<PickerItem> items = names.Nodes.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new PickerItem { Id = n, Name = n, Detail = StudioText.Get("quest.step.node_detail", ("map", names.Map ?? "")) }).ToList();
			CataloguePicker picker = new CataloguePicker(StudioText.Get("quest.step.node_title"), StudioText.Get("quest.step.node_text", ("map", names.Map ?? ""), ("adventure", Adventure ?? "")), items, picked => SetStepNode(moment, index, picked.Id))
				.OwnTyped(typed => new PickerItem { Id = typed, Name = typed, Detail = StudioText.Get("quest.step.typed") });
			app?.ShowDialog(picker);
		}

		/// <summary>Opens the picker of what a step names: the scenery's pieces (the map's and the quest's spawned; an id can be typed), the mod's pieces and pictures for a spawn, the effects (the mod's, then the game's), the sounds, K6's comics, stores and achievements.</summary>
		public void PickStepName(string moment, int index)
		{
			JSONNode step = StepAt(moment, index);
			if (step == null)
			{
				return;
			}
			string kind = QuestSteps.KindOf(step).Id;
			Action<string> use = name =>
			{
				if (name != null)
				{
					SetStepName(moment, index, name);
				}
			};
			switch (kind)
			{
				case "scenery":
				{
					QuestStepNames names = StepNames;
					List<PickerItem> items = names.Pieces.Select(p => new PickerItem { Id = p, Name = p, Detail = StudioText.Get("quest.step.piece_of_map", ("map", names.Map ?? "")) }).Concat(names.Spawned.Where(s => !names.Pieces.Contains(s.Key)).Select(s => new PickerItem { Id = s.Key, Name = s.Key, Detail = StudioText.Get("quest.step.piece_spawned") })).ToList();
					Typed(StudioText.Get("quest.step.scenery_title"), StudioText.Get("quest.step.scenery_text"), items, use);
					break;
				}
				case "spawn":
				{
					QuestStepNames names = StepNames;
					List<PickerItem> items = names.SpawnablePieces.Select(p => new PickerItem { Id = p, Name = p, Detail = StudioText.Get("quest.step.own_piece") }).Concat(names.Pictures.Where(p => !names.SpawnablePieces.Contains(p)).Select(p => new PickerItem { Id = p, Name = p, Detail = StudioText.Get("quest.step.own_picture") })).ToList();
					Typed(StudioText.Get("quest.step.spawn_title"), StudioText.Get("quest.step.spawn_text"), items, use);
					break;
				}
				case "effect":
					Typed(StudioText.Get("quest.step.effect_title"), StudioText.Get("quest.step.effect_text"), LookPicker.Items(Content, LookKind.Effect, false).Where(LookPicker.Pickable).ToList(), use);
					break;
				case "sound":
					app?.ShowDialog(new SoundPickerDialog(draft.ModRoot, StudioText.Get("quest.step.sound_what"), QuestMapSteps.NameOf(step, "sound"), use));
					break;
				case "comic":
					ContentPickers.Comic(app, draft.ModRoot, use);
					break;
				case "store":
					ContentPickers.Store(app, draft.ModRoot, use);
					break;
				case "achievement":
					ContentPickers.Achievement(app, draft.ModRoot, use);
					break;
			}
		}

		/// <summary>Why Try this step in the game can't play a step now, in words, or null: no game linked, a step that plays only in its quest, or one the game can't read (its own words). An older game is told by the link itself (GameLink.Needs).</summary>
		public string TryStepWhyNot(JSONNode step)
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return StudioText.Get("atlas.try.no_game");
			}
			if (!QuestMapSteps.PlaysAlone(step))
			{
				return StudioText.Get("quest.try_step.why.in_quest");
			}
			string problem = QuestMapSteps.Problem(step);
			return problem == null ? null : StudioText.Get("quest.try_step.why.problem", ("problem", problem));
		}

		/// <summary>Plays one step on the running game's map (mapStep, the game's own parser), saying the game's answer and then that it has played; whether it was asked.</summary>
		public bool TryStep(string moment, int index)
		{
			JSONNode step = StepAt(moment, index);
			if (step == null || TryStepWhyNot(step) != null)
			{
				return false;
			}
			string words = StudioText.Sentence(QuestSteps.Words(draft, step));
			StepSaid(moment, index, StudioText.Get("quest.try_step.asked", ("step", words)), false);
			app.Link.MapStep(step, answer => StepSaid(moment, index, answer.Ok ? StudioText.Get("quest.try_step.playing", ("step", words), ("number", answer.Playing)) : StudioText.Get("quest.try_step.refused", ("why", StudioText.Sentence(answer.Why ?? ""))), !answer.Ok), done => StepSaid(moment, index, StudioText.Get("quest.try_step.played", ("step", words)), false));
			StudioEvents.Raise("quest.step_tried", ("kind", QuestSteps.KindOf(step).Id));
			return true;
		}

		/// <summary>Shows a scenery step's piece in the running game as the step would leave it (show scenery: shown, hidden, played or switched to its look, the run's kept state untouched), saying the game's answer; whether it was asked.</summary>
		public bool ShowSceneryInGame(string moment, int index)
		{
			JSONNode step = StepAt(moment, index);
			GameLink link = app?.Link;
			if (QuestMapSteps.GameKind(step) != "scenery" || link == null || !link.Connected)
			{
				return false;
			}
			string piece = QuestMapSteps.Text(step, "scenery");
			link.ShowSceneryPiece(piece, QuestMapSteps.Text(step, "do"), QuestMapSteps.Text(step, "state"), answer => StepSaid(moment, index, answer.Ok ? StudioText.Get("quest.show_scenery.done", ("piece", piece), ("shown", answer.Shown ? StudioText.Get("quest.show_scenery.shown") : StudioText.Get("quest.show_scenery.hidden")), ("state", answer.State ?? "default")) : StudioText.Get("quest.try_step.refused", ("why", StudioText.Sentence(answer.Why ?? ""))), !answer.Ok));
			StudioEvents.Raise("quest.scenery_shown");
			return true;
		}

		private void StepSaid(string moment, int index, string text, bool problem)
		{
			triedMoment = moment;
			triedIndex = index;
			StepTried = text;
			if (triedLines.TryGetValue(moment + "|" + index, out TextMeshProUGUI line) && line != null)
			{
				line.text = StudioText.Sentence(text);
				line.color = StudioTheme.Current.ColorOf(problem ? "error" : "text");
				line.gameObject.SetActive(true);
			}
			Say(text, problem);
		}

		/// <summary>Follows the game's link: when a game connects or goes, the side (Try in game) is laid out again and each step's Try this step and Show it in the game greyed or not.</summary>
		private void FollowLink()
		{
			bool now = app?.Link != null && app.Link.Connected;
			if (now == linked)
			{
				return;
			}
			linked = now;
			FillSide();
			foreach ((ThemedButton button, string moment, int index, bool show) in tryButtons)
			{
				if (button != null)
				{
					button.interactable = show ? now : TryStepWhyNot(StepAt(moment, index)) == null;
				}
			}
		}

		private bool Change(string moment, int index, JSONNode changed, string part)
		{
			if (changed == null || !draft.SetStep(moment, index, changed))
			{
				return false;
			}
			pickedMoment = moment;
			pickedIndex = index;
			StudioEvents.Raise("quest.step_changed", ("kind", QuestSteps.KindOf(changed).Id), ("part", part));
			FillBody();
			return true;
		}

		private void Typed(string title, string text, List<PickerItem> items, Action<string> use)
		{
			CataloguePicker picker = new CataloguePicker(title, text, items, picked => use(picked.Id)).OwnTyped(typed => new PickerItem { Id = typed, Name = typed, Detail = StudioText.Get("quest.step.typed") });
			app?.ShowDialog(picker);
		}

		/// <summary>The line under a step's card: its problem in the game's words, Try this step in the game (for a step the game plays on its own) with what it said last, and the map's still when it is picked.</summary>
		private void StepFoot(Transform card, string moment, int index, JSONNode step, bool picked)
		{
			string problem = QuestMapSteps.Problem(step);
			if (problem != null)
			{
				Line(card, true, StudioText.Get("quest.step.problem", ("problem", problem))).name = "Step problem";
			}
			if (QuestMapSteps.PlaysAlone(step))
			{
				FlowLayout buttons = WordsUi.Chips(card, "Try buttons");
				ThemedButton tryIt = WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.try_step.button"), () => TryStep(moment, index), ButtonKind.Go, 260f, 38f);
				tryIt.name = "Try this step";
				tryIt.interactable = TryStepWhyNot(step) == null;
				tryButtons.Add((tryIt, moment, index, false));
				Ui.WhyDisabled(tryIt, () => StudioText.Sentence(TryStepWhyNot(step) ?? ""));
				if (picked)
				{
					UiAnchors.Register("quest.try_step", tryIt);
				}
				if (QuestMapSteps.GameKind(step) == "scenery")
				{
					ThemedButton show = WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.show_scenery.button"), () => ShowSceneryInGame(moment, index), ButtonKind.Plain, 240f, 38f);
					show.name = "Show it in the game";
					show.interactable = app?.Link != null && app.Link.Connected;
					tryButtons.Add((show, moment, index, true));
					Ui.WhyDisabled(show, () => StudioText.Sentence(StudioText.Get("atlas.try.no_game")));
				}
				bool mine = triedMoment == moment && triedIndex == index && StepTried != null;
				TextMeshProUGUI line = Ui.Text(card, mine ? StudioText.Sentence(StepTried) : "", WordsUi.NoteSize, false, "text");
				line.name = "Step tried";
				line.richText = false;
				line.gameObject.SetActive(mine);
				triedLines[moment + "|" + index] = line;
			}
			if (picked && IsPlaced(step))
			{
				WordsUi.Note(card, StudioText.Get("quest.preview.note", ("adventure", Adventure ?? ""))).name = "Preview note";
				RectTransform still = QuestStepPreview.Draw(card, StepNames, step);
				if (still != null)
				{
					UiAnchors.Register("quest.step_preview", still);
				}
			}
		}

		private static bool IsPlaced(JSONNode step)
		{
			string kind = QuestMapSteps.GameKind(step);
			return kind == "camera" || kind == "spawn" || kind == "effect" || kind == "scenery";
		}

		private static void NodeRow(StepContext c, bool camera)
		{
			string node = QuestMapSteps.NodeOf(c.Step);
			HorizontalLayoutGroup row = Ui.Row(c.Card, 10f, null, "Where row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, StudioText.Get("quest.step.where"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			FlowLayout chips = WordsUi.Chips(row.transform, "Where choices");
			Ui.Size(chips, flexibleWidth: 1f).minWidth = 0f;
			WordsUi.Choice(chips.transform, camera ? StudioText.Get("quest.step.node_stays") : StudioText.Get("quest.step.node_quest"), node == null, () => c.Screen.SetStepNode(c.Moment, c.Index, null)).name = "No node";
			if (node != null)
			{
				ThemedButton chosen = WordsUi.Choice(chips.transform, node, true, () => c.Screen.PickStepNode(c.Moment, c.Index));
				chosen.name = "Node " + node;
				chosen.label.richText = false;
			}
			UiAnchors.Register("quest.step_pick_node", WorkbenchUi.Small(chips.transform, StudioText.Get("quest.step.pick_node"), () => c.Screen.PickStepNode(c.Moment, c.Index), ButtonKind.Plain, 190f, 38f)).name = "Pick a node";
		}

		private static void NameRow(StepContext c, string label, string name, string button, List<string> choices = null)
		{
			HorizontalLayoutGroup row = Ui.Row(c.Card, 10f, null, "What row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			FlowLayout chips = WordsUi.Chips(row.transform, "What choices");
			Ui.Size(chips, flexibleWidth: 1f).minWidth = 0f;
			List<string> shown = choices != null && choices.Count <= MostChips ? choices.Concat(string.IsNullOrEmpty(name) || choices.Contains(name) ? new string[0] : new[] { name }).ToList() : string.IsNullOrEmpty(name) ? new List<string>() : new List<string> { name };
			foreach (string each in shown)
			{
				string picked = each;
				ThemedButton chosen = WordsUi.Choice(chips.transform, each, each == name, () =>
				{
					if (picked == name)
					{
						c.Screen.PickStepName(c.Moment, c.Index);
					}
					else
					{
						c.Screen.SetStepName(c.Moment, c.Index, picked);
					}
				});
				chosen.name = each == name ? "Named " + each : "Piece " + each;
				chosen.label.richText = false;
			}
			UiAnchors.Register("quest.step_pick_name", WorkbenchUi.Small(chips.transform, button, () => c.Screen.PickStepName(c.Moment, c.Index), ButtonKind.Plain, 220f, 38f)).name = "Pick what it names";
		}

		private static void OffsetRow(StepContext c, Func<Vector2?, JSONNode> make)
		{
			Vector2 offset = QuestMapSteps.OffsetOf(c.Step) ?? Vector2.zero;
			HorizontalLayoutGroup row = Ui.Row(c.Card, 12f, null, "Offset row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, StudioText.Get("quest.step.offset_across"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, QuestMapSteps.Seconds(offset.x), step => c.Set(make(new Vector2((float)Math.Round(offset.x + step * UnitStep, 2), offset.y)))).name = "Offset across";
			Ui.Text(row.transform, StudioText.Get("quest.step.offset_up"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, QuestMapSteps.Seconds(offset.y), step => c.Set(make(new Vector2(offset.x, (float)Math.Round(offset.y + step * UnitStep, 2))))).name = "Offset up";
		}

		private static void NumberRow(StepContext c, string label, double value, double by, double least, string name, Func<double, JSONNode> make)
		{
			HorizontalLayoutGroup row = Ui.Row(c.Card, 12f, null, name + " row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, QuestMapSteps.Seconds(value), step => c.Set(make(Math.Max(least, Math.Round(value + step * by, 2))))).name = name;
		}

		private static void CameraEditor(StepContext c)
		{
			NodeRow(c, true);
			string node = QuestMapSteps.NodeOf(c.Step);
			JSONNode zoom = QuestMapSteps.ZoomOf(c.Step);
			double? time = QuestMapSteps.TimeOf(c.Step);
			float[] range = QuestMapSteps.ViewRange(c.Screen.StepNames.Draft);
			FlowLayout zooms = WordsUi.Chips(c.Card, "Zoom choices");
			WordsUi.Choice(zooms.transform, StudioText.Get("quest.step.camera.keep"), zoom == null, () => c.Set(QuestMapSteps.Camera(node, node == null ? new JSONString("in") : null, time))).name = "Zoom kept";
			WordsUi.Choice(zooms.transform, StudioText.Get("quest.step.camera.closer"), zoom != null && zoom.IsString && zoom.Value == "in", () => c.Set(QuestMapSteps.Camera(node, new JSONString("in"), time))).name = "Zoom in";
			WordsUi.Choice(zooms.transform, StudioText.Get("quest.step.camera.farther"), zoom != null && zoom.IsString && zoom.Value == "out", () => c.Set(QuestMapSteps.Camera(node, new JSONString("out"), time))).name = "Zoom out";
			WordsUi.Choice(zooms.transform, StudioText.Get("quest.step.camera.height"), zoom != null && zoom.IsNumber, () => c.Set(QuestMapSteps.Camera(node, new JSONNumber(QuestMapSteps.StartHeight(range)), time))).name = "Zoom height";
			if (zoom != null && zoom.IsNumber)
			{
				NumberRow(c, StudioText.Get("quest.step.camera.height_units"), zoom.AsDouble, 0.5, 0.5, "View height", value => QuestMapSteps.Camera(node, new JSONNumber(value), time));
			}
			if (zoom != null && range != null)
			{
				bool own = c.Screen.StepNames.Draft.Map.Zoom != null;
				string nearest = QuestMapSteps.Seconds(Math.Round(range[0], 1)), farthest = QuestMapSteps.Seconds(Math.Round(range[1], 1));
				WordsUi.Note(c.Card, own ? StudioText.Get("quest.step.camera.range", ("nearest", nearest), ("farthest", farthest)) : StudioText.Get("quest.step.camera.range_game", ("nearest", nearest), ("farthest", farthest))).name = "Zoom range";
			}
			NumberRow(c, StudioText.Get("quest.step.seconds"), time ?? QuestMapSteps.CameraTime, UnitStep, 0.0, "Camera seconds", value => QuestMapSteps.Camera(node, zoom, value));
		}

		private static void SceneryEditor(StepContext c)
		{
			QuestStepNames names = c.Screen.StepNames;
			string piece = QuestMapSteps.Text(c.Step, "scenery");
			string action = QuestMapSteps.Text(c.Step, "do");
			string state = QuestMapSteps.Text(c.Step, "state");
			List<string> ids = names.SceneryIds;
			NameRow(c, StudioText.Get("quest.step.scenery_piece"), piece, StudioText.Get("quest.step.pick_piece"), ids);
			if (ids.Count == 0)
			{
				WordsUi.Note(c.Card, StudioText.Get("quest.step.scenery_none", ("map", names.Map ?? ""))).name = "No scenery";
			}
			FlowLayout actions = WordsUi.Chips(c.Card, "Scenery actions");
			foreach (string each in QuestMapSteps.SceneryActions)
			{
				string picked = each;
				WordsUi.Choice(actions.transform, QuestMapSteps.ActionName(each), each == action, () => c.Set(QuestMapSteps.Scenery(piece, picked, state))).name = "Scenery " + each;
			}
			if (action == "state")
			{
				FlowLayout looks = WordsUi.Chips(c.Card, "Looks");
				foreach (string look in names.StatesOf(piece).Concat(state != null && !names.StatesOf(piece).Contains(state) ? new[] { state } : new string[0]))
				{
					string picked = look;
					ThemedButton chip = WordsUi.Choice(looks.transform, look, look == state, () => c.Set(QuestMapSteps.Scenery(piece, "state", picked)));
					chip.name = "Look " + look;
					chip.label.richText = false;
				}
			}
		}

		private static void SpawnEditor(StepContext c)
		{
			string name = QuestMapSteps.Text(c.Step, "spawn");
			string node = QuestMapSteps.NodeOf(c.Step);
			string id = QuestMapSteps.Text(c.Step, "id");
			NameRow(c, StudioText.Get("quest.step.spawn_what"), name, StudioText.Get("quest.step.pick_spawn"));
			NodeRow(c, false);
			OffsetRow(c, offset => QuestMapSteps.Spawn(name, node, offset, id));
			TMP_InputField named = Ui.TextField(c.Card, StudioText.Get("quest.step.spawn_id_hint"), id ?? "", null);
			named.name = "Spawn id";
			named.onEndEdit.AddListener(typed => c.Set(QuestMapSteps.Spawn(name, node, QuestMapSteps.OffsetOf(c.Step), string.IsNullOrWhiteSpace(typed) ? null : typed.Trim())));
			WordsUi.Note(c.Card, StudioText.Get("quest.step.spawn_note"));
		}

		private static void EffectEditor(StepContext c)
		{
			string name = QuestMapSteps.Text(c.Step, "effect");
			string node = QuestMapSteps.NodeOf(c.Step);
			NameRow(c, StudioText.Get("quest.step.effect_what"), name, StudioText.Get("quest.step.pick_effect"));
			NodeRow(c, false);
			OffsetRow(c, offset => QuestMapSteps.Effect(name, node, offset));
		}

		private static void SoundEditor(StepContext c)
		{
			NameRow(c, StudioText.Get("quest.step.sound_label"), QuestMapSteps.NameOf(c.Step, "sound"), StudioText.Get("quest.step.pick_sound"));
		}

		private static void ComicEditor(StepContext c)
		{
			NameRow(c, StudioText.Get("quest.step.comic_label"), QuestMapSteps.NameOf(c.Step, "comic"), StudioText.Get("quest.step.pick_comic"));
		}

		private static void SecondsEditor(StepContext c, string kind)
		{
			NumberRow(c, StudioText.Get("quest.step.seconds"), QuestMapSteps.SecondsOf(c.Step, kind) ?? 1.0, UnitStep, 0.0, "Seconds", value => QuestMapSteps.Seconds(kind, value));
		}

		private static void StoreEditor(StepContext c)
		{
			string table = QuestSteps.Arg(c.Step, 0)?.Value;
			int price = QuestSteps.Arg(c.Step, 1)?.AsInt ?? -1;
			NameRow(c, StudioText.Get("quest.step.store_label"), table, StudioText.Get("quest.step.pick_store"));
			Number(c, StudioText.Get("quest.step.store.price"), price, 5, -1, value => QuestSteps.Helper("ShowStoreOfTable", QuestSteps.Arg(c.Step, 0)?.Value ?? "", value));
		}

		private static void AchievementEditor(StepContext c)
		{
			string id = QuestSteps.Arg(c.Step, 0)?.Value;
			JSONNode amount = QuestSteps.Arg(c.Step, 1);
			int count = amount != null && amount.IsNumber ? amount.AsInt : 1;
			NameRow(c, StudioText.Get("quest.step.achievement_label"), id, StudioText.Get("quest.step.pick_achievement"));
			Number(c, StudioText.Get("quest.step.achievement_amount"), count, 1, 1, value => QuestMapSteps.Achievement(id, value));
		}

		private static void MarkerEditor(StepContext c)
		{
			string marker = c.Screen.draft.Text("visual");
			string now = c.Step["setNodeVisualState"].Value;
			List<string> states = ContentPickers.MarkerStates(c.Screen.ModRoot, marker);
			Chips(c, states.Contains(now) ? states : states.Concat(new[] { now }).ToList(), now, state => Made("setNodeVisualState", new JSONString(state)));
			WordsUi.Note(c.Card, marker != null && ContentPickers.OwnMarkers(c.Screen.ModRoot).Contains(marker) ? StudioText.Get("quest.step.marker_own", ("marker", marker)) : StudioText.Get("quest.step.marker_game"));
		}
	}
}
