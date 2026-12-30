using System;
using System.Collections.Generic;
using System.IO;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>Reads the animations a .kra file holds: one per storyboard scene when it has scenes (drawing only the top-level layer or group named like the scene when there is one), else one named after the file over its animation range (one frame for a still).</summary>
	public static class KraReader
	{
		/// <summary>The file extension Krita saves.</summary>
		public const string Extension = ".kra";

		/// <summary>Opens a .kra file and reads its animations; throws ArtReadException when it can't be read, its pixels included (a file still being saved reads as broken).</summary>
		public static List<ArtAnimation> Read(string path, ArtNotes notes)
		{
			byte[] bytes;
			try
			{
				bytes = File.ReadAllBytes(path);
			}
			catch (Exception e)
			{
				if (e is IOException || e is UnauthorizedAccessException)
					throw new ArtReadException(new ArtNote(ArtCode.FileUnreadable, Path.GetFileName(path), "", "why", e.Message), e);
				throw;
			}
			try
			{
				using (KraFile file = new KraFile(path, bytes))
					return Read(file, notes);
			}
			catch (Exception e)
			{
				if (e is ArtReadException || !(e is InvalidDataException || e is IOException || e is System.Xml.XmlException || e is IndexOutOfRangeException || e is ArgumentException || e is FormatException || e is OverflowException))
					throw;
				throw new ArtReadException(new ArtNote(ArtCode.KritaIncomplete, Path.GetFileName(path), "", "why", e.Message), e);
			}
		}

		/// <summary>Reads an opened file's animations, adding what reading and drawing met to notes.</summary>
		public static List<ArtAnimation> Read(KraFile file, ArtNotes notes)
		{
			KraDocument doc = file.Document;
			KraCompositor comp = new KraCompositor(file) { Parallel = file.Parallel, SkipBackground = true };
			List<ArtAnimation> result = new List<ArtAnimation>();
			if (doc.Scenes.Count > 0)
			{
				foreach (KraScene s in doc.Scenes)
				{
					KraNode only = null;
					foreach (KraNode n in doc.Root.Children)
						if (string.Equals(ArtAnimationNames.GameName(n.Name), ArtAnimationNames.GameName(s.Name), StringComparison.Ordinal))
							only = n;
					Func<KraNode, bool> include = null;
					if (only != null)
						include = n => n == only;
					int length = Math.Max(1, s.Length);
					ArtAnimation a = Make(file, comp, s.Name, s.Start, s.Start + length - 1, include);
					a.Scene = s.Name;
					result.Add(a);
					notes.Add(ArtCode.SceneUsed, file.Name, "", "scene", s.Name, "animation", a.Name, "first", s.Start, "last", s.Start + length - 1);
					if (only != null)
						notes.Add(ArtCode.SceneLayer, file.Name, only.Path, "scene", s.Name);
				}
			}
			else
			{
				string stem = Path.GetFileNameWithoutExtension(file.Path);
				int start = doc.RangeStart, end = doc.IsAnimated ? doc.RangeEnd : doc.RangeStart;
				result.Add(Make(file, comp, stem, start, end, null));
			}
			notes.AddRange(doc.Notes.All);
			notes.AddRange(comp.Notes.All);
			return result;
		}

		/// <summary>Renders frames start to end (inclusive) of a file into one animation, drawing each distinct picture once.</summary>
		static ArtAnimation Make(KraFile file, KraCompositor comp, string artistName, int start, int end, Func<KraNode, bool> include)
		{
			KraDocument doc = file.Document;
			ArtAnimation a = ArtAnimationNames.Named(artistName);
			a.Source = file.Path;
			a.Fps = doc.FramesPerSecond;
			a.CanvasWidth = doc.Width;
			a.CanvasHeight = doc.Height;
			Dictionary<string, ArtImage> drawn = new Dictionary<string, ArtImage>();
			for (int t = start; t <= end; t++)
			{
				string key = comp.FrameKey(t, include);
				ArtImage img;
				if (!drawn.TryGetValue(key, out img))
				{
					img = comp.Render(t, include);
					drawn[key] = img;
				}
				a.Add(img, t);
			}
			return a;
		}
	}
}
