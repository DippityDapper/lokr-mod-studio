using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.View.Game.FX;
using Ironhide.Legends.View.Game.Units;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a body on the stage has, for BodyNeedChecks (F1b): each animation its view can be asked for (by the fight's name) with how the body has it, the body's animation that really plays (a flipbook's stand-in: the one it draws, StageActor.FlipbookPlays), the moments that animation's frames fire as the game plays it (its rig's sequence, a stand-in's included; unknown for a view's own controller that isn't the body's frames) and the attach points on them, a mod body's own animations its view has no controller for yet among them (StageActor.BodyOwn: the game gives the view one when an ability asks for it); and every point on the body. Read from the actor the stage drew, so it is what the game plays (F1a's controllers for a mod body's own animations its view lacks among them).</summary>
	public static class StageBodyFacts
	{
		/// <summary>The facts of an actor's body: ownArt says its points and timing can be changed (the mod's flipbook or rig), artFile that it is drawn from an art file that can be opened, roles that its animations can play as the game's (Plays as); null without an actor.</summary>
		public static BodyFacts Of(StageActor actor, bool ownArt, bool artFile, bool roles)
		{
			if (actor == null)
			{
				return null;
			}
			BodyFacts facts = new BodyFacts { OwnArt = ownArt, ArtFile = artFile, Roles = roles };
			ExoSkeletonDataAsset rig = actor.Rig;
			Dictionary<string, Ironhide.ExoSkeleton.Animation> sequences = new Dictionary<string, Ironhide.ExoSkeleton.Animation>(StringComparer.Ordinal);
			foreach (Ironhide.ExoSkeleton.Animation animation in rig != null && rig.animations != null ? rig.animations : new Ironhide.ExoSkeleton.Animation[0])
			{
				if (animation != null && !string.IsNullOrEmpty(animation.name) && !sequences.ContainsKey(animation.name))
				{
					sequences[animation.name] = animation;
				}
			}
			List<string> points = sequences.Values.SelectMany(PointsOf).Distinct(StringComparer.Ordinal).ToList();
			facts.Points = points.Count > 0 ? points : StageLooks.AttachPoints(actor);
			MasterAnimationController master = actor.View != null ? actor.View.GetComponent<MasterAnimationController>() : null;
			ICollection<string> own = actor.FlipbookOwn;
			foreach (StageAnimation animation in actor.Animations)
			{
				BodyAnimation made = new BodyAnimation { Name = animation.name, Kind = animation.kind };
				facts.Animations[animation.name] = made;
				if (animation.kind == StageAnimationKinds.Missing)
				{
					continue;
				}
				string sequence = animation.plays ?? animation.name;
				made.Plays = animation.kind == StageAnimationKinds.Fallback ? own != null ? StageActor.FlipbookPlays(sequence, own) : Ironhide.Legends.Model.Content.ModFlipbooks.Required : sequence;
				made.Drawn = animation.kind != StageAnimationKinds.Fallback && (own == null || own.Contains(sequence));
				AnimationController controller = master != null && master.HasAnimation(animation.name) ? master.GetAnimationController(animation.name) : null;
				if (controller is ExoSkeletonUnitAnimationController && sequences.TryGetValue(sequence, out Ironhide.ExoSkeleton.Animation frames))
				{
					made.Moments = (frames.frames ?? new AnimationFrame[0]).Where(f => f?.events != null).SelectMany(f => f.events).Where(e => !string.IsNullOrEmpty(e)).Distinct(StringComparer.Ordinal).ToList();
					made.Points = PointsOf(frames).Distinct(StringComparer.Ordinal).ToList();
				}
			}
			foreach (string name in actor.BodyOwn.Where(n => !facts.Animations.ContainsKey(n)))
			{
				BodyAnimation made = new BodyAnimation { Name = name, Kind = StageAnimationKinds.Own, Plays = name, Drawn = true };
				if (sequences.TryGetValue(name, out Ironhide.ExoSkeleton.Animation frames))
				{
					made.Moments = (frames.frames ?? new AnimationFrame[0]).Where(f => f?.events != null).SelectMany(f => f.events).Where(e => !string.IsNullOrEmpty(e)).Distinct(StringComparer.Ordinal).ToList();
					made.Points = PointsOf(frames).Distinct(StringComparer.Ordinal).ToList();
				}
				facts.Animations[name] = made;
			}
			return facts;
		}

		/// <summary>The attach points on an animation's frames, by name.</summary>
		private static IEnumerable<string> PointsOf(Ironhide.ExoSkeleton.Animation animation)
		{
			return (animation?.frames ?? new AnimationFrame[0]).Where(f => f?.attachPoints != null).SelectMany(f => f.attachPoints).Where(p => p != null && !string.IsNullOrEmpty(p.name)).Select(p => p.name);
		}

		private static readonly Dictionary<(int content, int version, string effect), IReadOnlyList<EffectPart>> parts = new Dictionary<(int, int, string), IReadOnlyList<EffectPart>>();

		/// <summary>An effect's parts as the content shows it (the mod's built from its files, else the game's from its bundles: each FXMega action's start and stop moments, its point, whether it shows art or plays a sound), kept per content version; none for an effect the content hasn't.</summary>
		public static IReadOnlyList<EffectPart> PartsOf(StudioContent content, string effect)
		{
			if (content == null || string.IsNullOrEmpty(effect))
			{
				return new EffectPart[0];
			}
			(int, int, string) key = (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(content), content.Version, effect);
			if (parts.TryGetValue(key, out IReadOnlyList<EffectPart> known))
			{
				return known;
			}
			List<EffectPart> found = new List<EffectPart>();
			try
			{
				GameBundles.Ensure();
				GameObject prefab;
				using (content.Use())
				{
					prefab = DataHelper.LoadFXMega(effect);
				}
				FXMegaComponent mega = prefab != null ? prefab.GetComponent<FXMegaComponent>() : null;
				foreach (FXMegaComponentAction action in mega != null && mega.actions != null ? mega.actions : new List<FXMegaComponentAction>())
				{
					if (action != null)
					{
						found.Add(new EffectPart { Start = action.createEventId, Stop = action.removeEventId, Point = action.attachPoint, Shows = action.fxPrefab != null, Sounds = !string.IsNullOrEmpty(action.SoundGroup) });
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_STAGE the parts of effect " + effect + " can't be read: " + exception.Message);
			}
			if (parts.Count > 500)
			{
				parts.Clear();
			}
			parts[key] = found;
			return found;
		}
	}
}
