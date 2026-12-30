using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Characters
{
	/// <summary>The places the game shows a hero (mod-assets.md, "A hero's six portraits"): the party bar's mini portrait, the hero screen's big one, its banner, the map hero bar, the fight's initiative bar and turn portrait (poses only), the challenge portrait (rewards, the buff store, dialogs) and its figure on the map.</summary>
	public enum PortraitPlace
	{
		Mini,
		Big,
		Banner,
		Map,
		Initiative,
		Turn,
		Challenge,
		MapFigure
	}

	/// <summary>A rectangle in a body's rig units (y up) around its origin, or in a picture's pixels.</summary>
	public struct PortraitArea
	{
		public double X;

		public double Y;

		public double Width;

		public double Height;

		/// <summary>The rectangle from its lowest to its highest corner.</summary>
		public static PortraitArea Between(double minX, double minY, double maxX, double maxY)
		{
			return new PortraitArea { X = minX, Y = minY, Width = maxX - minX, Height = maxY - minY };
		}

		/// <summary>Its middle across.</summary>
		public double CenterX => X + Width / 2;

		/// <summary>Its middle up.</summary>
		public double CenterY => Y + Height / 2;

		/// <summary>Its highest edge.</summary>
		public double Top => Y + Height;

		/// <summary>Its right edge.</summary>
		public double Right => X + Width;

		/// <summary>A rectangle of this size round a middle.</summary>
		public static PortraitArea Around(double centerX, double centerY, double width, double height)
		{
			return new PortraitArea { X = centerX - width / 2, Y = centerY - height / 2, Width = width, Height = height };
		}

		/// <summary>Whether it is the same as another, within a hair.</summary>
		public bool Same(PortraitArea other)
		{
			return Math.Abs(X - other.X) < 1e-4 && Math.Abs(Y - other.Y) < 1e-4 && Math.Abs(Width - other.Width) < 1e-4 && Math.Abs(Height - other.Height) < 1e-4;
		}
	}

	/// <summary>How a place's picture sits in its frame, from where it starts: moved (X right, Y up, in its starting view's heights) and zoomed (1: as it starts, 2: twice as close).</summary>
	public sealed class PortraitFraming
	{
		/// <summary>The least and most a picture is zoomed.</summary>
		public const double LeastZoom = 0.25, MostZoom = 6;

		public double X;

		public double Y;

		public double Zoom = 1;

		/// <summary>Whether it is where it starts.</summary>
		public bool IsDefault => Math.Abs(X) < 1e-6 && Math.Abs(Y) < 1e-6 && Math.Abs(Zoom - 1) < 1e-6;

		/// <summary>A copy of it.</summary>
		public PortraitFraming Clone()
		{
			return new PortraitFraming { X = X, Y = Y, Zoom = Zoom };
		}

		/// <summary>A starting view moved and zoomed as it says: the part of the picture or body shown.</summary>
		public PortraitArea Apply(PortraitArea start)
		{
			double zoom = Math.Max(LeastZoom, Math.Min(MostZoom, Zoom));
			return PortraitArea.Around(start.CenterX - X * start.Height, start.CenterY - Y * start.Height, start.Width / zoom, start.Height / zoom);
		}
	}

	/// <summary>A hero's portrait choices the program keeps in its notes (its pose drawn: an animation and frame of its body, null for the game's portrait pose; each place's framing) and the hero bar's background colour behind its portrait (the unit's PortraitBackgroundColor, rrggbb; null for its base's).</summary>
	public sealed class CharacterPortraitLook
	{
		/// <summary>The body's animation the portraits are drawn from, or null for the game's own pick (each place's portrait pose, Portrait, else StandStatic).</summary>
		public string Pose;

		/// <summary>The frame of Pose (0 for the first).</summary>
		public int Frame;

		/// <summary>Each place's framing, by place (a place not here starts where it starts).</summary>
		public readonly Dictionary<PortraitPlace, PortraitFraming> Framing = new Dictionary<PortraitPlace, PortraitFraming>();

		/// <summary>The hero bar's background colour behind its portrait (rrggbb), or null for its base's.</summary>
		public string Background;

		/// <summary>A place's framing (made when it has none).</summary>
		public PortraitFraming Of(PortraitPlace place)
		{
			if (!Framing.TryGetValue(place, out PortraitFraming framing))
			{
				framing = new PortraitFraming();
				Framing[place] = framing;
			}
			return framing;
		}

		/// <summary>A copy of it.</summary>
		public CharacterPortraitLook Clone()
		{
			CharacterPortraitLook copy = new CharacterPortraitLook { Pose = Pose, Frame = Frame, Background = Background };
			foreach (KeyValuePair<PortraitPlace, PortraitFraming> framing in Framing)
			{
				copy.Framing[framing.Key] = framing.Value.Clone();
			}
			return copy;
		}
	}

	/// <summary>What draws a hero's body for its portraits (the hero section draws the game's own unit view; tests a stand-in): its animations, which it uses for a place, the part of the body a place shows, and a part of the body in a pose drawn with clear around it.</summary>
	public interface IPortraitPainter : IDisposable
	{
		/// <summary>Whether it can draw the body at all.</summary>
		bool CanDraw { get; }

		/// <summary>The body's animations, each with how many frames it has.</summary>
		IReadOnlyDictionary<string, int> Animations { get; }

		/// <summary>The animation and frame a place is drawn from: the look's pose when the body has it, else the game's pick for the place.</summary>
		(string animation, int frame) PoseOf(PortraitPlace place, CharacterPortraitLook look);

		/// <summary>The animation the game draws a place from on its own (frame 0), or null when the body has none of its poses.</summary>
		string GamePose(PortraitPlace place);

		/// <summary>The part of the body a place shows before it is moved or zoomed (its frame round the origin, raised to the head of a body standing on its origin; the map figure: the whole body standing on its feet).</summary>
		PortraitArea Start(PortraitPlace place, CharacterPortraitLook look);

		/// <summary>An area of the body (rig units) in an animation's frame drawn into a picture of this size, clear around the body; null when it can't be drawn.</summary>
		ArtImage Draw(string animation, int frame, PortraitArea area, int width, int height);
	}

	/// <summary>The places' sizes, frames and pictures: where each is shown (its frame round the rig's origin in rig units, measured from the game's own portraits as the kit measured them), what it is drawn from (a picture slot, a pose), and its picture made from the hero's picture or drawn from its body with its background and shape.</summary>
	public static class CharacterPortraits
	{
		/// <summary>The map hero bar's mask round the rig's origin, in rig units (the kit's PortraitPoses.HeroBarFrame).</summary>
		public static readonly PortraitArea HeroBar = PortraitArea.Between(-0.22705, -0.194775, 0.18945, 0.252975);

		/// <summary>The fight's initiative portrait's mask round the rig's origin.</summary>
		public static readonly PortraitArea InitiativeMask = PortraitArea.Between(-0.2413, -0.1948, 0.2037, 0.253);

		/// <summary>The part of the fight's turn portrait its mask lets show round the rig's origin.</summary>
		public static readonly PortraitArea TurnMask = PortraitArea.Between(-0.3009, -0.3917, 0.3485, 0.3232);

		/// <summary>The places in the order the hero section shows them.</summary>
		public static readonly PortraitPlace[] Places = { PortraitPlace.Mini, PortraitPlace.Big, PortraitPlace.Banner, PortraitPlace.Map, PortraitPlace.Initiative, PortraitPlace.Turn, PortraitPlace.Challenge, PortraitPlace.MapFigure };

		/// <summary>The map figure's height in pixels as it starts (the game's figures are 60 to 120 pixels tall).</summary>
		public const int FigureHeight = 100;

		/// <summary>The hero bar's background behind a portrait when the hero names none.</summary>
		public const string DefaultBackground = "5a6b8c";

		/// <summary>The file left in a pose folder the program drew (a flipbook's PortraitInitiative/ or PortraitTurn/), so the art's own folders are told apart and kept by the Art module.</summary>
		public const string PoseNote = "placed.json";

		/// <summary>A place's picture size in pixels as the game shows it (the map figure's width follows the body: 0); the poses' places are drawn at four pixels an interface unit, as previews.</summary>
		public static (int width, int height) Size(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Mini: return (178, 194);
				case PortraitPlace.Big: return (560, 756);
				case PortraitPlace.Banner: return (244, 289);
				case PortraitPlace.Map: return (168, 180);
				case PortraitPlace.Initiative: return (178, 179);
				case PortraitPlace.Turn: return (260, 286);
				case PortraitPlace.Challenge: return (180, 180);
				default: return (0, FigureHeight);
			}
		}

		/// <summary>The share of a body standing on its origin a place drawn from it shows, from just over its head down (HeroPortraitPainter.Start): the hero screen's tall portrait most of it (the game's own show the hero to its waist, its face in the upper middle, and the game's frame hides the bottom twelfth), the party bar's three quarters (head and shoulders), the small round and square places 0.7 (the face with its chin), so a photo's face isn't cut at the nose.</summary>
		public static double HeadShare(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Big: return 0.9;
				case PortraitPlace.Mini: return 0.75;
				default: return 0.7;
			}
		}

		/// <summary>The parts of a place's picture the game's own frame covers, as fractions of it from its bottom left (the hero screen: its experience bar along the bottom and its level badge in the corner, measured on the game's hero room at 1920 by 1080; the turn order card: its health and armor bars), so a preview can show them covered; none for the other places.</summary>
		public static IReadOnlyList<(double x, double y, double width, double height)> Covered(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Big: return new[] { (0.0, 0.0, 1.0, 0.08), (0.78, 0.0, 0.22, 0.24) };
				case PortraitPlace.Initiative: return new[] { (0.0, 0.0, 1.0, 0.16) };
				default: return new (double, double, double, double)[0];
			}
		}

		/// <summary>A place's frame round the rig's origin (rig units): the hero bar's mask fitted to the place's shape for the pictures drawn from the pose, each fight portrait's own mask.</summary>
		public static PortraitArea Frame(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Initiative: return InitiativeMask;
				case PortraitPlace.Turn: return TurnMask;
				case PortraitPlace.Challenge: return PortraitArea.Around(HeroBar.CenterX, HeroBar.CenterY, HeroBar.Height, HeroBar.Height);
				case PortraitPlace.Map: return HeroBar;
				default:
					(int width, int height) size = Size(place);
					return size.width <= 0 ? HeroBar : FitTo(HeroBar, size.width / (double)size.height);
			}
		}

		/// <summary>A frame widened or heightened about its middle to a shape (width over height), so a picture of that shape shows all of it.</summary>
		public static PortraitArea FitTo(PortraitArea frame, double aspect)
		{
			return frame.Width / frame.Height < aspect ? PortraitArea.Around(frame.CenterX, frame.CenterY, frame.Height * aspect, frame.Height) : PortraitArea.Around(frame.CenterX, frame.CenterY, frame.Width, frame.Width / aspect);
		}

		/// <summary>Whether a place without a picture is drawn from the body: all but the banner, which the game shows as an emblem (a badge like its heroes' shields with a weapon, in the hero screen's corner and where heroes are picked), not a portrait; a hero without a banner picture shows none there.</summary>
		public static bool DrawnFromBody(PortraitPlace place)
		{
			return place != PortraitPlace.Banner;
		}

		/// <summary>A place's picture slot, or null for the fight's portraits, which are poses only.</summary>
		public static PortraitSlot? Slot(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Mini: return PortraitSlot.Mini;
				case PortraitPlace.Big: return PortraitSlot.Big;
				case PortraitPlace.Banner: return PortraitSlot.Banner;
				case PortraitPlace.Map: return PortraitSlot.Map;
				case PortraitPlace.Challenge: return PortraitSlot.Challenge;
				case PortraitPlace.MapFigure: return PortraitSlot.MapFigure;
				default: return null;
			}
		}

		/// <summary>The place a picture slot is shown in.</summary>
		public static PortraitPlace PlaceOf(PortraitSlot slot)
		{
			return Places.First(p => Slot(p) == slot);
		}

		/// <summary>The animations the game draws a place from, first found first used (PortraitAnimations.For; the map figure: the body standing).</summary>
		public static string[] Poses(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Map: return new[] { "PortraitMap", "Portrait", "StandStatic" };
				case PortraitPlace.Initiative: return new[] { "PortraitInitiative", "Portrait", "StandStatic" };
				case PortraitPlace.Turn: return new[] { "PortraitTurn", "Portrait", "StandStatic" };
				case PortraitPlace.MapFigure: return new[] { "Stand", "StandStatic", "Idle" };
				default: return new[] { "Portrait", "StandStatic" };
			}
		}

		/// <summary>The flipbook folder of a place's own pose (the fight's portraits), or null.</summary>
		public static string PoseFolder(PortraitPlace place)
		{
			return place == PortraitPlace.Initiative ? "PortraitInitiative" : place == PortraitPlace.Turn ? "PortraitTurn" : null;
		}

		/// <summary>A place's code in the program's notes and words (mini, big, banner, map, initiative, turn, challenge, map_figure).</summary>
		public static string Code(PortraitPlace place)
		{
			return place == PortraitPlace.MapFigure ? "map_figure" : place.ToString().ToLowerInvariant();
		}

		/// <summary>The place of a code, or null.</summary>
		public static PortraitPlace? FromCode(string code)
		{
			foreach (PortraitPlace place in Places)
			{
				if (Code(place) == code)
				{
					return place;
				}
			}
			return null;
		}

		/// <summary>The hero bar's background colour of a look, else the default.</summary>
		public static ArtTint Background(CharacterPortraitLook look)
		{
			return ArtTint.FromHex(look?.Background) ?? ArtTint.FromHex(DefaultBackground).Value;
		}

		/// <summary>A place's picture as the game will show it, at a size (the map figure's width from its body when width is 0): from the hero's picture for the slot (moved and zoomed as framed), else drawn from its body (when a painter is given and the place is drawn so: DrawnFromBody) with the place's background and shape; null when it has neither.</summary>
		public static ArtImage Make(CharacterDraft draft, PortraitPlace place, IPortraitPainter painter, int width, int height)
		{
			PortraitSlot? slot = Slot(place);
			if (slot.HasValue && draft.Portraits.TryGetValue(slot.Value, out string picture))
			{
				return FromPicture(Full(draft, picture), place, draft.PortraitLook.Of(place), width, height);
			}
			return painter == null || !painter.CanDraw || !DrawnFromBody(place) ? null : FromBody(painter, place, draft.PortraitLook, width, height);
		}

		/// <summary>A picture's first frame (any art file) framed into a place: covering the place's shape, moved and zoomed as framed (the map figure: as tall as the place, its width from the picture's shape); null when it can't be read.</summary>
		public static ArtImage FromPicture(string path, PortraitPlace place, PortraitFraming framing, int width, int height)
		{
			ArtImage source = ArtPortraits.Load(path, out string _);
			if (source == null)
			{
				return null;
			}
			if (width <= 0)
			{
				width = Math.Max(1, (int)Math.Round(height * (framing?.Zoom ?? 1) * source.Width / (double)source.Height));
				return ArtPortraits.Sample(source, 0, 0, source.Width, source.Height, width, Math.Max(1, (int)Math.Round(height * (framing?.Zoom ?? 1))));
			}
			double aspect = width / (double)height;
			PortraitArea cover = source.Width / (double)source.Height > aspect ? PortraitArea.Around(source.Width / 2.0, source.Height / 2.0, source.Height * aspect, source.Height) : PortraitArea.Around(source.Width / 2.0, source.Height / 2.0, source.Width, source.Width / aspect);
			PortraitArea shown = (framing ?? new PortraitFraming()).Apply(new PortraitArea { X = cover.X, Y = source.Height - cover.Top, Width = cover.Width, Height = cover.Height });
			ArtImage made = ArtPortraits.Sample(source, shown.X, source.Height - shown.Top, shown.Width, shown.Height, width, height);
			if (place == PortraitPlace.Challenge)
			{
				ArtPortraits.Cut(made, ArtPortraits.Circle);
			}
			return made;
		}

		/// <summary>A place drawn from the body: the part it shows (Start, moved and zoomed as framed) in its pose, over the place's background (the mini and big portraits a soft fill of the hero bar's colour; the banner a shield of it with an edge; the challenge cut round; the others clear); the map figure the whole body as tall as framed, its width from its shape.</summary>
		public static ArtImage FromBody(IPortraitPainter painter, PortraitPlace place, CharacterPortraitLook look, int width, int height)
		{
			(string animation, int frame) = painter.PoseOf(place, look);
			if (animation == null)
			{
				return null;
			}
			PortraitFraming framing = look.Of(place);
			PortraitArea start = painter.Start(place, look);
			if (place == PortraitPlace.MapFigure)
			{
				int tall = Math.Max(8, (int)Math.Round(height * Math.Max(PortraitFraming.LeastZoom, Math.Min(PortraitFraming.MostZoom, framing.Zoom))));
				int wide = Math.Max(4, (int)Math.Round(tall * start.Width / Math.Max(1e-6, start.Height)));
				return painter.Draw(animation, frame, start, wide, tall);
			}
			ArtImage body = painter.Draw(animation, frame, framing.Apply(start), width, height);
			if (body == null)
			{
				return null;
			}
			ArtTint tint = Background(look);
			switch (place)
			{
				case PortraitPlace.Mini:
				case PortraitPlace.Big:
				{
					ArtImage back = ArtPortraits.Gradient(width, height, tint.Toward(new ArtTint(1, 1, 1), 0.25), tint.Toward(new ArtTint(0, 0, 0), 0.35));
					ArtPortraits.Over(back, body);
					return back;
				}
				case PortraitPlace.Banner:
				{
					ArtImage back = ArtPortraits.Gradient(width, height, tint.Toward(new ArtTint(1, 1, 1), 0.2), tint.Toward(new ArtTint(0, 0, 0), 0.3));
					ArtPortraits.Over(back, body);
					ArtPortraits.Cut(back, ArtPortraits.Shield);
					ArtPortraits.Outline(back, ArtPortraits.Shield, Math.Max(2, width / 40.0), tint.Toward(new ArtTint(0, 0, 0), 0.6));
					return back;
				}
				case PortraitPlace.Challenge:
					ArtPortraits.Cut(body, ArtPortraits.Circle);
					return body;
				default:
					return body;
			}
		}

		/// <summary>Whether a place's own pose (the fight's portraits) is drawn differently from how the game would draw the body's poses on its own: another animation or frame, or moved, zoomed or raised to the head.</summary>
		public static bool NeedsOwnPose(IPortraitPainter painter, PortraitPlace place, CharacterPortraitLook look)
		{
			if (PoseFolder(place) == null || painter == null || !painter.CanDraw)
			{
				return false;
			}
			(string animation, int frame) = painter.PoseOf(place, look);
			return animation != null && (animation != painter.GamePose(place) || frame != 0 || !look.Of(place).Apply(painter.Start(place, look)).Same(Frame(place)));
		}

		/// <summary>A place's own pose drawn as a frame of the body's flipbook (its frame size, pixels per unit and pivot, a fraction from its bottom left): what the place shows (moved and zoomed) laid into the place's frame round the pivot, so the game, framing that pose round the origin, shows what the hero section showed, and clear outside that frame (nothing sticks out of the game's portrait frame that the hero section didn't show). The frames must reach round the pivot as far as the place's frame (FlipbookRoom), or the pose is cut at their edges.</summary>
		public static ArtImage OwnPose(IPortraitPainter painter, PortraitPlace place, CharacterPortraitLook look, int width, int height, double pixelsPerUnit, double pivotX, double pivotY)
		{
			(string animation, int frame) = painter.PoseOf(place, look);
			if (animation == null)
			{
				return null;
			}
			PortraitArea shown = look.Of(place).Apply(painter.Start(place, look));
			PortraitArea frameArea = Frame(place);
			double scale = shown.Height / frameArea.Height;
			PortraitArea canvas = PortraitArea.Between(-pivotX * width / pixelsPerUnit, -pivotY * height / pixelsPerUnit, (1 - pivotX) * width / pixelsPerUnit, (1 - pivotY) * height / pixelsPerUnit);
			PortraitArea from = PortraitArea.Between((canvas.X - frameArea.CenterX) * scale + shown.CenterX, (canvas.Y - frameArea.CenterY) * scale + shown.CenterY, (canvas.Right - frameArea.CenterX) * scale + shown.CenterX, (canvas.Top - frameArea.CenterY) * scale + shown.CenterY);
			ArtImage made = painter.Draw(animation, frame, from, width, height);
			if (made != null)
			{
				int left = (int)Math.Floor(pivotX * width + frameArea.X * pixelsPerUnit), right = (int)Math.Ceiling(pivotX * width + frameArea.Right * pixelsPerUnit);
				int top = (int)Math.Floor(height - (pivotY * height + frameArea.Top * pixelsPerUnit)), bottom = (int)Math.Ceiling(height - (pivotY * height + frameArea.Y * pixelsPerUnit));
				for (int row = 0; row < made.Height; row++)
				{
					for (int column = 0; column < made.Width; column++)
					{
						if (row < top || row >= bottom || column < left || column >= right)
						{
							made.Rgba[(row * made.Width + column) * 4 + 3] = 0;
						}
					}
				}
			}
			return made;
		}

		/// <summary>A picture path of the draft as a full path (one inside the mod is relative to it).</summary>
		public static string Full(CharacterDraft draft, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return path;
			}
			return System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(draft.ModRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
		}
	}
}
