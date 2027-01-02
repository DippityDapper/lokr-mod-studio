using System;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Game.Encounters;

namespace Ironhide.Legends.Model.Content.Encounters
{
	/// <summary>An encounter file's "music" (content API 3.32): the track the fight starts with (one of the game's songs or a mod's, as PlayMusic names one), or "none" for a fight that starts in silence; without it, the game's default (the music prefab its init loads, else the forest's outside song). A later room's file with music of its own plays it as that room begins.</summary>
	public static class EncounterMusic
	{
		/// <summary>The field's name.</summary>
		public const string Field = "music";

		/// <summary>The value for silence.</summary>
		public const string None = "none";

		/// <summary>The field's value: a track's name or None; throws FormatException for anything else.</summary>
		public static string Parse(JSONNode value)
		{
			if (value == null || !value.IsString || string.IsNullOrWhiteSpace(value.Value))
			{
				throw new FormatException("music is a track's name (one of the game's songs or the mod's assets/music/<name>.ogg) or \"none\" for silence; found " + value);
			}
			return value.Value;
		}

		/// <summary>What's wrong with a music value, in words (the track checked by FightViewFacts.TrackProblem where the view has said how), or null.</summary>
		public static string Problem(JSONNode value)
		{
			try
			{
				string track = Parse(value);
				return track == None ? null : FightViewFacts.TrackProblem?.Invoke(track);
			}
			catch (FormatException exception)
			{
				return exception.Message;
			}
		}
	}
}
