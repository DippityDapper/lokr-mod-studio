using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Krita;

namespace Lokr.Studio.Art.Repaint
{
	/// <summary>A paint file's layers by name, each alone on a canvas-sized picture (its opacity applied, whether it is shown or not): an Aseprite file's image layers on its first frame, a Krita file's paint layers.</summary>
	public static class RepaintLayers
	{
		/// <summary>The file formats a paint file can be in, by extension.</summary>
		public static bool Readable(string path)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();
			return ext == KraReader.Extension || Array.IndexOf(AseReader.Extensions, ext) >= 0;
		}

		/// <summary>Reads a paint file's layers (the first of two with one name); throws ArtReadException when it can't be read (a file still being saved reads as broken).</summary>
		public static Dictionary<string, ArtImage> Read(string path, out int width, out int height)
		{
			if (Path.GetExtension(path).ToLowerInvariant() == KraReader.Extension)
				return Krita(path, out width, out height);
			return Aseprite(path, out width, out height);
		}

		/// <summary>An Aseprite file's image layers on frame 0 (grey and indexed colours turned into RGBA).</summary>
		static Dictionary<string, ArtImage> Aseprite(string path, out int width, out int height)
		{
			AseFile file = AseFile.Open(path);
			width = file.Width;
			height = file.Height;
			Dictionary<string, ArtImage> layers = new Dictionary<string, ArtImage>(StringComparer.Ordinal);
			uint[] palette = file.Palette(0);
			foreach (AseLayer layer in file.Layers)
			{
				if (layer.Kind != AseLayer.ImageKind || layers.ContainsKey(layer.Name))
					continue;
				ArtImage canvas = new ArtImage(file.Width, file.Height);
				AseCel cel = file.Source(file.Cel(0, layer.Index));
				if (cel != null && cel.Pixels != null)
				{
					int bpp = file.BytesPerPixel;
					int opacity = cel.Opacity * (layer.IsBackground ? 255 : layer.Opacity) / 255;
					for (int y = 0; y < cel.Height; y++)
					{
						int cy = cel.Y + y;
						if (cy < 0 || cy >= file.Height)
							continue;
						for (int x = 0; x < cel.Width; x++)
						{
							int cx = cel.X + x;
							if (cx < 0 || cx >= file.Width)
								continue;
							int s = (y * cel.Width + x) * bpp;
							int r, g, b, a;
							if (bpp == 4)
							{
								r = cel.Pixels[s];
								g = cel.Pixels[s + 1];
								b = cel.Pixels[s + 2];
								a = cel.Pixels[s + 3];
							}
							else if (bpp == 2)
							{
								r = g = b = cel.Pixels[s];
								a = cel.Pixels[s + 1];
							}
							else
							{
								int index = cel.Pixels[s];
								uint c = index < palette.Length && (layer.IsBackground || index != file.TransparentIndex) ? palette[index] : 0;
								r = (int)(c & 0xff);
								g = (int)(c >> 8 & 0xff);
								b = (int)(c >> 16 & 0xff);
								a = (int)(c >> 24);
							}
							a = a * opacity / 255;
							int d = (cy * file.Width + cx) * 4;
							canvas.Rgba[d] = (byte)r;
							canvas.Rgba[d + 1] = (byte)g;
							canvas.Rgba[d + 2] = (byte)b;
							canvas.Rgba[d + 3] = (byte)a;
						}
					}
				}
				layers[layer.Name] = canvas;
			}
			return layers;
		}

		/// <summary>A Krita file's paint layers, their offsets and opacity applied.</summary>
		static Dictionary<string, ArtImage> Krita(string path, out int width, out int height)
		{
			KraFile file = KraFile.Open(path);
			try
			{
				width = file.Document.Width;
				height = file.Document.Height;
				Dictionary<string, ArtImage> layers = new Dictionary<string, ArtImage>(StringComparer.Ordinal);
				foreach (KraNode node in file.Document.AllNodes())
				{
					if (node.Kind != KraNodeKind.Paint || layers.ContainsKey(node.Name))
						continue;
					ArtImage canvas = new ArtImage(width, height);
					KraPaintDevice device = file.Pixels(node, null);
					foreach (KraTile tile in device.Tiles)
					{
						for (int y = 0; y < device.TileHeight; y++)
						{
							int cy = tile.Y + node.Y + y;
							if (cy < 0 || cy >= height)
								continue;
							for (int x = 0; x < device.TileWidth; x++)
							{
								int cx = tile.X + node.X + x;
								if (cx < 0 || cx >= width)
									continue;
								int s = (y * device.TileWidth + x) * 4;
								int d = (cy * width + cx) * 4;
								canvas.Rgba[d] = tile.Rgba[s];
								canvas.Rgba[d + 1] = tile.Rgba[s + 1];
								canvas.Rgba[d + 2] = tile.Rgba[s + 2];
								canvas.Rgba[d + 3] = (byte)(tile.Rgba[s + 3] * node.Opacity / 255);
							}
						}
					}
					layers[node.Name] = canvas;
				}
				return layers;
			}
			finally
			{
				file.Dispose();
			}
		}
	}

	/// <summary>Reads a paint file made for repainting a game body (RepaintSheet) back into the mod, as the game's repaint reads it (the game's ModRepaints): each part's layer the modder changed becomes the part's picture (assets/units/&lt;unit&gt;/&lt;part&gt;.png, taken off the canvas by the part's place in the layout, at the game picture's pixels, grown when painted past it, with its rect in repaint.json), a layer left as it was stays the game's part (no picture, so the mod carries none of the game's art), and repaint.json names the game rig. Pictures of parts no longer changed are taken out. Writes a file only when its bytes change, whole or not at all: what it writes (and the folder it writes each through a temporary file in) and takes out is checked first, and nothing is changed when the computer won't let one be (ModChangeBlocked, said in Mod Studio's words where the art is watched).</summary>
	public sealed class RepaintImporter : IArtImporter
	{
		/// <summary>The paint file read (a full path).</summary>
		public string Source { get; }
		/// <summary>The mod folder written into.</summary>
		public readonly string ModFolder;
		/// <summary>The mod rig's name (its folder in the mod's assets/units).</summary>
		public readonly string Unit;

		/// <summary>An importer of a paint file into a mod folder as the rig named unit (the layout's when unit is null or empty).</summary>
		public RepaintImporter(string source, string modFolder, string unit)
		{
			Source = Path.GetFullPath(source);
			ModFolder = Path.GetFullPath(modFolder);
			Unit = unit;
			if (string.IsNullOrEmpty(Unit))
			{
				try
				{
					Unit = RepaintLayout.Load(Source).Unit;
				}
				catch (Exception)
				{
					Unit = Path.GetFileNameWithoutExtension(Source);
				}
			}
		}

		/// <summary>The mod rig's folder written into.</summary>
		public string UnitFolder => Path.Combine(ModFolder, "assets", "units", Unit);

		/// <summary>Reads the whole paint file and writes the repaint.</summary>
		public ArtImportReport Import()
		{
			return Import(null, true);
		}

		/// <summary>Reads the paint file (all of it: one file) and writes the repaint; when it can't be read and this isn't the last try, returns null having written nothing.</summary>
		public ArtImportReport Import(ICollection<string> changed, bool lastTry)
		{
			Stopwatch sw = Stopwatch.StartNew();
			string file = Path.GetFileName(Source);
			ArtImportReport report = new ArtImportReport { Source = Source, Unit = Unit, Folder = UnitFolder };
			if (!File.Exists(Source))
			{
				report.Notes.Add(ArtCode.SourceMissing, file, "");
				return report;
			}
			RepaintLayout layout;
			try
			{
				layout = RepaintLayout.Load(Source);
			}
			catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
			{
				report.Notes.Add(ArtCode.RepaintLayoutMissing, file, "", "layout", Path.GetFileName(RepaintLayout.PathFor(Source)), "why", e.Message);
				return report;
			}
			Dictionary<string, ArtImage> layers;
			int width, height;
			try
			{
				layers = RepaintLayers.Read(Source, out width, out height);
			}
			catch (ArtReadException e)
			{
				if (!lastTry)
					return null;
				report.Notes.Add(e.Note);
				report.Unreadable.Add(Source);
				return report;
			}
			catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
			{
				if (!lastTry)
					return null;
				report.Notes.Add(ArtCode.FileUnreadable, file, "", "why", e.Message);
				report.Unreadable.Add(Source);
				return report;
			}
			if (width != layout.Width || height != layout.Height)
				report.Notes.Add(ArtCode.RepaintCanvasResized, file, "", "width", width, "height", height, "first_width", layout.Width, "first_height", layout.Height);
			report.ReadMs = sw.Elapsed.TotalMilliseconds;
			sw.Restart();
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			ArtJsonObject parts = new ArtJsonObject();
			HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (RepaintPart part in layout.Parts)
			{
				if (!layers.TryGetValue(part.Name, out ArtImage layer))
				{
					report.Notes.Add(ArtCode.RepaintLayerMissing, file, part.Name);
					continue;
				}
				if (layer.Width != layout.Width || layer.Height != layout.Height)
					layer = layer.Crop(new ArtRect(0, 0, layout.Width, layout.Height));
				if (RepaintMath.Fingerprint(layer) == part.Written)
					continue;
				ArtRect rect = RepaintMath.PartRect(layer, part.Map, part.Width, part.Height);
				ArtImage picture = RepaintMath.Take(layer, part.Map, rect);
				string path = Path.Combine(UnitFolder, part.Name + ".png");
				files.Add((path, ArtPng.Encode(picture, CompressionLevel.Optimal)));
				keep.Add(path);
				report.Repainted.Add(part.Name);
				if (rect.X != 0 || rect.Y != 0 || rect.Width != part.Width || rect.Height != part.Height)
				{
					ArtJsonObject settings = new ArtJsonObject();
					settings.Set("rect", new List<object> { (double)rect.X, (double)rect.Y, (double)rect.Width, (double)rect.Height });
					parts.Set(part.Name, settings);
					report.Notes.Add(ArtCode.RepaintPartGrown, file, part.Name, "width", rect.Width, "height", rect.Height, "game_width", part.Width, "game_height", part.Height);
				}
			}
			List<string> gone = Directory.Exists(UnitFolder) ? Directory.GetFiles(UnitFolder, "*.png").Where(old => !keep.Contains(Path.GetFullPath(old))).ToList() : new List<string>();
			ArtJsonObject spec = new ArtJsonObject();
			spec.Set("rig", layout.Rig);
			if (parts.Keys.Count > 0)
				spec.Set("parts", parts);
			files.Add((Path.Combine(UnitFolder, "repaint.json"), System.Text.Encoding.UTF8.GetBytes(ArtJson.Write(spec))));
			List<(string path, byte[] bytes)> toWrite = files.Where(f => !Holds(f.path, f.bytes)).ToList();
			report.Unchanged += files.Count - toWrite.Count;
			ModChange.Check(toWrite.Select(f => f.path), gone.Concat(toWrite.Select(f => f.path)), ModFolder);
			Directory.CreateDirectory(UnitFolder);
			foreach ((string path, byte[] bytes) in toWrite)
			{
				FlipbookWriter.WriteIfChanged(path, bytes);
				report.Written.Add(Path.GetFullPath(path));
			}
			foreach (string old in gone)
			{
				File.Delete(old);
				report.Removed.Add(old);
			}
			report.Wrote = report.Written.Count > 0;
			report.WriteMs = sw.Elapsed.TotalMilliseconds;
			return report;
		}

		/// <summary>Whether a file is there holding these bytes already.</summary>
		static bool Holds(string path, byte[] bytes)
		{
			if (!File.Exists(path))
				return false;
			byte[] now = File.ReadAllBytes(path);
			return now.Length == bytes.Length && now.SequenceEqual(bytes);
		}
	}
}
