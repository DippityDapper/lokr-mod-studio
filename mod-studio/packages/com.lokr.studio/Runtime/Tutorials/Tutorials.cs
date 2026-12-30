using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The tutorial engine: at most one tutorial runs at a time, at one of its steps; a step done by an event ticks itself off when the program raises that event (StudioEvents) and the next step shows, a step to read goes on with Next, and any step can be passed over (Next) or gone back to (Back); past the last step the tutorial is finished until it is closed. Every change is saved (TutorialProgress), so a tutorial started again (or the program started again) goes on where it was; Start again begins it anew. It never blocks the program: the modder can do anything meanwhile and come back. TutorialOverlay shows it; the Tutorials menu (TutorialsDialog) starts it. Docs: docs/tutorials/README.md.</summary>
	public static class Tutorials
	{
		private static bool listening;

		/// <summary>The tutorial running, or null.</summary>
		public static Tutorial Running { get; private set; }

		/// <summary>The index of the step shown (Running's step count once it is finished).</summary>
		public static int StepIndex { get; private set; }

		/// <summary>The step shown, or null when none runs or it is finished.</summary>
		public static TutorialStep Step => Running != null && StepIndex < Running.Steps.Count ? Running.Steps[StepIndex] : null;

		/// <summary>Whether the tutorial running is past its last step.</summary>
		public static bool Finished => Running != null && StepIndex >= Running.Steps.Count;

		/// <summary>Whether its card is folded away to a small button (it still ticks its steps off).</summary>
		public static bool Hidden { get; private set; }

		/// <summary>The step an event ticked off last, while the next one is shown (null once the modder moves on by hand).</summary>
		public static TutorialStep JustDone { get; private set; }

		/// <summary>When JustDone was ticked off (Time.realtimeSinceStartup).</summary>
		public static float JustDoneAt { get; private set; }

		private static TutorialStep problemFor;

		private static string problem;

		/// <summary>Why the step shown can't tick yet although the modder did it (their art was read but can't be used as it is: art.unusable, for a step done by art.imported or art.updated), in words; null otherwise, and once the step changes.</summary>
		public static string Problem => problemFor != null && problemFor == Step ? problem : null;

		/// <summary>Raised after each change: started, a step on, back, finished, folded, closed.</summary>
		public static event Action Changed;

		/// <summary>Whether what a step done by an event asks for is true already (the game connected, the page or dialog it opens shown), as the overlay knows it; null knows nothing. A step reached going on (started, resumed, ticked off or passed) that is done already ticks itself off at once; going Back to one doesn't.</summary>
		public static Func<TutorialStep, bool> AlreadyDone;

		/// <summary>Starts listening to the program's events (once).</summary>
		public static void Listen()
		{
			if (!listening)
			{
				listening = true;
				StudioEvents.Raised += Heard;
			}
		}

		/// <summary>Starts a built-in tutorial by its id (Start); whether there is one.</summary>
		public static bool Start(string id, bool again = false)
		{
			Tutorial tutorial = TutorialLibrary.Find(id);
			if (tutorial == null)
			{
				Debug.LogWarning("STUDIO_TUTORIALS there is no tutorial " + id);
				return false;
			}
			Start(tutorial, again);
			return true;
		}

		/// <summary>Runs a tutorial: where it was left (its saved step), or from its first step when again, when it was finished or never started.</summary>
		public static void Start(Tutorial tutorial, bool again = false)
		{
			if (tutorial == null)
			{
				return;
			}
			Listen();
			TutorialRecord record = TutorialProgress.Of(tutorial.Id);
			if (again || record.Finished)
			{
				record.Done.Clear();
				record.Skipped.Clear();
				record.Finished = false;
				record.At = null;
			}
			int at = record.At == null ? 0 : tutorial.IndexOf(record.At);
			Running = tutorial;
			StepIndex = Math.Max(0, at);
			Hidden = false;
			JustDone = null;
			TickDone(record);
			Saved();
		}

		/// <summary>Goes on to the next step (finished after the last): a step to read is then done, a step done by an event skipped.</summary>
		public static void Next()
		{
			if (Running == null || Finished)
			{
				return;
			}
			JustDone = null;
			Advance(!Step.ByEvent);
		}

		/// <summary>Goes back to the step before (the one shown left as it is).</summary>
		public static void Back()
		{
			if (Running == null || StepIndex == 0)
			{
				return;
			}
			JustDone = null;
			StepIndex = Math.Min(StepIndex, Running.Steps.Count) - 1;
			TutorialRecord record = TutorialProgress.Of(Running.Id);
			record.Finished = false;
			record.At = Running.Steps[StepIndex].Id;
			Saved();
		}

		/// <summary>Folds the card away to a small button, or opens it again.</summary>
		public static void Hide(bool hidden)
		{
			if (Running == null || Hidden == hidden)
			{
				return;
			}
			Hidden = hidden;
			Saved();
		}

		/// <summary>Closes the tutorial running; its progress is kept for next time.</summary>
		public static void Close()
		{
			if (Running == null)
			{
				return;
			}
			Running = null;
			StepIndex = 0;
			Hidden = false;
			JustDone = null;
			Saved();
		}

		/// <summary>Forgets the tutorial running without saving anything, as when the program quits (tests).</summary>
		public static void Reset()
		{
			Running = null;
			StepIndex = 0;
			Hidden = false;
			JustDone = null;
			Changed?.Invoke();
		}

		/// <summary>Goes on with the tutorial that ran when the program last saved, at its step and folded as it was (the program's start).</summary>
		public static void Resume()
		{
			string id = TutorialProgress.Active;
			Tutorial tutorial = id == null ? null : TutorialLibrary.Find(id);
			if (tutorial == null || TutorialProgress.Of(id).Finished)
			{
				return;
			}
			bool folded = TutorialProgress.Hidden;
			Start(tutorial);
			Hide(folded);
		}

		/// <summary>The tutorials a tutorial builds on that aren't finished yet, in its order.</summary>
		public static List<Tutorial> NeedsLeft(Tutorial tutorial)
		{
			return tutorial == null ? new List<Tutorial>() : tutorial.Needs.Select(TutorialLibrary.Find).Where(t => t != null && !TutorialProgress.Of(t.Id).Finished).ToList();
		}

		/// <summary>The titles of tutorials, as a list in words.</summary>
		public static string TitlesOf(IEnumerable<Tutorial> tutorials)
		{
			return StudioText.List(tutorials.Select(t => "<b>" + Words(t.Title) + "</b>"));
		}

		/// <summary>How many of a tutorial's steps were done (skipped ones not counted; all of them once it is finished).</summary>
		public static int DoneCount(Tutorial tutorial)
		{
			if (tutorial == null)
			{
				return 0;
			}
			TutorialRecord record = TutorialProgress.Of(tutorial.Id);
			return record.Finished ? tutorial.Steps.Count : tutorial.Steps.Count(s => record.Done.Contains(s.Id));
		}

		/// <summary>An event of the program's: when it does the step shown, that step is ticked off and the next shown; when the step shown is one to read and the event does the step after it (the modder read on and did it, as making the character while the gallery's step shows), both are ticked off; art.unusable for a step done by reading art keeps why (Problem), until art is read that can be used.</summary>
		public static void Heard(StudioEvent raised)
		{
			TutorialStep step = Step;
			if (step != null && raised != null && raised.Id == "art.unusable" && (step.DoneEvent == "art.imported" || step.DoneEvent == "art.updated") && step.DoneWith.All(w => raised.Detail(w.Key) == w.Value || w.Key != "format"))
			{
				problemFor = step;
				problem = raised.Detail("why");
				Changed?.Invoke();
				return;
			}
			if (step != null && raised != null && problemFor == step && (raised.Id == "art.imported" || raised.Id == "art.updated"))
			{
				problemFor = null;
				Changed?.Invoke();
			}
			if (step != null && !step.ByEvent && raised != null && StepIndex + 1 < Running.Steps.Count && Running.Steps[StepIndex + 1].DoneBy(raised))
			{
				Advance(true);
				step = Step;
			}
			if (step == null || !step.DoneBy(raised))
			{
				return;
			}
			JustDone = step;
			JustDoneAt = Time.realtimeSinceStartup;
			Advance(true);
		}

		/// <summary>The step shown done (or skipped), the next one shown (or finished).</summary>
		private static void Advance(bool done)
		{
			TutorialRecord record = TutorialProgress.Of(Running.Id);
			string id = Running.Steps[StepIndex].Id;
			if (done)
			{
				record.Done.Add(id);
				record.Skipped.Remove(id);
			}
			else if (!record.Done.Contains(id))
			{
				record.Skipped.Add(id);
			}
			StepIndex++;
			TickDone(record);
			Saved();
		}

		/// <summary>Ticks off, one after another, the steps from the one shown on that are done already (AlreadyDone), the last of them said done on the next step's card, then notes where the tutorial is (finished past its last step).</summary>
		private static void TickDone(TutorialRecord record)
		{
			while (StepIndex < Running.Steps.Count && IsDoneAlready(Running.Steps[StepIndex]))
			{
				TutorialStep step = Running.Steps[StepIndex];
				record.Done.Add(step.Id);
				record.Skipped.Remove(step.Id);
				JustDone = step;
				JustDoneAt = Time.realtimeSinceStartup;
				StepIndex++;
			}
			if (StepIndex >= Running.Steps.Count)
			{
				record.Finished = true;
				record.At = null;
			}
			else
			{
				record.At = Running.Steps[StepIndex].Id;
			}
		}

		/// <summary>Whether a step done by an event is done already, as AlreadyDone says (a failure in it logged and taken as not).</summary>
		private static bool IsDoneAlready(TutorialStep step)
		{
			if (step == null || !step.ByEvent || AlreadyDone == null)
			{
				return false;
			}
			try
			{
				return AlreadyDone(step);
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_TUTORIALS couldn't tell whether " + step.Id + " is done already: " + exception);
				return false;
			}
		}

		/// <summary>Keeps the progress and tells the overlay.</summary>
		private static void Saved()
		{
			TutorialProgress.Save(Running != null && !Finished ? Running.Id : null, Hidden);
			Changed?.Invoke();
		}

		/// <summary>The text of a key of the language files named by a tutorial (in the language in use, else English, else "[missing: key]" with an error logged once), its placeholders filled with the words' texts in bold.</summary>
		public static string Words(string key, IReadOnlyDictionary<string, string> words = null)
		{
			string text = Text(key);
			if (words == null || words.Count == 0)
			{
				return text;
			}
			return StudioText.Fill(text, words.Select(w => (w.Key, (object)("<b>" + Text(w.Value) + "</b>"))).ToArray());
		}

		private static readonly HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal);

		private static string Text(string key)
		{
			string text = key == null ? null : StudioText.Current.TextOf(key) ?? StudioText.Source.TextOf(key);
			if (text != null)
			{
				return text;
			}
			if (missing.Add(key ?? ""))
			{
				Debug.LogError("STUDIO_TUTORIALS no text for the key " + key + " (add it to Resources/StudioText/en.json)");
			}
			return StudioText.MissingText.Replace("{key}", key ?? "");
		}
	}
}
