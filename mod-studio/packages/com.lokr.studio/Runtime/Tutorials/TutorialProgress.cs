using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>How far the modder got in one tutorial: the step they are at (by id), the steps they did, and whether they finished it.</summary>
	public sealed class TutorialRecord
	{
		/// <summary>The id of the step they are at, or null before they start.</summary>
		public string At;

		/// <summary>The ids of the steps they did (by its event, or a step to read passed with Next).</summary>
		public HashSet<string> Done = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The ids of the steps they skipped (a step done by an event passed with Skip this step), not counted as done.</summary>
		public HashSet<string> Skipped = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Whether they reached its end.</summary>
		public bool Finished;

		/// <summary>Whether they started it.</summary>
		public bool Started => At != null || Done.Count > 0 || Skipped.Count > 0 || Finished;
	}

	/// <summary>The tutorials' progress, kept beside the program's settings as studio-tutorials.json ({"active": the tutorial running, "hidden": its card folded, "tutorials": {id: {"at", "done", "skipped", "finished"}}}) so a tutorial goes on where it was left, the next time too; read again when the settings' folder changes (tests and picture runs), a broken file passed over with a warning.</summary>
	public static class TutorialProgress
	{
		/// <summary>The progress file's name, beside StudioSettings.Path.</summary>
		public const string FileName = "studio-tutorials.json";

		private static string readFrom;

		private static Dictionary<string, TutorialRecord> records;

		private static string active;

		private static bool hidden;

		/// <summary>The progress file: beside the program's settings file.</summary>
		public static string Path => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(StudioSettings.Path) ?? "", FileName);

		/// <summary>The id of the tutorial running when the program last saved its progress, or null.</summary>
		public static string Active
		{
			get
			{
				Ensure();
				return active;
			}
		}

		/// <summary>Whether the running tutorial's card was folded away.</summary>
		public static bool Hidden
		{
			get
			{
				Ensure();
				return hidden;
			}
		}

		/// <summary>The progress in a tutorial (an empty record before it starts; changes to it are kept by Save).</summary>
		public static TutorialRecord Of(string id)
		{
			Ensure();
			if (!records.TryGetValue(id ?? "", out TutorialRecord record))
			{
				record = new TutorialRecord();
				records[id ?? ""] = record;
			}
			return record;
		}

		/// <summary>Writes the progress with this tutorial running (null: none) and its card folded or not.</summary>
		public static void Save(string running, bool folded)
		{
			Ensure();
			active = running;
			hidden = folded;
			JSONObject json = new JSONObject();
			if (running != null)
			{
				json["active"] = running;
			}
			json["hidden"] = folded;
			JSONObject tutorials = new JSONObject();
			foreach (KeyValuePair<string, TutorialRecord> entry in records.Where(r => r.Value.Started).OrderBy(r => r.Key, StringComparer.Ordinal))
			{
				JSONObject record = new JSONObject();
				if (entry.Value.At != null)
				{
					record["at"] = entry.Value.At;
				}
				JSONArray done = new JSONArray();
				foreach (string step in entry.Value.Done.OrderBy(s => s, StringComparer.Ordinal))
				{
					done.Add(step);
				}
				record["done"] = done;
				JSONArray skipped = new JSONArray();
				foreach (string step in entry.Value.Skipped.OrderBy(s => s, StringComparer.Ordinal))
				{
					skipped.Add(step);
				}
				record["skipped"] = skipped;
				record["finished"] = entry.Value.Finished;
				tutorials[entry.Key] = record;
			}
			json["tutorials"] = tutorials;
			try
			{
				string folder = System.IO.Path.GetDirectoryName(Path);
				ModChange.Check(new[] { Path }, null, null);
				if (!string.IsNullOrEmpty(folder))
				{
					Directory.CreateDirectory(folder);
				}
				Art.FlipbookWriter.WriteIfChanged(Path, new System.Text.UTF8Encoding(false).GetBytes(json.ToString(2) + "\n"));
				Problem = null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				if (Problem == null)
				{
					Debug.LogWarning("STUDIO_TUTORIALS the progress couldn't be saved in " + Path + ": " + exception.Message);
				}
				Problem = ModChange.Said(exception, null);
			}
		}

		/// <summary>Why the tutorials' progress couldn't be kept the last time (in Mod Studio's words; the Settings dialog says it), or null once it was: the steps done count until the program closes.</summary>
		public static string Problem { get; private set; }

		/// <summary>Forgets what was read, so the file is read again on next use (tests).</summary>
		public static void Forget()
		{
			readFrom = null;
			records = null;
		}

		/// <summary>Adds the step ids a JSON array lists to a set.</summary>
		private static void Steps(JSONNode list, HashSet<string> into)
		{
			if (list == null || !list.IsArray)
			{
				return;
			}
			foreach (JSONNode step in list.Children)
			{
				if (!string.IsNullOrWhiteSpace(step.Value))
				{
					into.Add(step.Value);
				}
			}
		}

		private static void Ensure()
		{
			string file = Path;
			if (records != null && readFrom == file)
			{
				return;
			}
			readFrom = file;
			records = new Dictionary<string, TutorialRecord>(StringComparer.Ordinal);
			active = null;
			hidden = false;
			if (!File.Exists(file))
			{
				return;
			}
			try
			{
				JSONNode json = JSONNode.Parse(File.ReadAllText(file));
				if (json == null || !json.IsObject)
				{
					Debug.LogWarning("STUDIO_TUTORIALS " + file + " isn't a JSON object; starting from none");
					return;
				}
				active = json.HasKey("active") && !string.IsNullOrWhiteSpace(json["active"].Value) ? json["active"].Value : null;
				hidden = json.HasKey("hidden") && json["hidden"].AsBool;
				JSONNode tutorials = json["tutorials"];
				if (tutorials == null || !tutorials.IsObject)
				{
					return;
				}
				foreach (KeyValuePair<string, JSONNode> entry in tutorials.Linq)
				{
					if (entry.Value == null || !entry.Value.IsObject)
					{
						continue;
					}
					TutorialRecord record = new TutorialRecord
					{
						At = entry.Value.HasKey("at") && !string.IsNullOrWhiteSpace(entry.Value["at"].Value) ? entry.Value["at"].Value : null,
						Finished = entry.Value.HasKey("finished") && entry.Value["finished"].AsBool
					};
					Steps(entry.Value["done"], record.Done);
					Steps(entry.Value["skipped"], record.Skipped);
					records[entry.Key] = record;
				}
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_TUTORIALS " + file + " could not be read (" + exception.Message + "); starting from none");
				records = new Dictionary<string, TutorialRecord>(StringComparer.Ordinal);
				active = null;
				hidden = false;
			}
		}
	}
}
