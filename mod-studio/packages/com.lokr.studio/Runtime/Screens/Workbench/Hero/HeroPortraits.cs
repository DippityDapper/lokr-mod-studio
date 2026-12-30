using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The hero section's ties to the rest of the program: the painter saving a hero draws its portraits with (its preview unit's body, in Play only), and keeping the program's own fight portrait poses (a flipbook's PortraitInitiative/ and PortraitTurn/ marked placed.json) the size of the flipbook's frames when its art is made again at another size, by moving each frame so its feet stay over the new frame's feet.</summary>
	public static class HeroPortraits
	{
		/// <summary>A painter of a session's character as it is now (its preview read again first): a hero's, or an enemy's drawn from its own art (for its fight portrait poses: the turn order shows its face); null outside Play, for an enemy with a game body, or without the content.</summary>
		public static IPortraitPainter PainterFor(WorkbenchSession session)
		{
			if (!Application.isPlaying || session == null || session.Draft.Kind != CharacterKind.Hero && session.Draft.Body.Kind != BodyKind.Flipbook && session.Draft.Body.Kind != BodyKind.Krita)
			{
				return null;
			}
			try
			{
				session.EnsurePreview();
				HeroPortraitPainter painter = session.Content == null ? null : HeroPortraitPainter.Of(session.Content, session.StageUnit);
				painter?.Leave(OwnPoses(session));
				return painter;
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_HERO the body couldn't be drawn for its portraits: " + exception.Message);
				return null;
			}
		}

		/// <summary>Lays the parts of a place's picture the game's own frame covers (CharacterPortraits.Covered) over a preview of it, shaded, so the preview shows what the game shows; the old cover taken away first.</summary>
		public static void Cover(RectTransform picture, PortraitPlace place)
		{
			if (picture == null)
			{
				return;
			}
			for (int i = picture.childCount - 1; i >= 0; i--)
			{
				if (picture.GetChild(i).name == CoverName)
				{
					UnityEngine.Object.DestroyImmediate(picture.GetChild(i).gameObject);
				}
			}
			foreach ((double x, double y, double width, double height) in CharacterPortraits.Covered(place))
			{
				UnityEngine.UI.Image shade = Ui.Fill(picture, "onBackground", 0.5f, CoverName);
				shade.raycastTarget = false;
				RectTransform rect = shade.rectTransform;
				rect.anchorMin = new Vector2((float)x, (float)y);
				rect.anchorMax = new Vector2((float)(x + width), (float)(y + height));
				rect.offsetMin = rect.offsetMax = Vector2.zero;
			}
		}

		/// <summary>The name of a preview's cover over what the game's frame hides.</summary>
		public const string CoverName = "Covered in the game";

		/// <summary>The program's own fight portrait poses in a session's flipbook body (PortraitInitiative/, PortraitTurn/ marked placed.json).</summary>
		public static List<string> OwnPoses(WorkbenchSession session)
		{
			string folder = string.IsNullOrEmpty(session?.Draft.Body.Folder) ? null : Path.Combine(session.ModRoot, session.Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
			return folder == null ? new List<string>() : new[] { PortraitPlace.Initiative, PortraitPlace.Turn }.Select(CharacterPortraits.PoseFolder).Where(pose => File.Exists(Path.Combine(folder, pose, CharacterPortraits.PoseNote))).ToList();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Listen()
		{
			LiveSources.Touched -= Touched;
			LiveSources.Touched += Touched;
		}

		/// <summary>Raised when a flipbook's fight portrait poses couldn't be fitted to its new frames (Recut refused or stopped, the poses kept as they were): the flipbook's folder (full path) and why, in Mod Studio's words (ModChange.Said, files named in its mod).</summary>
		public static event Action<string, string> NotFitted;

		private static void Touched(string modRoot, IReadOnlyList<string> paths)
		{
			Fit(modRoot, paths);
		}

		/// <summary>Fits the fight portrait poses of the flipbooks files touched on disk are in to their frames (Recut), each flipbook whole or not at all; one the computer won't let be changed is said (NotFitted) and kept as it was.</summary>
		public static void Fit(string modRoot, IReadOnlyList<string> paths)
		{
			foreach (string folder in paths.Select(FlipbookOf).Where(f => f != null).Distinct().ToList())
			{
				List<string> rewritten;
				try
				{
					rewritten = Recut(folder);
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_HERO the portrait poses couldn't be resized: " + exception.Message);
					string why = exception is ModChangeBlocked blocked ? StudioText.Sentence(StudioText.Get("mod_change.refused", ("files", ModChange.List(modRoot, blocked.Paths)))) + " " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")) : ModChange.Said(exception, modRoot);
					NotFitted?.Invoke(folder, StudioText.Sentence(StudioText.Get("workbench.art.poses_not_fitted")) + " " + why);
					continue;
				}
				if (rewritten.Count > 0)
				{
					LiveSources.Touch(modRoot, rewritten);
				}
			}
		}

		/// <summary>The flipbook folder a touched file is in (the folder holding its animation folder, with a Stand folder), or null.</summary>
		private static string FlipbookOf(string path)
		{
			string animation = Path.GetDirectoryName(path);
			string folder = animation == null ? null : Path.GetDirectoryName(animation);
			if (folder != null && Directory.Exists(Path.Combine(folder, "Stand")))
			{
				return folder;
			}
			return Directory.Exists(Path.Combine(animation ?? "", "Stand")) ? animation : null;
		}

		/// <summary>Moves the program's fight portrait poses in a flipbook folder to the size of its Stand frames when they differ (the feet kept over the new feet, by the pivot the note kept and the pivot flipbook.json gives now); returns the files rewritten. Whole or not at all: every frame and note it rewrites, and its folder (each is written through a temporary file beside it), is checked first, and nothing is changed when the computer won't let one be (ModChangeBlocked).</summary>
		public static List<string> Recut(string folder)
		{
			List<string> rewritten = new List<string>();
			List<(string path, byte[] bytes)> planned = new List<(string, byte[])>();
			string first = Path.Combine(folder, "Stand", "0.png");
			(int width, int height)? size = File.Exists(first) ? ArtPortraits.PngSize(first) : null;
			if (size == null)
			{
				return rewritten;
			}
			JSONNode settings = File.Exists(Path.Combine(folder, "flipbook.json")) ? CharacterJson.Read(File.ReadAllText(Path.Combine(folder, "flipbook.json"))) : null;
			bool read = !CharacterJson.Missing(settings) && settings.IsObject && settings.HasKey("pivot") && settings["pivot"].Count == 2;
			double pivotX = (read ? settings["pivot"][0].AsDouble : 0.5) * size.Value.width;
			double pivotY = (read ? settings["pivot"][1].AsDouble : 0) * size.Value.height;
			foreach (PortraitPlace place in new[] { PortraitPlace.Initiative, PortraitPlace.Turn })
			{
				string poseFolder = Path.Combine(folder, CharacterPortraits.PoseFolder(place));
				string note = Path.Combine(poseFolder, CharacterPortraits.PoseNote);
				string frame = Path.Combine(poseFolder, "0.png");
				if (!File.Exists(note) || !File.Exists(frame))
				{
					continue;
				}
				(int width, int height)? own = ArtPortraits.PngSize(frame);
				if (own == null || (own.Value.width == size.Value.width && own.Value.height == size.Value.height))
				{
					continue;
				}
				JSONNode placed = CharacterJson.Read(File.ReadAllText(note));
				bool kept = !CharacterJson.Missing(placed) && placed.IsObject && placed.HasKey("pivot") && placed["pivot"].Count == 2;
				double oldX = kept ? placed["pivot"][0].AsDouble : own.Value.width / 2.0;
				double oldY = kept ? placed["pivot"][1].AsDouble : 0;
				ArtImage moved = ArtPortraits.Recut(ArtPng.Load(frame), oldX, oldY, size.Value.width, size.Value.height, pivotX, pivotY);
				planned.Add((frame, ArtPng.Encode(moved, System.IO.Compression.CompressionLevel.Optimal)));
				JSONNode again = CharacterJson.Missing(placed) || !placed.IsObject ? new JSONObject() : placed.Clone();
				JSONArray pivot = new JSONArray();
				pivot.Add(pivotX);
				pivot.Add(pivotY);
				again["pivot"] = pivot;
				planned.Add((note, new System.Text.UTF8Encoding(false).GetBytes(CharacterJson.Write(again))));
			}
			ModChange.Check(planned.Select(p => p.path), planned.Select(p => p.path), null);
			foreach ((string path, byte[] bytes) in planned)
			{
				FlipbookWriter.WriteIfChanged(path, bytes);
				rewritten.Add(path);
			}
			return rewritten;
		}
	}
}
