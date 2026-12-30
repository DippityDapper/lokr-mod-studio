using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench session's part for the game's own heroes and enemies a mod changes (GameUnitPatches): the game's own as it ships (what "What's different from" compares with), its name, how saving writes it (only what differs from the game's, or the whole unit under its id) and how many of the game's values it changes now.</summary>
	public sealed partial class WorkbenchSession
	{
		private CharacterDraft gameStart;

		/// <summary>Whether the character is one of the game's own the mod changes.</summary>
		public bool ChangesGame => GameUnitPatches.ChangesGame(Draft);

		/// <summary>The game's own as it ships (its patch, roster patch and words of the mod's left out), read once; null when the character isn't one of the game's.</summary>
		public CharacterDraft GameStart => ChangesGame ? gameStart ?? (gameStart = CharacterFiles.GameOriginal(Draft, Source)) : null;

		/// <summary>The game's own name for it (its English words), or its id.</summary>
		public string GameName => GameStart?.Name.InEnglish ?? CharacterStart.NameOf(Source, Draft.Levels.Count > 0 ? Draft.Levels[0].UnitId : Draft.Id);

		/// <summary>Whether saving states it whole (the same id replaced), rather than only what differs from the game's.</summary>
		public bool SavedWhole => GameUnitPatches.IsWhole(Draft);

		/// <summary>Saves it whole from now (the same id replaced) or as what differs from the game's: a change of its own, undone like any other.</summary>
		public void SaveWhole(bool whole)
		{
			if (GameUnitPatches.SetWhole(Draft, whole))
			{
				Touch(WorkbenchChange.Name);
			}
		}

		/// <summary>How many of the game's values it changes as saving would write it now.</summary>
		public int GameChangeCount => GameUnitPatches.ChangeCount(Draft, Source);

		/// <summary>The patch it is saved in, as the mod's own path (units/....patch.json), or null.</summary>
		public string GameFileShown => ChangesGame ? CharacterFiles.Relative(ModRoot, GameUnitPatches.FileOf(Draft)) : null;
	}
}
