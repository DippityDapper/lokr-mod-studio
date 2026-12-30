using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench's sentences made from codes, in the language in use: what a cast did (its CastRecord), the problems pill, where the body comes from.</summary>
	public static class WorkbenchWords
	{
		/// <summary>What a cast did to the unit it was aimed at (named; the character itself for a cast aimed at it), in one short line: its damage and the armor and health it took, each only when it changed (Hit; and a defeat), a miss or dodge, health given back, effects put on it and on others, or why it wasn't cast (out of reach, too close for an ability that can't be used up close, the wrong target, can't be used now).</summary>
		public static string Happened(CastRecord record, string opponentName)
		{
			if (record == null)
			{
				return "";
			}
			switch (record.answer)
			{
				case CastAnswers.Done:
					return Done(record, opponentName);
				case CastAnswers.OutOfRange:
					string blocked = CastWords.Blocked(record, StudioText.Get("ability_screen.word.that_hex"));
					if (blocked != null)
					{
						return blocked;
					}
					return record.distance >= 0 && record.distance < record.minReach ? StudioText.Plural("workbench.happened.too_close", record.distance, ("enemy", opponentName), ("least", Whole(record.minReach))) : StudioText.Plural("workbench.happened.out_of_range", record.distance, ("enemy", opponentName), ("reach", Whole(record.reach)));
				case CastAnswers.InvalidTarget:
					return StudioText.Get("workbench.happened.invalid_target", ("enemy", opponentName));
				case CastAnswers.CannotCast:
					return StudioText.Get("workbench.happened.cannot_cast");
				case CastAnswers.UnknownAbility:
				case CastAnswers.UnknownUnit:
					return StudioText.Get("workbench.happened.unknown", ("what", string.Join(" ", record.problems.Select(p => p.value))));
				default:
					return StudioText.Get("workbench.happened.failed", ("why", string.Join(" ", record.problems.Select(p => p.value))));
			}
		}

		/// <summary>Why a cast aimed at a hex clicked on the stage (not a unit) couldn't be aimed there, in one short line: a unit, a rock or a rock in the way there, too close, or out of reach, each with what to click instead.</summary>
		public static string HexOutOfReach(CastRecord record)
		{
			string blocked = CastWords.Blocked(record, StudioText.Get("ability_screen.word.that_hex"));
			if (blocked != null)
			{
				return StudioText.Get("workbench.happened.hex_blocked", ("why", blocked));
			}
			return record.distance >= 0 && record.distance < record.minReach ? StudioText.Plural("workbench.happened.hex_too_close", record.distance, ("least", Whole(record.minReach))) : StudioText.Plural("workbench.happened.hex_out_of_range", record.distance, ("reach", Whole(record.reach)));
		}

		/// <summary>Whether a cast was worked out with its caster stepped in from the hex it stands on (WorkbenchSession.StepsIn: its record's caster on another hex).</summary>
		public static bool SteppedIn(CastRecord record, BoardHex standsOn)
		{
			return record != null && record.Caster != null && record.Caster.hex != standsOn && (record.answer == CastAnswers.Done || record.answer == CastAnswers.Aimed);
		}

		/// <summary>What a cast did (what: Happened's line, or several units' lines), with the step the character took first when it stepped up to the unit (SteppedIn): its name, the unit's.</summary>
		public static string WithStep(CastRecord record, BoardHex standsOn, string name, string enemy, string what)
		{
			if (!SteppedIn(record, standsOn))
			{
				return what;
			}
			return record.answer == CastAnswers.Aimed ? StudioText.Get("workbench.happened.steps_in", ("name", name), ("enemy", enemy)) : StudioText.Get("workbench.happened.stepped", ("name", name), ("enemy", enemy), ("what", what));
		}

		private static string Done(CastRecord record, string opponentName)
		{
			UnitRecord caster = record.Caster;
			UnitRecord target = record.units.FirstOrDefault(u => !u.caster && u.aimedAt) ?? (caster != null && caster.aimedAt ? caster : null) ?? record.units.FirstOrDefault(u => !u.caster && (u.hits.Count > 0 || u.missed || u.dodged || u.statuses.Count > 0));
			List<string> parts = new List<string>();
			if (target != null && target.missed)
			{
				parts.Add(StudioText.Get("workbench.happened.missed", ("enemy", opponentName)));
			}
			else if (target != null && target.dodged)
			{
				parts.Add(StudioText.Get("workbench.happened.dodged", ("enemy", opponentName)));
			}
			else if (target != null && target.hits.Count > 0)
			{
				string hit = Hit(target);
				parts.Add(target.killed ? StudioText.Get("workbench.happened.defeated", ("hit", hit), ("enemy", opponentName)) : hit);
			}
			if (caster != null && caster.healthAfter > caster.healthBefore)
			{
				parts.Add(StudioText.Get("workbench.happened.healed", ("health", Whole(caster.healthAfter - caster.healthBefore))));
			}
			int onTarget = target?.statuses.Count ?? 0;
			int elsewhere = record.units.Sum(u => u.statuses.Count) - onTarget;
			if (onTarget > 0)
			{
				parts.Add(StudioText.Plural("workbench.happened.statuses", onTarget, ("target", opponentName)));
			}
			if (elsewhere > 0)
			{
				parts.Add(StudioText.Plural("workbench.happened.statuses_elsewhere", elsewhere));
			}
			if (parts.Count == 0)
			{
				return StudioText.Get("workbench.happened.nothing");
			}
			return StudioText.List(parts);
		}

		/// <summary>What hits took from a unit, saying only what changed: the damage with the armor and the health it took ("6 damage: armor 4 to 2, health 9 to 5"), only the health when its armor stayed as it was ("6 damage: health 9 to 3"), only the armor when its health did, or no damage.</summary>
		public static string Hit(UnitRecord target)
		{
			string damage = Whole(target.healthLost + target.armorBroken);
			bool armor = Whole(target.armorBefore) != Whole(target.armorAfter);
			bool health = Whole(target.healthBefore) != Whole(target.healthAfter);
			if (armor && health)
			{
				return StudioText.Get("workbench.happened.hit", ("damage", damage), ("armor_before", Whole(target.armorBefore)), ("armor_after", Whole(target.armorAfter)), ("health_before", Whole(target.healthBefore)), ("health_after", Whole(target.healthAfter)));
			}
			if (health)
			{
				return StudioText.Get("workbench.happened.hit_health", ("damage", damage), ("health_before", Whole(target.healthBefore)), ("health_after", Whole(target.healthAfter)));
			}
			if (armor)
			{
				return StudioText.Get("workbench.happened.hit_armor", ("damage", damage), ("armor_before", Whole(target.armorBefore)), ("armor_after", Whole(target.armorAfter)));
			}
			return StudioText.Get("workbench.happened.hit_none");
		}

		/// <summary>The problems pill's words: how many things to look at (errors and warnings), or that it's ready.</summary>
		public static string Pill(IEnumerable<CharacterProblem> problems)
		{
			int count = (problems ?? Enumerable.Empty<CharacterProblem>()).Count(p => p.Severity != ProblemSeverity.Note);
			return count == 0 ? StudioText.Get("workbench.problems.none") : StudioText.Plural("workbench.problems.count", count);
		}

		/// <summary>The problems pill's words in short ("4 to look at"), for a pill short of room for Pill's (a longer language), or that it's ready.</summary>
		public static string PillShort(IEnumerable<CharacterProblem> problems)
		{
			int count = (problems ?? Enumerable.Empty<CharacterProblem>()).Count(p => p.Severity != ProblemSeverity.Note);
			return count == 0 ? StudioText.Get("workbench.problems.none") : StudioText.Plural("workbench.problems.short", count);
		}

		/// <summary>The problems as the workbench lists them (its pill and its list): with the modder's own art as its body, two or more abilities playing animations it doesn't have (abilities of the game's made for other heroes' bodies) are one calm note naming them (AbilityAnimationsGrouped, at the end) instead of a warning each; their cards still say what each lacks.</summary>
		public static List<CharacterProblem> Listed(IEnumerable<CharacterProblem> problems, CharacterBody body)
		{
			List<CharacterProblem> all = (problems ?? Enumerable.Empty<CharacterProblem>()).ToList();
			if (body == null || body.Kind == BodyKind.Game || body.Kind == BodyKind.Repaint || body.Kind == BodyKind.None)
			{
				return all;
			}
			List<CharacterProblem> lacking = all.Where(p => p.Code == CharacterProblems.AbilityAnimationMissing).ToList();
			if (lacking.Count < 2)
			{
				return all;
			}
			CharacterProblem grouped = new CharacterProblem { Code = CharacterProblems.AbilityAnimationsGrouped, Severity = ProblemSeverity.Note, Place = ProblemPlace.Abilities };
			grouped.Values["names"] = string.Join("\n", lacking.Select(p => p["name"] ?? p["ability"]).Distinct());
			grouped.Values["animations"] = string.Join("\n", lacking.SelectMany(p => (p["animations"] ?? p["animation"] ?? "").Split('\n')).Where(a => a.Length > 0).Distinct());
			grouped.Values["drawable"] = lacking.All(p => p["drawable"] == "1") ? "1" : "0";
			all.RemoveAll(p => p.Code == CharacterProblems.AbilityAnimationMissing);
			all.Add(grouped);
			return all;
		}

		/// <summary>Where the body comes from, in a few words: a game unit's (its name), the mod's own art (the file or folder's name; one noted but no longer where it was, said so), frames in the mod's folder, a game unit's repainted (its name), or none.</summary>
		public static string Body(CharacterBody body, string gameUnitName, string artSource)
		{
			switch (body.Kind)
			{
				case BodyKind.Game:
					return StudioText.Get("workbench.body.game", ("unit", gameUnitName ?? body.Model ?? ""));
				case BodyKind.Krita:
				case BodyKind.Flipbook:
					if (artSource == null && body.Sources.Count > 0)
					{
						return StudioText.Get("workbench.body.own_gone", ("source", System.IO.Path.GetFileName(body.Sources[0].TrimEnd('/', '\\'))));
					}
					return artSource != null ? StudioText.Get("workbench.body.own", ("source", System.IO.Path.GetFileName(artSource.TrimEnd('/', '\\')))) : StudioText.Get("workbench.body.folder", ("folder", body.Folder ?? ""));
				case BodyKind.Rig:
					return StudioText.Get("workbench.body.rig", ("folder", body.Folder ?? ""));
				case BodyKind.Repaint:
					return StudioText.Get("workbench.body.repaint", ("unit", gameUnitName ?? body.Model ?? ""));
				default:
					return StudioText.Get("characters.body.none");
			}
		}

		/// <summary>A count of the game's frames, seconds or numbers as a whole number.</summary>
		public static string Whole(double value)
		{
			return Math.Round(value).ToString(CultureInfo.InvariantCulture);
		}
	}
}
