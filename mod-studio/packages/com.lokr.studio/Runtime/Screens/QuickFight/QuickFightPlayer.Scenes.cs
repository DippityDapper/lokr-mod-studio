using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Game;
using Ironhide.Legends.View.Scenery;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lokr.Studio
{
	/// <summary>A fight on its battlefield on the stage (L5): the battlefield the fight plays on built live under the units (StudioStage.ShowBattlefield: a mod's board.json by the game's builder, else the game's template) in the variant the fight picked, framed on its walkable hexes; and what its cutscenes showed played at their times: balloons over units and a dialog's line (handed to the page: Cued), the camera looking where the game's did and shaking, the battlefield's pieces shown, hidden, played and switched, pieces spawned, comics held over (the page's), the rest said.</summary>
	public sealed partial class QuickFightPlayer
	{
		/// <summary>The least a dialog's line stays, in game seconds.</summary>
		public const float LineSeconds = 2.5f;

		/// <summary>How long a comic, a notification or the Fight! sign holds the beat at least, in game seconds.</summary>
		public const float SignSeconds = 1f;

		/// <summary>The widest the camera frames a cue's points, as a share of the ground (so a look at one point still shows its room).</summary>
		public const float CueShare = 0.55f;

		/// <summary>How far the camera shakes, as a share of the ground's height.</summary>
		public const float ShakeShare = 0.012f;

		/// <summary>Called as a cue of the beat playing comes (a balloon, a dialog's line, a comic, words for the rest), with its beat; not while rushing.</summary>
		public Action<FightCue, FightBeat> Cued;

		/// <summary>While it says true the beat playing waits (a comic the page plays over the stage).</summary>
		public Func<bool> Holding;

		private int nextCue;

		private string shownPlace;

		private Rect? cueFrame;

		private float cueUntil;

		private Rect easedFrame;

		private bool eased;

		private bool returning;

		private float shakeUntil;

		private float shakeFor;

		private readonly List<GameObject> spawned = new List<GameObject>();

		/// <summary>The battlefield the stage shows the fight on, or null on the rules' board.</summary>
		public string Place => Stage?.Battlefield?.Name;

		/// <summary>Shows the fight's battlefield under the units (or the rules' board again for a fight on it), built again only when it changed.</summary>
		private void ShowPlace()
		{
			QuickFight fight = Fight;
			string want = fight != null && fight.OnBattlefield && fight.Battlefields.Count > 0 ? fight.Battlefields[0] + "\n" + (fight.Variants.Count > 0 ? fight.Variants[0] : "") : null;
			foreach (GameObject made in spawned.Where(s => s != null))
			{
				Gone(made);
			}
			spawned.Clear();
			if (want == shownPlace && (want == null) == (Stage.Battlefield == null))
			{
				return;
			}
			shownPlace = want;
			if (want == null)
			{
				if (Stage.Battlefield != null)
				{
					Stage.ShowBattlefield(null);
				}
				return;
			}
			string name = fight.Battlefields[0];
			string variant = fight.Variants.Count > 0 ? fight.Variants[0] : null;
			using (Session.Content.Use())
			{
				Stage.ShowBattlefield(parent => Build(name, variant, parent));
			}
			if (Stage.Battlefield?.Problem != null)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT the battlefield " + name + " couldn't be shown: " + Stage.Battlefield.Problem);
			}
			else
			{
				Debug.Log("STUDIO_QUICKFIGHT the battlefield " + name + " (" + variant + ") shown on the stage in " + (Stage.Battlefield?.Ms ?? 0).ToString("F0") + " ms");
			}
		}

		/// <summary>A battlefield as the fight has it in the content in use: a mod's board.json (unsaved or saved) by the game's builder with its pictures, else the game's template; while PlainPictures is on, its settings with the game's art kept out (StageBattlefield.Plain: a plain ground of our own, none of the game's props, looks or edges), as the battlefield screen shows it.</summary>
		private static StageBattlefield Build(string name, string variant, Transform parent)
		{
			bool mod = ModAssets.TryGetFolder("templates", name, ModAssets.BoardFile, out ModAssets.FolderAsset folder) && folder.spec != null;
			if (!PlainPictures.On)
			{
				return mod ? StageBattlefield.FromSpec(folder.spec, name, folder.path, ModRootOf(folder.path), folder.sharp, parent, variant, 0) : StageBattlefield.FromGame(name, parent, variant, 0);
			}
			JSONNode spec;
			Func<string, PiecePicture> own = picture => null;
			if (mod)
			{
				spec = folder.spec.Clone();
				own = BoardScenery.Pictures(folder.path, ModRootOf(folder.path), folder.sharp);
			}
			else
			{
				GameObject prefab = StageBattlefield.GamePrefab(name);
				if (prefab == null)
				{
					return StageBattlefield.FromGame(name, parent, variant, 0);
				}
				spec = JSONNode.Parse(ModBoards.Write(ModBoards.SpecOf(prefab.GetComponent<EncounterTemplate>(), prefab.name)));
			}
			Func<string, PiecePicture> pictures = own;
			JSONNode plain = StageBattlefield.Plain(spec, picture => pictures(picture) != null);
			return StageBattlefield.FromSpec(plain, name, mod ? folder.path : "", mod ? ModRootOf(folder.path) : null, mod && folder.sharp, parent, variant, 0, picture => picture == StageBattlefield.PlainGround ? StageBattlefield.PlainGroundPicture() : pictures(picture));
		}

		/// <summary>The mod folder a folder of its assets is in (the part before its assets folder), or the folder itself.</summary>
		private static string ModRootOf(string folder)
		{
			string full = Path.GetFullPath(folder);
			string marker = Path.DirectorySeparatorChar + ModFolders.Assets + Path.DirectorySeparatorChar;
			int at = full.LastIndexOf(marker, StringComparison.Ordinal);
			return at > 0 ? full.Substring(0, at) : full;
		}

		/// <summary>The hexes the whole fighting ground is framed on: a battlefield's walkable hexes, or the rules' board's corners.</summary>
		private List<BoardHex> GroundHexes()
		{
			if (Stage.Battlefield?.Layout != null)
			{
				List<BoardHex> walkable = Stage.Hexes().Where(Stage.Walkable).ToList();
				if (walkable.Count > 0)
				{
					return walkable;
				}
			}
			return new List<BoardHex> { new BoardHex(3, 1), new BoardHex(10, 7), new BoardHex(3, 7), new BoardHex(10, 1) };
		}

		/// <summary>When the beat's cues end (a balloon's or a look's time, a line read, a sign shown), in game seconds from its start, or 0.</summary>
		private static float CuesEnd(FightBeat beat)
		{
			if (beat.cues == null || beat.cues.Count == 0)
			{
				return 0f;
			}
			return beat.cues.Max(c => Seconds(c.frame) + Lasts(c));
		}

		/// <summary>How long a cue shows, in game seconds.</summary>
		public static float Lasts(FightCue cue)
		{
			switch (cue.kind)
			{
				case FightCueKinds.Comment:
				case FightCueKinds.Camera:
				case FightCueKinds.Shake:
					return Mathf.Max(0f, cue.seconds);
				case FightCueKinds.Dialog:
					return Mathf.Max(LineSeconds, (cue.text ?? "").Length / 14f);
				case FightCueKinds.Comic:
				case FightCueKinds.Notification:
				case FightCueKinds.FightSign:
				case FightCueKinds.Screen:
					return SignSeconds;
				default:
					return 0f;
			}
		}

		/// <summary>Plays the cues of the beat playing that have come (Run), or the rest of them as it ends (only what changes the stage: scenery and spawned pieces; balloons, looks and words are left out, as they are while rushing).</summary>
		private void RunCues(bool all)
		{
			while (beat.cues != null && nextCue < beat.cues.Count && (all || Seconds(beat.cues[nextCue].frame) <= time))
			{
				FightCue cue = beat.cues[nextCue];
				nextCue++;
				bool changesStage = cue.kind == FightCueKinds.Scenery || cue.kind == FightCueKinds.Piece;
				if ((quietly || all) && !changesStage)
				{
					continue;
				}
				Cue(cue);
			}
		}

		private void Cue(FightCue cue)
		{
			switch (cue.kind)
			{
				case FightCueKinds.Camera:
					if (cue.points.Count > 0)
					{
						cueFrame = Around(cue.points);
						cueUntil = Time.unscaledTime + Mathf.Max(0.6f, cue.seconds + 0.8f) / PlaysAt;
					}
					break;
				case FightCueKinds.Comment:
				case FightCueKinds.Dialog:
					StageActor speaker = ActorOf(cue.unit);
					if (speaker != null && Zoom > 1f)
					{
						Bounds figure = speaker.Figure();
						cueFrame = Around(new[] { (Vector2)speaker.transform.position, new Vector2(speaker.transform.position.x, figure.max.y) });
						cueUntil = Time.unscaledTime + Lasts(cue) / PlaysAt;
					}
					break;
				case FightCueKinds.Shake:
					shakeFor = Mathf.Max(0.2f, cue.seconds) / PlaysAt;
					shakeUntil = Time.unscaledTime + shakeFor;
					break;
				case FightCueKinds.Scenery:
					Scenery(cue.name, cue.state, cue.text);
					break;
				case FightCueKinds.Piece:
					Spawn(cue);
					break;
			}
			if (!quietly)
			{
				Cued?.Invoke(cue, beat);
			}
			StudioFrames.Wake(0.5f);
		}

		/// <summary>A frame round some points of the fight's world, at least a share of the ground and its shape, kept inside the ground.</summary>
		private Rect Around(IEnumerable<Vector2> points)
		{
			List<Vector2> list = points.ToList();
			Rect shown = ground.width > 0f ? ground : Stage.Framed;
			Vector2 min = new Vector2(list.Min(p => p.x), list.Min(p => p.y));
			Vector2 max = new Vector2(list.Max(p => p.x), list.Max(p => p.y));
			Vector2 size = max - min;
			float aspect = shown.height > 0f ? shown.width / shown.height : 1.6f;
			float width = Mathf.Max(size.x * 1.3f, size.y * 1.3f * aspect, shown.width * CueShare);
			width = Mathf.Min(width, shown.width);
			float height = width / aspect;
			Vector2 centre = (min + max) / 2f;
			centre.x = Mathf.Clamp(centre.x, shown.xMin + width / 2f, shown.xMax - width / 2f);
			centre.y = Mathf.Clamp(centre.y, shown.yMin + height / 2f, shown.yMax - height / 2f);
			return new Rect(centre - new Vector2(width, height) / 2f, new Vector2(width, height));
		}

		/// <summary>The frame the camera shows now: a cue's look (eased to and back from), shaking while a shake lasts; the frame given otherwise.</summary>
		private Rect SceneFrame(Rect frame, bool instant)
		{
			bool looking = cueFrame.HasValue && Time.unscaledTime < cueUntil;
			if (!looking)
			{
				cueFrame = null;
			}
			if (!eased || instant && !looking)
			{
				easedFrame = frame;
				eased = true;
				returning = false;
			}
			float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * FollowRate);
			if (looking)
			{
				returning = true;
				easedFrame = new Rect(Vector2.Lerp(easedFrame.position, cueFrame.Value.position, k), Vector2.Lerp(easedFrame.size, cueFrame.Value.size, k));
				StudioFrames.Wake(0.3f);
			}
			else if (returning)
			{
				easedFrame = new Rect(Vector2.Lerp(easedFrame.position, frame.position, k), Vector2.Lerp(easedFrame.size, frame.size, k));
				if ((easedFrame.center - frame.center).sqrMagnitude < 0.0004f && Mathf.Abs(easedFrame.width - frame.width) < 0.02f)
				{
					returning = false;
					easedFrame = frame;
				}
				StudioFrames.Wake(0.3f);
			}
			else
			{
				easedFrame = frame;
			}
			Rect shown = easedFrame;
			if (Time.unscaledTime < shakeUntil && shakeFor > 0f)
			{
				float left = (shakeUntil - Time.unscaledTime) / shakeFor;
				float reach = ground.height * ShakeShare * left;
				float t = Time.unscaledTime * 60f;
				shown.position += new Vector2(Mathf.Sin(t * 0.9f) * reach, Mathf.Cos(t * 1.3f) * reach);
				StudioFrames.Wake(0.2f);
			}
			return shown;
		}

		/// <summary>Shows, hides, plays or switches the look of the stage's battlefield's pieces of an id (a Scenery step, as the fight's scene does: ScenePiece's own Show, Hide, Play and SetState), spawned ones too; on the fight box's battlefield only.</summary>
		private void Scenery(string id, string action, string state)
		{
			GameObject root = Stage?.Battlefield?.Root;
			if (root == null || string.IsNullOrEmpty(id))
			{
				return;
			}
			IEnumerable<ScenePiece> pieces = root.GetComponentsInChildren<ScenePiece>(true).Where(p => p.id == id);
			foreach (ScenePiece piece in pieces)
			{
				switch (action)
				{
					case "show":
						piece.Show();
						break;
					case "hide":
						piece.Hide();
						break;
					case "play":
						if (!piece.Shown || !piece.Play(piece.State))
						{
							piece.Show();
						}
						break;
					case "state":
						piece.SetState(state);
						break;
				}
			}
			Stage.Battlefield.KeepOnLayer();
		}

		/// <summary>Spawns a piece or picture a step spawned (the game's FightScenery.Spawn) on the stage's battlefield, at the point of the fight's world it was spawned at.</summary>
		private void Spawn(FightCue cue)
		{
			StageBattlefield place = Stage?.Battlefield;
			if (place?.Root == null || string.IsNullOrEmpty(cue.name) || cue.points.Count == 0)
			{
				return;
			}
			GameObject made;
			using (Session.Content.Use())
			{
				made = FightScenery.Spawn(cue.name, cue.points[0], cue.state);
			}
			if (made == null)
			{
				return;
			}
			if (made.scene != place.Root.scene)
			{
				SceneManager.MoveGameObjectToScene(made, place.Root.scene);
			}
			made.transform.SetParent(place.Root.transform, true);
			spawned.Add(made);
			place.KeepOnLayer();
		}

		private static void Gone(GameObject thing)
		{
			if (Application.isPlaying)
			{
				Destroy(thing);
			}
			else
			{
				DestroyImmediate(thing);
			}
		}
	}
}
