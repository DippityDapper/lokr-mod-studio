using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Making a new mod in a folder: its name, and its id (made from the name until typed by hand, checked as it is typed, StudioMods.IdProblem); Make writes it (StudioMods.Create) and opens it.</summary>
	public sealed class NewModDialog : StudioPage
	{
		private readonly string folder;

		private readonly string name;

		/// <summary>The dialog for a new mod in a folder, its name field filled with name.</summary>
		public NewModDialog(string folder, string name = "")
		{
			this.folder = folder;
			this.name = name ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("new_mod.title");

		/// <summary>Lays out the name and id fields (the name's ready for typing), what an id may hold, why the id can't be used (as it is typed), and Cancel and Make mod (saying on hover why it is greyed: no name yet, no id, or the id's problem).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("new_mod.title"), 36f, true);
			Ui.Text(panel, StudioText.Get("new_mod.name"), 22f, true, "text");
			TMP_InputField nameField = UiAnchors.Register("new_mod.name", Ui.TextField(panel, StudioText.Get("new_mod.name_hint"), name, null));
			Ui.Text(panel, StudioText.Get("new_mod.id"), 22f, true, "text");
			TMP_InputField idField = UiAnchors.Register("new_mod.id", Ui.TextField(panel, StudioText.Get("new_mod.id_hint"), IdFrom(name), null));
			Ui.Text(panel, StudioText.Get("new_mod.id_text"), 20f, false, "muted");
			TextMeshProUGUI problem = Ui.Text(panel, "", 20f, false, "error");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			ThemedButton make = UiAnchors.Register("new_mod.make", Ui.Button(buttons.transform, StudioText.Get("new_mod.make"), () => Make(app, nameField.text, idField.text, problem), ButtonKind.Primary, 200f));
			Ui.WhyDisabled(make, () =>
			{
				if (idField.text.Trim().Length > 0)
				{
					string why = StudioMods.IdProblem(folder, idField.text.Trim());
					return why == null ? null : StudioText.Sentence(why);
				}
				return nameField.text.Trim().Length == 0 ? StudioText.Get("new_mod.why.no_name") : StudioText.Get("new_mod.why.no_id");
			});
			bool idTyped = false;
			string madeId = IdFrom(name);
			nameField.onValueChanged.AddListener(text =>
			{
				if (!idTyped)
				{
					madeId = IdFrom(text);
					idField.SetTextWithoutNotify(madeId);
				}
				Check();
			});
			idField.onValueChanged.AddListener(text =>
			{
				idTyped = text != madeId;
				Check();
			});
			Check();
			if (Application.isPlaying)
			{
				nameField.ActivateInputField();
			}
			void Check()
			{
				string id = idField.text.Trim();
				string why = id.Length == 0 ? null : StudioMods.IdProblem(folder, id);
				problem.text = why == null ? "" : StudioText.Sentence(why);
				make.interactable = id.Length > 0 && why == null;
			}
		}

		/// <summary>The id a mod's name suggests: lower case, each run of other characters a dash, starting with a letter or digit.</summary>
		public static string IdFrom(string name)
		{
			StringBuilder id = new StringBuilder();
			foreach (char c in (name ?? "").ToLowerInvariant())
			{
				bool kept = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
				if (kept)
				{
					id.Append(c);
				}
				else if (id.Length > 0 && id[id.Length - 1] != '-')
				{
					id.Append('-');
				}
			}
			return new string(id.ToString().SkipWhile(c => !char.IsLetterOrDigit(c)).ToArray()).TrimEnd('-');
		}

		/// <summary>Makes the mod and opens it, or says why not.</summary>
		private void Make(StudioApp app, string typedName, string typedId, TextMeshProUGUI problem)
		{
			string id = typedId.Trim();
			try
			{
				StudioMod mod = StudioMods.Create(folder, id, string.IsNullOrWhiteSpace(typedName) ? id : typedName.Trim());
				StudioEvents.Raise("mod.created", ("id", mod.Id));
				app.Show(new ModPage(mod));
			}
			catch (ArgumentException exception)
			{
				problem.text = StudioText.Sentence(exception.Message);
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				problem.text = StudioText.Get("common.two_sentences", ("first", StudioText.Get("mods.cant_make", ("name", string.IsNullOrWhiteSpace(typedName) ? id : typedName.Trim())) + StudioText.Get("common.full_stop")), ("second", ModChange.Said(exception, null)));
			}
		}
	}
}
