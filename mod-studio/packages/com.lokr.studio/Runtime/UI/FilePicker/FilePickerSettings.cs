using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What the file picker remembers, kept in studio-settings.json under "filePicker": the last folder of each use, the folders picked from lately, whether hidden files show, and whether the system's own picker is used (on by default where there is one).</summary>
	public static class FilePickerSettings
	{
		/// <summary>The settings file's key the picker keeps its settings under.</summary>
		public const string Key = "filePicker";

		/// <summary>The most folders remembered as picked from lately.</summary>
		public const int RecentKept = 8;

		/// <summary>The last folder a use's picker showed or picked from, or null.</summary>
		public static string LastFolder(string use)
		{
			JSONNode last = Section()["last"];
			string folder = last != null && last.IsObject && last.HasKey(use) ? last[use].Value : null;
			return string.IsNullOrWhiteSpace(folder) ? null : folder;
		}

		/// <summary>The folders picked from lately, the latest first.</summary>
		public static List<string> Recent
		{
			get
			{
				JSONNode recent = Section()["recent"];
				return recent != null && recent.IsArray ? recent.Children.Select(n => n.Value).Where(f => !string.IsNullOrWhiteSpace(f)).ToList() : new List<string>();
			}
		}

		/// <summary>Whether hidden files and folders show in the picker (off unless chosen).</summary>
		public static bool ShowHidden
		{
			get
			{
				JSONNode section = Section();
				return section.HasKey("showHidden") && section["showHidden"].AsBool;
			}
			set
			{
				JSONNode section = Section();
				section["showHidden"] = value;
				StudioSettings.Set(Key, section);
			}
		}

		/// <summary>Whether the system's own file picker is used where there is one: on unless turned off in Settings.</summary>
		public static bool UseSystemPicker
		{
			get
			{
				JSONNode section = Section();
				return !section.HasKey("system") || section["system"].AsBool;
			}
			set
			{
				JSONNode section = Section();
				section["system"] = value;
				StudioSettings.Set(Key, section);
			}
		}

		/// <summary>Remembers a pick: the folder it was made in (the path itself for a folder) as the use's last folder and the latest of the folders picked from.</summary>
		public static void Picked(string use, string path, bool folder)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}
			string where = folder ? FilePaths.Full(path) : Path.GetDirectoryName(FilePaths.Full(path));
			if (string.IsNullOrEmpty(where))
			{
				return;
			}
			JSONNode section = Section();
			JSONNode last = section.HasKey("last") && section["last"].IsObject ? section["last"] : new JSONObject();
			last[use] = where;
			section["last"] = last;
			JSONArray recent = new JSONArray();
			recent.Add(where);
			foreach (string before in Recent.Where(f => !FilePaths.Same(f, where)).Take(RecentKept - 1))
			{
				recent.Add(before);
			}
			section["recent"] = recent;
			StudioSettings.Set(Key, section);
		}

		/// <summary>Remembers the folder a use's picker showed last, without counting it as picked from.</summary>
		public static void Showed(string use, string folder)
		{
			if (string.IsNullOrWhiteSpace(folder))
			{
				return;
			}
			JSONNode section = Section();
			JSONNode last = section.HasKey("last") && section["last"].IsObject ? section["last"] : new JSONObject();
			last[use] = FilePaths.Full(folder);
			section["last"] = last;
			StudioSettings.Set(Key, section);
		}

		/// <summary>The picker's settings as kept (a copy), an empty object when there are none.</summary>
		private static JSONNode Section()
		{
			JSONNode kept = StudioSettings.Get(Key);
			return kept != null && kept.IsObject ? kept.Clone() : new JSONObject();
		}
	}
}
