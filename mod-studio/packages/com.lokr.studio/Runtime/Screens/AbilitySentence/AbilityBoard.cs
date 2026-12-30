using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;

namespace Lokr.Studio
{
	/// <summary>The little fight an ability is tried in, set up like a fight's start (StageSetup, edited on the stage): to start, the caster on its hex and three of the game's orc warriors in front of it (one next to it, two further); a game hero beside it while the ability is for allies and its side has no one else; the caster's side starting hurt when the ability heals (so its healing shows); what the ability is aimed at (a unit, the caster itself, or a hex), following a unit when it moves; each unit's name as the screen says it (numbered when more than one has a name); it makes the Rules module's requests.</summary>
	public sealed class AbilityBoard
	{
		/// <summary>The game's common orc enemy, the units abilities are tried on.</summary>
		public const string Orc = "OrcWarrior";

		/// <summary>The caster's hex at the start.</summary>
		public static readonly BoardHex CasterHex = new BoardHex(4, 4);

		/// <summary>The orcs' hexes at the start: next to the caster, and two further away on the rows above and below it.</summary>
		public static readonly BoardHex[] EnemyHexes = { new BoardHex(5, 4), new BoardHex(7, 3), new BoardHex(7, 5) };

		/// <summary>The ally's hex, next to the caster on the other side (when free).</summary>
		public static readonly BoardHex AllyHex = new BoardHex(3, 4);

		/// <summary>The empty hex a dash is aimed at first (when free).</summary>
		public static readonly BoardHex DashHex = new BoardHex(6, 4);

		/// <summary>How much of their health the caster and its allies have lost before a healing ability is cast, so the healing shows.</summary>
		public const float HurtForHealing = 0.75f;

		private readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly string casterName;

		private SetupUnit aimedUnit;

		private BoardHex aimedHex = EnemyHexes[0];

		private SetupUnit autoAlly;

		private Dictionary<SetupUnit, string> names;

		private int namesVersion = -1;

		/// <summary>A board of this caster, the ally a hero for allies' abilities; names give the caster's, the orc's and the ally's as the game writes them (other units are named by GameName).</summary>
		public AbilityBoard(string caster, string casterName, string orcName, string ally, string allyName)
		{
			Caster = caster;
			AllyUnit = ally;
			this.casterName = casterName ?? caster;
			known[Orc] = orcName ?? Orc;
			if (ally != null)
			{
				known[ally] = allyName ?? ally;
			}
			Setup = StartSetup();
			aimedUnit = Setup.Enemies.FirstOrDefault();
		}

		/// <summary>The caster's unit id.</summary>
		public string Caster { get; }

		/// <summary>The hero put beside the caster for allies' abilities (null: none known).</summary>
		public string AllyUnit { get; }

		/// <summary>The units on the board, as the modder sets them up.</summary>
		public StageSetup Setup { get; private set; }

		/// <summary>A unit's name as the game or its mod writes it (the orc's and the ally's are known; null: its id).</summary>
		public Func<string, string> GameName;

		/// <summary>Where the caster stands now.</summary>
		public BoardHex CasterAt => Setup.Caster.hex;

		/// <summary>Whether an ally stands on the board now.</summary>
		public bool AllyShown => Setup.Allies.Any();

		/// <summary>Whether the caster's side starts hurt (the ability heals).</summary>
		public bool SideHurt { get; private set; }

		/// <summary>Whether the ability is aimed at a hex rather than a unit.</summary>
		public bool AtHex { get; private set; }

		/// <summary>The unit aimed at (null: the caster, or a hex).</summary>
		public SetupUnit AimedUnit => AtHex ? null : aimedUnit;

		/// <summary>The unit aimed at: an index into Others, or CastRequest.AtCaster.</summary>
		public int AimAt => AtHex ? 0 : aimedUnit == null || !Setup.Has(aimedUnit) ? CastRequest.AtCaster : Setup.OtherIndex(aimedUnit);

		/// <summary>The hex aimed at (the unit's when aimed at a unit, wherever it stands now).</summary>
		public BoardHex Aimed => AtHex ? aimedHex : aimedUnit != null && Setup.Has(aimedUnit) ? aimedUnit.hex : Setup.Caster.hex;

		/// <summary>The other units standing on the board, in order, the caster's side hurt when the ability heals.</summary>
		public List<BoardUnit> Others => Setup.BoardUnits(SideHurt ? HurtForHealing : 0f);

		/// <summary>The board as it starts: the caster on CasterHex and three orcs in front of it.</summary>
		public StageSetup StartSetup()
		{
			StageSetup setup = new StageSetup(Caster, CasterHex);
			foreach (BoardHex hex in EnemyHexes)
			{
				setup.Add(Orc, false, out string _, hex);
			}
			return setup;
		}

		/// <summary>Uses another setup (one kept for the ability, or the start again), aimed where the ability is usually aimed first.</summary>
		public void Use(StageSetup setup, AbilityDraft draft)
		{
			Setup = setup ?? StartSetup();
			autoAlly = null;
			names = null;
			if (draft != null)
			{
				AimDefault(draft);
			}
		}

		/// <summary>Takes over another board's units where they stand (another caster trying the ability): this board's caster in its caster's place, the ally it put beside the caster kept (this board's ally when that was this caster), aimed where it was aimed, then fitted to the ability (Fit).</summary>
		public void TakeOver(AbilityBoard before, AbilityDraft draft)
		{
			if (before == null)
			{
				return;
			}
			Setup = before.Setup;
			Setup.Replace(Setup.Caster, Caster);
			names = null;
			autoAlly = before.autoAlly != null && Setup.Has(before.autoAlly) ? before.autoAlly : null;
			if (autoAlly != null && autoAlly.unit == Caster && AllyUnit != null)
			{
				Setup.Replace(autoAlly, AllyUnit);
			}
			AtHex = before.AtHex;
			aimedHex = before.aimedHex;
			aimedUnit = before.aimedUnit != null && Setup.Has(before.aimedUnit) ? before.aimedUnit : null;
			if (draft != null)
			{
				Fit(draft);
			}
		}

		/// <summary>Whether an ability is for allies (an ally then stands beside the caster): by its sentence's target, or for one beyond the sentence by its file's team filter (AbilityJson.AimOf).</summary>
		public static bool ForAllies(AbilityDraft draft)
		{
			if (draft.IsAdvanced && draft.Original != null)
			{
				return AbilityJson.AimOf(draft.Id, draft.Original).allies;
			}
			return draft.Target == AbilityTarget.OneAlly || draft.Target == AbilityTarget.EveryAlly;
		}

		/// <summary>How an ability is aimed on the stage: its sentence's form, or for one beyond the sentence the form its file's settings give (AbilityJson.AimOf: a POINT_TARGET one at a hex, an area at a hex, ...), since its sentence's target isn't read.</summary>
		public static AbilityForm AimForm(AbilityDraft draft)
		{
			if (draft.IsAdvanced && draft.Original != null)
			{
				return AbilityJson.AimOf(draft.Id, draft.Original).form;
			}
			return draft.Form;
		}

		/// <summary>Whether an ability heals (the caster's side then starts hurt): one the sentence says by its effects, one beyond it by a Heal action in its file.</summary>
		public static bool Heals(AbilityDraft draft)
		{
			if (draft == null)
			{
				return false;
			}
			if (draft.IsAdvanced)
			{
				return draft.Original.ToString().Contains("\"Heal\"");
			}
			return draft.Effects.Any(e => e.What == EffectKind.Heal);
		}

		/// <summary>Puts the hero beside the caster when the ability is for allies and its side has no one else, and takes it off again (the one it put there) when it no longer is, moving an aim at it to the caster; hurts the caster's side when it heals; returns whether the units standing changed.</summary>
		public bool Fit(AbilityDraft draft)
		{
			SideHurt = Heals(draft);
			bool wanted = ForAllies(draft) && AllyUnit != null;
			if (wanted && !AllyShown && Setup.WhyNotAdd(true) == null)
			{
				autoAlly = Setup.Add(AllyUnit, true, out string _, AllyHex);
				return autoAlly != null;
			}
			if (!wanted && autoAlly != null && Setup.Has(autoAlly))
			{
				bool aimedAtIt = !AtHex && aimedUnit == autoAlly;
				Setup.Remove(autoAlly);
				autoAlly = null;
				if (aimedAtIt)
				{
					AimDefault(draft);
				}
				return true;
			}
			return false;
		}

		/// <summary>Aims where the ability is usually aimed first: the enemy nearest the caster (the nearest ally for an allies' ability, the caster itself when it has none), the caster for one used on itself or around it, that enemy's hex for an area, an empty hex in front of the caster for a dash.</summary>
		public void AimDefault(AbilityDraft draft)
		{
			Fit(draft);
			SetupUnit enemy = Nearest(false);
			SetupUnit ally = Nearest(true);
			switch (AimForm(draft))
			{
				case AbilityForm.Itself:
				case AbilityForm.Around:
					AimUnit(null);
					break;
				case AbilityForm.Hex:
					AimHex(Setup.WhyNotStand(null, DashHex) == null && Setup.Caster.hex == CasterHex ? DashHex : Setup.NearestFree(new BoardHex(Math.Min(RulesBoard.Width - 1, Setup.Caster.hex.column + 2), Setup.Caster.hex.row)) ?? Setup.Caster.hex);
					break;
				case AbilityForm.Area:
				case AbilityForm.From:
					AimHex(ForAllies(draft) ? (ally?.hex ?? Setup.Caster.hex) : enemy?.hex ?? Setup.Caster.hex);
					break;
				default:
					AimUnit(ForAllies(draft) ? ally : enemy);
					break;
			}
		}

		/// <summary>The unit of a side nearest the caster (the first listed among those as near), or null.</summary>
		private SetupUnit Nearest(bool ally)
		{
			return (ally ? Setup.Allies : Setup.Enemies).OrderBy(u => BoardHex.Distance(Setup.Caster.hex, u.hex)).FirstOrDefault();
		}

		/// <summary>Aims at what was clicked: for an ability used on one unit the unit on that hex (the caster's own hex aims at the caster), for one used on itself or around it the caster whatever was clicked, else the hex; false when nothing can be aimed at there (an empty hex for one used on a unit).</summary>
		public bool AimAtHex(BoardHex hex, AbilityDraft draft)
		{
			switch (AimForm(draft))
			{
				case AbilityForm.Itself:
				case AbilityForm.Around:
					AimUnit(null);
					return true;
				case AbilityForm.One:
					SetupUnit unit = Setup.At(hex);
					if (unit == null)
					{
						return false;
					}
					AimUnit(Setup.IsCaster(unit) ? null : unit);
					return true;
				default:
					AimHex(hex);
					return true;
			}
		}

		private void AimUnit(SetupUnit unit)
		{
			AtHex = false;
			aimedUnit = unit;
		}

		private void AimHex(BoardHex hex)
		{
			AtHex = true;
			aimedUnit = null;
			aimedHex = hex;
		}

		/// <summary>The request casting (or with aimOnly, only aiming) an ability of the content by id as the board stands.</summary>
		public CastRequest Request(string abilityId, bool aimOnly = false)
		{
			return new CastRequest
			{
				name = "ability_screen",
				caster = Caster,
				casterHex = Setup.Caster.hex,
				casterHurt = SideHurt ? HurtForHealing : 0f,
				others = Others,
				rocks = Setup.Rocks.ToList(),
				ability = abilityId ?? "",
				aimAt = AimAt,
				atHex = AtHex,
				hex = Aimed,
				rounds = 0,
				aimOnly = aimOnly
			};
		}

		/// <summary>The names of the units as the screen says them (the caster's own name; the others the game's, numbered when more than one has it).</summary>
		public Dictionary<SetupUnit, string> Names
		{
			get
			{
				if (names == null || namesVersion != Setup.Version || names.Keys.Any(u => !Setup.Has(u)) || names.Count != Setup.Units.Count)
				{
					names = Setup.Names(UnitName, casterName);
					namesVersion = Setup.Version;
				}
				return names;
			}
		}

		/// <summary>A unit's name as the game writes it (its id when unknown).</summary>
		public string UnitName(string unitId)
		{
			if (unitId != null && known.TryGetValue(unitId, out string name))
			{
				return name;
			}
			return GameName?.Invoke(unitId) ?? unitId;
		}

		/// <summary>The name of a unit as the screen says it, or null.</summary>
		public string NameOf(SetupUnit unit)
		{
			return unit != null && Names.TryGetValue(unit, out string name) ? name : null;
		}

		/// <summary>The number a unit wears at its feet (its number in its name; 0: none).</summary>
		public int NumberOf(SetupUnit unit)
		{
			return Setup.NumberOf(unit, UnitName);
		}

		/// <summary>The name of the unit standing on a hex (as the screen says it), or null for an empty one.</summary>
		public string NameAt(BoardHex hex)
		{
			return NameOf(Setup.At(hex));
		}

		/// <summary>The name of a unit of a cast's record, by where it stood.</summary>
		public string NameOf(UnitRecord unit)
		{
			return NameAt(unit.hex) ?? unit.label;
		}

		/// <summary>The name of what the ability is aimed at: the unit there, else null (a hex).</summary>
		public string AimedName => NameAt(Aimed);
	}
}
