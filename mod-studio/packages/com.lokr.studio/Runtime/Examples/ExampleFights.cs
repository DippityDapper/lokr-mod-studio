using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Lokr.Studio.Battlefields;
using Lokr.Studio.Encounters;
using Lokr.Studio.Maps;
using Lokr.Studio.Quests;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>The Examples of a place to fight and of fights, offered where New place… and New fight… start one, each made and saved at once by its screen's own code: the Example place, Stone Hollow (an Empty place of its own, a wall of blocked hexes, a named position, hex sets for a plate and a door that a fight's C# can use, the party's places; ground, a standing stone, a lantern whose light breathes among the units and edges of hanging leaves, all drawn for Mod Studio); and four fights on it (the place made when the mod has none), each with the game's units: waves (an orc chief, a goblin joining in round 2, a shaman the chief calls in when hurt, won when the chief is beaten), a sleeping camp (a sentry awake, a camp asleep that wakes when the party comes near), a parley (the chief's toll, a reply that pays it and ends the fight won without a blow, another that fights) and two rooms (a first room the party fights through, then a second it is walked into).</summary>
	public static class ExampleFights
	{
		/// <summary>The Example place's key.</summary>
		public const string PlaceKey = "place";

		/// <summary>The waves fight's key.</summary>
		public const string WavesKey = "fight_waves";

		/// <summary>The sleeping camp fight's key.</summary>
		public const string CampKey = "fight_camp";

		/// <summary>The parley fight's key.</summary>
		public const string ParleyKey = "fight_parley";

		/// <summary>The two rooms fight's key.</summary>
		public const string RoomsKey = "fight_rooms";

		/// <summary>The key the two rooms fight's second room is noted under.</summary>
		public const string SecondRoomKey = "fight_rooms_second";

		/// <summary>The Example place, as an Example.</summary>
		public static readonly StudioExample PlaceExample = new StudioExample { Key = PlaceKey, Kind = ExampleKind.Battlefield };

		/// <summary>The fight Examples, in the order New fight… offers them.</summary>
		public static readonly IReadOnlyList<StudioExample> Fights = new[]
		{
			new StudioExample { Key = WavesKey, Kind = ExampleKind.Fight },
			new StudioExample { Key = CampKey, Kind = ExampleKind.Fight },
			new StudioExample { Key = ParleyKey, Kind = ExampleKind.Fight },
			new StudioExample { Key = RoomsKey, Kind = ExampleKind.Fight }
		};

		/// <summary>The hexes of the Example place's wall (blocked).</summary>
		public static readonly Vector2Int[] Wall = { new Vector2Int(5, 1), new Vector2Int(5, 2), new Vector2Int(6, 2) };

		/// <summary>The hex of the Example place's plate (a hex set of its own, "plate").</summary>
		public static readonly Vector2Int Plate = new Vector2Int(4, 5);

		/// <summary>The hexes of the Example place's door (a hex set of its own, "door").</summary>
		public static readonly Vector2Int[] Door = { new Vector2Int(8, 3), new Vector2Int(8, 4) };

		/// <summary>The hex of the Example place's named position, "gate".</summary>
		public static readonly Vector2Int Gate = new Vector2Int(10, 4);

		/// <summary>The hex the Example place's standing stone stands on.</summary>
		public static readonly Vector2Int Stone = new Vector2Int(2, 6);

		/// <summary>The hex the Example place's lantern stands on.</summary>
		public static readonly Vector2Int Lantern = new Vector2Int(7, 6);

		/// <summary>The song the fight Examples start with (one of the game's, by name).</summary>
		public const string Music = "krl_music_combat_forest_bossfight";

		/// <summary>The sleeping camp's wake range, in hexes.</summary>
		public const double WakeRange = 3;

		/// <summary>Starts making the Example place under a name (a new place's: NewBattlefieldDialog's rules); run its Steps (ExampleAdventures.Run).</summary>
		public static ExampleMaking Place(string modRoot, string name)
		{
			ExampleMaking making = ExampleThings.Making(modRoot, PlaceExample);
			making.Steps = StudioExamples.Guarded(making, ExampleThings.Once(() => making.Made = MakePlace(making.ModRoot, (name ?? "").Trim())));
			return making;
		}

		/// <summary>Starts making a fight Example (its key: WavesKey, CampKey, ParleyKey, RoomsKey) under an id, on the mod's Example place (made when it has none); run its Steps.</summary>
		public static ExampleMaking Fight(string modRoot, string key, string id)
		{
			StudioExample example = Fights.FirstOrDefault(f => f.Key == key) ?? Fights[0];
			ExampleMaking making = ExampleThings.Making(modRoot, example);
			making.Steps = StudioExamples.Guarded(making, ExampleThings.Once(() => making.Made = MakeFight(making.ModRoot, example.Key, (id ?? "").Trim())));
			return making;
		}

		/// <summary>A fight Example's usual English name.</summary>
		public static string UsualName(string key)
		{
			switch (key)
			{
				case CampKey: return StudioText.Get("examples.fight_camp.name");
				case ParleyKey: return StudioText.Get("examples.fight_parley.name");
				case RoomsKey: return StudioText.Get("examples.fight_rooms.name");
				default: return StudioText.Get("examples.fight_waves.name");
			}
		}

		/// <summary>The first free name of a new place from a stem (stem, stem2, ...).</summary>
		public static string FreePlace(string modRoot, string stem)
		{
			string name = stem;
			for (int n = 2; NewBattlefieldDialog.Problem(modRoot, name) != null && n < 1000; n++)
			{
				name = stem + n;
			}
			return name;
		}

		/// <summary>The first free name and id of a new fight from a usual name (numbered 2, 3, ... when taken).</summary>
		public static (string name, string id) FreeFight(string modRoot, string usual)
		{
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = EncounterFiles.IdFrom(name);
				if (EncounterFiles.IdProblem(modRoot, id) == null && EncounterScreen.Kept(modRoot, id, false) == null)
				{
					return (name, id);
				}
				name = usual + " " + n;
			}
			return (name, EncounterFiles.IdFrom(name));
		}

		/// <summary>The Example place made and saved by the battlefield screen's draft; its name.</summary>
		public static string MakePlace(string root, string name)
		{
			string why = NewBattlefieldDialog.Problem(root, name);
			if (why != null)
			{
				throw new ArgumentException(StudioText.Sentence(why));
			}
			string art = ExampleArt.Copy(root, name, "battlefields/dusty-ground.png", "battlefields/standing-stone.png", "battlefields/lantern", "battlefields/leaves.png");
			BattlefieldDraft draft = BattlefieldDraft.New(root, name, NewBattlefield.Empty);
			BattlefieldScreen screen = new BattlefieldScreen(draft);
			BoardLayout layout = LayoutOf(draft);
			foreach (Vector2Int hex in Wall)
			{
				draft.SetHex(hex, false, layout);
			}
			string plate = Named(draft.AddTag(layout, "plate"), "plate", draft.RenameTag);
			draft.TagHex(plate, Plate, true, layout);
			string door = Named(draft.AddTag(layout, "door"), "door", draft.RenameTag);
			foreach (Vector2Int hex in Door)
			{
				draft.TagHex(door, hex, true, layout);
			}
			Named(draft.AddPosition(layout.CentreOf(Gate), null, "gate"), "gate", (made, to) => draft.RenamePosition(made, to, null));
			ExampleThings.Need(draft.SetBackground(ExampleThings.Read(Path.Combine(art, "dusty-ground.png")), "dusty-ground") != null);
			ExampleThings.Need(draft.AddImageProp(0, ExampleThings.Read(Path.Combine(art, "standing-stone.png")), "standing-stone", layout.CentreOf(Stone)) != null);
			string lantern = ExampleThings.Renamed(draft.Host, draft.Host.AddPiece(PieceKind.Picture, layout.CentreOf(Lantern) + new Vector2(0.3f, 0.1f), "lantern", ExampleThings.Read(Path.Combine(art, "lantern"))), "lantern");
			draft.Host.SetPieceValue(lantern, "scale", MapDraft.Value(1.5f));
			draft.SetParallax(new JSONObject());
			ExampleThings.Need(draft.SetEdgePicture(BoardScenery.TopFront, 0, ExampleThings.Read(Path.Combine(art, "leaves.png")), "leaves") != null);
			draft.SetEdgePicture(BoardScenery.TopFront, 1, ExampleThings.Read(Path.Combine(art, "leaves.png")), "leaves");
			draft.ChangeEdge(BoardScenery.TopFront, 1, piece =>
			{
				piece["flip"] = true;
				return true;
			});
			ExampleThings.Saved(screen.Save());
			new BattlefieldScreen(BattlefieldDraft.Open(root, name));
			ExampleRecords.Add(root, PlaceKey, (ExampleKind.Battlefield, name));
			return name;
		}

		/// <summary>The mod's Example place: the one made last while it is still there, else one made now; its name.</summary>
		public static string EnsurePlace(string root)
		{
			return ExampleRecords.Kept(root, PlaceKey, ExampleKind.Battlefield) ?? MakePlace(root, FreePlace(root, StudioText.Get("examples.place.name")));
		}

		/// <summary>A fight Example made and saved by the encounter screen's code on the mod's Example place, with the game's units; its id (for two rooms, the first room's, its second room made and saved too).</summary>
		public static string MakeFight(string root, string key, string id)
		{
			string why = EncounterFiles.IdProblem(root, id);
			if (why != null || EncounterScreen.Kept(root, id, false) != null)
			{
				throw new ArgumentException(StudioText.Sentence(StudioText.Get("examples.problem.taken", ("name", id))));
			}
			string place = EnsurePlace(root);
			BoardLayout layout = LayoutOf(BattlefieldDraft.Open(root, place));
			if (key == RoomsKey)
			{
				(string _, string second) = FreeFight(root, (id.StartsWith("combat_", StringComparison.Ordinal) ? id.Substring("combat_".Length) : id) + " depths");
				MakeSecondRoom(root, second, place, layout);
				ExampleRecords.Add(root, SecondRoomKey, (ExampleKind.Fight, second));
				MakeRooms(root, id, place, layout, second);
			}
			else
			{
				EncounterScreen screen = new EncounterScreen(EncounterDraft.On(root, id, place));
				switch (key)
				{
					case CampKey:
						Camp(screen, layout);
						break;
					case ParleyKey:
						Parley(screen, layout);
						break;
					default:
						Waves(screen, layout);
						break;
				}
				screen.SetMusic(Music);
				ExampleThings.Saved(screen.Save());
				Fresh(root, id);
			}
			ExampleRecords.Add(root, key, (ExampleKind.Fight, id));
			return id;
		}

		private static void Waves(EncounterScreen screen, BoardLayout layout)
		{
			EncounterDraft draft = screen.Draft;
			Spawn(screen, layout, "OrcWarrior", new Vector2Int(9, 4), "chief", null);
			Spawn(screen, layout, "Goblin", new Vector2Int(10, 2), null, "round");
			Spawn(screen, layout, "OrcShaman", new Vector2Int(10, 6), "helper", "held");
			ExampleThings.Need(screen.AddRule("defeat"));
			ExampleThings.Need(screen.AddEvent("roundStart") && screen.AddStep(new StepPath("events", 0, "steps"), "say"));
			ExampleThings.Need(screen.AddEvent("healthBelow") && screen.AddStep(new StepPath("events", 1, "steps"), "bring") && screen.AddStep(new StepPath("events", 1, "steps"), "shake"));
			draft.SetAt(new StepPath("events", 1, "role"), new JSONString("chief"));
		}

		private static void Camp(EncounterScreen screen, BoardLayout layout)
		{
			EncounterDraft draft = screen.Draft;
			Spawn(screen, layout, "Goblin", new Vector2Int(8, 5), "sentry", null);
			ExampleThings.Need(screen.AddEnemyGroup());
			Vector2Int[] sleepers = { new Vector2Int(10, 1), new Vector2Int(11, 2), new Vector2Int(10, 3) };
			string[] units = { "OrcWarrior", "Goblin", "Goblin" };
			for (int i = 0; i < sleepers.Length; i++)
			{
				Vector2 at = layout.CentreOf(sleepers[i]);
				draft.SetAt(new StepPath("enemyGroups", 0, "spawns", i), FightWords.Spawn(units[i], FightWords.Point(at.x, at.y)));
			}
			draft.Set("wakeRange", new JSONNumber(WakeRange));
		}

		private static void Parley(EncounterScreen screen, BoardLayout layout)
		{
			EncounterDraft draft = screen.Draft;
			Spawn(screen, layout, "OrcWarrior", new Vector2Int(9, 4), "chief", null);
			Spawn(screen, layout, "Goblin", new Vector2Int(10, 3), null, null);
			Spawn(screen, layout, "Goblin", new Vector2Int(10, 5), null, null);
			string parley = screen.AddDialog();
			ExampleThings.Need(parley != null);
			NodePlace line = new NodePlace(parley, 0);
			draft.SetAt(EncounterScreen.NodePath(line).Child("who"), new JSONString("chief"));
			draft.SetAt(EncounterScreen.NodePath(line).Child("text"), draft.NewLine("D", StudioText.Get("examples.fight_parley.line")));
			NodePlace never = screen.AddNode(parley, line, "Response");
			ExampleThings.Need(never != null);
			draft.SetAt(EncounterScreen.NodePath(never).Child("text"), draft.NewLine("R", StudioText.Get("examples.fight_parley.never")));
			NodePlace pay = screen.AddNode(parley, line, "Response");
			ExampleThings.Need(pay != null);
			draft.SetAt(EncounterScreen.NodePath(pay).Child("text"), draft.NewLine("R", StudioText.Get("examples.fight_parley.pay")));
			ExampleThings.Need(screen.AddStep(EncounterScreen.NodePath(pay).Child("onChoose").Child("steps"), "win"));
			ExampleThings.Need(screen.AddEvent("roundStart") && screen.AddStep(new StepPath("events", 0, "steps"), "dialog"));
		}

		private static void MakeSecondRoom(string root, string id, string place, BoardLayout layout)
		{
			EncounterScreen screen = new EncounterScreen(EncounterDraft.On(root, id, place));
			ExampleThings.Need(screen.SetWalkIn(true));
			Spawn(screen, layout, "OrcWarrior", new Vector2Int(9, 4), null, null);
			Spawn(screen, layout, "Goblin", new Vector2Int(10, 5), null, null);
			ExampleThings.Saved(screen.Save());
			Fresh(root, id);
		}

		private static void MakeRooms(string root, string id, string place, BoardLayout layout, string second)
		{
			EncounterScreen screen = new EncounterScreen(EncounterDraft.On(root, id, place));
			Spawn(screen, layout, "Goblin", new Vector2Int(9, 3), null, null);
			Spawn(screen, layout, "Goblin", new Vector2Int(9, 5), null, null);
			ExampleThings.Need(screen.AddRoom(second));
			screen.SetMusic(Music);
			ExampleThings.Saved(screen.Save());
			Fresh(root, id);
		}

		/// <summary>Keeps a fight as saved on its screen, read again from its file (the making's steps no longer in its Undo).</summary>
		private static void Fresh(string root, string id)
		{
			new EncounterScreen(EncounterDraft.Open(root, id, false));
		}

		/// <summary>Adds a unit of the game's by the screen's code, put on a hex of the place, with a name for steps and an arrival ("round", "held") when given.</summary>
		private static void Spawn(EncounterScreen screen, BoardLayout layout, string unit, Vector2Int hex, string role, string arrival)
		{
			EncounterDraft draft = screen.Draft;
			ExampleThings.Need(screen.AddSpawn(unit));
			int index = draft.List("spawns").Count - 1;
			Vector2 at = layout.CentreOf(hex);
			JSONNode spawn = FightWords.With(draft.List("spawns")[index], "position", FightWords.Point(at.x, at.y));
			if (role != null)
			{
				spawn = FightWords.With(spawn, "role", new JSONString(role));
			}
			if (arrival != null)
			{
				spawn = FightWords.WithArrival(spawn, arrival);
			}
			draft.SetAt(new StepPath("spawns", index), spawn);
		}

		/// <summary>A thing made under a numbered name (stem1) given the stem as its name when it can be; the name it has.</summary>
		private static string Named(string made, string wanted, Func<string, string, string> rename)
		{
			return made != null && rename(made, wanted) == null ? wanted : made;
		}

		/// <summary>A place's hexes as the game's builder lays them out (ModBoards.Build, BoardLayout.Of), its draft as it is now.</summary>
		public static BoardLayout LayoutOf(BattlefieldDraft draft)
		{
			List<string> left = new List<string>();
			GameObject built = ModBoards.Build(draft.Spec(), draft.Id, BoardScenery.Pictures(draft.FolderPath, draft.ModRoot, false), left.Add);
			try
			{
				EncounterTemplate template = built == null ? null : built.GetComponent<EncounterTemplate>();
				if (template == null)
				{
					throw new ArgumentException(StudioText.Get("examples.problem.place", ("place", draft.Id)));
				}
				return BoardLayout.Of(template);
			}
			finally
			{
				if (built != null)
				{
					UnityEngine.Object.DestroyImmediate(built);
				}
			}
		}
	}
}
