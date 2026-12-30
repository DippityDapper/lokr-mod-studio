using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Lokr.Studio.Art
{
	/// <summary>How much a note matters: Info says what was done, Warning that the art isn't drawn exactly as made, Error that the game can't use the unit as it is.</summary>
	public enum ArtSeverity
	{
		/// <summary>What was done (an everyday name read as the game's, a storyboard scene used).</summary>
		Info,
		/// <summary>Drawn, but not exactly as the art program draws it, or not as the game will play it.</summary>
		Warning,
		/// <summary>The game can't use the unit as it is (no Stand, a file that can't be read).</summary>
		Error
	}

	/// <summary>What reading art and writing it as a flipbook found, as codes: the screens word them through StudioText (ArtWords), each note carrying the values its words need.</summary>
	public enum ArtCode
	{
		/// <summary>Error: the source file or folder isn't there.</summary>
		SourceMissing,
		/// <summary>Error: the source holds no art the program reads (.kra files, Aseprite files, Photoshop files, PNG frames).</summary>
		NoArt,
		/// <summary>Error: the source is the unit's own folder in the mod (or holds it), so it would be read from and written into at once (folder).</summary>
		SourceIsDestination,
		/// <summary>Error: a file couldn't be read (why: the computer's own words).</summary>
		FileUnreadable,
		/// <summary>Error: there is no Stand animation, which every flipbook needs.</summary>
		StandMissing,
		/// <summary>Error: the frames are bigger than the game's 4096 pixel picture (width, height, most).</summary>
		FramesTooBig,
		/// <summary>Warning: the unit's different pictures may not all fit the game's one 4096 by 4096 picture, even made as small as they are made (count, most).</summary>
		AtlasMayOverflow,
		/// <summary>Info: the frames were scaled down so the game can pack them into its one picture per character (percent, most, height: the tallest figure written).</summary>
		ScaledToFit,
		/// <summary>Info: the frames were scaled down to the detail chosen, the tallest figure that many pixels (percent, height, pixels: the detail chosen).</summary>
		ScaledForDetail,
		/// <summary>Info: an everyday name was read as the game's animation (artist, animation).</summary>
		AliasUsed,
		/// <summary>Warning: an animation the game's units don't play on their own; only an ability naming it plays it (artist, animation).</summary>
		NotPlayed,
		/// <summary>Warning: two sources give the same animation; the second is used (animation, artist, first_file, first_artist).</summary>
		DuplicateAnimation,
		/// <summary>Info: a storyboard scene is an animation (scene, animation, first, last).</summary>
		SceneUsed,
		/// <summary>Info: only the top-level layer or group named like a storyboard scene is drawn for it (scene).</summary>
		SceneLayer,
		/// <summary>Warning: a source's canvas differs in size from the first's, so they are lined up by their bottom middle (width, height, first_file, first_width, first_height).</summary>
		CanvasSizeDiffers,
		/// <summary>Warning: an animation's PNG frames differ in size, so they are lined up by their bottom middle (animation, frame, width, height, first_width, first_height).</summary>
		FrameSizeDiffers,
		/// <summary>Warning: a frame number is missing from an animation's PNG files; the frames after it move up (animation, frame).</summary>
		FrameGap,
		/// <summary>Warning: two PNG files of an animation have the same frame number; the first by name is used (animation, frame).</summary>
		FrameTwice,
		/// <summary>Warning: every frame is empty, so the frames are written at the canvas size.</summary>
		AllEmpty,
		/// <summary>Info: an animation plays at its own frame rate, not the unit's (animation, fps, unit_fps).</summary>
		OwnFps,
		/// <summary>Info: the unit's feet were found in Stand: the middle of its lowest pixels (x, y: the pivot as percentages of the frame, from its left and bottom).</summary>
		PivotFromStand,
		/// <summary>Info: the unit's feet are where the artist marked them with a slice (slice; x, y: the pivot as percentages of the frame, from its left and bottom).</summary>
		PivotFromSlice,
		/// <summary>Info: the frames look like pixel art (small, hard edges), so they are drawn with sharp pixels.</summary>
		PixelArtFilter,
		/// <summary>Info: an animation's source is gone, so its frames were taken out of the mod (animation).</summary>
		AnimationRemoved,
		/// <summary>Warning: flipbook.json named events on frames an animation no longer has; they were taken out (animation, event, frames).</summary>
		EventsDropped,
		/// <summary>Warning: an animation's hit or end was on frames it no longer has, so it moved to its last frame (animation, event, frames, frame).</summary>
		EventsMoved,
		/// <summary>Info: an attach point is where the artist marked it with a slice (slice, point).</summary>
		PointFromSlice,
		/// <summary>Info: a soft ground shadow is drawn under the unit's frames (portrait poses aside).</summary>
		ShadowDrawn,
		/// <summary>Info: standing frames whose feet were off the ground line were moved onto it (count).</summary>
		FeetLinedUp,
		/// <summary>Warning: the unit's flipbook.json can't be read, so it is left as it is (at: the character where it went wrong).</summary>
		SettingsUnreadable,
		/// <summary>Error: a .kra file is not a complete ZIP archive, often because it is still being saved (why: the computer's own words).</summary>
		KritaIncomplete,
		/// <summary>Error: a .kra file has no maindoc.xml, so it isn't a Krita file.</summary>
		KritaNotKrita,
		/// <summary>Error: a .kra file's maindoc.xml has no image.</summary>
		KritaNoImage,
		/// <summary>Info: the bottom layer only fills the canvas with one colour, so it is left out as the background.</summary>
		KritaBackgroundLeftOut,
		/// <summary>Info: the canvas's background colour is left out (a character is drawn on the battlefield).</summary>
		KritaCanvasColorLeftOut,
		/// <summary>Warning: the bottom layer fills the whole canvas and is painted on, so it is kept and the frames are the canvas's size (hiding it in Krita leaves it out).</summary>
		KritaFilledLayer,
		/// <summary>Info: the image isn't 8-bit RGBA, so groups are blended in 8-bit sRGB, which can differ from Krita by a step or two (space).</summary>
		KritaImageNotRgba8,
		/// <summary>Warning: a layer's keyframes file is missing, so it shows its first picture throughout (keyframes).</summary>
		KritaKeyframesFileMissing,
		/// <summary>Warning: a layer's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		KritaBlendMode,
		/// <summary>Warning: a group's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		KritaGroupBlendMode,
		/// <summary>Warning: a layer's keyframes other than its pixels (opacity, transform) aren't played yet; its own setting is used throughout (channels).</summary>
		KritaKeyframeChannels,
		/// <summary>Warning: a filter, transform or colourise mask isn't applied yet, so the layer is drawn without it (mask).</summary>
		KritaMaskIgnored,
		/// <summary>Warning: an animated transparency mask; its first keyframe is used throughout (mask).</summary>
		KritaMaskAnimated,
		/// <summary>Warning: a pass-through group's opacity isn't applied yet (percent).</summary>
		KritaPassThroughOpacity,
		/// <summary>Warning: a clone layer of something other than a paint layer is left out (source).</summary>
		KritaCloneUnreadable,
		/// <summary>Info: a clone layer is drawn as a copy of its source layer's pixels (source).</summary>
		KritaCloneDrawn,
		/// <summary>Warning: a vector layer isn't drawn yet; converting it to a paint layer in Krita uses it.</summary>
		KritaVectorLayer,
		/// <summary>Warning: a filter layer isn't applied yet, so it is left out.</summary>
		KritaFilterLayer,
		/// <summary>Warning: a fill layer isn't drawn yet, so it is left out.</summary>
		KritaFillLayer,
		/// <summary>Warning: a file layer isn't drawn yet, so it is left out.</summary>
		KritaFileLayer,
		/// <summary>Warning: a layer of a kind the reader doesn't know is left out (type).</summary>
		KritaUnknownLayer,
		/// <summary>Warning: a layer's pixel file is missing (pixels).</summary>
		KritaPixelsMissing,
		/// <summary>Warning: a layer's colour space can't be read yet, so it is left out (space).</summary>
		KritaColorSpaceUnreadable,
		/// <summary>Info: a layer's colours are converted to 8-bit sRGB; Krita's own conversion may differ by a step or two (space).</summary>
		KritaColorConverted,
		/// <summary>Info: a layer's colour profile is linear light, so its colours are converted to sRGB.</summary>
		KritaLinearConverted,
		/// <summary>Warning: a layer's pixels are in a tile format version that can't be read yet (version).</summary>
		KritaTileVersion,
		/// <summary>Warning: a layer's pixels are a size its colour space doesn't have, so it is left out (size, expected, space).</summary>
		KritaPixelSize,
		/// <summary>Warning: only some of a layer's tiles could be read; the file may be damaged (found, count).</summary>
		KritaTilesMissing,
		/// <summary>Warning: some of a layer's tiles were damaged and are left out (count).</summary>
		KritaTilesDamaged,
		/// <summary>Error: an Aseprite file is cut short or damaged, often because it is still being saved (why).</summary>
		AsepriteIncomplete,
		/// <summary>Error: a file named .aseprite or .ase isn't an Aseprite file.</summary>
		AsepriteNotAseprite,
		/// <summary>Error: an Aseprite file's colour depth isn't one Aseprite has (depth).</summary>
		AsepriteColorDepth,
		/// <summary>Info: an Aseprite tag is an animation (tag, animation, first, last: the frames it starts and ends on, direction, frames: how many it plays, fps).</summary>
		AsepriteTagUsed,
		/// <summary>Info: a tag's repeat count isn't used, since the game loops the animation (tag, animation, repeat).</summary>
		AsepriteRepeatIgnored,
		/// <summary>Info: frames in no tag aren't in any animation (frames).</summary>
		AsepriteUntaggedFrames,
		/// <summary>Warning: no frame rate up to 60 plays the frames' durations exactly, so they are rounded (animation, fps, ms: the most a frame is off).</summary>
		AsepriteTimingRounded,
		/// <summary>Info: a hidden layer is left out.</summary>
		AsepriteHiddenLeftOut,
		/// <summary>Info: a reference layer, or a guide (a name starting with "_", or ref, reference), is left out.</summary>
		AsepriteGuideLeftOut,
		/// <summary>Info: the Background layer only fills the canvas with one colour, so it is left out.</summary>
		AsepriteBackgroundLeftOut,
		/// <summary>Warning: the Background layer is painted on, so it is kept and the frames are the canvas's size (making it a normal layer, or hiding it, in Aseprite leaves it out).</summary>
		AsepriteFilledBackground,
		/// <summary>Warning: a layer's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		AsepriteBlendMode,
		/// <summary>Warning: a group's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		AsepriteGroupBlendMode,
		/// <summary>Warning: a tilemap layer's tileset isn't in the file, so it is left out.</summary>
		AsepriteTilesetMissing,
		/// <summary>Warning: a cel is stored in a way that can't be read yet, so it is left out (frame).</summary>
		AsepriteCelUnreadable,
		/// <summary>Error: a Photoshop file is cut short or damaged, often because it is still being saved (why).</summary>
		PsdIncomplete,
		/// <summary>Error: a file named .psd or .psb isn't a Photoshop file.</summary>
		PsdNotPhotoshop,
		/// <summary>Error: a Photoshop file's colour mode isn't read (RGB and Grayscale are) (mode).</summary>
		PsdColorMode,
		/// <summary>Error: a Photoshop file's bits a channel aren't read (8 and 16 are) (depth).</summary>
		PsdDepth,
		/// <summary>Info: a Photoshop group is an animation, its layers the frames (animation, frames, order: numbers or stack, fps: 0 when the unit's).</summary>
		PsdGroupUsed,
		/// <summary>Info: the file has no layers, so the picture Photoshop saved with it is used.</summary>
		PsdMergedUsed,
		/// <summary>Info: a hidden layer is left out.</summary>
		PsdHiddenLeftOut,
		/// <summary>Info: a guide (a name starting with "_", or ref, reference) is left out.</summary>
		PsdGuideLeftOut,
		/// <summary>Info: the bottom layer only fills the canvas with one colour, so it is left out as the background.</summary>
		PsdBackgroundLeftOut,
		/// <summary>Info: a top-level layer or group in a file with animation groups isn't in one, so it is left out.</summary>
		PsdOutsideAnimations,
		/// <summary>Warning: the bottom layer fills the whole canvas and is painted on, so it is kept and the frames are the canvas's size.</summary>
		PsdFilledBackground,
		/// <summary>Warning: a layer's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		PsdBlendMode,
		/// <summary>Warning: a group's blend mode isn't drawn yet, so it is drawn as Normal (mode).</summary>
		PsdGroupBlendMode,
		/// <summary>Warning: an adjustment or fill layer isn't drawn yet, so it is left out (kind: its block's key).</summary>
		PsdAdjustmentLayer,
		/// <summary>Warning: a layer's style effects (shadows, strokes, glows) aren't drawn yet.</summary>
		PsdEffects,
		/// <summary>Warning: a layer's vector mask isn't applied yet.</summary>
		PsdVectorMask,
		/// <summary>Warning: a layer's pixels are stored in a way that can't be read yet, so it is left out (compression).</summary>
		PsdChannelUnreadable,
		/// <summary>Warning: an animation group has no layers to be its frames.</summary>
		PsdEmptyGroup,
		/// <summary>Warning: no frame rate up to 60 plays the frames' durations exactly, so they are rounded (animation, fps, ms: the most a frame is off).</summary>
		PsdTimingRounded,
		/// <summary>Info: the unit's feet are where the artist marked them with a layer (slice: its name; x, y: the pivot as percentages of the frame, from its left and bottom).</summary>
		PivotFromLayer,
		/// <summary>Error: a PNG file isn't a PNG.</summary>
		PngNotPng,
		/// <summary>Error: an interlaced PNG, which isn't read (saving it again without interlacing fixes it).</summary>
		PngInterlaced,
		/// <summary>Error: a PNG file's pixels are cut short (it may still be being written).</summary>
		PngCutShort,
		/// <summary>Error: a repaint's paint file has no layout beside it, or it can't be read, so its layers can't be put back on the game's parts (layout, why).</summary>
		RepaintLayoutMissing,
		/// <summary>Warning: a repaint's canvas isn't the size it was made at, so its parts may not sit where they were (width, height, first_width, first_height).</summary>
		RepaintCanvasResized,
		/// <summary>Info: a part's layer isn't in the paint file, so the game's own part is drawn (the layer is the part).</summary>
		RepaintLayerMissing,
		/// <summary>Info: a part was painted past the game's picture of it, so it is drawn bigger (the layer is the part; width, height: its picture now; game_width, game_height: the game's).</summary>
		RepaintPartGrown,
		/// <summary>Warning: an animation set to play as some of the game's animations isn't in the art by that name any more (renamed or taken out), so they play what the game plays without them (artist; animations: the game names, by commas).</summary>
		RoleGone,
		/// <summary>Info: a plain PNG is a sprite sheet cut by a grid (frames, columns, rows; width, height: a frame's).</summary>
		SheetCut,
		/// <summary>Info: a sprite sheet read with its data file (kind: aseprite or texturepacker, frames, tags).</summary>
		SheetData,
		/// <summary>Error: a sprite sheet's data file can't be read (why).</summary>
		SheetUnreadable,
		/// <summary>Error: the picture a sprite sheet's data file names isn't there (image).</summary>
		SheetImageMissing,
		/// <summary>Warning: an animation's frames as typed name a frame the art hasn't, or none, so it is left out (animation, word, problem: Empty, Unknown or BadHold).</summary>
		FramesTypedWrong,
		/// <summary>Info: loose PNG files are read as a pack of named poses (count; shared: the name every file starts with, left off).</summary>
		PosesRead
	}

	/// <summary>One thing an art import found: its code, the source file and layer it is about, and the values its words need (by placeholder name, as text).</summary>
	public sealed class ArtNote : IEquatable<ArtNote>
	{
		/// <summary>What was found.</summary>
		public readonly ArtCode Code;
		/// <summary>The source file's name (no folder) it is about, or "".</summary>
		public readonly string File;
		/// <summary>The layer's path in the art program ("Body / Arm"), or "".</summary>
		public readonly string Layer;
		/// <summary>The values its words need, by placeholder name.</summary>
		readonly KeyValuePair<string, string>[] values;

		/// <summary>A note about a file and a layer, with values given as name and value pairs (numbers written the invariant way).</summary>
		public ArtNote(ArtCode code, string file, string layer, params object[] nameValuePairs)
		{
			Code = code;
			File = file ?? "";
			Layer = layer ?? "";
			int n = nameValuePairs == null ? 0 : nameValuePairs.Length / 2;
			values = new KeyValuePair<string, string>[n];
			for (int i = 0; i < n; i++)
				values[i] = new KeyValuePair<string, string>((string)nameValuePairs[i * 2], Text(nameValuePairs[i * 2 + 1]));
		}

		/// <summary>The same note about another file and layer (a note made where neither was known).</summary>
		public ArtNote About(string file, string layer)
		{
			object[] pairs = new object[values.Length * 2];
			for (int i = 0; i < values.Length; i++)
			{
				pairs[i * 2] = values[i].Key;
				pairs[i * 2 + 1] = values[i].Value;
			}
			return new ArtNote(Code, file, layer, pairs);
		}

		/// <summary>How much it matters.</summary>
		public ArtSeverity Severity { get { return SeverityOf(Code); } }

		/// <summary>Its values, by placeholder name, in the order given.</summary>
		public IReadOnlyList<KeyValuePair<string, string>> Values { get { return values; } }

		/// <summary>A value by placeholder name, or "" when it has none.</summary>
		public string Value(string name)
		{
			foreach (KeyValuePair<string, string> v in values)
				if (v.Key == name)
					return v.Value;
			return "";
		}

		/// <summary>How much a code matters.</summary>
		public static ArtSeverity SeverityOf(ArtCode code)
		{
			switch (code)
			{
				case ArtCode.SourceMissing:
				case ArtCode.NoArt:
				case ArtCode.SourceIsDestination:
				case ArtCode.FileUnreadable:
				case ArtCode.StandMissing:
				case ArtCode.FramesTooBig:
				case ArtCode.KritaIncomplete:
				case ArtCode.KritaNotKrita:
				case ArtCode.KritaNoImage:
				case ArtCode.AsepriteIncomplete:
				case ArtCode.AsepriteNotAseprite:
				case ArtCode.AsepriteColorDepth:
				case ArtCode.PsdIncomplete:
				case ArtCode.PsdNotPhotoshop:
				case ArtCode.PsdColorMode:
				case ArtCode.PsdDepth:
				case ArtCode.PngNotPng:
				case ArtCode.PngInterlaced:
				case ArtCode.PngCutShort:
				case ArtCode.RepaintLayoutMissing:
				case ArtCode.SheetUnreadable:
				case ArtCode.SheetImageMissing:
					return ArtSeverity.Error;
				case ArtCode.AliasUsed:
				case ArtCode.SceneUsed:
				case ArtCode.SceneLayer:
				case ArtCode.OwnFps:
				case ArtCode.PivotFromStand:
				case ArtCode.PivotFromSlice:
				case ArtCode.PointFromSlice:
				case ArtCode.ShadowDrawn:
				case ArtCode.FeetLinedUp:
				case ArtCode.AsepriteTagUsed:
				case ArtCode.AsepriteRepeatIgnored:
				case ArtCode.AsepriteUntaggedFrames:
				case ArtCode.AsepriteHiddenLeftOut:
				case ArtCode.AsepriteGuideLeftOut:
				case ArtCode.AsepriteBackgroundLeftOut:
				case ArtCode.PsdGroupUsed:
				case ArtCode.PsdMergedUsed:
				case ArtCode.PsdHiddenLeftOut:
				case ArtCode.PsdGuideLeftOut:
				case ArtCode.PsdBackgroundLeftOut:
				case ArtCode.PsdOutsideAnimations:
				case ArtCode.PivotFromLayer:
				case ArtCode.PixelArtFilter:
				case ArtCode.ScaledToFit:
				case ArtCode.ScaledForDetail:
				case ArtCode.AnimationRemoved:
				case ArtCode.KritaImageNotRgba8:
				case ArtCode.RepaintLayerMissing:
				case ArtCode.RepaintPartGrown:
				case ArtCode.KritaBackgroundLeftOut:
				case ArtCode.KritaCanvasColorLeftOut:
				case ArtCode.KritaCloneDrawn:
				case ArtCode.KritaColorConverted:
				case ArtCode.KritaLinearConverted:
				case ArtCode.SheetCut:
				case ArtCode.SheetData:
				case ArtCode.PosesRead:
					return ArtSeverity.Info;
				default:
					return ArtSeverity.Warning;
			}
		}

		/// <summary>A value as text, numbers the invariant way.</summary>
		static string Text(object value)
		{
			if (value == null)
				return "";
			IFormattable f = value as IFormattable;
			return f != null ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
		}

		/// <summary>The same code, file, layer and values.</summary>
		public bool Equals(ArtNote other)
		{
			if (other == null || other.Code != Code || other.File != File || other.Layer != Layer || other.values.Length != values.Length)
				return false;
			for (int i = 0; i < values.Length; i++)
				if (values[i].Key != other.values[i].Key || values[i].Value != other.values[i].Value)
					return false;
			return true;
		}

		/// <summary>The same code, file, layer and values.</summary>
		public override bool Equals(object obj)
		{
			return Equals(obj as ArtNote);
		}

		/// <summary>A hash of the code, file, layer and values.</summary>
		public override int GetHashCode()
		{
			int h = (int)Code * 397 ^ File.GetHashCode() ^ Layer.GetHashCode() * 31;
			foreach (KeyValuePair<string, string> v in values)
				h = h * 31 + v.Value.GetHashCode();
			return h;
		}

		/// <summary>The code and its values on one line, for logs (never shown on screen: ArtWords words it).</summary>
		public override string ToString()
		{
			StringBuilder sb = new StringBuilder();
			sb.Append(Severity.ToString().ToLowerInvariant()).Append(' ').Append(Code);
			if (File.Length > 0)
				sb.Append(" file=").Append(File);
			if (Layer.Length > 0)
				sb.Append(" layer=\"").Append(Layer).Append('"');
			foreach (KeyValuePair<string, string> v in values)
				sb.Append(' ').Append(v.Key).Append('=').Append(v.Value);
			return sb.ToString();
		}
	}

	/// <summary>Notes gathered while reading, each kept once.</summary>
	public sealed class ArtNotes
	{
		/// <summary>The notes in the order first met.</summary>
		readonly List<ArtNote> list = new List<ArtNote>();
		/// <summary>Those already kept.</summary>
		readonly HashSet<ArtNote> seen = new HashSet<ArtNote>();

		/// <summary>The notes in the order first met.</summary>
		public IReadOnlyList<ArtNote> All { get { return list; } }

		/// <summary>How many there are.</summary>
		public int Count { get { return list.Count; } }

		/// <summary>Keeps a note unless the same one is already kept (thread-safe).</summary>
		public void Add(ArtNote note)
		{
			lock (list)
			{
				if (seen.Add(note))
					list.Add(note);
			}
		}

		/// <summary>Keeps a note about a file and a layer.</summary>
		public void Add(ArtCode code, string file, string layer, params object[] nameValuePairs)
		{
			Add(new ArtNote(code, file, layer, nameValuePairs));
		}

		/// <summary>Keeps every note of another list.</summary>
		public void AddRange(IEnumerable<ArtNote> notes)
		{
			foreach (ArtNote n in notes)
				Add(n);
		}

		/// <summary>Whether any note is an error.</summary>
		public bool HasErrors
		{
			get
			{
				lock (list)
				{
					foreach (ArtNote n in list)
						if (n.Severity == ArtSeverity.Error)
							return true;
					return false;
				}
			}
		}

		/// <summary>Whether a note of this code is kept.</summary>
		public bool Has(ArtCode code)
		{
			lock (list)
			{
				foreach (ArtNote n in list)
					if (n.Code == code)
						return true;
				return false;
			}
		}
	}

	/// <summary>A file the art readers couldn't read, carrying the note that says why (so a watcher can try again: a file still being saved reads as broken).</summary>
	public sealed class ArtReadException : Exception
	{
		/// <summary>Why, as a note.</summary>
		public readonly ArtNote Note;

		/// <summary>A read that failed for the reason a note gives.</summary>
		public ArtReadException(ArtNote note, Exception inner) : base(note.ToString(), inner)
		{
			Note = note;
		}
	}
}
