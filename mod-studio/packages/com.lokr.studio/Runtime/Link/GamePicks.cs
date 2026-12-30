using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>What the Game panel's pickers offer, from the content Mod Studio reads (the base game's read the first time one is asked for, then kept for the session; the mods folder's read each time): the statuses a unit can be given (the game's with a name first, by name, then the mods', then the game's own inner ones by their id in words) and the units a fight can take (the mods' first, then the game's by name), each a PickerItem of its id, name and where it is from (its id said only beside a name another choice shares, where a modder needs it to tell them apart; it is always searched).</summary>
	public static class GamePicks
	{
		private static List<PickerItem> gameStatuses;

		private static List<PickerItem> gameUnits;

		private static ContentSet readFrom;

		/// <summary>The statuses a unit can be given: the game's statuses with a name (its fights' tooltips' titles), by name; the mods' of a mods folder (their abilities' statuses, by the name in their text, else their id in words); then the game's inner statuses, which it never shows, by their id in words.</summary>
		public static List<PickerItem> Statuses(string modsFolder)
		{
			Read();
			List<PickerItem> named = gameStatuses.Where(s => s.Also == Named).ToList();
			List<PickerItem> inner = gameStatuses.Where(s => s.Also != Named).ToList();
			HashSet<string> game = new HashSet<string>(gameStatuses.Select(s => s.Id), StringComparer.Ordinal);
			List<PickerItem> mods = new List<PickerItem>();
			foreach (StudioMod mod in ModsIn(modsFolder))
			{
				foreach (string id in Safe(() => AdvancedSession.ModifiersOf(mod.Root), new List<string>()).Where(id => !game.Contains(id) && mods.All(m => m.Id != id)))
				{
					string text = AbilityFiles.Text(mod.Root, ContentGameNames.StatusKey(id), StudioText.Current.Code) ?? AbilityFiles.Text(mod.Root, ContentGameNames.StatusKey(id), StudioText.English);
					mods.Add(new PickerItem { Id = id, Name = string.IsNullOrWhiteSpace(text) ? GameNames.ReadableStatus(id) : text, Detail = StudioText.Get("game.pick.from_mod", ("mod", mod.Name)), Also = mod.Name });
				}
			}
			return WithIds(named.Concat(mods.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)).Concat(inner));
		}

		/// <summary>The units a fight can take: the mods' of a mods folder (each unit their files define, by its name, a character's levels each said), then the game's (heroes at every level, enemies, neutral ones: each with a body; the workbench's previews, the base units and the turn marker left out), by name; each said where it is from in the other unit pickers' words ("level 2 · a hero of the game", "a unit of the game", "from link-test": CataloguePicker.UnitDetail), units reading the same told apart by their ids in words (WithIdWords).</summary>
		public static List<PickerItem> Units(string modsFolder)
		{
			Read();
			List<PickerItem> mods = new List<PickerItem>();
			HashSet<string> game = new HashSet<string>(gameUnits.Select(u => u.Id), StringComparer.Ordinal);
			foreach (StudioMod mod in ModsIn(modsFolder))
			{
				List<CharacterUnitFile> files = Safe(() => CharacterUnits.InMod(mod.Root), new List<CharacterUnitFile>());
				Dictionary<string, int> levelOf = LevelsOf(mod, files);
				foreach (CharacterUnit unit in files.SelectMany(f => f.Units))
				{
					if (string.IsNullOrEmpty(unit.Id) || game.Contains(unit.Id) || mods.Any(m => m.Id == unit.Id) || WorkbenchPreview.IsPreview(unit.Id))
					{
						continue;
					}
					string source = StudioText.Get("unit_picker.from_mod", ("mod", mod.Name));
					string detail = levelOf.TryGetValue(unit.Id, out int level) ? StudioText.Get("unit_picker.level", ("level", level), ("source", source)) : source;
					mods.Add(new PickerItem { Id = unit.Id, Name = GameNames.Unit(unit.Id, null) ?? unit.Id, Detail = detail, Also = mod.Name });
				}
			}
			return WithIdWords(mods.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).Concat(gameUnits));
		}

		/// <summary>Units as they are, each whose name and detail another shares (case aside) told apart by its id made into words after its detail, as the other unit pickers do (CataloguePicker.TellApart); copies, the kept lists left as read.</summary>
		public static List<PickerItem> WithIdWords(IEnumerable<PickerItem> items)
		{
			List<PickerItem> all = items.ToList();
			HashSet<string> shared = new HashSet<string>(all.GroupBy(i => (i.Name ?? "") + "\n" + i.Detail, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key), StringComparer.CurrentCultureIgnoreCase);
			return all.Select(i => new PickerItem { Id = i.Id, Name = i.Name, Detail = shared.Contains((i.Name ?? "") + "\n" + i.Detail) ? StudioText.Get("unit_picker.told_apart", ("detail", i.Detail), ("words", EncounterWords.Readable(i.Id))) : i.Detail, Icon = i.Icon, Also = i.Also }).ToList();
		}

		/// <summary>The choices as they are, each whose name and detail another choice shares (case aside: two enemies of one name from the game; heroes differ by level) with its id said before its detail, so they can be told apart; copies, the kept lists left as read.</summary>
		public static List<PickerItem> WithIds(IEnumerable<PickerItem> items)
		{
			List<PickerItem> all = items.ToList();
			HashSet<string> shared = new HashSet<string>(all.GroupBy(i => (i.Name ?? "") + "\n" + i.Detail, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key), StringComparer.CurrentCultureIgnoreCase);
			return all.Select(i => new PickerItem { Id = i.Id, Name = i.Name, Detail = shared.Contains((i.Name ?? "") + "\n" + i.Detail) ? StudioText.Get("game.pick.with_id", ("id", i.Id), ("detail", i.Detail)) : i.Detail, Icon = i.Icon, Also = i.Also }).ToList();
		}

		/// <summary>The level (1 for the first) of each unit of a mod's characters that has more than one level, by unit id; none when its files can't be read.</summary>
		private static Dictionary<string, int> LevelsOf(StudioMod mod, List<CharacterUnitFile> files)
		{
			Dictionary<string, int> levels = new Dictionary<string, int>(StringComparer.Ordinal);
			CharacterChain chain = new CharacterChain(files, null);
			foreach (string character in mod.Characters)
			{
				List<string> line = Safe(() => chain.Levels(character), new List<string>());
				if (line.Count < 2)
				{
					continue;
				}
				for (int i = 0; i < line.Count; i++)
				{
					levels[line[i]] = i + 1;
				}
			}
			return levels;
		}

		/// <summary>Marks a game status that has a name (the rest are the game's inner ones).</summary>
		private const string Named = "named";

		/// <summary>Reads the base game's statuses and units once a session (again when the game's content was read again).</summary>
		private static void Read()
		{
			ContentSet set = StudioContent.Game;
			if (gameStatuses != null && gameUnits != null && readFrom == set)
			{
				return;
			}
			readFrom = set;
			gameStatuses = new List<PickerItem>();
			using (ContentSet.Use(set))
			{
				foreach (Modifier modifier in AbilitiesDefinitions.instance.ability_modifiers.Values)
				{
					if (string.IsNullOrEmpty(modifier?.modifierId))
					{
						continue;
					}
					string name = ContentGameNames.Localized(ContentGameNames.StatusKey(modifier.LocalizationId ?? modifier.modifierId));
					gameStatuses.Add(name != null
						? new PickerItem { Id = modifier.modifierId, Name = name, Detail = StudioText.Get("game.pick.from_game"), Also = Named }
						: new PickerItem { Id = modifier.modifierId, Name = GameNames.ReadableStatus(modifier.modifierId), Detail = StudioText.Get("game.pick.status_inner") });
				}
			}
			gameStatuses = gameStatuses.Where(s => s.Also == Named).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Concat(gameStatuses.Where(s => s.Also != Named).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)).ToList();
			ContentCatalogue catalogue = StudioContent.Load(null).Catalogue;
			gameUnits = catalogue.Units.Where(u => u.mod == null && !WorkbenchPreview.IsPreview(u.id) && u.id != "Base" && u.id != "Hero" && u.id != "TURNMARKER" && !string.IsNullOrEmpty(u.model))
				.Select(u => new PickerItem { Id = u.id, Name = catalogue.Text(u.nameKey) ?? u.id, Detail = CataloguePicker.UnitDetail(catalogue, u) })
				.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(u => u.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mods of a mods folder, none when it isn't there.</summary>
		private static IEnumerable<StudioMod> ModsIn(string modsFolder)
		{
			return string.IsNullOrEmpty(modsFolder) || !System.IO.Directory.Exists(modsFolder) ? Enumerable.Empty<StudioMod>() : StudioMods.In(modsFolder);
		}

		/// <summary>What a read gives, or a stand-in when it threw (logged): a mod's broken file never empties the picker.</summary>
		private static T Safe<T>(Func<T> read, T otherwise)
		{
			try
			{
				return read();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("Studio: couldn't read a mod for the Game panel's picker: " + exception.Message);
				return otherwise;
			}
		}
	}
}
