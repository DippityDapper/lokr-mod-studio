using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A hero's roster place, challenge skills, recruit offer and text, top to bottom in a scrolling column: what is left to look at (no portrait, never unlockable, no challenge skills, tags of its place missing, no story, a recruit never met or without lines) each with its fix; the language being written (English, the program's language, the mod's, and any added); on the roster or not, as a legend or a companion (its tags following), unlocked from the start or by an achievement (picked from the game's); the challenge skills dice challenges ask for, each a button; met as a recruit or not, its price in gold and gems, how often beside the game's heroes, what holds it back (a hero's tag, an achievement), where it's met (everywhere, or the game's recruit quests picked) and its three lines; its name and story (the hero room's description), English shown beneath while another language is written; and its hero card as the hero room reads it.</summary>
	public sealed class HeroDetailsPanel
	{
		private readonly WorkbenchSession session;

		private readonly StudioApp app;

		private readonly Func<Texture> mini;

		private RectTransform parent;

		private ScrollRect scroll;

		private TMP_InputField storyField;

		private TMP_InputField firstLineField;

		private string focus;

		/// <summary>The panel for a session, mini giving the mini portrait as the portraits panel draws it (or null).</summary>
		public HeroDetailsPanel(WorkbenchSession session, StudioApp app, Func<Texture> mini)
		{
			this.session = session;
			this.app = app;
			this.mini = mini;
		}

		/// <summary>The language the mod's text is being written in on every screen (a strings file's code: WritingLanguage).</summary>
		public static string Writing => WritingLanguage.Current;

		private static string writing => WritingLanguage.Current;

		/// <summary>The hero's problems the section shows (its portraits, roster place, recruit offer and story), errors first.</summary>
		public static List<CharacterProblem> Problems(WorkbenchSession session)
		{
			return session.Problems().Where(p => p.Place == ProblemPlace.Portraits || p.Place == ProblemPlace.Roster || p.Place == ProblemPlace.Lore).ToList();
		}

		/// <summary>The languages offered to write in: English, the program's own (when the game has it), those the mod already has text in, and those added.</summary>
		public List<string> Languages()
		{
			List<string> languages = new List<string> { CharacterText.English };
			string program = HeroWords.ProgramLanguage();
			if (program != null)
			{
				languages.Add(program);
			}
			CharacterDraft draft = session.Draft;
			languages.AddRange(draft.Name.Languages.Concat(draft.Lore.Languages).Concat(draft.RecruitLines.Values.SelectMany(l => l.Languages)));
			string strings = Path.Combine(session.ModRoot, "strings");
			if (Directory.Exists(strings))
			{
				languages.AddRange(Directory.GetFiles(strings, "*.json").Select(f => CharacterFiles.Language(Path.GetFileNameWithoutExtension(f))).Where(c => !c.EndsWith(".patch", StringComparison.Ordinal)));
			}
			languages.AddRange(TextLanguages.ModOwn(session.ModRoot).Select(l => l.code));
			languages.Add(writing);
			return languages.Distinct().ToList();
		}

		/// <summary>Lays the panel out in its parent, laid out again whenever the language written changes (WritingLanguage).</summary>
		public void Build(RectTransform into)
		{
			parent = into;
			WritingFollower.On(into.gameObject, Fill);
			Fill();
		}

		/// <summary>Lays it out again as the character now is, where it was scrolled to; while one of its text fields is being typed in or clicked into, once that is done (AfterTyping: a name's end-edit laying it out again lost the click into the story and what was typed next).</summary>
		public void Refresh()
		{
			AfterTyping.Run(parent != null ? parent.gameObject : null, Fill);
		}

		/// <summary>Scrolls the column so a section (Checks, Roster, Challenge skills, Recruiting, Text, Hero card) starts at its top, as far as it scrolls.</summary>
		public void ScrollTo(string section)
		{
			if (scroll == null)
			{
				return;
			}
			RectTransform content = scroll.content;
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			Canvas.ForceUpdateCanvases();
			RectTransform card = content.Cast<Transform>().FirstOrDefault(t => t.name == section) as RectTransform;
			float room = content.rect.height - scroll.viewport.rect.height;
			if (card == null || room <= 0f)
			{
				return;
			}
			bool last = content.Cast<Transform>().Where(t => t.gameObject.activeSelf).LastOrDefault() == card;
			scroll.verticalNormalizedPosition = last ? 0f : Mathf.Clamp01(1f - (-card.anchoredPosition.y - card.rect.height * card.pivot.y) / room);
		}

		/// <summary>Scrolls the column so a piece of it shows whole with a little room round it (its top at the column's top when it is taller than the column); nothing when it shows already.</summary>
		public void Reveal(RectTransform piece)
		{
			if (scroll == null || piece == null || !piece.IsChildOf(scroll.content))
			{
				return;
			}
			RectTransform content = scroll.content;
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			Canvas.ForceUpdateCanvases();
			float room = content.rect.height - scroll.viewport.rect.height;
			if (room <= 0f)
			{
				return;
			}
			Vector3[] corners = new Vector3[4];
			piece.GetWorldCorners(corners);
			float top = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
			float bottom = content.rect.yMax - content.InverseTransformPoint(corners[0]).y;
			float shown = content.anchoredPosition.y;
			float view = scroll.viewport.rect.height;
			const float margin = 24f;
			float to = shown;
			if (bottom + margin > shown + view)
			{
				to = bottom + margin - view;
			}
			if (top - margin < to)
			{
				to = top - margin;
			}
			to = Mathf.Clamp(to, 0f, room);
			scroll.verticalNormalizedPosition = 1f - to / room;
		}

		/// <summary>The column's sizes as laid out now (its content's and viewport's heights, where it is scrolled, each item's place), for the log of the program's pictures of itself.</summary>
		public string Measured()
		{
			if (scroll == null)
			{
				return "";
			}
			RectTransform content = scroll.content;
			return "content " + content.rect.height.ToString("F0", CultureInfo.InvariantCulture) + " at " + content.anchoredPosition.y.ToString("F0", CultureInfo.InvariantCulture) + ", viewport " + scroll.viewport.rect.height.ToString("F0", CultureInfo.InvariantCulture) + ", list " + ((RectTransform)scroll.transform).rect.height.ToString("F0", CultureInfo.InvariantCulture) + ", scrolled " + scroll.verticalNormalizedPosition.ToString("F2", CultureInfo.InvariantCulture) + ": " + string.Join(", ", content.Cast<RectTransform>().Where(t => t.gameObject.activeSelf).Select(t => t.name + " " + (-t.anchoredPosition.y - t.rect.height / 2f).ToString("F0", CultureInfo.InvariantCulture) + "+" + t.rect.height.ToString("F0", CultureInfo.InvariantCulture)));
		}

		/// <summary>Writes the mod's text in a language from now on, on every screen (WritingLanguage).</summary>
		public void Write(string language)
		{
			string code = CharacterFiles.Language(language);
			if (code == WritingLanguage.Current)
			{
				Fill();
				return;
			}
			WritingLanguage.Set(code);
			if (parent == null || parent.GetComponent<WritingFollower>() == null)
			{
				Fill();
			}
		}

		/// <summary>Adds a language to write in, and writes in it.</summary>
		public void AddLanguage(string language)
		{
			Write(language);
		}

		/// <summary>Puts it on the roster, or takes it off.</summary>
		public void SetOnRoster(bool on)
		{
			session.Draft.Roster.OnRoster = on;
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Puts it with the legends (true) or the companions, its tags following (Legend and ct_legend with the LEGEND state, or Minion and ct_minion: CharacterRoles.Give).</summary>
		public void SetLegend(bool legend)
		{
			session.Draft.Roster.Legend = legend;
			CharacterRoles.Give(session.Draft, session.Source);
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Gives it a challenge skill (dice challenges then count it), or takes one of its own off.</summary>
		public void SetSkill(string skill, bool on)
		{
			if (CharacterRoles.SetSkill(session.Draft, skill, on, session.Source))
			{
				session.Touch(WorkbenchChange.Fields);
			}
		}

		/// <summary>Writes the tags of its place on the roster it lacks into its first level (CharacterRoles.Give).</summary>
		public void GivePlaceTags()
		{
			if (CharacterRoles.Give(session.Draft, session.Source))
			{
				session.Touch(WorkbenchChange.Fields);
			}
		}

		/// <summary>Unlocks it from the start (false), or locks it until its achievement is won.</summary>
		public void SetLocked(bool locked)
		{
			session.Draft.Roster.Locked = locked;
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Names the achievement that unlocks it (empty: none).</summary>
		public void UseAchievement(string achievement)
		{
			session.Draft.Roster.UnlockAchievement = achievement ?? "";
			if (!string.IsNullOrEmpty(achievement))
			{
				session.Draft.Roster.Locked = true;
			}
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Makes it met as a recruit (an offer like the game's heroes': free, as often as them, everywhere), or not.</summary>
		public void SetRecruit(bool recruit)
		{
			session.Draft.Roster.Recruit = recruit ? session.Draft.Roster.Recruit ?? new CharacterRecruit() : null;
			session.Touch(WorkbenchChange.Kind);
		}

		/// <summary>Changes the recruit's price in gold by steps of 10 (never below 0).</summary>
		public void StepGold(int steps)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null)
			{
				recruit.Gold = Math.Max(0, recruit.Gold + steps * 10);
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Changes the recruit's price in gems by steps of 1 (never below 0).</summary>
		public void StepGems(int steps)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null)
			{
				recruit.Gems = Math.Max(0, recruit.Gems + steps);
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Changes how often the recruit is met by steps of a quarter (0: never; the game's heroes are 1).</summary>
		public void StepWeight(int steps)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null)
			{
				recruit.Weight = Math.Max(0, Math.Round((recruit.Weight + steps * 0.25) * 4) / 4);
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Sets the recruit's price in gold to a typed number (OwnValues.Gold): null when set, else why not.</summary>
		public string TypeGold(double gold)
		{
			return TypeRecruit(gold, OwnValues.Gold, (recruit, value) => recruit.Gold = (int)Math.Round(value));
		}

		/// <summary>Sets the recruit's price in gems to a typed number (OwnValues.Gems): null when set, else why not.</summary>
		public string TypeGems(double gems)
		{
			return TypeRecruit(gems, OwnValues.Gems, (recruit, value) => recruit.Gems = (int)Math.Round(value));
		}

		/// <summary>Sets how often the recruit is met to a typed number (OwnValues.Weight, decimals; 0: never): null when set, else why not.</summary>
		public string TypeWeight(double weight)
		{
			return TypeRecruit(weight, OwnValues.Weight, (recruit, value) => recruit.Weight = value);
		}

		private string TypeRecruit(double value, NumberRule rule, Action<CharacterRecruit, double> set)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			double? read = TypedNumber.Read(value.ToString("R", CultureInfo.InvariantCulture), rule, out string problem);
			if (!read.HasValue)
			{
				return problem;
			}
			if (recruit == null)
			{
				return StudioText.Sentence(StudioText.Get("hero.recruit.none_note"));
			}
			set(recruit, read.Value);
			session.Touch(WorkbenchChange.Kind);
			return null;
		}

		/// <summary>Names the unlock achievement by an id typed (OwnValues.Id: a mod's own, or one the list doesn't show): null when set, else why not.</summary>
		public string TypeAchievement(string typed)
		{
			return Typed(typed, UseAchievement);
		}

		/// <summary>Names the recruit's required tag by a tag typed (OwnValues.Id): null when set, else why not.</summary>
		public string TypeTag(string typed)
		{
			return session.Draft.Roster.Recruit == null ? StudioText.Sentence(StudioText.Get("hero.recruit.none_note")) : Typed(typed, UseTag);
		}

		/// <summary>Names the recruit's achievement by an id typed (OwnValues.Id): null when set, else why not.</summary>
		public string TypeRecruitAchievement(string typed)
		{
			return session.Draft.Roster.Recruit == null ? StudioText.Sentence(StudioText.Get("hero.recruit.none_note")) : Typed(typed, UseRecruitAchievement);
		}

		/// <summary>Adds a quest the recruit is met in by its id typed (OwnValues.Id: a mod's own tavern, any quest the game's list doesn't show): null when added, else why not.</summary>
		public string TypeQuest(string typed)
		{
			if (session.Draft.Roster.Recruit == null)
			{
				return StudioText.Sentence(StudioText.Get("hero.recruit.none_note"));
			}
			string id = OwnValues.Id(typed, out string problem);
			if (id == null)
			{
				return problem;
			}
			if (session.Draft.Roster.Recruit.Quests.Contains(id))
			{
				return StudioText.Sentence(StudioText.Get("hero.recruit.quest_had", ("id", id)));
			}
			AddQuest(id);
			return null;
		}

		/// <summary>Adds a language to write in by its code typed (OwnValues.Language: any code, a mod's own language among them), and writes in it: null when added, else why not.</summary>
		public string TypeLanguage(string typed)
		{
			string code = OwnValues.Language(typed, out string problem);
			if (code == null)
			{
				return problem;
			}
			AddLanguage(code);
			return null;
		}

		private static string Typed(string typed, Action<string> use)
		{
			string id = OwnValues.Id(typed, out string problem);
			if (id == null)
			{
				return problem;
			}
			use(id);
			return null;
		}

		/// <summary>The name of a language to write in: the game's in words, a mod's own by the name its language file gives (else its code).</summary>
		private string LanguageName(string code)
		{
			return HeroWords.GameLanguages.Contains(code) ? HeroWords.Language(code) : TextLanguages.NameOf(code, session.ModRoot);
		}

		/// <summary>Names the tag a party hero must have for the recruit to be met (empty: none).</summary>
		public void UseTag(string tag)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null)
			{
				recruit.RequiresTag = tag ?? "";
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Names the achievement won before the recruit is met (empty: none).</summary>
		public void UseRecruitAchievement(string achievement)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null)
			{
				recruit.UnlockAchievement = achievement ?? "";
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Adds a quest the recruit is met in (none: every quest that meets recruits).</summary>
		public void AddQuest(string quest)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null && !string.IsNullOrWhiteSpace(quest) && !recruit.Quests.Contains(quest))
			{
				recruit.Quests.Add(quest);
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Takes a quest off where the recruit is met.</summary>
		public void RemoveQuest(string quest)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			if (recruit != null && recruit.Quests.Remove(quest))
			{
				session.Touch(WorkbenchChange.Kind);
			}
		}

		/// <summary>Sets the hero's name in the language written (English renames it, its id following until saved).</summary>
		public void SetName(string text)
		{
			text = (text ?? "").Trim();
			if (writing == CharacterText.English)
			{
				session.Rename(text);
				return;
			}
			if ((session.Draft.Name[writing] ?? "") == text)
			{
				return;
			}
			session.Draft.Name[writing] = text.Length == 0 ? null : text;
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Sets the hero's story in the language written (empty takes it away).</summary>
		public void SetStory(string text)
		{
			SetText(session.Draft.Lore, text);
		}

		/// <summary>Sets one of the recruit's lines in the language written (empty takes it away).</summary>
		public void SetLine(RecruitLine line, string text)
		{
			SetText(session.Draft.RecruitLines[line], text);
		}

		private void SetText(CharacterText texts, string text)
		{
			text = (text ?? "").Trim();
			if ((texts[writing] ?? "") == text)
			{
				return;
			}
			texts[writing] = text.Length == 0 ? null : text;
			session.Touch(WorkbenchChange.Name);
		}

		private void Fill()
		{
			if (parent == null)
			{
				return;
			}
			float scrolled = scroll != null ? scroll.verticalNormalizedPosition : 1f;
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
				child.SetActive(false);
				HeroWords.Gone(child);
			}
			storyField = null;
			firstLineField = null;
			VerticalLayoutGroup panel = WorkbenchUi.Panel(parent, Ui.Pad(14, 10, 12, 12), 6f, "Details");
			Ui.Stretch(panel.GetComponent<RectTransform>());
			scroll = Ui.List(panel.transform, out RectTransform content, 10f);
			Ui.Size(scroll, flexibleHeight: 1f, flexibleWidth: 1f);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(2, 18, 0, 8);
			Checks(content);
			Roster(content);
			ChallengeSkills(content);
			if (session.Draft.Roster.OnRoster)
			{
				Recruiting(content);
			}
			Text(content);
			HeroCard(content);
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			Canvas.ForceUpdateCanvases();
			scroll.verticalNormalizedPosition = scrolled;
			TMP_InputField focused = focus == "story" ? storyField : focus == "line" ? firstLineField : null;
			if (focused != null)
			{
				Reveal((RectTransform)focused.transform);
				if (Application.isPlaying)
				{
					focused.ActivateInputField();
				}
			}
			focus = null;
		}

		private VerticalLayoutGroup Section(Transform content, string title, string name)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(16, 16, 12, 14), 8f);
			card.name = name;
			Ui.Text(card.transform, title, 22f, true);
			return card;
		}

		private void Checks(Transform content)
		{
			List<CharacterProblem> problems = Problems(session);
			if (problems.Count == 0)
			{
				return;
			}
			VerticalLayoutGroup card = Section(content, StudioText.Get("hero.checks.heading"), "Checks");
			foreach (CharacterProblem problem in problems)
			{
				VerticalLayoutGroup block = Ui.Column(card.transform, 4f, null, "Problem " + problem.Code);
				Ui.Text(block.transform, StudioText.Sentence(CharacterWords.Problem(problem)), WorkbenchUi.NoteSize, false, problem.Severity == ProblemSeverity.Error ? "error" : problem.Severity == ProblemSeverity.Warning ? "text" : "muted");
				List<(string text, Action act)> fixes = new List<(string, Action)>();
				if (problem.Code == CharacterProblems.LockedForever)
				{
					fixes.Add((StudioText.Get("hero.fix.pick_achievement"), () => PickAchievement(UseAchievement)));
					fixes.Add((StudioText.Get("hero.fix.unlock"), () => Fix(problem)));
				}
				else if (FixWords(problem) != null)
				{
					fixes.Add((FixWords(problem), () => Fix(problem)));
				}
				if (fixes.Count == 0)
				{
					continue;
				}
				HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Fixes");
				Ui.Space(row.transform);
				List<ThemedButton> buttons = new List<ThemedButton>();
				for (int i = 0; i < fixes.Count; i++)
				{
					ThemedButton button = WorkbenchUi.Small(row.transform, fixes[i].text, fixes[i].act, i == fixes.Count - 1 ? ButtonKind.Primary : ButtonKind.Plain, 90f, 40f);
					button.name = i == fixes.Count - 1 ? "Fix " + problem.Code : "Fix " + problem.Code + " " + (i + 1).ToString(CultureInfo.InvariantCulture);
					Fit(button);
					buttons.Add(button);
				}
				if (buttons.Sum(b => b.GetComponent<LayoutElement>().preferredWidth) + 8f * (buttons.Count - 1) > RowRoom)
				{
					VerticalLayoutGroup stacked = Ui.Column(block.transform, 6f, null, "Fixes");
					stacked.childForceExpandWidth = false;
					stacked.childAlignment = TextAnchor.UpperRight;
					foreach (ThemedButton button in buttons)
					{
						button.transform.SetParent(stacked.transform, false);
					}
					HeroWords.Gone(row.gameObject);
				}
			}
		}

		/// <summary>A problem's fix in words as the section does it, or null when it has none here.</summary>
		public static string FixWords(CharacterProblem problem)
		{
			switch (problem.Code)
			{
				case CharacterHeroChecks.RecruitNever: return StudioText.Get("hero.fix.recruit_never");
				case CharacterHeroChecks.RecruitNoLines: return StudioText.Get("hero.fix.recruit_lines");
				case CharacterHeroChecks.NoChallengeSkills: return StudioText.Get("hero.fix.challenge_skills");
				case CharacterHeroChecks.PlaceTagsMissing: return StudioText.Get("hero.fix.place_tags");
				case CharacterProblems.NoLore: return StudioText.Get("characters.fix.write_lore");
				default: return problem.Fix == null ? null : CharacterWords.Fix(problem);
			}
		}

		/// <summary>Carries out a problem's fix: done here (the roster, unlocking, portraits drawn, a recruit met), or the field it is about made ready to type in.</summary>
		public void Fix(CharacterProblem problem)
		{
			switch (problem.Code)
			{
				case CharacterHeroChecks.RecruitNever:
					if (session.Draft.Roster.Recruit != null)
					{
						session.Draft.Roster.Recruit.Weight = 1;
						session.Touch(WorkbenchChange.Kind);
					}
					return;
				case CharacterHeroChecks.RecruitNoLines:
					focus = "line";
					Write(CharacterText.English);
					return;
				case CharacterHeroChecks.NoChallengeSkills:
					ScrollTo("Challenge skills");
					return;
				case CharacterHeroChecks.PlaceTagsMissing:
					GivePlaceTags();
					return;
				case CharacterProblems.NoLore:
					focus = "story";
					Write(CharacterText.English);
					return;
				default:
					session.Fix(problem);
					return;
			}
		}

		private void Roster(Transform content)
		{
			CharacterRoster roster = session.Draft.Roster;
			VerticalLayoutGroup card = UiAnchors.Register("hero.roster", Section(content, StudioText.Get("hero.roster.heading"), "Roster"));
			Choice(card.transform, StudioText.Get("hero.roster.on"), (StudioText.Get("hero.roster.on_yes"), roster.OnRoster, () => SetOnRoster(true)), (StudioText.Get("hero.roster.on_no"), !roster.OnRoster, () => SetOnRoster(false)));
			if (!roster.OnRoster)
			{
				Note(card.transform, StudioText.Get("hero.roster.off_note"));
				return;
			}
			Choice(card.transform, StudioText.Get("hero.roster.as"), (StudioText.Get("hero.roster.companion"), !roster.Legend, () => SetLegend(false)), (StudioText.Get("hero.roster.legend"), roster.Legend, () => SetLegend(true)));
			Note(card.transform, StudioText.Get("hero.roster.as_note"));
			Choice(card.transform, StudioText.Get("hero.roster.unlocked"), (StudioText.Get("hero.roster.from_start"), !roster.Locked, () => SetLocked(false)), (StudioText.Get("hero.roster.by_achievement"), roster.Locked, () => SetLocked(true)));
			if (roster.Locked)
			{
				Picked(card.transform, StudioText.Get("hero.roster.achievement"), Achievement(roster.UnlockAchievement), () => PickAchievement(UseAchievement), null, "Unlock achievement", roster.UnlockAchievement, TypeAchievement);
				Note(card.transform, string.IsNullOrEmpty(roster.UnlockAchievement) ? StudioText.Get("hero.roster.locked_none_note") : StudioText.Get("hero.roster.locked_note"));
			}
		}

		/// <summary>The challenge skills card: what they are for, a button for each (pressed: it has it; one it inherits can't be taken off here), and while it has none, that it can't take part in dice challenges.</summary>
		private void ChallengeSkills(Transform content)
		{
			VerticalLayoutGroup card = UiAnchors.Register("hero.challenges", Section(content, StudioText.Get("hero.challenges.heading"), "Challenge skills"));
			Note(card.transform, StudioText.Get("hero.challenges.note"));
			List<string> has = CharacterRoles.Skills(session.Draft, session.Source);
			List<string> own = CharacterFields.OwnTags(session.Draft, 0);
			FlowLayout skills = SentenceView.Flow(card.transform, "Skills");
			foreach (string skill in CharacterRoles.ChallengeSkills)
			{
				string picked = skill;
				bool on = has.Contains(skill);
				ThemedButton button = WorkbenchUi.Small(skills.transform, HeroWords.Skill(skill), () => SetSkill(picked, !on), on ? ButtonKind.Primary : ButtonKind.Plain, 70f, 40f);
				button.name = "Skill " + skill;
				button.interactable = !on || own.Contains(skill);
				if (!button.interactable)
				{
					Ui.WhyDisabled(button, () => StudioText.Sentence(StudioText.Get("hero.challenges.inherited")));
				}
			}
			if (has.Count == 0)
			{
				TextMeshProUGUI none = Ui.Text(card.transform, StudioText.Sentence(StudioText.Get("characters.problem.no_challenge_skills")), WorkbenchUi.NoteSize, false, "error");
				none.name = "No challenge skills";
				none.enableWordWrapping = true;
			}
			else
			{
				Note(card.transform, StudioText.Get("hero.challenges.has", ("skills", string.Join(", ", has.Select(HeroWords.Skill)))));
			}
		}

		private void Recruiting(Transform content)
		{
			CharacterRecruit recruit = session.Draft.Roster.Recruit;
			VerticalLayoutGroup card = UiAnchors.Register("hero.recruit", Section(content, StudioText.Get("hero.recruit.heading"), "Recruiting"));
			Choice(card.transform, StudioText.Get("hero.recruit.met"), (StudioText.Get("hero.recruit.met_yes"), recruit != null, () => SetRecruit(true)), (StudioText.Get("hero.recruit.met_no"), recruit == null, () => SetRecruit(false)));
			if (recruit == null)
			{
				Note(card.transform, StudioText.Get("hero.recruit.none_note"));
				return;
			}
			Stepper(card.transform, StudioText.Get("hero.recruit.gold"), recruit.Gold, OwnValues.Gold, StepGold, TypeGold, "Gold");
			Stepper(card.transform, StudioText.Get("hero.recruit.gems"), recruit.Gems, OwnValues.Gems, StepGems, TypeGems, "Gems");
			Stepper(card.transform, StudioText.Get("hero.recruit.weight"), recruit.Weight, OwnValues.Weight, StepWeight, TypeWeight, "Weight");
			Note(card.transform, HeroWords.Weight(recruit.Weight));
			Picked(card.transform, StudioText.Get("hero.recruit.tag"), string.IsNullOrEmpty(recruit.RequiresTag) ? StudioText.Get("hero.recruit.no_tag") : recruit.RequiresTag, PickTag, string.IsNullOrEmpty(recruit.RequiresTag) ? null : (Action)(() => UseTag("")), "Required tag", recruit.RequiresTag, TypeTag);
			Picked(card.transform, StudioText.Get("hero.recruit.achievement"), string.IsNullOrEmpty(recruit.UnlockAchievement) ? StudioText.Get("hero.recruit.no_achievement") : Achievement(recruit.UnlockAchievement), () => PickAchievement(UseRecruitAchievement), string.IsNullOrEmpty(recruit.UnlockAchievement) ? null : (Action)(() => UseRecruitAchievement("")), "Recruit achievement", recruit.UnlockAchievement, TypeRecruitAchievement);
			Ui.Text(card.transform, StudioText.Get("hero.recruit.where"), WorkbenchUi.RowSize, true);
			if (recruit.Quests.Count == 0)
			{
				Note(card.transform, StudioText.Get("hero.recruit.everywhere"));
			}
			foreach (string quest in recruit.Quests.ToList())
			{
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Quest " + quest);
				TextMeshProUGUI name = Ui.Text(row.transform, StudioText.Get("hero.recruit.quest_line", ("name", HeroWords.Quest(quest)), ("id", quest)), WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
				Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
				string gone = quest;
				WorkbenchUi.Small(row.transform, StudioText.Get("hero.recruit.remove"), () => RemoveQuest(gone), ButtonKind.Plain, 80f, 36f);
			}
			List<string> suggested = HeroWords.GameTaverns.Where(t => !recruit.Quests.Contains(t)).ToList();
			if (suggested.Count > 0)
			{
				Note(card.transform, recruit.Quests.Count == 0 ? StudioText.Get("hero.recruit.taverns_only") : StudioText.Get("hero.recruit.taverns_also"));
				FlowLayout taverns = SentenceView.Flow(card.transform, "Suggested taverns");
				foreach (string tavern in suggested)
				{
					string adding = tavern;
					SentenceView.Chip(taverns.transform, StudioText.Get("hero.recruit.tavern_chip", ("name", HeroWords.Quest(tavern))), "slotNumber", () => AddQuest(adding), 17f).name = "Tavern " + tavern;
				}
			}
			HorizontalLayoutGroup add = Ui.Row(card.transform, 8f);
			WorkbenchUi.Small(add.transform, recruit.Quests.Count == 0 ? StudioText.Get("hero.recruit.choose_where") : StudioText.Get("hero.recruit.add_quest"), PickQuest, ButtonKind.Plain, 160f, 40f).name = "Add a place";
			Ui.Space(add.transform);
			TypedBox.Text(card.transform, "quest", StudioText.Get("hero.recruit.own_quest"), "", TypeQuest, -1f, WorkbenchUi.NoteSize, StudioText.Get("hero.own_id_hint"));
			Ui.Text(card.transform, StudioText.Get("hero.recruit.lines", ("language", LanguageName(writing))), WorkbenchUi.RowSize, true);
			Note(card.transform, StudioText.Get("hero.recruit.lines_note"));
			DialogLook(card.transform, recruit);
		}

		/// <summary>The recruit's three lines typed in place in the game's dialog look: its portrait and name over what it says in its speech box, then the replies as the game lists them, each marked as a reply (talking to it, recruiting it with its price after it, and the game's own way back to the other recruits, greyed), each with the English beneath while another language is written.</summary>
		private void DialogLook(Transform card, CharacterRecruit recruit)
		{
			CharacterDraft draft = session.Draft;
			VerticalLayoutGroup frame = Ui.Card(card, Ui.Pad(14, 14, 12, 14), 8f);
			frame.name = "Recruit dialog";
			frame.GetComponent<Image>().color = StudioTheme.Current.ColorOf("shade");
			HorizontalLayoutGroup head = Ui.Row(frame.transform, 10f, null, "Speaker");
			head.childAlignment = TextAnchor.MiddleLeft;
			head.childForceExpandWidth = false;
			RawImage face = new GameObject("Speaker portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			face.transform.SetParent(head.transform, false);
			face.raycastTarget = false;
			Ui.Size(face, 58f, 64f).minWidth = 58f;
			HeroCardFace follow = face.gameObject.AddComponent<HeroCardFace>();
			follow.Picture = mini;
			follow.Show();
			TextMeshProUGUI named = Ui.Text(head.transform, draft.Name[writing] ?? draft.Name.InEnglish ?? draft.Id, 22f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			named.name = "Speaker name";
			TextLines.Cap(named, 2);
			Ui.Size(named, flexibleWidth: 1f).minWidth = 0f;
			VerticalLayoutGroup speech = Ui.Card(frame.transform, Ui.Pad(12, 12, 10, 12), 4f);
			speech.name = "Speech";
			Field(speech.transform, StudioText.Get("hero.recruit.line_text"), draft.RecruitLines[RecruitLine.Text], text => SetLine(RecruitLine.Text, text), true, "Line text");
			firstLineField = Reply(frame.transform, StudioText.Get("hero.recruit.line_talk"), RecruitLine.Talk, null, "Line talk");
			string price = recruit.Gold > 0 && recruit.Gems > 0 ? StudioText.Get("hero.recruit.price_both", ("gold", recruit.Gold), ("gems", recruit.Gems)) : recruit.Gold > 0 ? StudioText.Get("hero.recruit.price_gold", ("gold", recruit.Gold)) : recruit.Gems > 0 ? StudioText.Get("hero.recruit.price_gems", ("gems", recruit.Gems)) : null;
			Reply(frame.transform, StudioText.Get("hero.recruit.line_join"), RecruitLine.Join, price, "Line join");
			HorizontalLayoutGroup others = Ui.Row(frame.transform, 8f, null, "Game's reply");
			others.childAlignment = TextAnchor.MiddleLeft;
			others.childForceExpandWidth = false;
			Image mark = Ui.Image(others.transform, "arrow_right", StudioTheme.Current.ColorOf("muted"), "Reply mark");
			mark.raycastTarget = false;
			Ui.Size(mark, 16f, 16f).minWidth = 16f;
			TextMeshProUGUI theirs = Ui.Text(others.transform, StudioText.Get("hero.recruit.games_reply"), WorkbenchUi.NoteSize - 2f, false, "muted", TextAlignmentOptions.MidlineLeft);
			theirs.enableWordWrapping = true;
			Ui.Size(theirs, flexibleWidth: 1f).minWidth = 0f;
		}

		/// <summary>One of the replies in the dialog look: a reply mark, then its field (its price after it, when it has one).</summary>
		private TMP_InputField Reply(Transform frame, string label, RecruitLine line, string price, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(frame, 8f, null, name + " reply");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			Image mark = Ui.Image(row.transform, "arrow_right", StudioTheme.Current.ColorOf("accent"), "Reply mark");
			mark.raycastTarget = false;
			Ui.Size(mark, 16f, 16f).minWidth = 16f;
			VerticalLayoutGroup column = Ui.Column(row.transform, 2f, null, name + " column");
			Ui.Size(column, flexibleWidth: 1f).minWidth = 0f;
			TMP_InputField field = Field(column.transform, label, session.Draft.RecruitLines[line], text => SetLine(line, text), false, name);
			if (price != null)
			{
				Ui.Text(column.transform, price, WorkbenchUi.NoteSize - 2f, true, "accent").name = "Price";
			}
			return field;
		}

		private void Text(Transform content)
		{
			VerticalLayoutGroup card = UiAnchors.Register("hero.story", Section(content, StudioText.Get("hero.text.heading"), "Text"));
			WritingSwitch.Note(card.transform, session.ModRoot, WorkbenchUi.NoteSize - 2f);
			Field(card.transform, StudioText.Get("hero.text.name"), session.Draft.Name, SetName, false, "Name");
			MoreNames.Build(card.transform, session, writing, Fill, WorkbenchUi.NoteSize);
			storyField = Field(card.transform, StudioText.Get("hero.text.story"), session.Draft.Lore, SetStory, true, "Story");
			Note(card.transform, StudioText.Get("hero.text.story_note"));
		}

		private void HeroCard(Transform content)
		{
			VerticalLayoutGroup card = Section(content, StudioText.Get("hero.card.heading"), "Hero card");
			Note(card.transform, StudioText.Get("hero.card.note"));
			VerticalLayoutGroup preview = Ui.Card(content, Ui.Pad(16, 16, 14, 16), 6f);
			preview.name = "Hero card preview";
			preview.GetComponent<Image>().color = new Color(0.98f, 0.94f, 0.84f);
			HorizontalLayoutGroup head = Ui.Row(preview.transform, 12f);
			head.childAlignment = TextAnchor.MiddleLeft;
			RawImage face = new GameObject("Mini portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			face.transform.SetParent(head.transform, false);
			face.raycastTarget = false;
			Ui.Size(face, 82f, 90f).minWidth = 82f;
			HeroCardFace follow = face.gameObject.AddComponent<HeroCardFace>();
			follow.Picture = mini;
			follow.Show();
			VerticalLayoutGroup words = Ui.Column(head.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			CharacterDraft draft = session.Draft;
			string name = draft.Name[writing] ?? draft.Name.InEnglish ?? draft.Id;
			TextMeshProUGUI named = Ui.Text(words.transform, name, 24f, true);
			named.name = "Hero card name";
			TextLines.Cap(named, CardNameLines);
			string story = draft.Lore[writing] ?? draft.Lore.InEnglish;
			string said = string.IsNullOrWhiteSpace(story) ? StudioText.Get("hero.card.no_story") : story;
			TextMeshProUGUI lore = Ui.Text(preview.transform, said, WorkbenchUi.NoteSize, false, string.IsNullOrWhiteSpace(story) ? "muted" : "text");
			lore.name = "Hero card story";
			lore.enableWordWrapping = true;
			Ui.Size(head).minHeight = 96f;
		}

		/// <summary>The most lines the hero card's name takes before it ends in "…".</summary>
		public const int CardNameLines = 2;

		/// <summary>The least height of a text field of several lines (the story, a recruit's line), in canvas units.</summary>
		public const float StoryLeast = 132f;

		/// <summary>The most height of a text field of several lines before it scrolls inside itself, in canvas units.</summary>
		public const float StoryMost = 280f;

		/// <summary>The room a row of the column has for buttons side by side.</summary>
		public const float RowRoom = HeroPage.RightWidth - 110f;

		/// <summary>A choice: its question on a line of its own, then its options as buttons side by side (the one chosen filled), each on a line of its own when they don't fit side by side.</summary>
		private void Choice(Transform card, string label, params (string text, bool on, Action pick)[] options)
		{
			VerticalLayoutGroup block = Ui.Column(card, 4f, null, "Choice " + label);
			Ui.Text(block.transform, label, WorkbenchUi.RowSize, false, "text");
			HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Options");
			List<ThemedButton> buttons = new List<ThemedButton>();
			foreach ((string text, bool on, Action pick) in options)
			{
				ThemedButton button = WorkbenchUi.Small(row.transform, text, pick, on ? ButtonKind.Primary : ButtonKind.Plain, 70f, 40f);
				button.name = "Option " + text;
				buttons.Add(button);
			}
			float wide = buttons.Sum(b => b.GetComponent<LayoutElement>().preferredWidth) + 8f * (buttons.Count - 1);
			if (wide <= RowRoom)
			{
				Ui.Space(row.transform);
				return;
			}
			VerticalLayoutGroup stacked = Ui.Column(block.transform, 6f, null, "Options");
			stacked.childForceExpandWidth = false;
			stacked.childAlignment = TextAnchor.UpperLeft;
			foreach (ThemedButton button in buttons)
			{
				button.transform.SetParent(stacked.transform, false);
				Fit(button);
			}
			HeroWords.Gone(row.gameObject);
		}

		/// <summary>Keeps a button inside the column: at most RowRoom wide, its words wrapping onto two lines when longer.</summary>
		private static void Fit(ThemedButton button)
		{
			LayoutElement size = button.GetComponent<LayoutElement>();
			if (size.preferredWidth <= RowRoom)
			{
				return;
			}
			size.preferredWidth = RowRoom;
			size.minWidth = RowRoom;
			button.label.enableWordWrapping = true;
			button.label.fontSize = 17f;
			size.preferredHeight = 58f;
			size.minHeight = 58f;
		}

		/// <summary>A number with − and + either side of it for quick steps, the number itself a field to type any value its rule takes (said under the row when it doesn't).</summary>
		private void Stepper(Transform card, string label, double value, NumberRule rule, Action<int> step, Func<double, string> typed, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 8f, null, "Stepper " + name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = Ui.Text(row.transform, label, WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(row.transform, StudioText.Get("hero.step.less"), () => step(-1), ButtonKind.Plain, 40f, 38f).name = "Less " + name;
			TypedBox box = OwnValues.NumberBox(row.transform, name.ToLowerInvariant(), null, value, rule, typed, 92f, WorkbenchUi.RowSize - 1f, "");
			box.Field.textComponent.alignment = TextAlignmentOptions.Center;
			box.Problem.transform.SetParent(card, false);
			box.Problem.transform.SetSiblingIndex(row.transform.GetSiblingIndex() + 1);
			WorkbenchUi.Small(row.transform, StudioText.Get("hero.step.more"), () => step(1), ButtonKind.Plain, 40f, 38f).name = "More " + name;
		}

		/// <summary>A value picked from a list: its question on a line of its own, then the value as a button opening the list (a caret on it), and a button taking it away when it can be.</summary>
		private void Picked(Transform card, string label, string value, Action pick, Action clear, string name, string ownNow = null, Func<string, string> own = null)
		{
			VerticalLayoutGroup block = Ui.Column(card, 4f, null, "Picked " + name);
			Ui.Text(block.transform, label, WorkbenchUi.NoteSize, false, "text");
			HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Value");
			row.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton chip = WorkbenchUi.Small(row.transform, value, pick, ButtonKind.Plain, 100f, 38f);
			HeroWords.Caret(chip);
			chip.name = "Pick " + name;
			chip.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = chip.GetComponent<LayoutElement>();
			size.flexibleWidth = 1f;
			size.minWidth = 80f;
			size.preferredWidth = Mathf.Min(size.preferredWidth, RowRoom);
			chip.label.alignment = TextAlignmentOptions.MidlineLeft;
			if (clear != null)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("hero.recruit.clear"), clear, ButtonKind.Plain, 40f, 38f).name = "Clear " + name;
			}
			if (own != null)
			{
				TypedBox.Text(block.transform, name.ToLowerInvariant().Replace(' ', '_'), StudioText.Get("hero.own_id"), ownNow ?? "", own, -1f, WorkbenchUi.NoteSize, StudioText.Get("hero.own_id_hint"));
			}
		}

		private TMP_InputField Field(Transform card, string label, CharacterText texts, Action<string> changed, bool lines, string name)
		{
			Ui.Text(card, label, WorkbenchUi.NoteSize, true, "text");
			TMP_InputField field = Ui.TextField(card, StudioText.Get("hero.text.hint", ("language", LanguageName(writing))), texts[writing] ?? "", null);
			field.name = name;
			if (lines)
			{
				field.lineType = TMP_InputField.LineType.MultiLineNewline;
				field.textComponent.enableWordWrapping = true;
				field.textComponent.alignment = TextAlignmentOptions.TopLeft;
				((TextMeshProUGUI)field.placeholder).alignment = TextAlignmentOptions.TopLeft;
				((TextMeshProUGUI)field.placeholder).enableWordWrapping = true;
				Ui.Size(field, height: StoryLeast);
				FieldHeight.Keep(field, StoryLeast, StoryMost);
			}
			field.onEndEdit.AddListener(text => changed(text));
			TextBeneath beneath = WordsUi.Beneath(card, session.ModRoot, writing, texts.InEnglish, texts[writing], 16f);
			field.onValueChanged.AddListener(text => beneath.Update(text));
			return field;
		}

		private static void Note(Transform card, string text)
		{
			TextMeshProUGUI said = Ui.Text(card, text, 16f, false, "muted");
			said.enableWordWrapping = true;
		}

		/// <summary>An achievement's name in the game's words (its id beside it), or the words for none.</summary>
		private string Achievement(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return StudioText.Get("hero.roster.pick_achievement");
			}
			CatalogueAchievement known = Catalogue()?.Achievements.FirstOrDefault(a => a.id == id);
			string name = known == null ? null : Catalogue().Text(known.nameKey);
			return string.IsNullOrEmpty(name) ? id : StudioText.Get("hero.roster.achievement_named", ("name", name), ("id", id));
		}

		private ContentCatalogue Catalogue()
		{
			if (session.Content == null)
			{
				try
				{
					session.Ready();
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_HERO the content couldn't be read: " + exception.Message);
					return null;
				}
			}
			return session.Content?.Catalogue;
		}

		private void PickAchievement(Action<string> use)
		{
			ContentCatalogue catalogue = Catalogue();
			List<PickerItem> items = (catalogue?.Achievements ?? new List<CatalogueAchievement>()).Select(a => new PickerItem { Id = a.id, Name = catalogue.Text(a.nameKey) ?? a.id, Detail = a.id }).ToList();
			app.ShowDialog(new CataloguePicker(StudioText.Get("hero.picker.achievement_title"), StudioText.Get("hero.picker.achievement_intro"), items, item => use(item.Id)));
		}

		private void PickTag()
		{
			ICharacterSource source = session.Source;
			CharacterChain chain = new CharacterChain(null, source);
			List<string> tags = new List<string>();
			foreach (string hero in source?.Heroes ?? new List<string>())
			{
				tags.AddRange((chain.FieldText(hero, "cinematicTags") ?? "").Split('|').Select(t => t.Trim()).Where(t => t.Length > 0));
				string unique = chain.FieldText(hero, "UniqueId");
				if (!string.IsNullOrEmpty(unique))
				{
					tags.Add(unique);
				}
			}
			List<PickerItem> items = tags.Distinct().OrderBy(t => t, StringComparer.Ordinal).Select(t => new PickerItem { Id = t, Name = t, Detail = StudioText.Get("hero.picker.tag_detail") }).ToList();
			app.ShowDialog(new CataloguePicker(StudioText.Get("hero.picker.tag_title"), StudioText.Get("hero.picker.tag_intro"), items, item => UseTag(item.Id)));
		}

		private void PickQuest()
		{
			List<PickerItem> items = HeroWords.RecruitQuests.Select(q => new PickerItem { Id = q, Name = HeroWords.Quest(q), Detail = q }).ToList();
			app.ShowDialog(new CataloguePicker(StudioText.Get("hero.picker.quest_title"), StudioText.Get("hero.picker.quest_intro"), items, item => AddQuest(item.Id)));
		}
	}

	/// <summary>The hero card's mini portrait, kept as the portraits panel draws it (it draws again after a change).</summary>
	public sealed class HeroCardFace : MonoBehaviour
	{
		/// <summary>Gives the mini portrait as drawn now, or null.</summary>
		public Func<Texture> Picture;

		/// <summary>Shows the mini portrait as drawn now (a faint box while there's none).</summary>
		public void Show()
		{
			RawImage face = GetComponent<RawImage>();
			Texture picture = Picture?.Invoke();
			if (face.texture != picture || face.texture == null)
			{
				face.texture = picture;
				face.color = picture == null ? new Color(0f, 0f, 0f, 0.12f) : Color.white;
			}
		}

		private void Update()
		{
			Show();
		}
	}
}
