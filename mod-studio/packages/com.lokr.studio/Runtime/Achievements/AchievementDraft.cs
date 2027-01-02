using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Achievements;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Achievements
{
	/// <summary>Where a mod's own achievements are, as the game reads them (ModAchievements.Folder: achievements/&lt;id&gt;.json at the mod's root, balance/achievements/ in the older layout, or a package's; the game's own config's patch is never one).</summary>
	public static class AchievementFiles
	{
		/// <summary>The folder of a mod's achievements at its root.</summary>
		public const string Folder = "achievements";

		/// <summary>The folder under the mod's art/ its achievements' own icons are written into.</summary>
		public const string IconsFolder = "achievements";

		/// <summary>The mod's own achievements, by file (each its id: the file's "id", else its name), in name order.</summary>
		public static List<ModEntry> Of(string modRoot)
		{
			List<ModEntry> found = new List<ModEntry>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ContentPackages.ModFoldersOnDisk(ModAchievements.Folder.ToLowerInvariant(), modRoot).Concat(ModFolders.In(modRoot, Folder)).Where(Directory.Exists).Select(Path.GetFullPath).Distinct())
			{
				foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
				{
					string name = Path.GetFileNameWithoutExtension(file);
					if (name.StartsWith(ModAchievements.GameFile, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					JSONNode json = ItemFiles.ReadFile(file);
					string id = ModAchievements.IdOf(json, name);
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModEntry { Id = id, Path = Path.GetFullPath(file) });
					}
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The file of one of the mod's achievements: the one it has, else achievements/&lt;id&gt;.json at its root.</summary>
		public static string PathOf(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(f => f.Id == id)?.Path ?? Path.GetFullPath(Path.Combine(modRoot, Folder, id + ".json"));
		}

		/// <summary>Why an id can't be a new achievement's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's achievements, or one the mod has.</summary>
		public static string IdProblem(string modRoot, string id, ICollection<string> gameIds)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "achievement.new.id_empty";
			}
			if (!ItemFiles.IdPattern.IsMatch(typed))
			{
				return "achievement.new.id_letters";
			}
			if (gameIds != null && gameIds.Contains(typed))
			{
				return "achievement.new.id_game";
			}
			return Of(modRoot).Any(f => f.Id == typed) ? "achievement.new.id_taken" : null;
		}

		/// <summary>The ids of the game's own achievements (its config as the content has it).</summary>
		public static HashSet<string> GameIds(StudioContent content)
		{
			using (ItemChecks.Use(content))
			{
				try
				{
					return ModAchievements.GameIds();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					UnityEngine.Debug.LogWarning("STUDIO_ACHIEVEMENT the game's achievements couldn't be read: " + exception.Message);
					return new HashSet<string>(StringComparer.Ordinal);
				}
			}
		}
	}

	/// <summary>One of a mod's own achievements being changed on its screen (achievements/&lt;id&gt;.json: {"id", "icon", "goal", "hidden"}, read by the game's ModAchievements): its name and description in each language (ACHIEVEMENT_&lt;id&gt;_NAME and _DESC), its icon (empty until one is picked: a picture of the modder's, still or animated, written into art/achievements/ on Save), its goal (how many times it is earned before it completes) and whether it is hidden until earned. Checked by the game's ModAchievements.Check; read as the game keeps it by ModAchievements.Read.</summary>
	public sealed class AchievementDraft : JsonDraft
	{
		private AchievementDraft(string modRoot, string id, JSONNode json, bool isNew) : base(modRoot, id, json, new OwnPictures(modRoot, Path.Combine(modRoot, ArtIcon.Folder, AchievementFiles.IconsFolder)), isNew)
		{
			Pictures.Sharp = Effects.SharpPixels.ModDefault(modRoot);
			Opened();
		}

		/// <summary>Its file.</summary>
		public override string FilePath => AchievementFiles.PathOf(ModRoot, Id);

		/// <summary>The name its file goes by (without .json).</summary>
		public string FileName => Path.GetFileNameWithoutExtension(FilePath);

		/// <summary>The text key of its name, as the game names it.</summary>
		public string NameKey => "ACHIEVEMENT_" + Id + "_NAME";

		/// <summary>The text key of its description, as the game names it.</summary>
		public string DescriptionKey => "ACHIEVEMENT_" + Id + "_DESC";

		/// <summary>Its icon's picture name, or null (the game then looks for achievement_icon_&lt;id&gt;).</summary>
		public string Icon => Json.HasKey("icon") && Json["icon"].IsString && Json["icon"].Value.Length > 0 ? Json["icon"].Value : null;

		/// <summary>The picture name the game shows when it names none (achievement_icon_&lt;id&gt;), and its own icon's picture goes by.</summary>
		public string OwnIconName => ModAchievements.IconPrefix + Id;

		/// <summary>The picture the game shows for it: its icon, else achievement_icon_&lt;id&gt;.</summary>
		public string IconShown => Icon ?? OwnIconName;

		/// <summary>How many times it is earned before it completes (1 when it doesn't say).</summary>
		public int Goal => Json.HasKey("goal") && Json["goal"].IsNumber ? Json["goal"].AsInt : 1;

		/// <summary>Whether it is left off the Achievements screen until earned.</summary>
		public bool Hidden => Json.HasKey("hidden") && Json["hidden"].IsBoolean && Json["hidden"].AsBool;

		/// <summary>One of the mod's achievements read from its file; throws FormatException when it isn't a JSON object.</summary>
		public static AchievementDraft Open(string modRoot, string id)
		{
			string path = AchievementFiles.PathOf(modRoot, id);
			JSONNode read = CharacterJson.Read(File.ReadAllText(path));
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				throw new FormatException(Path.GetFileName(path) + " is a JSON object: {\"id\", \"icon\", \"goal\", \"hidden\"}");
			}
			return new AchievementDraft(modRoot, id, read, false);
		}

		/// <summary>A new achievement of the mod's own (not written until saved): its id, earned once, shown, no icon until one is picked; its English name given.</summary>
		public static AchievementDraft New(string modRoot, string id, string name = null)
		{
			JSONObject json = new JSONObject();
			json["id"] = id;
			AchievementDraft draft = new AchievementDraft(modRoot, id, json, true);
			if (!string.IsNullOrWhiteSpace(name))
			{
				draft.SetText(draft.NameKey, TextLanguages.English, name.Trim());
			}
			return draft;
		}

		/// <summary>What the game's rules find in it (ModAchievements.Check on the content's facts: the game's achievements, its pictures and those of the mod's, read this session too), errors first.</summary>
		public List<(bool error, string text)> Problems(StudioContent content)
		{
			using (ItemChecks.Use(content))
			{
				ModAchievements.Facts facts = ModAchievements.GameFacts(AchievementFiles.GameIds(content));
				Func<string, bool> exists = facts.pictureExists;
				Func<string, string> problem = facts.pictureProblem;
				facts.pictureExists = name => Pictures.Exists(name) || exists != null && exists(name);
				facts.pictureProblem = name => Pictures.Pending(name) != null ? null : Pictures.Problem(name) ?? problem?.Invoke(name);
				return ModAchievements.Check(Json, FileName, facts).OrderBy(p => p.serious ? 0 : 1).Select(p => (p.serious, p.text)).ToList();
			}
		}

		/// <summary>It as the game keeps it once read (ModAchievements.Read); throws FormatException with the game's first serious problem.</summary>
		public Ironhide.Legends.Model.Metagame.Achievements.AchievementDefinition Read()
		{
			StudioMod mod = StudioMods.Read(ModRoot);
			return ModAchievements.Read(Json, FileName, mod?.Id ?? Path.GetFileName(ModRoot));
		}

		/// <summary>Gives it an icon of its own from the modder's art (still or animated; written as art/achievements/achievement_icon_&lt;id&gt; on Save), one step of Undo; its name, or null.</summary>
		public string UseIconPicture(Adventures.AtlasArt art)
		{
			return UsePictureNamed(art, OwnIconName, (json, name) =>
			{
				json["icon"] = name;
				return true;
			});
		}

		/// <summary>Takes its icon off (the game then looks for achievement_icon_&lt;id&gt;), one step of Undo.</summary>
		public bool RemoveIcon()
		{
			return Icon != null && Change(json =>
			{
				Pictures.Remove(Icon);
				json.Remove("icon");
				return true;
			});
		}

		/// <summary>Sets its goal (1 or more; 1 takes the setting off), one step of Undo.</summary>
		public bool SetGoal(int goal)
		{
			int now = Math.Max(1, goal);
			return (Goal != now || Json.HasKey("goal") && now == 1) && Change(json =>
			{
				if (now == 1)
				{
					json.Remove("goal");
				}
				else
				{
					json["goal"] = now;
				}
				return true;
			});
		}

		/// <summary>Sets whether it is hidden until earned (false takes the setting off), one step of Undo.</summary>
		public bool SetHidden(bool hidden)
		{
			return Hidden != hidden && Change(json =>
			{
				if (hidden)
				{
					json["hidden"] = new JSONBool(true);
				}
				else
				{
					json.Remove("hidden");
				}
				return true;
			});
		}

		/// <summary>The picture names it uses (its icon, or the one the game looks for).</summary>
		public override HashSet<string> PicturesUsed()
		{
			return new HashSet<string>(StringComparer.Ordinal) { IconShown };
		}

		/// <summary>Raises the mod's gameApi to 3.31 (a mod's own achievements need it) and says it was saved.</summary>
		protected override void AfterSave()
		{
			NeedsApi31(ModRoot);
			StudioEvents.Raise("achievement.saved", ("achievement", Id));
		}
	}
}
