using System;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Share
{
	/// <summary>What Share this mod remembers: each mod's last shared version and zip (source/studio/share.json, which the game never reads and the zip leaves out), the folder zips are saved in (the program's settings, "share.folder"; by default a folder of its own in the user's Documents), and the next version to share after one.</summary>
	public static class ShareNotes
	{
		/// <summary>The settings key of the folder zips are saved in.</summary>
		public const string FolderKey = "share.folder";

		/// <summary>The name of the folder suggested for zips, in the user's Documents.</summary>
		public const string DefaultName = "LoKR Shared Mods";

		/// <summary>A mod's notes file.</summary>
		public static string NotesPath(string modRoot)
		{
			return Path.Combine(modRoot, "source", "studio", "share.json");
		}

		/// <summary>The version a mod was last shared at, or null.</summary>
		public static string LastShared(string modRoot)
		{
			JSONNode notes = Read(modRoot);
			return notes != null && notes.HasKey("version") ? notes["version"].Value : null;
		}

		/// <summary>The zip a mod was last shared as (a full path), or null.</summary>
		public static string LastZip(string modRoot)
		{
			JSONNode notes = Read(modRoot);
			return notes != null && notes.HasKey("zip") ? notes["zip"].Value : null;
		}

		/// <summary>Remembers that a mod was shared at a version as a zip (a note only: a failure to write it is logged).</summary>
		public static void Shared(string modRoot, string version, string zip)
		{
			string path = NotesPath(modRoot);
			try
			{
				JSONObject notes = new JSONObject();
				notes["version"] = version ?? "";
				notes["zip"] = zip ?? "";
				notes["at"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, notes.ToString(2) + "\n");
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE " + path + " couldn't be written: " + exception.Message);
			}
		}

		private static JSONNode Read(string modRoot)
		{
			string path = NotesPath(modRoot);
			try
			{
				return File.Exists(path) ? JSONNode.Parse(File.ReadAllText(path)) : null;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE " + path + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>The version after one: its last number one higher, what follows "-" or "+" left off (1.0.0 to 1.0.1, 2.3 to 2.4, 1.0.0-beta to 1.0.1); 1.0.0 for none, and the version as it is when it ends in no number.</summary>
		public static string Next(string version)
		{
			string plain = (version ?? "").Trim();
			int cut = plain.IndexOfAny(new[] { '-', '+' });
			if (cut >= 0)
			{
				plain = plain.Substring(0, cut);
			}
			if (plain.Length == 0)
			{
				return "1.0.0";
			}
			string[] parts = plain.Split('.');
			if (!int.TryParse(parts[parts.Length - 1], out int last))
			{
				return plain;
			}
			parts[parts.Length - 1] = (last + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
			return string.Join(".", parts);
		}

		/// <summary>The folder zips are saved in: the one chosen last, else LoKR Shared Mods in the user's Documents (else beside the mods folder).</summary>
		public static string Folder(string modRoot)
		{
			JSONNode chosen = StudioSettings.Get(FolderKey);
			if (chosen != null && !string.IsNullOrWhiteSpace(chosen.Value))
			{
				return chosen.Value;
			}
			string documents = null;
			try
			{
				documents = ModsFolders.Here().Documents;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE no Documents folder: " + exception.Message);
			}
			string beside = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
			return Path.Combine(!string.IsNullOrEmpty(documents) ? documents : beside ?? Path.GetTempPath(), DefaultName);
		}

		/// <summary>Remembers the folder zips are saved in.</summary>
		public static void SetFolder(string folder)
		{
			StudioSettings.Set(FolderKey, string.IsNullOrWhiteSpace(folder) ? null : new JSONString(folder.Trim()));
		}

		/// <summary>Why a mod can't be shared now (a sentence), or null: the checks not run to their end, an error left, or warnings not taken (shareAnyway: the modder shares with them).</summary>
		public static string Refusal(ShareReport report, bool shareAnyway)
		{
			if (report == null || !report.Done)
			{
				return StudioText.Get("share.why.not_checked");
			}
			if (report.Errors > 0)
			{
				return StudioText.Plural("share.why.errors", report.Errors);
			}
			if (report.Warnings > 0 && !shareAnyway)
			{
				return StudioText.Plural("share.why.warnings", report.Warnings);
			}
			return null;
		}

		/// <summary>Whether a report's findings are only warnings (some), so "share anyway" is offered.</summary>
		public static bool OnlyWarnings(ShareReport report)
		{
			return report != null && report.Done && report.Errors == 0 && report.Findings.Any();
		}
	}
}
