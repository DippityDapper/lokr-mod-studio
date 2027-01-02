using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Quests
{
	/// <summary>A quest's rewards in a modder's words, each a reward the game's reward parser reads: gold (guild.attribute loot), XP (giveXP), an item given or taken (item), loot from a loot table (item with lootFromTable), a map buff (applyModifier), heal or damage (doHeal, doDamage), a star (giveStar), the injuries check (checkInjuries), and any other type kept as the file has it; an amount as a number or one of the game's tiers (its balance config's rewards.*, as the game's quests name them); who it goes to.</summary>
	public static class QuestRewards
	{
		/// <summary>Gold.</summary>
		public const string Gold = "gold";

		/// <summary>XP for the party.</summary>
		public const string Xp = "xp";

		/// <summary>An item given (or taken, a negative amount).</summary>
		public const string Item = "item";

		/// <summary>Loot drawn from a loot table.</summary>
		public const string Loot = "loot";

		/// <summary>A map buff.</summary>
		public const string Buff = "buff";

		/// <summary>Healing.</summary>
		public const string Heal = "heal";

		/// <summary>Damage.</summary>
		public const string Damage = "damage";

		/// <summary>A star.</summary>
		public const string Star = "star";

		/// <summary>The injuries check after a fight.</summary>
		public const string Injuries = "injuries";

		/// <summary>Any other reward type, kept as the file has it.</summary>
		public const string Other = "other";

		/// <summary>The kinds Add a reward offers, in order.</summary>
		public static readonly string[] Kinds = { Gold, Xp, Item, Loot, Buff, Heal, Damage, Star, Injuries };

		/// <summary>The groups of the game's tiers each kind's amount is named by (BalanceConfig's rewards.&lt;group&gt;.&lt;tier&gt;).</summary>
		public static string TierGroup(string kind)
		{
			switch (kind)
			{
				case Gold: return "loot";
				case Xp: return "starXp";
				case Buff: return "buffDuration";
				case Damage: return "hpDamage";
				default: return null;
			}
		}

		private static List<string> tiers;

		/// <summary>The game's reward tiers (every path under its balance config's "rewards", read once a session: rewards.loot.low, rewards.starXp.mid, ...), in its file's order.</summary>
		public static IReadOnlyList<string> Tiers
		{
			get
			{
				if (tiers == null)
				{
					List<string> found = new List<string>();
					try
					{
						using (ContentSet.Use(StudioContent.Game))
						{
							TextAsset file = ContentFileSystem.LoadFile(Ironhide.Legends.Model.Content.ConfigJsonLoader.Path);
							JSONNode root = file == null ? null : CharacterJson.Read(file.text);
							if (!CharacterJson.Missing(root) && root.IsObject && root.HasKey("rewards") && root["rewards"].IsObject)
							{
								foreach (KeyValuePair<string, JSONNode> group in root["rewards"].Linq.Where(g => g.Value.IsObject))
								{
									found.AddRange(group.Value.Linq.Select(t => "rewards." + group.Key + "." + t.Key));
								}
							}
						}
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_QUEST couldn't read the game's reward tiers: " + exception.Message);
					}
					tiers = found;
				}
				return tiers;
			}
		}

		/// <summary>The tiers of a group (rewards.&lt;group&gt;.*).</summary>
		public static List<string> TiersOf(string group)
		{
			return group == null ? new List<string>() : Tiers.Where(t => t.StartsWith("rewards." + group + ".", StringComparison.Ordinal)).ToList();
		}

		/// <summary>What a reward is (one of Kinds, or Other).</summary>
		public static string KindOf(JSONNode reward)
		{
			switch (Text(reward, "type"))
			{
				case "guild.attribute": return Text(reward, "kind") == "loot" ? Gold : Other;
				case "giveXP": return Xp;
				case "item": return reward.HasKey("loot") ? Loot : Item;
				case "applyModifier": return Buff;
				case "doHeal": return Heal;
				case "doDamage": return Damage;
				case "giveStar": return Star;
				case "checkInjuries": return Injuries;
				default: return Other;
			}
		}

		/// <summary>A new reward of a kind, as the game's quests most often have it (an amount at the group's middle tier where it has tiers, the party as its targets).</summary>
		public static JSONObject Make(string kind)
		{
			JSONObject reward = new JSONObject();
			switch (kind)
			{
				case Gold:
					reward["type"] = "guild.attribute";
					reward["kind"] = "loot";
					reward["amount"] = Tier("rewards.loot.mid");
					break;
				case Xp:
					reward["type"] = "giveXP";
					reward["amount"] = Tier("rewards.starXp.mid");
					break;
				case Item:
					reward["type"] = "item";
					reward["itemId"] = "healthPotion";
					reward["amount"] = 1;
					break;
				case Loot:
				{
					reward["type"] = "item";
					JSONObject entry = new JSONObject();
					entry["type"] = "itemList";
					entry["id"] = "lowLoot";
					JSONObject lazy = new JSONObject();
					lazy["lazy"] = 1;
					entry["quantity"] = lazy;
					entry["slot"] = 1;
					JSONArray table = new JSONArray();
					table.Add(entry);
					JSONObject loot = new JSONObject();
					loot["lootFromTable"] = table;
					reward["loot"] = loot;
					break;
				}
				case Buff:
					reward["type"] = "applyModifier";
					reward["category"] = "luckMod";
					reward["level"] = 1;
					reward["duration"] = Tier("rewards.buffDuration.low");
					reward["targets"] = Party();
					break;
				case Heal:
					reward["type"] = "doHeal";
					reward["amount"] = 5;
					reward["targets"] = Party();
					break;
				case Damage:
					reward["type"] = "doDamage";
					reward["amount"] = 3;
					reward["targets"] = Party();
					break;
				case Star:
					reward["type"] = "giveStar";
					reward["amount"] = 1;
					break;
				case Injuries:
					reward["type"] = "checkInjuries";
					break;
				default:
					return null;
			}
			return reward;
		}

		/// <summary>An amount of one of the game's tiers ({"config": path}).</summary>
		public static JSONObject Tier(string path)
		{
			JSONObject value = new JSONObject();
			value["config"] = path;
			return value;
		}

		/// <summary>The party as a reward's targets.</summary>
		public static JSONObject Party()
		{
			JSONObject targets = new JSONObject();
			targets["party"] = true;
			return targets;
		}

		/// <summary>Random heroes of the party as a reward's targets.</summary>
		public static JSONObject Random(int count)
		{
			JSONObject targets = new JSONObject();
			targets["randomHeroes"] = count;
			return targets;
		}

		/// <summary>An amount in words: a number, one of the game's tiers, or what the file has (chosen by a parameter, given by C#).</summary>
		public static string AmountWords(JSONNode amount)
		{
			if (amount == null || CharacterJson.Missing(amount))
			{
				return StudioText.Get("quest.amount.none");
			}
			if (amount.IsNumber)
			{
				return amount.AsDouble.ToString("0.##", CultureInfo.InvariantCulture);
			}
			if (amount.IsObject && amount.HasKey("config") && !amount.HasKey("scale"))
			{
				return TierWords(amount["config"].Value);
			}
			if (amount.IsObject && amount.HasKey("negate"))
			{
				return StudioText.Get("quest.amount.negate", ("amount", AmountWords(amount["negate"])));
			}
			if (amount.IsObject && amount.HasKey("hook"))
			{
				return StudioText.Get("quest.amount.hook", ("hook", amount["hook"].Value));
			}
			if (amount.IsObject && amount.HasKey("choose"))
			{
				return StudioText.Get("quest.amount.choose");
			}
			return amount.ToString();
		}

		/// <summary>One of the game's tiers in words (its group and tier, then its path).</summary>
		public static string TierWords(string path)
		{
			string[] parts = (path ?? "").Split('.');
			if (parts.Length != 3 || parts[0] != "rewards")
			{
				return path ?? "";
			}
			return StudioText.Get("quest.tier.words", ("tier", TierName(parts[2])), ("path", path));
		}

		/// <summary>One of the game's tiers in full words (its group, its tier and its path), for a tooltip.</summary>
		public static string TierTip(string path)
		{
			string[] parts = (path ?? "").Split('.');
			return parts.Length != 3 ? path ?? "" : StudioText.Get("quest.tier.tip", ("group", GroupName(parts[1])), ("tier", TierName(parts[2])), ("path", path));
		}

		/// <summary>A tier group's name in words.</summary>
		public static string GroupName(string group)
		{
			switch (group)
			{
				case "loot": return StudioText.Get("quest.tier.group.loot");
				case "starXp": return StudioText.Get("quest.tier.group.star_xp");
				case "xp": return StudioText.Get("quest.tier.group.xp");
				case "buffDuration": return StudioText.Get("quest.tier.group.buff_duration");
				case "food": return StudioText.Get("quest.tier.group.food");
				case "itemChance": return StudioText.Get("quest.tier.group.item_chance");
				case "hpDamage": return StudioText.Get("quest.tier.group.hp_damage");
				default: return group;
			}
		}

		/// <summary>A tier's name in words (low, mid, high and the game's others; R: drawn at random around it, e: an event's).</summary>
		public static string TierName(string tier)
		{
			switch (tier)
			{
				case "low": return StudioText.Get("quest.tier.low");
				case "mid": return StudioText.Get("quest.tier.mid");
				case "high": return StudioText.Get("quest.tier.high");
				case "advanced": return StudioText.Get("quest.tier.advanced");
				case "baseLow": return StudioText.Get("quest.tier.base_low");
				case "baseMid": return StudioText.Get("quest.tier.base_mid");
				case "baseHard": return StudioText.Get("quest.tier.base_hard");
				case "lowR": return StudioText.Get("quest.tier.low_random");
				case "midR": return StudioText.Get("quest.tier.mid_random");
				case "highR": return StudioText.Get("quest.tier.high_random");
				case "eLow": return StudioText.Get("quest.tier.event_low");
				case "eMid": return StudioText.Get("quest.tier.event_mid");
				case "eHigh": return StudioText.Get("quest.tier.event_high");
				default: return tier;
			}
		}

		/// <summary>Who a reward goes to, in words.</summary>
		public static string TargetsWords(JSONNode targets)
		{
			if (targets == null || CharacterJson.Missing(targets))
			{
				return StudioText.Get("quest.targets.none");
			}
			if (targets.IsObject && targets.HasKey("party"))
			{
				return StudioText.Get("quest.targets.party");
			}
			if (targets.IsObject && targets.HasKey("randomHeroes"))
			{
				return StudioText.Plural("quest.targets.random", targets["randomHeroes"].AsInt);
			}
			JSONNode first = targets.IsArray && targets.Count > 0 ? targets[0] : null;
			if (first != null && first.IsObject && first.HasKey("param") && first["param"].Value == "hero")
			{
				return StudioText.Get("quest.targets.roller");
			}
			if (first != null && first.IsObject && first.HasKey("heroByTag"))
			{
				return StudioText.Get("quest.targets.tag", ("tag", first["heroByTag"].Value));
			}
			return targets.ToString();
		}

		/// <summary>A reward in words.</summary>
		public static string Words(JSONNode reward)
		{
			string amount = AmountWords(reward.HasKey("amount") ? reward["amount"] : null);
			string targets = TargetsWords(reward.HasKey("targets") ? reward["targets"] : null);
			switch (KindOf(reward))
			{
				case Gold: return StudioText.Get("quest.reward.gold.words", ("amount", amount));
				case Xp: return StudioText.Get("quest.reward.xp.words", ("amount", amount));
				case Item:
					return reward.HasKey("amount") && reward["amount"].IsNumber && reward["amount"].AsInt < 0 ? StudioText.Get("quest.reward.item.words_take", ("item", Text(reward, "itemId") ?? ""), ("amount", -reward["amount"].AsInt)) : StudioText.Get("quest.reward.item.words", ("item", Text(reward, "itemId") ?? ""), ("amount", amount));
				case Loot: return StudioText.Get("quest.reward.loot.words", ("table", LootTable(reward) ?? StudioText.Get("quest.reward.loot.chosen")));
				case Buff:
					return reward.HasKey("archetype") ? StudioText.Get("quest.reward.buff.words_id", ("buff", Text(reward, "archetype") ?? ""), ("steps", AmountWords(reward.HasKey("duration") ? reward["duration"] : null)), ("targets", targets)) : StudioText.Get("quest.reward.buff.words", ("category", Text(reward, "category") ?? ""), ("level", reward.HasKey("level") ? reward["level"].AsInt : 0), ("steps", AmountWords(reward.HasKey("duration") ? reward["duration"] : null)), ("targets", targets));
				case Heal: return StudioText.Get("quest.reward.heal.words", ("amount", amount), ("targets", targets));
				case Damage: return StudioText.Get("quest.reward.damage.words", ("amount", amount), ("targets", targets));
				case Star: return StudioText.Get("quest.reward.star.words", ("amount", amount));
				case Injuries: return StudioText.Get("quest.reward.injuries.words");
				default: return StudioText.Get("quest.reward.other.words", ("type", Text(reward, "type") ?? ""), ("json", reward.ToString()));
			}
		}

		/// <summary>A kind's name, as Add a reward lists it.</summary>
		public static string KindName(string kind)
		{
			switch (kind)
			{
				case Gold: return StudioText.Get("quest.reward.gold");
				case Xp: return StudioText.Get("quest.reward.xp");
				case Item: return StudioText.Get("quest.reward.item");
				case Loot: return StudioText.Get("quest.reward.loot");
				case Buff: return StudioText.Get("quest.reward.buff");
				case Heal: return StudioText.Get("quest.reward.heal");
				case Damage: return StudioText.Get("quest.reward.damage");
				case Star: return StudioText.Get("quest.reward.star");
				case Injuries: return StudioText.Get("quest.reward.injuries");
				default: return StudioText.Get("quest.reward.other");
			}
		}

		/// <summary>The loot table a loot reward draws from, when it names one plainly, or null.</summary>
		public static string LootTable(JSONNode reward)
		{
			JSONNode entry = reward.HasKey("loot") && reward["loot"].IsObject && reward["loot"].HasKey("lootFromTable") && reward["loot"]["lootFromTable"].IsArray && reward["loot"]["lootFromTable"].Count > 0 ? reward["loot"]["lootFromTable"][0] : null;
			return entry != null && entry.IsObject && entry.HasKey("id") && entry["id"].IsString ? entry["id"].Value : null;
		}

		/// <summary>A loot reward drawing from another table (its first entry's id set; a table chosen by a parameter becomes that one).</summary>
		public static JSONObject WithTable(JSONNode reward, string table)
		{
			JSONObject copy = (JSONObject)reward.Clone();
			if (copy.HasKey("loot") && copy["loot"].IsObject && copy["loot"].HasKey("lootFromTable") && copy["loot"]["lootFromTable"].IsArray && copy["loot"]["lootFromTable"].Count > 0)
			{
				copy["loot"]["lootFromTable"][0]["id"] = table ?? "";
			}
			return copy;
		}

		private static string Text(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key) && node[key].IsString ? node[key].Value : null;
		}
	}
}
