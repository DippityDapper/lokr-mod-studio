using System;
using System.Collections.Generic;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The fight's units' portraits for the turn order, as the game draws its initiative bar's (PortraitInitiative.SetExoSkeletonPortrait): the unit's body in its PortraitInitiative pose, else its Portrait, else StandStatic, frame 0, inside the initiative frame round its origin (raised to the head of a body standing on its origin, as the hero section draws a mod hero's: HeroPortraitPainter.Start), drawn with the game's own unit view (a mod's rig or flipbook swapped in); kept per content and unit, drawn one a frame as they are asked for (Tick), null until then and outside Play (the bar then shows the unit's initials).</summary>
	public static class QuickFightPortraits
	{
		/// <summary>A portrait's size in pixels.</summary>
		public const int Side = 112;

		private static readonly Dictionary<string, Texture2D> drawn = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

		private static readonly List<(StudioContent content, string unit)> wanted = new List<(StudioContent, string)>();

		private static StudioContent forContent;

		private static int forVersion = -1;

		/// <summary>How many portraits were drawn since the program started (tests).</summary>
		public static int Drawn { get; private set; }

		/// <summary>A unit's portrait in a content when it is drawn (null until then: asked for, it is drawn on a later Tick; null for good when the body can't be drawn).</summary>
		public static Texture2D Of(StudioContent content, string unit)
		{
			if (content == null || string.IsNullOrEmpty(unit))
			{
				return null;
			}
			Forget(content);
			if (drawn.TryGetValue(unit, out Texture2D texture))
			{
				return texture;
			}
			if (Application.isPlaying && !wanted.Exists(w => w.unit == unit))
			{
				wanted.Add((content, unit));
			}
			return null;
		}

		/// <summary>Whether a unit's portrait was tried (drawn, or found not drawable).</summary>
		public static bool Tried(StudioContent content, string unit)
		{
			Forget(content);
			return unit != null && drawn.ContainsKey(unit);
		}

		/// <summary>Draws the next portrait asked for (one a frame); whether it drew one.</summary>
		public static bool Tick()
		{
			if (wanted.Count == 0)
			{
				return false;
			}
			(StudioContent content, string unit) next = wanted[0];
			wanted.RemoveAt(0);
			if (next.content != forContent || drawn.ContainsKey(next.unit))
			{
				return false;
			}
			drawn[next.unit] = Draw(next.content, next.unit);
			Drawn++;
			return true;
		}

		/// <summary>Forgets the portraits drawn when the content isn't the one they were drawn in (another content, or this one read again).</summary>
		private static void Forget(StudioContent content)
		{
			if (content == forContent && content.Version == forVersion)
			{
				return;
			}
			foreach (Texture2D texture in drawn.Values)
			{
				if (texture != null && Application.isPlaying)
				{
					UnityEngine.Object.Destroy(texture);
				}
				else if (texture != null)
				{
					UnityEngine.Object.DestroyImmediate(texture);
				}
			}
			drawn.Clear();
			wanted.Clear();
			forContent = content;
			forVersion = content.Version;
		}

		private static Texture2D Draw(StudioContent content, string unit)
		{
			try
			{
				using (HeroPortraitPainter painter = HeroPortraitPainter.Of(content, unit))
				{
					if (!painter.CanDraw)
					{
						return null;
					}
					(string animation, int frame) = painter.PoseOf(PortraitPlace.Initiative, null);
					PortraitArea area = painter.Start(PortraitPlace.Initiative, null);
					PortraitArea square = CharacterPortraits.FitTo(area, 1.0);
					ArtImage image = painter.Draw(animation, frame, square, Side, Side);
					return image == null ? null : HeroPortraitsPanel.Texture(image, "Turn order " + unit);
				}
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT no portrait for " + unit + ": " + exception.Message);
				return null;
			}
		}
	}
}
