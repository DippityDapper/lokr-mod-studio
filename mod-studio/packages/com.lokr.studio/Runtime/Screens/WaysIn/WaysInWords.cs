using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The other ways in's codes in the language in use (StudioText): a start's role, a character's differences from its start, the guide's steps and checks, a library group and a copied ability's changes.</summary>
	public static class WaysInWords
	{
		/// <summary>A start's role, as a short line.</summary>
		public static string Role(StartRole role)
		{
			switch (role)
			{
				case StartRole.Tough: return StudioText.Get("start_from.role.tough");
				case StartRole.Melee: return StudioText.Get("start_from.role.melee");
				case StartRole.Ranged: return StudioText.Get("start_from.role.ranged");
				case StartRole.Caster: return StudioText.Get("start_from.role.caster");
				case StartRole.Healer: return StudioText.Get("start_from.role.healer");
				default: return StudioText.Get("start_from.role.summoner");
			}
		}

		/// <summary>A difference from the start in words, ability names by names (an ability's id to its name).</summary>
		public static string Difference(CharacterDifference difference, CharacterDraft draft, CharacterDraft start, System.Func<string, string> names)
		{
			string Number(double? value) => value.HasValue ? WorkbenchStatRow.Number(value.Value) : StudioText.Get("differences.none");
			string Ability() => names?.Invoke(difference.Ability) ?? difference.Ability ?? StudioText.Get("differences.none");
			switch (difference.Field)
			{
				case CharacterDifferenceFields.Name:
					return StudioText.Get("differences.name", ("name", draft.Name.InEnglish ?? draft.Id));
				case CharacterDifferenceFields.Kind:
					return StudioText.Get("differences.kind", ("kind", CharacterWords.Kind(draft.Kind)), ("was", CharacterWords.Kind(start.Kind)));
				case CharacterDifferenceFields.Body:
					return StudioText.Get("differences.body", ("body", CharacterWords.Body(draft.Body.Kind)));
				case CharacterDifferenceFields.Levels:
					return StudioText.Get("differences.levels", ("from", Number(difference.From)), ("to", Number(difference.To)));
				case CharacterDifferenceFields.Stat:
					if (draft.Levels.Count > 1)
					{
						return StudioText.Get("differences.stat_level", ("stat", CharacterWords.Stat(difference.Stat)), ("level", difference.Level + 1), ("from", Number(difference.From)), ("to", Number(difference.To)));
					}
					return StudioText.Get("differences.stat", ("stat", CharacterWords.Stat(difference.Stat)), ("from", Number(difference.From)), ("to", Number(difference.To)));
				case CharacterDifferenceFields.BasicAttack:
					return StudioText.Get("differences.basic_attack", ("ability", Ability()));
				case CharacterDifferenceFields.TraitAdded:
					return StudioText.Get("differences.trait_added", ("ability", Ability()));
				case CharacterDifferenceFields.TraitRemoved:
					return StudioText.Get("differences.trait_removed", ("ability", Ability()));
				case CharacterDifferenceFields.PickAdded:
					return StudioText.Get("differences.pick_added", ("level", difference.Level + 1), ("ability", Ability()));
				case CharacterDifferenceFields.PickRemoved:
					return StudioText.Get("differences.pick_removed", ("level", difference.Level + 1), ("ability", Ability()));
				case CharacterDifferenceFields.Moves:
					return StudioText.Get("differences.moves", ("way", CharacterWords.Moves(draft.Moves)));
				case CharacterDifferenceFields.Roster:
					return draft.Roster.OnRoster ? StudioText.Get("differences.on_roster") : StudioText.Get("differences.off_roster");
				case CharacterDifferenceFields.Legend:
					return draft.Roster.Legend ? StudioText.Get("differences.legend") : StudioText.Get("differences.companion");
				case CharacterDifferenceFields.Locked:
					return draft.Roster.Locked ? StudioText.Get("differences.locked") : StudioText.Get("differences.unlocked");
				case CharacterDifferenceFields.Lore:
					return StudioText.Get("differences.lore");
				default:
					return StudioText.Get("differences.portraits");
			}
		}

		/// <summary>A guide step's name.</summary>
		public static string Step(GuideStep step)
		{
			switch (step)
			{
				case GuideStep.Body: return StudioText.Get("guide.step.body");
				case GuideStep.Animations: return StudioText.Get("guide.step.animations");
				case GuideStep.Portraits: return StudioText.Get("guide.step.portraits");
				case GuideStep.Stats: return StudioText.Get("guide.step.stats");
				case GuideStep.Abilities: return StudioText.Get("guide.step.abilities");
				case GuideStep.Story: return StudioText.Get("guide.step.story");
				default: return StudioText.Get("guide.step.try_it");
			}
		}

		/// <summary>What a guide step is for, for a character (its name) tried against an opponent (its name).</summary>
		public static string Help(GuideStep step, CharacterKind kind, string name, string opponent)
		{
			switch (step)
			{
				case GuideStep.Body: return StudioText.Get("guide.help.body", ("change", StudioText.Get("workbench.body.change")));
				case GuideStep.Animations: return StudioText.Get("guide.help.animations", ("needed", StudioText.List(CharacterGuide.Needed.Select(WorkbenchAnimations.Label))));
				case GuideStep.Portraits: return kind == CharacterKind.Hero ? StudioText.Get("guide.help.portraits", ("name", name)) : StudioText.Get("guide.help.portraits_enemy");
				case GuideStep.Stats: return StudioText.Get("guide.help.stats");
				case GuideStep.Abilities: return kind == CharacterKind.Hero ? StudioText.Get("guide.help.abilities") : StudioText.Get("guide.help.abilities_enemy");
				case GuideStep.Story: return kind == CharacterKind.Hero ? StudioText.Get("guide.help.story") : StudioText.Get("guide.help.story_enemy");
				default: return StudioText.Get("guide.help.try_it", ("name", name), ("enemy", opponent), ("try", StudioText.Get("workbench.stage.try")));
			}
		}

		/// <summary>A step's check in words.</summary>
		public static string Check(GuideCheck check)
		{
			switch (check.Mark)
			{
				case GuideMark.NotNeeded:
					return StudioText.Get("guide.check.not_needed");
				case GuideMark.Problem:
				case GuideMark.Warning:
					if (check.Problem != null)
					{
						return StudioText.Sentence(CharacterWords.Problem(check.Problem));
					}
					return StudioText.Plural("guide.check.missing", check.Missing);
				case GuideMark.Waiting:
					switch (check.Step)
					{
						case GuideStep.Animations: return StudioText.Get("guide.check.waiting_animations");
						case GuideStep.Story: return StudioText.Get("guide.check.waiting_story");
						case GuideStep.TryIt: return StudioText.Get("guide.check.waiting_try", ("try", StudioText.Get("workbench.stage.try")));
						default: return StudioText.Get("guide.check.waiting");
					}
				default:
					return StudioText.Get("guide.check.good");
			}
		}

		/// <summary>A library group's name.</summary>
		public static string Group(LibraryGroup group)
		{
			switch (group)
			{
				case LibraryGroup.Strike: return StudioText.Get("copy_ability.group.strike");
				case LibraryGroup.Shoot: return StudioText.Get("copy_ability.group.shoot");
				case LibraryGroup.Blast: return StudioText.Get("copy_ability.group.blast");
				case LibraryGroup.Heal: return StudioText.Get("copy_ability.group.heal");
				case LibraryGroup.Status: return StudioText.Get("copy_ability.group.status");
				case LibraryGroup.Move: return StudioText.Get("copy_ability.group.move");
				case LibraryGroup.Dash: return StudioText.Get("copy_ability.group.dash");
				default: return StudioText.Get("copy_ability.group.other");
			}
		}

		/// <summary>A copied ability's change in words: what it is, what it was and what it is now (a caster's name and damage put in its amounts).</summary>
		public static string Change(AbilityChange change, AbilityDraft origin, AbilityDraft now, string caster, int? damage)
		{
			AbilityEffect Effect(AbilityDraft draft)
			{
				List<AbilityEffect> effects = draft.Effects.ToList();
				int at = change.Clause - (draft.Main != null ? 0 : 1);
				return at >= 0 && at < effects.Count ? effects[at] : null;
			}
			string Amount(AbilityEffect effect) => effect == null ? StudioText.Get("differences.none") : damage.HasValue ? AbilityWords.Known(effect.Amount, damage.Value) : AbilityWords.Formula(effect.Amount);
			string Was(string was, string made) => StudioText.Get("copy_ability.change.was", ("was", was), ("now", made));
			string Text(string value) => string.IsNullOrEmpty(value) ? StudioText.Get("differences.none") : value;
			AbilityEffect a = Effect(origin);
			AbilityEffect b = Effect(now);
			switch (change.Field)
			{
				case AbilityChangeFields.Kind:
					return StudioText.Get("copy_ability.change.kind", ("change", Was(AbilityWords.KindLabel(origin.Kind), AbilityWords.KindLabel(now.Kind))));
				case AbilityChangeFields.Target:
					return StudioText.Get("copy_ability.change.target", ("change", Was(AbilityWords.Target(origin.Target), AbilityWords.Target(now.Target))));
				case AbilityChangeFields.Reach:
					return StudioText.Get("copy_ability.change.reach", ("change", Was(AbilityWords.Reach(origin.Reach), AbilityWords.Reach(now.Reach))));
				case AbilityChangeFields.MinReach:
					return StudioText.Get("copy_ability.change.min_reach", ("change", Was(origin.MinReach.ToString(System.Globalization.CultureInfo.InvariantCulture), now.MinReach.ToString(System.Globalization.CultureInfo.InvariantCulture))));
				case AbilityChangeFields.Area:
					return StudioText.Get("copy_ability.change.area", ("change", Was(AbilityWords.Area(origin.Area), AbilityWords.Area(now.Area))));
				case AbilityChangeFields.Amount:
					return StudioText.Get("copy_ability.change.amount", ("change", Was(Amount(a), Amount(b))));
				case AbilityChangeFields.Type:
					return StudioText.Get("copy_ability.change.type", ("change", Was(a == null ? Text(null) : AbilityWords.Type(a.Type), b == null ? Text(null) : AbilityWords.Type(b.Type))));
				case AbilityChangeFields.Status:
					return StudioText.Get("copy_ability.change.status", ("change", Was(a == null ? Text(null) : AbilityWords.Status(a), b == null ? Text(null) : AbilityWords.Status(b))));
				case AbilityChangeFields.Turns:
					return StudioText.Get("copy_ability.change.turns", ("change", Was(a == null ? Text(null) : AbilityWords.Turns(a.Turns), b == null ? Text(null) : AbilityWords.Turns(b.Turns))));
				case AbilityChangeFields.Size:
					return StudioText.Get("copy_ability.change.size", ("change", Was(a == null ? Text(null) : AbilityWords.Status(a.Status, a.Size), b == null ? Text(null) : AbilityWords.Status(b.Status, b.Size))));
				case AbilityChangeFields.Distance:
					return StudioText.Get("copy_ability.change.distance", ("change", Was(a == null ? Text(null) : AbilityWords.Distance(a.What, a.Distance), b == null ? Text(null) : AbilityWords.Distance(b.What, b.Distance))));
				case AbilityChangeFields.Who:
					return StudioText.Get("copy_ability.change.who", ("change", Was(a == null ? Text(null) : AbilityWords.WhoLabel(a.Who), b == null ? Text(null) : AbilityWords.WhoLabel(b.Who))));
				case AbilityChangeFields.Added:
					return StudioText.Get("copy_ability.change.added", ("effect", b == null ? Text(null) : AbilityWords.ThenLabel(b.What)));
				case AbilityChangeFields.Removed:
					return StudioText.Get("copy_ability.change.removed", ("effect", a == null ? Text(null) : AbilityWords.ThenLabel(a.What)));
				case AbilityChangeFields.Cooldown:
					return StudioText.Get("copy_ability.change.cooldown", ("change", Was(AbilityEditor.CooldownWords(origin.Cooldown), AbilityEditor.CooldownWords(now.Cooldown))));
				case AbilityChangeFields.Cost:
					return StudioText.Get("copy_ability.change.cost", ("change", Was(AbilityEditor.CostWords(origin.ApCost), AbilityEditor.CostWords(now.ApCost))));
				case AbilityChangeFields.Animation:
					return StudioText.Get("copy_ability.change.animation", ("change", Was(ArtWords.Animation(Text(origin.Animation)), ArtWords.Animation(Text(now.Animation)))));
				case AbilityChangeFields.CastEffect:
					return StudioText.Get("copy_ability.change.cast_effect", ("change", Was(Text(origin.CastEffect), Text(now.CastEffect))));
				case AbilityChangeFields.HitEffect:
					return StudioText.Get("copy_ability.change.hit_effect", ("change", Was(Text(origin.HitEffect), Text(now.HitEffect))));
				case AbilityChangeFields.Projectile:
					return StudioText.Get("copy_ability.change.projectile", ("change", Was(Text(origin.Projectile), Text(now.Projectile))));
				case AbilityChangeFields.Icon:
					return StudioText.Get("copy_ability.change.icon");
				case AbilityChangeFields.CanMiss:
					return now.CanMiss ? StudioText.Get("copy_ability.change.can_miss") : StudioText.Get("copy_ability.change.never_misses");
				default:
					return StudioText.Get("copy_ability.change.field", ("field", change.Name ?? ""));
			}
		}
	}
}
