using System.Linq;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench's way into an enemy's AI: a "How it fights" button (marked when one of its abilities would never be used) opening CharacterAiDialog.</summary>
	public static class AiCharacterButton
	{
		/// <summary>Adds the button under a parent for an enemy (nothing for a hero).</summary>
		public static ThemedButton Add(UnityEngine.Transform parent, StudioApp app, WorkbenchSession session)
		{
			if (session == null || session.Draft.Kind != CharacterKind.Enemy)
			{
				return null;
			}
			bool problem = session.Content != null && AiLookup.NeverUsed(session.Draft, session.Content).Any();
			ThemedButton button = UiAnchors.Register("workbench.ai", WorkbenchUi.Small(parent, problem ? StudioText.Get("ai.character.button_problem") : StudioText.Get("ai.character.button"), () => app.ShowDialog(new CharacterAiDialog(session)), problem ? ButtonKind.Danger : ButtonKind.Plain, 64f, 34f));
			button.gameObject.name = "How it fights";
			return button;
		}
	}
}
