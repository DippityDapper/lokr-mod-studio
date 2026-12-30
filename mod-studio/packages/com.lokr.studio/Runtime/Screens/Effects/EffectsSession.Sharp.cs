using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;

namespace Lokr.Studio
{
	/// <summary>Sharp pixels and detail on the effects session (H2b): whether a look's, a stage's or a particle layer's pictures are drawn with sharp pixels (its own "filter", else its mod's mod.json, SharpPixels; written only where it differs from what it follows), and the detail a look's or stage's frames are written with from their art (LookArt.Detail: standard, high, as drawn or a number of pixels, noted beside its art), the frames written again at once; what its frames cost in the game's memory.</summary>
	public sealed partial class EffectsSession
	{
		/// <summary>Whether its mod's mod.json asks for all its pictures drawn sharp (what a look, stage or layer saying nothing follows).</summary>
		public bool ModSharp => SharpPixels.ModDefault(ModRoot);

		/// <summary>Whether the look's own frames are drawn with sharp pixels (its choice, else its mod's).</summary>
		public bool SharpShown => Draft?.Sharp ?? ModSharp;

		/// <summary>Whether a stage's frames are drawn with sharp pixels (its choice, else its mod's).</summary>
		public bool StageSharpShown(LookStage stage)
		{
			return stage?.Sharp ?? ModSharp;
		}

		/// <summary>Draws the look's own frames with sharp pixels or blended (its file says so only where its mod doesn't already).</summary>
		public void SetSharp(bool on)
		{
			bool follows = ModSharp;
			Change(d => d.Sharp = SharpPixels.Own(on, follows));
		}

		/// <summary>Draws a stage's frames with sharp pixels or blended (its entry says so only where its mod doesn't already).</summary>
		public void SetStageSharp(string stage, bool on)
		{
			bool follows = ModSharp;
			ChangeStage(stage, st => st.Sharp = SharpPixels.Own(on, follows));
		}

		/// <summary>What a particle layer saying nothing follows: its file's own "filter" (a file of layers), else its mod's.</summary>
		public bool LayerFollows => (Particles != null && Particles.Layered ? SharpPixels.Read(KeptSettings.Get(Particles.Kept, SharpPixels.Key)) : null) ?? ModSharp;

		/// <summary>Whether a particle layer's pictures are drawn with sharp pixels (its "filter", else what it follows).</summary>
		public bool LayerSharpShown(ParticleLayer layer)
		{
			return SharpPixels.Read(layer?.Raw(SharpPixels.Key)) ?? LayerFollows;
		}

		/// <summary>Draws a particle layer's pictures (or the one picked) with sharp pixels or blended (its settings say so only where it doesn't follow that already).</summary>
		public void SetLayerSharp(bool on, int? index = null)
		{
			bool? own = SharpPixels.Own(on, LayerFollows);
			ChangeLayer(l => l.SetRaw(SharpPixels.Key, own.HasValue ? SharpPixels.Word(own.Value) : null), index);
		}

		/// <summary>The detail the look's own frames are written with (LookArt.Detail; null: the standard), or null without art of its own.</summary>
		public int? ArtDetail => art?.Detail;

		/// <summary>The detail a stage's frames are written with, or null for the standard (or without art of its own).</summary>
		public int? StageDetail(string stage)
		{
			return stageArt.TryGetValue(stage ?? "", out (LookArt art, ArtWatcher watcher) kept) ? kept.art.Detail : null;
		}

		/// <summary>Writes the look's own frames again from its art at a detail (null: the standard; 0: as drawn; else the most pixels on their longer side, LookArt.LeastDetail to LookArt.MostDrawn), noted beside its art; why it can't (in words), or null.</summary>
		public string SetDetail(int? detail)
		{
			if (art == null || Draft == null)
			{
				return StudioText.Get("effects.detail.no_art");
			}
			int? before = art.Detail;
			art.Detail = detail;
			ArtImportReport report;
			string path;
			try
			{
				ModChange.Check(LookFiles.FramesOf(ModRoot, Draft.Name).Concat(new[] { LookFiles.SettingsPath(ModRoot, Draft.Kind, Draft.Name), LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				LookFiles.WriteSource(ModRoot, Draft.Name, Source);
				report = art.Import();
				ArtReport = report;
				path = LookFiles.Save(ModRoot, Draft).path;
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				art.Detail = before;
				LastRefused = problem;
				return ModChange.Said(problem, ModRoot);
			}
			ArtProblem = null;
			Touch(report.Written.Concat(report.Removed).Concat(new[] { path }));
			return null;
		}

		/// <summary>Writes a stage's frames again from its art at a detail (as SetDetail), noted beside its art; why it can't (in words), or null.</summary>
		public string SetStageDetail(string stage, int? detail)
		{
			if (Draft?.Stage(stage) == null || !stageArt.TryGetValue(stage, out (LookArt art, ArtWatcher watcher) kept))
			{
				return StudioText.Get("effects.detail.no_art");
			}
			int? before = kept.art.Detail;
			kept.art.Detail = detail;
			ArtImportReport report;
			string path;
			try
			{
				ModChange.Check(LookFiles.StageFrames(ModRoot, Draft.Name, stage).Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				LookFiles.WriteStageSource(ModRoot, Draft.Name, stage, StageSource(stage));
				report = kept.art.Import();
				ArtReport = report;
				path = LookFiles.Save(ModRoot, Draft).path;
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				kept.art.Detail = before;
				LastRefused = problem;
				return ModChange.Said(problem, ModRoot);
			}
			ArtProblem = null;
			Touch(report.Written.Concat(report.Removed).Concat(new[] { path }));
			return null;
		}

		/// <summary>The box its art's frames were cut to before they were made smaller for their detail (the look's own, or a stage's by name), or an empty one when its art wasn't read since the session opened.</summary>
		public ArtRect ArtBoxOf(string stage)
		{
			if (stage == null)
			{
				return art?.ArtBox ?? new ArtRect(0, 0, 0, 0);
			}
			return stageArt.TryGetValue(stage, out (LookArt art, ArtWatcher watcher) kept) ? kept.art.ArtBox : new ArtRect(0, 0, 0, 0);
		}

		/// <summary>What frames cost in the game's memory, in bytes: each one a picture of its own, four bytes a pixel, no smaller copies (ModAssets.FolderSprites).</summary>
		public static long FramesMemory(IReadOnlyList<string> frames)
		{
			long bytes = 0;
			foreach (string frame in frames)
			{
				(int width, int height) = PngSize(frame);
				bytes += 4L * width * height;
			}
			return bytes;
		}

		/// <summary>A PNG's width and height from its header (0, 0 when it isn't one or can't be read).</summary>
		public static (int width, int height) PngSize(string path)
		{
			try
			{
				using (FileStream stream = File.OpenRead(path))
				{
					byte[] head = new byte[24];
					if (stream.Read(head, 0, 24) < 24 || head[0] != 0x89 || head[1] != 0x50 || head[12] != 0x49 || head[13] != 0x48)
					{
						return (0, 0);
					}
					return (head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return (0, 0);
			}
		}

		/// <summary>The look's own frames' cost in the game's memory, in bytes.</summary>
		public long ArtMemory => Draft == null ? 0 : FramesMemory(LookFiles.FramesOf(ModRoot, Draft.Name));

		/// <summary>A stage's frames' cost in the game's memory, in bytes.</summary>
		public long StageMemory(string stage)
		{
			return Draft == null ? 0 : FramesMemory(LookFiles.StageFrames(ModRoot, Draft.Name, stage));
		}
	}
}
