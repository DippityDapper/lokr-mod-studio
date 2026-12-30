using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio
{
	/// <summary>One animation in the body panel: the name the fight plays it by (StageActor), its everyday name, a short note (its length, that it loops, what plays instead, or that it is missing), how the body has it (StageAnimationKinds) and whether it is one of the main ones shown before "more".</summary>
	public sealed class WorkbenchAnimationRow
	{
		public string Name;

		/// <summary>The body's animation it plays (the flipbook's name: Stand for Idle), or null when the body can't play it.</summary>
		public string Sequence;

		public string Label;

		public string Note;

		public string Kind;

		public bool Main;

		/// <summary>Whether the body lacks it (a stand-in or nothing plays), so the row stands out.</summary>
		public bool Lacking => Kind == StageAnimationKinds.Fallback || Kind == StageAnimationKinds.Missing;
	}

	/// <summary>The body panel's animation list, from what the stage's actor can play: the main ones first in a fixed order (Idle, Walk, Attack, Hurt, Death, Cast, Cast 2, Talk), then the rest; everyday names (never the engine's: Cast 2, not SpellCastB), and for each a note in words.</summary>
	public static class WorkbenchAnimations
	{
		/// <summary>The fight's names of the main animations, in the order shown.</summary>
		public static readonly IReadOnlyList<string> MainOrder = new[] { StageActor.Idle, "Walk", "Attack", StageActor.TakeDamage, StageActor.Death, "SpellCastA", "SpellCastB", "Speak" };

		/// <summary>The rows for an actor's animations (null: none), a flipbook's own animations given to name what a stand-in plays.</summary>
		public static List<WorkbenchAnimationRow> Rows(IReadOnlyList<StageAnimation> animations, ICollection<string> flipbookOwn)
		{
			List<WorkbenchAnimationRow> rows = new List<WorkbenchAnimationRow>();
			if (animations == null)
			{
				return rows;
			}
			foreach (StageAnimation animation in animations.OrderBy(a => Order(a.name)).ThenBy(a => Label(a.name), StringComparer.CurrentCulture))
			{
				rows.Add(new WorkbenchAnimationRow
				{
					Name = animation.name,
					Sequence = animation.plays,
					Label = Label(animation.name),
					Note = Note(animation, flipbookOwn),
					Kind = animation.kind,
					Main = MainOrder.Contains(animation.name)
				});
			}
			return rows;
		}

		private static int Order(string name)
		{
			int at = MainOrder.ToList().IndexOf(name);
			return at < 0 ? MainOrder.Count : at;
		}

		/// <summary>An animation's everyday name by the fight's name for it (Idle is the standing one; SpecialAttackB Special attack 2), else by its body's name (ArtWords).</summary>
		public static string Label(string name)
		{
			switch (name)
			{
				case StageActor.Idle: return ArtWords.Animation("Stand");
				case "IdleStatic": return StudioText.Get("workbench.animation.still");
				case "HeroicStand": return StudioText.Get("workbench.animation.heroic_stand");
				case "SpecialAttackA": return ArtWords.Animation("SpecialAttack");
				case "SpecialAttackB": return StudioText.Get("workbench.animation.special_attack_2");
				case "SpecialAttackC": return StudioText.Get("workbench.animation.special_attack_3");
				default: return ArtWords.Animation(name);
			}
		}

		/// <summary>An animation's note: what plays instead of one the body lacks, else that it loops or its length.</summary>
		public static string Note(StageAnimation animation, ICollection<string> flipbookOwn)
		{
			if (animation.kind == StageAnimationKinds.Missing)
			{
				return StudioText.Get("workbench.animation.missing");
			}
			if (animation.kind == StageAnimationKinds.Fallback)
			{
				string instead = Instead(animation.plays ?? animation.name, flipbookOwn);
				return instead == null ? StudioText.Get("workbench.animation.stand_in") : StudioText.Get("workbench.animation.uses_instead", ("animation", BodyLabel(instead)));
			}
			if (animation.loops)
			{
				return StudioText.Get("workbench.animation.loops");
			}
			return StudioText.Get("workbench.animation.seconds", ("seconds", animation.seconds.ToString("0.0", CultureInfo.InvariantCulture)));
		}

		/// <summary>The body's animation a flipbook plays for one it lacks, as the game's flipbook plays it (StageActor.FlipbookPlays: the main animation a view's own name stands for, Bruxa's VoodooBlast her Attack, else the game's next step nearer Stand until one it has), or that first step when its animations aren't known.</summary>
		public static string Instead(string sequence, ICollection<string> flipbookOwn)
		{
			return StageActor.FlipbookPlays(sequence, flipbookOwn);
		}

		/// <summary>A body's animation (by its rig's name: Stand, SpellCastA) in everyday words.</summary>
		public static string BodyLabel(string sequence)
		{
			return sequence == "Stand" ? ArtWords.Animation("Stand") : Label(sequence);
		}
	}
}
