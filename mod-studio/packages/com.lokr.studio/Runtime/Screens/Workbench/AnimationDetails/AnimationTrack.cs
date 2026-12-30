using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio
{
	/// <summary>One animation as the timeline shows it, whatever the body: its name as the body has it, its frames (with their pictures' files for a flipbook), its frames a second, the events each frame fires, whether it loops, whether its events are the game's defaults and whether it can be changed.</summary>
	public sealed class AnimationTrack
	{
		/// <summary>Its name, as the body has it (Stand, Attack, SpellCastA).</summary>
		public string Name = "";

		/// <summary>How many frames it has.</summary>
		public int Frames;

		/// <summary>Its frames a second (an average for a rig with frames of different lengths).</summary>
		public double Fps;

		/// <summary>The events each frame fires.</summary>
		public readonly List<List<string>> Events = new List<List<string>>();

		/// <summary>Each frame's picture file (a flipbook's), or empty.</summary>
		public readonly List<string> Files = new List<string>();

		/// <summary>Whether the game loops it.</summary>
		public bool Loops;

		/// <summary>Whether its events are the game's defaults (a flipbook naming none).</summary>
		public bool DefaultEvents;

		/// <summary>Whether its events and speed can be changed (the body is the mod's own).</summary>
		public bool Editable;

		/// <summary>How long it plays, in seconds.</summary>
		public double Seconds => Fps > 0 ? Frames / Fps : 0;

		/// <summary>The first frame an event is fired on, or -1.</summary>
		public int FrameOf(string ev)
		{
			return Events.FindIndex(e => e.Contains(ev));
		}

		/// <summary>Every event it fires, the fight's three first, each once.</summary>
		public List<string> AllEvents()
		{
			return Events.SelectMany(e => e).Distinct().OrderBy(FlipbookDetails.EventOrder).ThenBy(e => e, System.StringComparer.Ordinal).ToList();
		}

		/// <summary>A flipbook's animation.</summary>
		public static AnimationTrack Of(FlipbookAnimation a)
		{
			AnimationTrack t = new AnimationTrack { Name = a.Name, Frames = a.Frames, Fps = a.Fps, Loops = a.Loops, DefaultEvents = !a.OwnEvents, Editable = true };
			t.Files.AddRange(a.Files);
			for (int f = 0; f < a.Frames; f++)
			{
				t.Events.Add(a.EventsOn(f));
			}
			return t;
		}

		/// <summary>A mod rig's animation.</summary>
		public static AnimationTrack Of(RigAnimation a)
		{
			AnimationTrack t = new AnimationTrack { Name = a.Name, Frames = a.Frames, Fps = a.Fps, Loops = Ironhide.Legends.Model.Content.ModFlipbooks.Looping.Contains(a.Name), Editable = true };
			t.Events.AddRange(a.Events.Select(e => e.ToList()));
			return t;
		}

		/// <summary>A game rig's animation as the game built it (its frames' durations and events).</summary>
		public static AnimationTrack Of(Ironhide.ExoSkeleton.Animation a)
		{
			AnimationTrack t = new AnimationTrack { Name = a.name, Frames = a.frames == null ? 0 : a.frames.Length, Loops = a.loopsByDefault };
			double seconds = 0;
			foreach (Ironhide.ExoSkeleton.AnimationFrame frame in a.frames ?? new Ironhide.ExoSkeleton.AnimationFrame[0])
			{
				seconds += frame.time;
				t.Events.Add((frame.events ?? new List<string>()).ToList());
			}
			t.Fps = seconds > 0 ? t.Frames / seconds : 0;
			return t;
		}
	}
}
