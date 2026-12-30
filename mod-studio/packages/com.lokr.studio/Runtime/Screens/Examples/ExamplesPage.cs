using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Examples;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Start from an Example (B9), reached from the Start from… gallery: the Examples as cards, each with its picture from the art shipped with the program, its title and what it is; picking one shows what it makes in the mod, a name for it (for the sound, which of the mod's abilities plays it), and Make it, which copies its art into the mod's sources, makes it (StudioExamples: a character waits for its art to be read, then is saved) and opens it on its screen: the workbench, the ability screen or the effects screen; why not when it couldn't be made. The art's credit (the Pixel Prototype Player, PVFX Foundry and Kenney) is said under the cards.</summary>
	public sealed class ExamplesPage : StudioPage, IModPage
	{
		/// <summary>The side panel's width.</summary>
		public const float SideWidth = 380f;

		/// <summary>The text size of the cards and the side panel.</summary>
		public const float TextSize = 18f;

		private readonly StudioMod mod;

		private readonly Func<StudioPage> back;

		private StudioApp app;

		private StudioExample picked;

		private string name;

		private string soundFor;

		private ExampleMaking making;

		private string problem;

		private RectTransform grid;

		private RectTransform side;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		private StudioExample sideOf;

		/// <summary>The name the side's list (what the Example picked makes, the abilities a sound can be given to) is kept by while the page is laid out again for the same Example (KeptScrolls).</summary>
		public const string SideScroll = "side";

		private ExamplePictures pictures;

		/// <summary>The Examples for a mod; back gives the page Back goes to (null: the Start from… gallery).</summary>
		public ExamplesPage(StudioMod mod, Func<StudioPage> back = null)
		{
			this.mod = mod;
			this.back = back;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("examples.title");

		/// <summary>The mod's folder.</summary>
		public string ModRoot => mod.Root;

		/// <summary>The Example picked, or null.</summary>
		public StudioExample Picked => picked;

		/// <summary>The name the thing made gets.</summary>
		public string NewName => name;

		/// <summary>The ability the sound Example's sound is given to, or null for Power Up.</summary>
		public string SoundFor => soundFor;

		/// <summary>The Example being made or made last, or null.</summary>
		public ExampleMaking Making => making;

		/// <summary>In a gallery's side panel: a card offering the Examples (opening this page).</summary>
		public static void Offer(RectTransform panel, StudioApp app, StudioMod mod, Func<StudioPage> back = null)
		{
			VerticalLayoutGroup card = Ui.Card(panel, Ui.Pad(14, 14, 10, 12), 4f);
			card.gameObject.name = "Examples offer";
			Ui.Text(card.transform, StudioText.Get("examples.offer_title"), 20f, true, "text");
			Ui.Text(card.transform, StudioText.Get("examples.offer_text"), TextSize - 2f, false, "muted");
			ThemedButton open = WorkbenchUi.Small(card.transform, StudioText.Get("examples.offer_button"), () => app.Show(new ExamplesPage(mod, back)), ButtonKind.Plain, 120f, 42f);
			open.name = "Examples";
			UiAnchors.Register("start_from.examples", open);
		}

		/// <summary>Lays the page out: the heading and Back, the cards with the art's credit under them, and the side panel.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			RectTransform root = Ui.Stretch(Ui.Node("Examples", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			pictures = root.gameObject.AddComponent<ExamplePictures>();
			HorizontalLayoutGroup body = Ui.Row(root, 14f, null, "Body");
			Ui.Stretch((RectTransform)body.transform);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			VerticalLayoutGroup left = Ui.Column(body.transform, 10f, null, "Gallery");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f);
			HorizontalLayoutGroup head = Ui.Row(left.transform, 12f, null, "Heading");
			ThemedButton backButton = UiAnchors.Register("page.back", WorkbenchUi.Small(head.transform, "", Back, ButtonKind.Plain, 50f, 50f));
			backButton.name = "Back";
			Image arrow = Ui.Image(backButton.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			VerticalLayoutGroup words = Ui.Column(head.transform, 6f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("examples.heading"), 30f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("examples.subtitle"), TextSize + 1f, false, "onBackgroundMuted");
			grid = UiAnchors.Register("examples.cards", Ui.Node("Cards", left.transform));
			LayoutElement gridSize = Ui.Size(grid, 0f, 0f, 1f, 1f);
			gridSize.minWidth = 0f;
			gridSize.minHeight = 0f;
			StartFromGrid cells = grid.gameObject.AddComponent<StartFromGrid>();
			cells.spacing = new Vector2(12f, 12f);
			cells.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			cells.constraintCount = 4;
			cells.Rows = 2;
			cells.cellSize = new Vector2(240f, 240f);
			TextMeshProUGUI credit = Ui.Text(left.transform, StudioText.Get("examples.credit"), TextSize - 3f, false, "onBackgroundMuted");
			credit.name = "Credit";
			TextLines.Cap(credit, 2);
			side = (RectTransform)UiAnchors.Register("examples.side", WorkbenchUi.Panel(body.transform, Ui.Pad(18, 18, 14, 16), 8f, "You picked")).transform;
			Ui.Size(side, SideWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = SideWidth;
			if (ExampleArt.Folder == null)
			{
				problem = StudioText.Get("examples.problem.no_art");
			}
			foreach (StudioExample example in StudioExamples.All)
			{
				Card(example);
			}
			FillSide();
		}

		/// <summary>Back where it came from.</summary>
		public void Back()
		{
			app.Show(back?.Invoke() ?? new StartFromPage(mod));
		}

		/// <summary>An Example's card: its picture, title and what it is; a click picks it.</summary>
		private void Card(StudioExample example)
		{
			bool chosen = picked == example;
			VerticalLayoutGroup card = Ui.Card(grid, Ui.Pad(10, 10, 10, 10), 4f);
			card.gameObject.name = "Example " + example.Key;
			Image face = card.GetComponent<Image>();
			Ui.Picked(face, chosen, 0.35f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				Pick(example);
			});
			RectTransform frame = Ui.Node("Picture frame", card.transform);
			LayoutElement frameSize = Ui.Size(frame, height: 120f, flexibleWidth: 1f, flexibleHeight: 1f);
			frameSize.minHeight = StartFromPage.PictureLeast;
			Image floor = frame.gameObject.AddComponent<Image>();
			floor.color = StudioStage.Background;
			floor.raycastTarget = false;
			Picture(frame, example);
			TextMeshProUGUI title = Ui.Text(card.transform, example.Title, 20f, true, "text");
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title).minHeight = title.preferredHeight;
			TextMeshProUGUI text = Ui.Text(card.transform, example.Text, 16f, false, "muted");
			Ui.Size(text).minHeight = TextLines.Cap(text, 3).Most;
		}

		/// <summary>An Example's picture in a frame, kept to its shape.</summary>
		private void Picture(RectTransform frame, StudioExample example)
		{
			RawImage picture = Ui.Node("Picture", frame).gameObject.AddComponent<RawImage>();
			picture.raycastTarget = false;
			picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			Texture2D still = pictures.Of(example.Picture);
			picture.texture = still;
			picture.color = still == null ? new Color(1f, 1f, 1f, 0f) : Color.white;
			fitter.aspectRatio = still == null ? 1f : (float)still.width / Mathf.Max(1, still.height);
		}

		/// <summary>Picks an Example: its card marked, the side panel saying what it makes and naming it (its usual name to start with, numbered when the mod has one so named).</summary>
		public void Pick(StudioExample example)
		{
			picked = example;
			name = example == null ? null : StudioExamples.FreeName(example, mod.Root);
			soundFor = null;
			problem = ExampleArt.Folder == null ? StudioText.Get("examples.problem.no_art") : null;
			StudioEvents.Raise("example.picked", ("example", example?.Key ?? ""));
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Gives the sound Example's sound to one of the mod's abilities.</summary>
		public void PlayBy(string abilityId)
		{
			soundFor = abilityId;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>The side panel: before a pick, how the Examples work; after one, its picture, what it makes, its name (and the ability playing a sound), Make it, and why it couldn't be made.</summary>
		private void FillSide()
		{
			if (picked == null)
			{
				Ui.Text(side, StudioText.Get("examples.pick_title"), 24f, true, "text");
				Ui.Text(side, StudioText.Get("examples.pick_text"), TextSize, false, "muted");
				Problem();
				return;
			}
			Ui.Text(side, StudioText.Get("start_from.you_picked"), TextSize - 1f, false, "muted");
			TextMeshProUGUI title = Ui.Text(side, picked.Title, 24f, true, "text");
			TextLines.Cap(title, 2);
			RectTransform frame = Ui.Node("Big picture", side);
			LayoutElement frameSize = Ui.Size(frame, height: 130f, flexibleWidth: 1f);
			frameSize.minHeight = 130f;
			Image floor = frame.gameObject.AddComponent<Image>();
			floor.color = StudioStage.Background;
			Picture(frame, picked);
			ScrollRect list = Ui.List(side, out RectTransform content, 6f);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 6);
			Ui.Size(list, flexibleHeight: 1f);
			if (sideOf != picked)
			{
				scrolls.Forget(SideScroll);
				sideOf = picked;
			}
			scrolls.Keep(SideScroll, list);
			Ui.Text(content, StudioText.Get("examples.you_get"), TextSize + 1f, true, "text");
			foreach (string line in picked.Gets)
			{
				HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "You get");
				row.childAlignment = TextAnchor.UpperLeft;
				Image tick = Ui.Image(row.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Tick");
				Ui.Size(tick, 18f, 18f).minWidth = 18f;
				TextMeshProUGUI said = Ui.Text(row.transform, line, TextSize - 1f, false, "text");
				Ui.Size(said, flexibleWidth: 1f);
			}
			if (picked.Kind == ExampleKind.Sound)
			{
				PlayedBy(content);
			}
			Ui.Text(side, StudioText.Get("examples.name"), TextSize, true, "text");
			TMP_InputField field = Ui.TextField(side, StudioText.Get("workbench.new.name_hint"), name, text => name = text);
			field.name = "Example name";
			Ui.Size(field, height: 48f, flexibleWidth: 1f);
			bool busy = making != null && !making.Done;
			ThemedButton make = UiAnchors.Register("examples.make", Ui.Button(side, busy ? StudioText.Get("examples.making") : StudioText.Get("examples.make"), Make, ButtonKind.Go));
			make.name = "Make it";
			make.interactable = !busy && ExampleArt.Folder != null && !string.IsNullOrWhiteSpace(name);
			field.onValueChanged.AddListener(text => make.interactable = !(making != null && !making.Done) && ExampleArt.Folder != null && text.Trim().Length > 0);
			Ui.WhyDisabled(make, () => ExampleArt.Folder == null ? StudioText.Get("examples.problem.no_art") : making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("start_from.why.no_name"));
			Problem();
		}

		/// <summary>The sound's choice of the mod's ability that plays it as it is used: each of its abilities, or Power Up (made with it) when it has none.</summary>
		private void PlayedBy(RectTransform content)
		{
			Ui.Text(content, StudioText.Get("examples.sound.played_by"), TextSize, true, "text");
			List<(string id, string file)> abilities = AbilityFiles.List(mod.Root);
			if (abilities.Count == 0)
			{
				Ui.Text(content, StudioText.Get("examples.sound.no_abilities"), TextSize - 2f, false, "muted");
				return;
			}
			string chosen = soundFor ?? abilities[0].id;
			soundFor = chosen;
			FlowLayout flow = SentenceView.Flow(content, "Played by");
			flow.wordGap = 8f;
			flow.lineGap = 8f;
			foreach ((string id, string _) in abilities.Take(12))
			{
				string ability = id;
				ThemedButton choice = WorkbenchUi.Small(flow.transform, AbilityFiles.NameOf(mod.Root, id, StudioText.Current.Code) ?? id, () => PlayBy(ability), ability == chosen ? ButtonKind.Primary : ButtonKind.Plain, 80f, 38f);
				choice.name = "Played by " + id;
			}
		}

		/// <summary>Why the Example couldn't be made (or the art is missing), under the panel, when it is so.</summary>
		private void Problem()
		{
			if (string.IsNullOrEmpty(problem))
			{
				return;
			}
			TextMeshProUGUI said = Ui.Text(side, StudioText.Sentence(problem), TextSize - 1f, false, "error");
			said.name = "Example problem";
			TextLines.Cap(said, 5);
		}

		/// <summary>Makes the Example picked in the mod (a frame at a time in Play, the page saying it is making it first; all at once outside it), then opens what it made on its screen.</summary>
		public void Make()
		{
			if (picked == null || string.IsNullOrWhiteSpace(name) || (making != null && !making.Done))
			{
				return;
			}
			making = StudioExamples.Make(picked, mod.Root, name.Trim(), soundFor);
			problem = null;
			if (Application.isPlaying && app != null)
			{
				app.Show(this);
				app.StartCoroutine(Steps(making));
				return;
			}
			making.RunAll();
			Made(making);
		}

		private IEnumerator Steps(ExampleMaking now)
		{
			while (now.Steps.MoveNext())
			{
				yield return null;
			}
			Made(now);
		}

		/// <summary>Opens what an Example made on its screen (the workbench, the ability screen, the effects screen), or says why it couldn't be made.</summary>
		private void Made(ExampleMaking made)
		{
			if (made.Problem != null)
			{
				problem = made.Problem;
				made.Session?.Forget();
				if (app != null && app.Page == this)
				{
					app.Show(this);
				}
				return;
			}
			if (app == null)
			{
				return;
			}
			string root = mod.Root;
			switch (made.Example.Kind)
			{
				case ExampleKind.Character:
					app.Show(new WorkbenchPage(made.Session));
					break;
				case ExampleKind.Look:
					EffectsScreen.Open(app, root, made.Look);
					break;
				default:
					AbilitySentenceScreen.Open(app, root, made.AbilityId, null, id => ModPage.Saved(app, root, id));
					break;
			}
		}
	}

	/// <summary>The Examples page's pictures, read from the art's PNG files once each and let go with the page.</summary>
	public sealed class ExamplePictures : MonoBehaviour
	{
		private readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

		/// <summary>A picture of the art (a path inside it), or null when it isn't there or can't be read.</summary>
		public Texture2D Of(string inside)
		{
			if (inside == null)
			{
				return null;
			}
			if (made.TryGetValue(inside, out Texture2D kept))
			{
				return kept;
			}
			string path = ExampleArt.Find(inside);
			Texture2D texture = null;
			if (path != null)
			{
				texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
				if (!texture.LoadImage(File.ReadAllBytes(path)))
				{
					DestroyImmediate(texture);
					texture = null;
				}
				else
				{
					texture = Trimmed(texture);
				}
			}
			made[inside] = texture;
			return texture;
		}

		/// <summary>A picture cut to what is drawn (its see-through edges taken off, a few pixels left round it), the uncut one let go; the picture as it is when nothing is see-through.</summary>
		private static Texture2D Trimmed(Texture2D texture)
		{
			Color32[] pixels = texture.GetPixels32();
			int w = texture.width, h = texture.height, left = w, right = -1, bottom = h, top = -1;
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					if (pixels[y * w + x].a > 8)
					{
						left = Mathf.Min(left, x);
						right = Mathf.Max(right, x);
						bottom = Mathf.Min(bottom, y);
						top = Mathf.Max(top, y);
					}
				}
			}
			if (right < 0)
			{
				return texture;
			}
			left = Mathf.Max(0, left - 4);
			bottom = Mathf.Max(0, bottom - 4);
			right = Mathf.Min(w - 1, right + 4);
			top = Mathf.Min(h - 1, top + 4);
			if (left == 0 && bottom == 0 && right == w - 1 && top == h - 1)
			{
				return texture;
			}
			Texture2D cut = new Texture2D(right - left + 1, top - bottom + 1, TextureFormat.RGBA32, false);
			cut.SetPixels(texture.GetPixels(left, bottom, cut.width, cut.height));
			cut.Apply();
			DestroyImmediate(texture);
			return cut;
		}

		private void OnDestroy()
		{
			foreach (Texture2D texture in made.Values.Where(t => t != null))
			{
				if (Application.isPlaying)
				{
					Destroy(texture);
				}
				else
				{
					DestroyImmediate(texture);
				}
			}
			made.Clear();
		}
	}
}
