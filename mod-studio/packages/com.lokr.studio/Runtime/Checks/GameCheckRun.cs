using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Checks
{
	/// <summary>One run of the game's own checks on a mods folder's content as the program holds it (unsaved files over what's on disk), in steps run a few milliseconds at a time across the program's frames (Step): the content read (what the game logged reading it kept whole), each unit's check (GameUnitCheck: its definition, body and skills, then its duels, each played in slices) and each ability's (GameAbilityCheck), and any steps of the program's own added (a body's frames measured); the findings gathered, with what the game logged that names a unit or ability checked. Dispose stops it, leaving nothing of a duel in the game's globals.</summary>
	public sealed class GameCheckRun : IDisposable
	{
		private readonly List<(string name, Func<double, bool> step)> steps = new List<(string, Func<double, bool>)>();

		private readonly Func<IReadOnlyDictionary<string, string>> editsOf;

		private readonly List<string> units;

		private readonly List<(string modRoot, string id)> abilities;

		private readonly List<SlicedDuel> duels = new List<SlicedDuel>();

		private int next;

		private IReadOnlyDictionary<string, string> edits = new Dictionary<string, string>();

		/// <summary>A run over a mods folder's content (edits: the unsaved files by full path, asked for when it starts) checking these units and these abilities of mods (each with its mod's folder, where its JSON is read).</summary>
		public GameCheckRun(string modsRoot, Func<IReadOnlyDictionary<string, string>> edits, IEnumerable<string> units, IEnumerable<(string modRoot, string id)> abilities)
		{
			ModsRoot = modsRoot;
			editsOf = edits ?? (() => new Dictionary<string, string>());
			this.units = (units ?? Enumerable.Empty<string>()).Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
			this.abilities = (abilities ?? Enumerable.Empty<(string, string)>()).Where(a => !string.IsNullOrEmpty(a.id)).Distinct().ToList();
			steps.Add(("read", _ => Read()));
			foreach (string unit in this.units)
			{
				steps.Add(("unit " + unit, _ => Unit(unit)));
			}
			foreach ((string modRoot, string id) in this.abilities)
			{
				steps.Add(("ability " + id, _ => Ability(modRoot, id)));
			}
		}

		/// <summary>The mods folder read.</summary>
		public string ModsRoot { get; }

		/// <summary>The content the checks read (null before its step).</summary>
		public StudioContent Content { get; private set; }

		/// <summary>What the game logged reading the content (errors, whole), the shipped game's own left out.</summary>
		public List<string> Logged { get; } = new List<string>();

		/// <summary>The units that have each ability checked (GameAbilityCheck.Users), by ability id, once its step ran.</summary>
		public Dictionary<string, List<string>> Users { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);

		/// <summary>Everything found so far.</summary>
		public List<GameFinding> Findings { get; } = new List<GameFinding>();

		/// <summary>Whether every step has run.</summary>
		public bool Done => next >= steps.Count;

		/// <summary>How many times Step was called (the frames it ran in).</summary>
		public int Slices { get; private set; }

		/// <summary>The longest one call of Step took, in milliseconds.</summary>
		public double LongestSliceMs { get; private set; }

		/// <summary>The name of the step that call was in.</summary>
		public string LongestStep { get; private set; }

		/// <summary>The time all its calls took together, in milliseconds.</summary>
		public double WorkMs { get; private set; }

		/// <summary>Each call of Step: its first step, how long it took by the wall clock, the processor time it used on its thread (its own work, without the time the computer gave other programs; the wall time where that can't be read) and whether the garbage collector ran in it.</summary>
		public List<GameCheckSlice> SliceTimes { get; } = new List<GameCheckSlice>();

		/// <summary>Adds a step of the program's own after the others: called with the milliseconds left in the frame, it returns whether it is done (else it is called again next time).</summary>
		public void Add(string name, Func<double, bool> step)
		{
			steps.Add((name, step));
		}

		/// <summary>Runs steps for about this many milliseconds (at least one piece of one step); returns whether the run is done.</summary>
		public bool Step(double budgetMs)
		{
			if (Done)
			{
				return true;
			}
			Stopwatch watch = Stopwatch.StartNew();
			double? busyAt = ThreadClock.Ms();
			int collections = GC.CollectionCount(0);
			string longest = null;
			do
			{
				(string name, Func<double, bool> step) = steps[next];
				longest = longest ?? name;
				bool finished;
				try
				{
					finished = step(Math.Max(1.0, budgetMs - watch.Elapsed.TotalMilliseconds));
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("STUDIO_GAME_CHECKS step " + name + " failed: " + exception);
					finished = true;
				}
				if (finished)
				{
					next++;
				}
			}
			while (!Done && watch.Elapsed.TotalMilliseconds < budgetMs);
			Slices++;
			WorkMs += watch.Elapsed.TotalMilliseconds;
			double? busy = busyAt.HasValue ? ThreadClock.Ms() - busyAt : null;
			SliceTimes.Add(new GameCheckSlice { Step = longest, WallMs = watch.Elapsed.TotalMilliseconds, BusyMs = busy ?? watch.Elapsed.TotalMilliseconds, Collected = GC.CollectionCount(0) != collections });
			if (watch.Elapsed.TotalMilliseconds > LongestSliceMs)
			{
				LongestSliceMs = watch.Elapsed.TotalMilliseconds;
				LongestStep = longest;
			}
			return Done;
		}

		/// <summary>Runs it to its end at once (tests, a check asked for and waited on), in slices of this many milliseconds.</summary>
		public void RunAll(double sliceMs = 8)
		{
			while (!Step(sliceMs))
			{
			}
		}

		/// <summary>Reads the content with the unsaved files laid over it, keeping what the game logged; then each error naming a unit or an ability checked (but the ability parser's own lines, said where the ability is) is a finding.</summary>
		private bool Read()
		{
			edits = editsOf() ?? new Dictionary<string, string>();
			Application.LogCallback collect = (message, stack, type) =>
			{
				if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !ShippedErrors.IsKnown(message.Split('\n')[0]))
				{
					Logged.Add(message);
				}
			};
			Application.logMessageReceived += collect;
			try
			{
				Content = StudioContent.Load(ModsRoot, edits);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_GAME_CHECKS the content couldn't be read: " + exception);
				string subject = units.FirstOrDefault() ?? abilities.Select(a => a.id).FirstOrDefault() ?? "";
				Findings.Add(GameFinding.Of(GameFindings.ReadFailed, ProblemSeverity.Error, units.Count > 0, subject).Said(exception.GetType().Name + ": " + exception.Message));
				return true;
			}
			finally
			{
				Application.logMessageReceived -= collect;
			}
			foreach (string line in Logged.Select(l => l.Split('\n')[0]).Distinct())
			{
				if (abilities.Any(a => line.StartsWith("ERROR PARSING: " + a.id + ", ", StringComparison.Ordinal)))
				{
					continue;
				}
				string unit = units.FirstOrDefault(u => Names(line, u));
				string ability = unit == null ? abilities.Select(a => a.id).FirstOrDefault(a => Names(line, a)) : null;
				if (unit != null || ability != null)
				{
					Findings.Add(GameFinding.Of(GameFindings.Logged, ProblemSeverity.Warning, unit != null, unit ?? ability).Said(line));
				}
			}
			return true;
		}

		/// <summary>Whether a logged line names an id as a word of its own (not inside a longer id).</summary>
		public static bool Names(string line, string id)
		{
			int at = line.IndexOf(id, StringComparison.Ordinal);
			while (at >= 0)
			{
				bool before = at == 0 || !(char.IsLetterOrDigit(line[at - 1]) || line[at - 1] == '_');
				int end = at + id.Length;
				bool after = end >= line.Length || !(char.IsLetterOrDigit(line[end]) || line[end] == '_');
				if (before && after)
				{
					return true;
				}
				at = line.IndexOf(id, at + 1, StringComparison.Ordinal);
			}
			return false;
		}

		/// <summary>A unit's definition, body and skills, its duels then put next (scripted, and under the AI when the AI can play it).</summary>
		private bool Unit(string unit)
		{
			if (Content == null)
			{
				return true;
			}
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_GAME_CHECKS the game's bundles didn't load: " + exception.Message);
			}
			bool hero;
			bool aiCanPlay;
			using (Content.Use())
			{
				Findings.AddRange(GameUnitCheck.Definition(unit, out hero, out aiCanPlay));
			}
			if (Findings.Any(f => f.Unit && f.Subject == unit && f.Code == GameFindings.UnitMissing))
			{
				return true;
			}
			int at = next + 1;
			steps.Insert(at++, ("duel " + unit, DuelStep(unit, hero, false)));
			if (aiCanPlay)
			{
				steps.Insert(at, ("AI duel " + unit, DuelStep(unit, hero, true)));
			}
			return true;
		}

		private Func<double, bool> DuelStep(string unit, bool hero, bool useAI)
		{
			SlicedDuel duel = null;
			return budget =>
			{
				if (duel == null)
				{
					duel = GameUnitCheck.Duel(Content.Set, unit, hero, useAI);
					duels.Add(duel);
				}
				if (!duel.Run(budget))
				{
					return false;
				}
				Findings.AddRange(GameUnitCheck.Read(duel, unit, hero, useAI));
				duel.Dispose();
				return true;
			};
		}

		private bool Ability(string modRoot, string id)
		{
			if (Content == null)
			{
				return true;
			}
			OrderedJson json = GameAbilityCheck.JsonOf(modRoot, id, edits);
			using (Content.Use())
			{
				Users[id] = GameAbilityCheck.Users(id);
				Findings.AddRange(GameAbilityCheck.Of(id, Logged, json, Users[id]));
			}
			return true;
		}

		/// <summary>Every unsaved file open in the program for a mods folder's mods, as saving would write them (full path to text), from each thing open (LiveSources: workbench characters, the ability screen); a thing that can't say is passed over with a warning.</summary>
		public static Dictionary<string, string> ProgramEdits(string modsRoot)
		{
			Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal);
			if (string.IsNullOrEmpty(modsRoot) || !System.IO.Directory.Exists(modsRoot))
			{
				return files;
			}
			foreach (StudioMod mod in StudioMods.In(modsRoot))
			{
				foreach (ILiveSource source in LiveSources.Of(mod.Root))
				{
					try
					{
						LiveFiles rendered = source.Render();
						foreach (KeyValuePair<string, string> file in rendered?.Files ?? new Dictionary<string, string>())
						{
							files[System.IO.Path.GetFullPath(System.IO.Path.Combine(mod.Root, file.Key.Replace('/', System.IO.Path.DirectorySeparatorChar)))] = file.Value;
						}
					}
					catch (Exception exception)
					{
						UnityEngine.Debug.LogWarning("STUDIO_GAME_CHECKS the unsaved files of " + source + " can't be rendered: " + exception.Message);
					}
				}
			}
			return files;
		}

		/// <summary>Stops it: any duel under way let go, nothing of it left in the game's globals, the content it read let go (its findings, users and times kept).</summary>
		public void Dispose()
		{
			foreach (SlicedDuel duel in duels)
			{
				duel.Dispose();
			}
			duels.Clear();
			next = steps.Count;
			Content = null;
		}
	}

	/// <summary>One call of GameCheckRun.Step, measured.</summary>
	public struct GameCheckSlice
	{
		/// <summary>The step it began in.</summary>
		public string Step;

		/// <summary>How long it took by the wall clock, in milliseconds.</summary>
		public double WallMs;

		/// <summary>The processor time it used on its thread, in milliseconds (the wall time where that can't be read).</summary>
		public double BusyMs;

		/// <summary>Whether the garbage collector ran during it.</summary>
		public bool Collected;
	}
}
