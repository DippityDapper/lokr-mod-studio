using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>What a Show in game or Try in game button does now.</summary>
	public enum ShowOfferKind
	{
		None,
		RosterHero,
		HeroDetails,
		UnitDetails,
		SwapIn,
		Aim,
		Cast,
		QuickFight
	}

	/// <summary>What a Show in game or Try in game button offers where the game is now: what it does (None: nothing, the button off), its label, its note (why not when off; what it does, for Try in game) and what it is done to.</summary>
	public sealed class ShowOffer
	{
		/// <summary>What it does.</summary>
		public ShowOfferKind Kind;

		/// <summary>The button's label.</summary>
		public string Label;

		/// <summary>Why it can't be used (when off), else what it does (or null).</summary>
		public string Note;

		/// <summary>What it is done to: a hero id, a unit's runtime id (its unit id when the fight's units aren't known) or a unit id to swap in.</summary>
		public string Target;

		/// <summary>The target's name for the words.</summary>
		public string TargetName;

		/// <summary>The name of the unit that aims or casts, for the words (Aim and Cast), or null.</summary>
		public string ByName;

		/// <summary>Whether the game is first given the click it waits for (Click through: cinematic skip), then asked once.</summary>
		public bool CloseFirst;

		/// <summary>Whether the button works.</summary>
		public bool Enabled => Kind != ShowOfferKind.None;

		/// <summary>Whether another offer would look and act the same.</summary>
		public bool Same(ShowOffer other)
		{
			return other != null && Kind == other.Kind && Label == other.Label && Note == other.Note && Target == other.Target && CloseFirst == other.CloseFirst;
		}

		/// <summary>The same offer without the click first (what is asked once the click is given).</summary>
		public ShowOffer Plain()
		{
			return new ShowOffer { Kind = Kind, Label = Label, Note = Note, Target = Target, TargetName = TargetName, ByName = ByName };
		}
	}

	/// <summary>What Show in game needs to know of the character on the workbench: its name, hero or not, its hero id (the roster's) and its levels' unit ids, the level shown first.</summary>
	public sealed class ShowCharacter
	{
		/// <summary>Its name in Mod Studio's words.</summary>
		public string Name;

		/// <summary>Whether it is a hero (in the roster and a party) rather than an enemy.</summary>
		public bool Hero;

		/// <summary>Its hero id (the roster's unique id).</summary>
		public string HeroId;

		/// <summary>The unit id of the level shown, which a swap puts in.</summary>
		public string UnitId;

		/// <summary>Its levels' unit ids.</summary>
		public IReadOnlyList<string> UnitIds = new string[0];

		/// <summary>The mods folder its mod is in (null: the program's), which the game must read for it to be there.</summary>
		public string ModsRoot;

		/// <summary>Whether an id names it (its hero id or one of its levels).</summary>
		public bool Is(string id)
		{
			return id != null && (id == HeroId || id == UnitId || UnitIds.Contains(id));
		}
	}

	/// <summary>What Try in game needs to know of the ability on the sentence screen: its id, name and target, and the unit trying it.</summary>
	public sealed class ShowAbility
	{
		/// <summary>Its id.</summary>
		public string Id;

		/// <summary>Its name in Mod Studio's words.</summary>
		public string Name;

		/// <summary>Who or where it is used on.</summary>
		public AbilityTarget Target;

		/// <summary>The unit id of the character trying it.</summary>
		public string Caster;

		/// <summary>That character's name.</summary>
		public string CasterName;

		/// <summary>A unit's name by its unit id as Mod Studio reads the content (null: not known), for the words; may be null.</summary>
		public Func<string, string> UnitName;

		/// <summary>A unit's first level by its unit id as Mod Studio reads the content (null: not known), so the caster is known at any level; may be null.</summary>
		public Func<string, string> FirstLevelOf;

		/// <summary>A unit's level in its line by its unit id as Mod Studio reads the content (1 for its first; 0: not known); may be null.</summary>
		public Func<string, int> LevelOf;

		/// <summary>A hero of the game's (its first level's unit id) to join the quick test fight's party when the ability helps allies (so it has someone to help), other than the caster; null for none.</summary>
		public string Ally;

		/// <summary>Whether a unit's definition (by its unit id, as Mod Studio reads the content) names the ability among its own (its basic attack or its abilities), so the game's unit may have it; null when not known. Asked only of an older game, whose fight context doesn't list every skill of its units (ShowUnit.SkillsTold).</summary>
		public Func<string, bool> DefinitionHas;

		/// <summary>How far it reaches from its user, in hexes, as the stage's rules aim it (CastRecord.reach: 1 for a melee ability); below 0 when not known.</summary>
		public float Reach = -1f;

		/// <summary>The nearest it can be aimed from its user, in hexes (CastRecord.minReach; 0: none).</summary>
		public float MinReach;

		/// <summary>Whether a unit standing some hexes from its user is within its reach (true when the reach or the distance isn't known).</summary>
		public bool Reaches(int distance)
		{
			if (Reach < 0f || distance == int.MaxValue)
			{
				return true;
			}
			return distance <= (int)Math.Round(Reach) && distance >= (int)Math.Round(MinReach);
		}

		/// <summary>Why Try in game can't try it yet, said in place of what it would do (the workbench character trying it never saved, so the game doesn't have it), or null.</summary>
		public string NotYet;

		/// <summary>Whether the ability is used on allies (one, or every one), so its quick test fight brings an ally.</summary>
		public bool HelpsAllies => Target == AbilityTarget.OneAlly || Target == AbilityTarget.EveryAlly;

		/// <summary>Whether a fight's unit (its def: the unit at its level) is the character trying it, at any of its levels.</summary>
		public bool IsCaster(string def)
		{
			if (def == null)
			{
				return false;
			}
			if (def == Caster)
			{
				return true;
			}
			string first = FirstLevelOf?.Invoke(def);
			return first != null && first == (FirstLevelOf(Caster) ?? Caster);
		}

		/// <summary>A fight's unit's name for the words: its content name, else what the context gave.</summary>
		public string NameOf(ShowUnit unit)
		{
			string named = unit.Def == null ? null : UnitName?.Invoke(unit.Def);
			return string.IsNullOrWhiteSpace(named) ? unit.Shown : named;
		}
	}

	/// <summary>Try in game's fight, kept while the program runs: the encounter its quick test fight is fought in (the cave wolves until another is picked) and whether the party starts hurt (each at half health once the fight begins, so a heal shows what it does).</summary>
	public static class TryInGameFight
	{
		/// <summary>The encounter the quick test fight is fought in.</summary>
		public static string Encounter = GameShowRequests.QuickEncounter;

		/// <summary>Whether the party starts hurt.</summary>
		public static bool Hurt;

		/// <summary>The encounter and Hurt party the last test fight Try in game started was started with, the fight it was asked in (GameLink.FightNumber then: the test fight is that one or the next), and the ability it was started for (its id and name; null when not known); null before any.</summary>
		public static (string encounter, bool hurt, int fight, string ability, string abilityName)? Began;

		/// <summary>Whether the test fight going on (by the link's fight number) is the one Try in game last started and its encounter or Hurt party changed since, so the next Try in game starts a new one.</summary>
		public static bool ChangedSince(int fightNumber)
		{
			return Began.HasValue && fightNumber <= Began.Value.fight + 1 && (Began.Value.encounter != Encounter || Began.Value.hurt != Hurt);
		}

		/// <summary>Whether the test fight going on (by the link's fight number) is one Try in game started for this ability (by id), so its caster has it.</summary>
		public static bool StartedFor(int fightNumber, string ability)
		{
			return Began.HasValue && fightNumber <= Began.Value.fight + 1 && !string.IsNullOrEmpty(ability) && Began.Value.ability == ability;
		}

		/// <summary>The name of the ability the test fight going on (by the link's fight number) was started for by Try in game, when that is another ability than this one (by id): its caster has that one as its pick, not this one, so the next Try in game starts a new test fight; null otherwise.</summary>
		public static string StartedForAnother(int fightNumber, string ability)
		{
			if (!Began.HasValue || fightNumber > Began.Value.fight + 1 || string.IsNullOrEmpty(Began.Value.ability) || Began.Value.ability == ability)
			{
				return null;
			}
			return string.IsNullOrEmpty(Began.Value.abilityName) ? Began.Value.ability : Began.Value.abilityName;
		}
	}

	/// <summary>Show in game (the workbench) and Try in game (the ability sentence screen), the program's side of "show in game": what each offers where the game is (ForCharacter, ForAbility), read from the game's context (ContextOf), and the requests that do it (DoCharacter, DoAbility), their answers in words.</summary>
	public static class ShowInGame
	{
		/// <summary>The game's context as Show in game reads it: the link's context models (GameLink.Context, the Game drop-down's) with its state for what they don't say (ShowContext.Of); nothing while no game is connected.</summary>
		public static IGameShowContext ContextOf(GameLink link)
		{
			return link == null || !link.Connected ? ShowContext.None : ShowContext.Of(link.Context, link.State);
		}

		/// <summary>Follows what changes the context: the link connecting or going, the game's state and its context events.</summary>
		public static void Watch(GameLink link, Action changed)
		{
			if (link == null)
			{
				return;
			}
			link.ConnectionChanged += changed;
			link.StateChanged += changed;
			link.ContextChanged += changed;
		}

		/// <summary>Stops following what Watch followed.</summary>
		public static void Unwatch(GameLink link, Action changed)
		{
			if (link == null)
			{
				return;
			}
			link.ConnectionChanged -= changed;
			link.StateChanged -= changed;
			link.ContextChanged -= changed;
		}

		/// <summary>What Show in game knows of the character on a workbench.</summary>
		public static ShowCharacter Of(WorkbenchSession session)
		{
			CharacterDraft draft = session.Draft;
			return new ShowCharacter
			{
				Name = WorkbenchPage.NameOf(session),
				Hero = draft.Kind == CharacterKind.Hero,
				HeroId = draft.UniqueId ?? draft.Id,
				UnitId = session.Shown.UnitId,
				UnitIds = draft.Levels.Select(l => l.UnitId).ToList(),
				ModsRoot = session.ModsRoot
			};
		}

		/// <summary>What Try in game knows of the ability on a sentence screen (its id as the game knows it, a new one's too), tried by the character the screen was opened for (the editor's caster: the hero or enemy whose ability it is; for a screen opened from a workbench character, that character's saved unit at the level it is shown at, not its stand-in, and nothing to try until it is saved), the fight's units named from the content it reads (may be null), and an ally of the game's heroes for an ability that helps allies.</summary>
		public static ShowAbility Of(AbilityEditor editor, StudioContent content = null, WorkbenchSession character = null, CastRecord aim = null)
		{
			string caster = character != null ? character.Shown.UnitId : editor.Caster?.UnitId ?? AbilityCaster.Gerald;
			string casterName = character != null ? WorkbenchPage.NameOf(character) : editor.Caster?.Name ?? editor.Caster?.UnitId ?? AbilityCaster.Gerald;
			ShowAbility made = new ShowAbility
			{
				Id = editor.GameId,
				Name = string.IsNullOrWhiteSpace(editor.Name) ? editor.Draft.Id : editor.Name,
				Target = editor.Draft.Target,
				Caster = caster,
				CasterName = casterName,
				NotYet = character != null && !character.Draft.Saved ? StudioText.Get("show_in_game.try.save_character", ("caster", casterName)) : null,
				UnitName = content == null ? (Func<string, string>)null : id =>
				{
					CatalogueUnit unit = content.Catalogue.Unit(id);
					return unit == null ? null : content.Catalogue.Text(unit.nameKey);
				},
				FirstLevelOf = content == null ? (Func<string, string>)null : id => content.Catalogue.Unit(id)?.firstLevel,
				DefinitionHas = content == null ? (Func<string, bool>)null : id =>
				{
					CatalogueUnit unit = content.Catalogue.Unit(id);
					string ability = editor.GameId;
					return unit != null && (unit.defaultAbility == ability || unit.abilities.Contains(ability));
				},
				LevelOf = content == null ? (Func<string, int>)null : id => LineLevel(content.Catalogue, id),
				Reach = aim != null && aim.reach >= 0f ? aim.reach : -1f,
				MinReach = aim != null ? Math.Max(0f, aim.minReach) : 0f
			};
			if (made.HelpsAllies)
			{
				string first = made.FirstLevelOf?.Invoke(caster) ?? caster;
				made.Ally = first != AbilityCaster.Gerald ? AbilityCaster.Gerald : content?.Catalogue.Heroes.Where(h => h.mod == null && h.id != first).Select(h => h.id).FirstOrDefault();
			}
			return made;
		}

		/// <summary>A unit's level in its line (1 for its first, counting its next levels from there), or 0 when the catalogue hasn't it.</summary>
		public static int LineLevel(ContentCatalogue catalogue, string id)
		{
			CatalogueUnit unit = catalogue?.Unit(id);
			if (unit == null)
			{
				return 0;
			}
			int level = 1;
			HashSet<string> seen = new HashSet<string>();
			for (CatalogueUnit at = catalogue.Unit(unit.firstLevel ?? id); at != null && at.id != id && seen.Add(at.id); at = at.nextLevel == null ? null : catalogue.Unit(at.nextLevel))
			{
				level++;
			}
			return level;
		}

		/// <summary>What Show in game offers for a character: off with why while no game is connected (or it reads another mods folder) or where it has nothing to show; on the atlas a hero in the roster; on the map a party hero's details; in a fight its unit's details when it is in it, else a swap into a test fight going on. While the game waits for a click on the atlas or the map (as its context says, or as a refusal said: refused, the layer named), Close it and show (the click given first); off when that click was given once and the same thing still waits (failedKey: its GameClicks.Key), so it never loops.</summary>
		public static ShowOffer ForCharacter(bool connected, bool otherFolder, IGameShowContext context, ShowCharacter character, string refused = null, string failedKey = null)
		{
			string name = character.Name;
			string show = StudioText.Get("show_in_game.show");
			if (!connected)
			{
				return Off(show, StudioText.Get("show_in_game.no_game"));
			}
			if (otherFolder)
			{
				return Off(show, StudioText.Get("workbench.send.other_folder"));
			}
			switch (context.Place)
			{
				case GameState.Title:
					return Off(show, StudioText.Get("show_in_game.not.title", ("name", name)));
				case GameState.Atlas:
					if (!character.Hero)
					{
						return Off(show, StudioText.Get("show_in_game.not.enemy", ("name", name)));
					}
					ShowOffer roster = Closing(context, refused, failedKey, show, StudioText.Get("show_in_game.close_show"), ShowOfferKind.RosterHero, character.HeroId, name, (waiting, close) => StudioText.Get("show_in_game.hint.close_roster", ("waiting", waiting), ("close", close), ("name", name)));
					if (roster != null)
					{
						return roster;
					}
					if (context.Blocked)
					{
						return Off(show, StudioText.Get("show_in_game.not.blocked"));
					}
					return On(ShowOfferKind.RosterHero, show, character.HeroId, name, StudioText.Get("show_in_game.hint.roster", ("show", show), ("name", name)));
				case GameState.Map:
					if (!character.Hero)
					{
						return Off(show, StudioText.Get("show_in_game.not.enemy", ("name", name)));
					}
					if (!context.Party.Any(character.Is))
					{
						return Off(show, StudioText.Get("show_in_game.not.party", ("name", name)));
					}
					ShowOffer details = Closing(context, refused, failedKey, show, StudioText.Get("show_in_game.close_show"), ShowOfferKind.HeroDetails, character.HeroId, name, (waiting, close) => StudioText.Get("show_in_game.hint.close_details", ("waiting", waiting), ("close", close), ("name", name)));
					if (details != null)
					{
						return details;
					}
					return On(ShowOfferKind.HeroDetails, show, character.HeroId, name, StudioText.Get("show_in_game.hint.details", ("show", show), ("name", name)));
				case GameState.Fight:
					return InFight(context, character, show);
				case GameState.AfterFight:
					return Off(show, StudioText.Get("show_in_game.not.over", ("name", name)));
				case GameState.Other:
					return Off(show, StudioText.Get("show_in_game.not.other", ("name", name)));
				default:
					return Off(show, StudioText.Get("show_in_game.not.busy"));
			}
		}

		/// <summary>What Try in game offers for an ability: off with why while no game is connected, it is busy or the ability's character isn't saved yet (NotYet); in a test fight its caster doesn't have it in (lacking: the game said so), started before Where Try in game fights changed (changed) or started by Try in game for another ability (other: its name), a new test fight where the caster has it, on any turn; in a fight on the player's turn, with the unit whose turn it is able to use it, off while the game says it is cooling down (its turns left said), else aiming it at a unit it is meant for (then Cast, once aimed at aimedAt); in a test fight the caster stands in, off while the fight opens, another unit acts or the caster's turn is only under way (aimed on the caster's turn, never a new fight promised then); anywhere else a quick test fight where the character has it, on a map waiting for a click Close it and try (as ForCharacter's Close it and show: refused and failedKey alike).</summary>
		public static ShowOffer ForAbility(bool connected, IGameShowContext context, ShowAbility ability, string aimedAt = null, string refused = null, string failedKey = null, bool lacking = false, bool changed = false, string other = null)
		{
			string tryIt = StudioText.Get("show_in_game.try");
			if (!connected)
			{
				return Off(tryIt, StudioText.Get("show_in_game.try_no_game"));
			}
			if (ability.NotYet != null)
			{
				return Off(tryIt, ability.NotYet);
			}
			string caster = ability.CasterName;
			switch (context.Place)
			{
				case GameState.Fight:
					if ((lacking || changed || other != null) && context.TestFight && !context.FightOver)
					{
						string why = lacking ? StudioText.Get("show_in_game.try.fight_lacking", ("try", tryIt), ("caster", caster), ("ability", ability.Name)) : changed ? StudioText.Get("show_in_game.try.fight_changed", ("try", tryIt), ("caster", caster), ("ability", ability.Name)) : StudioText.Get("show_in_game.try.fight_other", ("try", tryIt), ("caster", caster), ("ability", ability.Name), ("other", other));
						return On(ShowOfferKind.QuickFight, tryIt, ability.Caster, caster, why);
					}
					ShowUnit turn = PlayersTurn(context, ability);
					if (turn == null)
					{
						ShowUnit mine = context.TestFight && !context.FightOver ? context.Units.FirstOrDefault(u => u.Side == FightSides.Player && u.Standing && ability.IsCaster(u.Def)) : null;
						if (mine != null && !context.Fighting)
						{
							return Off(tryIt, StudioText.Get("show_in_game.try.opening", ("caster", ability.NameOf(mine)), ("ability", ability.Name)));
						}
						ShowUnit now = mine == null ? null : context.Units.FirstOrDefault(u => u.Unit == context.TurnUnit);
						if (now != null && now != mine)
						{
							return Off(tryIt, StudioText.Get("show_in_game.try.waiting_turn", ("turn", ability.NameOf(now)), ("caster", ability.NameOf(mine)), ("ability", ability.Name)));
						}
						if (mine != null && (now == null || mine.Control == null || mine.Control == "player"))
						{
							return Off(tryIt, StudioText.Get("show_in_game.try.busy_turn", ("caster", ability.NameOf(mine)), ("ability", ability.Name)));
						}
						return On(ShowOfferKind.QuickFight, tryIt, ability.Caster, caster, StudioText.Get("show_in_game.try.fight_new", ("try", tryIt), ("caster", caster), ("ability", ability.Name)));
					}
					if (turn.Cooldowns.TryGetValue(ability.Id ?? "", out int cooling) && cooling > 0)
					{
						return Off(tryIt, StudioText.Plural("show_in_game.try.cooling", cooling, ("ability", ability.Name)));
					}
					ShowUnit aimed = aimedAt == null ? null : context.Units.FirstOrDefault(u => u.Unit == aimedAt && u.Standing);
					if (aimed != null)
					{
						string cast = StudioText.Get("show_in_game.cast");
						ShowOffer casting = On(ShowOfferKind.Cast, cast, aimed.Unit, ability.NameOf(aimed), StudioText.Get("show_in_game.done.aimed", ("target", ability.NameOf(aimed)), ("cast", cast)));
						casting.ByName = ability.NameOf(turn);
						return casting;
					}
					ShowUnit target = TargetFor(context, turn, ability.Target, ability);
					if (target == null)
					{
						ShowUnit far = TargetFor(context, turn, ability.Target);
						if (far != null && far != turn)
						{
							string unitName = ability.NameOf(turn);
							string reach = ReachWords(ability);
							return Off(tryIt, ability.Target == AbilityTarget.OneAlly || ability.Target == AbilityTarget.EveryAlly ? StudioText.Get("show_in_game.try.out_of_reach_ally", ("unit", unitName), ("ability", ability.Name), ("reach", reach)) : StudioText.Get("show_in_game.try.out_of_reach_enemy", ("unit", unitName), ("ability", ability.Name), ("reach", reach)));
						}
						return Off(tryIt, StudioText.Get("show_in_game.try.no_target"));
					}
					ShowOffer aiming = On(ShowOfferKind.Aim, tryIt, target.Unit, ability.NameOf(target), StudioText.Get("show_in_game.try.aim", ("unit", ability.NameOf(turn)), ("try", tryIt), ("ability", ability.Name), ("target", ability.NameOf(target))));
					aiming.ByName = ability.NameOf(turn);
					return aiming;
				case GameState.Map:
					ShowOffer closing = Closing(context, refused, failedKey, tryIt, StudioText.Get("show_in_game.close_try"), ShowOfferKind.QuickFight, ability.Caster, caster, (waiting, close) => StudioText.Get("show_in_game.try.close_fight", ("waiting", waiting), ("close", close), ("caster", caster), ("ability", ability.Name)));
					return closing ?? On(ShowOfferKind.QuickFight, tryIt, ability.Caster, caster, StudioText.Get("show_in_game.try.fight_map", ("try", tryIt), ("caster", caster), ("ability", ability.Name)));
				case GameState.Title:
				case GameState.Atlas:
				case GameState.AfterFight:
				case GameState.Other:
					return On(ShowOfferKind.QuickFight, tryIt, ability.Caster, caster, StudioText.Get("show_in_game.try.fight", ("try", tryIt), ("caster", caster), ("ability", ability.Name)));
				default:
					return Off(tryIt, StudioText.Get("show_in_game.not.busy"));
			}
		}

		/// <summary>Whether, in a test fight going on, the caster's unit there has no such ability, so the game would refuse it: Try in game then offers the new test fight at once, not after the game's refusal. A game that lists every skill of its units (ShowUnit.SkillsTold) says so; with an older game, only when Try in game didn't start the fight for this ability (startedForIt) and neither the context (its cooldowns) nor the unit's definition in the content names it (an ability new to it, which only a test fight Try in game starts gives it).</summary>
		public static bool Lacks(IGameShowContext context, ShowAbility ability, bool startedForIt)
		{
			if (ability == null || !context.TestFight || context.FightOver)
			{
				return false;
			}
			ShowUnit mine = context.Units.FirstOrDefault(u => u.Side == FightSides.Player && u.Standing && ability.IsCaster(u.Def));
			if (mine == null)
			{
				return false;
			}
			if (mine.SkillsTold)
			{
				return !mine.Abilities.Contains(ability.Id);
			}
			return !startedForIt && ability.DefinitionHas != null && !mine.Abilities.Contains(ability.Id) && !ability.DefinitionHas(mine.Def);
		}

		/// <summary>An ability's reach in words ("1 hex", "4 hexes", "2 to 4 hexes").</summary>
		public static string ReachWords(ShowAbility ability)
		{
			int most = Math.Max(0, (int)Math.Round(ability.Reach));
			int least = Math.Max(0, (int)Math.Round(ability.MinReach));
			return least > 1 && least < most ? StudioText.Get("show_in_game.try.reach_between", ("least", least), ("most", most)) : StudioText.Plural("show_in_game.try.reach", most);
		}

		/// <summary>The unit whose turn it is when it is the player's (the player's side, the player controlling it, input taken) and it can use the ability (the character trying it, at any of its levels, or a unit the context says has it); else null.</summary>
		public static ShowUnit PlayersTurn(IGameShowContext context, ShowAbility ability)
		{
			if (context.TurnUnit == null || context.Input == false)
			{
				return null;
			}
			ShowUnit turn = context.Units.FirstOrDefault(u => u.Unit == context.TurnUnit);
			if (turn == null || turn.Side != "player" || (turn.Control != null && turn.Control != "player"))
			{
				return null;
			}
			return ability.IsCaster(turn.Def) || turn.Abilities.Contains(ability.Id) ? turn : null;
		}

		/// <summary>The unit an ability is aimed at by the unit whose turn it is: itself for one used on its user, the nearest other standing ally (else itself) for one used on allies, else the nearest standing enemy (the first listed when the context gives no hexes); with the ability given (reach), only a unit within its reach (ShowAbility.Reaches), so null when none is.</summary>
		public static ShowUnit TargetFor(IGameShowContext context, ShowUnit turn, AbilityTarget target, ShowAbility reach = null)
		{
			Func<ShowUnit, bool> within = u => reach == null || reach.Reaches(u.DistanceTo(turn));
			switch (target)
			{
				case AbilityTarget.Itself:
					return turn;
				case AbilityTarget.OneAlly:
				case AbilityTarget.EveryAlly:
					return context.Units.Where(u => u != turn && u.Side == turn.Side && u.Standing && within(u)).OrderBy(u => u.DistanceTo(turn)).FirstOrDefault() ?? (within(turn) ? turn : null);
				default:
					return context.Units.Where(u => u.Side == "enemy" && u.Standing && within(u)).OrderBy(u => u.DistanceTo(turn)).FirstOrDefault();
			}
		}

		/// <summary>Does what Show in game offers for a character (show in the roster, the hero's or unit's details, or a swap; for Close it and show the click the game waits for given first, then that asked once); done gets whether the game did it and what happened in words; waitsFor (may be null) the layer a waitsForClick refusal named, before done.</summary>
		public static void DoCharacter(GameLink link, ShowOffer offer, ShowCharacter character, Action<bool, string> done, Action<string> waitsFor = null)
		{
			if (offer.CloseFirst)
			{
				CloseThen(link, () => DoCharacter(link, offer.Plain(), character, done, waitsFor), done, false);
				return;
			}
			switch (offer.Kind)
			{
				case ShowOfferKind.RosterHero:
					link.Show(ShowWhat.RosterHero, offer.Target, answer => Said(answer, waitsFor, done, answer.Ok ? StudioText.Get("show_in_game.done.roster", ("name", character.Name)) : StudioText.Get("show_in_game.cant_show", ("why", WhyNot(link, answer, waitsFor)))), character.Name);
					break;
				case ShowOfferKind.HeroDetails:
				case ShowOfferKind.UnitDetails:
					link.Show(offer.Kind == ShowOfferKind.HeroDetails ? ShowWhat.HeroDetails : ShowWhat.UnitDetails, offer.Target, answer => Said(answer, waitsFor, done, answer.Ok ? StudioText.Get("show_in_game.done.details", ("name", character.Name)) : StudioText.Get("show_in_game.cant_show", ("why", WhyNot(link, answer, waitsFor)))), character.Name);
					break;
				case ShowOfferKind.SwapIn:
					string turn = link.Context.Chosen?.TurnUnit;
					link.Swap(offer.Target, null, reply =>
					{
						ShowAnswer answer = ShowAnswer.From(reply, character.Name);
						string outName = GameNames.Unit(reply["out"].Value, null) ?? reply["out"].Value;
						done(answer.Ok, !answer.Ok ? StudioText.Get("show_in_game.cant_swap", ("why", answer.Why)) : GameLink.EndedTurn(reply.Json, turn) ? StudioText.Get("show_in_game.done.swapped_turn", ("name", character.Name), ("out", outName)) : StudioText.Get("show_in_game.done.swapped", ("name", character.Name), ("out", outName)));
					});
					break;
				default:
					done(false, offer.Note);
					break;
			}
		}

		/// <summary>Does what Try in game offers for an ability (the game already reading it as it is now: ShowInGameButton's ready step): aims it, casts it, or starts a quick test fight where the character has it (the Play test's playtest call, starting quickly when the settings say so; as its first pick, or as it is when it already has it; a game without playtest starting a plain test fight of the character instead, said so; for Close it and try the click the game waits for given first, then that asked once); done gets whether the game did it and what happened in words; waitsFor (may be null) the layer a waitsForClick refusal named, before done; refused (may be null) the game's refusal of an aim or a cast (None when it did it), before done.</summary>
		public static void DoAbility(GameLink link, ShowOffer offer, ShowAbility ability, Action<bool, string> done, Action<string> waitsFor = null, Action<ShowRefusal> refused = null)
		{
			if (offer.CloseFirst)
			{
				CloseThen(link, () => DoAbility(link, offer.Plain(), ability, done, waitsFor, refused), done, true);
				return;
			}
			switch (offer.Kind)
			{
				case ShowOfferKind.Aim:
					link.AimAtUnit(ability.Id, offer.Target, false, answer =>
					{
						refused?.Invoke(answer.Refusal);
						done(answer.Ok, answer.Ok ? Aimed(answer, offer) : StudioText.Get("show_in_game.cant_aim", ("why", answer.Why)));
					}, ability.Name, offer.ByName);
					break;
				case ShowOfferKind.Cast:
					link.AimAtUnit(ability.Id, offer.Target, true, answer =>
					{
						refused?.Invoke(answer.Refusal);
						done(answer.Ok, answer.Ok ? StudioText.Get("show_in_game.done.cast", ("target", offer.TargetName)) : StudioText.Get("show_in_game.cant_cast", ("why", answer.Why)));
					}, ability.Name, offer.ByName);
					break;
				case ShowOfferKind.QuickFight:
					PlayTestRequest request = GameShowRequests.QuickFight(ability, TryInGameFight.Encounter, true).QuickAsSet();
					link.PlayTest(request, first =>
					{
						ShowAnswer answer = ShowAnswer.From(first.Reply, ability.CasterName, ability.Name);
						if (answer.Refusal == ShowRefusal.UnknownRequest)
						{
							PlainFight(link, ability, done);
							return;
						}
						if (answer.Refusal == ShowRefusal.AlreadyHas)
						{
							link.PlayTest(GameShowRequests.QuickFight(ability, TryInGameFight.Encounter, false).QuickAsSet(), again => Tested(link, ShowAnswer.From(again.Reply, ability.CasterName, ability.Name), ability, done, waitsFor));
							return;
						}
						Tested(link, answer, ability, done, waitsFor);
					});
					break;
				default:
					done(false, offer.Note);
					break;
			}
		}

		/// <summary>An aim's answer in words: at what, with the chance to hit the game gave (a fraction or a percentage; none when it has none), and how to cast it.</summary>
		private static string Aimed(ShowAnswer answer, ShowOffer offer)
		{
			string cast = StudioText.Get("show_in_game.cast");
			double chance = answer.Reply.Json.HasKey("chance") ? answer.Reply["chance"].AsDouble : -1;
			if (chance < 0)
			{
				return StudioText.Get("show_in_game.done.aimed", ("target", offer.TargetName), ("cast", cast));
			}
			int percent = (int)Math.Round(chance <= 1 ? chance * 100 : chance);
			return StudioText.Get("show_in_game.done.aimed_chance", ("target", offer.TargetName), ("chance", percent), ("cast", cast));
		}

		/// <summary>A quick test fight's answer in words; started with the party asked to start hurt (TryInGameFight.Hurt), its units on the player's side set to half health once the fight begins (Hurt); once started, the settings it was started with kept (TryInGameFight.Began).</summary>
		private static void Tested(GameLink link, ShowAnswer answer, ShowAbility ability, Action<bool, string> done, Action<string> waitsFor)
		{
			string words = answer.Ok ? StudioText.Get("show_in_game.done.test_fight", ("caster", ability.CasterName), ("ability", ability.Name)) : StudioText.Get("show_in_game.cant_test", ("why", answer.Why));
			if (answer.Ok)
			{
				TryInGameFight.Began = (TryInGameFight.Encounter, TryInGameFight.Hurt, link.FightNumber, ability.Id, ability.Name);
			}
			if (answer.Ok && TryInGameFight.Hurt)
			{
				words = StudioText.Get("show_in_game.try.hurting", ("done", words));
				Hurt(link);
			}
			Said(answer, waitsFor, done, words);
		}

		/// <summary>How long the party waits to be hurt for the fight to begin (its opening can be long), in seconds.</summary>
		public const float HurtWaitSeconds = 120f;

		/// <summary>Once the test fight's fight proper begins (at most HurtWaitSeconds), each standing unit on the player's side is set to half its health (at least 1), as the Game panel's unit controls set it.</summary>
		public static void Hurt(GameLink link)
		{
			int fight = link.FightNumber;
			link.When(() => !link.Connected || link.FightNumber > fight + 1 || (link.Context.Fight != null && link.Context.Fight.TestFight && link.Context.Fight.Fighting == true && !link.Context.Fight.Over && link.Context.Fight.Units.Any(u => u.Ally && !u.Defeated)), HurtWaitSeconds, held =>
			{
				FightContext now = link.Connected ? link.Context.Fight : null;
				if (!held || now == null || !now.TestFight || now.Fighting != true || link.FightNumber > fight + 1)
				{
					return;
				}
				foreach (FightUnit unit in now.Units.Where(u => u.Ally && !u.Defeated && u.HealthMax > 1))
				{
					link.SetUnitHealth(unit.Unit, Math.Max(1, unit.HealthMax / 2), reply => { });
				}
			});
		}

		/// <summary>An answer said: the layer a waitsForClick refusal named told first (waitsFor, when given), then done with the words.</summary>
		private static void Said(ShowAnswer answer, Action<string> waitsFor, Action<bool, string> done, string words)
		{
			string waiting = answer.Ok ? null : GameClicks.RefusedFor(answer.Reply);
			if (waiting != null)
			{
				waitsFor?.Invoke(waiting);
			}
			done(answer.Ok, words);
		}

		/// <summary>How long Close it and show waits, after the click, for the game to settle (the map to wait for the player again, or the next thing to wait for a click), in seconds; past it the request is asked anyway.</summary>
		public static float SettleSeconds = 15f;

		/// <summary>How long Close it and show waits, after a click the game took, for what it clicked to go, in seconds; past it, with the same thing still waiting, a book (whose next page can keep the node it was on) is clicked again, anything else asked anyway, its answer saying so.</summary>
		public static float StillSeconds = 1f;

		/// <summary>The most clicks Close it and show gives one after another (a book's pages, a comic after a book) before it asks.</summary>
		public const int MostClicks = 8;

		/// <summary>Gives the click the game waits for (Click through), waits for the game to settle after it (Settled, at most SettleSeconds: the map goes on after a book before it takes anything, and a book shows its next page a moment after the click; at once only when the game had nothing to skip and the same thing still waits, which the request's answer then says), clicks again while the next thing waiting is one Click through closes (a book's next page, also when it keeps the node it was on: the game holds the click until the page can take it; a comic after a book; at most MostClicks), then does then. A game that clicks a book through to its end itself (its answer says through) is waited for until the book is gone (SettledThrough), not clicked again. When the game didn't take the click (nothing waiting is no problem), done gets why and then isn't done; a book that asks to choose a reply stops it, done saying to pick one (that it couldn't try it, when trying, else show it).</summary>
		private static void CloseThen(GameLink link, Action then, Action<bool, string> done, bool trying, int clicks = MostClicks)
		{
			string clicked = link.Context.Waiting == null ? null : GameClicks.Key(link.Context.Waiting);
			link.ClickThrough(reply =>
			{
				GameRefusal refusal = GameRefusal.Of(reply);
				if (refusal != null && !(refusal.FromGame && refusal.Code == NothingToSkip))
				{
					done(false, StudioText.Get("show_in_game.cant_close", ("why", reply.Why)));
					return;
				}
				GameLayer still = link.Context.Waiting;
				if (refusal != null && still != null && GameClicks.Key(still) == clicked)
				{
					then();
					return;
				}
				bool through = reply.Ok && reply["through"].AsBool;
				bool page = refusal == null && reply["skipped"].Value == GameClicks.Dialog;
				string book = through ? GameState.Text(reply["dialog"]) : null;
				System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew();
				link.When(() => through ? SettledThrough(link, book) : Settled(link, clicked) || (clicked != null && since.Elapsed.TotalSeconds > StillSeconds && GameClicks.Key(link.Context.Waiting) == clicked), SettleSeconds, held =>
				{
					GameLayer next = link.Connected ? link.Context.Waiting : null;
					if (next != null && GameClicks.NeedsReply(next))
					{
						string why = StudioText.Get("show_in_game.not.reply", ("waiting", GameClicks.Words(link.Context, next)));
						done(false, trying ? StudioText.Get("show_in_game.cant_try", ("why", why)) : StudioText.Get("show_in_game.cant_show", ("why", why)));
						return;
					}
					if (!through && next != null && GameClicks.CanClickThrough(next) && clicks > 1 && (GameClicks.Key(next) != clicked || (page && next.Kind == GameLayerKinds.Dialog)))
					{
						CloseThen(link, then, done, trying, clicks - 1);
						return;
					}
					then();
				});
			});
		}

		/// <summary>Whether the game has settled after clicking a book (its dialog id) through itself: no longer changing scenes, and that book no longer waiting for a click (closed, or asking to choose a reply), then as Settled with nothing clicked; true when the game went.</summary>
		public static bool SettledThrough(GameLink link, string book)
		{
			if (link == null || !link.Connected)
			{
				return true;
			}
			GameLayer waiting = link.Context.Waiting;
			if (waiting != null && waiting.Kind == GameLayerKinds.Dialog && (book == null || waiting.Dialog == book) && !GameClicks.NeedsReply(waiting))
			{
				return false;
			}
			return Settled(link, null);
		}

		/// <summary>Whether the game has settled after a click given (what was clicked: its GameClicks.Key): no longer changing scenes, and on the map waiting for the player again, or something else waiting for a click now (the next book), which the request's answer then says; true when the game went.</summary>
		public static bool Settled(GameLink link, string clicked)
		{
			if (link == null || !link.Connected)
			{
				return true;
			}
			GameContext context = link.Context;
			if (context.Place == null || context.Place == GameState.Busy)
			{
				return false;
			}
			GameLayer waiting = context.Waiting;
			if (waiting != null)
			{
				return GameClicks.Key(waiting) != clicked;
			}
			return context.Place != GameState.Map || context.Map == null || context.Map.Waiting;
		}

		/// <summary>Why a show wasn't done, in words: the game's reason, except a busy game while something waits for a click (a book after a book): then that it waits, and that Close it and show clicks it through (told to waitsFor, so the button offers it).</summary>
		private static string WhyNot(GameLink link, ShowAnswer answer, Action<string> waitsFor)
		{
			GameLayer waiting = link?.Context.Waiting;
			if (answer.Refusal != ShowRefusal.Busy || waiting == null || !GameClicks.CanClickThrough(waiting))
			{
				return answer.Why;
			}
			waitsFor?.Invoke(GameClicks.KindOf(waiting));
			return StudioText.Get("show_in_game.why.waits_again", ("waiting", GameClicks.Words(link.Context, waiting)), ("close", StudioText.Get("show_in_game.close_show")));
		}

		/// <summary>cinematic skip's refusal when nothing waits for a click.</summary>
		private const string NothingToSkip = "nothingToSkip";

		/// <summary>Close it and show (or try) while the game waits for a click Click through gives (as its context says, else as a refusal named it: refused), off when that click was given once and the same thing still waits (failedKey), when a book asks to choose a reply, or on the player's own profile (where the game takes only the player's clicks); null when nothing waits.</summary>
		private static ShowOffer Closing(IGameShowContext context, string refused, string failedKey, string plainLabel, string label, ShowOfferKind kind, string target, string targetName, Func<string, string, string> note)
		{
			ShowWaiting waiting = context.Waiting;
			if (waiting != null && !waiting.Closable)
			{
				return Off(plainLabel, StudioText.Get("show_in_game.not.reply", ("waiting", waiting.Words)));
			}
			if (waiting != null && context.OwnProfile)
			{
				return Off(plainLabel, StudioText.Get("show_in_game.not.own_profile", ("waiting", waiting.Words)));
			}
			if (waiting != null && failedKey != null && waiting.Key == failedKey)
			{
				return Off(plainLabel, StudioText.Get("show_in_game.not.still_waiting", ("waiting", waiting.Words), ("click", StudioText.Get("game.wait.click_through"))));
			}
			string words = waiting?.Words ?? (refused != null && GameClicks.Closable(refused) ? GameClicks.Words(refused) : null);
			if (words == null)
			{
				return null;
			}
			ShowOffer offer = On(kind, label, target, targetName, note(words, label));
			offer.CloseFirst = true;
			return offer;
		}

		/// <summary>A test fight of the character alone (fight), for a game that doesn't know playtest: it has the ability only if it is one of its own.</summary>
		private static void PlainFight(GameLink link, ShowAbility ability, Action<bool, string> done)
		{
			link.Fight(GameShowRequests.QuickEncounter, new[] { ability.Caster }, reply =>
			{
				ShowAnswer answer = ShowAnswer.From(reply, ability.CasterName, ability.Name);
				done(answer.Ok, answer.Ok ? StudioText.Get("show_in_game.done.fight_only", ("caster", ability.CasterName), ("ability", ability.Name)) : StudioText.Get("show_in_game.cant_test", ("why", answer.Why)));
			});
		}

		/// <summary>In a fight: the character's unit's details when it is in the fight (its unit id when the units aren't known), else a swap into a test fight whose fight proper has begun.</summary>
		private static ShowOffer InFight(IGameShowContext context, ShowCharacter character, string show)
		{
			string name = character.Name;
			ShowUnit unit = context.Units.Where(u => character.Is(u.Def)).OrderBy(u => u.Def == character.UnitId ? 0 : 1).FirstOrDefault();
			if (unit != null)
			{
				return On(ShowOfferKind.UnitDetails, show, unit.Unit, name, StudioText.Get("show_in_game.hint.unit", ("show", show), ("name", name)));
			}
			string member = context.Units.Count == 0 ? context.Party.FirstOrDefault(character.Is) : null;
			if (member != null)
			{
				return On(ShowOfferKind.UnitDetails, show, member, name, StudioText.Get("show_in_game.hint.unit", ("show", show), ("name", name)));
			}
			string swap = StudioText.Get("show_in_game.swap");
			if (!context.TestFight)
			{
				return Off(swap, StudioText.Get("show_in_game.not.test_fight", ("name", name)));
			}
			if (!context.Fighting)
			{
				return Off(swap, StudioText.Get("show_in_game.not.begun", ("name", name)));
			}
			return On(ShowOfferKind.SwapIn, swap, character.UnitId, name, StudioText.Get("show_in_game.hint.swap", ("swap", swap), ("name", name)));
		}

		/// <summary>An offer that works.</summary>
		private static ShowOffer On(ShowOfferKind kind, string label, string target, string targetName, string note = null)
		{
			return new ShowOffer { Kind = kind, Label = label, Target = target, TargetName = targetName, Note = note };
		}

		/// <summary>An offer that doesn't, saying why.</summary>
		private static ShowOffer Off(string label, string why)
		{
			return new ShowOffer { Kind = ShowOfferKind.None, Label = label, Note = why };
		}

		/// <summary>An offer greyed with why under it, its label kept (the game older than the mod needs: GameApiCheck).</summary>
		public static ShowOffer Refused(string label, string why)
		{
			return Off(label, why);
		}
	}
}
