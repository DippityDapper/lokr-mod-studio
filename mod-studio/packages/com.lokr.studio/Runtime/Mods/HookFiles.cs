using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Hooks;

namespace Lokr.Studio
{
	/// <summary>The kinds of things a mod adds to the game from its ui/*.json files (docs/modding/hooks.md), each the entries of one of a file's fields: settings in the options window's Mods tab, menu buttons, HUD lines (indicators), tooltip lines, hero panels, and (E5) commands, panels (a panel of the mod's, or its sections in another's: the developer menu's, game.dev) and keys.</summary>
	public static class HookKinds
	{
		/// <summary>A setting in the options window's Mods tab ("settings").</summary>
		public const string Setting = "setting";

		/// <summary>A menu button: the title screen's, the pause menu's, the atlas's or the map's bar ("buttons").</summary>
		public const string Button = "button";

		/// <summary>A line of words on a screen's HUD ("indicators").</summary>
		public const string Indicator = "indicator";

		/// <summary>A line at the end of abilities' or units' tooltips ("tooltips").</summary>
		public const string Tooltip = "tooltip";

		/// <summary>A tab on the hero details opening a window of lines and buttons ("heroPanels").</summary>
		public const string HeroPanel = "heroPanel";

		/// <summary>A command: words, where it applies, the save tag, the cheat flag, parameters and what it runs ("commands").</summary>
		public const string Command = "command";

		/// <summary>A panel of commands, or the mod's sections in another's panel, as the developer menu's ("panels").</summary>
		public const string Panel = "panel";

		/// <summary>A key opening a panel or running a command, rebindable in the Mods tab ("keys").</summary>
		public const string Key = "key";

		/// <summary>The developer menu's panel, the panel a mod's sections go in most often.</summary>
		public const string DevMenu = "game.dev";

		/// <summary>Every kind a file declares, in the order the game reads them.</summary>
		public static readonly string[] All = { Setting, Button, Indicator, Tooltip, HeroPanel, Command, Panel, Key };

		/// <summary>The file field holding a kind's entries.</summary>
		public static string FieldOf(string kind)
		{
			switch (kind)
			{
				case Setting:
					return "settings";
				case Button:
					return "buttons";
				case Indicator:
					return "indicators";
				case Tooltip:
					return "tooltips";
				case HeroPanel:
					return "heroPanels";
				case Command:
					return "commands";
				case Panel:
					return "panels";
				case Key:
					return "keys";
				default:
					return null;
			}
		}

		/// <summary>The kind a file field holds, or null for a field the game doesn't read.</summary>
		public static string KindOf(string field)
		{
			return All.FirstOrDefault(k => FieldOf(k) == field);
		}
	}

	/// <summary>One thing a mod's UI file adds to the game: the file (its path in the mod), the field and its place in it (as the game names it in a problem: "ui/hooks.json buttons[1]"), and its JSON (an object, or whatever the file holds there).</summary>
	public sealed class HookEntry
	{
		/// <summary>The file's path in the mod's folder ('/' between folders).</summary>
		public string File { get; internal set; }

		/// <summary>The field of the file it is in ("buttons", ...).</summary>
		public string Field { get; internal set; }

		/// <summary>Its place in that field, from 0.</summary>
		public int Index { get; internal set; }

		/// <summary>Its JSON as the file has it.</summary>
		public JSONNode Json { get; internal set; }

		/// <summary>Its kind (HookKinds).</summary>
		public string Kind => HookKinds.KindOf(Field);

		/// <summary>Where it is as the game's problems name it: "ui/hooks.json buttons[1]".</summary>
		public string Where => File + " " + Field + "[" + Index + "]";

		/// <summary>What names it in the file: a setting's or a key's key, sections' the panel they go in, else its id ("" when it has none).</summary>
		public string Name => Kind == HookKinds.Setting || Kind == HookKinds.Key ? Text("key") : Kind == HookKinds.Panel && Text("id").Length == 0 ? Text("panel") : Text("id");

		/// <summary>Whether it is sections a mod adds to another's panel (a "panels" entry naming "panel", as the developer menu's).</summary>
		public bool IntoPanel => Kind == HookKinds.Panel && Text("panel").Length > 0;

		/// <summary>Its id as the game names it: its mod's id in front unless it has a dot (a key's mod.key; sections' the panel they go in).</summary>
		public string GameId(string modId)
		{
			string name = Name;
			return IntoPanel || name.Contains(".") ? name : modId + "." + name;
		}

		/// <summary>A field of its JSON as text ("" when it has none).</summary>
		public string Text(string field)
		{
			return Json != null && Json.IsObject && Json.HasKey(field) ? Json[field].Value : "";
		}

		/// <summary>A field of its JSON as a list of words (one word alone is a list of one; none when it has none).</summary>
		public List<string> Words(string field)
		{
			JSONNode given = Json != null && Json.IsObject && Json.HasKey(field) ? Json[field] : null;
			if (given == null || given.IsNull)
			{
				return new List<string>();
			}
			return given.IsArray ? given.Children.Select(c => c.Value).Where(v => v.Length > 0).ToList() : given.Value.Length > 0 ? new List<string> { given.Value } : new List<string>();
		}
	}

	/// <summary>A mod's UI file as read from disk: its path in the mod, the JSON (null when it doesn't read) and why it doesn't.</summary>
	public sealed class HookFile
	{
		/// <summary>The file's path in the mod's folder ('/' between folders).</summary>
		public string Path { get; internal set; }

		/// <summary>Its full path.</summary>
		public string Full { get; internal set; }

		/// <summary>Its text as read.</summary>
		public string Text { get; internal set; }

		/// <summary>Its JSON, or null when it doesn't read as JSON.</summary>
		public JSONNode Root { get; internal set; }
	}

	/// <summary>A mod's ui/*.json files (at its root and in its packages) as the Hooks page edits them (B10): every thing they add to the game (HookEntry), checked as the game reads them (ModUIFiles.Check: each problem on its entry, or on its file) and by the program's own warnings (a visibleWhen or a toggle action naming no toggle, a {key} naming no setting, an icon or folder that isn't in the mod); an addition goes into ui/hooks.json (made when missing), a change is written at once unless it gives its entry a new problem as the game reads it (refused with that problem, nothing written), and a whole entry can be typed as JSON. Files are written with IronJSON's indented writer, as mod.json is (ModChange: whole or not at all).</summary>
	public sealed class HookFiles
	{
		/// <summary>The file the page adds new things to.</summary>
		public const string DefaultFile = ModFolders.Ui + "/hooks.json";

		private static readonly Regex Filled = new Regex(@"\{([A-Za-z0-9_\-]+)\}");

		private static readonly Regex KeyForm = new Regex("^[A-Za-z0-9_]+$");

		private HookFiles(string modRoot, string modId)
		{
			ModRoot = modRoot;
			ModId = modId;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The mod's id (problems and ids are its).</summary>
		public string ModId { get; }

		/// <summary>The UI files, in the order the game reads them.</summary>
		public List<HookFile> Files { get; } = new List<HookFile>();

		/// <summary>Everything the files add, file by file, field by field in the game's order.</summary>
		public List<HookEntry> Entries { get; } = new List<HookEntry>();

		/// <summary>The game's problems with the files as they are (each as the game words it after the mod's id).</summary>
		public List<string> Problems { get; } = new List<string>();

		/// <summary>Reads a mod's UI files (its id from its mod.json, the folder's name when it has none).</summary>
		public static HookFiles Read(string modRoot)
		{
			string id = StudioMods.Read(modRoot)?.Id;
			HookFiles files = new HookFiles(modRoot, string.IsNullOrEmpty(id) ? Path.GetFileName(modRoot.TrimEnd('/', '\\')) : id);
			files.Load();
			return files;
		}

		private void Load()
		{
			Files.Clear();
			Entries.Clear();
			Problems.Clear();
			string root = Path.GetFullPath(ModRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			foreach (string folder in Directory.Exists(root) ? ModFolders.In(root, ModFolders.Ui) : Enumerable.Empty<string>())
			{
				foreach (string full in Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal))
				{
					string relative = full.Substring(root.Length).Replace('\\', '/').TrimStart('/');
					HookFile file = new HookFile { Path = relative, Full = full };
					try
					{
						file.Text = File.ReadAllText(full);
						file.Root = JSONNode.Parse(file.Text);
					}
					catch (Exception exception)
					{
						file.Root = null;
						Problems.Add(relative + ": " + exception.Message);
					}
					Files.Add(file);
					if (file.Root == null)
					{
						continue;
					}
					Problems.AddRange(ModUIFiles.Check(ModId, file.Text, relative));
					if (!(file.Root is JSONObject))
					{
						continue;
					}
					foreach (string kind in HookKinds.All)
					{
						JSONNode list = file.Root[HookKinds.FieldOf(kind)];
						int index = 0;
						foreach (JSONNode node in list != null && list.IsArray ? list.Children : Enumerable.Empty<JSONNode>())
						{
							Entries.Add(new HookEntry { File = relative, Field = HookKinds.FieldOf(kind), Index = index++, Json = node });
						}
					}
				}
			}
		}

		/// <summary>The game's problems with an entry, without where it is ("unknown place \"roof\"").</summary>
		public List<string> ProblemsOf(HookEntry entry)
		{
			string where = entry.Where + ": ";
			return Problems.Where(p => p.StartsWith(where, StringComparison.Ordinal)).Select(p => p.Substring(where.Length)).ToList();
		}

		/// <summary>The game's problems with a file that are about no entry of it (a field it doesn't read, a file that isn't JSON).</summary>
		public List<string> ProblemsOf(HookFile file)
		{
			return Problems.Where(p => p.StartsWith(file.Path + ":", StringComparison.Ordinal)).ToList();
		}

		/// <summary>The settings the files declare (their entries).</summary>
		public List<HookEntry> Settings => Entries.Where(e => e.Kind == HookKinds.Setting).ToList();

		/// <summary>The keys of the settings of a type (toggle, slider, choice, key; null: any).</summary>
		public List<string> SettingKeys(string type = null)
		{
			return Settings.Where(s => type == null || s.Text("type") == type).Select(s => s.Text("key")).Where(k => k.Length > 0).Distinct().ToList();
		}

		/// <summary>The program's own warnings about an entry, in words: its visibleWhen or toggle action naming no toggle of the mod (a toggle action may name a choice), a {key} in its words naming no setting, an icon or a folder it names that isn't in the mod.</summary>
		public List<string> Warnings(HookEntry entry)
		{
			List<string> said = new List<string>();
			if (entry.Json == null || !entry.Json.IsObject)
			{
				return said;
			}
			List<string> toggles = SettingKeys("toggle");
			List<string> all = SettingKeys();
			string when = entry.Text("visibleWhen");
			if (when.Length > 0 && !toggles.Contains(when))
			{
				said.Add(StudioText.Get("hooks.warn.visible_when", ("key", when)));
			}
			said.AddRange(References(entry));
			IEnumerable<string> texts = new[] { entry.Text("text") }.Concat(entry.Words("lines")).Concat(Actions(entry.Json).Select(a => a.HasKey("toast") ? a["toast"].Value : a.HasKey("popup") ? a["popup"].Value : ""));
			foreach (string key in texts.SelectMany(t => Filled.Matches(t ?? "").Cast<Match>().Select(m => m.Groups[1].Value)).Where(k => k != "hero" || entry.Kind != HookKinds.HeroPanel).Distinct())
			{
				if (!all.Contains(key))
				{
					said.Add(StudioText.Get("hooks.warn.filled", ("key", key)));
				}
			}
			foreach (JSONNode action in Actions(entry.Json))
			{
				if (action.HasKey("toggle") && !SettingKeys("toggle").Concat(SettingKeys("choice")).Contains(action["toggle"].Value))
				{
					said.Add(StudioText.Get("hooks.warn.toggle", ("key", action["toggle"].Value)));
				}
				if (action.HasKey("openFolder") && !Directory.Exists(Path.Combine(ModRoot, action["openFolder"].Value)))
				{
					said.Add(StudioText.Get("hooks.warn.folder", ("folder", action["openFolder"].Value)));
				}
			}
			string icon = entry.Text("icon");
			if (icon.Length > 0 && !File.Exists(Path.Combine(ModRoot, icon)))
			{
				said.Add(StudioText.Get("hooks.warn.icon", ("file", icon)));
			}
			return said;
		}

		/// <summary>The commands the files declare, by their names in the file.</summary>
		public List<string> CommandNames => Entries.Where(e => e.Kind == HookKinds.Command).Select(e => e.Name).Where(n => n.Length > 0).Distinct().ToList();

		/// <summary>The panels of the mod's own the files declare, by their names in the file.</summary>
		public List<string> PanelNames => Entries.Where(e => e.Kind == HookKinds.Panel && !e.IntoPanel).Select(e => e.Name).Where(n => n.Length > 0).Distinct().ToList();

		/// <summary>The program's warnings about the commands and panels an entry names (a panel's rows, a key, a command's run): one of the mod's (no dot, or its id in front) that none of its files declares, which the game finds only if the mod's C# registers it.</summary>
		private List<string> References(HookEntry entry)
		{
			List<string> said = new List<string>();
			List<string> commands = CommandNames;
			string Own(string named)
			{
				if (string.IsNullOrEmpty(named))
				{
					return null;
				}
				return !named.Contains(".") ? named : named.StartsWith(ModId + ".", StringComparison.Ordinal) ? named.Substring(ModId.Length + 1) : null;
			}
			IEnumerable<string> named = Enumerable.Empty<string>();
			if (entry.Kind == HookKinds.Panel)
			{
				named = Children(entry.Json["sections"]).SelectMany(section => Children(section["rows"])).Select(row => row["command"].Value);
			}
			else if (entry.Kind == HookKinds.Key)
			{
				named = new[] { entry.Text("command") };
				string panel = Own(entry.Text("panel"));
				if (panel != null && !PanelNames.Contains(panel))
				{
					said.Add(StudioText.Get("hooks.warn.panel", ("panel", entry.Text("panel"))));
				}
			}
			else if (entry.Kind == HookKinds.Command)
			{
				JSONNode run = entry.Json["run"];
				named = (run != null && run.IsArray ? run.Children : new[] { run }).Where(step => step != null && step.IsObject && step.HasKey("command")).Select(step => step["command"].Value);
			}
			foreach (string command in named.Distinct())
			{
				string own = Own(command);
				if (own != null && !commands.Contains(own))
				{
					said.Add(StudioText.Get("hooks.warn.command", ("command", command)));
				}
			}
			return said;
		}

		/// <summary>A JSON list's items (none when it isn't one).</summary>
		public static IEnumerable<JSONNode> Children(JSONNode list)
		{
			return list != null && list.IsArray ? list.Children : Enumerable.Empty<JSONNode>();
		}

		/// <summary>The actions an entry runs: its own, a key setting's, a hero panel's buttons'.</summary>
		public static IEnumerable<JSONNode> Actions(JSONNode entry)
		{
			if (entry == null || !entry.IsObject)
			{
				yield break;
			}
			if (entry["action"] is JSONObject own)
			{
				yield return own;
			}
			JSONNode buttons = entry["buttons"];
			foreach (JSONNode button in buttons != null && buttons.IsArray ? buttons.Children : Enumerable.Empty<JSONNode>())
			{
				if (button["action"] is JSONObject pressed)
				{
					yield return pressed;
				}
			}
		}

		/// <summary>Whether a setting key can be one as the game reads it (letters, digits, _).</summary>
		public static bool KeyReads(string key)
		{
			return !string.IsNullOrEmpty(key) && KeyForm.IsMatch(key);
		}

		/// <summary>A new thing of a kind, as Add writes it: a setting's key or the id first, numbered past the ones taken, with words, and a button's place (mainMenu unless given) and a toast action, a tooltip line on the mod's first ability (else every ability), a hero panel's line; a command showing a note; sections in a panel (place: another's panel's id, game.dev for the developer menu; none: a panel of the mod's own) with a row of the mod's first command (else healing the party); a key running the mod's first command (else opening the developer menu).</summary>
		public JSONObject Template(string kind, string place = null, string firstAbility = null)
		{
			JSONObject node = new JSONObject();
			HashSet<string> taken = new HashSet<string>(Entries.Where(e => e.Kind == kind).Select(e => e.Name), StringComparer.Ordinal);
			string Free(string stem)
			{
				for (int n = 1; ; n++)
				{
					string name = stem + n;
					if (!taken.Contains(name) && !taken.Contains(ModId + "." + name))
					{
						return name;
					}
				}
			}
			switch (kind)
			{
				case HookKinds.Setting:
					node["key"] = Free("setting");
					node["type"] = "toggle";
					node["text"] = StudioText.Get("hooks.new.setting_words");
					node["default"] = true;
					break;
				case HookKinds.Button:
					node["id"] = Free("button");
					node["place"] = string.IsNullOrEmpty(place) ? "mainMenu" : place;
					node["text"] = StudioText.Get("hooks.new.button_words");
					JSONObject action = new JSONObject();
					action["toast"] = StudioText.Get("hooks.new.toast_words");
					node["action"] = action;
					if (node["place"].Value == "atlasBar" || node["place"].Value == "mapBar")
					{
						node["icon"] = "";
					}
					break;
				case HookKinds.Indicator:
					node["id"] = Free("line");
					node["place"] = string.IsNullOrEmpty(place) ? "fight" : place;
					node["text"] = StudioText.Get("hooks.new.line_words");
					break;
				case HookKinds.Tooltip:
					node["id"] = Free("tip");
					node["on"] = "ability";
					if (!string.IsNullOrEmpty(firstAbility))
					{
						JSONArray abilities = new JSONArray();
						abilities.Add(firstAbility);
						node["abilities"] = abilities;
					}
					node["text"] = StudioText.Get("hooks.new.tooltip_words");
					break;
				case HookKinds.HeroPanel:
					node["id"] = Free("panel");
					node["text"] = StudioText.Get("hooks.new.panel_words");
					JSONArray lines = new JSONArray();
					lines.Add(StudioText.Get("hooks.new.panel_line", ("hero", "{hero}")));
					node["lines"] = lines;
					break;
				case HookKinds.Command:
				{
					node["id"] = Free("command");
					node["text"] = StudioText.Get("hooks.new.command_words");
					node["description"] = StudioText.Get("hooks.new.command_line");
					JSONObject note = new JSONObject();
					note["toast"] = StudioText.Get("hooks.new.toast_words");
					node["run"] = note;
					node["result"] = StudioText.Get("hooks.new.command_result");
					break;
				}
				case HookKinds.Panel:
				{
					string command = CommandNames.FirstOrDefault() ?? "game.healParty";
					JSONObject row = new JSONObject();
					row["command"] = command;
					JSONArray rows = new JSONArray();
					rows.Add(row);
					JSONObject section = new JSONObject();
					section["id"] = FreeSection();
					section["title"] = StudioMods.Read(ModRoot)?.Name ?? ModId;
					section["rows"] = rows;
					JSONArray sections = new JSONArray();
					sections.Add(section);
					if (string.IsNullOrEmpty(place))
					{
						node["id"] = Free("panel");
						node["title"] = StudioText.Get("hooks.new.panel_title");
					}
					else
					{
						node["panel"] = place;
					}
					node["sections"] = sections;
					break;
				}
				case HookKinds.Key:
				{
					node["key"] = Free("key");
					string command = CommandNames.FirstOrDefault();
					node["text"] = command != null ? Entries.First(e => e.Kind == HookKinds.Command && e.Name == command).Text("text") : StudioText.Get("hooks.new.key_words");
					node["default"] = "Ctrl+Shift+F10";
					if (command != null)
					{
						node["command"] = command;
					}
					else
					{
						node["panel"] = HookKinds.DevMenu;
					}
					break;
				}
			}
			if (node.HasKey("icon") && node["icon"].Value.Length == 0)
			{
				node.Remove("icon");
			}
			return node;
		}

		/// <summary>A section id none of the mod's panels' sections has ("section1", ...).</summary>
		private string FreeSection()
		{
			HashSet<string> taken = new HashSet<string>(Entries.Where(e => e.Kind == HookKinds.Panel).SelectMany(e => Children(e.Json["sections"])).Select(s => s["id"].Value), StringComparer.Ordinal);
			for (int n = 1; ; n++)
			{
				if (!taken.Contains("section" + n))
				{
					return "section" + n;
				}
			}
		}

		/// <summary>Adds a thing to ui/hooks.json (the file made when missing): null when written (the files read again), else why not; made gets it as written.</summary>
		public string Add(JSONObject node, out HookEntry made)
		{
			made = null;
			string kind = Kind(node);
			string field = HookKinds.FieldOf(kind);
			HookFile file = Files.FirstOrDefault(f => f.Path == DefaultFile);
			JSONNode root = file?.Root != null ? JSONNode.Parse(file.Text) : new JSONObject();
			if (!(root is JSONObject))
			{
				return StudioText.Get("hooks.why.file_unreadable", ("file", DefaultFile));
			}
			if (!(root[field] is JSONArray list))
			{
				list = new JSONArray();
				root[field] = list;
			}
			list.Add(node);
			string why = Write(DefaultFile, root);
			if (why != null)
			{
				return why;
			}
			made = Entries.FirstOrDefault(e => e.File == DefaultFile && e.Field == field && e.Index == list.Count - 1);
			return null;
		}

		/// <summary>The kind a template is of (sections: a panel; a run: a command; a key: a setting when it has a type, else a key; else by its place or fields).</summary>
		private static string Kind(JSONObject node)
		{
			if (node.HasKey("sections"))
			{
				return HookKinds.Panel;
			}
			if (node.HasKey("run"))
			{
				return HookKinds.Command;
			}
			if (node.HasKey("key"))
			{
				return node.HasKey("type") ? HookKinds.Setting : HookKinds.Key;
			}
			if (node.HasKey("on") || node.HasKey("abilities") || node.HasKey("units"))
			{
				return HookKinds.Tooltip;
			}
			if (node.HasKey("lines") || node.HasKey("heroes"))
			{
				return HookKinds.HeroPanel;
			}
			string place = node["place"].Value;
			return place == "mainMenu" || place == "pause" || place == "atlasBar" || place == "mapBar" ? HookKinds.Button : HookKinds.Indicator;
		}

		/// <summary>Changes an entry (change gets a copy of its JSON to change) and writes its file, unless the change gives it a problem it hadn't as the game reads it (that problem returned, worded, nothing written); null when written (the files read again).</summary>
		public string Change(HookEntry entry, Action<JSONObject> change)
		{
			HookFile file = Files.FirstOrDefault(f => f.Path == entry.File);
			if (file?.Root == null)
			{
				return StudioText.Get("hooks.why.file_unreadable", ("file", entry.File));
			}
			JSONNode root = JSONNode.Parse(file.Text);
			JSONNode at = root[entry.Field]?[entry.Index];
			if (!(at is JSONObject node))
			{
				return StudioText.Get("hooks.why.gone");
			}
			change(node);
			return CheckedWrite(entry, root);
		}

		/// <summary>Puts JSON typed whole in an entry's place (the Advanced view's): refused when it doesn't read as a JSON object, or gives the entry a problem it hadn't as the game reads it; null when written.</summary>
		public string Replace(HookEntry entry, string typed)
		{
			JSONNode read;
			try
			{
				read = JSONNode.Parse(typed);
			}
			catch (Exception exception)
			{
				return StudioText.Get("hooks.why.not_json", ("why", exception.Message));
			}
			if (!(read is JSONObject))
			{
				return StudioText.Get("hooks.why.not_object");
			}
			HookFile file = Files.FirstOrDefault(f => f.Path == entry.File);
			if (file?.Root == null)
			{
				return StudioText.Get("hooks.why.file_unreadable", ("file", entry.File));
			}
			JSONNode root = JSONNode.Parse(file.Text);
			if (!(root[entry.Field] is JSONArray list) || entry.Index >= list.Count)
			{
				return StudioText.Get("hooks.why.gone");
			}
			list[entry.Index] = read;
			return CheckedWrite(entry, root);
		}

		/// <summary>Takes an entry out of its file; null when written.</summary>
		public string Remove(HookEntry entry)
		{
			HookFile file = Files.FirstOrDefault(f => f.Path == entry.File);
			if (file?.Root == null)
			{
				return StudioText.Get("hooks.why.file_unreadable", ("file", entry.File));
			}
			JSONNode root = JSONNode.Parse(file.Text);
			if (!(root[entry.Field] is JSONArray list) || entry.Index >= list.Count)
			{
				return StudioText.Get("hooks.why.gone");
			}
			list.Remove(entry.Index);
			if (list.Count == 0)
			{
				root.Remove(entry.Field);
			}
			return Write(entry.File, root);
		}

		/// <summary>An entry's JSON as the Advanced view shows it (indented).</summary>
		public static string Shown(HookEntry entry)
		{
			return entry.Json == null ? "" : entry.Json.ToString(2);
		}

		private string CheckedWrite(HookEntry entry, JSONNode root)
		{
			List<string> before = ProblemsOf(entry);
			string where = entry.Where + ": ";
			List<string> after = ModUIFiles.Check(ModId, root.ToString(2), entry.File).Where(p => p.StartsWith(where, StringComparison.Ordinal)).Select(p => p.Substring(where.Length)).ToList();
			string fresh = after.FirstOrDefault(p => !before.Contains(p));
			if (fresh != null)
			{
				return StudioText.Sentence(fresh);
			}
			return Write(entry.File, root);
		}

		/// <summary>Writes a file's JSON (whole or not at all) and reads the files again; null when written, else why not.</summary>
		private string Write(string relative, JSONNode root)
		{
			string path = Path.Combine(ModRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				ModChange.Run(new[] { path }, new string[0], ModRoot, change => change.Write(path, root.ToString(2) + "\n"));
			}
			catch (Exception exception) when (exception is ModChangeBlocked || exception is ModChangeFailed || ModChange.IsFileProblem(exception))
			{
				return ModChange.Said(exception, ModRoot);
			}
			Load();
			WrittenLast = path;
			return null;
		}

		/// <summary>The full path of the file written last, or null.</summary>
		public string WrittenLast { get; private set; }
	}
}
