using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The mod page's card of what the game reads from the mod's mod.json (B1): its version typed; the mods it needs (kept by Mod Studio from what the mod uses: ModNeeds), each with the version range it must fit typed beside it, what uses it, its updates to try and mark Checked, Undo for the last change, more added by a typed id or by a click on one of the folder's other mods; the mods it loads after, the same way; the ids it renamed for old saves (an old id and the one it becomes); its credits (B10: its author and lines, which the game's credits list first). Each change is checked as the game reads it (ModManifestDraft), written at once, and refused with the reason under its field, nothing changed. Its pieces are named for tests ("Mod version", "Need " + id, "Range " + id, ...).</summary>
	public sealed class ModSettingsCard
	{
		private readonly StudioApp app;

		private readonly string modRoot;

		private readonly Action<string> versionChanged;

		private RectTransform holder;

		private string said;

		private ModSettingsCard(StudioApp app, string modRoot, Action<string> versionChanged)
		{
			this.app = app;
			this.modRoot = modRoot;
			this.versionChanged = versionChanged;
		}

		/// <summary>The card's pieces, laid out again after each change.</summary>
		public RectTransform Holder => holder;

		/// <summary>Why the last change wasn't written (the file couldn't be), or null.</summary>
		public string Said => said;

		/// <summary>Called after each change is written (the page's problem card follows it).</summary>
		public Action Written;

		/// <summary>Lays the card out under a column, for a mod's folder; versionChanged is given a new version once written (the page's heading says it).</summary>
		public static ModSettingsCard Build(Transform column, StudioApp app, string modRoot, Action<string> versionChanged = null)
		{
			ModSettingsCard card = new ModSettingsCard(app, modRoot, versionChanged);
			VerticalLayoutGroup face = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 10f);
			face.name = "Mod settings";
			card.holder = (RectTransform)face.transform;
			card.Fill();
			return card;
		}

		/// <summary>Lays its pieces out again from the mod.json as it is now.</summary>
		public void Fill()
		{
			if (holder == null)
			{
				return;
			}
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
			Ui.Text(holder, StudioText.Get("mod.settings.title"), 26f, true, "text");
			ModManifestDraft draft = ModManifestDraft.Read(modRoot, out string unreadable);
			if (draft == null)
			{
				Ui.Text(holder, StudioText.Sentence(unreadable), Ui.BodySize - 2f, false, "error");
				return;
			}
			Ui.Text(holder, StudioText.Get("mod.settings.text", ("file", StudioMods.ManifestFile)), Ui.BodySize - 4f, false, "muted");
			List<StudioMod> folder = StudioMods.In(Path.GetDirectoryName(modRoot));
			List<StudioMod> others = folder.Where(m => m.Id != draft.Id).ToList();
			string problem = folder.FirstOrDefault(m => m.Root == Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.Problem;
			if (problem != null)
			{
				Ui.Text(holder, StudioText.Get("mod.settings.wont_load", ("why", StudioText.Sentence(problem))), Ui.BodySize - 4f, false, "error").name = "Mod settings won't load";
			}
			Clashes();
			Version(draft);
			Sharp(draft);
			Needs(draft, others);
			After(draft, others);
			Renames(draft);
			Credits(draft);
			if (!string.IsNullOrEmpty(said))
			{
				Ui.Text(holder, said, Ui.BodySize - 4f, false, "error").name = "Mod settings problem";
			}
		}

		private void Version(ModManifestDraft draft)
		{
			HorizontalLayoutGroup row = Ui.Row(holder, 12f, null, "Version row");
			row.childAlignment = TextAnchor.UpperLeft;
			Label(row.transform, StudioText.Get("mod.settings.version"));
			TypedBox.Text(row.transform, "Mod version", null, draft.Version, typed => Change(d => d.SetVersion(typed), () => versionChanged?.Invoke(typed)), 200f, 20f, StudioText.Get("mod.settings.version_hint"));
			Ui.Space(row.transform);
		}

		/// <summary>The most ids shared with other mods the card lists (the rest counted).</summary>
		public const int ClashesShown = 6;

		/// <summary>The ids the mod shares with other mods of its folder that are on (OtherMods.Clashes: with both on, the game uses the one loading later), each with the other mod, and what to do; nothing when it shares none.</summary>
		private void Clashes()
		{
			List<ModClash> clashes = OtherMods.Clashes(modRoot);
			if (clashes.Count == 0)
			{
				return;
			}
			Ui.Text(holder, StudioText.Plural("mod.settings.clashes", clashes.Count), Ui.BodySize - 4f, false, "error").name = "Mod clashes";
			foreach (ModClash clash in clashes.Take(ClashesShown))
			{
				Ui.Text(holder, ClashWords(clash), 18f, false, "text").name = "Clash " + clash.Id;
			}
			if (clashes.Count > ClashesShown)
			{
				Ui.Text(holder, StudioText.Plural("mod.settings.clash_more", clashes.Count - ClashesShown), 18f, false, "muted");
			}
		}

		/// <summary>An id shared with another mod in words: what it is, the id and the other mod.</summary>
		public static string ClashWords(ModClash clash)
		{
			switch (clash.Kind)
			{
				case ClashKind.Character:
					return StudioText.Get("mod.settings.clash_character", ("id", clash.Id), ("mod", clash.Other.Name));
				case ClashKind.Ability:
					return StudioText.Get("mod.settings.clash_ability", ("id", clash.Id), ("mod", clash.Other.Name));
				default:
					return StudioText.Get("mod.settings.clash_look", ("id", clash.Id), ("mod", clash.Other.Name));
			}
		}

		/// <summary>Sharp pixels for all the mod's pictures (mod.json "filter": "point"): a box to tick, and what it does; a look, stage or particle layer can still say otherwise on the effects screen.</summary>
		private void Sharp(ModManifestDraft draft)
		{
			Heading(StudioText.Get("mod.settings.sharp"), StudioText.Get("mod.settings.sharp_text"));
			bool on = draft.Sharp;
			HorizontalLayoutGroup row = Ui.Row(holder, 10f, null, "Mod sharp pixels");
			row.childAlignment = TextAnchor.MiddleLeft;
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 28f, 28f);
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("mod.settings.sharp_toggle"), 20f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() => Change(d => d.SetSharp(!on)));
		}

		/// <summary>The most uses a need's row lists (the rest counted).</summary>
		public const int UsesShown = 3;

		private string needsProblem;

		/// <summary>The mods it needs (kept by Mod Studio: ModNeeds): the last change to them in a line with Undo; each with the versions that work typed beside it and Remove (refused while the mod uses it, with what), what the mod uses of it (or that the modder added it), and when the folder has a newer version than it was last checked with, that, with Checked (and Checked raising its lowest version to the new one), said plainly when the new version is outside the range; the mods it uses but doesn't say it needs (taken out with Undo: Add it back; or needing this mod themselves); then a typed id or a click on another mod of the folder to add one by hand.</summary>
		private void Needs(ModManifestDraft draft, List<StudioMod> others)
		{
			Heading(StudioText.Get("mod.settings.needs"), StudioText.Get("mod.settings.needs_text"));
			NeedsChange last = ModNeeds.Last(modRoot);
			if (last != null && !string.IsNullOrEmpty(last.Line))
			{
				HorizontalLayoutGroup lastRow = Ui.Row(holder, 10f, null, "Need change");
				lastRow.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI line = Ui.Text(lastRow.transform, last.Line, 18f, false, "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(line, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(lastRow.transform, StudioText.Get("mod.settings.undo_need"), () => UndoNeeds(), ButtonKind.Plain, 90f, 40f).name = "Undo need change";
			}
			List<ModUsesOf> uses = ModUses.Of(modRoot);
			NeedRecord record = NeedRecord.Read(modRoot);
			List<NeedUpdate> updates = ModNeeds.Updates(modRoot);
			List<ModNeed> needs = draft.Dependencies;
			foreach (ModNeed need in needs)
			{
				string id = need.Id;
				ModUsesOf used = uses.FirstOrDefault(u => u.Mod.Id == id);
				HorizontalLayoutGroup row = Ui.Row(holder, 10f, null, "Need " + id);
				row.childAlignment = TextAnchor.UpperLeft;
				TextMeshProUGUI name = Ui.Text(row.transform, Shown(id, others), 20f, true, "text", TextAlignmentOptions.MidlineLeft);
				LayoutElement nameSize = Ui.Size(name, 240f, 44f, 1f);
				nameSize.minWidth = 0f;
				TypedBox.Text(row.transform, "Range " + id, StudioText.Get("mod.settings.range_label"), need.Range, typed => Change(d => d.SetRange(id, typed)), 200f, 19f, StudioText.Get("mod.settings.range_hint"));
				WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.remove"), () => RemoveNeed(id, used), ButtonKind.Plain, 90f, 40f).name = "Remove need " + id;
				NeedAbout(id, used, record.Need(id));
				NeedUpdate update = updates.FirstOrDefault(u => u.Id == id);
				if (update != null)
				{
					NeedUpdateRow(update);
				}
			}
			foreach (ModUsesOf used in uses.Where(u => needs.All(n => n.Id != u.Mod.Id) && (record.LeftOut(u.Mod.Id) != null || ModNeeds.NeedsBack(modRoot, u.Mod.Id))))
			{
				string id = used.Mod.Id;
				string use = ModUses.Words(used.Uses[0], used.Mod, modRoot);
				bool leftOut = record.LeftOut(id) != null;
				HorizontalLayoutGroup row = Ui.Row(holder, 10f, null, (leftOut ? "Left out " : "Cycle ") + id);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, leftOut ? StudioText.Get("mod.settings.left_out", ("mod", used.Mod.Name), ("use", use)) : StudioText.Get("mod.settings.cycle", ("mod", used.Mod.Name), ("use", use)), 18f, false, "error", TextAlignmentOptions.MidlineLeft);
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				if (leftOut)
				{
					WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.add_back"), () => Change(d => d.AddDependency(id, ModNeeds.RangeFor(used.Mod.Version)), () => ModNeeds.AddedByHand(modRoot, id)), ButtonKind.Plain, 140f, 40f).name = "Add back " + id;
				}
			}
			if (needs.Count == 0)
			{
				Ui.Text(holder, StudioText.Get("mod.settings.none"), 19f, false, "muted");
			}
			if (!string.IsNullOrEmpty(needsProblem))
			{
				Ui.Text(holder, needsProblem, 18f, false, "error").name = "Need problem";
				needsProblem = null;
			}
			Adder("Add need", StudioText.Get("mod.settings.add_need"), others.Where(m => needs.All(n => n.Id != m.Id)), id => Change(d => d.AddDependency(id), () => ModNeeds.AddedByHand(modRoot, id)));
		}

		/// <summary>What a need is there for, under its row: what the mod uses of it (UsesShown of them, the rest counted), else that the modder added it by hand.</summary>
		private void NeedAbout(string id, ModUsesOf used, NeedNote note)
		{
			if (used == null || used.Uses.Count == 0)
			{
				Ui.Text(holder, StudioText.Get("mod.settings.need_by_hand"), 17f, false, "muted").name = "Need uses " + id;
				return;
			}
			List<string> lines = used.Uses.Take(UsesShown).Select(u => StudioText.Sentence(ModUses.Words(u, used.Mod, modRoot))).ToList();
			if (used.Uses.Count > UsesShown)
			{
				lines.Add(StudioText.Plural("mod.settings.need_uses_more", used.Uses.Count - UsesShown));
			}
			if (note?.ByHand == true)
			{
				lines.Add(StudioText.Get("mod.settings.need_by_hand"));
			}
			string about = string.Join("\n", lines);
			Ui.Text(holder, about, 17f, false, "muted").name = "Need uses " + id;
		}

		/// <summary>A needed mod newer in the folder than it was last checked with: what changed (plainly when outside the versions that work), with Checked, and (inside them) Checked raising its lowest version to the new one.</summary>
		private void NeedUpdateRow(NeedUpdate update)
		{
			string id = update.Id;
			Ui.Text(holder, update.Outside ? StudioText.Get("mod.settings.need_outside", ("mod", update.Name), ("now", update.Now), ("range", update.Range)) : StudioText.Get("mod.settings.need_update", ("mod", update.Name), ("now", update.Now), ("checked", update.Checked)), 18f, false, update.Outside ? "error" : "text").name = "Need update " + id;
			HorizontalLayoutGroup row = Ui.Row(holder, 10f, null, "Need update buttons " + id);
			row.childAlignment = TextAnchor.MiddleLeft;
			WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.checked"), () => MarkChecked(id, false), ButtonKind.Primary, 120f, 40f).name = "Checked " + id;
			if (!update.Outside)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.checked_raise", ("now", update.Now)), () => MarkChecked(id, true), ButtonKind.Plain, 260f, 40f).name = "Checked raise " + id;
			}
			Ui.Space(row.transform);
		}

		/// <summary>Marks a need checked with the version in the folder (ModNeeds.Checked), its lowest version raised to it when raise; laid out again.</summary>
		public bool MarkChecked(string id, bool raise)
		{
			bool done = ModNeeds.Checked(modRoot, id, raise) != null;
			if (done)
			{
				Written?.Invoke();
				StudioSound.Play("click");
			}
			Refill();
			return done;
		}

		/// <summary>Takes back the last change to the mods it needs (ModNeeds.Undo); laid out again, why not said under the needs.</summary>
		public bool UndoNeeds()
		{
			string why = ModNeeds.Undo(modRoot);
			needsProblem = why;
			if (why == null)
			{
				Written?.Invoke();
				StudioSound.Play("click");
			}
			Refill();
			return why == null;
		}

		/// <summary>Takes a need out, unless the mod uses it (refused with the first thing that does: put one of the mod's own in its place first); null when taken out, else why not.</summary>
		public string RemoveNeed(string id, ModUsesOf used = null)
		{
			used = used ?? ModUses.Of(modRoot).FirstOrDefault(u => u.Mod.Id == id);
			if (used != null && used.Uses.Count > 0)
			{
				string why = StudioText.Sentence(StudioText.Get("mod.settings.need_in_use", ("use", ModUses.Words(used.Uses[0], used.Mod, modRoot)), ("mod", used.Mod.Name)));
				needsProblem = why;
				Refill();
				return why;
			}
			return Change(d =>
			{
				d.RemoveDependency(id);
				return null;
			}, () => ModNeeds.RemovedByHand(modRoot, id));
		}

		private void After(ModManifestDraft draft, List<StudioMod> others)
		{
			Heading(StudioText.Get("mod.settings.after"), StudioText.Get("mod.settings.after_text"));
			List<string> after = draft.LoadAfter;
			if (after.Count == 0)
			{
				Ui.Text(holder, StudioText.Get("mod.settings.none"), 19f, false, "muted");
			}
			else
			{
				FlowLayout chips = SentenceView.Flow(holder, "Loads after");
				chips.wordGap = 8f;
				chips.lineGap = 6f;
				foreach (string id in after)
				{
					string taken = id;
					WorkbenchUi.Small(chips.transform, StudioText.Get("mod.settings.chip", ("name", Shown(id, others))), () => Change(d =>
					{
						d.RemoveLoadAfter(taken);
						return null;
					}), ButtonKind.Plain, 80f, 40f).name = "After " + id;
				}
			}
			Adder("Add after", StudioText.Get("mod.settings.add_after"), others.Where(m => !after.Contains(m.Id)), id => Change(d => d.AddLoadAfter(id)));
		}

		private void Renames(ModManifestDraft draft)
		{
			Heading(StudioText.Get("mod.settings.renames"), StudioText.Get("mod.settings.renames_text"));
			List<(string from, string to)> renames = draft.SaveRenames;
			foreach ((string from, string to) in renames)
			{
				string old = from;
				HorizontalLayoutGroup row = Ui.Row(holder, 10f, null, "Rename " + from);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("mod.settings.rename_row", ("from", from), ("to", to)), 20f, false, "text", TextAlignmentOptions.MidlineLeft);
				LayoutElement wordsSize = Ui.Size(words, flexibleWidth: 1f);
				wordsSize.minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.remove"), () => Change(d =>
				{
					d.RemoveRename(old);
					return null;
				}), ButtonKind.Plain, 90f, 40f).name = "Remove rename " + from;
			}
			if (renames.Count == 0)
			{
				Ui.Text(holder, StudioText.Get("mod.settings.none"), 19f, false, "muted");
			}
			HorizontalLayoutGroup add = Ui.Row(holder, 10f, null, "Add rename");
			TMP_InputField oldField = Field(add.transform, "Rename from", StudioText.Get("mod.settings.rename_from_hint"));
			TextMeshProUGUI arrow = Ui.Text(add.transform, StudioText.Get("mod.settings.rename_arrow"), 20f, false, "muted", TextAlignmentOptions.Center);
			Ui.Size(arrow).minWidth = arrow.preferredWidth;
			TMP_InputField newField = Field(add.transform, "Rename to", StudioText.Get("mod.settings.rename_to_hint"));
			ThemedButton go = WorkbenchUi.Small(add.transform, StudioText.Get("mod.settings.rename_add"), null, ButtonKind.Plain, 90f, 40f);
			go.name = "Add rename";
			TextMeshProUGUI problem = Ui.Text(holder, "", 17f, false, "error");
			problem.name = "Rename problem";
			problem.gameObject.SetActive(false);
			go.onClick.AddListener(() => AddRename(oldField.text, newField.text, problem));
			newField.onSubmit.AddListener(text => AddRename(oldField.text, text, problem));
		}

		/// <summary>The game's credits (B10): who made the mod (its author) and its lines, one field each, Add a line, an emptied line taken out; the game lists the loaded mods first, each with its name, version and author, then its lines under its name.</summary>
		private void Credits(ModManifestDraft draft)
		{
			Heading(StudioText.Get("mod.settings.credits"), StudioText.Get("mod.settings.credits_text"));
			HorizontalLayoutGroup row = Ui.Row(holder, 12f, null, "Author row");
			row.childAlignment = TextAnchor.UpperLeft;
			Label(row.transform, StudioText.Get("mod.settings.author"));
			TypedBox.Text(row.transform, "Mod author", null, draft.Author, typed => Change(d => d.SetAuthor(typed)), -1f, 20f, StudioText.Get("mod.settings.author_hint"));
			List<string> lines = draft.CreditLines;
			for (int i = 0; i < lines.Count; i++)
			{
				int at = i;
				TypedBox.Text(holder, "Credit " + i, null, lines[i], typed => Change(d =>
				{
					List<string> changed = d.CreditLines;
					if (at < changed.Count)
					{
						changed[at] = typed;
					}
					return d.SetCreditLines(changed);
				}), -1f, 19f, StudioText.Get("mod.settings.credit_hint"));
			}
			HorizontalLayoutGroup add = Ui.Row(holder, 10f, null, "Add credit row");
			WorkbenchUi.Small(add.transform, StudioText.Get("mod.settings.add_credit"), () => Change(d => d.SetCreditLines(d.CreditLines.Concat(new[] { StudioText.Get("mod.settings.new_credit") }))), ButtonKind.Plain, 160f, 40f).name = "Add credit";
			Ui.Space(add.transform);
		}

		/// <summary>Adds the rename typed into the card's two fields (as Add does); whether it was written, else why not under them.</summary>
		public bool AddRename(string from, string to, TextMeshProUGUI problem = null)
		{
			string why = Change(d => d.AddRename(from, to));
			if (problem != null)
			{
				problem.text = why ?? "";
				problem.gameObject.SetActive(why != null);
			}
			return why == null;
		}

		/// <summary>A typed id to add, and a chip for each of the folder's other mods not added yet.</summary>
		private void Adder(string name, string label, IEnumerable<StudioMod> offered, Func<string, string> add)
		{
			TypedBox.Text(holder, name, label, "", typed => add(typed), 260f, 19f, StudioText.Get("mod.settings.id_hint"));
			List<StudioMod> mods = offered.ToList();
			if (mods.Count == 0)
			{
				return;
			}
			FlowLayout picks = SentenceView.Flow(holder, name + " picks");
			picks.wordGap = 8f;
			picks.lineGap = 6f;
			foreach (StudioMod mod in mods)
			{
				string id = mod.Id;
				ThemedButton pick = WorkbenchUi.Small(picks.transform, StudioText.Get("mod.settings.pick", ("name", mod.Name)), () => add(id), ButtonKind.Plain, 80f, 38f);
				pick.name = name + " " + id;
				Ui.Tooltip(pick, id);
			}
		}

		private void Heading(string text, string about)
		{
			Ui.Text(holder, text, 21f, true, "text");
			Ui.Text(holder, about, 18f, false, "muted");
		}

		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, 21f, true, "text", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			LayoutElement size = Ui.Size(label, label.preferredWidth + 4f, 44f);
			size.minWidth = size.preferredWidth;
		}

		private static TMP_InputField Field(Transform row, string name, string hint)
		{
			TMP_InputField field = Ui.TextField(row, hint, "", null);
			field.name = name;
			field.pointSize = 19f;
			if (field.textComponent != null)
			{
				field.textComponent.fontSize = 19f;
			}
			if (field.placeholder is TMP_Text placeholder)
			{
				placeholder.fontSize = 17f;
			}
			LayoutElement size = Ui.Size(field, 200f, 42f, 1f);
			size.minWidth = 120f;
			return field;
		}

		/// <summary>A mod's id as the card shows it: the folder's mod's name with its id, else the id (and that it isn't in this folder).</summary>
		private static string Shown(string id, List<StudioMod> others)
		{
			StudioMod found = others.FirstOrDefault(m => m.Id == id);
			return found == null ? StudioText.Get("mod.settings.not_here", ("id", id)) : found.Name == id ? id : StudioText.Get("mod.settings.named", ("name", found.Name), ("id", id));
		}

		/// <summary>Makes a change to the mod.json (null when taken, else why not), writes it and lays the card out again (next frame while playing, so a field's own event finishes first); returns why it wasn't taken or written, or null; after is called once written.</summary>
		private string Change(Func<ModManifestDraft, string> change, Action after = null)
		{
			ModManifestDraft draft = ModManifestDraft.Read(modRoot, out string unreadable);
			if (draft == null)
			{
				return StudioText.Sentence(unreadable);
			}
			string why = change(draft);
			if (why != null)
			{
				return why;
			}
			said = draft.Save(modRoot);
			if (said != null)
			{
				Refill();
				return said;
			}
			after?.Invoke();
			Written?.Invoke();
			StudioSound.Play("click");
			Refill();
			return null;
		}

		private void Refill()
		{
			if (Application.isPlaying && app != null)
			{
				app.StartCoroutine(NextFrame());
				return;
			}
			Fill();
		}

		private IEnumerator NextFrame()
		{
			yield return null;
			Fill();
			if (holder != null)
			{
				LayoutRebuilder.MarkLayoutForRebuild(holder);
			}
		}
	}
}
