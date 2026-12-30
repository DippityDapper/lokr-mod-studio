using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One line of what a cast did: who (a unit's name, or a heading such as "Not touched") and what, and whether it is bad news for the ability (it didn't work).</summary>
	public sealed class ReadoutLine
	{
		/// <summary>Who the line is about, or null for a line about the cast.</summary>
		public string Who;

		/// <summary>What happened.</summary>
		public string What;

		/// <summary>Whether it says the ability didn't work.</summary>
		public bool Bad;

		/// <summary>Whether it is only a note (shown quieter), not bad news.</summary>
		public bool Note;
	}

	/// <summary>What an ability does to where its targets stand, for saying why one didn't move.</summary>
	public enum CastShove
	{
		None,
		Push,
		Pull
	}

	/// <summary>A cast's record (the Rules module's codes and numbers) in words in the language in use, for the screen's "What happened": per unit its damage and kind, armor and health before and after, healing, statuses with their turns, how far it was pushed, pulled or moved (and for an ability that pushes or pulls, why one it reached didn't move), a miss or dodge, defeat; the units it never touched; and casts that did nothing or couldn't be made, said plainly (a helping one that helped no one as a note, not bad news, unless it reached hurt units of its side: each of those named, healed 0).</summary>
	public static class CastWords
	{
		/// <summary>The record's lines: name gives a unit record's name on the screen, status a modifier id's words (null: the game's own statuses worded, others tidied), shove what the ability does to where its targets stand, heals whether it is meant to heal (a heal that reached hurt units and healed none is said so).</summary>
		public static List<ReadoutLine> Lines(CastRecord record, Func<UnitRecord, string> name, string caster, Func<string, string> status = null, CastShove shove = CastShove.None, bool heals = false)
		{
			List<ReadoutLine> lines = new List<ReadoutLine>();
			if (record == null)
			{
				return lines;
			}
			name = name ?? (u => u.label);
			status = status ?? StatusWords;
			if (record.answer != CastAnswers.Done && record.warnings.Contains(CastWarnings.AlwaysOn))
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.always_on", ("caster", caster))), Note = true });
				return lines;
			}
			if (record.answer != CastAnswers.Done)
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(Refusal(record, name, caster)), Bad = true });
				return lines;
			}
			List<string> untouched = new List<string>();
			foreach (UnitRecord unit in record.units)
			{
				List<string> parts = Parts(unit, status);
				string still = Unmoved(record, unit, shove);
				if (still != null)
				{
					parts.Add(still);
				}
				if (parts.Count == 0)
				{
					if (!unit.caster)
					{
						untouched.Add(name(unit));
					}
					continue;
				}
				lines.Add(new ReadoutLine { Who = name(unit), What = StudioText.Sentence(StudioText.List(parts)) });
			}
			foreach (SummonRecord summon in record.summoned ?? new List<SummonRecord>())
			{
				lines.Add(new ReadoutLine { Who = AbilityWords.Unit(summon.unit), What = StudioText.Sentence(summon.goneFrame >= 0 ? StudioText.Get("ability_screen.readout.summoned_gone") : StudioText.Get("ability_screen.readout.summoned")) });
			}
			if (record.warnings.Contains(CastWarnings.NotUsed))
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.not_used", ("caster", caster))), Bad = true });
			}
			else if (lines.Count == 0 && record.positive && heals && HurtReached(record))
			{
				foreach (UnitRecord hurt in record.units.Where(IsHurtReached))
				{
					lines.Add(new ReadoutLine { Who = name(hurt), What = StudioText.Sentence(StudioText.Get("ability_screen.readout.healed_zero")), Bad = true });
					untouched.Remove(name(hurt));
				}
			}
			else if (lines.Count == 0 && record.positive)
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.nothing_needed")), Note = true });
			}
			else if (lines.Count == 0)
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.nothing")), Bad = true });
			}
			if (record.warnings.Contains(CastWarnings.ZeroDamageHit))
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.zero_hit")), Bad = true });
			}
			if (record.warnings.Contains(CastWarnings.NotFinished))
			{
				lines.Add(new ReadoutLine { What = StudioText.Sentence(StudioText.Get("ability_screen.readout.not_finished")), Bad = true });
			}
			if (untouched.Count > 0)
			{
				lines.Add(new ReadoutLine { Who = StudioText.Get("ability_screen.readout.untouched"), What = StudioText.Sentence(StudioText.List(untouched)) });
			}
			return lines;
		}

		/// <summary>Whether a helping cast reached a unit of the caster's side that was hurt (aimed at it, or it was in its area), so healing no one means what it heals by came to 0, not that no one needed it.</summary>
		public static bool HurtReached(CastRecord record)
		{
			return record != null && record.units.Any(IsHurtReached);
		}

		/// <summary>Whether a unit of the caster's side was reached by the cast (aimed at, or in its area) while hurt.</summary>
		private static bool IsHurtReached(UnitRecord unit)
		{
			return unit.ally && (unit.aimedAt || unit.inArea) && unit.healthMax > 0f && unit.healthBefore < unit.healthMax - 0.01f;
		}

		/// <summary>What happened to one unit, as list items (empty: nothing).</summary>
		private static List<string> Parts(UnitRecord unit, Func<string, string> status)
		{
			List<string> parts = new List<string>();
			if (unit.missed || unit.dodged)
			{
				parts.Add(unit.dodged ? StudioText.Get("ability_screen.readout.dodged") : StudioText.Get("ability_screen.readout.missed"));
			}
			float magic = Math.Max(0f, unit.magicOrTrueDamage - unit.trueDamage);
			List<string> damage = new List<string>();
			if (unit.physicalDamage > 0f)
			{
				damage.Add(Damage(unit.physicalDamage, DamageKind.Physical));
			}
			if (magic > 0f)
			{
				damage.Add(Damage(magic, DamageKind.Magic));
			}
			if (unit.trueDamage > 0f)
			{
				damage.Add(Damage(unit.trueDamage, DamageKind.True));
			}
			parts.AddRange(damage);
			bool hurt = unit.hits.Count > 0 || damage.Count > 0;
			if (hurt && unit.armorBefore != unit.armorAfter)
			{
				parts.Add(StudioText.Get("ability_screen.readout.armour", ("before", Whole(unit.armorBefore)), ("after", Whole(unit.armorAfter))));
			}
			if (unit.healthAfter > unit.healthBefore + 0.01f)
			{
				parts.Add(StudioText.Get("ability_screen.readout.healed", ("amount", Whole(unit.healthAfter - unit.healthBefore)), ("before", Whole(unit.healthBefore)), ("after", Whole(unit.healthAfter))));
			}
			else if (hurt && unit.healthAfter < unit.healthBefore - 0.01f)
			{
				parts.Add(StudioText.Get("ability_screen.readout.health", ("before", Whole(unit.healthBefore)), ("after", Whole(unit.healthAfter))));
			}
			else if (hurt)
			{
				parts.Add(StudioText.Get("ability_screen.readout.health_kept", ("health", Whole(unit.healthAfter))));
			}
			foreach (StatusRecord given in unit.statuses)
			{
				string words = status(given.status);
				parts.Add(given.turns > 0 ? StudioText.Get("ability_screen.readout.status", ("status", words), ("turns", AbilityWords.Turns(given.turns))) : StudioText.Get("ability_screen.readout.status_lasting", ("status", words)));
			}
			foreach (string lost in unit.killed ? Enumerable.Empty<string>() : unit.statusesRemoved.Distinct().Where(r => unit.statuses.Any(g => g.status == r) || GameNames.Named(r) != null))
			{
				parts.Add(StudioText.Get("ability_screen.readout.lost", ("status", status(lost))));
			}
			if (unit.moves != null && unit.moves.Count > 0)
			{
				string how = unit.moves[unit.moves.Count - 1].how;
				int far = Math.Max(unit.moves.Count, BoardHex.Distance(unit.moves[0].from, unit.moves[unit.moves.Count - 1].to));
				parts.Add(how == CastMoves.Pushed ? StudioText.Plural("ability_screen.readout.pushed", unit.moves.Count) : how == CastMoves.Pulled ? StudioText.Plural("ability_screen.readout.pulled", unit.moves.Count) : StudioText.Plural("ability_screen.readout.moved", far));
			}
			if (unit.killed)
			{
				parts.Add(StudioText.Get("ability_screen.readout.defeated"));
			}
			if (parts.Count == 0 && unit.aimedAt && !unit.caster)
			{
				parts.Add(StudioText.Get("ability_screen.readout.unchanged"));
			}
			return parts;
		}

		/// <summary>Why a unit the ability reached wasn't pushed or pulled (it stands in the middle of the area pushed from, or something stands where it would go, or it can't be moved), or null: none for an ability that doesn't, a unit it missed, that moved or died, or its user.</summary>
		private static string Unmoved(CastRecord record, UnitRecord unit, CastShove shove)
		{
			if (shove == CastShove.None || unit.caster || unit.killed || unit.missed || unit.dodged || !unit.aimedAt && !unit.inArea || unit.moves != null && unit.moves.Count > 0)
			{
				return null;
			}
			if (shove == CastShove.Pull)
			{
				return StudioText.Get("ability_screen.readout.not_pulled");
			}
			return record.area.Count > 0 && record.aimed && unit.hex == record.target ? StudioText.Get("ability_screen.readout.not_pushed_middle") : StudioText.Get("ability_screen.readout.not_pushed_blocked");
		}

		/// <summary>Why a hex in reach couldn't be aimed at all the same (CastProblems.Blocked: a unit on a hex it needs empty, a rock on it, a rock in the way), in words (lower case, no full stop), or null when the record says no such thing.</summary>
		public static string Blocked(CastRecord record, string target)
		{
			switch (record?.problems?.FirstOrDefault(p => p != null && p.code == CastProblems.Blocked)?.value)
			{
				case AimReach.Taken:
					return StudioText.Get("ability_screen.readout.blocked_taken", ("target", target));
				case AimReach.Rock:
					return StudioText.Get("ability_screen.readout.blocked_rock", ("target", target));
				case AimReach.Line:
					return StudioText.Get("ability_screen.readout.blocked_line", ("target", target));
				default:
					return null;
			}
		}

		/// <summary>Why a cast couldn't be made, in words (lower case, no full stop).</summary>
		private static string Refusal(CastRecord record, Func<UnitRecord, string> name, string caster)
		{
			UnitRecord target = record.units.FirstOrDefault(u => u.aimedAt);
			string aimed = target != null ? name(target) : StudioText.Get("ability_screen.word.that_hex");
			switch (record.answer)
			{
				case CastAnswers.OutOfRange:
					string blocked = Blocked(record, aimed);
					if (blocked != null)
					{
						return blocked;
					}
					if (record.distance >= 0 && record.distance < record.minReach)
					{
						return StudioText.Plural("ability_screen.readout.too_close", record.distance, ("target", aimed));
					}
					return StudioText.Plural("ability_screen.readout.out_of_range", Math.Max(0, record.distance), ("target", aimed));
				case CastAnswers.InvalidTarget:
					return StudioText.Get("ability_screen.readout.invalid_target", ("target", aimed));
				case CastAnswers.CannotCast:
					return StudioText.Get("ability_screen.readout.cannot_cast", ("caster", caster));
				case CastAnswers.UnknownUnit:
					return StudioText.Get("ability_screen.readout.unknown_unit", ("unit", record.problems.FirstOrDefault()?.value ?? ""));
				case CastAnswers.UnknownAbility:
					return StudioText.Get("ability_screen.readout.unknown_ability");
				default:
					return StudioText.Get("ability_screen.readout.failed", ("why", record.problems.FirstOrDefault()?.value ?? ""));
			}
		}

		/// <summary>An amount of damage of a kind in words ("6 magic damage").</summary>
		private static string Damage(float amount, DamageKind kind)
		{
			switch (kind)
			{
				case DamageKind.Magic:
					return StudioText.Get("ability_screen.readout.damage_magic", ("amount", Whole(amount)));
				case DamageKind.True:
					return StudioText.Get("ability_screen.readout.damage_true", ("amount", Whole(amount)));
				default:
					return StudioText.Get("ability_screen.readout.damage_physical", ("amount", Whole(amount)));
			}
		}

		/// <summary>A number as a whole one.</summary>
		public static string Whole(float value)
		{
			return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>A modifier's words: a status the game has (a burn, a stun...) or one an ability defines (by its id's ending: slowed, a shield, more damage or armor), else its id made readable.</summary>
		public static string StatusWords(string modifier)
		{
			foreach (KeyValuePair<StatusKind, string> game in AbilityJson.GameModifiers)
			{
				if (game.Value == modifier)
				{
					return AbilityWords.Status(game.Key, 1);
				}
			}
			foreach (StatusKind own in new[] { StatusKind.Slow, StatusKind.Shield, StatusKind.DamageUp, StatusKind.ArmorUp })
			{
				string ending = AbilityJson.OwnModifier("", own, 0);
				string trimmed = System.Text.RegularExpressions.Regex.Replace(modifier ?? "", "_[0-9]+$", "");
				if (trimmed.EndsWith(ending, StringComparison.Ordinal))
				{
					return AbilityWords.Status(own, AbilityEffect.UsualSize(own));
				}
			}
			return Readable(modifier);
		}

		/// <summary>An id made readable: its "modifier" and "new" words dropped, words split at _ and capitals, lower case.</summary>
		public static string Readable(string id)
		{
			string spaced = System.Text.RegularExpressions.Regex.Replace(id ?? "", "([a-z])([A-Z])", "$1 $2").Replace('_', ' ');
			IEnumerable<string> words = spaced.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant()).Where(w => w != "modifier" && w != "new");
			return string.Join(" ", words);
		}
	}
}
