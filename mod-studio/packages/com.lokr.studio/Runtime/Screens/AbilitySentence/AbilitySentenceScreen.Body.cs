using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The ability screen's body warnings (F1b, AbilityEditor.BodyProblems): the editor told how to read the abilities it inherits from and the effects' parts in the screen's content, and each warning given the fixes on the caster's workbench when the caster is one of the mod's characters with its own art (choosing what plays as the animation, drawing it in the art, adding the point on Timing and points, adding the moment on Timing), each opening the workbench (asking first to save the ability's changes) and doing it there.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		private (string unit, string character) casterCharacter;

		/// <summary>Tells the editor what its body warnings read: the mod's and the game's abilities, the effects' parts in the stage's content, and the workbench fixes the screen adds.</summary>
		private void WireBody()
		{
			Dictionary<string, JSONNode> own = CharacterFiles.ModAbilityFiles(modRoot);
			editor.AbilityJsonOf = id => id != null && own.TryGetValue(id, out JSONNode found) ? found : ContentCharacterSource.Game.AbilityJson(id);
			editor.EffectParts = effect => StageBodyFacts.PartsOf(live?.Content, effect);
			editor.BodyFixes = BodyFixes;
		}

		/// <summary>The mod's character whose unit tries the ability (the workbench character it was opened from, else the saved one among Tried by's choices), by its id; null for one of the game's units.</summary>
		public string CasterCharacter()
		{
			if (character != null)
			{
				return character.Draft.Id;
			}
			string unit = editor?.Caster?.UnitId;
			if (unit == null)
			{
				return null;
			}
			if (casterCharacter.unit != unit)
			{
				casterCharacter = (unit, TriedByChoices().FirstOrDefault(c => c.Unit == unit && c.Character != null)?.Character);
			}
			return casterCharacter.character;
		}

		/// <summary>Gives a body warning its fixes on the caster's workbench, when the caster is the mod's own character with its own art: Plays as and drawing it for an animation its body plays a stand-in for (or a moment of one), adding the point or the moment; each says it is on the workbench.</summary>
		private void BodyFixes(ScreenProblem problem)
		{
			CharacterProblem warning = problem.Body;
			BodyFacts body = editor?.Caster?.Body;
			if (warning == null || body == null || !body.OwnArt || CasterCharacter() == null)
			{
				return;
			}
			List<string> fixes = new List<string>();
			bool standIn = warning.Code == BodyNeedChecks.AnimationFallback || warning.Code == BodyNeedChecks.MomentMissing && warning["drawn"] != "1";
			if (standIn && (character == null || character.HasRoles))
			{
				fixes.Add(BodyNeedChecks.FixPlaysAs);
			}
			if (standIn && (character == null || character.ArtSource != null))
			{
				fixes.Add(BodyNeedChecks.FixDrawArt);
			}
			else if (warning.Code == BodyNeedChecks.MomentMissing)
			{
				fixes.Add(BodyNeedChecks.FixAddMoment);
			}
			if (warning.Code == BodyNeedChecks.PointMissing)
			{
				fixes.Add(BodyNeedChecks.FixAddPoint);
			}
			foreach (string fix in fixes)
			{
				string code = fix;
				ScreenProblem made = new ScreenProblem { Fix = StudioText.Get("ability_screen.fix.on_workbench", ("fix", CharacterWords.Fix(warning, code))), Run = () => OnWorkbench(warning, code) };
				if (problem.Fix == null)
				{
					problem.Fix = made.Fix;
					problem.Run = made.Run;
				}
				else
				{
					problem.Also.Add(made);
				}
			}
		}

		/// <summary>Opens the caster's character on the workbench (asking first to save the ability's changes, or a new one never saved) and carries out a body warning's fix there (WorkbenchPage.Fix: Plays as, the art opened, Timing and points with the point or the moment added).</summary>
		public void OnWorkbench(CharacterProblem warning, string fix)
		{
			string id = CasterCharacter();
			WorkbenchSession open = character;
			Action go = () =>
			{
				WorkbenchSession session = open ?? WorkbenchSession.Of(modRoot, id, ContentCharacterSource.Game);
				if (session == null)
				{
					return;
				}
				WorkbenchPage page = new WorkbenchPage(session);
				app.Show(page);
				page.Fix(warning, fix);
			};
			if (editor.Dirty || editor.IsNew)
			{
				app.ShowDialog(new AbilityLeaveDialog(NameOrNew(), TrySave, go, go, editor.IsNew));
				return;
			}
			go();
		}
	}
}
