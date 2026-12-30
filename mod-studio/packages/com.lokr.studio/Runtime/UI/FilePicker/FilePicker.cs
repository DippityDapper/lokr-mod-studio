using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Picking a file or folder for a use: the system's own picker when there is one and Settings leaves it on (NativeFilePicker, on a thread of its own while the program shows that it waits, the program's own picker opening instead when it fails), else the program's own (FilePickerView); the pick is remembered (FilePickerSettings) and handed to the caller on the main thread. Browse makes the button beside a path field that does this.</summary>
	public static class FilePicker
	{
		private static FilePickerView shown;

		private static NativeWait waiting;

		private static int closedFrame = -1;

		/// <summary>The user's home folder (tests give their own).</summary>
		public static Func<string> Home = () => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

		/// <summary>The places on the picker's left for the mod worked on (tests give their own).</summary>
		public static Func<string, List<FilePlace>> PlacesFor = mod => FilePlaces.For(FilePlaces.Here(mod));

		/// <summary>The user's Documents folder, where a mods folder is first looked for (tests give their own).</summary>
		public static Func<string> Documents = () => ModsFolders.Here().Documents;

		/// <summary>The program's own picker shown now, or null.</summary>
		public static FilePickerView Shown => shown;

		/// <summary>Whether a picker (the program's own, or the system's being waited for) is open.</summary>
		public static bool Showing => shown != null || waiting != null;

		/// <summary>Whether a picker has the keyboard: open, or closed this frame (so Esc closing it doesn't also close the dialog under it).</summary>
		public static bool HoldsKeys => Showing || closedFrame == Time.frameCount;

		/// <summary>Picks for a use over the app's window: the system's picker when it is in use (and system isn't false), else the program's own; chosen gets what the use takes (a PNG frame's folder for art), never when cancelled.</summary>
		public static void Pick(StudioApp app, FileUse use, Action<string> chosen, bool system = true)
		{
			if (app == null || Showing)
			{
				return;
			}
			string home = Home();
			string folder = use.StartFolder(FilePickerSettings.LastFolder(use.Id), home);
			if (system && NativeFilePicker.InUse)
			{
				NativePickerTool tool = NativeFilePicker.Available;
				NativePick pick = null;
				if (tool == NativePickerTool.Windows)
				{
					pick = NativePick.RunWindows(use, folder, use.StartFile(), WindowsFileDialogs.ProgramWindow());
				}
				else
				{
					NativeCommand command = NativeFilePicker.Command(tool, use, folder, use.StartFile(), Environment.GetEnvironmentVariable("PATH"), File.Exists);
					if (command != null)
					{
						Debug.Log("STUDIO_PICKER opening " + command.Program + " " + command.Line);
						pick = NativePick.Run(tool, command);
					}
				}
				if (pick != null)
				{
					Action folders = null;
					if (use.Kind == FilePickKind.FileOrFolder && tool != NativePickerTool.Windows)
					{
						folders = () =>
						{
							Debug.Log("STUDIO_PICKER the system's picker closed for a folder");
							pick.Cancel();
							waiting = null;
							closedFrame = Time.frameCount;
							Pick(app, use.FoldersOnly(), chosen);
						};
					}
					waiting = NativeWait.Show(app.transform, pick, tool != NativePickerTool.Windows, () => Waited(app, use, pick, chosen), () =>
					{
						Debug.Log("STUDIO_PICKER the system's picker closed for Mod Studio's own");
						pick.Cancel();
						waiting = null;
						closedFrame = Time.frameCount;
						Pick(app, use, chosen, false);
					}, folders);
					return;
				}
				NativeFilePicker.Failed(tool);
			}
			OpenOwn(app, use, home, folder, chosen);
		}

		/// <summary>Opens the program's own picker for a use at a folder, with these places (null: this computer's).</summary>
		public static FilePickerView OpenOwn(StudioApp app, FileUse use, string home, string folder, Action<string> chosen, List<FilePlace> places = null)
		{
			shown = FilePickerView.Open(app.transform, use, home, folder, places ?? PlacesFor(use.ModFolder), (result, isFolder) =>
			{
				shown = null;
				closedFrame = Time.frameCount;
				FilePickerSettings.Picked(use.Id, result, isFolder);
				chosen?.Invoke(result);
			}, () =>
			{
				shown = null;
				closedFrame = Time.frameCount;
			});
			return shown;
		}

		/// <summary>The system's picker ended: a path chosen is handed back as the use takes it (one it doesn't take opens the program's own picker there); a failure is remembered and the program's own opens.</summary>
		private static void Waited(StudioApp app, FileUse use, NativePick pick, Action<string> chosen)
		{
			waiting = null;
			closedFrame = Time.frameCount;
			Debug.Log("STUDIO_PICKER " + pick.Tool + " ended: " + pick.Outcome + (pick.Path != null ? " " + pick.Path : ""));
			if (app == null)
			{
				return;
			}
			switch (pick.Outcome)
			{
				case NativeOutcome.Chosen:
					bool folder = Directory.Exists(pick.Path);
					string result = use.Result(pick.Path, folder);
					if (result == null)
					{
						use.Start = pick.Path;
						Pick(app, use, chosen, false);
						return;
					}
					FilePickerSettings.Picked(use.Id, result, Directory.Exists(result));
					chosen?.Invoke(result);
					return;
				case NativeOutcome.Failed:
					Debug.LogWarning("STUDIO_PICKER the system's file picker (" + pick.Tool + ") failed: " + pick.Why + "; Mod Studio's own opens instead");
					NativeFilePicker.Failed(pick.Tool);
					Pick(app, use, chosen, false);
					return;
				default:
					return;
			}
		}

		/// <summary>Closes the picker shown without a pick (the program going, tests).</summary>
		public static void Close()
		{
			shown?.Cancel();
			shown = null;
			if (waiting != null)
			{
				waiting.Pick.Cancel();
				waiting.Close();
				waiting = null;
			}
		}

		/// <summary>The Browse button beside a path field: picks for the use made when clicked and hands the pick to chosen.</summary>
		public static ThemedButton Browse(Transform parent, StudioApp app, Func<FileUse> use, Action<string> chosen)
		{
			return Ui.Button(parent, StudioText.Get("picker.browse"), () => Pick(app, use(), chosen), ButtonKind.Plain, 150f);
		}
	}

	/// <summary>The program waiting for the system's picker: dimmed under a note saying to choose in the window the system opened, with a button opening the program's own picker instead (for kdialog and zenity, which it can close); each frame it looks whether the picker ended.</summary>
	public sealed class NativeWait : MonoBehaviour
	{
		private Action ended;

		private bool done;

		/// <summary>The picker waited for.</summary>
		public NativePick Pick { get; private set; }

		/// <summary>Shows the note over everything under a parent; ended is called on the main thread when the picker ends, instead when its button is clicked, folders (when given: a use taking files or folders, which a system picker can't show together) when Pick a folder is.</summary>
		public static NativeWait Show(Transform parent, NativePick pick, bool canClose, Action ended, Action instead, Action folders = null)
		{
			Canvas canvas = Ui.Canvas("Waiting for the system's file picker", 40);
			canvas.transform.SetParent(parent, false);
			NativeWait wait = canvas.gameObject.AddComponent<NativeWait>();
			wait.Pick = pick;
			wait.ended = ended;
			RectTransform root = (RectTransform)canvas.transform;
			OverlayBlock.On(Ui.Stretch(Ui.Fill(root, "shade", 0.65f, "Dim").rectTransform));
			Image panel = Ui.Image(root, "panel", null, "Note");
			RectTransform rect = panel.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(folders != null && canClose ? 880f : 640f, 200f);
			VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(32, 32, 26, 30);
			column.spacing = 12f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			Ui.Text(rect, StudioText.Get("picker.system.waiting"), 26f, true);
			Ui.Text(rect, canClose ? StudioText.Get("picker.system.waiting_text", ("instead", StudioText.Get("picker.system.instead"))) : StudioText.Get("picker.system.waiting_windows"), 19f, false, "muted");
			if (canClose)
			{
				if (folders != null)
				{
					Ui.Text(rect, StudioText.Get("picker.system.folder_text", ("folder", StudioText.Get("picker.system.folder"))), 19f, false, "muted");
				}
				HorizontalLayoutGroup buttons = Ui.Row(rect, 12f);
				Ui.Space(buttons.transform);
				if (folders != null)
				{
					Ui.Button(buttons.transform, StudioText.Get("picker.system.folder"), () =>
					{
						wait.done = true;
						wait.Close();
						folders();
					}, ButtonKind.Plain, 200f);
				}
				Ui.Button(buttons.transform, StudioText.Get("picker.system.instead"), () =>
				{
					wait.done = true;
					wait.Close();
					instead?.Invoke();
				}, ButtonKind.Plain, 200f);
			}
			return wait;
		}

		private void Update()
		{
			if (done || Pick == null || !Pick.Done)
			{
				return;
			}
			done = true;
			Close();
			ended?.Invoke();
		}

		/// <summary>Takes the note away.</summary>
		public void Close()
		{
			if (this == null)
			{
				return;
			}
			gameObject.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(gameObject);
			}
			else
			{
				DestroyImmediate(gameObject);
			}
		}
	}
}
