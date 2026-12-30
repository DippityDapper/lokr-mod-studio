using System;
using System.Collections.Generic;
using Ironhide.IronJSON;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The ability's needs of its caster's body (F1b, BodyNeedChecks) among the screen's checks: once the stage has drawn the caster (Caster.Body), the animation it is cast with that the body plays a stand-in for, the points its shots and cast effect use that the body lacks, and the moments the animation that plays never fires that its strike, end, cast effect and own steps wait for, each worded with "Play its X instead" where the body has the animation its stand-in plays (the ability's animation set to it); the screen adds the fixes on the caster's workbench (BodyFixes).</summary>
	public sealed partial class AbilityEditor
	{
		/// <summary>Another ability's JSON by id as the game reads it (the mod's, else the game's), for one the ability inherits from (set by the screen; null: none).</summary>
		public Func<string, JSONNode> AbilityJsonOf { get; set; }

		/// <summary>An effect's parts by name as the screen's content shows them (StageBodyFacts.PartsOf; set by the screen, null: none known).</summary>
		public Func<string, IReadOnlyList<EffectPart>> EffectParts { get; set; }

		/// <summary>Adds the screen's own fixes to a body warning (on the caster's workbench: Plays as, drawing it, a point, a moment), set by the screen; null: none.</summary>
		public Action<ScreenProblem> BodyFixes { get; set; }

		/// <summary>What the ability as it is now needs of its caster's body that the body lacks, worded with their fixes; none before the stage has drawn the caster.</summary>
		public IEnumerable<ScreenProblem> BodyProblems()
		{
			BodyFacts body = Caster?.Body;
			if (body == null)
			{
				yield break;
			}
			AbilityNeeds needs;
			try
			{
				string id = string.IsNullOrEmpty(Draft.Id) ? "ability" : Draft.Id;
				JSONNode json = JSONNode.Parse(AbilityJson.Write(Draft).ToString());
				needs = AbilityNeeds.Of(id, other => other == id ? json : AbilityJsonOf?.Invoke(other));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN its needs of the body couldn't be read: " + exception.Message);
				yield break;
			}
			foreach (CharacterProblem warning in BodyNeedChecks.Of(needs, string.IsNullOrEmpty(Name) ? Draft.Id : Name, body, EffectParts, true))
			{
				ScreenProblem made = new ScreenProblem { Text = StudioText.Sentence(CharacterWords.Problem(warning)), Body = warning };
				string asked = warning["animation"], plays = warning["plays"];
				BodyAnimation own = body.Animation(plays);
				bool standIn = warning.Code == BodyNeedChecks.AnimationFallback || warning.Code == BodyNeedChecks.MomentMissing && warning["drawn"] != "1";
				if (standIn && plays != null && plays != asked && own != null && own.Kind == StageAnimationKinds.Own)
				{
					made.Fix = StudioText.Get("ability_screen.fix.body_play_instead", ("animation", WorkbenchAnimations.BodyLabel(plays)));
					made.Fixed = d => d.IsAdvanced ? AbilityJson.Read(d.Id, AdvancedEdits.Set(d.Original, JsonPath.Root.Key("AnimationID"), OrderedJson.String(plays))) : With(d, c => c.Animation = plays);
				}
				BodyFixes?.Invoke(made);
				yield return made;
			}
		}
	}
}
