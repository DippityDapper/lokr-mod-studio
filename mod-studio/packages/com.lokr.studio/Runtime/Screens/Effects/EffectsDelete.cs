using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's Delete: a question first (ConfirmDialog) saying what goes, which of the mod's abilities use the look and what becomes of them (a shot throws the game's simple arrow, an effect shows nothing; advanced ones keep naming it), and the variants made from it; then its files deleted (LookDelete), the content and a running game told, and the next look in the list opened.</summary>
	public sealed partial class EffectsScreen
	{
		/// <summary>Asks before deleting the look open (nothing without one).</summary>
		public void AskDelete()
		{
			ConfirmDialog question = DeleteQuestion();
			if (question != null)
			{
				ClosePopover();
				app?.ShowDialog(question);
			}
		}

		/// <summary>The question asked before deleting the look open, or null without one.</summary>
		public ConfirmDialog DeleteQuestion()
		{
			if (session == null)
			{
				return null;
			}
			LookUses uses = LookDelete.Uses(modRoot, session.Name, AbilityEditor.ProgramLanguage);
			List<string> lines = new List<string>();
			if (uses.None)
			{
				lines.Add(StudioText.Get("effects.delete.unused"));
			}
			if (uses.Abilities.Count > 0)
			{
				string names = StudioText.List(uses.Abilities.Select(a => a.name));
				lines.Add(session.Kind == LookKind.Projectile ? StudioText.Plural("effects.delete.abilities_projectile", uses.Abilities.Count, ("abilities", names)) : StudioText.Plural("effects.delete.abilities_effect", uses.Abilities.Count, ("abilities", names)));
			}
			if (uses.Advanced.Count > 0)
			{
				lines.Add(StudioText.Plural("effects.delete.advanced", uses.Advanced.Count, ("abilities", StudioText.List(uses.Advanced.Select(a => a.name)))));
			}
			if (uses.Variants.Count > 0)
			{
				lines.Add(StudioText.Plural("effects.delete.variants", uses.Variants.Count, ("variants", StudioText.List(uses.Variants.Select(v => LookFiles.Shown(modRoot, v))))));
			}
			return new ConfirmDialog(StudioText.Get("effects.delete.title", ("name", session.Shown)), StudioText.Get("effects.delete.text"), StudioText.Get("effects.delete.go"), Delete, lines);
		}

		/// <summary>Deletes the look open now: its files and the abilities that used it changed (LookDelete, whole or not at all), the content read again, a running game told, the next look in the list opened (or none); one that couldn't be deleted stays open, a dialog saying it was kept and why.</summary>
		public void Delete()
		{
			if (session == null)
			{
				return;
			}
			string name = session.Name;
			List<string> touched;
			try
			{
				touched = LookDelete.Delete(modRoot, name, session.Form);
			}
			catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_EFFECTS couldn't delete " + name + ": " + exception.Message);
				app?.ShowDialog(DeleteDialogs.LookFailed(session.Shown, exception));
				return;
			}
			if (touched.Count > 0)
			{
				try
				{
					content?.Reload(touched);
					GameLooks.Forget(content);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_EFFECTS the content couldn't be read again: " + exception.Message);
				}
				LiveSources.Touch(modRoot, touched);
			}
			Debug.Log("STUDIO_EFFECTS deleted " + name + ": " + string.Join(" | ", touched.Select(System.IO.Path.GetFileName)));
			string next = Looks().Select(l => l.name).FirstOrDefault(n => !string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
			UseSession(next == null ? null : EffectsSession.Open(modRoot, next, content));
		}
	}
}
