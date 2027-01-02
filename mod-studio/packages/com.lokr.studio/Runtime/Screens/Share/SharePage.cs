using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Share;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Share this mod (B9), reached from the mod page: in one scrolling column, its name and version as players read them in the game's Mods menu (written into mod.json as typed; Raise to the next version; its id never changes), what it offers (its tags worked out from its files, the tags the modder chooses and the mature question: ShareTags, written into mod.json), every check of every thing in it run on its files as saved (ShareChecks, its needs kept first, a progress bar while they run, Check again), what they found with errors first and notes last, each with where it is and the way there (its needs on the mod page's needs card, with Checked for a need updated since it was checked; its character on the workbench with its problems shown, or the fix carried out; its ability's screen; its look's; its script in the code editor; its adventure's, atlas's or map's screen; a file shown in the file browser), and the zip: what goes in and what is left out, the folder it is saved in (Change…), "share anyway" for warnings only, and Make the zip, refused with the reason while an error is left; once written, the zip shown in the file browser (never in a test or picture run) and remembered as shared; under it, Publish to a mod server (SharePage.Publish.cs).</summary>
	public sealed partial class SharePage : StudioPage, IModPage
	{
		private StudioMod mod;

		private StudioApp app;

		private ShareReport report;

		private bool checking;

		private bool shareAnyway;

		private string zip;

		private string zipProblem;

		private string folder;

		private string settingsProblem;

		private float progress;

		private string doing = "";

		private RectTransform bar;

		private TextMeshProUGUI doingText;

		private ScrollRect scroll;

		private float kept = 1f;

		/// <summary>The page sharing a mod; its checks start when it is first laid out.</summary>
		public SharePage(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("share.title", ("mod", mod.Name));

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>The mod's folder (Report a bug offers its files from here).</summary>
		public string ModRoot => mod.Root;

		/// <summary>What the checks found, once they ran to their end (null before).</summary>
		public ShareReport Report => report != null && report.Done ? report : null;

		/// <summary>Whether the checks are running now.</summary>
		public bool Checking => checking;

		/// <summary>The zip written last, or null.</summary>
		public string Zip => zip;

		/// <summary>Whether the modder shares with warnings left.</summary>
		public bool ShareAnyway
		{
			get => shareAnyway;
			set => shareAnyway = value;
		}

		/// <summary>The folder the zip is saved in.</summary>
		public string Folder => folder ?? (folder = ShareNotes.Folder(mod.Root));

		/// <summary>Why the zip can't be made now (a sentence), or null.</summary>
		public string Refusal => checking ? StudioText.Get("share.why.checking") : ShareNotes.Refusal(report, shareAnyway);

		/// <summary>Lays out the heading, the card of its name and version, the checks' card and the zip's card, in one column scrolling as a whole (where it was scrolled to kept across a new layout); starts the checks when they haven't run. The Publish card is last.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			mod = StudioMods.Read(mod.Root) ?? mod;
			if (report == null && !checking && !Application.isPlaying)
			{
				CheckNow();
			}
			scroll = Ui.List(page, out RectTransform column, 18f);
			scroll.name = "Share page";
			Ui.Stretch((RectTransform)scroll.transform);
			Heading(column);
			Players(column);
			TagsCard(column);
			Checks(column);
			ZipCard(column);
			PublishCard(column);
			scroll.verticalNormalizedPosition = kept;
			if (report == null && !checking)
			{
				Check();
			}
		}

		/// <summary>The heading: what the page does, and the way back to the mod's page.</summary>
		private void Heading(RectTransform column)
		{
			HorizontalLayoutGroup head = Ui.Row(column, 16f, null, "Heading");
			head.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(words.transform, StudioText.Get("share.heading", ("mod", mod.Name)), 40f, true, "onBackground"), 2);
			Ui.Text(words.transform, StudioText.Get("share.subtitle"), Ui.BodySize, false, "onBackgroundMuted");
			UiAnchors.Register("page.back", Ui.Button(head.transform, StudioText.Get("share.back"), Back, ButtonKind.Plain)).name = "Back to the mod";
		}

		/// <summary>Back to the mod's page.</summary>
		public void Back()
		{
			StudioMod read = StudioMods.Read(mod.Root);
			app.Show(read != null ? (StudioPage)new ModPage(read) : new ModsPage(Path.GetDirectoryName(mod.Root)));
		}

		/// <summary>The card of what players read: its name and version typed (each written into mod.json at once, refused with the reason under them), Raise to the next version, the version last shared, and that its id stays.</summary>
		private void Players(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 10f);
			card.name = "How players see it";
			UiAnchors.Register("share.players", card);
			Ui.Text(card.transform, StudioText.Get("share.players.title"), 26f, true, "text");
			Ui.Text(card.transform, StudioText.Get("share.players.text"), Ui.BodySize - 4f, false, "muted");
			ModManifestDraft manifest = ModManifestDraft.Read(mod.Root, out string unreadable);
			if (manifest == null)
			{
				Ui.Text(card.transform, StudioText.Sentence(unreadable), Ui.BodySize - 2f, false, "error");
				return;
			}
			HorizontalLayoutGroup nameRow = Ui.Row(card.transform, 12f, null, "Name row");
			nameRow.childAlignment = TextAnchor.UpperLeft;
			Label(nameRow.transform, StudioText.Get("share.players.name"));
			TypedBox.Text(nameRow.transform, "Share name", null, manifest.Name, typed => Write(d => d.SetName(typed)), 360f, 20f, StudioText.Get("share.players.name_hint"));
			Ui.Space(nameRow.transform);
			HorizontalLayoutGroup versionRow = Ui.Row(card.transform, 12f, null, "Version row");
			versionRow.childAlignment = TextAnchor.UpperLeft;
			Label(versionRow.transform, StudioText.Get("share.players.version"));
			UiAnchors.Register("share.version", TypedBox.Text(versionRow.transform, "Share version", null, manifest.Version, typed => Write(d => d.SetVersion(typed)), 200f, 20f, StudioText.Get("mod.settings.version_hint")).Root);
			string next = ShareNotes.Next(manifest.Version);
			WorkbenchUi.Small(versionRow.transform, StudioText.Get("share.players.raise", ("version", next)), () =>
			{
				settingsProblem = Write(d => d.SetVersion(next));
				Again();
			}, ButtonKind.Plain, 120f, 44f).name = "Raise version";
			Ui.Space(versionRow.transform);
			string last = ShareNotes.LastShared(mod.Root);
			Ui.Text(card.transform, last == null ? StudioText.Get("share.players.never") : StudioText.Get("share.players.last", ("version", last)), Ui.BodySize - 4f, false, last == manifest.Version ? "error" : "muted").name = "Last shared";
			Ui.Text(card.transform, StudioText.Get("share.players.id", ("id", mod.Id)), Ui.BodySize - 4f, false, "muted");
			if (settingsProblem != null)
			{
				Ui.Text(card.transform, settingsProblem, Ui.BodySize - 4f, false, "error").name = "Share settings problem";
			}
		}

		/// <summary>The card of what the mod offers: its tags worked out from its files (ShareTags.WorkedOut, as the game and the server's catalog tool work them out), the tags the modder chooses from the game's list (pressing one chooses it or takes it back), and the mature question (gore, nudity or strong language: Yes or No), each written into mod.json at once.</summary>
		private void TagsCard(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 10f);
			card.name = "What it offers";
			Ui.Text(card.transform, StudioText.Get("share.tags.title"), 26f, true, "text");
			System.Collections.Generic.List<string> worked = ShareTags.WorkedOut(mod.Root);
			string holds = worked.Count == 0 ? StudioText.Get("share.tags.holds_none") : StudioText.Get("share.tags.holds", ("tags", string.Join(" \u00b7 ", worked.Select(TagWords))));
			Ui.Text(card.transform, holds, Ui.BodySize - 2f, false, "text").name = "Worked out";
			Ui.Text(card.transform, StudioText.Get("share.tags.holds_note"), Ui.BodySize - 4f, false, "muted");
			Ui.Text(card.transform, StudioText.Get("share.tags.choose"), 20f, true, "text");
			System.Collections.Generic.List<string> chosen = ShareTags.Chosen(mod.Root);
			HorizontalLayoutGroup row = null;
			for (int i = 0; i < Ironhide.Legends.Model.Content.ModTags.Chosen.Count; i++)
			{
				if (i % 4 == 0)
				{
					row = Ui.Row(card.transform, 10f, null, "Tags row " + (i / 4));
					row.childAlignment = TextAnchor.MiddleLeft;
				}
				string tag = Ironhide.Legends.Model.Content.ModTags.Chosen[i];
				bool on = chosen.Contains(tag);
				WorkbenchUi.Small(row.transform, TagWords(tag), () =>
				{
					settingsProblem = ShareTags.Choose(mod.Root, tag, !on);
					Again();
				}, on ? ButtonKind.Primary : ButtonKind.Plain, 170f, 42f).name = "Tag " + tag;
			}
			Ui.Text(card.transform, StudioText.Get("share.tags.mature"), 20f, true, "text");
			bool? mature = ShareTags.Mature(mod.Root);
			HorizontalLayoutGroup answer = Ui.Row(card.transform, 10f, null, "Mature row");
			answer.childAlignment = TextAnchor.MiddleLeft;
			WorkbenchUi.Small(answer.transform, StudioText.Get("share.tags.mature_yes"), () =>
			{
				settingsProblem = ShareTags.Answer(mod.Root, true);
				Again();
			}, mature == true ? ButtonKind.Primary : ButtonKind.Plain, 120f, 42f).name = "Mature yes";
			WorkbenchUi.Small(answer.transform, StudioText.Get("share.tags.mature_no"), () =>
			{
				settingsProblem = ShareTags.Answer(mod.Root, false);
				Again();
			}, mature == false ? ButtonKind.Primary : ButtonKind.Plain, 120f, 42f).name = "Mature no";
			Ui.Space(answer.transform);
			string said;
			if (mature == true)
			{
				said = StudioText.Get("share.tags.mature_said_yes");
			}
			else if (mature == false)
			{
				said = StudioText.Get("share.tags.mature_said_no");
			}
			else
			{
				said = StudioText.Get("share.tags.mature_unanswered");
			}
			Ui.Text(card.transform, said, Ui.BodySize - 4f, false, "muted").name = "Mature answer";
		}

		/// <summary>A tag's words in Mod Studio's language (the same words as the game's MODS_TAG_ texts), its id for a tag Mod Studio doesn't know.</summary>
		public static string TagWords(string tag)
		{
			switch (tag)
			{
				case "characters": return StudioText.Get("share.tag.characters");
				case "abilities": return StudioText.Get("share.tag.abilities");
				case "effects": return StudioText.Get("share.tag.effects");
				case "adventures": return StudioText.Get("share.tag.adventures");
				case "atlases": return StudioText.Get("share.tag.atlases");
				case "maps": return StudioText.Get("share.tag.maps");
				case "quests": return StudioText.Get("share.tag.quests");
				case "encounters": return StudioText.Get("share.tag.encounters");
				case "items": return StudioText.Get("share.tag.items");
				case "sounds": return StudioText.Get("share.tag.sounds");
				case "translations": return StudioText.Get("share.tag.translations");
				case "interface": return StudioText.Get("share.tag.interface");
				case "csharp": return StudioText.Get("share.tag.csharp");
				case "cosmetic": return StudioText.Get("share.tag.cosmetic");
				case "story": return StudioText.Get("share.tag.story");
				case "hard": return StudioText.Get("share.tag.hard");
				case "easy": return StudioText.Get("share.tag.easy");
				case "humor": return StudioText.Get("share.tag.humor");
				case "overhaul": return StudioText.Get("share.tag.overhaul");
				case "balance": return StudioText.Get("share.tag.balance");
				case "quality-of-life": return StudioText.Get("share.tag.quality_of_life");
				default: return tag;
			}
		}

		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, 20f, true, "text", TextAlignmentOptions.MidlineLeft);
			LayoutElement size = Ui.Size(label, 140f, 44f);
			size.minWidth = 140f;
		}

		/// <summary>Changes mod.json as typed (ModManifestDraft, whole or not at all); once written, the checks run again and the page is laid out again a frame later; returns why not (nothing changed), or null.</summary>
		private string Write(Func<ModManifestDraft, string> change)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(mod.Root, out string unreadable);
			string why = manifest == null ? StudioText.Sentence(unreadable) : change(manifest) ?? manifest.Save(mod.Root);
			if (why != null)
			{
				return why;
			}
			settingsProblem = null;
			zip = null;
			report = null;
			StudioSound.Play("click");
			if (Application.isPlaying && app != null)
			{
				app.StartCoroutine(NextFrame());
			}
			else
			{
				Again();
			}
			return null;
		}

		private IEnumerator NextFrame()
		{
			yield return null;
			Again();
		}

		/// <summary>The checks' card: while they run, a progress bar and what they check now; then how many errors and warnings (or none), Check again, and each finding's row, errors first.</summary>
		private void Checks(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 8f);
			card.name = "Checks";
			UiAnchors.Register("share.checks", card);
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Checks heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI title = Ui.Text(top.transform, StudioText.Get("share.checks.title"), 26f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f);
			if (!checking)
			{
				WorkbenchUi.Small(top.transform, StudioText.Get("share.checks.again"), () =>
				{
					report = null;
					Again();
				}, ButtonKind.Plain, 140f, 42f).name = "Check again";
			}
			Ui.Text(card.transform, StudioText.Get("share.checks.text"), Ui.BodySize - 4f, false, "muted");
			if (checking || report == null)
			{
				RectTransform track = Ui.Fill(card.transform, "shade", 1f, "Progress").rectTransform;
				Ui.Size(track, -1f, 24f).minHeight = 24f;
				bar = Ui.Fill(track, "accent", 1f, "Done").rectTransform;
				bar.anchorMin = Vector2.zero;
				bar.anchorMax = new Vector2(progress, 1f);
				bar.offsetMin = bar.offsetMax = Vector2.zero;
				doingText = Ui.Text(card.transform, doing, Ui.BodySize - 4f, false, "muted");
				doingText.name = "Doing";
				TextLines.Cap(doingText, 2);
				return;
			}
			string state = report.Findings.Count == 0 ? StudioText.Get("share.checks.clean") : StudioText.Get("share.checks.found", ("errors", StudioText.Plural("share.checks.errors", report.Errors)), ("warnings", StudioText.Plural("share.checks.warnings", report.Warnings)));
			Ui.Text(card.transform, state, 22f, true, report.Errors > 0 ? "error" : report.Findings.Count == 0 ? "ok" : "text").name = "Checks state";
			foreach (ShareFinding finding in report.Findings)
			{
				Row(card.transform, finding);
			}
		}

		/// <summary>A finding's row: Error or Warning, its words, where it is (the thing and the part), and its ways there: Open (its screen), its fix, or Show (a file).</summary>
		private void Row(Transform card, ShareFinding finding)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 12f, Ui.Pad(0, 0, 6, 6), "Finding " + finding.Code);
			row.childAlignment = TextAnchor.MiddleLeft;
			string levelWords;
			if (finding.Level == ShareLevel.Error)
			{
				levelWords = StudioText.Get("share.level.error");
			}
			else if (finding.Level == ShareLevel.Warning)
			{
				levelWords = StudioText.Get("share.level.warning");
			}
			else
			{
				levelWords = StudioText.Get("share.level.note");
			}
			TextMeshProUGUI level = Ui.Text(row.transform, levelWords, 17f, true, finding.Level == ShareLevel.Error ? "error" : finding.Level == ShareLevel.Note ? "muted" : "text", TextAlignmentOptions.MidlineLeft);
			LayoutElement levelSize = Ui.Size(level, 96f);
			levelSize.minWidth = 96f;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f);
			TextLines.Cap(Ui.Text(words.transform, finding.Text, 19f, false, "text"), 4);
			string where = Where(finding);
			if (!string.IsNullOrEmpty(where))
			{
				TextMeshProUGUI said = Ui.Text(words.transform, where, 16f, false, "muted");
				said.name = "Where";
				TextLines.Cap(said, 2);
			}
			string fix = finding.Problem != null ? CharacterWords.Fix(finding.Problem) : null;
			if (!string.IsNullOrEmpty(fix))
			{
				ShareFinding fixing = finding;
				WorkbenchUi.Small(row.transform, fix, () => OpenCharacter(fixing, true), ButtonKind.Plain, 110f, 40f).name = "Fix " + finding.Code;
			}
			if (finding.Code == ShareChecks.NeedUpdate && finding.Id != null)
			{
				string need = finding.Id;
				WorkbenchUi.Small(row.transform, StudioText.Get("mod.settings.checked"), () =>
				{
					ModNeeds.Checked(mod.Root, need);
					report = null;
					Again();
				}, ButtonKind.Primary, 110f, 40f).name = "Checked " + need;
			}
			string open = OpenWords(finding);
			if (open != null)
			{
				ShareFinding opening = finding;
				WorkbenchUi.Small(row.transform, open, () => Open(opening), ButtonKind.Plain, 100f, 40f).name = "Open " + (finding.Id ?? finding.Code);
			}
		}

		/// <summary>Where a finding is, in words: its kind of thing and name, and the part ("Character Grub · Body"), or null for the mod's settings.</summary>
		public static string Where(ShareFinding finding)
		{
			string thing;
			switch (finding.Where)
			{
				case ShareWhere.Character: thing = finding.Name == null ? null : StudioText.Get("share.where.character", ("name", finding.Name)); break;
				case ShareWhere.Ability: thing = StudioText.Get("share.where.ability", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Effect: thing = StudioText.Get("share.where.effect", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Sound: thing = StudioText.Get("share.where.sound", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Script: thing = finding.File == null ? null : StudioText.Get("share.where.script", ("file", finding.File), ("line", finding.Line)); break;
				case ShareWhere.Files: thing = finding.Id == null ? null : StudioText.Get("share.where.file", ("file", finding.Id)); break;
				case ShareWhere.Adventure: thing = finding.Id == null ? null : StudioText.Get("share.where.adventure", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Atlas: thing = finding.Id == null ? null : finding.Id == Ironhide.Legends.Model.Metagame.Adventures.AtlasConfig.MainId ? StudioText.Get("share.where.game_atlas") : StudioText.Get("share.where.atlas", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Map: thing = finding.Id == null ? null : StudioText.Get("share.where.map", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Quest: thing = finding.Id == null ? null : StudioText.Get("share.where.quest", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Encounter: thing = finding.Id == null ? null : StudioText.Get("share.where.encounter", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Battlefield: thing = finding.Id == null ? null : StudioText.Get("share.where.battlefield", ("name", finding.Name ?? finding.Id)); break;
				case ShareWhere.Needs: thing = StudioText.Get("share.where.needs", ("name", finding.Name ?? finding.Id ?? "")); break;
				default: thing = StudioText.Get("share.where.settings"); break;
			}
			return thing == null ? null : string.IsNullOrEmpty(finding.Part) ? thing : StudioText.Get("share.where.part", ("thing", thing), ("part", finding.Part));
		}

		/// <summary>The words of a finding's way there, or null when it has none (the settings, which are on this page).</summary>
		private static string OpenWords(ShareFinding finding)
		{
			switch (finding.Where)
			{
				case ShareWhere.Character: return finding.Id == null ? null : StudioText.Get("common.open");
				case ShareWhere.Ability:
				case ShareWhere.Effect:
				case ShareWhere.Adventure:
				case ShareWhere.Atlas:
				case ShareWhere.Map:
				case ShareWhere.Encounter:
				case ShareWhere.Battlefield: return finding.Id == null ? null : StudioText.Get("common.open");
				case ShareWhere.Script: return finding.File == null ? null : StudioText.Get("share.open_script");
				case ShareWhere.Needs: return StudioText.Get("share.open_needs");
				case ShareWhere.Files:
				case ShareWhere.Sound: return finding.Path == null ? null : StudioText.Get("share.show_file");
				default: return null;
			}
		}

		/// <summary>Goes to a finding: its character on the workbench, its ability's or look's screen, its script in the code editor, its adventure's, atlas's, map's, encounter's or battlefield's screen, its file in the file browser.</summary>
		public void Open(ShareFinding finding)
		{
			kept = scroll != null ? scroll.verticalNormalizedPosition : 1f;
			switch (finding.Where)
			{
				case ShareWhere.Character:
					OpenCharacter(finding, false);
					break;
				case ShareWhere.Needs:
					app.Show(new ModPage(StudioMods.Read(mod.Root) ?? mod) { ShowSettings = true });
					break;
				case ShareWhere.Ability:
					StudioMod back = mod;
					AbilitySentenceScreen.Open(app, mod.Root, finding.Id, null, _ => app.Show(new SharePage(StudioMods.Read(back.Root) ?? back)));
					break;
				case ShareWhere.Effect:
					EffectsScreen.Open(app, mod.Root, finding.Id);
					break;
				case ShareWhere.Script:
					ScriptCard.Open(mod.Root, mod.Id, finding.File, finding.Line, null);
					break;
				case ShareWhere.Adventure:
					AdventureScreen.Open(app, mod.Root, finding.Id);
					break;
				case ShareWhere.Atlas:
					AtlasScreen.Open(app, mod.Root, finding.Id);
					break;
				case ShareWhere.Map:
					MapScreen.Open(app, mod.Root, finding.Id);
					break;
				case ShareWhere.Encounter:
					EncounterScreen.Open(app, mod.Root, finding.Id, Encounters.EncounterFiles.Of(mod.Root).FirstOrDefault(e => e.Id == finding.Id)?.ChangesGame ?? false);
					break;
				case ShareWhere.Battlefield:
					BattlefieldScreen.Open(app, mod.Root, finding.Id);
					break;
				case ShareWhere.Files:
				case ShareWhere.Sound:
					Show(finding.Path);
					break;
			}
		}

		/// <summary>Opens a finding's character on the workbench: its problems' list shown, or the finding's fix carried out there.</summary>
		private void OpenCharacter(ShareFinding finding, bool fix)
		{
			WorkbenchSession session = finding.Id == null ? null : WorkbenchSession.Of(mod.Root, finding.Id, ContentCharacterSource.Game);
			if (session == null)
			{
				return;
			}
			WorkbenchPage page = new WorkbenchPage(session);
			app.Show(page);
			if (fix && finding.Problem != null)
			{
				page.FixProblem(finding.Problem);
			}
			else if (!page.ProblemsOpen)
			{
				page.ToggleProblems();
			}
		}

		/// <summary>The zip's card: what goes in and what is left out, the folder it is saved in with Change…, "share anyway" when only warnings are left, Make the zip (greyed with the reason while it can't be made, the reason under it too), and once made where it is with Show it.</summary>
		private void ZipCard(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 10f);
			card.name = "The zip";
			UiAnchors.Register("share.zip", card);
			Ui.Text(card.transform, StudioText.Get("share.zip.title"), 26f, true, "text");
			(System.Collections.Generic.List<string> keptFiles, System.Collections.Generic.List<string> left) = ShareZip.Files(mod.Root);
			long size = keptFiles.Sum(f => SizeOf(Path.Combine(mod.Root, f)));
			Ui.Text(card.transform, StudioText.Get("share.zip.holds", ("name", ShareZip.FileName(mod.Id, mod.Version)), ("files", StudioText.Plural("share.zip.files", keptFiles.Count + 1)), ("size", StudioReportWords.Size(size)), ("id", mod.Id)), Ui.BodySize - 2f, false, "text").name = "Zip holds";
			Ui.Text(card.transform, left.Count == 0 ? StudioText.Get("share.zip.left_none") : StudioText.Plural("share.zip.left", left.Count), Ui.BodySize - 4f, false, "muted").name = "Zip leaves out";
			HorizontalLayoutGroup where = Ui.Row(card.transform, 12f, null, "Saved in");
			where.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI place = Ui.Text(where.transform, StudioText.Get("share.zip.folder", ("folder", Folder)), Ui.BodySize - 4f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(place, flexibleWidth: 1f);
			TextLines.Cap(place, 2);
			FilePicker.Browse(where.transform, app, () => new FileUse { Id = "share-folder", Title = StudioText.Get("share.zip.pick"), Kind = FilePickKind.Folder, FilterWords = StudioText.Get("picker.filter.folders"), FilterName = StudioText.Get("picker.filter.folders"), Start = Folder, AllowNew = true }, chosen =>
			{
				ShareNotes.SetFolder(chosen);
				folder = chosen;
				Again();
			});
			if (ShareNotes.OnlyWarnings(report) && report.Warnings > 0)
			{
				Anyway(card.transform);
			}
			string why = Refusal;
			ThemedButton make = UiAnchors.Register("share.make", Ui.Button(card.transform, StudioText.Get("share.zip.make"), Make, ButtonKind.Go));
			make.name = "Make the zip";
			make.interactable = why == null;
			Ui.WhyDisabled(make, () => StudioText.Sentence(Refusal ?? ""));
			if (why != null)
			{
				Ui.Text(card.transform, StudioText.Sentence(why), Ui.BodySize - 4f, false, report != null && report.Errors > 0 ? "error" : "muted").name = "Why not";
			}
			if (zipProblem != null)
			{
				Ui.Text(card.transform, zipProblem, Ui.BodySize - 4f, false, "error").name = "Zip problem";
			}
			if (zip != null)
			{
				HorizontalLayoutGroup made = Ui.Row(card.transform, 12f, null, "Zip made");
				made.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(made.transform, StudioText.Get("share.zip.made", ("path", zip)), Ui.BodySize - 2f, true, "ok", TextAlignmentOptions.MidlineLeft);
				Ui.Size(said, flexibleWidth: 1f);
				TextLines.Cap(said, 3);
				WorkbenchUi.Small(made.transform, StudioText.Get("share.show_file"), () => Show(zip), ButtonKind.Plain, 120f, 42f).name = "Show the zip";
				Ui.Text(card.transform, StudioText.Get("share.zip.next"), Ui.BodySize - 4f, false, "muted");
			}
		}

		/// <summary>The "share anyway" checkbox: the zip made with the warnings left.</summary>
		private void Anyway(Transform card)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Share anyway");
			Image box = Ui.Image(row.transform, shareAnyway ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 30f, 30f);
			TextMeshProUGUI label = Ui.Text(row.transform, StudioText.Plural("share.zip.anyway", report.Warnings), 20f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(label, flexibleWidth: 1f);
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				shareAnyway = !shareAnyway;
				StudioSound.Play("switch");
				Again();
			});
			UiAnchors.Register("share.anyway", (RectTransform)row.transform);
		}

		/// <summary>Makes the zip when it can be (ShareZip.Write into the folder), remembers the version shared, says where it is and shows it in the file browser; why not under the card when it can't be written.</summary>
		public void Make()
		{
			if (Refusal != null)
			{
				return;
			}
			try
			{
				zip = ShareZip.Write(mod.Root, Folder);
				zipProblem = null;
				ShareNotes.Shared(mod.Root, mod.Version, zip);
				shareAnyway = false;
				report?.Add(ShareChecks.Shared(mod.Version));
				report?.Sort();
				StudioEvents.Raise("mod.shared", ("mod", mod.Id), ("version", mod.Version));
				Show(zip);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException)
			{
				zip = null;
				zipProblem = StudioText.Sentence(StudioText.Get("share.zip.failed", ("why", exception.Message)));
				Debug.LogWarning("STUDIO_SHARE the zip wasn't written: " + exception.Message);
			}
			Again();
		}

		/// <summary>Shows a file in the file browser (only noted in a test or picture run).</summary>
		private static void Show(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}
			if (StudioReport.TestRun || Application.isBatchMode)
			{
				Debug.Log("STUDIO_SHARE a test or picture run doesn't show " + path);
				return;
			}
			string why = ArtPrograms.Reveal(path);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_SHARE " + path + " couldn't be shown: " + why);
			}
		}

		/// <summary>Runs the checks at once, laying nothing out (outside Play: tests, before the page is laid out).</summary>
		public void CheckNow()
		{
			checking = true;
			report = new ShareReport();
			IEnumerator work = Running(report, false);
			while (work.MoveNext())
			{
			}
		}

		/// <summary>Runs the checks (a slice a frame in Play, all at once outside it), moving the bar, then lays the page out with what they found.</summary>
		public void Check()
		{
			checking = true;
			progress = 0f;
			doing = StudioText.Get("share.doing.mod");
			report = new ShareReport();
			ShareReport running = report;
			IEnumerator work = Running(running, true);
			if (Application.isPlaying && app != null)
			{
				app.StartCoroutine(work);
				return;
			}
			while (work.MoveNext())
			{
			}
		}

		private IEnumerator Running(ShareReport running, bool layOut)
		{
			IEnumerator checks = ShareChecks.Run(mod.Root, running, Moved);
			while (true)
			{
				bool more;
				try
				{
					more = checks.MoveNext();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogError("STUDIO_SHARE the checks stopped: " + exception);
					running.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Settings, Code = "checks_failed", Text = StudioText.Get("share.problem.checks_failed", ("why", exception.Message)) });
					running.Done = true;
					break;
				}
				if (!more)
				{
					break;
				}
				yield return checks.Current;
			}
			if (running != report)
			{
				yield break;
			}
			checking = false;
			StudioEvents.Raise("share.checked", ("errors", running.Errors), ("warnings", running.Warnings));
			if (layOut)
			{
				Again();
			}
		}

		/// <summary>Moves the progress bar and says what the checks check now.</summary>
		private void Moved(float done, string words)
		{
			progress = Mathf.Clamp01(done);
			doing = words ?? "";
			if (bar != null)
			{
				bar.anchorMax = new Vector2(progress, 1f);
			}
			if (doingText != null)
			{
				doingText.text = doing;
			}
		}

		/// <summary>Lays the page out again where it was scrolled to (checking again first when its findings were dropped).</summary>
		private void Again()
		{
			kept = scroll != null ? scroll.verticalNormalizedPosition : kept;
			if (report == null && !checking)
			{
				Check();
			}
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		private static long SizeOf(string path)
		{
			try
			{
				return new FileInfo(path).Length;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return 0;
			}
		}
	}
}
