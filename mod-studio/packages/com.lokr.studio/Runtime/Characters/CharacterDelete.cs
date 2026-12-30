using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Characters
{
	/// <summary>What deleting a character takes out of its mod (CharacterDelete.Plan): the files that go (its unit file, roster entry, notes, portrait pictures, its body's frames and art settings), the unit files kept with its levels taken out of them, the text it had in each strings file, a repainted body's paint file kept (the modder's painting), and the mod's other files that still name one of its units (abilities, encounters, other units), all relative to the mod.</summary>
	public sealed class CharacterDeletion
	{
		/// <summary>The mod folder (full path).</summary>
		public string ModRoot;

		/// <summary>The files and folders that go.</summary>
		public readonly List<string> Gone = new List<string>();

		/// <summary>Unit files that hold other units too, kept with the character's levels taken out.</summary>
		public readonly List<string> Edited = new List<string>();

		/// <summary>The text keys taken out, and the strings files they were in.</summary>
		public readonly List<string> TextKeys = new List<string>();

		/// <summary>The strings files the keys are taken out of.</summary>
		public readonly List<string> TextFiles = new List<string>();

		/// <summary>Files kept on purpose (a repaint's paint file: the modder's painting).</summary>
		public readonly List<string> Kept = new List<string>();

		/// <summary>The mod's other files that still name one of its units.</summary>
		public readonly List<string> UsedBy = new List<string>();

		internal readonly List<string> ids = new List<string>();
	}

	/// <summary>Deleting a character from its mod, after saying what goes (Plan) and doing it (Apply), whole or not at all: files the character alone has are deleted, files it shares (unit files, strings) have its part taken out; files outside the mod (its art) are never touched.</summary>
	public static class CharacterDelete
	{
		/// <summary>What deleting a character would take out of its mod and what still names it there.</summary>
		public static CharacterDeletion Plan(CharacterDraft draft)
		{
			CharacterDeletion plan = new CharacterDeletion { ModRoot = draft.ModRoot };
			HashSet<string> ids = new HashSet<string>(draft.LevelIds.Concat(new[] { draft.Id, draft.UniqueId }).Where(i => !string.IsNullOrEmpty(i)), StringComparer.Ordinal);
			plan.ids.AddRange(ids);
			HashSet<string> own = new HashSet<string>(StringComparer.Ordinal);
			foreach (CharacterUnitFile file in CharacterUnits.InMod(draft.ModRoot))
			{
				if (!file.Units.Any(u => ids.Contains(u.Id)))
				{
					continue;
				}
				own.Add(Path.GetFullPath(file.Path));
				if (file.Units.All(u => ids.Contains(u.Id)))
				{
					Add(plan.Gone, plan, file.Path);
				}
				else
				{
					Add(plan.Edited, plan, file.Path);
				}
			}
			CharacterDraftFiles files = draft.files;
			if (files != null)
			{
				Add(plan.Gone, plan, files.rosterPath);
				Add(plan.Gone, plan, files.notesPath);
				foreach (string picture in files.portraits.Values)
				{
					Add(plan.Gone, plan, Path.Combine(draft.ModRoot, picture.Replace('/', Path.DirectorySeparatorChar)));
				}
			}
			foreach (PortraitSlot slot in string.IsNullOrEmpty(draft.UniqueId) ? new PortraitSlot[0] : Enum.GetValues(typeof(PortraitSlot)).Cast<PortraitSlot>())
			{
				string picture = Path.Combine(draft.ModRoot, "assets", "images", CharacterIds.PortraitPicture(slot, draft.UniqueId) + ".png");
				Add(plan.Gone, plan, picture);
			}
			Add(plan.Gone, plan, Path.Combine(draft.ModRoot, "source", "studio", "characters", draft.Id + ".json"));
			string body = draft.Body.Kind == BodyKind.Game || string.IsNullOrEmpty(draft.Body.Folder) ? Path.Combine("assets", "units", draft.Id + "Body") : draft.Body.Folder;
			string bodyFolder = Path.Combine(draft.ModRoot, body.Replace('/', Path.DirectorySeparatorChar));
			if (Inside(draft.ModRoot, bodyFolder) && Directory.Exists(bodyFolder) && !UsedElsewhere(draft.ModRoot, Path.GetFileName(bodyFolder), own))
			{
				Add(plan.Gone, plan, bodyFolder);
				Add(plan.Gone, plan, Art.FlipbookWriter.ArtSettingsFile(draft.ModRoot, Path.GetFileName(bodyFolder)));
			}
			if (draft.Body.Kind == BodyKind.Repaint)
			{
				foreach (string source in draft.Body.Sources)
				{
					string full = Path.IsPathRooted(source) ? source : Path.Combine(draft.ModRoot, source.Replace('/', Path.DirectorySeparatorChar));
					if (File.Exists(full))
					{
						plan.Kept.Add(Relative(draft.ModRoot, full));
					}
				}
			}
			List<string> keys = new List<string> { CharacterIds.LoreText(draft.NameKey) };
			if (files == null || files.nameKeyOwn)
			{
				keys.Add(CharacterIds.NameText(draft.NameKey));
			}
			keys.AddRange(Enum.GetValues(typeof(RecruitLine)).Cast<RecruitLine>().Select(line => CharacterIds.RecruitText(draft.UniqueId, line)));
			foreach (string table in StringsFiles(draft.ModRoot))
			{
				JSONNode root = CharacterJson.Read(SafeRead(table));
				if (CharacterJson.Missing(root) || !root.IsObject)
				{
					continue;
				}
				List<string> held = keys.Where(k => k != null && root.HasKey(k)).ToList();
				if (held.Count > 0)
				{
					plan.TextFiles.Add(Relative(draft.ModRoot, table));
					plan.TextKeys.AddRange(held.Where(k => !plan.TextKeys.Contains(k)));
				}
			}
			HashSet<string> going = new HashSet<string>(plan.Gone.Concat(plan.Edited).Concat(plan.Kept).Select(p => Path.GetFullPath(Path.Combine(draft.ModRoot, p.Replace('/', Path.DirectorySeparatorChar)))), StringComparer.Ordinal);
			foreach (string file in Directory.GetFiles(draft.ModRoot, "*.json", SearchOption.AllDirectories))
			{
				string full = Path.GetFullPath(file);
				if (going.Contains(full) || going.Any(g => full.StartsWith(g + Path.DirectorySeparatorChar, StringComparison.Ordinal)) || plan.TextFiles.Contains(Relative(draft.ModRoot, full)))
				{
					continue;
				}
				string text = SafeRead(full);
				if (ids.Any(id => text.Contains("\"" + id + "\"")))
				{
					plan.UsedBy.Add(Relative(draft.ModRoot, full));
				}
			}
			foreach (string edited in plan.Edited)
			{
				JSONNode root = CharacterJson.Read(SafeRead(Path.Combine(draft.ModRoot, edited.Replace('/', Path.DirectorySeparatorChar))));
				if (!CharacterJson.Missing(root) && Others(root, ids).Any(o => ids.Any(id => o.Contains("\"" + id + "\""))))
				{
					plan.UsedBy.Add(edited);
				}
			}
			return plan;
		}

		/// <summary>Deletes what the plan says goes and takes the character's part out of the files it shares, whole or not at all (ModChange): when the computer won't let any of it be changed nothing is (ModChangeBlocked), and a step failing on the way puts back what was changed (ModChangeFailed); returns the full paths touched (for a running game).</summary>
		public static List<string> Apply(CharacterDeletion plan)
		{
			List<string> touched = new List<string>();
			HashSet<string> ids = new HashSet<string>(plan.ids, StringComparer.Ordinal);
			string Full(string relative) => Path.Combine(plan.ModRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			List<string> writes = plan.Edited.Concat(plan.TextFiles).Select(Full).ToList();
			List<string> gone = plan.Gone.Select(Full).ToList();
			ModChange.Run(writes, gone, plan.ModRoot, change =>
			{
				foreach (string edited in plan.Edited)
				{
					string full = Full(edited);
					JSONNode root = CharacterJson.Read(SafeRead(full));
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (string block in new[] { "characters", "units" })
					{
						if (!root.HasKey(block) || !root[block].IsObject)
						{
							continue;
						}
						List<string> held = new List<string>();
						foreach (string key in root[block].Keys)
						{
							if (ids.Contains(key))
							{
								held.Add(key);
							}
						}
						foreach (string id in held)
						{
							root[block].Remove(id);
						}
					}
					change.Write(full, CharacterJson.Write(root));
					touched.Add(full);
				}
				foreach (string table in plan.TextFiles)
				{
					string full = Full(table);
					JSONNode root = CharacterJson.Read(SafeRead(full));
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (string key in plan.TextKeys.Where(root.HasKey))
					{
						root.Remove(key);
					}
					change.Write(full, CharacterJson.Write(root));
					touched.Add(full);
				}
				foreach (string full in gone)
				{
					if (Directory.Exists(full))
					{
						touched.AddRange(Directory.GetFiles(full, "*", SearchOption.AllDirectories));
						change.Delete(full);
					}
					else if (File.Exists(full))
					{
						change.Delete(full);
						touched.Add(full);
					}
				}
			});
			return touched;
		}

		private static IEnumerable<string> Others(JSONNode root, HashSet<string> ids)
		{
			foreach (string block in new[] { "characters", "units" })
			{
				if (root.HasKey(block) && root[block].IsObject)
				{
					foreach (string key in root[block].Keys)
					{
						if (!ids.Contains(key))
						{
							yield return CharacterJson.Write(root[block][key]);
						}
					}
				}
			}
		}

		private static bool UsedElsewhere(string modRoot, string body, HashSet<string> own)
		{
			foreach (string file in Directory.GetFiles(Path.Combine(modRoot), "*.json", SearchOption.AllDirectories))
			{
				string full = Path.GetFullPath(file);
				if (own.Contains(full) || full.StartsWith(Path.Combine(modRoot, "source") + Path.DirectorySeparatorChar, StringComparison.Ordinal) || full.StartsWith(Path.Combine(modRoot, "assets") + Path.DirectorySeparatorChar, StringComparison.Ordinal))
				{
					continue;
				}
				if (SafeRead(full).Contains("\"" + body + "\""))
				{
					return true;
				}
			}
			return false;
		}

		private static IEnumerable<string> StringsFiles(string modRoot)
		{
			string strings = Path.Combine(modRoot, ModFolders.Strings);
			return Directory.Exists(strings) ? Directory.GetFiles(strings, "*.json", SearchOption.AllDirectories) : Enumerable.Empty<string>();
		}

		private static void Add(List<string> list, CharacterDeletion plan, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}
			string full = Path.GetFullPath(path);
			if (!Inside(plan.ModRoot, full) || (!File.Exists(full) && !Directory.Exists(full)))
			{
				return;
			}
			string relative = Relative(plan.ModRoot, full);
			if (!plan.Gone.Contains(relative) && !plan.Edited.Contains(relative))
			{
				list.Add(relative);
			}
		}

		private static bool Inside(string modRoot, string path)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			return Path.GetFullPath(path).StartsWith(root, StringComparison.Ordinal);
		}

		private static string Relative(string modRoot, string path)
		{
			return CharacterFiles.Relative(modRoot, path) ?? path;
		}

		private static string SafeRead(string path)
		{
			try
			{
				return File.Exists(path) ? File.ReadAllText(path) : "";
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return "";
			}
		}
	}
}
