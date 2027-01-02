using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using Lokr.Studio.Maps;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>The Examples of a map, an adventure and an atlas, offered where New map…, New adventure… and New atlas… start one, each saved at once with the screens' own drafts and noted (ExampleRecords): the Example map, the archived kit's parchment map (three nodes, start, a camp and the boss, left to right on the tutorial map's pieces, two winding roads with no stops, its art painted from Kenney's CC0 drawings with the roads inked along the curves the game's builder makes, and scenery of its own drawn for Mod Studio: a windmill whose sails turn, clicked five times for an achievement, and a crow flying a path); the Example adventure on it (the mod's Example map, made when it has none), game quests only: nothing at the start, a fight drawn from a few of the game's at the camp, the game's KrumThrone at the boss; and the Example atlas, the kit's isles (Kenney's sea, sand and palms) with two empty polaroids (none of the game's looks), the Example adventure (made when the mod has none) and a second adventure of the mod's own on the same map with harder fights, unlocked by winning the first, each drawn with a picture of its own (a camp inked on parchment, hills under a sky) sized to its isle, and how far players zoom set.</summary>
	public static class ExampleAdventures
	{
		/// <summary>The Example map's key (ExampleRecords, the words examples.map.*).</summary>
		public const string MapKey = "map";

		/// <summary>The Example adventure's key.</summary>
		public const string AdventureKey = "adventure";

		/// <summary>The key the Example atlas's second adventure is noted under.</summary>
		public const string FarKey = "adventure_far";

		/// <summary>The Example atlas's key.</summary>
		public const string AtlasKey = "atlas";

		/// <summary>The Example map, as an Example.</summary>
		public static readonly StudioExample MapExample = new StudioExample { Key = MapKey, Kind = ExampleKind.Map };

		/// <summary>The Example adventure, as an Example.</summary>
		public static readonly StudioExample AdventureExample = new StudioExample { Key = AdventureKey, Kind = ExampleKind.Adventure };

		/// <summary>The Example atlas, as an Example.</summary>
		public static readonly StudioExample AtlasExample = new StudioExample { Key = AtlasKey, Kind = ExampleKind.Atlas };

		/// <summary>The shipped map whose pieces the Example map builds on (its node and road objects, music and layering; its art replaced).</summary>
		public const string Base = "MapTutorial";

		/// <summary>The name an Example map made for an Example adventure gets (numbered when taken).</summary>
		public const string MapName = "TrailMap";

		/// <summary>The Example map's first node, where runs start.</summary>
		public const string StartNode = "start";

		/// <summary>The Example map's middle node.</summary>
		public const string CampNode = "camp";

		/// <summary>The Example map's last node, the boss's.</summary>
		public const string BossNode = "boss";

		/// <summary>The Example map's art's width in pixels (200 to a unit over the tutorial map's art, sharp under the game's map camera).</summary>
		public const int ArtWidth = 3840;

		/// <summary>The Example map's art's height in pixels.</summary>
		public const int ArtHeight = 2160;

		/// <summary>How many points of a road's curve each stretch between two of its points is inked with.</summary>
		public const int CurveSteps = 40;

		/// <summary>The game's quest at the Example adventure's boss: the forest's boss fight.</summary>
		public const string BossQuest = "KrumThrone";

		/// <summary>The quest group the Example adventure's camp draws from.</summary>
		public const string CampGroup = "camp-fights";

		/// <summary>The game's fights the Example adventure's camp draws from (easy forest fights that need no map of their own).</summary>
		public static readonly IReadOnlyList<string> CampQuests = new[] { "WolfRoad", "GoblinPillagers", "OrcAmbush", "PondFarm" };

		/// <summary>The game's fights the Example atlas's second adventure's camp draws from (harder forest fights).</summary>
		public static readonly IReadOnlyList<string> FarCampQuests = new[] { "SpiderWoods", "WolfAlpha", "CreekTrail", "PumpkinPatch" };

		/// <summary>The Example map's nodes, left to right, and where they are on the map.</summary>
		public static readonly IReadOnlyList<(string id, Vector2 at)> Nodes = new[] { (StartNode, new Vector2(-15.5f, -1.2f)), (CampNode, new Vector2(-8.6f, 0.8f)), (BossNode, new Vector2(-1.5f, -0.3f)) };

		/// <summary>The bends of its roads between each two nodes, in order.</summary>
		private static readonly Vector2[][] Bends = { new[] { new Vector2(-12.2f, -0.9f), new Vector2(-10.4f, 0.9f) }, new[] { new Vector2(-6.4f, 0.2f), new Vector2(-4f, -0.8f) } };

		/// <summary>Its scenery: Kenney's ink drawings (the art's map/), where each stands on the map and how tall, in the map's units, clear of its roads and nodes.</summary>
		public static readonly IReadOnlyList<(string image, Vector2 at, float size)> Scenery = new[]
		{
			("rocksMountain", new Vector2(-12.4f, 3.5f), 1.4f), ("rocksTall", new Vector2(-10.9f, 3.9f), 1.1f), ("rocksMountain", new Vector2(-4.6f, 3.7f), 1.3f), ("rocksTall", new Vector2(-3.6f, 3.6f), 1f),
			("treePines", new Vector2(-14.2f, -3.7f), 1.2f), ("treePineLarge", new Vector2(-12.9f, -4.2f), 1f), ("treePines", new Vector2(-6.6f, -3.4f), 1.2f), ("treePineLarge", new Vector2(-5.3f, -3.9f), 1f), ("treePines", new Vector2(-0.4f, -3.3f), 1.1f),
			("lake", new Vector2(-9.9f, -2.9f), 1.3f), ("houses", new Vector2(-14.3f, 1.9f), 1f), ("tent", new Vector2(-9.9f, 2.3f), 0.9f), ("campfire", new Vector2(-7.8f, 2.1f), 1.1f), ("castle", new Vector2(-1.7f, 2f), 1.3f)
		};

		/// <summary>The Example atlas's camera box, in the atlas's units.</summary>
		public static readonly Rect AtlasBounds = Rect.MinMaxRect(-6f, -2.6f, 6f, 2.6f);

		/// <summary>Where the Example atlas's first polaroid is (on the big isle).</summary>
		public static readonly Vector2 FirstPolaroid = new Vector2(-2.46f, 0f);

		/// <summary>Where its second polaroid is (on a small isle).</summary>
		public static readonly Vector2 SecondPolaroid = new Vector2(2.62f, -0.86f);

		/// <summary>The Example atlas's first polaroid's size (on the big isle).</summary>
		public const float FirstScale = 1.2f;

		/// <summary>Its second polaroid's size (on a smaller isle).</summary>
		public const float SecondScale = 0.9f;

		/// <summary>How far players zoom on the Example atlas: [nearest, farthest], the view's heights in the atlas's units (the farthest the box's height).</summary>
		public static readonly float[] AtlasZoom = { 2.4f, 5.2f };

		/// <summary>The Example map's map.json: its base, its nodes, its two roads with their bends and no stops (its art added when it is made).</summary>
		public static MapSpec Spec()
		{
			MapSpec spec = new MapSpec { baseMap = Base };
			foreach ((string id, Vector2 at) in Nodes)
			{
				spec.nodes.Add(new MapSpec.Node { id = id, position = at });
			}
			for (int i = 0; i + 1 < Nodes.Count; i++)
			{
				List<Vector2> points = new[] { Nodes[i].at }.Concat(Bends[i]).Concat(new[] { Nodes[i + 1].at }).ToList();
				spec.connections.Add(new MapSpec.Road { from = Nodes[i].id, to = Nodes[i + 1].id, points = points, intermediates = new List<float>() });
			}
			return spec;
		}

		/// <summary>Starts making the Example map in a mod under a name (a new map's: MapDraft's rules); run its Steps (Run).</summary>
		public static ExampleMaking Map(string modRoot, string name)
		{
			ExampleMaking making = Making(modRoot, MapExample);
			making.Steps = StudioExamples.Guarded(making, MapSteps(making, (name ?? "").Trim()));
			return making;
		}

		/// <summary>Starts making the Example adventure in a mod under an id and an English name, on the mod's Example map (made when it has none or it lost a node); run its Steps (Run).</summary>
		public static ExampleMaking Adventure(string modRoot, string id, string name)
		{
			ExampleMaking making = Making(modRoot, AdventureExample);
			making.Steps = StudioExamples.Guarded(making, AdventureSteps(making, (id ?? "").Trim(), name));
			return making;
		}

		/// <summary>Starts making the Example atlas in a mod under an id and an English name, with its two adventures (the mod's Example adventure, made when it has none, and a second made); run its Steps (Run).</summary>
		public static ExampleMaking Atlas(string modRoot, string id, string name)
		{
			ExampleMaking making = Making(modRoot, AtlasExample);
			making.Steps = StudioExamples.Guarded(making, AtlasSteps(making, (id ?? "").Trim(), name));
			return making;
		}

		/// <summary>Runs a making to its end, then done: in Play a step a frame on the app; outside it (tests) at once.</summary>
		public static void Run(StudioApp app, ExampleMaking making, Action<ExampleMaking> done)
		{
			if (Application.isPlaying && app != null)
			{
				app.StartCoroutine(Frames(making, done));
				return;
			}
			making.RunAll();
			done?.Invoke(making);
		}

		/// <summary>The first free name of a new map of the stem's (stem, stem2, ...).</summary>
		public static string FreeMapName(string modRoot, string stem = MapName)
		{
			string name = stem;
			for (int n = 2; NewMapDialog.Problem(modRoot, name) != null && n < 1000; n++)
			{
				name = stem + n;
			}
			return name;
		}

		/// <summary>The first free id and name of a new adventure from a usual name (numbered 2, 3, ... when the mod has it or the game has its id).</summary>
		public static (string id, string name) FreeAdventure(string modRoot, string usual)
		{
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = AdventureFiles.IdFrom(name);
				if (AdventureFiles.IdProblem(modRoot, id) == null && AdventureScreen.Kept(modRoot, id) == null)
				{
					return (id, name);
				}
				name = usual + " " + n;
			}
			return (AdventureFiles.IdFrom(name), name);
		}

		/// <summary>The first free id and name of a new atlas from a usual name (numbered 2, 3, ... when the mod has it).</summary>
		public static (string id, string name) FreeAtlas(string modRoot, string usual)
		{
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = AtlasFiles.IdFrom(name);
				if (AtlasFiles.IdProblem(modRoot, id) == null && AtlasScreen.Kept(modRoot, id) == null)
				{
					return (id, name);
				}
				name = usual + " " + n;
			}
			return (AtlasFiles.IdFrom(name), name);
		}

		/// <summary>Where the Example map's art lies on the map and its roads' curves, as the game's builder makes them (ModMaps.Build of the map with art of the same shape; each road's curve the game's own Spline2D, CurveSteps points a stretch), in the map's units; throws ArgumentException when the game can't build it.</summary>
		public static (Rect area, List<List<Vector2>> roads) Measure(MapSpec spec, string name)
		{
			GameBundles.Ensure();
			Texture2D shape = new Texture2D(16, 9, TextureFormat.RGBA32, false);
			GameObject built = null;
			try
			{
				Ironhide.IronJSON.JSONNode json = spec.Json();
				json["background"] = "shape";
				built = ModMaps.Build(json, name, _ => MapLooks.SpriteOf(shape));
				MapContentData data = built.GetComponent<MapContentData>();
				Rect area = ModMaps.CameraArea(data) ?? throw new ArgumentException(StudioText.Get("examples.problem.map_box", ("map", Base)));
				List<List<Vector2>> roads = data.GetComponentsInChildren<MapNodeConnectionComponent>(true).Select(c => Curve(built.transform, c)).ToList();
				return (area, roads);
			}
			catch (FormatException exception)
			{
				throw new ArgumentException(exception.Message);
			}
			finally
			{
				if (built != null)
				{
					UnityEngine.Object.DestroyImmediate(built);
				}
				UnityEngine.Object.DestroyImmediate(shape);
			}
		}

		private static List<Vector2> Curve(Transform root, MapNodeConnectionComponent connection)
		{
			Spline2DComponent spline = connection.GetComponent<Spline2DComponent>();
			Vector2 offset = root.InverseTransformPoint(connection.transform.position);
			int steps = Mathf.Max(1, (spline.IsClosed ? spline.Count : spline.Count - 1) * CurveSteps);
			return Enumerable.Range(0, steps + 1).Select(i => offset + spline.Interpolate(i / (float)steps)).ToList();
		}

		private static ExampleMaking Making(string modRoot, StudioExample example)
		{
			return new ExampleMaking { ModRoot = System.IO.Path.GetFullPath(modRoot).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar), Example = example };
		}

		private static IEnumerator Frames(ExampleMaking making, Action<ExampleMaking> done)
		{
			while (making.Steps.MoveNext())
			{
				yield return null;
			}
			done?.Invoke(making);
		}

		private static IEnumerator MapSteps(ExampleMaking making, string name)
		{
			IEnumerator map = MakeMap(making.ModRoot, name);
			while (map.MoveNext())
			{
				yield return null;
			}
			making.Map = name;
			ExampleRecords.Add(making.ModRoot, MapKey, (ExampleKind.Map, name));
		}

		/// <summary>The Example map made and saved under a name: measured by the game's builder, its art painted, its scenery added (ExampleThings.AddScenery: the windmill clicked for the mod's Example achievement, made when it has none, and a crow on a path), then written by the map screen's draft (map.json, the art as a PNG and the pieces' frames in its folder).</summary>
		private static IEnumerator MakeMap(string root, string name)
		{
			string why = NewMapDialog.Problem(root, name);
			if (why != null)
			{
				throw new ArgumentException(StudioText.Sentence(why));
			}
			MapSpec spec = Spec();
			(Rect area, List<List<Vector2>> roads) = Measure(spec, name);
			yield return null;
			ExampleMapPainter painter = new ExampleMapPainter(ArtWidth, ArtHeight, area, roads, Scenery);
			IEnumerator paint = painter.Steps();
			while (paint.MoveNext())
			{
				yield return null;
			}
			MapDraft draft = MapDraft.OfText(root, name, spec.Write());
			draft.SetArt(painter.Art, 0f);
			yield return null;
			ExampleThings.AddScenery(draft, ExampleThings.EnsureAchievement(root));
			yield return null;
			WorkbenchSession.FilesWritten(root, draft.Save());
		}

		/// <summary>The mod's Example map to put an Example adventure on: the one made last while it is still there with its start, camp and boss, else one made now (its name given to the making).</summary>
		private static IEnumerator EnsureMap(ExampleMaking making, Action<string> found)
		{
			string root = making.ModRoot;
			string kept = ExampleRecords.Kept(root, MapKey, ExampleKind.Map);
			if (kept != null && HasNodes(root, kept))
			{
				found(kept);
				yield break;
			}
			string name = FreeMapName(root);
			IEnumerator map = MakeMap(root, name);
			while (map.MoveNext())
			{
				yield return null;
			}
			making.Map = name;
			ExampleRecords.Add(root, MapKey, (ExampleKind.Map, name));
			found(name);
		}

		/// <summary>The mod's Example adventure to put an Example quest in: the one made last while it is still there on a map with the start, camp and boss, else one made now (on the mod's Example map, made when it has none); its id given to found.</summary>
		internal static IEnumerator EnsureAdventure(ExampleMaking making, Action<string> found)
		{
			string root = making.ModRoot;
			string kept = ExampleRecords.Kept(root, AdventureKey, ExampleKind.Adventure);
			string keptMap = kept == null ? null : MapOf(root, kept);
			if (keptMap != null && HasNodes(root, keptMap))
			{
				found(kept);
				yield break;
			}
			string map = null;
			IEnumerator ensure = EnsureMap(making, m => map = m);
			while (ensure.MoveNext())
			{
				yield return null;
			}
			(string id, string name) = FreeAdventure(root, StudioText.Get("examples.adventure.name"));
			string made = MakeAdventure(root, id, name, map, CampQuests, StudioText.Get("examples.adventure.brief"));
			ExampleRecords.Add(root, AdventureKey, (ExampleKind.Adventure, made));
			making.Adventure = made;
			found(made);
		}

		private static bool HasNodes(string root, string map)
		{
			try
			{
				MapDraft draft = MapDraft.Open(root, map);
				return Nodes.All(n => draft.Map.NodeOf(n.id) != null);
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return false;
			}
		}

		private static IEnumerator AdventureSteps(ExampleMaking making, string id, string name)
		{
			string why = AdventureFiles.IdProblem(making.ModRoot, id);
			if (why != null || AdventureScreen.Kept(making.ModRoot, id) != null)
			{
				throw new ArgumentException(StudioText.Sentence(AdventureIdWords(why)));
			}
			string map = null;
			IEnumerator ensure = EnsureMap(making, m => map = m);
			while (ensure.MoveNext())
			{
				yield return null;
			}
			making.Adventure = MakeAdventure(making.ModRoot, id, name, map, CampQuests, StudioText.Get("examples.adventure.brief"));
			ExampleRecords.Add(making.ModRoot, AdventureKey, (ExampleKind.Adventure, id));
		}

		/// <summary>An Example adventure made and saved by the adventure screen's draft: unlocked after the tutorial, on a map, nothing at its start (the game's default quest, which plays nothing), a fight drawn from the game's quests given at its camp, KrumThrone at its boss, its brief's title and text in the mod's English; its id.</summary>
		private static string MakeAdventure(string root, string id, string name, string map, IEnumerable<string> camp, string brief)
		{
			AdventureDraft draft = AdventureDraft.Empty(root, id, map, StartNode, BossNode, BossQuest, name);
			draft.RenameGroup(AdventureDraft.FirstGroup, CampGroup);
			draft.SetGroupQuests(CampGroup, camp);
			draft.SetNodeForced(StartNode, AdventureDraft.GameDefaultQuest);
			draft.AddNode(CampNode, CampGroup);
			draft.SetText(draft.DescriptionKey, TextLanguages.English, brief);
			WorkbenchSession.FilesWritten(root, draft.Save());
			return id;
		}

		private static IEnumerator AtlasSteps(ExampleMaking making, string id, string name)
		{
			string root = making.ModRoot;
			string why = AtlasFiles.IdProblem(root, id);
			if (why != null || AtlasScreen.Kept(root, id) != null)
			{
				throw new ArgumentException(StudioText.Sentence(AtlasIdWords(why)));
			}
			string first = ExampleRecords.Kept(root, AdventureKey, ExampleKind.Adventure);
			string map = first == null ? null : MapOf(root, first);
			if (first == null || map == null)
			{
				IEnumerator ensure = EnsureMap(making, m => map = m);
				while (ensure.MoveNext())
				{
					yield return null;
				}
				(string trailId, string trailName) = FreeAdventure(root, StudioText.Get("examples.adventure.name"));
				first = MakeAdventure(root, trailId, trailName, map, CampQuests, StudioText.Get("examples.adventure.brief"));
				ExampleRecords.Add(root, AdventureKey, (ExampleKind.Adventure, first));
			}
			(string farId, string farName) = FreeAdventure(root, StudioText.Get("examples.adventure_far.name"));
			string far = MakeAdventure(root, farId, farName, map, FarCampQuests, StudioText.Get("examples.adventure_far.brief"));
			ExampleRecords.Add(root, FarKey, (ExampleKind.Adventure, far));
			making.Adventure = first;
			yield return null;
			AtlasDraft atlas = AtlasDraft.New(root, id, false, name);
			atlas.SetArt(ExamplePainting.Isles(), 0f);
			atlas.Add(first, FirstPolaroid);
			atlas.Add(far, SecondPolaroid);
			atlas.SetPicture(first, PolaroidPicture.Art, ExamplePainting.CampCard());
			atlas.SetPicture(far, PolaroidPicture.Art, ExamplePainting.Card());
			atlas.SetScale(first, FirstScale);
			atlas.SetScale(far, SecondScale);
			atlas.SetUnlockedBy(far, first);
			atlas.SetBounds(AtlasBounds);
			atlas.SetZoom(AtlasZoom);
			yield return null;
			WorkbenchSession.FilesWritten(root, atlas.Save());
			making.Atlas = id;
			ExampleRecords.Add(root, AtlasKey, (ExampleKind.Atlas, id));
		}

		private static string AdventureIdWords(string key)
		{
			switch (key)
			{
				case "adventure.new.id_empty": return StudioText.Get("adventure.new.id_empty");
				case "adventure.new.id_letters": return StudioText.Get("adventure.new.id_letters");
				case "adventure.new.id_game": return StudioText.Get("adventure.new.id_game");
				default: return StudioText.Get("adventure.new.id_taken");
			}
		}

		private static string AtlasIdWords(string key)
		{
			switch (key)
			{
				case "atlas.new.id_empty": return StudioText.Get("atlas.new.id_empty");
				case "atlas.new.id_letters": return StudioText.Get("atlas.new.id_letters");
				case "atlas.new.id_main": return StudioText.Get("atlas.new.id_main");
				default: return StudioText.Get("atlas.new.id_taken");
			}
		}

		private static string MapOf(string root, string adventure)
		{
			try
			{
				return AdventureDraft.Open(root, adventure).Map;
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return null;
			}
		}
	}
}
