using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using Lokr.Studio.Effects;

namespace Lokr.Studio
{
	/// <summary>What kind of thing two mods both have by one id.</summary>
	public enum ClashKind
	{
		Character,
		Ability,
		Look
	}

	/// <summary>An id a mod shares with another mod of its folder: what it is, the id, and the other mod.</summary>
	public sealed class ModClash
	{
		/// <summary>A character, an ability or a look.</summary>
		public ClashKind Kind;

		/// <summary>The id both mods have.</summary>
		public string Id;

		/// <summary>The other mod.</summary>
		public StudioMod Other;
	}

	/// <summary>What the other mods of a mod's folder hold by id (H2b): their characters (unit and character ids, unit files' names), abilities and looks (sprite effects, projectiles and particle effects, the names abilities play them by), so a new one of this mod gets an id none of them has, numbered as a second copy in one mod is (the game loads both mods and the later one's silently wins); and the ids it shares with the others that are on (the game's content report counts them as conflicts).</summary>
	public static class OtherMods
	{
		/// <summary>The other mods of a mod's folder (the mods folder it is in), on or off.</summary>
		public static List<StudioMod> Of(string modRoot)
		{
			if (string.IsNullOrWhiteSpace(modRoot))
			{
				return new List<StudioMod>();
			}
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string folder = Path.GetDirectoryName(root);
			return StudioMods.In(folder).Where(m => !string.Equals(m.Root, root, StringComparison.Ordinal)).ToList();
		}

		/// <summary>The character ids a mod's unit files hold: each unit's and character's id and each file's name, as an id of its own is checked (CharacterFiles.Taken).</summary>
		public static HashSet<string> CharacterIdsIn(string modRoot)
		{
			List<CharacterUnitFile> files = CharacterUnits.InMod(modRoot);
			HashSet<string> ids = new HashSet<string>(files.SelectMany(f => f.Units.Select(u => u.Id).Concat(f.Units.Where(u => u.Character != null).Select(u => u.Character))), StringComparer.OrdinalIgnoreCase);
			ids.UnionWith(files.Select(f => Path.GetFileNameWithoutExtension(f.Path)));
			ids.RemoveWhere(string.IsNullOrEmpty);
			return ids;
		}

		/// <summary>The ability ids a mod holds.</summary>
		public static HashSet<string> AbilityIdsIn(string modRoot)
		{
			return new HashSet<string>(AbilityFiles.List(modRoot).Select(a => a.id), StringComparer.OrdinalIgnoreCase);
		}

		/// <summary>The look names a mod holds: its sprite effects' and projectiles', and its particle effects'.</summary>
		public static HashSet<string> LookNamesIn(string modRoot)
		{
			HashSet<string> names = new HashSet<string>(LookFiles.List(modRoot).Select(l => l.name), StringComparer.OrdinalIgnoreCase);
			names.UnionWith(ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Select(p => p.name));
			return names;
		}

		/// <summary>The character ids the other mods of a mod's folder hold.</summary>
		public static HashSet<string> CharacterIds(string modRoot)
		{
			return Union(modRoot, CharacterIdsIn);
		}

		/// <summary>The ability ids the other mods of a mod's folder hold.</summary>
		public static HashSet<string> AbilityIds(string modRoot)
		{
			return Union(modRoot, AbilityIdsIn);
		}

		/// <summary>The look names the other mods of a mod's folder hold.</summary>
		public static HashSet<string> LookNames(string modRoot)
		{
			return Union(modRoot, LookNamesIn);
		}

		private static HashSet<string> Union(string modRoot, Func<string, HashSet<string>> of)
		{
			HashSet<string> all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (StudioMod other in Of(modRoot))
			{
				try
				{
					all.UnionWith(of(other.Root));
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
				}
			}
			return all;
		}

		/// <summary>The ids a mod shares with the other mods of its folder that are on (both load, the later one's winning), by kind then id; none while the mod itself is off.</summary>
		public static List<ModClash> Clashes(string modRoot)
		{
			List<ModClash> clashes = new List<ModClash>();
			StudioMod own = StudioMods.Read(modRoot);
			if (own == null || !own.Enabled)
			{
				return clashes;
			}
			HashSet<string> characters = CharacterIdsOf(modRoot);
			HashSet<string> abilities = AbilityIdsIn(modRoot);
			HashSet<string> looks = LookNamesIn(modRoot);
			foreach (StudioMod other in Of(modRoot).Where(m => m.Enabled && m.Problem == null && m.Id != own.Id))
			{
				clashes.AddRange(CharacterIdsOf(other.Root).Where(characters.Contains).Select(id => new ModClash { Kind = ClashKind.Character, Id = id, Other = other }));
				clashes.AddRange(AbilityIdsIn(other.Root).Where(abilities.Contains).Select(id => new ModClash { Kind = ClashKind.Ability, Id = id, Other = other }));
				clashes.AddRange(LookNamesIn(other.Root).Where(looks.Contains).Select(id => new ModClash { Kind = ClashKind.Look, Id = id, Other = other }));
			}
			return clashes.OrderBy(c => c.Kind).ThenBy(c => c.Id, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Other.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>A mod's characters by their ids, one each (StudioMod.Characters: a hero's later levels not again).</summary>
		private static HashSet<string> CharacterIdsOf(string modRoot)
		{
			return new HashSet<string>(StudioMods.Read(modRoot)?.Characters ?? new string[0], StringComparer.OrdinalIgnoreCase);
		}
	}
}
