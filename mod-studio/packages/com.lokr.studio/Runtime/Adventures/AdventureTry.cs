using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>An adventure being changed as a live source: its unsaved files (its entry, its settings, its texts) while it has changes, so a run Try in game starts reads them.</summary>
	public sealed class AdventureLiveSource : ILiveSource
	{
		private readonly AdventureDraft draft;

		/// <summary>The source of a draft.</summary>
		public AdventureLiveSource(AdventureDraft draft)
		{
			this.draft = draft;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>The adventure's unsaved files (AdventureDraft.UnsavedFiles), or null when it has no changes.</summary>
		public LiveFiles Render()
		{
			return draft.Unsaved ? LiveFiles.Of(draft.ModRoot, draft.UnsavedFiles(out List<string> removed), removed) : null;
		}
	}

	/// <summary>Try in game for an adventure, through the link (protocol 5) on a test profile: Play it (the mod's unsaved changes sent first, then a new run on the content as it is now: goto adventure with a seed, a difficulty and a party, or the profile's own), Play from a node (the same, then, once the run's map waits for the player, what waits for a click on the way given as Click through gives it and the party put on the node: goto node), Preview a seed in the running game's content (assign: each node's quest and why, no run started) and the game's check of it (check adventure). Play a quest (the same run, the party put on a node, then the quest's cinematics played there: goto node, cinematic play). Each step said in words (Said: the text and whether it is a problem); one at a time (Busy). For the adventure and map screens: Play from a node is what a node's right-click asks for.</summary>
	public sealed class AdventureTry
	{
		/// <summary>How long Play from a node waits for the run's map to wait for the player, in seconds.</summary>
		public const float MapSeconds = 150f;

		/// <summary>How long a click waiting on the way is left before it is given, in seconds (a comic, the intro book).</summary>
		public const float ClickAfterSeconds = 1.5f;

		private static readonly Dictionary<string, AdventureTry> Tries = new Dictionary<string, AdventureTry>(StringComparer.Ordinal);

		private int flow;

		/// <summary>Try in game for a mod's adventures over a link and its live changes (either may be null).</summary>
		public AdventureTry(string modRoot, GameLink link, LiveChanges live)
		{
			ModRoot = modRoot;
			Link = link;
			Live = live;
		}

		/// <summary>The one for a mod in the program (its link and live changes).</summary>
		public static AdventureTry Of(StudioApp app, string modRoot)
		{
			string key = LiveChanges.Key(modRoot);
			if (!Tries.TryGetValue(key, out AdventureTry made))
			{
				Tries[key] = made = new AdventureTry(modRoot, app?.Link, app?.Live);
			}
			made.Link = app?.Link ?? made.Link;
			made.Live = app?.Live ?? made.Live;
			return made;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The link it asks the game through.</summary>
		public GameLink Link { get; private set; }

		/// <summary>The live changes it sends the mod's unsaved changes with.</summary>
		public LiveChanges Live { get; private set; }

		/// <summary>Whether a step is going on.</summary>
		public bool Busy { get; private set; }

		/// <summary>What it said last, or null.</summary>
		public string Last { get; private set; }

		/// <summary>Whether what it said last was a problem.</summary>
		public bool LastProblem { get; private set; }

		/// <summary>The seed the last run started with (as the game said it), or null.</summary>
		public int? Seed { get; private set; }

		/// <summary>The game's last layout of a seed, or null.</summary>
		public LayoutAnswer Layout { get; private set; }

		/// <summary>The game's last check, or null.</summary>
		public CheckAnswer Checked { get; private set; }

		/// <summary>Raised with each thing it says (the text, whether it is a problem).</summary>
		public event Action<string, bool> Said;

		/// <summary>Raised when a step starts or ends.</summary>
		public event Action Changed;

		/// <summary>A new run of the adventure (the mod's unsaved changes sent first) with a seed (null: the game's pick), at a difficulty (Difficulties; null: the profile's), with these roster heroes (none: the profile's party).</summary>
		public void Play(string adventure, int? seed, string difficulty, IEnumerable<string> party = null, string name = null)
		{
			List<string> heroes = party?.Where(h => !string.IsNullOrEmpty(h)).ToList();
			Start(step => SendFirst(step, () => Begin(step, adventure, seed, difficulty, heroes, name ?? adventure, () => Done(step, Started(name ?? adventure), false))));
		}

		/// <summary>A new run of the adventure as Play starts it, then the party put on a node of its map once the map waits for the player (what waits for a click on the way given: a comic, the intro book; never a choice of replies).</summary>
		public void PlayFromNode(string adventure, string node, int? seed, string difficulty, IEnumerable<string> party = null, string name = null)
		{
			List<string> heroes = party?.Where(h => !string.IsNullOrEmpty(h)).ToList();
			string where = GameWords.NodeName(node);
			Start(step => SendFirst(step, () => Begin(step, adventure, seed, difficulty, heroes, name ?? adventure, () =>
			{
				Say(StudioText.Get("adventure.try.to_node", ("started", Started(name ?? adventure)), ("node", where)), false);
				OnMap(step, waiting =>
				{
					if (!waiting)
					{
						Done(step, StudioText.Get("adventure.try.map_not_waiting", ("node", where)), true);
						return;
					}
					Link.JumpToNode(node, reply =>
					{
						if (step != flow)
						{
							return;
						}
						Done(step, reply.Ok ? StudioText.Get("adventure.try.at_node", ("started", Started(name ?? adventure)), ("node", where)) : RunSetupUi.Cant(reply, where), !reply.Ok);
					});
				});
			})));
		}

		/// <summary>A quest tried in the running game: a new run of the adventure as Play starts it (the mod's unsaved changes sent first), then, once its map waits for the player, the party put on a node (goto node; null: it stays where the run starts) and, once the map waits again, the quest's cinematics played on the node the party is on (cinematic play).</summary>
		public void PlayQuest(string adventure, string node, string quest, int? seed, string name = null)
		{
			string where = node == null ? null : GameWords.NodeName(node);
			Start(step => SendFirst(step, () => Begin(step, adventure, seed, null, null, name ?? adventure, () => OnMap(step, waiting =>
			{
				if (!waiting)
				{
					Done(step, StudioText.Get("quest.try.map_not_waiting"), true);
					return;
				}
				Action play = () => OnMap(step, ready =>
				{
					if (!ready)
					{
						Done(step, StudioText.Get("quest.try.map_not_waiting"), true);
						return;
					}
					Link.PlayCutscene(quest, reply =>
					{
						if (step != flow)
						{
							return;
						}
						Done(step, reply.Ok ? StudioText.Get("quest.try.playing", ("quest", quest), ("started", Started(name ?? adventure))) : RunSetupUi.Cant(reply, quest), !reply.Ok);
					});
				});
				if (node == null)
				{
					play();
					return;
				}
				Link.JumpToNode(node, reply =>
				{
					if (step != flow)
					{
						return;
					}
					if (!reply.Ok)
					{
						Done(step, RunSetupUi.Cant(reply, where), true);
						return;
					}
					play();
				});
			}))));
		}

		/// <summary>The adventure's quest layout for a seed (null: a new one) in the running game's content, the mod's unsaved changes sent first (assign; no run started); answered (when given) gets it, also kept (Layout).</summary>
		public void Preview(string adventure, int? seed, Action<LayoutAnswer> answered = null, string name = null)
		{
			Start(step => SendFirst(step, () => Link.Assign(adventure, seed, answer =>
			{
				if (step != flow)
				{
					return;
				}
				Layout = answer.Ok ? answer : null;
				Done(step, answer.Ok ? StudioText.Plural("adventure.try.laid_out", answer.Nodes.Count(n => n.Quest != null), ("adventure", name ?? adventure), ("seed", answer.Seed ?? "")) : RunSetupUi.Cant(answer.Reply, name ?? adventure), !answer.Ok);
				answered?.Invoke(answer);
			})));
		}

		/// <summary>The game's checks of the adventure as it has it with the unsaved changes sent (check adventure); answered (when given) gets the answer, also kept (Checked).</summary>
		public void Check(string adventure, Action<CheckAnswer> answered = null, string name = null)
		{
			Start(step => SendFirst(step, () => Link.Check(CheckKinds.Adventure, adventure, answer =>
			{
				if (step != flow)
				{
					return;
				}
				Checked = answer.Ok ? answer : null;
				Done(step, !answer.Ok ? RunSetupUi.Cant(answer.Reply, name ?? adventure) : answer.Clean && answer.Warnings == 0 ? StudioText.Get("adventure.try.checked_clean", ("adventure", name ?? adventure)) : StudioText.Get("adventure.try.checked", ("adventure", name ?? adventure), ("errors", answer.Errors), ("warnings", answer.Warnings)), answer.Ok && !answer.Clean || !answer.Ok);
				answered?.Invoke(answer);
			})));
		}

		/// <summary>Forgets a step going on (its later answers are let go).</summary>
		public void Stop()
		{
			flow++;
			if (Busy)
			{
				Busy = false;
				Changed?.Invoke();
			}
		}

		/// <summary>Where a layout differs from another (Mod Studio's own preview by the game's code, or another seed's): the nodes whose quest isn't the same, each with the quest in each; none when they agree.</summary>
		public static List<(string node, string here, string there)> Differences(LayoutAnswer game, IReadOnlyDictionary<string, string> other)
		{
			List<(string, string, string)> found = new List<(string, string, string)>();
			if (game == null || other == null)
			{
				return found;
			}
			foreach (LaidNode node in game.Nodes.Where(n => n.Node != null))
			{
				other.TryGetValue(node.Node, out string there);
				if (node.Quest != there)
				{
					found.Add((node.Node, node.Quest, there));
				}
			}
			foreach (KeyValuePair<string, string> extra in other.Where(o => game.Nodes.All(n => n.Node != o.Key)))
			{
				found.Add((extra.Key, null, extra.Value));
			}
			return found;
		}

		private string Started(string name)
		{
			return Seed.HasValue ? StudioText.Get("adventure.try.started_seed", ("adventure", name), ("seed", Seed.Value)) : StudioText.Get("adventure.try.started", ("adventure", name));
		}

		private void Begin(int step, string adventure, int? seed, string difficulty, List<string> party, string name, Action then)
		{
			Seed = seed;
			Link.StartAdventure(adventure, seed, difficulty, reply =>
			{
				if (step != flow)
				{
					return;
				}
				if (!reply.Ok)
				{
					Done(step, RunSetupUi.Cant(reply, name), true);
					return;
				}
				Seed = GameLink.SeedOf(GameState.Text(reply["seed"])) ?? seed;
				then();
			}, party);
		}

		private void OnMap(int step, Action<bool> then)
		{
			float since = Time.realtimeSinceStartup;
			string seen = null;
			string clicked = null;
			bool changing = false;
			Link.When(() =>
			{
				GameContext context = Link.Context;
				changing |= context.Place != GameState.Map;
				if (!changing && Time.realtimeSinceStartup - since < AtlasTry.ChangeSeconds)
				{
					return false;
				}
				if (context.Place == GameState.Map && context.Waiting == null && context.Map != null && context.Map.Waiting)
				{
					return true;
				}
				GameLayer waiting = context.Waiting;
				string key = waiting == null ? null : GameClicks.Key(waiting);
				if (key != seen)
				{
					seen = key;
					since = Time.realtimeSinceStartup;
				}
				else if (key != null && key != clicked && GameClicks.CanClickThrough(waiting) && GameClicks.MayClickFor(Link) && Time.realtimeSinceStartup - since > ClickAfterSeconds)
				{
					clicked = key;
					Link.ClickThrough(null);
				}
				return false;
			}, MapSeconds, held =>
			{
				if (step == flow)
				{
					then(held);
				}
			});
		}

		private void Start(Action<int> run)
		{
			if (Busy)
			{
				return;
			}
			if (Link == null || !Link.Connected)
			{
				Say(StudioText.Get("atlas.try.no_game"), true);
				return;
			}
			int step = ++flow;
			Busy = true;
			Changed?.Invoke();
			run(step);
		}

		private void SendFirst(int step, Action then)
		{
			if (Live != null && Live.SendNow(ModRoot, reply =>
			{
				if (step == flow)
				{
					then();
				}
			}))
			{
				return;
			}
			then();
		}

		private void Done(int step, string text, bool problem)
		{
			if (step != flow)
			{
				return;
			}
			Busy = false;
			Say(text, problem);
			Changed?.Invoke();
		}

		private void Say(string text, bool problem)
		{
			Last = StudioText.Sentence(text);
			LastProblem = problem;
			Said?.Invoke(Last, problem);
		}
	}
}
