using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Units.Abilities;
using UnityEngine;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>One name a field can be given from a list (a hit's tag, an achievement, an encounter's cinematic, a C# action type, a hook): what is written (its id), its name in words where the game has some, a line saying what or where it is, and where it comes from (null: the game's).</summary>
	public sealed class TypedName
	{
		/// <summary>What the field is given (the id, as its picker writes it by the field's kind).</summary>
		public string Id;

		/// <summary>Its name in words.</summary>
		public string Name;

		/// <summary>The line under its name.</summary>
		public string Detail;

		/// <summary>The mod it comes from, or null for the game's.</summary>
		public string Mod;
	}

	/// <summary>The names typed in an ability's fields that its pickers list (F3): a hit's tags (the 18 the game's parser takes, and the tags a mod's AddHitTag gives), the game's achievements and adventure summaries' counts (their words from the game's texts), every encounter's cinematics (the mod's encounters first), the game's C# action types CallFunction runs, and the C# hooks Hook runs; each read from the game (its files, its texts, its assemblies) as it is, never copied.</summary>
	public static class TypedNames
	{
		/// <summary>What an adventure summary's count is written with before its id ("#summary.triple_kills").</summary>
		public const string SummaryPrefix = "summary.";

		/// <summary>The game's achievements' file in its Resources.</summary>
		public const string AchievementsFile = "balance/achievements/AchievementsConfig";

		/// <summary>The game's adventure summaries' files in its Resources (an adventure's, an arena's).</summary>
		public static readonly string[] SummaryFiles = { "balance/adventuresummary/AdventureSummaryConfig", "balance/adventuresummary/ArenaSummaryConfig" };

		/// <summary>The namespace the game's own C# action types for CallFunction are in.</summary>
		public const string FunctionNamespace = "Ironhide.Legends.Content.Abilities";

		private static List<string> achievements;

		private static List<string> summaries;

		private static List<(string encounter, string cinematic)> gameCinematics;

		private static List<string> functions;

		/// <summary>The tags a hit's Tags may hold (the game's parser refuses any other there).</summary>
		public static IReadOnlyList<string> HitTags => AdvancedChecks.HitTags;

		/// <summary>The tags a list of tags names ("stringList(#RAY, #MAGICAL)": RAY, MAGICAL), in its order; null when it is more than a plain list of #names (a formula), empty when it is empty.</summary>
		public static List<string> TagsOf(string text)
		{
			string written = (text ?? "").Trim();
			if (written.Length == 0)
			{
				return new List<string>();
			}
			Match list = Regex.Match(written, "^stringList\\s*\\((.*)\\)$");
			if (!list.Success)
			{
				return null;
			}
			List<string> tags = new List<string>();
			foreach (string part in list.Groups[1].Value.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
			{
				Match tag = Regex.Match(part, "^#([A-Za-z_][A-Za-z0-9_]*)$");
				if (!tag.Success)
				{
					return null;
				}
				tags.Add(tag.Groups[1].Value);
			}
			return tags;
		}

		/// <summary>A list of tags as a hit's Tags writes it (stringList(#A, #B)), "" for none.</summary>
		public static string TagsText(IEnumerable<string> tags)
		{
			List<string> listed = tags.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.Ordinal).ToList();
			return listed.Count == 0 ? "" : "stringList(" + string.Join(", ", listed.Select(t => "#" + t)) + ")";
		}

		/// <summary>The tags a list of tags has with one tag switched (added last when it hasn't it, taken out when it has).</summary>
		public static string Toggled(string text, string tag)
		{
			List<string> tags = TagsOf(text) ?? new List<string>();
			if (tags.Contains(tag))
			{
				tags.Remove(tag);
			}
			else
			{
				tags.Add(tag);
			}
			return TagsText(tags);
		}

		/// <summary>The tags of a mod's own: those its abilities' AddHitTag actions give (and the ability being edited's), in the order first met.</summary>
		public static List<string> ModHitTags(string modRoot, OrderedJson editing)
		{
			List<string> found = new List<string>();
			void Collect(OrderedJson value)
			{
				if (value == null)
				{
					return;
				}
				foreach (KeyValuePair<string, OrderedJson> member in value.Members)
				{
					if (member.Key == "AddHitTag" && member.Value.IsObject && member.Value["Tag"] is OrderedJson tag && tag.IsString)
					{
						Match plain = Regex.Match(tag.Text.Trim(), "^#?([A-Za-z_][A-Za-z0-9_]*)$");
						if (plain.Success && !found.Contains(plain.Groups[1].Value))
						{
							found.Add(plain.Groups[1].Value);
						}
					}
					Collect(member.Value);
				}
				foreach (OrderedJson item in value.Items)
				{
					Collect(item);
				}
			}
			Collect(editing);
			string folder = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, AbilityFiles.Folder);
			if (folder != null && Directory.Exists(folder))
			{
				foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					try
					{
						Collect(OrderedJson.Parse(File.ReadAllText(file)));
					}
					catch (Exception exception) when (exception is FormatException || exception is IOException || exception is InvalidOperationException)
					{
						Debug.LogWarning("STUDIO_ADVANCED " + file + " couldn't be read for its hit tags: " + exception.Message);
					}
				}
			}
			return found.Where(t => !HitTags.Contains(t)).ToList();
		}

		/// <summary>The game's achievements by id, in its file's order (read once).</summary>
		public static IReadOnlyList<string> Achievements()
		{
			return achievements ?? (achievements = IdsIn(AchievementsFile, "achievements"));
		}

		/// <summary>The game's adventure summaries' counts by id (an adventure's, then an arena's), each once, in their files' order (read once).</summary>
		public static IReadOnlyList<string> Summaries()
		{
			if (summaries == null)
			{
				List<string> all = new List<string>();
				all.AddRange(IdsIn(SummaryFiles[0], "adventureSummaryItems"));
				foreach (string file in SummaryFiles.Skip(1))
				{
					OrderedJson root = Read(file);
					foreach (KeyValuePair<string, OrderedJson> member in root?.Members ?? new List<KeyValuePair<string, OrderedJson>>())
					{
						all.AddRange(member.Value.Items.Where(i => i.IsObject && i["id"] != null && i["id"].IsString).Select(i => i["id"].Text));
						if (member.Value.IsString && member.Key.EndsWith("Id", StringComparison.Ordinal))
						{
							all.Add(member.Value.Text);
						}
					}
				}
				summaries = all.Where(i => !string.IsNullOrEmpty(i)).Distinct(StringComparer.Ordinal).ToList();
			}
			return summaries;
		}

		/// <summary>A summary's id as an action writes it, from what follows its prefix ("triple_kills": "summary.triple_kills").</summary>
		public static string SummaryId(string id)
		{
			return id != null && id.StartsWith(SummaryPrefix, StringComparison.Ordinal) ? id : SummaryPrefix + id;
		}

		/// <summary>The achievements in a content as picker names: each with the name players read and what it asks for (the game's texts), its id under it.</summary>
		public static List<TypedName> AchievementNames(Func<string, string> text)
		{
			return Achievements().Select(id => new TypedName { Id = id, Name = Words(text?.Invoke("ACHIEVEMENT_" + id + "_NAME"), id), Detail = Detail(text?.Invoke("ACHIEVEMENT_" + id + "_DESC"), id) }).ToList();
		}

		/// <summary>The adventure summaries' counts as picker names (written summary.&lt;id&gt;): each with the name players read and what it counts (the game's texts), its id under it.</summary>
		public static List<TypedName> SummaryNames(Func<string, string> text)
		{
			return Summaries().Select(id => new TypedName { Id = SummaryId(id), Name = Words(text?.Invoke("SUMMARY_ADVENTURE_" + id + "_NAME"), id), Detail = Detail(text?.Invoke("SUMMARY_ADVENTURE_" + id + "_DESC"), SummaryId(id)) }).ToList();
		}

		/// <summary>The cinematics an ability can queue (QueueCinematic): each encounter's (its file's "cinematics"), the mod's encounters first, then the game's (read once a session), each with its encounter in words, by name.</summary>
		public static List<TypedName> Cinematics(string modRoot, string modId)
		{
			List<TypedName> found = new List<TypedName>();
			if (!string.IsNullOrEmpty(modRoot))
			{
				foreach (string folder in ContentPackages.ModFoldersOnDisk(EncounterJsonLoader.Folder, modRoot).Where(Directory.Exists))
				{
					foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
					{
						string encounter = Path.GetFileNameWithoutExtension(file);
						string text;
						try
						{
							text = File.ReadAllText(file);
						}
						catch (IOException exception)
						{
							Debug.LogWarning("STUDIO_ADVANCED " + file + " couldn't be read for its cinematics: " + exception.Message);
							continue;
						}
						foreach (string cinematic in CinematicsIn(text, file))
						{
							found.Add(new TypedName { Id = cinematic, Name = cinematic, Detail = StudioText.Get("ability_advanced.pick.cinematic_of", ("encounter", EncounterWords.Readable(encounter))), Mod = modId ?? "" });
						}
					}
				}
			}
			if (gameCinematics == null)
			{
				List<(string, string)> game = new List<(string, string)>();
				using (ContentSet.Use(StudioContent.Game))
				{
					foreach (KeyValuePair<string, TextAsset> file in EncounterJsonLoader.Files().OrderBy(f => f.Key, StringComparer.Ordinal))
					{
						if (file.Key == EncounterJsonLoader.DefaultScript || file.Value == null)
						{
							continue;
						}
						game.AddRange(CinematicsIn(file.Value.text, file.Key).Select(c => (file.Key, c)));
					}
				}
				gameCinematics = game;
			}
			foreach ((string encounter, string cinematic) in gameCinematics)
			{
				found.Add(new TypedName { Id = cinematic, Name = cinematic, Detail = StudioText.Get("ability_advanced.pick.cinematic_of", ("encounter", EncounterWords.Readable(encounter))) });
			}
			return found;
		}

		/// <summary>The names of an encounter file's cinematics (its "cinematics" object's keys), none when it can't be read.</summary>
		private static IEnumerable<string> CinematicsIn(string text, string where)
		{
			try
			{
				OrderedJson root = OrderedJson.Parse(JsonText.StripComments(text ?? ""));
				OrderedJson cinematics = root?["cinematics"];
				return cinematics != null && cinematics.IsObject ? cinematics.Members.Select(m => m.Key).ToList() : new List<string>();
			}
			catch (Exception exception) when (exception is FormatException || exception is InvalidOperationException)
			{
				Debug.LogWarning("STUDIO_ADVANCED encounter " + where + " couldn't be read for its cinematics: " + exception.Message);
				return new List<string>();
			}
		}

		/// <summary>The game's own C# action types CallFunction can run (its abilities' scripts: AbilityAction types of FunctionNamespace with a parse config), by full name (read once).</summary>
		public static IReadOnlyList<string> Functions()
		{
			if (functions == null)
			{
				List<string> found = new List<string>();
				foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => !ModScripts.IsModAssembly(a)))
				{
					foreach (Type type in Types(assembly))
					{
						if (type.Namespace == FunctionNamespace && !type.IsAbstract && typeof(AbilityAction).IsAssignableFrom(type) && type.GetMethod("GetParseConfig", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy) != null)
						{
							found.Add(type.FullName);
						}
					}
				}
				functions = found.Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList();
			}
			return functions;
		}

		/// <summary>The C# action types as picker names: each by its class's words ("Krum select targets"), with the game's abilities running it.</summary>
		public static List<TypedName> FunctionNames()
		{
			return Functions().Select(f => new TypedName { Id = f, Name = EncounterWords.Readable(f.Substring(f.LastIndexOf('.') + 1)), Detail = UsedBy("CallFunction", "Function", f) }).ToList();
		}

		/// <summary>The C# hooks an ability's Hook can run in the content in use (public static methods of [ContentHooks] classes taking an AbilityContext or an AbilityCall): the mods' first (modId's own first of them), then the game's, each by its words with where it comes from.</summary>
		public static List<TypedName> Hooks(string modId)
		{
			List<(int order, TypedName name)> found = new List<(int, TypedName)>();
			foreach (KeyValuePair<string, MethodInfo> hook in ContentHooks.All)
			{
				ParameterInfo[] parameters = hook.Value.GetParameters();
				if (parameters.Length != 1 || parameters[0].ParameterType != typeof(AbilityContext) && parameters[0].ParameterType != typeof(AbilityCall) || hook.Value.ReturnType != typeof(void))
				{
					continue;
				}
				bool mod = ModScripts.IsModAssembly(hook.Value.DeclaringType.Assembly);
				string detail = mod ? StudioText.Get("ability_advanced.pick.hook_mod", ("id", hook.Key)) : UsedBy("Hook", "Action", hook.Key);
				found.Add((mod ? 0 : 1, new TypedName { Id = hook.Key, Name = EncounterWords.Readable(hook.Value.Name), Detail = detail, Mod = mod ? modId ?? "" : null }));
			}
			return found.OrderBy(f => f.order).ThenBy(f => f.name.Id, StringComparer.Ordinal).Select(f => f.name).ToList();
		}

		/// <summary>The line under a C# name: its id and the game's abilities naming it there (the first few), or that none does.</summary>
		private static string UsedBy(string action, string param, string id)
		{
			List<string> users = GameAbilityUsage.Game.Abilities.Where(a => Names(a.Value, action, param, id)).Select(a => a.Key).OrderBy(a => a, StringComparer.Ordinal).ToList();
			return users.Count == 0 ? StudioText.Get("ability_advanced.pick.csharp_unused", ("id", id)) : StudioText.Get("ability_advanced.pick.csharp_used", ("id", id), ("abilities", StudioText.List(users.Take(3).ToList())));
		}

		/// <summary>Whether an ability's JSON has an action of a type whose parameter names an id.</summary>
		private static bool Names(OrderedJson value, string action, string param, string id)
		{
			if (value == null)
			{
				return false;
			}
			foreach (KeyValuePair<string, OrderedJson> member in value.Members)
			{
				if (member.Key == action && member.Value.IsObject && member.Value[param]?.Text == id || Names(member.Value, action, param, id))
				{
					return true;
				}
			}
			return value.Items.Any(i => Names(i, action, param, id));
		}

		private static IEnumerable<Type> Types(Assembly assembly)
		{
			try
			{
				return assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException exception)
			{
				return exception.Types.Where(t => t != null);
			}
			catch (Exception)
			{
				return Array.Empty<Type>();
			}
		}

		/// <summary>The ids of a list of objects in one of the game's files (its "id"s), in its order; none when it can't be read.</summary>
		private static List<string> IdsIn(string file, string list)
		{
			OrderedJson root = Read(file);
			OrderedJson items = root?[list];
			return items == null ? new List<string>() : items.Items.Where(i => i.IsObject && i["id"] != null && i["id"].IsString).Select(i => i["id"].Text).Where(i => i.Length > 0).Distinct(StringComparer.Ordinal).ToList();
		}

		/// <summary>One of the game's files in its Resources as JSON, or null when it has none or it can't be read.</summary>
		private static OrderedJson Read(string file)
		{
			TextAsset asset = Resources.Load<TextAsset>(file);
			if (asset == null)
			{
				return null;
			}
			try
			{
				return OrderedJson.Parse(JsonText.StripComments(asset.text));
			}
			catch (Exception exception) when (exception is FormatException || exception is InvalidOperationException)
			{
				Debug.LogWarning("STUDIO_ADVANCED the game's " + file + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>A name in words: the game's text when it has one, else the id's words.</summary>
		private static string Words(string text, string id)
		{
			return string.IsNullOrWhiteSpace(text) || text == id ? EncounterWords.Readable(id) : text.Trim();
		}

		/// <summary>The line under a name: what the game's text says it is (its {placeholders} as "n") and its id.</summary>
		private static string Detail(string text, string id)
		{
			string said = string.IsNullOrWhiteSpace(text) ? null : Regex.Replace(text.Trim(), "\\{[^}]*\\}", "n");
			return said == null ? id : StudioText.Get("ability_advanced.pick.said", ("name", said), ("detail", id));
		}
	}
}
