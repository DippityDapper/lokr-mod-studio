using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The checks of what a character's abilities need of its body (F1b; the caster's body, docs/ability-audit.md: 297 of the game's abilities need its animation, a point or a moment), as the game now plays them on a body without them (fix23, F1a): an ability's animation the body plays a stand-in for (a flipbook's Attack for a SpecialAttack it lacks; the other animations it plays on its user, its steps' and its modifiers', too: Bloom's Bloom), the attach points its shots start from (one it lacks: its cast point instead, else its chest, else its feet) and its cast effect's parts show at (one it lacks: its feet), and the moments the animation that plays fires that its strike, its end, its cast effect's parts and its own steps wait for (one never fired: the strike never comes, the fight waits for good, a part never shows or stays on until the ability ends). Each a warning with its fixes: Plays as (one of the body's animations given the game's name), drawing it in the art, adding the point (Timing and points) or the moment (Timing), or picking an animation the body has (the mod's ability on the ability screen; a game ability changed or taken out).</summary>
	public static class BodyNeedChecks
	{
		public const string AnimationFallback = "body_animation_fallback";
		public const string StepsFallback = "body_steps_fallback";
		public const string PointMissing = "body_point_missing";
		public const string MomentMissing = "body_moment_missing";

		public const string FixPlaysAs = "plays_as";
		public const string FixDrawArt = "draw_art";
		public const string FixAddPoint = "add_point";
		public const string FixAddMoment = "add_moment";
		public const string FixEditAbility = "edit_ability";

		/// <summary>The codes these checks give.</summary>
		public static readonly IReadOnlyList<string> Codes = new[] { AnimationFallback, StepsFallback, PointMissing, MomentMissing };

		/// <summary>What a moment is waited for by, as codes: the ability's strike (OnAbilityAction), its end (the fight waits for it), a cast effect's part starting or stopping on it, the ability's own steps (OnAbilityCustomEvent).</summary>
		public const string UseStrike = "strike";
		public const string UseEnd = "end";
		public const string UseEffectStart = "effect_start";
		public const string UseEffectStop = "effect_stop";
		public const string UseOwn = "own";

		/// <summary>The uses of a moment in the order they are said.</summary>
		private static readonly string[] MomentUses = { UseStrike, UseEnd, UseEffectStart, UseEffectStop, UseOwn };

		/// <summary>What uses a point, as codes: a shot starting from it on the caster, a part of its cast effect shown at it.</summary>
		public const string UseShot = "shot";
		public const string UseEffect = "effect";

		/// <summary>Where a shot starts from instead of a point the body lacks, as codes: its cast point, its chest, its feet.</summary>
		public const string FromCastPoint = "CastPoint";
		public const string FromChest = "Chest";
		public const string FromFeet = "feet";

		/// <summary>The points every body is asked for that the game keeps at the feet when a body lacks them (Unit.BodyAttachPoints), and those that are the feet anyway.</summary>
		private static readonly string[] BodyPoints = { "Base", "Chest", "Head", "CastPoint" };

		private static readonly string[] AtTheFeet = { "Base", "Origin" };

		/// <summary>The moments an effect part's start or stop names that aren't the body's (at once, or when the effect is stopped).</summary>
		private static readonly string[] NotMoments = { "start", "stop" };

		/// <summary>Whether a problem is one of these checks'.</summary>
		public static bool Owns(CharacterProblem problem)
		{
			return problem != null && Codes.Contains(problem.Code);
		}

		/// <summary>The character's abilities' needs its body lacks (Of for each: the basic attack, what it always has or its AI uses, its levels' choices), when the stage has drawn its body (context.Body) and the abilities' JSON is known.</summary>
		public static void Add(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			if (context.Body == null || context.AbilityJson == null)
			{
				return;
			}
			IEnumerable<string> abilities = new[] { draft.BasicAttack }.Concat(draft.Traits).Concat(draft.Picks.SelectMany(p => p)).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal);
			foreach (string ability in abilities)
			{
				AbilityNeeds needs = AbilityNeeds.Of(ability, context.AbilityJson, context.ModifierJson);
				string name = context.Game?.Text("SKILL_" + ability + "_NAME", CharacterText.English) ?? ability;
				problems.AddRange(Of(needs, name, context.Body, context.EffectParts, context.ModAbilities.ContainsKey(ability)));
			}
		}

		/// <summary>What one ability (its needs, its name) needs of a body that it lacks, as warnings with their fixes: its animation played by a stand-in, each point it lacks with what uses it and where the game starts it instead, each moment the animation that plays never fires with what waits for it; for an animation the body can't play at all only its points (the game makes the unit stand and hands on its moments at once: CharacterChecks' AbilityAnimationMissing says so); none for a trait. effectParts finds an effect's parts by name (null: none known); own says the ability is the mod's (its animation can be picked on the ability screen).</summary>
		public static List<CharacterProblem> Of(AbilityNeeds needs, string name, BodyFacts body, Func<string, IReadOnlyList<EffectPart>> effectParts, bool own)
		{
			List<CharacterProblem> found = new List<CharacterProblem>();
			if (needs == null || body == null)
			{
				return found;
			}
			List<BodyAnimation> standIns = needs.Steps.Select(body.Animation).Where(a => a != null && a.Kind == StageAnimationKinds.Fallback).ToList();
			if (standIns.Count > 0)
			{
				CharacterProblem steps = New(StepsFallback, needs.Ability, name, standIns[0].Name, standIns[0].Plays);
				steps.Values["animations"] = string.Join("\n", standIns.Select(a => a.Name));
				steps.Values["plays_all"] = string.Join("\n", standIns.Select(a => a.Plays ?? a.Name));
				AnimationFixes(steps, body, own, null);
				found.Add(steps);
			}
			if (needs.Animation == null)
			{
				return found;
			}
			BodyAnimation played = body.Animation(needs.Animation);
			bool stands = played == null || played.Kind == StageAnimationKinds.Missing;
			string plays = stands ? needs.Animation : played.Plays ?? needs.Animation;
			bool fallback = !stands && played.Kind == StageAnimationKinds.Fallback;
			IReadOnlyList<EffectPart> parts = needs.CastEffect == null ? null : effectParts?.Invoke(needs.CastEffect);
			if (fallback)
			{
				CharacterProblem problem = New(AnimationFallback, needs.Ability, name, needs.Animation, plays);
				AnimationFixes(problem, body, own, null);
				found.Add(problem);
			}
			Dictionary<string, List<string>> points = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			void Point(string point, string use)
			{
				if (string.IsNullOrEmpty(point) || AtTheFeet.Contains(point) || body.HasPoint(point))
				{
					return;
				}
				if (!points.TryGetValue(point, out List<string> uses))
				{
					points[point] = uses = new List<string>();
				}
				if (!uses.Contains(use))
				{
					uses.Add(use);
				}
			}
			foreach (string point in needs.ShotPoints)
			{
				Point(point, UseShot);
			}
			foreach (EffectPart part in (parts ?? new EffectPart[0]).Where(p => p.Shows))
			{
				Point(part.Point, UseEffect);
			}
			foreach (KeyValuePair<string, List<string>> point in points)
			{
				CharacterProblem problem = New(PointMissing, needs.Ability, name, needs.Animation, plays);
				problem.Values["point"] = point.Key;
				problem.Values["uses"] = string.Join("\n", point.Value);
				problem.Values["instead"] = BodyPoints.Contains(point.Key) ? FromFeet : body.HasPoint(FromCastPoint) ? FromCastPoint : body.HasPoint(FromChest) ? FromChest : FromFeet;
				problem.Values["own_art"] = body.OwnArt ? "1" : "0";
				problem.FixValues["point"] = point.Key;
				problem.FixValues["animation"] = plays;
				if (body.OwnArt)
				{
					problem.Fix = FixAddPoint;
				}
				found.Add(problem);
			}
			if (stands || played.Moments == null)
			{
				return found;
			}
			List<(string moment, string use)> waited = new List<(string, string)>();
			if (needs.Strikes)
			{
				waited.Add((Art.FlipbookDetails.Action, UseStrike));
			}
			waited.Add((Art.FlipbookDetails.End, UseEnd));
			foreach (EffectPart part in (parts ?? new EffectPart[0]).Where(p => p.Shows || p.Sounds))
			{
				if (!string.IsNullOrEmpty(part.Start) && !NotMoments.Contains(part.Start))
				{
					waited.Add((part.Start, UseEffectStart));
				}
				if (!string.IsNullOrEmpty(part.Stop) && !NotMoments.Contains(part.Stop) && part.Stop != Art.FlipbookDetails.End)
				{
					waited.Add((part.Stop, UseEffectStop));
				}
			}
			waited.AddRange(needs.OwnMoments.Select(m => (m, UseOwn)));
			foreach (IGrouping<string, (string moment, string use)> moment in waited.Where(w => !played.Moments.Contains(w.moment)).GroupBy(w => w.moment))
			{
				CharacterProblem problem = New(MomentMissing, needs.Ability, name, needs.Animation, plays);
				problem.Values["moment"] = moment.Key;
				problem.Values["uses"] = string.Join("\n", MomentUses.Where(u => moment.Any(m => m.use == u)));
				problem.Values["drawn"] = played.Drawn ? "1" : "0";
				problem.Values["own_art"] = body.OwnArt ? "1" : "0";
				problem.FixValues["moment"] = moment.Key;
				problem.FixValues["animation"] = plays;
				if (body.OwnArt && played.Drawn)
				{
					problem.Fix = FixAddMoment;
				}
				else
				{
					AnimationFixes(problem, body, own, needs.Animation);
				}
				found.Add(problem);
			}
			return found;
		}

		/// <summary>A warning about an ability on the body's abilities.</summary>
		private static CharacterProblem New(string code, string ability, string name, string animation, string plays)
		{
			CharacterProblem problem = new CharacterProblem { Code = code, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Abilities };
			problem.Values["ability"] = ability;
			problem.Values["name"] = name ?? ability;
			problem.Values["animation"] = animation;
			problem.Values["plays"] = plays;
			problem.FixValues["ability"] = ability;
			problem.FixValues["name"] = name ?? ability;
			problem.FixValues["asked"] = animation;
			return problem;
		}

		/// <summary>The fixes for an animation the body plays a stand-in for: Plays as (its own art's animations can play as the game's), drawing it in its art file, then picking another animation (the mod's ability, on the ability screen) or changing or taking out a game ability; the first is the problem's fix, the others its more fixes.</summary>
		private static void AnimationFixes(CharacterProblem problem, BodyFacts body, bool own, string asked)
		{
			List<string> fixes = new List<string>();
			if (body.Roles)
			{
				fixes.Add(FixPlaysAs);
			}
			if (body.ArtFile)
			{
				fixes.Add(FixDrawArt);
			}
			fixes.Add(own ? FixEditAbility : CharacterProblems.FixAnimation);
			problem.Fix = fixes[0];
			problem.MoreFixes.AddRange(fixes.Skip(1));
		}

		/// <summary>A problem of these checks in words, or null for another's.</summary>
		public static string Words(CharacterProblem problem)
		{
			if (!Owns(problem))
			{
				return null;
			}
			string ability = problem["name"] ?? problem["ability"];
			string animation = WorkbenchAnimations.Label(problem["animation"]);
			string plays = WorkbenchAnimations.BodyLabel(problem["plays"]);
			string[] uses = (problem["uses"] ?? "").Split('\n');
			switch (problem.Code)
			{
				case AnimationFallback:
					return StudioText.Get("characters.problem.body_fallback", ("ability", ability), ("animation", animation), ("plays", plays));
				case StepsFallback:
					string[] asked = (problem["animations"] ?? "").Split('\n');
					string[] played = (problem["plays_all"] ?? "").Split('\n');
					List<string> pairs = asked.Select((a, i) => StudioText.Get("characters.problem.body_steps_pair", ("animation", WorkbenchAnimations.Label(a)), ("plays", WorkbenchAnimations.BodyLabel(i < played.Length ? played[i] : a)))).ToList();
					return StudioText.Plural("characters.problem.body_steps", asked.Length, ("ability", ability), ("pairs", StudioText.List(pairs)));
				case PointMissing:
					string point = FlipbookWords.Point(problem["point"]);
					string from = problem["instead"] == FromCastPoint ? StudioText.Get("characters.problem.body_from_cast") : problem["instead"] == FromChest ? StudioText.Get("characters.problem.body_from_chest") : StudioText.Get("characters.problem.body_from_feet");
					bool shot = uses.Contains(UseShot), effect = uses.Contains(UseEffect);
					if (shot && effect)
					{
						return StudioText.Get("characters.problem.body_point_both", ("ability", ability), ("point", point), ("from", from));
					}
					return shot ? StudioText.Get("characters.problem.body_point_shot", ("ability", ability), ("point", point), ("from", from)) : StudioText.Get("characters.problem.body_point_effect", ("ability", ability), ("point", point));
				case MomentMissing:
					List<string> what = new List<string>();
					foreach (string use in MomentUses.Where(uses.Contains))
					{
						what.Add(MomentUse(use));
					}
					return StudioText.Get("characters.problem.body_moment", ("ability", ability), ("plays", plays), ("moment", FlipbookWords.Event(problem["moment"])), ("what", StudioText.List(what)));
				default:
					return null;
			}
		}

		/// <summary>What waits for a moment never fired, in words (a use's code: its strike, its end, a cast effect's part starting or stopping, its own steps).</summary>
		private static string MomentUse(string use)
		{
			switch (use)
			{
				case UseStrike: return StudioText.Get("characters.problem.body_moment_strike");
				case UseEnd: return StudioText.Get("characters.problem.body_moment_end");
				case UseEffectStart: return StudioText.Get("characters.problem.body_moment_effect_start");
				case UseEffectStop: return StudioText.Get("characters.problem.body_moment_effect_stop");
				default: return StudioText.Get("characters.problem.body_moment_own");
			}
		}

		/// <summary>A short line for an ability's card (what is wrong in a few words: "Plays Attack", "No Ray point", "No hit moment"), or null for another's problem.</summary>
		public static string Short(CharacterProblem problem)
		{
			switch (problem?.Code)
			{
				case AnimationFallback:
				case StepsFallback:
					return StudioText.Get("workbench.hint.body_fallback", ("plays", WorkbenchAnimations.BodyLabel(problem["plays"])));
				case PointMissing:
					return StudioText.Get("workbench.hint.body_point", ("point", FlipbookWords.Point(problem["point"])));
				case MomentMissing:
					return StudioText.Get("workbench.hint.body_moment", ("moment", FlipbookWords.Event(problem["moment"])));
				default:
					return null;
			}
		}

		/// <summary>A fix of these checks in words (fix: the problem's own, or one of its more fixes), or null for another's.</summary>
		public static string FixWords(CharacterProblem problem, string fix)
		{
			string Value(string name) => problem.FixValues.TryGetValue(name, out string value) ? value : "";
			switch (fix)
			{
				case FixPlaysAs: return StudioText.Get("characters.fix.plays_as", ("animation", WorkbenchAnimations.Label(Value("asked"))));
				case FixDrawArt: return StudioText.Get("characters.fix.draw_art", ("animation", WorkbenchAnimations.Label(Value("asked"))));
				case FixAddPoint: return StudioText.Get("characters.fix.add_point", ("point", FlipbookWords.Point(Value("point"))));
				case FixAddMoment: return StudioText.Get("characters.fix.add_moment", ("moment", FlipbookWords.Event(Value("moment"))));
				case FixEditAbility: return StudioText.Get("characters.fix.edit_ability", ("ability", Value("name")));
				default: return null;
			}
		}

		/// <summary>More a problem's row says under it: a game body's points and timing can't be changed (its own art can), a stand-in's moments are a drawn animation's to set; null otherwise.</summary>
		public static string More(CharacterProblem problem)
		{
			if (problem?.Code == PointMissing && problem["own_art"] != "1")
			{
				return StudioText.Get("characters.fix.body_game_points");
			}
			if (problem?.Code == MomentMissing && problem["own_art"] != "1")
			{
				return StudioText.Get("characters.fix.body_game_moments");
			}
			if (problem?.Code == MomentMissing && problem["drawn"] != "1")
			{
				return StudioText.Get("characters.fix.body_stand_in_moments", ("animation", WorkbenchAnimations.Label(problem["animation"])));
			}
			return null;
		}
	}
}
