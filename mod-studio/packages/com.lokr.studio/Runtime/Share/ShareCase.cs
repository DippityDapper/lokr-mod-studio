using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Share
{
	/// <summary>The case warnings of Share this mod (a mod made on Windows, whose files the system finds whatever their case, can fail on Linux, where it finds only the exact name): two files or folders whose paths differ only by case (one overwrites the other when unzipped on Windows, and on Linux the game may read either), and a name used in the mod's JSON whose case differs from the file or folder on disk: a path (a value with a / or a file's extension, from the mod's folder, the JSON's own or one of the asset folders), or in an asset folder's JSON (a flipbook's flipbook.json, a sound's settings) a folder beside it named by its key or value (an animation's frames).</summary>
	public static class ShareCase
	{
		/// <summary>The code of two paths differing only by case.</summary>
		public const string Clash = "case_clash";

		/// <summary>The code of a name in the JSON whose case differs from the file on disk.</summary>
		public const string NameCase = "case_name";

		/// <summary>The file extensions a text in the JSON is taken as a path for.</summary>
		public static readonly string[] PathExtensions = { ".png", ".jpg", ".jpeg", ".wav", ".ogg", ".json", ".cs", ".dll", ".txt", ".bundle" };

		/// <summary>The folders a mod's assets are read from by name (assets/ and the named ones: art/, sounds/, rig/, ...), whose JSON names folders beside it.</summary>
		public static IEnumerable<string> AssetFolders => new[] { ModFolders.Assets, ModFolders.Particles, ModFolders.Variants }.Concat(ModFolders.Named.Keys);

		/// <summary>The case warnings of a mod's files (each from its folder with / between folders: the files shared), in path order.</summary>
		public static List<ShareFinding> Find(string modRoot, IReadOnlyCollection<string> files)
		{
			List<ShareFinding> found = new List<ShareFinding>();
			HashSet<string> folders = new HashSet<string>(StringComparer.Ordinal);
			foreach (string file in files)
			{
				string folder = Parent(file);
				while (folder.Length > 0 && folders.Add(folder))
				{
					folder = Parent(folder);
				}
			}
			HashSet<string> all = new HashSet<string>(files.Concat(folders), StringComparer.Ordinal);
			Dictionary<string, List<string>> byLower = all.GroupBy(p => p.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.OrderBy(p => p, StringComparer.Ordinal).ToList());
			HashSet<string> clashed = new HashSet<string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, List<string>> group in byLower.OrderBy(g => g.Key.Count(c => c == '/')).ThenBy(g => g.Key, StringComparer.Ordinal))
			{
				if (group.Value.Count < 2 || Ancestors(group.Key).Any(clashed.Contains))
				{
					continue;
				}
				clashed.Add(group.Key);
				found.Add(new ShareFinding
				{
					Level = ShareLevel.Warning,
					Where = ShareWhere.Files,
					Code = Clash,
					Id = group.Value[0],
					Name = group.Value[0],
					Path = Full(modRoot, group.Value[0]),
					Text = StudioText.Get("share.case.clash", ("paths", StudioText.List(group.Value)))
				});
			}
			HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
			foreach (string json in files.Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal))
			{
				foreach (string text in Texts(Full(modRoot, json)))
				{
					string actual = Mismatch(json, text, all, byLower);
					if (actual != null && said.Add(json + "|" + text))
					{
						found.Add(new ShareFinding
						{
							Level = ShareLevel.Warning,
							Where = ShareWhere.Files,
							Code = NameCase,
							Id = json,
							Name = json,
							Path = Full(modRoot, actual),
							Text = StudioText.Get("share.case.name", ("file", json), ("name", text), ("actual", actual))
						});
					}
				}
			}
			return found;
		}

		/// <summary>The path on disk a text of a JSON file names only by another case (null when it names one exactly, or none at all): as a path from the mod's folder, the JSON's folder or an asset folder; else, in an asset folder's JSON, as a folder beside it.</summary>
		public static string Mismatch(string json, string text, HashSet<string> all, Dictionary<string, List<string>> byLower)
		{
			string value = (text ?? "").Trim().Replace('\\', '/');
			if (value.Length < 2 || value.Length > 260 || value.StartsWith("/", StringComparison.Ordinal) || value.Contains(":") || value.Contains("*"))
			{
				return null;
			}
			while (value.StartsWith("./", StringComparison.Ordinal))
			{
				value = value.Substring(2);
			}
			string folder = Parent(json);
			bool pathLike = value.Contains("/") || PathExtensions.Any(e => value.EndsWith(e, StringComparison.OrdinalIgnoreCase));
			List<string> bases = new List<string>();
			if (pathLike)
			{
				bases.Add("");
				bases.Add(folder);
				bases.AddRange(AssetFolders);
			}
			else if (InAssetFolder(json))
			{
				bases.Add(folder);
			}
			else
			{
				return null;
			}
			string differs = null;
			foreach (string start in bases.Distinct())
			{
				string path = start.Length == 0 ? value : start + "/" + value;
				if (all.Contains(path))
				{
					return null;
				}
				if (differs == null && byLower.TryGetValue(path.ToLowerInvariant(), out List<string> same))
				{
					differs = same[0];
				}
			}
			if (differs != null && !pathLike && !Children(folder, all).Contains(differs))
			{
				return null;
			}
			return differs;
		}

		/// <summary>Whether a file is in one of the asset folders (at the mod's root or in a package).</summary>
		private static bool InAssetFolder(string file)
		{
			string[] parts = file.Split('/');
			int start = parts.Length > 2 && string.Equals(parts[0], "packages", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
			return parts.Length > start + 1 && AssetFolders.Any(f => string.Equals(parts[start], f, StringComparison.Ordinal));
		}

		/// <summary>The paths directly in a folder.</summary>
		private static IEnumerable<string> Children(string folder, IEnumerable<string> all)
		{
			return all.Where(p => Parent(p) == folder);
		}

		/// <summary>Every text of a JSON file (its keys and its text values), or none when it can't be read.</summary>
		public static List<string> Texts(string path)
		{
			List<string> texts = new List<string>();
			try
			{
				Walk(JSONNode.Parse(JsonText.StripComments(File.ReadAllText(path))), texts);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.Log("STUDIO_SHARE " + path + " isn't read for the case check: " + exception.Message);
			}
			return texts;
		}

		private static void Walk(JSONNode node, List<string> texts)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> pair in node.Linq)
				{
					texts.Add(pair.Key);
					Walk(pair.Value, texts);
				}
			}
			else if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					Walk(child, texts);
				}
			}
			else if (node.IsString)
			{
				texts.Add(node.Value);
			}
		}

		/// <summary>A path's folder (from the mod's folder), "" at its top.</summary>
		private static string Parent(string path)
		{
			int slash = path.LastIndexOf('/');
			return slash < 0 ? "" : path.Substring(0, slash);
		}

		/// <summary>The folders a lower-case path is in, nearest last.</summary>
		private static IEnumerable<string> Ancestors(string path)
		{
			string folder = Parent(path);
			while (folder.Length > 0)
			{
				yield return folder;
				folder = Parent(folder);
			}
		}

		/// <summary>A path from the mod's folder as a full path.</summary>
		private static string Full(string modRoot, string relative)
		{
			return Path.Combine(modRoot, relative.Replace('/', Path.DirectorySeparatorChar));
		}
	}
}
