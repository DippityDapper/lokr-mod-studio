using System;
using System.IO;

namespace Lokr.Studio.Art
{
	/// <summary>A recoloured copy of a unit's own art body in the same mod (Save as a recoloured copy): the body's folder (its frames, flipbook.json with its events and points) and its art settings copied under a new unit name, the copy's recolour set, and the art read into the copy, so its frames are written in its own colours; one art then draws several units.</summary>
	public static class ArtRecolourCopy
	{
		/// <summary>A unit name free in a mod: the name wanted, else with 2, 3... after it (no folder in assets/units and no art settings by that name).</summary>
		public static string FreeName(string modFolder, string wanted)
		{
			string name = wanted;
			for (int n = 2; Taken(modFolder, name) && n < 1000; n++)
				name = wanted + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
			return name;
		}

		/// <summary>Makes a new body in a mod from a unit's body and its art (source): its folder and art settings copied as the new unit (a free name from wanted), its recolour set, and the art read into it; returns the new unit's name and the import's report. The copy is taken away again when it can't be written.</summary>
		public static string Body(string modFolder, string unit, string source, string wanted, ArtRecolour recolour, out ArtImportReport report)
		{
			modFolder = Path.GetFullPath(modFolder);
			string name = FreeName(modFolder, string.IsNullOrWhiteSpace(wanted) ? unit + "Recoloured" : wanted.Trim());
			string from = FlipbookWriter.UnitFolder(modFolder, unit);
			string to = FlipbookWriter.UnitFolder(modFolder, name);
			string notes = FlipbookChoices.FileOf(modFolder, unit);
			string newNotes = FlipbookChoices.FileOf(modFolder, name);
			try
			{
				if (Directory.Exists(from))
					CopyFolder(from, to);
				if (File.Exists(notes))
				{
					Directory.CreateDirectory(Path.GetDirectoryName(newNotes));
					File.Copy(notes, newNotes);
				}
				report = Recolour(modFolder, name, source, recolour);
			}
			catch (Exception)
			{
				if (Directory.Exists(to))
					Directory.Delete(to, true);
				if (File.Exists(newNotes))
					File.Delete(newNotes);
				throw;
			}
			return name;
		}

		/// <summary>Sets a unit's recolour in its art settings and reads its art (source) into it again, so its frames are written in those colours; the import's report.</summary>
		public static ArtImportReport Recolour(string modFolder, string unit, string source, ArtRecolour recolour)
		{
			FlipbookChoices choices = FlipbookChoices.Of(modFolder, unit);
			choices.Recolour = recolour;
			choices.Save();
			return new ArtImporter(source, modFolder, unit).Import();
		}

		/// <summary>Whether a unit name is used in a mod (its folder or its art settings).</summary>
		static bool Taken(string modFolder, string name)
		{
			return Directory.Exists(FlipbookWriter.UnitFolder(modFolder, name)) || File.Exists(FlipbookChoices.FileOf(modFolder, name));
		}

		/// <summary>Copies a folder and everything in it.</summary>
		static void CopyFolder(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (string file in Directory.GetFiles(from))
				File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
			foreach (string dir in Directory.GetDirectories(from))
				CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
		}
	}
}
