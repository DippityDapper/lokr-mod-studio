using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>One choice of a picker as the game lists it: the value a command gets, and its words.</summary>
	public sealed class CommandChoice
	{
		/// <summary>What the command gets.</summary>
		public string Value;

		/// <summary>What the game shows for it.</summary>
		public string Text;
	}

	/// <summary>A command's parameter as the game lists it (docs/link.md, commands): its name, kind (number, text, toggle, choice), words, default, a number's range and step, a choice's own choices or the picker source it takes them from.</summary>
	public sealed class CommandParameterInfo
	{
		/// <summary>A number's kind.</summary>
		public const string Number = "number";

		/// <summary>Words' kind.</summary>
		public const string Text = "text";

		/// <summary>On or off's kind.</summary>
		public const string Toggle = "toggle";

		/// <summary>A choice's kind.</summary>
		public const string Choice = "choice";

		/// <summary>Its name.</summary>
		public string Name = "";

		/// <summary>Its kind.</summary>
		public string Kind = Number;

		/// <summary>Its words, as the game shows them.</summary>
		public string Words = "";

		/// <summary>Its default, or null when it has none of its own.</summary>
		public JSONNode Default;

		/// <summary>A number's least, or null.</summary>
		public double? Min;

		/// <summary>A number's most, or null.</summary>
		public double? Max;

		/// <summary>A number's step, or null.</summary>
		public double? Step;

		/// <summary>A choice's own choices.</summary>
		public List<CommandChoice> Choices = new List<CommandChoice>();

		/// <summary>The picker source a choice takes its choices from, or null.</summary>
		public string Source;
	}

	/// <summary>A command as the game lists it: its id, mod, words and line, where it applies (and whether here, now), whether it changes the save or is a cheat, its value now and its parameters.</summary>
	public sealed class CommandInfo
	{
		/// <summary>Its id.</summary>
		public string Id = "";

		/// <summary>The mod it is of ("game" for the game's own).</summary>
		public string Mod = "";

		/// <summary>Its words.</summary>
		public string Words = "";

		/// <summary>Its line saying what it does.</summary>
		public string Description = "";

		/// <summary>Where it applies: title, atlas, map, tavern, fight, or any.</summary>
		public List<string> Where = new List<string>();

		/// <summary>Whether it applies where the game is now.</summary>
		public bool Here;

		/// <summary>Whether it changes the player's save.</summary>
		public bool ChangesSave;

		/// <summary>Whether running it counts as a cheat.</summary>
		public bool Cheat;

		/// <summary>Its value now (a switch's, a slider's, a number box's), or null.</summary>
		public JSONNode Value;

		/// <summary>Its parameters, in order.</summary>
		public List<CommandParameterInfo> Parameters = new List<CommandParameterInfo>();

		/// <summary>A parameter by name, or null.</summary>
		public CommandParameterInfo Parameter(string name)
		{
			return Parameters.FirstOrDefault(p => p.Name == name);
		}
	}

	/// <summary>A row of a panel's section as the game lists it: its key, the command it runs, its control, words and line, save tag, where (and whether here), its own values (args), the parameters its controls set, its pickers' own choices or sources, and why it can't run when it can't.</summary>
	public sealed class CommandRow
	{
		/// <summary>Its key (favourites and recent name rows by it).</summary>
		public string Key = "";

		/// <summary>The command it runs.</summary>
		public string Command = "";

		/// <summary>Its control: button, switch, number, slider, picker, pickerNumber, twoPickers.</summary>
		public string Control = "button";

		/// <summary>Its words.</summary>
		public string Words = "";

		/// <summary>Its line.</summary>
		public string Description = "";

		/// <summary>Whether it shows "changes your save".</summary>
		public bool ChangesSave;

		/// <summary>Where it shows.</summary>
		public List<string> Where = new List<string>();

		/// <summary>Whether it shows where the game is now.</summary>
		public bool Here;

		/// <summary>The values it always gives, by parameter name.</summary>
		public Dictionary<string, JSONNode> Args = new Dictionary<string, JSONNode>(StringComparer.Ordinal);

		/// <summary>The parameter its control sets (a picker's, a number box's, a switch's), or null.</summary>
		public string Parameter;

		/// <summary>A picker with a number box: the number's parameter, or null.</summary>
		public string NumberParameter;

		/// <summary>Two pickers: the second picker's parameter, or null.</summary>
		public string SecondParameter;

		/// <summary>Its picker's own choices (none: its parameter's).</summary>
		public List<CommandChoice> Choices = new List<CommandChoice>();

		/// <summary>Two pickers: the second picker's own choices (none: its parameter's).</summary>
		public List<CommandChoice> SecondChoices = new List<CommandChoice>();

		/// <summary>Its picker's own source, or null.</summary>
		public string Source;

		/// <summary>Two pickers: the second picker's own source, or null.</summary>
		public string SecondSource;

		/// <summary>Why it can't run, or null.</summary>
		public string Problem;
	}

	/// <summary>A section of a panel as the game lists it: its id, mod, title, the panel it is in and its rows.</summary>
	public sealed class CommandSection
	{
		/// <summary>Its id.</summary>
		public string Id = "";

		/// <summary>The mod it is of.</summary>
		public string Mod = "";

		/// <summary>Its title.</summary>
		public string Title = "";

		/// <summary>The panel it is in (its id).</summary>
		public string Panel = "";

		/// <summary>The panel's title.</summary>
		public string PanelTitle = "";

		/// <summary>Its rows.</summary>
		public List<CommandRow> Rows = new List<CommandRow>();
	}

	/// <summary>A key as the game lists it: its id (mod.key), mod, words, keys now, the panel it opens or the command it runs, where.</summary>
	public sealed class CommandKey
	{
		/// <summary>Its id, mod.key.</summary>
		public string Id = "";

		/// <summary>The mod it is of.</summary>
		public string Mod = "";

		/// <summary>Its words.</summary>
		public string Words = "";

		/// <summary>Its keys as the player has them now.</summary>
		public string Keys = "";

		/// <summary>The panel it opens, or null.</summary>
		public string Panel;

		/// <summary>The command it runs, or null.</summary>
		public string Command;

		/// <summary>Where it acts.</summary>
		public List<string> Where = new List<string>();
	}

	/// <summary>The game's panels, commands and keys as its commands answer gave them (docs/link.md, protocol 4): where the game is (place, its context line), whether the session is cheated, every panel's sections (the developer menu's first), every command, every key, and each picker source's choices for the screen it was asked on.</summary>
	public sealed class GameCommands
	{
		/// <summary>The developer menu's panel.</summary>
		public const string DevMenu = "game.dev";

		/// <summary>Where the game was: title, atlas, map, tavern, fight or none.</summary>
		public string Place = "";

		/// <summary>The panels' context line ("Map: Forest, 120 gold").</summary>
		public string Context = "";

		/// <summary>Whether a cheat ran this session.</summary>
		public bool Cheated;

		/// <summary>Every panel's sections, in the game's order (the developer menu's first).</summary>
		public List<CommandSection> Sections = new List<CommandSection>();

		/// <summary>Every command, in the game's order.</summary>
		public List<CommandInfo> Commands = new List<CommandInfo>();

		/// <summary>Every key.</summary>
		public List<CommandKey> Keys = new List<CommandKey>();

		/// <summary>Each picker source's choices, by name.</summary>
		public Dictionary<string, List<CommandChoice>> Sources = new Dictionary<string, List<CommandChoice>>(StringComparer.Ordinal);

		/// <summary>A command by id, or null.</summary>
		public CommandInfo Command(string id)
		{
			return Commands.FirstOrDefault(c => c.Id == id);
		}

		/// <summary>The commands no panel's row runs, in the game's order.</summary>
		public List<CommandInfo> Unlisted => Commands.Where(c => Sections.All(s => s.Rows.All(r => r.Command != c.Id))).ToList();

		/// <summary>The choices a picker of a row offers for a parameter (its own, else its source's, else the parameter's own words or source's).</summary>
		public List<CommandChoice> ChoicesFor(CommandRow row, CommandParameterInfo parameter)
		{
			if (row != null && parameter != null && row.Parameter == parameter.Name)
			{
				if (row.Choices.Count > 0)
				{
					return row.Choices;
				}
				if (row.Source != null)
				{
					return Of(row.Source);
				}
			}
			if (row != null && parameter != null && row.SecondParameter == parameter.Name)
			{
				if (row.SecondChoices.Count > 0)
				{
					return row.SecondChoices;
				}
				if (row.SecondSource != null)
				{
					return Of(row.SecondSource);
				}
			}
			if (parameter == null)
			{
				return new List<CommandChoice>();
			}
			return parameter.Choices.Count > 0 ? parameter.Choices : parameter.Source != null ? Of(parameter.Source) : new List<CommandChoice>();
		}

		/// <summary>A source's choices, or none.</summary>
		public List<CommandChoice> Of(string source)
		{
			return source != null && Sources.TryGetValue(source, out List<CommandChoice> choices) ? choices : new List<CommandChoice>();
		}

		/// <summary>Reads a commands answer (null when it isn't one that worked).</summary>
		public static GameCommands From(GameReply reply)
		{
			return reply == null || !reply.Ok ? null : From(reply.Json);
		}

		/// <summary>Reads the fields of a commands answer.</summary>
		public static GameCommands From(JSONNode json)
		{
			GameCommands read = new GameCommands
			{
				Place = json["place"].Value,
				Context = json["context"].Value,
				Cheated = json["cheated"].AsBool
			};
			foreach (JSONNode panel in Items(json["panels"]))
			{
				foreach (JSONNode section in Items(panel["sections"]))
				{
					CommandSection made = new CommandSection { Id = section["section"].Value, Mod = section["mod"].Value, Title = section["title"].Value, Panel = panel["panel"].Value, PanelTitle = panel["title"].Value };
					foreach (JSONNode row in Items(section["rows"]))
					{
						made.Rows.Add(Row(row));
					}
					read.Sections.Add(made);
				}
			}
			read.Sections = read.Sections.OrderBy(s => s.Panel == DevMenu ? 0 : 1).ToList();
			foreach (JSONNode command in Items(json["commands"]))
			{
				CommandInfo made = new CommandInfo
				{
					Id = command["command"].Value,
					Mod = command["mod"].Value,
					Words = command["text"].Value,
					Description = command["description"].Value,
					Where = Words(command["where"]),
					Here = command["here"].AsBool,
					ChangesSave = command["changesSave"].AsBool,
					Cheat = command["cheat"].AsBool,
					Value = command.HasKey("value") ? command["value"] : null
				};
				foreach (JSONNode parameter in Items(command["parameters"]))
				{
					made.Parameters.Add(new CommandParameterInfo
					{
						Name = parameter["name"].Value,
						Kind = parameter.HasKey("kind") ? parameter["kind"].Value : CommandParameterInfo.Number,
						Words = parameter["text"].Value,
						Default = parameter.HasKey("default") && !parameter["default"].IsNull ? parameter["default"] : null,
						Min = parameter.HasKey("min") ? parameter["min"].AsDouble : (double?)null,
						Max = parameter.HasKey("max") ? parameter["max"].AsDouble : (double?)null,
						Step = parameter.HasKey("step") ? parameter["step"].AsDouble : (double?)null,
						Choices = Choices(parameter["choices"]),
						Source = parameter.HasKey("source") ? parameter["source"].Value : null
					});
				}
				read.Commands.Add(made);
			}
			foreach (JSONNode key in Items(json["keys"]))
			{
				read.Keys.Add(new CommandKey { Id = key["key"].Value, Mod = key["mod"].Value, Words = key["text"].Value, Keys = key["keys"].Value, Panel = key.HasKey("panel") ? key["panel"].Value : null, Command = key.HasKey("command") ? key["command"].Value : null, Where = Words(key["where"]) });
			}
			if (json["sources"] is JSONObject sources)
			{
				foreach (KeyValuePair<string, JSONNode> source in sources.Linq)
				{
					read.Sources[source.Key] = Choices(source.Value);
				}
			}
			return read;
		}

		private static CommandRow Row(JSONNode row)
		{
			CommandRow made = new CommandRow
			{
				Key = row["row"].Value,
				Command = row["command"].Value,
				Control = row.HasKey("control") ? row["control"].Value : "button",
				Words = row["text"].Value,
				Description = row["description"].Value,
				ChangesSave = row["changesSave"].AsBool,
				Where = Words(row["where"]),
				Here = row["here"].AsBool,
				Parameter = row.HasKey("parameter") ? row["parameter"].Value : null,
				NumberParameter = row.HasKey("numberParameter") ? row["numberParameter"].Value : null,
				SecondParameter = row.HasKey("secondParameter") ? row["secondParameter"].Value : null,
				Choices = Choices(row["choices"]),
				SecondChoices = Choices(row["secondChoices"]),
				Source = row.HasKey("source") ? row["source"].Value : null,
				SecondSource = row.HasKey("secondSource") ? row["secondSource"].Value : null,
				Problem = row.HasKey("problem") ? row["problem"].Value : null
			};
			if (row["args"] is JSONObject args)
			{
				foreach (KeyValuePair<string, JSONNode> arg in args.Linq)
				{
					made.Args[arg.Key] = arg.Value;
				}
			}
			return made;
		}

		private static IEnumerable<JSONNode> Items(JSONNode list)
		{
			return list != null && list.IsArray ? list.Children : Enumerable.Empty<JSONNode>();
		}

		private static List<string> Words(JSONNode list)
		{
			return Items(list).Select(w => w.Value).Where(w => w.Length > 0).ToList();
		}

		private static List<CommandChoice> Choices(JSONNode list)
		{
			return Items(list).Select(c => c.IsObject ? new CommandChoice { Value = c["value"].Value, Text = c["text"].Value.Length > 0 ? c["text"].Value : c["value"].Value } : new CommandChoice { Value = c.Value, Text = c.Value }).ToList();
		}
	}
}
