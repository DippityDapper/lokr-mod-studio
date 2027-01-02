using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One step of a tutorial: its id (kept when steps are added around it, so progress survives), its title and text (keys of the language files, the text's placeholders filled with the words' texts, button names among them), the part of the screen it points at (an anchor id, UiAnchors), how it is done (an event, with details it must have; none: the modder reads it and presses Next), whether Show me does it for them (typing the text of a key into a field), and where the part is when it isn't on screen.</summary>
	public sealed class TutorialStep
	{
		/// <summary>Its id, unique in its tutorial.</summary>
		public string Id;

		/// <summary>The key of its title.</summary>
		public string Title;

		/// <summary>The key of its text.</summary>
		public string Text;

		/// <summary>Its text's placeholders: name to the key whose text fills it (shown in bold).</summary>
		public Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The anchor it points at, or null.</summary>
		public string Anchor;

		/// <summary>The event that does it, or null for a step read and passed with Next.</summary>
		public string DoneEvent;

		/// <summary>The details that event must have, name to value.</summary>
		public Dictionary<string, string> DoneWith = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>Whether Show me does it.</summary>
		public bool ShowMe;

		/// <summary>The key of the text Show me types into its anchor's field, or null.</summary>
		public string Type;

		/// <summary>The key of what to do when its anchor isn't on screen, or null for the usual words.</summary>
		public string Where;

		/// <summary>The parts to frame (and Show me to act on) when its anchor isn't on screen, the first of them on screen (such as the Mods page's first Open, else its New mod, for a step on a mod's page); empty for none.</summary>
		public List<string> WhereAnchors = new List<string>();

		/// <summary>Parts the card keeps clear of besides its anchor, such as the stage a step plays on.</summary>
		public List<string> Clear = new List<string>();

		/// <summary>A folder or file of example art in Mod Studio's folder (docs/tutorials/art/arcane-bolt, docs/tutorials/art/proto-blade.aseprite) the step offers to copy into the open mod's source folder: its card shows where it is on this computer, with Copy and Show the folder (TutorialFiles); null for none.</summary>
		public string Copy;

		/// <summary>Whether it is done by an event (else read and passed with Next).</summary>
		public bool ByEvent => !string.IsNullOrEmpty(DoneEvent);

		/// <summary>Whether an event does it: its id, and each detail it must have.</summary>
		public bool DoneBy(StudioEvent raised)
		{
			if (!ByEvent || raised == null || raised.Id != DoneEvent)
			{
				return false;
			}
			return DoneWith.All(w => raised.Detail(w.Key) == w.Value);
		}

		/// <summary>Every key of the language files it names: its title, text, words, typed text and where.</summary>
		public IEnumerable<string> Keys()
		{
			yield return Title;
			yield return Text;
			foreach (string word in Words.Values)
			{
				yield return word;
			}
			if (Type != null)
			{
				yield return Type;
			}
			if (Where != null)
			{
				yield return Where;
			}
		}
	}

	/// <summary>A tutorial, read from its file (Resources/StudioTutorials/&lt;id&gt;.json): its id, the group of the Tutorials menu it is in and its place there, its title and summary (keys of the language files), the written version's path (in Mod Studio's folder, for reading outside the program), the tutorial to offer next and its steps. Docs: docs/tutorials/README.md.</summary>
	public sealed class Tutorial
	{
		/// <summary>Its id: its file's name.</summary>
		public string Id;

		/// <summary>The group it is listed in (TutorialLibrary.Groups).</summary>
		public string Group;

		/// <summary>Its place in its group, lowest first.</summary>
		public int Order;

		/// <summary>The key of its title.</summary>
		public string Title;

		/// <summary>The key of its summary.</summary>
		public string Summary;

		/// <summary>The written version's path in Mod Studio's folder (docs/tutorials/...).</summary>
		public string Written;

		/// <summary>The id of the tutorial its finished card offers next, or null.</summary>
		public string Next;

		/// <summary>The tutorials it builds on (what they make, a mod or a character, this one uses), by id; its card and the menu offer to start one not finished yet.</summary>
		public List<string> Needs = new List<string>();

		/// <summary>Its steps, in order.</summary>
		public List<TutorialStep> Steps = new List<TutorialStep>();

		/// <summary>The index of a step by its id, or -1.</summary>
		public int IndexOf(string stepId)
		{
			return Steps.FindIndex(s => s.Id == stepId);
		}

		/// <summary>Every key of the language files it names.</summary>
		public IEnumerable<string> Keys()
		{
			yield return Title;
			yield return Summary;
			foreach (string key in Steps.SelectMany(s => s.Keys()))
			{
				yield return key;
			}
		}

		/// <summary>Reads a tutorial file's text (its id the file's name); throws InvalidOperationException saying why when a field it needs is missing or of the wrong kind.</summary>
		public static Tutorial Parse(string id, string json, string source)
		{
			JSONNode parsed;
			try
			{
				parsed = JSONNode.Parse(json ?? "");
			}
			catch (Exception exception)
			{
				throw new InvalidOperationException(source + " isn't JSON: " + exception.Message);
			}
			if (parsed == null || !parsed.IsObject)
			{
				throw new InvalidOperationException(source + " isn't a JSON object");
			}
			Tutorial made = new Tutorial
			{
				Id = id,
				Group = Needed(parsed, "group", source),
				Order = parsed.HasKey("order") ? parsed["order"].AsInt : 0,
				Title = Needed(parsed, "title", source),
				Summary = Needed(parsed, "summary", source),
				Written = Text(parsed["written"]),
				Next = Text(parsed["next"])
			};
			made.Needs = Names(parsed["needs"], source, "needs");
			JSONNode steps = parsed["steps"];
			if (steps == null || !steps.IsArray || steps.Count == 0)
			{
				throw new InvalidOperationException(source + " has no steps");
			}
			foreach (JSONNode step in steps.Children)
			{
				made.Steps.Add(Step(step, source));
			}
			return made;
		}

		private static TutorialStep Step(JSONNode json, string source)
		{
			if (json == null || !json.IsObject)
			{
				throw new InvalidOperationException(source + ": a step isn't an object");
			}
			string id = Needed(json, "id", source);
			string where = source + ", step " + id;
			TutorialStep step = new TutorialStep
			{
				Id = id,
				Title = Needed(json, "title", where),
				Text = Needed(json, "text", where),
				Anchor = Text(json["anchor"]),
				Where = Text(json["where"]),
				Copy = Text(json["copy"])
			};
			step.Words = Table(json["words"], where, "words");
			step.WhereAnchors = Names(json["where_anchors"], where, "where_anchors");
			step.Clear = Names(json["clear"], where, "clear");
			JSONNode done = json["done"];
			if (done != null && !done.IsNull)
			{
				if (!done.IsObject)
				{
					throw new InvalidOperationException(where + ": done isn't an object");
				}
				step.DoneEvent = Needed(done, "event", where);
				step.DoneWith = Table(done["with"], where, "done.with");
			}
			JSONNode show = json["show_me"];
			if (show != null && !show.IsNull)
			{
				if (show.IsObject)
				{
					step.ShowMe = true;
					step.Type = Needed(show, "type", where);
				}
				else if (show.IsBoolean)
				{
					step.ShowMe = show.AsBool;
				}
				else
				{
					throw new InvalidOperationException(where + ": show_me is neither true, false nor {\"type\": key}");
				}
			}
			return step;
		}

		private static string Needed(JSONNode json, string key, string where)
		{
			string value = json.HasKey(key) ? Text(json[key]) : null;
			if (string.IsNullOrWhiteSpace(value))
			{
				throw new InvalidOperationException(where + " has no " + key);
			}
			return value;
		}

		private static string Text(JSONNode node)
		{
			if (node == null || node.IsNull || node.IsObject || node.IsArray)
			{
				return null;
			}
			string value = node.Value;
			return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
		}

		private static Dictionary<string, string> Table(JSONNode json, string where, string what)
		{
			Dictionary<string, string> table = new Dictionary<string, string>(StringComparer.Ordinal);
			if (json == null || json.IsNull)
			{
				return table;
			}
			if (!json.IsObject)
			{
				throw new InvalidOperationException(where + ": " + what + " isn't an object");
			}
			foreach (KeyValuePair<string, JSONNode> entry in json.Linq)
			{
				string value = Text(entry.Value);
				if (value == null)
				{
					throw new InvalidOperationException(where + ": " + what + "." + entry.Key + " isn't a text");
				}
				table[entry.Key] = value;
			}
			return table;
		}

		/// <summary>A list of names (anchors) a step's field gives, empty when it gives none.</summary>
		private static List<string> Names(JSONNode json, string where, string what)
		{
			List<string> names = new List<string>();
			if (json == null || json.IsNull)
			{
				return names;
			}
			if (!json.IsArray)
			{
				throw new InvalidOperationException(where + ": " + what + " isn't a list");
			}
			foreach (JSONNode entry in json.Children)
			{
				string name = Text(entry);
				if (string.IsNullOrEmpty(name))
				{
					throw new InvalidOperationException(where + ": " + what + " holds something that isn't a name");
				}
				names.Add(name);
			}
			return names;
		}
	}

	/// <summary>The tutorials built into the program (Resources/StudioTutorials/*.json, read once), each in one of the Tutorials menu's groups; a file that can't be read is left out with an error logged (the tests fail on one).</summary>
	public static class TutorialLibrary
	{
		/// <summary>The Resources folder of the tutorials.</summary>
		public const string ResourcesFolder = "StudioTutorials";

		/// <summary>The groups of the Tutorials menu, in its order.</summary>
		public static readonly IReadOnlyList<string> Groups = new[] { "getting_started", "characters", "abilities", "effects", "adventures", "testing", "sharing" };

		private static List<Tutorial> all;

		private static List<string> problems;

		/// <summary>Every tutorial, by group then place.</summary>
		public static IReadOnlyList<Tutorial> All
		{
			get
			{
				Ensure();
				return all;
			}
		}

		/// <summary>Why files were left out, one line each (empty when every file was read).</summary>
		public static IReadOnlyList<string> Problems
		{
			get
			{
				Ensure();
				return problems;
			}
		}

		/// <summary>The tutorial of an id, or null.</summary>
		public static Tutorial Find(string id)
		{
			return All.FirstOrDefault(t => t.Id == id);
		}

		/// <summary>The tutorials of a group, by place.</summary>
		public static IReadOnlyList<Tutorial> In(string group)
		{
			return All.Where(t => t.Group == group).ToList();
		}

		/// <summary>Every key of the language files the tutorials name (the text tests take them as used).</summary>
		public static IEnumerable<string> Keys()
		{
			return All.SelectMany(t => t.Keys()).Distinct();
		}

		private static void Ensure()
		{
			if (all != null)
			{
				return;
			}
			all = new List<Tutorial>();
			problems = new List<string>();
			foreach (TextAsset asset in Resources.LoadAll<TextAsset>(ResourcesFolder))
			{
				try
				{
					Tutorial tutorial = Tutorial.Parse(asset.name, asset.text, "Resources/" + ResourcesFolder + "/" + asset.name + ".json");
					if (!Groups.Contains(tutorial.Group))
					{
						throw new InvalidOperationException("Resources/" + ResourcesFolder + "/" + asset.name + ".json: its group " + tutorial.Group + " isn't one of " + string.Join(", ", Groups));
					}
					all.Add(tutorial);
				}
				catch (InvalidOperationException exception)
				{
					problems.Add(exception.Message);
					Debug.LogError("STUDIO_TUTORIALS left out: " + exception.Message);
				}
			}
			all = all.OrderBy(t => Groups.ToList().IndexOf(t.Group)).ThenBy(t => t.Order).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
		}
	}
}
