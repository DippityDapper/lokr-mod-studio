using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Lokr.Studio
{
	/// <summary>The run in the game followed for a screen that draws it over its map (the map screen): the run's map as the game laid it out (map, each road's path too), asked again each time a run starts or the party reaches a node (protocol 5's runStarted and nodeReached) while anything listens to Changed, and forgotten when the run ends or the game goes. One per link (Of).</summary>
	public sealed class RunFollow
	{
		private static readonly ConditionalWeakTable<GameLink, RunFollow> Followed = new ConditionalWeakTable<GameLink, RunFollow>();

		private readonly GameLink link;

		private Action changed;

		private int asking;

		private bool askAgain;

		private RunFollow(GameLink link)
		{
			this.link = link;
			link.RunStarted += Moved;
			link.NodeReached += Moved;
			link.RunEnded += Ended;
			link.ConnectionChanged += Gone;
		}

		/// <summary>The run followed over a link (made the first time it is asked for); null for no link.</summary>
		public static RunFollow Of(GameLink link)
		{
			return link == null ? null : Followed.GetValue(link, l => new RunFollow(l));
		}

		/// <summary>The run's map as the game laid it out last (its nodes, quests, roads and the party's node), or null: no run followed yet, the run ended, or the game gone.</summary>
		public RunMapAnswer Map { get; private set; }

		/// <summary>The map answer as the game sent it (its fields as docs/link.md's map gives them), for a screen reading it with its own reader, or null when there is no map.</summary>
		public Ironhide.IronJSON.JSONNode MapJson => Map?.Reply.Json;

		/// <summary>The last of the run's events the game told, or null.</summary>
		public RunEvent Last { get; private set; }

		/// <summary>Why the last ask got no map (the game's refusal: no run, an older game), or null.</summary>
		public GameReply Refused { get; private set; }

		/// <summary>Raised when the map was read again, or let go; a screen listening makes the run's events ask for it.</summary>
		public event Action Changed
		{
			add
			{
				bool first = changed == null;
				changed += value;
				if (first)
				{
					Ask();
				}
			}
			remove => changed -= value;
		}

		/// <summary>Whether a screen follows the run (listens to Changed).</summary>
		public bool Listened => changed != null;

		/// <summary>Asks the game for the run's map now (with each road's path), once at a time (an ask while one is out goes once it is answered); nothing is asked of a game older than protocol 5.</summary>
		public void Ask()
		{
			if (!link.KnowsAdventures)
			{
				return;
			}
			if (asking != 0)
			{
				askAgain = true;
				return;
			}
			asking = link.RunMap(true, Read);
		}

		/// <summary>The nodes of the map followed by id, for drawing each over its own node.</summary>
		public IReadOnlyDictionary<string, LaidNode> NodesById()
		{
			Dictionary<string, LaidNode> nodes = new Dictionary<string, LaidNode>(StringComparer.Ordinal);
			foreach (LaidNode node in Map?.Nodes ?? new LaidNode[0])
			{
				if (node.Node != null)
				{
					nodes[node.Node] = node;
				}
			}
			return nodes;
		}

		private void Read(RunMapAnswer answer)
		{
			asking = 0;
			Refused = answer.Ok ? null : answer.Reply;
			Map = answer.Ok ? answer : null;
			Raise();
			if (askAgain)
			{
				askAgain = false;
				Ask();
			}
		}

		private void Moved(RunEvent happened)
		{
			Last = happened;
			if (Listened)
			{
				Ask();
			}
		}

		private void Ended(RunEvent happened)
		{
			Last = happened;
			if (Map != null)
			{
				Map = null;
				Raise();
			}
		}

		private void Gone()
		{
			if (link.Connected)
			{
				if (Listened)
				{
					Ask();
				}
				return;
			}
			asking = 0;
			askAgain = false;
			Last = null;
			if (Map != null || Refused != null)
			{
				Map = null;
				Refused = null;
				Raise();
			}
		}

		private void Raise()
		{
			if (changed == null)
			{
				return;
			}
			foreach (Action handler in changed.GetInvocationList())
			{
				try
				{
					handler();
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
		}
	}
}
