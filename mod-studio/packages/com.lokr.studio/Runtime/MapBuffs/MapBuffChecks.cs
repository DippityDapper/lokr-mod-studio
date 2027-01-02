using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Metagame.Common;
using Ironhide.Legends.Model.Metagame.Heroes;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.MapBuffs
{
	/// <summary>What the checks found about a map buff: an error (the game stops loading map buffs, so no run starts), a warning (it loads but not as meant) or a note.</summary>
	public sealed class MapBuffProblem
	{
		public bool Error;

		public bool Note;

		public string Text;
	}

	/// <summary>A map buff as the game's own reading code reads it with the rest of a content's buffs: its entry made into the game's definition (DataJson's reading, MapModifierParser.ParseModifier), every buff of the content registered as the game's loader registers them (HeroManager.RegisterMapModifier, the draft's file in its place), what that found wrong, and the buff the game's table gives for its category and level.</summary>
	public sealed class MapBuffReading
	{
		/// <summary>The buff's id.</summary>
		public string Id;

		/// <summary>Its definition as the game's parser made it, or null when it couldn't.</summary>
		public MapHeroModifierDefinition Definition;

		/// <summary>The buffs registered as the game registers them (a hero manager of its own, never the game's).</summary>
		public HeroManager Registry = new HeroManager();

		/// <summary>What was found, errors first.</summary>
		public List<MapBuffProblem> Problems = new List<MapBuffProblem>();

		/// <summary>The id of the buff the game's table gives for this one's category and level (HeroManager.GetModifier), or null (none, or the table couldn't be made).</summary>
		public string ByCategory;

		/// <summary>Whether the game's table of buffs by category and level could be made.</summary>
		public bool TableMade;

		/// <summary>The buff the game gives for a name (an id, or one of its table's), or null.</summary>
		public string Resolve(string archetype)
		{
			try
			{
				return Registry.GetModifier(archetype)?.id;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return null;
			}
		}

		/// <summary>The buff the game gives for a category and level, or null.</summary>
		public string Resolve(string category, int level)
		{
			try
			{
				return Registry.GetModifier(category, level)?.id;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return null;
			}
		}
	}

	/// <summary>Who uses a map buff in a content: the quests whose rewards give it (applyModifier naming it, or its category and level when the game's table gives it for them), those that move its category up or down (changeModifier, when it is in the category's table), and the ability modifiers that name it as their MapMapping (what it does in a fight).</summary>
	public sealed class MapBuffUses
	{
		public List<string> GivenBy = new List<string>();

		public List<string> MovedBy = new List<string>();

		public List<string> Fights = new List<string>();
	}

	/// <summary>A map buff checked by the game's own reading code, never a copy of it: the content's map buff files as the game lists them (DataJson.Files("MapModifiers")), the draft's file in its place (as on disk while unchanged, else as Save would write it), each read by DataJson (strict JSON, hooks and values as the game makes them) into the game's MapModifierParser and registered in a hero manager of its own as the game's loader registers them (a duplicate id refused in the game's words); the C# hooks its events name looked up in the game's ContentHooks; the game's categories (HeroManager.GetModifierCategories) and its table by category and level (HeroManager.GetModifier); its icon looked up as the game looks it up. Who uses it is read from the content's quests and abilities.</summary>
	public static class MapBuffChecks
	{
		/// <summary>The kind of map buff files the game reads (DataJson.Files).</summary>
		public const string Kind = "MapModifiers";

		/// <summary>The result type of the game's quests that gives a map buff.</summary>
		public const string ApplyType = "applyModifier";

		/// <summary>The result type that moves a category's level up or down.</summary>
		public const string ChangeType = "changeModifier";

		private sealed class Gift
		{
			public string quest;

			public string type;

			public string archetype;

			public string category;

			public int level;
		}

		private static readonly ConditionalWeakTable<ContentSet, List<Gift>> gifts = new ConditionalWeakTable<ContentSet, List<Gift>>();

		/// <summary>The game's categories of map buffs (those its hero bar shows and its table gives by level).</summary>
		public static IReadOnlyList<string> Categories => new HeroManager().GetModifierCategories();

		/// <summary>Reads a buff as it is now with the rest of a content's buffs (null content: the game's alone), as the game's loader would.</summary>
		public static MapBuffReading Read(StudioContent content, MapBuffDraft draft)
		{
			MapBuffReading reading = new MapBuffReading { Id = draft.Id };
			MapModifierParser parser = new MapModifierParser();
			using (Use(content))
			{
				List<(string name, string text)> files = new List<(string, string)>();
				try
				{
					files = DataJson.Files(Kind).Select(f => (f.Key, f.Value.text)).ToList();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_MAPBUFF the content's map buff files couldn't be listed: " + exception.Message);
				}
				string mine = !draft.ChangesGame && !draft.Unsaved && System.IO.File.Exists(draft.FilePath) ? System.IO.File.ReadAllText(draft.FilePath) : draft.ReadText();
				int at = files.FindIndex(f => f.name == draft.FileName);
				if (at >= 0)
				{
					files[at] = (draft.FileName, mine);
				}
				else
				{
					files.Add((draft.FileName, mine));
				}
				foreach ((string name, string text) in files)
				{
					bool own = name == draft.FileName;
					List<string> hooks = own ? MissingHooks(draft) : new List<string>();
					foreach (string hook in hooks)
					{
						reading.Problems.Add(new MapBuffProblem { Error = true, Text = hook });
					}
					TextAsset file = new TextAsset(text ?? "") { name = name };
					try
					{
						IDictionary<string, object> buffs = DataJson.ToValue(DataJson.Parse(file)) as IDictionary<string, object> ?? throw new FormatException(StudioText.Get("mapbuff.check.not_object"));
						foreach (KeyValuePair<string, object> pair in buffs)
						{
							try
							{
								IDictionary<string, object> fields = pair.Value as IDictionary<string, object> ?? throw new FormatException(StudioText.Get("mapbuff.check.entry_not_object", ("buff", pair.Key)));
								MapHeroModifierDefinition definition = parser.ParseModifier(pair.Key, fields);
								if (own && pair.Key == draft.Id)
								{
									reading.Definition = definition;
								}
								reading.Registry.RegisterMapModifier(definition);
							}
							catch (Exception exception) when (!(exception is OutOfMemoryException))
							{
								if (own || pair.Key == draft.Id)
								{
									reading.Problems.Add(new MapBuffProblem { Error = true, Text = StudioText.Get("mapbuff.check.game_stops", ("file", name), ("why", exception.Message)) });
								}
							}
						}
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						if (own && hooks.Count == 0)
						{
							reading.Problems.Add(new MapBuffProblem { Error = true, Text = StudioText.Get("mapbuff.check.game_stops", ("file", name), ("why", exception.Message)) });
						}
						else if (!own)
						{
							Debug.LogWarning("STUDIO_MAPBUFF the game couldn't read " + name + ": " + exception.Message);
						}
					}
					finally
					{
						UnityEngine.Object.DestroyImmediate(file);
					}
				}
				Facts(reading, draft);
			}
			reading.Problems = reading.Problems.OrderBy(p => p.Error ? 0 : p.Note ? 2 : 1).ToList();
			return reading;
		}

		/// <summary>Who uses a buff in a content (its quests read once per content), by the game's table as the reading registered it.</summary>
		public static MapBuffUses Uses(StudioContent content, MapBuffReading reading)
		{
			MapBuffUses uses = new MapBuffUses();
			MapHeroModifierDefinition definition = reading.Definition;
			bool inTable = definition != null && reading.TableMade && (reading.Resolve(definition.category, -1) == reading.Id || reading.Resolve(definition.category, 1) == reading.Id);
			foreach (Gift gift in GiftsOf(content))
			{
				if (gift.type == ApplyType)
				{
					string given = gift.archetype != null ? reading.Resolve(gift.archetype) : reading.Resolve(gift.category, gift.level);
					if (given == reading.Id && !uses.GivenBy.Contains(gift.quest))
					{
						uses.GivenBy.Add(gift.quest);
					}
				}
				else if (gift.type == ChangeType && inTable && gift.category == definition.category && !uses.MovedBy.Contains(gift.quest))
				{
					uses.MovedBy.Add(gift.quest);
				}
			}
			uses.GivenBy.Sort(StringComparer.Ordinal);
			uses.MovedBy.Sort(StringComparer.Ordinal);
			using (Use(content))
			{
				try
				{
					uses.Fights = AbilitiesDefinitions.instance.ability_modifiers.Values.Where(m => m != null && m.mapMapping == reading.Id).Select(m => m.modifierId).OrderBy(m => m, StringComparer.Ordinal).ToList();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_MAPBUFF the abilities couldn't be read for " + reading.Id + ": " + exception.Message);
				}
			}
			return uses;
		}

		private static void Facts(MapBuffReading reading, MapBuffDraft draft)
		{
			MapHeroModifierDefinition definition = reading.Definition;
			try
			{
				_ = reading.Registry.ModifiersDefinitionsPerCategory;
				reading.TableMade = true;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				reading.Problems.Add(new MapBuffProblem { Error = true, Text = StudioText.Get("mapbuff.check.no_table", ("categories", StudioText.List(Categories.ToList())), ("why", exception.Message)) });
			}
			if (definition == null)
			{
				return;
			}
			List<string> categories = reading.Registry.GetModifierCategories().ToList();
			if (string.IsNullOrEmpty(definition.category))
			{
				reading.Problems.Add(new MapBuffProblem { Text = StudioText.Get("mapbuff.check.no_category", ("categories", StudioText.List(categories))) });
			}
			else if (!categories.Contains(definition.category))
			{
				reading.Problems.Add(new MapBuffProblem { Text = StudioText.Get("mapbuff.check.own_category", ("category", definition.category), ("categories", StudioText.List(categories)), ("id", draft.Id)) });
			}
			else if (reading.TableMade)
			{
				reading.ByCategory = reading.Resolve(definition.category, definition.level);
				if (definition.level == 0)
				{
					reading.Problems.Add(new MapBuffProblem { Text = StudioText.Get("mapbuff.check.level_zero", ("id", draft.Id)) });
				}
				else if (reading.ByCategory != null && reading.ByCategory != draft.Id)
				{
					reading.Problems.Add(new MapBuffProblem { Note = true, Text = StudioText.Get("mapbuff.check.by_category", ("category", definition.category), ("level", definition.level), ("other", reading.ByCategory), ("id", draft.Id)) });
				}
			}
			if (definition.icon != null && draft.Pending == null && !MapBuffIcons.Exists(definition.icon))
			{
				reading.Problems.Add(new MapBuffProblem { Text = StudioText.Get("mapbuff.check.no_icon", ("icon", definition.icon)) });
			}
			if (draft.Text(draft.NameKey, Texts.TextLanguages.English) == null && (!draft.ChangesGame || MapBuffIcons.GameText(draft.ModRoot, draft.NameKey) == null))
			{
				reading.Problems.Add(new MapBuffProblem { Text = StudioText.Get("mapbuff.check.no_name", ("key", draft.NameKey)) });
			}
			if (draft.Text(draft.DescriptionKey, Texts.TextLanguages.English) == null && (!draft.ChangesGame || MapBuffIcons.GameText(draft.ModRoot, draft.DescriptionKey) == null))
			{
				reading.Problems.Add(new MapBuffProblem { Note = true, Text = StudioText.Get("mapbuff.check.no_description") });
			}
		}

		private static List<string> MissingHooks(MapBuffDraft draft)
		{
			List<string> missing = new List<string>();
			IReadOnlyDictionary<string, System.Reflection.MethodInfo> hooks;
			try
			{
				hooks = ContentHooks.All;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_MAPBUFF the C# hooks couldn't be listed: " + exception.Message);
				return missing;
			}
			JSONNode events = draft.Entry["events"];
			if (CharacterJson.Missing(events) || !events.IsObject)
			{
				return missing;
			}
			foreach (KeyValuePair<string, JSONNode> handler in events.Linq)
			{
				if (handler.Value.IsObject && handler.Value["hook"].IsString && !hooks.ContainsKey(handler.Value["hook"].Value))
				{
					missing.Add(StudioText.Get("mapbuff.check.no_hook", ("event", handler.Key), ("hook", handler.Value["hook"].Value)));
				}
			}
			return missing;
		}

		private static List<Gift> GiftsOf(StudioContent content)
		{
			ContentSet set = content?.Set ?? StudioContent.Game;
			if (gifts.TryGetValue(set, out List<Gift> known))
			{
				return known;
			}
			List<Gift> found = new List<Gift>();
			using (ContentSet.Use(set))
			{
				try
				{
					foreach (TextAsset file in ContentFileSystem.LoadFolder(QuestJsonLoader.Folder))
					{
						JSONNode root = CharacterJson.Read(file.text);
						if (root == null)
						{
							continue;
						}
						foreach (JSONNode quest in root.IsArray ? root.Children.ToList() : new List<JSONNode> { root })
						{
							string id = quest.IsObject && quest["id"].IsString ? quest["id"].Value : null;
							if (id != null)
							{
								Walk(quest, id, found);
							}
						}
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_MAPBUFF the quests couldn't be read for their map buffs: " + exception.Message);
				}
			}
			gifts.Add(set, found);
			return found;
		}

		private static void Walk(JSONNode node, string quest, List<Gift> found)
		{
			if (node.IsObject)
			{
				string type = node["type"].IsString ? node["type"].Value : null;
				if (type == ApplyType || type == ChangeType)
				{
					found.Add(new Gift
					{
						quest = quest,
						type = type,
						archetype = node["archetype"].IsString ? node["archetype"].Value : null,
						category = node["category"].IsString ? node["category"].Value : null,
						level = node["level"].IsNumber ? node["level"].AsInt : 0
					});
				}
				foreach (KeyValuePair<string, JSONNode> child in node.Linq)
				{
					Walk(child.Value, quest, found);
				}
			}
			else if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					Walk(child, quest, found);
				}
			}
		}

		private static IDisposable Use(StudioContent content)
		{
			return content != null ? content.Use() : ContentSet.Use(StudioContent.Game);
		}
	}
}
