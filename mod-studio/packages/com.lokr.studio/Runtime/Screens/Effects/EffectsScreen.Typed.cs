using System;
using Lokr.Studio.Effects;
using Lokr.Studio.Sounds;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's typed values (B1): beside each stepper, chip and row of swatches, a box where a number, a range, a colour or a name of the modder's own is typed (TypedBox, the ranges of EffectsTyped), written into the look at once when it reads, why not under it otherwise; a colour grid beside the swatches; a sound from the modder's own file beside the sound picker.</summary>
	public sealed partial class EffectsScreen
	{
		private static bool applyingTyped;

		/// <summary>"or type:" and a number under the setting laid last, apply (a change of the look open) given it when it reads.</summary>
		private TypedBox TypeNumber(string name, double? now, NumberRule rule, Action<double> apply)
		{
			return TypedBox.Number(settingsBox, name, StudioText.Get("typed.own"), now, rule, value => Applied(() => apply(value)), 120f, 17f);
		}

		/// <summary>A range typed under the setting laid last ("0.2 to 0.6", or one number for both), apply given it when it reads.</summary>
		private TypedBox TypeRange(string name, ParticleRange now, NumberRule rule, Action<ParticleRange> apply)
		{
			return TypedBox.Range(settingsBox, name, StudioText.Get("effects.typed.range"), EffectsTyped.RangeText(now, rule), rule, (least, most) => Applied(() => apply(new ParticleRange(least, most))), 160f, 17f);
		}

		/// <summary>A name of the modder's own typed under the setting laid last, refused with problem's words, else apply given it (trimmed).</summary>
		private TypedBox TypeName(string name, string label, string now, Func<string, string> problem, Action<string> apply, string hint)
		{
			return TypedBox.Text(settingsBox, name, label, now, typed => problem(typed) ?? Applied(() => apply(typed.Trim().TrimStart('#'))), 200f, 17f, hint);
		}

		/// <summary>A colour setting: the swatches, a colour typed as hex and More colours... opening the colour grid; picked given "#RRGGBB" (or "#RRGGBBAA" typed).</summary>
		private void ColourSetting(string name, string now, Action<string> picked)
		{
			Swatch(now != null && now.Length >= 7 ? now.Substring(0, 7) : now, picked);
			TypedBox.Text(settingsBox, name, StudioText.Get("effects.typed.colour"), now ?? "", typed =>
			{
				string hex = EffectsTyped.Hex(typed, out string problem);
				if (hex == null)
				{
					return problem;
				}
				picked(hex);
				return Refusal();
			}, 150f, 17f, StudioText.Get("effects.typed.colour_hint"));
			ChoiceChip(StudioText.Get("effects.typed.more_colours"), anchor => popover = Popover.Show(popLayer, anchor, StudioText.Get("effects.typed.grid_title"), (pop, panel) => EffectsTyped.Grid(pop, panel, now, picked), 12 * 34f + 36f));
		}

		/// <summary>Under the sound picker, My own file... opening the mod's own sound of the look (its name the sound it plays when that is the mod's, else the look's name and "sound"), picked given its name when Use it is pressed.</summary>
		private void OwnSoundChip(string sound, Action<string> picked)
		{
			if (session == null || app == null)
			{
				return;
			}
			ModSoundGroup own = string.IsNullOrEmpty(sound) ? null : ModSoundGroups.Find(session.ModRoot, sound);
			string name = own?.Name ?? ModSoundGroups.OwnName(session.Name, "sound");
			string what = StudioText.Get("effects.typed.sound_what", ("name", session.Shown));
			SentenceView.WrapChip(settingsBox, StudioText.Get("sounds.own_file"), "text", () => app.ShowDialog(new SoundFileDialog(session.ModRoot, name, what, picked))).name = "Own sound file";
		}

		/// <summary>Makes a typed change (once: the settings laid out again as it is written don't make it twice); null when it was written, else why not.</summary>
		private string Applied(Action apply)
		{
			if (applyingTyped || session == null)
			{
				return null;
			}
			applyingTyped = true;
			try
			{
				apply();
			}
			finally
			{
				applyingTyped = false;
			}
			return Refusal();
		}

		/// <summary>Why the last change of the look couldn't be written (a sentence), or null when it was.</summary>
		private string Refusal()
		{
			return session?.LastRefused != null ? StudioText.Sentence(StudioText.Get("effects.typed.not_written", ("why", session.LastRefused.Message))) : null;
		}
	}
}
