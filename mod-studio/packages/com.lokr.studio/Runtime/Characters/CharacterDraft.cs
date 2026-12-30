using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>Whether a character is a hero (the player's: a roster entry, level picks, lore, portraits) or an enemy (the game's AI moves it).</summary>
	public enum CharacterKind
	{
		Hero,
		Enemy
	}

	/// <summary>Where a character's body comes from: a game unit's (its Model and rig, MetaExo), a flipbook folder in the mod (assets/units/&lt;name&gt;/, frames per animation), a part rig in the mod (rig.json), an art program's files (Krita, Aseprite; Krita is the name it had first) the Art module turns into a flipbook folder, or a game body repainted part by part (repaint.json: the game rig's motion, the modder's pictures for the parts they painted, from one layered file).</summary>
	public enum BodyKind
	{
		None,
		Game,
		Flipbook,
		Rig,
		Krita,
		Repaint
	}

	/// <summary>A hero's portrait slots, as the game draws them (mod-assets.md, "A hero's six portraits"): the party bar's mini portrait, the hero screen's big one and the banner (pictures only), the map hero bar's and the challenges' (a picture, else the body's portrait pose), and its figure on the map (a picture, else the party token's).</summary>
	public enum PortraitSlot
	{
		Mini,
		Big,
		Banner,
		Map,
		Challenge,
		MapFigure
	}

	/// <summary>A recruit's three lines in a tavern: the reply that goes to talk to it, what it says, and the reply that recruits it.</summary>
	public enum RecruitLine
	{
		Talk,
		Text,
		Join
	}

	/// <summary>How the game's AI moves an enemy, each one of the game's own ways as move skills among its skills (as the kit's UnitMoves): the plain walk (none), to the nearest enemy, keeping its distance, staying where it is, or its own mix.</summary>
	public enum MoveWay
	{
		Plain,
		Nearest,
		Distance,
		Stays,
		Own
	}

	/// <summary>One level of a character: its unit id and its stats as the game builds them (its own, else inherited from the level before or its base), which the workbench edits; saving writes only what then differs from what the files give.</summary>
	public sealed class CharacterLevel
	{
		internal readonly Dictionary<string, double> values = new Dictionary<string, double>(StringComparer.Ordinal);

		internal readonly Dictionary<string, double> loaded = new Dictionary<string, double>(StringComparer.Ordinal);

		internal JSONNode fields = new JSONObject();

		internal JSONNode loadedFields = new JSONObject();

		internal CharacterLevel(string unitId)
		{
			UnitId = unitId;
		}

		/// <summary>The level's own fields the workbench has no control of its own for, as its unit's file writes them (states, tags, configs, its icon, an unknown key, ...: every key but its stats, and for the first level but its base, unique id, name key, body, basic attack, skills, level picks, sounds and portrait colour); changed through CharacterFields, saved where they differ from what the file held.</summary>
		public JSONNode Fields => fields;

		/// <summary>Takes a stat away at this level (a stat the level states itself goes from its file; one it inherits then shows its parent's value).</summary>
		public void Remove(string stat)
		{
			if (stat == CharacterStats.Level)
			{
				throw new ArgumentException("a level's place is its level stat, set by the character's levels");
			}
			values.Remove(stat);
		}

		/// <summary>Its unit id (the id an encounter spawns, the hero's promotion leads to).</summary>
		public string UnitId { get; internal set; }

		/// <summary>A stat's value at this level, or null when nothing states it.</summary>
		public double? Get(string stat)
		{
			return values.TryGetValue(stat, out double value) ? value : (double?)null;
		}

		/// <summary>Sets a stat at this level (only this level's: a level after it keeps its own value).</summary>
		public void Set(string stat, double value)
		{
			if (stat == CharacterStats.Level)
			{
				throw new ArgumentException("a level's place is its level stat, set by the character's levels");
			}
			values[stat] = CharacterStats.Round(value);
		}

		/// <summary>Every stat this level has a value for, by name.</summary>
		public IReadOnlyDictionary<string, double> Stats => values;

		/// <summary>Health (health_max), 0 when nothing states it.</summary>
		public double Health { get => Get(CharacterStats.Health) ?? 0; set => Set(CharacterStats.Health, value); }

		/// <summary>Armor (armor_max), 0 when nothing states it.</summary>
		public double Armor { get => Get(CharacterStats.Armor) ?? 0; set => Set(CharacterStats.Armor, value); }

		/// <summary>Damage (baseDamage), 0 when nothing states it.</summary>
		public double Damage { get => Get(CharacterStats.Damage) ?? 0; set => Set(CharacterStats.Damage, value); }

		/// <summary>Move, hexes a turn (walkSpeed), 0 when nothing states it.</summary>
		public double Move { get => Get(CharacterStats.Move) ?? 0; set => Set(CharacterStats.Move, value); }

		/// <summary>Ranged range in hexes (rangedAttackRange), 0 when nothing states it.</summary>
		public double Range { get => Get(CharacterStats.Range) ?? 0; set => Set(CharacterStats.Range, value); }
	}

	/// <summary>A character's body: what kind, the game unit view it is drawn in (Model, which must name a game unit's view), its rig (MetaExo: a game rig, or a flipbook or rig folder's name in the mod), the flipbook or rig folder in the mod (relative to it) and, for Krita, the files it is drawn from.</summary>
	public sealed class CharacterBody
	{
		/// <summary>Where it comes from.</summary>
		public BodyKind Kind = BodyKind.None;

		/// <summary>The game unit whose view it is drawn in (Model), or null.</summary>
		public string Model;

		/// <summary>The rig it is drawn with (MetaExo): a game rig's name, or the name of a flipbook or rig folder in the mod; null for the Model's own.</summary>
		public string MetaExo;

		/// <summary>For a flipbook, rig or Krita body: its folder in the mod (relative to it, '/' between folders), or null when it isn't there yet.</summary>
		public string Folder;

		/// <summary>For a Krita body (an art program's files) or a flipbook made from a folder of PNG frames: the files or folders it is drawn from (relative to the mod when inside it, else full paths); none for a flipbook kept in the mod as it is.</summary>
		public List<string> Sources = new List<string>();

		/// <summary>The animations its folder has (a flipbook's animation folders), when read from the mod; null for a game body (ask the source) or a folder not there.</summary>
		public List<string> Animations;

		/// <summary>For a repaint: the game rig whose motion it borrows (repaint.json's rig), or null.</summary>
		public string Repaints;

		/// <summary>A game unit's body: its view (Model) and rig (MetaExo, null for its view's own).</summary>
		public static CharacterBody OfGame(string model, string metaExo)
		{
			return new CharacterBody { Kind = BodyKind.Game, Model = model, MetaExo = metaExo };
		}

		/// <summary>A flipbook folder's body in the mod (assets/units/&lt;name&gt;/), drawn in a game unit's view (Model); made from a folder of PNG frames (source, relative to the mod when inside it) that is watched, or kept as it is when source is null.</summary>
		public static CharacterBody OfFlipbook(string name, string model, string source = null)
		{
			return new CharacterBody { Kind = BodyKind.Flipbook, Model = model, MetaExo = name, Folder = CharacterFiles.UnitsAssets + "/" + name, Sources = source == null ? new List<string>() : new List<string> { source } };
		}

		/// <summary>A game body repainted part by part (assets/units/&lt;name&gt;/repaint.json): the game rig's motion (rig), the modder's pictures from a layered file (source: a .aseprite or .kra file, relative to the mod when inside it), drawn in a game unit's view (Model).</summary>
		public static CharacterBody OfRepaint(string name, string model, string rig, string source)
		{
			return new CharacterBody { Kind = BodyKind.Repaint, Model = model, MetaExo = name, Repaints = rig, Folder = CharacterFiles.UnitsAssets + "/" + name, Sources = source == null ? new List<string>() : new List<string> { source } };
		}

		/// <summary>A body drawn from an art program's files (Krita or Aseprite: sources), made into the flipbook folder assets/units/&lt;name&gt;/ by the Art module, drawn in a game unit's view (Model).</summary>
		public static CharacterBody OfKrita(string name, string model, IEnumerable<string> sources)
		{
			return new CharacterBody { Kind = BodyKind.Krita, Model = model, MetaExo = name, Folder = CharacterFiles.UnitsAssets + "/" + name, Sources = (sources ?? Enumerable.Empty<string>()).ToList() };
		}
	}

	/// <summary>A recruit offer in the hero's roster entry: met in taverns and on the road, for gold or gems, by its weight beside the game's heroes, once a hero with its required tag is in the party and its achievement won, in the quests named (none: all).</summary>
	public sealed class CharacterRecruit
	{
		/// <summary>Gold paid when it joins.</summary>
		public int Gold;

		/// <summary>Gems paid when it joins.</summary>
		public int Gems;

		/// <summary>How likely it is drawn, each of the game's heroes being 1.</summary>
		public double Weight = 1;

		/// <summary>A tag a party hero must have (empty: none).</summary>
		public string RequiresTag = "";

		/// <summary>An achievement that must be won first (empty: none).</summary>
		public string UnlockAchievement = "";

		/// <summary>The quests it is met in (empty: every quest that draws recruits).</summary>
		public List<string> Quests = new List<string>();
	}

	/// <summary>A hero's roster entry (roster/&lt;unique id&gt;.json): whether it is on the roster, with the legends who lead a party or the companions, locked until an achievement, and its recruit offer.</summary>
	public sealed class CharacterRoster
	{
		/// <summary>Whether it has a roster entry at all.</summary>
		public bool OnRoster;

		/// <summary>With the legends (true) or the companions.</summary>
		public bool Legend;

		/// <summary>Locked until UnlockAchievement is won.</summary>
		public bool Locked;

		/// <summary>The achievement that unlocks it (empty: none).</summary>
		public string UnlockAchievement = "";

		/// <summary>Its recruit offer, or null for none.</summary>
		public CharacterRecruit Recruit;
	}

	/// <summary>A text in each language (by the mod's strings file name: en, de, ...), English the one every other falls back to.</summary>
	public sealed class CharacterText
	{
		/// <summary>English's code, as a mod's English strings file is named.</summary>
		public const string English = "en";

		internal readonly Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The text in a language, or null.</summary>
		public string this[string language]
		{
			get => texts.TryGetValue(CharacterFiles.Language(language), out string text) ? text : null;
			set
			{
				string code = CharacterFiles.Language(language);
				if (value == null)
				{
					texts.Remove(code);
				}
				else
				{
					texts[code] = value;
				}
			}
		}

		/// <summary>The languages it has text in.</summary>
		public IEnumerable<string> Languages => texts.Keys;

		/// <summary>Its English text, or null.</summary>
		public string InEnglish => this[English];
	}

	/// <summary>A character the workbench edits, as the mod's own files hold it (CharacterFiles reads and saves it): its id (made from its name until saved, then kept), hero or enemy, name and lore in each language, body, its levels' stats and every other field of their units (CharacterLevel.Fields), basic attack, traits, level picks, roster entry, portraits and (for an enemy) how the AI moves it. A field it holds unchanged stays in the files as they have it.</summary>
	public sealed class CharacterDraft
	{
		/// <summary>The level picks' slots a hero has by default at levels 1, 2 and 3.</summary>
		public static readonly IReadOnlyList<int> DefaultPickSlots = new[] { 1, 3, 3 };

		/// <summary>The most choices the game holds at levels 1, 2 and 3 (its roster unlocks one, three and three: HeroRosterManager's skill unlock levels); a level with more breaks the hero's panels in a run.</summary>
		public static readonly IReadOnlyList<int> MostPicks = new[] { 1, 3, 3 };

		/// <summary>The most choices the game holds at a level (0 to 2).</summary>
		public static int MostPicksAt(int level)
		{
			return level >= 0 && level < MostPicks.Count ? MostPicks[level] : 0;
		}

		internal readonly List<CharacterLevel> levels = new List<CharacterLevel>();

		internal CharacterDraft()
		{
		}

		/// <summary>Its id: its first level's unit id and the hero's unique id. Made from its English name until it is saved, then kept.</summary>
		public string Id { get; internal set; }

		/// <summary>Whether it has been saved (or was read from the mod), so its id stays as it is.</summary>
		public bool Saved { get; internal set; }

		/// <summary>The mod folder it is in (full path).</summary>
		public string ModRoot { get; internal set; }

		/// <summary>Hero or enemy.</summary>
		public CharacterKind Kind { get; set; }

		/// <summary>The unit its first level inherits from (Hero for a hero, Base for an enemy, as the game's), or null.</summary>
		public string Base { get; set; }

		/// <summary>Its unique id (the roster's and saves' name for a hero): its id for a new one.</summary>
		public string UniqueId { get; internal set; }

		/// <summary>Its name key (Name), whose name and lore texts the game reads (UNIT_&lt;key&gt;_NAME_0001, UNIT_&lt;key&gt;_LORE).</summary>
		public string NameKey { get; internal set; }

		/// <summary>Its name in each language.</summary>
		public CharacterText Name { get; } = new CharacterText();

		/// <summary>A hero's lore in each language.</summary>
		public CharacterText Lore { get; } = new CharacterText();

		/// <summary>The most names a character has besides its first.</summary>
		public const int MostMoreNames = 20;

		/// <summary>Its names besides the first, each in each language, which the game picks among at random with the first (UNIT_&lt;key&gt;_NAME_0002 and on).</summary>
		public List<CharacterText> MoreNames { get; } = new List<CharacterText>();

		/// <summary>A recruit's lines in each language.</summary>
		public IReadOnlyDictionary<RecruitLine, CharacterText> RecruitLines { get; } = Enum.GetValues(typeof(RecruitLine)).Cast<RecruitLine>().ToDictionary(l => l, l => new CharacterText());

		/// <summary>Its body.</summary>
		public CharacterBody Body { get; set; } = new CharacterBody();

		/// <summary>Its levels, first to last (a hero has three; an enemy one to three).</summary>
		public IReadOnlyList<CharacterLevel> Levels => levels;

		/// <summary>Its basic attack (defaultSkill), an ability id, or null.</summary>
		public string BasicAttack { get; set; }

		/// <summary>Its traits: the abilities it always has (skills), the AI's move skills aside.</summary>
		public List<string> Traits { get; set; } = new List<string>();

		/// <summary>A hero's level picks (skillProgression): the abilities offered at levels 1, 2 and 3.</summary>
		public List<List<string>> Picks { get; } = new List<List<string>> { new List<string>(), new List<string>(), new List<string>() };

		/// <summary>How many pick slots each of levels 1, 2 and 3 shows (DefaultPickSlots, more when it has more picks).</summary>
		public List<int> PickSlots { get; } = DefaultPickSlots.ToList();

		/// <summary>A hero's roster entry.</summary>
		public CharacterRoster Roster { get; } = new CharacterRoster();

		/// <summary>A hero's portrait pictures by slot: each the picture it is made from (relative to the mod when inside it, else a full path; a PNG, an Aseprite or Krita file), written at the slot's size when saved, or the slot's own picture in the mod used as it is; a slot without one is drawn from the body when PortraitsFromPose.</summary>
		public Dictionary<PortraitSlot, string> Portraits { get; } = new Dictionary<PortraitSlot, string>();

		/// <summary>Whether the slots without a picture are drawn from the body when saved (the mini and big portraits, the banner, the map hero bar's and challenge pictures and the map figure, and for a flipbook body the fight portraits' own poses when placed), so the game never shows its empty ones.</summary>
		public bool PortraitsFromPose { get; set; } = true;

		/// <summary>How its portraits are drawn from its body (the pose, each place's framing) and the hero bar's colour behind them.</summary>
		public CharacterPortraitLook PortraitLook { get; private set; } = new CharacterPortraitLook();

		/// <summary>How the AI moves it (an enemy's choice; a hero's is the player's).</summary>
		public MoveWay Moves { get; set; } = MoveWay.Plain;

		/// <summary>The sound it plays at each moment (its soundConfig's, as the game merges them over its parents: a moment's sound name, blank for silent; Sounds.CharacterSounds reads and writes them).</summary>
		public Dictionary<string, string> Sounds { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The game hero it was started from (its first level's unit id), or null.</summary>
		public string StartedFrom { get; internal set; }

		/// <summary>A game body recoloured: the unit variant (variants/&lt;name&gt;.json, kind unit) the unit's view is drawn as, its base the body's game view (Body.Model), with its hue, saturation, brightness, tint and size; null for the body as the game draws it. Only a game body's own (BodyLooks.Of).</summary>
		public Lokr.Studio.Effects.VariantDraft Look { get; set; }

		/// <summary>Its level's unit ids, first to last.</summary>
		public IEnumerable<string> LevelIds => levels.Select(l => l.UnitId);

		/// <summary>The move skills its skills held when read, which a hero keeps as they are.</summary>
		internal List<string> moveSkills = new List<string>();

		/// <summary>The files it was read from or will be saved to, and what they held.</summary>
		internal CharacterDraftFiles files;

		/// <summary>Whether the mod has its roster entry on disk now.</summary>
		public bool RosterOnDisk => files?.rosterPath != null && File.Exists(files.rosterPath);

		/// <summary>Renames it: its English name, and while it hasn't been saved its id (made from the name, not taken in its mod or the game), its levels' ids, unique id and name key with it.</summary>
		public void Rename(string englishName, Func<string, bool> taken = null)
		{
			Name[CharacterText.English] = englishName;
			if (!Saved)
			{
				Reid(CharacterIds.FromName(englishName, taken));
			}
		}

		/// <summary>Sets how many levels it has (1 to 3; a hero needs 3): a new level starts as the last one is, a level taken off goes.</summary>
		public void SetLevelCount(int count)
		{
			count = Math.Max(1, Math.Min(CharacterIds.MaxLevels, count));
			while (levels.Count > count)
			{
				levels.RemoveAt(levels.Count - 1);
			}
			while (levels.Count < count)
			{
				CharacterLevel added = new CharacterLevel(CharacterIds.NextLevelId(Id, levels.Select(l => l.UnitId).ToList()));
				foreach (KeyValuePair<string, double> stat in levels.Last().values)
				{
					added.values[stat.Key] = stat.Key == CharacterStats.Level ? levels.Count + 1 : stat.Value;
				}
				levels.Add(added);
			}
		}

		/// <summary>The skills its first level holds when saved: an enemy's move skills for its way (MoveWay; a ranged basic attack's, by behaviorOf, walks into range) and then its traits; a hero's move skills as read, then its traits.</summary>
		public List<string> Skills(Func<string, string> behaviorOf = null)
		{
			List<string> moves = Kind == CharacterKind.Enemy && Moves != MoveWay.Own ? CharacterMoves.SkillsOf(Moves, CharacterMoves.Ranged(BasicAttack, behaviorOf)) : moveSkills;
			return moves.Concat(Traits.Where(t => !moves.Contains(t))).ToList();
		}

		/// <summary>A copy of it to change apart from it: every value it models, and the files it was read from with their trees (CharacterFiles.Render saves the copy into memory).</summary>
		internal CharacterDraft Clone()
		{
			CharacterDraft copy = CloneValues();
			copy.files = files?.Clone();
			return copy;
		}

		/// <summary>A copy of every value it models, without the files it was read from (a moment kept for undo: TakeValues).</summary>
		internal CharacterDraft CloneValues()
		{
			CharacterDraft copy = new CharacterDraft
			{
				Id = Id,
				Saved = Saved,
				ModRoot = ModRoot,
				Kind = Kind,
				Base = Base,
				UniqueId = UniqueId,
				NameKey = NameKey,
				Body = new CharacterBody { Kind = Body.Kind, Model = Body.Model, MetaExo = Body.MetaExo, Folder = Body.Folder, Sources = Body.Sources.ToList(), Animations = Body.Animations?.ToList(), Repaints = Body.Repaints },
				BasicAttack = BasicAttack,
				Traits = Traits.ToList(),
				PortraitsFromPose = PortraitsFromPose,
				PortraitLook = PortraitLook.Clone(),
				Moves = Moves,
				StartedFrom = StartedFrom,
				moveSkills = moveSkills.ToList(),
				Look = Look?.Clone()
			};
			foreach (CharacterLevel level in levels)
			{
				CharacterLevel same = new CharacterLevel(level.UnitId);
				foreach (KeyValuePair<string, double> value in level.values)
				{
					same.values[value.Key] = value.Value;
				}
				foreach (KeyValuePair<string, double> value in level.loaded)
				{
					same.loaded[value.Key] = value.Value;
				}
				same.fields = level.fields.Clone();
				same.loadedFields = level.loadedFields.Clone();
				copy.levels.Add(same);
			}
			CopyText(Name, copy.Name);
			CopyText(Lore, copy.Lore);
			CopyNames(MoreNames, copy.MoreNames);
			foreach (KeyValuePair<string, string> sound in Sounds)
			{
				copy.Sounds[sound.Key] = sound.Value;
			}
			foreach (KeyValuePair<RecruitLine, CharacterText> line in RecruitLines)
			{
				CopyText(line.Value, copy.RecruitLines[line.Key]);
			}
			for (int i = 0; i < Picks.Count; i++)
			{
				copy.Picks[i] = Picks[i].ToList();
			}
			copy.PickSlots.Clear();
			copy.PickSlots.AddRange(PickSlots);
			copy.Roster.OnRoster = Roster.OnRoster;
			copy.Roster.Legend = Roster.Legend;
			copy.Roster.Locked = Roster.Locked;
			copy.Roster.UnlockAchievement = Roster.UnlockAchievement;
			copy.Roster.Recruit = Roster.Recruit == null ? null : new CharacterRecruit { Gold = Roster.Recruit.Gold, Gems = Roster.Recruit.Gems, Weight = Roster.Recruit.Weight, RequiresTag = Roster.Recruit.RequiresTag, UnlockAchievement = Roster.Recruit.UnlockAchievement, Quests = Roster.Recruit.Quests?.ToList() ?? new List<string>() };
			foreach (KeyValuePair<PortraitSlot, string> portrait in Portraits)
			{
				copy.Portraits[portrait.Key] = portrait.Value;
			}
			return copy;
		}

		/// <summary>Takes another character's portrait look (its pose, frame and framing) as its own.</summary>
		internal void TakePortraitLook(CharacterPortraitLook look)
		{
			PortraitLook = look.Clone();
		}

		/// <summary>Takes the values of another copy of it (an earlier moment, for undo): everything it models, but not the files it was read from, its mod or whether it is saved; its id, unique id, name key and levels' ids too while it isn't saved (they follow its name until then), kept once it is.</summary>
		internal void TakeValues(CharacterDraft from)
		{
			if (!Saved)
			{
				Id = from.Id;
				UniqueId = from.UniqueId;
				NameKey = from.NameKey;
			}
			Kind = from.Kind;
			Base = from.Base;
			Body = new CharacterBody { Kind = from.Body.Kind, Model = from.Body.Model, MetaExo = from.Body.MetaExo, Folder = from.Body.Folder, Sources = from.Body.Sources.ToList(), Animations = from.Body.Animations?.ToList(), Repaints = from.Body.Repaints };
			BasicAttack = from.BasicAttack;
			Traits = from.Traits.ToList();
			PortraitsFromPose = from.PortraitsFromPose;
			PortraitLook = from.PortraitLook.Clone();
			Moves = from.Moves;
			StartedFrom = from.StartedFrom;
			moveSkills = from.moveSkills.ToList();
			Look = from.Look?.Clone();
			List<CharacterLevel> now = levels.ToList();
			levels.Clear();
			for (int i = 0; i < from.levels.Count; i++)
			{
				string unitId = Saved && i < now.Count ? now[i].UnitId : from.levels[i].UnitId;
				CharacterLevel same = new CharacterLevel(unitId);
				foreach (KeyValuePair<string, double> value in from.levels[i].values)
				{
					same.values[value.Key] = value.Value;
				}
				CharacterLevel had = now.FirstOrDefault(l => l.UnitId == unitId);
				foreach (KeyValuePair<string, double> value in (had ?? from.levels[i]).loaded)
				{
					same.loaded[value.Key] = value.Value;
				}
				same.fields = from.levels[i].fields.Clone();
				same.loadedFields = (had ?? from.levels[i]).loadedFields.Clone();
				levels.Add(same);
			}
			CopyText(from.Name, Name);
			CopyText(from.Lore, Lore);
			CopyNames(from.MoreNames, MoreNames);
			Sounds.Clear();
			foreach (KeyValuePair<string, string> sound in from.Sounds)
			{
				Sounds[sound.Key] = sound.Value;
			}
			foreach (KeyValuePair<RecruitLine, CharacterText> line in from.RecruitLines)
			{
				CopyText(line.Value, RecruitLines[line.Key]);
			}
			for (int i = 0; i < Picks.Count && i < from.Picks.Count; i++)
			{
				Picks[i] = from.Picks[i].ToList();
			}
			PickSlots.Clear();
			PickSlots.AddRange(from.PickSlots);
			Roster.OnRoster = from.Roster.OnRoster;
			Roster.Legend = from.Roster.Legend;
			Roster.Locked = from.Roster.Locked;
			Roster.UnlockAchievement = from.Roster.UnlockAchievement;
			Roster.Recruit = from.Roster.Recruit == null ? null : new CharacterRecruit { Gold = from.Roster.Recruit.Gold, Gems = from.Roster.Recruit.Gems, Weight = from.Roster.Recruit.Weight, RequiresTag = from.Roster.Recruit.RequiresTag, UnlockAchievement = from.Roster.Recruit.UnlockAchievement, Quests = from.Roster.Recruit.Quests?.ToList() ?? new List<string>() };
			Portraits.Clear();
			foreach (KeyValuePair<PortraitSlot, string> portrait in from.Portraits)
			{
				Portraits[portrait.Key] = portrait.Value;
			}
		}

		private static void CopyNames(List<CharacterText> from, List<CharacterText> to)
		{
			to.Clear();
			foreach (CharacterText name in from)
			{
				CharacterText copy = new CharacterText();
				CopyText(name, copy);
				to.Add(copy);
			}
		}

		private static void CopyText(CharacterText from, CharacterText to)
		{
			to.texts.Clear();
			foreach (KeyValuePair<string, string> text in from.texts)
			{
				to.texts[text.Key] = text.Value;
			}
		}

		/// <summary>Gives it another id (only before it is saved): its levels' ids, unique id and name key follow.</summary>
		internal void Reid(string id)
		{
			if (Saved)
			{
				throw new InvalidOperationException("a saved character keeps its id");
			}
			Id = id;
			UniqueId = id;
			NameKey = CharacterIds.NameKey(id);
			List<string> ids = CharacterIds.LevelIds(id, levels.Count);
			for (int i = 0; i < levels.Count; i++)
			{
				levels[i].UnitId = ids[i];
			}
		}
	}
}
