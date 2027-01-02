using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Walk around it (L5): the place as the screen holds it, unsaved, in the fight box with one hero alone on it, played by the game's own fight code with nothing ending it.</summary>
	public sealed partial class BattlefieldScreen
	{
		private ThemedButton walk;

		/// <summary>Walk around it, or null before the screen is laid out.</summary>
		public ThemedButton WalkButton => walk;

		private void WalkCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Walk around it");
			UiAnchors.Register("battlefield.walk_card", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.walk"));
			WordsUi.Note(card.transform, StudioText.Get("battlefield.walk.note"));
			walk = UiAnchors.Register("battlefield.walk", WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.walk.button"), () => WalkAroundIt(), ButtonKind.Go, 220f, 42f));
			walk.name = "Walk around it";
		}

		/// <summary>Opens the fight box with Gerald alone on the place as the screen holds it (its board.json unsaved); the page, or null outside the app.</summary>
		public QuickFightPage WalkAroundIt()
		{
			if (app == null)
			{
				return null;
			}
			StudioEvents.Raise("battlefield.walk", ("battlefield", draft.Id));
			return QuickFightPage.WalkAround(app, draft.ModRoot, draft.Id, draft.FilePath, draft.Text());
		}
	}
}
