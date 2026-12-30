using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a saved stage setup belongs to, as codes.</summary>
	public static class SetupOwners
	{
		/// <summary>A character on the workbench.</summary>
		public const string Character = "character";

		/// <summary>An ability on the ability screen.</summary>
		public const string Ability = "ability";

		/// <summary>Who tries an ability on the ability screen (TriedBy).</summary>
		public const string TriedBy = "tried_by";
	}

	/// <summary>The stage setups the modder arranged (StageSetup), kept for the user in stage-setups.json beside the program's settings (StudioSettings.Path's folder), never in a mod: a setup is how the modder tries a character or an ability, not part of the mod the game reads or that gets shared. One per character and per ability of a mod folder, by its id, and who tries each ability (TriedBy); read from the file each time (it is small), written at each change, setups of mod folders no longer there left out when it is written; a file that can't be read is set aside as stage-setups.unreadable.json before it is written again.</summary>
	public static class StageSetups
	{
		/// <summary>The file's name beside the settings.</summary>
		public const string FileName = "stage-setups.json";

		/// <summary>The name an unreadable file is set aside under.</summary>
		public const string UnreadableName = "stage-setups.unreadable.json";

		/// <summary>The file: stage-setups.json in the settings file's folder (which tests and picture runs point elsewhere).</summary>
		public static string FilePath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(StudioSettings.Path)) ?? "", FileName);

		/// <summary>The setup saved for a character or an ability (SetupOwners) of a mod folder, by its id, its caster this unit; null when none was saved (or it can't be read).</summary>
		public static StageSetup Load(string owner, string modRoot, string id, string caster)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(id))
			{
				return null;
			}
			JSONNode all = Read(out bool _);
			string key = Key(owner, modRoot, id);
			return all.HasKey(key) ? StageSetup.FromJson(all[key]["setup"], caster) : null;
		}

		/// <summary>Keeps a setup for a character or an ability (SetupOwners) of a mod folder, by its id; false when it couldn't be written (warned in the log).</summary>
		public static bool Save(string owner, string modRoot, string id, StageSetup setup)
		{
			return setup != null && Keep(owner, modRoot, id, "setup", setup.ToJson());
		}

		/// <summary>What is kept under a field of an owner's entry (SetupOwners) for an id of a mod folder, or null when nothing is.</summary>
		public static JSONNode Kept(string owner, string modRoot, string id, string field)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(id))
			{
				return null;
			}
			JSONNode all = Read(out bool _);
			string key = Key(owner, modRoot, id);
			return all.HasKey(key) && all[key].HasKey(field) ? all[key][field] : null;
		}

		/// <summary>Keeps a value under a field of an owner's entry (SetupOwners) for an id of a mod folder; false when it couldn't be written (warned in the log).</summary>
		public static bool Keep(string owner, string modRoot, string id, string field, JSONNode value)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(id) || value == null)
			{
				return false;
			}
			JSONNode all = Read(out bool unreadable);
			JSONObject entry = new JSONObject();
			entry["owner"] = owner;
			entry["mod"] = Full(modRoot);
			entry["id"] = id;
			entry[field] = value;
			all[Key(owner, modRoot, id)] = entry;
			return Write(all, unreadable);
		}

		/// <summary>Forgets the setup of a character or an ability (Reset the stage); false when it couldn't be written.</summary>
		public static bool Forget(string owner, string modRoot, string id)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(id))
			{
				return false;
			}
			JSONNode all = Read(out bool unreadable);
			string key = Key(owner, modRoot, id);
			if (!all.HasKey(key))
			{
				return true;
			}
			all.Remove(key);
			return Write(all, unreadable);
		}

		/// <summary>How many setups the file keeps.</summary>
		public static int Count => Read(out bool _).Count;

		/// <summary>The key a setup is kept under: its owner, its mod folder (full) and its id.</summary>
		public static string Key(string owner, string modRoot, string id)
		{
			return owner + "|" + Full(modRoot) + "|" + id;
		}

		private static string Full(string modRoot)
		{
			return Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar);
		}

		/// <summary>The setups in the file, an empty object when there is none; unreadable says the file is there but couldn't be read (warned in the log).</summary>
		private static JSONNode Read(out bool unreadable)
		{
			unreadable = false;
			string file = FilePath;
			if (!File.Exists(file))
			{
				return new JSONObject();
			}
			try
			{
				JSONNode json = JSONNode.Parse(File.ReadAllText(file));
				JSONNode setups = json != null && json.IsObject ? json["setups"] : null;
				if (setups == null || !setups.IsObject)
				{
					throw new FormatException("it holds no setups");
				}
				return setups;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("Studio stage setups: " + file + " could not be read (" + exception.Message + "); it is set aside as " + UnreadableName + " when a setup is next saved");
				unreadable = true;
				return new JSONObject();
			}
		}

		/// <summary>Writes the setups to the file (those of mod folders no longer there left out), making its folder; an unreadable file there is set aside first.</summary>
		private static bool Write(JSONNode setups, bool unreadable)
		{
			string file = FilePath;
			try
			{
				string folder = Path.GetDirectoryName(file);
				ModChange.Check(new[] { file, file + ".writing" }.Concat(unreadable ? new[] { Path.Combine(folder ?? "", UnreadableName) } : new string[0]), null, null);
				if (!string.IsNullOrEmpty(folder))
				{
					Directory.CreateDirectory(folder);
				}
				if (unreadable && File.Exists(file))
				{
					File.Copy(file, Path.Combine(folder ?? "", UnreadableName), true);
				}
				JSONObject kept = new JSONObject();
				Dictionary<string, bool> there = new Dictionary<string, bool>(StringComparer.Ordinal);
				List<string> keys = new List<string>();
				foreach (string key in setups.Keys)
				{
					keys.Add(key);
				}
				foreach (string key in keys.OrderBy(k => k, StringComparer.Ordinal))
				{
					string mod = setups[key]["mod"].Value;
					if (!there.TryGetValue(mod, out bool exists))
					{
						exists = !string.IsNullOrEmpty(mod) && Directory.Exists(mod);
						there[mod] = exists;
					}
					if (exists)
					{
						kept[key] = setups[key];
					}
				}
				JSONObject json = new JSONObject();
				json["setups"] = kept;
				string written = file + ".writing";
				File.WriteAllText(written, json.ToString(2) + "\n");
				if (File.Exists(file))
				{
					File.Delete(file);
				}
				File.Move(written, file);
				Problem = null;
				return true;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("Studio stage setups: " + file + " could not be written (" + exception.Message + ")");
				Problem = ModChange.Said(exception, null);
				return false;
			}
		}

		/// <summary>Why the stages' setups couldn't be kept the last time (in Mod Studio's words; the Settings dialog says it), or null once they were: the stage plays on as it is set up, but isn't remembered.</summary>
		public static string Problem { get; private set; }
	}
}
