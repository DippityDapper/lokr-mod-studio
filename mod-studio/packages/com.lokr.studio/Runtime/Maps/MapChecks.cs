using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.View.Map;

namespace Lokr.Studio.Maps
{
	/// <summary>One thing a check found in a map, in the game's own words: an error (the game can't build the map, or a run on it can't work) or a warning, with the adventure it is about (or null for the map itself).</summary>
	public sealed class MapProblem
	{
		public bool Error;

		public string Text;

		public string Adventure;

		/// <summary>The piece of scenery it is about (its id), or null.</summary>
		public string Piece;

		/// <summary>The game's own words about the piece (without naming it), or null.</summary>
		public string Raw;
	}

	/// <summary>A map checked in Mod Studio by the game's own code, never a copy of its rules: what stops the game's builder (ModMaps.Build: no nodes, two of one id, a road to a node that isn't there, a bad camera box, its art missing or not a picture; ModMaps.MapProblems: a plain surface with art, its roads' and zoom's settings; a road picture that isn't there), settings its builder doesn't read (ModMaps.Keys), music naming no track (ModMaps.MusicProblem, a track of the mod's own aside), its scenery (ModMaps.Check and ModScenery.Problems: each piece the game would leave out and why, a picture found as the game finds one), and, for each of the mod's adventures on the map, what the game's adventure rules find that comes from the map (AdventureRules: assigner nodes not on it, the start and boss nodes, a node with no road forward, the boss out of reach).</summary>
	public static class MapChecks
	{
		/// <summary>What the checks find in a map as it is now, errors first; the adventures on it as MapAdventures read them.</summary>
		public static List<MapProblem> Of(MapDraft draft, IEnumerable<MapAdventure> adventures)
		{
			List<MapProblem> found = new List<MapProblem>();
			MapDraft.Built built = draft.Build();
			if (built.Problem != null)
			{
				found.Add(new MapProblem { Error = true, Text = StudioText.Get("map.check.not_built", ("why", built.Problem)) });
			}
			foreach (KeyValuePair<string, string> other in draft.Map.others)
			{
				found.Add(new MapProblem { Text = StudioText.Get("map.check.unknown_key", ("key", other.Key), ("keys", string.Join(", ", ModMaps.Keys))) });
			}
			foreach (string problem in ModMaps.MapProblems(draft.Map.Json()))
			{
				found.Add(new MapProblem { Error = true, Text = problem });
			}
			if (draft.RoadsPicture != null && !new MapPictures(draft).Exists(draft.RoadsPicture, false))
			{
				found.Add(new MapProblem { Error = true, Text = StudioText.Get("map.check.road_picture", ("picture", draft.RoadsPicture)) });
			}
			found.AddRange(SceneryProblems(draft, null));
			if (draft.Map.music != null && OwnTrack(draft.ModRoot, draft.Map.music) == null)
			{
				string music = ModMaps.MusicProblem(draft.Map.Json());
				if (music != null)
				{
					found.Add(new MapProblem { Text = music });
				}
			}
			if (built.Graph != null)
			{
				foreach (MapAdventure adventure in adventures ?? Enumerable.Empty<MapAdventure>())
				{
					foreach (AdventureRules.Problem problem in adventure.MapProblems(built.Graph))
					{
						found.Add(new MapProblem { Error = problem.serious, Text = StudioText.Get("map.check.adventure", ("problem", problem.text), ("file", problem.file)), Adventure = adventure.Id });
					}
				}
			}
			return found.OrderBy(f => f.Error ? 0 : 1).ToList();
		}

		private static readonly Regex PieceLine = new Regex(@"^scenery\[(\d+)\](?: \((.*?)\))?: (.*)$", RegexOptions.Singleline);

		/// <summary>What the game finds in a map's scenery and groups (ModScenery.Problems: a piece the game would leave out, and why), each said about its piece (its id, the "scenery[i] (id): " taken off), a picture found as the game finds one (pictures, else the draft's own, MapPictures).</summary>
		public static List<MapProblem> SceneryProblems(MapDraft draft, MapPictures pictures)
		{
			MapPictures found = pictures ?? new MapPictures(draft);
			List<MapProblem> lines = new List<MapProblem>();
			List<JSONNode> pieces = draft.Map.scenery != null && draft.Map.scenery.IsArray ? draft.Map.scenery.Children.ToList() : new List<JSONNode>();
			foreach (string problem in ModScenery.Problems(draft.Map.Json(), found.PieceProblem))
			{
				Match line = PieceLine.Match(problem);
				if (!line.Success)
				{
					lines.Add(new MapProblem { Error = true, Text = problem });
					continue;
				}
				int index = int.Parse(line.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
				string id = line.Groups[2].Success && line.Groups[2].Value.Length > 0 ? line.Groups[2].Value : null;
				if (id == null && index < pieces.Count && pieces[index].IsObject && pieces[index].HasKey("id"))
				{
					id = pieces[index]["id"].Value;
				}
				lines.Add(new MapProblem { Error = true, Piece = id, Raw = line.Groups[3].Value, Text = id != null ? StudioText.Get("map.check.piece", ("piece", id), ("problem", line.Groups[3].Value)) : problem });
			}
			return lines;
		}

		/// <summary>A track of the mod's own by name (music/&lt;name&gt;.ogg or .wav, or under assets/music/, as the game finds one), or null.</summary>
		public static string OwnTrack(string modRoot, string name)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(name))
			{
				return null;
			}
			IEnumerable<string> folders = Ironhide.Legends.Model.Content.ModFolders.In(modRoot, "music").Concat(Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Path.Combine(Ironhide.Legends.Model.Content.ModFolders.Assets, "music")));
			foreach (string folder in folders)
			{
				string file = Directory.GetFiles(folder).FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase) && Adventures.AtlasDraft.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
				if (file != null)
				{
					return file;
				}
			}
			return null;
		}
	}
}
