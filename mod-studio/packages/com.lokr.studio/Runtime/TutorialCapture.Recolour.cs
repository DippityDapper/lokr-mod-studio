using System;
using System.Collections;
using System.Linq;
using Lokr.Studio.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Tutorial 7's recolour pictures, taken last so nothing they change shows in the others: Proto Marksman on the workbench with Recolour open, its white swapped for a green picked in the colour picker (open under the swatch) and the stage drawing it; then Save as a recoloured copy, the caption naming the copy, the mod's page listing it.</summary>
	public static partial class TutorialCapture
	{
		/// <summary>The green tutorial 7 picks for Proto Marksman's white (the picker's 120° hue in its second shade).</summary>
		public static string RecolourGreen => "#" + HeroColourDialog.Picks()[HeroColourDialog.Hues.Length + Array.IndexOf(HeroColourDialog.Hues, 120)];

		/// <summary>Tutorial 7's recolour steps on Proto Marksman (the mod's character of that name), pictured.</summary>
		private static IEnumerator RecolourPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			string marksman = Lokr.Studio.Characters.CharacterFiles.In(raiders.Root).FirstOrDefault(id => id.StartsWith("ProtoMarksman", StringComparison.Ordinal));
			if (!Step(marksman != null, "Proto Marksman found for the recolour pictures", failures))
			{
				yield break;
			}
			WorkbenchSession session = WorkbenchSession.Of(raiders.Root, marksman, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(session);
			app.Show(page);
			yield return Until(() =>
			{
				session.Poll();
				return session.CanRecolourArt;
			}, 30f);
			yield return Settle(1.5f);
			page.WaysIn?.SetGuiding(false);
			ThemedButton open = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Recolour button" && Under(b.transform, "Recolour art"));
			if (!Step(open != null, "Recolour on Proto Marksman's body panel", failures))
			{
				yield break;
			}
			open.onClick.Invoke();
			yield return Settle(0.5f);
			Button white = app.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Colour now" && Under(b.transform, "Swatch #fffcfc"));
			if (!Step(white != null, "the white swatch's colour", failures))
			{
				yield break;
			}
			white.onClick.Invoke();
			yield return Settle(0.4f);
			Button green = app.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Pick " + RecolourGreen);
			if (!Step(green != null, "the picker's green " + RecolourGreen, failures))
			{
				yield break;
			}
			green.onClick.Invoke();
			yield return Until(() =>
			{
				session.Poll();
				return session.ArtReport != null && session.ArtReport.Recoloured;
			}, 30f);
			yield return Settle(1.5f);
			Step(session.ArtRecolour.SwapOf("#fffcfc") == RecolourGreen && session.ArtReport.Recoloured, "Proto Marksman's white drawn green", failures);
			yield return Shot(folder, "t07-recolour", failures);
			ThemedButton copy = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Save as a recoloured copy");
			if (!Step(copy != null, "Save as a recoloured copy", failures))
			{
				yield break;
			}
			copy.onClick.Invoke();
			yield return Until(() =>
			{
				session.Poll();
				return session.ArtRecolour.Identity && session.ArtReport != null && !session.ArtReport.Recoloured;
			}, 30f);
			yield return Settle(1.0f);
			Step(session.ArtRecolour.Identity, "Proto Marksman back to its own colours after the copy", failures);
			yield return Shot(folder, "t07-recoloured-copy", failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.8f);
			yield return Shot(folder, "t07-recoloured-mod", failures);
			session.Forget();
		}
	}
}
