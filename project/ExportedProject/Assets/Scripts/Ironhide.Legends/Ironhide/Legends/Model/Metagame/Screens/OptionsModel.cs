namespace Ironhide.Legends.Model.Metagame.Screens
{
	/// <summary>The options window's logic: the audio settings as its buttons and sliders change them (a sound switched off keeps its volume to come back to, a slider at 0 switches it off and above 0 on), which buttons it shows where it is opened (the title screen, the atlas, an adventure's map, a fight) and how its leave and forfeit buttons read (a tutorial still to play leaves; otherwise to the atlas, to the menu, or a forfeit), what leaving or forfeiting asks first, and skipping the tutorial. Runs headless; UIOptions draws it and keeps its dialogs, comics and scene changes.</summary>
	public sealed class OptionsModel
	{
		/// <summary>Where the window is opened.</summary>
		public enum Context
		{
			Global,
			MainMenu,
			Atlas,
			Map,
			Fight
		}

		/// <summary>What leaving asks first.</summary>
		public enum LeaveQuestion
		{
			/// <summary>A tutorial still to play: to the menu, or skip it.</summary>
			ExitOrSkipTutorial,

			/// <summary>On an adventure's map: back to the atlas?</summary>
			ExitToAtlas,

			/// <summary>Anywhere else: back to the menu?</summary>
			LeaveToMenu
		}

		/// <summary>What forfeiting asks first.</summary>
		public enum ForfeitQuestion
		{
			/// <summary>An arena fight is left at once.</summary>
			AbandonArena,

			/// <summary>A tutorial still to play: leave it, or skip it.</summary>
			ExitOrSkipTutorial,

			/// <summary>An adventure: leave it, losing its progress?</summary>
			LeaveAdventure
		}

		/// <summary>Where the audio settings are kept: the game's (GameAudio), or a test's own.</summary>
		public interface IAudioSettings
		{
			bool MusicOn { get; set; }

			float MusicVolume { get; set; }

			/// <summary>The volume music had when switched off, to come back to.</summary>
			float LastMusicVolume { get; set; }

			bool SoundOn { get; set; }

			float SoundVolume { get; set; }

			/// <summary>The volume sounds had when switched off, to come back to.</summary>
			float LastSoundVolume { get; set; }
		}

		/// <summary>The game's audio settings (SROptions' container, which keeps them).</summary>
		public sealed class GameAudio : IAudioSettings
		{
			private static SRDebuggerOptions.SROptionsDefaultContainer Settings => SROptions.Current.DefaultContainer;

			public bool MusicOn
			{
				get => Settings.IsMusicOn;
				set => Settings.IsMusicOn = value;
			}

			public float MusicVolume
			{
				get => Settings.MusicVolume;
				set => Settings.MusicVolume = value;
			}

			public float LastMusicVolume
			{
				get => Settings.LastKnownMusicVolume;
				set => Settings.LastKnownMusicVolume = value;
			}

			public bool SoundOn
			{
				get => Settings.IsSoundFXOn;
				set => Settings.IsSoundFXOn = value;
			}

			public float SoundVolume
			{
				get => Settings.SoundFXVolume;
				set => Settings.SoundFXVolume = value;
			}

			public float LastSoundVolume
			{
				get => Settings.LastKnownSoundFxVolume;
				set => Settings.LastKnownSoundFxVolume = value;
			}
		}

		private readonly MetagameManager metagame;

		/// <summary>The window opened somewhere (its metagame null on the title screen), over audio settings.</summary>
		public OptionsModel(Context where, MetagameManager metagame, IAudioSettings audio)
		{
			Where = where;
			this.metagame = metagame;
			Audio = audio;
		}

		public Context Where { get; }

		public IAudioSettings Audio { get; }

		/// <summary>Whether the current run is a tutorial still to be played (then leaving and forfeiting offer to skip it).</summary>
		public bool TutorialToPlay => metagame != null && metagame.Player.AdventureManager.IsCurrentRunTutorial() && metagame.Player.AdventureManager.NeedsToPlayTutorial();

		/// <summary>Whether it shows the leave button: on the atlas and an adventure's map.</summary>
		public bool ShowsLeave => Where == Context.Atlas || Where == Context.Map;

		/// <summary>Whether it shows the forfeit button: in a fight (or anywhere unknown).</summary>
		public bool ShowsForfeit => Where == Context.Fight || Where == Context.Global;

		/// <summary>Whether it shows the language button: on the title screen and the atlas.</summary>
		public bool ShowsLanguage => Where == Context.MainMenu || Where == Context.Atlas;

		/// <summary>Whether it shows the video settings: on the title screen.</summary>
		public bool ShowsVideoSettings => Where == Context.MainMenu;

		/// <summary>Whether it shows the button that quits the game: on a desktop, and on the title screen and the atlas.</summary>
		public bool ShowsExitToDesktop(bool desktop)
		{
			return desktop || Where == Context.MainMenu || Where == Context.Atlas;
		}

		/// <summary>The leave button's text key: to the menu from the atlas; from a map to the atlas, or leave for a tutorial still to play; in a fight a forfeit, or leave for that tutorial; null on the title screen.</summary>
		public string LeaveLabel
		{
			get
			{
				switch (Where)
				{
					case Context.MainMenu:
						return null;
					case Context.Atlas:
						return "BUTTON_MENU";
					case Context.Map:
						return TutorialToPlay ? "BUTTON_LEAVE" : "BUTTON_ATLAS";
					default:
						return TutorialToPlay ? "BUTTON_LEAVE" : "BUTTON_FORFEIT";
				}
			}
		}

		/// <summary>The forfeit button's text key: in a fight a forfeit, or leave for a tutorial still to play; null elsewhere.</summary>
		public string ForfeitLabel => Where == Context.MainMenu || Where == Context.Atlas || Where == Context.Map ? null : TutorialToPlay ? "BUTTON_LEAVE" : "BUTTON_FORFEIT";

		/// <summary>What leaving asks first: a tutorial still to play, to the menu or skip it; on an adventure's map, back to the atlas; anywhere else, back to the menu.</summary>
		public LeaveQuestion Leave(bool onMap)
		{
			if (TutorialToPlay)
			{
				return LeaveQuestion.ExitOrSkipTutorial;
			}
			return onMap ? LeaveQuestion.ExitToAtlas : LeaveQuestion.LeaveToMenu;
		}

		/// <summary>What forfeiting asks first: an arena fight is left at once; a tutorial still to play, leave or skip it; an adventure, leave it?</summary>
		public ForfeitQuestion Forfeit()
		{
			if (metagame.Player.AdventureManager.IsPlayingArena)
			{
				return ForfeitQuestion.AbandonArena;
			}
			return TutorialToPlay ? ForfeitQuestion.ExitOrSkipTutorial : ForfeitQuestion.LeaveAdventure;
		}

		/// <summary>Skips the tutorial, and with deleteRun deletes its run too (from its map; a fight abandons it its own way).</summary>
		public void SkipTutorial(bool deleteRun)
		{
			metagame.Player.AdventureManager.SkipTutorial();
			if (deleteRun)
			{
				metagame.SaveGameManager.DeleteRun();
			}
		}

		/// <summary>Remembers the volumes as the window opens, to come back to when a sound is switched off and on again.</summary>
		public void Opened()
		{
			Audio.LastMusicVolume = Audio.MusicVolume;
			Audio.LastSoundVolume = Audio.SoundVolume;
		}

		/// <summary>Switches music on or off (its button): switched off, it keeps its volume to come back to; returns where the slider goes (0 when off; when on, the kept volume if it was at 0), as the slider's own change then sets the volume.</summary>
		public float ToggleMusic(float slider)
		{
			if (Audio.MusicOn)
			{
				Audio.LastMusicVolume = Audio.MusicVolume;
			}
			Audio.MusicOn = !Audio.MusicOn;
			return Slider(slider, Audio.MusicOn, Audio.LastMusicVolume);
		}

		/// <summary>Switches sounds on or off (its button), as ToggleMusic does music.</summary>
		public float ToggleSound(float slider)
		{
			if (Audio.SoundOn)
			{
				Audio.LastSoundVolume = Audio.SoundVolume;
			}
			Audio.SoundOn = !Audio.SoundOn;
			return Slider(slider, Audio.SoundOn, Audio.LastSoundVolume);
		}

		/// <summary>Sets music's volume (its slider): at 0 it switches music off, above 0 on; returns whether it switched.</summary>
		public bool SetMusicVolume(float value)
		{
			Audio.MusicVolume = value;
			if ((value == 0f && Audio.MusicOn) || (value > 0f && !Audio.MusicOn))
			{
				Audio.MusicOn = !Audio.MusicOn;
				return true;
			}
			return false;
		}

		/// <summary>Sets sounds' volume (its slider), as SetMusicVolume does music's.</summary>
		public bool SetSoundVolume(float value)
		{
			Audio.SoundVolume = value;
			if ((value == 0f && Audio.SoundOn) || (value > 0f && !Audio.SoundOn))
			{
				Audio.SoundOn = !Audio.SoundOn;
				return true;
			}
			return false;
		}

		private static float Slider(float slider, bool on, float kept)
		{
			if (on)
			{
				return slider == 0f ? kept : slider;
			}
			return slider > 0f ? 0f : slider;
		}
	}
}
