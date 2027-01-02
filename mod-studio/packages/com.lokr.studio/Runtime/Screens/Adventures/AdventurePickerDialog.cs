using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Picking an adventure (a polaroid to add, the adventure that unlocks one): a search box over every adventure the game's content and the mods folder's have (CatalogueRuns), each by its name with its id, the mods' marked as theirs; those left out (on the atlas already) shown greyed; a click on Use picks it and closes.</summary>
	public sealed class AdventurePickerDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly string heading;

		private readonly string text;

		private readonly HashSet<string> taken;

		private readonly Action<string> picked;

		private string search = "";

		private RectTransform rows;

		private StudioApp app;

		private readonly bool itself;

		/// <summary>The picker for a mod: its heading and what it is for, the adventures that can't be picked (taken: on the atlas already, or, itself, the polaroid's own), picked given the id chosen.</summary>
		public AdventurePickerDialog(string modRoot, string heading, string text, IEnumerable<string> taken, Action<string> picked, bool itself = false)
		{
			this.itself = itself;
			this.modRoot = modRoot;
			this.heading = heading;
			this.text = text;
			this.taken = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => heading;

		/// <summary>The adventures listed now (the search's), by id.</summary>
		public List<string> Shown => Matching().Select(a => a.id).ToList();

		/// <summary>Lays out the heading, the search box, the list (the tutorials' atlas.pick) and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, heading, 32f, true);
			Ui.Text(panel, text, WordsUi.TextSize, false, "muted");
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("atlas.pick.hint"), search, typed =>
			{
				search = typed ?? "";
				Fill();
			});
			field.name = "Search";
			ScrollRect list = UiAnchors.Register("atlas.pick", Ui.List(panel, out RectTransform content, 6f));
			Ui.Size(list, height: 430f);
			rows = content;
			Fill();
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			Ui.Focus(field);
		}

		/// <summary>Picks an adventure as Use does (closing the dialog); false when it can't be picked.</summary>
		public bool Pick(string id)
		{
			if (string.IsNullOrEmpty(id) || taken.Contains(id))
			{
				return false;
			}
			app?.CloseDialog();
			picked?.Invoke(id);
			return true;
		}

		private List<CatalogueAdventure> Matching()
		{
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			ContentCatalogue catalogue = WorkbenchSession.ContentOf(mods, null)?.Catalogue;
			if (catalogue == null)
			{
				return new List<CatalogueAdventure>();
			}
			string[] words = search.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			return catalogue.Adventures.Where(a => words.All(w => a.id.ToLowerInvariant().Contains(w) || (catalogue.Text(a.nameKey) ?? "").ToLowerInvariant().Contains(w))).ToList();
		}

		private void Fill()
		{
			if (rows == null)
			{
				return;
			}
			for (int i = rows.childCount - 1; i >= 0; i--)
			{
				GameObject child = rows.GetChild(i).gameObject;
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
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			ContentCatalogue catalogue = WorkbenchSession.ContentOf(mods, null)?.Catalogue;
			List<CatalogueAdventure> found = Matching();
			if (found.Count == 0)
			{
				WordsUi.Note(rows, StudioText.Get("atlas.pick.nothing"));
				return;
			}
			foreach (CatalogueAdventure adventure in found)
			{
				HorizontalLayoutGroup row = Ui.Row(rows, 8f, null, "Adventure " + adventure.id);
				row.childAlignment = TextAnchor.MiddleLeft;
				VerticalLayoutGroup words = Ui.Column(row.transform, 0f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				bool can = !taken.Contains(adventure.id);
				TextMeshProUGUI name = Ui.Text(words.transform, catalogue?.Text(adventure.nameKey) ?? adventure.id, WordsUi.TextSize, true, can ? "text" : "disabledText", TextAlignmentOptions.MidlineLeft);
				name.overflowMode = TextOverflowModes.Ellipsis;
				string line = adventure.mod != null ? StudioText.Get("atlas.pick.mod_line", ("id", adventure.id), ("mod", adventure.mod)) : StudioText.Get("atlas.pick.game_line", ("id", adventure.id));
				Ui.Text(words.transform, can ? line : itself ? StudioText.Get("atlas.pick.itself_line", ("line", line)) : StudioText.Get("atlas.pick.taken_line", ("line", line)), WordsUi.NoteSize, false, "muted");
				string id = adventure.id;
				ThemedButton use = WorkbenchUi.Small(row.transform, StudioText.Get("common.use"), () => Pick(id), ButtonKind.Plain, 80f, 40f);
				use.name = "Use " + id;
				use.interactable = can;
			}
		}
	}

	/// <summary>Picking the music an atlas plays: the game's songs (ModMusic.GameSongs, read from its sounds bundle) and the mod's own tracks, each with ▶ to hear it and Use; The atlas's own song and Cancel below.</summary>
	public sealed class MusicPickerDialog : StudioPage
	{
		private readonly Lokr.Studio.Adventures.AtlasDraft draft;

		private readonly Action<string> picked;

		private StudioApp app;

		/// <summary>The picker for an atlas, picked given the track chosen (null: the atlas's own song).</summary>
		public MusicPickerDialog(Lokr.Studio.Adventures.AtlasDraft draft, Action<string> picked)
		{
			this.draft = draft;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("atlas.music.title");

		/// <summary>The game's songs listed.</summary>
		public static IReadOnlyList<string> GameSongs()
		{
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				Debug.LogWarning("STUDIO_ATLAS the game's songs can't be listed: " + exception.Message);
				return new List<string>();
			}
			return Ironhide.Legends.View.Audio.ModMusic.GameSongs();
		}

		/// <summary>The mod's own tracks (music/ and assets/music/ files), by name.</summary>
		public static List<string> OwnTracks(string modRoot)
		{
			IEnumerable<string> folders = Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Lokr.Studio.Adventures.AtlasDraft.MusicFolder).Concat(Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Path.Combine(Ironhide.Legends.Model.Content.ModFolders.Assets, Lokr.Studio.Adventures.AtlasDraft.MusicFolder)));
			return folders.SelectMany(f => Directory.GetFiles(f)).Where(f => Lokr.Studio.Adventures.AtlasDraft.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(Path.GetFileNameWithoutExtension).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>Lays out the heading, the mod's tracks, the game's songs (the tutorials' atlas.music_list), The atlas's own song and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("atlas.music.text"), WordsUi.TextSize, false, "muted");
			ScrollRect list = UiAnchors.Register("atlas.music_list", Ui.List(panel, out RectTransform rows, 6f));
			Ui.Size(list, height: 430f);
			List<string> own = OwnTracks(draft.ModRoot);
			if (own.Count > 0)
			{
				WordsUi.Heading(rows, StudioText.Get("atlas.music.own"));
				foreach (string track in own)
				{
					Row(rows, track);
				}
			}
			WordsUi.Heading(rows, StudioText.Get("atlas.music.game"));
			IReadOnlyList<string> songs = GameSongs();
			if (songs.Count == 0)
			{
				WordsUi.Note(rows, StudioText.Get("atlas.music.no_songs"));
			}
			foreach (string song in songs)
			{
				Row(rows, song);
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("atlas.music.default"), () => Pick(null), ButtonKind.Plain);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				SoundPlayer.Stop();
				app.CloseDialog();
			}, ButtonKind.Plain, 170f);
		}

		/// <summary>Picks a track as Use does (null: the atlas's own song), closing the dialog.</summary>
		public void Pick(string track)
		{
			SoundPlayer.Stop();
			app?.CloseDialog();
			picked?.Invoke(track);
		}

		private void Row(RectTransform rows, string track)
		{
			HorizontalLayoutGroup row = Ui.Row(rows, 8f, null, "Track " + track);
			row.childAlignment = TextAnchor.MiddleLeft;
			string name = track;
			WordsUi.Play(row.transform, () =>
			{
				string file = draft.MusicFile(name);
				if (file != null)
				{
					SoundPlayer.PlayFile(file, name);
				}
				else
				{
					SoundPlayer.PlayClip(Ironhide.Legends.View.Audio.ModMusic.GameSongClip(name), name);
				}
			});
			TextMeshProUGUI label = Ui.Text(row.transform, WordsUi.Breakable(track), WordsUi.TextSize, track == draft.Atlas.music, "text", TextAlignmentOptions.MidlineLeft);
			label.richText = false;
			label.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(label, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("common.use"), () => Pick(name), ButtonKind.Plain, 80f, 40f).name = "Use " + track;
		}
	}
}
