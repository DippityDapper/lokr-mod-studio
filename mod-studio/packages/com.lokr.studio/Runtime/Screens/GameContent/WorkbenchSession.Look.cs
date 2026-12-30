using System;
using System.Collections.Generic;
using System.IO;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using Lokr.Studio.Effects;

namespace Lokr.Studio
{
	/// <summary>The workbench session's part for recolouring a game body (BodyLooks): its look (a unit variant with hue, saturation, brightness, tint and size) and its shader preset, each a change of its own, undone like any other and drawn on the stage at once (the look's unsaved variant file laid over the mod's files, the game's variants built again).</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>Whether the body can be recoloured: a game body (repainted or own art is changed in its pictures instead).</summary>
		public bool CanRecolour => Draft.Body.Kind == BodyKind.Game && !string.IsNullOrEmpty(Draft.Body.Model);

		/// <summary>The body's look now (null: as the game draws it).</summary>
		public VariantDraft Look => BodyLooks.Of(Draft);

		/// <summary>The shader preset the character states itself, or null.</summary>
		public JSONNode Shader => BodyLooks.Shader(Draft);

		/// <summary>Changes the body's look (made when it has none) as one change: drawn on the stage at once, saved with the character.</summary>
		public void ChangeLook(Action<VariantDraft> change)
		{
			if (!CanRecolour || change == null)
			{
				return;
			}
			VariantDraft look = (BodyLooks.Of(Draft) ?? BodyLooks.Start(Draft)).Clone();
			change(look);
			Draft.Look = look;
			LookChanged();
		}

		/// <summary>Takes the body's look away (drawn as the game draws it again).</summary>
		public void ClearLook()
		{
			if (Draft.Look == null)
			{
				return;
			}
			Draft.Look = null;
			LookChanged();
		}

		/// <summary>Puts a shader preset on the character (null takes its own away): one change, drawn on the stage at once.</summary>
		public void SetShader(JSONNode shader)
		{
			if (BodyLooks.SetShader(Draft, shader))
			{
				Touch(WorkbenchChange.Fields);
				bodyStale = true;
			}
		}

		/// <summary>After an undo or redo brought another look back: its variant file written again (it is written as it changes) and the game's variants built again; nothing when the look is the same.</summary>
		private void RestoreLook(VariantDraft before)
		{
			VariantDraft now = BodyLooks.Of(Draft);
			if ((before?.Text() ?? "") == (now?.Text() ?? ""))
			{
				return;
			}
			if (BodyLooks.Changes(now))
			{
				ParticleFiles.Save(ModRoot, now);
			}
			StudioContent content = Content;
			if (content != null)
			{
				content.ReloadAll(Edits());
				GameLooks.Forget(content);
			}
			bodyStale = true;
		}

		/// <summary>Adds the look's unsaved variant file to the files the content reads (while it changes something).</summary>
		private void LookEdits(Dictionary<string, string> edits)
		{
			VariantDraft look = BodyLooks.Of(Draft);
			if (BodyLooks.Changes(look))
			{
				edits[Path.GetFullPath(ParticleFiles.PathOf(ModRoot, ParticleFiles.VariantsFolder, look.Name))] = look.Text();
			}
		}

		/// <summary>After the look changed: its variant file written into the mod at once (the game reads variants from the mod's files, as the effects screen writes its own), a change of the character's look, the content read again and the game's variants built again, so the stage draws it.</summary>
		private void LookChanged()
		{
			VariantDraft look = BodyLooks.Of(Draft);
			if (BodyLooks.Changes(look))
			{
				(string path, bool written) = ParticleFiles.Save(ModRoot, look);
				if (written)
				{
					LiveSources.Touch(ModRoot, new[] { path });
				}
			}
			Touch(WorkbenchChange.Fields);
			StudioContent content = Content;
			if (content != null)
			{
				content.ReloadAll(Edits());
				GameLooks.Forget(content);
				previewStale = false;
			}
			bodyStale = true;
		}
	}
}
