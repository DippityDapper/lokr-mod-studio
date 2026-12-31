using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Repaint;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench session's undo and redo: each change remembered as a moment of the character (every value it models, the level shown, the art it watches, its size, what its animations play as), up to MostRemembered; a change of body also keeps a copy of the body's frames and of its art settings as they were (both are written over when new art is read: the settings keep the scale its frames were written at), so undoing it brings the old body back as it was, at its size, even when it was a folder of frames. Undoing back to the moment last saved makes it saved again.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>The most changes remembered for undo.</summary>
		public const int MostRemembered = 100;

		/// <summary>One moment of the character: its values, the level shown, the art it watched (and whether a repaint's paint file), its size, what its animations played as (FlipbookChoices.RolesText), how its art was read and drawn (FlipbookChoices.ArtText), its revision, and a copy of its body's frames and its art settings' bytes (null: it had none) when they were written over after it.</summary>
		private sealed class Moment
		{
			public CharacterDraft Draft;

			public int Level;

			public string ArtSource;

			public bool Repaint;

			public double? Size;

			public string Roles;

			public string ArtChoices;

			public int Revision;

			public string Frames;

			public byte[] ArtSettings;
		}

		private static int lastRevision;

		private readonly List<Moment> history = new List<Moment>();

		private readonly List<Moment> undone = new List<Moment>();

		private Moment now;

		private bool restoring;

		/// <summary>Whether there is a change to undo.</summary>
		public bool CanUndo => history.Count > 0;

		/// <summary>Whether there is a change undone to do again.</summary>
		public bool CanRedo => undone.Count > 0;

		/// <summary>A new revision number, never given before this run.</summary>
		private static int NextRevision()
		{
			return ++lastRevision;
		}

		private Moment Capture()
		{
			return new Moment
			{
				Draft = Draft.CloneValues(),
				Level = Level,
				ArtSource = watcher?.Importer.Source,
				Repaint = watcher?.Importer is RepaintImporter,
				Size = Watcher != null ? SizePercent : null,
				Roles = RolesNow,
				ArtChoices = ArtChoicesNow,
				Revision = revision
			};
		}

		/// <summary>Remembers the moment before a change (the one held since the last change) and holds the moment after it; what was undone can't be done again from now.</summary>
		private void Remember()
		{
			if (restoring)
			{
				return;
			}
			if (now != null)
			{
				history.Add(now);
				while (history.Count > MostRemembered)
				{
					Drop(history[0]);
					history.RemoveAt(0);
				}
			}
			foreach (Moment gone in undone)
			{
				Drop(gone);
			}
			undone.Clear();
			now = Capture();
		}

		/// <summary>Holds the moment as it is now without remembering a change (the session made or read).</summary>
		private void Hold()
		{
			now = Capture();
		}

		/// <summary>Goes back one change; returns whether there was one.</summary>
		public bool Undo()
		{
			if (!CanUndo)
			{
				return false;
			}
			Moment target = history[history.Count - 1];
			if (RestoreBlocked(target))
			{
				return false;
			}
			history.RemoveAt(history.Count - 1);
			Moment from = now ?? Capture();
			Restore(target, from);
			undone.Add(from);
			StudioEvents.Raise("character.undone", ("id", Draft.Id));
			return true;
		}

		/// <summary>Does the last change undone again; returns whether there was one.</summary>
		public bool Redo()
		{
			if (!CanRedo)
			{
				return false;
			}
			Moment target = undone[undone.Count - 1];
			if (RestoreBlocked(target))
			{
				return false;
			}
			undone.RemoveAt(undone.Count - 1);
			Moment from = now ?? Capture();
			Restore(target, from);
			history.Add(from);
			return true;
		}

		/// <summary>Whether bringing a moment back would write into the mod where the computer won't let Mod Studio (its body's frames put back, its art's size): then nothing is brought back and WriteProblem says why; checked before Undo and Redo change anything.</summary>
		private bool RestoreBlocked(Moment target)
		{
			List<string> writes = new List<string>();
			List<string> deletes = new List<string>();
			bool body = !SameBody(Draft.Body, target.Draft.Body) || (watcher?.Importer.Source) != target.ArtSource;
			if (body && target.Frames != null)
			{
				deletes.Add(FramesFolder);
				writes.Add(Path.Combine(FramesFolder, "frame.png"));
				writes.Add(ArtSettingsPath);
			}
			if (target.Size.HasValue && Watcher != null && SizePercent.HasValue && Math.Abs(SizePercent.Value - target.Size.Value) > 0.05 && FlipbookSettingsPath != null)
			{
				writes.Add(FlipbookSettingsPath);
			}
			if (!body && HasRoles && (RolesNow != target.Roles || ArtChoicesNow != target.ArtChoices))
			{
				writes.Add(FlipbookChoices.FileOf(ModRoot, ArtImporter.Unit));
			}
			List<string> blocked = ModChange.Blocked(writes, deletes);
			if (blocked.Count == 0)
			{
				return false;
			}
			WriteProblem = ModChange.Said(new ModChangeBlocked(blocked, ModRoot), ModRoot);
			return true;
		}

		/// <summary>Brings a moment back (from: the moment it leaves, given a copy of the body's frames when the body changes): its values, level and size; its body's frames, art settings and the art it watched when its body differs (an import of the art left still running ended first, its result dropped).</summary>
		private void Restore(Moment target, Moment from)
		{
			restoring = true;
			try
			{
				bool body = !SameBody(Draft.Body, target.Draft.Body) || (watcher?.Importer.Source) != target.ArtSource;
				if (body)
				{
					watcher?.Stop();
					KeepFrames(from);
				}
				Lokr.Studio.Effects.VariantDraft lookBefore = BodyLooks.Of(Draft)?.Clone();
				Draft.TakeValues(target.Draft);
				RestoreLook(lookBefore);
				Level = Math.Max(0, Math.Min(target.Level, Draft.Levels.Count - 1));
				if (body)
				{
					if (target.Frames != null)
					{
						PutFrames(target.Frames);
						PutArtSettings(target.ArtSettings);
					}
					SizeWanted = false;
					watcher = null;
					ArtReport = null;
					ArtUpdate = null;
					if (target.ArtSource != null && (File.Exists(target.ArtSource) || Directory.Exists(target.ArtSource)))
					{
						Watch(target.Repaint ? (IArtImporter)new RepaintImporter(target.ArtSource, ModRoot, Draft.Body.MetaExo) : new ArtImporter(target.ArtSource, ModRoot, Draft.Body.MetaExo));
					}
					else
					{
						ReadArtSource();
					}
				}
				if (target.Size.HasValue && Watcher != null && SizePercent.HasValue && Math.Abs(SizePercent.Value - target.Size.Value) > 0.05)
				{
					SetSizePercent(target.Size.Value);
				}
				if (!body)
				{
					RestoreRoles(target.Roles);
					RestoreArtChoices(target.ArtChoices);
				}
				revision = target.Revision;
				now = target;
				Refresh(WorkbenchChange.Kind);
				if (body)
				{
					Refresh(WorkbenchChange.Body);
				}
			}
			finally
			{
				restoring = false;
			}
		}

		private static bool SameBody(CharacterBody a, CharacterBody b)
		{
			return a.Kind == b.Kind && a.Model == b.Model && a.MetaExo == b.MetaExo && a.Folder == b.Folder && a.Sources.SequenceEqual(b.Sources);
		}

		/// <summary>The folder in the mod its own art's frames are written to (assets/units/&lt;its id&gt;Body).</summary>
		private string FramesFolder => Path.Combine(ModRoot, "assets", "units", Draft.Id + "Body");

		/// <summary>The body's art settings file in the mod (source/studio/art/&lt;its id&gt;Body.json: the scale its frames were written at, its detail and other choices).</summary>
		private string ArtSettingsPath => FlipbookWriter.ArtSettingsFile(ModRoot, Draft.Id + "Body");

		/// <summary>Keeps a copy of the body's frames and art settings as they are in the moment held, before a change of body writes over them (an import of its art still running ended first, its result dropped).</summary>
		private void KeepBody()
		{
			if (now != null && !restoring)
			{
				watcher?.Stop();
				KeepFrames(now);
			}
		}

		private void KeepFrames(Moment moment)
		{
			if (moment.Frames != null)
			{
				return;
			}
			string folder = FramesFolder;
			string copy = Path.Combine(Application.temporaryCachePath, "workbench-undo", Guid.NewGuid().ToString("N"));
			try
			{
				Directory.CreateDirectory(copy);
				if (Directory.Exists(folder))
				{
					CopyFolder(folder, copy);
				}
				moment.ArtSettings = File.Exists(ArtSettingsPath) ? File.ReadAllBytes(ArtSettingsPath) : null;
				moment.Frames = copy;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_WORKBENCH couldn't keep the body's frames for undo: " + exception.Message);
			}
		}

		/// <summary>Puts a kept copy of the body's frames back (an empty copy: the folder taken away).</summary>
		private void PutFrames(string copy)
		{
			string folder = FramesFolder;
			try
			{
				List<string> touched = Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToList() : new List<string>();
				if (Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}
				if (Directory.Exists(copy) && Directory.EnumerateFileSystemEntries(copy).Any())
				{
					CopyFolder(copy, folder);
					touched.AddRange(Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
				}
				Draft.Body.Animations = Draft.Body.Kind == BodyKind.Game || Draft.Body.Kind == BodyKind.Repaint ? Draft.Body.Animations : CharacterFiles.FlipbookAnimations(ModRoot, Draft.Body.Folder);
				LiveSources.Touch(ModRoot, touched.Distinct());
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_WORKBENCH couldn't put the body's frames back: " + exception.Message);
			}
		}

		/// <summary>Puts the body's art settings back as a moment kept them (null: the file taken away), so its art read again is written at the scale it had.</summary>
		private void PutArtSettings(byte[] bytes)
		{
			string path = ArtSettingsPath;
			try
			{
				if (bytes == null)
				{
					if (File.Exists(path))
					{
						File.Delete(path);
					}
					return;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				FlipbookWriter.WriteIfChanged(path, bytes);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_WORKBENCH couldn't put the body's art settings back: " + exception.Message);
			}
		}

		private static void CopyFolder(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (string file in Directory.GetFiles(from))
			{
				File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
			}
			foreach (string folder in Directory.GetDirectories(from))
			{
				CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
			}
		}

		private static void Drop(Moment moment)
		{
			if (moment.Frames != null && Directory.Exists(moment.Frames))
			{
				try
				{
					Directory.Delete(moment.Frames, true);
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					Debug.LogWarning("STUDIO_WORKBENCH couldn't take an undo copy away: " + exception.Message);
				}
			}
		}

		/// <summary>Forgets every change remembered (the session closed), taking the kept frames away.</summary>
		private void ForgetHistory()
		{
			foreach (Moment moment in history.Concat(undone))
			{
				Drop(moment);
			}
			history.Clear();
			undone.Clear();
			if (now != null)
			{
				Drop(now);
			}
			now = null;
		}
	}
}
