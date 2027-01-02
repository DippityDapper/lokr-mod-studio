using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Lokr.Studio.Art
{
	/// <summary>A unit's own art recoloured (kept in its art settings: FlipbookChoices.Recolour): some of its colours swapped for others, each by the colour it shows as in the art's palette (ArtPalette: every colour of pixel art, a range of alike colours of painted art), and every colour not swapped turned round the colour wheel, made stronger or greyer and lighter or darker.</summary>
	public sealed class ArtRecolour
	{
		/// <summary>The farthest the hue turns each way, in degrees.</summary>
		public const double MostHue = 360;
		/// <summary>The most saturation and brightness are multiplied by.</summary>
		public const double MostTimes = 10;

		/// <summary>The colours swapped, each "#rrggbb" of the art's palette to "#rrggbb", in order of the art's colour.</summary>
		public readonly SortedDictionary<string, string> Swaps = new SortedDictionary<string, string>(StringComparer.Ordinal);
		/// <summary>How far the colours not swapped turn round the colour wheel, in degrees.</summary>
		public double Hue;
		/// <summary>How much stronger (above 1) or greyer (below 1) the colours not swapped are.</summary>
		public double Saturation = 1;
		/// <summary>How much lighter (above 1) or darker (below 1) the colours not swapped are.</summary>
		public double Brightness = 1;

		/// <summary>Whether it changes no colour.</summary>
		public bool Identity => Swaps.Count == 0 && !Turns;

		/// <summary>Whether it turns the colours not swapped (a hue, saturation or brightness of its own).</summary>
		public bool Turns => Math.Abs(Hue) >= 1e-6 && Math.Abs(Hue % 360) >= 1e-6 || Math.Abs(Saturation - 1) >= 1e-6 || Math.Abs(Brightness - 1) >= 1e-6;

		/// <summary>A recolour read from its kept object (the identity for null).</summary>
		public static ArtRecolour From(ArtJsonObject o)
		{
			ArtRecolour r = new ArtRecolour();
			if (o == null)
				return r;
			if (o.Get("swaps") is ArtJsonObject swaps)
				foreach (string key in swaps.Keys)
				{
					string from = Hex(key), to = Hex(swaps.Get(key) as string);
					if (from != null && to != null)
						r.Swaps[from] = to;
				}
			r.Hue = Clamp(Number(o.Get("hue"), 0), -MostHue, MostHue);
			r.Saturation = Clamp(Number(o.Get("saturation"), 1), 0, MostTimes);
			r.Brightness = Clamp(Number(o.Get("brightness"), 1), 0, MostTimes);
			return r;
		}

		/// <summary>The recolour as its kept object (only what it changes), or null for the identity.</summary>
		public ArtJsonObject ToJson()
		{
			if (Identity)
				return null;
			ArtJsonObject o = new ArtJsonObject();
			if (Swaps.Count > 0)
			{
				ArtJsonObject swaps = o.Child("swaps");
				foreach (KeyValuePair<string, string> kv in Swaps)
					swaps.Set(kv.Key, kv.Value);
			}
			if (Math.Abs(Hue) >= 1e-6)
				o.Set("hue", Math.Round(Hue, 2));
			if (Math.Abs(Saturation - 1) >= 1e-6)
				o.Set("saturation", Math.Round(Saturation, 3));
			if (Math.Abs(Brightness - 1) >= 1e-6)
				o.Set("brightness", Math.Round(Brightness, 3));
			return o;
		}

		/// <summary>A copy.</summary>
		public ArtRecolour Clone()
		{
			ArtRecolour r = new ArtRecolour { Hue = Hue, Saturation = Saturation, Brightness = Brightness };
			foreach (KeyValuePair<string, string> kv in Swaps)
				r.Swaps[kv.Key] = kv.Value;
			return r;
		}

		/// <summary>The same recolour kept within its limits, its colours written alike.</summary>
		public ArtRecolour Limited()
		{
			return From(ToJson());
		}

		/// <summary>Whether it is the same as another.</summary>
		public bool Same(ArtRecolour o)
		{
			ArtJsonObject a = ToJson(), b = o?.ToJson();
			return o != null && (a == null ? b == null : b != null && ArtJson.Write(a) == ArtJson.Write(b));
		}

		/// <summary>The colour a colour of the art's palette is swapped for ("#rrggbb"), or null when it isn't.</summary>
		public string SwapOf(string colour)
		{
			string from = Hex(colour);
			return from != null && Swaps.TryGetValue(from, out string to) ? to : null;
		}

		/// <summary>A colour as the recolour keeps it, "#rrggbb" in lower case, from "#rrggbb", "rrggbb" or "#rgb"; null when it is none of them.</summary>
		public static string Hex(string typed)
		{
			string text = (typed ?? "").Trim().TrimStart('#');
			if (text.Length == 3)
				text = new string(new[] { text[0], text[0], text[1], text[1], text[2], text[2] });
			if (text.Length != 6 || !uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
				return null;
			return "#" + text.ToLowerInvariant();
		}

		/// <summary>A colour's red, green and blue from "#rrggbb" (black for none).</summary>
		public static (byte r, byte g, byte b) Rgb(string hex)
		{
			string h = Hex(hex);
			if (h == null)
				return (0, 0, 0);
			uint v = uint.Parse(h.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
		}

		/// <summary>A colour as "#rrggbb".</summary>
		public static string Hex(byte r, byte g, byte b)
		{
			return "#" + r.ToString("x2", CultureInfo.InvariantCulture) + g.ToString("x2", CultureInfo.InvariantCulture) + b.ToString("x2", CultureInfo.InvariantCulture);
		}

		/// <summary>A kept number, or a default.</summary>
		static double Number(object v, double otherwise)
		{
			return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : otherwise;
		}

		/// <summary>A number kept within limits.</summary>
		static double Clamp(double v, double least, double most)
		{
			return Math.Max(least, Math.Min(most, v));
		}
	}

	/// <summary>One colour of a unit's art as the recolour lists it: the colour it shows as ("#rrggbb"), how much of the art it covers (its visible pixels, weighted by how much each shows), and for painted art how many of the art's colours its range holds.</summary>
	public sealed class ArtSwatch
	{
		/// <summary>The colour, "#rrggbb": the art's own (pixel art), or the middle of its range (painted art).</summary>
		public string Hex = "";
		/// <summary>How much of the art it covers, 0 to 1.</summary>
		public double Share;
		/// <summary>Its visible pixels over every distinct frame, each weighted by how much it shows.</summary>
		public double Pixels;
		/// <summary>Whether it is a range of alike colours (painted art), not one colour.</summary>
		public bool Range;
		/// <summary>How many of the art's colours it holds (1 for pixel art; painted art counts them in steps of 8 a channel).</summary>
		public int Colours = 1;
	}

	/// <summary>The colours of a unit's art as the recolour swaps them, from its distinct frames' visible pixels: art of at most MostExact colours (pixel art) lists each of them; other art is grouped into at most Ranges ranges of alike colours (its colours in steps of 8 a channel, cut by their weighted median along their widest channel), each listed by its middle colour; every pixel belongs to one swatch.</summary>
	public sealed class ArtPalette
	{
		/// <summary>The most colours art may have to list each of them (FlipbookWriter.PixelArtColours: as many as pixel art has).</summary>
		public const int MostExact = FlipbookWriter.PixelArtColours;
		/// <summary>The ranges painted art is grouped into.</summary>
		public const int Ranges = 8;
		/// <summary>How far, in red, green and blue, a kept range's colour may be from a range of the art now and still be it (painted art changed a little since).</summary>
		public const double RangeReach = 48;

		/// <summary>The swatches, the most covering first.</summary>
		public readonly List<ArtSwatch> Swatches = new List<ArtSwatch>();
		/// <summary>Whether its swatches are ranges (painted art), not the art's own colours.</summary>
		public bool Grouped;
		/// <summary>For pixel art, each colour's swatch.</summary>
		readonly Dictionary<uint, int> exact = new Dictionary<uint, int>();
		/// <summary>For painted art, each colour step's swatch (-1: not in the art).</summary>
		int[] steps;

		/// <summary>The palette of frames (each picture counted once), in one pass: each colour counted while there are at most MostExact, and every colour's step of 8 a channel for ranges.</summary>
		public static ArtPalette Of(IEnumerable<ArtImage> frames)
		{
			ArtPalette palette = new ArtPalette();
			HashSet<ArtImage> seen = new HashSet<ArtImage>();
			Dictionary<uint, double> exact = new Dictionary<uint, double>();
			double[] stepWeight = new double[32768];
			double[] stepSum = new double[32768 * 3];
			double total = 0;
			foreach (ArtImage f in frames)
			{
				if (f == null || !seen.Add(f))
					continue;
				byte[] p = f.Rgba;
				for (int i = 0; i + 3 < p.Length; i += 4)
				{
					if (p[i + 3] == 0)
						continue;
					double w = p[i + 3] / 255.0;
					int s = (p[i] >> 3) << 10 | (p[i + 1] >> 3) << 5 | (p[i + 2] >> 3);
					stepWeight[s] += w;
					stepSum[s * 3] += p[i] * w;
					stepSum[s * 3 + 1] += p[i + 1] * w;
					stepSum[s * 3 + 2] += p[i + 2] * w;
					total += w;
					if (exact == null)
						continue;
					uint key = (uint)(p[i] << 16 | p[i + 1] << 8 | p[i + 2]);
					exact.TryGetValue(key, out double had);
					exact[key] = had + w;
					if (exact.Count > MostExact)
						exact = null;
				}
			}
			if (total <= 0)
				return palette;
			if (exact != null)
			{
				foreach (KeyValuePair<uint, double> kv in exact.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key))
				{
					palette.exact[kv.Key] = palette.Swatches.Count;
					palette.Swatches.Add(new ArtSwatch { Hex = ArtRecolour.Hex((byte)(kv.Key >> 16), (byte)(kv.Key >> 8), (byte)kv.Key), Pixels = kv.Value, Share = kv.Value / total });
				}
				return palette;
			}
			palette.Grouped = true;
			palette.Group(stepWeight, stepSum, total);
			return palette;
		}

		/// <summary>A palette of pixel art's own colours as listed (swatches of one colour each), the most covering first.</summary>
		public static ArtPalette OfColours(IEnumerable<ArtSwatch> swatches)
		{
			ArtPalette palette = new ArtPalette();
			foreach (ArtSwatch swatch in swatches ?? new ArtSwatch[0])
			{
				(byte r, byte g, byte b) = ArtRecolour.Rgb(swatch.Hex);
				uint key = (uint)(r << 16 | g << 8 | b);
				if (swatch.Range || palette.exact.ContainsKey(key))
					continue;
				palette.exact[key] = palette.Swatches.Count;
				palette.Swatches.Add(swatch);
			}
			return palette;
		}

		/// <summary>Groups the art's colours into ranges (Ranges at most) by median cut over their steps of 8 a channel (each step's weight and weighted sums of red, green and blue), each range listed by its weighted middle colour.</summary>
		void Group(double[] stepWeight, double[] stepSum, double total)
		{
			List<List<int>> boxes = new List<List<int>> { Enumerable.Range(0, 32768).Where(s => stepWeight[s] > 0).ToList() };
			while (boxes.Count < Ranges)
			{
				int pick = -1;
				double best = 0;
				int axis = 0;
				for (int k = 0; k < boxes.Count; k++)
				{
					if (boxes[k].Count < 2)
						continue;
					for (int c = 0; c < 3; c++)
					{
						int shift = 10 - c * 5;
						int least = boxes[k].Min(s => (s >> shift) & 31), most = boxes[k].Max(s => (s >> shift) & 31);
						double weight = boxes[k].Sum(s => stepWeight[s]);
						double score = (most - least) * Math.Sqrt(weight);
						if (score > best)
						{
							best = score;
							pick = k;
							axis = c;
						}
					}
				}
				if (pick < 0)
					break;
				int by = 10 - axis * 5;
				List<int> sorted = boxes[pick].OrderBy(s => (s >> by) & 31).ThenBy(s => s).ToList();
				double half = sorted.Sum(s => stepWeight[s]) / 2, run = 0;
				int cut = 1;
				for (int i = 0; i < sorted.Count - 1; i++)
				{
					run += stepWeight[sorted[i]];
					cut = i + 1;
					if (run >= half)
						break;
				}
				while (cut < sorted.Count && ((sorted[cut] >> by) & 31) == ((sorted[cut - 1] >> by) & 31))
					cut++;
				if (cut >= sorted.Count)
				{
					cut = sorted.Count - 1;
					while (cut > 0 && ((sorted[cut] >> by) & 31) == ((sorted[cut - 1] >> by) & 31))
						cut--;
					if (cut == 0)
						break;
				}
				boxes[pick] = sorted.Take(cut).ToList();
				boxes.Add(sorted.Skip(cut).ToList());
			}
			steps = Enumerable.Repeat(-1, 32768).ToArray();
			List<(ArtSwatch swatch, List<int> box)> made = new List<(ArtSwatch, List<int>)>();
			foreach (List<int> box in boxes)
			{
				double w = 0, r = 0, g = 0, b = 0;
				foreach (int s in box)
				{
					w += stepWeight[s];
					r += stepSum[s * 3];
					g += stepSum[s * 3 + 1];
					b += stepSum[s * 3 + 2];
				}
				if (w <= 0)
					continue;
				made.Add((new ArtSwatch { Hex = ArtRecolour.Hex((byte)Math.Round(r / w), (byte)Math.Round(g / w), (byte)Math.Round(b / w)), Pixels = w, Share = w / total, Range = true, Colours = box.Count }, box));
			}
			foreach ((ArtSwatch swatch, List<int> box) in made.OrderByDescending(m => m.swatch.Pixels).ThenBy(m => m.swatch.Hex, StringComparer.Ordinal))
			{
				foreach (int s in box)
					steps[s] = Swatches.Count;
				Swatches.Add(swatch);
			}
		}

		/// <summary>The swatch a colour of the art belongs to, or -1 when the art doesn't have it.</summary>
		public int IndexOf(byte r, byte g, byte b)
		{
			if (!Grouped)
				return exact.TryGetValue((uint)(r << 16 | g << 8 | b), out int at) ? at : -1;
			return steps == null ? -1 : steps[(r >> 3) << 10 | (g >> 3) << 5 | (b >> 3)];
		}

		/// <summary>The swatch a kept colour names: the one of that colour, else for painted art the range whose colour is nearest within RangeReach; -1 when none.</summary>
		public int SwatchFor(string hex)
		{
			return SwatchFor(Swatches, Grouped, hex);
		}

		/// <summary>The swatch of a list a kept colour names: the one of that colour, else when they are ranges (grouped) the one whose colour is nearest within RangeReach; -1 when none.</summary>
		public static int SwatchFor(IList<ArtSwatch> swatches, bool grouped, string hex)
		{
			string h = ArtRecolour.Hex(hex);
			if (h == null || swatches == null)
				return -1;
			int at = -1;
			for (int i = 0; i < swatches.Count && at < 0; i++)
				if (swatches[i].Hex == h)
					at = i;
			if (at >= 0 || !grouped)
				return at;
			(byte r, byte g, byte b) = ArtRecolour.Rgb(h);
			double best = RangeReach * RangeReach;
			for (int i = 0; i < swatches.Count; i++)
			{
				(byte sr, byte sg, byte sb) = ArtRecolour.Rgb(swatches[i].Hex);
				double d = (sr - r) * (sr - r) + (sg - g) * (sg - g) + (sb - b) * (sb - b);
				if (d <= best)
				{
					best = d;
					at = i;
				}
			}
			return at;
		}
	}

	/// <summary>Recolours animations as their unit's recolour asks (FlipbookChoices.Recolour) before they are turned and written: each distinct frame drawn once, its alpha as it was; a colour swapped becomes the colour picked exactly (pixel art stays sharp: nothing is blended), a painted range keeps each colour's difference from the range's middle (its hue turned as far, its saturation and lightness moved as much); every other colour turned by the hue, saturation and brightness.</summary>
	public static class ArtRecolours
	{
		/// <summary>The animations recoloured (the same list when the recolour changes nothing), frames shared between animations still shared.</summary>
		public static List<ArtAnimation> Apply(List<ArtAnimation> animations, ArtRecolour recolour, ArtPalette palette)
		{
			if (recolour == null || recolour.Identity || animations.Count == 0)
				return animations;
			palette = palette ?? ArtPalette.Of(animations.SelectMany(a => a.Frames));
			Painter painter = new Painter(recolour, palette);
			List<ArtImage> distinct = animations.SelectMany(a => a.Frames).Distinct().ToList();
			ArtImage[] made = new ArtImage[distinct.Count];
			Parallel.For(0, distinct.Count, () => new Dictionary<uint, uint>(), (i, state, memo) =>
			{
				made[i] = painter.Paint(distinct[i], memo);
				return memo;
			}, memo => { });
			Dictionary<ArtImage, ArtImage> map = new Dictionary<ArtImage, ArtImage>();
			for (int i = 0; i < distinct.Count; i++)
				map[distinct[i]] = made[i];
			List<ArtAnimation> result = new List<ArtAnimation>();
			foreach (ArtAnimation a in animations)
			{
				ArtAnimation copy = new ArtAnimation { Name = a.Name, ArtistName = a.ArtistName, Played = a.Played, Alias = a.Alias, UnusedUnlessChosen = a.UnusedUnlessChosen, Chosen = a.Chosen, Transformed = a.Transformed, Moved = a.Moved, Source = a.Source, Scene = a.Scene, Tag = a.Tag, Feet = a.Feet, Fps = a.Fps, CanvasWidth = a.CanvasWidth, CanvasHeight = a.CanvasHeight, Bounds = a.Bounds, DistinctFrames = a.DistinctFrames };
				foreach (KeyValuePair<string, ArtPoint> p in a.Points)
					copy.Points[p.Key] = p.Value;
				for (int i = 0; i < a.Frames.Count; i++)
				{
					copy.Frames.Add(map[a.Frames[i]]);
					copy.Times.Add(a.Times[i]);
				}
				result.Add(copy);
			}
			return result;
		}

		/// <summary>One frame recoloured (a new picture, alpha as it was), its palette the one given (or its own).</summary>
		public static ArtImage Apply(ArtImage frame, ArtRecolour recolour, ArtPalette palette = null)
		{
			if (recolour == null || recolour.Identity)
				return frame;
			return new Painter(recolour, palette ?? ArtPalette.Of(new[] { frame })).Paint(frame, new Dictionary<uint, uint>());
		}

		/// <summary>The colour one colour of the art becomes ("#rrggbb"), in a palette.</summary>
		public static string ColourOf(string hex, ArtRecolour recolour, ArtPalette palette)
		{
			(byte r, byte g, byte b) = ArtRecolour.Rgb(hex);
			uint c = new Painter(recolour ?? new ArtRecolour(), palette).Colour((uint)(r << 16 | g << 8 | b));
			return ArtRecolour.Hex((byte)(c >> 16), (byte)(c >> 8), (byte)c);
		}

		/// <summary>A picture drawn from pixel art's frames as one recolour wrote them (a fight portrait's pose), drawn as another writes them: each pixel in a colour the first gave one of the art's colours (the most covering first) takes the colour the second gives it; null when the art's colours are ranges (painted art), or nothing changes.</summary>
		public static ArtImage Redraw(ArtImage picture, IList<ArtSwatch> swatches, bool grouped, ArtRecolour before, ArtRecolour after)
		{
			if (picture == null || grouped || swatches == null || swatches.Count == 0)
				return null;
			ArtPalette palette = ArtPalette.OfColours(swatches);
			Painter was = new Painter(before ?? new ArtRecolour(), palette), now = new Painter(after ?? new ArtRecolour(), palette);
			Dictionary<uint, uint> map = new Dictionary<uint, uint>();
			foreach (ArtSwatch swatch in palette.Swatches)
			{
				(byte r, byte g, byte b) = ArtRecolour.Rgb(swatch.Hex);
				uint c = (uint)(r << 16 | g << 8 | b);
				uint from = was.Colour(c);
				if (!map.ContainsKey(from))
					map[from] = now.Colour(c);
			}
			if (map.All(kv => kv.Key == kv.Value))
				return null;
			ArtImage o = new ArtImage(picture.Width, picture.Height, (byte[])picture.Rgba.Clone());
			bool changed = false;
			byte[] p = o.Rgba;
			for (int i = 0; i + 3 < p.Length; i += 4)
			{
				if (p[i + 3] == 0 || !map.TryGetValue((uint)(p[i] << 16 | p[i + 1] << 8 | p[i + 2]), out uint n))
					continue;
				changed |= n != (uint)(p[i] << 16 | p[i + 1] << 8 | p[i + 2]);
				p[i] = (byte)(n >> 16);
				p[i + 1] = (byte)(n >> 8);
				p[i + 2] = (byte)n;
			}
			return changed ? o : null;
		}

		/// <summary>A colour turned: its hue round the wheel by degrees, its saturation and brightness (as HSV has them) multiplied.</summary>
		public static (byte r, byte g, byte b) Turn(byte r, byte g, byte b, double hue, double saturation, double brightness)
		{
			Hsv(r, g, b, out double h, out double s, out double v);
			h = ((h + hue) % 360 + 360) % 360;
			s = Math.Max(0, Math.Min(1, s * saturation));
			v = Math.Max(0, Math.Min(1, v * brightness));
			return FromHsv(h, s, v);
		}

		/// <summary>The recolour of one palette: each swatch's swap (its colour and target, as hue, saturation and lightness) and the turn, drawing colours one at a time.</summary>
		sealed class Painter
		{
			readonly ArtRecolour recolour;
			readonly ArtPalette palette;
			readonly uint?[] target;
			readonly double[][] fromHsl;
			readonly double[][] toHsl;
			readonly bool turns;

			/// <summary>A painter of a recolour over a palette: each kept swap found among its swatches.</summary>
			public Painter(ArtRecolour recolour, ArtPalette palette)
			{
				this.recolour = recolour;
				this.palette = palette;
				turns = recolour.Turns;
				target = new uint?[palette.Swatches.Count];
				fromHsl = new double[palette.Swatches.Count][];
				toHsl = new double[palette.Swatches.Count][];
				foreach (KeyValuePair<string, string> swap in recolour.Swaps)
				{
					int at = palette.SwatchFor(swap.Key);
					if (at < 0 || target[at].HasValue && palette.Swatches[at].Hex != swap.Key)
						continue;
					(byte r, byte g, byte b) = ArtRecolour.Rgb(swap.Value);
					target[at] = (uint)(r << 16 | g << 8 | b);
					(byte fr, byte fg, byte fb) = ArtRecolour.Rgb(palette.Swatches[at].Hex);
					fromHsl[at] = Hsl(fr, fg, fb);
					toHsl[at] = Hsl(r, g, b);
				}
			}

			/// <summary>A frame drawn recoloured, colours met before taken from memo.</summary>
			public ArtImage Paint(ArtImage f, Dictionary<uint, uint> memo)
			{
				ArtImage o = new ArtImage(f.Width, f.Height);
				byte[] src = f.Rgba, dst = o.Rgba;
				for (int i = 0; i + 3 < src.Length; i += 4)
				{
					if (src[i + 3] == 0)
					{
						dst[i] = src[i];
						dst[i + 1] = src[i + 1];
						dst[i + 2] = src[i + 2];
						continue;
					}
					uint c = (uint)(src[i] << 16 | src[i + 1] << 8 | src[i + 2]);
					if (!memo.TryGetValue(c, out uint n))
					{
						n = Colour(c);
						memo[c] = n;
					}
					dst[i] = (byte)(n >> 16);
					dst[i + 1] = (byte)(n >> 8);
					dst[i + 2] = (byte)n;
					dst[i + 3] = src[i + 3];
				}
				return o;
			}

			/// <summary>The colour one colour becomes: its swatch's swap (exactly the colour picked for the swatch's own colour, a painted range's colour moved with its middle), else turned (else as it was).</summary>
			public uint Colour(uint c)
			{
				byte r = (byte)(c >> 16), g = (byte)(c >> 8), b = (byte)c;
				int at = palette.IndexOf(r, g, b);
				if (at >= 0 && target[at].HasValue)
				{
					if (!palette.Grouped || ArtRecolour.Hex(r, g, b) == palette.Swatches[at].Hex)
						return target[at].Value;
					double[] hsl = Hsl(r, g, b);
					double[] from = fromHsl[at], to = toHsl[at];
					double h = from[1] < 0.08 ? to[0] : to[0] + (hsl[0] - from[0]);
					double s = Math.Max(0, Math.Min(1, to[1] + (hsl[1] - from[1])));
					double l = Math.Max(0, Math.Min(1, to[2] + (hsl[2] - from[2])));
					(byte nr, byte ng, byte nb) = FromHsl(((h % 360) + 360) % 360, s, l);
					return (uint)(nr << 16 | ng << 8 | nb);
				}
				if (!turns)
					return c;
				(byte tr, byte tg, byte tb) = Turn(r, g, b, recolour.Hue, recolour.Saturation, recolour.Brightness);
				return (uint)(tr << 16 | tg << 8 | tb);
			}
		}

		/// <summary>A colour as hue (degrees), saturation and value, 0 to 1.</summary>
		static void Hsv(byte r, byte g, byte b, out double h, out double s, out double v)
		{
			double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
			double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf)), d = max - min;
			v = max;
			s = max <= 0 ? 0 : d / max;
			h = HueOf(rf, gf, bf, max, d);
		}

		/// <summary>A colour from hue (degrees), saturation and value.</summary>
		static (byte, byte, byte) FromHsv(double h, double s, double v)
		{
			double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
			return Bytes(h, c, x, m);
		}

		/// <summary>A colour as hue (degrees), saturation and lightness, 0 to 1.</summary>
		static double[] Hsl(byte r, byte g, byte b)
		{
			double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
			double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf)), d = max - min;
			double l = (max + min) / 2;
			double s = d <= 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
			return new[] { HueOf(rf, gf, bf, max, d), Math.Min(1, s), l };
		}

		/// <summary>A colour from hue (degrees), saturation and lightness.</summary>
		static (byte, byte, byte) FromHsl(double h, double s, double l)
		{
			double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
			return Bytes(h, c, x, m);
		}

		/// <summary>The hue of a colour in degrees (0 for a grey).</summary>
		static double HueOf(double r, double g, double b, double max, double d)
		{
			if (d <= 0)
				return 0;
			double h = max == r ? (g - b) / d % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
			h *= 60;
			return h < 0 ? h + 360 : h;
		}

		/// <summary>Red, green and blue bytes from a hue's chroma parts.</summary>
		static (byte, byte, byte) Bytes(double h, double c, double x, double m)
		{
			double r, g, b;
			if (h < 60) { r = c; g = x; b = 0; }
			else if (h < 120) { r = x; g = c; b = 0; }
			else if (h < 180) { r = 0; g = c; b = x; }
			else if (h < 240) { r = 0; g = x; b = c; }
			else if (h < 300) { r = x; g = 0; b = c; }
			else { r = c; g = 0; b = x; }
			return (Byte(r + m), Byte(g + m), Byte(b + m));
		}

		/// <summary>A 0 to 1 value as a byte.</summary>
		static byte Byte(double v)
		{
			return (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
		}
	}
}
