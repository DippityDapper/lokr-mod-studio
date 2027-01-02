using System;
using System.IO;
using System.Linq;
using Lokr.Studio.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>New script… on the mod page: C# of the mod's own from a template of the game's extension points (ScriptTemplates.Kinds: startup code, the game's events, a hotkey, a menu button, the mod's settings, a formula function, C# on an ability's events), what it starts from picked as chips with what it does said, its name (its kind's suggestion first) and what it does in a line, the script it makes said as typed; Make script writes it into the mod's scripts/ with the project file beside it, compiles it as the game does and opens it in the code editor (MakeScript).</summary>
	public sealed class NewScriptDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly string modId;

		private readonly Action made;

		private string kind = ScriptTemplates.Kinds[0].Id;

		private string typedName;

		private string typedLine = "";

		/// <summary>The dialog for a mod's folder and id, starting from a kind (null: startup code; the Hooks page's C# kinds); made is called once a script was written.</summary>
		public NewScriptDialog(string modRoot, string modId, Action made, string startKind = null)
		{
			this.modRoot = modRoot;
			this.modId = modId;
			this.made = made;
			if (startKind != null && ScriptTemplates.Kind(startKind) != null)
			{
				kind = startKind;
			}
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("csharp.new.title");

		/// <summary>The kind picked.</summary>
		public string Kind => kind;

		/// <summary>The file the last Make wrote, or null.</summary>
		public string Written { get; private set; }

		/// <summary>A kind's name in words.</summary>
		public static string KindName(string id)
		{
			switch (id)
			{
				case "events":
					return StudioText.Get("csharp.new.kind.events");
				case "hotkey":
					return StudioText.Get("csharp.new.kind.hotkey");
				case "menu":
					return StudioText.Get("csharp.new.kind.menu");
				case "settings":
					return StudioText.Get("csharp.new.kind.settings");
				case "function":
					return StudioText.Get("csharp.new.kind.function");
				case "handler":
					return StudioText.Get("csharp.new.kind.handler");
				case "tooltip":
					return StudioText.Get("csharp.new.kind.tooltip");
				case "heropanel":
					return StudioText.Get("csharp.new.kind.heropanel");
				case "widget":
					return StudioText.Get("csharp.new.kind.widget");
				case "encounter":
					return StudioText.Get("csharp.new.kind.encounter");
				case "thing":
					return StudioText.Get("csharp.new.kind.thing");
				default:
					return StudioText.Get("csharp.new.kind.start");
			}
		}

		/// <summary>What a kind does, in words.</summary>
		public static string KindText(string id)
		{
			switch (id)
			{
				case "events":
					return StudioText.Get("csharp.new.kind.events_text");
				case "hotkey":
					return StudioText.Get("csharp.new.kind.hotkey_text");
				case "menu":
					return StudioText.Get("csharp.new.kind.menu_text");
				case "settings":
					return StudioText.Get("csharp.new.kind.settings_text");
				case "function":
					return StudioText.Get("csharp.new.kind.function_text");
				case "handler":
					return StudioText.Get("csharp.new.kind.handler_text");
				case "tooltip":
					return StudioText.Get("csharp.new.kind.tooltip_text");
				case "heropanel":
					return StudioText.Get("csharp.new.kind.heropanel_text");
				case "widget":
					return StudioText.Get("csharp.new.kind.widget_text");
				case "encounter":
					return StudioText.Get("csharp.new.kind.encounter_text");
				case "thing":
					return StudioText.Get("csharp.new.kind.thing_text");
				default:
					return StudioText.Get("csharp.new.kind.start_text");
			}
		}

		/// <summary>Picks a kind (its suggested name put in the name field when none was typed) and lays the dialog out again.</summary>
		public void Pick(StudioApp app, string id)
		{
			if (typedName != null && typedName == ScriptTemplates.Kind(kind)?.Suggested)
			{
				typedName = null;
			}
			kind = id;
			app?.ShowDialog(this);
		}

		/// <summary>Lays out the kinds, what the picked one does, the name and line fields, the script it makes, why not, and Cancel and Make script.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("csharp.new.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("csharp.new.text"), Ui.BodySize - 2f, false, "text");
			Ui.Text(panel, StudioText.Get("csharp.new.starts_from"), 22f, true, "text");
			FlowLayout kinds = AdvancedFields.Chips(panel, ScriptTemplates.Kinds.Select(k => (KindName(k.Id), k.Id == kind, (Action)(() => Pick(app, k.Id)))), 17f);
			kinds.name = "Script kinds";
			Ui.Text(panel, KindText(kind), 18f, false, "muted");
			Ui.Text(panel, StudioText.Get("csharp.new.name"), 22f, true, "text");
			ScriptKind picked = ScriptTemplates.Kind(kind);
			TMP_InputField nameField = Ui.TextField(panel, StudioText.Get("csharp.new.name_hint"), typedName ?? picked.Suggested, text => typedName = text);
			nameField.name = "Script name";
			Ui.Text(panel, StudioText.Get("csharp.new.line"), 22f, true, "text");
			TMP_InputField lineField = Ui.TextField(panel, StudioText.Get("csharp.new.line_hint"), typedLine, text => typedLine = text);
			lineField.name = "Script line";
			TextMeshProUGUI makes = Ui.Text(panel, "", 18f, false, "muted");
			makes.richText = false;
			TextMeshProUGUI problem = Ui.Text(panel, "", 18f, false, "error");
			problem.name = "Script problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			ThemedButton make = Ui.Button(buttons.transform, StudioText.Get("csharp.new.make"), () => MakeScript(app, nameField.text, lineField.text, problem), ButtonKind.Primary, 200f);
			make.name = "Make script";
			Ui.WhyDisabled(make, () =>
			{
				string why = ScriptTemplates.ScriptProblem(nameField.text, modRoot, modId);
				return why == null ? null : StudioText.Sentence(why);
			});
			nameField.onValueChanged.AddListener(text => Check());
			Check();
			if (Application.isPlaying)
			{
				nameField.ActivateInputField();
			}
			void Check()
			{
				string name = ScriptTemplates.NameFrom(nameField.text);
				string why = ScriptTemplates.ScriptProblem(nameField.text, modRoot, modId);
				makes.text = name == null ? "" : StudioText.Get("csharp.new.makes", ("file", "scripts/" + ScriptTemplates.ClassOf(modId, name) + ".cs"));
				problem.text = why == null || nameField.text.Trim().Length == 0 ? "" : StudioText.Sentence(why);
				make.interactable = why == null;
			}
		}

		/// <summary>Writes the script (its project file beside it), compiles the mod's C# as the game does, closes the dialog, calls made and opens the script in the code editor (the bar saying when it couldn't); open false leaves it closed (tests); says why not when the name can't be used.</summary>
		public string MakeScript(StudioApp app, string name, string line, TextMeshProUGUI problem, bool open = true)
		{
			string why = ScriptTemplates.ScriptProblem(name, modRoot, modId);
			string type = why == null ? ScriptTemplates.ClassOf(modId, ScriptTemplates.NameFrom(name)) : null;
			string file = type != null ? ScriptTemplates.FileOf(modRoot, type) : null;
			if (why == null)
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(file));
					File.WriteAllText(file, ScriptTemplates.Script(kind, modId, type, line));
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					why = StudioText.Get("csharp.add.why.cant_write", ("path", file), ("why", exception.Message));
				}
			}
			if (why != null)
			{
				if (problem != null)
				{
					problem.text = StudioText.Sentence(why);
				}
				return why;
			}
			Written = file;
			ScriptProject.Write(modRoot, modId);
			ScriptWatch.For(modRoot).Took(ScriptCompile.Compile(modRoot, ScriptCompile.References(modRoot)));
			StudioEvents.Raise("mod.script_made", ("kind", kind));
			app?.CloseDialog();
			made?.Invoke();
			if (open)
			{
				string failed = ScriptEditors.Open(modRoot, modId, file, 1, out string _);
				if (failed != null)
				{
					app?.LinkBar?.Say(StudioText.Sentence(StudioText.Get("csharp.card.open_failed", ("why", failed))), true);
				}
			}
			return null;
		}
	}
}
