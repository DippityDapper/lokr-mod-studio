using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Ironhide.Legends.Model.Common.Parsers;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using KVLib;
using UnityEngine;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>The cheap way to parse a mods folder's abilities (reading the game's own ability files is most of a content read, about a second): the game's abilities as parsed once a session (StudioContent.Game) with only the mods' ability files parsed over them, as a folder load lays them after the game's (ContentFileSystem.LoadAllText; the first of an id wins, inheritance resolved against every tree, a child given its ancestors' modifiers). Only when that gives what a full parse gives: no loaded mod's C# registers an ability action, expression function or AI consideration under one of the game's names (which would change how the game's own abilities parse), and no mod's ability file or patch is named like one of the game's (which would replace or patch it); otherwise null, and the game's full parse runs. The definitions object is made without its constructor (which parses everything) and its private tables set by reflection; the game's parser, whose making is most of a full parse (about 0.8 s), is made once a session with the game's content and kept, the names the mods' C# adds (ModCode) put into it while the mods' files are parsed and taken out again.</summary>
	public static class ModAbilities
	{
		/// <summary>The folder the game reads abilities from.</summary>
		public const string Folder = "Balance/AbilitiesScript";

		private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

		private static readonly FieldInfo FolderField = typeof(AbilitiesDefinitions).GetField("abilitiesFolder", Hidden);

		private static readonly FieldInfo ParentsField = typeof(AbilitiesDefinitions).GetField("parents", Hidden);

		private static readonly FieldInfo TreesField = typeof(AbilitiesDefinitions).GetField("trees", Hidden);

		private static readonly FieldInfo ResolvedField = typeof(AbilitiesDefinitions).GetField("resolved", Hidden);

		private static HashSet<string> gameFiles;

		private static AbilityParser parser;

		private static readonly object ParserLock = new object();

		/// <summary>What the last Parse's steps took, in milliseconds, for the log: checking it may, copying the game's tables, reading the mods' files, parsing their abilities.</summary>
		public static string LastSteps { get; private set; }

		/// <summary>Why the last Parse gave null, as a code (one of the Why constants), or null when it parsed.</summary>
		public static string LastRefusal { get; private set; }

		/// <summary>Refused: a loaded mod's C# registers an ability action, expression function or AI consideration under one of the game's names.</summary>
		public const string WhyScripts = "mod_scripts";

		/// <summary>Refused: a mod's ability file or patch is named like one of the game's.</summary>
		public const string WhyGameFile = "game_file";

		/// <summary>Refused: the game's definitions no longer keep the tables this reads.</summary>
		public const string WhyChanged = "game_changed";

		/// <summary>The abilities of the content set in use (a mods folder over the game's, with these unsaved files) parsed the cheap way, or null when only a full parse gives them right (LastRefusal says why); errors reading a mod's file are added to errors.</summary>
		public static AbilitiesDefinitions Parse(List<string> errors, IReadOnlyDictionary<string, string> edits = null)
		{
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			LastRefusal = Refusal(edits, out ModCode code);
			double refusal = watch.Elapsed.TotalMilliseconds;
			LastSteps = "check " + refusal.ToString("F0") + " ms";
			if (LastRefusal != null)
			{
				return null;
			}
			watch.Restart();
			AbilitiesDefinitions game;
			using (ContentSet.Use(StudioContent.Game))
			{
				game = AbilitiesDefinitions.instance;
			}
			Dictionary<string, string> parents = new Dictionary<string, string>((Dictionary<string, string>)ParentsField.GetValue(game));
			Dictionary<string, KeyValue> trees = new Dictionary<string, KeyValue>((Dictionary<string, KeyValue>)TreesField.GetValue(game));
			Dictionary<string, KeyValue> resolved = new Dictionary<string, KeyValue>((Dictionary<string, KeyValue>)ResolvedField.GetValue(game));
			AbilitiesDefinitions made = (AbilitiesDefinitions)FormatterServices.GetUninitializedObject(typeof(AbilitiesDefinitions));
			FolderField.SetValue(made, Folder);
			ParentsField.SetValue(made, parents);
			TreesField.SetValue(made, trees);
			ResolvedField.SetValue(made, resolved);
			made.abilities = new Dictionary<string, Ability>(game.abilities);
			made.ability_modifiers = new Dictionary<string, Modifier>(game.ability_modifiers);
			double copy = watch.Elapsed.TotalMilliseconds;
			watch.Restart();
			List<(string file, KeyValue[] read)> files = new List<(string, KeyValue[])>();
			foreach (TextAsset text in ContentFileSystem.LoadAllText(Folder, new TextAsset[0]))
			{
				try
				{
					KeyValue[] read = KeyValuesJson.Read(text.text);
					files.Add((text.name, read));
					foreach (KeyValue tree in read)
					{
						if (!trees.ContainsKey(tree.Key))
						{
							trees.Add(tree.Key, tree);
						}
					}
				}
				catch (Exception exception)
				{
					errors.Add("ability file " + text.name + " can't be read: " + exception.Message);
				}
			}
			double reading = watch.Elapsed.TotalMilliseconds;
			watch.Restart();
			GameParser();
			double made2 = watch.Elapsed.TotalMilliseconds;
			List<string> added = new List<string>();
			lock (ParserLock)
			{
				code.Into(parser);
				try
				{
					foreach ((string file, KeyValue[] read) in files)
					{
						foreach (KeyValue tree in read)
						{
							Add(made, parser, tree, file, trees, resolved, parents, added, errors);
						}
					}
				}
				finally
				{
					code.OutOf(parser);
				}
			}
			foreach (string id in added)
			{
				ShareModifiers(made, id, parents);
			}
			LastSteps = "check " + refusal.ToString("F0") + " ms, copy " + copy.ToString("F0") + " ms, read " + files.Count + " files " + reading.ToString("F0") + " ms, parser " + made2.ToString("F0") + " ms, parse " + added.Count + " abilities " + (watch.Elapsed.TotalMilliseconds - made2).ToString("F0") + " ms";
			return made;
		}

		private static void Add(AbilitiesDefinitions made, AbilityParser parser, KeyValue tree, string file, Dictionary<string, KeyValue> trees, Dictionary<string, KeyValue> resolved, Dictionary<string, string> parents, List<string> added, List<string> errors)
		{
			string parent = AbilityInheritance.ParentOf(tree);
			KeyValue full = tree;
			try
			{
				if (parent != null)
				{
					full = AbilityInheritance.Resolve(tree, trees, resolved);
				}
			}
			catch (FormatException exception)
			{
				errors.Add(exception.Message + " (" + file + ")");
				return;
			}
			Ability ability = parser.ParseAbility(full);
			if (ability == null)
			{
				errors.Add("ability " + tree.Key + " can't be parsed (" + file + ")");
				return;
			}
			if (parent != null && !parents.ContainsKey(ability.abilityId))
			{
				parents.Add(ability.abilityId, parent);
			}
			if (made.abilities.ContainsKey(ability.abilityId))
			{
				errors.Add("ability " + ability.abilityId + " is there twice (" + file + ")");
				return;
			}
			made.abilities.Add(ability.abilityId, ability);
			added.Add(ability.abilityId);
			foreach (Modifier modifier in ability.Modifiers ?? new List<Modifier>())
			{
				if (made.ability_modifiers.ContainsKey(modifier.modifierId))
				{
					errors.Add("modifier " + modifier.modifierId + " of " + ability.abilityId + " is there twice (" + file + ")");
					continue;
				}
				made.ability_modifiers.Add(modifier.modifierId, modifier);
			}
		}

		/// <summary>Gives a mod's ability its ancestors' modifiers it hasn't (by id), nearest first, as the game shares them.</summary>
		private static void ShareModifiers(AbilitiesDefinitions made, string id, Dictionary<string, string> parents)
		{
			if (!parents.TryGetValue(id, out string parent) || !made.abilities.TryGetValue(id, out Ability ability))
			{
				return;
			}
			ability.Modifiers = ability.Modifiers ?? new List<Modifier>();
			HashSet<string> seen = new HashSet<string> { id };
			for (string up = parent; up != null && seen.Add(up); up = parents.TryGetValue(up, out string next) ? next : null)
			{
				if (!made.abilities.TryGetValue(up, out Ability ancestor) || ancestor.Modifiers == null)
				{
					break;
				}
				ability.Modifiers.AddRange(ancestor.Modifiers.Where(m => !ability.Modifiers.Any(own => own.modifierId == m.modifierId)));
			}
		}

		/// <summary>Why the cheap way would differ from a full parse in the content set in use, or null when it wouldn't (code: the names the mods' C# adds, to parse their files with).</summary>
		private static string Refusal(IReadOnlyDictionary<string, string> edits, out ModCode code)
		{
			code = ModCode.None;
			if (FolderField == null || ParentsField == null || TreesField == null || ResolvedField == null)
			{
				return WhyChanged;
			}
			List<ModPack> mods = ContentFileSystem.Mods.Where(m => m.Loaded).ToList();
			if (ContentShares.ModsCarryCode())
			{
				code = ModCode.Of(ModScripts.Active);
				if (code.Replaces(GameParser()))
				{
					return WhyScripts;
				}
			}
			HashSet<string> game = GameFiles();
			foreach (TextAsset text in ContentFileSystem.LoadAllText(Folder, new TextAsset[0]))
			{
				if (game.Contains(text.name))
				{
					return WhyGameFile;
				}
			}
			foreach (ModPack mod in mods)
			{
				List<string> folders = ContentPackages.ModFoldersOnDisk(Folder, mod.root).Select(f => Path.GetFullPath(f).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).ToList();
				IEnumerable<string> onDisk = folders.Where(Directory.Exists).SelectMany(folder => Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
				IEnumerable<string> unsaved = (edits ?? new Dictionary<string, string>()).Keys.Where(path => folders.Any(f => path.StartsWith(f, StringComparison.Ordinal)));
				foreach (string file in onDisk.Concat(unsaved))
				{
					string name = Path.GetFileNameWithoutExtension(file);
					if (name.EndsWith(ContentFileSystem.PatchSuffix, StringComparison.OrdinalIgnoreCase) && game.Contains(name.Substring(0, name.Length - ContentFileSystem.PatchSuffix.Length)))
					{
						return WhyGameFile;
					}
				}
			}
			return null;
		}

		/// <summary>The game's parser, made once a session with the game's content.</summary>
		private static AbilityParser GameParser()
		{
			if (parser == null)
			{
				using (ContentSet.Use(StudioContent.Game))
				{
					parser = new AbilityParser();
				}
			}
			return parser;
		}

		/// <summary>The names a content set's mods' C# registers for parsing abilities, as the game's content registry finds them in its mod assemblies (load order, a later one's of a name winning): ability actions ([AbilityActionType], an AbilityAction with a public static ParseConfig GetParseConfig()), expression functions ([ExpressionFunctionType], an IExpression class with a public constructor taking IExpression[]) and AI considerations ([AIConsiderationType], an AIConsiderationDataSource with GetParseConfig); a type of the wrong shape left out, as the registry leaves it out.</summary>
		private sealed class ModCode
		{
			public static readonly ModCode None = new ModCode();

			private readonly Dictionary<string, Type> actions = new Dictionary<string, Type>();

			private readonly Dictionary<string, Type> functions = new Dictionary<string, Type>();

			private readonly Dictionary<string, Type> considerations = new Dictionary<string, Type>();

			/// <summary>The names registered in these mod assemblies.</summary>
			public static ModCode Of(IEnumerable<Assembly> assemblies)
			{
				ModCode code = new ModCode();
				foreach (Assembly assembly in assemblies)
				{
					foreach (Type type in Types(assembly))
					{
						AbilityActionTypeAttribute action = type.GetCustomAttribute<AbilityActionTypeAttribute>();
						if (action != null && typeof(AbilityAction).IsAssignableFrom(type) && ParseConfigOf(type) != null)
						{
							code.actions[action.name] = type;
						}
						ExpressionFunctionTypeAttribute function = type.GetCustomAttribute<ExpressionFunctionTypeAttribute>();
						if (function != null && typeof(IExpression).IsAssignableFrom(type) && !type.IsAbstract && type.GetConstructor(new[] { typeof(IExpression[]) }) != null)
						{
							code.functions[function.name] = type;
						}
						AIConsiderationTypeAttribute consideration = type.GetCustomAttribute<AIConsiderationTypeAttribute>();
						if (consideration != null && typeof(Ironhide.Legends.Controller.Game.AI.AIConsiderationDataSource).IsAssignableFrom(type) && !type.IsAbstract && ParseConfigOf(type) != null)
						{
							code.considerations[consideration.name] = type;
						}
					}
				}
				return code;
			}

			/// <summary>Whether any of its names is one the game's parser has already (it would replace the game's own).</summary>
			public bool Replaces(AbilityParser game)
			{
				return actions.Keys.Any(game.genericClassConfigs.ContainsKey) || functions.Keys.Any(game.expressionFunctions.ContainsKey) || considerations.Keys.Any(game.aiConsiderationSources.ContainsKey);
			}

			/// <summary>Puts its names into the game's parser, as the parser's making puts a content set's registered ones (none of them the game's: Replaces).</summary>
			public void Into(AbilityParser game)
			{
				foreach (KeyValuePair<string, Type> action in actions)
				{
					game.genericClassConfigs[action.Key] = (ParseConfig)ParseConfigOf(action.Value).Invoke(null, null);
				}
				foreach (KeyValuePair<string, Type> function in functions)
				{
					game.expressionFunctions[function.Key] = function.Value;
				}
				foreach (KeyValuePair<string, Type> consideration in considerations)
				{
					game.aiConsiderationSources[consideration.Key] = (ParseConfig)ParseConfigOf(consideration.Value).Invoke(null, null);
				}
			}

			/// <summary>Takes its names out of the game's parser again.</summary>
			public void OutOf(AbilityParser game)
			{
				foreach (string name in actions.Keys)
				{
					game.genericClassConfigs.Remove(name);
				}
				foreach (string name in functions.Keys)
				{
					game.expressionFunctions.Remove(name);
				}
				foreach (string name in considerations.Keys)
				{
					game.aiConsiderationSources.Remove(name);
				}
			}

			private static MethodInfo ParseConfigOf(Type type)
			{
				MethodInfo method = type.GetMethod("GetParseConfig", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
				return method != null && method.ReturnType == typeof(ParseConfig) ? method : null;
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
			}
		}

		/// <summary>The names of the game's own ability files (its Resources folder's and its packages'), read once a session.</summary>
		private static HashSet<string> GameFiles()
		{
			if (gameFiles != null)
			{
				return gameFiles;
			}
			HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (TextAsset text in ContentPackages.WithPackages(Folder, Resources.LoadAll<TextAsset>(Folder)))
			{
				names.Add(text.name);
				Resources.UnloadAsset(text);
			}
			gameFiles = names;
			return names;
		}
	}
}
