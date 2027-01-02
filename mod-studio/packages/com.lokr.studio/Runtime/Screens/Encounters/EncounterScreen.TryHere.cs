namespace Lokr.Studio
{
	/// <summary>Try it in Mod Studio (L5): the fight as the screen holds it played in the fight box on its battlefield by the game's own fight code, no game needed and nothing saved.</summary>
	public sealed partial class EncounterScreen
	{
		private ThemedButton tryHere;

		/// <summary>Try it in Mod Studio, or null before the screen is laid out.</summary>
		public ThemedButton TryHereButtonShown => tryHere;

		private void TryHereButton(UnityEngine.Transform row)
		{
			tryHere = UiAnchors.Register("encounter.try_here", WorkbenchUi.Small(row, StudioText.Get("encounters.try_here.button"), () => TryHere(), ButtonKind.Plain, 220f, 42f));
			tryHere.name = "Try it in Mod Studio";
			tryHere.interactable = TryHereWhyNot() == null;
			Ui.WhyDisabled(tryHere, () => StudioText.Sentence(TryHereWhyNot() ?? ""));
		}

		/// <summary>Why Try it in Mod Studio can't run now, in words (a fight the game's loader wouldn't load), or null.</summary>
		public string TryHereWhyNot()
		{
			return Problems.Count > 0 ? StudioText.Get("encounters.try.why.problems") : null;
		}

		/// <summary>Plays the fight as the screen holds it in the fight box (its unsaved files laid over the mod, its file as the game reads it, the party a headless fight plays, the legend by hand); the page, or null when it can't.</summary>
		public QuickFightPage TryHere()
		{
			if (TryHereWhyNot() != null || app == null)
			{
				return null;
			}
			StudioEvents.Raise("encounter.try_here", ("encounter", draft.Id));
			return QuickFightPage.TryFight(app, draft.ModRoot, draft.Id, Party(), draft.Edits(), draft.AsGameReads()?.ToString());
		}
	}
}
