using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's part for the game's own abilities a mod changes and for duplicating: a changed game ability compared with the game's as it ships (its changes listed with their resets, as a copy's are), how saving writes it (only what changes, or the whole under its id), and Duplicate this ability under the side list for one of the mod's own.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		/// <summary>Whether the ability open is one of the game's own the mod changes.</summary>
		public bool ChangesGame => editor?.Draft.GameFile != null;

		/// <summary>The "Duplicate this ability" chip under Copy a game ability: shown for one of the mod's own abilities once saved.</summary>
		private void DuplicateChip()
		{
			if (editor == null || editor.IsNew || ChangesGame)
			{
				return;
			}
			ThemedButton chip = UiAnchors.Register("ability.duplicate", SentenceView.WrapChip(listBox, StudioText.Get("ability_screen.duplicate"), "text", Duplicate, 20f, true));
			chip.name = "Duplicate this ability";
		}

		/// <summary>Duplicates the ability open as it is saved (asked first to save changes): a copy under a new id and name ("&lt;name&gt; copy"), its texts and notes with it (AbilityCopy.Make), opened here.</summary>
		public void Duplicate()
		{
			if (editor == null || editor.IsNew || ChangesGame)
			{
				return;
			}
			string id = editor.Draft.Id;
			Switch(() =>
			{
				AbilityDraft saved = AbilityFiles.Load(modRoot, id);
				if (saved == null)
				{
					return editor;
				}
				string name = AbilityFiles.NameOf(modRoot, id, StudioText.Current.Code);
				string description = saved.IsAdvanced ? AbilityFiles.Text(modRoot, saved.DescriptionKey, StudioText.Current.Code) : null;
				string copy;
				try
				{
					copy = AbilityCopy.Make(modRoot, saved, name, StudioMods.Read(modRoot)?.Id ?? "mod", description, editor.Caster, gameAbilities.Contains, StudioText.Current.Code);
				}
				catch (Exception failed) when (ModChange.IsFileProblem(failed))
				{
					app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), name, null, failed, modRoot));
					return editor;
				}
				StudioEvents.Raise("ability.duplicated", ("id", copy));
				LiveSources.Touch(modRoot, new[] { AbilityFiles.FileOf(modRoot, copy) });
				return AbilityEditor.Open(modRoot, copy, editor.Caster, gameAbilities.Contains) ?? editor;
			});
		}

		/// <summary>For a changed game ability, under its "Changed from" bar: how saving writes it (only what changes, or the whole under its id), each choice saying what it means, and its patch file.</summary>
		private void GameSaveChoice(Transform parent)
		{
			if (!ChangesGame)
			{
				return;
			}
			gameChoiceBox = (RectTransform)Ui.Column(parent, 4f, null, "How saving writes it").transform;
			FillGameChoice();
		}

		private RectTransform gameChoiceBox;

		/// <summary>The save choice's chips and words as the ability open stands.</summary>
		private void FillGameChoice()
		{
			if (gameChoiceBox == null || !ChangesGame)
			{
				return;
			}
			Clear(gameChoiceBox);
			Transform box = gameChoiceBox;
			bool whole = editor.Draft.GameWhole;
			Ui.Text(box, StudioText.Get("game_changes.save_title"), 16f, true, "text");
			FlowLayout chips = SentenceView.Flow(box, "Save choices");
			chips.wordGap = 8f;
			chips.lineGap = 6f;
			SentenceView.WrapChip(chips.transform, StudioText.Get("game_changes.save_changes"), whole ? "text" : "slotNumber", () => SaveGameWhole(false), 16f, true).name = "Save only changes";
			SentenceView.WrapChip(chips.transform, StudioText.Get("game_changes.save_whole"), whole ? "slotNumber" : "text", () => SaveGameWhole(true), 16f, true).name = "Save whole";
			string file = CharacterFilesRelative(GameAbilityPatches.PatchPath(modRoot, editor.Draft.GameFile));
			string name = copiedFromName ?? editor.Draft.Id;
			Ui.Text(box, whole ? StudioText.Get("game_changes.save_whole_text", ("unit", name), ("file", file)) : StudioText.Get("game_changes.save_changes_text", ("unit", name), ("file", file)), 15f, false, "muted");
		}

		/// <summary>Saves the changed game ability whole from now (the same id replaced) or as what differs from the game's: a change to save, undone like any other.</summary>
		public void SaveGameWhole(bool whole)
		{
			if (!ChangesGame || editor.Draft.GameWhole == whole)
			{
				return;
			}
			AbilityDraft next = editor.Draft.Clone();
			next.GameWhole = whole;
			editor.Replace(next);
			FillList();
			FillGameChoice();
		}

		private string CharacterFilesRelative(string path)
		{
			return Lokr.Studio.Characters.CharacterFiles.Relative(modRoot, path) ?? path;
		}
	}
}
