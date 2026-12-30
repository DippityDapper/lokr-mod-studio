using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>"How it fights", an enemy's AI on the workbench: how the game's AI moves it (the game's ways, each with what it does and the game's units that move so; its own mix shown when it has one; a warning keeping its distance with a melee attack), each of its abilities with what its AI goes for in a sentence (the check that enemies will never use one without an AI, with a one-click fix for the mod's own; Change opening the ability's AI editor; the game's shown as the game has them), and Watch it think with the character itself on the enemies' side, again after every change.</summary>
	public sealed class CharacterAiDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units.</summary>
		public const float Width = 1400f;

		/// <summary>The dialog's height, in canvas units.</summary>
		public const float Height = 872f;

		/// <summary>The right column's width.</summary>
		public const float WatchWidth = 560f;

		/// <summary>The most letters the character's name keeps in Watch it think's setup sentence (a longer one is shortened in its middle).</summary>
		public const int SetupNameMost = 40;

		/// <summary>The widest the character's name gets in the title, in canvas units (a longer one is shortened in its middle, the title kept on one line).</summary>
		public const float TitleNameMost = 760f;

		private const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		private const string Orc = "OrcWarrior";

		private readonly WorkbenchSession session;

		private StudioApp app;

		private RectTransform left;

		private ScrollRect leftScroll;

		private AiReasoningView watch;

		/// <summary>The dialog for an enemy on the workbench.</summary>
		public CharacterAiDialog(WorkbenchSession session)
		{
			this.session = session;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("ai.character.title", ("name", WorkbenchPage.NameOf(session)));

		/// <summary>Its Watch it think.</summary>
		public AiReasoningView Watch => watch;

		/// <summary>The character it is about.</summary>
		public WorkbenchSession Session => session;

		private TextMeshProUGUI giveProblem;

		/// <summary>Lays the dialog out.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			session.EnsurePreview();
			AiUi.Big(panel, Width, Height);
			HorizontalLayoutGroup head = Ui.Row(panel, 12f, null, "Head");
			TextMeshProUGUI title = Ui.Text(head.transform, "", 30f, true, "text", TextAlignmentOptions.MidlineLeft);
			title.gameObject.name = "Title";
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			title.text = StudioText.Get("ai.character.title", ("name", WorkbenchUi.ShortName(title, WorkbenchPage.NameOf(session), TitleNameMost)));
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			Ui.Button(head.transform, StudioText.Get("ai.ability.close"), app.CloseDialog, ButtonKind.Primary, 150f);
			Ui.Text(panel, StudioText.Get("ai.character.intro"), 17f, false, "muted");
			giveProblem = Ui.Text(panel, "", 17f, false, "error");
			giveProblem.name = "Not given";
			WholeText.On(giveProblem);
			giveProblem.gameObject.SetActive(false);
			HorizontalLayoutGroup body = Ui.Row(panel, 18f, null, "Body");
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			Ui.Size(body, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup column = Ui.Column(body.transform, 8f, null, "Moves and abilities");
			Ui.Size(column, flexibleWidth: 1f, flexibleHeight: 1f);
			leftScroll = UiAnchors.Register("ai.fights", Ui.List(column.transform, out left, 8f));
			AiUi.RoomForBar(left);
			Ui.Size(leftScroll, flexibleHeight: 1f);
			VerticalLayoutGroup right = UiAnchors.Register("ai.watch", Ui.Column(body.transform, 8f, null, "Watch"));
			Ui.Size(right, WatchWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = WatchWidth;
			watch = watch ?? new AiReasoningView(Think, UnitName, AbilityName, StudioText.Get("ai.watch.setup", ("thinker", WorkbenchUi.ShortText(WorkbenchPage.NameOf(session), SetupNameMost)), ("near", UnitName(Gerald)), ("far", UnitName(OtherHero())), ("ally", UnitName(Orc))));
			watch.Build(right.transform);
			Fill();
		}

		/// <summary>How it moves, then its abilities.</summary>
		private void Fill()
		{
			float at = 1f;
			if (leftScroll != null && left.childCount > 0)
			{
				at = leftScroll.verticalNormalizedPosition;
			}
			AiUi.Clear(left);
			bool ranged = session.Ranged;
			MoveWay way = session.Draft.Moves;
			AiUi.Heading(left, StudioText.Get("ai.character.moves"));
			if (session.Draft.Kind == CharacterKind.Hero)
			{
				Ui.Text(left, StudioText.Get("ai.character.hero"), 16f, false, "muted");
			}
			List<MoveWay> shown = CharacterMoves.Offered.Concat(way == MoveWay.Own ? new[] { MoveWay.Own } : new MoveWay[0]).ToList();
			foreach (MoveWay each in shown)
			{
				MoveWay picked = each;
				AiUi.Choice(left, AiWords.Way(each), AiWords.WayText(each, ranged), each == way, () => Move(picked));
			}
			Ui.Text(left, StudioText.Get("ai.character.moves_note"), 15f, false, "muted");
			if (way == MoveWay.Distance && !ranged)
			{
				Ui.Text(left, StudioText.Get("ai.move.distance_melee"), 16f, true, "error");
			}
			if (session.Draft.Kind == CharacterKind.Enemy)
			{
				RetreatRow();
				if (way == MoveWay.Plain && session.Draft.Traits.Contains(AiMoves.RetreatId(session.Draft.Id)))
				{
					Ui.Text(left, StudioText.Get("ai.retreat.plain"), 16f, true, "error");
				}
			}
			List<string> abilities = AiLookup.UsedBy(session.Draft);
			List<string> moves = abilities.Where(a => AiLookup.Of(session.Content, a).DecidesItself).ToList();
			if (moves.Count > 0)
			{
				AiUi.Heading(left, StudioText.Get("ai.character.own_moves"));
				foreach (string id in moves)
				{
					OwnMove(id);
				}
			}
			AiUi.Heading(left, StudioText.Get("ai.character.abilities"));
			List<string> used = abilities.Where(a => !moves.Contains(a)).ToList();
			if (used.All(a => AiLookup.Of(session.Content, a).Passive))
			{
				Ui.Text(left, StudioText.Get("ai.character.none"), 17f, false, "muted");
			}
			foreach (string id in used.Where(a => !AiLookup.Of(session.Content, a).Passive))
			{
				Ability(id);
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(left);
			if (leftScroll != null)
			{
				leftScroll.verticalNormalizedPosition = at;
			}
		}

		/// <summary>Retreats when weak: a check putting the game's RetreatIfWeakAI in a move skill of the character's own (AiMoves: written into the mod at once, added to its skills, saved with it), with its threshold typed (below that share of its health it steps away from enemies).</summary>
		private void RetreatRow()
		{
			string id = AiMoves.RetreatId(session.Draft.Id);
			bool on = session.Draft.Traits.Contains(id);
			int threshold = AiMoves.ThresholdOf(AbilityFiles.Load(session.ModRoot, id)?.Original) ?? AiMoves.UsualThreshold;
			VerticalLayoutGroup card = UiAnchors.Register("ai.retreat", Ui.Card(left, Ui.Pad(16, 16, 10, 12), 6f));
			card.name = "Retreats when weak";
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			RectTransform check = Ui.Node("Check holder", row.transform);
			HorizontalLayoutGroup holder = check.gameObject.AddComponent<HorizontalLayoutGroup>();
			holder.childControlWidth = true;
			holder.childControlHeight = true;
			holder.childForceExpandWidth = false;
			holder.childAlignment = TextAnchor.MiddleLeft;
			Ui.Size(check, flexibleWidth: 1f);
			AiUi.Check(check, StudioText.Get("ai.retreat.label"), on, Retreat);
			TextMeshProUGUI below = Ui.Text(row.transform, StudioText.Get("ai.retreat.below"), 16f, false, on ? "text" : "muted", TextAlignmentOptions.MidlineRight);
			below.enableWordWrapping = false;
			Ui.Size(below).minWidth = below.preferredWidth;
			TMP_InputField field = Ui.TextField(row.transform, AiMoves.UsualThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture), threshold.ToString(System.Globalization.CultureInfo.InvariantCulture), null);
			field.name = "Retreat threshold";
			field.contentType = TMP_InputField.ContentType.IntegerNumber;
			field.interactable = on;
			Ui.Size(field, 80f, 44f, 0f);
			field.onEndEdit.AddListener(text =>
			{
				if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int typed))
				{
					RetreatBelow(typed);
				}
			});
			DialogKeys.OwnReturn(field, null);
			TextMeshProUGUI percent = Ui.Text(row.transform, StudioText.Get("ai.retreat.percent"), 16f, false, on ? "text" : "muted", TextAlignmentOptions.MidlineLeft);
			percent.enableWordWrapping = false;
			Ui.Size(percent).minWidth = percent.preferredWidth;
			Ui.Text(card.transform, StudioText.Get("ai.retreat.text", ("percent", AiMoves.Clamp(threshold))), 15f, false, "muted");
		}

		/// <summary>Turns retreating when weak on (its move skill written into the mod with its threshold, or the one there kept, and added to the character's skills; a character walking the plain way then walks to the nearest enemy, as the game's trolls pair them, since the game turns the plain walk off for any move skill) or off (taken out of its skills; its file stays), and thinks again.</summary>
		public void Retreat(bool on)
		{
			string id = AiMoves.RetreatId(session.Draft.Id);
			if (on == session.Draft.Traits.Contains(id))
			{
				return;
			}
			if (on)
			{
				int threshold = AiMoves.ThresholdOf(AbilityFiles.Load(session.ModRoot, id)?.Original) ?? AiMoves.UsualThreshold;
				if (!WriteRetreat(threshold))
				{
					return;
				}
				session.Draft.Traits.Add(id);
				if (session.Draft.Moves == MoveWay.Plain)
				{
					session.Draft.Moves = MoveWay.Nearest;
				}
			}
			else
			{
				session.Draft.Traits.Remove(id);
			}
			session.Touch(WorkbenchChange.Abilities);
			StudioEvents.Raise("ai.changed", ("what", "retreat"));
			Fill();
			watch?.Changed();
		}

		/// <summary>Sets the share of its health below which the character retreats (1 to 99 percent), its move skill written again, and thinks again.</summary>
		public void RetreatBelow(int threshold)
		{
			string id = AiMoves.RetreatId(session.Draft.Id);
			if (!session.Draft.Traits.Contains(id) || AiMoves.ThresholdOf(AbilityFiles.Load(session.ModRoot, id)?.Original) == AiMoves.Clamp(threshold))
			{
				if (threshold != AiMoves.Clamp(threshold))
				{
					Fill();
				}
				return;
			}
			if (WriteRetreat(threshold))
			{
				StudioEvents.Raise("ai.changed", ("what", "retreat"));
				Fill();
				watch?.Changed();
			}
		}

		private bool WriteRetreat(int threshold)
		{
			try
			{
				string id = AiMoves.WriteRetreat(session.ModRoot, session.Draft.Id, AiMoves.Clamp(threshold), StudioText.Get("ai.retreat.label"), AbilityEditor.ProgramLanguage);
				Debug.Log("STUDIO_AI " + session.Draft.Id + " retreats below " + AiMoves.Clamp(threshold) + "% health (" + id + ")");
			}
			catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
			{
				if (giveProblem != null)
				{
					giveProblem.text = StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(StudioText.Get("ai.retreat.not_written"))), ("second", ModChange.Said(failed, session.ModRoot)));
					giveProblem.gameObject.SetActive(true);
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)giveProblem.transform.parent);
				}
				return false;
			}
			if (giveProblem != null)
			{
				giveProblem.gameObject.SetActive(false);
			}
			session.Ready();
			return true;
		}

		/// <summary>A move skill of its own (an OnThink skill past the four ways: the game's trolls' retreat, the mod's own, retreating when weak): its name, what its actions do, and Change for the mod's (its actions' parameters and its named brain in the AI editor), Copy into the mod for the game's (the copy then in its skills, to change).</summary>
		private void OwnMove(string id)
		{
			AiAbilityFacts facts = AiLookup.Of(session.Content, id);
			VerticalLayoutGroup card = Ui.Card(left, Ui.Pad(16, 16, 10, 12), 6f);
			card.gameObject.name = "Move " + id;
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f);
			TextMeshProUGUI name = Ui.Text(head.transform, AbilityName(id), 20f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(name, flexibleWidth: 1f);
			AbilityDraft own = facts.Mod != null ? AbilityFiles.Load(session.ModRoot, id) : null;
			if (own != null)
			{
				ThemedButton change = WorkbenchUi.Small(head.transform, StudioText.Get("ai.character.change"), () => EditMove(id), ButtonKind.Plain, 90f, 40f);
				change.interactable = AbilityAiDialog.MoveBrainOf(own) != null;
				Ui.WhyDisabled(change, () => StudioText.Get("ai.character.move_no_brain"));
			}
			else if (facts.Mod == null && facts.Known)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("ai.character.copy_move"), () => CopyMove(id), ButtonKind.Plain, 140f, 40f);
			}
			foreach (string type in facts.MoveActions.Distinct())
			{
				Ui.Text(card.transform, AiWords.MoveAction(type), 16f, false, "text");
			}
			if (own == null && facts.Mod == null)
			{
				Ui.Text(card.transform, StudioText.Get("ai.character.game_move"), 15f, false, "muted");
			}
		}

		/// <summary>Opens a mod move skill's editor alone (its actions' parameters, its named brain), this dialog shown again when it goes.</summary>
		public void EditMove(string id)
		{
			AbilityAiDialog.MoveSkill(app, session.ModRoot, id, session.Content, session.CastUnit, Names(), () =>
			{
				session.Ready();
				app.ShowDialog(this);
				watch?.Think(watch.Played);
			});
		}

		/// <summary>Copies one of the game's move skills into the mod (as the library's Make a copy does: "&lt;its name&gt; copy", with a note of where it came from) and puts the copy in the character's skills in its place, to change; thinks again.</summary>
		public void CopyMove(string id)
		{
			string copy;
			if (!AbilityLibrary.GameDrafts().TryGetValue(id, out AbilityDraft original) || session.Content == null)
			{
				return;
			}
			try
			{
				AbilityCaster caster = AbilityCaster.Of(session.Content, session.CastUnit) ?? AbilityCaster.Of(session.Content, AbilityCaster.Gerald);
				HashSet<string> game = new HashSet<string>(session.Content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id));
				copy = AbilityCopy.Make(session.ModRoot, original, AbilityName(id), null, null, caster, game.Contains, StudioText.Current.Code);
				LiveSources.Touch(session.ModRoot, new[] { AbilityFiles.FileOf(session.ModRoot, copy) });
			}
			catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
			{
				if (giveProblem != null)
				{
					giveProblem.text = StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(StudioText.Get("ai.character.not_copied", ("ability", AbilityName(id))))), ("second", ModChange.Said(failed, session.ModRoot)));
					giveProblem.gameObject.SetActive(true);
				}
				return;
			}
			if (copy == null)
			{
				return;
			}
			int at = session.Draft.Traits.IndexOf(id);
			if (at >= 0)
			{
				session.Draft.Traits[at] = copy;
			}
			Debug.Log("STUDIO_AI copied the game's move skill " + id + " into the mod as " + copy);
			session.Ready();
			session.Touch(WorkbenchChange.Abilities);
			StudioEvents.Raise("ai.changed", ("what", "moves"));
			Fill();
			watch?.Changed();
		}

		/// <summary>One ability's card: its name, what its AI goes for, the check that enemies will never use it with its fix, and Change for the mod's own.</summary>
		private void Ability(string id)
		{
			AiAbilityFacts facts = AiLookup.Of(session.Content, id);
			VerticalLayoutGroup card = Ui.Card(left, Ui.Pad(16, 16, 10, 12), 6f);
			card.gameObject.name = "Ability " + id;
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f);
			Sprite icon = WorkbenchIcons.Ability(session.Content?.Catalogue.Ability(id)?.icon);
			if (icon != null)
			{
				Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				picture.transform.SetParent(head.transform, false);
				picture.sprite = icon;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				Ui.Size(picture, 34f, 34f);
			}
			TextMeshProUGUI name = Ui.Text(head.transform, AbilityName(id), 20f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(name, flexibleWidth: 1f);
			AbilityDraft own = facts.Mod != null ? AbilityFiles.Load(session.ModRoot, id) : null;
			bool mine = own != null;
			if (mine && facts.NeverUsed && !facts.Passive)
			{
				AiPreset preset = AiPresets.For(own);
				WorkbenchUi.Small(head.transform, StudioText.Get("ai.character.give", ("preset", AiWords.Preset(preset))), () => Give(id, preset), ButtonKind.Primary, 120f, 40f);
			}
			if (mine)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("ai.character.change"), () => Edit(id), ButtonKind.Plain, 90f, 40f);
			}
			if (!facts.Known)
			{
				Ui.Text(card.transform, StudioText.Get("ai.character.unknown", ("ability", AbilityName(id))), 16f, false, "error");
				return;
			}
			if (facts.Passive)
			{
				Ui.Text(card.transform, StudioText.Get("ai.character.passive", ("ability", AbilityName(id))), 16f, false, "muted");
				return;
			}
			AiGist gist = AiSummary.Of(facts.Brain, facts.Helps);
			if (facts.NeverUsed)
			{
				Ui.Text(card.transform, StudioText.Get("ai.character.never", ("ability", AbilityName(id))), 17f, true, "error");
			}
			else
			{
				Ui.Text(card.transform, AiWords.Gist(gist, AbilityName(id)), 17f, false, "text");
			}
			if (!mine && facts.Mod == null)
			{
				Ui.Text(card.transform, StudioText.Get("ai.character.game_ability"), 15f, false, "muted");
			}
		}

		/// <summary>Moves it another of the game's ways (its move skills set in its traits), and thinks again.</summary>
		public void Move(MoveWay way)
		{
			if (session.Draft.Moves == way || way == MoveWay.Own)
			{
				return;
			}
			session.Draft.Moves = way;
			session.Touch(WorkbenchChange.Abilities);
			StudioEvents.Raise("ai.changed", ("what", "moves"));
			Fill();
			watch?.Changed();
		}

		/// <summary>Gives a mod ability without an AI its kind's preset, saved into its file, and thinks again.</summary>
		public void Give(string id, AiPreset preset)
		{
			AbilityDraft draft = AbilityFiles.Load(session.ModRoot, id);
			if (draft == null)
			{
				return;
			}
			AbilityDraft given = AiAbility.With(draft, AiPresets.Make(preset, AiAbility.ModifierOf(draft)));
			string file;
			try
			{
				file = AbilityFiles.Save(session.ModRoot, given);
			}
			catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
			{
				if (giveProblem != null)
				{
					giveProblem.text = StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(StudioText.Get("ai.character.not_given", ("ability", AbilityFiles.NameOf(session.ModRoot, id, StudioText.Current.Code))))), ("second", ModChange.Said(failed, session.ModRoot)));
					giveProblem.gameObject.SetActive(true);
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)giveProblem.transform.parent);
				}
				return;
			}
			if (giveProblem != null)
			{
				giveProblem.gameObject.SetActive(false);
			}
			Debug.Log("STUDIO_AI gave " + id + " the " + preset + " AI in " + file);
			StudioEvents.Raise("ai.changed", ("what", "ability"));
			session.Ready();
			Fill();
			watch?.Changed();
		}

		/// <summary>Opens an ability's AI editor alone, this dialog shown again when it goes.</summary>
		public void Edit(string id)
		{
			AbilityAiDialog.Alone(app, session.ModRoot, id, session.Content, session.CastUnit, Names(), () =>
			{
				session.Ready();
				app.ShowDialog(this);
				watch?.Think(watch.Played);
			});
		}

		private AiThinking Think(bool wholeFight)
		{
			session.EnsurePreview();
			if (session.Content == null)
			{
				return new AiThinking { answer = AiAnswers.Failed };
			}
			AiThinkRequest request = AiThinkRequest.Usual(session.CastUnit, null, Gerald, OtherHero(), Orc);
			AiThinking thought = AiFight.Think(session.Content, wholeFight ? request.Played(3) : request);
			Debug.Log("STUDIO_AI thought " + session.Draft.Id + " (" + session.CastUnit + "): " + thought.answer + ", " + thought.decisions.Count + " decisions in " + thought.ms.ToString("F0") + " ms");
			return thought;
		}

		private Dictionary<string, string> Names()
		{
			Dictionary<string, string> names = new Dictionary<string, string>();
			foreach (string level in session.Draft.LevelIds.Concat(new[] { session.CastUnit, session.StageUnit }))
			{
				names[level] = WorkbenchPage.NameOf(session);
			}
			return names;
		}

		private string OtherHero()
		{
			return session.Content?.Catalogue.Heroes.Where(h => h.mod == null && h.id != Gerald).Select(h => h.id).FirstOrDefault() ?? Gerald;
		}

		private string UnitName(string label)
		{
			return AiWords.UnitName(session.Content, label, Names());
		}

		private string AbilityName(string id)
		{
			return WorkbenchAbilities.Name(session.Content, id) ?? id;
		}
	}
}
