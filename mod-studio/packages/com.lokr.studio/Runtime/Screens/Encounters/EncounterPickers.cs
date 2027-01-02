using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Encounters;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The pickers the encounter screen and the quest screen open: a place to fight on (the mod's own places first, then the game's battlefields, each with where it comes from and what its first room has), a fight (the mod's own fights first, then the game's and the other mods', each with where it comes from and its enemies, EncounterFacts), a unit (the mod's first, with portraits), and the music a fight starts with.</summary>
	public static class EncounterPickers
	{
		/// <summary>Opens the places to fight on; picked gets the battlefield's name.</summary>
		public static void Place(StudioApp app, string modRoot, string now, Action<string> picked)
		{
			List<PickerItem> items = new List<PickerItem>();
			foreach (string own in EncounterFiles.OwnBattlefields(modRoot))
			{
				items.Add(new PickerItem { Id = own, Name = EncounterWords.Readable(own), Detail = StudioText.Get("encounters.pick.own_place", ("id", own)), Group = StudioText.Get("encounters.pick.yours") });
			}
			bool first = true;
			foreach (string game in EncounterPlace.GameBattlefields())
			{
				items.Add(new PickerItem { Id = game, Name = GameNames.Encounter(game), Detail = StudioText.Get("encounters.pick.game_place", ("id", game)), Group = first ? StudioText.Get("encounters.pick.games") : null });
				first = false;
			}
			items = items.OrderBy(i => i.Id == now ? 0 : 1).ToList();
			app?.ShowDialog(new CataloguePicker(StudioText.Get("encounters.pick.place_title"), StudioText.Get("encounters.pick.place_text"), items, item => picked?.Invoke(item.Id)));
		}

		/// <summary>The fights a picker offers, as rows: the mod's own (saved, and new ones not saved yet) first, then the game's and the other mods', each by name with where it comes from and the enemies of its first room.</summary>
		public static List<PickerItem> Fights(string modRoot, StudioContent content)
		{
			List<PickerItem> items = new List<PickerItem>();
			HashSet<string> own = new HashSet<string>(EncounterFiles.Of(modRoot).Where(e => !e.ChangesGame).Select(e => e.Id).Concat(EncounterScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)), StringComparer.Ordinal);
			foreach (string id in own.OrderBy(i => i, StringComparer.Ordinal))
			{
				items.Add(new PickerItem { Id = id, Name = EncounterWords.Readable(id), Detail = StudioText.Get("encounters.pick.own_fight", ("id", id)), Group = items.Count == 0 ? StudioText.Get("encounters.pick.yours") : null });
			}
			bool first = true;
			foreach (CatalogueEncounter encounter in content?.Catalogue.Encounters ?? new List<CatalogueEncounter>())
			{
				if (own.Contains(encounter.id))
				{
					continue;
				}
				items.Add(new PickerItem { Id = encounter.id, Name = GameNames.Encounter(encounter.id), Detail = About(encounter, content), Also = encounter.mod ?? "", Group = first ? StudioText.Get("encounters.pick.others") : null });
				first = false;
			}
			return items;
		}

		/// <summary>Opens the fights to pick one; picked gets its id.</summary>
		public static void Fight(StudioApp app, string modRoot, Action<string> picked, string title = null)
		{
			StudioContent content = ContentOf(modRoot);
			app?.ShowDialog(new CataloguePicker(title ?? StudioText.Get("encounters.pick.fight_title"), StudioText.Get("encounters.pick.fight_text"), Fights(modRoot, content), item => picked?.Invoke(item.Id)));
		}

		/// <summary>Opens the game's fights to pick one (a copy, or a change to one); picked gets its id.</summary>
		public static void GameFight(StudioApp app, string title, string text, Action<string> picked)
		{
			StudioContent content = StudioContent.Load(null);
			List<PickerItem> items = EncounterFiles.GameIds.Select(id =>
			{
				CatalogueEncounter known = content.Catalogue.Encounters.FirstOrDefault(e => e.id == id) ?? new CatalogueEncounter { id = id };
				return new PickerItem { Id = id, Name = GameNames.Encounter(id), Detail = About(known, content) };
			}).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
			app?.ShowDialog(new CataloguePicker(title, text, items, item => picked?.Invoke(item.Id)));
		}

		/// <summary>Opens the units to pick one for a spawn: the mod's own first, then the game's and the other mods', with portraits.</summary>
		public static void Unit(StudioApp app, string modRoot, Action<string> picked)
		{
			StudioContent content = ContentOf(modRoot);
			StudioMod mod = StudioMods.Read(modRoot);
			app?.ShowDialog(new CataloguePicker(StudioText.Get("encounters.pick.unit_title"), StudioText.Get("encounters.pick.unit_text"), AdvancedIdPickers.Units(content, mod?.Id), item => picked?.Invoke(item.Id)).WithPortraits(content));
		}

		/// <summary>Where a fight comes from and its first room's enemies, in one line ("From the game: Krum'Thak's Dominion · Against Wulf ×5").</summary>
		public static string About(CatalogueEncounter encounter, StudioContent content)
		{
			string where = EncounterFacts.Where(encounter, content?.Catalogue, null);
			string enemies = EncounterFacts.Enemies(encounter.id, content);
			return enemies == null ? where : StudioText.Get("encounters.pick.about", ("where", where ?? ""), ("enemies", enemies));
		}

		/// <summary>The program's content of the mods folder a mod is in.</summary>
		public static StudioContent ContentOf(string modRoot)
		{
			string folder = string.IsNullOrEmpty(modRoot) ? null : Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			return WorkbenchSession.ContentOf(folder, null);
		}
	}

	/// <summary>Picking the music a fight starts with: the mod's own tracks and the game's songs, each with ▶ to hear it and Use; Silence, The game's own and Cancel below.</summary>
	public sealed class FightMusicDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly string now;

		private readonly Action<string> picked;

		private StudioApp app;

		/// <summary>The picker for a mod's fight, its track now (null: the game's own), picked given the track (EncounterMusic.None for silence, null for the game's own).</summary>
		public FightMusicDialog(string modRoot, string now, Action<string> picked)
		{
			this.modRoot = modRoot;
			this.now = now;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("encounters.music.title");

		/// <summary>Lays out the heading, the mod's tracks, the game's songs, Silence, The game's own and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("encounters.music.text"), WordsUi.TextSize, false, "muted");
			ScrollRect list = UiAnchors.Register("encounter.music_list", Ui.List(panel, out RectTransform rows, 6f));
			Ui.Size(list, height: 430f);
			List<string> own = MusicPickerDialog.OwnTracks(modRoot);
			if (own.Count > 0)
			{
				WordsUi.Heading(rows, StudioText.Get("atlas.music.own"));
				foreach (string track in own)
				{
					Row(rows, track, true);
				}
			}
			WordsUi.Heading(rows, StudioText.Get("atlas.music.game"));
			IReadOnlyList<string> songs = MusicPickerDialog.GameSongs();
			if (songs.Count == 0)
			{
				WordsUi.Note(rows, StudioText.Get("atlas.music.no_songs"));
			}
			foreach (string song in songs)
			{
				Row(rows, song, false);
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("encounters.music.silence"), () => Pick(Ironhide.Legends.Model.Content.Encounters.EncounterMusic.None), ButtonKind.Plain).name = "Silence";
			Ui.Button(buttons.transform, StudioText.Get("encounters.music.games_own"), () => Pick(null), ButtonKind.Plain).name = "The game's own";
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				SoundPlayer.Stop();
				app.CloseDialog();
			}, ButtonKind.Plain, 170f);
		}

		/// <summary>Picks a track as Use does, closing the dialog.</summary>
		public void Pick(string track)
		{
			SoundPlayer.Stop();
			app?.CloseDialog();
			picked?.Invoke(track);
		}

		private void Row(RectTransform rows, string track, bool own)
		{
			HorizontalLayoutGroup row = Ui.Row(rows, 8f, null, "Track " + track);
			row.childAlignment = TextAnchor.MiddleLeft;
			string name = track;
			WordsUi.Play(row.transform, () =>
			{
				string file = own ? OwnFile(name) : null;
				if (file != null)
				{
					SoundPlayer.PlayFile(file, name);
				}
				else
				{
					SoundPlayer.PlayClip(Ironhide.Legends.View.Audio.ModMusic.GameSongClip(name), name);
				}
			});
			TextMeshProUGUI label = Ui.Text(row.transform, WordsUi.Breakable(track), WordsUi.TextSize, track == now, "text", TextAlignmentOptions.MidlineLeft);
			label.richText = false;
			label.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(label, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("common.use"), () => Pick(name), ButtonKind.Plain, 80f, 40f).name = "Use " + track;
		}

		private string OwnFile(string name)
		{
			IEnumerable<string> folders = Ironhide.Legends.Model.Content.ModFolders.In(modRoot, AtlasDraft.MusicFolder).Concat(Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Path.Combine(Ironhide.Legends.Model.Content.ModFolders.Assets, AtlasDraft.MusicFolder)));
			return folders.SelectMany(f => Directory.GetFiles(f)).FirstOrDefault(f => Path.GetFileNameWithoutExtension(f) == name && AtlasDraft.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
		}
	}
}
