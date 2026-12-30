using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;
using Path = System.IO.Path;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's ability check (FightContentCheck.CheckAbility) on an ability of a content set, as codes: it loads (else where its parser stopped, from what the game logged reading it: "ERROR PARSING: id, event, action, parameter-VALIDATE"), each of its values (AbilitySpecial) used somewhere in it (no %name anywhere else: the game's rule, on its JSON as the content reads it), its icon in the game's pictures or a mod's, and the units that have it (skills, basic attack, level picks or skill pool; none is a warning). The game's check of events never sent and modifiers no ability defines is Advanced's own already (AdvancedChecks), so it isn't said twice.</summary>
	public static class GameAbilityCheck
	{
		private static readonly Regex Named = new Regex("%([A-Za-z_][A-Za-z0-9_]*)");

		private static readonly HashSet<string> NotValues = new HashSet<string>(StringComparer.Ordinal) { "var_type", "LinkedSpecialBonus", "CalculateSpellDamageTooltip" };

		/// <summary>The ability's findings with the content in use: logged holds what the game logged reading the content (whole messages), json the ability's JSON as the content read it (null when not known: its values aren't checked), users the units that have it (Users).</summary>
		public static List<GameFinding> Of(string abilityId, IEnumerable<string> logged, OrderedJson json, IReadOnlyCollection<string> users)
		{
			List<GameFinding> found = new List<GameFinding>();
			List<string> said = (logged ?? Enumerable.Empty<string>()).ToList();
			found.AddRange(Unread(abilityId, said));
			if (!AbilitiesDefinitions.instance.abilities.TryGetValue(abilityId, out Ability ability))
			{
				if (found.Count == 0)
				{
					found.Add(GameFinding.Of(GameFindings.AbilityMissing, ProblemSeverity.Error, false, abilityId));
				}
				return found;
			}
			found.AddRange(UnusedValues(abilityId, json, InheritedNames(abilityId)));
			if (!string.IsNullOrEmpty(ability.Icon) && GameBundles.Loaded && Ironhide.AssetBundles.AssetBundleManager.FindAsset<Sprite>("images", Art.ArtIcon.Prefix + ability.Icon, out string _) == null)
			{
				found.Add(GameFinding.Of(GameFindings.IconMissing, ProblemSeverity.Warning, false, abilityId, ("icon", ability.Icon)));
			}
			if (users.Count == 0)
			{
				found.Add(GameFinding.Of(GameFindings.NoUnitHasIt, ProblemSeverity.Warning, false, abilityId));
			}
			return found;
		}

		/// <summary>Where the game's parser stopped reading an ability, from what it logged ("ERROR PARSING: id, event, ..., action, parameter-VALIDATE": the parts it was in, then why): a finding each, with its event, the last action and parameter it named and the whole path.</summary>
		public static List<GameFinding> Unread(string abilityId, IEnumerable<string> logged)
		{
			string prefix = "ERROR PARSING: " + abilityId + ", ";
			List<GameFinding> found = new List<GameFinding>();
			foreach (string line in logged.Where(l => l != null && l.StartsWith(prefix, StringComparison.Ordinal)).Distinct())
			{
				string[] lines = line.Split('\n');
				string[] where = lines[0].Substring(prefix.Length).Replace("-VALIDATE", "").Split(new[] { ", " }, StringSplitOptions.None).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
				string why = lines.Skip(1).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("at ", StringComparison.Ordinal) && !l.StartsWith("UnityEngine.", StringComparison.Ordinal));
				string action = where.Length >= 3 ? where[where.Length - 2] : where.ElementAtOrDefault(1) ?? "";
				string param = where.Length >= 3 ? where[where.Length - 1] : "";
				GameFinding finding = GameFinding.Of(GameFindings.AbilityUnread, ProblemSeverity.Error, false, abilityId, ("event", where.ElementAtOrDefault(0) ?? ""), ("action", action), ("param", param), ("where", string.Join(" › ", where))).Said(why);
				if (found.All(f => f.Values.Count != finding.Values.Count || f.Values.Any(v => finding[v.Key] != v.Value)))
				{
					found.Add(finding);
				}
			}
			return found;
		}

		/// <summary>The %names the abilities an ability inherits from read (an ability inheriting another, a variant, sets values its parent's events read), as the content read them; none for one inheriting nothing.</summary>
		public static HashSet<string> InheritedNames(string abilityId)
		{
			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			string parent = AbilitiesDefinitions.instance.ParentOf(abilityId);
			for (int depth = 0; parent != null && depth < 20; depth++)
			{
				Gather(AbilitiesDefinitions.instance.TreeOf(parent), names);
				parent = AbilitiesDefinitions.instance.ParentOf(parent);
			}
			return names;
		}

		private static void Gather(KVLib.KeyValue node, HashSet<string> names)
		{
			if (node == null)
			{
				return;
			}
			if (node.HasChildren)
			{
				foreach (KVLib.KeyValue child in node.Children)
				{
					Gather(child, names);
				}
				return;
			}
			names.UnionWith(Named.Matches(node.Value ?? "").Cast<Match>().Select(m => m.Groups[1].Value));
		}

		/// <summary>The values of an ability's JSON (AbilitySpecial entries) that nothing else in it (nor, given, the abilities it inherits from) names as %name, as the game's check finds them; each at its place.</summary>
		public static List<GameFinding> UnusedValues(string abilityId, OrderedJson json, ICollection<string> inherited = null)
		{
			List<GameFinding> found = new List<GameFinding>();
			OrderedJson table = json?["AbilitySpecial"];
			if (table == null || !table.IsObject)
			{
				return found;
			}
			HashSet<string> used = new HashSet<string>(inherited ?? new string[0], StringComparer.Ordinal);
			foreach (KeyValuePair<string, OrderedJson> member in json.Members.Where(m => m.Key != "AbilitySpecial"))
			{
				Leaves(member.Value, text => used.UnionWith(Named.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value)));
			}
			foreach (KeyValuePair<string, OrderedJson> entry in table.Members.Where(e => e.Value.IsObject))
			{
				string name = entry.Value.Members.Select(m => m.Key).FirstOrDefault(k => !NotValues.Contains(k));
				if (name != null && !used.Contains(name))
				{
					GameFinding finding = GameFinding.Of(GameFindings.UnusedValue, ProblemSeverity.Warning, false, abilityId, ("name", name));
					finding.Path = new List<object> { "AbilitySpecial", entry.Key, name };
					found.Add(finding);
				}
			}
			return found;
		}

		private static void Leaves(OrderedJson node, Action<string> visit)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> member in node.Members)
				{
					visit(member.Key);
					Leaves(member.Value, visit);
				}
			}
			else if (node.IsArray)
			{
				foreach (OrderedJson item in node.Items)
				{
					Leaves(item, visit);
				}
			}
			else if (node.Text != null)
			{
				visit(node.Text);
			}
		}

		/// <summary>The units of the content in use that have an ability (as basic attack, in their skills, among their level picks or in their skill pool), by id, the workbench's own preview units left out.</summary>
		public static List<string> Users(string abilityId)
		{
			List<string> users = new List<string>();
			foreach (KeyValuePair<string, UnitDefinition> unit in UnityDefinitionsParser.instance.Definitions)
			{
				UnitDefinition definition = unit.Value;
				if (WorkbenchPreview.IsPreview(unit.Key))
				{
					continue;
				}
				if (definition.defaultSkill == abilityId || (definition.skills != null && definition.skills.Contains(abilityId)) || (definition.skillPool != null && definition.skillPool.Contains(abilityId)) || (definition.skillProgression != null && definition.skillProgression.Values.Any(level => level != null && level.Contains(abilityId))))
				{
					users.Add(unit.Key);
				}
			}
			return users;
		}

		/// <summary>An ability's JSON as a file of a mod holds it (an unsaved one's text given in edits, by full path, else the files on disk under its abilities folder), or null.</summary>
		public static OrderedJson JsonOf(string modRoot, string abilityId, IReadOnlyDictionary<string, string> edits)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			string folder = Path.GetFullPath(Path.Combine(modRoot, AbilityFiles.Folder));
			IEnumerable<string> files = (edits ?? new Dictionary<string, string>()).Keys.Where(k => k.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal));
			if (Directory.Exists(folder))
			{
				files = files.Concat(Directory.GetFiles(folder, "*.json").Select(Path.GetFullPath));
			}
			foreach (string file in files.Distinct())
			{
				try
				{
					string text = edits != null && edits.TryGetValue(file, out string unsaved) ? unsaved : File.ReadAllText(file);
					OrderedJson root = OrderedJson.Parse(text);
					OrderedJson ability = root != null && root.IsObject ? root[abilityId] : null;
					if (ability != null && ability.IsObject)
					{
						return ability;
					}
				}
				catch (Exception exception) when (exception is IOException || exception is FormatException || exception is UnauthorizedAccessException)
				{
					continue;
				}
			}
			return null;
		}
	}
}
