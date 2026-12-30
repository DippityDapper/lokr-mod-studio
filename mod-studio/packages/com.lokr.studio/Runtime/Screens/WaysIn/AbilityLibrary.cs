using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The groups the library sorts abilities into, by what each mainly does: strikes up close, shots, area blasts, heals, statuses (boosts and weakenings), pushes and pulls, dashes, and the rest.</summary>
	public enum LibraryGroup
	{
		Strike,
		Shoot,
		Blast,
		Heal,
		Status,
		Move,
		Dash,
		Other
	}

	/// <summary>One ability of the library: its id, the mod it comes from (null: the game's), whether it is the mod being edited's own, its name (the game's or the mod's words), icon, draft (read from its JSON; beyond the sentence when the draft doesn't model it), group, hints (AbilityHints) and the game's own description.</summary>
	public sealed class LibraryEntry
	{
		public string Id;

		public string Mod;

		public bool Own;

		public string Name;

		public string Icon;

		public AbilityDraft Draft;

		public LibraryGroup Group;

		public List<string> Hints = new List<string>();

		public string GameDescription;

		/// <summary>Whether it goes beyond what the sentence says (it opens in the advanced view).</summary>
		public bool Advanced => Draft != null && Draft.IsAdvanced;

		/// <summary>Whether a search matches it: its name, id or description hold the words typed, case and spaces aside.</summary>
		public bool Matches(string search, string description = null)
		{
			if (string.IsNullOrWhiteSpace(search))
			{
				return true;
			}
			return SearchText(description).Contains(Squeezed(search));
		}

		/// <summary>What a search looks in, made once: its name, id and description, each in lower case without spaces, on lines of their own (the words typed, spaces taken out, can't span two of them).</summary>
		public string SearchText(string description = null)
		{
			return Squeezed(Name) + "\n" + Squeezed(Id) + "\n" + Squeezed(description ?? GameDescription);
		}

		/// <summary>Text in lower case without its spaces, as a search compares it.</summary>
		public static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());
		}
	}

	/// <summary>The abilities a new one can be copied from ("Copy a game ability", design C): the game's own that have a name (its AI's moves left out), each read from its JSON once a session (AbilityJson), and the mod's own; grouped by what each mainly does; each described in plain words.</summary>
	public static class AbilityLibrary
	{
		private static readonly Regex Tag = new Regex("<[^>]*>");

		private static readonly Regex Placeholder = new Regex("\\{([A-Za-z_][A-Za-z0-9_]*)\\}");

		private static Dictionary<string, AbilityDraft> game;

		private static ContentSet gameOf;

		/// <summary>The game's abilities by id, each a draft read from the game's own ability files (in the base game's content, read once a session).</summary>
		public static IReadOnlyDictionary<string, AbilityDraft> GameDrafts()
		{
			ContentSet set = StudioContent.Game;
			if (game != null && gameOf == set)
			{
				return game;
			}
			Dictionary<string, AbilityDraft> drafts = new Dictionary<string, AbilityDraft>(StringComparer.Ordinal);
			using (ContentSet.Use(set))
			{
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.AbilitiesSystemFolder).Where(a => a != null))
				{
					List<AbilityDraft> read;
					try
					{
						read = AbilityJson.Read(asset.text);
					}
					catch (FormatException exception)
					{
						Debug.LogWarning("STUDIO_LIBRARY the game's " + asset.name + " can't be read: " + exception.Message);
						continue;
					}
					foreach (AbilityDraft draft in read.Where(d => !drafts.ContainsKey(d.Id)))
					{
						drafts[draft.Id] = draft;
					}
				}
			}
			game = drafts;
			gameOf = set;
			return game;
		}

		/// <summary>The library for a mod: its own abilities first, then the game's named ones, by group and then by name.</summary>
		public static List<LibraryEntry> Of(StudioContent content, string modRoot)
		{
			List<LibraryEntry> entries = new List<LibraryEntry>();
			string modId = modRoot == null ? null : StudioMods.Read(modRoot)?.Id;
			foreach ((string id, string file) in modRoot == null ? new List<(string, string)>() : AbilityFiles.List(modRoot))
			{
				AbilityDraft draft = AbilityFiles.Load(modRoot, id);
				if (draft == null || entries.Any(e => e.Id == id))
				{
					continue;
				}
				CatalogueAbility known = content?.Catalogue.Ability(id);
				List<string> hints = known?.hints ?? new List<string>();
				entries.Add(new LibraryEntry
				{
					Id = id,
					Mod = modId,
					Own = true,
					Name = AbilityFiles.NameOf(modRoot, id, StudioText.Current.Code),
					Icon = draft.Icon,
					Draft = draft,
					Group = GroupOf(draft, hints),
					Hints = hints,
					GameDescription = AbilityFiles.Text(modRoot, draft.DescriptionKey, StudioText.Current.Code) ?? AbilityFiles.Text(modRoot, draft.DescriptionKey, StudioText.English)
				});
			}
			if (content != null)
			{
				IReadOnlyDictionary<string, AbilityDraft> drafts = GameDrafts();
				ContentCatalogue catalogue = content.Catalogue;
				List<LibraryEntry> games = new List<LibraryEntry>();
				foreach (CatalogueAbility ability in catalogue.Abilities.Where(a => a.mod == null && !CharacterMoves.IsMove(a.id)))
				{
					string name = catalogue.Text(ability.nameKey);
					if (name == null || !drafts.TryGetValue(ability.id, out AbilityDraft draft))
					{
						continue;
					}
					games.Add(new LibraryEntry
					{
						Id = ability.id,
						Name = name,
						Icon = ability.icon,
						Draft = draft,
						Group = GroupOf(draft, ability.hints),
						Hints = ability.hints ?? new List<string>(),
						GameDescription = Plain(catalogue.Text(draft.DescriptionKey), draft)
					});
				}
				entries.AddRange(games.OrderBy(e => e.Group).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase));
			}
			return entries;
		}

		/// <summary>An ability's group: from its kind when the sentence says it; for one beyond it, from what its settings say (an area, helps, melee, ranged, on itself), else Other.</summary>
		public static LibraryGroup GroupOf(AbilityDraft draft, IReadOnlyCollection<string> hints)
		{
			if (draft != null && !draft.IsAdvanced)
			{
				switch (draft.Kind)
				{
					case AbilityKind.Strike: return LibraryGroup.Strike;
					case AbilityKind.Shoot: return LibraryGroup.Shoot;
					case AbilityKind.Blast: return LibraryGroup.Blast;
					case AbilityKind.Heal: return LibraryGroup.Heal;
					case AbilityKind.Status: return LibraryGroup.Status;
					case AbilityKind.Push:
					case AbilityKind.Pull: return LibraryGroup.Move;
					default: return LibraryGroup.Dash;
				}
			}
			hints = hints ?? new List<string>();
			if (hints.Contains(AbilityHints.Trait))
			{
				return LibraryGroup.Other;
			}
			if (hints.Contains(AbilityHints.Area))
			{
				return LibraryGroup.Blast;
			}
			if (hints.Contains(AbilityHints.Helps))
			{
				return hints.Contains(AbilityHints.Harms) ? LibraryGroup.Status : LibraryGroup.Heal;
			}
			if (hints.Contains(AbilityHints.Melee))
			{
				return LibraryGroup.Strike;
			}
			if (hints.Contains(AbilityHints.Ranged))
			{
				return LibraryGroup.Shoot;
			}
			if (hints.Contains(AbilityHints.Self))
			{
				return LibraryGroup.Status;
			}
			return LibraryGroup.Other;
		}

		/// <summary>An entry's plain description: the sentence's description with a caster's numbers when the sentence says it, else the game's (PlainPictures.Description's stand-in while the tutorials' pictures are taken) or the mod's own (its style tags taken out and its numbers put in), else a hint of what it is; never null.</summary>
		public static string Description(LibraryEntry entry, string caster = null, int? damage = null)
		{
			if (entry?.Draft == null)
			{
				return "";
			}
			if (!entry.Advanced)
			{
				string said = AbilityDescription.Of(entry.Draft, caster, damage);
				if (!string.IsNullOrEmpty(said))
				{
					return StudioText.Sentence(said);
				}
			}
			if (!string.IsNullOrWhiteSpace(entry.GameDescription))
			{
				return entry.Mod == null && !entry.Own ? PlainPictures.Description(entry.GameDescription, entry.Name) : entry.GameDescription;
			}
			return WorkbenchAbilities.Hint(entry.Hints) ?? "";
		}

		/// <summary>A game description as plain text: its style tags taken out, each {name} of a plain number in the ability's values put in.</summary>
		public static string Plain(string text, AbilityDraft draft)
		{
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Dictionary<string, (string type, OrderedJson value)> specials = draft?.Original != null ? AbilityJson.Specials(draft.Original) : new Dictionary<string, (string, OrderedJson)>();
			string plain = Tag.Replace(text, "");
			return Placeholder.Replace(plain, match => specials.TryGetValue(match.Groups[1].Value, out (string type, OrderedJson value) found) && found.value != null && found.value.IsNumber ? found.value.Number.ToString("0.##", CultureInfo.InvariantCulture) : match.Value);
		}
	}
}
