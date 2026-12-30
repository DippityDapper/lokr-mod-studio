using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The ability screen's Give it to…, the fix of the game's "no unit has it yet" (an ability made alone, such as an Example's): a list of the mod's characters and the game's heroes (through Change the game's own); picking one gives it the ability among those it always has, saved at once (the ability saved first when it has changes), so it can be tried in the game; the checks run again and Used by names it.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		/// <summary>Who an ability can be given to: the mod's characters by name (its own, then the game's it changes already, GameChanges), then the game's heroes it doesn't change yet, by name, each given through Change the game's own (game true, id its first level's unit id).</summary>
		public static List<(string id, string name, bool game)> GiveChoices(string modRoot, ICharacterSource source)
		{
			List<(string id, string name, bool game)> choices = new List<(string, string, bool)>();
			IReadOnlyList<string> own = CharacterFiles.In(modRoot);
			foreach (string id in own)
			{
				CharacterDraft draft = null;
				try
				{
					draft = CharacterFiles.Load(modRoot, id, source);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ABILITY_SCREEN " + id + " can't be offered in Give it to: " + exception.Message);
				}
				if (draft != null)
				{
					choices.Add((id, string.IsNullOrWhiteSpace(draft.Name.InEnglish) ? id : draft.Name.InEnglish, false));
				}
			}
			HashSet<string> offered = new HashSet<string>(own, StringComparer.Ordinal);
			foreach (GameChange change in GameChanges.Of(modRoot, source).Where(c => c.Kind != GameChangeKind.Ability))
			{
				if (offered.Add(change.Id))
				{
					choices.Add((change.Id, change.Name, false));
				}
			}
			foreach (string hero in source?.Heroes ?? (IReadOnlyList<string>)new List<string>())
			{
				string character = GameUnitPatches.CharacterIdOf(source, hero);
				if (character != null && offered.Add(character))
				{
					choices.Add((hero, CharacterStart.NameOf(source, hero), true));
				}
			}
			return choices;
		}

		/// <summary>Gives an ability to a character among the abilities it always has (its traits; nothing added when it has the ability already), saved at once (never while the character has changes not saved on a workbench, which would be saved with it): one of the mod's (id), or one of the game's heroes (game: id its first level's unit id), the mod's change of it started first (GameUnitPatches.Start) so the mod saves only what changes. Returns the character's id and why it couldn't be given (null when it was).</summary>
		public static (string character, string why) GiveTo(string modRoot, ICharacterSource source, string abilityId, string id, bool game)
		{
			string character = game ? GameUnitPatches.Start(modRoot, source, id) : id;
			WorkbenchSession session = character == null ? null : WorkbenchSession.Of(modRoot, character, source);
			if (session == null)
			{
				return (character, StudioText.Get("ability_screen.give.gone"));
			}
			if (session.Unsaved)
			{
				return (character, StudioText.Get("ability_screen.give.unsaved"));
			}
			CharacterDraft draft = session.Draft;
			if (draft.BasicAttack != abilityId && !draft.Traits.Contains(abilityId) && !draft.Picks.Any(p => p.Contains(abilityId)))
			{
				session.SetTrait(draft.Traits.Count, abilityId);
			}
			return (character, session.Unsaved ? session.Save() : null);
		}

		/// <summary>Opens Give it to… under a chip: what it does, then the mod's characters and the game's heroes to pick from (GiveChoices).</summary>
		public void GiveTo(RectTransform chip)
		{
			ClosePopover();
			if (popLayer == null || editor == null)
			{
				return;
			}
			List<(string id, string name, bool game)> choices = GiveChoices(modRoot, ContentCharacterSource.Game);
			popover = Popover.Show(popLayer, chip, StudioText.Get("ability_screen.give.title"), (pop, panel) =>
			{
				Ui.Text(panel, StudioText.Get("ability_screen.give.text", ("ability", NameOrNew())), 17f, false, "muted");
				if (choices.Count == 0)
				{
					Ui.Text(panel, StudioText.Get("ability_screen.give.none"), 17f, false, "text");
					return;
				}
				Popover.Choices(pop, panel, choices.Select(c => (c.name, c.game ? StudioText.Get("ability_screen.give.game_note") : null, false, (Action)(() => Give(c.id, c.name, c.game)))).ToList());
			}, 440f);
		}

		/// <summary>Gives the ability to a character picked in Give it to… (saving the ability first when it has changes or was never saved), says what happened in the link's strip and runs the game's checks again.</summary>
		private void Give(string id, string name, bool game)
		{
			ClosePopover();
			if (editor == null)
			{
				return;
			}
			string why = editor.Dirty || editor.IsNew ? TrySave() : null;
			string character = null;
			if (why == null)
			{
				(character, why) = GiveTo(modRoot, ContentCharacterSource.Game, editor.GameId, id, game);
			}
			app?.LinkBar?.Say(why == null ? StudioText.Get("ability_screen.give.done", ("name", name), ("ability", NameOrNew())) : StudioText.Get("ability_screen.give.failed", ("name", name), ("why", why)), why != null);
			if (why == null)
			{
				StudioEvents.Raise("ability.given", ("character", character ?? id));
			}
			editor.RecheckGame();
		}
	}
}
