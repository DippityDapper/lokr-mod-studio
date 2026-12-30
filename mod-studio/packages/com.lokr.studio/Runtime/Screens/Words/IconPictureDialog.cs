using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>An ability's or a status's icon from the modder's own picture: a PNG or an art program's file (its first frame), typed or pasted or one found in the mod's source folder, read and made into an icon at the game's size (ArtIcon: a skill's 144 pixels, a status's 64), shown as the game shows it (a skill's in its skill frame and on the skill card, a status's beside a unit's health and in its details); Use this picture writes it into the mod (a skill's art/skill_icon_&lt;icon&gt;.png, a status's assets/images/Asst_EncounterModifierIcons_&lt;icon&gt;.png, where the game finds them) and gives the icon's name back; Cancel goes back to what opened it (cancelled) when given.</summary>
	public sealed class IconPictureDialog : StudioPage
	{
		/// <summary>The game's skill bar frame's sprite in its images bundle.</summary>
		public const string FrameSprite = "Asst_Skill01_0";

		private static readonly Dictionary<string, (DateTime stamp, Sprite sprite)> pictures = new Dictionary<string, (DateTime, Sprite)>(StringComparer.Ordinal);

		private readonly string modRoot;

		private readonly string icon;

		private readonly Action<string> used;

		private readonly IconSet set;

		private readonly Action cancelled;

		private string typed = "";

		private string problem;

		private ArtImage made;

		private Sprite shown;

		/// <summary>The dialog for an ability's own icon in a mod (a status's, set Status): its icon's name (IconFor), used given it once its picture is written, cancelled called after Cancel when given.</summary>
		public IconPictureDialog(string modRoot, string icon, Action<string> used, IconSet set = IconSet.Skill, Action cancelled = null)
		{
			this.modRoot = modRoot;
			this.icon = icon;
			this.used = used;
			this.set = set;
			this.cancelled = cancelled;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => set == IconSet.Status ? StudioText.Get("icons.own_status.title") : StudioText.Get("icons.own.title");

		/// <summary>The set of icons the picture is made for.</summary>
		public IconSet Set => set;

		/// <summary>The side the picture is made at, in pixels (the game's icons of the set).</summary>
		public int Side => set == IconSet.Status ? ArtIcon.StatusSize : ArtIcon.Size;

		/// <summary>The picture made, at the game's size, or null before one is read.</summary>
		public ArtImage Made => made;

		/// <summary>The icon name an ability's own picture goes by: its id, with _own after it when the game has an icon of that name (so it replaces none of the game's).</summary>
		public static string IconFor(string abilityId, IEnumerable<string> gameIcons)
		{
			string id = string.IsNullOrEmpty(abilityId) ? AbilityFiles.FallbackId : abilityId;
			return (gameIcons ?? Enumerable.Empty<string>()).Any(i => string.Equals(i, id, StringComparison.OrdinalIgnoreCase)) ? id + "_own" : id;
		}

		/// <summary>The extensions of the pictures and art files an icon can be made from: PNG and every art program's file the Art module reads.</summary>
		public static readonly IReadOnlyList<string> Extensions = new[] { Lokr.Studio.Art.Png.PngFramesReader.Extension, Lokr.Studio.Art.Krita.KraReader.Extension }.Concat(ArtSources.AsepriteExtensions).Concat(ArtSources.PhotoshopExtensions).ToList();

		/// <summary>What the file picker picks here: a picture or an art file (previewed with its first frame), starting at the file typed, else the mod's source folder.</summary>
		public static FileUse Use(string modRoot, string typed)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = "icon",
				Title = StudioText.Get("icons.own.pick_title"),
				Kind = FilePickKind.File,
				Extensions = Extensions,
				FilterWords = StudioText.Get("icons.own.filter", ("extensions", StudioText.List(Extensions))),
				FilterName = StudioText.Get("icons.own.filter_name"),
				Start = string.IsNullOrWhiteSpace(typed) ? null : typed,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				Previewer = new ArtPreviewer(),
				Pictures = true
			};
		}

		/// <summary>Reads a picture and makes the icon of it; why it can't, in words, or null.</summary>
		public string Read(string path)
		{
			path = (path ?? "").Trim().Trim('"', '\'');
			if (path.Length == 0)
			{
				return StudioText.Get("icons.own.type_first");
			}
			string full;
			try
			{
				full = FilePaths.Typed(path, modRoot);
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			ArtImage frame = ArtIcon.FirstFrame(full, out string why);
			if (frame == null)
			{
				switch (why)
				{
					case "missing": return StudioText.Get("icons.own.missing", ("path", full));
					case "not_art": return StudioText.Get("icons.own.not_art", ("file", Path.GetFileName(full)));
					case "empty": return StudioText.Get("icons.own.empty", ("file", Path.GetFileName(full)));
					default: return StudioText.Get("icons.own.unreadable", ("file", Path.GetFileName(full)));
				}
			}
			made = ArtIcon.Square(frame, Side);
			shown = SpriteOf(made);
			return null;
		}

		/// <summary>Writes the picture made into the mod as the icon's image and gives the icon back.</summary>
		public string Use()
		{
			if (made == null)
			{
				return null;
			}
			string path = set == IconSet.Status ? ArtIcon.Write(modRoot, icon, made, AbilityIconDialog.StatusPrefix, ArtIcon.StatusFolder) : ArtIcon.Write(modRoot, icon, made);
			pictures.Remove(path);
			return icon;
		}

		/// <summary>Lays out the explanation, the path field with Read, art found in the mod's source folder, the picture in the game's frame (its places laid out empty before a picture is read, so reading one doesn't grow the dialog and move its buttons), and Cancel and Use this picture.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, (set == IconSet.Status ? StudioText.Get("icons.own_status.text", ("size", Side)) : StudioText.Get("icons.own.text", ("size", Side))), WordsUi.TextSize, false, "muted");
			Ui.Text(panel, StudioText.Get("icons.own.path"), WordsUi.TextSize, true, "text");
			TMP_InputField pathField = Ui.TextField(panel, StudioText.Get("icons.own.hint"), typed, text => typed = text);
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			Ui.Space(row.transform);
			FilePicker.Browse(row.transform, app, () => Use(modRoot, typed), path =>
			{
				typed = path;
				problem = Read(path);
				app.ShowDialog(this);
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("icons.own.read"), () =>
			{
				problem = Read(typed);
				app.ShowDialog(this);
			}, ButtonKind.Plain, 140f), pathField, StudioText.Sentence(StudioText.Get("icons.own.type_first")));
			if (!string.IsNullOrEmpty(problem))
			{
				Ui.Text(panel, StudioText.Sentence(problem), WordsUi.TextSize, false, "error");
			}
			List<string> found = InSource(modRoot).Take(3).ToList();
			if (found.Count > 0)
			{
				WordsUi.Heading(panel, StudioText.Get("icons.own.found"));
				foreach (string file in found)
				{
					HorizontalLayoutGroup suggestion = Ui.Row(panel, 12f);
					suggestion.childAlignment = TextAnchor.MiddleLeft;
					TextMeshProUGUI name = Ui.Text(suggestion.transform, Path.GetFileName(file), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
					Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
					string chosen = file;
					WorkbenchUi.Small(suggestion.transform, StudioText.Get("icons.own.read"), () =>
					{
						problem = Read(chosen);
						app.ShowDialog(this);
					}, ButtonKind.Plain, 100f, 40f);
				}
			}
			if (set == IconSet.Status)
			{
				StatusPreview(panel);
			}
			else
			{
				HorizontalLayoutGroup preview = Ui.Row(panel, 36f, null, "Preview");
				preview.childAlignment = TextAnchor.LowerLeft;
				preview.childForceExpandWidth = false;
				VerticalLayoutGroup bar = Ui.Column(preview.transform, 6f, null, "In the skill bar");
				bar.childAlignment = TextAnchor.LowerCenter;
				RectTransform framed = Framed(bar.transform, shown, 130f);
				Ui.Size(framed, 130f, 130f * 236f / 206f).minWidth = 130f;
				Ui.Text(bar.transform, StudioText.Get("icons.own.bar"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
				VerticalLayoutGroup small = Ui.Column(preview.transform, 6f, null, "On the card");
				small.childAlignment = TextAnchor.LowerCenter;
				RectTransform card = Ui.Node("Card icon", small.transform);
				Ui.Size(card, 64f, 64f).minWidth = 64f;
				Image picture = card.gameObject.AddComponent<Image>();
				picture.sprite = shown;
				picture.preserveAspect = true;
				picture.enabled = shown != null;
				Ui.Text(small.transform, StudioText.Get("icons.own.card"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
				WordsUi.Note(panel, StudioText.Get("icons.own.sizes", ("size", ArtIcon.Size)));
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				app.CloseDialog();
				cancelled?.Invoke();
			}, ButtonKind.Plain, 170f);
			ThemedButton use = Ui.Button(buttons.transform, StudioText.Get("icons.own.use"), () =>
			{
				string written;
				try
				{
					written = Use();
				}
				catch (Exception failed) when (ModChange.IsFileProblem(failed))
				{
					problem = StudioText.Sentence(StudioText.Get("icons.own.not_written")) + " " + ModChange.Said(failed, modRoot);
					app.ShowDialog(this);
					return;
				}
				app.CloseDialog();
				used?.Invoke(written);
			}, ButtonKind.Primary);
			use.interactable = made != null;
			Ui.WhyDisabled(use, () => StudioText.Sentence(StudioText.Get("icons.why.pick_picture")));
		}

		/// <summary>A status icon's picture as the game shows it: small beside a unit's health, larger in its details.</summary>
		private void StatusPreview(RectTransform panel)
		{
			HorizontalLayoutGroup preview = Ui.Row(panel, 36f, null, "Preview");
			preview.childAlignment = TextAnchor.LowerLeft;
			preview.childForceExpandWidth = false;
			foreach ((float side, string name, string words) in new[] { (32f, "Beside its health", StudioText.Get("icons.own_status.bar")), (ArtIcon.StatusSize * 1f, "In its details", StudioText.Get("icons.own_status.details")) })
			{
				VerticalLayoutGroup column = Ui.Column(preview.transform, 6f, null, name);
				column.childAlignment = TextAnchor.LowerCenter;
				RectTransform holder = Ui.Node("Status icon", column.transform);
				Ui.Size(holder, side, side).minWidth = side;
				Image picture = holder.gameObject.AddComponent<Image>();
				picture.sprite = shown;
				picture.preserveAspect = true;
				picture.enabled = shown != null;
				Ui.Text(column.transform, words, WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			}
			WordsUi.Note(panel, StudioText.Get("icons.own.sizes", ("size", Side)));
		}

		/// <summary>Pictures and art files in the mod's source folder (where the game never reads), nearest first.</summary>
		public static List<string> InSource(string modRoot)
		{
			string source = Path.Combine(modRoot ?? "", Ironhide.Legends.Model.Content.ModFolders.Source);
			if (!Directory.Exists(source))
			{
				return new List<string>();
			}
			return Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(ArtSources.IsArt).OrderBy(f => f.Count(c => c == Path.DirectorySeparatorChar)).ThenBy(f => f, StringComparer.Ordinal).ToList();
		}

		/// <summary>An icon drawn in the game's skill bar frame (when the game's images are loaded), side canvas units wide; the frame alone without an icon.</summary>
		public static RectTransform Framed(Transform parent, Sprite icon, float side)
		{
			RectTransform holder = Ui.Node("Framed icon", parent);
			Ui.Size(holder, side, side * 236f / 206f);
			Sprite frame = Frame();
			if (frame != null)
			{
				Image back = Ui.Node("Frame", holder).gameObject.AddComponent<Image>();
				back.sprite = frame;
				back.preserveAspect = true;
				back.raycastTarget = false;
				Ui.Stretch(back.rectTransform);
			}
			Image picture = Ui.Node("Icon", holder).gameObject.AddComponent<Image>();
			picture.sprite = icon;
			picture.preserveAspect = true;
			picture.raycastTarget = false;
			picture.enabled = icon != null;
			float inset = frame != null ? side * 0.16f : 0f;
			Ui.Stretch(picture.rectTransform, inset, inset * 1.2f, inset, inset * 1.2f);
			return holder;
		}

		/// <summary>The game's skill bar frame, or null when its images aren't loaded.</summary>
		public static Sprite Frame()
		{
			if (!GameBundles.Loaded)
			{
				return null;
			}
			try
			{
				return AssetBundleManager.LoadAsset<Sprite>("images", FrameSprite);
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>A mod's own icon picture (its file, read again when it changes; a status's with its prefix) as a sprite, or null when the mod has none of that icon.</summary>
		public static Sprite OwnPicture(string modRoot, string icon, string prefix = ArtIcon.Prefix)
		{
			string path = ArtIcon.PathOf(modRoot, icon, prefix);
			if (path == null)
			{
				return null;
			}
			DateTime stamp = File.GetLastWriteTimeUtc(path);
			if (pictures.TryGetValue(path, out (DateTime stamp, Sprite sprite) known) && known.stamp == stamp && known.sprite != null)
			{
				return known.sprite;
			}
			try
			{
				Sprite sprite = SpriteOf(ArtPng.Load(path));
				pictures[path] = (stamp, sprite);
				return sprite;
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_ICONS " + path + " can't be drawn: " + exception.Message);
				return null;
			}
		}

		/// <summary>A picture as a sprite (rows turned the way Unity keeps them).</summary>
		public static Sprite SpriteOf(ArtImage image)
		{
			Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false);
			byte[] rows = new byte[image.Rgba.Length];
			int stride = image.Width * 4;
			for (int y = 0; y < image.Height; y++)
			{
				Buffer.BlockCopy(image.Rgba, y * stride, rows, (image.Height - 1 - y) * stride, stride);
			}
			texture.LoadRawTextureData(rows);
			texture.Apply();
			texture.filterMode = FilterMode.Bilinear;
			texture.wrapMode = TextureWrapMode.Clamp;
			return UnityEngine.Sprite.Create(texture, new Rect(0, 0, image.Width, image.Height), new Vector2(0.5f, 0.5f), 100f);
		}
	}
}
