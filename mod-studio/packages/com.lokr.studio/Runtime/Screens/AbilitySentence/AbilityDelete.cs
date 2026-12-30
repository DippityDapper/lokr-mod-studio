using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using Lokr.Studio.Sounds;

namespace Lokr.Studio
{
	/// <summary>What deleting an ability from its mod did: the files written or taken away (full paths) and the mod's units that lost it (as a basic attack, a skill or a level pick).</summary>
	public sealed class AbilityDeleted
	{
		/// <summary>The ability's id.</summary>
		public string Id;

		/// <summary>The files written or taken away, by full path.</summary>
		public List<string> Files = new List<string>();

		/// <summary>The mod's unit ids that used it.</summary>
		public List<string> Units = new List<string>();
	}

	/// <summary>Deleting a mod's ability: its entry in its ability file (the file taken away when nothing else is in it), its texts in every language (unless another of the mod's abilities shares them), the note of what it was copied from, its own sounds and icon picture when no other ability of the mod uses them, and every use of it in the mod's unit files (a skill or level pick taken out, a basic attack taken away so the unit's parent's is used); and the units that use it, asked before.</summary>
	public static class AbilityDelete
	{
		/// <summary>The mod's unit ids whose files use an ability (its basic attack, a skill or a level pick).</summary>
		public static List<string> UnitsUsing(string modRoot, string id)
		{
			List<string> units = new List<string>();
			foreach (CharacterUnitFile file in CharacterUnits.InMod(modRoot).Where(f => f.Root != null))
			{
				foreach (CharacterUnit unit in file.Units)
				{
					if (Uses(unit.Own, id))
					{
						units.Add(unit.Id);
					}
				}
			}
			return units.Distinct().ToList();
		}

		/// <summary>The name key a unit of the mod's unit files gives itself ("Name"), or null.</summary>
		public static string NameKeyOf(string modRoot, string unitId)
		{
			foreach (CharacterUnitFile file in CharacterUnits.InMod(modRoot).Where(f => f.Root != null))
			{
				CharacterUnit unit = file.Units.FirstOrDefault(u => u.Id == unitId);
				if (unit != null)
				{
					return CharacterUnits.Text(unit.Own, "Name");
				}
			}
			return null;
		}

		/// <summary>Deletes an ability from its mod (see the class), whole or not at all (ModChange: nothing changed when the computer won't let any of it be, ModChangeBlocked; what was changed put back when a step fails, ModChangeFailed); what it did. Nothing happens when the mod has no ability of that id.</summary>
		public static AbilityDeleted Delete(string modRoot, string id)
		{
			AbilityDeleted deleted = new AbilityDeleted { Id = id };
			if (!AbilityFiles.List(modRoot).Any(f => f.id == id))
			{
				return deleted;
			}
			ModChange.Run(modRoot, change => deleted = Steps(modRoot, id, change));
			return deleted;
		}

		/// <summary>The steps of deleting an ability, each file written or taken away through a change.</summary>
		private static AbilityDeleted Steps(string modRoot, string id, ModChange change)
		{
			AbilityDeleted deleted = new AbilityDeleted { Id = id };
			string file = AbilityFiles.List(modRoot).Where(f => f.id == id).Select(f => f.file).FirstOrDefault();
			if (file == null)
			{
				return deleted;
			}
			AbilityDraft draft = AbilityFiles.Load(modRoot, id);
			List<AbilityDraft> others = AbilityFiles.List(modRoot).Where(f => f.id != id).Select(f => AbilityFiles.Load(modRoot, f.id)).Where(d => d != null).ToList();
			RemoveEntry(file, id, deleted, change);
			if (draft != null)
			{
				RemoveTexts(modRoot, draft, others, deleted, change);
				RemoveSounds(modRoot, draft, others, deleted, change);
				RemoveIcon(modRoot, draft, others, deleted, change);
			}
			string note = AbilityCopy.NoteOf(modRoot, id);
			if (File.Exists(note))
			{
				change.Delete(note);
				deleted.Files.Add(Path.GetFullPath(note));
			}
			RemoveUses(modRoot, id, deleted, change);
			return deleted;
		}

		/// <summary>Whether a unit's own fields use an ability.</summary>
		private static bool Uses(JSONNode unit, string id)
		{
			if (CharacterJson.Missing(unit) || !unit.IsObject)
			{
				return false;
			}
			if (unit.HasKey("defaultSkill") && unit["defaultSkill"].IsString && unit["defaultSkill"].Value == id)
			{
				return true;
			}
			if (Holds(unit["skills"], id))
			{
				return true;
			}
			JSONNode progression = unit["skillProgression"];
			return !CharacterJson.Missing(progression) && progression.IsObject && progression.Linq.Any(level => Holds(level.Value, id));
		}

		private static bool Holds(JSONNode list, string id)
		{
			return !CharacterJson.Missing(list) && list.IsArray && list.Children.Any(c => c != null && c.IsString && c.Value == id);
		}

		/// <summary>An array without an ability's id.</summary>
		private static JSONArray Without(JSONNode list, string id)
		{
			JSONArray kept = new JSONArray();
			foreach (JSONNode item in list.Children)
			{
				if (!(item != null && item.IsString && item.Value == id))
				{
					kept.Add(item);
				}
			}
			return kept;
		}

		private static void RemoveEntry(string file, string id, AbilityDeleted deleted, ModChange change)
		{
			List<AbilityDraft> all = AbilityJson.Read(File.ReadAllText(file, Encoding.UTF8));
			List<AbilityDraft> kept = all.Where(d => d.Id != id).ToList();
			if (kept.Count == 0)
			{
				change.Delete(file);
			}
			else
			{
				change.Write(file, AbilityJson.File(kept));
			}
			deleted.Files.Add(Path.GetFullPath(file));
		}

		/// <summary>Takes its texts (SKILL_&lt;text id&gt;_...) out of each of the mod's text tables, unless another ability of the mod has the same text id.</summary>
		private static void RemoveTexts(string modRoot, AbilityDraft draft, List<AbilityDraft> others, AbilityDeleted deleted, ModChange change)
		{
			string textId = draft.TextId ?? draft.Id;
			if (others.Any(o => (o.TextId ?? o.Id) == textId))
			{
				return;
			}
			string prefix = "SKILL_" + textId + "_";
			string folder = Path.Combine(modRoot, AbilityFiles.StringsFolder);
			if (!Directory.Exists(folder))
			{
				return;
			}
			foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
			{
				JSONNode root = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
				if (CharacterJson.Missing(root) || !root.IsObject)
				{
					continue;
				}
				List<string> keys = root.Linq.Select(k => k.Key).Where(k => k == prefix + "NAME" || k == prefix + "DESCRIPTION" || k.StartsWith(prefix + "DESCRIPTION_", StringComparison.Ordinal)).ToList();
				if (keys.Count == 0)
				{
					continue;
				}
				foreach (string key in keys)
				{
					root.Remove(key);
				}
				change.Write(path, CharacterJson.Write(root));
				deleted.Files.Add(Path.GetFullPath(path));
			}
		}

		/// <summary>Takes its sounds of the mod's own away when no other ability of the mod plays them.</summary>
		private static void RemoveSounds(string modRoot, AbilityDraft draft, List<AbilityDraft> others, AbilityDeleted deleted, ModChange change)
		{
			HashSet<string> used = new HashSet<string>(others.SelectMany(o => new[] { o.UseSound, o.HitSound }).Where(s => !string.IsNullOrEmpty(s)), StringComparer.OrdinalIgnoreCase);
			foreach (string sound in new[] { draft.UseSound, draft.HitSound }.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				ModSoundGroup group = used.Contains(sound) ? null : ModSoundGroups.Find(modRoot, sound);
				if (group == null)
				{
					continue;
				}
				deleted.Files.AddRange(group.Files.Select(Path.GetFullPath));
				foreach (string file in group.Files)
				{
					change.Delete(file);
				}
				if (File.Exists(group.SettingsPath))
				{
					deleted.Files.Add(Path.GetFullPath(group.SettingsPath));
					change.Delete(group.SettingsPath);
				}
			}
		}

		/// <summary>Takes its icon picture of the mod's own away when no other ability of the mod shows it.</summary>
		private static void RemoveIcon(string modRoot, AbilityDraft draft, List<AbilityDraft> others, AbilityDeleted deleted, ModChange change)
		{
			if (string.IsNullOrEmpty(draft.Icon) || others.Any(o => string.Equals(o.Icon, draft.Icon, StringComparison.OrdinalIgnoreCase)))
			{
				return;
			}
			string picture = Lokr.Studio.Art.ArtIcon.PathOf(modRoot, draft.Icon);
			if (picture != null && File.Exists(picture))
			{
				change.Delete(picture);
				deleted.Files.Add(Path.GetFullPath(picture));
			}
		}

		/// <summary>Takes the ability out of every unit of the mod's unit files that uses it.</summary>
		private static void RemoveUses(string modRoot, string id, AbilityDeleted deleted, ModChange change)
		{
			foreach (CharacterUnitFile file in CharacterUnits.InMod(modRoot).Where(f => f.Root != null))
			{
				bool changed = false;
				foreach (CharacterUnit unit in file.Units.Where(u => Uses(u.Own, id)))
				{
					JSONNode own = unit.Own;
					if (own.HasKey("defaultSkill") && own["defaultSkill"].IsString && own["defaultSkill"].Value == id)
					{
						own.Remove("defaultSkill");
					}
					if (Holds(own["skills"], id))
					{
						own["skills"] = Without(own["skills"], id);
					}
					JSONNode progression = own["skillProgression"];
					if (!CharacterJson.Missing(progression) && progression.IsObject)
					{
						foreach (string level in progression.Linq.Where(l => Holds(l.Value, id)).Select(l => l.Key).ToList())
						{
							progression[level] = Without(progression[level], id);
						}
					}
					deleted.Units.Add(unit.Id);
					changed = true;
				}
				if (changed)
				{
					change.Write(file.Path, CharacterJson.Write(file.Root));
					deleted.Files.Add(Path.GetFullPath(file.Path));
				}
			}
			deleted.Units = deleted.Units.Distinct().ToList();
		}
	}
}
