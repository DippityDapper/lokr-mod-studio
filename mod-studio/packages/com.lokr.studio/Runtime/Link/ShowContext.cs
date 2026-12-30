using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What Show in game and Try in game need to know of where the game is (a small part of the link's context event): the place, the roster's hero, the party, the hero whose details are open, the fight's units, whose turn it is and the ability being aimed.</summary>
	public interface IGameShowContext
	{
		/// <summary>Where the game is (GameState's places), or null while it hasn't said.</summary>
		string Place { get; }

		/// <summary>On the atlas: the hero the roster shows, or null.</summary>
		string RosterHero { get; }

		/// <summary>The party: hero ids on the atlas and the map (unit ids when only the state is known), unit ids in a fight.</summary>
		IReadOnlyList<string> Party { get; }

		/// <summary>On the map: the hero whose details are open, or null.</summary>
		string HeroDetails { get; }

		/// <summary>In a fight: whether it is a test fight started by Mod Studio.</summary>
		bool TestFight { get; }

		/// <summary>In a fight: whether the fight proper has begun.</summary>
		bool Fighting { get; }

		/// <summary>In a fight: whether its end is decided (won, lost or left), its result still shown.</summary>
		bool FightOver { get; }

		/// <summary>In a fight: its units (none when not known).</summary>
		IReadOnlyList<ShowUnit> Units { get; }

		/// <summary>In a fight: the runtime id of the unit whose turn it is, or null when not known.</summary>
		string TurnUnit { get; }

		/// <summary>In a fight: whether the game takes the player's input now (null when not known).</summary>
		bool? Input { get; }

		/// <summary>In a fight: the ability being aimed, or null.</summary>
		string AimingAbility { get; }

		/// <summary>Whether the game shows something over its screen that waits for the player and that Click through can't close (a message; an older game's unlock reveal, comic or cutscene), so nothing can be shown until it is closed in the game.</summary>
		bool Blocked { get; }

		/// <summary>What waits for the player's click over the game's screen (the unlock reveal, a book, a comic, a fight's continue), or null.</summary>
		ShowWaiting Waiting { get; }

		/// <summary>Whether the game is on the player's own profile, where it takes only the player's own clicks (Click through, and so Close it and show, work on a test profile only).</summary>
		bool OwnProfile { get; }
	}

	/// <summary>What waits for the player's click in the game, as Show in game and Try in game read it: its kind (GameClicks: unlock, dialog, comic, cinematic), its words, the key telling the same one again, and whether Click through (cinematic skip) closes it.</summary>
	public sealed class ShowWaiting
	{
		/// <summary>Its kind (GameClicks).</summary>
		public string Kind;

		/// <summary>It in words ("a new unlock is waiting for a click").</summary>
		public string Words;

		/// <summary>The same layer waiting tells by this (GameClicks.Key).</summary>
		public string Key;

		/// <summary>Whether Click through closes it (not a book asking to choose a reply).</summary>
		public bool Closable;

		/// <summary>What a context's layer waiting for a click is, or null for none.</summary>
		public static ShowWaiting Of(GameContext context, GameLayer layer)
		{
			return layer == null ? null : new ShowWaiting { Kind = GameClicks.KindOf(layer), Words = GameClicks.Words(context, layer), Key = GameClicks.Key(layer), Closable = GameClicks.CanClickThrough(layer) };
		}
	}

	/// <summary>One unit of a fight, as the context tells it: its runtime id, unit id, name, side, who controls it, its health, whether it is dead and the abilities the context names for it (every skill it has, or an older game's those cooling down).</summary>
	public sealed class ShowUnit
	{
		/// <summary>Its runtime id in the fight.</summary>
		public string Unit;

		/// <summary>Its unit id (the game's or a mod's).</summary>
		public string Def;

		/// <summary>Its name as the game gave it (a text key or a name), or null.</summary>
		public string Name;

		/// <summary>Its side: player, enemy or neutral.</summary>
		public string Side;

		/// <summary>Who controls it: player, ai or passive (null when not told).</summary>
		public string Control;

		/// <summary>Its health, or null when not told.</summary>
		public double? Health;

		/// <summary>The abilities the context says it has: every skill it has (SkillsTold), else only those cooling down (an older game's cooldowns' keys).</summary>
		public IReadOnlyCollection<string> Abilities = new string[0];

		/// <summary>Whether the game told every skill it has (a game from 2026-12-25 on), so Abilities is all it has.</summary>
		public bool SkillsTold;

		/// <summary>The turns left before each of its abilities can be used again, by ability id (only those cooling down): its skills' cooldowns when the game told them, else an older game's cooldowns.</summary>
		public IReadOnlyDictionary<string, int> Cooldowns = new Dictionary<string, int>();

		/// <summary>Whether the context says it is dead.</summary>
		public bool Dead;

		/// <summary>Its hex, [q, r] of the room, or null when not told.</summary>
		public int[] Hex;

		/// <summary>How many hexes from another unit (axial [q, r]), or int.MaxValue when either hex isn't told.</summary>
		public int DistanceTo(ShowUnit other)
		{
			if (Hex == null || other?.Hex == null)
			{
				return int.MaxValue;
			}
			int q = Hex[0] - other.Hex[0];
			int r = Hex[1] - other.Hex[1];
			return (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2;
		}

		/// <summary>Whether it still stands (not dead, its health above 0 or not told).</summary>
		public bool Standing => !Dead && (Health == null || Health > 0);

		/// <summary>Its name for Mod Studio's words: the game's name unless that is a text key (capitals, digits and _, or one with lower case letters too such as UNIT_DeadlySpikes_NAME_: GameNames.IsTextKey), else its unit id.</summary>
		public string Shown => !string.IsNullOrEmpty(Name) && Name.Any(char.IsLower) && !GameNames.IsTextKey(Name) ? Name : Def ?? Unit;
	}

	/// <summary>The game's context as Show in game reads it, made from the link's context models (Of a GameContext, as GameLink.Context keeps them), from a context event (Parse) or from an older game's state alone (Of a GameState); never changed once made.</summary>
	public sealed class ShowContext : IGameShowContext
	{
		/// <summary>No game: nothing known.</summary>
		public static readonly ShowContext None = new ShowContext();

		/// <summary>Where the game is, or null.</summary>
		public string Place { get; private set; }

		/// <summary>On the atlas: the roster's hero, or null.</summary>
		public string RosterHero { get; private set; }

		/// <summary>The party's ids.</summary>
		public IReadOnlyList<string> Party { get; private set; } = new string[0];

		/// <summary>On the map: the hero whose details are open, or null.</summary>
		public string HeroDetails { get; private set; }

		/// <summary>In a fight: whether it is a test fight.</summary>
		public bool TestFight { get; private set; }

		/// <summary>In a fight: whether the fight proper has begun.</summary>
		public bool Fighting { get; private set; }

		/// <summary>In a fight: whether its end is decided.</summary>
		public bool FightOver { get; private set; }

		/// <summary>In a fight: its units.</summary>
		public IReadOnlyList<ShowUnit> Units { get; private set; } = new ShowUnit[0];

		/// <summary>In a fight: whose turn it is (a runtime id), or null.</summary>
		public string TurnUnit { get; private set; }

		/// <summary>In a fight: whether the game takes input now, or null.</summary>
		public bool? Input { get; private set; }

		/// <summary>In a fight: the ability being aimed, or null.</summary>
		public string AimingAbility { get; private set; }

		/// <summary>Whether something waiting for the player covers the game's screen that Click through can't close.</summary>
		public bool Blocked { get; private set; }

		/// <summary>What waits for the player's click, or null.</summary>
		public ShowWaiting Waiting { get; private set; }

		/// <summary>Whether the game is on the player's own profile.</summary>
		public bool OwnProfile { get; private set; }

		/// <summary>The game's window class of an unlock's reveal (the atlas shows one for each new unlock, until clicked).</summary>
		public const string UnlockReveal = "UIUnlockReward";

		/// <summary>The context today's state event gives: the place, the party, a test fight and whether its fight proper has begun.</summary>
		public static ShowContext Of(GameState state)
		{
			if (state == null)
			{
				return None;
			}
			return new ShowContext
			{
				Place = state.Place,
				Party = state.Party,
				TestFight = state.TestFight,
				Fighting = state.Fighting
			};
		}

		/// <summary>The context a context event gives, read as the link reads it (GameContext.From, then Of), with what the state event said kept for what it doesn't say.</summary>
		public static ShowContext Parse(JSONNode context, GameState state = null)
		{
			return Of(context != null && context.IsObject ? GameContext.From(context) : null, state);
		}

		/// <summary>The context the link's context models give (GameLink.Context: its place; the atlas's roster hero and party, the map's hero details and the run's party, the fight's turn, aim, input, units and test fight), with what the state event said kept for what they don't say (an older game's context made from its state says only that).</summary>
		public static ShowContext Of(GameContext context, GameState state)
		{
			ShowContext read = Of(state);
			if (read == None)
			{
				read = new ShowContext();
			}
			if (context == null || context == GameContext.None || context.FromOldState)
			{
				read.Place = context?.Place ?? read.Place;
				return read;
			}
			read.Place = context.Place ?? read.Place;
			read.OwnProfile = context.Profile != null && context.Profile.Kind == ProfileContext.GameKind;
			read.Waiting = ShowWaiting.Of(context, context.Waiting);
			read.Blocked = (read.Waiting == null || !read.Waiting.Closable) && (context.HasWindow(UnlockReveal) || context.Has(GameLayerKinds.Modal) || context.Has(GameLayerKinds.Comic) || context.Has(GameLayerKinds.Cinematic));
			read.RosterHero = context.Atlas?.RosterHero?.Id;
			read.HeroDetails = context.Map?.HeroDetails?.Id;
			FightSelection chosen = context.Chosen;
			read.TurnUnit = chosen?.TurnUnit;
			read.AimingAbility = chosen?.AimAbility;
			read.Input = chosen != null && chosen.InputTold ? chosen.Input : (bool?)null;
			FightContext fight = context.Fight;
			read.Units = fight == null ? (IReadOnlyList<ShowUnit>)new ShowUnit[0] : fight.Units.Where(u => u.Unit != null).Select(UnitOf).ToList();
			if (fight != null)
			{
				read.TestFight = fight.TestFight;
				read.FightOver = fight.Over;
				if (fight.Fighting.HasValue)
				{
					read.Fighting = fight.Fighting.Value;
				}
				else if (read.Place == GameState.Fight && (read.TurnUnit != null || fight.Round > 0))
				{
					read.Fighting = true;
				}
			}
			IReadOnlyList<string> party = PartyOf(context, read.Units);
			if (party.Count > 0)
			{
				read.Party = party;
			}
			return read;
		}

		/// <summary>The party the context names where the game is: the atlas's, the run's heroes on the map, the player's units' ids in a fight.</summary>
		private static IReadOnlyList<string> PartyOf(GameContext context, IReadOnlyList<ShowUnit> units)
		{
			switch (context.Place)
			{
				case GameState.Atlas:
					return context.Atlas == null ? (IReadOnlyList<string>)new string[0] : context.Atlas.Party.Select(h => h.Id).ToList();
				case GameState.Map:
					return context.Run == null ? (IReadOnlyList<string>)new string[0] : context.Run.Party.Where(h => h.Hero != null).Select(h => h.Hero.Id).ToList();
				case GameState.Fight:
					return units.Where(u => u.Side == FightSides.Player && u.Def != null).Select(u => u.Def).ToList();
				default:
					return new string[0];
			}
		}

		/// <summary>A fight's unit as the context models tell it.</summary>
		private static ShowUnit UnitOf(FightUnit unit)
		{
			return new ShowUnit
			{
				Unit = unit.Unit,
				Def = unit.Def,
				Name = unit.Name,
				Side = unit.Side,
				Control = unit.Control,
				Health = unit.HealthTold ? unit.Health : (double?)null,
				Dead = unit.Dead,
				Hex = unit.Hex,
				Abilities = unit.SkillsTold ? unit.Skills.Select(k => k.Ability).Concat(unit.Cooldowns.Keys).Distinct().ToList() : unit.Cooldowns.Keys.ToList(),
				SkillsTold = unit.SkillsTold,
				Cooldowns = CoolingDown(unit)
			};
		}

		/// <summary>The turns left before each of a unit's abilities can be used again (only those over 0): its skills' cooldowns when the game told them, else its cooldowns as an older game sends them.</summary>
		public static Dictionary<string, int> CoolingDown(FightUnit unit)
		{
			Dictionary<string, int> left = new Dictionary<string, int>(StringComparer.Ordinal);
			if (unit == null)
			{
				return left;
			}
			if (unit.SkillsTold)
			{
				foreach (FightSkill skill in unit.Skills)
				{
					if (skill != null && !string.IsNullOrEmpty(skill.Ability) && skill.Cooldown > 0)
					{
						left[skill.Ability] = skill.Cooldown;
					}
				}
				return left;
			}
			foreach (KeyValuePair<string, int> cooldown in unit.Cooldowns)
			{
				if (cooldown.Value > 0)
				{
					left[cooldown.Key] = cooldown.Value;
				}
			}
			return left;
		}
	}
}
