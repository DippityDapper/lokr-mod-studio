using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Png;
using Lokr.Studio.Art.Sheets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Frames from the art (B4): how a character's own art is cut into animations, each change read in at once and an undo step on the workbench. A folder's loose pictures as numbered frames or as a pack of named poses; a PNG cut as a sprite sheet by a grid (frame size, or so many across and down, a margin and a gap, with a preview of the cut, its frames numbered); Aseprite's or TexturePacker's sheet with its data file (its frames outlined); and for poses and sheets the animations, each named with its frames typed (idle, walk0-7, attack1*2, hit, duck*2, fallDown, or frame numbers 1-4), starting from those the art makes by itself.</summary>
	public sealed class ArtFramesDialog : StudioPage
	{
		/// <summary>The most loose pictures a folder may hold for each to be offered as a sheet to cut.</summary>
		public const int MostSheets = 4;

		/// <summary>The widest the preview is drawn, in canvas units.</summary>
		public const float PreviewWidth = 660f;

		/// <summary>The tallest the preview is drawn, in canvas units.</summary>
		public const float PreviewHeight = 240f;

		/// <summary>The list's height.</summary>
		public const float ListHeight = 470f;

		private readonly WorkbenchSession session;

		private readonly Action<string> said;

		private StudioApp app;

		private string item;

		private RectTransform content;

		private float scrolled;

		/// <summary>The preview pictures shown now (each let go with its pieces: ArtFramesHook).</summary>
		private readonly List<Texture2D> textures = new List<Texture2D>();

		private string newName = "";

		private string newFrames = "";

		/// <summary>The dialog for a session's art, said given each change's caption for the workbench.</summary>
		public ArtFramesDialog(WorkbenchSession session, Action<string> said)
		{
			this.session = session;
			this.said = said;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("art_frames.title");

		/// <summary>The piece shown: "" for a folder's loose pictures, else a sheet file (a full path), or null before it is laid out.</summary>
		public string Item => item;

		/// <summary>Whether a session's own art holds pictures a sheet or poses can be read from.</summary>
		public static bool Offers(WorkbenchSession session)
		{
			return session.HasRoles && !string.IsNullOrEmpty(session.ArtSource) && Items(session.ArtSource, session.Reading).Count > 0;
		}

		/// <summary>What of a source its frames can be chosen for: "" for a folder's loose pictures (not a sheet's), then its sheets: data files, a PNG picked alone, a folder's PNGs cut by a grid, and a folder's loose PNGs when there are few (each may be a sheet).</summary>
		public static List<string> Items(string source, ArtReadChoices read)
		{
			List<string> items = new List<string>();
			List<string> files = ArtSources.Files(source);
			bool folder = Directory.Exists(source);
			string root = folder ? Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar) : null;
			HashSet<string> pictures = new HashSet<string>(files.Where(SheetReader.IsData).Select(SheetReader.ImageOf).Where(p => p != null).Select(Path.GetFullPath), StringComparer.Ordinal);
			List<string> loose = files.Where(f => Path.GetExtension(f).ToLowerInvariant() == PngFramesReader.Extension && !pictures.Contains(f) && (!folder || Path.GetDirectoryName(f) == root)).ToList();
			if (folder && loose.Count > 0)
			{
				items.Add("");
			}
			items.AddRange(files.Where(SheetReader.IsData));
			foreach (string png in loose)
			{
				if (!folder || loose.Count <= MostSheets || read?.Sheet(png)?.Grid != null)
				{
					items.Add(png);
				}
			}
			return items.Distinct().ToList();
		}

		/// <summary>Whether a session's art reads its loose pictures as numbered frames while they look like a pack of named poses: one shared name before them all (character_zombie_), two or more runs after it, one named after one of the game's animations, and no idle among the animations read.</summary>
		public static bool LooksLikePoses(WorkbenchSession session)
		{
			string source = session.ArtSource;
			if (!session.HasRoles || session.Reading.Poses || session.ArtReport == null || !session.ArtReport.Notes.Has(ArtCode.StandMissing) || string.IsNullOrEmpty(source) || !Directory.Exists(source))
			{
				return false;
			}
			string root = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
			List<string> loose = ArtSources.Files(source).Where(f => Path.GetExtension(f).ToLowerInvariant() == PngFramesReader.Extension && Path.GetDirectoryName(f) == root).ToList();
			if (loose.Count < 2)
			{
				return false;
			}
			List<PngPose> poses = PngFramesReader.Poses(loose, out string shared);
			List<string> runs = poses.Select(p => p.Run.ToLowerInvariant()).Distinct().ToList();
			return shared.Length > 0 && runs.Count >= 2 && runs.Any(ArtAnimationNames.IsAnimation);
		}

		/// <summary>Whether a session's art is one PNG read as one picture (not cut, no data beside it) while it has no idle: it may well be a sprite sheet.</summary>
		public static bool LooksLikeSheet(WorkbenchSession session)
		{
			string source = session.ArtSource;
			return session.HasRoles && session.ArtReport != null && session.ArtReport.Notes.Has(ArtCode.StandMissing) && !string.IsNullOrEmpty(source) && File.Exists(source) && Path.GetExtension(source).ToLowerInvariant() == PngFramesReader.Extension && session.Reading.Sheet(source)?.Grid == null && ArtSources.SheetDataFor(source) == null;
		}

		/// <summary>How a session's art is read now, in a line (its first sheet's cut or data, or its poses), or null when it reads as plain frames.</summary>
		public static string HowRead(WorkbenchSession session)
		{
			ArtNote note = session.ArtReport?.Notes.All.FirstOrDefault(n => n.Code == ArtCode.SheetCut || n.Code == ArtCode.SheetData || n.Code == ArtCode.PosesRead);
			return note == null ? null : StudioText.Sentence(ArtWords.Text(note));
		}

		/// <summary>Lays out the title, what it does, a choice of the art's pieces (when it has more than one), the piece's choices and animations in a list, and Done.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			UiAnchors.Register("art_frames", panel);
			Ui.Text(panel, StudioText.Get("art_frames.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("art_frames.text"), WorkbenchUi.NoteSize, false, "muted");
			string source = session.ArtSource ?? "";
			List<string> items = Items(source, session.Reading);
			if (item == null || !items.Contains(item))
			{
				item = items.FirstOrDefault(i => i.Length > 0 && session.Reading.Sheet(i) != null) ?? (session.Reading.Poses && items.Contains("") ? "" : items.FirstOrDefault(i => i.Length > 0 && SheetReader.IsData(i)) ?? items.FirstOrDefault());
			}
			if (items.Count > 1)
			{
				HorizontalLayoutGroup pick = Ui.Row(panel, 8f, null, "Pieces");
				foreach (string i in items)
				{
					string chosen = i;
					ThemedButton b = WorkbenchUi.Small(pick.transform, i.Length == 0 ? StudioText.Get("art_frames.loose") : Path.GetFileName(i), () =>
					{
						item = chosen;
						scrolled = 0f;
						Rebuild();
					}, i == item ? ButtonKind.Primary : ButtonKind.Plain, 90f, 40f);
					b.name = "Piece " + (i.Length == 0 ? "loose" : Path.GetFileName(i));
				}
				Ui.Space(pick.transform);
			}
			ScrollRect list = Ui.List(panel, out content, 10f);
			Ui.Size(list, height: ListHeight);
			if (item == null)
			{
				Ui.Text(content, StudioText.Get("art_frames.nothing"), WorkbenchUi.NoteSize, false, "muted");
			}
			else if (item.Length == 0)
			{
				Poses(source);
			}
			else if (SheetReader.IsData(item))
			{
				Data(item);
			}
			else
			{
				Grid(item);
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f, null, "Buttons");
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("art_frames.done"), app.CloseDialog, ButtonKind.Primary, 170f).name = "Done";
			if (scrolled > 0f)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(content);
				content.anchoredPosition = new Vector2(content.anchoredPosition.x, scrolled);
			}
		}

		/// <summary>Lays the dialog out again as the choices are now, keeping its list's place.</summary>
		private void Rebuild()
		{
			scrolled = content != null ? content.anchoredPosition.y : 0f;
			app?.ShowDialog(this);
		}

		/// <summary>A folder's loose pictures: numbered frames or named poses; for poses, their names and the animations typed from them.</summary>
		private void Poses(string source)
		{
			ArtReadChoices read = session.Reading;
			Ui.Text(content, StudioText.Get("art_frames.loose_heading", ("folder", Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar)))), 22f, true, "text");
			HorizontalLayoutGroup form = Ui.Row(content, 8f, null, "Form");
			WorkbenchUi.Small(form.transform, StudioText.Get("art_frames.numbered"), () => Apply(session.SetPoses(false, null), "art_frames.caption.numbered"), read.Poses ? ButtonKind.Plain : ButtonKind.Primary, 120f, 40f).name = "Numbered frames";
			WorkbenchUi.Small(form.transform, StudioText.Get("art_frames.poses"), () => Apply(session.SetPoses(true, read.PosePicks), "art_frames.caption.poses"), read.Poses ? ButtonKind.Primary : ButtonKind.Plain, 120f, 40f).name = "Named poses";
			Ui.Space(form.transform);
			Ui.Text(content, read.Poses ? StudioText.Get("art_frames.poses_text") : StudioText.Get("art_frames.numbered_text"), WorkbenchUi.NoteSize, false, "muted");
			if (!read.Poses)
			{
				return;
			}
			string root = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
			List<string> files = ArtSources.Files(source).Where(f => Path.GetExtension(f).ToLowerInvariant() == PngFramesReader.Extension && Path.GetDirectoryName(f) == root).ToList();
			List<PngPose> poses = PngFramesReader.Poses(files, out string shared);
			List<string> names = poses.Select(p => p.Name).ToList();
			Ui.Text(content, StudioText.Get("art_frames.pose_names", ("poses", ArtFrameText.Write(Enumerable.Range(0, names.Count).ToList(), names))), WorkbenchUi.NoteSize, false, "text").gameObject.name = "Pose names";
			Animations(read.PosePicks, PngFramesReader.OwnPicks(files), names, picks => session.SetPoses(true, picks));
		}

		/// <summary>A PNG: whether it is cut as a sprite sheet, its grid typed, the cut summed up and previewed, and its animations.</summary>
		private void Grid(string file)
		{
			SheetChoice choice = session.Reading.Sheet(file);
			Ui.Text(content, Path.GetFileName(file), 22f, true, "text").gameObject.name = "Sheet name";
			ArtImage sheet;
			try
			{
				sheet = PngFramesReader.Load(file);
			}
			catch (ArtReadException e)
			{
				Ui.Text(content, StudioText.Sentence(ArtWords.Text(e.Note)), WorkbenchUi.NoteSize, false, "error");
				return;
			}
			bool cut = choice?.Grid != null;
			UiAnchors.Register("art_frames.cut", WorkbenchUi.Check(content, StudioText.Get("art_frames.cut"), cut, on =>
			{
				SheetChoice now = on ? new SheetChoice { Grid = SheetGrid.Guess(sheet.Width, sheet.Height) } : null;
				Apply(session.SetSheet(file, now), on ? "art_frames.caption.cut" : "art_frames.caption.not_cut");
			}, "Cut as a sheet"));
			if (!cut)
			{
				Ui.Text(content, StudioText.Get("art_frames.not_cut", ("width", sheet.Width), ("height", sheet.Height)), WorkbenchUi.NoteSize, false, "muted");
				return;
			}
			SheetGrid grid = choice.Grid;
			grid.Measure(sheet.Width, sheet.Height, out int fw, out int fh, out int cols, out int rows);
			HorizontalLayoutGroup size = Ui.Row(content, 8f, null, "Frame size");
			Number(size.transform, "frame_width", StudioText.Get("art_frames.frame_size"), fw, 1, sheet.Width, v => Regrid(file, choice, g => { g.FrameWidth = v; g.Columns = 0; }));
			Number(size.transform, "frame_height", StudioText.Get("art_frames.by"), fh, 1, sheet.Height, v => Regrid(file, choice, g => { g.FrameHeight = v; g.Rows = 0; }));
			Ui.Space(size.transform);
			HorizontalLayoutGroup count = Ui.Row(content, 8f, null, "Frame count");
			Number(count.transform, "columns", StudioText.Get("art_frames.across"), cols, 1, sheet.Width, v => Regrid(file, choice, g => { g.Columns = v; g.FrameWidth = 0; }));
			Number(count.transform, "rows", StudioText.Get("art_frames.down"), rows, 1, sheet.Height, v => Regrid(file, choice, g => { g.Rows = v; g.FrameHeight = 0; }));
			Ui.Space(count.transform);
			HorizontalLayoutGroup space = Ui.Row(content, 8f, null, "Frame space");
			Number(space.transform, "margin", StudioText.Get("art_frames.margin"), grid.Margin, 0, sheet.Width / 2, v => Regrid(file, choice, g => g.Margin = v));
			Number(space.transform, "gap", StudioText.Get("art_frames.gap"), grid.Gap, 0, sheet.Width / 2, v => Regrid(file, choice, g => g.Gap = v));
			Ui.Space(space.transform);
			List<ArtRect> cells = grid.Cells(sheet.Width, sheet.Height);
			Ui.Text(content, cells.Count == 0 ? StudioText.Get("art_frames.no_cells") : StudioText.Get("art_frames.cut_summary", ("frames", cells.Count), ("columns", cols), ("rows", rows), ("width", fw), ("height", fh)), WorkbenchUi.NoteSize, false, cells.Count == 0 ? "error" : "text").gameObject.name = "Cut summary";
			Preview(sheet, cells);
			if (cells.Count > 0)
			{
				Animations(choice.Picks, SheetReader.OwnPicks(file, grid), ArtFrameText.Numbers(cells.Count), picks => session.SetSheet(file, new SheetChoice { Grid = grid, Picks = picks }));
			}
		}

		/// <summary>A sheet with its data file: what it is, its frames outlined on its picture, and its animations.</summary>
		private void Data(string file)
		{
			SheetChoice choice = session.Reading.Sheet(file) ?? new SheetChoice();
			Ui.Text(content, Path.GetFileName(file), 22f, true, "text").gameObject.name = "Sheet name";
			SheetData data;
			ArtImage sheet;
			ArtNotes notes = new ArtNotes();
			try
			{
				data = SheetReader.Load(file, choice, notes, out sheet);
			}
			catch (ArtReadException e)
			{
				Ui.Text(content, StudioText.Sentence(ArtWords.Text(e.Note)), WorkbenchUi.NoteSize, false, "error");
				return;
			}
			ArtNote said = notes.All.FirstOrDefault();
			if (said != null)
			{
				Ui.Text(content, StudioText.Sentence(ArtWords.Text(said)), WorkbenchUi.NoteSize, false, "text").gameObject.name = "Sheet summary";
			}
			Preview(sheet, data.Frames.Select(f => f.Rect).ToList());
			List<string> names = data.Names();
			Ui.Text(content, StudioText.Get("art_frames.frame_names", ("frames", ArtFrameText.Write(Enumerable.Range(0, names.Count).ToList(), names))), WorkbenchUi.NoteSize, false, "muted").gameObject.name = "Frame names";
			Animations(choice.Picks, SheetReader.OwnPicks(file, null), names, picks => session.SetSheet(file, picks.Any ? new SheetChoice { Picks = picks } : null));
		}

		/// <summary>Changes a sheet's grid and reads it again (its animations typed kept).</summary>
		private void Regrid(string file, SheetChoice choice, Action<SheetGrid> change)
		{
			SheetGrid g = choice.Grid.Clone();
			change(g);
			if (!g.Valid)
			{
				return;
			}
			Apply(session.SetSheet(file, new SheetChoice { Grid = g, Picks = choice.Picks }), "art_frames.caption.cut");
		}

		/// <summary>A whole number's typed box with its words, from least to most, use given the number typed.</summary>
		private static void Number(Transform row, string name, string label, int now, int least, int most, Action<int> use)
		{
			OwnValues.NumberBox(row, name, label, now, NumberRule.Wholes(least, Math.Max(least, most)), v =>
			{
				use((int)Math.Round(v));
				return null;
			}, 80f, WorkbenchUi.NoteSize, null);
		}

		/// <summary>The sheet drawn to fit the preview (small sheets made bigger by whole steps, their pixels kept sharp), each frame outlined and numbered from 1.</summary>
		private void Preview(ArtImage sheet, List<ArtRect> frames)
		{
			float fit = Mathf.Min(PreviewWidth / sheet.Width, PreviewHeight / sheet.Height);
			int step = fit >= 2f ? Mathf.Min(4, Mathf.FloorToInt(fit)) : 1;
			double scale = fit >= 1f ? step : fit;
			int width = Math.Max(1, (int)Math.Round(sheet.Width * scale)), height = Math.Max(1, (int)Math.Round(sheet.Height * scale));
			ArtImage shown = scale >= 1 ? Bigger(sheet, step) : ArtScale.Area(sheet, new ArtRect(0, 0, sheet.Width, sheet.Height), width, height);
			int numbered = 0;
			for (int i = 0; i < frames.Count; i++)
			{
				ArtRect r = frames[i];
				int x0 = (int)Math.Floor(r.X * scale), y0 = (int)Math.Floor(r.Y * scale);
				int x1 = Math.Min(width - 1, (int)Math.Ceiling((r.X + r.Width) * scale) - 1), y1 = Math.Min(height - 1, (int)Math.Ceiling((r.Y + r.Height) * scale) - 1);
				Outline(shown, x0, y0, x1, y1);
				string label = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
				if (numbered < 200 && x1 - x0 >= PixelFont.Measure(label, 1) + 4 && y1 - y0 >= PixelFont.Height + 4)
				{
					PixelFont.Fill(shown, x0 + 1, y0 + 1, PixelFont.Measure(label, 1) + 2, PixelFont.Height + 2, 20, 20, 30, 220);
					PixelFont.Draw(shown, label, x0 + 2, y0 + 2, 1, 255, 210, 60, 255);
					numbered++;
				}
			}
			RectTransform holder = Ui.Node("Preview", content);
			Ui.Size(holder, height: height + 8f).minHeight = height + 8f;
			Image ground = Ui.Fill(holder, "shade", 0.12f, "Ground");
			Ui.Stretch(ground.rectTransform);
			RawImage picture = new GameObject("Sheet", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(holder, false);
			picture.raycastTarget = false;
			Texture2D texture = HeroPortraitsPanel.Texture(shown, "Sheet preview");
			texture.filterMode = FilterMode.Point;
			textures.Add(texture);
			picture.texture = texture;
			RectTransform rect = picture.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(width, height);
			holder.gameObject.AddComponent<ArtFramesHook>().Gone = () =>
			{
				textures.Remove(texture);
				HeroWords.Gone(texture);
			};
		}

		/// <summary>A picture made bigger by a whole step, each pixel a square.</summary>
		private static ArtImage Bigger(ArtImage img, int step)
		{
			ArtImage o = new ArtImage(img.Width * step, img.Height * step);
			for (int y = 0; y < o.Height; y++)
			{
				for (int x = 0; x < o.Width; x++)
				{
					Buffer.BlockCopy(img.Rgba, ((y / step) * img.Width + x / step) * 4, o.Rgba, (y * o.Width + x) * 4, 4);
				}
			}
			return o;
		}

		/// <summary>Draws a rectangle's edge into a picture in the cut's colour.</summary>
		private static void Outline(ArtImage img, int x0, int y0, int x1, int y1)
		{
			for (int x = Math.Max(0, x0); x <= x1 && x < img.Width; x++)
			{
				Dot(img, x, y0);
				Dot(img, x, y1);
			}
			for (int y = Math.Max(0, y0); y <= y1 && y < img.Height; y++)
			{
				Dot(img, x0, y);
				Dot(img, x1, y);
			}
		}

		/// <summary>One pixel of the cut's colour.</summary>
		private static void Dot(ArtImage img, int x, int y)
		{
			if (x < 0 || y < 0 || x >= img.Width || y >= img.Height)
			{
				return;
			}
			int i = (y * img.Width + x) * 4;
			img.Rgba[i] = 255;
			img.Rgba[i + 1] = 190;
			img.Rgba[i + 2] = 40;
			img.Rgba[i + 3] = 255;
		}

		/// <summary>The animations typed for a sheet or poses (picks), or those the art makes by itself (own) until one is typed: each its name and frames in typed boxes and Remove, a new one's name and frames with Add, and Back to the art's own; each change checked against the frames' names and given to apply as the whole list.</summary>
		private void Animations(ArtPicks picks, List<KeyValuePair<string, string>> own, List<string> names, Func<ArtPicks, bool> apply)
		{
			Ui.Text(content, StudioText.Get("art_frames.animations"), 22f, true, "text").gameObject.name = "Animations";
			List<KeyValuePair<string, string>> rows = picks.Any ? picks.Animations.ToList() : own;
			Ui.Text(content, picks.Any ? StudioText.Get("art_frames.typed_text") : StudioText.Get("art_frames.own_text"), WorkbenchUi.NoteSize, false, "muted");
			Ui.Text(content, StudioText.Get("art_frames.how_to_type"), 16f, false, "muted");
			for (int i = 0; i < rows.Count; i++)
			{
				int at = i;
				HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "Animation " + rows[i].Key);
				TypedBox.Text(row.transform, "name " + at, null, rows[i].Key, typed =>
				{
					string why = NameProblem(typed, rows, at);
					if (why != null)
					{
						return why;
					}
					List<KeyValuePair<string, string>> now = rows.ToList();
					now[at] = new KeyValuePair<string, string>(typed, now[at].Value);
					Change(now, apply);
					return null;
				}, 170f, WorkbenchUi.NoteSize, StudioText.Get("art_frames.name_hint"));
				TypedBox frames = TypedBox.Text(row.transform, "frames " + at, null, rows[i].Value, typed =>
				{
					string why = FramesProblem(typed, rows[at].Key, names);
					if (why != null)
					{
						return why;
					}
					List<KeyValuePair<string, string>> now = rows.ToList();
					now[at] = new KeyValuePair<string, string>(now[at].Key, typed);
					Change(now, apply);
					return null;
				}, -1f, WorkbenchUi.NoteSize, StudioText.Get("art_frames.frames_hint"));
				ThemedButton remove = WorkbenchUi.Small(row.transform, StudioText.Get("art_frames.remove"), () =>
				{
					List<KeyValuePair<string, string>> now = rows.ToList();
					now.RemoveAt(at);
					Change(now, apply, now.Count == 0);
				}, ButtonKind.Plain, 80f, 40f);
				remove.name = "Remove " + rows[i].Key;
				remove.interactable = rows.Count > 1;
				Ui.WhyDisabled(remove, () => StudioText.Get("art_frames.why.last"));
			}
			HorizontalLayoutGroup add = Ui.Row(content, 8f, null, "Add an animation");
			TypedBox.Text(add.transform, "new name", null, newName, typed =>
			{
				newName = typed;
				return null;
			}, 170f, WorkbenchUi.NoteSize, StudioText.Get("art_frames.name_hint"));
			TypedBox.Text(add.transform, "new frames", null, newFrames, typed =>
			{
				newFrames = typed;
				return null;
			}, -1f, WorkbenchUi.NoteSize, StudioText.Get("art_frames.frames_hint"));
			TextMeshProUGUI problem = null;
			ThemedButton plus = WorkbenchUi.Small(add.transform, StudioText.Get("art_frames.add"), () =>
			{
				string why = NameProblem(newName, rows, -1) ?? FramesProblem(newFrames, newName, names);
				if (why != null)
				{
					problem.text = why;
					return;
				}
				List<KeyValuePair<string, string>> now = rows.ToList();
				now.Add(new KeyValuePair<string, string>(newName.Trim(), newFrames.Trim()));
				newName = "";
				newFrames = "";
				Change(now, apply);
			}, ButtonKind.Plain, 80f, 40f);
			plus.name = "Add animation";
			problem = Ui.Text(content, "", WorkbenchUi.NoteSize, false, "error");
			problem.gameObject.name = "Add problem";
			if (picks.Any)
			{
				ThemedButton back = WorkbenchUi.Small(content, StudioText.Get("art_frames.back_to_own"), () => Change(new List<KeyValuePair<string, string>>(), apply, true), ButtonKind.Plain, 120f, 40f);
				back.name = "Back to the art's own";
			}
		}

		/// <summary>Why a typed name can't be an animation's (empty, or another's already, case aside), or null.</summary>
		private static string NameProblem(string typed, List<KeyValuePair<string, string>> rows, int at)
		{
			string name = (typed ?? "").Trim();
			if (name.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("art_frames.why.no_name"));
			}
			for (int i = 0; i < rows.Count; i++)
			{
				if (i != at && string.Equals(rows[i].Key, name, StringComparison.OrdinalIgnoreCase))
				{
					return StudioText.Sentence(StudioText.Get("art_frames.why.name_taken", ("name", name)));
				}
			}
			return null;
		}

		/// <summary>Why typed frames can't be read against the frames' names (ArtFrameText), or null (nothing changes until they read).</summary>
		private static string FramesProblem(string typed, string animation, List<string> names)
		{
			if (ArtFrameText.Parse(typed, names, out ArtFrameTextProblem problem, out string word) != null)
			{
				return null;
			}
			switch (problem)
			{
				case ArtFrameTextProblem.Empty:
					return StudioText.Sentence(StudioText.Get("art_frames.why.empty"));
				case ArtFrameTextProblem.BadHold:
					return StudioText.Sentence(StudioText.Get("art_frames.why.bad_hold", ("word", word ?? "")));
				default:
					return StudioText.Sentence(StudioText.Get("art_frames.why.unknown", ("word", word ?? "")));
			}
		}

		/// <summary>Gives the animations to apply as the whole list (none: back to the art's own), says it on the workbench and lays the dialog out again.</summary>
		private void Change(List<KeyValuePair<string, string>> rows, Func<ArtPicks, bool> apply, bool backToOwn = false)
		{
			ArtPicks picks = new ArtPicks();
			picks.Animations.AddRange(rows);
			Apply(apply(picks), backToOwn ? "art_frames.caption.own" : "art_frames.caption.animations");
		}

		/// <summary>After a change: its caption on the workbench (or why it couldn't be written), and the dialog laid out again.</summary>
		private void Apply(bool changed, string caption)
		{
			if (session.WriteProblem != null)
			{
				said?.Invoke(session.WriteProblem);
			}
			else if (changed)
			{
				said?.Invoke(Caption(caption));
			}
			Rebuild();
		}

		/// <summary>A change's caption by its key.</summary>
		private static string Caption(string key)
		{
			switch (key)
			{
				case "art_frames.caption.numbered":
					return StudioText.Get("art_frames.caption.numbered");
				case "art_frames.caption.poses":
					return StudioText.Get("art_frames.caption.poses");
				case "art_frames.caption.cut":
					return StudioText.Get("art_frames.caption.cut");
				case "art_frames.caption.not_cut":
					return StudioText.Get("art_frames.caption.not_cut");
				case "art_frames.caption.own":
					return StudioText.Get("art_frames.caption.own");
				default:
					return StudioText.Get("art_frames.caption.animations");
			}
		}
	}

	/// <summary>Lets the frames dialog's preview pictures go when its pieces go.</summary>
	public sealed class ArtFramesHook : MonoBehaviour
	{
		/// <summary>Called when the pieces go.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
