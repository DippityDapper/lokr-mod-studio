using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Adventures;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using Lokr.Studio.Maps;
using Lokr.Studio.Quests;

namespace Lokr.Studio.Achievements
{
	/// <summary>One thing of a mod's that earns an achievement: what kind (a scenery click on a map or a spawnable piece, a quest step, C#), where (the map and piece, the quest, the file) and how much (each click, once a counter reaches its times, a step's amount).</summary>
	public sealed class AchievementUse
	{
		/// <summary>A click on a map's scenery or a spawnable piece.</summary>
		public const string Click = "click";

		/// <summary>A quest's AchievementIncrement step.</summary>
		public const string Step = "step";

		/// <summary>The mod's C# naming it.</summary>
		public const string CSharp = "csharp";

		public string Kind;

		public string Where;

		public string What;
	}

	/// <summary>What earns a mod's achievement, found by reading the mod's files as the game reads them: its maps' and spawnable pieces' scenery clicks (a click's or its then's "achievement", with its counter and times), its quests' AchievementIncrement steps (the achievement's id and how many), and its C# files naming the id in quotes (MetagameManager's AchievementManager.IncrementProgress).</summary>
	public static class AchievementUses
	{
		/// <summary>Everything of the mod's that earns the achievement of this id.</summary>
		public static List<AchievementUse> Of(string modRoot, string id)
		{
			List<AchievementUse> found = new List<AchievementUse>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot) || string.IsNullOrEmpty(id))
			{
				return found;
			}
			foreach (ModContentFile map in AtlasFiles.Maps(modRoot))
			{
				JSONNode spec = ItemFiles.ReadFile(map.Path);
				if (spec != null && spec.IsObject && spec.HasKey("scenery") && spec["scenery"].IsArray)
				{
					foreach (JSONNode piece in spec["scenery"].Children.Where(p => p.IsObject))
					{
						Clicks(found, piece, id, StudioText.Get("achievement.uses.on_map", ("map", map.Id), ("piece", piece.HasKey("id") ? piece["id"].Value : "?")));
					}
				}
			}
			foreach (ModContentFile piece in PieceFiles.Of(modRoot))
			{
				JSONNode spec = ItemFiles.ReadFile(piece.Path);
				if (spec != null && spec.IsObject)
				{
					Clicks(found, spec, id, StudioText.Get("achievement.uses.piece", ("piece", piece.Id)));
				}
			}
			foreach (ModQuest quest in QuestFiles.Of(modRoot).Where(q => !q.ChangesGame).GroupBy(q => q.Path).Select(g => g.First()))
			{
				JSONNode file = ItemFiles.ReadFile(quest.Path);
				if (file == null)
				{
					continue;
				}
				foreach (JSONNode each in file.IsArray ? file.Children : new[] { file })
				{
					string name = each.IsObject && each.HasKey("id") ? each["id"].Value : Path.GetFileNameWithoutExtension(quest.Path);
					foreach (JSONNode step in Steps(each).Where(s => IsIncrement(s, id)))
					{
						JSONNode args = step["args"];
						int amount = args.Count > 1 && args[1].IsNumber ? args[1].AsInt : 1;
						found.Add(new AchievementUse { Kind = AchievementUse.Step, Where = StudioText.Get("achievement.uses.quest", ("quest", name)), What = StudioText.Get("achievement.uses.step", ("amount", amount)) });
					}
				}
			}
			foreach (string script in Directory.GetFiles(modRoot, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
			{
				string text;
				try
				{
					text = File.ReadAllText(script);
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					continue;
				}
				if (text.Contains("\"" + id + "\""))
				{
					found.Add(new AchievementUse { Kind = AchievementUse.CSharp, Where = Relative(modRoot, script), What = StudioText.Get("achievement.uses.csharp") });
				}
			}
			return found;
		}

		private static void Clicks(List<AchievementUse> found, JSONNode piece, string id, string where)
		{
			if (!piece.HasKey("click") || !piece["click"].IsObject)
			{
				return;
			}
			JSONNode click = piece["click"];
			if (Names(click, id))
			{
				found.Add(new AchievementUse { Kind = AchievementUse.Click, Where = where, What = StudioText.Get("achievement.uses.each_click") });
			}
			if (click.HasKey("then") && click["then"].IsObject && Names(click["then"], id))
			{
				int times = click.HasKey("times") && click["times"].IsNumber ? click["times"].AsInt : 1;
				string counter = click.HasKey("counter") && click["counter"].IsString ? click["counter"].Value : "?";
				found.Add(new AchievementUse { Kind = AchievementUse.Click, Where = where, What = StudioText.Get("achievement.uses.counter", ("counter", counter), ("times", times)) });
			}
		}

		private static bool Names(JSONNode action, string id)
		{
			return action.HasKey("achievement") && action["achievement"].IsString && action["achievement"].Value == id;
		}

		private static bool IsIncrement(JSONNode step, string id)
		{
			return step.IsObject && step.HasKey("helper") && step["helper"].IsString && step["helper"].Value == "AchievementIncrement" && step.HasKey("args") && step["args"].IsArray && step["args"].Count > 0 && step["args"][0].IsString && step["args"][0].Value == id;
		}

		private static IEnumerable<JSONNode> Steps(JSONNode node)
		{
			if (node == null)
			{
				yield break;
			}
			if (node.IsObject && node.HasKey("helper"))
			{
				yield return node;
			}
			if (node.IsObject || node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					foreach (JSONNode inner in Steps(child))
					{
						yield return inner;
					}
				}
			}
		}

		private static string Relative(string modRoot, string path)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}
	}
}
