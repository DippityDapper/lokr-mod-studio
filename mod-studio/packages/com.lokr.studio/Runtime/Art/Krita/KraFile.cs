using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Xml;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>An opened .kra file: its document read at once, its pixels decoded when asked and kept.</summary>
	public sealed class KraFile : IDisposable
	{
		/// <summary>The file's path.</summary>
		public readonly string Path;
		/// <summary>What the file holds.</summary>
		public readonly KraDocument Document = new KraDocument();
		/// <summary>Decode tiles on several threads.</summary>
		public bool Parallel = true;

		/// <summary>The whole file's bytes, so the file itself is never held open.</summary>
		readonly byte[] bytes;
		/// <summary>The ZIP archive over those bytes.</summary>
		readonly ZipArchive zip;
		/// <summary>Entries by full name.</summary>
		readonly Dictionary<string, ZipArchiveEntry> entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
		/// <summary>The folder inside the ZIP holding layers/, animation/ and so on ("Name/").</summary>
		string root = "";
		/// <summary>Whether each layer's profile is linear, by its file name.</summary>
		readonly Dictionary<string, bool> linearity = new Dictionary<string, bool>(StringComparer.Ordinal);
		/// <summary>Decoded pixel files by name.</summary>
		readonly Dictionary<string, KraPaintDevice> devices = new Dictionary<string, KraPaintDevice>(StringComparer.Ordinal);

		/// <summary>The file's name without its folder, as notes give it.</summary>
		public readonly string Name;

		/// <summary>Opens and reads a .kra file; throws ArtReadException when it isn't a complete Krita file (for example while it is still being saved).</summary>
		public static KraFile Open(string path)
		{
			return new KraFile(path, File.ReadAllBytes(path));
		}

		/// <summary>Reads a .kra file already in memory.</summary>
		public KraFile(string path, byte[] data)
		{
			Path = path;
			Name = System.IO.Path.GetFileName(path);
			bytes = data;
			try
			{
				zip = new ZipArchive(new MemoryStream(bytes, false), ZipArchiveMode.Read);
				foreach (ZipArchiveEntry e in zip.Entries)
					entries[e.FullName] = e;
				byte[] main = ReadEntry("maindoc.xml");
				if (main == null)
					throw new ArtReadException(new ArtNote(ArtCode.KritaNotKrita, Name, ""), null);
				ParseMain(main);
				ParseAnimationIndex();
				ParseStoryboard();
				foreach (KraNode n in Document.AllNodes())
					if (!string.IsNullOrEmpty(n.KeyframesFile))
						ParseKeyframes(n);
			}
			catch (ArtReadException)
			{
				zip?.Dispose();
				throw;
			}
			catch (Exception e)
			{
				zip?.Dispose();
				if (e is InvalidDataException || e is IOException || e is XmlException || e is EndOfStreamException || e is ArgumentException || e is FormatException)
					throw new ArtReadException(new ArtNote(ArtCode.KritaIncomplete, Name, "", "why", e.Message), e);
				throw;
			}
		}

		/// <summary>Frees the archive.</summary>
		public void Dispose()
		{
			zip.Dispose();
		}

		/// <summary>The bytes of an entry by its full name, or null when it is missing.</summary>
		public byte[] ReadEntry(string name)
		{
			ZipArchiveEntry e;
			if (!entries.TryGetValue(name, out e))
				return null;
			lock (zip)
			{
				using (Stream s = e.Open())
				{
					MemoryStream ms = new MemoryStream(e.Length > 0 && e.Length < int.MaxValue ? (int)e.Length : 4096);
					s.CopyTo(ms);
					return ms.ToArray();
				}
			}
		}

		/// <summary>True when the archive has this entry.</summary>
		public bool HasEntry(string name) { return entries.ContainsKey(name); }

		/// <summary>Every entry name, for reports.</summary>
		public IEnumerable<string> EntryNames { get { return entries.Keys; } }

		/// <summary>The full name of a file in the document's layers folder.</summary>
		public string LayerEntry(string file) { return root + "layers/" + file; }

		/// <summary>The decoded pixels of a layer at a keyframe (its own pixel file when frame is null), in sRGB RGBA8, cached.</summary>
		public KraPaintDevice Pixels(KraNode layer, string frame)
		{
			return Pixels(frame ?? layer.FileName, ColorSpaceOf(layer), IsLinear(layer));
		}

		/// <summary>True when a layer's colour profile (its .icc file, else the image's) is linear light.</summary>
		public bool IsLinear(KraNode layer)
		{
			bool linear;
			lock (linearity)
			{
				if (linearity.TryGetValue(layer.FileName, out linear))
					return linear;
			}
			byte[] icc = ReadEntry(LayerEntry(layer.FileName + ".icc")) ?? ReadEntry(root + "annotations/icc");
			linear = ArtColor.IsLinear(icc);
			lock (linearity)
				linearity[layer.FileName] = linear;
			return linear;
		}

		/// <summary>The decoded pixels of a pixel file in the layers folder (a layer's or a keyframe's), cached.</summary>
		public KraPaintDevice Pixels(string file, string colorSpace, bool linear)
		{
			KraPaintDevice dev;
			lock (devices)
				if (devices.TryGetValue(file, out dev))
					return dev;
			byte[] data = ReadEntry(LayerEntry(file));
			byte[] def = ReadEntry(LayerEntry(file + ".defaultpixel"));
			if (data == null)
			{
				dev = new KraPaintDevice();
				if (colorSpace != "ALPHA")
					dev.Problems.Add(new ArtNote(ArtCode.KritaPixelsMissing, "", "", "pixels", file));
				if (def != null)
					dev.DefaultPixel = KraTileReader.ConvertPixel(def, 0, KraTileReader.FormatOf(colorSpace), linear);
			}
			else
				dev = KraTileReader.Read(data, def, colorSpace, linear, Parallel);
			lock (devices)
				devices[file] = dev;
			return dev;
		}

		/// <summary>The colour space a node's pixels are in.</summary>
		public string ColorSpaceOf(KraNode n)
		{
			return string.IsNullOrEmpty(n.ColorSpace) ? Document.ColorSpace : n.ColorSpace;
		}

		/// <summary>Reads maindoc.xml: the image and the layer tree.</summary>
		void ParseMain(byte[] main)
		{
			XmlDocument xml = LoadXml(main);
			XmlElement doc = xml.DocumentElement;
			Document.KritaVersion = Attr(doc, "kritaVersion", "");
			Document.SyntaxVersion = Attr(doc, "syntaxVersion", "");
			XmlElement image = Child(doc, "IMAGE");
			if (image == null)
				throw new ArtReadException(new ArtNote(ArtCode.KritaNoImage, Name, ""), null);
			Document.ImageName = Attr(image, "name", "");
			Document.Width = Int(image, "width", 0);
			Document.Height = Int(image, "height", 0);
			Document.ColorSpace = Attr(image, "colorspacename", "RGBA");
			Document.Profile = Attr(image, "profile", "");
			root = FindRoot(Document.ImageName);
			XmlElement layers = Child(image, "layers");
			if (layers != null)
				ParseLayers(layers, Document.Root);
			XmlElement bg = Child(image, "ProjectionBackgroundColor");
			if (bg != null)
			{
				try
				{
					byte[] raw = Convert.FromBase64String(Attr(bg, "ColorData", ""));
					Document.Background = KraTileReader.ConvertPixel(raw, 0, KraTileReader.FormatOf(Document.ColorSpace), ArtColor.IsLinear(ReadEntry(root + "annotations/icc")));
				}
				catch (FormatException)
				{
				}
			}
			XmlElement anim = Child(image, "animation");
			if (anim != null)
				ReadAnimationSettings(anim);
			if (KraTileReader.FormatOf(Document.ColorSpace) != KraPixelFormat.Bgra8)
				Document.Notes.Add(ArtCode.KritaImageNotRgba8, Name, "", "space", Document.ColorSpace);
		}

		/// <summary>Reads framerate and range from an animation element (maindoc.xml's or animation/index.xml's).</summary>
		void ReadAnimationSettings(XmlElement anim)
		{
			XmlElement fr = Child(anim, "framerate");
			if (fr != null)
				Document.FramesPerSecond = Math.Max(1, Int(fr, "value", Document.FramesPerSecond));
			XmlElement range = Child(anim, "range");
			if (range != null)
			{
				Document.RangeStart = Int(range, "from", Document.RangeStart);
				Document.RangeEnd = Int(range, "to", Document.RangeEnd);
			}
			XmlElement cur = Child(anim, "currentTime");
			if (cur != null)
				Document.CurrentTime = Int(cur, "value", Document.CurrentTime);
		}

		/// <summary>Reads animation/index.xml when present (it repeats maindoc.xml's settings in the files seen).</summary>
		void ParseAnimationIndex()
		{
			byte[] data = ReadEntry(root + "animation/index.xml");
			if (data == null)
				return;
			ReadAnimationSettings(LoadXml(data).DocumentElement);
		}

		/// <summary>Reads storyboard scenes (storyboard/index.xml) when the file has any.</summary>
		void ParseStoryboard()
		{
			byte[] data = ReadEntry(root + "storyboard/index.xml");
			if (data == null)
				return;
			XmlDocument xml = LoadXml(data);
			foreach (XmlElement item in xml.GetElementsByTagName("storyboarditem"))
			{
				KraScene s = new KraScene();
				s.Name = Attr(item, "item-name", Attr(item, "name", ""));
				s.Start = Int(item, "frame", 0);
				int seconds = Int(item, "duration-second", 0);
				int frames = Int(item, "duration-frame", 0);
				s.Length = seconds * Document.FramesPerSecond + frames;
				Document.Scenes.Add(s);
			}
		}

		/// <summary>Reads a node's keyframes file.</summary>
		void ParseKeyframes(KraNode n)
		{
			byte[] data = ReadEntry(LayerEntry(n.KeyframesFile));
			if (data == null)
			{
				Document.Notes.Add(ArtCode.KritaKeyframesFileMissing, Name, n.Path, "keyframes", n.KeyframesFile);
				return;
			}
			XmlDocument xml = LoadXml(data);
			foreach (XmlElement channel in xml.GetElementsByTagName("channel"))
			{
				string name = Attr(channel, "name", "");
				if (name != "content")
				{
					bool any = false;
					foreach (XmlNode k in channel.ChildNodes)
						if (k is XmlElement && k.Name == "keyframe")
							any = true;
					if (any)
						n.OtherChannels.Add(name);
					continue;
				}
				foreach (XmlNode k in channel.ChildNodes)
				{
					XmlElement ke = k as XmlElement;
					if (ke == null || ke.Name != "keyframe")
						continue;
					KraKeyframe kf = new KraKeyframe { Time = Int(ke, "time", 0), Frame = Attr(ke, "frame", "") };
					XmlElement off = Child(ke, "offset");
					if (off != null)
					{
						kf.OffsetX = Int(off, "x", 0);
						kf.OffsetY = Int(off, "y", 0);
					}
					n.Keyframes.Add(kf);
				}
			}
			n.Keyframes.Sort((a, b) => a.Time.CompareTo(b.Time));
		}

		/// <summary>Reads the layers under an element into a parent node, turning Krita's top-first order into bottom-first.</summary>
		void ParseLayers(XmlElement layers, KraNode parent)
		{
			List<KraNode> topFirst = new List<KraNode>();
			foreach (XmlNode x in layers.ChildNodes)
			{
				XmlElement e = x as XmlElement;
				if (e == null)
					continue;
				if (e.Name != "layer" && e.Name != "mask")
					continue;
				KraNode n = ParseNode(e, parent);
				if (n.Kind == KraNodeKind.SelectionMask || n.Kind == KraNodeKind.TransparencyMask || n.Kind == KraNodeKind.OtherMask)
					parent.Masks.Add(n);
				else
					topFirst.Add(n);
			}
			for (int i = topFirst.Count - 1; i >= 0; i--)
				parent.Children.Add(topFirst[i]);
		}

		/// <summary>Reads one layer or mask element (and what it holds).</summary>
		KraNode ParseNode(XmlElement e, KraNode parent)
		{
			KraNode n = new KraNode();
			n.Parent = parent;
			n.Name = Attr(e, "name", "");
			n.NodeType = Attr(e, "nodetype", "");
			n.Kind = KindOf(n.NodeType);
			n.FileName = Attr(e, "filename", "");
			n.Uuid = Attr(e, "uuid", "");
			n.CompositeOp = Attr(e, "compositeop", "normal");
			n.ColorSpace = Attr(e, "colorspacename", "");
			n.X = Int(e, "x", 0);
			n.Y = Int(e, "y", 0);
			n.Visible = Attr(e, "visible", "1") != "0";
			n.Opacity = Math.Max(0, Math.Min(255, Int(e, "opacity", 255)));
			n.PassThrough = Attr(e, "passthrough", "0") == "1";
			n.CloneFromUuid = Attr(e, "clonefromuuid", "");
			n.CloneFrom = Attr(e, "clonefrom", "");
			n.KeyframesFile = Attr(e, "keyframes", "");
			XmlElement inner = Child(e, "layers");
			if (inner != null)
				ParseLayers(inner, n);
			XmlElement masks = Child(e, "masks");
			if (masks != null)
			{
				foreach (XmlNode x in masks.ChildNodes)
				{
					XmlElement m = x as XmlElement;
					if (m != null && m.Name == "mask")
						n.Masks.Add(ParseNode(m, n));
				}
			}
			return n;
		}

		/// <summary>The kind a nodetype attribute names.</summary>
		static KraNodeKind KindOf(string nodeType)
		{
			switch (nodeType)
			{
				case "paintlayer": return KraNodeKind.Paint;
				case "grouplayer": return KraNodeKind.Group;
				case "shapelayer": return KraNodeKind.Vector;
				case "adjustmentlayer": return KraNodeKind.Filter;
				case "generatorlayer": return KraNodeKind.Fill;
				case "clonelayer": return KraNodeKind.Clone;
				case "filelayer": return KraNodeKind.File;
				case "selectionmask": return KraNodeKind.SelectionMask;
				case "transparencymask": return KraNodeKind.TransparencyMask;
				case "filtermask":
				case "transformmask":
				case "colorizemask":
					return KraNodeKind.OtherMask;
				default: return KraNodeKind.Unknown;
			}
		}

		/// <summary>Finds the folder the document's files are in: "ImageName/" when it exists, else whatever folder holds a layers/ folder.</summary>
		string FindRoot(string imageName)
		{
			string guess = imageName + "/";
			foreach (string name in entries.Keys)
				if (name.StartsWith(guess + "layers/", StringComparison.Ordinal))
					return guess;
			foreach (string name in entries.Keys)
			{
				int at = name.IndexOf("/layers/", StringComparison.Ordinal);
				if (at >= 0)
					return name.Substring(0, at + 1);
			}
			return guess;
		}

		/// <summary>Parses XML without fetching its DTD.</summary>
		static XmlDocument LoadXml(byte[] data)
		{
			XmlDocument xml = new XmlDocument();
			XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
			using (XmlReader r = XmlReader.Create(new MemoryStream(data), settings))
				xml.Load(r);
			return xml;
		}

		/// <summary>The first child element with a name, or null.</summary>
		static XmlElement Child(XmlElement e, string name)
		{
			foreach (XmlNode x in e.ChildNodes)
				if (x is XmlElement && x.LocalName == name)
					return (XmlElement)x;
			return null;
		}

		/// <summary>An attribute's value, or a fallback when it is missing.</summary>
		static string Attr(XmlElement e, string name, string fallback)
		{
			return e.HasAttribute(name) ? e.GetAttribute(name) : fallback;
		}

		/// <summary>An integer attribute, or a fallback when it is missing or not a number (decimals are rounded).</summary>
		static int Int(XmlElement e, string name, int fallback)
		{
			if (!e.HasAttribute(name))
				return fallback;
			string s = e.GetAttribute(name);
			int v;
			if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
				return v;
			double d;
			if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
				return (int)Math.Round(d);
			return fallback;
		}
	}
}
