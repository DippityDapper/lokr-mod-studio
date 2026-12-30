using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>Deleting a character or a whole mod from the mod's page, each asked first (ConfirmDialog): a character's dialog says which of the mod's files go, which keep only their other part, what is kept and which of the mod's files still name it (CharacterDelete, whole or not at all); a mod goes to the computer's trash, never for good (ModTrash), and the dialog says so. The bar says what was done; a delete that failed says what was kept and why in a dialog offering Report a bug (DeleteFailedDialog, CharacterFailed).</summary>
	public static class DeleteDialogs
	{
		/// <summary>The most files a character's dialog lists by name (the rest counted).</summary>
		public const int FilesListed = 6;

		/// <summary>The most letters of a character's id the delete dialog's file lines show (its files are named after it): a longer id is shortened in its middle, so each file takes one line and the dialog's buttons stay in the window.</summary>
		public const int IdKept = 28;

		/// <summary>A line with each of these ids in it shortened in its middle to IdKept letters (its start and end kept).</summary>
		public static string Shortened(string line, IEnumerable<string> ids)
		{
			foreach (string id in ids ?? Enumerable.Empty<string>())
			{
				if (id.Length > IdKept)
				{
					int start = IdKept * 3 / 5;
					line = line.Replace(id, id.Substring(0, start) + "…" + id.Substring(id.Length - (IdKept - start - 1)));
				}
			}
			return line;
		}

		/// <summary>Asks before deleting a saved character of a mod (or one open and never saved: session), then deletes it and shows the mod's page again.</summary>
		public static void AskCharacter(StudioApp app, StudioMod mod, string characterId, WorkbenchSession unsaved = null)
		{
			WorkbenchSession session = unsaved ?? WorkbenchSession.Of(mod.Root, characterId, ContentCharacterSource.Game);
			if (session == null)
			{
				return;
			}
			string name = WorkbenchPage.NameOf(session);
			CharacterDeletion plan = CharacterDelete.Plan(session.Draft);
			string[] ids = new[] { session.Draft.Id, session.Draft.UniqueId }.Where(id => !string.IsNullOrEmpty(id) && id.Length > IdKept).Distinct().OrderByDescending(id => id.Length).ToArray();
			List<string> lines = new List<string>();
			foreach (string gone in plan.Gone.Take(FilesListed))
			{
				lines.Add(StudioText.Get("character.delete.gone", ("file", gone)));
			}
			if (plan.Gone.Count > FilesListed)
			{
				lines.Add(StudioText.Plural("character.delete.more", plan.Gone.Count - FilesListed, ("files", string.Join(", ", plan.Gone.Skip(FilesListed).Select(Path.GetFileName)))));
			}
			foreach (string edited in plan.Edited)
			{
				lines.Add(StudioText.Get("character.delete.edited", ("file", edited)));
			}
			if (plan.TextFiles.Count > 0)
			{
				lines.Add(StudioText.Get("character.delete.words", ("files", string.Join(", ", plan.TextFiles))));
			}
			foreach (string kept in plan.Kept)
			{
				lines.Add(StudioText.Get("character.delete.kept", ("file", kept)));
			}
			foreach (string used in plan.UsedBy)
			{
				lines.Add(StudioText.Get("character.delete.used", ("file", used)));
			}
			lines = lines.Select(line => Shortened(line, ids)).ToList();
			string text = session.Draft.Saved ? StudioText.Get("character.delete.text", ("mod", mod.Name)) : StudioText.Get("character.delete.text_new");
			app.ShowDialog(new ConfirmDialog(StudioText.Get("character.delete.title", ("name", name)), text, StudioText.Get("character.delete.go"), () => DeleteCharacter(app, mod, session, plan, name), lines).NameInTitle(StudioText.Get("character.delete.title", ("name", NameLine.Marker)), name));
		}

		private static void DeleteCharacter(StudioApp app, StudioMod mod, WorkbenchSession session, CharacterDeletion plan, string name)
		{
			Exception failed = null;
			try
			{
				List<string> touched = CharacterDelete.Apply(plan);
				LiveSources.Touch(mod.Root, touched);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				failed = exception;
			}
			if (failed == null)
			{
				session.Forget();
				StudioEvents.Raise("character.deleted", ("id", session.Draft.Id));
				app.Show(new ModPage(StudioMods.Read(mod.Root)));
				app.LinkBar?.Say(StudioText.Get("character.deleted", ("name", name), ("mod", mod.Name)), false);
				return;
			}
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			app.ShowDialog(CharacterFailed(name, failed));
		}

		/// <summary>The dialog for a character's delete that failed: kept as it was, with why (refused before anything changed, or stopped and put back), or partly done, with what couldn't be put back.</summary>
		public static DeleteFailedDialog CharacterFailed(string name, Exception failed)
		{
			string why = failed.Message;
			return Kept(failed) ? KeptDialog(StudioText.Get("character.delete_kept_title", ("name", NameLine.Marker)), name, StudioText.Get("character.delete_kept_text", ("why", why)), failed, StudioText.Get("character.delete_kept", ("name", name), ("why", why))) : new DeleteFailedDialog(StudioText.Get("character.delete_failed_title", ("name", NameLine.Marker)), name, StudioText.Get("character.delete_failed_text", ("why", why)), StudioText.Get("character.delete_failed", ("name", name), ("why", why)), ModChange.RefusedFolder(failed));
		}

		/// <summary>The dialog for an ability's delete that failed, as CharacterFailed.</summary>
		public static DeleteFailedDialog AbilityFailed(string name, Exception failed)
		{
			string why = failed.Message;
			return Kept(failed) ? KeptDialog(StudioText.Get("ability_screen.delete_kept_title", ("name", NameLine.Marker)), name, StudioText.Get("ability_screen.delete_kept_text", ("why", why)), failed, StudioText.Get("ability_screen.delete_kept", ("name", name), ("why", why))) : new DeleteFailedDialog(StudioText.Get("ability_screen.delete_failed_title", ("name", NameLine.Marker)), name, StudioText.Get("ability_screen.delete_failed_text", ("why", why)), StudioText.Get("ability_screen.delete_failed", ("name", name), ("why", why)), ModChange.RefusedFolder(failed));
		}

		/// <summary>The dialog for a look's delete that failed (an effect or a projectile), as CharacterFailed.</summary>
		public static DeleteFailedDialog LookFailed(string name, Exception failed)
		{
			string why = failed.Message;
			return Kept(failed) ? KeptDialog(StudioText.Get("effects.delete_kept_title", ("name", NameLine.Marker)), name, StudioText.Get("effects.delete_kept_text", ("why", why)), failed, StudioText.Get("effects.delete_kept", ("name", name), ("why", why))) : new DeleteFailedDialog(StudioText.Get("effects.delete_failed_title", ("name", NameLine.Marker)), name, StudioText.Get("effects.delete_failed_text", ("why", why)), StudioText.Get("effects.delete_failed", ("name", name), ("why", why)), ModChange.RefusedFolder(failed));
		}

		/// <summary>Whether a failed delete left everything as it was: refused before anything changed, or stopped and put back whole.</summary>
		public static bool Kept(Exception failed)
		{
			return failed is ModChangeBlocked || (failed is ModChangeFailed stopped && stopped.NotPutBack.Count == 0);
		}

		/// <summary>The dialog for a delete that left everything as it was: its title, the name, what is kept and why, with how to let it go when the folder refused (ModChangeBlocked), and the report's words.</summary>
		private static DeleteFailedDialog KeptDialog(string title, string name, string kept, Exception failed, string report)
		{
			string text = StudioText.Sentence(kept) + (failed is ModChangeBlocked ? " " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")) : "");
			return new DeleteFailedDialog(title, name, text, report, ModChange.RefusedFolder(failed));
		}

		/// <summary>The dialog for a change or save that failed and left things as they were (a look's setting, a sound, a copy, a setup): its title (marked: NameLine.Marker where the name goes), the name, what is kept (null: nothing said), and why in Mod Studio's words (ModChange.Said: the files the computer wouldn't let it change, named relative to root, and how to let it), with Report a bug.</summary>
		public static DeleteFailedDialog ChangeFailed(string marked, string name, string kept, Exception failed, string root)
		{
			string why = ModChange.Said(failed, root);
			string text = string.IsNullOrEmpty(kept) ? why : StudioText.Sentence(kept) + " " + why;
			return new DeleteFailedDialog(marked, name, text, (marked ?? "").Replace(NameLine.Marker, name ?? "") + ": " + ModChange.Why(failed, root), ModChange.RefusedFolder(failed));
		}

		/// <summary>Asks before taking a mod's folder to the trash, then does it and shows all the mods again.</summary>
		public static void AskMod(StudioApp app, StudioMod mod)
		{
			List<string> lines = new List<string> { StudioText.Get("mod.delete.folder", ("folder", mod.Root)) };
			int unsaved = WorkbenchSession.Kept(mod.Root).Count();
			if (unsaved > 0)
			{
				lines.Add(StudioText.Plural("mod.delete.unsaved", unsaved));
			}
			app.ShowDialog(new ConfirmDialog(StudioText.Get("mod.delete.title", ("name", mod.Name)), StudioText.Get("mod.delete.text"), StudioText.Get("mod.delete.go"), () => TrashMod(app, mod), lines).NameInTitle(StudioText.Get("mod.delete.title", ("name", NameLine.Marker)), mod.Name));
		}

		private static void TrashMod(StudioApp app, StudioMod mod)
		{
			string folder = Path.GetDirectoryName(mod.Root);
			List<string> blocked = ModTrash.Blocked(mod.Root);
			if (blocked.Count > 0)
			{
				ModChangeBlocked refused = new ModChangeBlocked(blocked, mod.Root);
				app.ShowDialog(new DeleteFailedDialog(StudioText.Get("mod.delete_failed_title", ("name", NameLine.Marker)), mod.Name, StudioText.Get("mod.delete_kept_text", ("why", ModChange.Why(refused, mod.Root))) + " " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")), StudioText.Get("mod.delete_failed", ("name", mod.Name), ("why", ModChange.Why(refused, mod.Root))), ModChange.RefusedFolder(refused)));
				return;
			}
			string why = ModTrash.Trash(mod.Root);
			if (why != null)
			{
				app.ShowDialog(new DeleteFailedDialog(StudioText.Get("mod.delete_failed_title", ("name", NameLine.Marker)), mod.Name, StudioText.Get("mod.delete_failed_text", ("why", why)), StudioText.Get("mod.delete_failed", ("name", mod.Name), ("why", why))));
				return;
			}
			foreach (WorkbenchSession open in WorkbenchSession.OpenIn(mod.Root))
			{
				open.Forget();
			}
			StudioEvents.Raise("mod.deleted", ("id", mod.Id));
			app.Show(new ModsPage(folder));
			app.LinkBar?.Say(StudioText.Get("mod.deleted", ("name", mod.Name)), false);
		}
	}

	/// <summary>A delete, change or save that failed (a file the system wouldn't let go or be written, the trash refusing a folder): what failed and why, then, the one that helps most first, Show the folder opening the folder the computer refused in its file manager (when it refused one; ArtPrograms.Reveal; its nearest folder still there, ModChange.RefusedFolder), Close, and Report a bug last, with that written in for the report (StudioBugReport.Open), as the quick fight's failures offer.</summary>
	public sealed class DeleteFailedDialog : StudioPage
	{
		private readonly string marked;

		private readonly string name;

		private readonly string title;

		private readonly string text;

		private readonly string report;

		private readonly string folder;

		private TMPro.TextMeshProUGUI shownWhy;

		/// <summary>The dialog for a failed delete: its title (marked: NameLine.Marker where the name goes, a long name shortened to keep it one line), the name, what is left and why, the whole sentence a report starts with, and the folder the computer refused (null: none, so no Show the folder).</summary>
		public DeleteFailedDialog(string marked, string name, string text, string report, string folder = null)
		{
			this.marked = marked ?? "";
			this.name = name ?? "";
			title = this.marked.Replace(NameLine.Marker, this.name);
			this.text = text ?? "";
			this.report = report ?? this.text;
			this.folder = string.IsNullOrEmpty(folder) ? null : folder;
		}

		/// <summary>The folder Show the folder opens (the one the computer refused, or its nearest still there), or null when the dialog has no Show the folder.</summary>
		public string Folder => folder;

		/// <summary>The folder Show the folder last opened, or was asked to in a test or picture run (which opens nothing), or null.</summary>
		public static string LastShown { get; private set; }

		/// <summary>Opens the folder in the computer's file manager (its nearest folder still there, if it has gone since), never in a test or picture run, where it is only noted (LastShown); returns why it couldn't, in words, or null.</summary>
		public string ShowFolder()
		{
			string shown = folder;
			while (!string.IsNullOrEmpty(shown) && !System.IO.Directory.Exists(shown))
			{
				shown = System.IO.Path.GetDirectoryName(shown);
			}
			if (string.IsNullOrEmpty(shown))
			{
				return StudioText.Get("refusal.folder_gone", ("folder", folder ?? ""));
			}
			LastShown = shown;
			if (StudioReport.TestRun)
			{
				UnityEngine.Debug.Log("STUDIO_REFUSAL a test or picture run doesn't show the folder: " + Ironhide.Legends.Services.UserReports.BugReport.HideHome(shown));
				return null;
			}
			string why = Lokr.Studio.Art.ArtPrograms.Reveal(shown);
			return why == null ? null : StudioText.Get("refusal.show_folder_failed", ("why", why));
		}

		/// <summary>What failed.</summary>
		public override string Title => title;

		/// <summary>What is left, with why.</summary>
		public string Text => text;

		/// <summary>What Report a bug starts the report with: what failed, the name and why.</summary>
		public string Report => report;

		/// <summary>Lays out the title, what failed and why (a path in it wrapping between folders), then its buttons by how much they help: Show the folder first (when the computer refused one), then Close, and Report a bug last, at the right end (under them, at the right, when a longer language leaves no room beside them); why the folder couldn't be shown, under them when it couldn't.</summary>
		public override void Build(UnityEngine.RectTransform panel, StudioApp app)
		{
			ConfirmDialog.OneLineTitle(panel, marked, name, title);
			Ui.Text(panel, BugReportDialog.Breakable(StudioText.Sentence(text)), Ui.BodySize, false, "text");
			SideOrUnder buttons = SideOrUnder.Make(panel, 12f, 10f, "Buttons");
			buttons.underRight = true;
			UnityEngine.UI.HorizontalLayoutGroup lead = Ui.Row(buttons.transform, 12f, null, "Folder and close");
			if (folder != null)
			{
				ThemedButton show = Ui.Button(lead.transform, StudioText.Get("refusal.show_folder"), () =>
				{
					string why = ShowFolder();
					shownWhy.text = why == null ? "" : StudioText.Sentence(why);
					shownWhy.gameObject.SetActive(why != null);
				}, ButtonKind.Plain, 200f);
				show.name = "Show the folder";
				Ui.Tooltip(show.gameObject, () => StudioText.Get("refusal.show_folder_tip", ("folder", BugReportDialog.Breakable(folder))));
			}
			Ui.Button(lead.transform, StudioText.Get("common.close"), () => app.CloseDialog(), ButtonKind.Primary, 170f).name = "Close";
			Ui.Button(buttons.transform, StudioText.Get("report.button"), () => StudioBugReport.Open(app, report), ButtonKind.Plain, 200f).name = "Report a bug";
			shownWhy = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			shownWhy.gameObject.name = "Show the folder why";
			shownWhy.gameObject.SetActive(false);
		}
	}
}
