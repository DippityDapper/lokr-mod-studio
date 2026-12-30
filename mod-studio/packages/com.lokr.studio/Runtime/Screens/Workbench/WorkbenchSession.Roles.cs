using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench session's animation roles (ArtAnimationRoles): what each animation of its own art plays as, set from either side (an animation's Plays as, or a game animation's From), kept in its art settings by the artist's name (FlipbookChoices), written into the mod at once (its frames written again under the game's names) and taken back by Undo.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>Whether its body is its own art read into a flipbook (not a game body, not a repaint), so its animations can be set to play as the game's.</summary>
		public bool HasRoles => ArtImporter != null && !Repainting;

		/// <summary>The animations its own art holds, as last read, each with what it plays as by the choices kept now (so a choice shows at once, before its frames are written again), and the choices kept for animations the art no longer has; empty without own art.</summary>
		public List<ArtRolePlan> RolePlans(out List<ArtRoleGone> gone)
		{
			gone = new List<ArtRoleGone>();
			if (!HasRoles || ArtReport == null)
			{
				return new List<ArtRolePlan>();
			}
			return ArtAnimationRoles.Plan(RoleSources(), FlipbookChoices.Of(ModRoot, ArtImporter.Unit), gone);
		}

		/// <summary>The artist's name of each animation of its own art last written into its flipbook, by the game's name it was written as (empty without own art).</summary>
		public Dictionary<string, string> ArtistNames()
		{
			return HasRoles ? FlipbookChoices.ArtistNamesOf(ModRoot, ArtImporter.Unit) : new Dictionary<string, string>();
		}

		/// <summary>The animations its own art holds, as last read (none before it is).</summary>
		private List<ArtRoleSource> RoleSources()
		{
			return ArtReport == null ? new List<ArtRoleSource>() : ArtReport.Plans.Select(p => p.Source).ToList();
		}

		/// <summary>Sets what one of its art's animations (by its artist's name) plays as: some of the game's animations, its own name, or nothing; returns whether it changed.</summary>
		public bool SetPlaysAs(string artistName, ArtRole role)
		{
			return ChangeRoles(choices =>
			{
				ArtRolePlan plan = ArtAnimationRoles.Plan(RoleSources(), choices).FirstOrDefault(p => p.Source.ArtistName == artistName);
				choices.SetRole(plan?.ChosenAs ?? artistName, role);
			});
		}

		/// <summary>Sets which of its art's animations plays as one of the game's (by its artist's name; null: none, the game's stand-in plays), taken from any other that played as it; returns whether it changed.</summary>
		public bool FillRole(string role, string artistName)
		{
			return ChangeRoles(choices => ArtAnimationRoles.Fill(choices, RoleSources(), role, artistName));
		}

		/// <summary>Moves a choice kept for an animation the art no longer has to one it has (renamed in the art program); returns whether it changed.</summary>
		public bool MoveRole(string gone, string artistName)
		{
			return ChangeRoles(choices => choices.MoveRole(gone, artistName));
		}

		/// <summary>Forgets a choice kept for an animation the art no longer has; returns whether it changed.</summary>
		public bool ForgetRole(string gone)
		{
			return ChangeRoles(choices => choices.SetRole(gone, null));
		}

		/// <summary>Changes the choices kept, and when they changed writes them (WriteProblem says why it couldn't, nothing changed), remembers it for Undo and writes the frames again from the art as last read.</summary>
		private bool ChangeRoles(Action<FlipbookChoices> change)
		{
			if (!HasRoles)
			{
				return false;
			}
			FlipbookChoices choices = FlipbookChoices.Of(ModRoot, ArtImporter.Unit);
			string before = choices.RolesText;
			change(choices);
			if (choices.RolesText == before)
			{
				return false;
			}
			if (!SaveRoles(choices))
			{
				return false;
			}
			StudioEvents.Raise("animation.roles", ("unit", ArtImporter.Unit));
			Remember();
			Changed?.Invoke(WorkbenchChange.Art);
			return true;
		}

		/// <summary>Writes the choices and its frames again (from the art as last read); false, with WriteProblem saying why, when the computer won't let the choices be written.</summary>
		private bool SaveRoles(FlipbookChoices choices)
		{
			WriteProblem = null;
			try
			{
				choices.Save();
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				WriteProblem = ModChange.Said(exception, ModRoot);
				Debug.LogWarning("STUDIO_WORKBENCH animation roles not written: " + exception.Message);
				return false;
			}
			watcher?.Rewrite();
			return true;
		}

		/// <summary>The choices of what its animations play as, as one text (for Undo), or null without own art or choices.</summary>
		private string RolesNow => HasRoles ? FlipbookChoices.Of(ModRoot, ArtImporter.Unit).RolesText : null;

		/// <summary>Brings back the choices of a moment (Undo, Redo) when they differ from those kept now, writing its frames again.</summary>
		private void RestoreRoles(string roles)
		{
			if (!HasRoles || RolesNow == roles)
			{
				return;
			}
			FlipbookChoices choices = FlipbookChoices.Of(ModRoot, ArtImporter.Unit);
			choices.RolesText = roles;
			SaveRoles(choices);
		}
	}
}
