using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench session's recolour of its own art (ArtRecolour, kept in its art settings and written into its frames at once, each change an undo step): its art's colours as swatches (ArtReport.Swatches), each swapped for a colour of the modder's own or put back, the colours not swapped turned (hue, saturation, brightness), all put back at once, and Save as a recoloured copy (a new character on a body of its own drawn from the same art in these colours).</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>Whether its own art can be recoloured: own art read into a flipbook (not a game body, which has a look of its own, nor a repaint), its colours listed.</summary>
		public bool CanRecolourArt => HasRoles && ArtReport != null && ArtReport.Swatches.Count > 0;

		/// <summary>Its own art's recolour now (the identity when none or without own art).</summary>
		public ArtRecolour ArtRecolour => HasRoles ? FlipbookChoices.Of(ModRoot, ArtImporter.Unit).Recolour : new ArtRecolour();

		/// <summary>Its own art's colours as swatches, the most covering first (empty before its art is read).</summary>
		public IReadOnlyList<ArtSwatch> ArtSwatches => ArtReport != null ? (IReadOnlyList<ArtSwatch>)ArtReport.Swatches : new List<ArtSwatch>();

		/// <summary>Whether its own art's swatches are ranges of alike colours (painted art), not each colour.</summary>
		public bool ArtSwatchesGrouped => ArtReport != null && ArtReport.SwatchesGrouped;

		/// <summary>The colour a swatch of its art is swapped for ("#rrggbb"), or null when it isn't: the swap kept for its colour, else for a range one kept for a colour nearest it.</summary>
		public string SwapOf(ArtSwatch swatch)
		{
			ArtRecolour recolour = ArtRecolour;
			string exact = recolour.SwapOf(swatch?.Hex);
			if (exact != null || swatch == null || !ArtSwatchesGrouped)
			{
				return exact;
			}
			List<ArtSwatch> all = ArtSwatches.ToList();
			int at = all.IndexOf(swatch);
			foreach (KeyValuePair<string, string> swap in recolour.Swaps)
			{
				if (ArtPalette.SwatchFor(all, true, swap.Key) == at)
				{
					return swap.Value;
				}
			}
			return null;
		}

		/// <summary>The colour a swatch of its art is drawn in now ("#rrggbb"): its swap, else its colour turned, else its own.</summary>
		public string ShownAs(ArtSwatch swatch)
		{
			string swap = SwapOf(swatch);
			if (swap != null)
			{
				return swap;
			}
			ArtRecolour recolour = ArtRecolour;
			if (!recolour.Turns)
			{
				return swatch.Hex;
			}
			(byte r, byte g, byte b) = Art.ArtRecolour.Rgb(swatch.Hex);
			(byte tr, byte tg, byte tb) = ArtRecolours.Turn(r, g, b, recolour.Hue, recolour.Saturation, recolour.Brightness);
			return Art.ArtRecolour.Hex(tr, tg, tb);
		}

		/// <summary>Swaps one colour of its art (a swatch's, "#rrggbb") for another (null puts it back), written into its frames at once; returns whether it changed.</summary>
		public bool SwapColour(string colour, string to)
		{
			string from = Art.ArtRecolour.Hex(colour);
			if (from == null)
			{
				return false;
			}
			string target = to == null ? null : Art.ArtRecolour.Hex(to);
			if (to != null && target == null)
			{
				return false;
			}
			List<ArtSwatch> all = ArtSwatches.ToList();
			int at = ArtPalette.SwatchFor(all, ArtSwatchesGrouped, from);
			return ChangeRecolour(r =>
			{
				foreach (string key in r.Swaps.Keys.ToList())
				{
					if (key == from || at >= 0 && ArtSwatchesGrouped && ArtPalette.SwatchFor(all, true, key) == at)
					{
						r.Swaps.Remove(key);
					}
				}
				if (target != null)
				{
					r.Swaps[from] = target;
				}
			}, "swap");
		}

		/// <summary>Turns the colours of its art not swapped (hue in degrees, saturation and brightness multiplied), written into its frames at once; returns whether it changed.</summary>
		public bool TurnColours(double hue, double saturation, double brightness)
		{
			return ChangeRecolour(r =>
			{
				r.Hue = hue;
				r.Saturation = saturation;
				r.Brightness = brightness;
			}, "turn");
		}

		/// <summary>Sets its art's whole recolour (the identity puts its own colours back), written into its frames at once; returns whether it changed.</summary>
		public bool SetArtRecolour(ArtRecolour recolour)
		{
			return ChangeRecolour(r =>
			{
				r.Swaps.Clear();
				foreach (KeyValuePair<string, string> kv in (recolour ?? new ArtRecolour()).Swaps)
				{
					r.Swaps[kv.Key] = kv.Value;
				}
				r.Hue = recolour?.Hue ?? 0;
				r.Saturation = recolour?.Saturation ?? 1;
				r.Brightness = recolour?.Brightness ?? 1;
			}, recolour == null || recolour.Identity ? "own" : "set");
		}

		/// <summary>Changes its art's recolour as one change of how its art is drawn (ChangeArt: written, an undo step, its frames written again).</summary>
		private bool ChangeRecolour(Action<ArtRecolour> change, string what)
		{
			if (!HasRoles)
			{
				return false;
			}
			ArtRecolour before = ArtRecolour;
			bool changed = ChangeArt(choices =>
			{
				ArtRecolour r = choices.Recolour;
				change(r);
				choices.Recolour = r;
			}, "recolour");
			if (changed)
			{
				RedrawPoses(before, ArtRecolour);
				StudioEvents.Raise("art.recoloured", ("what", what));
			}
			return changed;
		}

		/// <summary>Draws its body's own fight portrait poses (HeroPortraits.OwnPoses: frames of its art the program posed) in its art's colours as a recolour changed them (ArtRecolours.Redraw, pixel art; painted art's are posed again when it is saved), written at once like its frames; a pose the computer won't let be written is kept as it was and logged.</summary>
		private void RedrawPoses(ArtRecolour before, ArtRecolour after)
		{
			if (!HasRoles || ArtReport == null || string.IsNullOrEmpty(Draft.Body.Folder) || (before ?? new ArtRecolour()).Same(after ?? new ArtRecolour()))
			{
				return;
			}
			string folder = Path.Combine(ModRoot, Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
			List<string> written = new List<string>();
			foreach (string pose in HeroPortraits.OwnPoses(this))
			{
				string frame = Path.Combine(folder, pose, "0.png");
				try
				{
					ArtImage redrawn = File.Exists(frame) ? ArtRecolours.Redraw(ArtPng.Load(frame), ArtReport.Swatches, ArtReport.SwatchesGrouped, before, after) : null;
					if (redrawn != null && FlipbookWriter.WriteIfChanged(frame, ArtPng.Encode(redrawn, System.IO.Compression.CompressionLevel.Optimal)))
					{
						written.Add(frame);
					}
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_WORKBENCH portrait pose not recoloured: " + exception.Message);
				}
			}
			if (written.Count > 0)
			{
				LiveSources.Touch(ModRoot, written);
			}
		}

		/// <summary>The name Save as a recoloured copy gives its copy ("&lt;name&gt; recoloured"; a number is added when taken).</summary>
		public string RecolouredCopyName => StudioText.Get("art_recolour.copy.name", ("name", string.IsNullOrWhiteSpace(Draft.Name.InEnglish) ? Draft.Id : Draft.Name.InEnglish));

		/// <summary>Save as a recoloured copy: a new character (CharacterDuplicate: a separate copy, saved) whose body is a copy of this one's, its own art read into it in the colours shown now (ArtRecolourCopy.Recolour), and this character's art put back to the colours given (those it had before, null: kept as it is); needs it saved (the copy is made from its saved files). Returns why it couldn't, or null with the copy's id.</summary>
		public string SaveRecolouredCopy(ArtRecolour putBack, out string copyId)
		{
			copyId = null;
			if (!CanRecolourArt)
			{
				return StudioText.Get("art_recolour.copy.no_art");
			}
			if (Unsaved)
			{
				return StudioText.Get("art_recolour.copy.save_first", ("name", Draft.Name.InEnglish ?? Draft.Id));
			}
			ArtRecolour colours = ArtRecolour;
			string source = ArtImporter.Source;
			try
			{
				copyId = CharacterDuplicate.Make(ModRoot, Draft.Id, Source, null, RecolouredCopyName);
				if (copyId == null)
				{
					return StudioText.Get("art_recolour.copy.failed", ("name", Draft.Name.InEnglish ?? Draft.Id));
				}
				CharacterDraft copy = CharacterFiles.Load(ModRoot, copyId, Source);
				string unit = copy?.Body.MetaExo;
				if (!string.IsNullOrEmpty(unit))
				{
					ArtRecolourCopy.Recolour(ModRoot, unit, source, colours);
					FilesWritten(ModRoot, new[] { FlipbookWriter.UnitFolder(ModRoot, unit) });
				}
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_WORKBENCH recoloured copy not made: " + exception.Message);
				return ModChange.Said(exception, ModRoot);
			}
			StudioEvents.Raise("art.recoloured_copy", ("id", copyId));
			if (putBack != null && !putBack.Same(colours))
			{
				SetArtRecolour(putBack);
			}
			return null;
		}
	}
}
