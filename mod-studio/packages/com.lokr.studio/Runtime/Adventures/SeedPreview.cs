using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>One node's or stop's quest in a seed's layout: the node, the quest, why it got it (the game's codes: forced, group, extra, default, unlisted), the group it drew from, the kind the map generation gave it, why a default had no candidate left, its place in the draw, and all that in words.</summary>
	public sealed class SeedLine
	{
		public string Node;

		public string Quest;

		public string Why;

		public string Group;

		public string Kind;

		public string Because;

		public int Order;

		/// <summary>Whether it got the default quest (none of its own was left).</summary>
		public bool Default;

		/// <summary>Why, in words.</summary>
		public string Words;
	}

	/// <summary>A seed's quest layout of an adventure: the seed, the map, each node's line in the map's order, the global quests, or why it couldn't be laid out.</summary>
	public sealed class SeedLayout
	{
		public int Seed;

		public string Map;

		public List<SeedLine> Lines = new List<SeedLine>();

		public List<string> GlobalQuests = new List<string>();

		/// <summary>Why there is no layout (no map, settings the game can't read), or null.</summary>
		public string Problem;
	}

	/// <summary>A seed's quests previewed by the game's own draw, never a copy of it: QuestLayout.Assign (what a new run with that seed lays out) on the adventure's settings as the game reads them from the files being changed, its map's nodes as the game builds the map, and the quests as the game's metagame loads them from the content (AdventureChecks.QuestDefinitions); each node's line said in words.</summary>
	public static class SeedPreview
	{
		/// <summary>Whether the game's draw can be called (always, since the game's QuestLayout).</summary>
		public static bool Ready => true;

		/// <summary>The layout of the screen's adventure for a seed.</summary>
		public static SeedLayout Of(AdventureScreen screen, int seed)
		{
			return Of(screen.Draft, screen.Checks, seed);
		}

		/// <summary>The layout of an adventure as it is being changed, for a seed, with the facts of a content: never throwing, a problem said in the layout.</summary>
		public static SeedLayout Of(AdventureDraft draft, AdventureChecks checks, int seed)
		{
			SeedLayout layout = new SeedLayout { Seed = seed, Map = draft.Map };
			MapQuestAssignerPerNodeList.AdventureConfig config = draft.Settings(out string why);
			if (config == null)
			{
				layout.Problem = StudioText.Get("adventure.preview.unread", ("why", why ?? ""));
				return layout;
			}
			MapGraph graph = checks.Map(draft.Map, out string problem);
			if (graph == null)
			{
				layout.Problem = StudioText.Get("adventure.preview.no_map", ("why", problem ?? ""));
				return layout;
			}
			try
			{
				QuestLayout.Layout drawn = QuestLayout.Assign(config, graph.Nodes.Select(n => n.nodeId).ToList(), checks.QuestDefinitions, seed);
				foreach (RoadAssignerLogger.RoadQuestAssignedLog placed in drawn.nodes)
				{
					SeedLine line = new SeedLine { Node = placed.nodeId, Quest = placed.questId, Why = placed.why, Group = placed.group, Kind = placed.kind, Because = placed.because, Order = placed.order, Default = placed.why == "default" || placed.why == "unlisted" };
					line.Words = AdventureWords.Why(line);
					layout.Lines.Add(line);
				}
				layout.GlobalQuests = drawn.globalQuests.ToList();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVENTURE the seed preview of " + draft.Id + " stopped: " + exception);
				layout.Problem = StudioText.Get("adventure.preview.stopped", ("why", exception.Message));
			}
			return layout;
		}
	}
}
