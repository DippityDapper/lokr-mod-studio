using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The other ways in on the workbench, laid over it without changing its layout: in the status line the "Guide me" toggle (design A: the workbench's sections walked one at a time, the current one highlighted and the rest folded, a strip under the status line with the steps and their checks, what the step is for, Back and Next, and the story and portraits the workbench has no panel for yet; offered once on a first character) and, for a character started from a game unit (design C), what's different from it (a pill with the count, opening the list with an undo on each line); kept up to date with each change.</summary>
	public sealed class WorkbenchWaysIn : MonoBehaviour
	{
		/// <summary>The strip's text size.</summary>
		public const float TextSize = 18f;

		/// <summary>The widest the differences pill gets (a longer text ends in "…").</summary>
		public const float PillMost = 340f;

		/// <summary>The differences list's width.</summary>
		public const float ListWidth = 560f;

		/// <summary>The guide's column's width, in canvas units: it stands in the row of the body, stage and stats in place of a section its step folds (the stats column's width), so the stage keeps its height on every step.</summary>
		public const float ColumnWidth = WorkbenchPage.RightWidth;

		private static (bool body, bool stats, bool abilities)? foldsBefore;

		private WorkbenchPage page;

		private StudioApp app;

		private WorkbenchSession session;

		private RectTransform root;

		private Image guideBox;

		private ThemedButton pill;

		private RectTransform strip;

		private RectTransform controls;

		private RectTransform list;

		private Image frame;

		private RectTransform framed;

		private bool listOpen;

		private bool offering;

		private int? seenMissing;

		private int seenTries;

		private int relayouts;

		/// <summary>Whether the differences list is open.</summary>
		public bool ListOpen => listOpen;

		/// <summary>Whether the first-character offer of the guide shows.</summary>
		public bool Offering => offering;

		/// <summary>The section the guide highlights now, or null.</summary>
		public RectTransform Highlighted => frame != null && framed != null ? framed : null;

		/// <summary>Lays the ways in over a workbench page: the toggle and the pill at the status line's start, the guide's strip under it, the differences list and the highlight over the page.</summary>
		public static WorkbenchWaysIn Build(WorkbenchPage page, StudioApp app, WorkbenchSession session, RectTransform root, Transform status)
		{
			WorkbenchWaysIn ways = root.gameObject.AddComponent<WorkbenchWaysIn>();
			ways.page = page;
			ways.app = app;
			ways.session = session;
			ways.root = root;
			ways.BuildStatus(status);
			ways.strip = Ui.Node("Guide", page.MiddleRow != null ? page.MiddleRow : root);
			LayoutElement width = Ui.Size(ways.strip, ColumnWidth, flexibleHeight: 1f);
			width.minWidth = ColumnWidth;
			ways.strip.gameObject.SetActive(false);
			ways.list = Ui.Node("Differences", root);
			ways.list.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			ways.offering = !session.Guiding && !session.Draft.Saved && !StudioSettings.GuideOffered;
			ways.seenMissing = page.MissingAnimations();
			ways.seenTries = session.Tries;
			session.Changed += ways.Changed;
			Tutorials.Changed += ways.TutorialChanged;
			if (session.Guiding)
			{
				ways.ApplyStep();
			}
			ways.Refresh();
			return ways;
		}

		private void OnDestroy()
		{
			if (session != null)
			{
				session.Changed -= Changed;
			}
			Tutorials.Changed -= TutorialChanged;
		}

		/// <summary>Whether a tutorial's card shows over the program (one running or its finished card, not hidden): the guide's offer then waits, so two guides never show at once.</summary>
		public static bool TutorialShowing => Tutorials.Running != null && !Tutorials.Hidden;

		private bool offerShown;

		/// <summary>A tutorial started, moved, was hidden or closed: the offer shown or hidden to match.</summary>
		private void TutorialChanged()
		{
			if (this != null && root != null && offering && offerShown == TutorialShowing)
			{
				FillStrip();
			}
		}

		/// <summary>How long after a dialog over the workbench closed the guide's step buttons wait before a click moves the guide, in seconds: the second click of a double click on a dialog's list lands on whatever lay under it.</summary>
		public const float SettleSeconds = 0.6f;

		/// <summary>How many frames after the last one a dialog was seen in the guide's step buttons wait as well (a slow frame can hold a whole double click).</summary>
		public const int SettleFrames = 3;

		private float dialogSeen = -100f;

		private int dialogFrame = -100;

		/// <summary>Whether a click on the guide's steps, Back or Next counts now: not while a dialog is open or just after one closed (that click was meant for the dialog), by the clock and by frames.</summary>
		private bool Settled()
		{
			return app == null || (app.Dialog == null && Time.realtimeSinceStartup - dialogSeen >= SettleSeconds && Time.frameCount - dialogFrame > SettleFrames);
		}

		private void Update()
		{
			if (app != null && app.Dialog != null)
			{
				dialogSeen = Time.realtimeSinceStartup;
				dialogFrame = Time.frameCount;
			}
			if (session == null || !session.Guiding)
			{
				return;
			}
			int? missing = page.MissingAnimations();
			if (missing != seenMissing || session.Tries != seenTries)
			{
				seenMissing = missing;
				seenTries = session.Tries;
				FillStrip();
			}
		}

		private void LateUpdate()
		{
			if (session != null && session.Guiding && controls == null && NeedsControls())
			{
				BuildControls();
				framed = controls;
			}
			PlaceControls();
			PlaceOffer();
			Follow();
			if (relayouts > 0 && root != null)
			{
				relayouts--;
				foreach (ScrollRect scroll in root.GetComponentsInChildren<ScrollRect>())
				{
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)scroll.transform);
				}
			}
		}

		/// <summary>Keeps the highlight round the section it marks: an outline stretched over the section as its last child (made again when the section was laid out anew and took it away), so it follows the section through any layout.</summary>
		private void Follow()
		{
			if (framed == null)
			{
				Drop();
				return;
			}
			if (frame != null && frame.transform.parent == framed)
			{
				if (frame.transform.GetSiblingIndex() != framed.childCount - 1)
				{
					frame.transform.SetAsLastSibling();
				}
				return;
			}
			Drop();
			frame = Ui.Image(framed, "input_focused", StudioTheme.Current.ColorOf("target"), "Guide highlight");
			frame.fillCenter = false;
			frame.raycastTarget = false;
			frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(frame.rectTransform, -5f, -5f, -5f, -5f);
		}

		/// <summary>Takes the highlight away.</summary>
		private void Drop()
		{
			if (frame == null)
			{
				frame = null;
				return;
			}
			GameObject gone = frame.gameObject;
			frame = null;
			gone.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(gone);
			}
			else
			{
				DestroyImmediate(gone);
			}
		}

		private void Changed(WorkbenchChange change)
		{
			if (this == null || root == null)
			{
				return;
			}
			if (Typing())
			{
				RefreshPill();
				FillList();
				return;
			}
			Refresh();
		}

		/// <summary>Whether a text field of the strip is being typed in (the strip then waits, so the field stays).</summary>
		private bool Typing()
		{
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			bool inside = selected != null && ((strip != null && selected.transform.IsChildOf(strip)) || (controls != null && selected.transform.IsChildOf(controls)));
			return inside && selected.GetComponent<TMP_InputField>() != null && selected.GetComponent<TMP_InputField>().isFocused;
		}

		/// <summary>Brings everything up to date: the toggle, the pill's count, the strip and an open list.</summary>
		public void Refresh()
		{
			if (guideBox != null)
			{
				guideBox.sprite = StudioTheme.Current.SpriteOf(session.Guiding ? "check_on" : "check_off");
			}
			RefreshPill();
			FillStrip();
			FillList();
		}

		private void BuildStatus(Transform status)
		{
			HorizontalLayoutGroup toggle = UiAnchors.Register("workbench.guide", Ui.Row(status, 8f, Ui.Pad(0, 6, 0, 0), "Guide me"));
			toggle.transform.SetSiblingIndex(0);
			guideBox = Ui.Image(toggle.transform, session.Guiding ? "check_on" : "check_off", null, "Check");
			Ui.Size(guideBox, 26f, 26f).minWidth = 26f;
			TextMeshProUGUI word = Ui.Text(toggle.transform, StudioText.Get("guide.toggle"), WorkbenchUi.NoteSize, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			word.enableWordWrapping = false;
			Ui.Size(word).minWidth = word.preferredWidth;
			Image catcher = toggle.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			Button button = toggle.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.targetGraphic = catcher;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("switch");
				SetGuiding(!session.Guiding);
			});
			if (session.Draft.StartedFrom == null && !GameUnitPatches.ChangesGame(session.Draft))
			{
				return;
			}
			pill = WorkbenchUi.Small(status, "", ToggleList, ButtonKind.Plain, 120f, 32f);
			pill.name = "Differences pill";
			UiAnchors.Register("workbench.differences", pill);
			pill.label.fontSize = 17f;
			pill.label.overflowMode = TextOverflowModes.Ellipsis;
			pill.transform.SetSiblingIndex(1);
		}

		private void RefreshPill()
		{
			if (pill == null)
			{
				return;
			}
			int count = session.Differences().Count(d => d.Field != CharacterDifferenceFields.Name);
			if (session.ChangesGame)
			{
				pill.label.text = StudioText.Plural("game_changes.pill", count, ("unit", session.StartName ?? ""));
			}
			else
			{
				pill.label.text = StudioText.Plural("differences.pill", count, ("unit", session.StartName ?? ""));
			}
			LayoutElement size = pill.GetComponent<LayoutElement>();
			float wide = Mathf.Min(PillMost, Mathf.Max(120f, pill.label.preferredWidth + 26f));
			size.preferredWidth = wide;
			size.minWidth = wide;
			WorkbenchPage.Face(pill, listOpen ? ButtonKind.Primary : ButtonKind.Plain);
		}

		/// <summary>Turns the guide on (at its step, the rest of the sections folded, the folds there were kept) or off (the folds put back), and answers the offer.</summary>
		public void SetGuiding(bool on)
		{
			if (offering)
			{
				offering = false;
				StudioSettings.GuideOffered = true;
			}
			if (on == session.Guiding)
			{
				Refresh();
				return;
			}
			session.Guiding = on;
			if (on)
			{
				StudioEvents.Raise("guide.started");
				foldsBefore = page.Folds;
				ApplyStep();
			}
			else
			{
				(bool body, bool stats, bool abilities) before = foldsBefore ?? (false, false, false);
				foldsBefore = null;
				page.Fold(before.body, before.stats, before.abilities);
				framed = null;
				Drop();
				BuildControls();
			}
			Refresh();
		}

		/// <summary>Goes to a step of the guide: the section it is about opened and highlighted, the others folded.</summary>
		public void GoTo(GuideStep step)
		{
			session.GuideAt = step;
			ApplyStep();
			FillStrip();
		}

		/// <summary>Folds and highlights for the step the guide is at (the strip's own controls for the portraits and the story; the body column scrolled to its animations for that step).</summary>
		private void ApplyStep()
		{
			switch (session.GuideAt)
			{
				case GuideStep.Body:
				case GuideStep.Animations:
					page.Fold(false, true, true);
					if (session.GuideAt == GuideStep.Animations)
					{
						page.ShowAnimations();
					}
					break;
				case GuideStep.Stats:
					page.Fold(true, false, true);
					break;
				case GuideStep.Abilities:
					page.Fold(true, true, false);
					break;
				default:
					page.Fold(true, true, true);
					break;
			}
			relayouts = 3;
		}

		private void FillStrip()
		{
			if (strip == null)
			{
				return;
			}
			Clear(strip);
			FillOffer();
			strip.gameObject.SetActive(session.Guiding);
			page.PlaceGuide(strip, OnLeft());
			if (!session.Guiding)
			{
				return;
			}
			VerticalLayoutGroup panel = UiAnchors.Register("guide.strip", WorkbenchUi.Panel(strip, Ui.Pad(14, 14, 10, 12), 8f, "Guide strip"));
			Ui.Stretch((RectTransform)panel.transform);
			List<GuideCheck> checks = CharacterGuide.All(session.Draft, session.Problems(), page.MissingAnimations(), session.Tries);
			GuideCheck current = checks.First(c => c.Step == session.GuideAt);
			GuideStep? before = CharacterGuide.Previous(session.GuideAt);
			GuideStep? next = CharacterGuide.Next(session.GuideAt);
			bool done = current.Mark == GuideMark.Good || current.Mark == GuideMark.NotNeeded;
			HorizontalLayoutGroup about = Ui.Row(panel.transform, 10f, null, "About the step");
			about.childAlignment = TextAnchor.UpperLeft;
			Image stepMark = Mark(about.transform, current.Mark, 20f);
			stepMark.gameObject.name = "Step mark";
			stepMark.gameObject.SetActive(current.Mark != GuideMark.Waiting);
			TextMeshProUGUI title = Ui.Text(about.transform, StudioText.Get("guide.title", ("step", CharacterGuide.Steps.ToList().IndexOf(session.GuideAt) + 1), ("count", CharacterGuide.Steps.Count), ("name", WaysInWords.Step(session.GuideAt))), TextSize + 2f, true, "text");
			TextLines.Cap(title, TitleLines);
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			string checkWords = done && next.HasValue ? StudioText.Get("guide.check.done", ("check", WaysInWords.Check(current)), ("next", StudioText.Get("guide.next", ("step", WaysInWords.Step(next.Value))))) : WaysInWords.Check(current);
			Color checkColor = StudioTheme.Current.ColorOf(current.Mark == GuideMark.Waiting ? "text" : ColorOf(current.Mark));
			ScrollRect words = Ui.List(panel.transform, out RectTransform said, 6f);
			words.gameObject.name = "Step words";
			Ui.Size(words, flexibleHeight: 1f);
			TextMeshProUGUI help = Ui.Text(said, "", TextSize, false, "muted");
			string name = WorkbenchUi.ShortName(help, WorkbenchPage.NameOf(session), NameMost);
			string opponent = WorkbenchUi.ShortName(help, WorkbenchOpponent.Of(session.Content, session.Source, session.Opponent)?.Name ?? session.Opponent, NameMost);
			help.text = StudioText.Get("guide.about", ("help", WaysInWords.Help(session.GuideAt, session.Draft.Kind, name, opponent)), ("check", "<color=#" + ColorUtility.ToHtmlStringRGB(checkColor) + "><b>" + checkWords + "</b></color>"));
			help.richText = true;
			help.gameObject.name = "Step help";
			TextMeshProUGUI good = Ui.Text(said, StudioText.Get("guide.good_count", ("good", CharacterGuide.Good(checks)), ("count", checks.Count)), TextSize - 1f, false, "muted");
			good.gameObject.name = "Good count";
			FlowLayout steps = SentenceView.Flow(panel.transform, "Steps");
			steps.wordGap = 6f;
			steps.lineGap = 6f;
			for (int i = 0; i < checks.Count; i++)
			{
				StepChip(steps.transform, checks[i], i + 1);
			}
			Compact(steps.transform);
			HorizontalLayoutGroup moves = Ui.Row(panel.transform, 8f, null, "Guide moves");
			ThemedButton back = WorkbenchUi.Small(moves.transform, StudioText.Get("guide.back"), () =>
			{
				if (before.HasValue && Settled())
				{
					GoTo(before.Value);
				}
			}, ButtonKind.Plain, 80f, ChipHeight + 4f);
			back.name = "Guide back";
			back.interactable = before.HasValue;
			Ui.WhyDisabled(back, () => StudioText.Get("guide.why_first"));
			Ui.Space(moves.transform);
			ThemedButton forward = WorkbenchUi.Small(moves.transform, next.HasValue ? StudioText.Get("guide.next", ("step", WaysInWords.Step(next.Value))) : StudioText.Get("guide.finish"), () =>
			{
				if (!Settled())
				{
					return;
				}
				if (next.HasValue)
				{
					GoTo(next.Value);
				}
				else
				{
					SetGuiding(false);
				}
			}, done ? ButtonKind.Go : ButtonKind.Primary, 120f, ChipHeight + 4f);
			forward.name = "Guide next";
			GiveWay(moves.transform);
			BuildControls();
			framed = page.SectionOf(session.GuideAt) ?? controls;
			Follow();
			LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			PlaceControls();
		}

		/// <summary>Whether the guide's column stands on the left, in place of the body panel (its step folds the body and has the stats column open or holding its own controls: the stats, a hero's portraits, the story), else on the right in place of the stats.</summary>
		public bool OnLeft()
		{
			return session != null && (session.GuideAt == GuideStep.Stats || StepHasControls(session));
		}

		/// <summary>The guide's column (in the row of the body, stage and stats while it guides), or null.</summary>
		public RectTransform Column => strip != null && strip.gameObject.activeSelf ? strip : null;

		/// <summary>The most lines the step's title takes in the guide's column (a longer one ends in "…").</summary>
		public const int TitleLines = 2;

		/// <summary>The height of the guide's step chips, Back and Next.</summary>
		public const float ChipHeight = 36f;

		/// <summary>The widest the character's (or its opponent's) name gets in what a step is for, in canvas units (a longer one is shortened in its middle).</summary>
		public const float NameMost = 240f;

		/// <summary>Keeps Back and Next inside the guide's column (a long translation): Back at most its narrowest, Next the rest, their words ending in "…".</summary>
		private void GiveWay(Transform moves)
		{
			float room = ColumnWidth - 28f;
			foreach (ThemedButton button in moves.GetComponentsInChildren<ThemedButton>())
			{
				LayoutElement size = button.GetComponent<LayoutElement>();
				size.preferredWidth = Mathf.Min(size.preferredWidth, button.name == "Guide next" ? room - BackMost - 8f : BackMost);
				size.minWidth = Mathf.Min(size.minWidth, size.preferredWidth);
				button.label.overflowMode = TextOverflowModes.Ellipsis;
			}
		}

		/// <summary>The widest Back gets in the guide's column, in canvas units.</summary>
		public const float BackMost = 110f;

		/// <summary>The first character's offer of the guide: a card with Guide me and No thanks at the top of the stats column, the stats starting under it while it shows (PlaceOffer), so it covers none of them; none once answered or while a tutorial's card shows.</summary>
		private void FillOffer()
		{
			if (offerCard != null)
			{
				GameObject gone = offerCard.gameObject;
				offerCard = null;
				gone.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(gone);
				}
				else
				{
					DestroyImmediate(gone);
				}
			}
			offerShown = offering && !TutorialShowing && !session.Guiding;
			if (!offerShown)
			{
				page.StatsFrom(0f);
				return;
			}
			VerticalLayoutGroup panel = UiAnchors.Register("guide.strip", WorkbenchUi.Panel(root, Ui.Pad(16, 16, 12, 14), 10f, "Guide offer"));
			panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			offerCard = (RectTransform)panel.transform;
			offerCard.anchorMin = new Vector2(1f, 1f);
			offerCard.anchorMax = new Vector2(1f, 1f);
			offerCard.pivot = new Vector2(1f, 1f);
			offerCard.sizeDelta = new Vector2(OfferWidth, 100f);
			ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			Image edge = Ui.Image(offerCard, "input_focused", StudioTheme.Current.ColorOf("target"), "Offer edge");
			edge.fillCenter = false;
			edge.raycastTarget = false;
			edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(edge.rectTransform, -3f, -3f, -3f, -3f);
			TextMeshProUGUI offered = Ui.Text(panel.transform, StudioText.Get("guide.offer", ("guide", StudioText.Get("guide.toggle"))), TextSize + 1f, false, "text", TextAlignmentOptions.MidlineLeft);
			offered.gameObject.name = "Offer words";
			HorizontalLayoutGroup offer = Ui.Row(panel.transform, 10f, null, "Offer");
			Ui.Space(offer.transform);
			ThemedButton yes = WorkbenchUi.Small(offer.transform, StudioText.Get("guide.offer_yes"), () => SetGuiding(true), ButtonKind.Primary, 120f, 40f);
			yes.name = "Guide me yes";
			ThemedButton no = WorkbenchUi.Small(offer.transform, StudioText.Get("guide.offer_no"), () => SetGuiding(false), ButtonKind.Plain, 110f, 40f);
			no.name = "Guide me no";
			float room = OfferWidth - 32f;
			if (yes.GetComponent<LayoutElement>().preferredWidth + no.GetComponent<LayoutElement>().preferredWidth + offer.spacing > room)
			{
				HorizontalLayoutGroup under = Ui.Row(panel.transform, 10f, null, "Offer under");
				Ui.Space(under.transform);
				no.transform.SetParent(under.transform, false);
				foreach (ThemedButton button in new[] { yes, no })
				{
					WorkbenchUi.WrapWithin(button, room);
				}
			}
			PlaceOffer();
		}

		/// <summary>The offer card's width, in canvas units: the stats column's it lies over, so the body column (where the guide starts) and the stage stay in view.</summary>
		public const float OfferWidth = WorkbenchPage.RightWidth;

		private RectTransform offerCard;

		/// <summary>The offer's card, or null while it doesn't show.</summary>
		public RectTransform OfferCard => offerCard;

		/// <summary>The space between the offer's card and the stats under it, in canvas units.</summary>
		public const float OfferGap = 10f;

		/// <summary>Keeps the offer's card at the top of the stats column as laid out (it is laid over the workbench, not in its rows; just under the status line while the column isn't laid out), the stats panel starting under it so it covers none of them.</summary>
		private void PlaceOffer()
		{
			if (offerCard == null)
			{
				return;
			}
			RectTransform column = page.StatsColumn;
			Vector2 at = new Vector2(0f, -(page.StatusBottom + 6f));
			if (column != null && column.gameObject.activeInHierarchy && column.rect.width > 1f)
			{
				Vector3[] corners = new Vector3[4];
				column.GetWorldCorners(corners);
				Vector2 corner = root.InverseTransformPoint(corners[2]);
				at = corner - new Vector2(root.rect.xMax, root.rect.yMax);
				page.StatsFrom(offerCard.rect.height + OfferGap);
			}
			if (offerCard.anchoredPosition != at)
			{
				offerCard.anchoredPosition = at;
			}
			if (offerCard.GetSiblingIndex() != root.childCount - 1)
			{
				offerCard.SetAsLastSibling();
			}
		}

		/// <summary>Whether the step the guide is at has its own controls (a hero's portraits, the story), which the workbench has no panel for yet.</summary>
		private bool NeedsControls()
		{
			return StepHasControls(session);
		}

		/// <summary>Whether a session's guide is at a step with its own controls laid over the folded stats column (a hero's portraits, the story): the stats panel then folds to its heading's line to make room for them.</summary>
		public static bool StepHasControls(WorkbenchSession session)
		{
			return session != null && session.Guiding && (session.GuideAt == GuideStep.Story || (session.GuideAt == GuideStep.Portraits && session.Draft.Kind == CharacterKind.Hero));
		}

		/// <summary>The step's own controls, in a panel laid over the folded stats column under its heading (made again when the column is laid out anew and takes it away), scrolling when the column is short (the abilities strip open); none for the other steps.</summary>
		private void BuildControls()
		{
			if (controls != null)
			{
				GameObject gone = controls.gameObject;
				controls = null;
				gone.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(gone);
				}
				else
				{
					DestroyImmediate(gone);
				}
			}
			RectTransform column = page.SectionOf(GuideStep.Stats);
			if (!session.Guiding || !NeedsControls() || column == null)
			{
				return;
			}
			bool story = session.GuideAt == GuideStep.Story;
			VerticalLayoutGroup panel = WorkbenchUi.Panel(column, Ui.Pad(16, 16, 12, 14), 8f, story ? "Story" : "Portraits");
			panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			controls = (RectTransform)panel.transform;
			controls.anchorMin = Vector2.zero;
			controls.anchorMax = Vector2.one;
			controls.pivot = new Vector2(0.5f, 1f);
			Ui.Text(panel.transform, WaysInWords.Step(session.GuideAt), 22f, true, "text");
			ScrollRect list = Ui.List(panel.transform, out RectTransform content, 8f);
			list.gameObject.name = story ? "Story list" : "Portraits list";
			Ui.Size(list, flexibleHeight: 1f);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 4, 0, 6);
			if (story)
			{
				Story(content);
			}
			else
			{
				Portraits(content);
			}
			PlaceControls();
		}

		/// <summary>Puts the step's controls under the folded stats heading, to the column's foot.</summary>
		private void PlaceControls()
		{
			if (controls == null || controls.parent == null)
			{
				return;
			}
			RectTransform column = (RectTransform)controls.parent;
			float top = 0f;
			if (column.childCount > 0 && column.GetChild(0) != controls)
			{
				top = ((RectTransform)column.GetChild(0)).rect.height + 12f;
			}
			Vector2 offsetMax = new Vector2(0f, -top);
			if (controls.offsetMax != offsetMax || controls.offsetMin != Vector2.zero)
			{
				controls.offsetMin = Vector2.zero;
				controls.offsetMax = offsetMax;
			}
		}

		/// <summary>The most rows the guide's step chips take with their names (a long translation): past it, the steps other than the one the guide is at show only their number and mark, their names on hover, so the step's words keep their room.</summary>
		public const int ChipRows = 3;

		/// <summary>Shows only the number of every step's chip but the guide's own when the chips with their names would take more than ChipRows rows of the column.</summary>
		private void Compact(Transform steps)
		{
			float room = ColumnWidth - 28f;
			List<ThemedButton> chips = steps.GetComponentsInChildren<ThemedButton>().ToList();
			if (chips.Sum(c => c.GetComponent<LayoutElement>().preferredWidth + 6f) <= room * ChipRows)
			{
				return;
			}
			for (int i = 0; i < chips.Count; i++)
			{
				ThemedButton chip = chips[i];
				if (chip.name == "Guide step " + session.GuideAt)
				{
					continue;
				}
				Ui.Tooltip(chip, chip.label.text);
				chip.label.text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
				LayoutElement size = chip.GetComponent<LayoutElement>();
				float wide = chip.label.preferredWidth + 48f;
				size.preferredWidth = wide;
				size.minWidth = wide;
			}
		}

		/// <summary>One step's chip: its number and name with its mark, the current one in the primary face; a click goes there.</summary>
		private void StepChip(Transform parent, GuideCheck check, int number)
		{
			GuideStep step = check.Step;
			ThemedButton chip = WorkbenchUi.Small(parent, StudioText.Get("guide.chip", ("number", number), ("step", WaysInWords.Step(step))), () =>
			{
				if (Settled())
				{
					GoTo(step);
				}
			}, step == session.GuideAt ? ButtonKind.Primary : ButtonKind.Plain, 60f, ChipHeight);
			chip.name = "Guide step " + step;
			chip.label.fontSize = 17f;
			chip.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = chip.GetComponent<LayoutElement>();
			float wide = Mathf.Min(ColumnWidth - 28f, chip.label.preferredWidth + 48f);
			size.preferredWidth = wide;
			size.minWidth = wide;
			size.flexibleWidth = 0f;
			Ui.Stretch(chip.label.rectTransform, 10f, 3f, 30f, 5f);
			if (check.Mark == GuideMark.Waiting)
			{
				return;
			}
			Image mark = Mark(chip.transform, check.Mark, 16f);
			RectTransform rect = mark.rectTransform;
			rect.anchorMin = new Vector2(1f, 0.5f);
			rect.anchorMax = new Vector2(1f, 0.5f);
			rect.pivot = new Vector2(1f, 0.5f);
			rect.anchoredPosition = new Vector2(-10f, 1f);
			rect.sizeDelta = new Vector2(16f, 16f);
			mark.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		}

		/// <summary>A mark's icon (a tick when good or not needed, a cross for a problem or a warning; none while waiting).</summary>
		private static Image Mark(Transform parent, GuideMark mark, float side)
		{
			bool good = mark == GuideMark.Good || mark == GuideMark.NotNeeded;
			Image icon = Ui.Image(parent, good ? "icon_check" : "icon_cross", StudioTheme.Current.ColorOf(ColorOf(mark)), "Mark");
			icon.raycastTarget = false;
			Ui.Size(icon, side, side).minWidth = side;
			icon.enabled = mark != GuideMark.Waiting;
			return icon;
		}

		/// <summary>A mark's theme colour.</summary>
		private static string ColorOf(GuideMark mark)
		{
			switch (mark)
			{
				case GuideMark.Good: return "ok";
				case GuideMark.Problem: return "error";
				case GuideMark.Warning: return "slotStatus";
				default: return "muted";
			}
		}

		/// <summary>The portraits step's controls: drawn from the body's portrait pose or not, how many slots have their own picture, where the pictures themselves are seen and set (the hero's page), and the button opening it.</summary>
		private void Portraits(Transform parent)
		{
			Check(parent, StudioText.Get("guide.portraits.from_pose"), session.Draft.PortraitsFromPose, on => session.SetPortraitsFromPose(on), true);
			Ui.Text(parent, StudioText.Plural("guide.portraits.pictures", session.Draft.Portraits.Count, ("slots", Enum.GetValues(typeof(PortraitSlot)).Length)), TextSize, false, "muted");
			string section = StudioText.Get("workbench.hero_section");
			Ui.Text(parent, StudioText.Get("guide.portraits.where", ("page", section)), TextSize, false, "text").gameObject.name = "Portraits where";
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Open portraits");
			ThemedButton open = WorkbenchUi.Small(row.transform, StudioText.Get("guide.portraits.open", ("page", section)), () => app.Show(new HeroPage(session)), ButtonKind.Primary, 120f, 42f);
			open.name = "Open hero page";
			LayoutElement size = open.GetComponent<LayoutElement>();
			size.minWidth = Mathf.Min(size.minWidth, 300f);
			size.preferredWidth = Mathf.Min(size.preferredWidth, 300f);
			open.label.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Space(row.transform);
		}

		/// <summary>The story step's controls: the name, and for a hero whether it is on the roster, with the legends or the companions, locked, and its story.</summary>
		private void Story(Transform parent)
		{
			Ui.Text(parent, StudioText.Get("guide.story.name"), TextSize, true, "text");
			TMP_InputField name = Ui.TextField(parent, StudioText.Get("workbench.name_hint"), session.Draft.Name.InEnglish ?? "", null);
			name.name = "Story name";
			Ui.Size(name, height: 44f, flexibleWidth: 1f);
			name.onEndEdit.AddListener(text =>
			{
				session.Rename(text.Trim());
				page.ShowName(session.Draft.Name.InEnglish ?? "");
			});
			if (session.Draft.Kind != CharacterKind.Hero)
			{
				return;
			}
			CharacterRoster entry = session.Draft.Roster;
			Check(parent, StudioText.Get("guide.story.on_roster"), entry.OnRoster, on => session.SetRoster(on, entry.Legend, entry.Locked), true);
			if (entry.OnRoster)
			{
				HorizontalLayoutGroup place = Ui.Row(parent, 8f, null, "Roster place");
				ThemedButton legend = WorkbenchUi.Small(place.transform, StudioText.Get("guide.story.legend"), () => session.SetRoster(true, true, entry.Locked), entry.Legend ? ButtonKind.Primary : ButtonKind.Plain, 90f, 36f);
				legend.label.fontSize = 17f;
				ThemedButton companion = WorkbenchUi.Small(place.transform, StudioText.Get("guide.story.companion"), () => session.SetRoster(true, false, entry.Locked), entry.Legend ? ButtonKind.Plain : ButtonKind.Primary, 90f, 36f);
				companion.label.fontSize = 17f;
				foreach (ThemedButton choice in new[] { legend, companion })
				{
					LayoutElement size = choice.GetComponent<LayoutElement>();
					size.minWidth = Mathf.Min(size.preferredWidth, 90f);
					choice.label.overflowMode = TextOverflowModes.Ellipsis;
				}
				Ui.Space(place.transform);
				Check(parent, StudioText.Get("guide.story.locked"), entry.Locked, on => session.SetRoster(true, entry.Legend, on), true);
			}
			Ui.Text(parent, StudioText.Get("guide.story.lore"), TextSize, true, "text");
			TMP_InputField lore = Ui.TextField(parent, StudioText.Get("guide.story.lore_hint"), session.Draft.Lore.InEnglish ?? "", null);
			lore.name = "Story lore";
			lore.lineType = TMP_InputField.LineType.MultiLineNewline;
			lore.textComponent.enableWordWrapping = true;
			lore.textComponent.alignment = TextAlignmentOptions.TopLeft;
			((TextMeshProUGUI)lore.placeholder).alignment = TextAlignmentOptions.TopLeft;
			((TextMeshProUGUI)lore.placeholder).enableWordWrapping = true;
			lore.textComponent.fontSize = TextSize;
			((TextMeshProUGUI)lore.placeholder).fontSize = TextSize;
			lore.pointSize = TextSize;
			Ui.Size(lore, height: 96f, flexibleWidth: 1f).minHeight = 96f;
			lore.onEndEdit.AddListener(text => session.SetLore(text));
		}

		/// <summary>A checkbox of the theme's pictures with a label, calling changed with its new state.</summary>
		private static void Check(Transform parent, string label, bool on, Action<bool> changed, bool wrap = false)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Check " + on);
			row.childAlignment = TextAnchor.UpperLeft;
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Box");
			Ui.Size(box, 24f, 24f).minWidth = 24f;
			TextMeshProUGUI text = Ui.Text(row.transform, label, TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = wrap;
			text.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
			if (wrap)
			{
				Ui.Size(text, flexibleWidth: 1f);
			}
			else
			{
				Ui.Size(text).minWidth = Mathf.Min(text.preferredWidth, 260f);
			}
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.targetGraphic = catcher;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("switch");
				changed(!on);
			});
		}

		/// <summary>Opens or closes the list of what's different from the start.</summary>
		public void ToggleList()
		{
			listOpen = !listOpen;
			FillList();
			RefreshPill();
		}

		/// <summary>Where the list opens: a little under the status line's end (WorkbenchPage.StatusBottom), as an offset from the root's top.</summary>
		private float UnderStatus()
		{
			return -(page.StatusBottom + 14f);
		}

		private void FillList()
		{
			if (list == null)
			{
				return;
			}
			Clear(list);
			list.gameObject.SetActive(listOpen);
			if (!listOpen)
			{
				return;
			}
			list.anchorMin = new Vector2(0f, 1f);
			list.anchorMax = new Vector2(0f, 1f);
			list.pivot = new Vector2(0f, 1f);
			list.anchoredPosition = new Vector2(WorkbenchPage.LeftWidth + 24f, UnderStatus());
			list.sizeDelta = Vector2.zero;
			list.SetAsLastSibling();
			Image back = Ui.Image(list, "panel", null, "Differences list");
			RectTransform rect = back.rectTransform;
			rect.anchorMin = new Vector2(0f, 1f);
			rect.anchorMax = new Vector2(0f, 1f);
			rect.pivot = new Vector2(0f, 1f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = new Vector2(ListWidth, 100f);
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(18, 18, 14, 18);
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			string unit = session.StartName ?? "";
			List<CharacterDifference> differences = session.Differences();
			HorizontalLayoutGroup head = Ui.Row(back.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(head.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("differences.title", ("unit", unit)), 22f, true, "text");
			Ui.Text(words.transform, StudioText.Get("differences.text", ("unit", unit)), TextSize, false, "muted");
			WorkbenchUi.Small(head.transform, StudioText.Get("common.close"), ToggleList, ButtonKind.Plain, 70f, 38f);
			CharacterDraft start = session.Start;
			Func<string, string> names = id => WorkbenchAbilities.Name(session.Content, id);
			Transform rows = back.transform;
			if (differences.Count > MostShown)
			{
				ScrollRect scroll = Ui.List(back.transform, out RectTransform content, 8f);
				Ui.Size(scroll, height: ScrollHeight);
				content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 4);
				rows = content;
			}
			foreach (CharacterDifference difference in differences)
			{
				VerticalLayoutGroup card = Ui.Card(rows, Ui.Pad(14, 10, 6, 8), 0f);
				card.gameObject.name = "Difference " + difference.Field;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
				TextMeshProUGUI said = Ui.Text(row.transform, WaysInWords.Difference(difference, session.Draft, start, names), TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				Ui.Size(said, flexibleWidth: 1f);
				if (difference.CanUndo)
				{
					CharacterDifference undone = difference;
					string what = WaysInWords.Difference(difference, session.Draft, start, names);
					WorkbenchUi.Small(row.transform, StudioText.Get("differences.undo"), () =>
					{
						session.Undo(undone);
						page.Undone(StudioText.Get("workbench.caption.undone", ("what", what)));
					}, ButtonKind.Plain, 70f, 36f).name = "Undo " + difference;
				}
			}
			HorizontalLayoutGroup foot = Ui.Row(back.transform, 10f);
			TextMeshProUGUI rest = Ui.Text(foot.transform, StudioText.Get("differences.rest", ("unit", unit)), TextSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(rest, flexibleWidth: 1f);
			ThemedButton all = WorkbenchUi.Small(foot.transform, StudioText.Get("differences.undo_all"), () =>
			{
				session.UndoAll();
				page.Undone(StudioText.Get("workbench.caption.undone_all", ("unit", unit)));
			}, ButtonKind.Plain, 100f, 38f);
			all.name = "Undo all";
			all.interactable = differences.Any(d => d.CanUndo);
			GameContentUi.SaveChoice(back.transform, session, FillList);
		}

		/// <summary>The most differences the list shows without scrolling.</summary>
		public const int MostShown = 5;

		/// <summary>The list's height when it scrolls.</summary>
		public const float ScrollHeight = 300f;

		private static void Clear(RectTransform rect)
		{
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
		}
	}
}
