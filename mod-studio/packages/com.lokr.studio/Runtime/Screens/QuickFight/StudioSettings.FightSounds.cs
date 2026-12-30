using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's settings for the fight box: its own sounds (Sounds.FightSounds), apart from the interface's sounds and the sound previews, and whether End turn asks twice as the game's does.</summary>
	public static partial class StudioSettings
	{
		/// <summary>The key of the fight box's loudness.</summary>
		private const string FightVolumeKey = "fightVolume";

		/// <summary>The key of the fight box being muted.</summary>
		private const string FightMutedKey = "fightMuted";

		/// <summary>How loud the fight box plays its fight's sounds, 0 to 1 (0.7 until set); setting it saves the file.</summary>
		public static float FightVolume
		{
			get
			{
				return Settings.HasKey(FightVolumeKey) && Settings[FightVolumeKey].IsNumber ? Mathf.Clamp01(Settings[FightVolumeKey].AsFloat) : 0.7f;
			}
			set
			{
				Settings[FightVolumeKey] = Mathf.Round(Mathf.Clamp01(value) * 100f) / 100f;
				Save();
			}
		}

		/// <summary>The key of the fight box's End turn ending at the first press.</summary>
		private const string FightEndAtOnceKey = "fightEndTurnAtOnce";

		/// <summary>Whether the fight box's End turn asks for a second press, as the game's does (true until turned off; kept in the file only when off); setting it saves the file.</summary>
		public static bool FightEndTurnTwice
		{
			get
			{
				return !(Settings.HasKey(FightEndAtOnceKey) && Settings[FightEndAtOnceKey].AsBool);
			}
			set
			{
				if (value)
				{
					Settings.Remove(FightEndAtOnceKey);
				}
				else
				{
					Settings[FightEndAtOnceKey] = true;
				}
				Save();
			}
		}

		/// <summary>Whether the fight box is muted (kept in the file only when it is); setting it saves the file.</summary>
		public static bool FightMuted
		{
			get
			{
				return Settings.HasKey(FightMutedKey) && Settings[FightMutedKey].AsBool;
			}
			set
			{
				if (value)
				{
					Settings[FightMutedKey] = true;
				}
				else
				{
					Settings.Remove(FightMutedKey);
				}
				Save();
			}
		}
	}
}
