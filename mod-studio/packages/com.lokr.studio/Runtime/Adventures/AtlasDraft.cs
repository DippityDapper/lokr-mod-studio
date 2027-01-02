using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Localization;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>How the atlas screen shows its polaroids: as for a player who has unlocked their adventures, not yet, has won them, or has a run of them in progress (the Continue sign shown).</summary>
	public enum AtlasShown
	{
		Unlocked,
		Locked,
		Won,
		InARun
	}

	/// <summary>One of a polaroid's own pictures: drawn in place of its look's figure, while it is locked, once its adventure is won.</summary>
	public enum PolaroidPicture
	{
		Art,
		Locked,
		Won
	}

	/// <summary>One of the parts every polaroid of an atlas has, which an atlas may draw with a picture of its own (AtlasConfig.Parts): the marker over an unlocked polaroid, the marker while it is pointed at, the padlock of a locked one, the Continue sign on the polaroid of the run in progress.</summary>
	public enum AtlasPart
	{
		Marker,
		MarkerHover,
		Padlock,
		Continue
	}

	/// <summary>An atlas of a mod being changed on the atlas screen, held as the game's own atlas (AtlasConfig.Atlas, read by AtlasConfig.Parse and written by AtlasConfig.Write): an atlas of the mod's own (atlases/&lt;id&gt;.json) or the game's main atlas changed by the mod (atlases/main.patch.json, only what differs from the game's file, made by GamePatch); with its name and its polaroids' briefs in each language (the mod's strings), pictures read from the modder's files (written into art/atlases/&lt;id&gt;/ as PNGs on Save) and a music file of the mod's own (copied into music/ on Save); every change one step of Undo, and whether it differs from what was last saved.</summary>
	public sealed class AtlasDraft
	{
		/// <summary>The folder of a mod's atlases, at its root (the content kind atlases).</summary>
		public const string Folder = "atlases";

		/// <summary>The file a mod changes the game's atlas with.</summary>
		public const string PatchFile = AtlasConfig.MainId + ContentFileSystem.PatchSuffix + ".json";

		/// <summary>The folder (in the mod's art/) the atlas's pictures are written into, one folder per atlas.</summary>
		public const string PicturesFolder = "atlases";

		/// <summary>The folder at a mod's root its own music tracks are copied into (read as assets/music/).</summary>
		public const string MusicFolder = "music";

		/// <summary>The music files a track of the mod's own can be (as the game reads them).</summary>
		public static readonly string[] MusicExtensions = { ".ogg", ".wav" };

		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		/// <summary>How far, in the atlas's units, Fit leaves the camera's box beyond the outermost polaroids.</summary>
		public const float FitPadding = 1.5f;

		private sealed class Kept
		{
			public string atlas;

			public Dictionary<string, string> texts;

			public Dictionary<string, AtlasArt> pictures;

			public Dictionary<string, string> music;
		}

		private readonly ModTexts modTexts;

		private Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private Dictionary<string, AtlasArt> pictures = new Dictionary<string, AtlasArt>(StringComparer.Ordinal);

		private Dictionary<string, string> music = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private string typing;

		private string saved;

		private AtlasDraft(string modRoot, AtlasConfig.Atlas atlas, bool changesGame, string gameText, bool isNew)
		{
			ModRoot = modRoot;
			Atlas = atlas;
			ChangesGame = changesGame;
			GameText = gameText;
			IsNew = isNew;
			modTexts = ModTexts.Read(modRoot);
			saved = isNew ? null : State();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The atlas as the game holds it (changed in place by the draft's changes).</summary>
		public AtlasConfig.Atlas Atlas { get; private set; }

		/// <summary>The atlas's id (main for the game's).</summary>
		public string Id => Atlas.id;

		/// <summary>Whether it is the game's main atlas changed by the mod (saved as a patch of the game's file).</summary>
		public bool ChangesGame { get; }

		/// <summary>The game's own atlas file, for the game's atlas changed (else null).</summary>
		public string GameText { get; }

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>The file it is saved into: the mod's atlas file or the patch of the game's (the one it has, else at the mod's root).</summary>
		public string FilePath => ChangesGame ? AtlasFiles.PatchPath(ModRoot) : AtlasFiles.PathOf(ModRoot, Id);

		/// <summary>The text key of its name.</summary>
		public string NameKey => AtlasConfig.NameKeyOf(Id);

		/// <summary>The text key of a polaroid's brief's title (its adventure's).</summary>
		public static string BriefTitleKey(string adventure)
		{
			return LocalizationHelper.AdventureBriefTitle(adventure);
		}

		/// <summary>The text key of a polaroid's brief's description (its adventure's).</summary>
		public static string BriefTextKey(string adventure)
		{
			return LocalizationHelper.AdventureBriefDescription(adventure);
		}

		/// <summary>The game's own atlas file (its main atlas, as the game's content has it, no mod's over it; read once a session), or null when it can't be found.</summary>
		public static string GameAtlasText()
		{
			if (gameAtlas == null)
			{
				TextAsset file = ContentPackages.WithPackages(AtlasConfig.Folder, Resources.LoadAll<TextAsset>(AtlasConfig.Folder)).FirstOrDefault(a => a != null && a.name == AtlasConfig.MainId);
				gameAtlas = file?.text;
			}
			return gameAtlas;
		}

		private static string gameAtlas;

		/// <summary>An atlas as the game reads its file's text, or null with the game's problems.</summary>
		public static AtlasConfig.Atlas Read(string name, string text, out List<string> problems)
		{
			AtlasConfig config = AtlasConfig.Parse(new[] { (name, text) });
			problems = config.problems;
			return config.atlases.FirstOrDefault();
		}

		/// <summary>One of the mod's atlases, or the game's (main) as the mod changes it, read from its file; throws FormatException with the game's problems when the game couldn't read it.</summary>
		public static AtlasDraft Open(string modRoot, string id)
		{
			if (id == AtlasConfig.MainId)
			{
				string game = GameAtlasText() ?? throw new FormatException("the game's atlas (balance/atlases/main.json) isn't in this copy of the game");
				string patch = AtlasFiles.PatchPath(modRoot);
				string merged = File.Exists(patch) ? GamePatch.Apply(game, File.ReadAllText(patch)) : game;
				AtlasConfig.Atlas main = Read(AtlasConfig.MainId, merged, out List<string> wrong) ?? throw new FormatException(string.Join("; ", wrong));
				return new AtlasDraft(modRoot, main, true, game, false);
			}
			string path = AtlasFiles.PathOf(modRoot, id);
			AtlasConfig.Atlas atlas = Read(id, File.ReadAllText(path), out List<string> problems) ?? throw new FormatException(string.Join("; ", problems));
			return new AtlasDraft(modRoot, atlas, false, null, false);
		}

		/// <summary>A new atlas of the mod's own (not written until saved): empty (a plain surface, no polaroids), or a copy of the game's atlas as the start (on a copy of the game's table, its polaroids each naming its look, its camera's box).</summary>
		public static AtlasDraft New(string modRoot, string id, bool fromGame, string name = null)
		{
			AtlasConfig.Atlas atlas = new AtlasConfig.Atlas { id = id };
			string game = fromGame ? GameAtlasText() : null;
			if (game != null)
			{
				AtlasConfig.Atlas main = Read(AtlasConfig.MainId, game, out List<string> _);
				if (main != null)
				{
					atlas = Read(id, AtlasConfig.Write(main), out List<string> _) ?? atlas;
					atlas.id = id;
					atlas.background = AtlasConfig.GameTable;
					atlas.pixelsPerUnit = 0f;
				}
			}
			AtlasDraft draft = new AtlasDraft(modRoot, atlas, false, null, true);
			if (!string.IsNullOrWhiteSpace(name))
			{
				draft.texts[TextKey(draft.NameKey, TextLanguages.English)] = name.Trim();
			}
			return draft;
		}

		/// <summary>What the file it is saved into would hold now: its atlas file as the game writes one, or the patch of the game's file holding only what differs (null when nothing does).</summary>
		public string FileText()
		{
			string own = AtlasConfig.Write(Atlas);
			if (!ChangesGame)
			{
				return own;
			}
			JSONObject patch = GamePatch.Diff(CharacterJson.Read(GameText), CharacterJson.Read(own));
			return GamePatch.Empty(patch) ? null : CharacterJson.Write(patch);
		}

		/// <summary>The atlas as the game would read it once saved: its file (the game's with the patch merged in, for the game's atlas) read by the game's own reader.</summary>
		public string ReadText()
		{
			string text = FileText();
			return ChangesGame ? text == null ? GameText : GamePatch.Apply(GameText, text) : text;
		}

		/// <summary>A polaroid by the adventure it starts, or null.</summary>
		public AtlasConfig.Polaroid Polaroid(string id)
		{
			return Atlas.polaroids.FirstOrDefault(p => p.id == id);
		}

		/// <summary>Adds a polaroid of an adventure at a place, empty unless it names one of the game's looks; false when the atlas has one of it already.</summary>
		public bool Add(string adventure, Vector2 at, string look = null)
		{
			if (string.IsNullOrWhiteSpace(adventure) || Polaroid(adventure) != null)
			{
				return false;
			}
			Remember();
			Atlas.polaroids.Add(new AtlasConfig.Polaroid { id = adventure, position = Rounded(at), look = look != null && AtlasConfig.Looks.Contains(look) ? look : null });
			Done();
			return true;
		}

		/// <summary>Takes a polaroid off the atlas; false when it has none of it.</summary>
		public bool Remove(string id)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			if (polaroid == null)
			{
				return false;
			}
			Remember();
			Atlas.polaroids.Remove(polaroid);
			Done();
			return true;
		}

		/// <summary>Keeps the atlas as it is for Undo before a drag (MoveLive, BoundsLive), which then is one step.</summary>
		public void BeginDrag()
		{
			Remember();
		}

		/// <summary>Moves a polaroid to a place while it is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void MoveLive(string id, Vector2 at)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			if (polaroid == null)
			{
				return;
			}
			polaroid.position = Rounded(at);
			Changed?.Invoke();
		}

		/// <summary>Moves a polaroid to a place (one step of Undo); false when it has none of it.</summary>
		public bool Move(string id, Vector2 at)
		{
			if (Polaroid(id) == null)
			{
				return false;
			}
			Remember();
			Polaroid(id).position = Rounded(at);
			Done();
			return true;
		}

		/// <summary>Shows the game's animated scene of one of its polaroids on a polaroid (a look of AtlasConfig.Looks), or none (null: empty, its pictures or the plain stand-in).</summary>
		public void SetLook(string id, string look)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			string now = look != null && AtlasConfig.Looks.Contains(look) ? look : null;
			if (polaroid == null || look != null && now == null || polaroid.look == now)
			{
				return;
			}
			Remember();
			polaroid.look = now;
			Done();
		}

		/// <summary>A polaroid's size (1 the game's; kept between AtlasConfig.MinScale and MaxScale, two decimals), one step of Undo.</summary>
		public void SetScale(string id, float scale)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			float now = Scale(scale);
			if (polaroid == null || Mathf.Approximately(polaroid.scale, now))
			{
				return;
			}
			Remember();
			polaroid.scale = now;
			Done();
		}

		/// <summary>Sets a polaroid's size while its corner is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void ScaleLive(string id, float scale)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			if (polaroid == null)
			{
				return;
			}
			polaroid.scale = Scale(scale);
			Changed?.Invoke();
		}

		/// <summary>A size as a polaroid keeps it: between AtlasConfig.MinScale and MaxScale, two decimals.</summary>
		public static float Scale(float scale)
		{
			return (float)Math.Round(Mathf.Clamp(float.IsNaN(scale) ? 1f : scale, AtlasConfig.MinScale, AtlasConfig.MaxScale), 2);
		}

		/// <summary>How near and far its camera zooms ([nearest, farthest], the view's heights in the atlas's units; null: as the game does), one step of Undo.</summary>
		public void SetZoom(float[] zoom)
		{
			float[] now = Zoomed(zoom);
			if (Same(Atlas.zoom, now))
			{
				return;
			}
			Remember();
			Atlas.zoom = now;
			Done();
		}

		/// <summary>Sets how near and far its camera zooms while a zoom frame's corner is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void ZoomLive(float[] zoom)
		{
			Atlas.zoom = Zoomed(zoom);
			Changed?.Invoke();
		}

		private static float[] Zoomed(float[] zoom)
		{
			return zoom == null || zoom.Length != 2 || zoom[0] <= 0f || zoom[1] <= 0f ? null : new[] { (float)Math.Round(Mathf.Min(zoom[0], zoom[1]), 2), (float)Math.Round(zoom[1], 2) };
		}

		private static bool Same(float[] a, float[] b)
		{
			return a == null ? b == null : b != null && a.Length == b.Length && a.Zip(b, (x, y) => Mathf.Approximately(x, y)).All(same => same);
		}

		/// <summary>The adventure that must be won before a polaroid unlocks (null: none).</summary>
		public void SetUnlockedBy(string id, string adventure)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			string now = string.IsNullOrWhiteSpace(adventure) || adventure == id ? null : adventure;
			if (polaroid == null || polaroid.unlockedBy == now)
			{
				return;
			}
			Remember();
			polaroid.unlockedBy = now;
			Done();
		}

		/// <summary>The image name a polaroid's own picture goes by (its atlas, its adventure and which picture), so it replaces none of the game's.</summary>
		public string PictureName(string id, PolaroidPicture which)
		{
			string kind = which == PolaroidPicture.Locked ? "locked" : which == PolaroidPicture.Won ? "won" : "art";
			return Safe(Id + "_" + id + "_" + kind);
		}

		/// <summary>The image name the atlas's own art goes by.</summary>
		public string ArtName => Safe(Id + "_atlas");

		/// <summary>The image a polaroid draws for one of its pictures (its name), or null.</summary>
		public static string PictureOf(AtlasConfig.Polaroid polaroid, PolaroidPicture which)
		{
			return which == PolaroidPicture.Locked ? polaroid.lockedArt : which == PolaroidPicture.Won ? polaroid.beatenArt : polaroid.art;
		}

		/// <summary>Gives a polaroid a still picture of the modder's own (read from their file: written into the mod on Save).</summary>
		public void SetPicture(string id, PolaroidPicture which, ArtImage image)
		{
			SetPicture(id, which, image == null ? null : AtlasArt.Still(image));
		}

		/// <summary>Gives a polaroid a picture of the modder's own, still or animated (read from their art: written into the mod on Save as the game reads pictures).</summary>
		public void SetPicture(string id, PolaroidPicture which, AtlasArt art)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			if (polaroid == null || art == null || art.Frames.Count == 0)
			{
				return;
			}
			Remember();
			string name = PictureName(id, which);
			pictures[name] = art;
			Name(polaroid, which, name);
			Done();
		}

		/// <summary>The key of one of the atlas's parts in its file's "parts".</summary>
		public static string PartKey(AtlasPart part)
		{
			switch (part)
			{
				case AtlasPart.MarkerHover: return "markerHover";
				case AtlasPart.Padlock: return "padlock";
				case AtlasPart.Continue: return "continue";
				default: return "marker";
			}
		}

		/// <summary>The image name one of the atlas's parts goes by (its atlas and the part), so it replaces none of the game's.</summary>
		public string PartName(AtlasPart part)
		{
			return Safe(Id + "_part_" + PartKey(part));
		}

		/// <summary>The picture one of the atlas's parts is drawn with (its image name), or null for the game's.</summary>
		public string PartOf(AtlasPart part)
		{
			AtlasConfig.Parts parts = Atlas.parts;
			if (parts == null)
			{
				return null;
			}
			switch (part)
			{
				case AtlasPart.MarkerHover: return parts.markerHover;
				case AtlasPart.Padlock: return parts.padlock;
				case AtlasPart.Continue: return parts.continueSign;
				default: return parts.marker;
			}
		}

		/// <summary>Whether the unlock's sparks play on its polaroids (true unless the atlas turns them off).</summary>
		public bool Sparks => Atlas.parts?.sparks ?? true;

		/// <summary>Whether its locked polaroids show no padlock ("padlock": false), where the game's or the atlas's own would show over their pictures.</summary>
		public bool NoPadlock => Atlas.parts != null && Atlas.parts.NoPadlock;

		/// <summary>Gives its polaroids no padlock (none while locked, none dropping as they unlock, where their look's scene isn't drawn); false when they had none already.</summary>
		public bool SetNoPadlock()
		{
			if (NoPadlock)
			{
				return false;
			}
			Remember();
			if (Atlas.parts == null)
			{
				Atlas.parts = new AtlasConfig.Parts();
			}
			Atlas.parts.padlock = null;
			Atlas.parts.noPadlock = true;
			Done();
			return true;
		}

		/// <summary>Draws one of the atlas's parts with a picture of the modder's own, still or animated (written into the mod on Save).</summary>
		public void SetPart(AtlasPart part, AtlasArt art)
		{
			if (art == null || art.Frames.Count == 0)
			{
				return;
			}
			Remember();
			string name = PartName(part);
			pictures[name] = art;
			NamePart(part, name);
			Done();
		}

		/// <summary>Draws one of the atlas's parts as the game's again (the padlock too when the atlas had none); false when it was.</summary>
		public bool ClearPart(AtlasPart part)
		{
			if (PartOf(part) == null && !(part == AtlasPart.Padlock && NoPadlock))
			{
				return false;
			}
			Remember();
			NamePart(part, null);
			Done();
			return true;
		}

		/// <summary>Turns the unlock's sparks on its polaroids on or off.</summary>
		public void SetSparks(bool on)
		{
			if (Sparks == on)
			{
				return;
			}
			Remember();
			if (Atlas.parts == null)
			{
				Atlas.parts = new AtlasConfig.Parts();
			}
			Atlas.parts.sparks = on;
			if (!Atlas.parts.Any)
			{
				Atlas.parts = null;
			}
			Done();
		}

		/// <summary>A picture of the atlas's (a polaroid's, a part's) by its image name as it is now: read this session, else the mod's files read back as the game finds them (ModPictureFrames), else null.</summary>
		public AtlasArt ArtOf(string name)
		{
			AtlasArt pending = PendingArt(name);
			if (pending != null)
			{
				return pending;
			}
			ModPictureFrames.Picture saved = SavedPicture(name);
			return saved == null ? null : AtlasArt.FromFiles(saved.files, saved.fps, AtlasArt.SaysSharp(saved) ?? Effects.SharpPixels.ModDefault(ModRoot));
		}

		/// <summary>What a picture of the atlas's is, without reading its pixels: its frames, frame rate and whether it is drawn sharp (read this session, else the mod's files as the game finds them); null when there is none.</summary>
		public (int frames, float fps, bool sharp)? PictureInfo(string name)
		{
			AtlasArt pending = PendingArt(name);
			if (pending != null)
			{
				return (pending.Frames.Count, pending.Fps, pending.Sharp);
			}
			ModPictureFrames.Picture saved = SavedPicture(name);
			return saved == null ? ((int, float, bool)?)null : (saved.files.Count, saved.fps, AtlasArt.SaysSharp(saved) ?? Effects.SharpPixels.ModDefault(ModRoot));
		}

		/// <summary>The mod's picture of a name as the game finds it (a still's file, an animated picture's frames), or null when it has none or its frames are broken.</summary>
		public ModPictureFrames.Picture SavedPicture(string name)
		{
			try
			{
				return AtlasConfig.Picture(ModRoot, name);
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>Plays one of the atlas's animated pictures at another rate (frames a second), one step of Undo; false when it isn't animated.</summary>
		public bool SetPictureFps(string name, float fps)
		{
			AtlasArt art = ArtOf(name);
			if (art == null || !art.Animated || Mathf.Approximately(art.Fps, fps) || fps <= 0f)
			{
				return false;
			}
			Remember();
			pictures[name] = art.At(fps);
			Done();
			return true;
		}

		/// <summary>Draws one of the atlas's pictures with sharp pixels (pixel art) or blended, one step of Undo; false when there is none or it already is.</summary>
		public bool SetPictureSharp(string name, bool sharp)
		{
			AtlasArt art = ArtOf(name);
			if (art == null || art.Sharp == sharp)
			{
				return false;
			}
			Remember();
			pictures[name] = art.Drawn(sharp);
			Done();
			return true;
		}

		/// <summary>Takes one of a polaroid's pictures away (its look's figure, or its art, is drawn again).</summary>
		public void ClearPicture(string id, PolaroidPicture which)
		{
			AtlasConfig.Polaroid polaroid = Polaroid(id);
			if (polaroid == null || PictureOf(polaroid, which) == null)
			{
				return;
			}
			Remember();
			Name(polaroid, which, null);
			Done();
		}

		/// <summary>Whether it takes the game's atlas's place ("replaces": "main").</summary>
		public bool Replaces => Atlas.replaces == AtlasConfig.MainId;

		/// <summary>Sets whether it takes the game's atlas's place (never for the patch of the game's).</summary>
		public void SetReplaces(bool replaces)
		{
			if (ChangesGame || Replaces == replaces)
			{
				return;
			}
			Remember();
			Atlas.replaces = replaces ? AtlasConfig.MainId : null;
			Done();
		}

		/// <summary>Its place among the atlases after the game's (lower first).</summary>
		public void SetOrder(int order)
		{
			if (Atlas.order == order)
			{
				return;
			}
			Remember();
			Atlas.order = order;
			Done();
		}

		/// <summary>Its own art, read from the modder's file (written into the mod on Save), at a size (pixels per unit; 0: as wide as the game's table).</summary>
		public void SetArt(ArtImage image, float pixelsPerUnit)
		{
			if (image == null)
			{
				return;
			}
			Remember();
			pictures[ArtName] = AtlasArt.Still(image);
			Atlas.background = ArtName;
			Atlas.pixelsPerUnit = Mathf.Max(0f, pixelsPerUnit);
			Done();
		}

		/// <summary>The size its own art is drawn at (pixels per unit; 0: as wide as the game's table).</summary>
		public void SetPixelsPerUnit(float pixelsPerUnit)
		{
			float now = Mathf.Max(0f, pixelsPerUnit);
			if (Mathf.Approximately(Atlas.pixelsPerUnit, now))
			{
				return;
			}
			Remember();
			Atlas.pixelsPerUnit = now;
			Done();
		}

		/// <summary>Sets the size its own art is drawn at while its corner is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void PixelsPerUnitLive(float pixelsPerUnit)
		{
			Atlas.pixelsPerUnit = Mathf.Max(0f, (float)Math.Round(pixelsPerUnit, 1));
			Changed?.Invoke();
		}

		/// <summary>Draws it on the plain surface (no art: AtlasConfig.PlainColor, the game's table's size).</summary>
		public void ClearArt()
		{
			SetBackground(null);
		}

		/// <summary>Draws it on a copy of the game's table (AtlasConfig.GameTable).</summary>
		public void UseTable()
		{
			SetBackground(AtlasConfig.GameTable);
		}

		private void SetBackground(string background)
		{
			if (Atlas.background == background && Atlas.pixelsPerUnit <= 0f)
			{
				return;
			}
			Remember();
			Atlas.background = background;
			Atlas.pixelsPerUnit = 0f;
			Done();
		}

		/// <summary>The box its camera keeps inside (null: its art's).</summary>
		public void SetBounds(Rect? box)
		{
			Remember();
			Bounds(box);
			Done();
		}

		/// <summary>Sets the camera's box while a handle is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void BoundsLive(Rect box)
		{
			Bounds(box);
			Changed?.Invoke();
		}

		/// <summary>The camera's box around its polaroids, FitPadding beyond the outermost; false when it has none.</summary>
		public bool FitBounds()
		{
			if (Atlas.polaroids.Count == 0)
			{
				return false;
			}
			List<Vector2> points = Atlas.polaroids.Select(p => p.position).ToList();
			SetBounds(Rect.MinMaxRect(points.Min(p => p.x) - FitPadding, points.Min(p => p.y) - FitPadding, points.Max(p => p.x) + FitPadding, points.Max(p => p.y) + FitPadding));
			return true;
		}

		/// <summary>The track it plays: a game song or a track of the mod's own by name (null: the atlas's own song).</summary>
		public void SetMusic(string track)
		{
			string now = string.IsNullOrWhiteSpace(track) ? null : track.Trim();
			if (Atlas.music == now)
			{
				return;
			}
			Remember();
			Atlas.music = now;
			Done();
		}

		/// <summary>Plays a music file of the modder's own (an OGG or WAV, copied into the mod's music/ on Save, named after it); false when it isn't one.</summary>
		public bool SetOwnMusic(string file)
		{
			string extension = Path.GetExtension(file ?? "").ToLowerInvariant();
			if (!File.Exists(file ?? "") || !MusicExtensions.Contains(extension))
			{
				return false;
			}
			Remember();
			string name = Safe(Path.GetFileNameWithoutExtension(file));
			music[name] = Path.GetFullPath(file);
			Atlas.music = name;
			Done();
			return true;
		}

		/// <summary>A music file of the mod's own for a track, as saved or to be copied on Save, or null.</summary>
		public string MusicFile(string track)
		{
			if (string.IsNullOrEmpty(track))
			{
				return null;
			}
			if (music.TryGetValue(track, out string pending))
			{
				return pending;
			}
			return ModFolders.In(ModRoot, MusicFolder).Concat(ModFolders.In(ModRoot, Path.Combine(ModFolders.Assets, MusicFolder))).SelectMany(folder => MusicExtensions.Select(e => Path.Combine(folder, track + e))).FirstOrDefault(File.Exists);
		}

		/// <summary>A text of the atlas (its name, a brief) in a language: as changed here (null when emptied), else as the mod has it, else null.</summary>
		public string Text(string key, string language)
		{
			return texts.TryGetValue(TextKey(key, language), out string changed) ? changed.Length == 0 ? null : changed : modTexts.Get(key, language);
		}

		/// <summary>Sets a text in a language (blank: none), a run of typing into one text one step of Undo.</summary>
		public void SetText(string key, string language, string text)
		{
			string now = string.IsNullOrWhiteSpace(text) ? "" : text;
			if ((Text(key, language) ?? "") == now)
			{
				return;
			}
			string run = TextKey(key, language);
			if (typing != run)
			{
				Remember();
				typing = run;
			}
			texts[run] = now;
			Changed?.Invoke();
		}

		/// <summary>A picture read from the modder's file this session, not saved yet, by its image name (its first frame, when animated), or null.</summary>
		public ArtImage Pending(string name)
		{
			return PendingArt(name)?.First;
		}

		/// <summary>A picture read from the modder's art this session (still or animated), not saved yet, by its image name, or null.</summary>
		public AtlasArt PendingArt(string name)
		{
			return name != null && pictures.TryGetValue(name, out AtlasArt art) ? art : null;
		}

		/// <summary>The mod's own image file of a name (a PNG or JPEG in its art/ or assets/images/, as the game finds them), or null.</summary>
		public string PictureFile(string name)
		{
			return AtlasFiles.PictureFile(ModRoot, name);
		}

		/// <summary>Goes back one change; whether there was one.</summary>
		public bool Undo()
		{
			return Step(undo, redo);
		}

		/// <summary>Does the last change undone again; whether there was one.</summary>
		public bool Redo()
		{
			return Step(redo, undo);
		}

		/// <summary>Writes the atlas into the mod, whole or not at all (ModChange): its file (the game's atlas changed: the patch, or no patch when nothing differs), its pictures and parts read this session as the game reads pictures (AtlasArt.Files: a PNG, or a folder of frames; what that name was before taken out), its own music file, and its texts; then its mod's gameApi raised to what Mod Studio's writing needs (NeedsApi) and to the atlas format's (NeedsFormatApi). The files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = FileText();
			Dictionary<string, string> textFiles = TextFiles();
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			List<string> stale = new List<string>();
			HashSet<string> used = new HashSet<string>(new[] { Atlas.background }.Concat(Atlas.polaroids.SelectMany(p => new[] { p.art, p.lockedArt, p.beatenArt })).Concat(Atlas.parts?.Pictures.Select(p => p.picture) ?? Enumerable.Empty<string>()).Where(n => n != null), StringComparer.Ordinal);
			foreach (KeyValuePair<string, AtlasArt> picture in pictures.Where(p => used.Contains(p.Key)))
			{
				files.AddRange(PictureWrites(picture.Key, picture.Value, stale));
			}
			foreach (KeyValuePair<string, string> track in music.Where(m => m.Key == Atlas.music))
			{
				string path = Path.Combine(ModRoot, MusicFolder, track.Key + Path.GetExtension(track.Value).ToLowerInvariant());
				if (!AtlasFiles.Same(path, track.Value))
				{
					files.Add((path, File.ReadAllBytes(track.Value)));
				}
			}
			List<string> writes = files.Select(f => f.path).Concat(textFiles.Keys).ToList();
			List<string> deletes = stale.Distinct(StringComparer.Ordinal).ToList();
			if (text != null)
			{
				writes.Add(file);
			}
			else if (File.Exists(file))
			{
				deletes.Add(file);
			}
			ModChange.Run(writes, deletes, ModRoot, change =>
			{
				foreach (string gone in deletes)
				{
					change.Delete(gone);
				}
				if (text != null)
				{
					change.Write(file, text);
				}
				foreach ((string path, byte[] bytes) in files)
				{
					change.WriteBytes(path, bytes);
				}
				foreach (KeyValuePair<string, string> table in textFiles)
				{
					change.Write(table.Key, table.Value);
				}
			});
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				modTexts.Set(parts[0], parts[1], changed.Value);
			}
			foreach (ModTextTable table in modTexts.Tables)
			{
				table.Changed = false;
			}
			texts.Clear();
			pictures.Clear();
			music.Clear();
			IsNew = false;
			saved = State();
			NeedsApi(ModRoot);
			NeedsFormatApi(ModRoot);
			StudioEvents.Raise("atlas.saved", ("atlas", Id));
			Changed?.Invoke();
			return writes.Concat(deletes).ToList();
		}

		/// <summary>The atlas's text files as saving would write them now, without writing them (its file, or for the game's atlas its patch, and its text tables), by full path; removed gets the patch saving would take away (the game's atlas with nothing changed). Its pictures and music aren't among them: they go with Save.</summary>
		public Dictionary<string, string> UnsavedFiles(out List<string> removed)
		{
			removed = new List<string>();
			Dictionary<string, string> files = new Dictionary<string, string>(TextFiles(), StringComparer.Ordinal);
			string text = FileText();
			if (text != null)
			{
				files[FilePath] = text;
			}
			else if (File.Exists(FilePath))
			{
				removed.Add(FilePath);
			}
			return files;
		}

		/// <summary>Raises a mod's mod.json "gameApi" to the content API Mod Studio's own writing needs (StudioMods.NewModApi: the atlas files it writes are read by that game) when it names an older one or none, as the other screens raise it for what they write; whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsApi(string modRoot)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			if (manifest == null || !ContentApiVersion.TryParse(StudioMods.NewModApi, out int major, out int minor) || !manifest.NeedApi(major, minor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_ATLAS couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			Debug.Log("STUDIO_ATLAS " + modRoot + " gameApi raised to " + major + "." + minor + " (an atlas written)");
			return true;
		}

		/// <summary>The files a picture read this session is written as (AtlasArt.Files), where the mod has that picture already (its folder), else in art/atlases/&lt;id&gt;/; adds to stale what the name was before and isn't written again (an old still's PNG, JPEG or settings file, an animated picture's folder or its frames beyond the new).</summary>
		private List<(string path, byte[] bytes)> PictureWrites(string name, AtlasArt art, List<string> stale)
		{
			ModPictureFrames.Picture had = SavedPicture(name);
			string still = PictureFile(name);
			string folder = had?.folder != null ? Path.GetDirectoryName(Path.GetFullPath(had.folder).TrimEnd(Path.DirectorySeparatorChar)) : still != null ? Path.GetDirectoryName(still) : Path.GetFullPath(Path.Combine(ModRoot, ArtIcon.Folder, PicturesFolder, Id));
			List<(string path, byte[] bytes)> writes = art.Files(folder, name, Effects.SharpPixels.ModDefault(ModRoot)).Select(f => (Path.GetFullPath(f.path), f.bytes)).ToList();
			HashSet<string> written = new HashSet<string>(writes.Select(w => w.path), StringComparer.Ordinal);
			List<string> old = new List<string>();
			if (had?.folder != null)
			{
				string frames = Path.GetFullPath(had.folder).TrimEnd(Path.DirectorySeparatorChar);
				if (art.Animated && AtlasFiles.Same(frames, Path.Combine(folder, name)))
				{
					old.AddRange(Directory.GetFiles(frames).Select(Path.GetFullPath));
				}
				else
				{
					stale.Add(frames);
				}
			}
			if (still != null)
			{
				old.Add(still);
				old.Add(Path.Combine(Path.GetDirectoryName(still), Path.GetFileNameWithoutExtension(still) + ".json"));
			}
			stale.AddRange(old.Where(File.Exists).Select(Path.GetFullPath).Where(p => !written.Contains(p)));
			return writes;
		}

		private void NamePart(AtlasPart part, string name)
		{
			if (Atlas.parts == null)
			{
				if (name == null)
				{
					return;
				}
				Atlas.parts = new AtlasConfig.Parts();
			}
			switch (part)
			{
				case AtlasPart.MarkerHover:
					Atlas.parts.markerHover = name;
					break;
				case AtlasPart.Padlock:
					Atlas.parts.padlock = name;
					Atlas.parts.noPadlock = false;
					break;
				case AtlasPart.Continue:
					Atlas.parts.continueSign = name;
					break;
				default:
					Atlas.parts.marker = name;
					break;
			}
			if (!Atlas.parts.Any)
			{
				Atlas.parts = null;
			}
		}

		/// <summary>The content API whose game reads the atlas files Mod Studio writes: 3.30 (a polaroid naming no look is empty, not the forest's; a plain surface, game:table, sizes, zoom, the atlas's own parts, animated pictures).</summary>
		public const int FormatMinor = 30;

		/// <summary>Raises a mod's mod.json "gameApi" to the atlas format's (FormatMinor under the game's major version) when it names an older one, as Sharp pixels raises it for what it writes: an older game would read an empty polaroid as the forest's; whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsFormatApi(string modRoot)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			if (manifest == null || !manifest.NeedApi(ContentApiVersion.Major, Math.Min(FormatMinor, ContentApiVersion.Minor)))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_ATLAS couldn't raise the gameApi of " + modRoot + " to the atlas format's: " + why);
				return false;
			}
			Debug.Log("STUDIO_ATLAS " + modRoot + " gameApi raised to the atlas format's (an atlas written)");
			return true;
		}

		/// <summary>The mod's text tables with the texts changed here in them, by full path with their whole text (only those that change).</summary>
		private Dictionary<string, string> TextFiles()
		{
			ModTexts now = ModTexts.Read(ModRoot);
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				now.Set(parts[0], parts[1], changed.Value);
			}
			return now.Changes().Where(change => !File.Exists(change.Key) || File.ReadAllText(change.Key) != change.Value).ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
		}

		private void Name(AtlasConfig.Polaroid polaroid, PolaroidPicture which, string name)
		{
			switch (which)
			{
				case PolaroidPicture.Locked:
					polaroid.lockedArt = name;
					break;
				case PolaroidPicture.Won:
					polaroid.beatenArt = name;
					break;
				default:
					polaroid.art = name;
					break;
			}
		}

		private void Bounds(Rect? box)
		{
			Atlas.bounds = box.HasValue && box.Value.width > 0f && box.Value.height > 0f ? new[] { Round(box.Value.xMin), Round(box.Value.yMin), Round(box.Value.xMax), Round(box.Value.yMax) } : null;
		}

		private static string TextKey(string key, string language)
		{
			return key + "\n" + TextLanguages.Code(language);
		}

		/// <summary>A name made safe for an image or track file: letters, digits, _ and - kept, the rest _.</summary>
		public static string Safe(string name)
		{
			string safe = new string((name ?? "").Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray()).Trim('_');
			return safe.Length == 0 ? "atlas" : safe;
		}

		/// <summary>A place rounded as the game's export rounds one (four decimals).</summary>
		public static Vector2 Rounded(Vector2 at)
		{
			return new Vector2(Round(at.x), Round(at.y));
		}

		private static float Round(float value)
		{
			return (float)Math.Round(value, 4);
		}

		private string State()
		{
			return AtlasConfig.Write(Atlas) + "\n" + string.Join("\n", texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value)) + "\n" + string.Join(",", pictures.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.Key)) + "\n" + string.Join(",", music.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Key + "=" + m.Value));
		}

		private Kept Keep()
		{
			return new Kept { atlas = AtlasConfig.Write(Atlas), texts = new Dictionary<string, string>(texts, StringComparer.Ordinal), pictures = new Dictionary<string, AtlasArt>(pictures, StringComparer.Ordinal), music = new Dictionary<string, string>(music, StringComparer.Ordinal) };
		}

		private void Remember()
		{
			typing = null;
			undo.Add(Keep());
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
		}

		private void Done()
		{
			typing = null;
			Changed?.Invoke();
		}

		private bool Step(List<Kept> from, List<Kept> to)
		{
			if (from.Count == 0)
			{
				return false;
			}
			Kept back = from[from.Count - 1];
			from.RemoveAt(from.Count - 1);
			to.Add(Keep());
			typing = null;
			Atlas = Read(Atlas.id, back.atlas, out List<string> _) ?? Atlas;
			texts = back.texts;
			pictures = back.pictures;
			music = back.music;
			Changed?.Invoke();
			return true;
		}
	}
}
