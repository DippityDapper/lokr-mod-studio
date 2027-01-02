using System;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>Duplicating a mod's character (the mod page card's Duplicate): a separate working copy under a new id and name ("&lt;name&gt; copy", "&lt;name&gt; copy 2" when that is taken), saved at once: its units, roster entry, words and portraits (CharacterFiles.Duplicate), and its own art duplicated too (the body's folder copied under the copy's id with the program's art settings for it), so changing one never changes the other.</summary>
	public static class CharacterDuplicate
	{
		/// <summary>Duplicates a saved character of a mod and returns the copy's id (null when the mod has no such character of its own: one of the game's it changes is started from instead), named as given (a number added when taken; null: "&lt;name&gt; copy"). Its art folder is copied before the save and taken away again when the save fails.</summary>
		public static string Make(string modRoot, string characterId, ICharacterSource source, IPortraitPainter painter = null, string named = null)
		{
			modRoot = Path.GetFullPath(modRoot);
			CharacterDraft original = CharacterFiles.Load(modRoot, characterId, source);
			if (original == null || GameUnitPatches.ChangesGame(original))
			{
				return null;
			}
			string name = !string.IsNullOrWhiteSpace(named) ? named.Trim() : StudioText.Get("character.duplicate.name", ("name", string.IsNullOrWhiteSpace(original.Name.InEnglish) ? characterId : original.Name.InEnglish));
			Func<string, bool> taken = CharacterFiles.Taken(modRoot, source);
			string first = name;
			for (int n = 2; taken(CharacterIds.FromName(name)) && n < 100; n++)
			{
				name = first + " " + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
			}
			CharacterDraft copy = CharacterFiles.Duplicate(original, source, name);
			string madeFolder = null;
			string madeNotes = null;
			if (!string.IsNullOrEmpty(copy.Body.Folder) && copy.Body.Kind != BodyKind.Game && copy.Body.Kind != BodyKind.None && copy.Body.Kind != BodyKind.Repaint)
			{
				string from = Path.Combine(modRoot, copy.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
				string oldName = Path.GetFileName(from.TrimEnd(Path.DirectorySeparatorChar));
				string parent = Path.GetDirectoryName(from.TrimEnd(Path.DirectorySeparatorChar));
				string newName = copy.Id;
				for (int n = 2; Directory.Exists(Path.Combine(parent, newName)); n++)
				{
					newName = copy.Id + n;
				}
				string to = Path.Combine(parent, newName);
				if (Directory.Exists(from))
				{
					CopyFolder(from, to);
					madeFolder = to;
					string notes = Art.FlipbookChoices.FileOf(modRoot, oldName);
					string newNotes = Art.FlipbookChoices.FileOf(modRoot, newName);
					if (File.Exists(notes) && !File.Exists(newNotes))
					{
						File.Copy(notes, newNotes);
						madeNotes = newNotes;
					}
					copy.Body.Folder = CharacterFiles.Relative(modRoot, to);
					if (string.Equals(copy.Body.MetaExo, oldName, StringComparison.OrdinalIgnoreCase))
					{
						copy.Body.MetaExo = newName;
					}
				}
			}
			try
			{
				CharacterFiles.Save(copy, source, painter);
			}
			catch (Exception)
			{
				if (madeFolder != null && Directory.Exists(madeFolder))
				{
					Directory.Delete(madeFolder, true);
				}
				if (madeNotes != null && File.Exists(madeNotes))
				{
					File.Delete(madeNotes);
				}
				throw;
			}
			return copy.Id;
		}

		private static void CopyFolder(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (string file in Directory.GetFiles(from))
			{
				File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
			}
			foreach (string folder in Directory.GetDirectories(from).Where(d => !string.IsNullOrEmpty(Path.GetFileName(d))))
			{
				CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
			}
		}
	}
}
