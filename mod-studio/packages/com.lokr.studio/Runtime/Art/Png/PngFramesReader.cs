using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Art.Png
{
	/// <summary>A PNG file as a frame: its path and the number its name ends with (-1 when it has none).</summary>
	public sealed class PngFrameFile
	{
		/// <summary>The file.</summary>
		public string Path = "";
		/// <summary>The number its name ends with, or -1.</summary>
		public int Number = -1;
		/// <summary>Its name without the number and the marks before it ("walk" for walk_01.png, "" for 07.png).</summary>
		public string Prefix = "";
	}

	/// <summary>A pose of a pack of named poses: its name (its file's name without the name every file shares), its file, its run's name (walk of walk0) and the number it ends in (-1 when none).</summary>
	public sealed class PngPose
	{
		/// <summary>Its name (walk0, idle, attackKick).</summary>
		public string Name = "";
		/// <summary>Its file.</summary>
		public string File = "";
		/// <summary>Its run's name: its own without the number it ends in.</summary>
		public string Run = "";
		/// <summary>The number its name ends in, or -1.</summary>
		public int Number = -1;
	}

	/// <summary>Reads PNG frames as one animation: a folder of numbered frames (0.png to N.png, the flipbook layout, or walk_001.png ...), or loose numbered frames sharing a name, in number order; frames of different sizes are lined up by their bottom middle.</summary>
	public static class PngFramesReader
	{
		/// <summary>The file extension of PNG frames.</summary>
		public const string Extension = ".png";

		/// <summary>A PNG file's name split into its prefix and the number it ends with (walk_01 is walk and 1, 0007 is "" and 7, idle is idle and -1).</summary>
		public static PngFrameFile Frame(string path)
		{
			string stem = System.IO.Path.GetFileNameWithoutExtension(path);
			int end = stem.Length;
			int start = end;
			while (start > 0 && char.IsDigit(stem[start - 1]))
				start--;
			PngFrameFile f = new PngFrameFile { Path = path };
			int number;
			if (start < end && int.TryParse(stem.Substring(Math.Max(start, end - 9)), out number))
			{
				f.Number = number;
				int cut = start;
				while (cut > 0 && (stem[cut - 1] == '_' || stem[cut - 1] == '-' || stem[cut - 1] == ' ' || stem[cut - 1] == '.' || stem[cut - 1] == '#'))
					cut--;
				f.Prefix = stem.Substring(0, cut);
			}
			else
				f.Prefix = stem;
			return f;
		}

		/// <summary>Puts frames in play order: numbered ones by number (the first by name of two with one number; a note for each repeat and for the first number missing between the lowest and highest), then any without a number by name.</summary>
		public static List<PngFrameFile> Order(IEnumerable<PngFrameFile> files, string animation, string fileName, ArtNotes notes)
		{
			List<PngFrameFile> numbered = new List<PngFrameFile>();
			List<PngFrameFile> plain = new List<PngFrameFile>();
			foreach (PngFrameFile f in files)
				(f.Number >= 0 ? numbered : plain).Add(f);
			numbered.Sort((a, b) => a.Number != b.Number ? a.Number.CompareTo(b.Number) : string.CompareOrdinal(a.Path, b.Path));
			plain.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
			List<PngFrameFile> ordered = new List<PngFrameFile>();
			bool gapSaid = false;
			for (int i = 0; i < numbered.Count; i++)
			{
				if (i > 0 && numbered[i].Number == numbered[i - 1].Number)
				{
					notes.Add(ArtCode.FrameTwice, fileName, "", "animation", animation, "frame", numbered[i].Number);
					continue;
				}
				if (i > 0 && numbered[i].Number > numbered[i - 1].Number + 1 && !gapSaid)
				{
					notes.Add(ArtCode.FrameGap, fileName, "", "animation", animation, "frame", numbered[i - 1].Number + 1);
					gapSaid = true;
				}
				ordered.Add(numbered[i]);
			}
			ordered.AddRange(plain);
			return ordered;
		}

		/// <summary>Reads ordered PNG frames into one animation named as the artist named it, from a source (the folder or the first file, as notes name it); identical frames become one picture; throws ArtReadException naming the file that can't be read.</summary>
		public static ArtAnimation Read(string source, string artistName, IList<PngFrameFile> frames, ArtNotes notes)
		{
			ArtAnimation a = ArtAnimationNames.Named(artistName);
			a.Source = source;
			a.Fps = 0;
			List<ArtImage> images = new List<ArtImage>();
			int width = 0, height = 0;
			foreach (PngFrameFile f in frames)
			{
				ArtImage img = Load(f.Path);
				images.Add(img);
				width = Math.Max(width, img.Width);
				height = Math.Max(height, img.Height);
			}
			a.CanvasWidth = width;
			a.CanvasHeight = height;
			string name = a.SourceName;
			bool sizeSaid = false;
			List<ArtImage> distinct = new List<ArtImage>();
			for (int i = 0; i < images.Count; i++)
			{
				ArtImage img = images[i];
				if ((img.Width != images[0].Width || img.Height != images[0].Height) && !sizeSaid)
				{
					notes.Add(ArtCode.FrameSizeDiffers, name, "", "animation", a.Name, "frame", Path.GetFileName(frames[i].Path), "width", img.Width, "height", img.Height, "first_width", images[0].Width, "first_height", images[0].Height);
					sizeSaid = true;
				}
				if (img.Width != width || img.Height != height)
				{
					ArtImage padded = new ArtImage(width, height);
					int dx = width / 2 - img.Width / 2, dy = height - img.Height;
					for (int y = 0; y < img.Height; y++)
						Buffer.BlockCopy(img.Rgba, y * img.Width * 4, padded.Rgba, ((y + dy) * width + dx) * 4, img.Width * 4);
					img = padded;
				}
				ArtImage same = null;
				foreach (ArtImage d in distinct)
					if (d.SameAs(img))
						same = d;
				if (same == null)
					distinct.Add(img);
				a.Add(same ?? img, frames[i].Number >= 0 ? frames[i].Number : i);
			}
			return a;
		}

		/// <summary>Loose PNG files as a pack of named poses (Kenney's character_zombie_idle, character_zombie_walk0 ...), in name order: each pose named by its file without the name every file shares (shared: character_zombie_, cut back to a mark or a capital), its run's name its own without the number it ends in (walk of walk0 and walk_01); a second file of one pose's name left out.</summary>
		public static List<PngPose> Poses(IList<string> files, out string shared)
		{
			shared = "";
			List<string> sorted = new List<string>(files);
			sorted.Sort(StringComparer.Ordinal);
			List<string> names = sorted.ConvertAll(f => System.IO.Path.GetFileNameWithoutExtension(f));
			string prefix = "";
			if (names.Count > 1)
			{
				prefix = names[0];
				foreach (string n in names)
				{
					int k = 0;
					while (k < prefix.Length && k < n.Length && prefix[k] == n[k])
						k++;
					prefix = prefix.Substring(0, k);
				}
				while (prefix.Length > 0 && char.IsLetterOrDigit(prefix[prefix.Length - 1]) && !(char.IsLower(prefix[prefix.Length - 1]) && names.TrueForAll(n => n.Length > prefix.Length && char.IsUpper(n[prefix.Length]))))
					prefix = prefix.Substring(0, prefix.Length - 1);
			}
			shared = prefix;
			List<PngPose> poses = new List<PngPose>();
			HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < sorted.Count; i++)
			{
				string name = names[i].Substring(prefix.Length).TrimStart(' ', '_', '-', '.');
				if (name.Length == 0)
					name = names[i];
				if (!taken.Add(name))
					continue;
				PngFrameFile f = Frame(name + Extension);
				poses.Add(new PngPose { Name = name, File = sorted[i], Run = f.Prefix.Length > 0 ? f.Prefix : name, Number = f.Number });
			}
			return poses;
		}

		/// <summary>A pack of named poses read as animations: those typed in picks (frames by pose name, pose*2 held, walk0-7 a run: ArtFrameText), else one per run of poses (walk0 to walk7 as one, in number order), runs not named after one of the game's animations left out unless set to play as something (ArtAnimationRoles) when some are; a typed animation naming a pose the pack hasn't is noted and left out.</summary>
		public static List<ArtAnimation> ReadPoses(string source, IList<string> files, ArtPicks picks, ArtNotes notes)
		{
			string shared;
			List<PngPose> poses = Poses(files, out shared);
			string name = System.IO.Path.GetFileName(source.TrimEnd(System.IO.Path.DirectorySeparatorChar));
			notes.Add(ArtCode.PosesRead, name, "", "count", poses.Count, "shared", shared);
			List<ArtAnimation> animations = new List<ArtAnimation>();
			if (picks != null && picks.Any)
			{
				List<string> names = poses.ConvertAll(p => p.Name);
				foreach (KeyValuePair<string, string> pick in picks.Animations)
				{
					ArtFrameTextProblem problem;
					string word;
					List<int> order = ArtFrameText.Parse(pick.Value, names, out problem, out word);
					if (order == null)
					{
						notes.Add(ArtCode.FramesTypedWrong, name, "", "animation", pick.Key, "word", word ?? "", "problem", problem.ToString());
						continue;
					}
					List<PngFrameFile> frames = order.ConvertAll(i => new PngFrameFile { Path = poses[i].File, Number = i, Prefix = poses[i].Run });
					animations.Add(Read(source, pick.Key, frames, notes));
				}
				return animations;
			}
			List<string> runs = new List<string>();
			Dictionary<string, List<PngPose>> members = new Dictionary<string, List<PngPose>>(StringComparer.OrdinalIgnoreCase);
			foreach (PngPose p in poses)
			{
				List<PngPose> list;
				if (!members.TryGetValue(p.Run, out list))
				{
					list = new List<PngPose>();
					members[p.Run] = list;
					runs.Add(p.Run);
				}
				list.Add(p);
			}
			bool anyGame = runs.Exists(r => ArtAnimationNames.IsAnimation(r));
			foreach (string run in runs)
			{
				List<PngPose> list = members[run];
				list.Sort((a, b) => a.Number != b.Number ? a.Number.CompareTo(b.Number) : string.CompareOrdinal(a.Name, b.Name));
				List<PngFrameFile> frames = list.ConvertAll(p => new PngFrameFile { Path = p.File, Number = p.Number, Prefix = p.Run });
				ArtAnimation a = Read(source, list[0].Run, frames, notes);
				a.UnusedUnlessChosen = anyGame && !ArtAnimationNames.IsAnimation(run);
				animations.Add(a);
			}
			return animations;
		}

		/// <summary>The animations a pack of named poses makes by itself (one per run of poses; only those named after one of the game's animations when some are, as ReadPoses uses them), each its name and its poses as words (walk0-7), to start typing one's own from.</summary>
		public static List<KeyValuePair<string, string>> OwnPicks(IList<string> files)
		{
			string shared;
			List<PngPose> poses = Poses(files, out shared);
			List<string> names = poses.ConvertAll(p => p.Name);
			List<string> runs = new List<string>();
			Dictionary<string, List<int>> members = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < poses.Count; i++)
			{
				List<int> list;
				if (!members.TryGetValue(poses[i].Run, out list))
				{
					list = new List<int>();
					members[poses[i].Run] = list;
					runs.Add(poses[i].Run);
				}
				list.Add(i);
			}
			List<KeyValuePair<string, string>> picks = new List<KeyValuePair<string, string>>();
			bool anyGame = runs.Exists(r => ArtAnimationNames.IsAnimation(r));
			foreach (string run in runs.Where(r => !anyGame || ArtAnimationNames.IsAnimation(r)))
			{
				List<int> list = members[run];
				list.Sort((a, b) => poses[a].Number != poses[b].Number ? poses[a].Number.CompareTo(poses[b].Number) : string.CompareOrdinal(poses[a].Name, poses[b].Name));
				picks.Add(new KeyValuePair<string, string>(run, ArtFrameText.Write(list, names)));
			}
			return picks;
		}

		/// <summary>Decodes one PNG file; throws ArtReadException naming it when it can't be read.</summary>
		public static ArtImage Load(string path)
		{
			string name = Path.GetFileName(path);
			try
			{
				return ArtPng.Decode(File.ReadAllBytes(path));
			}
			catch (ArtReadException e)
			{
				throw new ArtReadException(e.Note.About(name, ""), e);
			}
			catch (Exception e)
			{
				if (e is OutOfMemoryException)
					throw;
				throw new ArtReadException(new ArtNote(ArtCode.FileUnreadable, name, "", "why", e.Message), e);
			}
		}
	}
}
