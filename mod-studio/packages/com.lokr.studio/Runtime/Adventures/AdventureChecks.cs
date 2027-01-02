using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>An adventure checked in Mod Studio by the game's own rules, never a copy of them (AdventureRules.Check, the rules the game's content report at load and check-content use), on facts from the adventure as it is being changed: its two files as the game would read them, its map as the game builds it (MapGraphBuilder, the game's map or the mod's map.json), the quests and atlases of the mods folder's content and its images; what the facts need from the content is read once (Of) and kept while the screen is open, a map's graph once per map.</summary>
	public sealed class AdventureChecks
	{
		private readonly Dictionary<string, (MapGraph graph, string problem)> maps = new Dictionary<string, (MapGraph, string)>(StringComparer.Ordinal);

		private HashSet<string> quests;

		private AtlasConfig atlases;

		private List<MapQuestDefinition> questDefinitions;

		private AdventureChecks(StudioContent content)
		{
			Content = content;
		}

		/// <summary>The content the facts are read from.</summary>
		public StudioContent Content { get; }

		/// <summary>The checks for a mods folder's content as it is now (read when first asked for).</summary>
		public static AdventureChecks Of(StudioContent content)
		{
			return new AdventureChecks(content);
		}

		/// <summary>The ids of the content's map quests.</summary>
		public HashSet<string> Quests => quests ?? (quests = new HashSet<string>(Content.Catalogue.Quests.Select(q => q.id), StringComparer.Ordinal));

		/// <summary>The map quests as the game's metagame loads them from the content (a metagame of its own on a fresh profile, AdventureRuns.FreshMetagame; read once): what the game's draw lays a seed out from. None, with a warning, when the metagame can't be made.</summary>
		public List<MapQuestDefinition> QuestDefinitions
		{
			get
			{
				if (questDefinitions == null)
				{
					bool fileAccess = SaveGameManager.disableFileAccess;
					using (Content.Use())
					{
						try
						{
							SaveGameManager.disableFileAccess = true;
							questDefinitions = AdventureRuns.FreshMetagame().MapManager.GetAllQuestDefinitions().ToList();
						}
						catch (Exception exception) when (!(exception is OutOfMemoryException))
						{
							Debug.LogWarning("STUDIO_ADVENTURE couldn't load the quests by the game's metagame: " + exception.Message);
							questDefinitions = new List<MapQuestDefinition>();
						}
						finally
						{
							SaveGameManager.disableFileAccess = fileAccess;
						}
					}
				}
				return questDefinitions;
			}
		}

		/// <summary>The atlases as the content has them (the game's and the mods'), read by the game's reader.</summary>
		public AtlasConfig Atlases
		{
			get
			{
				if (atlases == null)
				{
					using (Content.Use())
					{
						try
						{
							atlases = AtlasConfig.Parse(ResourcesWrapper.LoadAll<TextAsset>(AtlasConfig.Folder).Select(f => (f.name, f.text)));
						}
						catch (Exception exception) when (!(exception is OutOfMemoryException))
						{
							Debug.LogWarning("STUDIO_ADVENTURE couldn't read the atlases: " + exception.Message);
							atlases = AtlasConfig.Parse(Enumerable.Empty<(string, string)>());
						}
					}
				}
				return atlases;
			}
		}

		/// <summary>A map as the game builds it from the content (kept once built), or null with why.</summary>
		public MapGraph Map(string mapPrefab, out string problem)
		{
			string key = mapPrefab ?? "";
			if (!maps.TryGetValue(key, out (MapGraph graph, string problem) map))
			{
				MapGraph graph = GameAdventures.Graph(Content, mapPrefab, out string why);
				map = (graph, why);
				maps[key] = map;
			}
			problem = map.problem;
			return map.graph;
		}

		/// <summary>Whether an image is there for an adventure as it is now: one of its own pictures read this session (not one taken away), the mod's own picture of the name (still or animated), else a mod's or the game's image in the content.</summary>
		public bool ImageExists(AdventureDraft draft, string name)
		{
			if (draft.PendingPicture(name) != null)
			{
				return true;
			}
			if (draft.PictureGone(name))
			{
				return false;
			}
			if (AtlasFiles.PictureFile(draft.ModRoot, name) != null || ModPicture(draft.ModRoot, name))
			{
				return true;
			}
			using (Content.Use())
			{
				return AdventurePictures.ImageExists(name);
			}
		}

		/// <summary>Whether a mod has a picture of a name as the game finds one (a still, or an animated picture's folder of frames: AtlasConfig.Picture); false when its frames are broken.</summary>
		private static bool ModPicture(string modRoot, string name)
		{
			try
			{
				return AtlasConfig.Picture(modRoot, name) != null;
			}
			catch (Exception exception) when (exception is FormatException || exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				return false;
			}
		}

		/// <summary>The facts the game's rules check an adventure on, from the adventure as it is now (its own pictures read this session or taken away counted as saved).</summary>
		public AdventureRules.Facts FactsOf(AdventureDraft draft)
		{
			MapGraph graph = Map(draft.Map, out string problem);
			return new AdventureRules.Facts
			{
				id = draft.Id,
				adventure = draft.Entry,
				tutorial = draft.IsTutorial,
				assigner = draft.AssignerFile,
				questExists = Quests.Contains,
				map = graph,
				mapProblem = graph == null ? problem : null,
				atlases = Atlases,
				imageExists = name => ImageExists(draft, name)
			};
		}

		/// <summary>The game's whole check of an adventure (AdventureContentCheck.CheckAdventure: its entry, its unlock and victory achievements and its tutorial party, then its files, map, atlas and pictures by AdventureRules) on a content read with the adventure's unsaved files, in a metagame of its own on a fresh profile (nothing saved); its findings, errors first, or one saying why it couldn't run.</summary>
		public static List<CheckFinding> Full(StudioContent content, string adventureId)
		{
			bool fileAccess = SaveGameManager.disableFileAccess;
			try
			{
				GameBundles.Ensure();
				using (content.Use())
				{
					SaveGameManager.disableFileAccess = true;
					using (MetagameManager.Use(AdventureRuns.FreshMetagame()))
					{
						return AdventureContentCheck.CheckAdventure(adventureId).findings.OrderBy(f => f.severity == CheckSeverity.Error ? 0 : f.severity == CheckSeverity.Warning ? 1 : 2).ToList();
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVENTURE the game's whole check of " + adventureId + " stopped: " + exception);
				return new List<CheckFinding> { new CheckFinding { severity = CheckSeverity.Error, check = "adventure", message = StudioText.Get("adventure.checks.stopped", ("why", exception.Message)) } };
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
			}
		}

		/// <summary>What the game's rules find in an adventure as it is now, errors first.</summary>
		public List<AdventureRules.Problem> Check(AdventureDraft draft)
		{
			try
			{
				return AdventureRules.Check(FactsOf(draft)).OrderBy(p => p.serious ? 0 : 1).ToList();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVENTURE the checks of " + draft.Id + " stopped: " + exception);
				return new List<AdventureRules.Problem> { new AdventureRules.Problem { serious = true, file = AdventureRules.AdventureFile(draft.Id), text = StudioText.Get("adventure.checks.stopped", ("why", exception.Message)) } };
			}
		}
	}
}
