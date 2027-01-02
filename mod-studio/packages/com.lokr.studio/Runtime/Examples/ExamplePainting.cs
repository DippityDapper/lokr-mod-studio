using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>Painting the adventure Examples' pictures from Kenney's art (ExampleArt map/ and atlas/), as the archived kit painted its Example map and atlas: plain pictures (ArtImage, rows top to bottom), read and drawn with bilinear sampling, no Unity texture in between.</summary>
	public static class ExamplePainting
	{
		/// <summary>A picture of the Examples' art (a path inside it, such as "map/parchment.png"); throws ArgumentException when it isn't beside Mod Studio.</summary>
		public static ArtImage Load(string inside)
		{
			string path = ExampleArt.Find(inside) ?? throw new ArgumentException(StudioText.Get("examples.problem.no_art"));
			return ArtPng.Decode(File.ReadAllBytes(path));
		}

		/// <summary>A picture's colour at a place in its pixels (a pixel's middle at i + 0.5), blended between its four nearest pixels, repeating past its edges or held at them.</summary>
		public static Color Sample(ArtImage image, float x, float y, bool repeat)
		{
			float fx = x - 0.5f;
			float fy = y - 0.5f;
			int x0 = Mathf.FloorToInt(fx);
			int y0 = Mathf.FloorToInt(fy);
			float tx = fx - x0;
			float ty = fy - y0;
			Color a = Pixel(image, x0, y0, repeat);
			Color b = Pixel(image, x0 + 1, y0, repeat);
			Color c = Pixel(image, x0, y0 + 1, repeat);
			Color d = Pixel(image, x0 + 1, y0 + 1, repeat);
			return Color.Lerp(Color.Lerp(a, b, tx), Color.Lerp(c, d, tx), ty);
		}

		/// <summary>One pixel of a picture as a colour, its place repeated past the edges or held at them.</summary>
		public static Color Pixel(ArtImage image, int x, int y, bool repeat)
		{
			if (repeat)
			{
				x = ((x % image.Width) + image.Width) % image.Width;
				y = ((y % image.Height) + image.Height) % image.Height;
			}
			else
			{
				x = Mathf.Clamp(x, 0, image.Width - 1);
				y = Mathf.Clamp(y, 0, image.Height - 1);
			}
			int i = (y * image.Width + x) * 4;
			byte[] p = image.Rgba;
			return new Color(p[i] / 255f, p[i + 1] / 255f, p[i + 2] / 255f, p[i + 3] / 255f);
		}

		/// <summary>Sets a pixel of a picture to a colour.</summary>
		public static void Put(ArtImage image, int x, int y, Color c)
		{
			int i = (y * image.Width + x) * 4;
			image.Rgba[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f);
			image.Rgba[i + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f);
			image.Rgba[i + 2] = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
			image.Rgba[i + 3] = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f);
		}

		/// <summary>Draws a picture onto another with its middle at a place (in the other's pixels, from its top left), scaled, over what's there.</summary>
		public static void Draw(ArtImage onto, ArtImage image, float centreX, float centreY, float scale, float alpha = 1f)
		{
			int w = Mathf.RoundToInt(image.Width * scale);
			int h = Mathf.RoundToInt(image.Height * scale);
			int left = Mathf.RoundToInt(centreX - w / 2f);
			int top = Mathf.RoundToInt(centreY - h / 2f);
			for (int y = Mathf.Max(0, top); y < Mathf.Min(onto.Height, top + h); y++)
			{
				for (int x = Mathf.Max(0, left); x < Mathf.Min(onto.Width, left + w); x++)
				{
					Color c = Sample(image, (x - left + 0.5f) / w * image.Width, (y - top + 0.5f) / h * image.Height, false);
					float a = c.a * alpha;
					if (a <= 0f)
					{
						continue;
					}
					Color under = Pixel(onto, x, y, false);
					Put(onto, x, y, new Color(Mathf.Lerp(under.r, c.r, a), Mathf.Lerp(under.g, c.g, a), Mathf.Lerp(under.b, c.b, a), Mathf.Max(under.a, a)));
				}
			}
		}

		/// <summary>Adds a round dot, its edge smoothed, to a coverage of a picture's pixels (each pixel the most any dot covers it, so dots strung along a line make an even stroke), its middle and radius in pixels.</summary>
		public static void Dot(byte[] cover, int width, int height, Vector2 centre, float radius)
		{
			for (int y = Mathf.Max(0, (int)(centre.y - radius - 1)); y <= Mathf.Min(height - 1, (int)(centre.y + radius + 1)); y++)
			{
				for (int x = Mathf.Max(0, (int)(centre.x - radius - 1)); x <= Mathf.Min(width - 1, (int)(centre.x + radius + 1)); x++)
				{
					float a = Mathf.Clamp01(radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre) + 0.5f);
					byte covered = (byte)Mathf.RoundToInt(a * 255f);
					if (covered > cover[y * width + x])
					{
						cover[y * width + x] = covered;
					}
				}
			}
		}

		/// <summary>The Example atlas's art: Kenney's sea (atlas/) with three sandy isles on it, each ringed by paler shallows and wet sand, palms on the two big ones (1600 by 690 pixels, as the archived kit's Example atlas drew them).</summary>
		public static ArtImage Isles()
		{
			const int width = 1600, height = 690;
			ArtImage sea = Load("atlas/sea.png");
			ArtImage sand = Load("atlas/sand.png");
			ArtImage palm = Load("atlas/palm.png");
			(float x, float y, float r)[] isles = { (500f, 340f, 180f), (1120f, 240f, 140f), (1200f, 500f, 100f) };
			ArtImage art = new ArtImage(width, height);
			Color shallows = new Color(0.72f, 0.9f, 0.92f);
			for (int row = 0; row < height; row++)
			{
				float y = height - 1 - row;
				for (int x = 0; x < width; x++)
				{
					float d = float.MaxValue;
					foreach ((float ix, float iy, float r) in isles)
					{
						d = Mathf.Min(d, Mathf.Sqrt((x - ix) * (x - ix) + (y - iy) * 1.4f * (y - iy) * 1.4f) - r - 6f * Mathf.Sin(x / 37f + y / 23f));
					}
					Color water = Sample(sea, x * 1.4f, y * 1.4f, true) * (0.93f + 0.07f * Mathf.Sin(x / 61f + Mathf.Sin(y / 47f) * 2f));
					Color shallow = Color.Lerp(water, shallows, 0.45f);
					Color beach = Sample(sand, x * 0.6f, y * 0.6f, true);
					Color c = d > 40f ? water : d > 8f ? Color.Lerp(shallow, water, (d - 8f) / 32f) : d > 0f ? Color.Lerp(beach * 0.92f, shallow, d / 8f) : beach;
					c.a = 1f;
					Put(art, x, row, c);
				}
			}
			foreach ((float x, float y, float scale) in new[] { (350f, 420f, 0.9f), (650f, 230f, 0.8f), (1170f, 530f, 0.95f), (1245f, 480f, 0.75f) })
			{
				Draw(art, palm, x, height - y, scale);
			}
			return art;
		}

		/// <summary>The Example atlas's polaroids' pictures' width in pixels (a photo on a white card, wide as the game's scenes are; the game fits a picture into its polaroid whatever its pixels).</summary>
		public const int CardWidth = 360;

		/// <summary>The Example atlas's polaroids' pictures' height in pixels.</summary>
		public const int CardHeight = 272;

		/// <summary>The white card's border round the photo, in pixels (its bottom three times as wide, as a polaroid's).</summary>
		public const int CardBorder = 18;

		/// <summary>The Example atlas's second polaroid's picture: Kenney's green hills under a blue sky (atlas/picture.png) on a white card.</summary>
		public static ArtImage Card()
		{
			return Card(Load("atlas/picture.png"));
		}

		/// <summary>The Example atlas's first polaroid's picture: a camp inked on Kenney's parchment (map/: pines, a tent and a campfire) on a white card.</summary>
		public static ArtImage CampCard()
		{
			int width = CardWidth - 2 * CardBorder;
			int height = CardHeight - 4 * CardBorder;
			ArtImage parchment = Load("map/parchment.png");
			ArtImage photo = new ArtImage(width, height);
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					Color c = Sample(parchment, 260f + x * 1.5f, 360f + y * 1.5f, false);
					c.a = 1f;
					Put(photo, x, y, c);
				}
			}
			Draw(photo, Load("map/treePines.png"), width * 0.5f, height * 0.42f, 0.36f, 0.85f);
			Draw(photo, Load("map/tent.png"), width * 0.24f, height * 0.53f, 0.42f, 0.9f);
			Draw(photo, Load("map/campfire.png"), width * 0.76f, height * 0.66f, 0.34f, 0.9f);
			return Card(photo);
		}

		/// <summary>A photo on a white card of CardWidth by CardHeight pixels, its bottom edge wider as a polaroid's; the photo fills its window, cut to its shape round its middle.</summary>
		private static ArtImage Card(ArtImage photo)
		{
			int width = CardWidth - 2 * CardBorder;
			int height = CardHeight - 4 * CardBorder;
			float cover = Mathf.Max(width / (float)photo.Width, height / (float)photo.Height);
			float left = (photo.Width - width / cover) / 2f;
			float top = (photo.Height - height / cover) / 2f;
			ArtImage card = new ArtImage(CardWidth, CardHeight);
			Color white = new Color(0.96f, 0.94f, 0.88f, 1f);
			for (int y = 0; y < CardHeight; y++)
			{
				for (int x = 0; x < CardWidth; x++)
				{
					bool inside = x >= CardBorder && x < CardBorder + width && y >= CardBorder && y < CardBorder + height;
					Put(card, x, y, inside ? Sample(photo, left + (x - CardBorder + 0.5f) / cover, top + (y - CardBorder + 0.5f) / cover, false) : white);
				}
			}
			return card;
		}

		/// <summary>Mixes a colour into each pixel of a picture as far as a coverage covers it, times an amount.</summary>
		public static void Mix(ArtImage image, byte[] cover, Color colour, float amount)
		{
			for (int i = 0; i < cover.Length; i++)
			{
				if (cover[i] == 0)
				{
					continue;
				}
				float a = amount * cover[i] / 255f;
				int p = i * 4;
				image.Rgba[p] = (byte)Mathf.RoundToInt(Mathf.Lerp(image.Rgba[p], colour.r * 255f, a));
				image.Rgba[p + 1] = (byte)Mathf.RoundToInt(Mathf.Lerp(image.Rgba[p + 1], colour.g * 255f, a));
				image.Rgba[p + 2] = (byte)Mathf.RoundToInt(Mathf.Lerp(image.Rgba[p + 2], colour.b * 255f, a));
			}
		}
	}

	/// <summary>The Example map's art, painted a band at a time (Steps): Kenney's parchment over the whole map (its edges a little darker), its roads drawn in ink along the curves the game's builder makes (a pale bed and a dashed line along each, an even stroke), and Kenney's ink drawings of mountains, forests, a lake, houses, a tent, a campfire and a castle round them; in the map's units over its art's box.</summary>
	public sealed class ExampleMapPainter
	{
		/// <summary>How many rows of the parchment are painted between two yields.</summary>
		public const int BandRows = 240;

		/// <summary>The bed's colour under a road.</summary>
		public static readonly Color Bed = new Color(0.62f, 0.5f, 0.34f);

		/// <summary>The ink of a road's dashes.</summary>
		public static readonly Color Ink = new Color(0.28f, 0.19f, 0.12f);

		private readonly List<List<Vector2>> roads;

		private readonly Rect area;

		private readonly IReadOnlyList<(string image, Vector2 at, float size)> scenery;

		/// <summary>A painter of art of a size over a box of the map (its units), with its roads (each the points along its curve) and its scenery (an ink drawing of the art's map/ folder, where it stands and how tall, in the map's units).</summary>
		public ExampleMapPainter(int width, int height, Rect area, List<List<Vector2>> roads, IReadOnlyList<(string image, Vector2 at, float size)> scenery)
		{
			Width = width;
			Height = height;
			this.area = area;
			this.roads = roads;
			this.scenery = scenery;
		}

		/// <summary>The art's width in pixels.</summary>
		public int Width { get; }

		/// <summary>The art's height in pixels.</summary>
		public int Height { get; }

		/// <summary>The art once painted, or null.</summary>
		public ArtImage Art { get; private set; }

		/// <summary>Where a place on the map is in the art's pixels, from its top left.</summary>
		public Vector2 PixelOf(Vector2 at)
		{
			return new Vector2((at.x - area.xMin) / area.width * Width, (area.yMax - at.y) / area.height * Height);
		}

		/// <summary>Paints the art, yielding between bands of rows and between its parts; throws ArgumentException when the Examples' art isn't beside Mod Studio.</summary>
		public IEnumerator Steps()
		{
			ArtImage parchment = ExamplePainting.Load("map/parchment.png");
			ArtImage art = new ArtImage(Width, Height);
			float perUnit = Width / area.width;
			for (int top = 0; top < Height; top += BandRows)
			{
				for (int y = top; y < Mathf.Min(Height, top + BandRows); y++)
				{
					for (int x = 0; x < Width; x++)
					{
						float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, Width - x), Mathf.Min(y, Height - y)) / (perUnit * 1.2f));
						Color c = ExamplePainting.Sample(parchment, (x + 0.5f) / Width * parchment.Width, (y + 0.5f) / Height * parchment.Height, false) * (0.82f + 0.18f * edge);
						c.a = 1f;
						ExamplePainting.Put(art, x, y, c);
					}
				}
				yield return null;
			}
			byte[] bed = new byte[Width * Height];
			byte[] ink = new byte[Width * Height];
			foreach (List<Vector2> line in roads)
			{
				float walked = 0f;
				for (int i = 1; i < line.Count; i++)
				{
					float length = Vector2.Distance(line[i - 1], line[i]);
					for (float t = 0f; t < length; t += 0.02f)
					{
						Vector2 at = PixelOf(Vector2.Lerp(line[i - 1], line[i], t / length));
						ExamplePainting.Dot(bed, Width, Height, at, 0.11f * perUnit);
						if ((walked + t) % 0.5f < 0.3f)
						{
							ExamplePainting.Dot(ink, Width, Height, at, 0.035f * perUnit);
						}
					}
					walked += length;
				}
				yield return null;
			}
			ExamplePainting.Mix(art, bed, Bed, 0.6f);
			ExamplePainting.Mix(art, ink, Ink, 0.9f);
			yield return null;
			foreach ((string image, Vector2 at, float size) in scenery)
			{
				ArtImage drawn = ExamplePainting.Load("map/" + image + ".png");
				Vector2 centre = PixelOf(at);
				ExamplePainting.Draw(art, drawn, centre.x, centre.y, size * perUnit / drawn.Height, 0.9f);
			}
			Art = art;
		}
	}
}
