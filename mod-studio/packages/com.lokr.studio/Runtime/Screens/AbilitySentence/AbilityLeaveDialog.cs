using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Asked before leaving an ability with changes not saved, or a new one never saved: Save (staying, with why, when it can't be saved), Don't save, or Cancel (stay).</summary>
	public sealed class AbilityLeaveDialog : StudioPage
	{
		private readonly string name;

		private readonly Func<string> save;

		private readonly Action saved;

		private readonly Action discard;

		private readonly bool never;

		/// <summary>The question for an ability of this name (never saved: a new one, which leaving without saving throws away): save saves it (null when it did, else why it couldn't), saved goes on once it did, discard is Don't save.</summary>
		public AbilityLeaveDialog(string name, Func<string> save, Action saved, Action discard, bool neverSaved = false)
		{
			this.name = name;
			this.save = save;
			this.saved = saved;
			this.discard = discard;
			never = neverSaved;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => never ? StudioText.Get("ability_screen.leave.title_new", ("name", name)) : StudioText.Get("ability_screen.leave.title", ("name", name));

		/// <summary>Lays out the question, the line under it, why saving failed when it does (the dialog then stays, nothing left), and the three buttons.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 30f, true);
			Ui.Text(panel, never ? StudioText.Get("ability_screen.leave.text_new") : StudioText.Get("ability_screen.leave.text"), 20f, false, "muted");
			TMPro.TextMeshProUGUI problem = Ui.Text(panel, "", 18f, false, "error");
			problem.name = "Why it wasn't saved";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("ability_screen.leave.discard"), () =>
			{
				app.CloseDialog();
				discard?.Invoke();
			}, ButtonKind.Danger);
			Ui.Button(buttons.transform, StudioText.Get("ability_screen.save"), () =>
			{
				string why = save?.Invoke();
				if (why != null)
				{
					problem.text = StudioText.Get("ability_screen.save_failed", ("why", why));
					return;
				}
				app.CloseDialog();
				saved?.Invoke();
			}, ButtonKind.Primary);
		}
	}
}
