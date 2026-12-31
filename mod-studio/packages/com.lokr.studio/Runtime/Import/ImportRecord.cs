using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Import
{
	/// <summary>What importing wrote into a mod (source/studio/imports.json, which the game never reads): each file's hash as the import wrote it, each text key's text, where each pack came from and what each of its ids became, so importing a pack again (updated by its author, from where it was or downloaded again elsewhere) writes only what changed in it, under the ids it had, and keeps what was changed in the mod since.</summary>
	public sealed class ImportRecord
	{
		/// <summary>The record's file, relative to the mod.</summary>
		public const string FileName = ModFolders.Source + "/studio/imports.json";

		private readonly string path;

		private readonly JSONObject root;

		private ImportRecord(string path, JSONObject root)
		{
			this.path = path;
			this.root = root;
			foreach (string key in new[] { "files", "text", "from", "ids" })
			{
				if (!root[key].IsObject)
				{
					root[key] = new JSONObject();
				}
			}
		}

		/// <summary>A mod's record (empty when it has none yet).</summary>
		public static ImportRecord Of(string modRoot)
		{
			string file = Path.Combine(modRoot ?? "", FileName);
			JSONNode read = null;
			try
			{
				read = File.Exists(file) ? CharacterJson.Read(File.ReadAllText(file)) : null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				read = null;
			}
			return new ImportRecord(file, !CharacterJson.Missing(read) && read.IsObject ? (JSONObject)read : new JSONObject());
		}

		/// <summary>The files importing wrote (relative to the mod).</summary>
		public IEnumerable<string> Files => root["files"].Linq.Select(p => p.Key);

		/// <summary>The pack folders importing came from.</summary>
		public IEnumerable<string> Sources => root["from"].Linq.Select(p => p.Key);

		/// <summary>Whether importing wrote this file and it holds what it wrote.</summary>
		public bool Left(string file, byte[] now)
		{
			return now != null && root["files"].HasKey(file) && root["files"][file].Value == Hash(now);
		}

		/// <summary>Whether importing wrote this file.</summary>
		public bool Wrote(string file)
		{
			return root["files"].HasKey(file);
		}

		/// <summary>Notes that importing wrote a file with these bytes.</summary>
		public void Note(string file, byte[] bytes)
		{
			root["files"][file] = Hash(bytes);
		}

		/// <summary>The text importing last set for a key in a language, or null.</summary>
		public string Text(string language, string key)
		{
			return root["text"].HasKey(language) && root["text"][language].HasKey(key) ? root["text"][language][key].Value : null;
		}

		/// <summary>Notes the text importing set for a key.</summary>
		public void SetText(string language, string key, string text)
		{
			if (!root["text"][language].IsObject)
			{
				root["text"][language] = new JSONObject();
			}
			root["text"][language][key] = text;
		}

		/// <summary>Notes where a pack came from (its folder), with when it was imported.</summary>
		public void From(string folder)
		{
			root["from"][folder] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>When a pack (its folder) was last imported, as the record notes it (sortable), or null.</summary>
		public string When(string folder)
		{
			return root["from"].HasKey(folder) ? root["from"][folder].Value : null;
		}

		/// <summary>What each id a pack (its folder) defined became when it was last imported (itself when it wasn't renamed); empty when the record has none for it.</summary>
		public Dictionary<string, string> Ids(string folder)
		{
			Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
			if (folder != null && root["ids"].HasKey(folder))
			{
				foreach (KeyValuePair<string, JSONNode> pair in root["ids"][folder].Linq)
				{
					ids[pair.Key] = pair.Value.Value;
				}
			}
			return ids;
		}

		/// <summary>Notes what each id a pack (its folder) defined became in this import.</summary>
		public void SetIds(string folder, IEnumerable<KeyValuePair<string, string>> ids)
		{
			JSONObject made = new JSONObject();
			foreach (KeyValuePair<string, string> pair in ids.OrderBy(p => p.Key, StringComparer.Ordinal))
			{
				made[pair.Key] = pair.Value;
			}
			root["ids"][folder] = made;
		}

		/// <summary>Writes the record, its files sorted.</summary>
		public void Save()
		{
			JSONObject sorted = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> pair in root["files"].Linq.OrderBy(p => p.Key, StringComparer.Ordinal).ToList())
			{
				sorted[pair.Key] = pair.Value;
			}
			root["files"] = sorted;
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, CharacterJson.Write(root));
		}

		/// <summary>A file's hash, as the record keeps it.</summary>
		public static string Hash(byte[] bytes)
		{
			using (SHA1 sha = SHA1.Create())
			{
				return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
			}
		}
	}
}
