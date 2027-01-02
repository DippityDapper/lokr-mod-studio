using System;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench session's choices of how its own art is read and drawn (B4), kept in its art settings (FlipbookChoices) and written into the mod at once (its art read or written again), each an undo step: a sheet's cut and the animations picked from it, a pack of named poses and the animations typed from it, clean edges, the pixel-art switch, one animation bigger, smaller, moved, turned or faded; and which game view its own art moves like.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>How its own art is read now (its sheets' cuts and picks, named poses), or an empty choice without own art.</summary>
		public ArtReadChoices Reading => HasRoles ? FlipbookChoices.Of(ModRoot, ArtImporter.Unit).Reading() : new ArtReadChoices();

		/// <summary>Whether colour is bled into the clear pixels round its own art (clean edges).</summary>
		public bool CleanEdges => HasRoles && FlipbookChoices.Of(ModRoot, ArtImporter.Unit).CleanEdges;

		/// <summary>Whether its own art is drawn with sharp pixels (pixel art), as last written.</summary>
		public bool PixelArt => ArtReport != null ? ArtReport.Filter == "point" : HasRoles && FlipbookChoices.Of(ModRoot, ArtImporter.Unit).Filter == "point";

		/// <summary>Whether the pixel-art switch was set in the program (else decided by the art).</summary>
		public bool PixelArtChosen => HasRoles && FlipbookChoices.Of(ModRoot, ArtImporter.Unit).Filter != null;

		/// <summary>Whether its own art looks like pixel art (small, few colours) while it is drawn smooth, so the body panel suggests the switch.</summary>
		public bool LooksPixelArt => ArtReport != null && ArtReport.LooksPixelArt && ArtReport.Filter != "point";

		/// <summary>Turns clean edges on or off; returns whether it changed.</summary>
		public bool SetCleanEdges(bool on)
		{
			return ChangeArt(choices => choices.CleanEdges = on, "edges");
		}

		/// <summary>Draws its own art with sharp pixels (pixel art) or smooth; returns whether it changed.</summary>
		public bool SetPixelArt(bool on)
		{
			return ChangeArt(choices => choices.Filter = on ? "point" : "smooth", "filter");
		}

		/// <summary>An animation's transform (by its game name): the identity when it has none.</summary>
		public ArtTransform TransformOf(string animation)
		{
			return HasRoles ? FlipbookChoices.Of(ModRoot, ArtImporter.Unit).TransformOf(animation) : new ArtTransform();
		}

		/// <summary>Draws an animation (by its game name) bigger or smaller, moved, turned or faded (the identity puts it back); returns whether it changed.</summary>
		public bool SetTransform(string animation, ArtTransform transform)
		{
			if (string.IsNullOrEmpty(animation))
			{
				return false;
			}
			return ChangeArt(choices => choices.SetTransform(animation, transform?.Limited()), "transform");
		}

		/// <summary>Reads a sheet file of its own art (by its name) with a choice: its grid and animations picked (null: as it reads by itself); returns whether it changed.</summary>
		public bool SetSheet(string file, SheetChoice choice)
		{
			return ChangeArt(choices => choices.SetSheet(file, choice), "sheet");
		}

		/// <summary>Reads its own art's loose PNG files as a pack of named poses with animations typed (or none: one per run of poses), or as numbered frames; returns whether it changed.</summary>
		public bool SetPoses(bool on, ArtPicks picks)
		{
			return ChangeArt(choices => choices.SetPoses(on, picks), "poses");
		}

		/// <summary>Changes how its own art is read or drawn, and when that changed writes it (WriteProblem says why it couldn't, nothing changed), remembers it for Undo and reads or writes the art again.</summary>
		private bool ChangeArt(Action<FlipbookChoices> change, string what)
		{
			if (!HasRoles)
			{
				return false;
			}
			FlipbookChoices choices = FlipbookChoices.Of(ModRoot, ArtImporter.Unit);
			string before = choices.ArtText;
			change(choices);
			if (choices.ArtText == before)
			{
				return false;
			}
			if (!SaveArtChoices(choices))
			{
				return false;
			}
			StudioEvents.Raise("art.choice", ("what", what));
			Remember();
			Changed?.Invoke(WorkbenchChange.Art);
			return true;
		}

		/// <summary>Writes the art's choices and reads or writes the art again (from the art as last read, parts whose reading changed read again); false, with WriteProblem saying why, when the computer won't let them be written.</summary>
		private bool SaveArtChoices(FlipbookChoices choices)
		{
			WriteProblem = null;
			try
			{
				choices.Save();
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				WriteProblem = ModChange.Said(exception, ModRoot);
				Debug.LogWarning("STUDIO_WORKBENCH art choices not written: " + exception.Message);
				return false;
			}
			watcher?.Rewrite();
			return true;
		}

		/// <summary>How its own art is read and drawn, as one text (for Undo), or null without own art or choices.</summary>
		private string ArtChoicesNow => HasRoles ? FlipbookChoices.Of(ModRoot, ArtImporter.Unit).ArtText : null;

		/// <summary>Brings back how its own art was read and drawn at a moment (Undo, Redo) when that differs from now, reading or writing the art again (its fight portrait poses recoloured with it).</summary>
		private void RestoreArtChoices(string art)
		{
			if (!HasRoles || ArtChoicesNow == art)
			{
				return;
			}
			FlipbookChoices choices = FlipbookChoices.Of(ModRoot, ArtImporter.Unit);
			bool filterChosen = choices.Filter != null;
			ArtRecolour recoloured = choices.Recolour;
			choices.ArtText = art;
			if (filterChosen && choices.Filter == null)
			{
				FlipbookWriter.ForgetFilter(ArtImporter.UnitFolder);
			}
			if (SaveArtChoices(choices))
			{
				RedrawPoses(recoloured, choices.Recolour);
			}
		}

		/// <summary>New art gets clean edges on (when its unit never chose), before it is first read.</summary>
		private void CleanEdgesForNewArt(string unit)
		{
			try
			{
				FlipbookChoices choices = FlipbookChoices.Of(ModRoot, unit);
				if (!choices.CleanEdgesChosen)
				{
					choices.CleanEdges = true;
					choices.Save();
				}
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_WORKBENCH clean edges not kept for new art: " + exception.Message);
			}
		}

		/// <summary>Whether its body is its own art (a flipbook made from it, not a game body or a repaint), so it can move like another game view.</summary>
		public bool CanMoveLike => (Draft.Body.Kind == BodyKind.Krita || Draft.Body.Kind == BodyKind.Flipbook) && !string.IsNullOrEmpty(Draft.Body.MetaExo);

		/// <summary>The game view its own art is drawn in (its Model).</summary>
		public string MovesLikeView => CanMoveLike ? Draft.Body.Model : null;

		/// <summary>Whether the view its own art is drawn in plays each of its main animations by a name own art can have (WorkbenchSession.PlaysOwnArt).</summary>
		public bool MovesLikeFits => !CanMoveLike || PlaysOwnArt(Draft.Body.Model);

		/// <summary>Draws its own art in a game unit's view (its Model): the fight's animations, their timing and where effects start by default are that view's; returns why it can't, or null.</summary>
		public string SetMovesLike(string unitId)
		{
			if (!CanMoveLike)
			{
				return StudioText.Get("workbench.moves_like.needs_art");
			}
			string model = string.IsNullOrEmpty(unitId) ? null : new CharacterChain(null, Source).FieldText(unitId, "Model");
			if (string.IsNullOrEmpty(model))
			{
				return StudioText.Get("workbench.moves_like.no_view", ("unit", unitId ?? ""));
			}
			if (model == Draft.Body.Model)
			{
				return null;
			}
			Draft.Body.Model = model;
			Touch(WorkbenchChange.Body);
			StudioEvents.Raise("body.moves_like", ("model", model));
			return null;
		}
	}
}
