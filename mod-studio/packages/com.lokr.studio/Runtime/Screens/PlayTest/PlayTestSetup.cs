using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A play test as the modder sets it up, to play now or keep under a name: the encounter, the party (each member's level and the skills picked by hand; levels without one get the game's default) and the seed (null: a new one each time).</summary>
	public sealed class PlayTestSetup
	{
		/// <summary>Its name, when saved.</summary>
		public string Name;

		/// <summary>The encounter's id, or null before one is chosen.</summary>
		public string Encounter;

		/// <summary>The party, in order.</summary>
		public List<PlayTestMember> Party = new List<PlayTestMember>();

		/// <summary>The seed, or null for a new one each time.</summary>
		public int? Seed;

		/// <summary>A copy of it, its members copied too.</summary>
		public PlayTestSetup Copy()
		{
			return new PlayTestSetup { Name = Name, Encounter = Encounter, Party = Party.Select(m => m.Copy()).ToList(), Seed = Seed };
		}

		/// <summary>It as JSON: {"name", "encounter", "party": [members], "seed" (only when kept)}.</summary>
		public JSONObject ToJson()
		{
			JSONObject json = new JSONObject();
			json["name"] = Name ?? "";
			json["encounter"] = Encounter ?? "";
			JSONArray party = new JSONArray();
			foreach (PlayTestMember member in Party)
			{
				party.Add(member.ToJson());
			}
			json["party"] = party;
			if (Seed.HasValue)
			{
				json["seed"] = Seed.Value;
			}
			return json;
		}

		/// <summary>A setup read from JSON as ToJson writes it, or null when it has no name.</summary>
		public static PlayTestSetup FromJson(JSONNode json)
		{
			if (json == null || !json.IsObject)
			{
				return null;
			}
			string name = PlayTestSetups.Tidy(GameState.Text(json["name"]));
			if (name.Length == 0)
			{
				return null;
			}
			PlayTestSetup setup = new PlayTestSetup { Name = name, Encounter = GameState.Text(json["encounter"]), Seed = json.HasKey("seed") ? PlayTestAnswer.SeedOf(json["seed"]) : null };
			JSONNode party = json["party"];
			if (party != null && party.IsArray)
			{
				foreach (JSONNode member in party.Children)
				{
					PlayTestMember read = PlayTestMember.FromJson(member);
					if (read != null)
					{
						setup.Party.Add(read);
					}
				}
			}
			return setup;
		}
	}

	/// <summary>Why a setup's name can't be used, as codes.</summary>
	public static class PlayTestNameProblems
	{
		/// <summary>No name (only spaces).</summary>
		public const string Empty = "empty";

		/// <summary>Another saved setup has it (case aside).</summary>
		public const string Taken = "taken";

		/// <summary>No saved setup has the name to change.</summary>
		public const string Missing = "missing";
	}

	/// <summary>The play test setups the modder saved: kept for the user in playtests.json beside the program's settings (StudioSettings.Path's folder), not in a mods folder, since a setup is how the modder tests (it often mixes the game's heroes with several mods' characters) and not part of any mod the game reads or that gets shared; listed by name, names unique (case aside). Read from the file each time (it is small), written at each change; a file that can't be read is set aside as playtests.unreadable.json before it is written again.</summary>
	public static class PlayTestSetups
	{
		/// <summary>The file's name beside the settings.</summary>
		public const string FileName = "playtests.json";

		/// <summary>The name an unreadable file is set aside under.</summary>
		public const string UnreadableName = "playtests.unreadable.json";

		/// <summary>The file: playtests.json in the settings file's folder (which tests and picture runs point elsewhere).</summary>
		public static string FilePath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(StudioSettings.Path)) ?? "", FileName);

		/// <summary>The setups saved, by name (case aside, in the current culture's order).</summary>
		public static List<PlayTestSetup> All()
		{
			return Read(out bool _).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		/// <summary>The saved setup of a name (case aside), as a copy, or null.</summary>
		public static PlayTestSetup Find(string name)
		{
			string wanted = Tidy(name);
			return Read(out bool _).FirstOrDefault(s => Same(s.Name, wanted))?.Copy();
		}

		/// <summary>Why a name can't be given to a setup (PlayTestNameProblems), except the setup now called except (renaming it), or null when it can.</summary>
		public static string NameProblem(string name, string except = null)
		{
			string wanted = Tidy(name);
			if (wanted.Length == 0)
			{
				return PlayTestNameProblems.Empty;
			}
			return Read(out bool _).Any(s => Same(s.Name, wanted) && !Same(s.Name, Tidy(except))) ? PlayTestNameProblems.Taken : null;
		}

		/// <summary>Saves a setup under its name (tidied), replacing the one of that name (case aside); whether it replaced one. Throws ArgumentException when it has no name, IOException or UnauthorizedAccessException when the file can't be written.</summary>
		public static bool Save(PlayTestSetup setup)
		{
			string name = Tidy(setup?.Name);
			if (name.Length == 0)
			{
				throw new ArgumentException("a setup needs a name");
			}
			List<PlayTestSetup> setups = Read(out bool unreadable);
			int replaced = setups.RemoveAll(s => Same(s.Name, name));
			PlayTestSetup saved = setup.Copy();
			saved.Name = name;
			setups.Add(saved);
			Write(setups, unreadable);
			return replaced > 0;
		}

		/// <summary>Gives a saved setup another name; why not (PlayTestNameProblems), or null when it did. Throws IOException or UnauthorizedAccessException when the file can't be written.</summary>
		public static string Rename(string from, string to)
		{
			string old = Tidy(from);
			string name = Tidy(to);
			List<PlayTestSetup> setups = Read(out bool unreadable);
			PlayTestSetup setup = setups.FirstOrDefault(s => Same(s.Name, old));
			if (setup == null)
			{
				return PlayTestNameProblems.Missing;
			}
			string problem = NameProblem(name, old);
			if (problem != null)
			{
				return problem;
			}
			setup.Name = name;
			Write(setups, unreadable);
			return null;
		}

		/// <summary>Deletes the saved setup of a name (case aside); whether there was one. Throws IOException or UnauthorizedAccessException when the file can't be written.</summary>
		public static bool Delete(string name)
		{
			string wanted = Tidy(name);
			List<PlayTestSetup> setups = Read(out bool unreadable);
			if (setups.RemoveAll(s => Same(s.Name, wanted)) == 0)
			{
				return false;
			}
			Write(setups, unreadable);
			return true;
		}

		/// <summary>A name as kept: trimmed, spaces inside it run together; "" for none.</summary>
		public static string Tidy(string name)
		{
			return string.Join(" ", (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
		}

		/// <summary>Whether two tidied names are the same, case aside.</summary>
		private static bool Same(string a, string b)
		{
			return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);
		}

		/// <summary>The setups in the file (none when there is none); unreadable says the file is there but couldn't be read (warned in the log).</summary>
		private static List<PlayTestSetup> Read(out bool unreadable)
		{
			unreadable = false;
			List<PlayTestSetup> setups = new List<PlayTestSetup>();
			string file = FilePath;
			if (!File.Exists(file))
			{
				return setups;
			}
			try
			{
				JSONNode json = JSONNode.Parse(File.ReadAllText(file));
				JSONNode list = json != null && json.IsObject ? json["setups"] : null;
				if (list == null || !list.IsArray)
				{
					throw new FormatException("it holds no list of setups");
				}
				foreach (JSONNode entry in list.Children)
				{
					PlayTestSetup setup = PlayTestSetup.FromJson(entry);
					if (setup != null && !setups.Any(s => Same(s.Name, setup.Name)))
					{
						setups.Add(setup);
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("Studio play tests: " + file + " could not be read (" + exception.Message + "); it is set aside as " + UnreadableName + " when a setup is next saved");
				unreadable = true;
			}
			return setups;
		}

		/// <summary>Writes the setups to the file, making its folder; an unreadable file there is set aside first. Whole or not at all: refused first (ModChangeBlocked, the file as it was) when the computer won't let Mod Studio write the file or make one beside it.</summary>
		private static void Write(List<PlayTestSetup> setups, bool unreadable)
		{
			string file = FilePath;
			string folder = Path.GetDirectoryName(file);
			ModChange.Check(new[] { file, file + ".writing" }.Concat(unreadable ? new[] { Path.Combine(folder ?? "", UnreadableName) } : new string[0]), null, null);
			if (!string.IsNullOrEmpty(folder))
			{
				Directory.CreateDirectory(folder);
			}
			if (unreadable && File.Exists(file))
			{
				string aside = Path.Combine(folder ?? "", UnreadableName);
				File.Copy(file, aside, true);
			}
			JSONObject json = new JSONObject();
			JSONArray list = new JSONArray();
			foreach (PlayTestSetup setup in setups.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase))
			{
				list.Add(setup.ToJson());
			}
			json["setups"] = list;
			string written = file + ".writing";
			File.WriteAllText(written, json.ToString(2) + "\n");
			if (File.Exists(file))
			{
				File.Delete(file);
			}
			File.Move(written, file);
		}
	}
}
