using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Game.Units;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Krita;
using UnityEngine;

namespace Lokr.Studio.Art.Repaint
{
	/// <summary>The file formats a paint file for repainting a game body can be made in.</summary>
	public enum RepaintFormat
	{
		/// <summary>An Aseprite file (.aseprite).</summary>
		Aseprite,
		/// <summary>A Krita file (.kra).</summary>
		Krita
	}

	/// <summary>Makes the one layered file a modder paints a game body over in (the Art module's only part that reads the game): the game rig's parts, read from the player's own game (its atlas read back through the GPU, as the game's are compressed), one layer each, laid out in the rig's Stand pose so each sits where it belongs, those Stand doesn't draw below the figure, and a hidden reference layer of the whole figure; with its layout beside it (RepaintLayout) for reading it back (RepaintImporter). The file holds the game's art, so it stays in the mod's source folder on the modder's machine; the mod only carries the parts painted.</summary>
	public static class RepaintSheet
	{
		/// <summary>A paint file's extension in a format.</summary>
		public static string Extension(RepaintFormat format)
		{
			return format == RepaintFormat.Krita ? KraReader.Extension : AseReader.Extensions[0];
		}

		/// <summary>The game rig a game unit's body moves with: its view's own (every animation a fight plays) when the game has it by name, else the rig its MetaExo names when that is the game's; null when neither is.</summary>
		public static string RigOf(string model, string metaExo)
		{
			GameBundles.Ensure();
			GameObject prefab = string.IsNullOrEmpty(model) ? null : UnitViewManager.FindPrefab(model);
			ExoSkeletonData data = prefab == null ? null : prefab.GetComponentInChildren<ExoSkeletonData>(true);
			string own = data != null && data.asset != null ? data.asset.name : null;
			if (own != null && ModRepaints.GameRig(own) != null)
			{
				return own;
			}
			return metaExo != null && ModRepaints.GameRig(metaExo) != null ? metaExo : null;
		}

		/// <summary>Writes the paint file for repainting a game rig (paintFile, its format by extension) and its layout beside it, the mod rig to write named unit, drawn in the view of model; returns the layout. Throws ArgumentException when the game has no such rig.</summary>
		public static RepaintLayout Make(string rigName, string model, string unit, string paintFile)
		{
			GameBundles.Ensure();
			ExoSkeletonDataAsset rig = ModRepaints.GameRig(rigName) ?? throw new ArgumentException("the game has no rig named " + rigName);
			Sprite first = rig.partSprites?.FirstOrDefault(s => s != null);
			Texture atlas = first != null ? first.texture : rig.texture;
			if (atlas == null)
			{
				throw new ArgumentException("the game's rig " + rigName + " has no picture");
			}
			Color32[] texels = ModRepaints.ReadBack(atlas, first != null ? first.associatedAlphaSplitTexture : null);
			List<RepaintSourcePart> parts = new List<RepaintSourcePart>();
			Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
			List<int> partOf = new List<int>();
			foreach (Part part in rig.parts)
			{
				if (!index.TryGetValue(part.name, out int at))
				{
					at = parts.Count;
					index[part.name] = at;
					parts.Add(Cut(part, rig.FindSprite(part.name), atlas, texels));
				}
				partOf.Add(at);
			}
			Ironhide.ExoSkeleton.Animation stand = rig.animations.FirstOrDefault(a => a != null && a.name == "Stand") ?? rig.animations.FirstOrDefault(a => a != null && a.frames != null && a.frames.Length > 0 && !a.name.StartsWith("__Debug", StringComparison.Ordinal));
			List<RepaintDraw> draws = new List<RepaintDraw>();
			if (stand != null && stand.frames.Length > 0)
			{
				AnimationFrame frame = stand.frames[0];
				for (int i = 0; i < frame.renderOrder.Length; i++)
				{
					int p = frame.renderOrder[i];
					if (p < 0 || p >= partOf.Count)
					{
						continue;
					}
					MatrixFlash m = frame.matrices[i];
					draws.Add(new RepaintDraw { Part = partOf[p], Matrix = new double[] { m.a, m.b, m.c, m.d, m.tx, m.ty }, Alpha = frame.alphas != null && frame.alphas.Count > i ? frame.alphas[i] : 1f });
				}
			}
			RepaintPlan plan = RepaintPlan.Make(rigName, model, unit, parts, draws, StudioText.Get("repaint.layer.reference"), StudioText.Get("repaint.layer.aside"));
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(paintFile)));
			byte[] bytes = Path.GetExtension(paintFile).ToLowerInvariant() == KraReader.Extension
				? KraWriter.Write(unit, plan.Layout.Width, plan.Layout.Height, plan.Layers, plan.Merged)
				: AseWriter.Write(plan.Layout.Width, plan.Layout.Height, plan.Layers);
			File.WriteAllBytes(paintFile, bytes);
			try
			{
				plan.Layout.Save(paintFile);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				File.Delete(paintFile);
				throw;
			}
			return plan.Layout;
		}

		/// <summary>A game rig's parts (each once, by name) as an atlas picture of its own draws them: each upright at the game picture's pixels, sampled from the picture where the game's atlas has it (by its corners' places on the atlas, so a picture of another size is scaled to it), with the game's own picture of each beside it (transparent without a graphics device); for an older mod's reskin, a whole atlas painted over. Throws ArgumentException when the game has no such rig or it has no picture.</summary>
		public static List<(RepaintSourcePart painted, RepaintSourcePart game)> Reskin(string rigName, Color32[] texels, int width, int height)
		{
			GameBundles.Ensure();
			ExoSkeletonDataAsset rig = ModRepaints.GameRig(rigName) ?? throw new ArgumentException("the game has no rig named " + rigName);
			Sprite first = rig.partSprites?.FirstOrDefault(s => s != null);
			Texture atlas = first != null ? first.texture : rig.texture;
			if (atlas == null)
			{
				throw new ArgumentException("the game's rig " + rigName + " has no picture");
			}
			Color32[] game = ModRepaints.ReadBack(atlas, first != null ? first.associatedAlphaSplitTexture : null);
			List<(RepaintSourcePart painted, RepaintSourcePart game)> parts = new List<(RepaintSourcePart, RepaintSourcePart)>();
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (Part part in rig.parts.Where(p => seen.Add(p.name)))
			{
				Sprite sprite = rig.FindSprite(part.name);
				parts.Add((Cut(part, sprite, atlas, texels, width, height), Cut(part, sprite, atlas, game, atlas.width, atlas.height)));
			}
			return parts;
		}

		/// <summary>The name of the picture a game rig's parts are drawn from (its atlas), or null when the game has no such rig.</summary>
		public static string AtlasOf(string rigName)
		{
			GameBundles.Ensure();
			ExoSkeletonDataAsset rig = ModRepaints.GameRig(rigName);
			Sprite first = rig?.partSprites?.FirstOrDefault(s => s != null);
			Texture atlas = first != null ? first.texture : rig?.texture;
			return atlas != null ? atlas.name : null;
		}

		/// <summary>A game part's picture, upright (as an identity matrix draws it), at the game picture's pixels, sampled from the atlas through the part's own corners (so a part packed mirrored still comes out upright), with its rectangle.</summary>
		private static RepaintSourcePart Cut(Part part, Sprite sprite, Texture atlas, Color32[] texels)
		{
			return Cut(part, sprite, atlas, texels, atlas.width, atlas.height);
		}

		/// <summary>A game part's picture as Cut gives it, sampled from texels of this size laid out as the atlas (its corners' places as fractions of it).</summary>
		private static RepaintSourcePart Cut(Part part, Sprite sprite, Texture atlas, Color32[] texels, int aw, int ah)
		{
			Vector2[] uv = sprite != null ? sprite.uv : part.uvs;
			Vector2Int size = ModRepaints.PictureSize(part, sprite, atlas);
			float minX = part.vertices.Min(v => v.x), maxX = part.vertices.Max(v => v.x), minY = part.vertices.Min(v => v.y), maxY = part.vertices.Max(v => v.y);
			Vector2 U(bool lowX, bool lowY)
			{
				float midX = (minX + maxX) / 2f, midY = (minY + maxY) / 2f;
				for (int j = 0; j < part.vertices.Length && j < uv.Length; j++)
				{
					if (part.vertices[j].x <= midX == lowX && part.vertices[j].y <= midY == lowY)
					{
						return uv[j];
					}
				}
				return new Vector2(lowX ? uv.Min(v => v.x) : uv.Max(v => v.x), lowY ? uv.Min(v => v.y) : uv.Max(v => v.y));
			}
			Vector2 bottomLeft = U(true, true), bottomRight = U(false, true), topLeft = U(true, false);
			ArtImage picture = new ArtImage(size.x, size.y);
			for (int j = 0; j < size.y; j++)
			{
				float fy = 1f - (j + 0.5f) / size.y;
				for (int i = 0; i < size.x; i++)
				{
					float fx = (i + 0.5f) / size.x;
					Vector2 at = bottomLeft + (bottomRight - bottomLeft) * fx + (topLeft - bottomLeft) * fy;
					Color32 c = Bilinear(texels, aw, ah, at.x * aw - 0.5f, at.y * ah - 0.5f);
					int o = (j * size.x + i) * 4;
					picture.Rgba[o] = c.r;
					picture.Rgba[o + 1] = c.g;
					picture.Rgba[o + 2] = c.b;
					picture.Rgba[o + 3] = c.a;
				}
			}
			return new RepaintSourcePart { Name = part.name, Picture = picture, Left = minX, Right = maxX, Bottom = minY, Top = maxY };
		}

		/// <summary>The atlas's colour between texel centres (rows bottom first, as Unity keeps them), on premultiplied colour, transparent outside it.</summary>
		private static Color32 Bilinear(Color32[] texels, int width, int height, float x, float y)
		{
			int x0 = Mathf.FloorToInt(x + 1e-4f), y0 = Mathf.FloorToInt(y + 1e-4f);
			float fx = Mathf.Max(0f, x - x0), fy = Mathf.Max(0f, y - y0);
			if (fx < 1e-4f)
			{
				fx = 0f;
			}
			if (fy < 1e-4f)
			{
				fy = 0f;
			}
			float r = 0f, g = 0f, b = 0f, a = 0f;
			for (int k = 0; k < 4; k++)
			{
				int sx = x0 + (k & 1), sy = y0 + (k >> 1);
				float w = ((k & 1) == 1 ? fx : 1f - fx) * ((k >> 1) == 1 ? fy : 1f - fy);
				if (w <= 0f || sx < 0 || sy < 0 || sx >= width || sy >= height)
				{
					continue;
				}
				Color32 c = texels[sy * width + sx];
				float al = c.a / 255f * w;
				r += c.r * al;
				g += c.g * al;
				b += c.b * al;
				a += al;
			}
			return a <= 0f ? new Color32(0, 0, 0, 0) : new Color32((byte)Mathf.Clamp(Mathf.Round(r / a), 0, 255), (byte)Mathf.Clamp(Mathf.Round(g / a), 0, 255), (byte)Mathf.Clamp(Mathf.Round(b / a), 0, 255), (byte)Mathf.Clamp(Mathf.Round(a * 255f), 0, 255));
		}
	}
}
