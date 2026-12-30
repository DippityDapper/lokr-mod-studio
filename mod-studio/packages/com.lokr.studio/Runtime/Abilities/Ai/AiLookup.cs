using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using KVLib;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Ai
{
	/// <summary>An ability's facts the AI's screens need, read from a content (the game's with a mods folder's, unsaved files included): whether the content has it and which mod (null: the game's), whether it is a passive trait (never used), decides for its unit itself (OnThink, as move skills: it needs no AI), helps (aimed at allies), its own AI (AIConfigB, its parents' laid in) and the first modifier it adds.</summary>
	public sealed class AiAbilityFacts
	{
		/// <summary>The ability's id.</summary>
		public string Id;

		/// <summary>Whether the content has it.</summary>
		public bool Known;

		/// <summary>The mod it comes from, or null for the game's.</summary>
		public string Mod;

		/// <summary>Whether it is a passive trait (the AI never uses one).</summary>
		public bool Passive;

		/// <summary>Whether it decides for its unit itself (OnThink): a move skill, which needs no AI.</summary>
		public bool DecidesItself;

		/// <summary>Whether it is aimed at allies (POSITIVE_EFFECT, or the friendly team).</summary>
		public bool Helps;

		/// <summary>Whether it has an AI field at all.</summary>
		public bool HasAi;

		/// <summary>Its AI, or null.</summary>
		public AiBrain Brain;

		/// <summary>The first modifier it adds, or null.</summary>
		public string Modifier;

		/// <summary>For a move skill, the types of its OnThink actions in their order (RetreatIfWeakAI, GetCloseToUnitAI, ...); empty for any other.</summary>
		public List<string> MoveActions = new List<string>();

		/// <summary>Whether an enemy having it would never use it: a usable ability (not passive, not deciding itself) with no AI the game reads.</summary>
		public bool NeverUsed => Known && !Passive && !DecidesItself && (Brain == null || !AiTypes.Readable(Brain));
	}

	/// <summary>Reads abilities' facts for the AI's screens from a content (AiAbilityFacts), and how an enemy character uses each of its abilities (its basic attack and traits, move skills aside).</summary>
	public static class AiLookup
	{
		/// <summary>An ability's facts in a content; a draft being edited (its unsaved state) stands in for the content's when its id is the one asked.</summary>
		public static AiAbilityFacts Of(StudioContent content, string id, AbilityDraft editing = null)
		{
			AiAbilityFacts facts = new AiAbilityFacts { Id = id };
			if (string.IsNullOrEmpty(id))
			{
				return facts;
			}
			if (content != null)
			{
				CatalogueAbility listed = content.Catalogue.Ability(id);
				facts.Mod = listed?.mod;
				using (content.Use())
				{
					KeyValue tree = AbilitiesDefinitions.instance.TreeOf(id);
					if (tree != null)
					{
						facts.Known = true;
						string behavior = tree["AbilityBehavior"]?.GetString() ?? "";
						string team = tree["AbilityTeamFilter"]?.GetString() ?? "";
						facts.Passive = CharacterMoves.Passive(behavior);
						facts.Helps = behavior.Contains("POSITIVE_EFFECT") || team.Contains("TEAM_FRIENDLY");
						facts.DecidesItself = tree["OnThink"] != null;
						foreach (KeyValue action in tree["OnThink"]?.Children ?? Enumerable.Empty<KeyValue>())
						{
							if (!string.IsNullOrEmpty(action.Key) && !action.Key.StartsWith("#", StringComparison.Ordinal))
							{
								facts.MoveActions.Add(action.Key);
							}
						}
						KeyValue ai = tree[AiAbility.Field];
						facts.HasAi = ai != null;
						facts.Brain = ai == null ? null : Brain(ai);
						facts.Modifier = ModifierOf(tree);
					}
				}
			}
			if (editing != null && editing.Id == id)
			{
				facts.Known = true;
				facts.HasAi = AiAbility.Has(editing);
				facts.Brain = AiAbility.Of(editing);
				facts.Helps = Helps(editing);
				facts.Modifier = AiAbility.ModifierOf(editing) ?? facts.Modifier;
			}
			return facts;
		}

		/// <summary>Whether a draft is aimed at allies or its user (a heal, a status on allies).</summary>
		public static bool Helps(AbilityDraft draft)
		{
			return draft.Target == AbilityTarget.OneAlly || draft.Target == AbilityTarget.EveryAlly || draft.Target == AbilityTarget.Itself;
		}

		/// <summary>The abilities an enemy character uses, as the AI weighs them: its basic attack, then its traits that aren't the game's move skills, each once.</summary>
		public static List<string> UsedBy(CharacterDraft draft)
		{
			List<string> ids = new List<string>();
			if (!string.IsNullOrEmpty(draft?.BasicAttack))
			{
				ids.Add(draft.BasicAttack);
			}
			foreach (string trait in draft?.Traits ?? new List<string>())
			{
				if (!string.IsNullOrEmpty(trait) && !CharacterMoves.IsMove(trait) && !ids.Contains(trait))
				{
					ids.Add(trait);
				}
			}
			return ids;
		}

		/// <summary>The abilities of an enemy character the AI would never use (usable, without an AI it reads): the check "enemies will never use this ability".</summary>
		public static List<AiAbilityFacts> NeverUsed(CharacterDraft draft, StudioContent content)
		{
			if (draft == null || draft.Kind != CharacterKind.Enemy)
			{
				return new List<AiAbilityFacts>();
			}
			return UsedBy(draft).Select(id => Of(content, id)).Where(f => f.NeverUsed).ToList();
		}

		/// <summary>A brain's KeyValue tree as JSON (its numbers' text kept), or null when it can't be written.</summary>
		internal static AiBrain Brain(KeyValue ai)
		{
			try
			{
				string text = KeyValuesJson.Write(new[] { ai }, new KeyValuesJson.Schema());
				return AiBrain.Read(OrderedJson.Parse(text)[ai.Key]);
			}
			catch (Exception)
			{
				return null;
			}
		}

		internal static string ModifierOf(KeyValue tree)
		{
			KeyValue own = tree["Modifiers"];
			KeyValue first = own?.Children?.FirstOrDefault();
			if (first != null)
			{
				return first.Key;
			}
			return Named(tree);
		}

		private static string Named(KeyValue node)
		{
			foreach (KeyValue child in node.Children ?? Enumerable.Empty<KeyValue>())
			{
				if (child.Key == AiAbility.Field || child.Key.StartsWith(AbilityJson.BrainPrefix, StringComparison.Ordinal))
				{
					continue;
				}
				if (child.Key == "ModifierName" && !child.HasChildren)
				{
					string value = child.GetString();
					if (!string.IsNullOrEmpty(value) && !value.Contains("%"))
					{
						return value;
					}
				}
				if (child.HasChildren)
				{
					string inside = Named(child);
					if (inside != null)
					{
						return inside;
					}
				}
			}
			return null;
		}
	}
}
