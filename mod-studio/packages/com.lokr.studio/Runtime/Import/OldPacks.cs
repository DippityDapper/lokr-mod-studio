using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Localization;
using KVLib;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Import
{
	/// <summary>The older mods' folders, read as the old mods meant them (the archived kit's importer, ported to the program): a pack of the old DLL mod (Mods/&lt;pack&gt;/ with RLHeroes, EnemiesDefinitions, HeroRoster, NewAbilities, AbilityIcons, Portraits, Exoskeletons, Localization, Sounds and Lua) and the prototype BepInEx loader's further folders (FXMega, Projectiles, Characters, Languages), each file a piece: units and abilities as the game's JSON (KeyValuesJson), roster entries as the hero's roster file, text by language, icons, portraits and sounds as the files the game reads, a reskinned atlas as a repaint of the hero's body; what can't be taken a piece unticked with why.</summary>
	public static class OldPacks
	{
		/// <summary>The folders of a pack the old DLL mod and the BepInEx loader read, as they spell them.</summary>
		public static readonly string[] Categories = { "RLHeroes", "EnemiesDefinitions", "HeroRoster", "NewAbilities", "AbilityIcons", "Portraits", "Exoskeletons", "Localization", "Sounds", "Lua", "FXMega", "Projectiles", "Characters", "Languages", "LabLocalization", "Abilities", "LokrCharacterLab", "LokrAbilityLab", "LokrEncounterLab", "LokrAdventureLab", "LokrAtlasLab" };

		/// <summary>The folders of the Lab's projects (in Mods/LokrLab/), and the BepInEx loader's older ability folders, each holding Lab projects.</summary>
		public static readonly string[] LabFolders = { "Abilities", "LokrCharacterLab", "LokrAbilityLab", "LokrEncounterLab", "LokrAdventureLab", "LokrAtlasLab" };

		/// <summary>The portrait pictures the old mod read (Portraits/&lt;hero&gt;/&lt;hero&gt;_&lt;slot&gt;.png), with the slot each is today.</summary>
		public static readonly IReadOnlyDictionary<string, PortraitSlot> PortraitSlots = new Dictionary<string, PortraitSlot>(StringComparer.OrdinalIgnoreCase)
		{
			{ "MINI", PortraitSlot.Mini },
			{ "BIG", PortraitSlot.Big },
			{ "BANNER", PortraitSlot.Banner },
			{ "MAP", PortraitSlot.Map },
			{ "MAPMINI", PortraitSlot.MapFigure },
			{ "CHALLENGE", PortraitSlot.Challenge }
		};

		/// <summary>Names the game's code renamed after the old mods were made (typo fixes: an action, a function, two cinematic functions), beside the content renames its table lists (ContentRenames), old to new.</summary>
		public static readonly IReadOnlyDictionary<string, string> CodeRenames = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "RetreatIfWeekAI", "RetreatIfWeakAI" },
			{ "pointsInCircunferenceP", "pointsInCircumferenceP" },
			{ "PlayLoopeableSoundI", "PlayLoopableSoundI" },
			{ "StopLoopeableSoundI", "StopLoopableSoundI" }
		};

		private static Regex renames;

		private static Dictionary<string, string> renameTable;

		/// <summary>The category a folder is (its name, any case), or null.</summary>
		public static string CategoryOf(string folder)
		{
			string name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, '/'));
			return Categories.FirstOrDefault(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Whether a folder is a pack of the older mods: it holds one of their folders (a Characters folder only when a rig.json is in it).</summary>
		public static bool IsPack(string folder)
		{
			return Directory.Exists(folder) && SafeFolders(folder).Any(d => CategoryOf(d) != null && (CategoryOf(d) != "Characters" || SafeFiles(d, "rig.json", true).Count > 0));
		}

		/// <summary>Whether a pack is the older mods' shared folder (Mods/Resources: their settings, fallback pictures and shared content).</summary>
		public static bool IsShared(string folder)
		{
			return string.Equals(Path.GetFileName(folder), "Resources", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>A pack's format: the Lab's projects (only Lab folders), the older mods' shared folder, or an older mod's folder.</summary>
		public static ImportFormat Format(string folder)
		{
			List<string> categories = SafeFolders(folder).Select(CategoryOf).Where(c => c != null).ToList();
			if (categories.Count > 0 && categories.All(c => LabFolders.Contains(c)))
			{
				return ImportFormat.LabProjects;
			}
			return IsShared(folder) ? ImportFormat.Shared : ImportFormat.OldMod;
		}

		/// <summary>Reads a pack into its pieces: all of it, or only the files and folders named (full paths inside it).</summary>
		public static void Read(ImportPack pack, ICollection<string> only)
		{
			bool Wanted(string path)
			{
				return only == null || only.Any(o => path == o || path.StartsWith(o.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal));
			}
			Dictionary<string, string> folders = SafeFolders(pack.Folder).Where(d => CategoryOf(d) != null).GroupBy(CategoryOf).ToDictionary(g => g.Key, g => g.OrderBy(d => d, StringComparer.Ordinal).First());
			Dictionary<string, string> customLanguages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (string category in new[] { "RLHeroes", "EnemiesDefinitions" })
			{
				if (folders.TryGetValue(category, out string folder))
				{
					foreach (string file in Files(folder).Where(Wanted))
					{
						Units(pack, file);
					}
				}
			}
			if (folders.TryGetValue("Languages", out string languages))
			{
				foreach (string file in Files(languages).Where(Wanted))
				{
					Language(pack, file, customLanguages);
				}
			}
			foreach (KeyValuePair<string, string> folder in folders.OrderBy(f => Array.IndexOf(Categories, f.Key)))
			{
				switch (folder.Key)
				{
					case "HeroRoster":
						Files(folder.Value).Where(Wanted).ToList().ForEach(f => Roster(pack, f));
						break;
					case "NewAbilities":
						Files(folder.Value).Where(Wanted).ToList().ForEach(f => Abilities(pack, f));
						break;
					case "AbilityIcons":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Icon(pack, folder.Value, f));
						break;
					case "Portraits":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Portrait(pack, folder.Value, f));
						break;
					case "Exoskeletons":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Reskin(pack, folder.Value, f));
						break;
					case "Localization":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Text(pack, folder.Value, f, customLanguages));
						break;
					case "Sounds":
						Sounds(pack, folder.Value, Wanted);
						break;
					case "Lua":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Left(pack, f, ImportKind.Script, Path.GetFileName(f), StudioText.Get("import.why.lua")));
						break;
					case "FXMega":
					case "Projectiles":
						SafeFolders(folder.Value).Where(Wanted).ToList().ForEach(d => Frames(pack, d, folder.Key == "Projectiles"));
						break;
					case "Characters":
						SafeFolders(folder.Value).Where(Wanted).ToList().ForEach(d => LooseRig(pack, d, Path.GetFileName(d)));
						break;
					case "Abilities":
					case "LokrCharacterLab":
					case "LokrAbilityLab":
					case "LokrEncounterLab":
					case "LokrAdventureLab":
					case "LokrAtlasLab":
						foreach (string project in SafeFolders(folder.Value).Where(d => Wanted(d) || (only != null && only.Any(o => o.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.Ordinal)))))
						{
							LabProjects.Add(pack, project);
						}
						break;
					case "LabLocalization":
						Files(folder.Value, true).Where(Wanted).ToList().ForEach(f => Left(pack, f, ImportKind.NotTaken, Path.GetFileName(f), StudioText.Get("import.why.lab_words")));
						break;
				}
			}
			if (only == null)
			{
				foreach (string file in SafeFiles(pack.Folder, "*", false))
				{
					RootFile(pack, file);
				}
				foreach (string folder in SafeFolders(pack.Folder).Where(d => CategoryOf(d) == null))
				{
					Left(pack, folder, ImportKind.NotTaken, Path.GetFileName(folder) + "/", StudioText.Get("import.why.unknown_folder_in_pack"));
				}
			}
			Finish(pack);
		}

		/// <summary>The files in a folder (or under it), hidden ones and Unity's .meta files left out, sorted; none when it can't be read.</summary>
		internal static List<string> Files(string folder, bool deep = false)
		{
			return SafeFiles(folder, "*", deep).Where(f => !Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal) && !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).ToList();
		}

		/// <summary>The files in a folder matching a pattern (or under it), sorted; none when it can't be read.</summary>
		internal static List<string> SafeFiles(string folder, string pattern, bool deep)
		{
			try
			{
				return Directory.GetFiles(folder, pattern, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal).ToList();
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new List<string>();
			}
		}

		/// <summary>The folders in a folder, sorted, hidden ones left out; none when it can't be read.</summary>
		internal static List<string> SafeFolders(string folder)
		{
			try
			{
				return Directory.GetDirectories(folder).Where(d => !Path.GetFileName(d).StartsWith(".", StringComparison.Ordinal)).OrderBy(d => d, StringComparer.Ordinal).ToList();
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new List<string>();
			}
		}

		/// <summary>A path relative to its pack's folder, with forward slashes.</summary>
		internal static string Relative(ImportPack pack, string path)
		{
			return path.Length > pack.Folder.Length && path.StartsWith(pack.Folder, StringComparison.Ordinal) ? path.Substring(pack.Folder.Length).Replace('\\', '/').TrimStart('/') : Path.GetFileName(path);
		}

		/// <summary>A text file as the old mods read it (UTF-8, a byte order mark left out).</summary>
		internal static string ReadText(string file)
		{
			string text = File.ReadAllText(file, Encoding.UTF8);
			return text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text;
		}

		/// <summary>A new piece of a pack, read from these files.</summary>
		internal static ImportItem Add(ImportPack pack, ImportKind kind, string name, string source, params string[] read)
		{
			ImportItem item = new ImportItem { Kind = kind, Name = name, Source = Relative(pack, source) };
			item.Read.AddRange(read.Length > 0 ? read : new[] { source });
			pack.Items.Add(item);
			return item;
		}

		/// <summary>A piece of a pack that isn't taken, with why.</summary>
		internal static ImportItem Left(ImportPack pack, string file, ImportKind kind, string name, string why)
		{
			ImportItem item = Add(pack, kind, name, file);
			item.Problem = why;
			item.Ticked = false;
			return item;
		}

		/// <summary>A piece of a file of KeyValues units (its text given, as a Lab project's is once its names are made the game's, or read; its file in the mod named after the stem given, or the file).</summary>
		internal static ImportItem Units(ImportPack pack, string file, string text = null, string stem = null)
		{
			ImportItem item = Add(pack, ImportKind.Units, Path.GetFileNameWithoutExtension(file), file);
			item.Stem = stem ?? Path.GetFileNameWithoutExtension(file);
			KeyValue[] roots = Parse(item, file, text);
			if (roots == null)
			{
				return item;
			}
			item.Tree = new KeyValue("units", roots);
			pack.Trees.Add(item.Tree);
			item.UnitIds.AddRange(roots.Select(r => r.Key).Distinct());
			item.Heroes.AddRange(roots.Select(r => r["UniqueId"]?.GetString()).Where(u => !string.IsNullOrEmpty(u)).Distinct());
			item.Name = item.Heroes.Count > 0 ? StudioText.Get("import.name.heroes", ("heroes", StudioText.List(item.Heroes)), ("units", StudioText.List(item.UnitIds))) : StudioText.List(item.UnitIds);
			item.Fill = output => ImportOut.Units(output, item, pack);
			return item;
		}

		/// <summary>A piece of a file of KeyValues abilities (its text given, or read).</summary>
		internal static ImportItem Abilities(ImportPack pack, string file, string text = null, string stem = null)
		{
			ImportItem item = Add(pack, ImportKind.Abilities, Path.GetFileNameWithoutExtension(file), file);
			item.Stem = stem ?? Path.GetFileNameWithoutExtension(file);
			KeyValue[] roots = Parse(item, file, text);
			if (roots == null)
			{
				return item;
			}
			item.Tree = new KeyValue("abilities", roots);
			pack.Trees.Add(item.Tree);
			item.AbilityIds.AddRange(roots.Select(r => r.Key).Distinct());
			item.Name = StudioText.List(item.AbilityIds);
			item.Fill = output => ImportOut.Abilities(output, item, pack);
			return item;
		}

		/// <summary>A file's KeyValues roots, or null with the piece's problem set (not KeyValues, or nothing in it).</summary>
		private static KeyValue[] Parse(ImportItem item, string file, string text)
		{
			KeyValue[] roots;
			try
			{
				roots = KVParser.KV1.ParseAll(text ?? ReadText(file));
			}
			catch (Exception exception)
			{
				item.Problem = NotKeyValues(file, exception);
				item.Ticked = false;
				return null;
			}
			if (roots.Length == 0 || roots.All(r => !r.HasChildren))
			{
				item.Problem = StudioText.Get("import.why.empty");
				item.Ticked = false;
				return null;
			}
			return roots;
		}

		/// <summary>Why a file of units or abilities can't be read: a text table in the wrong folder (the old mod couldn't read it here either), or what the KeyValues reader says.</summary>
		private static string NotKeyValues(string file, Exception exception)
		{
			bool table;
			try
			{
				table = LocalizationManager.ParseLineTable(ReadText(file)).Count > 0;
			}
			catch (Exception)
			{
				table = false;
			}
			return table ? StudioText.Get("import.why.table_in_wrong_folder") : StudioText.Get("import.why.not_keyvalues", ("why", exception.Message));
		}

		/// <summary>Converts each KeyValues piece of a pack to JSON with the pack's list shapes (a piece that can't be JSON getting its problem), names the game renamed since given their new names and keys repeated kept as the game read them; then counts its enemies (units stating no unique id that aren't a hero's later levels).</summary>
		internal static void Finish(ImportPack pack)
		{
			KeyValuesJson.Schema schema = KeyValuesJson.Schema.For(pack.Trees, Ironhide.Legends.Model.Game.Units.Abilities.AbilityParser.ActionNames());
			foreach (ImportItem item in pack.Items.Where(i => i.Tree != null && i.Problem == null && i.Json == null))
			{
				Rename(item.Tree, item.GameRenamed);
				foreach (KeyValue root in item.Tree.Children)
				{
					Unrepeat(root, schema, "/" + root.Key, item.Repeats);
				}
				try
				{
					string json = KeyValuesJson.Write(item.Tree.Key == "units" ? new[] { item.Tree } : item.Tree.Children, schema);
					JsonSyntax.Check(json);
					item.Json = JSONNode.Parse(json);
				}
				catch (Exception exception)
				{
					item.Problem = StudioText.Get("import.why.not_json", ("why", exception.Message));
					item.Ticked = false;
				}
			}
			List<KeyValue> units = pack.Items.Where(i => i.Kind == ImportKind.Units && i.Tree != null && i.Problem == null).SelectMany(i => i.Tree.Children).ToList();
			HashSet<string> defined = new HashSet<string>(units.Select(u => u.Key), StringComparer.Ordinal);
			HashSet<string> levels = new HashSet<string>(units.Select(u => u["nextLevelArchetype"]?.GetString()).Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);
			foreach (ImportItem item in pack.Items.Where(i => i.Kind == ImportKind.Units && i.Tree != null && i.Problem == null))
			{
				item.Enemies = item.Tree.Children.Count(u => string.IsNullOrEmpty(u["UniqueId"]?.GetString()) && !levels.Contains(u.Key) && !IsLevelName(u.Key, defined));
			}
		}

		/// <summary>Whether an id names a later level of another of these ids (&lt;id&gt;Lvl2 or higher beside &lt;id&gt; or &lt;id&gt;Lvl1).</summary>
		internal static bool IsLevelName(string id, ICollection<string> ids)
		{
			Match level = Regex.Match(id, "^(.+)Lvl([0-9]+)$");
			return level.Success && level.Groups[2].Value != "1" && (ids.Contains(level.Groups[1].Value) || ids.Contains(level.Groups[1].Value + "Lvl1"));
		}

		/// <summary>The old names of the game's renames as one pattern (whole names only), made once.</summary>
		private static Regex Renames()
		{
			if (renames == null)
			{
				renameTable = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (KeyValuePair<string, string> pair in ContentRenames.All.Concat(CodeRenames))
				{
					renameTable[pair.Key] = pair.Value;
				}
				renames = new Regex("(?<![A-Za-z0-9_])(" + string.Join("|", renameTable.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + ")(?![A-Za-z0-9_])");
			}
			return renames;
		}

		/// <summary>Gives a tree (its keys and values, each name in a value) the names the game uses now for those it renamed, noting each old name met.</summary>
		private static void Rename(KeyValue block, HashSet<string> met)
		{
			Regex pattern = Renames();
			if (!block.HasChildren)
			{
				return;
			}
			foreach (KeyValue child in block.Children.ToList())
			{
				string key = pattern.Replace(child.Key, m => Renamed(m.Value, met));
				if (child.HasChildren)
				{
					Rename(child, met);
					if (key != child.Key)
					{
						block.ReplaceChildAtIndex(new KeyValue(key, child.Children.ToList()), block.IndexOfChild(child));
					}
					continue;
				}
				string value = child.GetString();
				string now = value == null ? null : pattern.Replace(value, m => Renamed(m.Value, met));
				if (key != child.Key)
				{
					block.ReplaceChildAtIndex(new KeyValue(key).Set(now), block.IndexOfChild(child));
				}
				else if (now != value)
				{
					child.Set(now);
				}
			}
		}

		private static string Renamed(string name, HashSet<string> met)
		{
			met.Add(name);
			return renameTable[name];
		}

		/// <summary>Leaves a block (and those in it) with each key once, as the game read a repeated one: an event (On and a capital) the last, every one in a block whose keys the game ignores (AbilitySpecial, skills, skillPool, a level of skillProgression; each under a key of its own), anything else the first; action lists, whose actions may repeat, are left so; each repeat noted.</summary>
		private static void Unrepeat(KeyValue block, KeyValuesJson.Schema schema, string path, List<string> repeats)
		{
			if (!block.HasChildren)
			{
				return;
			}
			if (!schema.IsActionList(block))
			{
				List<KeyValue> children = block.Children.ToList();
				foreach (IGrouping<string, KeyValue> repeated in children.GroupBy(c => c.Key).Where(g => g.Count() > 1).ToList())
				{
					List<KeyValue> all = repeated.ToList();
					if (block.Key == "AbilitySpecial" || KeyValuesJson.StringListKeys.Contains(block.Key) || block.Parent?.Key == KeyValuesJson.ProgressionKey)
					{
						HashSet<string> taken = new HashSet<string>(children.Select(c => c.Key));
						foreach (KeyValue later in all.Skip(1))
						{
							string key = later.Key;
							for (int n = 2; !taken.Add(key); n++)
							{
								key = later.Key + "_" + n;
							}
							KeyValue renamed = later.HasChildren ? new KeyValue(key, later.Children.ToList()) : new KeyValue(key).Set(later.GetString());
							block.ReplaceChildAtIndex(renamed, block.IndexOfChild(later));
						}
						repeats.Add(StudioText.Get("import.repeat.each", ("path", path + "/" + repeated.Key)));
						continue;
					}
					bool lastWins = repeated.Key.Length > 2 && repeated.Key.StartsWith("On", StringComparison.Ordinal) && char.IsUpper(repeated.Key[2]);
					KeyValue kept = lastWins ? all.Last() : all.First();
					foreach (KeyValue other in all.Where(c => c != kept))
					{
						block.RemoveChild(other);
					}
					repeats.Add(lastWins ? StudioText.Get("import.repeat.last", ("path", path + "/" + repeated.Key)) : StudioText.Get("import.repeat.first", ("path", path + "/" + repeated.Key)));
				}
			}
			foreach (KeyValue child in block.Children.ToList())
			{
				Unrepeat(child, schema, path + "/" + child.Key, repeats);
			}
		}

		/// <summary>A piece of a roster file (legend_... or companion_..., or the list given, as a Lab character's says; its text given, or read): each entry its hero's roster file (roster/&lt;unique id&gt;.json, as the workbench writes it; a game hero's a patch of what differs), its recruit block the game's offer with its lines in the mod's English text.</summary>
		internal static ImportItem Roster(ImportPack pack, string file, bool? legend = null, string rosterText = null)
		{
			string name = Path.GetFileNameWithoutExtension(file);
			bool? list = legend ?? (name.IndexOf("legend_", StringComparison.OrdinalIgnoreCase) >= 0 ? true : name.IndexOf("companion_", StringComparison.OrdinalIgnoreCase) >= 0 ? false : (bool?)null);
			ImportItem item = Add(pack, ImportKind.Roster, name, file);
			if (list == null)
			{
				item.Problem = StudioText.Get("import.why.roster_name");
				item.Ticked = false;
				return item;
			}
			List<JSONNode> entries;
			try
			{
				string text = "[" + (rosterText ?? ReadText(file)).Trim().Trim(',') + "]";
				JsonSyntax.Check(text);
				entries = JSONNode.Parse(text).Children.ToList();
			}
			catch (FormatException exception)
			{
				item.Problem = StudioText.Get("import.why.roster_entry", ("why", exception.Message));
				item.Ticked = false;
				return item;
			}
			if (entries.Count == 0 || entries.Any(e => !e.IsObject || string.IsNullOrEmpty(e["id"].Value)))
			{
				item.Problem = StudioText.Get("import.why.roster_no_id");
				item.Ticked = false;
				return item;
			}
			item.Heroes.AddRange(entries.Select(e => e["id"].Value).Distinct());
			item.Name = list.Value ? StudioText.Get("import.name.legend", ("heroes", StudioText.List(item.Heroes))) : StudioText.Get("import.name.companion", ("heroes", StudioText.List(item.Heroes)));
			bool legendList = list.Value;
			item.Fill = output => ImportOut.Roster(output, item, pack, entries, legendList);
			return item;
		}

		/// <summary>A piece of an ability icon (named as its abilities' Icon): the image the game shows for it (art/skill_icon_&lt;icon&gt;.png).</summary>
		internal static void Icon(ImportPack pack, string folder, string file)
		{
			string name = Path.GetFileNameWithoutExtension(file);
			if (IsShared(pack.Folder) && name.Equals("DEFAULTICON", StringComparison.OrdinalIgnoreCase))
			{
				Left(pack, file, ImportKind.Icon, StudioText.Get("import.name.default_icon"), StudioText.Get("import.why.default_icon"));
				return;
			}
			if (!IsImage(file) || Path.GetDirectoryName(file) != folder)
			{
				Left(pack, file, ImportKind.Icon, Relative(pack, file), StudioText.Get("import.why.icon_place"));
				return;
			}
			ImportItem item = Add(pack, ImportKind.Icon, name, file);
			item.Stem = name;
			string target = IconTarget(name);
			item.Target = target;
			item.Fill = output => output.Files[target] = (Png(file), item);
		}

		/// <summary>The file an icon of this name goes in (art/skill_icon_&lt;icon&gt;.png).</summary>
		internal static string IconTarget(string name)
		{
			return "art/" + Lokr.Studio.Art.ArtIcon.Prefix + name + ".png";
		}

		private static void Portrait(ImportPack pack, string folder, string file)
		{
			string hero = Path.GetFileName(Path.GetDirectoryName(file));
			string name = Path.GetFileNameWithoutExtension(file);
			string slot = name.StartsWith(hero + "_", StringComparison.OrdinalIgnoreCase) ? name.Substring(hero.Length + 1) : null;
			if (Path.GetDirectoryName(Path.GetDirectoryName(file)) != folder || slot == null || !PortraitSlots.ContainsKey(slot) || !IsImage(file))
			{
				Left(pack, file, ImportKind.Portrait, Relative(pack, file), StudioText.Get("import.why.portrait_name"));
				return;
			}
			HeroPortrait(pack, hero, slot, file);
		}

		/// <summary>A piece of a hero's portrait of a slot (MINI, BIG, ...): the picture the game shows there for the hero (assets/images/Asst_MiniPortrait&lt;hero&gt;.png, ...), the hero spelt as the pack's unit stating its unique id spells it (the old mod found the folder whatever its case).</summary>
		internal static void HeroPortrait(ImportPack pack, string hero, string slot, string file)
		{
			hero = pack.Items.Where(i => i.Kind == ImportKind.Units).SelectMany(i => i.Heroes).FirstOrDefault(u => string.Equals(u, hero, StringComparison.OrdinalIgnoreCase)) ?? hero;
			ImportItem item = Add(pack, ImportKind.Portrait, StudioText.Get("import.name.portrait", ("hero", hero), ("slot", slot.ToUpperInvariant())), file);
			item.Heroes.Add(hero);
			PortraitSlot place = PortraitSlots[slot];
			item.Stem = place.ToString();
			item.Fill = output => output.Files[PortraitTarget(pack, hero, place)] = (Png(file), item);
		}

		/// <summary>The file a hero's portrait of a slot goes in, the hero as its pack renames it.</summary>
		internal static string PortraitTarget(ImportPack pack, string hero, PortraitSlot slot)
		{
			return CharacterFiles.ImagesAssets + "/" + CharacterIds.PortraitPicture(slot, ImportDecide.Renamed(pack, hero)) + ".png";
		}

		/// <summary>An image file as a PNG: its bytes when it is one, else its pixels written as one.</summary>
		internal static byte[] Png(string file)
		{
			byte[] bytes = File.ReadAllBytes(file);
			if (Path.GetExtension(file).Equals(".png", StringComparison.OrdinalIgnoreCase))
			{
				return bytes;
			}
			UnityEngine.Texture2D image = new UnityEngine.Texture2D(2, 2);
			try
			{
				return UnityEngine.ImageConversion.LoadImage(image, bytes) ? UnityEngine.ImageConversion.EncodeToPNG(image) : bytes;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(image);
			}
		}

		private static void Reskin(ImportPack pack, string folder, string file)
		{
			string name = Path.GetFileNameWithoutExtension(file);
			if (!IsImage(file) || Path.GetDirectoryName(file) != folder)
			{
				Left(pack, file, ImportKind.Reskin, Relative(pack, file), StudioText.Get("import.why.reskin_place"));
				return;
			}
			ImportItem item = Add(pack, ImportKind.Reskin, StudioText.Get("import.name.reskin", ("name", name)), file);
			item.Stem = name;
		}

		/// <summary>The language code (a mod's strings file's: en, es, zh-hans, ...) a localization file's name ends in (_&lt;suffix&gt;), or null; suffix its ending after the last _.</summary>
		public static string LanguageOfFile(string file, out string suffix)
		{
			string name = Path.GetFileNameWithoutExtension(file);
			for (int at = name.IndexOf('_'); at >= 0; at = name.IndexOf('_', at + 1))
			{
				suffix = name.Substring(at + 1);
				string language = GameLanguage(suffix);
				if (language != null)
				{
					return language;
				}
			}
			int last = name.LastIndexOf('_');
			suffix = last >= 0 ? name.Substring(last + 1) : name;
			return GameLanguage(name);
		}

		/// <summary>The code of the game's language a name means (en_US, en, ES, fr-ca, zh-Hans, ...), as a mod's strings files are named (en, es, fr-ca, zh-hans), or null.</summary>
		public static string GameLanguage(string name)
		{
			LocalizationManager.LanguageCode? language = ModStrings.BuiltInLanguageOf(name ?? "");
			return language == null ? null : TextLanguages.Game.FirstOrDefault(code => ModStrings.BuiltInLanguageOf(code) == language);
		}

		/// <summary>A piece of a text table of the old format ("KEY" = "text" lines), its language from its name's _&lt;suffix&gt; (or the code given), its lines given (a Lab project's, once its names are made the game's) or read; folder, when given, the folder it must be directly in.</summary>
		internal static void Text(ImportPack pack, string folder, string file, Dictionary<string, string> customLanguages, string givenCode = null, Func<string, string> expand = null)
		{
			string suffix = givenCode;
			string language = givenCode ?? LanguageOfFile(file, out suffix);
			string custom = language == null && suffix != null && customLanguages.TryGetValue(suffix, out string id) ? id : null;
			if (folder != null && Path.GetDirectoryName(file) != folder)
			{
				Left(pack, file, ImportKind.Text, Relative(pack, file), StudioText.Get("import.why.text_place"));
				return;
			}
			if (language == null && custom == null)
			{
				Left(pack, file, ImportKind.Text, Path.GetFileName(file), StudioText.Get("import.why.text_name"));
				return;
			}
			ImportItem item = Add(pack, ImportKind.Text, Path.GetFileName(file), file);
			Dictionary<string, string> table;
			try
			{
				table = LocalizationManager.ParseLineTable(expand == null ? ReadText(file) : expand(ReadText(file)));
			}
			catch (Exception exception)
			{
				item.Problem = StudioText.Get("import.why.text_table", ("why", exception.Message));
				item.Ticked = false;
				return;
			}
			if (table.Count == 0)
			{
				item.Problem = StudioText.Get("import.why.text_empty");
				item.Ticked = false;
				return;
			}
			string into = custom ?? language;
			item.Stem = into;
			item.Name = StudioText.Plural("import.name.text", table.Count, ("language", TextLanguages.NameOf(into)), ("file", Path.GetFileName(file)));
			item.Fill = output =>
			{
				foreach (KeyValuePair<string, string> pair in table)
				{
					output.AddText(into, ImportDecide.RenamedKey(pack, pair.Key), pair.Value, item);
				}
			};
		}

		/// <summary>A piece of a BepInEx loader's language file (Languages/&lt;name&gt;.json: its id, the suffix its text files end in, its name and the language whose font it borrows), a language of the mod's own now (languages/&lt;id&gt;.json), its text files found by their suffix.</summary>
		internal static void Language(ImportPack pack, string file, Dictionary<string, string> customLanguages)
		{
			ImportItem item = Add(pack, ImportKind.Language, Path.GetFileNameWithoutExtension(file), file);
			JSONNode read;
			try
			{
				string text = ReadText(file);
				JsonSyntax.Check(text);
				read = JSONNode.Parse(text);
			}
			catch (FormatException exception)
			{
				item.Problem = StudioText.Get("import.why.language_file", ("why", exception.Message));
				item.Ticked = false;
				return;
			}
			string languageId = read["id"].Value;
			if (string.IsNullOrEmpty(languageId))
			{
				item.Problem = StudioText.Get("import.why.language_id");
				item.Ticked = false;
				return;
			}
			string suffix = string.IsNullOrEmpty(read["suffix"].Value) ? languageId : read["suffix"].Value;
			string id = new string(languageId.ToLowerInvariant().Replace('_', '-').Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
			if (GameLanguage(id) != null)
			{
				item.Problem = StudioText.Get("import.why.language_game", ("id", id));
				item.Ticked = false;
				return;
			}
			customLanguages[suffix] = id;
			JSONObject language = new JSONObject();
			language["name"] = string.IsNullOrEmpty(read["displayName"].Value) ? languageId : read["displayName"].Value;
			if (!string.IsNullOrEmpty(read["fontBorrow"].Value))
			{
				language["base"] = GameLanguage(read["fontBorrow"].Value) ?? read["fontBorrow"].Value.ToLowerInvariant();
			}
			string target = ModFolders.Languages + "/" + id + ".json";
			item.Name = StudioText.Get("import.name.language", ("name", language["name"].Value), ("id", id));
			item.Target = target;
			if (read.HasKey("cultures"))
			{
				item.Notes.Add(StudioText.Get("import.note.cultures"));
			}
			item.Fill = output => output.Files[target] = (Encoding.UTF8.GetBytes(CharacterJson.Write(language)), item);
		}

		private static void Sounds(ImportPack pack, string folder, Func<string, bool> wanted)
		{
			foreach (string file in SafeFiles(folder, "*", false).Where(wanted))
			{
				Left(pack, file, ImportKind.Sounds, Path.GetFileName(file), StudioText.Get("import.why.sound_place"));
			}
			foreach (string unitFolder in SafeFolders(folder))
			{
				string unit = Path.GetFileName(unitFolder);
				List<string> clips = SafeFiles(unitFolder, "*", false).Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(f).StartsWith(unit + "_", StringComparison.Ordinal)).Where(wanted).ToList();
				List<string> others = SafeFiles(unitFolder, "*", true).Where(wanted).Where(f => !clips.Contains(f)).ToList();
				if (others.Count > 0)
				{
					ImportItem left = Left(pack, others[0], ImportKind.Sounds, StudioText.Plural("import.name.other_sounds", others.Count, ("unit", unit)), StudioText.Get("import.why.sound_place"));
					left.Read.AddRange(others.Skip(1));
				}
				foreach (IGrouping<string, string> moment in clips.GroupBy(f => Moment(unit, f)).OrderBy(g => g.Key, StringComparer.Ordinal))
				{
					UnitSound(pack, unit, moment.Key, moment.OrderBy(f => Variation(unit, f)).ThenBy(f => f, StringComparer.Ordinal).ToList());
				}
			}
		}

		/// <summary>A sound file's variation number (its name's "-&lt;n&gt;"), 0 for the one without, so the plain file comes first.</summary>
		private static int Variation(string unit, string file)
		{
			string name = Path.GetFileNameWithoutExtension(file).Substring(unit.Length + 1);
			int dash = name.LastIndexOf('-');
			return dash > 0 && int.TryParse(name.Substring(dash + 1), out int number) ? number : 0;
		}

		/// <summary>The moment a sound file of a unit's plays at: its name after "&lt;unit&gt;_", without a "-&lt;n&gt;" variation number.</summary>
		private static string Moment(string unit, string file)
		{
			string name = Path.GetFileNameWithoutExtension(file).Substring(unit.Length + 1);
			int dash = name.LastIndexOf('-');
			return dash > 0 && name.Substring(dash + 1).All(char.IsDigit) ? name.Substring(0, dash) : name;
		}

		/// <summary>A piece of a unit's sound moment: its clips (variations) as a sound group of the mod's (sounds/&lt;unit&gt;_&lt;moment&gt;.wav, or .1.wav, .2.wav ...) on the Voices slider, which the unit plays then (its soundConfig).</summary>
		internal static void UnitSound(ImportPack pack, string unit, string moment, List<string> clips)
		{
			ImportItem item = Add(pack, ImportKind.Sounds, StudioText.Plural("import.name.sounds", clips.Count, ("unit", unit), ("moment", moment)), clips[0], clips.ToArray());
			item.Heroes.Add(unit);
			item.Stem = moment;
			foreach (string clip in clips)
			{
				try
				{
					WavFile.Read(File.ReadAllBytes(clip));
				}
				catch (Exception exception)
				{
					item.Problem = StudioText.Get("import.why.sound_wav", ("file", Path.GetFileName(clip)), ("why", exception.Message));
					item.Ticked = false;
					return;
				}
			}
			item.Fill = output =>
			{
				string owner = ImportDecide.Renamed(pack, unit);
				string group = SoundGroup(pack, unit, moment);
				string folder = Lokr.Studio.Sounds.ModSoundGroups.Folder + "/";
				for (int i = 0; i < clips.Count; i++)
				{
					output.Files[folder + group + (clips.Count == 1 ? "" : "." + (i + 1)) + ".wav"] = (File.ReadAllBytes(clips[i]), item);
				}
				JSONObject settings = new JSONObject();
				settings["bus"] = Lokr.Studio.Sounds.SoundBuses.Voices;
				output.Files[folder + group + ".json"] = (Encoding.UTF8.GetBytes(CharacterJson.Write(settings)), item);
				if (!output.Sounds.TryGetValue(owner, out SortedDictionary<string, string> moments))
				{
					moments = new SortedDictionary<string, string>(StringComparer.Ordinal);
					output.Sounds[owner] = moments;
				}
				moments[moment] = group;
			};
		}

		/// <summary>The group name a unit's sound moment is written as (its pack's renames applied).</summary>
		internal static string SoundGroup(ImportPack pack, string unit, string moment)
		{
			return Lokr.Studio.Sounds.ModSoundGroups.OwnName(ImportDecide.Renamed(pack, unit), moment);
		}

		/// <summary>A piece of a sprite effect's or projectile's folder (frames and its settings): assets/scenario/&lt;name&gt;/, as the game reads a mod's (its settings file made empty, the game's defaults, when it has none).</summary>
		internal static void Frames(ImportPack pack, string folder, bool projectile)
		{
			string name = Path.GetFileName(folder);
			string settings = projectile ? ModAssets.ProjectileFile : ModAssets.FxFile;
			List<string> files = Files(folder, true);
			ImportItem item = Add(pack, projectile ? ImportKind.Projectile : ImportKind.Effect, name, folder, files.ToArray());
			if (!files.Any(IsImage))
			{
				item.Problem = StudioText.Get("import.why.no_images");
				item.Ticked = false;
				return;
			}
			string target = Lokr.Studio.Effects.LookFiles.Folder + "/" + name + "/";
			item.Target = target;
			if (!File.Exists(Path.Combine(folder, settings)))
			{
				item.Notes.Add(StudioText.Get("import.note.no_settings", ("file", settings)));
			}
			item.Fill = output =>
			{
				foreach (string file in files)
				{
					output.Files[target + file.Substring(folder.Length + 1).Replace('\\', '/')] = (File.ReadAllBytes(file), item);
				}
				if (!File.Exists(Path.Combine(folder, settings)))
				{
					output.Files[target + settings] = (Encoding.UTF8.GetBytes("{}\n"), item);
				}
			};
		}

		/// <summary>A piece of a loose rig's folder (rig.json and its parts), as the mod's rig of this name (assets/units/&lt;name&gt;/).</summary>
		internal static void LooseRig(ImportPack pack, string folder, string name)
		{
			if (!File.Exists(Path.Combine(folder, "rig.json")))
			{
				Left(pack, folder, ImportKind.Rig, name, StudioText.Get("import.why.rig_json"));
				return;
			}
			List<string> files = Files(folder, true);
			ImportItem item = Add(pack, ImportKind.Rig, name, folder, files.ToArray());
			string target = CharacterFiles.UnitsAssets + "/" + name + "/";
			item.Target = target;
			item.Fill = output =>
			{
				foreach (string file in files)
				{
					output.Files[target + file.Substring(folder.Length + 1).Replace('\\', '/')] = (File.ReadAllBytes(file), item);
				}
			};
		}

		private static void RootFile(ImportPack pack, string file)
		{
			string name = Path.GetFileName(file);
			if (IsShared(pack.Folder) && name.Equals("properties.txt", StringComparison.OrdinalIgnoreCase))
			{
				Left(pack, file, ImportKind.NotTaken, StudioText.Get("import.name.settings"), StudioText.Get("import.why.settings"));
			}
			else if (IsShared(pack.Folder) && Path.GetFileNameWithoutExtension(name).StartsWith("DEFAULT_", StringComparison.OrdinalIgnoreCase))
			{
				Left(pack, file, ImportKind.NotTaken, StudioText.Get("import.name.default_portrait", ("file", name)), StudioText.Get("import.why.default_portrait"));
			}
			else if (!name.StartsWith(".", StringComparison.Ordinal))
			{
				Left(pack, file, ImportKind.NotTaken, name, StudioText.Get("import.why.unknown_root_file"));
			}
		}

		/// <summary>Whether a file is an image the old mods and the game read (PNG, or JPEG).</summary>
		internal static bool IsImage(string file)
		{
			string extension = Path.GetExtension(file).ToLowerInvariant();
			return extension == ".png" || extension == ".jpg" || extension == ".jpeg";
		}
	}
}
