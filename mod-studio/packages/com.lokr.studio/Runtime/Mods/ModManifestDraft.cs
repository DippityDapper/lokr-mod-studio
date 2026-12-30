using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio
{
	/// <summary>A mod another mod needs: its id and the version range it must fit (ModVersions; empty or "*": any version).</summary>
	public sealed class ModNeed
	{
		/// <summary>The mod's id.</summary>
		public string Id;

		/// <summary>The range its version must fit, "" for any.</summary>
		public string Range = "";
	}

	/// <summary>A mod's mod.json as the mod page changes it (B1): its version, the mods it needs with their version ranges ("dependencies": an id, or {"id", "version"}), the mods it loads after ("loadAfter") and the ids it renamed for old saves ("saveRenames": [{"from", "to"}]) and its credits (B10: "author" and its "credits" lines, which the game's credits list first), each typed value checked as the game reads it (ModVersions, ContentFileSystem.ReadManifest) and refused with the reason; its other fields kept as they are, in their order, written back with IronJSON's indented writer as the kit writes it.</summary>
	public sealed class ModManifestDraft
	{
		private static readonly Regex IdForm = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]*$");

		private static readonly Regex ContentId = new Regex("^[A-Za-z0-9_][A-Za-z0-9_.\\-]*$");

		private readonly JSONNode json;

		private ModManifestDraft(JSONNode json)
		{
			this.json = json;
		}

		/// <summary>The mod's own id (mod.json "id").</summary>
		public string Id => json["id"]?.Value ?? "";

		/// <summary>Its version ("" when it names none).</summary>
		public string Version => json.HasKey("version") ? json["version"].Value : "";

		/// <summary>Its name as players read it in the game's Mods menu ("" when it names none: the game shows its id).</summary>
		public string Name => json.HasKey("name") ? json["name"].Value : "";

		/// <summary>The mods it needs, in mod.json's order.</summary>
		public List<ModNeed> Dependencies
		{
			get
			{
				List<ModNeed> needs = new List<ModNeed>();
				if (!json.HasKey("dependencies") || !(json["dependencies"] is JSONArray list))
				{
					return needs;
				}
				foreach (JSONNode entry in list.Children)
				{
					string id = entry is JSONObject ? entry["id"]?.Value : entry?.Value;
					if (string.IsNullOrEmpty(id))
					{
						continue;
					}
					needs.Add(new ModNeed { Id = id, Range = entry is JSONObject && entry.HasKey("version") ? entry["version"].Value ?? "" : "" });
				}
				return needs;
			}
		}

		/// <summary>The mods it loads after when they are there, in order.</summary>
		public List<string> LoadAfter => Strings("loadAfter");

		/// <summary>The ids it renamed for old saves, in order.</summary>
		public List<(string from, string to)> SaveRenames
		{
			get
			{
				List<(string, string)> renames = new List<(string, string)>();
				if (!json.HasKey("saveRenames") || !(json["saveRenames"] is JSONArray list))
				{
					return renames;
				}
				foreach (JSONNode entry in list.Children)
				{
					if (entry is JSONObject)
					{
						renames.Add((entry["from"]?.Value ?? "", entry["to"]?.Value ?? ""));
					}
				}
				return renames;
			}
		}

		/// <summary>The mod.json of a mod folder, or null with why not (no mod.json, or one that isn't a JSON object).</summary>
		public static ModManifestDraft Read(string modRoot, out string problem)
		{
			problem = null;
			string path = Path.Combine(modRoot ?? "", StudioMods.ManifestFile);
			try
			{
				return Parse(File.ReadAllText(path), out problem);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				problem = StudioText.Get("mods.problem.unreadable", ("file", StudioMods.ManifestFile), ("why", exception.Message));
				return null;
			}
		}

		/// <summary>A mod.json's text as a draft, or null with why not.</summary>
		public static ModManifestDraft Parse(string text, out string problem)
		{
			problem = null;
			JSONNode node;
			try
			{
				node = JSONNode.Parse(text ?? "");
			}
			catch (Exception exception)
			{
				problem = StudioText.Get("mods.problem.unreadable", ("file", StudioMods.ManifestFile), ("why", exception.Message));
				return null;
			}
			if (!(node is JSONObject))
			{
				problem = StudioText.Get("mods.problem.unreadable", ("file", StudioMods.ManifestFile), ("why", StudioText.Get("mod.settings.not_object")));
				return null;
			}
			return new ModManifestDraft(node);
		}

		/// <summary>Its text as mod.json holds it: IronJSON's indented writer, a newline at the end.</summary>
		public string Text()
		{
			return json.ToString(2) + "\n";
		}

		/// <summary>Writes it into the mod's mod.json, whole or not at all (ModChange); null when written, else why not as a sentence.</summary>
		public string Save(string modRoot)
		{
			string path = Path.Combine(modRoot, StudioMods.ManifestFile);
			try
			{
				ModChange.Run(new[] { path }, new string[0], modRoot, change => change.Write(path, Text()));
				return null;
			}
			catch (Exception exception) when (exception is ModChangeBlocked || exception is ModChangeFailed || ModChange.IsFileProblem(exception))
			{
				return ModChange.Said(exception, modRoot);
			}
		}

		/// <summary>Why a version can't be a mod's version as the game reads it (numbers joined by dots, what follows "-" or "+" left aside: ModVersions.Parse), as a sentence, or null.</summary>
		public static string VersionProblem(string version)
		{
			string typed = (version ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.version_empty"));
			}
			return ModVersions.Parse(typed) == null ? StudioText.Sentence(StudioText.Get("mod.settings.version_bad", ("typed", typed))) : null;
		}

		/// <summary>Why a range can't be read as the game reads one (comparisons such as ">=1.2 <2", or a version; empty or "*" for any), as a sentence, or null.</summary>
		public static string RangeProblem(string range)
		{
			return ModVersions.IsRange((range ?? "").Trim()) ? null : StudioText.Sentence(StudioText.Get("mod.settings.range_bad", ("typed", (range ?? "").Trim())));
		}

		/// <summary>Why an id can't name another mod here (its form, the mod itself, the base game's), as a sentence, or null.</summary>
		public string ModIdProblem(string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_empty"));
			}
			if (!IdForm.IsMatch(typed))
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_form", ("typed", typed)));
			}
			if (typed == Id)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_self"));
			}
			if (typed == ModPack.CoreId)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_core", ("core", ModPack.CoreId)));
			}
			return null;
		}

		/// <summary>Sets its version (trimmed); null when taken, else why not.</summary>
		public string SetVersion(string version)
		{
			string problem = VersionProblem(version);
			if (problem != null)
			{
				return problem;
			}
			json["version"] = version.Trim();
			return null;
		}

		/// <summary>Sets its name (trimmed; its id never changes); null when taken, else why not (empty).</summary>
		public string SetName(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("mod.settings.name_empty");
			}
			json["name"] = name.Trim();
			return null;
		}

		/// <summary>Whether all its pictures are drawn with sharp pixels unless a picture's own file says ("filter": "point", content API 3.26, Effects.SharpPixels).</summary>
		public bool Sharp => json.HasKey(Effects.SharpPixels.Key) && json[Effects.SharpPixels.Key].Value == ModPictureFilter.Point;

		/// <summary>Draws all its pictures with sharp pixels ("filter": "point", its "gameApi" raised to 3.26 when older: NeedApi) or as the game draws its own ("filter" taken out); always taken.</summary>
		public string SetSharp(bool sharp)
		{
			if (sharp)
			{
				json[Effects.SharpPixels.Key] = ModPictureFilter.Point;
				NeedApi(Effects.SharpPixels.SinceMajor, Effects.SharpPixels.SinceMinor);
			}
			else
			{
				json.Remove(Effects.SharpPixels.Key);
			}
			return null;
		}

		/// <summary>The content API version it was made for ("gameApi"; "" when it names none).</summary>
		public string GameApi => json.HasKey("gameApi") ? json["gameApi"].Value : "";

		/// <summary>Raises its "gameApi" to a content API version a setting it now has needs, when it names an older one, none or one that isn't a version (an older game would refuse the setting; with it raised, the game says the mod needs a newer game); whether it changed.</summary>
		public bool NeedApi(int major, int minor)
		{
			if (ContentApiVersion.TryParse(GameApi, out int named, out int namedMinor) && (named > major || named == major && namedMinor >= minor))
			{
				return false;
			}
			json["gameApi"] = major + "." + minor;
			return true;
		}

		/// <summary>Who made it, as the game's credits say it ("author"; "" when it names no one).</summary>
		public string Author => json.HasKey("author") ? json["author"].Value : "";

		/// <summary>Its lines in the game's credits, under its own name ("credits"), in order.</summary>
		public List<string> CreditLines => Strings("credits");

		/// <summary>Sets who made it (trimmed; empty takes "author" out); always taken.</summary>
		public string SetAuthor(string author)
		{
			if (string.IsNullOrWhiteSpace(author))
			{
				json.Remove("author");
				return null;
			}
			json["author"] = author.Trim();
			return null;
		}

		/// <summary>Sets its credits lines (each trimmed, empty ones left out; none takes "credits" out); always taken.</summary>
		public string SetCreditLines(IEnumerable<string> lines)
		{
			List<string> kept = (lines ?? Enumerable.Empty<string>()).Select(l => (l ?? "").Trim()).Where(l => l.Length > 0).ToList();
			if (kept.Count == 0)
			{
				json.Remove("credits");
				return null;
			}
			JSONArray list = new JSONArray();
			foreach (string line in kept)
			{
				list.Add(line);
			}
			json["credits"] = list;
			return null;
		}

		/// <summary>Adds a mod it needs (any version, or a range); null when taken, else why not (an id it can't name, one it needs already, a range the game can't read).</summary>
		public string AddDependency(string id, string range = "")
		{
			string problem = ModIdProblem(id) ?? RangeProblem(range);
			if (problem != null)
			{
				return problem;
			}
			List<ModNeed> needs = Dependencies;
			if (needs.Any(n => n.Id == id.Trim()))
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_needed", ("id", id.Trim())));
			}
			needs.Add(new ModNeed { Id = id.Trim(), Range = (range ?? "").Trim() });
			WriteNeeds(needs);
			return null;
		}

		/// <summary>Sets the version range a mod it needs must fit (empty or "*": any); null when taken, else why not.</summary>
		public string SetRange(string id, string range)
		{
			string problem = RangeProblem(range);
			if (problem != null)
			{
				return problem;
			}
			List<ModNeed> needs = Dependencies;
			ModNeed need = needs.FirstOrDefault(n => n.Id == id);
			if (need == null)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_not_needed", ("id", id)));
			}
			need.Range = (range ?? "").Trim();
			WriteNeeds(needs);
			return null;
		}

		/// <summary>Takes a mod out of those it needs.</summary>
		public void RemoveDependency(string id)
		{
			WriteNeeds(Dependencies.Where(n => n.Id != id).ToList());
		}

		/// <summary>Adds a mod it loads after; null when taken, else why not.</summary>
		public string AddLoadAfter(string id)
		{
			string problem = ModIdProblem(id);
			if (problem != null)
			{
				return problem;
			}
			List<string> after = LoadAfter;
			if (after.Contains(id.Trim()))
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.id_after", ("id", id.Trim())));
			}
			after.Add(id.Trim());
			WriteStrings("loadAfter", after);
			return null;
		}

		/// <summary>Takes a mod out of those it loads after.</summary>
		public void RemoveLoadAfter(string id)
		{
			WriteStrings("loadAfter", LoadAfter.Where(a => a != id).ToList());
		}

		/// <summary>Why a content id can't be a rename's old or new id (empty, spaces or other letters ids never have), as a sentence, or null.</summary>
		public static string ContentIdProblem(string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.rename_empty"));
			}
			return ContentId.IsMatch(typed) ? null : StudioText.Sentence(StudioText.Get("mod.settings.rename_form", ("typed", typed)));
		}

		/// <summary>Adds an id renamed for old saves (from the old id to the new); null when taken, else why not (an id ids can't be, the same id twice, an old id renamed already).</summary>
		public string AddRename(string from, string to)
		{
			string problem = ContentIdProblem(from) ?? ContentIdProblem(to);
			if (problem != null)
			{
				return problem;
			}
			string old = from.Trim();
			string now = to.Trim();
			if (old == now)
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.rename_same", ("id", old)));
			}
			List<(string from, string to)> renames = SaveRenames;
			if (renames.Any(r => r.from == old))
			{
				return StudioText.Sentence(StudioText.Get("mod.settings.rename_twice", ("id", old)));
			}
			renames.Add((old, now));
			WriteRenames(renames);
			return null;
		}

		/// <summary>Takes out the rename of an old id.</summary>
		public void RemoveRename(string from)
		{
			WriteRenames(SaveRenames.Where(r => r.from != from).ToList());
		}

		private List<string> Strings(string key)
		{
			List<string> values = new List<string>();
			if (json.HasKey(key) && json[key] is JSONArray list)
			{
				values.AddRange(list.Children.Select(c => c?.Value).Where(v => !string.IsNullOrEmpty(v)));
			}
			return values;
		}

		private void WriteNeeds(List<ModNeed> needs)
		{
			JSONArray list = new JSONArray();
			foreach (ModNeed need in needs)
			{
				if (string.IsNullOrWhiteSpace(need.Range) || need.Range.Trim() == "*")
				{
					list.Add(need.Id);
					continue;
				}
				JSONObject entry = new JSONObject();
				entry["id"] = need.Id;
				entry["version"] = need.Range;
				list.Add(entry);
			}
			Put("dependencies", list);
		}

		private void WriteStrings(string key, List<string> values)
		{
			JSONArray list = new JSONArray();
			foreach (string value in values)
			{
				list.Add(value);
			}
			Put(key, list);
		}

		private void WriteRenames(List<(string from, string to)> renames)
		{
			JSONArray list = new JSONArray();
			foreach ((string from, string to) in renames)
			{
				JSONObject entry = new JSONObject();
				entry["from"] = from;
				entry["to"] = to;
				list.Add(entry);
			}
			Put("saveRenames", list);
		}

		/// <summary>Sets a list in its place (at the end when new), or takes the key away when the list is empty.</summary>
		private void Put(string key, JSONArray list)
		{
			if (list.Count == 0)
			{
				json.Remove(key);
				return;
			}
			json[key] = list;
		}
	}
}
