using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The screen's live stage: the content of the mod's folder with the ability being made as an unsaved file (read again on every change, only its abilities), the little fight (AbilityBoard, set up like a fight's start) drawn on a StudioStage (only in Play mode: the views need the player loop; its units by SetupActors), framed as an encounter, the ability aimed (its reach and area tinted from the Rules module's aim) and cast for real, and a cast played back with what the stage's own playback doesn't show floated too (healing, statuses).</summary>
	public sealed class AbilityLiveStage
	{
		/// <summary>The stage texture's width, in pixels.</summary>
		public const int Width = 1200;

		/// <summary>The stage texture's height, in pixels (wide, as the space beside the readout is; the picture fills its frame and is cut to it).</summary>
		public const int Height = 640;

		/// <summary>The colour healing floats in.</summary>
		public static readonly Color HealColor = new Color(0.45f, 0.95f, 0.5f);

		/// <summary>The colour a status floats in.</summary>
		public static readonly Color StatusColor = new Color(1f, 0.85f, 0.35f);

		/// <summary>A hex's width on the stage's texture, in its pixels (the screen sets it from its canvas: EncounterStageView.HexPixels).</summary>
		public float HexPixels = EncounterStageView.HexAtReference;

		/// <summary>How much of the texture's top is kept clear of units (the controls over it), in its pixels.</summary>
		public float TopPixels;

		/// <summary>How much of the texture's bottom is kept clear of units, in its pixels.</summary>
		public float BottomPixels;

		private string editFile;

		private readonly Dictionary<string, string> casterEdits = new Dictionary<string, string>(StringComparer.Ordinal);

		private AbilityLiveStage(StudioContent content)
		{
			Content = content;
		}

		/// <summary>The content the ability is read and cast from.</summary>
		public StudioContent Content { get; }

		/// <summary>The stage drawing the fight, or null outside Play mode.</summary>
		public StudioStage Stage { get; private set; }

		/// <summary>The fight the ability is tried in.</summary>
		public AbilityBoard Board { get; private set; }

		/// <summary>The board's units drawn on the stage, or null outside Play mode.</summary>
		public SetupActors Actors { get; private set; }

		/// <summary>The cast playing now, or null.</summary>
		public StageCast Playing { get; private set; }

		/// <summary>The last aim, whose tints come back after a cast is played.</summary>
		public CastRecord LastAim { get; private set; }

		/// <summary>The content of a mod's folder (its mods root read over the game's) with an unsaved ability file (null: none) and the caster's own unsaved files (null: none; a workbench character's preview unit, kept through every reload).</summary>
		public static AbilityLiveStage Load(string modRoot, (string file, string text)? edit, IReadOnlyDictionary<string, string> casterFiles = null)
		{
			string root = Path.GetDirectoryName(Path.GetFullPath(modRoot));
			Dictionary<string, string> own = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, string> file in casterFiles ?? new Dictionary<string, string>())
			{
				own[file.Key] = file.Value;
			}
			Dictionary<string, string> edits = new Dictionary<string, string>(own, StringComparer.Ordinal);
			if (edit.HasValue)
			{
				edits[edit.Value.file] = edit.Value.text;
			}
			AbilityLiveStage live = new AbilityLiveStage(StudioContent.Load(root, edits));
			foreach (KeyValuePair<string, string> file in own)
			{
				live.casterEdits[file.Key] = file.Value;
			}
			live.editFile = edit?.file;
			return live;
		}

		/// <summary>The caster the content has for an id (Gerald when it has none, or none is given), with its name and stats.</summary>
		public AbilityCaster CasterFor(string unitId)
		{
			return AbilityCaster.Of(Content, unitId) ?? AbilityCaster.Of(Content, AbilityCaster.Gerald);
		}

		/// <summary>Sets the fight up for a caster: the orcs' and the ally's names as the game writes them, the ally the first game hero that isn't the caster.</summary>
		public AbilityBoard MakeBoard(AbilityCaster caster)
		{
			ContentCatalogue catalogue = Content.Catalogue;
			CatalogueUnit orc = catalogue.Unit(AbilityBoard.Orc);
			CatalogueUnit ally = catalogue.Heroes.FirstOrDefault(h => h.id != caster.UnitId && h.mod == null);
			Board = new AbilityBoard(caster.UnitId, caster.Name, orc != null ? catalogue.Text(orc.nameKey) : null, ally?.id, ally != null ? catalogue.Text(ally.nameKey) : null)
			{
				GameName = UnitName
			};
			return Board;
		}

		/// <summary>A unit's name as the game or its mod writes it, in the stage's content (its id when it has none).</summary>
		public string UnitName(string unitId)
		{
			CatalogueUnit unit = Content.Catalogue.Unit(unitId);
			string name = unit != null ? Content.Catalogue.Text(unit.nameKey) : null;
			return string.IsNullOrEmpty(name) ? unitId : name;
		}

		/// <summary>Draws the fight on a stage of its own (Play mode only; nothing counts as playing on it yet); the caster's body's animations given to it.</summary>
		public void Show(AbilityCaster caster)
		{
			if (!Application.isPlaying || Board == null)
			{
				return;
			}
			Playing = null;
			Stage = StudioStage.Create(Content, Width, Height);
			Actors = new SetupActors(Stage, Board.Setup);
			Sync();
			KnowAnimations(caster);
			Frame();
		}

		/// <summary>Tells a caster the animations its body plays and what it has (StageBodyFacts: its own art's points and timing changeable for a mod's flipbook or rig), once the stage has drawn it in the caster's place (nothing without a stage, or before it is drawn): its view's, and a mod body's own by their names (StageActor.BodyOwn: the game gives the view those an ability asks for, so a flipbook's own CombatPunch03 plays though Gerald's view has none).</summary>
		public void KnowAnimations(AbilityCaster caster)
		{
			StageActor drawn = Actors?.Of(Board?.Setup.Caster);
			if (caster != null && drawn != null && drawn.Unit == caster.UnitId)
			{
				caster.Animations = drawn.Animations.Where(a => a.kind != StageAnimationKinds.Missing).Select(a => a.name).Concat(drawn.BodyOwn).Distinct(StringComparer.Ordinal).ToList();
				caster.Body = StageBodyFacts.Of(drawn, drawn.Body == UnitBodies.ModFlipbook || drawn.Body == UnitBodies.ModRig, false, false);
			}
		}

		/// <summary>Has another caster try the ability (the Tried by picker): a board of its own (MakeBoard) taking over the units where they stand, its caster in the old one's place, the aim and the ally kept (AbilityBoard.TakeOver); with a stage, its body drawn there (Sync), its animations told to it and the stage framed again.</summary>
		public void UseCaster(AbilityCaster caster, AbilityDraft draft)
		{
			AbilityBoard before = Board;
			MakeBoard(caster);
			Board.TakeOver(before, draft);
			if (Stage == null || Actors == null)
			{
				return;
			}
			Sync();
			KnowAnimations(caster);
			Frame(false);
		}

		/// <summary>Uses another caster's own unsaved files (a workbench character's stand-in unit; none: those read with the content kept), read with the next Update and kept through every reload after; whether they changed.</summary>
		public bool UseCasterFiles(IReadOnlyDictionary<string, string> files)
		{
			if (files == null)
			{
				return false;
			}
			bool changed = files.Count != casterEdits.Count || files.Any(f => !casterEdits.TryGetValue(f.Key, out string text) || text != f.Value);
			if (!changed)
			{
				return false;
			}
			pendingChanges.AddRange(casterEdits.Keys.Concat(files.Keys).Distinct());
			casterEdits.Clear();
			foreach (KeyValuePair<string, string> file in files)
			{
				casterEdits[file.Key] = file.Value;
			}
			return true;
		}

		/// <summary>Whether the stage is framed as an encounter (the ability screen, whose picture is the texture's own size), not inside the board on the units (the library's small stage).</summary>
		public bool EncounterFramed;

		/// <summary>Frames the stage: as an encounter on every unit and rock of the board and the hexes the last aim tints as its area (EncounterFrame at HexPixels, the strips kept clear, the camera kept still while they stay in sight) when EncounterFramed, else inside the board on the units. A unit not drawn yet (made this frame) counts by the standing figure the stage kept for its unit, else as a unit's square, so the stage is framed again once they have all drawn (FrameOnceDrawn).</summary>
		public void Frame(bool keep = true)
		{
			if (Stage == null)
			{
				return;
			}
			FramedHex = HexPixels;
			FramedTop = TopPixels;
			FramedBottom = BottomPixels;
			againKeep = keep;
			againFrom = Stage.Actors.Any(a => !a.HasDrawn) ? Time.frameCount : -1;
			if (!EncounterFramed)
			{
				Stage.FrameInsideBoard(Board.Setup.Units.Select(u => u.hex));
				return;
			}
			Stage.FrameEncounter(Board.Setup.Units.Select(u => u.hex).Concat(Board.Setup.Rocks).Concat(Tinted()), HexPixels, TopPixels, BottomPixels, keep, true);
		}

		/// <summary>The hexes the last aim tints as what the ability hits or helps (its area, and the hex aimed at), which the frame keeps in sight with the units; none when it can't reach.</summary>
		private IEnumerable<BoardHex> Tinted()
		{
			CastRecord aim = LastAim;
			if (aim == null || !(aim.answer == CastAnswers.Aimed || aim.answer == CastAnswers.Done))
			{
				return Enumerable.Empty<BoardHex>();
			}
			List<BoardHex> hexes = new List<BoardHex>(aim.area ?? new List<BoardHex>());
			if (Board?.AtHex == true)
			{
				hexes.Add(Board.Aimed);
			}
			return hexes;
		}

		/// <summary>The hex width the stage was last framed at, in the texture's pixels.</summary>
		public float FramedHex { get; private set; } = -1f;

		/// <summary>The strip kept clear at the top when the stage was last framed, in the texture's pixels.</summary>
		public float FramedTop { get; private set; } = -1f;

		/// <summary>The strip kept clear at the bottom when the stage was last framed, in the texture's pixels.</summary>
		public float FramedBottom { get; private set; } = -1f;

		private int againFrom = -1;

		/// <summary>Whether the stage waits to be framed again once its units have drawn (FrameOnceDrawn).</summary>
		public bool FramePending => againFrom >= 0;

		private bool againKeep;

		/// <summary>The most frames the stage waits for its units' first pictures before it is framed again anyway (a unit whose body never draws).</summary>
		public const int DrawnWait = 30;

		/// <summary>Frames the stage again (as it was last framed: kept or afresh) once every unit that hadn't drawn when it was framed has drawn its first picture, so a unit made again counts as it stands (StageActor.Figure); true when it did.</summary>
		public bool FrameOnceDrawn()
		{
			if (againFrom < 0 || Stage == null)
			{
				return false;
			}
			if (Time.frameCount - againFrom < DrawnWait && Stage.Actors.Any(a => !a.HasDrawn))
			{
				return false;
			}
			Frame(againKeep);
			againFrom = -1;
			return true;
		}

		/// <summary>Draws the board's units as they are set up now (SetupActors.Sync), each with its health bar (RestBars).</summary>
		public void Sync()
		{
			if (Stage == null || Actors == null)
			{
				return;
			}
			Actors.Setup = Board.Setup;
			Actors.Sync();
			RestBars();
		}

		/// <summary>Whether every unit on the stage shows its health bar while no cast plays, as the ability screen's stage does (so neither a refusal, a cast cut short nor an ability opened without playing leaves a board without health); else bars show only from a cast on (the library's small stage).</summary>
		public bool BarsAtRest;

		/// <summary>The health a unit's bar shows at rest, from 0 to 1: as the fight starts (full; the caster's side hurt by AbilityBoard.HurtForHealing for a healing ability, as the cast starts it).</summary>
		public float RestingHealth(SetupUnit unit)
		{
			return unit != null && unit.ally && Board != null && Board.SideHurt ? 1f - AbilityBoard.HurtForHealing : 1f;
		}

		private readonly HashSet<StageBar> resting = new HashSet<StageBar>();

		/// <summary>With BarsAtRest, gives each unit standing on the stage without a bar its bar at rest (RestingHealth; a unit made again after the content was read again, a unit added), and keeps the bars at rest at that health when it changes (an ability that came to heal); the bars a cast left (its units' health after it) stay as they are; nothing while a cast plays. Cheap enough for every frame (the ability screen calls it so): a bar follows its unit by itself (StageBar).</summary>
		public void RestBars()
		{
			if (!BarsAtRest || Stage == null || Actors == null || Board == null || Playing != null)
			{
				return;
			}
			resting.RemoveWhere(b => b == null);
			foreach (SetupUnit unit in Board.Setup.Units)
			{
				StageActor actor = Actors.Of(unit);
				if (actor == null)
				{
					continue;
				}
				float health = RestingHealth(unit);
				if (!Stage.Bars.TryGetValue(actor, out StageBar bar) || bar == null)
				{
					bar = Stage.BarOf(actor);
					resting.Add(bar);
					bar.Set(health, true);
				}
				else if (resting.Contains(bar) && !Mathf.Approximately(bar.Fraction, health))
				{
					bar.Set(health, true);
				}
			}
		}

		/// <summary>Stands everyone up where the board puts them (StudioStage.StandAll: the bars and looks a cast left taken away), each unit's bar at rest given back (RestBars).</summary>
		public void Rest()
		{
			if (Stage == null)
			{
				return;
			}
			Stage.StandAll();
			RestBars();
		}

		/// <summary>Cuts a cast playing short (before the stage is edited): everyone standing where the board puts them, their bars at rest (Sync), its floating numbers gone, the aim's tints back.</summary>
		public void StopPlaying()
		{
			if (Stage == null)
			{
				return;
			}
			Playing?.TakeSummonsAway();
			Stage.StopAllCoroutines();
			Stage.StandAll();
			Stage.ClearNumbers();
			Playing = null;
			Sync();
			Tint(LastAim);
		}

		/// <summary>Before the ability is read again (a change, another ability opened): a cast still playing cut short (StopPlaying), else everyone standing; either way the numbers still floating taken away, so none of an old cast floats over the next.</summary>
		public void CutShort()
		{
			if (Stage == null)
			{
				return;
			}
			if (Playing != null)
			{
				StopPlaying();
				return;
			}
			Rest();
			Stage.ClearNumbers();
		}

		private readonly List<string> pendingChanges = new List<string>();

		/// <summary>Notes files of the mod that changed on disk (its C# saved), read again with the next Update: one read for both.</summary>
		public void Changed(IEnumerable<string> files)
		{
			pendingChanges.AddRange(files ?? Enumerable.Empty<string>());
		}

		/// <summary>Reads the unsaved ability file again (its old file too, when the ability moved to another, and the files noted as changed: Changed).</summary>
		public void Update((string file, string text) edit)
		{
			List<string> changed = new List<string> { edit.file };
			if (editFile != null && editFile != edit.file)
			{
				changed.Add(editFile);
			}
			changed.AddRange(pendingChanges);
			pendingChanges.Clear();
			editFile = edit.file;
			Dictionary<string, string> edits = new Dictionary<string, string>(casterEdits, StringComparer.Ordinal) { [edit.file] = edit.text };
			Content.Reload(changed, edits);
		}

		/// <summary>Aims the ability as the board stands (nothing cast) and tints the stage with its reach, area and target, the stage framed again (kept as it is while all stays in sight) so the area it tints is in sight with the units.</summary>
		public CastRecord Aim(string abilityId)
		{
			CastRecord aim = RulesCaster.Cast(Content, Board.Request(abilityId, true));
			LastAim = aim;
			if (Playing == null)
			{
				Tint(aim);
			}
			if (Stage != null && EncounterFramed && FramedHex > 0f)
			{
				Frame();
			}
			return aim;
		}

		/// <summary>Tints the stage with an aim's reach, area and target, and the caster's hex.</summary>
		private void Tint(CastRecord aim)
		{
			if (Stage != null && aim != null)
			{
				bool reaches = aim.answer == CastAnswers.Aimed || aim.answer == CastAnswers.Done;
				Stage.Highlight(aim.range, reaches ? aim.area : null, reaches ? Board.Aimed : (BoardHex?)null, aim.positive, Board.CasterAt, reaches ? (BoardHex?)null : Board.Aimed);
			}
		}

		/// <summary>Casts the ability for real as the board stands.</summary>
		public CastRecord Cast(string abilityId)
		{
			return RulesCaster.Cast(Content, Board.Request(abilityId));
		}

		/// <summary>Plays a cast on the stage (everyone standing first), healing and statuses floated at their times; done is called when it is over (at once without a stage); held at until (seconds after the ability was used) when given, as Step holds it (StageCast.Until).</summary>
		public IEnumerator Play(CastRecord record, Action done, float until = -1f)
		{
			if (Stage == null)
			{
				done?.Invoke();
				yield break;
			}
			Stage.StandAll();
			Sync();
			StageCast cast = Stage.Play(record, until);
			Playing = cast;
			float started = Time.time;
			List<(float at, BoardHex hex, string text, Color color)> extras = Extras(record, StatusNamed);
			int next = 0;
			FollowState follow = new FollowState { Home = Stage.Framed, Set = Stage.Framed };
			while (!cast.Done || next < extras.Count)
			{
				Follow(follow);
				while (next < extras.Count && (cast.Held ? (cast.Done ? float.MaxValue : cast.Elapsed) : (Time.time - started) * Mathf.Max(0.05f, Stage.CastSpeed)) >= extras[next].at)
				{
					StageActor actor = Actors?.Of(Board.Setup.At(extras[next].hex));
					if (actor != null)
					{
						Stage.Float(actor, extras[next].text, extras[next].color);
					}
					next++;
				}
				yield return null;
			}
			while (Stage != null && Stage.Framed != follow.Home)
			{
				Follow(follow);
				yield return null;
			}
			Playing = null;
			Tint(LastAim);
			done?.Invoke();
		}

		/// <summary>The most the frame grows while following a projectile, as a share of its own size.</summary>
		public const float FollowMost = 1.6f;

		/// <summary>How fast the camera follows, in frame heights a second.</summary>
		public const float FollowSpeed = 2.5f;

		/// <summary>How far over its middle a projectile is kept in sight, in units of the drawing's plane (a big picture's whole height isn't).</summary>
		public const float FollowAbove = 0.45f;

		/// <summary>Where the camera following a cast is: the frame it comes back to (its home) and the frame it set last.</summary>
		private sealed class FollowState
		{
			public Rect Home;

			public Rect Set;
		}

		/// <summary>Follows a projectile flying above what the stage shows (a high lob over a long throw): the frame (home, as framed before the cast) moved up as far as keeps it in sight under the strip kept clear at the top while every unit stays in sight over the strip at the bottom, then grown round its bottom for the rest (at most FollowMost of its size), eased there and back home once it has landed. A frame it didn't set itself (the stage framed again meanwhile: laid out again, another ability opened, its units drawn) becomes home.</summary>
		private void Follow(FollowState follow)
		{
			if (Stage == null)
			{
				return;
			}
			Rect now = Stage.Framed;
			if (now != follow.Set)
			{
				follow.Home = now;
				follow.Set = now;
			}
			Rect home = follow.Home;
			float textureHeight = Mathf.Max(1f, Stage.Texture.height);
			float topShare = Mathf.Clamp01(TopPixels / textureHeight);
			float bottomShare = Mathf.Clamp01(BottomPixels / textureHeight);
			float top = float.MinValue;
			foreach (StageShot shot in Stage.GetComponentsInChildren<StageShot>())
			{
				foreach (SpriteRenderer sprite in shot.GetComponentsInChildren<SpriteRenderer>())
				{
					if (sprite.enabled && sprite.sprite != null)
					{
						top = Mathf.Max(top, Mathf.Min(sprite.bounds.max.y, sprite.bounds.center.y + FollowAbove));
					}
				}
			}
			Rect wanted = home;
			float need = top == float.MinValue ? 0f : top - (home.yMax - home.height * topShare);
			if (need > 0f)
			{
				float lowest = Stage.Actors.Count == 0 ? home.yMin : Stage.Actors.Min(a => a.Spot.y - StageActor.FigureBelow * 0.5f);
				float lift = Mathf.Clamp(need, 0f, Mathf.Max(0f, lowest - (home.yMin + home.height * bottomShare)));
				float bottom = home.yMin + lift;
				float height = Mathf.Clamp((top - bottom) / Mathf.Max(0.3f, 1f - topShare), home.height, home.height * FollowMost);
				float width = height * home.width / Mathf.Max(0.001f, home.height);
				wanted = new Rect(home.center.x - width / 2f, bottom, width, height);
			}
			float step = home.height * FollowSpeed * Mathf.Max(0.001f, Time.deltaTime);
			float nextBottom = Mathf.MoveTowards(now.yMin, wanted.yMin, step);
			float nextHeight = Mathf.MoveTowards(now.height, wanted.height, step);
			if (Mathf.Abs(nextBottom - now.yMin) > 0.0001f || Mathf.Abs(nextHeight - now.height) > 0.0001f)
			{
				bool homeAgain = Mathf.Abs(nextBottom - home.yMin) < 0.0001f && Mathf.Abs(nextHeight - home.height) < 0.0001f;
				float nextWidth = nextHeight * home.width / Mathf.Max(0.001f, home.height);
				Stage.FrameArea(homeAgain ? home : new Rect(home.center.x - nextWidth / 2f, nextBottom, nextWidth, nextHeight));
				follow.Set = Stage.Framed;
			}
		}

		/// <summary>A status's name as the stage floats it (the screen's: the ability's own status cards by their typed names, saved or not), or null for its words (CastWords.StatusWords).</summary>
		public Func<string, string> StatusNamed { get; set; }

		/// <summary>What the stage's own playback doesn't float: each unit's healing (at the cast's end) and statuses (at their times, by their name when named gives one, else their words).</summary>
		private static List<(float at, BoardHex hex, string text, Color color)> Extras(CastRecord record, Func<string, string> named)
		{
			List<(float, BoardHex, string, Color)> extras = new List<(float, BoardHex, string, Color)>();
			if (record.answer != CastAnswers.Done)
			{
				return extras;
			}
			foreach (UnitRecord unit in record.units)
			{
				float healed = unit.healthAfter - unit.healthBefore;
				if (healed > 0.01f)
				{
					extras.Add((record.castFrames / StageCast.FramesPerSecond * 0.6f, unit.hex, StudioText.Get("ability_screen.stage.healed", ("amount", CastWords.Whole(healed))), HealColor));
				}
				foreach (StatusRecord status in unit.statuses)
				{
					extras.Add((status.frame / StageCast.FramesPerSecond + 0.35f, unit.hex, named?.Invoke(status.status) ?? CastWords.StatusWords(status.status), StatusColor));
				}
			}
			return extras.OrderBy(e => e.Item1).ToList();
		}

		/// <summary>Where the number badge of a unit standing on a hex falls on the stage's picture, from 0 to 1 across and up it (inside the hex, low on its left: StudioStage.BadgeSpot), or null without a stage.</summary>
		public Vector2? FeetOf(BoardHex hex)
		{
			if (Stage == null)
			{
				return null;
			}
			return Stage.ViewportOf(StudioStage.BadgeSpot(Stage.Center(hex)));
		}

		/// <summary>Takes the stage away (a cast playing on it with it).</summary>
		public void Close()
		{
			if (Stage != null)
			{
				Stage.Close();
				Stage = null;
			}
			Actors = null;
			Playing = null;
		}
	}
}
