using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Game.Units.Abilities;
using KVLib;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Ai
{
	/// <summary>One of the game's abilities whose AI can be copied ("Like the game's"): its id, its name, its AI as the game reads it (its parents' laid in), the first modifier it adds, what kind of ability it is (aimed at allies, at a hex, an area, a melee one, one adding a status) and how close that is to the ability it would be copied onto.</summary>
	public sealed class AiGameChoice
	{
		public string Id;

		public string Name;

		public AiBrain Brain;

		public string Modifier;

		public bool Helps;

		public bool AtHex;

		public bool Area;

		public bool Melee;

		public bool Status;

		/// <summary>How close its kinds are to the ability's, closer first: whom it helps matters most, then whether it is aimed at a hex, an area, melee, a status.</summary>
		public int Closeness;
	}

	/// <summary>"Like the game's" (the kit's): the game's abilities with an AI the game reads (passive traits and move skills aside), the closest by kind and target first, searched by name; and a copy of one's AI written as the game's, its own status named as the ability's own where it names it.</summary>
	public static class AiLikeGame
	{
		/// <summary>The game's abilities with an AI the game reads, each once, the closest to a draft first (by Closeness, then name), whose name or id holds what was searched (case and spaces aside; nothing searched: all); name gives an ability's name.</summary>
		public static List<AiGameChoice> For(StudioContent content, AbilityDraft draft, string search, Func<string, string> name)
		{
			List<AiGameChoice> all = Game(content, name);
			bool helps = draft != null && AiLookup.Helps(draft);
			bool atHex = AiAbility.AimsAtHex(draft);
			bool area = draft != null && (draft.Area.Shape != AreaShape.None || draft.Target == AbilityTarget.EveryEnemy || draft.Target == AbilityTarget.EveryAlly);
			bool melee = draft != null && draft.Reach.Kind == ReachKind.Adjacent;
			bool status = draft != null && (draft.Kind == AbilityKind.Status || draft.Main?.What == EffectKind.Status);
			foreach (AiGameChoice choice in all)
			{
				choice.Closeness = (choice.Helps == helps ? 9 : 0) + (choice.AtHex == atHex ? 4 : 0) + (choice.Area == area ? 2 : 0) + (choice.Melee == melee ? 1 : 0) + (choice.Status == status ? 1 : 0);
			}
			string typed = Squeezed(search);
			return all.Where(c => typed.Length == 0 || Squeezed(c.Name).Contains(typed) || Squeezed(c.Id).Contains(typed)).OrderByDescending(c => c.Closeness).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>A game ability's AI copied onto an ability: the game's brain as it is (its weight, parts, curves and parameters as the game writes them), except that a part looking for the game ability's own status (TargetHasModifier naming its first modifier) looks for the ability's own (ownModifier) when it adds one.</summary>
		public static AiBrain Copy(AiGameChoice game, string ownModifier)
		{
			if (game?.Brain == null)
			{
				return null;
			}
			AiBrain copy = AiBrain.Read(game.Brain.Json);
			if (string.IsNullOrEmpty(ownModifier) || string.IsNullOrEmpty(game.Modifier) || ownModifier == game.Modifier)
			{
				return copy;
			}
			foreach (AiConsideration consideration in copy.Considerations.Where(c => c.Type == "TargetHasModifier" && c.Param("ModifierName") == game.Modifier))
			{
				copy = copy.WithParam(consideration.Name, "ModifierName", OrderedJson.String(ownModifier));
			}
			return copy;
		}

		/// <summary>The game's abilities with an AI the game reads (not passive, not deciding for themselves), in the content's order.</summary>
		private static List<AiGameChoice> Game(StudioContent content, Func<string, string> name)
		{
			List<AiGameChoice> found = new List<AiGameChoice>();
			if (content == null)
			{
				return found;
			}
			List<string> ids = content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id).Distinct().ToList();
			using (content.Use())
			{
				foreach (string id in ids)
				{
					KeyValue tree = AbilitiesDefinitions.instance.TreeOf(id);
					KeyValue ai = tree?[AiAbility.Field];
					if (ai == null || tree["OnThink"] != null)
					{
						continue;
					}
					string behavior = tree["AbilityBehavior"]?.GetString() ?? "";
					if (CharacterMoves.Passive(behavior))
					{
						continue;
					}
					AiBrain brain = AiLookup.Brain(ai);
					if (brain == null || !AiTypes.Readable(brain))
					{
						continue;
					}
					string team = tree["AbilityTeamFilter"]?.GetString() ?? "";
					List<string> flags = behavior.Split('|').Select(f => f.Trim()).ToList();
					float aoe = 0f;
					KeyValue range = tree["AbilityAOERange"];
					if (range != null)
					{
						float.TryParse(range.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out aoe);
					}
					found.Add(new AiGameChoice
					{
						Id = id,
						Brain = brain,
						Modifier = AiLookup.ModifierOf(tree),
						Helps = flags.Contains("POSITIVE_EFFECT") || team.Contains("TEAM_FRIENDLY"),
						AtHex = flags.Contains("POINT_TARGET"),
						Area = flags.Contains("AOE") || aoe > 0f,
						Melee = flags.Contains("MELEE"),
						Status = tree["Modifiers"]?.Children?.Any() == true
					});
				}
			}
			foreach (AiGameChoice choice in found)
			{
				choice.Name = name?.Invoke(choice.Id) ?? choice.Id;
			}
			return found;
		}

		private static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());
		}
	}
}
