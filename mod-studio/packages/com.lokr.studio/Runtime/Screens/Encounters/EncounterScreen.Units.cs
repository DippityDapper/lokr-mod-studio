using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's Who's here section: the fight's spawns, each a card in words with its unit (picked, with portraits), where it stands (one of the place's named positions, or a point), its side, who plays it (the AI, the player, or it stands still), its name for steps, when it arrives (at the start, in round n, when a step brings it, or just scenery), which way it faces; groups of spawns of which one comes by weight; the sleeping enemy groups (their units, wake range and area; what they do on waking is in What happens); and the units the place itself puts there (its variants' spawns and the party's places), said as placed by the place.</summary>
	public sealed partial class EncounterScreen
	{
		/// <summary>The spawn picked (its path in the file), or null.</summary>
		public StepPath PickedSpawn { get; private set; }

		private void UnitsSection()
		{
			EncounterPlace place = Place;
			VerticalLayoutGroup head = WordsUi.Card(body, "Who's here");
			UiAnchors.Register("encounter.units", head);
			WordsUi.Heading(head.transform, StudioText.Get("encounters.units.heading"));
			WordsUi.Note(head.transform, StudioText.Get("encounters.units.note"));
			FlowLayout adds = WordsUi.Chips(head.transform, "Add units");
			UiAnchors.Register("encounter.add_unit", WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.units.add"), () => EncounterPickers.Unit(app, draft.ModRoot, picked => AddSpawn(picked)), ButtonKind.Primary, 200f, 40f)).name = "Add a unit";
			WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.units.add_group"), () => AddSpawnGroup(), ButtonKind.Plain, 240f, 40f).name = "Add a group of choices";
			WorkbenchUi.Small(adds.transform, StudioText.Get("encounters.units.add_camp"), () => AddEnemyGroup(), ButtonKind.Plain, 240f, 40f).name = "Add a sleeping group";
			if (place.Found)
			{
				EncounterPreview.View(head.transform, this, place);
				WordsUi.Note(head.transform, PaintingCamp >= 0 ? StudioText.Get("encounters.units.view_paint") : StudioText.Get("encounters.units.view_note")).name = "View note";
			}
			List<JSONNode> spawns = draft.List("spawns");
			if (spawns.Count == 0 && draft.List("enemyGroups").Count == 0)
			{
				WordsUi.Note(head.transform, StudioText.Get("encounters.units.none")).name = "No spawns";
			}
			for (int i = 0; i < spawns.Count; i++)
			{
				StepPath path = new StepPath("spawns", i);
				if (FightWords.IsGroup(spawns[i]))
				{
					SpawnGroupCard(path, spawns[i], place);
				}
				else
				{
					SpawnCard(body, path, spawns[i], place, false);
				}
			}
			List<JSONNode> camps = draft.List("enemyGroups");
			for (int i = 0; i < camps.Count; i++)
			{
				EnemyGroupCard(new StepPath("enemyGroups", i), camps[i], i, place);
			}
			PlacedCard(place);
		}

		/// <summary>Adds a spawn of a unit at the place's first named position an enemy would stand on (else its middle), an enemy the AI plays, and picks it; whether it was added.</summary>
		public bool AddSpawn(string unit)
		{
			if (string.IsNullOrEmpty(unit))
			{
				return false;
			}
			JSONNode position = FirstPosition(Place);
			List<JSONNode> spawns = draft.List("spawns");
			spawns.Add(FightWords.Spawn(unit, position));
			if (!draft.SetList("spawns", spawns))
			{
				return false;
			}
			PickedSpawn = new StepPath("spawns", spawns.Count - 1);
			Say(StudioText.Get("encounters.said.unit", ("unit", UnitName(unit))));
			StudioEvents.Raise("encounter.unit_added", ("unit", unit));
			FillBody();
			return true;
		}

		/// <summary>Adds a group of spawns of which one group comes by weight (named group n, weight 1, empty); whether it was added.</summary>
		public bool AddSpawnGroup()
		{
			List<JSONNode> spawns = draft.List("spawns");
			JSONObject group = new JSONObject();
			group["group"] = "group " + (spawns.Count(FightWords.IsGroup) + 1);
			group["weight"] = 1;
			group["spawns"] = new JSONArray();
			spawns.Add(group);
			bool added = draft.SetList("spawns", spawns);
			if (added)
			{
				Say(StudioText.Get("encounters.said.group"));
				FillBody();
			}
			return added;
		}

		/// <summary>Adds a sleeping enemy group (camp n) with no units yet; whether it was added.</summary>
		public bool AddEnemyGroup()
		{
			List<JSONNode> groups = draft.List("enemyGroups");
			JSONObject group = new JSONObject();
			group["group"] = "camp" + (groups.Count == 0 ? "" : (groups.Count + 1).ToString());
			group["spawns"] = new JSONArray();
			groups.Add(group);
			bool added = draft.SetList("enemyGroups", groups);
			if (added)
			{
				Say(StudioText.Get("encounters.said.camp"));
				StudioEvents.Raise("encounter.camp_added");
				FillBody();
			}
			return added;
		}

		private JSONNode FirstPosition(EncounterPlace place)
		{
			HashSet<Vector2> taken = new HashSet<Vector2>(SpawnsShown().Select(s => EncounterPreview.PointOf(s.spawn, place)).Where(p => p.HasValue).Select(p => p.Value));
			string named = place.Positions.Select(p => p.Key).Where(k => !taken.Contains(place.PositionOf(k).Value)).FirstOrDefault(k => k.StartsWith("enemy", StringComparison.OrdinalIgnoreCase));
			if (named != null)
			{
				return new JSONString(named);
			}
			List<Vector2> walkable = place.WalkableCentres;
			if (walkable.Count > 0)
			{
				float left = walkable.Min(c => c.x);
				float right = walkable.Max(c => c.x);
				Vector2 aim = new Vector2(left + (right - left) * 0.75f, walkable.Average(c => c.y));
				Vector2 free = walkable.Where(c => !taken.Any(t => Vector2.Distance(t, c) < 0.3f)).OrderBy(c => Vector2.Distance(c, aim)).DefaultIfEmpty(aim).First();
				return FightWords.Point(free.x, free.y);
			}
			return new JSONString("");
		}

		/// <summary>A unit's name as the content names it.</summary>
		public string UnitName(string unit)
		{
			StudioContent content = Content;
			return content?.Catalogue.Text(content.Catalogue.Unit(unit)?.nameKey) ?? GameNames.Unit(unit, null) ?? unit;
		}

		private void SpawnCard(Transform parent, StepPath path, JSONNode spawn, EncounterPlace place, bool asleep)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Spawn " + path);
			bool picked = PickedSpawn != null && PickedSpawn.Same(path);
			Ui.Picked(card.GetComponent<Image>(), picked);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Spawn row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(FightWords.SpawnWords(spawn, UnitName)), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			words.name = "Spawn words";
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			words.raycastTarget = true;
			words.gameObject.AddComponent<Button>().onClick.AddListener(() =>
			{
				PickedSpawn = picked ? null : path;
				FillBody();
			});
			if (path.Index > 0)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.up"), () =>
				{
					PickedSpawn = draft.MoveAt(path, -1);
					FillBody();
				}, ButtonKind.Plain, 90f, 38f).name = "Spawn up";
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetAt(path, null);
				PickedSpawn = null;
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out spawn";
			if (!picked)
			{
				return;
			}
			Action<JSONNode> set = changed =>
			{
				draft.SetAt(path, changed);
				FillBody();
			};
			FlowLayout who = WordsUi.Chips(card.transform, "Spawn unit");
			WorkbenchUi.Small(who.transform, StudioText.Get("encounters.spawn.pick_unit"), () => EncounterPickers.Unit(app, draft.ModRoot, unit => set(FightWords.With(spawn, "unit", new JSONString(unit)))), ButtonKind.Plain, 200f, 38f).name = "Pick the unit";
			WordsUi.Note(card.transform, StudioText.Get("encounters.spawn.where"));
			FlowLayout where = WordsUi.Chips(card.transform, "Spawn positions");
			string at = spawn.HasKey("position") && spawn["position"].IsString ? spawn["position"].Value : null;
			foreach (KeyValuePair<string, Vector2> position in place.Positions)
			{
				string name = position.Key;
				ThemedButton chip = WordsUi.Choice(where.transform, name, name == at, () => set(FightWords.With(spawn, "position", new JSONString(name))));
				chip.name = "Position " + name;
				chip.label.richText = false;
			}
			JSONNode point = spawn.HasKey("position") && spawn["position"].IsArray && spawn["position"].Count == 2 ? spawn["position"] : null;
			WordsUi.Choice(where.transform, StudioText.Get("encounters.spawn.a_point"), point != null, () =>
			{
				Vector2 from = at != null && place.PositionOf(at).HasValue ? place.PositionOf(at).Value : Vector2.zero;
				set(FightWords.With(spawn, "position", FightWords.Point(from.x, from.y)));
			}).name = "A point";
			if (point != null)
			{
				double x = point[0].AsDouble;
				double y = point[1].AsDouble;
				NumberRow(card.transform, StudioText.Get("encounters.spawn.x"), x, 0.55, v => set(FightWords.With(spawn, "position", FightWords.Point((float)v, (float)y))), "Point x");
				NumberRow(card.transform, StudioText.Get("encounters.spawn.y"), y, 0.5, v => set(FightWords.With(spawn, "position", FightWords.Point((float)x, (float)v))), "Point y");
			}
			string arrival = FightWords.ArrivalOf(spawn);
			if (arrival != "decorative")
			{
				Chips(card.transform, "Spawn side", asleep ? new[] { "BadSide", "OwnSide" } : FightWords.Sides, FightWords.Text(spawn, "side") ?? "BadSide", FightWords.SideName, side => set(FightWords.With(spawn, "side", side == "BadSide" ? null : new JSONString(side))));
				Chips(card.transform, "Spawn control", FightWords.Controls, FightWords.Text(spawn, "control") ?? "AI", FightWords.ControlName, control => set(FightWords.With(spawn, "control", control == "AI" ? null : new JSONString(control))));
			}
			if (!asleep)
			{
				Chips(card.transform, "Spawn arrival", FightWords.Arrivals, arrival, a => FightWords.ArrivalName(a, spawn), a => set(FightWords.WithArrival(spawn, a)));
				if (arrival == "round")
				{
					NumberRow(card.transform, StudioText.Get("encounters.spawn.round"), FightWords.Number(spawn, "round") ?? 2, 1, v => set(FightWords.With(spawn, "round", Math.Max(2, (int)v))), "Arrival round");
				}
			}
			else
			{
				NumberRow(card.transform, StudioText.Get("encounters.spawn.wake_range"), FightWords.Number(spawn, "wakeRange") ?? FightWords.WakeRange(draft.Json), 1, v => set(FightWords.With(spawn, "wakeRange", Math.Max(0, (int)v))), "Wake range");
			}
			WordsUi.Note(card.transform, StudioText.Get("encounters.spawn.role_note"));
			TMP_InputField role = Ui.TextField(card.transform, StudioText.Get("encounters.spawn.role_hint"), FightWords.Text(spawn, "role") ?? "", null);
			role.name = "Spawn role";
			role.onEndEdit.AddListener(typed => set(FightWords.With(spawn, "role", new JSONString((typed ?? "").Trim()))));
			bool flipped = spawn.HasKey("flipped") && spawn["flipped"].IsBoolean;
			FlowLayout facing = WordsUi.Chips(card.transform, "Spawn facing");
			WordsUi.Choice(facing.transform, StudioText.Get("encounters.spawn.faces_default"), !flipped, () => set(FightWords.With(spawn, "flipped", null))).name = "Faces as the game says";
			WordsUi.Choice(facing.transform, StudioText.Get("encounters.spawn.faces_left"), flipped && spawn["flipped"].AsBool, () => set(FightWords.With(spawn, "flipped", true))).name = "Faces left";
			WordsUi.Choice(facing.transform, StudioText.Get("encounters.spawn.faces_right"), flipped && !spawn["flipped"].AsBool, () => set(FightWords.With(spawn, "flipped", false))).name = "Faces right";
			if (spawn.HasKey("loadout"))
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.spawn.loadout", ("kit", spawn["loadout"].ToString()))).name = "Loadout";
			}
		}

		private static void Chips(Transform parent, string name, IEnumerable<string> choices, string now, Func<string, string> words, Action<string> pick)
		{
			FlowLayout chips = WordsUi.Chips(parent, name);
			foreach (string choice in choices)
			{
				string picked = choice;
				ThemedButton chip = WordsUi.Choice(chips.transform, words(choice), choice == now, () => pick(picked));
				chip.name = name + " " + choice;
			}
		}

		private void SpawnGroupCard(StepPath path, JSONNode group, EncounterPlace place)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Spawn group " + path);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Group row");
			row.childAlignment = TextAnchor.MiddleLeft;
			string name = FightWords.Text(group, "group") ?? StudioText.Get("encounters.group.unnamed", ("n", path.Index + 1));
			double weight = FightWords.Number(group, "weight") ?? 1;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("encounters.group.choice", ("name", name), ("weight", FightWords.Shown(weight))), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetAt(path, null);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out group";
			WordsUi.Note(card.transform, StudioText.Get("encounters.group.note"));
			NumberRow(card.transform, StudioText.Get("encounters.group.weight"), weight, 1, v =>
			{
				draft.SetAt(path.Child("weight"), new JSONNumber(Math.Max(0, (int)v)));
				FillBody();
			}, "Group weight");
			JSONNode inner = group.HasKey("spawns") ? group["spawns"] : null;
			for (int i = 0; inner != null && i < inner.Count; i++)
			{
				SpawnCard(card.transform, path.Child("spawns").Child(i), inner[i], place, false);
			}
			WorkbenchUi.Small(Buttons(card.transform, "Group buttons"), StudioText.Get("encounters.units.add_to_group"), () => EncounterPickers.Unit(app, draft.ModRoot, unit =>
			{
				int count = draft.At(path.Child("spawns"))?.Count ?? 0;
				draft.SetAt(path.Child("spawns").Child(count), FightWords.Spawn(unit, FirstPosition(Place)));
				PickedSpawn = path.Child("spawns").Child(count);
				FillBody();
			}), ButtonKind.Plain, 220f, 38f).name = "Add a unit to the group";
		}

		private void EnemyGroupCard(StepPath path, JSONNode group, int index, EncounterPlace place)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Sleeping group " + index);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Camp row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(FightWords.GroupWords(group, index, FightWords.WakeRange(draft.Json))), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetAt(path, null);
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out camp";
			WordsUi.Note(card.transform, StudioText.Get("encounters.camp.note"));
			TMP_InputField name = Ui.TextField(card.transform, StudioText.Get("encounters.camp.name_hint"), FightWords.Text(group, "group") ?? "", null);
			name.name = "Camp name";
			name.onEndEdit.AddListener(typed =>
			{
				string now = (typed ?? "").Trim();
				draft.SetAt(path.Child("group"), now.Length == 0 ? null : new JSONString(now));
				FillBody();
			});
			NumberRow(card.transform, StudioText.Get("encounters.camp.range"), FightWords.WakeRange(draft.Json), 1, v =>
			{
				draft.Set("wakeRange", new JSONNumber(Math.Max(0, (int)v)));
				FillBody();
			}, "Wake range of the fight");
			JSONNode inner = group.HasKey("spawns") ? group["spawns"] : null;
			for (int i = 0; inner != null && i < inner.Count; i++)
			{
				SpawnCard(card.transform, path.Child("spawns").Child(i), inner[i], place, true);
			}
			FlowLayout buttons = WordsUi.Chips(card.transform, "Camp buttons");
			WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.units.add_to_camp"), () => EncounterPickers.Unit(app, draft.ModRoot, unit =>
			{
				int count = draft.At(path.Child("spawns"))?.Count ?? 0;
				draft.SetAt(path.Child("spawns").Child(count), FightWords.Spawn(unit, FirstPosition(Place)));
				PickedSpawn = path.Child("spawns").Child(count);
				FillBody();
			}), ButtonKind.Plain, 220f, 38f).name = "Add a unit to the camp";
			bool painting = PaintingCamp == index;
			WordsUi.Choice(buttons.transform, StudioText.Get("encounters.camp.paint"), painting, () =>
			{
				PaintingCamp = painting ? -1 : index;
				FillBody();
			}).name = "Paint the area";
			int area = group.HasKey("area") && group["area"].IsArray ? group["area"].Count : 0;
			if (area > 0)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.camp.clear_area"), () =>
				{
					draft.SetAt(path.Child("area"), null);
					FillBody();
				}, ButtonKind.Plain, 200f, 38f).name = "Clear the area";
			}
			WordsUi.Note(card.transform, StudioText.Plural("encounters.camp.area", area)).name = "Camp area";
			WordsUi.Note(card.transform, StudioText.Get("encounters.camp.woke", ("steps", (group.HasKey("woke") && group["woke"].IsArray ? group["woke"].Count : 0)))).name = "Camp woke";
		}

		private void PlacedCard(EncounterPlace place)
		{
			if (!place.Found)
			{
				return;
			}
			VerticalLayoutGroup card = WordsUi.Card(body, "Placed by the place");
			WordsUi.Heading(card.transform, StudioText.Get("encounters.placed.heading"));
			List<PlacedUnit> heroes = place.Units.Where(u => u.Hero).ToList();
			WordsUi.Note(card.transform, StudioText.Plural("encounters.placed.party", place.Seats)).name = "Party places";
			List<PlacedUnit> others = place.Units.Where(u => !u.Hero).ToList();
			if (others.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.placed.none")).name = "Nothing placed";
				return;
			}
			WordsUi.Note(card.transform, StudioText.Get("encounters.placed.note"));
			foreach (PlacedUnit unit in others.Take(30))
			{
				string side = unit.Cinematic ? StudioText.Get("encounters.placed.cinematic") : FightWords.SideName(unit.Side.ToString());
				string called = unit.Ids.Count == 0 ? "" : StudioText.Get("encounters.placed.called", ("ids", StudioText.List(unit.Ids)));
				TextMeshProUGUI line = Ui.Text(card.transform, StudioText.Get("encounters.placed.line", ("unit", UnitName(unit.Unit)), ("x", FightWords.Shown(unit.Point.x)), ("y", FightWords.Shown(unit.Point.y)), ("side", side), ("called", called), ("version", unit.Variant)), WordsUi.NoteSize, false, "text");
				line.richText = false;
				line.name = "Placed " + unit.Unit;
			}
			if (others.Count > 30)
			{
				WordsUi.Note(card.transform, StudioText.Plural("encounters.placed.more", others.Count - 30));
			}
		}
	}
}
