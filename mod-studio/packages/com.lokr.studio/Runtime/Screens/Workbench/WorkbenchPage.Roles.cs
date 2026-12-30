using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's animation roles (WorkbenchSession.Roles): in the body column, Your animations (each of its own art's animations as its artist named it, with Plays as and a note, and the choices kept for animations the art no longer has, with Pick another), and on each of the game's animations below it the one it comes From; each picked in a popover.</summary>
	public sealed partial class WorkbenchPage
	{
		/// <summary>What its own art's animations play as, worked out when the body column was last laid out.</summary>
		private List<ArtRolePlan> rolePlans = new List<ArtRolePlan>();

		/// <summary>The choices kept for animations its own art no longer has, as last laid out.</summary>
		private List<ArtRoleGone> roleGone = new List<ArtRoleGone>();

		/// <summary>The artist's name of the animation of Your animations last clicked, shown picked.</summary>
		private string selectedArt;

		/// <summary>The page the workbench is built in, which holds the popovers' layer.</summary>
		private RectTransform pagePanel;

		private RectTransform rolePopLayer;

		private Popover rolePopover;

		/// <summary>Scrolls the body column to Your animations (its heading at the top, as far as it scrolls), laid out at once.</summary>
		public void ShowRoles()
		{
			if (bodyList == null || bodyList.content == null || BodyShownFolded)
			{
				return;
			}
			RectTransform heading = bodyList.content.Cast<RectTransform>().FirstOrDefault(c => c.name == "Your animations");
			if (heading == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyList.transform.parent);
			Vector3[] corners = new Vector3[4];
			heading.GetWorldCorners(corners);
			float top = -bodyList.content.InverseTransformPoint(corners[1]).y;
			float most = Mathf.Max(0f, bodyList.content.rect.height - bodyList.viewport.rect.height);
			bodyScroll = Mathf.Clamp(top - 4f, 0f, most);
			bodyList.content.anchoredPosition = new Vector2(bodyList.content.anchoredPosition.x, bodyScroll);
		}

		/// <summary>Opens the Plays as choices of one of Your animations (by its artist's name), as its chip does; whether it was there.</summary>
		public bool OpenPlaysAs(string artist)
		{
			Transform card = bodyList == null ? null : bodyList.content.Cast<Transform>().FirstOrDefault(c => c.name == "Art animation " + artist);
			ThemedButton chip = card == null ? null : card.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Plays as chip");
			chip?.onClick.Invoke();
			return chip != null;
		}

		/// <summary>A body warning's Plays as (BodyNeedChecks): the body column opened (its other animations shown when the one asked isn't among the main ones), scrolled to the game's animation the fight asks (SpecialAttack) and its From choices opened, to give one of its own art's animations that name; whether it was there.</summary>
		public bool ShowPlaysAs(string animation)
		{
			if (string.IsNullOrEmpty(animation))
			{
				return false;
			}
			if (bodyFolded)
			{
				bodyFolded = false;
				DockLayout();
			}
			if (!WorkbenchAnimations.MainOrder.Contains(animation))
			{
				moreAnimations = true;
			}
			FillBody();
			Transform card = bodyList == null || bodyList.content == null ? null : bodyList.content.Cast<Transform>().FirstOrDefault(c => c.name == "Animation " + animation);
			if (card == null || BodyShownFolded)
			{
				return false;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyList.transform.parent);
			Vector3[] corners = new Vector3[4];
			((RectTransform)card).GetWorldCorners(corners);
			float top = -bodyList.content.InverseTransformPoint(corners[1]).y;
			float most = Mathf.Max(0f, bodyList.content.rect.height - bodyList.viewport.rect.height);
			bodyScroll = Mathf.Clamp(top - 4f, 0f, most);
			bodyList.content.anchoredPosition = new Vector2(bodyList.content.anchoredPosition.x, bodyScroll);
			return OpenFrom(animation);
		}

		/// <summary>Opens the From choices of one of the game's animations (as the fight names it: Idle, SpecialAttack), as its chip does; whether it was there.</summary>
		public bool OpenFrom(string animation)
		{
			Transform card = bodyList == null ? null : bodyList.content.Cast<Transform>().FirstOrDefault(c => c.name == "Animation " + animation);
			ThemedButton chip = card == null ? null : card.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "From chip");
			chip?.onClick.Invoke();
			return chip != null;
		}

		/// <summary>Closes a roles popover that is open.</summary>
		public void CloseRoleChoices()
		{
			rolePopover?.Close();
			rolePopover = null;
		}

		/// <summary>The layer the roles' popovers open in, over the whole page (made again when the page was built anew).</summary>
		private RectTransform RolePopLayer()
		{
			if (rolePopLayer == null && pagePanel != null)
			{
				rolePopLayer = Ui.Stretch(Ui.Node("Role popovers", pagePanel));
			}
			rolePopLayer?.SetAsLastSibling();
			return rolePopLayer;
		}

		/// <summary>Opens a popover of choices under a chip, closing one already open.</summary>
		private void RoleChoices(RectTransform chip, string title, List<(string label, string note, bool current, Action pick)> rows)
		{
			rolePopover?.Close();
			RectTransform layer = RolePopLayer();
			if (layer == null)
			{
				return;
			}
			rolePopover = Popover.Show(layer, chip, title, (pop, panel) => Popover.Choices(pop, panel, rows, 480f));
			rolePopover.Side = left;
		}

		/// <summary>Your animations, in the body column: a heading, then each of its own art's animations as its artist named it with what it plays as, then each choice kept for an animation the art no longer has; nothing without own art read.</summary>
		private void YourAnimations(RectTransform content)
		{
			rolePlans = session.RolePlans(out roleGone);
			if (rolePlans.Count == 0 && roleGone.Count == 0)
			{
				return;
			}
			TextMeshProUGUI heading = Ui.Text(content, StudioText.Get("workbench.roles.heading"), WorkbenchUi.RowSize, true, "text");
			heading.gameObject.name = "Your animations";
			UiAnchors.Register("workbench.roles", heading);
			Ui.Text(content, StudioText.Get("workbench.roles.intro"), WorkbenchUi.NoteSize, false, "muted");
			foreach (ArtRolePlan plan in rolePlans)
			{
				RoleCard(content, plan);
			}
			foreach (ArtRoleGone gone in roleGone)
			{
				GoneCard(content, gone);
			}
		}

		/// <summary>The heading over the game's animations, when Your animations is shown above them.</summary>
		private void GameAnimationsHeading(RectTransform content)
		{
			if (rolePlans.Count > 0 || roleGone.Count > 0)
			{
				Ui.Text(content, StudioText.Get("workbench.roles.game_heading"), WorkbenchUi.RowSize, true, "text").gameObject.name = "The game's animations";
			}
		}

		/// <summary>What an animation plays as, in words: the game's animations it plays as, its own name, or not used.</summary>
		private static string PlaysWords(ArtRole role)
		{
			if (role.Own)
			{
				return StudioText.Get("workbench.roles.own");
			}
			return role.NotUsed ? StudioText.Get("workbench.roles.not_used") : StudioText.List(role.Roles.Select(ArtWords.Animation));
		}

		/// <summary>One animation of Your animations: its artist's name, Plays as and a chip to change it, and a note (another set to the same, guessed from its name, its own name, left out); a click plays it on the stage.</summary>
		private void RoleCard(RectTransform content, ArtRolePlan plan)
		{
			string artist = plan.Source.ArtistName;
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(14, 14, 6, 8), 2f);
			card.gameObject.name = "Art animation " + artist;
			Image back = card.GetComponent<Image>();
			Ui.Picked(back, artist == selectedArt, 0.22f);
			bool lost = plan.Lost.Count > 0;
			if (lost && artist != selectedArt)
			{
				back.color = new Color(1f, 0.95f, 0.85f);
			}
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() => PlayArt(plan));
			TextMeshProUGUI name = Ui.Text(card.transform, WordsUi.Breakable(artist), WorkbenchUi.RowSize, true, "text");
			name.gameObject.name = "Artist name";
			ThemedButton chip = WordAndChip(card.transform, "Plays as", StudioText.Get("workbench.roles.plays_as"), PlaysWords(plan.Role));
			chip.name = "Plays as chip";
			RectTransform anchor = (RectTransform)chip.transform;
			chip.onClick.AddListener(() => PlaysAsChoices(anchor, plan, false));
			string note = RoleNote(plan);
			if (note != null)
			{
				Ui.Text(card.transform, note, WorkbenchUi.NoteSize, false, lost ? "error" : "muted").gameObject.name = "Role note";
			}
		}

		/// <summary>A word (Plays as, From) and a chip beside it in a card of the body column, the chip on a line of its own under the word when both don't fit (a longer language's words); returns the chip.</summary>
		private static ThemedButton WordAndChip(Transform card, string name, string word, string chipText)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 8f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = Ui.Text(row.transform, word, WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			said.enableWordWrapping = false;
			Ui.Size(said).minWidth = said.preferredWidth;
			ThemedButton chip = SentenceView.WrapChip(row.transform, chipText, "slotNumber", null, WorkbenchUi.NoteSize);
			if (said.preferredWidth + row.spacing + chip.label.GetPreferredValues(chipText).x + 26f > BodyRoom - 28f)
			{
				HorizontalLayoutGroup under = Ui.Row(card, 0f, null, name + " choice");
				chip.transform.parent.SetParent(under.transform, false);
			}
			return chip;
		}

		/// <summary>An animation's note under Plays as: the game's animations another set to the same took, that its role was guessed from its name, that it keeps its own name, or that it is left out; null for none.</summary>
		private string RoleNote(ArtRolePlan plan)
		{
			if (plan.Lost.Count > 0)
			{
				ArtRolePlan other = ArtAnimationRoles.Filling(rolePlans, plan.Lost[0]);
				return StudioText.Get("workbench.roles.lost", ("animations", StudioText.List(plan.Lost.Select(ArtWords.Animation))), ("other", other?.Source.ArtistName ?? ""));
			}
			if (plan.Role.Own)
			{
				return StudioText.Get("workbench.roles.own_note", ("name", plan.Source.OwnName));
			}
			if (plan.Role.NotUsed)
			{
				return StudioText.Get("workbench.roles.not_used_note");
			}
			return plan.Guessed && plan.Source.GuessAlias ? StudioText.Get("workbench.roles.guessed") : null;
		}

		/// <summary>Plays an animation of Your animations on the stage, as the first of the game's animations it plays as (as the fight calls it), or says why it can't.</summary>
		private void PlayArt(ArtRolePlan plan)
		{
			string artist = plan.Source.ArtistName;
			selectedArt = artist;
			string written = plan.Written.FirstOrDefault();
			StageAnimation fight = written == null ? null : view?.Character?.Animations?.FirstOrDefault(a => a.plays == written && (a.kind == StageAnimationKinds.Own || a.kind == StageAnimationKinds.Mapped));
			if (fight != null)
			{
				PlayAnimation(fight.name, WorkbenchAnimations.Label(fight.name));
				return;
			}
			if (plan.Role.NotUsed)
			{
				ShowCaption(StudioText.Get("workbench.caption.role_unused", ("artist", artist)));
			}
			else if (plan.Role.Own)
			{
				ShowCaption(StudioText.Get("workbench.caption.role_own", ("artist", artist), ("name", plan.Source.OwnName)));
			}
			else
			{
				ShowCaption(StudioText.Get("workbench.caption.role_not_on_stage", ("artist", artist), ("animation", ArtWords.Animation(written ?? plan.Names.FirstOrDefault() ?? ""))));
			}
			FillBody();
		}

		/// <summary>The choices of what an animation plays as: the game's main animations (or, under More, the rest), each with the animation that plays as it now when another does; its own name (unless that is one of the game's) and Not used.</summary>
		private void PlaysAsChoices(RectTransform chip, ArtRolePlan plan, bool more)
		{
			string artist = plan.Source.ArtistName;
			List<(string label, string note, bool current, Action pick)> rows = new List<(string, string, bool, Action)>();
			if (more)
			{
				rows.Add((StudioText.Get("workbench.roles.back"), null, false, () => PlaysAsChoices(chip, plan, false)));
			}
			foreach (string role in more ? ArtAnimationRoles.More : ArtAnimationRoles.Main)
			{
				string picked = role;
				ArtRolePlan other = ArtAnimationRoles.Filling(rolePlans, role);
				string note = other != null && other != plan ? StudioText.Get("workbench.roles.now", ("artist", other.Source.ArtistName)) : null;
				rows.Add((ArtWords.Animation(role), note, !plan.Role.Own && plan.Role.Roles.Contains(role), () => SetPlaysAs(artist, ArtRole.As(picked))));
			}
			if (!more)
			{
				bool inMore = !plan.Role.Own && plan.Role.Roles.Any(r => ArtAnimationRoles.More.Contains(r));
				rows.Add((StudioText.Get("workbench.roles.more"), StudioText.Get("workbench.roles.more_note"), inMore, () => PlaysAsChoices(chip, plan, true)));
				if (!plan.Source.OwnIsRole)
				{
					rows.Add((StudioText.Get("workbench.roles.own_choice", ("name", plan.Source.OwnName)), StudioText.Get("workbench.roles.own_choice_note"), plan.Role.Own, () => SetPlaysAs(artist, ArtRole.OwnName())));
				}
				rows.Add((StudioText.Get("workbench.roles.not_used"), StudioText.Get("workbench.roles.not_used_note"), plan.Role.NotUsed, () => SetPlaysAs(artist, ArtRole.Unused())));
			}
			RoleChoices(chip, StudioText.Get("workbench.roles.ask_plays_as", ("artist", artist)), rows);
		}

		/// <summary>Sets what an animation plays as and says so.</summary>
		private void SetPlaysAs(string artist, ArtRole role)
		{
			selectedArt = artist;
			if (!session.SetPlaysAs(artist, role))
			{
				RoleNotWritten();
				return;
			}
			if (role.Own)
			{
				ArtRolePlan plan = rolePlans.FirstOrDefault(p => p.Source.ArtistName == artist);
				ShowCaption(StudioText.Get("workbench.caption.role_own", ("artist", artist), ("name", plan?.Source.OwnName ?? ArtAnimationNames.Tidy(artist))));
			}
			else
			{
				ShowCaption(role.NotUsed ? StudioText.Get("workbench.caption.role_unused", ("artist", artist)) : StudioText.Get("workbench.caption.role_set", ("artist", artist), ("animations", PlaysWords(role))));
			}
		}

		/// <summary>Says a choice couldn't be written, when the computer wouldn't let it be (nothing changed otherwise: it was the choice already).</summary>
		private void RoleNotWritten()
		{
			if (session.WriteProblem != null)
			{
				ShowCaption(session.WriteProblem);
			}
		}

		/// <summary>On one of the game's animations, for own art: From and a chip naming the animation of the art that plays as it (or that none does), picking another or none.</summary>
		private void FromRow(Transform card, WorkbenchAnimationRow row)
		{
			string role = row.Sequence;
			ArtRolePlan filler = ArtAnimationRoles.Filling(rolePlans, role);
			ThemedButton chip = WordAndChip(card, "From", StudioText.Get("workbench.roles.from"), filler != null ? WordsUi.Breakable(filler.Source.ArtistName) : StudioText.Get("workbench.roles.from_none"));
			chip.name = "From chip";
			RectTransform anchor = (RectTransform)chip.transform;
			chip.onClick.AddListener(() => FromChoices(anchor, row, filler));
		}

		/// <summary>The choices of which animation of the art plays as one of the game's: each by its artist's name with what it plays as now, then Nothing, with what the game plays instead.</summary>
		private void FromChoices(RectTransform chip, WorkbenchAnimationRow row, ArtRolePlan filler)
		{
			string role = row.Sequence;
			string label = WorkbenchAnimations.BodyLabel(role);
			List<(string label, string note, bool current, Action pick)> rows = new List<(string, string, bool, Action)>();
			foreach (ArtRolePlan plan in rolePlans)
			{
				string artist = plan.Source.ArtistName;
				rows.Add((artist, StudioText.Get("workbench.roles.plays_now", ("animations", PlaysWords(plan.Role))), plan == filler, () => FillRole(role, label, artist)));
			}
			List<string> others = rolePlans.SelectMany(p => p.Written).Where(n => n != role).Distinct().ToList();
			string instead = StageActor.FlipbookPlays(role, others) ?? Ironhide.Legends.Model.Content.ModFlipbooks.Required;
			rows.Add((StudioText.Get("workbench.roles.nothing"), StudioText.Get("workbench.roles.nothing_note", ("animation", WorkbenchAnimations.BodyLabel(instead))), filler == null, () => FillRole(role, label, null)));
			RoleChoices(chip, StudioText.Get("workbench.roles.ask_from", ("animation", label)), rows);
		}

		/// <summary>Sets which animation plays as one of the game's (none: its stand-in) and says so.</summary>
		private void FillRole(string role, string label, string artist)
		{
			selectedArt = artist ?? selectedArt;
			if (!session.FillRole(role, artist))
			{
				RoleNotWritten();
				return;
			}
			ShowCaption(artist != null ? StudioText.Get("workbench.caption.role_filled", ("animation", label), ("artist", artist)) : StudioText.Get("workbench.caption.role_emptied", ("animation", label)));
		}

		/// <summary>A choice kept for an animation the art no longer has by that name: the name, what it played as, and Pick another (an animation the art has now takes the choice) or Forget.</summary>
		private void GoneCard(RectTransform content, ArtRoleGone gone)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(14, 14, 6, 8), 4f);
			card.gameObject.name = "Gone animation " + gone.ArtistName;
			card.GetComponent<Image>().color = new Color(1f, 0.95f, 0.85f);
			Ui.Text(card.transform, WordsUi.Breakable(gone.ArtistName), WorkbenchUi.RowSize, true, "text");
			string said = gone.Role.Roles.Count > 0 ? StudioText.Get("workbench.roles.gone", ("animations", PlaysWords(gone.Role))) : StudioText.Get("workbench.roles.gone_plain");
			Ui.Text(card.transform, said, WorkbenchUi.NoteSize, false, gone.Role.Roles.Count > 0 ? "error" : "muted");
			HorizontalLayoutGroup buttons = Ui.Row(card.transform, 8f, null, "Gone buttons");
			ThemedButton pick = WorkbenchUi.Small(buttons.transform, StudioText.Get("workbench.roles.pick_another"), null, ButtonKind.Plain, 90f, 36f);
			pick.name = "Pick another";
			RectTransform anchor = (RectTransform)pick.transform;
			pick.onClick.AddListener(() => MoveChoices(anchor, gone));
			ThemedButton forget = WorkbenchUi.Small(buttons.transform, StudioText.Get("workbench.roles.forget"), () =>
			{
				if (session.ForgetRole(gone.ArtistName))
				{
					ShowCaption(StudioText.Get("workbench.caption.role_forgot", ("artist", gone.ArtistName)));
				}
				else
				{
					RoleNotWritten();
				}
			}, ButtonKind.Plain, 80f, 36f);
			forget.name = "Forget";
			Ui.Space(buttons.transform);
			if (pick.GetComponent<LayoutElement>().preferredWidth + 8f + forget.GetComponent<LayoutElement>().preferredWidth > BodyRoom - 28f)
			{
				HorizontalLayoutGroup second = Ui.Row(card.transform, 8f, null, "Forget row");
				forget.transform.SetParent(second.transform, false);
				Ui.Space(second.transform);
			}
		}

		/// <summary>The choices of which animation the art has now takes a gone one's choice (renamed in the art program): each by its artist's name, with what it plays as now.</summary>
		private void MoveChoices(RectTransform chip, ArtRoleGone gone)
		{
			List<(string label, string note, bool current, Action pick)> rows = new List<(string, string, bool, Action)>();
			foreach (ArtRolePlan plan in rolePlans.OrderBy(p => p.Guessed ? 0 : 1))
			{
				string artist = plan.Source.ArtistName;
				rows.Add((artist, StudioText.Get("workbench.roles.plays_now", ("animations", PlaysWords(plan.Role))), false, () =>
				{
					selectedArt = artist;
					if (session.MoveRole(gone.ArtistName, artist))
					{
						ShowCaption(StudioText.Get("workbench.caption.role_moved", ("artist", artist), ("animations", PlaysWords(gone.Role)), ("gone", gone.ArtistName)));
					}
					else
					{
						RoleNotWritten();
					}
				}));
			}
			RoleChoices(chip, StudioText.Get("workbench.roles.ask_move", ("artist", gone.ArtistName)), rows);
		}
	}
}
