using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>An atlas being changed as a live source: its unsaved text files (its file or patch, its texts) while it has changes, as they were when the last drag ended, so a polaroid dragged goes to the game once, when it is dropped.</summary>
	public sealed class AtlasLiveSource : ILiveSource
	{
		private readonly AtlasDraft draft;

		private readonly Func<bool> moving;

		private LiveFiles kept;

		/// <summary>The source of a draft; moving says whether something on its board is being dragged now.</summary>
		public AtlasLiveSource(AtlasDraft draft, Func<bool> moving)
		{
			this.draft = draft;
			this.moving = moving;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>The atlas's unsaved files (AtlasDraft.UnsavedFiles), or null when it has no changes; while a drag goes on, those of before it.</summary>
		public LiveFiles Render()
		{
			if (moving != null && moving())
			{
				return kept;
			}
			kept = draft.Unsaved ? LiveFiles.Of(draft.ModRoot, draft.UnsavedFiles(out List<string> removed), removed) : null;
			return kept;
		}
	}

	/// <summary>Try in game for an atlas, through the link (protocol 5) on a test profile: Show it (its unsaved changes sent first, the game taken to its atlas when elsewhere, then its page shown as the atlas's arrows show it, once nothing waits for a click there), Win its adventures (each of its polaroids won as a real win records it, those unlocking others first, then the atlas opened again so the game plays what they unlock), win or unwin one, Replay unlocks (its polaroids' unlocks shown again, only those unlocked, then the atlas opened again) and the game's check of it. Each step said in words (Said: the text and whether it is a problem); one at a time (Busy). One per atlas being changed (Of).</summary>
	public sealed class AtlasTry
	{
		/// <summary>How long a step waits for the game (a scene to load, a click to be given), in seconds.</summary>
		public const float WaitSeconds = 120f;

		/// <summary>How long a step waits for a scene change to begin before it takes the place the game is at as the one arrived at, in seconds.</summary>
		public const float ChangeSeconds = 3f;

		/// <summary>How long it waits before asking for the page again when the game's atlas was busy (an unlock playing on it), in seconds.</summary>
		public const float TryAgainSeconds = 1f;

		/// <summary>How many times it asks for the page again while the game's atlas is busy.</summary>
		public const int MostTries = 30;

		private static readonly ConditionalWeakTable<AtlasDraft, AtlasTry> Tries = new ConditionalWeakTable<AtlasDraft, AtlasTry>();

		private readonly AtlasDraft draft;

		private int flow;

		/// <summary>Try in game for a draft over a link and its live changes (either may be null: nothing reaches a game).</summary>
		public AtlasTry(AtlasDraft draft, GameLink link, LiveChanges live)
		{
			this.draft = draft;
			Link = link;
			Live = live;
		}

		/// <summary>The one for a draft in the program (its link and live changes).</summary>
		public static AtlasTry Of(StudioApp app, AtlasDraft draft)
		{
			AtlasTry made = Tries.GetValue(draft, d => new AtlasTry(d, app?.Link, app?.Live));
			if (app != null && (made.Link != app.Link || made.Live != app.Live))
			{
				made.Link = app.Link;
				made.Live = app.Live;
			}
			return made;
		}

		/// <summary>The link it asks the game through.</summary>
		public GameLink Link { get; private set; }

		/// <summary>The live changes it sends the atlas's unsaved changes with.</summary>
		public LiveChanges Live { get; private set; }

		/// <summary>Whether a step is going on.</summary>
		public bool Busy { get; private set; }

		/// <summary>What it said last, or null.</summary>
		public string Last { get; private set; }

		/// <summary>Whether what it said last was a problem.</summary>
		public bool LastProblem { get; private set; }

		/// <summary>The game's last check of the atlas, or null.</summary>
		public CheckAnswer Checked { get; private set; }

		/// <summary>Raised with each thing it says (the text, whether it is a problem).</summary>
		public event Action<string, bool> Said;

		/// <summary>Raised when a step starts or ends.</summary>
		public event Action Changed;

		/// <summary>The atlas's polaroids in the order winning them unlocks the next: each after the one its unlockedBy names (when that is on this atlas), else in the atlas's order.</summary>
		public static List<string> WinOrder(AtlasConfig.Atlas atlas)
		{
			List<string> order = new List<string>();
			if (atlas == null)
			{
				return order;
			}
			HashSet<string> ids = new HashSet<string>(atlas.polaroids.Select(p => p.id), StringComparer.Ordinal);
			HashSet<string> placing = new HashSet<string>(StringComparer.Ordinal);
			void Place(AtlasConfig.Polaroid polaroid)
			{
				if (order.Contains(polaroid.id) || !placing.Add(polaroid.id))
				{
					return;
				}
				if (!string.IsNullOrEmpty(polaroid.unlockedBy) && ids.Contains(polaroid.unlockedBy))
				{
					Place(atlas.polaroids.First(p => p.id == polaroid.unlockedBy));
				}
				order.Add(polaroid.id);
			}
			foreach (AtlasConfig.Polaroid polaroid in atlas.polaroids)
			{
				Place(polaroid);
			}
			return order;
		}

		/// <summary>Shows the atlas's page in the game: its unsaved changes sent first, the game taken to its atlas when it is elsewhere or its atlas has no page of it yet (a test profile's goto: opening the atlas reads the content again), then the page shown once nothing waits for a click there.</summary>
		public void Show()
		{
			Start(step => SendFirst(step, () => ToAtlas(step, Link.Context.Place == GameState.Atlas && !(Link.Context.Atlas?.Pages.Contains(draft.Id) ?? false), () => ShowPage(step, null))));
		}

		/// <summary>Wins every polaroid's adventure in the game as a real win records it (those unlocking others first), then opens the atlas again so the game plays what they unlock, and shows the page.</summary>
		public void WinAll()
		{
			List<string> order = WinOrder(draft.Atlas);
			if (order.Count == 0)
			{
				Say(StudioText.Get("atlas.try.no_polaroids"), true);
				return;
			}
			Start(step => SendFirst(step, () => Each(step, order, (id, done) => Link.WinAdventure(id, true, done), () => ToAtlas(step, true, () => ShowPage(step, StudioText.Plural("atlas.try.won_all", order.Count))))));
		}

		/// <summary>Wins one adventure in the game (then opens the atlas again to play what it unlocks), or takes its win away.</summary>
		public void Win(string adventure, bool won)
		{
			string name = AdventureName(adventure);
			if (!won)
			{
				Start(step => SendFirst(step, () => Each(step, new[] { adventure }, (id, done) => Link.WinAdventure(id, false, done), () => Done(step, StudioText.Get("atlas.try.not_won", ("adventure", name)), false))));
				return;
			}
			Start(step => SendFirst(step, () => Each(step, new[] { adventure }, (id, done) => Link.WinAdventure(id, true, done), () => ToAtlas(step, true, () => ShowPage(step, StudioText.Get("atlas.try.won", ("adventure", name)))))));
		}

		/// <summary>Shows the unlocks of the atlas's polaroids again (only those unlocked: the game leaves the rest), then opens the atlas again so the game plays them, and shows the page.</summary>
		public void ReplayUnlocks()
		{
			List<string> order = WinOrder(draft.Atlas);
			if (order.Count == 0)
			{
				Say(StudioText.Get("atlas.try.no_polaroids"), true);
				return;
			}
			Start(step => SendFirst(step, () => Each(step, order, (id, done) => Link.ReplayUnlock(UnlockKinds.Adventure, id, done), () => ToAtlas(step, true, () => ShowPage(step, StudioText.Get("atlas.try.replayed"))))));
		}

		/// <summary>The game's checks of the atlas as it has it with the unsaved changes sent (check atlas); answered (when given) gets the answer, also kept (Checked).</summary>
		public void Check(Action<CheckAnswer> answered = null)
		{
			Start(step => SendFirst(step, () => Link.Check(CheckKinds.Atlas, draft.Id, answer =>
			{
				if (step != flow)
				{
					return;
				}
				Checked = answer.Ok ? answer : null;
				if (!answer.Ok)
				{
					Done(step, RunSetupUi.Cant(answer.Reply), true);
				}
				else
				{
					Done(step, answer.Clean && answer.Warnings == 0 ? StudioText.Get("atlas.try.checked_clean") : StudioText.Get("atlas.try.checked", ("errors", answer.Errors), ("warnings", answer.Warnings)), !answer.Clean);
				}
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

		private void Start(Action<int> run)
		{
			if (Busy)
			{
				return;
			}
			if (Link == null || !Link.Connected)
			{
				Say(StudioText.Sentence(StudioText.Get("atlas.try.no_game")), true);
				return;
			}
			int step = ++flow;
			Busy = true;
			Changed?.Invoke();
			run(step);
		}

		private void SendFirst(int step, Action then)
		{
			if (Live != null && Live.SendNow(draft.ModRoot, reply =>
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

		private void Each(int step, IEnumerable<string> adventures, Func<string, Action<GameReply>, int> send, Action then)
		{
			List<string> left = adventures.ToList();
			if (left.Count == 0)
			{
				then();
				return;
			}
			string first = left[0];
			send(first, reply =>
			{
				if (step != flow)
				{
					return;
				}
				if (!reply.Ok)
				{
					Done(step, RunSetupUi.Cant(reply, AdventureName(first)), true);
					return;
				}
				Each(step, left.Skip(1), send, then);
			});
		}

		private void ToAtlas(int step, bool again, Action then)
		{
			if (!again && Link.Context.Place == GameState.Atlas)
			{
				then();
				return;
			}
			Say(StudioText.Get("atlas.try.going"), false);
			Link.GoToAtlas(reply =>
			{
				if (step != flow)
				{
					return;
				}
				if (!reply.Ok)
				{
					Done(step, RunSetupUi.Cant(reply), true);
					return;
				}
				bool changing = false;
				float asked = Time.realtimeSinceStartup;
				Link.When(() =>
				{
					changing |= Link.Context.Place != GameState.Atlas;
					return (changing || Time.realtimeSinceStartup - asked > ChangeSeconds) && Link.Context.Place == GameState.Atlas;
				}, WaitSeconds, arrived =>
				{
					if (step != flow)
					{
						return;
					}
					if (!arrived)
					{
						Done(step, StudioText.Get("atlas.try.not_arrived"), true);
						return;
					}
					then();
				});
			});
		}

		private void ShowPage(int step, string before)
		{
			if (Link.Context.Waiting != null)
			{
				Say(before == null ? StudioText.Get("atlas.try.waits_click", ("atlas", AtlasName())) : StudioText.Get("atlas.try.then_waits", ("done", before), ("atlas", AtlasName())), false);
				Link.When(() => Link.Context.Waiting == null && Link.Context.Place == GameState.Atlas, WaitSeconds, clear =>
				{
					if (step != flow)
					{
						return;
					}
					if (!clear)
					{
						Done(step, StudioText.Get("atlas.try.still_waits"), true);
						return;
					}
					Page(step, before);
				});
				return;
			}
			Page(step, before);
		}

		private void Page(int step, string before, int tries = 0)
		{
			Link.ShowAtlas(draft.Id, answer =>
			{
				if (step != flow)
				{
					return;
				}
				if (!answer.Ok && answer.Reply.FromGame && (answer.Reply.Refusal.Code == GameReasons.Busy || answer.Reply.Refusal.Code == GameReasons.WaitsForClick) && tries < MostTries)
				{
					float asked = Time.realtimeSinceStartup;
					Link.When(() => Time.realtimeSinceStartup - asked > TryAgainSeconds && Link.Context.Waiting == null, WaitSeconds, clear =>
					{
						if (step == flow)
						{
							Page(step, before, tries + 1);
						}
					});
					return;
				}
				if (!answer.Ok)
				{
					Done(step, RunSetupUi.Cant(answer.Reply, AtlasName()), true);
					return;
				}
				string shown = StudioText.Get("atlas.try.shown", ("atlas", AtlasName()));
				Done(step, before == null ? shown : StudioText.Get("atlas.try.done_shown", ("done", before), ("shown", shown)), false);
			});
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

		/// <summary>The atlas's name as players see it: its name in the language written in, else in English, else its id.</summary>
		public string AtlasName()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? draft.Id;
		}

		private string AdventureName(string id)
		{
			return draft.Text(AtlasDraft.BriefTitleKey(id), WritingLanguage.Current) ?? draft.Text(AtlasDraft.BriefTitleKey(id), TextLanguages.English) ?? id;
		}
	}
}
