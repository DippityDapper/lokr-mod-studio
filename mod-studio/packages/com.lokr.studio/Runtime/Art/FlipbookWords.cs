namespace Lokr.Studio
{
	/// <summary>An animation's events and a unit's attach points in everyday words (keys anim_details.event.* and anim_details.point.*): the three the fight listens for (starts, hits, ends) and the four points every unit has (head, chest, cast point, feet); any other by its own name, as the game and the mod's effects name it.</summary>
	public static class FlipbookWords
	{
		/// <summary>An event's everyday name (AbilityAction: "Hits"), else its own.</summary>
		public static string Event(string name)
		{
			switch (name)
			{
				case Art.FlipbookDetails.Start: return StudioText.Get("anim_details.event.start");
				case Art.FlipbookDetails.Action: return StudioText.Get("anim_details.event.action");
				case Art.FlipbookDetails.End: return StudioText.Get("anim_details.event.end");
				default: return name ?? "";
			}
		}

		/// <summary>What an event does in the fight, for its marker's hint, or null for one the fight doesn't listen for.</summary>
		public static string EventMeaning(string name)
		{
			switch (name)
			{
				case Art.FlipbookDetails.Start: return StudioText.Get("anim_details.event.start_means");
				case Art.FlipbookDetails.Action: return StudioText.Get("anim_details.event.action_means");
				case Art.FlipbookDetails.End: return StudioText.Get("anim_details.event.end_means");
				default: return null;
			}
		}

		/// <summary>An attach point's everyday name (CastPoint: "Cast point", Base: "Feet"), else its own.</summary>
		public static string Point(string name)
		{
			switch (name)
			{
				case "Head": return StudioText.Get("anim_details.point.head");
				case "Chest": return StudioText.Get("anim_details.point.chest");
				case "CastPoint": return StudioText.Get("anim_details.point.cast");
				case "Base": return StudioText.Get("anim_details.point.base");
				default: return name ?? "";
			}
		}

		/// <summary>What the game uses an attach point for, or null for one of the mod's own.</summary>
		public static string PointMeaning(string name)
		{
			switch (name)
			{
				case "Head": return StudioText.Get("anim_details.point.head_means");
				case "Chest": return StudioText.Get("anim_details.point.chest_means");
				case "CastPoint": return StudioText.Get("anim_details.point.cast_means");
				case "Base": return StudioText.Get("anim_details.point.base_means");
				default: return null;
			}
		}
	}
}
