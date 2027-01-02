using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Import
{
	/// <summary>The prototype Lab's projects (the archived kit's importer, ported): a character project (LokrCharacterLab/&lt;id&gt;/, or an older Characters/&lt;id&gt;/ folder: character.json, definition/rlheroes.txt, roster.json, localizations/&lt;language&gt;.txt or localization_&lt;language&gt;.txt, rig/, portraits/, sounds/), an ability library (LokrAbilityLab/&lt;library&gt;/ with project.json and a folder per ability: ability.txt, icons/, fx/, projectiles/, localizations/) or an older ability folder (Abilities/&lt;id&gt;/), read as the Lab's loaders read them: each folder's $alias names from its aliases.json, the Lab's generated ids (18 to 20 digits, which no #name can start with) given a leading c everywhere, a summon's bare UnitName a #name, the Lab's leftover #RANGED hit tag #PROJECTILE; then into the older packs' pieces (OldPacks). Adventure projects become adventures with their maps and quests (LabAdventures), atlas projects atlases (LabAtlases), encounter projects battlefields and encounters (LabEncounters).</summary>
	public static class LabProjects
	{
		private static readonly Regex AliasRef = new Regex(@"\$([A-Za-z][A-Za-z0-9_]*)");

		private static readonly Regex GeneratedId = new Regex(@"(?<![A-Za-z0-9])(\d{18,20})(?![0-9])");

		private static readonly Regex BareUnitName = new Regex("(\"UnitName\"\\s+\")(?!#)([A-Za-z][A-Za-z0-9_]*)(\")");

		private static readonly Regex RangedTag = new Regex("(\"Tags\"\\s+\"[^\"\\n]*)#RANGED(?![A-Za-z0-9_])");

		/// <summary>Whether a folder is a Lab project: a project.json, a character.json, or an older ability folder (an ability.txt).</summary>
		public static bool IsProject(string folder)
		{
			return Directory.Exists(folder) && (File.Exists(Path.Combine(folder, "project.json")) || File.Exists(Path.Combine(folder, "character.json")) || File.Exists(Path.Combine(folder, "ability.txt")));
		}

		/// <summary>The Lab project a file is in (the outermost, so a library holds its abilities), or null.</summary>
		public static string ProjectAbove(string file)
		{
			string found = null;
			for (DirectoryInfo at = new DirectoryInfo(Path.GetDirectoryName(file)); at != null; at = at.Parent)
			{
				if (IsProject(at.FullName))
				{
					found = at.FullName.TrimEnd(Path.DirectorySeparatorChar);
				}
			}
			return found;
		}

		/// <summary>A Lab project's kind: its project.json's projectType, "character" for a character.json (or a definition/rlheroes.txt), "ability" for an older ability folder.</summary>
		public static string KindOf(string folder)
		{
			string project = Path.Combine(folder, "project.json");
			if (File.Exists(project))
			{
				JSONNode read = CharacterJson.Read(SafeText(project));
				string type = CharacterJson.Missing(read) ? null : read["projectType"].Value;
				if (!string.IsNullOrEmpty(type))
				{
					return type;
				}
			}
			return File.Exists(Path.Combine(folder, "character.json")) || File.Exists(Path.Combine(folder, "definition", "rlheroes.txt")) ? "character" : File.Exists(Path.Combine(folder, "ability.txt")) ? "ability" : "unknown";
		}

		/// <summary>Reads a Lab project picked on its own into its pack (its mod named after the project), then converts its KeyValues (OldPacks.Finish).</summary>
		public static void Read(ImportPack pack, string folder)
		{
			Add(pack, folder);
			pack.ModId = ImportScan.ModId(Ids(Path.GetFileName(folder)));
			OldPacks.Finish(pack);
		}

		/// <summary>Adds a Lab project's pieces to a pack (its own, or the older mod's folder holding it): a character, an ability library or ability, an adventure, an atlas, an encounter; a folder that isn't a project, or a project of a kind Mod Studio doesn't make, a piece unticked with why.</summary>
		internal static void Add(ImportPack pack, string folder)
		{
			if (!IsProject(folder))
			{
				OldPacks.Left(pack, folder, ImportKind.Project, Path.GetFileName(folder), StudioText.Get("import.why.lab_not_project"));
				return;
			}
			string kind = KindOf(folder);
			switch (kind)
			{
				case "character":
					Character(pack, folder);
					break;
				case "ability-library":
					foreach (string ability in OldPacks.SafeFolders(folder).Where(d => File.Exists(Path.Combine(d, "ability.txt"))))
					{
						Ability(pack, ability);
					}
					foreach (string effects in new[] { "fx", "projectiles" }.Select(f => Path.Combine(folder, f)).Where(Directory.Exists))
					{
						OldPacks.SafeFolders(effects).ForEach(d => OldPacks.Frames(pack, d, Path.GetFileName(effects) == "projectiles"));
					}
					break;
				case "ability":
					Ability(pack, folder);
					break;
				case "adventure":
					LabAdventures.Add(pack, folder);
					break;
				case "atlas":
					LabAtlases.Add(pack, folder);
					break;
				case "encounter":
					LabEncounters.Add(pack, folder);
					break;
				default:
					OldPacks.Left(pack, folder, ImportKind.Project, Path.GetFileName(folder), StudioText.Get("import.why.lab_kind", ("kind", kind)));
					break;
			}
		}

		/// <summary>A folder's aliases ($name to the unique id), from its aliases.json; empty when it has none.</summary>
		public static Dictionary<string, string> Aliases(string folder)
		{
			Dictionary<string, string> aliases = new Dictionary<string, string>(StringComparer.Ordinal);
			string file = Path.Combine(folder, "aliases.json");
			JSONNode read = File.Exists(file) ? CharacterJson.Read(SafeText(file)) : null;
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				return aliases;
			}
			foreach (KeyValuePair<string, JSONNode> pair in read.Linq.Where(p => !string.IsNullOrEmpty(p.Value.Value)))
			{
				aliases[pair.Key] = pair.Value.Value;
			}
			return aliases;
		}

		/// <summary>Text with each $alias of the map given its id, as the Lab did (a $name that isn't one, but begins with one and a _, keeps the rest: UNIT_$hero_NAME_0001), the generated ids given a leading c.</summary>
		public static string Expand(string text, IDictionary<string, string> aliases)
		{
			string expanded = AliasRef.Replace(text, match =>
			{
				string name = match.Groups[1].Value;
				if (aliases.TryGetValue(name, out string exact))
				{
					return exact;
				}
				string prefix = aliases.Keys.Where(k => name.Length > k.Length && name.StartsWith(k, StringComparison.OrdinalIgnoreCase) && name[k.Length] == '_').OrderByDescending(k => k.Length).FirstOrDefault();
				return prefix != null ? aliases[prefix] + name.Substring(prefix.Length) : match.Value;
			});
			return Ids(expanded);
		}

		/// <summary>Text with the Lab's generated ids (18 to 20 digits) given a leading c, a legal name everywhere.</summary>
		public static string Ids(string text)
		{
			return GeneratedId.Replace(text, "c$1");
		}

		private static string SafeText(string file)
		{
			try
			{
				return OldPacks.ReadText(file);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		private static void Character(ImportPack pack, string folder)
		{
			Dictionary<string, string> aliases = Aliases(folder);
			string id = Ids(Path.GetFileName(folder));
			string profileFile = Path.Combine(folder, "character.json");
			JSONNode profile = File.Exists(profileFile) ? CharacterJson.Read(SafeText(profileFile)) : null;
			if (!CharacterJson.Missing(profile) && !string.IsNullOrEmpty(profile["id"].Value))
			{
				id = Ids(profile["id"].Value);
			}
			string definition = Path.Combine(folder, "definition", "rlheroes.txt");
			if (File.Exists(definition))
			{
				OldPacks.Units(pack, definition, Expand(OldPacks.ReadText(definition), aliases), id);
			}
			else
			{
				OldPacks.Left(pack, folder, ImportKind.Units, id, StudioText.Get("import.why.lab_no_definition"));
			}
			string roster = Path.Combine(folder, "roster.json");
			if (File.Exists(roster))
			{
				bool legend = !CharacterJson.Missing(profile) && string.Equals(profile["tier"].Value, "Legend", StringComparison.OrdinalIgnoreCase);
				OldPacks.Roster(pack, roster, legend, Expand(OldPacks.ReadText(roster), aliases));
			}
			Texts(pack, folder, aliases);
			string rig = Path.Combine(folder, "rig");
			if (File.Exists(Path.Combine(rig, "rig.json")))
			{
				OldPacks.LooseRig(pack, rig, id);
			}
			string portraits = Path.Combine(folder, "portraits");
			if (Directory.Exists(portraits))
			{
				foreach (string file in OldPacks.Files(portraits))
				{
					string name = Path.GetFileNameWithoutExtension(file);
					string slot = OldPacks.PortraitSlots.Keys.FirstOrDefault(s => string.Equals(name, s, StringComparison.OrdinalIgnoreCase) || name.EndsWith("_" + s, StringComparison.OrdinalIgnoreCase));
					if (slot == null || !OldPacks.IsImage(file))
					{
						OldPacks.Left(pack, file, ImportKind.Portrait, Path.GetFileName(file), StudioText.Get("import.why.lab_portrait_name"));
						continue;
					}
					OldPacks.HeroPortrait(pack, id, slot, file);
				}
			}
			string sounds = Path.Combine(folder, "sounds");
			if (Directory.Exists(sounds))
			{
				List<string> clips = OldPacks.Files(sounds).Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)).ToList();
				foreach (string file in OldPacks.Files(sounds, true).Except(clips))
				{
					OldPacks.Left(pack, file, ImportKind.Sounds, Path.GetFileName(file), StudioText.Get("import.why.lab_sound"));
				}
				foreach (IGrouping<string, string> moment in clips.GroupBy(f => Moment(Path.GetFileNameWithoutExtension(f), Path.GetFileName(folder), id)).OrderBy(g => g.Key, StringComparer.Ordinal))
				{
					OldPacks.UnitSound(pack, id, moment.Key, moment.ToList());
				}
			}
		}

		/// <summary>The moment a Lab character's sound plays at: its file's name without the character's id before it or a -n variation number after it.</summary>
		private static string Moment(string name, string folderId, string id)
		{
			foreach (string prefix in new[] { id, folderId }.Where(p => !string.IsNullOrEmpty(p)))
			{
				if (name.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
				{
					name = name.Substring(prefix.Length + 1);
					break;
				}
			}
			int dash = name.LastIndexOf('-');
			return dash > 0 && name.Substring(dash + 1).All(char.IsDigit) ? name.Substring(0, dash) : name;
		}

		private static void Ability(ImportPack pack, string folder)
		{
			Dictionary<string, string> aliases = Aliases(folder);
			string file = Path.Combine(folder, "ability.txt");
			string text = Expand(OldPacks.ReadText(file), aliases);
			text = BareUnitName.Replace(text, "$1#$2$3");
			while (RangedTag.IsMatch(text))
			{
				text = RangedTag.Replace(text, "$1#PROJECTILE");
			}
			OldPacks.Abilities(pack, file, text, Ids(Path.GetFileName(folder)));
			string icons = Path.Combine(folder, "icons");
			if (Directory.Exists(icons))
			{
				OldPacks.Files(icons).Where(OldPacks.IsImage).ToList().ForEach(f => OldPacks.Icon(pack, icons, f));
			}
			foreach (string effects in new[] { "fx", "projectiles" }.Select(f => Path.Combine(folder, f)).Where(Directory.Exists))
			{
				OldPacks.SafeFolders(effects).ForEach(d => OldPacks.Frames(pack, d, Path.GetFileName(effects) == "projectiles"));
			}
			Texts(pack, folder, aliases);
		}

		/// <summary>A project's text tables: localizations/&lt;language&gt;.txt, else the older localization_&lt;language&gt;.txt beside it, as the Lab's loaders took them.</summary>
		private static void Texts(ImportPack pack, string folder, Dictionary<string, string> aliases)
		{
			Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			string localizations = Path.Combine(folder, "localizations");
			if (Directory.Exists(localizations))
			{
				foreach (string file in OldPacks.Files(localizations).Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)))
				{
					files[Path.GetFileNameWithoutExtension(file)] = file;
				}
			}
			foreach (string file in OldPacks.SafeFiles(folder, "localization_*.txt", false))
			{
				string suffix = Path.GetFileNameWithoutExtension(file).Substring("localization_".Length);
				if (!files.ContainsKey(suffix))
				{
					files[suffix] = file;
				}
			}
			foreach (KeyValuePair<string, string> file in files.OrderBy(f => f.Key, StringComparer.Ordinal))
			{
				string code = OldPacks.GameLanguage(file.Key);
				if (code == null)
				{
					OldPacks.Left(pack, file.Value, ImportKind.Text, Path.GetFileName(file.Value), StudioText.Get("import.why.text_name"));
					continue;
				}
				OldPacks.Text(pack, null, file.Value, new Dictionary<string, string>(), code, text => Expand(text, aliases));
			}
		}
	}
}
