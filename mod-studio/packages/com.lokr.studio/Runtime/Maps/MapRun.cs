using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>The run going on in the game, as its map request answers it (docs/studio-link.md, map): its adventure, map and seed, its start, boss and the party's node, and each node and stop of the map with its place, the run's quest on it and why, and whether it was visited, resolved or revealed; the map screen draws it over the map.</summary>
	public sealed class MapRun
	{
		/// <summary>A node or stop of the run's map.</summary>
		public sealed class Node
		{
			public string Id;

			public bool Stop;

			public Vector2 Position;

			public string Quest;

			public string Kind;

			public string Group;

			public string Why;

			public bool Visited;

			public bool Resolved;

			public bool Revealed;
		}

		public string Adventure;

		public string Map;

		public int Seed;

		public string Start;

		public string Boss;

		public string Party;

		public List<Node> Nodes = new List<Node>();

		/// <summary>A node or stop by id, or null.</summary>
		public Node NodeOf(string id)
		{
			return id == null ? null : Nodes.FirstOrDefault(n => n.Id == id);
		}

		/// <summary>The run from the map request's answer (its fields as the game sends them), or null when the answer has no nodes.</summary>
		public static MapRun FromLink(JSONNode answer)
		{
			if (answer == null || !answer.IsObject || answer["nodes"] == null || !answer["nodes"].IsArray)
			{
				return null;
			}
			MapRun run = new MapRun
			{
				Adventure = Text(answer["adventure"]),
				Map = Text(answer["map"]),
				Seed = answer["seed"] != null && answer["seed"].IsNumber ? answer["seed"].AsInt : 0,
				Start = Text(answer["start"]),
				Boss = Text(answer["boss"]),
				Party = Text(answer["party"])
			};
			foreach (JSONNode node in answer["nodes"].Children)
			{
				JSONNode at = node["position"];
				run.Nodes.Add(new Node
				{
					Id = Text(node["node"]),
					Stop = node["stop"] != null && node["stop"].AsBool,
					Position = at != null && at.IsArray && at.Count >= 2 ? new Vector2(at[0].AsFloat, at[1].AsFloat) : Vector2.zero,
					Quest = Text(node["quest"]),
					Kind = Text(node["kind"]),
					Group = Text(node["group"]),
					Why = Text(node["why"]),
					Visited = node["visited"] != null && node["visited"].AsBool,
					Resolved = node["resolved"] != null && node["resolved"].AsBool,
					Revealed = node["revealed"] != null && node["revealed"].AsBool
				});
			}
			return run;
		}

		private static string Text(JSONNode value)
		{
			return value == null || value.IsNull || string.IsNullOrEmpty(value.Value) ? null : value.Value;
		}
	}
}
