using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>What Mod Studio can open for something the game shows ("Edit this" in the Game panel): a unit that is a level of one of the mods' characters opens that character on the workbench; an ability one of the mods holds opens on the ability sentence screen. Looked up in the mods folder's mods' own files, each answer kept until Forget.</summary>
	public sealed class GameEditing
	{
		private readonly string modsFolder;

		private readonly Dictionary<string, (string mod, string character)> characters = new Dictionary<string, (string, string)>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> abilities = new Dictionary<string, string>(StringComparer.Ordinal);

		private List<StudioMod> mods;

		/// <summary>The lookups in a mods folder (null: none, so nothing can be opened).</summary>
		public GameEditing(string modsFolder)
		{
			this.modsFolder = string.IsNullOrWhiteSpace(modsFolder) ? null : modsFolder;
		}

		/// <summary>The mods folder looked in, or null.</summary>
		public string ModsFolder => modsFolder;

		/// <summary>The mod (its folder) and character a unit id is a level of, or (null, null) when no mod of the folder has it.</summary>
		public (string mod, string character) CharacterOf(string unit)
		{
			if (unit == null || modsFolder == null)
			{
				return (null, null);
			}
			if (characters.TryGetValue(unit, out (string mod, string character) found))
			{
				return found;
			}
			found = (null, null);
			foreach (StudioMod mod in Mods())
			{
				List<CharacterUnitFile> files = CharacterUnits.InMod(mod.Root);
				CharacterChain chain = new CharacterChain(files, null);
				string character = mod.Characters.FirstOrDefault(c => c == unit || chain.Levels(c).Contains(unit));
				if (character != null)
				{
					found = (mod.Root, character);
					break;
				}
			}
			characters[unit] = found;
			return found;
		}

		/// <summary>The mod (its folder) holding an ability, or null when no mod of the folder has it.</summary>
		public string AbilityOf(string ability)
		{
			if (ability == null || modsFolder == null)
			{
				return null;
			}
			if (abilities.TryGetValue(ability, out string found))
			{
				return found;
			}
			found = Mods().FirstOrDefault(m => AbilityFiles.List(m.Root).Any(a => a.id == ability))?.Root;
			abilities[ability] = found;
			return found;
		}

		/// <summary>Whether a line of the panel has something Mod Studio can open.</summary>
		public bool CanOpen(GameLine line)
		{
			return line != null && (line.Ability != null ? AbilityOf(line.Ability) != null : CharacterOf(line.Unit).mod != null);
		}

		/// <summary>Opens what a line names: its ability on the ability sentence screen (tried by its caster; back on the mod's page when done), else its unit's character on the workbench; whether it could.</summary>
		public bool Open(StudioApp app, GameLine line)
		{
			if (app == null || line == null)
			{
				return false;
			}
			if (line.Ability != null)
			{
				string root = AbilityOf(line.Ability);
				if (root == null)
				{
					return false;
				}
				AbilitySentenceScreen.Open(app, root, line.Ability, line.Caster, id => ModPage.Saved(app, root, id));
				return true;
			}
			return OpenCharacter(app, line.Unit);
		}

		/// <summary>Opens a unit's character on the workbench (its unsaved changes kept from before, if any) at the level that unit is (the one fighting, so live changes reach it), not the level last looked at; whether it could.</summary>
		public bool OpenCharacter(StudioApp app, string unit)
		{
			WorkbenchSession session = SessionOf(unit);
			if (session == null)
			{
				return false;
			}
			app.Show(new WorkbenchPage(session));
			return true;
		}

		/// <summary>The workbench session of a unit's character (kept from before, else read from its mod), showing the level that unit is; null when no mod of the folder has it.</summary>
		public WorkbenchSession SessionOf(string unit)
		{
			(string mod, string character) = CharacterOf(unit);
			if (mod == null)
			{
				return null;
			}
			WorkbenchSession session = WorkbenchSession.Of(mod, character, ContentCharacterSource.Game);
			if (session == null)
			{
				return null;
			}
			int level = session.Draft.LevelIds.ToList().IndexOf(unit);
			if (level >= 0 && level != session.Level)
			{
				session.ShowLevel(level);
			}
			return session;
		}

		/// <summary>Forgets what was looked up (the mods' files may have changed).</summary>
		public void Forget()
		{
			characters.Clear();
			abilities.Clear();
			mods = null;
		}

		/// <summary>The mods in the folder, read once until Forget.</summary>
		private List<StudioMod> Mods()
		{
			if (mods == null)
			{
				try
				{
					mods = Directory.Exists(modsFolder) ? StudioMods.In(modsFolder).ToList() : new List<StudioMod>();
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					mods = new List<StudioMod>();
				}
			}
			return mods;
		}
	}
}
