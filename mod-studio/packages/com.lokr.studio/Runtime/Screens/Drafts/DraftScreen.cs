using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Drafts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A screen of one of a mod's files (a marker, a comic, an item, a loot table, an achievement: a JsonDraft) in one scrolling column of cards: the top row (Back to Adventures, its name and file, Undo, Redo, Save), what happened last, then its kind's cards; every change one step of Undo (Ctrl+Z, Ctrl+Y), Ctrl+S saves. Unsaved changes are kept while the program runs by each kind's screen, so leaving and coming back finds them.</summary>
	public abstract class DraftScreen : StudioPage, IModPage
	{
		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private bool built;

		/// <summary>The program, once laid out.</summary>
		protected StudioApp app;

		/// <summary>The column the cards are laid out in.</summary>
		protected RectTransform cards;

		/// <summary>The draft changed here.</summary>
		public abstract JsonDraft Changing { get; }

		/// <summary>The mod's folder.</summary>
		public string ModRoot => Changing.ModRoot;

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>A tutorial's card docks beside it.</summary>
		public override bool DocksCard => true;

		/// <summary>The program.</summary>
		public StudioApp App => app;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said { get; private set; }

		/// <summary>Save, once laid out.</summary>
		public ThemedButton SaveButton { get; private set; }

		/// <summary>The name the top row shows.</summary>
		public abstract string NameShown();

		/// <summary>The content the checks read (the program's, shared with its other screens).</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(Changing.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);

		/// <summary>Lays out the top row, what happened last and the cards.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			Changing.Changed -= AfterChange;
			Changing.Changed += AfterChange;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, GetType().Name);
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("draft.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Draft name";
			title.richText = false;
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, StudioText.Get("draft.file", ("file", Relative(Changing.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Draft file";
			file.richText = false;
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("draft.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("draft.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("draft.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("draft.why.no_redo")));
			SaveButton = WorkbenchUi.Small(top.transform, StudioText.Get("draft.save"), () => Save(), ButtonKind.Primary, 120f, 44f);
			SaveButton.name = "Save";
			Ui.WhyDisabled(SaveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			Registered(SaveButton);
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Draft status";
			TextLines.Cap(status, 2);
			ScrollRect list = Ui.List(root.transform, out RectTransform column, 14f);
			list.name = "Draft cards";
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			cards = column;
			FillCards();
			RefreshTop();
			root.gameObject.AddComponent<DraftKeys>().Screen = this;
			built = true;
		}

		/// <summary>Registers Save with its kind's anchor (a literal id, so tutorials can name it).</summary>
		protected abstract void Registered(ThemedButton save);

		/// <summary>Lays the cards out again.</summary>
		public void FillCards()
		{
			if (cards == null)
			{
				return;
			}
			Clear(cards);
			Cards(cards);
		}

		/// <summary>Lays out its kind's cards.</summary>
		protected abstract void Cards(RectTransform column);

		/// <summary>After a change: what the checks say again (its kind's), the top row.</summary>
		protected virtual void Refresh()
		{
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (Changing.Undo())
			{
				Say(StudioText.Get("draft.said.undone"));
				FillCards();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (Changing.Redo())
			{
				Say(StudioText.Get("draft.said.redone"));
				FillCards();
			}
		}

		/// <summary>Saves it into the mod, reads the program's content again for what it wrote and says so, or why it couldn't; null when saved, else why not.</summary>
		public string Save()
		{
			if (!Changing.Unsaved)
			{
				return null;
			}
			List<string> written;
			try
			{
				written = Changing.Save();
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, Changing.ModRoot);
				Say(StudioText.Get("draft.said.not_saved", ("why", why)), true);
				return why;
			}
			WorkbenchSession.FilesWritten(Changing.ModRoot, written);
			Say(StudioText.Get("draft.said.saved", ("file", Relative(Changing.FilePath))));
			FillCards();
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, its card saying so).</summary>
		public virtual void Back()
		{
			Changing.Pictures.Forget();
			StudioMod mod = StudioMods.Read(Changing.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>Picks a picture of the modder's (PNG, a folder of PNG frames, Aseprite, Krita, Photoshop) and hands it, read, to use.</summary>
		public void PickPicture(Action<AtlasArt, string> use)
		{
			FilePicker.Pick(app, MapScreen.ScenePictureUse(Changing.ModRoot), path => UsePicturePath(path, use));
		}

		/// <summary>Reads a picture of the modder's (still or animated, J15's art reader) and hands it to use with the file's name; false (said on the bar) when it can't be read.</summary>
		public bool UsePicturePath(string path, Action<AtlasArt, string> use)
		{
			AtlasArt art = AtlasArt.Read(path, out string _);
			string file = Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar));
			if (art == null || art.Frames.Count == 0)
			{
				Say(StudioText.Get("draft.picture.unreadable", ("file", file)), true);
				return false;
			}
			art.Sharp = art.LooksPixelArt || AtlasPictures.ModSharp(Changing.ModRoot);
			use(art, file);
			return true;
		}

		/// <summary>A picture's source in words (read this session, still or animated; in the folder; the mod's; the game's; not there).</summary>
		public string PictureWords(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return StudioText.Get("draft.picture.none");
			}
			AtlasArt read = Changing.Pictures.Pending(name);
			if (read != null)
			{
				return read.Animated ? StudioText.Get("draft.picture.read_animated", ("frames", read.Frames.Count), ("fps", read.FpsText)) : StudioText.Get("draft.picture.read_still");
			}
			switch (Changing.Pictures.Source(name))
			{
				case "folder": return Directory.Exists(Changing.Pictures.OnDisk(name)) ? StudioText.Get("draft.picture.folder_animated", ("name", name)) : StudioText.Get("draft.picture.folder_still", ("name", name));
				case "mod": return StudioText.Get("draft.picture.mod", ("name", name));
				case "game": return StudioText.Get("draft.picture.game", ("name", name));
				default: return StudioText.Get("draft.picture.missing", ("name", name));
			}
		}

		/// <summary>Draws a picture by name into a box of a side (its shape kept, its frames played), or an empty box saying none; the image.</summary>
		public RawImage Picture(Transform parent, string name, float side, string objectName)
		{
			RectTransform holder = Ui.Node(objectName, parent);
			Ui.Size(holder, side, side).minWidth = side;
			Image back = Ui.Fill(holder, "shade", 1f, "Back");
			back.raycastTarget = true;
			Ui.Stretch(back.rectTransform);
			ShownPicture shown = Changing.Pictures.Shown(name);
			if (shown == null || shown.First == null)
			{
				return null;
			}
			RawImage image = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			RectTransform rect = image.rectTransform;
			rect.SetParent(holder, false);
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			float wide = Mathf.Max(1f, shown.Pixels.x);
			float high = Mathf.Max(1f, shown.Pixels.y);
			float fit = Mathf.Min(side / wide, side / high);
			rect.sizeDelta = new Vector2(wide * fit, high * fit);
			image.texture = shown.First;
			image.uvRect = shown.Part;
			image.raycastTarget = false;
			AtlasPictures.Play(image, shown);
			return image;
		}

		/// <summary>Lays out the checks' lines (errors first, then warnings), or that the game's rules find nothing.</summary>
		protected void CheckLines(Transform parent, List<(bool error, string text)> found, string none)
		{
			if (found.Count == 0)
			{
				WordsUi.Note(parent, none).name = "No problems";
				return;
			}
			foreach ((bool error, string text) in found.OrderBy(f => f.error ? 0 : 1))
			{
				HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, error ? "Error" : "Warning");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(error ? "error" : "slotStatus"));
				Ui.Size(mark, 18f, 18f);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(text), WordsUi.TextSize, false, "text");
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}

		/// <summary>Says what happened (on the bar too when it is a problem).</summary>
		public void Say(string text, bool problem = false)
		{
			Said = text;
			RefreshTop();
			if (problem)
			{
				app?.LinkBar?.Say(StudioText.Sentence(text), true);
			}
		}

		/// <summary>A path inside the mod as the mod's own (else the full path).</summary>
		public string Relative(string path)
		{
			string root = Path.GetFullPath(Changing.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		/// <summary>The keys the screen takes (Undo, Redo, Save) while no text has the keyboard and no dialog is open; whether it took this one.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = focused != null ? focused.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.S)
			{
				Save();
				return true;
			}
			if (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}

		/// <summary>Takes away what a holder holds.</summary>
		public static void Clear(RectTransform holder)
		{
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				GameObject child = holder.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (cards == null || app != null && app.Page != this)
			{
				Changing.Changed -= AfterChange;
				built = false;
				return;
			}
			RefreshTop();
			Refresh();
		}

		private void RefreshTop()
		{
			if (undoButton == null)
			{
				return;
			}
			undoButton.interactable = Changing.CanUndo;
			redoButton.interactable = Changing.CanRedo;
			SaveButton.interactable = Changing.Unsaved;
			if (title != null)
			{
				title.text = NameShown();
			}
			if (status != null)
			{
				string state = Changing.IsNew ? StudioText.Get("draft.status.new") : Changing.Unsaved ? StudioText.Get("draft.status.unsaved") : StudioText.Get("draft.status.saved");
				status.text = Said == null ? state : Changing.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(Said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(Said);
			}
		}
	}

	/// <summary>Hands its draft screen the key events (Undo, Redo, Save).</summary>
	public sealed class DraftKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public DraftScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
