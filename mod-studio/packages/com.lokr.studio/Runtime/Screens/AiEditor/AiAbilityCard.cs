using System.Linq;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's "How enemies use it" card (in its side column, under the list): what its AI goes for in a sentence (its preset's name beside, the mod's named brain it uses, or for a move skill the brain of its own its moves are weighed with), the check that enemies will never use it (no AI, or one the game can't read; an error when an enemy tries it on the screen, else a note), and Change opening the AI editor over the screen; it follows the ability as it changes.</summary>
	public sealed class AiAbilityCard
	{
		/// <summary>The most lines what its AI goes for takes (a long ability name in it shortened with "…", whole on hover).</summary>
		public const int GistLines = 3;

		private readonly StudioApp app;

		private readonly AbilitySentenceScreen screen;

		private RectTransform box;

		private AiAbilityCard(StudioApp app, AbilitySentenceScreen screen)
		{
			this.app = app;
			this.screen = screen;
		}

		/// <summary>Lays the card out under a parent of the screen's side column.</summary>
		public static AiAbilityCard Build(Transform parent, StudioApp app, AbilitySentenceScreen screen)
		{
			AiAbilityCard card = new AiAbilityCard(app, screen);
			card.box = (RectTransform)Ui.Card(parent, Ui.Pad(14, 14, 12, 14), 6f).transform;
			card.box.gameObject.name = "How enemies use it";
			AbilityEditor editor = screen.Editor;
			if (editor != null)
			{
				editor.Changed += card.Fill;
				card.box.gameObject.AddComponent<AiHook>().Gone = () => editor.Changed -= card.Fill;
			}
			card.Fill();
			return card;
		}

		/// <summary>Whether the unit trying the ability on the screen is an enemy (the AI plays it): a mod's enemy character, or a unit of the game's that isn't a hero.</summary>
		private bool TriedByAnEnemy()
		{
			string unit = screen.Editor?.Caster?.UnitId;
			if (string.IsNullOrEmpty(unit))
			{
				return false;
			}
			WorkbenchSession character = WorkbenchSession.Kept(screen.Editor.ModRoot).FirstOrDefault(s => s.CastUnit == unit || s.Draft.LevelIds.Contains(unit));
			if (character != null)
			{
				return character.Draft.Kind == CharacterKind.Enemy;
			}
			CatalogueUnit known = screen.Live?.Content?.Catalogue.Unit(unit);
			return known != null && !known.hero;
		}

		private void Fill()
		{
			if (box == null)
			{
				return;
			}
			AiUi.Clear(box);
			AbilityEditor editor = screen.Editor;
			if (editor == null)
			{
				return;
			}
			Ui.Text(box, NameLines.LastWords(StudioText.Get("ai.card.title")), 19f, true, "text");
			string opensOn = AbilityAiDialog.OpensOn(editor.Draft);
			string named = AiAbility.NameOfField(opensOn);
			AiBrain brain = named != null ? AiAbility.Of(editor.Draft, opensOn) : AiAbility.Of(editor.Draft) ?? (AiAbility.Parent(editor.Draft) != null ? AiLookup.Of(screen.Live?.Content, editor.Draft.Id).Brain : null);
			AiGist gist = AiSummary.Of(brain, AiLookup.Helps(editor.Draft));
			string name = string.IsNullOrWhiteSpace(editor.Name) ? editor.Draft.Id : editor.Name;
			if (named != null)
			{
				bool namedByAnAction = AiNamed.Users(editor.Draft.IsAdvanced ? editor.Draft.Original : null, named).Count > 0;
				string said = brain != null ? StudioText.Get("ai.card.named", ("brain", named)) : namedByAnAction ? StudioText.Get("ai.card.named_missing", ("brain", named)) : StudioText.Get("ai.card.no_brain");
				Ui.Text(box, said, 16f, true, brain == null ? "error" : "accent");
			}
			else if (editor.Draft.SharedBrain != null)
			{
				Ui.Text(box, StudioText.Get("ai.card.shared", ("brain", editor.Draft.SharedBrain)), 16f, true, "accent");
			}
			else if (gist.Preset.HasValue)
			{
				Ui.Text(box, AiWords.Preset(gist.Preset.Value), 16f, true, "accent");
			}
			bool never = gist.Focus == AiFocus.None || gist.Focus == AiFocus.Broken;
			NameLines.On(Ui.Text(box, "", 16f, false, never ? "error" : "text"), GistLines).Show(AiWords.Gist(gist, name), name);
			if (never && TriedByAnEnemy())
			{
				Ui.Text(box, gist.Focus == AiFocus.Broken ? StudioText.Get("ai.card.problem") : StudioText.Get("ai.card.never_used"), 16f, true, "error");
			}
			HorizontalLayoutGroup buttons = Ui.Row(box, 8f);
			UiAnchors.Register("ability.ai", WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.card.change"), () => AbilityAiDialog.Over(app, screen), never ? ButtonKind.Primary : ButtonKind.Plain, 90f, 40f));
			Ui.Space(buttons.transform);
		}
	}
}
