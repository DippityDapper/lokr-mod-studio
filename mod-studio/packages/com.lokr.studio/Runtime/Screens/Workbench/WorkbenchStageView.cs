using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Battlechest.Common.Hexes;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's one workbench stage (StudioStage), made the first time a character is opened and kept (hidden while no workbench shows), made again for another mods folder's content.</summary>
	public static class WorkbenchStage
	{
		/// <summary>The stage's texture size.</summary>
		public const int Width = 1280;

		/// <summary>The stage's texture height.</summary>
		public const int Height = 640;

		private static StudioStage stage;

		private static object owner;

		/// <summary>The stage drawing this content, shown, for an owner (the view showing it now).</summary>
		public static StudioStage For(StudioContent content, object owner)
		{
			WorkbenchStage.owner = owner;
			if (stage != null && stage.Content != content)
			{
				stage.Close();
				stage = null;
			}
			if (stage == null)
			{
				stage = StudioStage.Create(content, Width, Height);
			}
			stage.gameObject.SetActive(true);
			return stage;
		}

		/// <summary>Hides the stage (nothing drawn or animated) until it is shown again, unless another owner has taken it since (a page laid out again before the old one went).</summary>
		public static void Hide(object owner)
		{
			if (stage != null && ReferenceEquals(WorkbenchStage.owner, owner))
			{
				stage.StopAllCoroutines();
				stage.gameObject.SetActive(false);
			}
		}
	}

	/// <summary>The workbench's stage as the page shows it, on the picture of its texture: the character (its preview unit) and the units of its stage setup (WorkbenchSession.Setup, drawn by SetupActors; with Encounter on, the whole setup, edited on the stage by EncounterStageView; else, as the animation details show it, only the character and its first enemy, a click on a hex moving that enemy there), and the size guide (a game unit behind it) when asked; it plays animations and casts, tints reach for a moment when a stat changes, floats words over the units, and keeps its overlays (what is playing, the size guide's name) in place. It looks at the character's own art for saves each frame, and hides the stage when the page goes.</summary>
	public sealed class WorkbenchStageView : MonoBehaviour, IPointerClickHandler
	{
		/// <summary>How long a stat's reach tint stays, in seconds.</summary>
		public const float TintSeconds = 1.8f;

		private StageActor character;

		private StageActor guide;

		/// <summary>Whether the whole stage setup shows and is edited on the stage (the workbench); off, only the character and its first enemy (the animation details).</summary>
		public bool Encounter;

		/// <summary>The stage setup's editing on the stage (with Encounter on), or null.</summary>
		public EncounterStageView Editing;

		/// <summary>The stage setup's units drawn on the stage.</summary>
		public SetupActors Actors { get; private set; }

		private int tintToken;

		private StageCast casting;

		private string playingLabel;

		/// <summary>The character on the workbench.</summary>
		public WorkbenchSession Session;

		/// <summary>The stage shown.</summary>
		public StudioStage Stage;

		/// <summary>The picture showing the stage's texture.</summary>
		public RawImage Picture;

		/// <summary>The chip saying what plays.</summary>
		public TextMeshProUGUI Chip;

		/// <summary>The size guide's name, over its head (kept inside the stage).</summary>
		public TextMeshProUGUI GuideName;

		/// <summary>Called when the opponent was moved to a hex.</summary>
		public Action<BoardHex> Moved;

		/// <summary>Called when the character was drawn again (its animations may have changed).</summary>
		public Action Redrawn;

		/// <summary>The character's actor, or null while it has no body the stage can draw.</summary>
		public StageActor Character => character;

		/// <summary>The opponent's actor (the stage's first enemy), or null.</summary>
		public StageActor Opponent => Actors?.Of(Session?.Setup.Enemies.FirstOrDefault());

		/// <summary>The size guide's actor, or null while it is off.</summary>
		public StageActor Guide => guide;

		/// <summary>Why the character can't be drawn (a StageProblems code), or null.</summary>
		public string Problem { get; private set; }

		/// <summary>Whether a cast is playing.</summary>
		public bool Casting => stepping || casting != null && !casting.Done;

		private bool stepping;

		/// <summary>How long the character takes to walk a hex in before a cast worked out with it stepped in (WorkbenchSession.StepsIn), in seconds at the game's speed.</summary>
		public const float StepSeconds = 0.45f;

		/// <summary>The size guide's height on the stage, in its units (0 before it was measured).</summary>
		public float HeroHeight { get; private set; }

		/// <summary>The game unit standing as the size guide: a game hero, or an orc when the opponent is that hero.</summary>
		public string GuideUnit => Session.Opponent == WorkbenchSession.Gerald ? WorkbenchSession.Orc : WorkbenchSession.Gerald;

		/// <summary>Makes every actor again: the character, the stage setup's units (only the first enemy without Encounter), the size guide when on; frames them.</summary>
		public void Show()
		{
			Stage.StopAllCoroutines();
			Stage.Clear();
			Stage.ClearHighlights();
			character = null;
			guide = null;
			ally = null;
			Session.EnsurePreview();
			Session.TidyStage();
			Actors = new SetupActors(Stage, Session.Setup) { Only = u => !Session.Setup.IsCaster(u) && (Encounter || u == Session.Setup.Enemies.FirstOrDefault()) };
			AddCharacter();
			Actors.Sync();
			AddGuide();
			if (Editing != null)
			{
				Editing.Stage = Stage;
				Editing.Actors = Actors;
				Editing.Refresh();
			}
			Frame();
			RoomSoon();
			Redrawn?.Invoke();
		}

		/// <summary>Draws the stage setup again as it is now (after it was edited): units made, taken off, moved and turned, the size guide moved off a hex a unit took, framed again unless asked not to.</summary>
		public void Resync(bool frame = true)
		{
			if (Stage == null || Actors == null)
			{
				return;
			}
			Actors.Setup = Session.Setup;
			Actors.Adopt(Session.Setup.Caster, character);
			Actors.Sync();
			PlaceGuide();
			if (frame)
			{
				Frame();
			}
		}

		/// <summary>Draws the character again after its body or art changed (the preview read again first), its ring under it again; nothing without a stage (outside Play mode).</summary>
		public void RedrawCharacter()
		{
			if (Stage == null)
			{
				return;
			}
			Session.EnsurePreview();
			if (character != null)
			{
				string playing = character.Playing;
				character = Stage.Refresh(character);
				Actors?.Adopt(Actors.Setup.Caster, character);
				if (character != null && playing != null && playing != StageActor.Idle)
				{
					character.Play(playing);
				}
				Actors?.Face();
				TellBody();
			}
			if (character == null)
			{
				AddCharacter();
			}
			Editing?.Refresh();
			Frame();
			RoomSoon();
			Redrawn?.Invoke();
		}

		/// <summary>Puts the opponent on the stage again (after it was changed); nothing without a stage.</summary>
		public void RedrawOpponent()
		{
			if (Stage == null)
			{
				return;
			}
			Resync(false);
			if (guide != null && guide.Unit != GuideUnit)
			{
				Stage.Remove(guide);
				guide = null;
			}
			AddGuide();
			Frame();
			RoomSoon();
		}

		/// <summary>How much of a hex's width two standing figures on hexes next to each other may overlap by before the opponent starts further away (a weapon's tip over the other's edge isn't covering it).</summary>
		public const float RoomSlack = 0.12f;

		/// <summary>The room (hexes beyond the one next to it, at most WorkbenchSession.MostRoom) the character's opponent starts in so their standing figures don't cover each other, for figures reaching this far toward each other from their hexes' middles (the character's to its right, the opponent's to its left) and hexes this far apart across: 0 while they fit on hexes next to each other (up to RoomSlack of a hex over), else as many more hexes as clear them.</summary>
		public static int RoomFor(float characterReach, float opponentReach, float hexWidth)
		{
			if (hexWidth <= 0.0001f)
			{
				return 0;
			}
			float over = (characterReach + opponentReach) / hexWidth - 1f;
			if (over <= RoomSlack)
			{
				return 0;
			}
			return Mathf.Clamp(Mathf.CeilToInt(over - 0.0001f), 0, WorkbenchSession.MostRoom);
		}

		private Coroutine roomSoon;

		/// <summary>Looks, once the units have drawn their first frames (FramesBeforeReframe; their standing figures known), whether the character's body needs room for its opponent to start in (GiveRoom).</summary>
		private void RoomSoon()
		{
			if (!isActiveAndEnabled || Stage == null)
			{
				return;
			}
			if (roomSoon != null)
			{
				StopCoroutine(roomSoon);
			}
			roomSoon = StartCoroutine(RoomLater());
		}

		private IEnumerator RoomLater()
		{
			for (int i = 0; i < FramesBeforeReframe || Casting || i < 60 && !StandingKnown(); i++)
			{
				yield return null;
			}
			roomSoon = null;
			GiveRoom();
		}

		private bool StandingKnown()
		{
			StageActor opponent = Opponent;
			if (character == null || opponent == null)
			{
				return true;
			}
			character.Figure();
			opponent.Figure();
			return character.KnowsStanding && opponent.KnowsStanding;
		}

		/// <summary>Gives the character's body the room its standing figure needs beside its opponent's (RoomFor, measured on the stage; WorkbenchSession.GiveRoom): a stage still as it starts has the opponent moved there and is drawn again; true when it moved.</summary>
		public bool GiveRoom()
		{
			StageActor opponent = Opponent;
			if (Stage == null || Session == null || character == null || opponent == null || !StandingKnown())
			{
				return false;
			}
			Bounds mine = character.Figure();
			Bounds theirs = opponent.Figure();
			float across = Mathf.Abs(Stage.Center(new BoardHex(1, 0)).x - Stage.Center(new BoardHex(0, 0)).x);
			int room = RoomFor(mine.max.x - character.Spot.x, opponent.Spot.x - theirs.min.x, across);
			if (!Session.GiveRoom(room))
			{
				return false;
			}
			Resync(false);
			Frame(false);
			Editing?.Refresh();
			RoomGiven?.Invoke();
			return true;
		}

		/// <summary>Called when the opponent was moved to give the character's body room (GiveRoom).</summary>
		public Action RoomGiven;

		/// <summary>Shows or hides the size guide as the session says; nothing without a stage.</summary>
		public void RedrawGuide()
		{
			if (Stage == null)
			{
				return;
			}
			if (!Session.SizeGuide && guide != null)
			{
				Stage.Remove(guide);
				guide = null;
			}
			AddGuide();
			Frame();
		}

		/// <summary>Tells the session what the character's body can play in a fight and what it has (its moments and points: StageBodyFacts), as the stage drew it (its abilities' animations and needs are checked against it).</summary>
		private void TellBody()
		{
			if (character != null)
			{
				string art = Session.ArtSource;
				Session.TellBodyFacts(StageBodyFacts.Of(character, new AnimationDetailsEditing(Session).Editable, art != null && (System.IO.File.Exists(art) || System.IO.Directory.Exists(art)), Session.HasRoles));
				Session.TellBodyPlays(character.Animations.Where(a => a.kind != StageAnimationKinds.Missing).Select(a => a.name), character.Animations.Select(a => a.name));
			}
		}

		private void AddCharacter()
		{
			if (Stage.TryAdd(Session.StageUnit, Session.Setup.Caster.hex, false, out StageActor made, out string problem))
			{
				character = made;
				Actors?.Adopt(Actors.Setup.Caster, character);
				Problem = null;
				TellBody();
				if (Session.Source is ContentCharacterSource known && character.Rig != null && (Session.Draft.Body.Kind == BodyKind.Game || Session.Draft.Body.Kind == BodyKind.Repaint))
				{
					known.Tell(Session.Draft.Body.Model, Session.Draft.Body.MetaExo, character.Rig.animations.Select(a => a.name));
					Session.Recheck();
				}
			}
			else
			{
				Problem = problem;
			}
		}

		private void AddGuide()
		{
			if (!Session.SizeGuide || guide != null)
			{
				return;
			}
			BoardHex? hex = GuideHex();
			if (hex.HasValue && Stage.TryAdd(GuideUnit, hex.Value, false, out StageActor made, out string _))
			{
				guide = made;
				Ghost(guide);
			}
		}

		/// <summary>Where the size guide stands: the free hex (no unit, rock or helper on it) nearest two hexes behind the character.</summary>
		private BoardHex? GuideHex()
		{
			StageSetup setup = Actors?.Setup ?? Session.Setup;
			BoardHex behind = new BoardHex(Mathf.Max(0, setup.Caster.hex.column - 2), setup.Caster.hex.row);
			BoardHex? best = null;
			int bestDistance = int.MaxValue;
			for (int row = 0; row < RulesBoard.Height; row++)
			{
				for (int column = 0; column < RulesBoard.Width; column++)
				{
					BoardHex hex = new BoardHex(column, row);
					StageActor standing = Stage.ActorAt(hex);
					if (setup.WhyNotStand(null, hex) != null || standing != null && standing != guide || ally != null && ally.Hex == hex)
					{
						continue;
					}
					int distance = BoardHex.Distance(behind, hex);
					if (distance < bestDistance)
					{
						best = hex;
						bestDistance = distance;
					}
				}
			}
			return best;
		}

		/// <summary>Moves the size guide off a hex a unit or rock now takes (or back behind the character when it moved).</summary>
		private void PlaceGuide()
		{
			if (guide == null)
			{
				return;
			}
			BoardHex? hex = GuideHex();
			if (hex.HasValue && hex.Value != guide.Hex)
			{
				guide.MoveTo(hex.Value, Stage.Center(hex.Value));
			}
		}

		/// <summary>How opaque the size guide is drawn (see-through, so it reads as a measure, not a unit in the fight).</summary>
		public const float GhostAlpha = 0.4f;

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private MaterialPropertyBlock ghostBlock;

		/// <summary>Draws an actor see-through (its sprites' alpha, else its renderers' colour).</summary>
		private void Ghost(StageActor actor)
		{
			foreach (Renderer renderer in actor.GetComponentsInChildren<Renderer>())
			{
				if (renderer is SpriteRenderer sprite)
				{
					Color color = sprite.color;
					color.a = GhostAlpha;
					sprite.color = color;
					continue;
				}
				if (ghostBlock == null)
				{
					ghostBlock = new MaterialPropertyBlock();
				}
				renderer.GetPropertyBlock(ghostBlock);
				ghostBlock.SetColor(ColorId, new Color(1f, 1f, 1f, GhostAlpha));
				renderer.SetPropertyBlock(ghostBlock);
			}
		}

		/// <summary>How far under the units' hexes the workbench's stage shows, in hex heights (their hexes' lower edge and a little more, for the reach tints round their feet).</summary>
		public const float FrameBelow = 0.7f;

		/// <summary>How much of a unit's height the workbench's stage keeps clear over its head (the numbers float up there).</summary>
		public const float FrameHeadroom = 0.3f;

		/// <summary>Frames the stage: with Encounter on, every unit of the setup, the rocks, the size guide and a helped hero kept in sight at a hex HexPixels wide (the hexes grow with the window's scale; a larger picture at the same scale shows more of the board; EncounterFrame), the board filling the picture (its fill: no empty band above or below it, units counted by their figures), the strips the controls lie over kept clear of units, the camera kept still while they all stay in sight; else close round the character, its opponent, the size guide and a helped hero (a hex either side, only the rows they stand on), so the units show as large as the picture allows.</summary>
		public void Frame()
		{
			Frame(true);
		}

		/// <summary>Frames the stage as Frame does; with keep false a frame kept from before isn't given back (after the program itself moved a unit, as GiveRoom does at the start, so the stage frames them anew rather than staying where it was).</summary>
		public void Frame(bool keep)
		{
			if (Stage == null)
			{
				return;
			}
			StageSetup setup = Actors?.Setup ?? Session.Setup;
			List<BoardHex> around = setup.Units.Select(u => u.hex).ToList();
			if (guide != null)
			{
				around.Add(guide.Hex);
			}
			if (ally != null)
			{
				around.Add(ally.Hex);
			}
			if (Encounter && Editing != null)
			{
				around.AddRange(setup.Rocks);
				Stage.FrameEncounter(around, Editing.HexPixels, Editing.TopPixels, Editing.BottomPixels, keep, true);
				framedHeight = character != null ? character.Drawn().size.y : 0f;
				return;
			}
			int left = Mathf.Max(0, around.Min(h => h.column) - 1);
			int right = Mathf.Min(RulesBoard.Width - 1, around.Max(h => h.column) + 1);
			int top = around.Min(h => h.row);
			int bottom = around.Max(h => h.row);
			List<BoardHex> hexes = new List<BoardHex>();
			for (int column = left; column <= right; column++)
			{
				for (int row = top; row <= bottom; row++)
				{
					hexes.Add(new BoardHex(column, row));
				}
			}
			Stage.FrameHexes(hexes, 0.02f, FrameBelow, FrameHeadroom);
			framedHeight = character != null ? character.Drawn().size.y : 0f;
		}

		/// <summary>How many frames after units were added the stage frames them again (by then they have drawn their first frames, so their figures have their real size: framed at once, a new unit can count larger than it is and leave a band of nothing over the board).</summary>
		public const int FramesBeforeReframe = 3;

		private Coroutine framingSoon;

		/// <summary>Frames the units again FramesBeforeReframe frames from now (after units were added).</summary>
		public void FrameSoon()
		{
			if (!isActiveAndEnabled || Stage == null)
			{
				return;
			}
			if (framingSoon != null)
			{
				StopCoroutine(framingSoon);
			}
			framingSoon = StartCoroutine(FramedSoon());
		}

		private IEnumerator FramedSoon()
		{
			for (int i = 0; i < FramesBeforeReframe; i++)
			{
				yield return null;
			}
			framingSoon = null;
			if (!Casting)
			{
				Frame();
			}
		}

		/// <summary>Puts a game hero on the hex beside the character, on its side, for an ability that helps to be aimed at when the stage has no ally (taken away again by RemoveAlly).</summary>
		public void AddAlly()
		{
			RemoveAlly();
			BoardHex hex = Session.HelperHex;
			if (guide != null && guide.Hex == hex)
			{
				Stage.Remove(guide);
				guide = null;
			}
			if (Stage.ActorAt(hex) == null && Stage.TryAdd(WorkbenchSession.Gerald, hex, false, out StageActor made, out string _))
			{
				ally = made;
			}
			AddGuide();
		}

		/// <summary>Takes the hero put beside the character away.</summary>
		public void RemoveAlly()
		{
			if (ally != null)
			{
				Stage.Remove(ally);
				ally = null;
			}
		}

		private StageActor ally;

		/// <summary>Plays one of the character's animations by the fight's name, aimed at the nearest unit of the other side on the stage (the one it faces), so an attack made in versions by angle plays the one a cast at that unit would; how it went (StagePlay), or null without a character.</summary>
		public StagePlay PlayAnimation(string name, string label)
		{
			if (character == null || Casting)
			{
				return null;
			}
			if (AfterCast)
			{
				StandUp();
			}
			SetupUnit foe = Actors?.Setup != null ? Actors.Setup.NearestFoe(Actors.Setup.Caster) : null;
			StageActor aimedAt = foe != null ? Actors.Of(foe) : null;
			StagePlay play = character.Play(name, aimedAt != null && aimedAt != character ? aimedAt.Spot : (Vector2?)null);
			playingLabel = play.how == StagePlays.Missing ? null : label;
			return play;
		}

		/// <summary>Plays a cast's record on the stage (the units stood up first), calling done with it when it is over; a cast already playing is cut short. A cast worked out with the character stepped in (its record's caster on another, free hex: WorkbenchSession.StepsIn) has it walk there first, as a fight's move and attack would; it stands back where the setup puts it afterwards with everyone (StandUp).</summary>
		public void Play(CastRecord record, Action<StageCast> done)
		{
			Stage.StopAllCoroutines();
			Stage.StandAll();
			leftOver = false;
			Resync(false);
			if (awaiting != null)
			{
				StopCoroutine(awaiting);
			}
			stepping = false;
			playingLabel = null;
			UnitRecord caster = record.Caster;
			if (character != null && caster != null && caster.hex != character.Hex && Stage.ActorAt(caster.hex) == null && RulesBoard.Contains(caster.hex))
			{
				stepping = true;
				casting = null;
				awaiting = StartCoroutine(StepThenPlay(record, caster.hex, done));
				return;
			}
			casting = Stage.Play(record);
			awaiting = StartCoroutine(Await(casting, done));
		}

		private IEnumerator StepThenPlay(CastRecord record, BoardHex hex, Action<StageCast> done)
		{
			float seconds = StepSeconds * Mathf.Max(1, BoardHex.Distance(character.Hex, hex)) / Mathf.Max(0.05f, Stage.CastSpeed);
			character.FaceToward(Stage.Center(hex));
			character.Play("Walk");
			Stage.Slide(character, hex, seconds);
			float until = Time.time + seconds;
			while (Time.time < until)
			{
				yield return null;
			}
			stepping = false;
			if (character != null)
			{
				character.Play(StageActor.Idle);
			}
			casting = Stage.Play(record);
			awaiting = StartCoroutine(Await(casting, done));
		}

		private Coroutine awaiting;

		/// <summary>Cuts a cast playing short (before the stage is edited), everyone standing again where the setup puts them.</summary>
		public void StopCast()
		{
			if (Stage == null)
			{
				return;
			}
			Stage.StopAllCoroutines();
			if (awaiting != null)
			{
				StopCoroutine(awaiting);
				awaiting = null;
			}
			casting = null;
			stepping = false;
			leftOver = false;
			Stage.StandAll();
			RemoveAlly();
			Resync(false);
		}

		private IEnumerator Await(StageCast cast, Action<StageCast> done)
		{
			while (!cast.Done)
			{
				yield return null;
			}
			if (casting == cast)
			{
				casting = null;
			}
			leftOver = true;
			done?.Invoke(cast);
			float until = Time.unscaledTime + HoldAfterCast;
			while (Time.unscaledTime < until)
			{
				if (casting != null)
				{
					yield break;
				}
				yield return null;
			}
			if (casting == null)
			{
				StandUp();
			}
		}

		/// <summary>How long what a cast left on the stage (where units were pushed, the fallen, their health bars) stays once it is over, in seconds, before everyone stands where the setup puts them again.</summary>
		public const float HoldAfterCast = 2.5f;

		private bool leftOver;

		/// <summary>Whether what the last cast left on the stage still shows (where units were pushed, the fallen, their health bars).</summary>
		public bool AfterCast => leftOver && !Casting;

		/// <summary>Stands everyone up where the setup puts them after a cast (their health bars and the cast's looks taken away, each ringed in its side's colour again); nothing while a cast plays.</summary>
		public void StandUp()
		{
			if (Stage == null || Casting)
			{
				return;
			}
			leftOver = false;
			Stage.StandAll();
			Resync(false);
			Editing?.Refresh();
		}

		/// <summary>Tints an ability's reach and area from a record aimed only, leaving it until something else is tinted (nothing while the stage isn't made).</summary>
		public void ShowReach(CastRecord aim)
		{
			tintToken++;
			Stage?.Highlight(aim);
		}

		/// <summary>Takes every tint away.</summary>
		public void ClearReach()
		{
			tintToken++;
			Stage?.ClearHighlights();
		}

		/// <summary>Tints the hexes within some steps of the character for a moment (its walk or strike reach).</summary>
		public void TintReach(int steps)
		{
			if (Casting)
			{
				return;
			}
			BoardHex at = Session.Setup.Caster.hex;
			HexCoord from = Stage.Board.HexGrid.OffsetToCube(new OffsetCoord(at.column, at.row));
			List<BoardHex> within = new List<BoardHex>();
			for (int row = 0; row < RulesBoard.Height; row++)
			{
				for (int column = 0; column < RulesBoard.Width; column++)
				{
					int distance = HexCoord.Distance(from, Stage.Board.HexGrid.OffsetToCube(new OffsetCoord(column, row)));
					if (distance > 0 && distance <= steps)
					{
						within.Add(new BoardHex(column, row));
					}
				}
			}
			int token = ++tintToken;
			Stage.Highlight(within, null, null, false, at);
			StartCoroutine(Untint(token));
		}

		private IEnumerator Untint(int token)
		{
			yield return new WaitForSeconds(TintSeconds);
			if (token == tintToken && !Casting)
			{
				Stage.ClearHighlights();
			}
		}

		/// <summary>Floats a word or number up from over the character (or the opponent).</summary>
		public void Float(bool overOpponent, string text, Color color)
		{
			if (AfterCast)
			{
				StandUp();
			}
			StageActor over = overOpponent ? Opponent : character;
			if (over != null && !Casting)
			{
				Stage.Float(over, text, color);
			}
		}

		/// <summary>The character's height on the stage over the size guide's (1: as tall as a game hero), or 0 when either isn't measured.</summary>
		public float SizeOfHero()
		{
			if (character == null || HeroHeight <= 0f)
			{
				return 0f;
			}
			return character.Drawn().size.y / HeroHeight;
		}

		/// <summary>Measures a game hero's height on the stage once (the size guide's, or a hero put on a far hex for a frame).</summary>
		public IEnumerator MeasureHero()
		{
			if (HeroHeight > 0f)
			{
				yield break;
			}
			BoardHex far = Session.Setup.NearestFree(new BoardHex(RulesBoard.Width - 1, 0)) ?? new BoardHex(RulesBoard.Width - 1, 0);
			StageActor measured = guide != null && guide.Unit == WorkbenchSession.Gerald ? guide : null;
			bool made = false;
			if (measured == null && Stage.ActorAt(far) == null && Stage.TryAdd(WorkbenchSession.Gerald, far, false, out StageActor hero, out string _))
			{
				measured = hero;
				made = true;
			}
			yield return null;
			if (measured != null)
			{
				HeroHeight = measured.Drawn().size.y;
				if (made)
				{
					Stage.Remove(measured);
				}
			}
		}

		/// <summary>Without Encounter (the animation details), a hex click moves the opponent there (not onto the character or the guide); with it, the stage's editing takes the clicks.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (Stage == null || Casting || Encounter)
			{
				return;
			}
			Vector2? viewport = StudioStage.ViewportPoint(Picture.rectTransform, eventData.position, eventData.pressEventCamera);
			if (!viewport.HasValue)
			{
				return;
			}
			StagePick pick = Stage.Pick(viewport.Value);
			if (!pick.onBoard || Opponent == null || pick.hex == Session.Setup.Caster.hex || (guide != null && pick.hex == guide.Hex))
			{
				return;
			}
			MoveOpponent(pick.hex);
		}

		/// <summary>Moves the opponent (the stage's first enemy) to a hex, everyone turned as in a fight; false when it can't stand there.</summary>
		public bool MoveOpponent(BoardHex hex)
		{
			SetupUnit first = Session.Setup.Enemies.FirstOrDefault();
			if (first == null || Stage == null)
			{
				return false;
			}
			if (Encounter && Editing != null)
			{
				return Editing.DragTo(first, hex) == null;
			}
			if (Session.Setup.Move(first, hex) != null)
			{
				return false;
			}
			Session.SaveStage();
			Resync();
			Moved?.Invoke(hex);
			return true;
		}

		private float framedHeight;

		/// <summary>How much the character's drawn height may change while it stands before the stage frames it again (its own art read anew, or sized), as a share of what was framed.</summary>
		public const float ReframeShare = 0.2f;

		/// <summary>Frames the units again when the character standing is drawn much taller or shorter than when it was framed (its art's frames read after it was put on the stage, or a new size).</summary>
		private void Reframe()
		{
			if (Stage == null || character == null || Casting || (character.Playing != null && character.Playing != StageActor.Idle))
			{
				return;
			}
			float height = character.Drawn().size.y;
			if (height > 0.01f && Mathf.Abs(height - framedHeight) > Mathf.Max(framedHeight, 0.01f) * ReframeShare)
			{
				Frame();
			}
		}

		private void Update()
		{
			Session?.Poll();
			Reframe();
			if (Chip != null)
			{
				string text = Casting || Session?.Picked != null ? null : character == null ? null : character.Playing == StageActor.Idle || character.Playing == null ? StudioText.Get("workbench.stage.playing_loop", ("animation", WorkbenchAnimations.Label(StageActor.Idle))) : playingLabel == null ? null : character.Loops(character.Playing) ? StudioText.Get("workbench.stage.playing_loop", ("animation", playingLabel)) : StudioText.Get("workbench.stage.playing", ("animation", playingLabel));
				if (text != null && Chip.text != text)
				{
					Chip.text = text;
				}
				Chip.transform.parent.gameObject.SetActive(text != null);
			}
			if (guide != null)
			{
				Ghost(guide);
			}
			if (GuideName != null)
			{
				bool shown = guide != null && Stage != null;
				GuideName.transform.parent.gameObject.SetActive(shown);
				if (shown)
				{
					Bounds drawn = guide.Drawn();
					Vector2 head = Stage.ViewportOf(new Vector2(guide.Spot.x, drawn.max.y));
					Rect rect = Picture.rectTransform.rect;
					RectTransform label = (RectTransform)GuideName.transform.parent;
					label.pivot = new Vector2(0.5f, 0f);
					Vector2 size = label.rect.size;
					float x = Mathf.Clamp(rect.xMin + head.x * rect.width, rect.xMin + size.x / 2f + 4f, Mathf.Max(rect.xMin + size.x / 2f + 4f, rect.xMax - size.x / 2f - 4f));
					float y = Mathf.Clamp(rect.yMin + head.y * rect.height + 2f, rect.yMin + 4f, Mathf.Max(rect.yMin + 4f, rect.yMax - size.y - 4f));
					label.anchoredPosition = new Vector2(x, y);
				}
			}
		}

		/// <summary>The most pixels the stage's texture gets across its longer side (a bigger picture is drawn at this size and scaled up).</summary>
		public const int MostPixels = 2048;

		private void LateUpdate()
		{
			FitTexture();
		}

		/// <summary>Keeps the stage's texture the picture's own size in the window's pixels (at most MostPixels across), framing the units again when it changes, so the stage fills its panel at any shape and stays sharp; true when it changed.</summary>
		public bool FitTexture()
		{
			if (Stage == null || Picture == null || Stage.Texture == null)
			{
				return false;
			}
			Vector2 size = Picture.rectTransform.rect.size * (Picture.canvas != null ? Picture.canvas.scaleFactor : 1f);
			if (size.x < 16f || size.y < 16f)
			{
				return false;
			}
			float shrink = Mathf.Min(1f, MostPixels / Mathf.Max(size.x, size.y));
			int width = Mathf.RoundToInt(size.x * shrink);
			int height = Mathf.RoundToInt(size.y * shrink);
			if (Mathf.Abs(Stage.Texture.width - width) <= 1 && Mathf.Abs(Stage.Texture.height - height) <= 1)
			{
				return false;
			}
			Stage.Resize(width, height);
			Picture.texture = Stage.Texture;
			Frame();
			return true;
		}

		private void OnDestroy()
		{
			WorkbenchStage.Hide(this);
		}
	}
}
