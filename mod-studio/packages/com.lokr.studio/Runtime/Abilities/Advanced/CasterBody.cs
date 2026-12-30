using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>What a caster's body has that an ability's names point to (F3's pickers): its attach points (where effects and shots start or land: unitPosition(%X, #CastPoint)) and each animation's moments (the events it fires, which PlayActivityAnimation's Events wait for); read from the mod's flipbook when the body is one (its flipbook.json, or the game's defaults for one), else from the game's animation timelines of its view (its rig's, a mod's rig included), else the usual ones every body has.</summary>
	public sealed class CasterBody
	{
		/// <summary>The attach points every unit's body has, in the order shown.</summary>
		public static readonly string[] UsualPoints = Art.FlipbookDetails.MainPoints;

		/// <summary>The moments the fight waits for on an ability's animation, in their order.</summary>
		public static readonly string[] UsualMoments = { Art.FlipbookDetails.Start, Art.FlipbookDetails.Action, Art.FlipbookDetails.End };

		/// <summary>Its attach points by name, the usual ones first (in UsualPoints' order), then its own by name.</summary>
		public List<string> Points = new List<string>();

		/// <summary>Each animation's moments by its name (its events, the usual ones first, each once).</summary>
		public Dictionary<string, List<string>> Moments = new Dictionary<string, List<string>>(StringComparer.Ordinal);

		/// <summary>Whether it was read from the body (else it is the usual points and no animation's moments).</summary>
		public bool Known;

		/// <summary>An animation's moments, or the usual ones when the body's aren't known or it hasn't that animation.</summary>
		public List<string> MomentsOf(string animation)
		{
			return animation != null && Moments.TryGetValue(animation, out List<string> found) && found.Count > 0 ? found : UsualMoments.ToList();
		}

		/// <summary>The body of a unit of a content (modRoot: the mod whose flipbook it may be drawn by); the usual points when the content has no such unit or its body can't be read.</summary>
		public static CasterBody Of(StudioContent content, string unitId, string modRoot = null)
		{
			CasterBody body = new CasterBody();
			try
			{
				UnitDefinition definition = content?.Unit(unitId);
				string rig = definition?.metaExo;
				string flipbook = string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(rig) ? null : System.IO.Path.Combine(modRoot, "assets", "units", rig);
				if (flipbook != null && Art.FlipbookDetails.Is(flipbook))
				{
					Art.FlipbookDetails details = Art.FlipbookDetails.Read(flipbook);
					body.Add(details.Points.Select(p => p.Name));
					foreach (Art.FlipbookAnimation animation in details.Animations)
					{
						body.AddMoments(animation.Name, animation.Events.Keys);
					}
					body.Known = true;
				}
				else if (definition != null)
				{
					UnitAnimationTimelines timelines;
					using (content.Use())
					{
						timelines = UnitAnimationTimelines.For(definition.kind, rig);
					}
					if (timelines != null)
					{
						body.Add(timelines.initialAttachPoints.Select(p => p.name).Concat(timelines.sequences.SelectMany(s => s.attachPointNames)));
						foreach (AnimationControllerTimeline controller in timelines.controllers.Where(c => !string.IsNullOrEmpty(c.name)))
						{
							IEnumerable<string> events = controller.timedEvents.Select(e => e.eventName);
							foreach (string sequence in new[] { controller.sequenceName }.Concat(controller.angledSequences.Select(a => a.sequenceName)).Where(n => !string.IsNullOrEmpty(n)))
							{
								ExoSequenceTimeline found = timelines.FindSequence(controller.dataAsset, sequence);
								if (found != null)
								{
									events = events.Concat(found.frameEvents.SelectMany(f => f.events));
								}
							}
							if (!string.IsNullOrEmpty(controller.endEvent))
							{
								events = events.Concat(new[] { controller.endEvent });
							}
							body.AddMoments(controller.name, events);
						}
						body.Known = true;
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVANCED the body of " + unitId + " couldn't be read: " + exception.Message);
			}
			if (body.Points.Count == 0)
			{
				body.Add(UsualPoints);
			}
			return body;
		}

		private void Add(IEnumerable<string> names)
		{
			List<string> all = Points.Concat(names.Where(n => !string.IsNullOrEmpty(n))).Distinct(StringComparer.Ordinal).ToList();
			Points = UsualPoints.Where(all.Contains).Concat(all.Where(n => !UsualPoints.Contains(n)).OrderBy(n => n, StringComparer.Ordinal)).ToList();
		}

		private void AddMoments(string animation, IEnumerable<string> events)
		{
			List<string> had = Moments.TryGetValue(animation, out List<string> list) ? list : new List<string>();
			List<string> all = had.Concat(events.Where(e => !string.IsNullOrEmpty(e))).Distinct(StringComparer.Ordinal).ToList();
			Moments[animation] = UsualMoments.Where(all.Contains).Concat(all.Where(e => !UsualMoments.Contains(e))).ToList();
		}
	}
}
