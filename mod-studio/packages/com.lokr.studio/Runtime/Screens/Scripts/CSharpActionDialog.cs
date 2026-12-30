using System;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Add a C# action… (Advanced's "+ Add an action" list): the action's name and what it does in a line, the C# name and script it makes said as it is typed (checked: letters needed, not one of the game's or the loaded mods' actions, no script of that name); Add the action writes its script, adds it to the ability where the list was opened and opens the script in the code editor (CSharpActions.Add), saying in the bar when the editor couldn't be opened.</summary>
	public sealed class CSharpActionDialog : StudioPage
	{
		private readonly AdvancedSession session;

		private readonly JsonPath list;

		private readonly int index;

		/// <summary>The dialog adding a C# action to a list of the session's ability at a place.</summary>
		public CSharpActionDialog(AdvancedSession session, JsonPath list, int index)
		{
			this.session = session;
			this.list = list;
			this.index = index;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("csharp.add.title");

		/// <summary>What adding last did (null before).</summary>
		public CSharpAdded Added { get; private set; }

		/// <summary>Opens the dialog over the program a popover layer is in (nothing outside a program).</summary>
		public static CSharpActionDialog Ask(RectTransform layer, AdvancedSession session, JsonPath list, int index)
		{
			StudioApp app = layer != null ? layer.GetComponentInParent<StudioApp>() : null;
			if (app == null)
			{
				return null;
			}
			CSharpActionDialog dialog = new CSharpActionDialog(session, list, index);
			app.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>Lays out what it makes, the name and line fields (the name ready for typing), the C# name and script said as typed, why the name can't be used, and Cancel and Add the action.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("csharp.add.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("csharp.add.text"), Ui.BodySize - 2f, false, "text");
			Ui.Text(panel, StudioText.Get("csharp.add.name"), 22f, true, "text");
			TMP_InputField nameField = UiAnchors.Register("csharp.add.name", Ui.TextField(panel, StudioText.Get("csharp.add.name_hint"), "", null));
			nameField.name = "C# action name";
			TextMeshProUGUI made = Ui.Text(panel, "", 18f, false, "muted");
			made.name = "C# name";
			made.richText = false;
			Ui.Text(panel, StudioText.Get("csharp.add.line"), 22f, true, "text");
			TMP_InputField lineField = Ui.TextField(panel, StudioText.Get("csharp.add.line_hint"), "", null);
			lineField.name = "C# action line";
			TextMeshProUGUI problem = Ui.Text(panel, "", 18f, false, "error");
			problem.name = "C# action problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			ThemedButton add = UiAnchors.Register("csharp.add.make", Ui.Button(buttons.transform, StudioText.Get("csharp.add.make"), () => Make(app, nameField.text, lineField.text, problem), ButtonKind.Primary, 220f));
			add.name = "Add the C# action";
			Ui.WhyDisabled(add, () =>
			{
				string why = ScriptTemplates.ActionProblem(nameField.text, session.Editor.ModRoot, CSharpActions.Taken(session));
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
				string why = nameField.text.Trim().Length == 0 ? null : ScriptTemplates.ActionProblem(nameField.text, session.Editor.ModRoot, CSharpActions.Taken(session));
				made.text = name == null ? StudioText.Get("csharp.add.made_none") : StudioText.Get("csharp.add.made", ("name", name), ("file", "scripts/" + name + ".cs"));
				problem.text = why == null ? "" : StudioText.Sentence(why);
				add.interactable = name != null && why == null;
			}
		}

		/// <summary>Adds the action (closing the dialog; the bar says when its script couldn't be opened), or says why not.</summary>
		public void Make(StudioApp app, string name, string line, TextMeshProUGUI problem)
		{
			CSharpAdded added = CSharpActions.Add(session, list, index, name, line, true, out string why);
			if (added == null)
			{
				if (problem != null)
				{
					problem.text = StudioText.Sentence(why ?? "");
				}
				return;
			}
			Added = added;
			app?.CloseDialog();
			if (added.OpenProblem != null)
			{
				app?.LinkBar?.Say(StudioText.Sentence(StudioText.Get("csharp.card.open_failed", ("why", added.OpenProblem))), true);
			}
		}
	}
}
