using System;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's Sharp pixels and detail (H2b): Sharp pixels beside a look's or stage's size and under a particle layer's picture (each picture pixel drawn as a sharp square, for pixel art; its own choice, else its mod's, the mod page's), and a look's or stage's detail under its frames (standard, high, as drawn or a number of pixels: how big its frames are written from its art, what they cost in the game's memory, and how much smaller than drawn they were made).</summary>
	public sealed partial class EffectsScreen
	{
		private string detailProblem;

		/// <summary>Sharp pixels for the look's own frames, with what it follows said under it.</summary>
		private void SharpSetting(LookDraft draft)
		{
			Toggle(StudioText.Get("effects.sharp"), session.SharpShown, on => session.SetSharp(on));
			Note(SharpAbout(draft.Sharp.HasValue, session.ModSharp));
		}

		/// <summary>Sharp pixels for a stage's frames.</summary>
		private void StageSharpSetting(LookStage stage)
		{
			string name = stage.Name;
			Toggle(StudioText.Get("effects.sharp"), session.StageSharpShown(stage), on => session.SetStageSharp(name, on));
		}

		/// <summary>Sharp pixels for a particle layer's pictures (its picture, its sheet's frames, its trail's).</summary>
		private void LayerSharpSetting(ParticleLayer layer)
		{
			int index = particleLayer;
			bool own = SharpPixels.Read(layer.Raw(SharpPixels.Key)).HasValue;
			Toggle(StudioText.Get("effects.sharp"), session.LayerSharpShown(layer), on => session.SetLayerSharp(on, index));
			Note(SharpAbout(own, session.LayerFollows));
		}

		/// <summary>What Sharp pixels does, and what a picture saying nothing follows (its mod's choice for all its pictures).</summary>
		public static string SharpAbout(bool own, bool modSharp)
		{
			return !own && modSharp ? StudioText.Get("effects.sharp.from_mod") : StudioText.Get("effects.sharp.about");
		}

		/// <summary>A look's or stage's detail under its frames: a chip of the standard, high and as drawn, a number of pixels typed, what its frames cost in the game's memory and, when its art was read, how much smaller than drawn they were made; set writes them again at a detail and says why it couldn't.</summary>
		private void DetailSetting(string stage, int? detail, LookKind kind, int width, int height, long memory, int frames, Func<int?, string> set)
		{
			Note(StudioText.Get("effects.detail.title"), "text");
			int? Pick(int? d) => d.HasValue && d.Value == LookArt.StandardOf(kind) ? null : d;
			ChoiceChip(DetailWords(detail, kind), anchor => Choices(anchor, StudioText.Get("effects.detail.ask"), new int?[] { null, LookArt.HighOf(kind), 0 }.Select(d => (DetailWords(d, kind), DetailAbout(d, kind), Pick(detail) == d, (Action)(() => Detail(set, d))))));
			TypeNumber("detail" + (stage != null ? " " + stage : ""), detail ?? LookArt.StandardOf(kind), DetailRule, value => Detail(set, Pick((int)Math.Round(value))));
			Note(StudioText.Plural("effects.detail.memory", frames, ("size", MemoryWords(memory))));
			ArtRect box = session.ArtBoxOf(stage);
			if (!box.IsEmpty && width > 0 && (box.Width > width || box.Height > height))
			{
				Note(StudioText.Get("effects.detail.made_smaller", ("drawn_width", box.Width), ("drawn_height", box.Height), ("width", width), ("height", height)), "text");
			}
			if (detailProblem != null)
			{
				Note(detailProblem, "error");
			}
		}

		/// <summary>An amount of memory in words: kilobytes under a megabyte, else megabytes to one decimal.</summary>
		public static string MemoryWords(long bytes)
		{
			if (bytes < 1024 * 1024)
			{
				return StudioText.Get("picker.size.kb", ("size", Math.Max(1, (bytes + 512) / 1024).ToString(CultureInfo.InvariantCulture)));
			}
			return StudioText.Get("picker.size.mb", ("size", (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture)));
		}

		/// <summary>The detail a modder may type: the most pixels a frame is on its longer side, or 0 for as drawn.</summary>
		public static NumberRule DetailRule => NumberRule.Wholes(LookArt.LeastDetail, LookArt.MostDrawn).With(0, StudioText.Get("workbench.art.detail_full"));

		private void Detail(Func<int?, string> set, int? detail)
		{
			detailProblem = set(detail);
			if (detailProblem != null)
			{
				Debug.LogWarning("STUDIO_EFFECTS " + detailProblem);
			}
			FillSettings();
		}

		/// <summary>A detail in words, with the most pixels it writes.</summary>
		public static string DetailWords(int? detail, LookKind kind)
		{
			int most = LookArt.MostOf(kind, detail);
			if (!detail.HasValue || detail.Value == LookArt.StandardOf(kind))
			{
				return StudioText.Get("effects.detail.standard", ("pixels", most));
			}
			if (detail.Value == LookArt.HighOf(kind))
			{
				return StudioText.Get("effects.detail.high", ("pixels", most));
			}
			return detail.Value <= 0 ? StudioText.Get("effects.detail.drawn", ("pixels", most)) : StudioText.Get("workbench.art.detail_pixels", ("pixels", most));
		}

		/// <summary>What a detail choice does, in words.</summary>
		public static string DetailAbout(int? detail, LookKind kind)
		{
			return !detail.HasValue ? StudioText.Get("effects.detail.standard_about") : detail.Value <= 0 ? StudioText.Get("effects.detail.drawn_about") : StudioText.Get("effects.detail.high_about");
		}
	}
}
