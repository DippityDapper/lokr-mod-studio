using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A hero's portraits in every place the game shows it, each in its frame's shape (scaled to one height; the map figure at its real size in pixels) with the hero drawn in it as the game will show it: from the hero's picture for the place (PNG, Aseprite, Krita, read again when the file is saved) or drawn from its body (the pose picked, any animation and frame, else the game's portrait pose). Click a place to pick it, drag its picture to move it, the mouse wheel or the zoom buttons to bring it closer; the picked place's line says what the place is, its size and what it is made from, with Reset and Use a picture or Use its body. Above them the pose drawn and the hero bar's colour; the fight's portraits can be placed only for a body of its own art (the game draws a game body's own portrait pose).</summary>
	public sealed class HeroPortraitsPanel
	{
		/// <summary>The height each place's picture is shown at (the map figure aside) when the panel has no room to spare.</summary>
		public const float ShownHeight = 96f;

		/// <summary>The tallest the places' pictures grow when the panel has room under its places (a bigger window, a smaller UI size), in canvas units.</summary>
		public const float MostShownHeight = 192f;

		/// <summary>The step the pictures grow by, in canvas units, so a small change of room doesn't draw them all again.</summary>
		public const float GrowStep = 8f;

		/// <summary>The hero bar colours offered (rrggbb), after the base's own.</summary>
		public static readonly string[] Colours = { "5a6b8c", "8c5a3c", "3d7a5a", "7a3d8c", "b08a2e", "8c3d4a" };

		/// <summary>The least width "Colour behind it:" keeps beside its swatches, in canvas units, before it ends in "…" (its whole on hover): the colours go under the heading first when the panel is short of room for them beside it (A5-12: in qps at 1080 beside the docked card, the swatches ran past the panel).</summary>
		public const float ColourLabelLeast = 60f;

		private static PortraitPlace selected = PortraitPlace.Mini;

		private readonly WorkbenchSession session;

		private readonly StudioApp app;

		private readonly Dictionary<PortraitPlace, RawImage> pictures = new Dictionary<PortraitPlace, RawImage>();

		private readonly Dictionary<PortraitPlace, Texture2D> textures = new Dictionary<PortraitPlace, Texture2D>();

		private readonly Dictionary<PortraitPlace, Image> cards = new Dictionary<PortraitPlace, Image>();

		private readonly Dictionary<PortraitPlace, TextMeshProUGUI> notes = new Dictionary<PortraitPlace, TextMeshProUGUI>();

		private readonly HashSet<PortraitPlace> dirty = new HashSet<PortraitPlace>();

		private readonly Dictionary<PortraitSlot, (long, long)> stamps = new Dictionary<PortraitSlot, (long, long)>();

		private RectTransform parent;

		private RectTransform toolbar;

		private RectTransform poseRow;

		private IPortraitPainter painter;

		private bool painterStale = true;

		private float nextLook;

		private bool moved;

		private float shownHeight = ShownHeight;

		private readonly List<(LayoutElement frame, HeroPortraitDrag drag)> frames = new List<(LayoutElement, HeroPortraitDrag)>();

		/// <summary>The height the places' pictures are shown at now (ShownHeight, taller when the panel has room to spare: Grow).</summary>
		public float Shown => shownHeight;

		/// <summary>Counts the changes to what the places show (a bigger view draws again when it changes).</summary>
		public int Version { get; private set; }

		/// <summary>The panel for a session.</summary>
		public HeroPortraitsPanel(WorkbenchSession session, StudioApp app)
		{
			this.session = session;
			this.app = app;
		}

		/// <summary>The place picked.</summary>
		public static PortraitPlace Selected => selected;

		/// <summary>The painter drawing the body now, or null (outside Play, or before it is made).</summary>
		public IPortraitPainter Painter => painter;

		/// <summary>The places drawn since built (or since a change), for checks that each has a picture.</summary>
		public IReadOnlyDictionary<PortraitPlace, Texture2D> Drawn => textures;

		/// <summary>A place's picture as shown now, or null.</summary>
		public Texture Picture(PortraitPlace place)
		{
			return textures.TryGetValue(place, out Texture2D texture) ? texture : null;
		}

		/// <summary>Lays the panel out in its parent.</summary>
		public void Build(RectTransform into)
		{
			parent = into;
			Fill();
			into.gameObject.AddComponent<HeroPortraitsDriver>().Panel = this;
		}

		/// <summary>Draws the body again from scratch (its body or art changed, or it was saved).</summary>
		public void BodyChanged()
		{
			painterStale = true;
			Version++;
			Fill();
		}

		/// <summary>Draws every place again (the look, a picture or the colour changed).</summary>
		public void LookChanged()
		{
			Version++;
			Fill();
		}

		/// <summary>Picks a place.</summary>
		public void Select(PortraitPlace place)
		{
			selected = place;
			foreach (KeyValuePair<PortraitPlace, Image> card in cards)
			{
				Ui.Picked(card.Value, card.Key == selected, 0.18f);
			}
			FillToolbar();
		}

		/// <summary>Moves the picked place's picture by a share of its shown height (right and up), drawing it again at once; the change is noted when the drag ends (Moved).</summary>
		public void Drag(PortraitPlace place, Vector2 share)
		{
			if (!Placeable(place) || place == PortraitPlace.MapFigure)
			{
				return;
			}
			PortraitFraming framing = session.Draft.PortraitLook.Of(place);
			double zoom = Math.Max(PortraitFraming.LeastZoom, Math.Min(PortraitFraming.MostZoom, framing.Zoom));
			framing.X += share.x / zoom;
			framing.Y += share.y / zoom;
			moved = true;
			Version++;
			dirty.Add(place);
		}

		/// <summary>Notes a drag's change on the session (unsaved, live in a running game).</summary>
		public void Moved()
		{
			if (moved)
			{
				moved = false;
				session.Touch(WorkbenchChange.Name);
			}
		}

		/// <summary>Zooms a place by a factor (more than 1 closer), within the zoom's limits.</summary>
		public void Zoom(PortraitPlace place, double by)
		{
			if (!Placeable(place))
			{
				return;
			}
			PortraitFraming framing = session.Draft.PortraitLook.Of(place);
			framing.Zoom = Math.Max(PortraitFraming.LeastZoom, Math.Min(PortraitFraming.MostZoom, framing.Zoom * by));
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Puts a place back where it starts.</summary>
		public void Reset(PortraitPlace place)
		{
			session.Draft.PortraitLook.Framing.Remove(place);
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Draws the portraits from the pose picked (null: the game's portrait pose) and its frame.</summary>
		public void UsePose(string animation, int frame)
		{
			session.Draft.PortraitLook.Pose = string.IsNullOrEmpty(animation) ? null : animation;
			session.Draft.PortraitLook.Frame = Math.Max(0, frame);
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Draws the places without a picture from the body, or not (the game then shows its empty ones).</summary>
		public void DrawFromBody(bool drawn)
		{
			session.Draft.PortraitsFromPose = drawn;
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Makes a place's picture from a file (relative to the mod when inside it), or back to drawn from the body (null), starting unmoved.</summary>
		public void UsePicture(PortraitPlace place, string path)
		{
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			if (slot == null)
			{
				return;
			}
			if (string.IsNullOrEmpty(path))
			{
				session.Draft.Portraits.Remove(slot.Value);
			}
			else
			{
				session.Draft.Portraits[slot.Value] = CharacterFiles.Relative(session.ModRoot, path) ?? Path.GetFullPath(path);
			}
			session.Draft.PortraitLook.Framing.Remove(place);
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Sets the hero bar's colour behind its portrait (null: its base's).</summary>
		public void UseColour(string hex)
		{
			session.Draft.PortraitLook.Background = hex;
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Sets the hero bar's colour behind its portrait to a colour typed (OwnValues.Colour: #rrggbb, rrggbb or #rgb): null when set, else why not.</summary>
		public string TypeColour(string typed)
		{
			string hex = OwnValues.Colour(typed, out string problem);
			if (hex == null)
			{
				return problem;
			}
			UseColour(hex);
			return null;
		}

		/// <summary>Opens the colour of one's own (HeroColourDialog: hex typed or the program's picker).</summary>
		public void OpenColour()
		{
			app?.ShowDialog(new HeroColourDialog(session.Draft.PortraitLook.Background, UseColour));
		}

		/// <summary>Why a place can't be moved or zoomed, in words (the mod's own picture used as it is, or a fight portrait of a body the game draws), or null when it can.</summary>
		public string WhyFixed(PortraitPlace place)
		{
			if (Placeable(place))
			{
				return null;
			}
			return CharacterPortraits.Slot(place).HasValue ? StudioText.Get("hero.portraits.why.own") : StudioText.Get("hero.portraits.why.game_body");
		}

		/// <summary>Whether a place can be moved and zoomed: a picture slot always (a picture of the mod's own used as it is aside); the fight's portraits only for a body of the modder's art (a flipbook), whose poses the program writes.</summary>
		public bool Placeable(PortraitPlace place)
		{
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			if (slot.HasValue)
			{
				return !UsedAsItIs(slot.Value);
			}
			CharacterBody body = session.Draft.Body;
			return (body.Kind == BodyKind.Flipbook || body.Kind == BodyKind.Krita) && !string.IsNullOrEmpty(body.Folder) && !File.Exists(Path.Combine(session.ModRoot, body.Folder.Replace('/', Path.DirectorySeparatorChar), "rig.json"));
		}

		/// <summary>Whether a slot's picture is the mod's own picture in its place, used as it is (made outside the program).</summary>
		public bool UsedAsItIs(PortraitSlot slot)
		{
			return session.Draft.Portraits.TryGetValue(slot, out string picture) && !Path.IsPathRooted(picture) && Path.GetFileNameWithoutExtension(picture).Equals(CharacterIds.PortraitPicture(slot, session.Draft.UniqueId), StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Draws what changed (from the program's update loop): the painter made again when the body changed, pictures read again when their files were saved, the places marked drawn.</summary>
		public void Tick()
		{
			session.Poll();
			if (Time.realtimeSinceStartup >= nextLook)
			{
				nextLook = Time.realtimeSinceStartup + 0.75f;
				foreach (KeyValuePair<PortraitSlot, string> picture in session.Draft.Portraits)
				{
					string full = CharacterPortraits.Full(session.Draft, picture.Value);
					ArtFileTimes.Get(full, out long size, out long ticks);
					if (stamps.TryGetValue(picture.Key, out (long, long) was) && was != (size, ticks))
					{
						dirty.Add(CharacterPortraits.PlaceOf(picture.Key));
						Version++;
					}
					stamps[picture.Key] = (size, ticks);
				}
			}
			if (painterStale && Application.isPlaying)
			{
				painterStale = false;
				painter?.Dispose();
				painter = HeroPortraits.PainterFor(session);
				foreach (PortraitPlace place in CharacterPortraits.Places)
				{
					dirty.Add(place);
				}
				Version++;
				FillPoseRow();
			}
			if (dirty.Count == 0)
			{
				return;
			}
			foreach (PortraitPlace place in dirty.ToList())
			{
				Render(place);
			}
			dirty.Clear();
		}

		/// <summary>Lets the painter go (the section closed).</summary>
		public void Close()
		{
			painter?.Dispose();
			painter = null;
			foreach (Texture2D texture in textures.Values.Where(t => t != null))
			{
				HeroWords.Gone(texture);
			}
			textures.Clear();
		}

		/// <summary>A place's picture shown, drawn again at its shown size: the hero's picture or its body (the fight's portraits of a game body as the game draws them), with the hero bar's colour behind the places drawn clear (the hero bar, the fight's portraits).</summary>
		private void Render(PortraitPlace place)
		{
			if (!pictures.TryGetValue(place, out RawImage shown) || shown == null)
			{
				return;
			}
			(int width, int height) size = ShownSize(place, shownHeight);
			ArtImage made = Image(place, size.width, size.height);
			if (textures.TryGetValue(place, out Texture2D old) && old != null)
			{
				HeroWords.Gone(old);
			}
			textures.Remove(place);
			if (made == null)
			{
				shown.texture = null;
				shown.color = new Color(1f, 1f, 1f, 0f);
				Note(place);
				return;
			}
			Texture2D texture = Texture(made, "Portrait " + place);
			textures[place] = texture;
			shown.texture = texture;
			shown.color = Color.white;
			shown.rectTransform.sizeDelta = place == PortraitPlace.MapFigure ? new Vector2(made.Width, made.Height) : new Vector2(size.width, size.height);
			Note(place);
		}

		/// <summary>Grows the places' pictures into room the panel has to spare under them (two rows of places share it), from ShownHeight up to MostShownHeight in steps of GrowStep, and back as the room goes; the pictures drawn again at the new size.</summary>
		public void Grow(float spare)
		{
			float wanted = Mathf.Clamp(ShownHeight + Mathf.Floor(Mathf.Max(0f, spare) / 2f / GrowStep) * GrowStep, ShownHeight, MostShownHeight);
			if (Mathf.Approximately(wanted, shownHeight))
			{
				return;
			}
			shownHeight = wanted;
			foreach ((LayoutElement frame, HeroPortraitDrag drag) in frames)
			{
				if (frame != null)
				{
					frame.preferredHeight = shownHeight + 4f;
					frame.minHeight = shownHeight + 4f;
				}
				if (drag != null)
				{
					drag.Shown = shownHeight;
				}
			}
			foreach (PortraitPlace place in CharacterPortraits.Places)
			{
				dirty.Add(place);
			}
			Version++;
			if (!Application.isPlaying)
			{
				foreach (PortraitPlace place in CharacterPortraits.Places)
				{
					Render(place);
				}
				dirty.Clear();
			}
		}

		/// <summary>A picture as a texture (its rows turned for Unity's bottom-up order).</summary>
		public static Texture2D Texture(ArtImage made, string name)
		{
			Texture2D texture = new Texture2D(made.Width, made.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
			byte[] flipped = new byte[made.Rgba.Length];
			int stride = made.Width * 4;
			for (int row = 0; row < made.Height; row++)
			{
				Buffer.BlockCopy(made.Rgba, row * stride, flipped, (made.Height - 1 - row) * stride, stride);
			}
			texture.LoadRawTextureData(flipped);
			texture.Apply(false);
			return texture;
		}

		/// <summary>A place's picture as the hero section shows it, at a size (the map figure at its own size in pixels): the hero's picture or its body as the game will show it (the places the game draws itself as it draws them), with the hero bar's colour behind the places drawn clear (the hero bar, the fight's portraits); null when there's nothing to show.</summary>
		public ArtImage Image(PortraitPlace place, int width, int height)
		{
			(int width, int height) size = (width, height);
			ArtImage made;
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			bool gameDraws = (slot == null && !Placeable(place)) || (slot.HasValue && !session.Draft.PortraitsFromPose && !session.Draft.Portraits.ContainsKey(slot.Value) && (place == PortraitPlace.Map || place == PortraitPlace.Challenge));
			if (gameDraws)
			{
				string pose = painter?.GamePose(place);
				made = pose == null ? null : painter.Draw(pose, 0, CharacterPortraits.Frame(place), size.width, size.height);
				if (made != null && place == PortraitPlace.Challenge)
				{
					ArtPortraits.Cut(made, ArtPortraits.Circle);
				}
			}
			else
			{
				made = CharacterPortraits.Make(session.Draft, place, session.Draft.PortraitsFromPose || CharacterPortraits.Slot(place) == null ? painter : null, place == PortraitPlace.MapFigure ? 0 : size.width, place == PortraitPlace.MapFigure ? CharacterPortraits.FigureHeight : size.height);
			}
			if (made != null && (place == PortraitPlace.Map || place == PortraitPlace.Initiative || place == PortraitPlace.Turn))
			{
				ArtTint tint = CharacterPortraits.Background(session.Draft.PortraitLook);
				ArtImage back = ArtPortraits.Gradient(made.Width, made.Height, tint.Toward(new ArtTint(1, 1, 1), 0.15), tint.Toward(new ArtTint(0, 0, 0), 0.3));
				ArtPortraits.Over(back, made);
				ArtPortraits.Cut(back, ArtPortraits.RoundedBox(made.Width, made.Height, 0.08));
				made = back;
			}
			return made;
		}

		/// <summary>The size a place's picture is shown at: its shape at ShownHeight (the map figure as tall as framed).</summary>
		public static (int width, int height) ShownSize(PortraitPlace place)
		{
			return ShownSize(place, ShownHeight);
		}

		/// <summary>The size a place's picture is shown at for a height: its shape at that height (the map figure as tall as framed).</summary>
		public static (int width, int height) ShownSize(PortraitPlace place, float height)
		{
			(int width, int height) size = CharacterPortraits.Size(place);
			if (size.width <= 0)
			{
				return (0, size.height);
			}
			return (Mathf.RoundToInt(height * size.width / size.height), Mathf.RoundToInt(height));
		}

		private void Fill()
		{
			if (parent == null)
			{
				return;
			}
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
				child.SetActive(false);
				HeroWords.Gone(child);
			}
			pictures.Clear();
			cards.Clear();
			notes.Clear();
			frames.Clear();
			VerticalLayoutGroup panel = UiAnchors.Register("hero.portraits", WorkbenchUi.Panel(parent, Ui.Pad(16, 6, 12, 12), 8f, "Portraits"));
			Ui.Stretch(panel.GetComponent<RectTransform>());
			ScrollRect scroll = Ui.List(panel.transform, out RectTransform column, 8f);
			scroll.name = "Portraits list";
			scroll.viewport.pivot = new Vector2(0f, 1f);
			Ui.Size(scroll, flexibleWidth: 1f, flexibleHeight: 1f);
			scroll.gameObject.AddComponent<HeroPortraitsRoom>().Panel = this;
			column.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 10, 0, 0);
			SideOrUnder heading = SideOrUnder.Make(column, 16f, 6f, "Heading");
			heading.childAlignment = TextAnchor.MiddleLeft;
			heading.underRight = true;
			TextMeshProUGUI title = Ui.Text(heading.transform, StudioText.Get("hero.portraits.heading"), 22f, true, "text", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			Ui.Size(title).minWidth = title.preferredWidth;
			HorizontalLayoutGroup colours = Ui.Row(heading.transform, 8f, null, "Colours");
			colours.childAlignment = TextAnchor.MiddleRight;
			colours.childForceExpandWidth = false;
			TextMeshProUGUI behind = Ui.Text(colours.transform, StudioText.Get("hero.portraits.colour"), WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
			behind.enableWordWrapping = false;
			behind.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement behindSize = Ui.Size(behind, behind.preferredWidth + 2f, flexibleWidth: 1f);
			behindSize.minWidth = Mathf.Min(behind.preferredWidth + 2f, ColourLabelLeast);
			foreach (string colour in new string[] { null }.Concat(Colours))
			{
				Swatch(colours.transform, colour);
			}
			string own = session.Draft.PortraitLook.Background;
			if (!string.IsNullOrEmpty(own) && !Colours.Contains(own) && ArtTint.FromHex(own).HasValue)
			{
				Swatch(colours.transform, own);
			}
			ThemedButton more = WorkbenchUi.Small(colours.transform, StudioText.Get("hero.colour.more"), OpenColour, ButtonKind.Plain, 34f, 30f);
			more.name = "Own colour";
			Ui.Tooltip(more.gameObject, StudioText.Get("hero.colour.title"));
			poseRow = Ui.Row(column, 8f, null, "Pose").GetComponent<RectTransform>();
			Ui.Size(poseRow, height: 40f);
			FillPoseRow();
			FlowLayout without = SentenceView.Flow(column, "Without a picture");
			without.OneLine = true;
			without.wordGap = 8f;
			without.lineGap = 6f;
			without.gameObject.AddComponent<LayoutElement>().minHeight = 38f;
			TextMeshProUGUI ask = Ui.Text(without.transform, StudioText.Get("hero.portraits.without_picture"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			ask.enableWordWrapping = false;
			Ui.Size(ask, ask.preferredWidth + 1f).minWidth = ask.preferredWidth + 1f;
			bool fromBody = session.Draft.PortraitsFromPose;
			WorkbenchUi.Small(without.transform, StudioText.Get("hero.portraits.from_body"), () => DrawFromBody(true), fromBody ? ButtonKind.Primary : ButtonKind.Plain, 80f, 36f).name = "Draw from body";
			WorkbenchUi.Small(without.transform, StudioText.Get("hero.portraits.from_game"), () => DrawFromBody(false), fromBody ? ButtonKind.Plain : ButtonKind.Primary, 80f, 36f).name = "Leave to the game";
			for (int line = 0; line < 2; line++)
			{
				HorizontalLayoutGroup row = Ui.Row(column, 10f, null, "Places " + (line + 1).ToString(CultureInfo.InvariantCulture));
				row.childForceExpandWidth = true;
				row.childForceExpandHeight = true;
				row.childAlignment = TextAnchor.UpperLeft;
				foreach (PortraitPlace place in CharacterPortraits.Places.Skip(line * 4).Take(4))
				{
					Card(row.transform, place);
				}
			}
			toolbar = Ui.Column(column, 4f, Ui.Pad(4, 4, 2, 0), "Picked place").GetComponent<RectTransform>();
			Select(selected);
			foreach (PortraitPlace place in CharacterPortraits.Places)
			{
				dirty.Add(place);
			}
			if (!Application.isPlaying)
			{
				foreach (PortraitPlace place in CharacterPortraits.Places)
				{
					Render(place);
				}
				dirty.Clear();
			}
		}

		private void Swatch(Transform parent, string colour)
		{
			ArtTint tint = colour == null ? CharacterPortraits.Background(new CharacterPortraitLook()) : ArtTint.FromHex(colour).Value;
			Image square = Ui.Image(parent, StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card", new Color((float)tint.R, (float)tint.G, (float)tint.B), "Colour " + (colour ?? "base"));
			Ui.Size(square, 30f, 30f).minWidth = 30f;
			Button button = square.gameObject.AddComponent<Button>();
			button.targetGraphic = square;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			string chosen = colour;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				UseColour(chosen);
			});
			bool picked = (session.Draft.PortraitLook.Background ?? "") == (colour ?? "") || (colour == null && string.IsNullOrEmpty(session.Draft.PortraitLook.Background));
			if (picked)
			{
				Image tick = Ui.Image(square.transform, "icon_check", Color.white, "Picked");
				tick.raycastTarget = false;
				Ui.Stretch(tick.rectTransform, 6f, 6f, 6f, 6f);
			}
		}

		private void FillPoseRow()
		{
			if (poseRow == null)
			{
				return;
			}
			for (int i = poseRow.childCount - 1; i >= 0; i--)
			{
				GameObject child = poseRow.GetChild(i).gameObject;
				child.SetActive(false);
				HeroWords.Gone(child);
			}
			CharacterPortraitLook look = session.Draft.PortraitLook;
			TextMeshProUGUI from = Ui.Text(poseRow, StudioText.Get("hero.portraits.drawn_from"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			from.enableWordWrapping = false;
			Ui.Size(from).minWidth = from.preferredWidth;
			(string animation, int frame) = painter == null ? (look.Pose, look.Frame) : painter.PoseOf(PortraitPlace.Mini, look);
			string name = animation == null ? StudioText.Get("hero.portraits.pose_game") : WorkbenchAnimations.Label(animation);
			string label = look.Pose == null ? StudioText.Get("hero.portraits.pose_auto", ("pose", name)) : name;
			ThemedButton pick = WorkbenchUi.Small(poseRow, label, PickPose, ButtonKind.Plain, 120f, 40f);
			pick.name = "Pose";
			pick.label.overflowMode = TextOverflowModes.Ellipsis;
			HeroWords.Caret(pick);
			LayoutElement pickSize = pick.GetComponent<LayoutElement>();
			pickSize.preferredWidth = Mathf.Min(pickSize.preferredWidth, 380f);
			pickSize.minWidth = Mathf.Min(pickSize.minWidth, 380f);
			int frames = painter != null && animation != null && painter.Animations.TryGetValue(animation, out int count) ? count : 1;
			if (look.Pose != null && frames > 1)
			{
				HeroWords.Arrow(poseRow, false, () => UsePose(look.Pose, (frame - 1 + frames) % frames), "Frame before");
				TextMeshProUGUI which = Ui.Text(poseRow, StudioText.Get("hero.portraits.frame", ("frame", frame + 1), ("count", frames)), WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
				which.enableWordWrapping = false;
				Ui.Size(which).minWidth = which.preferredWidth;
				HeroWords.Arrow(poseRow, true, () => UsePose(look.Pose, (frame + 1) % frames), "Frame after");
			}
			Ui.Space(poseRow);
		}

		/// <summary>The most lines a place card's name and its caption (where its picture comes from) each take before they end in "…".</summary>
		public const int CaptionLines = 2;

		private void Card(Transform row, PortraitPlace place)
		{
			VerticalLayoutGroup card = Ui.Card(row, Ui.Pad(10, 10, 6, 6), 3f);
			card.name = "Place " + CharacterPortraits.Code(place);
			Ui.Size(card, 10f, flexibleWidth: 1f).minWidth = 0f;
			Image back = card.GetComponent<Image>();
			cards[place] = back;
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.transition = Selectable.Transition.None;
			button.onClick.AddListener(() => Select(place));
			TextMeshProUGUI name = Ui.Text(card.transform, HeroWords.Place(place), WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.TopLeft);
			name.name = "Place name";
			TextLines.Cap(name, CaptionLines);
			Ui.Size(name).minWidth = 0f;
			RectTransform holder = Ui.Node("Frame", card.transform);
			LayoutElement frame = Ui.Size(holder, height: shownHeight + 4f, flexibleHeight: 1f);
			frame.minHeight = shownHeight + 4f;
			holder.gameObject.AddComponent<RectMask2D>();
			Image ground = Ui.Fill(holder, "shade", place == PortraitPlace.MapFigure ? 0.16f : 0.06f, "Ground");
			Ui.Stretch(ground.rectTransform);
			ground.raycastTarget = true;
			RawImage picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(holder, false);
			(int width, int height) size = ShownSize(place, shownHeight);
			RectTransform rect = picture.rectTransform;
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, place == PortraitPlace.MapFigure ? 0f : 0.5f);
			rect.pivot = new Vector2(0.5f, place == PortraitPlace.MapFigure ? 0f : 0.5f);
			rect.anchoredPosition = place == PortraitPlace.MapFigure ? new Vector2(0f, 8f) : Vector2.zero;
			rect.sizeDelta = new Vector2(size.width > 0 ? size.width : 60f, size.height);
			picture.color = new Color(1f, 1f, 1f, 0f);
			if (textures.TryGetValue(place, out Texture2D drawn) && drawn != null)
			{
				picture.texture = drawn;
				picture.color = Color.white;
				if (place == PortraitPlace.MapFigure)
				{
					rect.sizeDelta = new Vector2(drawn.width, drawn.height);
				}
			}
			picture.raycastTarget = false;
			HeroPortraits.Cover(rect, place);
			pictures[place] = picture;
			HeroPortraitDrag drag = ground.gameObject.AddComponent<HeroPortraitDrag>();
			drag.Place = place;
			drag.Panel = this;
			drag.Shown = shownHeight;
			frames.Add((frame, drag));
			TextMeshProUGUI note = Ui.Text(card.transform, "", 16f, false, "muted", TextAlignmentOptions.TopLeft);
			TextLines.Cap(note, CaptionLines);
			Ui.Size(note).minWidth = 0f;
			notes[place] = note;
			Note(place);
		}

		private void Note(PortraitPlace place)
		{
			if (notes.TryGetValue(place, out TextMeshProUGUI note) && note != null)
			{
				note.text = HeroWords.Source(session, place, Placeable(place), textures.ContainsKey(place), painter != null);
			}
		}

		private void FillToolbar()
		{
			if (toolbar == null)
			{
				return;
			}
			for (int i = toolbar.childCount - 1; i >= 0; i--)
			{
				GameObject child = toolbar.GetChild(i).gameObject;
				child.SetActive(false);
				HeroWords.Gone(child);
			}
			PortraitPlace place = selected;
			HorizontalLayoutGroup head = Ui.Row(toolbar, 10f, null, "Picked heading");
			TextMeshProUGUI name = Ui.Text(head.transform, HeroWords.PlaceLong(place), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			TextLines.Cap(name, 2);
			Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI size = Ui.Text(head.transform, HeroWords.Size(place), WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
			size.enableWordWrapping = false;
			Ui.Size(size).minWidth = size.preferredWidth;
			TextMeshProUGUI how = Ui.Text(toolbar, HeroWords.How(session, place, Placeable(place)), 17f, false, "muted", TextAlignmentOptions.TopLeft);
			TextLines.Cap(how, 2);
			SideOrUnder line = SideOrUnder.Make(toolbar, 16f, 8f, "Picked buttons");
			line.childAlignment = TextAnchor.MiddleLeft;
			line.underRight = true;
			HorizontalLayoutGroup buttons = Ui.Row(line.transform, 8f, null, "Zoom buttons");
			buttons.childForceExpandWidth = false;
			bool placeable = Placeable(place);
			ThemedButton less = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.zoom_out"), () => Zoom(place, 1 / 1.15), ButtonKind.Plain, 44f, 40f);
			less.name = "Zoom out";
			less.interactable = placeable;
			Ui.WhyDisabled(less, () => WhyFixed(place));
			ThemedButton more = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.zoom_in"), () => Zoom(place, 1.15), ButtonKind.Plain, 44f, 40f);
			more.name = "Zoom in";
			more.interactable = placeable;
			Ui.WhyDisabled(more, () => WhyFixed(place));
			ThemedButton reset = WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.reset"), () => Reset(place), ButtonKind.Plain, 80f, 40f);
			reset.name = "Reset";
			bool moved = session.Draft.PortraitLook.Framing.TryGetValue(place, out PortraitFraming framing) && !framing.IsDefault;
			TextMeshProUGUI zoom = Ui.Text(buttons.transform, StudioText.Get("hero.portraits.zoom", ("percent", Mathf.RoundToInt((float)(moved ? framing.Zoom : 1) * 100f))), WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			zoom.enableWordWrapping = false;
			Ui.Size(zoom).minWidth = zoom.preferredWidth;
			reset.transform.SetAsLastSibling();
			reset.interactable = placeable && moved;
			Ui.WhyDisabled(reset, () => WhyFixed(place) ?? StudioText.Get("hero.portraits.why.not_moved"));
			WorkbenchUi.Small(buttons.transform, StudioText.Get("hero.portraits.bigger"), () => app.ShowDialog(new HeroPortraitDialog(this, session, place)), ButtonKind.Plain, 110f, 40f).name = "Bigger";
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			if (slot.HasValue)
			{
				HorizontalLayoutGroup useRow = Ui.Row(line.transform, 8f, null, "Use buttons");
				useRow.childForceExpandWidth = false;
				useRow.childAlignment = TextAnchor.MiddleRight;
				List<ThemedButton> uses = new List<ThemedButton>();
				if (session.Draft.Portraits.ContainsKey(slot.Value))
				{
					ThemedButton body = WorkbenchUi.Small(useRow.transform, StudioText.Get("hero.portraits.use_body"), () => UsePicture(place, null), ButtonKind.Plain, 120f, 40f);
					body.name = "Use its body";
					uses.Add(body);
				}
				ThemedButton another = UiAnchors.Register("hero.use_picture", WorkbenchUi.Small(useRow.transform, StudioText.Get("hero.portraits.use_picture"), () => app.ShowDialog(new HeroPictureDialog(session, place, path => UsePicture(place, path))), ButtonKind.Primary, 140f, 40f));
				another.name = "Use a picture";
				uses.Add(another);
				foreach (ThemedButton use in uses)
				{
					use.label.overflowMode = TextOverflowModes.Ellipsis;
					use.GetComponent<LayoutElement>().minWidth = 90f;
				}
			}
		}

		private void PickPose()
		{
			List<PickerItem> items = new List<PickerItem> { new PickerItem { Id = "", Name = StudioText.Get("hero.portraits.pose_game"), Detail = StudioText.Get("hero.portraits.pose_game_detail") } };
			if (painter != null)
			{
				foreach (KeyValuePair<string, int> animation in painter.Animations.OrderBy(a => a.Key == "Portrait" ? 0 : a.Key == "Stand" ? 1 : 2).ThenBy(a => a.Key, StringComparer.Ordinal))
				{
					items.Add(new PickerItem { Id = animation.Key, Name = WorkbenchAnimations.Label(animation.Key), Detail = StudioText.Plural("hero.portraits.pose_frames", animation.Value, ("id", animation.Key)), Also = animation.Key });
				}
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("hero.portraits.pose_title"), StudioText.Get("hero.portraits.pose_intro"), items, item => UsePose(item.Id, 0)));
		}
	}

	/// <summary>Gives a portraits panel's places the room its list has to spare under them (A3-06: at 2560x1440 the panel ended in a tall empty band while the pictures stayed small): after each layout, the list's height less what its rows need at the smallest pictures goes to the pictures (HeroPortraitsPanel.Grow).</summary>
	public sealed class HeroPortraitsRoom : MonoBehaviour
	{
		/// <summary>The panel whose pictures grow.</summary>
		public HeroPortraitsPanel Panel;

		private void LateUpdate()
		{
			ScrollRect list = GetComponent<ScrollRect>();
			if (Panel == null || list == null || list.viewport == null || list.content == null)
			{
				return;
			}
			float grown = 2f * (Panel.Shown - HeroPortraitsPanel.ShownHeight);
			float needs = LayoutUtility.GetPreferredHeight(list.content) - grown;
			Panel.Grow(list.viewport.rect.height - needs);
		}
	}

	/// <summary>Runs a portraits panel's drawing from the program's update loop while the panel is up.</summary>
	public sealed class HeroPortraitsDriver : MonoBehaviour
	{
		/// <summary>The panel driven.</summary>
		public HeroPortraitsPanel Panel;

		private void Update()
		{
			Panel?.Tick();
		}
	}

	/// <summary>A place's picture taking clicks (it is picked), drags (its picture moved, by a share of its shown height) and the mouse wheel (zoom).</summary>
	public sealed class HeroPortraitDrag : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
	{
		/// <summary>The place it is.</summary>
		public PortraitPlace Place;

		/// <summary>The panel it tells.</summary>
		public HeroPortraitsPanel Panel;

		/// <summary>The height the place's picture is shown at under it, in canvas units (a drag of that much moves it by its whole height).</summary>
		public float Shown = HeroPortraitsPanel.ShownHeight;

		/// <summary>Picks the place.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			Panel?.Select(Place);
		}

		/// <summary>Picks the place as a drag starts.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (HeroPortraitsPanel.Selected != Place)
			{
				Panel?.Select(Place);
			}
		}

		/// <summary>Moves the picture with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Vector3[] corners = new Vector3[4];
			((RectTransform)transform).GetWorldCorners(corners);
			Canvas canvas = GetComponentInParent<Canvas>();
			Camera eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			float height = Mathf.Abs(RectTransformUtility.WorldToScreenPoint(eye, corners[1]).y - RectTransformUtility.WorldToScreenPoint(eye, corners[0]).y);
			float shown = height * Shown / Mathf.Max(1f, ((RectTransform)transform).rect.height);
			Panel?.Drag(Place, eventData.delta / Mathf.Max(1f, shown));
		}

		/// <summary>Notes the move.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Panel?.Moved();
		}

		/// <summary>Zooms with the wheel.</summary>
		public void OnScroll(PointerEventData eventData)
		{
			Panel?.Select(Place);
			Panel?.Zoom(Place, Math.Pow(1.1, eventData.scrollDelta.y));
		}
	}
}
