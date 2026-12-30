using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A character's animation details, opened from an animation on the workbench: its body's animations on the left (each as the game plays it, with the own art's animation it comes from: ArtAnimationRoles); the stage in the middle (the character playing the one picked beside its opponent, hurt when the hit lands, the attach points as markers dragged into place, the frames before and after ghosted when held); on the right where effects start and land (the points, added and put back), the ground shadow and its size, the feet check and lining them up, onion skin and a picture of every animation; along the bottom the timeline (play, pause, a frame back or on, its speed, the start, hit and end markers dragged onto frames, the frames as pictures). Every change is written into the body's own files at once (AnimationDetailsEditing) and shown on the stage and in a running game; a game unit's body is shown and never changed. Back returns to the workbench.</summary>
	public sealed class AnimationDetailsPage : StudioPage
	{
		/// <summary>The animations column's width.</summary>
		public const float LeftWidth = 290f;

		/// <summary>The side column's width.</summary>
		public const float RightWidth = 370f;

		/// <summary>The widest the character's name gets on Back, in canvas units (a longer one is shortened in its middle, so Back stays in the window).</summary>
		public const float BackNameMost = 260f;

		/// <summary>timing.opened's body for a body whose details can be changed here (the mod's own art, frames or rig).</summary>
		public const string OwnBody = "own";

		/// <summary>timing.opened's body for a game body, repainted or not (shown, never changed).</summary>
		public const string GameBody = "game";

		/// <summary>The most lines what the body is takes beside the heading (a narrow row, beside a docked tutorial card, wraps it rather than cutting it on one line).</summary>
		public const int BodyLines = 2;

		/// <summary>The caption's height under the stage: two lines of its text (three when its hint needs them beside a docked card: CaptionRoom).</summary>
		public const float CaptionHeight = 56f;

		/// <summary>The most lines the caption under the stage takes for its hint: the stage here is tall enough to give up lines, so the hint shows whole beside a docked tutorial card and in a long language.</summary>
		public const int CaptionMostLines = 6;

		private static bool onionSkin;

		private static bool pointsShown = true;

		private readonly WorkbenchSession session;

		private readonly AnimationDetailsEditing editing;

		private readonly string asked;

		private readonly Dictionary<string, (DateTime written, Texture2D texture)> pictures = new Dictionary<string, (DateTime, Texture2D)>(StringComparer.Ordinal);

		private StudioApp app;

		private RectTransform root;

		private RectTransform left;

		private RectTransform right;

		private RectTransform bottom;

		private TextMeshProUGUI caption;

		private TextMeshProUGUI frameLabel;

		private ThemedButton playButton;

		private WorkbenchStageView view;

		private AnimationDetailsStage stage;

		private AnimationTimeline timeline;

		private string sequence;

		private AnimationTrack track;

		private string captionText;

		private string sheet;

		private string newPoint = "";

		private bool started;

		/// <summary>The details of a character's animations, showing one first (by the fight's name or its body's own).</summary>
		public AnimationDetailsPage(WorkbenchSession session, string animation)
		{
			this.session = session;
			editing = new AnimationDetailsEditing(session);
			asked = animation;
		}

		/// <summary>What the bar says: the character's name.</summary>
		public override string Title => StudioText.Get("anim_details.title", ("name", WorkbenchPage.NameOf(session)));

		/// <summary>The character's session.</summary>
		public WorkbenchSession Session => session;

		/// <summary>Its editing of the body's files.</summary>
		public AnimationDetailsEditing Editing => editing;

		/// <summary>The body's animation shown.</summary>
		public string Sequence => sequence;

		/// <summary>The animation shown as the timeline has it.</summary>
		public AnimationTrack Track => track;

		/// <summary>The stage view (null outside Play mode until the stage is made).</summary>
		public WorkbenchStageView View => view;

		/// <summary>The stage's driver.</summary>
		public AnimationDetailsStage Stage => stage;

		/// <summary>The timeline shown.</summary>
		public AnimationTimeline Timeline => timeline;

		/// <summary>The caption under the stage now.</summary>
		public string Caption => captionText;

		/// <summary>Lays the page out and puts the character on the stage; says it opened (timing.opened, body OwnBody for a body whose details can be changed here, else GameBody).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Animation details", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			VerticalLayoutGroup column = root.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			AnimationDetailsHook hook = root.gameObject.AddComponent<AnimationDetailsHook>();
			RectTransform built = root;
			session.Changed -= OnChanged;
			session.Changed += OnChanged;
			hook.Gone = () =>
			{
				if (root == built)
				{
					session.Changed -= OnChanged;
				}
				editing.FlushNow();
				foreach ((DateTime _, Texture2D texture) in pictures.Values)
				{
					Gone(texture);
				}
				pictures.Clear();
			};
			if (session.Content == null)
			{
				try
				{
					session.Ready();
				}
				catch (Exception exception)
				{
					Debug.LogError("STUDIO_ANIMATION_DETAILS the content couldn't be read: " + exception);
				}
			}
			HorizontalLayoutGroup top = Ui.Row(root, 10f, null, "Top");
			Ui.Size(top, height: 54f);
			ThemedButton back = UiAnchors.Register("page.back", UiAnchors.Register("timing.back", WorkbenchUi.Small(top.transform, "", Back, ButtonKind.Plain, 120f, 46f)));
			back.name = "Back";
			back.label.overflowMode = TextOverflowModes.Ellipsis;
			back.label.text = StudioText.Get("anim_details.back", ("name", WorkbenchUi.ShortName(back.label, WorkbenchPage.NameOf(session), BackNameMost)));
			LayoutElement backSize = back.GetComponent<LayoutElement>();
			backSize.preferredWidth = Mathf.Max(120f, back.label.preferredWidth + 26f);
			backSize.minWidth = backSize.preferredWidth;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("anim_details.heading"), 24f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			heading.enableWordWrapping = false;
			Ui.Size(heading).minWidth = Mathf.Min(heading.preferredWidth, 420f);
			TextMeshProUGUI body = Ui.Text(top.transform, BodyWords(), WorkbenchUi.NoteSize, false, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			body.name = "Body words";
			TextLines.Cap(body, BodyLines);
			Ui.Size(body, flexibleWidth: 1f).minWidth = 0f;
			if (!string.IsNullOrEmpty(session.Draft.BasicAttack))
			{
				UiAnchors.Register("timing.try", WorkbenchUi.Small(top.transform, StudioText.Get("anim_details.try"), TryAttack, ButtonKind.Go, 120f, 46f)).name = "Try the attack";
			}
			HorizontalLayoutGroup middle = Ui.Row(root, 12f, null, "Middle");
			middle.childForceExpandHeight = true;
			middle.childAlignment = TextAnchor.UpperLeft;
			Ui.Size(middle, flexibleHeight: 1f);
			left = Ui.Node("Animations", middle.transform);
			Ui.Size(left, LeftWidth, flexibleHeight: 1f).minWidth = LeftWidth;
			BuildCentre(middle.transform);
			right = Ui.Node("Details", middle.transform);
			Ui.Size(right, RightWidth, flexibleHeight: 1f).minWidth = RightWidth;
			bottom = Ui.Node("Timeline panel", root);
			sequence = Resolve(asked);
			Refresh();
			ShowCaption(Hint());
			StartStage();
			StudioEvents.Raise("timing.opened", ("body", editing.Editable ? OwnBody : GameBody));
		}

		/// <summary>What the body is, in words, under the heading.</summary>
		private string BodyWords()
		{
			switch (editing.Kind)
			{
				case AnimationBodyKind.Flipbook: return editing.HasArtSource ? StudioText.Get("anim_details.body.art", ("source", Path.GetFileName(session.ArtSource ?? ""))) : StudioText.Get("anim_details.body.flipbook", ("folder", editing.Unit));
				case AnimationBodyKind.Rig: return StudioText.Get("anim_details.body.rig", ("folder", editing.Unit));
				case AnimationBodyKind.Game: return session.Repainting ? StudioText.Get("anim_details.body.repaint") : StudioText.Get("anim_details.body.game");
				default: return StudioText.Get("anim_details.body.none");
			}
		}

		private void BuildCentre(Transform parent)
		{
			VerticalLayoutGroup panel = UiAnchors.Register("timing.stage", WorkbenchUi.Panel(parent, Ui.Pad(14, 14, 10, 10), 6f, "Centre"));
			Ui.Size(panel, flexibleWidth: 1f, flexibleHeight: 1f);
			RectTransform holder = Ui.Node("Stage", panel.transform);
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			Image backdrop = Ui.Fill(holder, "shade", 0.08f, "Stage backdrop");
			Ui.Stretch(backdrop.rectTransform);
			RawImage picture = new GameObject("Stage picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(holder, false);
			Ui.Stretch(picture.rectTransform);
			picture.color = new Color(1f, 1f, 1f, 0f);
			view = picture.gameObject.AddComponent<WorkbenchStageView>();
			view.Session = session;
			view.Picture = picture;
			RectTransform overlay = Ui.Stretch(Ui.Node("Overlay", picture.transform));
			stage = picture.gameObject.AddComponent<AnimationDetailsStage>();
			stage.View = view;
			stage.Overlay = overlay;
			stage.OnionSkin = onionSkin;
			stage.ShowPoints = pointsShown;
			stage.PointsMovable = editing.Editable;
			stage.Moved = MovePoint;
			stage.Hit = () => ShowCaption(StudioText.Get("anim_details.caption.hit", ("frame", (stage.Playing && track != null && track.FrameOf(FlipbookDetails.Action) >= 0 ? track.FrameOf(FlipbookDetails.Action) : stage.Frame) + 1), ("enemy", OpponentName())));
			stage.Tick = Tick;
			view.Redrawn = () =>
			{
				if (root == null)
				{
					return;
				}
				Refresh();
				if (started)
				{
					stage.Again();
					return;
				}
				started = true;
				stage.Play(0);
				UpdatePlayButton();
			};
			caption = Ui.Text(panel.transform, "", WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.TopLeft);
			caption.overflowMode = TextOverflowModes.Ellipsis;
			caption.maxVisibleLines = 2;
			LayoutElement size = Ui.Size(caption, height: CaptionHeight);
			size.minHeight = CaptionHeight;
			size.minWidth = 0f;
			CaptionRoom room = caption.gameObject.AddComponent<CaptionRoom>();
			room.Usual = 2;
			room.Most = CaptionMostLines;
			room.LineHeight = CaptionHeight / 2f;
			room.Hint = () => editing.Editable ? StudioText.Get("anim_details.caption.hint") : StudioText.Get("anim_details.caption.game_hint");
		}

		/// <summary>The line under the stage as the page opens: how to hold a frame, drag the markers (only when the animation shown has some) and the points, or for a game body that it is shown as the game plays it.</summary>
		private string Hint()
		{
			if (!editing.Editable)
			{
				return StudioText.Get("anim_details.caption.game_hint");
			}
			return track != null && track.Loops && track.AllEvents().Count == 0 ? StudioText.Get("anim_details.caption.hint_unmarked") : StudioText.Get("anim_details.caption.hint");
		}

		private string OpponentName()
		{
			return WorkbenchOpponent.Of(session.Content, session.Source, session.Opponent)?.Name ?? session.Opponent;
		}

		private void StartStage()
		{
			if (!Application.isPlaying || session.Content == null)
			{
				return;
			}
			try
			{
				view.Stage = WorkbenchStage.For(session.Content, view);
				view.Picture.texture = view.Stage.Texture;
				view.Picture.color = Color.white;
				view.Show();
				view.StartCoroutine(view.MeasureHero());
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_ANIMATION_DETAILS the stage couldn't be made: " + exception);
				ShowCaption(StudioText.Get("workbench.stage.failed"));
				if (caption != null)
				{
					HorizontalLayoutGroup row = Ui.Row(caption.transform.parent, 8f, null, "Report row");
					row.transform.SetSiblingIndex(caption.transform.GetSiblingIndex() + 1);
					Ui.Space(row.transform);
					WorkbenchPage.ReportOffer(row.transform, app, StudioText.Get("workbench.stage.failed_report", ("name", WorkbenchPage.NameOf(session)), ("why", exception.Message)));
				}
			}
		}

		/// <summary>The body's animations, in its own names (the workbench's main ones first, in its order, then the rest by their everyday names): a flipbook's or a rig's in the mod, a game body's those its view plays (as the stage draws it; none before it does).</summary>
		public List<string> Sequences()
		{
			return Unordered().OrderBy(Order).ThenBy(WorkbenchAnimations.BodyLabel, StringComparer.CurrentCulture).ToList();
		}

		/// <summary>Where a body's animation comes in the list: Stand as the workbench's Idle, then its main ones' order.</summary>
		private static int Order(string sequence)
		{
			int at = WorkbenchAnimations.MainOrder.ToList().IndexOf(sequence == "Stand" ? StageActor.Idle : sequence);
			return at < 0 ? WorkbenchAnimations.MainOrder.Count : at;
		}

		private List<string> Unordered()
		{
			switch (editing.Kind)
			{
				case AnimationBodyKind.Flipbook:
					return editing.Flipbook().Animations.Select(a => a.Name).ToList();
				case AnimationBodyKind.Rig:
					return editing.Rig().Animations.Select(a => a.Name).Where(n => n.Length > 0).Distinct().ToList();
				default:
					StageActor actor = view?.Character;
					if (actor == null || actor.Rig == null)
					{
						return new List<string>();
					}
					HashSet<string> played = new HashSet<string>(actor.Animations.Where(a => a.plays != null && (a.kind == StageAnimationKinds.Own || a.kind == StageAnimationKinds.Mapped)).Select(a => a.plays));
					return actor.Rig.animations.Select(a => a.name).Where(played.Contains).Distinct().ToList();
			}
		}

		/// <summary>The body's animation for one asked by the fight's name or its own (Idle is Stand; an animation the body hasn't, its first).</summary>
		private string Resolve(string name)
		{
			List<string> all = Sequences();
			if (name != null && all.Contains(name))
			{
				return name;
			}
			string plays = view?.Character?.Animation(name ?? "")?.plays;
			if (plays != null && all.Contains(plays))
			{
				return plays;
			}
			if (name == StageActor.Idle && all.Contains("Stand"))
			{
				return "Stand";
			}
			return all.FirstOrDefault() ?? name;
		}

		/// <summary>The track of an animation of the body, or null.</summary>
		private AnimationTrack TrackOf(string name)
		{
			switch (editing.Kind)
			{
				case AnimationBodyKind.Flipbook:
					FlipbookAnimation a = editing.Flipbook().Animation(name);
					return a == null ? null : AnimationTrack.Of(a);
				case AnimationBodyKind.Rig:
					RigAnimation r = editing.Rig().Animation(name);
					return r == null ? null : AnimationTrack.Of(r);
				default:
					Ironhide.ExoSkeleton.Animation g = view?.Character?.Rig?.animations.FirstOrDefault(x => x.name == name);
					return g == null ? null : AnimationTrack.Of(g);
			}
		}

		/// <summary>Lays out again everything read from the body's files: the animations, the details and the timeline.</summary>
		public void Refresh()
		{
			if (root == null)
			{
				return;
			}
			if (!Sequences().Contains(sequence ?? ""))
			{
				sequence = Resolve(sequence ?? asked);
			}
			track = sequence == null ? null : TrackOf(sequence);
			stage.Sequence = sequence;
			stage.TrackFrames = track?.Frames ?? 0;
			FillAnimations();
			FillDetails();
			FillTimeline();
		}

		private void FillAnimations()
		{
			float scrolled = Scrolled(left);
			Clear(left);
			VerticalLayoutGroup panel = WorkbenchUi.Panel(left, Ui.Pad(14, 14, 12, 14), 8f, "Animations panel");
			Ui.Stretch(panel.GetComponent<RectTransform>());
			Ui.Text(panel.transform, StudioText.Get("anim_details.animations"), 22f, true, "text");
			ScrollRect list = Ui.List(panel.transform, out RectTransform content, 6f);
			Ui.Size(list, flexibleHeight: 1f);
			List<string> all = Sequences();
			if (all.Count == 0)
			{
				Ui.Text(content, view == null || view.Stage == null ? StudioText.Get("workbench.stage.none") : StudioText.Get("workbench.animation.no_body"), WorkbenchUi.RowSize, false, "muted");
				return;
			}
			foreach (string name in all)
			{
				AnimationTrack t = name == sequence ? track : TrackOf(name);
				VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(12, 12, 6, 8), 0f);
				Image back = card.GetComponent<Image>();
				Ui.Picked(back, name == sequence, 0.22f);
				Button button = card.gameObject.AddComponent<Button>();
				button.targetGraphic = back;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				string picked = name;
				button.onClick.AddListener(() => Pick(picked));
				card.gameObject.name = "Animation " + name;
				Ui.Text(card.transform, WorkbenchAnimations.BodyLabel(name), WorkbenchUi.RowSize, true, "text");
				string artist = ArtistOf(name);
				if (artist != null)
				{
					Ui.Text(card.transform, StudioText.Get("anim_details.animation.from", ("artist", WordsUi.Breakable(artist))), WorkbenchUi.NoteSize, false, "muted").gameObject.name = "From";
				}
				if (t != null)
				{
					int hit = t.FrameOf(FlipbookDetails.Action);
					string note = hit >= 0 ? StudioText.Plural("anim_details.animation.note_hit", t.Frames, ("fps", Fps(t.Fps)), ("frame", hit + 1)) : StudioText.Plural("anim_details.animation.note", t.Frames, ("fps", Fps(t.Fps)));
					Ui.Text(card.transform, note, WorkbenchUi.NoteSize, false, "muted");
				}
			}
			Scroll(content, scrolled);
		}

		/// <summary>The artist's name of the own art's animation written as one of the body's (its roles: ArtAnimationRoles), when it reads otherwise than the animation's own words; null for a game body, a rig, or the same name.</summary>
		private string ArtistOf(string sequence)
		{
			if (!session.HasRoles)
			{
				return null;
			}
			string artist = session.ArtReport?.Animation(sequence)?.ArtistName;
			if (artist == null && session.Draft.Body.MetaExo != null)
			{
				session.ArtistNames().TryGetValue(sequence, out artist);
			}
			if (string.IsNullOrEmpty(artist) || Lokr.Studio.Art.ArtAnimationNames.Key(artist) == Lokr.Studio.Art.ArtAnimationNames.Key(sequence) || Lokr.Studio.Art.ArtAnimationNames.Key(artist) == Lokr.Studio.Art.ArtAnimationNames.Key(WorkbenchAnimations.BodyLabel(sequence)))
			{
				return null;
			}
			return artist;
		}

		/// <summary>How far a column's list is scrolled now (its content's place), or 0.</summary>
		private static float Scrolled(RectTransform column)
		{
			ScrollRect list = column.GetComponentInChildren<ScrollRect>();
			return list == null || list.content == null ? 0f : list.content.anchoredPosition.y;
		}

		/// <summary>Scrolls a list laid out again back to where it was (the list keeps it within its content).</summary>
		private static void Scroll(RectTransform content, float scrolled)
		{
			if (scrolled > 0f)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(content);
				content.anchoredPosition = new Vector2(content.anchoredPosition.x, scrolled);
			}
		}

		/// <summary>Scrolls the details column so a piece of it (by name) shows at its top.</summary>
		public void ShowDetail(string name)
		{
			ScrollRect list = right.GetComponentInChildren<ScrollRect>();
			RectTransform piece = list == null ? null : list.content.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);
			if (piece == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(list.content);
			RectTransform card = piece;
			while (card.parent != null && card.parent != list.content)
			{
				card = (RectTransform)card.parent;
			}
			float top = -card.anchoredPosition.y - card.rect.height * (1f - card.pivot.y);
			list.content.anchoredPosition = new Vector2(list.content.anchoredPosition.x, Mathf.Max(0f, top - 4f));
		}

		/// <summary>Shows another of the body's animations, playing from its start.</summary>
		public void Pick(string name)
		{
			sequence = name;
			track = TrackOf(name);
			stage.Sequence = name;
			stage.TrackFrames = track?.Frames ?? 0;
			int hit = track == null ? -1 : track.FrameOf(FlipbookDetails.Action);
			FillAnimations();
			FillDetails();
			FillTimeline();
			stage.Play(0);
			ShowCaption(hit >= 0 ? StudioText.Get("anim_details.caption.picked_hit", ("animation", WorkbenchAnimations.BodyLabel(name)), ("frame", hit + 1)) : StudioText.Get("anim_details.caption.picked", ("animation", WorkbenchAnimations.BodyLabel(name))));
			UpdatePlayButton();
		}

		/// <summary>Lays the details column out again where it was scrolled to, the field that had the keyboard given it back with what was typed in it (FieldTab.Keep: the art read again after a typed change lays it out a moment later, after Tab moved on).</summary>
		private void FillDetails()
		{
			float scrolled = Scrolled(right);
			KeptField typing = FieldTab.Keep(right);
			Clear(right);
			VerticalLayoutGroup panel = WorkbenchUi.Panel(right, Ui.Pad(14, 14, 12, 14), 8f, "Details panel");
			Ui.Stretch(panel.GetComponent<RectTransform>());
			ScrollRect list = Ui.List(panel.transform, out RectTransform content, 10f);
			Ui.Size(list, flexibleHeight: 1f);
			FillDetails(content);
			Scroll(content, scrolled);
			FieldTab.Restore(content, typing);
		}

		private void FillDetails(RectTransform content)
		{
			artProblemShown = session.ArtProblem;
			if (session.ArtProblem != null)
			{
				Section(content, StudioText.Get("anim_details.art_problem.heading"), BugReportDialog.Breakable(session.ArtProblem)).gameObject.name = "Art not read in";
			}
			if (editing.WriteProblem != null)
			{
				Section(content, StudioText.Get("anim_details.not_written.heading"), editing.WriteProblem).gameObject.name = "Not written";
			}
			string problem = editing.Problem;
			if (problem != null)
			{
				VerticalLayoutGroup broken = Section(content, StudioText.Get("anim_details.unreadable.heading"), StudioText.Get("anim_details.unreadable.text", ("file", editing.SettingsName), ("why", problem)));
				broken.gameObject.name = "Unreadable";
			}
			if (!editing.Editable)
			{
				Section(content, StudioText.Get("anim_details.game.heading"), StudioText.Get("anim_details.game.text"));
			}
			else if (track != null)
			{
				FillTiming(content);
				FillTransform(content);
			}
			FillPoints(content);
			if (editing.Kind == AnimationBodyKind.Flipbook)
			{
				FillShadow(content);
				FillFeet(content);
			}
			VerticalLayoutGroup onion = Section(content, StudioText.Get("anim_details.onion.heading"), StudioText.Get("anim_details.onion.text"));
			Toggle(onion.transform, StudioText.Get("anim_details.onion.toggle"), onionSkin, on =>
			{
				onionSkin = on;
				stage.OnionSkin = on;
				if (on && stage.Playing)
				{
					Pause();
				}
			}, "Onion skin");
			if (editing.Kind == AnimationBodyKind.Flipbook)
			{
				VerticalLayoutGroup picture = Section(content, StudioText.Get("anim_details.sheet.heading"), StudioText.Get("anim_details.sheet.text"));
				UiAnchors.Register("timing.sheet", SideButton(picture.transform, StudioText.Get("anim_details.sheet.make"), MakeSheet, "Contact sheet"));
				if (sheet != null)
				{
					Ui.Text(picture.transform, StudioText.Get("anim_details.sheet.written", ("path", InMod(sheet))), WorkbenchUi.NoteSize, false, "muted");
				}
			}
		}

		private void FillTiming(RectTransform content)
		{
			VerticalLayoutGroup timing = Section(content, StudioText.Get("anim_details.timing.heading", ("animation", WorkbenchAnimations.BodyLabel(track.Name))), TimingText(track));
			if (editing.HasArtSource && editing.ChosenFps(track.Name))
			{
				SideButton(timing.transform, StudioText.Get("anim_details.timeline.art_speed"), () => editing.ArtFps(track.Name), "Art speed");
			}
			if (editing.Kind == AnimationBodyKind.Flipbook && !track.DefaultEvents)
			{
				SideButton(timing.transform, StudioText.Get("anim_details.timeline.defaults"), () => editing.ResetEvents(track.Name), "Default events");
			}
			if (track.Editable)
			{
				OwnValues.NumberBox(timing.transform, "speed", StudioText.Get("anim_details.timeline.fps_typed"), Math.Round(track.Fps, 2), OwnValues.Fps, TypeSpeed, 110f, WorkbenchUi.NoteSize, null);
				Ui.Text(timing.transform, StudioText.Get("anim_details.timeline.own_event"), WorkbenchUi.NoteSize, true, "text");
				TypedBox.Text(timing.transform, "event", null, "", AddOwnEvent, -1f, WorkbenchUi.NoteSize, StudioText.Get("anim_details.timeline.own_event_hint"));
				Ui.Text(timing.transform, StudioText.Get("anim_details.timeline.own_event_note"), 16f, false, "muted");
			}
		}

		/// <summary>The animation shown bigger or smaller, moved, turned or faded (its own art's: WorkbenchSession.SetTransform): its size, how far right and up, its turn and how much of it shows, each typed or dragged by its words, written into its frames as the game's flipbook reads them, with Put it back; an undo step on the workbench each.</summary>
		private void FillTransform(RectTransform content)
		{
			if (!session.HasRoles || editing.Kind != AnimationBodyKind.Flipbook)
			{
				return;
			}
			string name = track.Name;
			ArtTransform now = session.TransformOf(name);
			VerticalLayoutGroup card = UiAnchors.Register("timing.transform", Section(content, StudioText.Get("anim_details.transform.heading", ("animation", WorkbenchAnimations.BodyLabel(name))), StudioText.Get("anim_details.transform.text")));
			card.gameObject.name = "Transform";
			TransformValue(card.transform, "scale", StudioText.Get("anim_details.transform.size"), now.Scale * 100, ArtTransform.LeastScale * 100, ArtTransform.MostScale * 100, 1, 0.5, v => { ArtTransform t = session.TransformOf(name); t.Scale = v / 100; return t; });
			TransformValue(card.transform, "x", StudioText.Get("anim_details.transform.right"), now.X, -ArtTransform.MostMove, ArtTransform.MostMove, 1, 0.5, v => { ArtTransform t = session.TransformOf(name); t.X = v; return t; });
			TransformValue(card.transform, "y", StudioText.Get("anim_details.transform.up"), now.Y, -ArtTransform.MostMove, ArtTransform.MostMove, 1, 0.5, v => { ArtTransform t = session.TransformOf(name); t.Y = v; return t; });
			TransformValue(card.transform, "rotation", StudioText.Get("anim_details.transform.turn"), now.Rotation, -360, 360, 1, 0.5, v => { ArtTransform t = session.TransformOf(name); t.Rotation = v; return t; });
			TransformValue(card.transform, "alpha", StudioText.Get("anim_details.transform.shows"), now.Alpha * 100, 0, 100, 1, 0.5, v => { ArtTransform t = session.TransformOf(name); t.Alpha = v / 100; return t; });
			Ui.Text(card.transform, StudioText.Get("anim_details.transform.drag_hint"), 16f, false, "muted");
			if (!now.Identity)
			{
				SideButton(card.transform, StudioText.Get("anim_details.transform.reset"), () => SetTransform(name, new ArtTransform()), "Put it back");
			}
		}

		/// <summary>One of a transform's numbers: its words (dragged left or right to change it, the number shown as it moves, written once let go) and its typed box.</summary>
		private void TransformValue(Transform parent, string key, string label, double now, double least, double most, double step, double perPixel, Func<double, ArtTransform> made)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Transform " + key);
			TextMeshProUGUI words = Ui.Text(row.transform, label, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			words.raycastTarget = true;
			Ui.Tooltip(words, StudioText.Get("anim_details.transform.drag_tooltip"));
			NumberRule rule = NumberRule.Decimal(least, most, 2);
			TypedBox box = TypedBox.Number(row.transform, "transform " + key, null, Math.Round(now, 2), rule, v =>
			{
				SetTransform(track.Name, made(v));
				return null;
			}, 96f, WorkbenchUi.NoteSize);
			DragNumber drag = words.gameObject.AddComponent<DragNumber>();
			drag.Value = now;
			drag.Least = least;
			drag.Most = most;
			drag.Step = step;
			drag.PerPixel = perPixel;
			drag.Showing = v => box.Field.SetTextWithoutNotify(TypedNumber.Show(v, rule));
			drag.Dropped = v => SetTransform(track.Name, made(v));
		}

		/// <summary>Sets an animation's transform on the workbench (its frames written again), says it, and lays the details out again.</summary>
		private void SetTransform(string animation, ArtTransform transform)
		{
			if (session.SetTransform(animation, transform))
			{
				StudioEvents.Raise("timing.transform", ("animation", animation));
				ShowCaption(transform.Identity ? StudioText.Get("anim_details.caption.transform_reset", ("animation", WorkbenchAnimations.BodyLabel(animation))) : StudioText.Get("anim_details.caption.transform", ("animation", WorkbenchAnimations.BodyLabel(animation))));
			}
			else if (session.WriteProblem != null)
			{
				ShowCaption(session.WriteProblem);
			}
			FillDetails();
		}

		/// <summary>Plays the animation shown at a typed speed (OwnValues.Fps: decimals, past the steps' 60): null when done, else why not.</summary>
		public string TypeSpeed(double fps)
		{
			if (track == null || !track.Editable)
			{
				return StudioText.Sentence(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
			}
			if (editing.Problem != null)
			{
				return StudioText.Sentence(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
			}
			if (fps < AnimationDetailsEditing.LeastTypedFps || fps > AnimationDetailsEditing.MostTypedFps)
			{
				TypedNumber.Read(fps.ToString(CultureInfo.InvariantCulture), OwnValues.Fps, out string problem);
				return problem;
			}
			editing.SetFps(track.Name, fps);
			ShowCaption(StudioText.Get("anim_details.caption.speed", ("animation", WorkbenchAnimations.BodyLabel(track.Name)), ("fps", Fps(fps))));
			return null;
		}

		/// <summary>Puts an event of the modder's own (its name typed: OwnValues.Name) on the frame shown of the animation shown, a line of its own on the timeline after; abilities run actions at it under "at its animation's own events" (the game's OnAbilityCustomEvent): null when done, else why not.</summary>
		public string AddOwnEvent(string typed)
		{
			string name = OwnValues.Name(typed, out string problem);
			if (name == null)
			{
				return problem;
			}
			if (track == null || !track.Editable || editing.Problem != null)
			{
				return StudioText.Sentence(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
			}
			int frame = Mathf.Clamp(stage.Frame, 0, Mathf.Max(0, track.Frames - 1));
			editing.SetEvent(track.Name, name, frame);
			StudioEvents.Raise("timing.marker_moved", ("marker", name));
			ShowCaption(StudioText.Get("anim_details.caption.own_event", ("event", name), ("frame", frame + 1)));
			return null;
		}

		/// <summary>What the timing section says of an animation: where its start, hit and end are (or only its start and end, for one that doesn't hit) and that their markers are dragged, only while the timeline shows markers; for one the game loops, what its markers are, or with none, that there is nothing to drag and its speed is what can be changed; for one with no marker yet, that a click on a line puts one.</summary>
		public static string TimingText(AnimationTrack track)
		{
			string name = WorkbenchAnimations.BodyLabel(track.Name);
			if (track.Loops)
			{
				return track.AllEvents().Count > 0 ? StudioText.Get("anim_details.timing.loops_marked", ("animation", name)) : StudioText.Get("anim_details.timing.loops", ("animation", name));
			}
			if (track.AllEvents().Count == 0)
			{
				return StudioText.Get("anim_details.timing.unmarked", ("animation", name));
			}
			if (track.FrameOf(FlipbookDetails.Action) < 0)
			{
				return track.DefaultEvents ? StudioText.Get("anim_details.timing.usual_no_hit") : StudioText.Get("anim_details.timing.own_no_hit");
			}
			return track.DefaultEvents ? StudioText.Get("anim_details.timing.usual") : StudioText.Get("anim_details.timing.own");
		}

		private void FillPoints(RectTransform content)
		{
			VerticalLayoutGroup points = UiAnchors.Register("timing.points", Section(content, StudioText.Get("anim_details.points.heading"), editing.Editable ? StudioText.Get("anim_details.points.text") : StudioText.Get("anim_details.points.game_text")));
			Toggle(points.transform, StudioText.Get("anim_details.points.show"), pointsShown, on =>
			{
				pointsShown = on;
				stage.ShowPoints = on;
			}, "Show points");
			FlipbookDetails flipbook = editing.Flipbook();
			RigDetails rig = editing.Rig();
			List<string> names = flipbook != null ? flipbook.Points.Select(p => p.Name).ToList() : rig != null ? rig.Points.ToList() : stage.PointNames();
			foreach (string name in FlipbookDetails.MainPoints.Where(names.Contains).Concat(names.Where(n => !FlipbookDetails.MainPoints.Contains(n))))
			{
				HorizontalLayoutGroup row = Ui.Row(points.transform, 8f, null, "Point " + name);
				VerticalLayoutGroup said = Ui.Column(row.transform, 0f);
				Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(said.transform, FlipbookWords.Point(name), WorkbenchUi.RowSize, true, "text");
				string meaning = FlipbookWords.PointMeaning(name);
				if (meaning != null)
				{
					Ui.Text(said.transform, meaning, WorkbenchUi.NoteSize, false, "muted");
				}
				if (flipbook != null && !FlipbookDetails.MainPoints.Contains(name))
				{
					string point = name;
					ThemedButton remove = WorkbenchUi.Small(row.transform, StudioText.Get("anim_details.points.remove"), () => editing.RemovePoint(point), ButtonKind.Plain, 70f, 36f);
					remove.name = "Remove point " + name;
					Fit(remove, SideRoom / 2f);
				}
			}
			if (!editing.Editable)
			{
				return;
			}
			HorizontalLayoutGroup add = Ui.Row(points.transform, 8f, null, "Add a point");
			TMP_InputField field = Ui.TextField(add.transform, StudioText.Get("anim_details.points.new_hint"), newPoint, text => newPoint = text);
			field.characterLimit = 24;
			ThemedButton addButton = WorkbenchUi.Small(add.transform, StudioText.Get("anim_details.points.add"), () => AddPoint(newPoint), ButtonKind.Plain, 70f, 46f);
			addButton.name = "Add point";
			Fit(addButton, SideRoom / 2f);
			if (flipbook != null && flipbook.OwnPoints)
			{
				SideButton(points.transform, StudioText.Get("anim_details.points.reset"), () => editing.ResetPoints(), "Reset points");
			}
		}

		/// <summary>Adds a point of the mod's own by name (letters and digits, not one it has); says why not when it can't.</summary>
		public void AddPoint(string name)
		{
			string trimmed = (name ?? "").Trim();
			List<string> has = editing.Flipbook()?.Points.Select(p => p.Name).ToList() ?? editing.Rig()?.Points ?? new List<string>();
			if (trimmed.Length == 0 || !trimmed.All(char.IsLetterOrDigit))
			{
				ShowCaption(StudioText.Get("anim_details.points.bad_name"));
				return;
			}
			if (has.Contains(trimmed))
			{
				ShowCaption(StudioText.Get("anim_details.points.taken", ("point", FlipbookWords.Point(trimmed))));
				return;
			}
			newPoint = "";
			editing.AddPoint(trimmed);
			ShowCaption(StudioText.Get("anim_details.points.added", ("point", trimmed)));
		}

		private void FillShadow(RectTransform content)
		{
			VerticalLayoutGroup shadow = UiAnchors.Register("timing.shadow", Section(content, StudioText.Get("anim_details.shadow.heading"), editing.HasArtSource ? StudioText.Get("anim_details.shadow.text") : StudioText.Get("anim_details.needs_art")));
			if (!editing.HasArtSource)
			{
				return;
			}
			double size = editing.Shadow;
			Toggle(shadow.transform, StudioText.Get("anim_details.shadow.toggle"), size > 0, on => editing.SetShadow(on ? 1 : 0), "Shadow");
			if (size <= 0)
			{
				return;
			}
			HorizontalLayoutGroup steps = Ui.Row(shadow.transform, 8f, null, "Shadow size");
			TextMeshProUGUI word = Ui.Text(steps.transform, StudioText.Get("anim_details.shadow.size", ("percent", Mathf.RoundToInt((float)size * 100f))), WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(word, flexibleWidth: 1f);
			WorkbenchUi.Small(steps.transform, StudioText.Get("workbench.stats.less"), () => editing.SetShadow(Math.Max(FlipbookChoices.LeastShadow, size - 0.1)), ButtonKind.Plain, 44f, 40f).name = "Smaller shadow";
			WorkbenchUi.Small(steps.transform, StudioText.Get("workbench.stats.more"), () => editing.SetShadow(Math.Min(FlipbookChoices.MostShadow, size + 0.1)), ButtonKind.Plain, 44f, 40f).name = "Bigger shadow";
		}

		private void FillFeet(RectTransform content)
		{
			List<FeetOff> off = editing.FeetOff();
			VerticalLayoutGroup feet = Section(content, StudioText.Get("anim_details.feet.heading"), off.Count == 0 ? StudioText.Get("anim_details.feet.ok") : StudioText.Plural("anim_details.feet.off", FlipbookFeet.Count(off)));
			foreach (FeetOff o in off.Take(4))
			{
				Ui.Text(feet.transform, FeetWords(o), WorkbenchUi.NoteSize, false, "error");
			}
			if (off.Count > 4)
			{
				Ui.Text(feet.transform, StudioText.Plural("anim_details.feet.more", off.Count - 4), WorkbenchUi.NoteSize, false, "muted");
			}
			if (editing.HasArtSource)
			{
				Toggle(feet.transform, StudioText.Get("anim_details.feet.toggle"), editing.FeetOnGround, on => editing.SetFeetOnGround(on), "Line up feet");
			}
			else if (off.Count > 0)
			{
				Ui.Text(feet.transform, StudioText.Get("anim_details.needs_art"), WorkbenchUi.NoteSize, false, "muted");
			}
		}

		/// <summary>A run of frames off the ground line in words (Walk frames 2 to 3: the feet 5 pixels above the line).</summary>
		public static string FeetWords(FeetOff o)
		{
			string animation = WorkbenchAnimations.BodyLabel(o.Animation);
			string frames = o.First == o.Last ? StudioText.Get("anim_details.feet.frame", ("animation", animation), ("frame", o.First + 1)) : StudioText.Get("anim_details.feet.frames", ("animation", animation), ("first", o.First + 1), ("last", o.Last + 1));
			return o.Pixels > 0 ? StudioText.Get("anim_details.feet.above", ("frames", frames), ("pixels", o.Pixels)) : StudioText.Get("anim_details.feet.below", ("frames", frames), ("pixels", -o.Pixels));
		}

		private void FillTimeline()
		{
			Clear(bottom);
			float height = (track == null ? 0f : AnimationTimeline.HeightOf(track)) + 72f;
			Ui.Size(bottom, height: height).minHeight = height;
			VerticalLayoutGroup panel = UiAnchors.Register("timing.timeline", WorkbenchUi.Panel(bottom, Ui.Pad(14, 14, 8, 10), 6f, "Timeline"));
			Ui.Stretch(panel.GetComponent<RectTransform>());
			timeline = null;
			if (track == null)
			{
				Ui.Text(panel.transform, StudioText.Get("anim_details.timeline.none"), WorkbenchUi.RowSize, false, "muted");
				return;
			}
			HorizontalLayoutGroup head = Ui.Row(panel.transform, 8f, null, "Transport");
			Ui.Size(head, height: 46f);
			IconButton(head.transform, "arrow_left", () => Step(-1), "Previous frame");
			playButton = WorkbenchUi.Small(head.transform, StudioText.Get("anim_details.timeline.play"), PlayPause, ButtonKind.Primary, 100f, 42f);
			playButton.name = "Play";
			IconButton(head.transform, "arrow_right", () => Step(1), "Next frame");
			frameLabel = Ui.Text(head.transform, "", WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			frameLabel.enableWordWrapping = false;
			int digits = int.Parse(new string('8', Mathf.Max(2, Mathf.Max(1, track.Frames).ToString(System.Globalization.CultureInfo.InvariantCulture).Length)), System.Globalization.CultureInfo.InvariantCulture);
			float widest = Mathf.Max(150f, frameLabel.GetPreferredValues(StudioText.Get("anim_details.timeline.frame", ("frame", digits), ("frames", digits))).x + 12f);
			Ui.Size(frameLabel, widest).minWidth = widest;
			TextMeshProUGUI speedWord = Ui.Text(head.transform, StudioText.Get("anim_details.timeline.speed"), WorkbenchUi.RowSize, false, "muted", TextAlignmentOptions.MidlineRight);
			speedWord.enableWordWrapping = false;
			Ui.Size(speedWord).minWidth = speedWord.preferredWidth;
			if (track.Editable)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("workbench.stats.less"), () => SetSpeed(-1), ButtonKind.Plain, 40f, 40f).name = "Slower";
			}
			TextMeshProUGUI speed = Ui.Text(head.transform, StudioText.Get("anim_details.timeline.fps", ("fps", Fps(track.Fps))), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.Midline);
			speed.enableWordWrapping = false;
			Ui.Size(speed).minWidth = speed.preferredWidth + 8f;
			if (track.Editable)
			{
				WorkbenchUi.Small(head.transform, StudioText.Get("workbench.stats.more"), () => SetSpeed(1), ButtonKind.Plain, 40f, 40f).name = "Faster";
			}
			Ui.Space(head.transform);
			RectTransform strip = Ui.Node("Strip", panel.transform);
			Ui.Size(strip, flexibleWidth: 1f, height: AnimationTimeline.HeightOf(track));
			timeline = AnimationTimeline.Build(strip, track, Mathf.Clamp(stage.Frame, 0, Mathf.Max(0, track.Frames - 1)));
			Ui.Stretch((RectTransform)timeline.transform);
			timeline.Picture = Picture;
			timeline.FrameClicked = ShowFrame;
			timeline.EventMoved = (ev, from, to) => MoveEvent(ev, to, from == -2 ? -1 : from, from == -2);
			timeline.EventRemoved = ev => editing.RemoveEvent(track.Name, ev);
			UpdatePlayButton();
			UpdateFrameLabel();
		}

		/// <summary>The width a piece of the details column has, inside its panel, card and scroll bar.</summary>
		private const float SideRoom = RightWidth - 28f - 28f - 26f;

		/// <summary>A button in the details column, as wide as its label up to the column's width; a longer label wraps onto a second line.</summary>
		private static ThemedButton SideButton(Transform parent, string text, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, text, click, ButtonKind.Plain, 120f, 38f);
			button.name = name;
			Fit(button, SideRoom);
			return button;
		}

		/// <summary>Keeps a button within a width: its label wrapping onto two lines (the button taller) when it would be wider.</summary>
		private static void Fit(ThemedButton button, float most)
		{
			LayoutElement size = button.GetComponent<LayoutElement>();
			if (size == null || size.minWidth <= most)
			{
				return;
			}
			size.minWidth = most;
			size.preferredWidth = most;
			size.flexibleWidth = 0f;
			button.label.enableWordWrapping = true;
			button.label.alignment = TextAlignmentOptions.Center;
			float tall = Mathf.Max(size.minHeight, button.label.GetPreferredValues(button.label.text, most - 20f, 0f).y + 14f);
			size.minHeight = tall;
			size.preferredHeight = tall;
		}

		private static void IconButton(Transform parent, string role, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, "", click, ButtonKind.Plain, 44f, 42f);
			button.name = name;
			Image icon = Ui.Image(button.transform, role, null, "Icon");
			icon.raycastTarget = false;
			Ui.Stretch(icon.rectTransform, 12f, 10f, 12f, 12f);
		}

		/// <summary>A section of the details column: a card with its heading and words.</summary>
		private static VerticalLayoutGroup Section(Transform parent, string heading, string text)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 10, 12), 6f);
			Ui.Text(card.transform, heading, WorkbenchUi.RowSize, true, "text");
			if (!string.IsNullOrEmpty(text))
			{
				Ui.Text(card.transform, text, WorkbenchUi.NoteSize, false, "muted");
			}
			return card;
		}

		/// <summary>A checkbox of the theme's pictures with a label, calling changed when clicked.</summary>
		private static void Toggle(Transform parent, string label, bool on, Action<bool> changed, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, name);
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 26f, 26f).minWidth = 26f;
			TextMeshProUGUI text = Ui.Text(row.transform, label, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f).minWidth = 0f;
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
		}

		/// <summary>Frames a second in words' numbers (whole when whole, else one place).</summary>
		public static string Fps(double fps)
		{
			return Math.Abs(fps - Math.Round(fps)) < 0.005 ? Math.Round(fps).ToString(CultureInfo.InvariantCulture) : fps.ToString("0.##", CultureInfo.InvariantCulture);
		}

		/// <summary>A frame picture's texture (read once per change of its file), or null.</summary>
		private Texture Picture(string file)
		{
			try
			{
				DateTime written = ArtFileTimes.LastWriteUtc(file);
				if (pictures.TryGetValue(file, out (DateTime written, Texture2D texture) known) && known.written == written && known.texture != null)
				{
					return known.texture;
				}
				Gone(known.texture);
				Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Frame " + Path.GetFileName(file), hideFlags = HideFlags.DontSave };
				if (!texture.LoadImage(File.ReadAllBytes(file)))
				{
					Gone(texture);
					return null;
				}
				pictures[file] = (written, texture);
				return texture;
			}
			catch (IOException)
			{
				return null;
			}
		}

		/// <summary>Lets a picture go (at once outside Play mode).</summary>
		private static void Gone(UnityEngine.Object made)
		{
			if (made == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(made);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(made);
			}
		}

		/// <summary>Plays the animation, or holds the frame showing.</summary>
		public void PlayPause()
		{
			if (stage.Playing)
			{
				Pause();
			}
			else
			{
				stage.Play(stage.Frame);
				ShowCaption(StudioText.Get("anim_details.caption.playing"));
			}
			UpdatePlayButton();
		}

		/// <summary>Holds the frame showing.</summary>
		public void Pause()
		{
			stage.Hold(stage.Frame);
			UpdatePlayButton();
		}

		/// <summary>Holds the next or the previous frame (round from the end to the start); a frame firing the hit hurts the opponent.</summary>
		public void Step(int by)
		{
			if (track == null || track.Frames == 0)
			{
				return;
			}
			ShowFrame(((stage.Frame + by) % track.Frames + track.Frames) % track.Frames);
		}

		/// <summary>Holds a frame, saying what it fires.</summary>
		public void ShowFrame(int frame)
		{
			stage.Hold(frame, true);
			timeline?.Show(stage.Frame);
			List<string> fired = track != null && frame >= 0 && frame < track.Events.Count ? track.Events[frame] : new List<string>();
			if (fired.Contains(FlipbookDetails.Action) && view != null && view.Opponent != null)
			{
				UpdatePlayButton();
				return;
			}
			ShowCaption(fired.Count == 0 ? StudioText.Get("anim_details.caption.frame", ("frame", stage.Frame + 1)) : StudioText.Get("anim_details.caption.frame_fires", ("frame", stage.Frame + 1), ("events", StudioText.List(fired.Select(FlipbookWords.Event)))));
			UpdatePlayButton();
		}

		/// <summary>Moves an event of the animation shown onto a frame: one of its frames (from), else its nearest marker or a new one (another marker when add); where the fight wouldn't hear it, onto the nearest frame it would, said.</summary>
		public void MoveEvent(string ev, int frame, int from = -1, bool add = false)
		{
			if (track == null || !track.Editable)
			{
				return;
			}
			if (editing.Problem != null)
			{
				ShowCaption(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
				return;
			}
			Dictionary<string, List<int>> events = new Dictionary<string, List<int>>(StringComparer.Ordinal);
			for (int f = 0; f < track.Events.Count; f++)
			{
				foreach (string e in track.Events[f])
				{
					if (!events.ContainsKey(e))
					{
						events[e] = new List<int>();
					}
					if (!(e == ev && (f == from || (from < 0 && !add && track.Events.Count(x => x.Contains(ev)) == 1))))
					{
						events[e].Add(f);
					}
				}
			}
			int allowed = FlipbookDetails.Allowed(track.Name, ev, frame, track.Frames, events);
			if (from >= 0 || add)
			{
				editing.MoveEvent(track.Name, ev, from, frame);
			}
			else
			{
				editing.SetEvent(track.Name, ev, frame);
			}
			stage.Hold(allowed);
			StudioEvents.Raise("timing.marker_moved", ("marker", ev));
			ShowCaption(allowed == frame ? StudioText.Get("anim_details.caption.moved", ("event", FlipbookWords.Event(ev)), ("frame", frame + 1)) : StudioText.Get("anim_details.caption.kept", ("event", FlipbookWords.Event(ev)), ("asked", frame + 1), ("frame", allowed + 1)));
		}

		/// <summary>A body warning's Add the moment (BodyNeedChecks): the moment's marker put on the animation shown where the game fires it by default (its start on the first frame, its end on the last, its hit or a moment of the mod's own on the middle one), as a marker dragged there would be; nothing for an animation whose timing can't be changed here.</summary>
		public void AddMoment(string ev)
		{
			if (track == null || !track.Editable || string.IsNullOrEmpty(ev) || track.Frames <= 0)
			{
				return;
			}
			int frame = ev == FlipbookDetails.Start ? 0 : ev == FlipbookDetails.End ? track.Frames - 1 : track.Frames / 2;
			MoveEvent(ev, frame, -1, true);
		}

		/// <summary>Plays the animation a frame a second faster or slower.</summary>
		public void SetSpeed(int by)
		{
			if (track == null || !track.Editable)
			{
				return;
			}
			if (editing.Problem != null)
			{
				ShowCaption(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
				return;
			}
			int now = (int)Math.Round(track.Fps);
			int fps = Mathf.Clamp(now + by, AnimationDetailsEditing.LeastFps, Math.Max(AnimationDetailsEditing.MostFps, now));
			editing.SetFps(track.Name, fps);
			ShowCaption(StudioText.Get("anim_details.caption.speed", ("animation", WorkbenchAnimations.BodyLabel(track.Name)), ("fps", fps)));
		}

		/// <summary>Puts an attach point where it was dropped on the stage.</summary>
		private void MovePoint(string point, Vector2 at, Transform reference)
		{
			if (reference == null || !editing.Editable)
			{
				return;
			}
			if (editing.Problem != null)
			{
				ShowCaption(StudioText.Get("anim_details.caption.unchanged", ("file", editing.SettingsName)));
				return;
			}
			Vector3 local = reference.InverseTransformPoint(new Vector3(at.x, at.y, reference.position.z));
			if (editing.Kind == AnimationBodyKind.Flipbook)
			{
				FlipbookDetails d = editing.Flipbook();
				if (d.Width <= 0 || d.Height <= 0)
				{
					return;
				}
				editing.SetPoint(point, d.PivotX + local.x * d.PixelsPerUnit / d.Width, d.PivotY + local.y * d.PixelsPerUnit / d.Height);
			}
			else
			{
				Vector2? now = AnimationDetailsStage.PointOf(view.Character, point);
				if (!now.HasValue)
				{
					return;
				}
				Vector3 was = reference.InverseTransformPoint(new Vector3(now.Value.x, now.Value.y, reference.position.z));
				double ppu = editing.Rig().PixelsPerUnit;
				editing.MoveRigPoint(point, (local.x - was.x) * ppu, (local.y - was.y) * ppu);
			}
			StudioEvents.Raise("timing.point_moved", ("point", point));
			ShowCaption(StudioText.Get("anim_details.caption.point_moved", ("point", FlipbookWords.Point(point))));
		}

		/// <summary>Writes the picture of every animation and says where.</summary>
		public void MakeSheet()
		{
			try
			{
				sheet = editing.ContactSheet();
			}
			catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
			{
				ShowCaption(StudioText.Sentence(StudioText.Get("anim_details.sheet.not_written")) + " " + ModChange.Said(failed, session.ModRoot));
				return;
			}
			StudioEvents.Raise("timing.sheet_made");
			ShowCaption(sheet == null ? StudioText.Get("anim_details.sheet.none") : StudioText.Get("anim_details.sheet.written", ("path", InMod(sheet))));
			FillDetails();
		}

		/// <summary>A file's path in the character's mod (from the mod's folder, '/' between folders), or its full path outside it.</summary>
		private string InMod(string path)
		{
			string root = Path.GetFullPath(session.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/') : full;
		}

		/// <summary>Plays the basic attack with the game's rules on the stage: the hit lands where the animation fires it.</summary>
		public void TryAttack()
		{
			if (session.Content == null || view == null || view.Character == null)
			{
				return;
			}
			stage.Hold(stage.Frame);
			UpdatePlayButton();
			CastRecord record = session.Cast(null, false);
			if (record.answer != CastAnswers.Done)
			{
				ShowCaption(WorkbenchWords.Happened(record, OpponentName()));
				return;
			}
			AnimationTrack played = TrackOf(Resolve(record.animation)) ?? track;
			int hit = played == null ? -1 : played.FrameOf(FlipbookDetails.Action);
			ShowCaption(StudioText.Get("anim_details.caption.trying"));
			view.Play(record, cast =>
			{
				if (root == null)
				{
					return;
				}
				string happened = StudioText.Sentence(WorkbenchWords.WithStep(record, session.Setup.Caster.hex, WorkbenchPage.NameOf(session), OpponentName(), WorkbenchWords.Happened(record, OpponentName())));
				ShowCaption(hit >= 0 ? StudioText.Get("anim_details.caption.tried_hit", ("what", happened), ("frame", hit + 1)) : happened);
				view.Stage.StandAll();
				stage.Again();
				UpdatePlayButton();
			});
		}

		private void Tick()
		{
			editing.Flush();
			if (timeline != null && timeline.Current != stage.Frame)
			{
				timeline.Show(stage.Frame);
			}
			UpdateFrameLabel();
			UpdatePlayButton();
			string hint = TimelineHint.Shown;
			if (caption != null)
			{
				string shown = hint ?? captionText ?? "";
				if (caption.text != shown)
				{
					caption.text = shown;
				}
			}
		}

		private void UpdateFrameLabel()
		{
			if (frameLabel == null || track == null)
			{
				return;
			}
			string text = StudioText.Get("anim_details.timeline.frame", ("frame", Mathf.Clamp(stage.Frame, 0, Mathf.Max(0, track.Frames - 1)) + 1), ("frames", track.Frames));
			if (frameLabel.text != text)
			{
				frameLabel.text = text;
			}
		}

		private void UpdatePlayButton()
		{
			if (playButton != null && playButton.label != null)
			{
				string text = stage.Playing ? StudioText.Get("anim_details.timeline.pause") : StudioText.Get("anim_details.timeline.play");
				if (playButton.label.text != text)
				{
					playButton.label.text = text;
				}
			}
		}

		private void ShowCaption(string text)
		{
			captionText = text;
			if (caption != null)
			{
				caption.text = text;
			}
		}

		/// <summary>The art problem the details panel last said (the session's ArtProblem), so a new one is said as it comes.</summary>
		private string artProblemShown;

		private void OnChanged(WorkbenchChange change)
		{
			if (root == null)
			{
				return;
			}
			if (change == WorkbenchChange.Art || change == WorkbenchChange.Body || change == WorkbenchChange.Saved)
			{
				if (view != null && view.Stage != null)
				{
					view.RedrawCharacter();
					if (session.ArtProblem != artProblemShown)
					{
						FillDetails();
					}
				}
				else
				{
					Refresh();
				}
			}
			else if (change == WorkbenchChange.Opponent)
			{
				view?.RedrawOpponent();
			}
		}

		/// <summary>Goes back to the character's workbench.</summary>
		public void Back()
		{
			app.Show(new WorkbenchPage(session));
		}

		private static void Clear(RectTransform rect)
		{
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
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
		}
	}

	/// <summary>Tells the animation details page when its pieces go (the page shown changed), so it stops listening and lets its pictures go.</summary>
	public sealed class AnimationDetailsHook : MonoBehaviour
	{
		/// <summary>Called when the pieces go.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
