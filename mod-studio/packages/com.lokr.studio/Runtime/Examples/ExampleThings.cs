using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Achievements;
using Lokr.Studio.Items;
using Lokr.Studio.Maps;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>The Examples of the map's own things, offered where New marker…, New comic…, New item…, New loot table… and New achievement… start one, each made and saved at once by its own screen's code from pictures drawn for Mod Studio (ExampleArt's scenery/, markers-and-comics/, items/) copied into the mod's sources: a camp marker that burns after a won fight, a comic of two pages with two panels over the second, lantern oil (an animated icon, working like the game's potion, its price), a store's shelves selling it with two of the game's items, the miller (an animated star, earned by turning the Example map's windmill five times), and the spawnable cart the Example quest puts on the map; the Example map's scenery (its windmill, clicked, and a crow flying a path) is added here too.</summary>
	public static class ExampleThings
	{
		/// <summary>The Example marker's key.</summary>
		public const string MarkerKey = "marker";

		/// <summary>The Example comic's key.</summary>
		public const string ComicKey = "comic";

		/// <summary>The Example item's key.</summary>
		public const string ItemKey = "item";

		/// <summary>The Example loot table's key (a store's shelves).</summary>
		public const string LootKey = "loot";

		/// <summary>The Example achievement's key.</summary>
		public const string AchievementKey = "achievement";

		/// <summary>The key the Example quest's spawnable cart is noted under.</summary>
		public const string CartKey = "cart";

		/// <summary>The Example marker, as an Example.</summary>
		public static readonly StudioExample MarkerExample = new StudioExample { Key = MarkerKey, Kind = ExampleKind.Marker };

		/// <summary>The Example comic, as an Example.</summary>
		public static readonly StudioExample ComicExample = new StudioExample { Key = ComicKey, Kind = ExampleKind.Comic };

		/// <summary>The Example item, as an Example.</summary>
		public static readonly StudioExample ItemExample = new StudioExample { Key = ItemKey, Kind = ExampleKind.Item };

		/// <summary>The Example loot table, as an Example.</summary>
		public static readonly StudioExample LootExample = new StudioExample { Key = LootKey, Kind = ExampleKind.Loot };

		/// <summary>The Example achievement, as an Example.</summary>
		public static readonly StudioExample AchievementExample = new StudioExample { Key = AchievementKey, Kind = ExampleKind.Achievement };

		/// <summary>The game's item the Example item works like (its behaviour and numbers' names).</summary>
		public const string ItemLike = "healthPotion";

		/// <summary>The Example item's price in gold.</summary>
		public const int ItemPrice = 30;

		/// <summary>The game's items the Example store sells beside the Example item, with their slots on its shelves.</summary>
		public static readonly IReadOnlyList<(string id, int slots)> StoreItems = new[] { ("healthPotion", 3), ("torch", 1) };

		/// <summary>How many times the Example map's windmill is turned for the miller.</summary>
		public const int MillTurns = 5;

		/// <summary>Where the Example map's windmill stands (its feet, in the map's units, clear of its roads and drawings).</summary>
		public static readonly Vector2 MillAt = new Vector2(-5.3f, 1.0f);

		/// <summary>The Example map's windmill's size.</summary>
		public const float MillScale = 2.5f;

		/// <summary>The Example map's crow's path over the map's top, in the map's units.</summary>
		public static readonly Vector2[] CrowPath = { new Vector2(-14.5f, 4.3f), new Vector2(-9.5f, 4.8f), new Vector2(-4f, 4.4f) };

		/// <summary>The Example map's crow's speed, map units a second.</summary>
		public const float CrowSpeed = 2f;

		/// <summary>Starts making the Example marker under a name (a new marker's: NewMarkerDialog's rules); run its Steps (ExampleAdventures.Run).</summary>
		public static ExampleMaking Marker(string modRoot, string name)
		{
			ExampleMaking making = Making(modRoot, MarkerExample);
			making.Steps = StudioExamples.Guarded(making, Once(() => making.Made = MakeMarker(making.ModRoot, (name ?? "").Trim())));
			return making;
		}

		/// <summary>Starts making the Example comic under a name; run its Steps.</summary>
		public static ExampleMaking Comic(string modRoot, string name)
		{
			ExampleMaking making = Making(modRoot, ComicExample);
			making.Steps = StudioExamples.Guarded(making, Once(() => making.Made = MakeComic(making.ModRoot, (name ?? "").Trim())));
			return making;
		}

		/// <summary>Starts making the Example item under an English name and an id; run its Steps.</summary>
		public static ExampleMaking Item(string modRoot, string name, string id)
		{
			ExampleMaking making = Making(modRoot, ItemExample);
			making.Steps = StudioExamples.Guarded(making, Once(() => making.Made = MakeItem(making.ModRoot, name, (id ?? "").Trim())));
			return making;
		}

		/// <summary>Starts making the Example loot table (a store's shelves selling the mod's Example item, made when it has none) under an id; run its Steps.</summary>
		public static ExampleMaking Loot(string modRoot, string id)
		{
			ExampleMaking making = Making(modRoot, LootExample);
			making.Steps = StudioExamples.Guarded(making, Once(() => making.Made = MakeLoot(making.ModRoot, (id ?? "").Trim())));
			return making;
		}

		/// <summary>Starts making the Example achievement under an English name and an id; run its Steps.</summary>
		public static ExampleMaking Achievement(string modRoot, string name, string id)
		{
			ExampleMaking making = Making(modRoot, AchievementExample);
			making.Steps = StudioExamples.Guarded(making, Once(() => making.Made = MakeAchievement(making.ModRoot, name, (id ?? "").Trim())));
			return making;
		}

		/// <summary>The first free name of a new marker, comic or piece from a stem (stem, stem2, ...).</summary>
		public static string FreeScenarioName(string modRoot, string stem)
		{
			string name = stem;
			for (int n = 2; NewMarkerDialog.Problem(modRoot, name) != null && n < 1000; n++)
			{
				name = stem + n;
			}
			return name;
		}

		/// <summary>The first free name and id of a new item from a usual name (numbered 2, 3, ... when taken).</summary>
		public static (string name, string id) FreeItem(string modRoot, string usual)
		{
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = ItemFiles.IdFrom(name, "myItem");
				if (ItemFiles.ItemIdProblem(modRoot, id) == null && !ItemScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id))
				{
					return (name, id);
				}
				name = usual + " " + n;
			}
			return (name, ItemFiles.IdFrom(name, "myItem"));
		}

		/// <summary>The first free id of a new loot table from a stem (stem, stem2, ...).</summary>
		public static string FreeTable(string modRoot, string stem)
		{
			string id = stem;
			for (int n = 2; (ItemFiles.TableIdProblem(modRoot, id) != null || LootScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id)) && n < 1000; n++)
			{
				id = stem + n;
			}
			return id;
		}

		/// <summary>The first free name and id of a new achievement from a usual name (numbered 2, 3, ... when taken, or one of the game's).</summary>
		public static (string name, string id) FreeAchievement(string modRoot, string usual)
		{
			HashSet<string> game = GameAchievements(modRoot);
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = ItemFiles.IdFrom(name, "myAchievement");
				if (AchievementFiles.IdProblem(modRoot, id, game) == null && !AchievementScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id))
				{
					return (name, id);
				}
				name = usual + " " + n;
			}
			return (name, ItemFiles.IdFrom(name, "myAchievement"));
		}

		/// <summary>The Example marker made and saved by the marker screen: the camp's tent by default, its solved state playing the tent catching fire then showing its ashes, twice the size; its name.</summary>
		public static string MakeMarker(string root, string name)
		{
			string why = NewMarkerDialog.Problem(root, name);
			if (why != null)
			{
				throw new ArgumentException(StudioText.Sentence(why));
			}
			string art = ExampleArt.Copy(root, name, "markers-and-comics/camp.png", "markers-and-comics/camp-burning", "markers-and-comics/camp-ashes.png");
			MarkerScreen screen = new MarkerScreen(Markers.MarkerDraft.New(root, name));
			Need(screen.UseStatePicture("default", "picture", Path.Combine(art, "camp.png")) != null);
			Need(screen.AddState("solved"));
			Need(screen.UseStatePicture("solved", "into", Path.Combine(art, "camp-burning")) != null);
			Need(screen.UseStatePicture("solved", "picture", Path.Combine(art, "camp-ashes.png")) != null);
			screen.Draft.SetScale(2f);
			Saved(screen.Save());
			new MarkerScreen(Markers.MarkerDraft.Open(root, name));
			ExampleRecords.Add(root, MarkerKey, (ExampleKind.Marker, name));
			return name;
		}

		/// <summary>The Example comic made and saved by the comic screen: two pages, the second with a still panel and a lantern flickering over it; its name.</summary>
		public static string MakeComic(string root, string name)
		{
			string why = NewMarkerDialog.Problem(root, name);
			if (why != null)
			{
				throw new ArgumentException(StudioText.Sentence(why));
			}
			string art = ExampleArt.Copy(root, name, "markers-and-comics/page1.png", "markers-and-comics/page2.png", "markers-and-comics/page2-left.png", "markers-and-comics/page2-right");
			ComicScreen screen = new ComicScreen(Comics.ComicDraft.New(root, name));
			Need(screen.AddPage(Path.Combine(art, "page1.png")) != null);
			Need(screen.AddPage(Path.Combine(art, "page2.png")) != null);
			Need(screen.AddPanel(1, Path.Combine(art, "page2-left.png")) != null);
			Need(screen.AddPanel(1, Path.Combine(art, "page2-right")) != null);
			Saved(screen.Save());
			new ComicScreen(Comics.ComicDraft.Open(root, name));
			ExampleRecords.Add(root, ComicKey, (ExampleKind.Comic, name));
			return name;
		}

		/// <summary>The Example item made and saved by the item screen: lantern oil with its animated icon, working like the game's potion (two health), its price and description in English; its id.</summary>
		public static string MakeItem(string root, string name, string id)
		{
			string typed = string.IsNullOrWhiteSpace(name) ? StudioText.Get("examples.item.name") : name.Trim();
			string key = ItemFiles.ItemIdProblem(root, id);
			if (key != null || ItemScreen.KeptOf(root).Any(d => d.IsNew && d.Id == id))
			{
				throw new ArgumentException(StudioText.Sentence(StudioText.Get("examples.problem.taken", ("name", id))));
			}
			string art = ExampleArt.Copy(root, id, "items/oil");
			ItemScreen screen = new ItemScreen(ItemDraft.New(root, id, ItemLike, typed));
			Need(screen.UseIcon(Path.Combine(art, "oil")));
			ItemBehaviour like = ItemBehaviour.All.FirstOrDefault(b => b.Item.Id == ItemLike);
			if (like != null)
			{
				screen.UseBehaviour(like);
			}
			screen.Draft.SetParameter("health", 2);
			screen.Draft.SetPrice(ItemPrice);
			screen.Draft.SetText(screen.Draft.DescriptionKey, TextLanguages.English, StudioText.Get("examples.item.description"));
			Saved(screen.Save());
			new ItemScreen(ItemDraft.Open(root, id));
			ExampleRecords.Add(root, ItemKey, (ExampleKind.Item, id));
			return id;
		}

		/// <summary>The Example loot table made and saved by the loot table screen: a store's shelves (one of, four drawn) selling the mod's Example item (made when it has none) and two of the game's; its id.</summary>
		public static string MakeLoot(string root, string id)
		{
			string key = ItemFiles.TableIdProblem(root, id);
			if (key != null || LootScreen.KeptOf(root).Any(d => d.IsNew && d.Id == id))
			{
				throw new ArgumentException(StudioText.Sentence(StudioText.Get("examples.problem.taken", ("name", id))));
			}
			string item = EnsureItem(root);
			LootScreen screen = new LootScreen(LootDraft.New(root, id, true));
			foreach ((string entry, int slots) in new[] { (item, 1) }.Concat(StoreItems))
			{
				List<int> made = screen.AddEntry(new[] { 0 }, LootKinds.Item);
				Need(made != null);
				screen.Draft.Set(made, "id", new JSONString(entry));
				if (slots != 1)
				{
					screen.Draft.Set(made, "slots", new JSONNumber(slots));
				}
			}
			Saved(screen.Save());
			new LootScreen(LootDraft.Open(root, id));
			ExampleRecords.Add(root, LootKey, (ExampleKind.Loot, id));
			return id;
		}

		/// <summary>The Example achievement made and saved by the achievement screen: the miller, its animated star, its goal one, its description in English (the Example map's windmill, turned MillTurns times, earns it); its id.</summary>
		public static string MakeAchievement(string root, string name, string id)
		{
			string typed = string.IsNullOrWhiteSpace(name) ? StudioText.Get("examples.achievement.name") : name.Trim();
			if (AchievementFiles.IdProblem(root, id, GameAchievements(root)) != null || AchievementScreen.KeptOf(root).Any(d => d.IsNew && d.Id == id))
			{
				throw new ArgumentException(StudioText.Sentence(StudioText.Get("examples.problem.taken", ("name", id))));
			}
			string art = ExampleArt.Copy(root, id, "items/star");
			AchievementScreen screen = new AchievementScreen(AchievementDraft.New(root, id, typed));
			Need(screen.UseIcon(Path.Combine(art, "star")));
			screen.Draft.SetGoal(1);
			screen.Draft.SetText(screen.Draft.DescriptionKey, TextLanguages.English, StudioText.Get("examples.achievement.description", ("times", MillTurns)));
			Saved(screen.Save());
			new AchievementScreen(AchievementDraft.Open(root, id));
			ExampleRecords.Add(root, AchievementKey, (ExampleKind.Achievement, id));
			return id;
		}

		/// <summary>The mod's Example item: the one made last while it is still there, else one made now; its id.</summary>
		public static string EnsureItem(string root)
		{
			string kept = ExampleRecords.Kept(root, ItemKey, ExampleKind.Item);
			if (kept != null)
			{
				return kept;
			}
			(string name, string id) = FreeItem(root, StudioText.Get("examples.item.name"));
			return MakeItem(root, name, id);
		}

		/// <summary>The mod's Example achievement: the one made last while it is still there, else one made now; its id.</summary>
		public static string EnsureAchievement(string root)
		{
			string kept = ExampleRecords.Kept(root, AchievementKey, ExampleKind.Achievement);
			if (kept != null)
			{
				return kept;
			}
			(string name, string id) = FreeAchievement(root, StudioText.Get("examples.achievement.name"));
			return MakeAchievement(root, name, id);
		}

		/// <summary>The mod's Example marker: the one made last while it is still there, else one made now; its name.</summary>
		public static string EnsureMarker(string root)
		{
			return ExampleRecords.Kept(root, MarkerKey, ExampleKind.Marker) ?? MakeMarker(root, FreeScenarioName(root, StudioText.Get("examples.marker.name")));
		}

		/// <summary>The mod's Example loot table: the one made last while it is still there, else one made now; its id.</summary>
		public static string EnsureLoot(string root)
		{
			return ExampleRecords.Kept(root, LootKey, ExampleKind.Loot) ?? MakeLoot(root, FreeTable(root, StudioText.Get("examples.loot.name")));
		}

		/// <summary>The mod's spawnable cart (a piece.json the Example quest puts on the map): the one made last while it is still there, else one made now by the piece screen; its name.</summary>
		public static string EnsureCart(string root)
		{
			string kept = ExampleRecords.Kept(root, CartKey, ExampleKind.Piece);
			if (kept != null)
			{
				return kept;
			}
			string name = FreeScenarioName(root, StudioText.Get("examples.cart.name"));
			string art = ExampleArt.Copy(root, name, "scenery/cart.png");
			PieceScreen screen = new PieceScreen(PieceDraft.New(root, name));
			Need(screen.UsePicture(name, Path.Combine(art, "cart.png"), "cart", (p, picture) => PieceCard.Set(p, "picture", new JSONString(picture))) != null);
			screen.Draft.Host.SetPieceValue(name, "scale", MapDraft.Value(2f));
			Saved(screen.Save());
			new PieceScreen(PieceDraft.Open(root, name));
			ExampleRecords.Add(root, CartKey, (ExampleKind.Piece, name));
			return name;
		}

		/// <summary>Gives the Example map its scenery through the map's draft: the windmill whose sails turn (animated), clicked it bounces and counts, and at MillTurns gives the mod's Example achievement; a crow flapping along a path over the map's top and back. The art is copied into the mod's sources first.</summary>
		public static void AddScenery(MapDraft draft, string achievement)
		{
			string root = draft.ModRoot;
			string art = ExampleArt.Copy(root, draft.Id + "-scenery", "scenery/windmill", "scenery/crow");
			string mill = Renamed(draft, draft.AddPiece(PieceKind.Picture, MillAt, "windmill", Read(Path.Combine(art, "windmill"))), "windmill");
			draft.SetPieceValue(mill, "scale", MapDraft.Value(MillScale));
			string counter = draft.Id + "_mill";
			draft.ChangePiece(mill, p => PieceCard.Inner(p, "click", "punch", new JSONBool(true)) && PieceCard.Inner(p, "click", "counter", new JSONString(counter)) && PieceCard.Inner(p, "click", "times", new JSONNumber(MillTurns)) && PieceCard.Inner(p, "click/then", "achievement", new JSONString(achievement)));
			string crow = Renamed(draft, draft.AddPiece(PieceKind.Picture, CrowPath[0], "crow", Read(Path.Combine(art, "crow"))), "crow");
			draft.SetPieceValue(crow, "scale", MapDraft.Value(1.5f));
			Need(draft.AddPath(crow));
			for (int i = 1; i < CrowPath.Length; i++)
			{
				int point = i < 2 ? 1 : draft.AddPathPoint(crow);
				draft.BeginDrag();
				draft.MovePathPointLive(crow, point, CrowPath[i]);
			}
			draft.ChangePiece(crow, p => PieceCard.Inner(p, "path", "loop", new JSONString(ScenePieces.Back)) && PieceCard.Inner(p, "path", "face", new JSONBool(true)) && PieceCard.Inner(p, "path", "speed", MapDraft.Value(CrowSpeed)));
		}

		/// <summary>A piece just added (its id stem1) given the stem as its id when it can be; its id. Throws ArgumentException when none was added.</summary>
		public static string Renamed(MapDraft draft, string added, string wanted)
		{
			Need(added != null);
			return draft.RenamePiece(added, wanted) == null ? wanted : added;
		}

		/// <summary>A picture of the art read as the screens read the modder's; throws ArgumentException when it can't be.</summary>
		public static Adventures.AtlasArt Read(string path)
		{
			Adventures.AtlasArt art = Adventures.AtlasArt.Read(path, out string why);
			if (art == null)
			{
				throw new ArgumentException(StudioText.Get("examples.problem.no_art") + " (" + Path.GetFileName(path) + ": " + why + ")");
			}
			return art;
		}

		/// <summary>Throws ArgumentException (the art wasn't usable) when a step of a screen didn't take.</summary>
		public static void Need(bool took)
		{
			if (!took)
			{
				throw new ArgumentException(StudioText.Get("examples.problem.no_art"));
			}
		}

		/// <summary>Throws ArgumentException with why a screen couldn't save, when it couldn't.</summary>
		public static void Saved(string why)
		{
			if (why != null)
			{
				throw new ArgumentException(why);
			}
		}

		/// <summary>A making of an Example in a mod (its folder a full path).</summary>
		public static ExampleMaking Making(string modRoot, StudioExample example)
		{
			return new ExampleMaking { ModRoot = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), Example = example };
		}

		/// <summary>Steps of one: the work done at the first step.</summary>
		public static IEnumerator Once(Action work)
		{
			work();
			yield break;
		}

		private static HashSet<string> GameAchievements(string modRoot)
		{
			return AchievementFiles.GameIds(WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar)), null));
		}
	}
}
