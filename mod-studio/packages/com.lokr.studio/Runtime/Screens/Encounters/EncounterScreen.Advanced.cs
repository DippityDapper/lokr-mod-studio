using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's Advanced section and its place's preview: the C# scripts the fight runs (its "scripts", each taken out, one written from the fight script template of the mod's C#), its JSON as the game reads it, the fields the screen keeps as the file has them; and, under the place, what the place has that steps can name (its named positions, its pieces of scenery).</summary>
	public sealed partial class EncounterScreen
	{
		/// <summary>The encounter's fields the screen's sections show and change; the others are kept as the file has them.</summary>
		public static readonly string[] ShownFields = { "id", "battlefield", "variant", "spawns", "enemyGroups", "wakeRange", "camera", "music", "rules", "events", "scripts", "stages", "dialogs", "cinematics", "init" };

		private void AdvancedSection()
		{
			VerticalLayoutGroup scripts = WordsUi.Card(body, "C# scripts");
			UiAnchors.Register("encounter.scripts", scripts);
			WordsUi.Heading(scripts.transform, StudioText.Get("encounters.scripts.heading"));
			WordsUi.Note(scripts.transform, StudioText.Get("encounters.scripts.note"));
			List<JSONNode> named = draft.List("scripts");
			if (named.Count == 0)
			{
				WordsUi.Note(scripts.transform, StudioText.Get("encounters.scripts.none")).name = "No scripts";
			}
			for (int i = 0; i < named.Count; i++)
			{
				int at = i;
				HorizontalLayoutGroup row = Ui.Row(scripts.transform, 10f, null, "Script " + named[i].Value);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, named[i].Value, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
				{
					draft.SetItem("scripts", at, null);
					FillBody();
				}, ButtonKind.Plain, 120f, 38f).name = "Take out script " + i;
			}
			FlowLayout buttons = WordsUi.Chips(scripts.transform, "Script buttons");
			UiAnchors.Register("encounter.new_script", WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.scripts.new"), NewScript, ButtonKind.Plain, 240f, 40f)).name = "A C# script for this fight";
			WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.advanced.csharp"), OpenCSharp, ButtonKind.Plain, 200f, 40f).name = "The mod's C#";
			TMP_InputField add = Ui.TextField(scripts.transform, StudioText.Get("encounters.scripts.add_hint"), "", null);
			add.name = "Add a script";
			add.onEndEdit.AddListener(typed => AddScript(typed));
			VerticalLayoutGroup card = WordsUi.Card(body, "As the game reads it");
			UiAnchors.Register("encounter.advanced", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.advanced.heading"));
			WordsUi.Note(card.transform, draft.ChangesGame ? StudioText.Get("encounters.advanced.note_patch") : StudioText.Get("encounters.advanced.note"));
			List<string> kept = draft.Json.Linq.Select(f => f.Key).Where(k => !ShownFields.Contains(k)).ToList();
			if (kept.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.advanced.kept", ("fields", StudioText.List(kept)))).name = "Kept fields";
			}
			TMP_InputField json = WordsUi.TextBox(card.transform, "", CharacterJson.Write(draft.AsGameReads()), null, 420f);
			json.readOnly = true;
			json.name = "Fight JSON";
			if (draft.ChangesGame)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.advanced.patch")).name = "Patch heading";
				TMP_InputField patch = WordsUi.TextBox(card.transform, "", draft.FileText(), null, 160f);
				patch.readOnly = true;
				patch.name = "Fight patch";
			}
		}

		/// <summary>Adds a C# class to the scripts the fight runs (its name as typed), one step of Undo; whether it was added.</summary>
		public bool AddScript(string typed)
		{
			string name = (typed ?? "").Trim();
			List<JSONNode> scripts = draft.List("scripts");
			if (name.Length == 0 || scripts.Any(s => s.Value == name))
			{
				return false;
			}
			scripts.Add(new JSONString(name));
			bool added = draft.SetList("scripts", scripts);
			if (added)
			{
				Say(StudioText.Get("encounters.said.script", ("script", name)));
				FillBody();
			}
			return added;
		}

		/// <summary>Opens New script on the fight script template; once written, the fight runs it.</summary>
		public void NewScript()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			NewScriptDialog dialog = null;
			dialog = new NewScriptDialog(draft.ModRoot, mod?.Id, () =>
			{
				if (dialog?.Written != null)
				{
					AddScript(Path.GetFileNameWithoutExtension(dialog.Written));
				}
			}, "encounter");
			app?.ShowDialog(dialog);
		}

		/// <summary>The sleeping group whose area a click on the place's view paints (its place in enemyGroups), or -1.</summary>
		public int PaintingCamp { get; set; } = -1;

		/// <summary>The spawns the view draws: the fight's own (in groups too) and the sleeping groups' units, each with its path and whether it sleeps.</summary>
		public IEnumerable<(StepPath path, JSONNode spawn, bool asleep)> SpawnsShown()
		{
			List<JSONNode> spawns = draft.List("spawns");
			for (int i = 0; i < spawns.Count; i++)
			{
				if (FightWords.IsGroup(spawns[i]))
				{
					for (int j = 0; j < spawns[i]["spawns"].Count; j++)
					{
						yield return (new StepPath("spawns", i, "spawns", j), spawns[i]["spawns"][j], false);
					}
				}
				else
				{
					yield return (new StepPath("spawns", i), spawns[i], false);
				}
			}
			List<JSONNode> camps = draft.List("enemyGroups");
			for (int i = 0; i < camps.Count; i++)
			{
				JSONNode inner = camps[i].HasKey("spawns") && camps[i]["spawns"].IsArray ? camps[i]["spawns"] : null;
				for (int j = 0; inner != null && j < inner.Count; j++)
				{
					yield return (new StepPath("enemyGroups", i, "spawns", j), inner[j], true);
				}
			}
		}

		/// <summary>The hexes ([q, r]) of the sleeping group being painted's area (none when no group is painted).</summary>
		public HashSet<Vector2Int> AreaHexes()
		{
			HashSet<Vector2Int> hexes = new HashSet<Vector2Int>();
			JSONNode area = PaintingCamp < 0 ? null : draft.At(new StepPath("enemyGroups", PaintingCamp, "area"));
			foreach (JSONNode hex in area != null && area.IsArray ? area.Children : Enumerable.Empty<JSONNode>())
			{
				if (hex.IsArray && hex.Count == 2)
				{
					hexes.Add(new Vector2Int(hex[0].AsInt, hex[1].AsInt));
				}
			}
			return hexes;
		}

		/// <summary>A click on the place's view at a point of the battlefield: paints or unpaints the hex there in the sleeping group being painted, else puts the spawn picked on that hex (its centre, as a point); whether it changed anything.</summary>
		public bool ClickPlace(Vector2 point)
		{
			EncounterPlace place = Place;
			Vector2Int? hex = place.Layout?.HexAt(point);
			if (!hex.HasValue)
			{
				return false;
			}
			if (PaintingCamp >= 0)
			{
				HashSet<Vector2Int> area = AreaHexes();
				if (!area.Remove(hex.Value))
				{
					area.Add(hex.Value);
				}
				JSONArray list = new JSONArray();
				foreach (Vector2Int painted in area.OrderBy(h => h.y).ThenBy(h => h.x))
				{
					JSONArray pair = new JSONArray();
					pair.Add(painted.x);
					pair.Add(painted.y);
					list.Add(pair);
				}
				bool painting = draft.SetAt(new StepPath("enemyGroups", PaintingCamp, "area"), list.Count == 0 ? null : list);
				FillBody();
				return painting;
			}
			JSONNode spawn = PickedSpawn == null ? null : draft.At(PickedSpawn);
			if (spawn == null || !spawn.IsObject)
			{
				Say(StudioText.Get("encounters.said.pick_spawn"));
				return false;
			}
			Vector2 centre = place.Layout.CentreOf(hex.Value);
			bool moved = draft.SetAt(PickedSpawn, FightWords.With(spawn, "position", FightWords.Point(centre.x, centre.y)));
			if (moved)
			{
				Say(StudioText.Get("encounters.said.placed", ("unit", UnitName(FightWords.Text(spawn, "unit") ?? "")), ("x", FightWords.Shown(Math.Round(centre.x, 2))), ("y", FightWords.Shown(Math.Round(centre.y, 2)))));
				StudioEvents.Raise("encounter.unit_placed");
				FillBody();
			}
			return moved;
		}

		private void PreviewCard(Transform card, EncounterPlace place)
		{
			if (!place.Found)
			{
				return;
			}
			EncounterPreview.View(card, this, place);
			if (place.Positions.Count > 0)
			{
				WordsUi.Note(card, StudioText.Get("encounters.where.positions", ("positions", StudioText.List(place.Positions.Select(p => p.Key).Take(40))))).name = "Place positions";
			}
			if (place.Pieces.Count > 0)
			{
				WordsUi.Note(card, StudioText.Get("encounters.where.pieces", ("pieces", StudioText.List(place.Pieces)))).name = "Place pieces";
			}
		}
	}
}
