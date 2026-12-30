using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What the flow view lights now: how many times each block ran so far (by its key), the blocks running now, whether there is a cast to light at all (else nothing is dimmed), and how many of the cast's steps are lit.</summary>
	public sealed class FlowLit
	{
		/// <summary>How many times each block ran so far, by its key.</summary>
		public Dictionary<string, int> Ran = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>The blocks running now, by key.</summary>
		public HashSet<string> Running = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Whether a cast of the ability as it is now was traced (blocks that never ran are then dimmed).</summary>
		public bool Traced;

		/// <summary>How many steps are lit, of All.</summary>
		public int Lit;

		/// <summary>Whether the cast is still playing on the stage.</summary>
		public bool Playing;

		/// <summary>A short text of what is lit, to know when it changed.</summary>
		public string Signature => Traced + "|" + Lit + "|" + Playing + "|" + string.Join(",", Running.OrderBy(r => r, StringComparer.Ordinal));
	}

	/// <summary>The flow view's state kept across its layouts (the screen lays it out again after every change) and kept by the screen: the ability it is of, where it is panned to and its zoom, and the last cast traced (FlowTrace) with the draft it was of, its record, its steps in the cast and on the turns after it (a status's turn events, from a second cast playing one round), when it was played, the step shown while stepping and the frame the stage is held at for it; the lanes and blocks folded, whether the part's panel is open, and the palette's search, scroll and folds.</summary>
	public sealed class FlowState
	{
		/// <summary>How long each step after the cast stays lit before the next, in seconds, once the stage has played the cast.</summary>
		public const float AfterSeconds = 0.5f;

		/// <summary>How long a step stays lit as running after its frame, in game frames.</summary>
		public const int RunningFrames = 18;

		/// <summary>The ability the state is of (another resets it).</summary>
		public string AbilityId;

		/// <summary>Where the lanes are panned to (their top left in the view).</summary>
		public Vector2 Pan = new Vector2(FlowCanvas.Margin, -FlowCanvas.Margin);

		/// <summary>The zoom (1: as laid out).</summary>
		public float Zoom = 1f;

		/// <summary>The draft the last trace is of (another draft: nothing lit).</summary>
		public AbilityDraft Traced;

		/// <summary>The last traced cast's record.</summary>
		public CastRecord Record;

		/// <summary>The actions run in the cast, in order.</summary>
		public List<FlowStep> Steps = new List<FlowStep>();

		/// <summary>The actions run on the turns after it (a status's turn events), in order.</summary>
		public List<FlowStep> After = new List<FlowStep>();

		/// <summary>When the cast was played (Time.time), or -1.</summary>
		public float PlayedAt = -1f;

		/// <summary>When its playing on the stage was seen over (Time.time), or -1.</summary>
		public float DoneAt = -1f;

		/// <summary>The step shown while stepping (its place in All), or -1 when not stepping.</summary>
		public int StepAt = -1;

		/// <summary>The game frame the stage's cast is held at while stepping (it plays up to there and waits), or -1 when it isn't held.</summary>
		public int HoldFrame = -1;

		/// <summary>The lanes and C-shaped blocks folded (by key), for the ability the state is of.</summary>
		public HashSet<string> Folded { get; } = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The key of a lane or block to bring into sight after the next layout (one just added, moved or opened), or null.</summary>
		public string Reveal;

		/// <summary>Whether the part's panel is shown beside the canvas (a part picked opens it; its Close hides it).</summary>
		public bool PanelOpen;

		/// <summary>What the palette's search holds.</summary>
		public string PaletteSearch;

		/// <summary>How far the palette's list is scrolled (1: its top).</summary>
		public float PaletteScroll = 1f;

		/// <summary>Whether the palette is folded to a narrow strip.</summary>
		public bool PaletteFolded;

		/// <summary>Whether the palette is folded for now, by itself, to make room for the part's panel in a narrow window (opened again as the panel closes).</summary>
		public bool PaletteSqueezed;

		/// <summary>The palette's groups folded.</summary>
		public HashSet<PaletteKind> PaletteGroupsFolded { get; } = new HashSet<PaletteKind> { PaletteKind.More };

		/// <summary>The steps in the cast, then those on the turns after it.</summary>
		public List<FlowStep> All => Steps.Concat(After).ToList();

		/// <summary>Uses the state for an ability (by id): another one starts afresh (panned to its top left, nothing traced).</summary>
		public void For(string abilityId)
		{
			if (AbilityId == abilityId)
			{
				return;
			}
			AbilityId = abilityId;
			Pan = new Vector2(FlowCanvas.Margin, -FlowCanvas.Margin);
			Zoom = 1f;
			Folded.Clear();
			PanelOpen = false;
			PaletteSqueezed = false;
			Forget();
		}

		/// <summary>Forgets the last trace.</summary>
		public void Forget()
		{
			Traced = null;
			Record = null;
			Steps = new List<FlowStep>();
			After = new List<FlowStep>();
			PlayedAt = -1f;
			DoneAt = -1f;
			StepAt = -1;
			HoldFrame = -1;
		}

		/// <summary>The frame the stage's cast is held at to show a step (its place in All): the step's own frame, or for a step of the turns after the cast (or one whose frame isn't known) -1, the cast let play to its end.</summary>
		public int HoldFor(int step)
		{
			List<FlowStep> all = All;
			if (step < 0 || step >= all.Count || all[step].After || all[step].Frame < 0)
			{
				return -1;
			}
			return all[step].Frame;
		}

		/// <summary>Whether the last trace is of this draft.</summary>
		public bool IsOf(AbilityDraft draft)
		{
			return Traced != null && ReferenceEquals(Traced, draft) && Record != null;
		}

		/// <summary>Casts the ability of a draft on a live stage as cast does (the screen's own cast, played on the stage after) with its actions traced, and, when its own modifiers have events (a status's turns), a second cast playing one round after it, whose steps past the first cast's are the turns' (when its start matches the first's); keeps them and when it was played, and returns the first cast's record.</summary>
		public CastRecord Cast(AbilityLiveStage live, AbilityDraft draft, Func<CastRecord> cast)
		{
			OrderedJson json = AbilityJson.Write(draft) ?? OrderedJson.Object();
			For(draft.Id);
			(CastRecord record, List<FlowStep> steps) = FlowTrace.Cast(live?.Content, draft.Id, json, cast);
			Forget();
			Traced = draft;
			Record = record;
			Steps = steps;
			PlayedAt = Application.isPlaying ? Time.time : 0f;
			if (live != null && live.Board != null && record != null && record.answer == CastAnswers.Done && OwnEvents(json))
			{
				try
				{
					CastRequest request = live.Board.Request(draft.Id);
					request.rounds = 1;
					(CastRecord _, List<FlowStep> more) = FlowTrace.Cast(live.Content, draft.Id, json, () => RulesCaster.Cast(live.Content, request));
					bool same = more.Count >= steps.Count && steps.Select(s => s.Path).SequenceEqual(more.Take(steps.Count).Select(s => s.Path));
					if (same)
					{
						After = more.Skip(steps.Count).Select(s => new FlowStep { Path = s.Path, Frame = -1, After = true }).ToList();
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_FLOW the turns after the cast couldn't be traced: " + exception.Message);
				}
			}
			return record;
		}

		/// <summary>Whether an ability's own modifiers have events (actions that may run on the turns after the cast).</summary>
		public static bool OwnEvents(OrderedJson json)
		{
			OrderedJson modifiers = json?[AdvancedFormat.ModifiersField];
			return modifiers != null && modifiers.IsObject && modifiers.Members.Any(m => m.Value.IsObject && m.Value.Members.Any(e => AdvancedFormat.IsEventName(e.Key) && !e.Key.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal)));
		}

		/// <summary>What is lit now for a draft on a live stage at a time (Time.time): nothing when the trace is of another draft; while stepping, the steps up to the one shown (it running); while the cast plays on the stage, the steps whose frame it has reached (those just reached running); once it is over (or outside Play mode, or without a stage), every step of the cast, then those of the turns after it one by one.</summary>
		public FlowLit Lit(AbilityLiveStage live, AbilityDraft draft, float now)
		{
			FlowLit lit = new FlowLit();
			if (!IsOf(draft))
			{
				return lit;
			}
			lit.Traced = true;
			List<FlowStep> all = All;
			int upto;
			if (StepAt >= 0 && all.Count > 0)
			{
				upto = Math.Min(StepAt + 1, all.Count);
				lit.Running.Add(all[upto - 1].Path);
			}
			else
			{
				bool playing = Application.isPlaying && live?.Playing != null && ReferenceEquals(live.Playing.Record, Record) && !live.Playing.Done;
				if (playing)
				{
					DoneAt = -1f;
					lit.Playing = true;
					float speed = Mathf.Max(0.05f, live.Stage != null ? live.Stage.CastSpeed : 1f);
					float frame = (now - PlayedAt) * speed * StageCast.FramesPerSecond;
					upto = Steps.Count(s => s.Frame <= frame);
					foreach (FlowStep step in Steps.Take(upto).Where(s => s.Frame > frame - RunningFrames))
					{
						lit.Running.Add(step.Path);
					}
				}
				else
				{
					int after = After.Count;
					if (Application.isPlaying && PlayedAt >= 0f && After.Count > 0)
					{
						if (DoneAt < 0f)
						{
							DoneAt = now;
						}
						after = Math.Min(After.Count, (int)((now - DoneAt) / AfterSeconds) + 1);
						if (after < After.Count || now - DoneAt < After.Count * AfterSeconds)
						{
							lit.Running.Add(After[after - 1].Path);
						}
					}
					upto = Steps.Count + after;
				}
			}
			lit.Lit = upto;
			foreach (FlowStep step in all.Take(upto))
			{
				lit.Ran[step.Path] = lit.Ran.TryGetValue(step.Path, out int count) ? count + 1 : 1;
			}
			return lit;
		}
	}
}
