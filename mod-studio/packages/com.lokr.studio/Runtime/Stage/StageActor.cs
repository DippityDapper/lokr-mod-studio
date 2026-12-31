using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Activities;
using Ironhide.Legends.View.Game.Units;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>How a body has an animation the fight plays by name, as codes.</summary>
	public static class StageAnimationKinds
	{
		/// <summary>The body has it, under that name.</summary>
		public const string Own = "own";

		/// <summary>The view plays another of the body's animations for it (its controller names another sequence).</summary>
		public const string Mapped = "mapped";

		/// <summary>A stand-in the game makes for it: a mod's flipbook lacking it plays the nearest it has, a mod's rig its Stand.</summary>
		public const string Fallback = "fallback";

		/// <summary>The view names it but the body lacks it: it can't play (an ability naming it makes the unit stand instead).</summary>
		public const string Missing = "missing";
	}

	/// <summary>How a play on the stage went, as codes.</summary>
	public static class StagePlays
	{
		/// <summary>The animation asked for played (its own, mapped or a fallback).</summary>
		public const string Played = "played";

		/// <summary>The body lacks it, so the unit stood instead, as the fight makes it stand for an ability animation its view lacks (played names the pose).</summary>
		public const string StoodIn = "stood_in";

		/// <summary>The body lacks it and has no pose to stand in: nothing changed.</summary>
		public const string Missing = "missing";
	}

	/// <summary>An animation the fight can ask a unit's view for: its name, the body's animation it plays, how the body has it (StageAnimationKinds), whether it loops and its length in seconds.</summary>
	[Serializable]
	public sealed class StageAnimation
	{
		public string name;

		public string plays;

		public string kind;

		public bool loops;

		public float seconds;
	}

	/// <summary>What a play did: the animation asked for, the one played (null when nothing), and how (StagePlays).</summary>
	[Serializable]
	public sealed class StagePlay
	{
		public string asked;

		public string played;

		public string how;
	}

	/// <summary>A unit view standing on the stage with no Unit behind it (so none of the fight's managers is asked for): on its hex, facing right or left as the fight flips its graphic, playing its view's animations by the names the fight plays them through its own MasterAnimationController, back to Idle a moment after one that doesn't loop ends (a death is held); it lists its animations as its body has them (own, mapped, a stand-in, missing).</summary>
	public sealed class StageActor : MonoBehaviour
	{
		/// <summary>The view's standing animation, which loops.</summary>
		public const string Idle = "Idle";

		/// <summary>The animation a view hit plays.</summary>
		public const string TakeDamage = "TakeDamage";

		/// <summary>The animation a view dying plays (its last frame held).</summary>
		public const string Death = "Death";

		/// <summary>The animation a view dodging plays.</summary>
		public const string Dodge = "Dodge";

		private UnitViewComponent unitView;

		private MasterAnimationController master;

		private ExoSkeletonAnimator animator;

		private ExoSkeletonAnimator[] animators = new ExoSkeletonAnimator[0];

		private StudioStage stage;

		private float framesOwed;

		private float backToIdleAt = -1f;

		private List<StageAnimation> animations = new List<StageAnimation>();

		/// <summary>The unit's id.</summary>
		public string Unit { get; private set; }

		/// <summary>The unit's definition, as the content held it when the actor was made.</summary>
		public UnitDefinition Definition { get; private set; }

		/// <summary>The content's version the actor was made from (StudioContent.Version).</summary>
		public int ContentVersion { get; private set; }

		/// <summary>The hex it stands on.</summary>
		public BoardHex Hex { get; private set; }

		/// <summary>Where it stands: its hex's centre.</summary>
		public Vector2 Spot { get; private set; }

		/// <summary>Whether it faces left (its graphic mirrored, as the fight mirrors a unit toward a target on its left).</summary>
		public bool FacingLeft { get; private set; }

		/// <summary>The animation playing (as the fight names it), or null.</summary>
		public string Playing { get; private set; }

		/// <summary>Whether it lies dead (a Death played, held until another animation is asked for).</summary>
		public bool Dead { get; private set; }

		/// <summary>The game's unit view drawing it (its kind), as the stage made it.</summary>
		public string Kind { get; internal set; }

		/// <summary>Where its body comes from (UnitBodies).</summary>
		public string Body { get; private set; }

		/// <summary>How long a non-looping animation's last frame is held before Idle comes back, in seconds.</summary>
		public float Hold = 0.6f;

		/// <summary>The animations its view can be asked for, as its body has them.</summary>
		public IReadOnlyList<StageAnimation> Animations => animations;

		/// <summary>A mod's flipbook's own animations (the ones its folder draws; the rest are stand-ins), or null for another body.</summary>
		public ICollection<string> FlipbookOwn { get; private set; }

		/// <summary>The animations its body itself has, by name, that a game view is given a controller for whenever the game asks for them (ModViewAnimations: an ability's AnimationID, a step's, a status's): a mod flipbook's own animations, a mod rig's; none for a game rig, whose view plays only its own controllers.</summary>
		public IReadOnlyCollection<string> BodyOwn
		{
			get
			{
				if (FlipbookOwn != null)
				{
					return FlipbookOwn.ToList();
				}
				if (Body == UnitBodies.ModRig && Rig != null && Rig.animations != null)
				{
					return Rig.animations.Where(a => a != null && !string.IsNullOrEmpty(a.name)).Select(a => a.name).Distinct(StringComparer.Ordinal).ToList();
				}
				return new List<string>();
			}
		}

		/// <summary>The game's unit view it is (its attach points, its graphic).</summary>
		public UnitViewComponent View => unitView;

		/// <summary>Raised with each event its body's animation passes (AbilityStart, AbilityAction, AbilityEnd, ...), as the fight passes them to the effects on a unit.</summary>
		public event Action<string> AnimationEvent;

		/// <summary>The rig drawing it (a mod's when one was swapped in).</summary>
		public ExoSkeletonDataAsset Rig => animator != null && animator.data != null ? animator.data.asset : null;

		/// <summary>Whether its body is animating now (a looping animation, or one that hasn't ended).</summary>
		public bool Animating => animator != null && animator.IsPlaying;

		/// <summary>The body's animation and frame index showing now, for checks that it moves.</summary>
		public string Pose => animator != null && animator.IsPlaying ? animator.AnimationName + "@" + Mathf.RoundToInt(animator.GetProgress() * 1000f) : null;

		/// <summary>The frame it was set up on (a flipbook draws its first picture only on the next).</summary>
		public int MadeOnFrame { get; private set; }

		/// <summary>Takes up a freshly made view: its parts, the hex it stands on, which way it faces, its body and its animations (a flipbook's own ones given, null otherwise); it starts standing.</summary>
		public void Setup(string unitId, UnitDefinition definition, int contentVersion, BoardHex hex, Vector2 spot, bool facingLeft, string body, ICollection<string> flipbookOwn)
		{
			MadeOnFrame = Time.frameCount;
			Unit = unitId;
			Definition = definition;
			ContentVersion = contentVersion;
			Body = body;
			unitView = GetComponent<UnitViewComponent>();
			master = GetComponent<MasterAnimationController>();
			animator = GetComponentInChildren<ExoSkeletonAnimator>(true);
			animators = GetComponentsInChildren<ExoSkeletonAnimator>(true);
			animator.animationFinishedEvent += Finished;
			animator.animationEvent += Passed;
			FlipbookOwn = flipbookOwn;
			animations = List(flipbookOwn);
			MoveTo(hex, spot);
			Face(facingLeft);
			Play(Idle);
		}

		/// <summary>Puts it on another hex (its centre given).</summary>
		public void MoveTo(BoardHex hex, Vector2 spot)
		{
			Hex = hex;
			Spot = spot;
			transform.position = spot;
		}

		private float seeThrough = 1f;

		/// <summary>How opaque it is drawn (1: as the game draws it); less while it stands in front of another unit it would hide, so both show.</summary>
		public float Opacity => seeThrough;

		/// <summary>Draws it see-through (alpha under 1) or whole again, through its view's skeleton renderers (UnitViewComponent.SetAlpha), only when that changes.</summary>
		public void SeeThrough(float alpha)
		{
			alpha = Mathf.Clamp01(alpha);
			if (Mathf.Approximately(alpha, seeThrough) || unitView == null)
			{
				return;
			}
			seeThrough = alpha;
			unitView.SetAlpha(alpha);
		}

		/// <summary>Draws it at a point of the drawing's plane (while it is dragged), its hex kept.</summary>
		public void DrawAt(Vector2 point)
		{
			transform.position = point;
		}

		/// <summary>Turns it to face left or right, mirroring its graphic as the fight does (UnitViewComponent.UpdatePositionAndFlip).</summary>
		public void Face(bool left)
		{
			FacingLeft = left;
			Transform graphic = unitView.GraphicUnit;
			Vector3 scale = graphic.localScale;
			scale.x = Mathf.Abs(scale.x) * (left ? -1f : 1f);
			graphic.localScale = scale;
		}

		/// <summary>Turns it toward a point (left when the point is on its left of where it is drawn, as the fight turns a unit from where it is now: a quick fight's unit that walked before it strikes), unless the point is straight above or below it.</summary>
		public void FaceToward(Vector2 point)
		{
			if (Mathf.Abs(point.x - transform.position.x) > 0.01f)
			{
				Face(point.x < transform.position.x);
			}
		}

		/// <summary>Whether its view can play an animation by the fight's name.</summary>
		public bool Has(string animation)
		{
			return animation != null && master.HasAnimation(animation) && master.CanPlayAnimation(animation);
		}

		/// <summary>An animation as its body has it, or null when its view has none of that name.</summary>
		public StageAnimation Animation(string name)
		{
			return animations.FirstOrDefault(a => a.name == name);
		}

		/// <summary>Plays an animation from its start (looping as the view says), whatever was playing; when the body lacks it, the unit stands instead as the fight makes it stand for an ability's animation its view lacks (AbilityMeleeActivity.StandPoses). Aimed at a point of the drawing's plane (what an ability was aimed at), a view's animation made in versions by angle (the Musketeer's body's Attack: Attack0 aimed straight down to Attack180 straight up) plays the version the fight's would for that point (Angled), as the fight passes an ability's target to its view (AbilityMeleeActivity.Execute).</summary>
		public StagePlay Play(string animation, Vector2? aimedAt = null)
		{
			StagePlay play = new StagePlay { asked = animation };
			string played = Has(animation) ? animation : AbilityMeleeActivity.StandPoses.FirstOrDefault(Has);
			if (played == null)
			{
				play.how = StagePlays.Missing;
				return play;
			}
			animator.Stop();
			if (played != animation || !aimedAt.HasValue || !PlayAngled(played, aimedAt.Value))
			{
				master.PlayAnimation(played, null);
			}
			Playing = played;
			Dead = played == Death;
			backToIdleAt = -1f;
			play.played = played;
			play.how = played == animation ? StagePlays.Played : StagePlays.StoodIn;
			return play;
		}

		private readonly Dictionary<ExoSkeletonUnitAnimationController, int> angledPlayed = new Dictionary<ExoSkeletonUnitAnimationController, int>();

		/// <summary>The body's sequence an animation aimed at a point plays (its angled version for that point, as Play would play it), or null when it has no versions by angle or none for that point.</summary>
		public string AngledSequence(string animation, Vector2 aimedAt)
		{
			ExoSkeletonUnitAnimationController controller = AngledController(animation);
			int id = controller != null ? AngledId(controller, aimedAt) : -1;
			return id >= 0 && controller.animator != null && controller.animator.data != null && controller.animator.data.asset != null ? controller.animator.data.asset.animations[id].name : null;
		}

		/// <summary>Which of an animation's versions by angle the fight's view plays for a target at a point, from a unit drawn at another (ExoSkeletonUnitAnimationController.StartAnimation): the angle from the unit (moved by the controller's angleSourceOffset) to the target as Util.CalcAngle measures it (0 straight down, 90 level on either side, 180 straight up) picks the first version whose endAngle reaches it; its index in the versions, or -1 when none does.</summary>
		public static int Angled(AngledAnimation[] versions, Vector2 offset, Vector2 from, Vector2 target)
		{
			if (versions == null)
			{
				return -1;
			}
			float angle = Ironhide.Legends.Utils.Util.CalcAngle(target, from + offset);
			for (int i = 0; i < versions.Length; i++)
			{
				if (versions[i].endAngle >= angle)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>The view's controller for an animation (its active override's, as the view plays it) when it is a rig's made in versions by angle, else null.</summary>
		private ExoSkeletonUnitAnimationController AngledController(string animation)
		{
			AnimationOverride active = master != null && Has(animation) ? master.GetActiveOverride(animation) : null;
			ExoSkeletonUnitAnimationController controller = active != null && master.HasAnimation(active.animationName) ? master.GetAnimationController(active.animationName) as ExoSkeletonUnitAnimationController : null;
			return controller != null && controller.angledAnimations != null && controller.angledAnimations.Length > 0 ? controller : null;
		}

		/// <summary>The body's animation an angled controller plays for a target at a point, as the fight's view picks it: the version Angled picks from where the actor is drawn (its unit's place in the fight), the one it played last when that version's sequence is missing from the body (the view keeps its last), its own sequence before any; -1 when it has no versions by angle.</summary>
		private int AngledId(ExoSkeletonUnitAnimationController controller, Vector2 aimedAt)
		{
			int index = Angled(controller.angledAnimations, controller.angleSourceOffset, transform.position, aimedAt);
			int id = index >= 0 ? controller.angledAnimations[index].animationId : -1;
			if (id >= 0)
			{
				return id;
			}
			return angledPlayed.TryGetValue(controller, out int last) ? last : controller.animator != null ? controller.animator.FindAnimationIndex(controller.sequenceName) : -1;
		}

		/// <summary>Plays an animation made in versions by angle in the version for a target at a point, as the view's master would start its controller (the one active before stopped, this one made active); false when it has no versions by angle, so it plays as unaimed.</summary>
		private bool PlayAngled(string animation, Vector2 aimedAt)
		{
			ExoSkeletonUnitAnimationController controller = AngledController(animation);
			int id = controller != null && controller.animator != null ? AngledId(controller, aimedAt) : -1;
			if (id < 0)
			{
				return false;
			}
			if (master.activeAnimationController != null && (master.activeAnimationController != controller || !controller.looping))
			{
				master.activeAnimationController.StopAnimation();
			}
			master.activeAnimationController = controller;
			angledPlayed[controller] = id;
			controller.animator.Play(id, controller.looping, 0f);
			return true;
		}

		/// <summary>An animation's length in seconds (its frames' durations), or 0 when its view can't play it.</summary>
		public float Duration(string animation)
		{
			return Has(animation) ? master.GetAnimationController(animation).GetDuration() : 0f;
		}

		/// <summary>Whether an animation loops on its view.</summary>
		public bool Loops(string animation)
		{
			return Has(animation) && master.GetAnimationController(animation).looping;
		}

		/// <summary>Its figure: how it stands (all its body has been seen to draw standing or idle, an effect drawn on it left out, kept to a figure's size: FigureHeight, FigureHalfWidth, FigureBelow) round where it is drawn, turned the way it faces, so an attack's wide frame, a pose or an effect drawn on it doesn't change it (framing a stage on its units, its bar and numbers over it, which units it covers); before it has been seen standing, what its body draws now kept to a figure's size (the standing figure of the actor of its unit it replaced, when the stage gave it one: KnowStanding).</summary>
		public Bounds Figure()
		{
			bool drawnNow = TryDrawn(true, out Bounds drawn);
			Vector2 at = transform.position;
			string pose = animator != null && animator.IsPlaying ? animator.AnimationName ?? "" : "";
			if (drawnNow && (pose.IndexOf("Stand", StringComparison.OrdinalIgnoreCase) >= 0 || pose.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				Learn(drawn, at);
			}
			if (KnowsStanding)
			{
				float left = FacingLeft ? -standing.xMax : standing.xMin;
				float right = FacingLeft ? -standing.xMin : standing.xMax;
				return new Bounds(new Vector3(at.x + (left + right) / 2f, at.y + standing.center.y, drawn.center.z), new Vector3(right - left, standing.height, drawn.size.z));
			}
			float l = Mathf.Max(drawn.min.x, at.x - FigureHalfWidth);
			float r = Mathf.Min(drawn.max.x, at.x + FigureHalfWidth);
			float bottom = Mathf.Max(drawn.min.y, at.y - FigureBelow);
			float top = Mathf.Min(drawn.max.y, at.y + FigureHeight);
			if (r <= l || top <= bottom)
			{
				return new Bounds(new Vector3(at.x, at.y + FigureHeight / 2f, 0f), new Vector3(FigureHalfWidth, FigureHeight, 0f));
			}
			return new Bounds(new Vector3((l + r) / 2f, (bottom + top) / 2f, drawn.center.z), new Vector3(r - l, top - bottom, drawn.size.z));
		}

		/// <summary>How far an edge of its standing figure must move, in units of the drawing's plane, before it counts as changed (StandingSeen).</summary>
		public const float StandingChange = 0.03f;

		private Rect standing;

		private int standingSeen;

		/// <summary>Its standing figure round where it is drawn, facing right (x from its spot, y up from it): all it has been seen to draw standing, or as given (KnowStanding); width 0 while it isn't known.</summary>
		public Rect Standing => standing;

		/// <summary>Whether its standing figure is known.</summary>
		public bool KnowsStanding => standing.width > 0f && standing.height > 0f;

		/// <summary>Counts each time its standing figure was learned or changed (a bar over it is placed again then).</summary>
		public int StandingSeen => standingSeen;

		/// <summary>Whether its body has drawn its first picture (a view drawn this frame for the first time has none until its body is updated); once it has, it stays true.</summary>
		public bool HasDrawn => drawnOnce || (drawnOnce = TryDrawn(true, out Bounds _));

		private bool drawnOnce;

		/// <summary>Whether its stage's picture shows it: its body had drawn when the stage last drew its picture (Rendering), or it was made DrawWait frames ago (a body that never draws), so what is drawn over it (its health bar, its number at its feet) never shows over an empty hex; once it does, it stays true.</summary>
		public bool InPicture { get; private set; }

		/// <summary>How many frames after it is made it counts as in its stage's picture even when its body hasn't drawn (InPicture).</summary>
		public const int DrawWait = 30;

		/// <summary>Called by its stage just before it draws its picture: notes whether the picture shows it now (InPicture).</summary>
		public void Rendering()
		{
			if (!InPicture && (HasDrawn || Time.frameCount - MadeOnFrame >= DrawWait))
			{
				InPicture = true;
			}
		}

		/// <summary>Takes a standing figure (facing right, as Standing) from the actor of the same unit and body it replaces, until it is seen standing itself, so a unit made again (another ability opened, the content read again) is framed and has its bar placed as it stands from its first frame, even when it starts in an attack.</summary>
		public void KnowStanding(Rect figure)
		{
			if (!KnowsStanding && figure.width > 0f && figure.height > 0f)
			{
				standing = figure;
				standingSeen++;
			}
		}

		/// <summary>Keeps what its body draws standing in its standing figure (facing right, kept to a figure's size): the first time it is seen, that (or, when the stage gave it a figure that is far off, a quarter taller or shorter, that in place of it); after, the figure grows to hold what it draws (an idle breathing or swinging its weapon reaches higher at some frames), so it stays still once a whole idle has been seen; counted as changed when an edge moved more than StandingChange.</summary>
		private void Learn(Bounds drawn, Vector2 at)
		{
			float left = Mathf.Max(drawn.min.x, at.x - FigureHalfWidth) - at.x;
			float right = Mathf.Min(drawn.max.x, at.x + FigureHalfWidth) - at.x;
			float bottom = Mathf.Max(drawn.min.y, at.y - FigureBelow) - at.y;
			float top = Mathf.Min(drawn.max.y, at.y + FigureHeight) - at.y;
			if (right <= left || top <= bottom)
			{
				return;
			}
			Rect seen = FacingLeft ? Rect.MinMaxRect(-right, bottom, -left, top) : Rect.MinMaxRect(left, bottom, right, top);
			bool replace = !KnowsStanding || !seenStanding && (seen.yMax < standing.yMax * (1f - StandingFarOff) || seen.yMax > standing.yMax * (1f + StandingFarOff));
			seenStanding = true;
			Rect grown = replace ? seen : Rect.MinMaxRect(Mathf.Min(standing.xMin, seen.xMin), Mathf.Min(standing.yMin, seen.yMin), Mathf.Max(standing.xMax, seen.xMax), Mathf.Max(standing.yMax, seen.yMax));
			if (!KnowsStanding || Mathf.Abs(grown.xMin - standing.xMin) > StandingChange || Mathf.Abs(grown.xMax - standing.xMax) > StandingChange || Mathf.Abs(grown.yMin - standing.yMin) > StandingChange || Mathf.Abs(grown.yMax - standing.yMax) > StandingChange)
			{
				standingSeen++;
			}
			standing = grown;
		}

		private bool seenStanding;

		/// <summary>How high over where it stands the game puts its own health bar (its view's confirm button socket, which no animation moves), in units of the drawing's plane; null when its view has none.</summary>
		public float? SocketHeight => unitView != null && unitView.confirmButtonSocket != null ? unitView.confirmButtonSocket.position.y - transform.position.y : (float?)null;

		/// <summary>The least share of SocketHeight its standing figure reaches for its health bar to go where the game puts it (a body much smaller than its view was made for has it over its figure instead).</summary>
		public const float SocketLeast = 0.7f;

		/// <summary>The most share of SocketHeight its standing figure reaches for its health bar to go where the game puts it (a body much taller than its view was made for, a modder's big art, has it over its figure instead).</summary>
		public const float SocketMost = 1.15f;

		/// <summary>Where its health bar's bottom goes on the drawing's plane: where the game puts its own (SocketHeight, a little over it) while its figure (Figure) is about the height its view was made for (SocketLeast to SocketMost of it), else just over its figure; never moved by a pose, an idle's frames or an effect.</summary>
		public float BarBottom()
		{
			Bounds figure = Figure();
			float at = transform.position.y;
			float top = figure.max.y - at;
			float? socket = SocketHeight;
			if (socket.HasValue && socket.Value > 0.1f && top >= socket.Value * SocketLeast && top <= socket.Value * SocketMost)
			{
				return at + socket.Value + 0.02f;
			}
			return figure.max.y + 0.04f;
		}

		/// <summary>Where the game hangs its own bar over this unit (NewHealthBarOverUnit on its view's confirmButtonSocket), for the game's own body or a repaint of it; for a mod's own art (a rig or flipbook that may not match its view's socket), or a view without one, as BarBottom places it.</summary>
		public float GameBarBottom()
		{
			float? socket = SocketHeight;
			if (socket.HasValue && socket.Value > 0.1f && (Body == UnitBodies.GameRig || Body == UnitBodies.ModRepaint))
			{
				return transform.position.y + socket.Value + 0.02f;
			}
			return BarBottom();
		}

		/// <summary>How far off (a share of its height) the standing figure the stage gave an actor may be from what it is seen to draw standing before it is put aside (its art changed meanwhile).</summary>
		public const float StandingFarOff = 0.25f;

		/// <summary>The most a figure is taken to rise over where it stands, in units of the drawing's plane (the game's tallest units; an effect or a wide attack frame drawn on it beyond that is left out of Figure).</summary>
		public const float FigureHeight = 2f;

		/// <summary>The most a figure is taken to reach either side of where it stands, in units of the drawing's plane.</summary>
		public const float FigureHalfWidth = 1f;

		/// <summary>The most a figure is taken to reach under where it stands, in units of the drawing's plane.</summary>
		public const float FigureBelow = 0.5f;

		/// <summary>What it draws now (bodyOnly: its body alone, an effect drawn on it left out: a StageLook's, and any particles, trail or line, as the heal glow its unit view leaves on it after a cast, whose bounds reach far over its head); a unit's square round its spot when nothing is drawn yet.</summary>
		public Bounds Drawn(bool bodyOnly = false)
		{
			TryDrawn(bodyOnly, out Bounds bounds);
			return bounds;
		}

		/// <summary>What it draws now (as Drawn), and whether anything is drawn at all.</summary>
		private bool TryDrawn(bool bodyOnly, out Bounds bounds)
		{
			Renderer[] drawn = GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.bounds.size.sqrMagnitude > 0f && !(bodyOnly && (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r.GetComponentInParent<StageLook>() != null))).ToArray();
			if (drawn.Length == 0)
			{
				bounds = new Bounds(Spot, Vector3.one);
				return false;
			}
			bounds = drawn[0].bounds;
			foreach (Renderer renderer in drawn.Skip(1))
			{
				bounds.Encapsulate(renderer.bounds);
			}
			return true;
		}

		/// <summary>The animation of its own a mod's flipbook plays for a sequence it lacks, as the game builds a flipbook (ModFlipbooks.Build): the main animation a view's own name for it stands for (ModFlipbooks.StandsFor: Asra's AttackH and Bruxa's VoodooBlast are an Attack), else one step nearer Stand (ModFlipbooks.Fallback), then nearer Stand until one it has; with its animations not known (null), that first step.</summary>
		public static string FlipbookPlays(string sequence, ICollection<string> flipbookOwn)
		{
			if (string.IsNullOrEmpty(sequence))
			{
				return ModFlipbooks.Required;
			}
			string next = ModFlipbooks.StandsFor.TryGetValue(sequence, out string main) ? main : ModFlipbooks.Fallback(sequence);
			for (int steps = 0; next != null && flipbookOwn != null && !flipbookOwn.Contains(next) && steps < 10; steps++)
			{
				next = ModFlipbooks.Fallback(next);
			}
			return next;
		}

		/// <summary>Whether what a flipbook plays for a view's animation (FlipbookPlays) is its own of that name (its Stand for Idle): the view only calls it by another name, as Asra's view calls its Attack AttackH.</summary>
		private static bool PlaysItsOwn(string name, string plays)
		{
			return plays == name || name == Idle && plays == ModFlipbooks.Required;
		}

		/// <summary>The view's animations as its body has them: each controller's name, the body's sequence it plays (an angled or mapped one counts as mapped, as does a flipbook's stand-in playing its own animation of that name: Asra's AttackH its Attack), a flipbook's other stand-ins (not among its own animations) and a mod rig's aliases as fallbacks, a sequence the body lacks as missing.</summary>
		private List<StageAnimation> List(ICollection<string> flipbookOwn)
		{
			List<StageAnimation> list = new List<StageAnimation>();
			HashSet<string> bodyHas = new HashSet<string>(Rig != null ? Rig.animations.Select(a => a.name) : Enumerable.Empty<string>());
			foreach (string name in master.GetAnimationNames().OrderBy(n => n, StringComparer.Ordinal))
			{
				AnimationController controller = master.GetAnimationController(name);
				string sequence = controller is ExoSkeletonUnitAnimationController exo ? exo.sequenceName : name;
				string kind;
				if (!controller.CanPlay || (controller is ExoSkeletonUnitAnimationController && !bodyHas.Contains(sequence)))
				{
					kind = StageAnimationKinds.Missing;
				}
				else if (flipbookOwn != null && !flipbookOwn.Contains(sequence))
				{
					kind = PlaysItsOwn(name, FlipbookPlays(sequence, flipbookOwn)) ? StageAnimationKinds.Mapped : StageAnimationKinds.Fallback;
				}
				else if (flipbookOwn == null && Body == UnitBodies.ModRig && ModAssets.StandAliases.Contains(sequence))
				{
					kind = StageAnimationKinds.Fallback;
				}
				else
				{
					kind = sequence == name ? StageAnimationKinds.Own : StageAnimationKinds.Mapped;
				}
				list.Add(new StageAnimation
				{
					name = name,
					plays = kind == StageAnimationKinds.Missing ? null : sequence,
					kind = kind,
					loops = controller.looping,
					seconds = kind == StageAnimationKinds.Missing ? 0f : controller.GetDuration()
				});
			}
			return list;
		}

		private void Finished(string animationName, int animationId)
		{
			if (Playing != Idle && !Dead)
			{
				backToIdleAt = Time.time + Hold / Speed;
			}
		}

		/// <summary>How fast its animations play: its stage's cast speed (StudioStage.CastSpeed, the quick fight's 2× and 4×, as its walks, shots and timings), never slower than the game's.</summary>
		private float Speed
		{
			get
			{
				if (stage == null)
				{
					stage = GetComponentInParent<StudioStage>();
				}
				return stage != null ? Mathf.Max(1f, stage.CastSpeed) : 1f;
			}
		}

		/// <summary>Plays its animations faster on a faster stage: each of its body's animators (the game's, which run on each frame's time) run on again within the frame for every whole frame's time it is owed, their events passed on as they come.</summary>
		private void Faster()
		{
			float speed = Speed;
			if (speed <= 1f)
			{
				framesOwed = 0f;
				return;
			}
			framesOwed += speed - 1f;
			while (framesOwed >= 1f)
			{
				framesOwed -= 1f;
				foreach (ExoSkeletonAnimator running in animators)
				{
					if (running != null && running.isActiveAndEnabled && running.IsPlaying)
					{
						running.Update();
					}
				}
			}
		}

		private void Passed(string eventId)
		{
			AnimationEvent?.Invoke(eventId);
		}

		private void Update()
		{
			if (Playing != Idle && !Dead)
			{
				StudioFrames.Wake(0.5f);
			}
			if (backToIdleAt >= 0f && Time.time >= backToIdleAt)
			{
				Play(Idle);
			}
		}

		private void LateUpdate()
		{
			Faster();
			if (!KnowsStanding && !Dead)
			{
				Figure();
			}
		}

		private void OnDestroy()
		{
			if (animator != null)
			{
				animator.animationFinishedEvent -= Finished;
				animator.animationEvent -= Passed;
			}
		}
	}
}
