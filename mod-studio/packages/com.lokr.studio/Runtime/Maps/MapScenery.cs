using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.View.Game.Scene;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Sounds;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>What one click on a piece did on the map screen (Try a click), as the game's own click did it (SceneryClick): the clicks so far, its counter's count after it, whether its "then" happened, the events it raised, the achievement it would give and the sounds it asked for; Refused says why nothing was clicked, or null.</summary>
	public sealed class TriedClick
	{
		public int Clicks;

		public string Counter;

		public int Count;

		public int Times = 1;

		public bool Then;

		public readonly List<string> Events = new List<string>();

		public string Achievement;

		public readonly List<string> Sounds = new List<string>();

		public string Refused;
	}

	/// <summary>A map's own scenery and roads shown live on the map screen's board (a SceneryStage following its pan and zoom), built by the game's own code: each piece by ModScenery.Build (its picture's frames playing, its path run, its effect started, what it does when clicked) from its settings as the game reads them, with its pictures as the game finds them (MapPictures), every piece shown whatever its chance, group or "hidden" (the board marks those) and its sounds left to Mod Studio's player (none of the game's sound system runs here); the roads by the game's road renderer (MapRoads.Build inside ModMaps.Build, as the game draws them). A piece is built again only when its settings or pictures change; dragged, it is only moved.</summary>
	public sealed class MapScenery : IDisposable
	{
		private sealed class Built
		{
			public string key;

			public ScenePiece piece;

			public string problem;
		}

		private readonly MapDraft draft;

		private readonly Dictionary<string, Built> built = new Dictionary<string, Built>(StringComparer.Ordinal);

		private Transform building;

		private Transform roads;

		private string roadsKey;

		private bool effects;

		/// <summary>The stage the scenery is shown on.</summary>
		public SceneryStage Stage { get; private set; }

		/// <summary>The pictures it is drawn with.</summary>
		public MapPictures Pictures { get; }

		/// <summary>Why the roads couldn't be drawn (the game's builder's words), or null.</summary>
		public string RoadsProblem { get; private set; }

		/// <summary>The roads drawn now (the game's road renderer's holder), or null.</summary>
		public Transform Roads => roads;

		/// <summary>How many pieces were built (again) so far.</summary>
		public int Builds { get; private set; }

		private MapScenery(MapDraft draft)
		{
			this.draft = draft;
			Pictures = new MapPictures(draft);
		}

		/// <summary>The scenery of a draft on a board's layer.</summary>
		public static MapScenery Make(PanZoomBoard board, RectTransform layer, MapDraft draft, float perUnit)
		{
			MapScenery made = new MapScenery(draft)
			{
				Stage = SceneryStage.Make(board, layer, perUnit)
			};
			GameObject holder = new GameObject("Building");
			holder.SetActive(false);
			holder.transform.SetParent(made.Stage.transform, false);
			made.building = holder.transform;
			made.Stage.Rendering = made.BeforeRender;
			return made;
		}

		/// <summary>The piece of an id as built on the stage, or null (none, or it couldn't be built).</summary>
		public ScenePiece PieceView(string id)
		{
			return id != null && built.TryGetValue(id, out Built made) ? made.piece : null;
		}

		/// <summary>Why a piece couldn't be built on the stage (the game's builder's words), or null.</summary>
		public string ProblemOf(string id)
		{
			return id != null && built.TryGetValue(id, out Built made) ? made.problem : null;
		}

		/// <summary>The ids of the pieces on the stage now.</summary>
		public IEnumerable<string> Ids => built.Keys;

		/// <summary>Brings the stage in step with the map: pieces gone taken away, new or changed ones built, moved ones moved, the roads drawn again when they or the map's roads changed.</summary>
		public void Refresh()
		{
			HashSet<string> now = new HashSet<string>(StringComparer.Ordinal);
			effects = false;
			foreach (JSONNode piece in draft.Map.Pieces)
			{
				if (!piece.HasKey("id") || !piece["id"].IsString || !now.Add(piece["id"].Value))
				{
					continue;
				}
				string id = piece["id"].Value;
				effects |= piece.HasKey("effect");
				JSONNode shown = Shown(piece);
				string key = shown.ToString() + "|" + PicturesKey(piece) + "|" + PlainPictures.On;
				if (!built.TryGetValue(id, out Built made) || made.key != key)
				{
					Forget(made);
					made = Build(id, shown, key);
					built[id] = made;
				}
				if (made.piece != null)
				{
					Vector2 at = MapDraft.PositionOf(piece);
					made.piece.transform.localPosition = new Vector3(at.x, at.y, 0f);
				}
			}
			foreach (string gone in built.Keys.Where(k => !now.Contains(k)).ToList())
			{
				Forget(built[gone]);
				built.Remove(gone);
			}
			DrawRoads();
		}

		private Built Build(string id, JSONNode shown, string key)
		{
			Built made = new Built { key = key };
			Builds++;
			if (shown.HasKey("effect") && !PlainPictures.Shows(shown["effect"].Value))
			{
				made.problem = StudioText.Get("map.scenery.plain_effect");
				return made;
			}
			try
			{
				GameBundles.Ensure();
				StudioContent content = WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);
				ScenePiece piece;
				using (content != null ? content.Use() : null)
				{
					piece = ModScenery.Build(shown, Pictures.Piece, building);
				}
				foreach (SceneryClick click in piece.GetComponentsInChildren<SceneryClick>(true))
				{
					click.map = draft.Id;
				}
				piece.transform.SetParent(Stage.Root, false);
				made.piece = piece;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				made.problem = exception is FormatException ? exception.Message : exception.GetType().Name + ": " + exception.Message;
			}
			return made;
		}

		/// <summary>A piece's settings as the stage builds it: its own, without its chance, group and "hidden" (every piece shows while it is edited) or its sounds and its clicks' (Mod Studio plays them).</summary>
		public static JSONNode Shown(JSONNode piece)
		{
			JSONNode shown = piece.Clone();
			foreach (string key in new[] { "chance", "group", "hidden", "sound", "position" })
			{
				shown.Remove(key);
			}
			if (shown.HasKey("click") && shown["click"].IsObject)
			{
				shown["click"].Remove("sound");
				if (shown["click"].HasKey("then") && shown["click"]["then"].IsObject)
				{
					shown["click"]["then"].Remove("sound");
				}
			}
			if (!shown.HasKey("picture") && !shown.HasKey("effect"))
			{
				shown.Remove("click");
			}
			shown["position"] = MapDraft.Point(Vector2.zero);
			return shown;
		}

		private string PicturesKey(JSONNode piece)
		{
			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			if (piece.HasKey("picture") && piece["picture"].IsString)
			{
				names.Add(piece["picture"].Value);
			}
			if (piece.HasKey("states") && piece["states"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> state in piece["states"].Linq)
				{
					names.Add(state.Value.Value);
				}
			}
			if (piece.HasKey("click") && piece["click"].IsObject)
			{
				JSONNode click = piece["click"];
				if (click.HasKey("play"))
				{
					names.Add(click["play"].Value);
				}
				if (click.HasKey("then") && click["then"].IsObject && click["then"].HasKey("play"))
				{
					names.Add(click["then"]["play"].Value);
				}
			}
			return string.Join(",", names.Where(n => !string.IsNullOrEmpty(n)).OrderBy(n => n, StringComparer.Ordinal).Select(n => n + ":" + (draft.PendingPicture(n)?.Key ?? draft.PictureOnDisk(n) ?? "")));
		}

		private void DrawRoads()
		{
			string key = draft.RoadsKind == null ? null : draft.GraphText() + "|" + draft.Map.roads + "|" + (draft.RoadsPicture != null ? draft.PendingPicture(draft.RoadsPicture)?.Key ?? draft.PictureOnDisk(draft.RoadsPicture) ?? "" : "") + "|" + draft.ArtTexture()?.GetInstanceID();
			if (key == roadsKey)
			{
				return;
			}
			roadsKey = key;
			ForgetRoads();
			RoadsProblem = null;
			if (key == null)
			{
				return;
			}
			roads = draft.BuildRoads(Stage.Root, Pictures.Road, out string problem);
			RoadsProblem = problem;
		}

		/// <summary>Clicks a piece as a player's click would (the game's SceneryClick: its punch (in Play mode, where its tween runs), the picture it plays, its state, its counter counted here with no metagame in use, so nothing of a run, a save or an achievement is touched, with what then happens), its sounds played by Mod Studio's sound player; what it did.</summary>
		public TriedClick TryClick(string id)
		{
			TriedClick tried = new TriedClick();
			JSONNode piece = draft.Map.PieceOf(id);
			ScenePiece view = PieceView(id);
			SceneryClick click = view != null ? view.GetComponentInChildren<SceneryClick>(true) : null;
			if (piece == null || !piece.HasKey("click") || !piece["click"].IsObject)
			{
				tried.Refused = StudioText.Get("map.scenery.try_no_click");
				return tried;
			}
			if (click == null)
			{
				tried.Refused = ProblemOf(id) ?? StudioText.Get("map.scenery.try_not_built");
				return tried;
			}
			JSONNode settings = piece["click"];
			tried.Counter = click.counter;
			tried.Times = click.times;
			tried.Achievement = click.click.achievement;
			Events.EventDelegate<SceneryClickedEvent> heard = e =>
			{
				if (e.piece == id)
				{
					tried.Count = Mathf.Max(tried.Count, e.count);
					if (!string.IsNullOrEmpty(e.name))
					{
						tried.Events.Add(e.name);
					}
				}
			};
			Events.instance.AddListener(heard);
			PunchOnClick punch = click.punch;
			if (!Application.isPlaying)
			{
				click.punch = null;
			}
			try
			{
				using (MetagameManager.Use(null))
				{
					click.Clicked();
				}
			}
			finally
			{
				click.punch = punch;
				Events.instance.RemoveListener(heard);
			}
			tried.Clicks = click.Clicks;
			tried.Then = click.hasThen && click.counter != null && tried.Count == click.times;
			if (tried.Then && !string.IsNullOrEmpty(click.then.achievement))
			{
				tried.Achievement = click.then.achievement;
			}
			AddSound(tried, settings);
			if (tried.Then && settings.HasKey("then") && settings["then"].IsObject)
			{
				AddSound(tried, settings["then"]);
			}
			foreach (string sound in tried.Sounds)
			{
				SoundPlayer.Play(draft.ModRoot, sound);
			}
			StudioFrames.Wake(1f);
			return tried;
		}

		private static void AddSound(TriedClick tried, JSONNode action)
		{
			if (action.HasKey("sound") && action["sound"].IsString && !string.IsNullOrWhiteSpace(action["sound"].Value))
			{
				tried.Sounds.Add(action["sound"].Value);
			}
		}

		private void BeforeRender()
		{
			if (effects && Stage != null)
			{
				foreach (TurnActionTickerComponent ticker in Stage.Root.GetComponentsInChildren<TurnActionTickerComponent>(false))
				{
					ticker.enabled = false;
				}
			}
		}

		/// <summary>Takes the stage and everything on it away and lets its pictures go.</summary>
		public void Dispose()
		{
			foreach (Built made in built.Values)
			{
				Forget(made);
			}
			built.Clear();
			ForgetRoads();
			if (Stage != null)
			{
				Stage.Dispose();
				Stage = null;
			}
			Pictures.Dispose();
		}

		private void ForgetRoads()
		{
			if (roads == null)
			{
				return;
			}
			foreach (MeshFilter mesh in roads.GetComponentsInChildren<MeshFilter>(true))
			{
				Gone(mesh.sharedMesh);
			}
			foreach (Material material in roads.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).Where(m => m != null).Distinct().ToList())
			{
				Gone(material);
			}
			Gone(roads.gameObject);
			roads = null;
		}

		private static void Forget(Built made)
		{
			if (made?.piece != null)
			{
				Gone(made.piece.gameObject);
			}
		}

		private static void Gone(UnityEngine.Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (thing is GameObject go)
			{
				go.SetActive(false);
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(thing);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(thing);
			}
		}
	}
}
