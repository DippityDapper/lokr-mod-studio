using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>The names of the stats a unit of the game can have, taken from the game's own data and code as Mod Studio reads them, never typed in: its stats made of others and those they read (balance/unitstats, through the game's StatsParser), every unit definition's stats, the stats the game's own abilities read, set (SetStat makes one) or change in a modifier, and those the game's code gives every unit it makes for a fight (one unit made by the game's own constructor); with a content, its mods' units' stats too, and with a mod, the stats its abilities set. A formula's stat(unit, #name) of any other name reads 0.</summary>
	public static class GameStats
	{
		/// <summary>A stat read in a formula: stat(unit, #name) (group 1: the call up to the name, group 2: the name, group 3: the rest of the call).</summary>
		public static readonly Regex Read = new Regex("(?<![A-Za-z0-9_])(stat\\s*\\(\\s*[^,()]+(?:\\([^()]*\\))?[^,()]*,\\s*)#([A-Za-z_][A-Za-z0-9_]*)(\\s*\\))");

		/// <summary>A #name in a stat formula of balance/unitstats or a SetStat's Stat.</summary>
		private static readonly Regex Hash = new Regex("#([A-Za-z_][A-Za-z0-9_]*)");

		private static HashSet<string> game;

		private static readonly Dictionary<StudioContent, (int version, HashSet<string> names)> contents = new Dictionary<StudioContent, (int, HashSet<string>)>();

		/// <summary>The game's own stat names (read once a session from its content alone, StudioContent.Game, and its abilities, GameAbilityUsage.Game).</summary>
		public static IReadOnlyCollection<string> Game => game ?? (game = Gather(StudioContent.Game, GameAbilityUsage.Game.Abilities.Values));

		/// <summary>The game's stat names with a content's mods' units' stats (kept until the content is read again).</summary>
		public static IReadOnlyCollection<string> Of(StudioContent content)
		{
			if (content == null || content.Set == StudioContent.Game)
			{
				return Game;
			}
			if (contents.TryGetValue(content, out (int version, HashSet<string> names) kept) && kept.version == content.Version)
			{
				return kept.names;
			}
			HashSet<string> names = new HashSet<string>(Game, StringComparer.Ordinal);
			names.UnionWith(OfUnits(content.Set));
			if (contents.Count > 8)
			{
				contents.Clear();
			}
			contents[content] = (content.Version, names);
			return names;
		}

		/// <summary>The stat names an ability's JSON sets (SetStat's Stat written as #name), reads (stat(unit, #name)) or changes in a modifier (PropertiesAdd, PropertiesMult).</summary>
		public static IEnumerable<string> Named(OrderedJson ability, bool reads)
		{
			Collector collector = new Collector(reads);
			AdvancedWalk.Walk(ability, collector);
			return collector.Names;
		}

		/// <summary>The stats a mod's abilities set with SetStat (so they exist once that has run).</summary>
		public static HashSet<string> SetIn(string modRoot)
		{
			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			if (string.IsNullOrEmpty(modRoot))
			{
				return names;
			}
			foreach ((string id, string file) in AbilityFiles.List(modRoot))
			{
				AbilityDraft draft = AbilityFiles.Load(modRoot, id);
				OrderedJson json = draft == null ? null : draft.IsAdvanced ? draft.Original : AbilityJson.Write(draft);
				names.UnionWith(Named(json, false));
			}
			return names;
		}

		/// <summary>The stat names closest to one that isn't a stat, best first: those made of the same words in another order or case first ("maxHealth" for "health_max"), then by letters changed (ExpressionCheck.Closest); and whether the first is the only one that close (a fix can then pick it).</summary>
		public static (IReadOnlyList<string> closest, bool sure) Closest(string name, IEnumerable<string> names)
		{
			List<string> known = names.ToList();
			string words = Words(name);
			List<string> same = known.Where(n => Words(n) == words).OrderBy(n => n, StringComparer.Ordinal).ToList();
			if (same.Count > 0)
			{
				return (same, same.Count == 1);
			}
			string lower = (name ?? "").ToLowerInvariant();
			List<(string name, int distance)> near = known.Select(n => (n, ExpressionCheck.Distance(lower, n.ToLowerInvariant()))).Where(p => p.Item2 <= Math.Max(2, lower.Length / 3)).OrderBy(p => p.Item2).ThenBy(p => p.Item1, StringComparer.Ordinal).Take(3).ToList();
			bool sure = near.Count > 0 && near[0].distance <= 2 && (near.Count == 1 || near[1].distance > near[0].distance);
			return (near.Select(p => p.name).ToList(), sure);
		}

		/// <summary>A name's words in lower case, sorted, joined by spaces ("health_max" and "maxHealth" both "health max").</summary>
		public static string Words(string name)
		{
			string spaced = Regex.Replace(name ?? "", "([a-z0-9])([A-Z])", "$1 $2").Replace('_', ' ');
			return string.Join(" ", spaced.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(w => w, StringComparer.Ordinal));
		}

		private static HashSet<string> Gather(ContentSet set, IEnumerable<OrderedJson> abilities)
		{
			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			using (ContentSet.Use(set))
			{
				try
				{
					names.UnionWith(StatsParser.instance.GetStatsExpressions().Keys);
					TextAsset derived = ResourcesWrapper.Load<TextAsset>("Balance/UnitStats/UnitStats");
					if (derived != null)
					{
						names.UnionWith(Hash.Matches(derived.text).Cast<Match>().Select(m => m.Groups[1].Value));
					}
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_STATS the game's derived stats couldn't be read: " + exception.Message);
				}
			}
			names.UnionWith(OfUnits(set));
			names.UnionWith(MadeUnit(set));
			foreach (OrderedJson ability in abilities)
			{
				names.UnionWith(Named(ability, true));
			}
			names.Remove("");
			return names;
		}

		/// <summary>Every unit definition's stats in a content set (a hero's own stats too).</summary>
		private static IEnumerable<string> OfUnits(ContentSet set)
		{
			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			using (ContentSet.Use(set))
			{
				foreach (UnitDefinition definition in UnityDefinitionsParser.instance.Definitions.Values)
				{
					if (definition?.stats != null)
					{
						names.UnionWith(definition.stats.Keys);
					}
					if (definition?.heroDefinition?.stats?.stats != null)
					{
						names.UnionWith(definition.heroDefinition.stats.stats.Keys);
					}
				}
			}
			return names;
		}

		/// <summary>The stats the game's code gives a unit it makes (its constructor's own: health, armor, damage reduction, actions, ...), from one unit made of the first hero's definition with the game's globals put aside (FightGlobals); none when that fails.</summary>
		private static IEnumerable<string> MadeUnit(ContentSet set)
		{
			RulesMetagame metagame = new RulesMetagame(1);
			try
			{
				using (ContentSet.Use(set))
				using (metagame.Use())
				using (FightGlobals.Isolate(1))
				{
					UnitDefinition definition = UnityDefinitionsParser.instance.Definitions.Values.Where(d => d != null).OrderBy(d => d.heroDefinition != null ? 0 : 1).ThenBy(d => d.id, StringComparer.Ordinal).FirstOrDefault();
					if (definition == null)
					{
						return Array.Empty<string>();
					}
					Stage.instance = new Stage();
					Unit unit = new Unit(Vector3.zero, false, "", UnitClass.Generic, UnitGroup.GoodSide, definition);
					return unit.stats.stats.Keys.ToList();
				}
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_STATS a unit couldn't be made to read the stats the game's code gives it: " + exception.Message);
				return Array.Empty<string>();
			}
		}

		/// <summary>Collects the stat names an ability names: SetStat's Stat, a modifier's PropertiesAdd and PropertiesMult keys, and (with reads) every stat(unit, #name).</summary>
		private sealed class Collector : IAbilityVisitor
		{
			private readonly bool reads;

			public readonly HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal);

			public Collector(bool reads)
			{
				this.reads = reads;
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (AdvancedWalk.Plain(name) == "SetStat" && parameters.IsObject && parameters["Stat"] != null && parameters["Stat"].IsString)
				{
					Names.UnionWith(Hash.Matches(parameters["Stat"].Text).Cast<Match>().Select(m => m.Groups[1].Value));
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
				string parent = path.Depth > 1 ? path.Parent.LastKey : null;
				if (scope.Modifier != null && action == null && (parent == "PropertiesAdd" || parent == "PropertiesMult"))
				{
					Names.Add(path.LastKey ?? "");
				}
				if (reads)
				{
					Names.UnionWith(Read.Matches(text).Cast<Match>().Select(m => m.Groups[2].Value));
				}
			}
		}
	}
}
