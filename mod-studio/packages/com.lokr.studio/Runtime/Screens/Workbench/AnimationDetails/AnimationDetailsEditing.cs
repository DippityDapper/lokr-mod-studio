using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What the body a character is drawn with lets its animation details change.</summary>
	public enum AnimationBodyKind
	{
		/// <summary>A game unit's body: shown, never changed.</summary>
		Game,
		/// <summary>A flipbook in the mod (its own art or frames): events, speeds and points in its flipbook.json; with an art source also its shadow and feet.</summary>
		Flipbook,
		/// <summary>A part rig in the mod: events, speeds and points in its rig.json.</summary>
		Rig,
		/// <summary>No body the stage can draw yet.</summary>
		None
	}

	/// <summary>The animation details of the character on the workbench, changed live: each change written into its own body's files at once (flipbook.json or rig.json through FlipbookDetails and RigDetails; what the game never reads in its art choices, FlipbookChoices, so reading the art again keeps it), the files told to a running game (LiveSources) and the workbench told its art changed (the stage draws it again); a change needing the frames written again (the shadow, the feet) has its art written again from the last reading (ArtWatcher.Rewrite). Writes wait while the art is being written (so neither undoes the other): Flush runs them from the program's update loop.</summary>
	public sealed class AnimationDetailsEditing
	{
		/// <summary>The fewest frames a second an animation is played at.</summary>
		public const int LeastFps = 1;

		/// <summary>The most frames a second an animation is played at (the game's frame rate).</summary>
		public const int MostFps = 60;

		/// <summary>The fewest frames a second a typed speed takes.</summary>
		public const double LeastTypedFps = 0.1;

		/// <summary>The most frames a second a typed speed takes (past the game's frame rate, frames are skipped as it plays).</summary>
		public const double MostTypedFps = 240;

		/// <summary>Changes waiting for the art's writing to end.</summary>
		private readonly List<Func<IEnumerable<string>>> waiting = new List<Func<IEnumerable<string>>>();

		/// <summary>The character's session on the workbench.</summary>
		public WorkbenchSession Session { get; }

		/// <summary>The details of the character on a workbench session.</summary>
		public AnimationDetailsEditing(WorkbenchSession session)
		{
			Session = session;
		}

		/// <summary>The body's folder in the mod (a full path), or null for a game body.</summary>
		public string Folder
		{
			get
			{
				CharacterBody body = Session.Draft.Body;
				if (body == null || body.Kind == BodyKind.Game || body.Kind == BodyKind.None || string.IsNullOrEmpty(body.Folder))
				{
					return null;
				}
				return Path.Combine(Session.ModRoot, body.Folder.Replace('/', Path.DirectorySeparatorChar));
			}
		}

		/// <summary>The body's unit name (its folder's name), or null for a game body.</summary>
		public string Unit => Folder == null ? null : Path.GetFileName(Folder);

		/// <summary>What the body lets be changed: a repainted game body is the game's (its animations and timing are the game unit's, only its pictures are painted over).</summary>
		public AnimationBodyKind Kind
		{
			get
			{
				CharacterBody body = Session.Draft.Body;
				if (body == null || body.Kind == BodyKind.None)
				{
					return AnimationBodyKind.None;
				}
				if (body.Kind == BodyKind.Game || body.Kind == BodyKind.Repaint)
				{
					return AnimationBodyKind.Game;
				}
				string folder = Folder;
				if (folder != null && RigDetails.Is(folder))
				{
					return AnimationBodyKind.Rig;
				}
				return folder != null && FlipbookDetails.Is(folder) ? AnimationBodyKind.Flipbook : AnimationBodyKind.None;
			}
		}

		/// <summary>Whether its body is the mod's own, so its details can be changed.</summary>
		public bool Editable => Kind == AnimationBodyKind.Flipbook || Kind == AnimationBodyKind.Rig;

		/// <summary>Whether its body is drawn from art read live (a Krita or Aseprite file, a folder of frames), so the frames can be written again with a shadow or the feet lined up.</summary>
		public bool HasArtSource => Session.Watcher != null && Kind == AnimationBodyKind.Flipbook;

		/// <summary>The body's flipbook as its files are now, or null when it isn't one.</summary>
		public FlipbookDetails Flipbook()
		{
			return Kind == AnimationBodyKind.Flipbook ? FlipbookDetails.Read(Folder) : null;
		}

		/// <summary>The body's part rig as its rig.json is now, or null when it isn't one.</summary>
		public RigDetails Rig()
		{
			return Kind == AnimationBodyKind.Rig ? RigDetails.Read(Folder) : null;
		}

		/// <summary>The art's choices (shadow, feet, chosen speeds, placed points), or null for a body not made from art in the mod.</summary>
		public FlipbookChoices Choices()
		{
			return Kind == AnimationBodyKind.Flipbook ? FlipbookChoices.Of(Session.ModRoot, Unit) : null;
		}

		/// <summary>Whether changes wait for the art's writing to end.</summary>
		public bool Waiting => waiting.Count > 0;

		/// <summary>Puts an event of an animation on a frame (its nearest marker moved there, or the event added).</summary>
		public void SetEvent(string animation, string ev, int frame)
		{
			Change(() => Kind == AnimationBodyKind.Rig ? RigDetails.SetEvent(Folder, animation, ev, frame) : FlipbookDetails.SetEvent(Folder, animation, ev, frame), SettingsFile);
		}

		/// <summary>Moves one frame of an event of an animation to another, its other frames kept.</summary>
		public void MoveEvent(string animation, string ev, int from, int to)
		{
			Change(() => Kind == AnimationBodyKind.Rig ? RigDetails.MoveEvent(Folder, animation, ev, from, to) : FlipbookDetails.MoveEvent(Folder, animation, ev, from, to), SettingsFile);
		}

		/// <summary>Why the body's settings file can't be read (so nothing is changed until it is fixed), or null.</summary>
		public string Problem => Kind == AnimationBodyKind.Rig ? Rig().Problem : Kind == AnimationBodyKind.Flipbook ? Flipbook().Problem : null;

		/// <summary>The body's settings file's name (flipbook.json or rig.json).</summary>
		public string SettingsName => Kind == AnimationBodyKind.Rig ? RigDetails.File : FlipbookWriter.SettingsFile;

		/// <summary>Takes an event out of an animation.</summary>
		public void RemoveEvent(string animation, string ev)
		{
			Change(() => Kind == AnimationBodyKind.Rig ? RigDetails.RemoveEvent(Folder, animation, ev) : FlipbookDetails.RemoveEvent(Folder, animation, ev), SettingsFile);
		}

		/// <summary>Gives a flipbook's animation the game's default events again.</summary>
		public void ResetEvents(string animation)
		{
			Change(() => Kind == AnimationBodyKind.Flipbook && FlipbookDetails.ResetEvents(Folder, animation), SettingsFile);
		}

		/// <summary>Plays an animation at so many frames a second (kept within LeastTypedFps and MostTypedFps, to two decimals), kept over the art's own when the art is read again.</summary>
		public void SetFps(string animation, double fps)
		{
			fps = Math.Round(Math.Max(LeastTypedFps, Math.Min(MostTypedFps, fps)), 2);
			if (Kind == AnimationBodyKind.Rig)
			{
				Change(() => RigDetails.SetFps(Folder, animation, fps), SettingsFile);
				return;
			}
			Change(() =>
			{
				FlipbookChoices choices = Choices();
				choices.SetFps(animation, fps);
				choices.Save();
				return FlipbookDetails.SetFps(Folder, animation, fps);
			}, SettingsFile);
		}

		/// <summary>Whether an animation's speed was chosen here rather than the art's own.</summary>
		public bool ChosenFps(string animation)
		{
			FlipbookChoices choices = Choices();
			return choices != null && choices.FpsOf(animation) > 0;
		}

		/// <summary>Gives an animation the art's own speed again: the choice forgotten and the art written again.</summary>
		public void ArtFps(string animation)
		{
			Change(() =>
			{
				FlipbookChoices choices = Choices();
				if (choices == null)
				{
					return false;
				}
				choices.SetFps(animation, 0);
				choices.Save();
				Session.Watcher?.Rewrite();
				return true;
			}, SettingsFile);
		}

		/// <summary>Places a flipbook's attach point (fractions of the frame from its bottom left), kept over an art program's slice from now on (in the art's own pixels: the written frames' divided by the scale they were written at).</summary>
		public void SetPoint(string point, double x, double y)
		{
			Change(() =>
			{
				FlipbookChoices choices = Choices();
				if (choices != null)
				{
					FlipbookDetails now = FlipbookDetails.Read(Folder);
					choices.SetPlaced(point, true);
					if (now.Width > 0 && now.Height > 0)
					{
						double scale = FlipbookWriter.ScaleOf(Session.ModRoot, Unit);
						choices.SetPlacedAt(point, (Math.Max(-1, Math.Min(2, x)) - now.PivotX) * now.Width / scale, (Math.Max(-1, Math.Min(2, y)) - now.PivotY) * now.Height / scale);
					}
					choices.Save();
				}
				return FlipbookDetails.SetPoint(Folder, point, x, y);
			}, SettingsFile);
		}

		/// <summary>Moves a part rig's attach point by so many of its pixels (right and up) in every frame; one it hasn't is added.</summary>
		public void MoveRigPoint(string point, double right, double up)
		{
			Change(() => RigDetails.MovePoint(Folder, point, right, up), SettingsFile);
		}

		/// <summary>Adds an attach point of the mod's own (its effects can then start there): on a flipbook at its middle, on a rig at its root.</summary>
		public void AddPoint(string point)
		{
			if (Kind == AnimationBodyKind.Rig)
			{
				MoveRigPoint(point, 0, 0);
				return;
			}
			SetPoint(point, 0.5, 0.5);
		}

		/// <summary>Takes out an attach point of the mod's own from a flipbook.</summary>
		public void RemovePoint(string point)
		{
			Change(() =>
			{
				FlipbookChoices choices = Choices();
				if (choices != null)
				{
					choices.SetPlaced(point, false);
					choices.Save();
				}
				return FlipbookDetails.RemovePoint(Folder, point);
			}, SettingsFile);
		}

		/// <summary>Gives a flipbook the game's default attach points again (an art program's slices place theirs once the art is read again).</summary>
		public void ResetPoints()
		{
			Change(() =>
			{
				FlipbookChoices choices = Choices();
				if (choices != null)
				{
					foreach (string point in FlipbookDetails.Read(Folder).Points.Select(p => p.Name))
					{
						choices.SetPlaced(point, false);
					}
					choices.Save();
				}
				bool changed = FlipbookDetails.ResetPoints(Folder);
				Session.Watcher?.Rewrite();
				return changed;
			}, SettingsFile);
		}

		/// <summary>The ground shadow's size (1 its usual size), or 0 when there is none.</summary>
		public double Shadow => Choices()?.Shadow ?? 0;

		/// <summary>Draws a ground shadow of a size under the frames (0: none), the art written again.</summary>
		public void SetShadow(double size)
		{
			Rewrite(choices => choices.Shadow = size);
		}

		/// <summary>Whether standing frames' feet are lined up on the ground line.</summary>
		public bool FeetOnGround => Choices()?.FeetOnGround ?? false;

		/// <summary>The standing frames whose feet are off the ground line: as the art was last written (measured before its shadow), else as the flipbook's frames are.</summary>
		public List<FeetOff> FeetOff()
		{
			if (HasArtSource && Session.ArtReport != null && Session.ArtReport.Wrote)
			{
				return Session.ArtReport.FeetOff.ToList();
			}
			return FlipbookFeet.Check(Flipbook());
		}

		/// <summary>Lines the standing frames' feet up on the ground line, or not, the art written again.</summary>
		public void SetFeetOnGround(bool on)
		{
			Rewrite(choices => choices.FeetOnGround = on);
		}

		/// <summary>Writes the picture of every animation into the mod's contact sheet folder; its path, or null when the body has no frames.</summary>
		public string ContactSheet()
		{
			FlipbookDetails flipbook = Flipbook();
			return flipbook == null ? null : FlipbookContactSheet.Write(Session.ModRoot, Unit, flipbook, WorkbenchAnimations.BodyLabel);
		}

		/// <summary>Runs the changes still waiting, waiting for the art's writing to end first (the page is going).</summary>
		public void FlushNow()
		{
			if (waiting.Count == 0)
			{
				return;
			}
			Session.Watcher?.Wait();
			Flush();
		}

		/// <summary>Runs the changes waiting, unless the art is being written (from the program's update loop).</summary>
		public void Flush()
		{
			if (waiting.Count == 0 || (Session.Watcher != null && Session.Watcher.Busy))
			{
				return;
			}
			List<Func<IEnumerable<string>>> now = waiting.ToList();
			waiting.Clear();
			List<string> touched = new List<string>();
			string refused = null;
			foreach (Func<IEnumerable<string>> change in now)
			{
				try
				{
					touched.AddRange(change());
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					Debug.LogWarning("STUDIO_ANIMATION_DETAILS a change couldn't be written: " + exception.Message);
					refused = StudioText.Sentence(StudioText.Get("anim_details.not_written")) + " " + ModChange.Said(exception, Session.ModRoot);
				}
			}
			WriteProblem = refused;
			if (touched.Count > 0)
			{
				LiveSources.Touch(Session.ModRoot, touched.Distinct());
			}
			if (touched.Count > 0 || refused != null)
			{
				Session.Written(WorkbenchChange.Art);
			}
		}

		/// <summary>Why the last change couldn't be written into the body's files (in Mod Studio's words: nothing of it was), or null once one was.</summary>
		public string WriteProblem { get; private set; }

		/// <summary>The body's settings file (flipbook.json or rig.json).</summary>
		private string SettingsFile => Path.Combine(Folder ?? "", Kind == AnimationBodyKind.Rig ? RigDetails.File : FlipbookWriter.SettingsFile);

		/// <summary>Queues a change of the body's own files (written now unless the art is being written); nothing for a game body.</summary>
		private void Change(Func<bool> change, string file)
		{
			if (!Editable)
			{
				return;
			}
			waiting.Add(() => change() ? new[] { file } : Enumerable.Empty<string>());
			Flush();
		}

		/// <summary>Changes the art's choices and writes the art again from its last reading.</summary>
		private void Rewrite(Action<FlipbookChoices> change)
		{
			if (!HasArtSource)
			{
				return;
			}
			waiting.Add(() =>
			{
				FlipbookChoices choices = Choices();
				change(choices);
				ModChange.Check(new[] { choices.Path, SettingsFile }, null, Session.ModRoot);
				if (choices.Save())
				{
					Session.Watcher?.Rewrite();
				}
				return Enumerable.Empty<string>();
			});
			Flush();
		}
	}
}
