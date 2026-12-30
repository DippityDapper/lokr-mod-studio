using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's part for "Copy a game ability" (design C): the library opened from the side list and from New's kinds (AbilityLibraryPage), the copy made there opened here (or in the advanced view, AbilityCopy.OpenAdvanced, when it is beyond the sentence and there is one), and above the sentence of a copy "Changed from &lt;ability&gt;: N things" listing each change with its reset, and Reset all.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		private AbilityDraft copiedFrom;

		private string copiedFromName;

		private ThemedButton changedChip;

		private ThemedButton resetAllChip;

		/// <summary>The original the ability open was copied from, as the copy started (null when it isn't a copy or the original is gone).</summary>
		public AbilityDraft CopiedFrom => copiedFrom;

		/// <summary>What changed in the ability open since it was copied (none when it isn't a copy).</summary>
		public List<AbilityChange> Changes => copiedFrom == null || editor == null ? new List<AbilityChange>() : AbilityChanges.Of(copiedFrom, editor.Draft);

		/// <summary>Opens the library of abilities to copy one (asked first to save changes); the copy made opens here, Back comes back to this screen as it was left (the ability open, unsaved changes and all, never a new one's kinds again).</summary>
		public void OpenLibrary()
		{
			Action go = () =>
			{
				ClosePopover();
				StudioApp at = app;
				string root = modRoot;
				string caster = casterId;
				Action<string> saved = HandingBack();
				AbilitySentenceScreen self = this;
				at.Show(new AbilityLibraryPage(root, caster ?? editor?.Caster.UnitId, null, () => at.Show(self), null, copy => OpenCopy(at, root, copy, caster, saved)));
			};
			if (editor != null && editor.Dirty && app != null)
			{
				app.ShowDialog(new AbilityLeaveDialog(NameOrNew(), TrySave, go, go));
				return;
			}
			go();
		}

		/// <summary>Opens a copy just made: beyond the sentence in the advanced view when there is one, else on the sentence screen; onSaved as the screen that opened the library had it.</summary>
		public static void OpenCopy(StudioApp app, string modFolder, string copyId, string casterUnitId, Action<string> onSaved)
		{
			if (AbilityCopy.OpenAdvanced != null && AbilityFiles.Load(modFolder, copyId)?.IsAdvanced == true)
			{
				AbilityCopy.OpenAdvanced(app, modFolder, copyId, casterUnitId, onSaved);
				return;
			}
			Open(app, modFolder, copyId, casterUnitId, onSaved);
		}

		/// <summary>The "Copy a game ability" chip under New in the side list.</summary>
		private void CopyChip()
		{
			ThemedButton chip = UiAnchors.Register("ability.library", SentenceView.WrapChip(listBox, StudioText.Get("copy_ability.entry"), "text", OpenLibrary, 20f, true));
			chip.name = "Copy a game ability";
			DuplicateChip();
		}

		/// <summary>New's kinds, with copying a game ability offered beside them.</summary>
		private AbilityKindDialog KindDialog()
		{
			return new AbilityKindDialog(kind => UseEditor(AbilityEditor.New(modRoot, kind, StudioText.Get("ability_screen.new.name"), editor.Caster, gameAbilities.Contains, live?.Content)), OpenLibrary);
		}

		/// <summary>In the side column of a copy: "Changed from &lt;ability&gt;: N things" (a click lists each change with its reset) and Reset all; nothing for an ability that isn't a copy.</summary>
		private void CopiedFromBar(Transform parent)
		{
			copiedFrom = null;
			copiedFromName = null;
			changedChip = null;
			resetAllChip = null;
			if (editor == null || editor.IsNew)
			{
				return;
			}
			AbilityOrigin origin = AbilityCopy.OriginOf(modRoot, editor.Draft.Id);
			bool game = editor.Draft.GameFile != null;
			if (origin == null && !game)
			{
				return;
			}
			copiedFrom = game ? GameAbilityPatches.Original(editor.Draft.Id) : AbilityCopy.OriginalOf(modRoot, editor.Draft.Id, origin);
			copiedFromName = game ? (copiedFrom == null ? null : ContentCharacterSource.Game.Text(copiedFrom.NameKey, StudioText.English)) ?? editor.Draft.Id : AbilityCopy.OriginalName(modRoot, origin, live?.Content);
			VerticalLayoutGroup bar = Ui.Column(parent, 6f, null, "Copied from");
			changedChip = SentenceView.WrapChip(bar.transform, "", "slotNumber", null, 18f, true);
			changedChip.name = "Changed from";
			RectTransform anchor = (RectTransform)changedChip.transform;
			changedChip.onClick.AddListener(() => ShowChanges(anchor));
			resetAllChip = SentenceView.WrapChip(bar.transform, StudioText.Get("copy_ability.reset_all"), "text", AskResetAll, 18f, true);
			resetAllChip.name = "Reset all";
			AbilityEditor watched = editor;
			CopiedFromHook hook = bar.gameObject.AddComponent<CopiedFromHook>();
			Action refresh = RefreshCopied;
			watched.Changed += refresh;
			hook.Gone = () => watched.Changed -= refresh;
			RefreshCopied();
			GameSaveChoice(bar.transform);
		}

		/// <summary>The bar's words and Reset all brought up to date after a change: Reset all shown only while there is something to reset (never a greyed button on the grey list).</summary>
		private void RefreshCopied()
		{
			if (changedChip == null || changedChip.label == null)
			{
				return;
			}
			int count = Changes.Count;
			string text = copiedFrom == null ? StudioText.Get("copy_ability.copied_gone", ("name", copiedFromName ?? "")) : StudioText.Plural("copy_ability.changed", count, ("name", copiedFromName ?? ""));
			if (ChangesGame && copiedFrom != null)
			{
				text = StudioText.Plural("game_changes.ability_changed", count, ("name", copiedFromName ?? ""));
			}
			changedChip.label.text = text;
			changedChip.labelColor = StudioTheme.Current.ColorOf(count > 0 ? "slotStatus" : "slotNumber");
			changedChip.label.color = changedChip.labelColor;
			changedChip.interactable = copiedFrom != null;
			resetAllChip.interactable = count > 0 && !editor.Advanced;
			if (resetAllChip.gameObject.activeSelf != resetAllChip.interactable)
			{
				resetAllChip.gameObject.SetActive(resetAllChip.interactable);
				Relayout();
			}
		}

		/// <summary>Opens the list of what changed under the bar: each change in words with Reset to original (those beyond the sentence are reset in the advanced view).</summary>
		public void ShowChanges(RectTransform chip)
		{
			ClosePopover();
			if (popLayer == null || copiedFrom == null)
			{
				return;
			}
			popover = Popover.Show(popLayer, chip, StudioText.Get("copy_ability.changes_title", ("name", copiedFromName ?? "")), (pop, panel) =>
			{
				FillChanges(panel);
				pop.Refresh = () =>
				{
					for (int i = panel.childCount - 1; i >= 1; i--)
					{
						GameObject child = panel.GetChild(i).gameObject;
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
					FillChanges(panel);
				};
			}, 600f);
		}

		private void FillChanges(RectTransform panel)
		{
			List<AbilityChange> changes = Changes;
			if (changes.Count == 0)
			{
				Ui.Text(panel, StudioText.Get("copy_ability.no_changes", ("name", copiedFromName ?? "")), 18f, false, "muted");
				return;
			}
			foreach (AbilityChange change in changes)
			{
				HorizontalLayoutGroup row = Ui.Row(panel, 10f, null, "Change " + change);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(row.transform, WaysInWords.Change(change, copiedFrom, editor.Draft, editor.Caster.Name, editor.Caster.Damage), 18f, false, "text", TextAlignmentOptions.MidlineLeft);
				said.richText = false;
				Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
				if (!editor.Advanced)
				{
					AbilityChange reset = change;
					ThemedButton chip = SentenceView.Chip(row.transform, StudioText.Get("copy_ability.reset"), "slotNumber", () => ResetChange(reset), 17f);
					chip.name = "Reset " + change;
					LayoutElement size = chip.GetComponent<LayoutElement>();
					size.minWidth = size.preferredWidth;
				}
			}
		}

		/// <summary>Puts one change back to the original's value.</summary>
		public void ResetChange(AbilityChange change)
		{
			if (copiedFrom == null || editor == null || editor.Advanced)
			{
				return;
			}
			AbilityDraft original = copiedFrom;
			editor.Fix(new ScreenProblem { Fixed = d => AbilityChanges.Reset(original, d, change) });
		}

		/// <summary>Asks before putting every change back (how many, and that Undo brings them back), then does it.</summary>
		public void AskResetAll()
		{
			ClosePopover();
			int count = Changes.Count;
			if (app == null || count == 0 || copiedFrom == null || editor == null || editor.Advanced)
			{
				return;
			}
			app.ShowDialog(new ConfirmDialog(StudioText.Get("copy_ability.reset_all_ask", ("name", copiedFromName ?? "")), StudioText.Plural("copy_ability.reset_all_text", count, ("name", copiedFromName ?? "")), StudioText.Get("copy_ability.reset_all"), ResetAllChanges));
		}

		/// <summary>Puts every change back without asking (AskResetAll asks): the copy as it started.</summary>
		public void ResetAllChanges()
		{
			if (copiedFrom == null || editor == null || editor.Advanced || Changes.Count == 0)
			{
				return;
			}
			ClosePopover();
			AbilityDraft original = copiedFrom;
			editor.Fix(new ScreenProblem { Fixed = d => AbilityChanges.ResetAll(original, d) });
		}
	}

	/// <summary>Tells the copied-from bar when it goes (the screen laid out again, or left), so it stops listening.</summary>
	public sealed class CopiedFromHook : MonoBehaviour
	{
		/// <summary>Called when the bar goes.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
