using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>Imports a unit's art from a source (a .kra, Aseprite or Photoshop file, a folder of them or of PNG frames) into a mod folder as the game's flipbook: reads each part of the source, keeps what it read, reads again only the parts whose files changed, sets each animation to play as what the unit's art settings chose for it by its artist's name, else as its name suggests (ArtAnimationRoles), recolours it as they say (ArtRecolours: its palette listed in the report) and writes the unit (FlipbookWriter). The source is the unit's whole body: animations it no longer has are taken out of the mod. Not thread-safe: one import at a time (ArtWatcher runs them one after another).</summary>
	public sealed class ArtImporter : IArtImporter
	{
		/// <summary>What one part gave when last read.</summary>
		sealed class Reading
		{
			/// <summary>The part read.</summary>
			public ArtPart Part;
			/// <summary>Its animations.</summary>
			public List<ArtAnimation> Animations = new List<ArtAnimation>();
			/// <summary>What reading it met.</summary>
			public readonly ArtNotes Notes = new ArtNotes();
		}

		/// <summary>The source read (a file or a folder).</summary>
		public string Source { get; }
		/// <summary>The mod folder written into.</summary>
		public readonly string ModFolder;
		/// <summary>The unit's name (its folder in the mod's assets/units).</summary>
		public readonly string Unit;
		/// <summary>Choices the art doesn't make (pivot, filter).</summary>
		public FlipbookSettings Settings = new FlipbookSettings();
		/// <summary>The writer, which remembers what it wrote.</summary>
		readonly FlipbookWriter writer;
		/// <summary>The last reading of each part, by key.</summary>
		readonly Dictionary<string, Reading> readings = new Dictionary<string, Reading>(StringComparer.Ordinal);

		/// <summary>An importer of a source into a mod folder as a unit (named after the source when unit is null or empty: UnitNameFor).</summary>
		public ArtImporter(string source, string modFolder, string unit)
		{
			Source = Path.GetFullPath(source);
			ModFolder = Path.GetFullPath(modFolder);
			Unit = string.IsNullOrEmpty(unit) ? UnitNameFor(source) : unit;
			writer = new FlipbookWriter(ModFolder, Unit);
		}

		/// <summary>The unit's folder written into.</summary>
		public string UnitFolder { get { return writer.Folder; } }

		/// <summary>The unit name a source suggests: a folder's name; a file's own name, unless it names an animation (walk.kra), then its folder's.</summary>
		public static string UnitNameFor(string source)
		{
			string full = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if (Directory.Exists(full))
				return Path.GetFileName(full);
			string stem = Path.GetFileNameWithoutExtension(full);
			if (stem.Length > 0 && !ArtAnimationNames.IsAnimation(stem))
				return stem;
			return Path.GetFileName(Path.GetDirectoryName(full));
		}

		/// <summary>Reads every part of the source again and writes the unit; a file that can't be read is an error note.</summary>
		public ArtImportReport Import()
		{
			return Import(null, true);
		}

		/// <summary>Reads again the parts holding a changed file (all parts when changed is null), and parts new or changed in their files, then writes the unit; when a part can't be read and this isn't the last try, returns null having written nothing (a file still being saved: try again soon), else notes it and uses its last reading.</summary>
		public ArtImportReport Import(ICollection<string> changed, bool lastTry)
		{
			Stopwatch sw = Stopwatch.StartNew();
			ArtImportReport report = new ArtImportReport { Source = Source, Unit = Unit, Folder = UnitFolder };
			if (!File.Exists(Source) && !Directory.Exists(Source))
			{
				report.Notes.Add(ArtCode.SourceMissing, Path.GetFileName(Source), "");
				return report;
			}
			if (Overlaps())
			{
				report.Notes.Add(ArtCode.SourceIsDestination, Path.GetFileName(Source), "", "folder", UnitFolder);
				return report;
			}
			HashSet<string> touched = changed == null ? null : new HashSet<string>(Full(changed), StringComparer.Ordinal);
			FlipbookChoices choices = FlipbookChoices.Of(ModFolder, Unit);
			List<ArtPart> parts = ArtSources.Find(Source, choices.Reading());
			Dictionary<string, Reading> now = new Dictionary<string, Reading>(StringComparer.Ordinal);
			foreach (ArtPart part in parts)
			{
				Reading old;
				readings.TryGetValue(part.Key, out old);
				if (old != null && touched != null && SameFiles(old.Part, part) && old.Part.Settings == part.Settings && !Touches(part, touched))
				{
					now[part.Key] = old;
					continue;
				}
				Reading r = new Reading { Part = part };
				part.AllAnimations = true;
				try
				{
					r.Animations = part.Read(r.Notes);
					foreach (ArtAnimation a in r.Animations)
						report.Reread.Add(a.Name);
				}
				catch (ArtReadException e)
				{
					if (!lastTry)
						return null;
					report.Notes.Add(e.Note);
					foreach (string f in part.Files)
						report.Unreadable.Add(f);
					if (old != null)
						r = old;
				}
				now[part.Key] = r;
			}
			readings.Clear();
			foreach (KeyValuePair<string, Reading> kv in now)
				readings[kv.Key] = kv.Value;
			if (parts.Count == 0)
				report.Notes.Add(ArtCode.NoArt, Path.GetFileName(Source), "");

			List<ArtAnimation> all = new List<ArtAnimation>();
			List<ArtNote> read = new List<ArtNote>();
			foreach (ArtPart part in parts)
			{
				Reading r = now[part.Key];
				read.AddRange(r.Notes.All);
				all.AddRange(r.Animations);
			}
			List<ArtAnimation> played = ArtAnimationRoles.Apply(all, choices, report.Plans, report.GoneRoles);
			HashSet<string> chosenGroups = new HashSet<string>(report.Plans.Where(p => p.Source.UnusedUnlessChosen && !p.Role.NotUsed).Select(p => p.Source.ArtistName), StringComparer.Ordinal);
			report.Notes.AddRange(read.Where(n => n.Code != ArtCode.PsdOutsideAnimations || !chosenGroups.Contains(n.Layer)));
			foreach (ArtRoleGone gone in report.GoneRoles.Where(g => g.Role.Roles.Count > 0))
				report.Notes.Add(ArtCode.RoleGone, "", "", "artist", gone.ArtistName, "animations", string.Join(",", gone.Role.Roles.ToArray()));
			List<ArtAnimation> used = OnePerName(played, report);
			if (all.Count > 0 && used.Find(a => a.Name == "Stand") == null)
				report.Notes.Add(ArtCode.StandMissing, "", "");
			report.ReadMs = sw.Elapsed.TotalMilliseconds;
			used = FlipbookKept.WithChosenFps(used, choices, UnitFolder);
			ArtPalette palette = ArtPalette.Of(used.SelectMany(a => a.Frames));
			report.Swatches.AddRange(palette.Swatches);
			report.SwatchesGrouped = palette.Grouped;
			ArtRecolour recolour = choices.Recolour;
			report.Recoloured = !recolour.Identity;
			used = ArtRecolours.Apply(used, recolour, palette);
			used = ArtTransforms.Apply(used, choices, FlipbookWriter.Sharp(UnitFolder, choices, Settings));
			writer.Write(used, Settings, report);
			foreach (ArtAnimation a in used)
				report.Animations.Add(new ArtAnimationInfo { Name = a.Name, ArtistName = a.ArtistName, File = a.SourceName, Scene = a.Scene, Frames = a.Frames.Count, DistinctFrames = a.DistinctFrames, Fps = a.Fps > 0 ? a.Fps : report.Fps, Alias = a.Alias, Played = a.Played, Chosen = a.Chosen });
			if (report.Wrote)
			{
				FlipbookChoices kept = FlipbookChoices.Of(ModFolder, Unit);
				kept.SetWrittenFrom(used.Select(a => new KeyValuePair<string, string>(a.Name, a.ArtistName)));
				kept.Save();
			}
			return report;
		}

		/// <summary>The animations with one per game name (the later of two, with a note: two set to play as one), noting everyday names read as the game's and names the game's units don't play (when nothing was chosen for them).</summary>
		static List<ArtAnimation> OnePerName(List<ArtAnimation> all, ArtImportReport report)
		{
			List<ArtAnimation> used = new List<ArtAnimation>();
			foreach (ArtAnimation a in all)
			{
				int at = used.FindIndex(u => u.Name == a.Name);
				if (at >= 0)
				{
					report.Notes.Add(ArtCode.DuplicateAnimation, a.SourceName, "", "animation", a.Name, "artist", a.ArtistName, "first_file", used[at].SourceName, "first_artist", used[at].ArtistName);
					used[at] = a;
				}
				else
					used.Add(a);
				if (a.Alias)
					report.Notes.Add(ArtCode.AliasUsed, a.SourceName, "", "artist", a.ArtistName, "animation", a.Name);
				if (!a.Played && !a.Chosen)
					report.Notes.Add(ArtCode.NotPlayed, a.SourceName, "", "artist", a.ArtistName, "animation", a.Name);
			}
			return used;
		}

		/// <summary>Whether the source is the unit's folder or inside it, so writing would change what is read.</summary>
		bool Overlaps()
		{
			string unit = Path.GetFullPath(UnitFolder).TrimEnd(Path.DirectorySeparatorChar);
			string source = Source.TrimEnd(Path.DirectorySeparatorChar);
			return source == unit || source.StartsWith(unit + Path.DirectorySeparatorChar, StringComparison.Ordinal);
		}

		/// <summary>Full paths of files.</summary>
		static IEnumerable<string> Full(IEnumerable<string> files)
		{
			foreach (string f in files)
				yield return Path.GetFullPath(f);
		}

		/// <summary>Whether two readings of a part list the same files.</summary>
		static bool SameFiles(ArtPart a, ArtPart b)
		{
			if (a.Files.Count != b.Files.Count)
				return false;
			for (int i = 0; i < a.Files.Count; i++)
				if (a.Files[i] != b.Files[i])
					return false;
			return true;
		}

		/// <summary>Whether a part reads any of the changed files.</summary>
		static bool Touches(ArtPart part, HashSet<string> changed)
		{
			foreach (string f in part.Files)
				if (changed.Contains(f))
					return true;
			return false;
		}
	}
}
