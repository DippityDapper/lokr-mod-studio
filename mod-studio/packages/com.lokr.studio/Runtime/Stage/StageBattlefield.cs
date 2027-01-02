using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Ironhide.Legends.View.Game.Level;
using Ironhide.Legends.View.Game.Order;
using Ironhide.Legends.View.Scenery;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A battlefield live on a stage (L3; the battlefield and encounter screens and the fight box show it): the game's own battlefield built by the game's builder (ModBoards.Build from a board.json, or a shipped battlefield from the game's templates bundle), set up as the fight sets up its first room (EncounterSceneSetup: one variant shown, the first background sorted on its layer, the variant's props placed by the game's own generator, the things' looks drawn), the fight's sprite sheets its props name loaded (BattlefieldSprites), its parallax edges' pieces in their corners, its hexes, named positions and camera box from the game's layout (BoardLayout); its pieces and figures play as the game plays them. It stands at the world's origin (the game works out depth by layer from the world's height, NewLayerManager), on a layer only its stage's camera draws.</summary>
	public sealed class StageBattlefield : IDisposable
	{
		/// <summary>The Unity layer a battlefield shown on a screen's stage is drawn on (its stage's camera sees only it; the other stages' cameras leave it out).</summary>
		public const int Layer = 28;

		private readonly List<string> problems = new List<string>();

		private readonly List<GameObject> edges = new List<GameObject>();

		private readonly List<GameObject> props = new List<GameObject>();

		private int layered = -1;

		private readonly List<string> sheets = new List<string>();

		private StageBattlefield(string name)
		{
			Name = name;
		}

		/// <summary>The battlefield's name (its folder's, or the shipped battlefield's).</summary>
		public string Name { get; }

		/// <summary>The battlefield as built and set up, under the parent it was given (null when it couldn't be built).</summary>
		public GameObject Root { get; private set; }

		/// <summary>Its template (the game's EncounterTemplate), or null.</summary>
		public EncounterTemplate Template { get; private set; }

		/// <summary>Where its hexes, named positions, art and camera box are, as the game lays them out (null when it has no board).</summary>
		public BoardLayout Layout { get; private set; }

		/// <summary>Its variants' names, in order.</summary>
		public IReadOnlyList<string> Variants { get; private set; } = new List<string>();

		/// <summary>The variant shown, or null.</summary>
		public string Variant { get; private set; }

		/// <summary>Why it couldn't be built (the builder's words), or null.</summary>
		public string Problem { get; private set; }

		/// <summary>What the builder left out and said (a piece with a problem, a parallax edge that isn't one).</summary>
		public IReadOnlyList<string> Problems => problems;

		/// <summary>How long building and setting it up took, in milliseconds.</summary>
		public double Ms { get; private set; }

		/// <summary>The sprite sheets building it loaded.</summary>
		public int SheetsLoaded { get; private set; }

		/// <summary>The unity layer it is drawn on.</summary>
		public int DrawLayer { get; private set; } = Layer;

		/// <summary>A battlefield from its board.json's settings, built by the game's builder as the game builds a mod's (its pictures found in folder, then the mod's and the game's: BoardScenery.Pictures, or by pictures when given), with one of its variants shown (null: the first), under a parent at its origin, on a layer; one that can't be built is an empty root with Problem saying why.</summary>
		public static StageBattlefield FromSpec(JSONNode spec, string name, string folder, string modRoot, bool sharp, Transform parent, string variant = null, int layer = Layer, Func<string, PiecePicture> pictures = null)
		{
			Stopwatch watch = Stopwatch.StartNew();
			StageBattlefield made = new StageBattlefield(name) { DrawLayer = layer };
			GameObject built = null;
			try
			{
				Prepare();
				built = ModBoards.Build(spec, name, pictures ?? BoardScenery.Pictures(folder, modRoot, sharp), made.problems.Add);
			}
			catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is InvalidOperationException || exception is NullReferenceException || exception is MissingReferenceException)
			{
				made.Problem = exception.Message;
			}
			made.Place(built, parent, variant, false);
			made.Ms = watch.Elapsed.TotalMilliseconds;
			return made;
		}

		/// <summary>One of the game's battlefields (its templates bundle's) as the fight shows it, with one of its variants (null: the first), under a parent at its origin, on a layer; one the game hasn't is an empty root with Problem saying so.</summary>
		public static StageBattlefield FromGame(string battlefield, Transform parent, string variant = null, int layer = Layer)
		{
			Stopwatch watch = Stopwatch.StartNew();
			StageBattlefield made = new StageBattlefield(battlefield) { DrawLayer = layer };
			GameObject prefab = null;
			try
			{
				Prepare();
				prefab = GamePrefab(battlefield);
			}
			catch (InvalidOperationException exception)
			{
				made.Problem = exception.Message;
			}
			if (prefab == null && made.Problem == null)
			{
				made.Problem = StudioText.Get("battlefield.stage.no_game", ("battlefield", battlefield ?? ""));
			}
			made.Place(prefab, parent, variant, true);
			made.Ms = watch.Elapsed.TotalMilliseconds;
			return made;
		}

		/// <summary>A board.json's settings as a screen shows them while they are changed: every piece of its scenery and its parallax edges shown whatever its chance, group or "hidden" (the screen marks those), none of them playing its sound (Mod Studio plays none on the stage).</summary>
		public static JSONNode Shown(JSONNode spec)
		{
			JSONNode shown = spec.Clone();
			if (shown.HasKey("scenery") && shown["scenery"].IsArray)
			{
				foreach (JSONNode piece in shown["scenery"].Children.Where(p => p != null && p.IsObject))
				{
					foreach (string key in new[] { "chance", "group", "hidden", "sound" })
					{
						piece.Remove(key);
					}
				}
			}
			if (shown.HasKey("parallax") && shown["parallax"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> edge in shown["parallax"].Linq.Where(e => e.Value != null && e.Value.IsArray))
				{
					foreach (JSONNode piece in edge.Value.Children.Where(p => p != null && p.IsObject))
					{
						piece.Remove("chance");
						piece.Remove("sound");
					}
				}
			}
			return shown;
		}

		/// <summary>The picture name Plain gives a battlefield on a base as its ground (a plain board of our own: PlainGroundPicture).</summary>
		public const string PlainGround = "studio_plain_ground";

		/// <summary>A board.json's settings with the game's art kept out (PlainPictures): a battlefield on a base keeps its size and layout but gets a plain ground of our own in place of its art (unless it has a picture of its own, found by own), none of the game's props (its base's and named ones; props of pictures kept), no looks of the game's for its things, no piece showing one of the game's effects PlainPictures leaves out, and no edges of the game's.</summary>
		public static JSONNode Plain(JSONNode spec, Func<string, bool> own)
		{
			JSONNode plain = spec.Clone();
			bool based = plain.HasKey("base") && plain["base"].IsString && !string.IsNullOrEmpty(plain["base"].Value);
			if (based && !(plain.HasKey("background") && plain["background"].IsString && own != null && own(plain["background"].Value)))
			{
				plain["background"] = PlainGround;
			}
			if (plain.HasKey("variants") && plain["variants"].IsArray)
			{
				foreach (JSONNode variant in plain["variants"].Children.Where(v => v.IsObject))
				{
					JSONArray kept = new JSONArray();
					if (variant.HasKey("objects") && variant["objects"].IsArray)
					{
						foreach (JSONNode prop in variant["objects"].Children.Where(o => o.IsObject && o.HasKey("image") && !o.HasKey("prefab")))
						{
							kept.Add(prop.Clone());
						}
					}
					if (based || variant.HasKey("objects"))
					{
						variant["objects"] = kept;
					}
				}
			}
			else if (based)
			{
				plain["variants"] = JSONNode.Parse("[{\"name\": \"main\", \"objects\": []}]");
			}
			if (plain.HasKey("things") && plain["things"].IsArray)
			{
				foreach (JSONNode thing in plain["things"].Children.Where(t => t.IsObject && t.HasKey("looks") && t["looks"].IsArray))
				{
					foreach (JSONNode look in thing["looks"].Children.Where(l => l.IsObject && l.HasKey("prefab")).ToList())
					{
						thing["looks"].Remove(look);
					}
				}
			}
			if (plain.HasKey("scenery") && plain["scenery"].IsArray)
			{
				foreach (JSONNode piece in plain["scenery"].Children.Where(p => p.IsObject && p.HasKey("effect") && !PlainPictures.Shows(p["effect"].Value)).ToList())
				{
					plain["scenery"].Remove(piece);
				}
			}
			if (plain.HasKey("parallax") && plain["parallax"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> edge in plain["parallax"].Linq.Where(e => e.Value.IsArray).ToList())
				{
					for (int i = 0; i < edge.Value.Count; i++)
					{
						JSONNode piece = edge.Value[i];
						if (piece != null && piece.IsObject && (piece.HasKey("effect") && !PlainPictures.Shows(piece["effect"].Value) || piece.HasKey("picture") && own != null && !own(piece["picture"].Value)))
						{
							edge.Value[i] = JSONNull.CreateOrGet();
						}
					}
				}
			}
			else if (based)
			{
				plain["parallax"] = NoParallax;
			}
			return plain;
		}

		/// <summary>"parallax": "none".</summary>
		private const string NoParallax = "none";

		private static PiecePicture plainGround;

		/// <summary>The plain ground Plain gives a battlefield on a base (a light field with a faint line each unit, MapLooks.PlainBoard, 100 pixels a unit), made once.</summary>
		public static PiecePicture PlainGroundPicture()
		{
			if (plainGround != null && plainGround.frames.Length > 0 && plainGround.frames[0] != null)
			{
				return plainGround;
			}
			Texture2D board = Lokr.Studio.Maps.MapLooks.PlainBoard(new Rect(0f, 0f, 24f, 14f));
			Sprite sprite = Sprite.Create(board, new Rect(0f, 0f, board.width, board.height), new Vector2(0.5f, 0.5f), board.width / 24f, 0u, SpriteMeshType.FullRect);
			plainGround = new PiecePicture { name = PlainGround, frames = new[] { sprite } };
			return plainGround;
		}

		/// <summary>A shipped battlefield's prefab from the game's templates bundle, or null.</summary>
		public static GameObject GamePrefab(string battlefield)
		{
			if (string.IsNullOrEmpty(battlefield))
			{
				return null;
			}
			Prepare();
			GameObject prefab = AssetBundleManager.FindAsset<GameObject>("templates", battlefield, out string _);
			return prefab != null && prefab.GetComponent<EncounterTemplate>() != null ? prefab : null;
		}

		private static List<string> gameBattlefields;

		/// <summary>The game's shipped battlefields' names (its templates bundle's), sorted, as the game names them (read from the bundle's manifest beside it; without one, the bundle's own lower-case names, which load the same).</summary>
		public static List<string> GameBattlefields()
		{
			if (gameBattlefields != null && gameBattlefields.Count > 0)
			{
				return gameBattlefields;
			}
			AssetBundle bundle = Prepare();
			List<string> names = ManifestAssets("templates").Where(a => a.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)).Select(a => System.IO.Path.GetFileNameWithoutExtension(a)).ToList();
			if (names.Count == 0 && bundle != null)
			{
				names.AddRange(bundle.GetAllAssetNames().Select(a => System.IO.Path.GetFileNameWithoutExtension(a)));
			}
			gameBattlefields = names.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
			return gameBattlefields;
		}

		/// <summary>The assets a game bundle holds as its manifest beside it names them ("Assets/Game/..." paths, as the game names them), none when it has no manifest.</summary>
		public static List<string> ManifestAssets(string bundleName)
		{
			List<string> assets = new List<string>();
			string manifest = AssetBundleManager.BaseDownloadingURL == null ? null : AssetBundleManager.BaseDownloadingURL.Replace("file://", "").TrimEnd('/') + "/" + bundleName + ".manifest";
			if (manifest == null || !System.IO.File.Exists(manifest))
			{
				return assets;
			}
			foreach (string line in System.IO.File.ReadAllLines(manifest))
			{
				string entry = line.Trim();
				if (entry.StartsWith("- Assets/", StringComparison.Ordinal))
				{
					assets.Add(entry.Substring(2));
				}
			}
			return assets;
		}

		private static AssetBundle Prepare()
		{
			GameBundles.Ensure();
			return AssetBundleManager.GetBundle("templates") ?? AssetBundleManager.LoadAssetBundle("templates");
		}

		/// <summary>Sets the battlefield up under the parent, inactive while it is made so nothing of it wakes before it is as the fight has it.</summary>
		private void Place(GameObject source, Transform parent, string variant, bool copy)
		{
			GameObject building = new GameObject("Building " + Name)
			{
				hideFlags = HideFlags.DontSave
			};
			building.SetActive(false);
			try
			{
				if (source == null)
				{
					Root = new GameObject(Name);
					Root.transform.SetParent(parent, false);
					SetLayer();
					return;
				}
				GameObject root = copy ? UnityEngine.Object.Instantiate(source, building.transform) : source;
				root.name = Name;
				root.transform.SetParent(building.transform, false);
				root.transform.localPosition = Vector3.zero;
				root.SetActive(true);
				Root = root;
				Template = root.GetComponent<EncounterTemplate>();
				SetUp(variant);
				SheetsLoaded = BattlefieldSprites.Ensure(Root, sheets);
				Root.transform.SetParent(parent, false);
				Root.transform.localPosition = Vector3.zero;
				SetLayer();
				foreach (LayerBehaviour part in Root.GetComponentsInChildren<LayerBehaviour>(true))
				{
					part.ForceUpdate();
				}
				Layout = Template == null ? null : BoardLayout.Of(Template);
			}
			catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is InvalidOperationException || exception is NullReferenceException || exception is MissingReferenceException)
			{
				Problem = Problem ?? exception.Message;
			}
			finally
			{
				if (Root != null && Root.transform.parent == building.transform)
				{
					Root.transform.SetParent(parent, false);
				}
				Gone(building);
			}
		}

		/// <summary>One variant shown (the rest switched off), the first background shown and sorted as the fight sorts it, the variant's props placed by the game's own generator at the room's origin, the things' looks drawn (ThingLooks) and the parallax edges' pieces put in their corners.</summary>
		private void SetUp(string variant)
		{
			if (Template == null)
			{
				Problem = StudioText.Get("battlefield.stage.not_battlefield", ("battlefield", Name));
				return;
			}
			List<EncounterDefinition> definitions = Template.encounterDefinitions.Where(d => d != null).ToList();
			Variants = definitions.Select(d => d.name).ToList();
			EncounterDefinition shown = definitions.FirstOrDefault(d => d.name == variant) ?? definitions.FirstOrDefault();
			Variant = shown?.name;
			foreach (EncounterDefinition other in definitions)
			{
				other.gameObject.SetActive(other == shown);
			}
			foreach (EncounterWallDefinition wall in Template.encounterWallDefinitions.Where(w => w != null))
			{
				wall.gameObject.SetActive(false);
			}
			List<EncounterBkgDefinition> backgrounds = Template.encounterBkgDefinitions.Where(b => b != null).ToList();
			foreach (EncounterBkgDefinition other in backgrounds)
			{
				other.gameObject.SetActive(other == backgrounds.FirstOrDefault());
			}
			Template.selectedEncounterDef = shown;
			Template.selectedEncounterBkg = backgrounds.FirstOrDefault();
			if (shown != null)
			{
				PlaceProps(shown);
			}
			if (backgrounds.Count > 0)
			{
				backgrounds[0].Initialize(Vector2.zero);
			}
			ThingLooks.Draw(Template);
			PlaceEdges();
		}

		/// <summary>Places a variant's props as the fight places them (EncounterSceneSetup.Initialize, with the game's EncounterEntitiesGenerator.InstantiateObject on a generator of the stage's own, not the fight's).</summary>
		private void PlaceProps(EncounterDefinition definition)
		{
			definition.gridPos = Vector2.zero;
			definition.transformWithData = definition.transform.parent.Find("CinematicData");
			definition.transform.localPosition = Vector3.zero;
			GameObject holder = new GameObject("Prop maker")
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			holder.SetActive(false);
			EncounterEntitiesGenerator maker = holder.AddComponent<EncounterEntitiesGenerator>();
			try
			{
				List<TemplateObjectData> objects = definition.encounterData.encounterObjs;
				for (int i = 0; i < objects.Count; i++)
				{
					TemplateObjectData prop = objects[i];
					if (prop.prefabReference == null)
					{
						props.Add(null);
						continue;
					}
					if (prop.parent == null)
					{
						prop.parent = definition.transform;
						objects[i] = prop;
					}
					props.Add(maker.InstantiateObject(prop, Vector2.zero));
				}
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(holder);
			}
		}

		/// <summary>Where the parallax edges' pieces stand on the stage: each in its corner of the camera's box (a top piece hanging from its top, a bottom piece standing on its bottom; the first at its left end, the second at its right end), as the view shows them with the camera at rest there.</summary>
		private void PlaceEdges()
		{
			Ironhide.Legends.View.Paralax.ParalaxPropDefinition parallax = Template.paralaxPropDefinition;
			if (parallax == null)
			{
				return;
			}
			BoardLayout layout = BoardLayout.Of(Template);
			Rect box = layout != null && layout.camera.width > 0f ? layout.camera : layout != null && layout.art.size.x > 0f ? new Rect(layout.art.min, layout.art.size) : new Rect(0f, -5f, 12f, 5f);
			GameObject holder = new GameObject(EdgesName);
			holder.transform.SetParent(Root.transform, false);
			List<List<GameObject>> layers = parallax.AsList();
			string[] names = { BoardScenery.BottomBack, BoardScenery.BottomFront, BoardScenery.TopBack, BoardScenery.TopFront };
			for (int edge = 0; edge < layers.Count && edge < names.Length; edge++)
			{
				bool top = names[edge] == BoardScenery.TopBack || names[edge] == BoardScenery.TopFront;
				for (int slot = 0; slot < layers[edge].Count; slot++)
				{
					GameObject piece = layers[edge][slot];
					if (piece == null)
					{
						continue;
					}
					GameObject made = UnityEngine.Object.Instantiate(piece, holder.transform);
					made.name = names[edge] + " " + slot;
					made.SetActive(true);
					made.transform.localPosition = new Vector3(slot == 0 ? box.xMin : box.xMax, top ? box.yMax : box.yMin, made.transform.localPosition.z);
					edges.Add(made);
				}
			}
		}

		/// <summary>The name the parallax edges' pieces are kept under on the stage.</summary>
		public const string EdgesName = "Parallax edges";

		/// <summary>The parallax edges' pieces on the stage (each named by its edge and slot).</summary>
		public IReadOnlyList<GameObject> Edges => edges;

		/// <summary>The variant's props as placed, in its list's order (null where one had nothing to place).</summary>
		public IReadOnlyList<GameObject> Props => props;

		/// <summary>A piece of its scenery by id as built (BoardScenery.Find), or null.</summary>
		public ScenePiece Piece(string id)
		{
			return Root == null ? null : BoardScenery.Find(Root.transform, id);
		}

		/// <summary>The centre of a hex ([q, r]) in the battlefield's space, as the game's board places it.</summary>
		public Vector2 CentreOf(Vector2Int hex)
		{
			return Layout != null ? Layout.CentreOf(hex) : Vector2.zero;
		}

		/// <summary>The hex under a point of the battlefield's space, or null off the board.</summary>
		public Vector2Int? HexAt(Vector2 point)
		{
			return Layout?.HexAt(point);
		}

		/// <summary>The area the battlefield draws in its space: its art and its camera's box together (a box round its hexes when it has neither).</summary>
		public Rect Area()
		{
			Rect? area = null;
			if (Layout != null)
			{
				if (Layout.art.size.x > 0f)
				{
					area = new Rect(Layout.art.min, Layout.art.size);
				}
				if (Layout.camera.width > 0f)
				{
					area = area == null ? Layout.camera : Union(area.Value, Layout.camera);
				}
				foreach (BoardLayout.Hex hex in Layout.hexes)
				{
					Rect around = new Rect(hex.centre - new Vector2(0.6f, 0.4f), new Vector2(1.2f, 0.8f));
					area = area == null ? around : Union(area.Value, around);
				}
			}
			return area ?? new Rect(0f, -5f, 12f, 5f);
		}

		/// <summary>Two areas together.</summary>
		public static Rect Union(Rect a, Rect b)
		{
			return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
		}

		/// <summary>An area of the battlefield drawn now into a picture of this size (a thumbnail, a test's check), by a camera of its own that sees only its layer, as the fight's camera draws (sorted by depth), behind it the colour given.</summary>
		public Texture2D Picture(Rect area, int width, int height, Color behind)
		{
			KeepOnLayer();
			GameObject eye = new GameObject("Battlefield picture camera")
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			Camera camera = eye.AddComponent<Camera>();
			Aim(camera, DrawLayer, behind);
			camera.aspect = area.width / Mathf.Max(0.01f, area.height);
			camera.orthographicSize = area.height / 2f;
			Vector3 origin = Root != null ? Root.transform.position : Vector3.zero;
			eye.transform.position = new Vector3(origin.x + area.center.x, origin.y + area.center.y, EyeDepth);
			RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
			RenderTexture previous = RenderTexture.active;
			Texture2D picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Battlefield " + Name };
			try
			{
				camera.targetTexture = target;
				camera.Render();
				RenderTexture.active = target;
				picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
				picture.Apply(false, false);
			}
			finally
			{
				RenderTexture.active = previous;
				camera.targetTexture = null;
				RenderTexture.ReleaseTemporary(target);
				UnityEngine.Object.DestroyImmediate(eye);
			}
			return picture;
		}

		/// <summary>Where a camera drawing a battlefield stands, in depth (in front of every layer the game sorts by: NewLayerManager's depths run from 1 to about 3,700).</summary>
		public const float EyeDepth = -1000f;

		/// <summary>How far a camera drawing a battlefield sees, past the game's deepest layer.</summary>
		public const float EyeReach = 5000f;

		/// <summary>Sets a camera to draw a battlefield as the fight's camera draws one: orthographic, sorted by depth (the game's layered depths), seeing only a layer, past every layer's depth, over a colour (clear for a stage's picture over a board).</summary>
		public static void Aim(Camera camera, int layer, Color behind)
		{
			camera.enabled = false;
			camera.orthographic = true;
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = behind;
			camera.cullingMask = 1 << layer;
			camera.nearClipPlane = 0.01f;
			camera.farClipPlane = EyeReach;
			camera.transparencySortMode = TransparencySortMode.Orthographic;
		}

		/// <summary>Puts everything under it on its layer again when what is under it changed (an effect or a frame made since), so only its stage's camera draws it.</summary>
		public void KeepOnLayer()
		{
			if (Root == null)
			{
				return;
			}
			int count = Root.GetComponentsInChildren<Transform>(true).Length;
			if (count != layered)
			{
				SetLayer();
			}
		}

		private void SetLayer()
		{
			Transform[] parts = Root.GetComponentsInChildren<Transform>(true);
			foreach (Transform part in parts)
			{
				part.gameObject.layer = DrawLayer;
			}
			layered = parts.Length;
		}

		/// <summary>Takes it off the stage, and lets go of the fight's sheets no other battlefield on a stage uses (BattlefieldSprites.Release).</summary>
		public void Dispose()
		{
			BattlefieldSprites.Release(sheets);
			sheets.Clear();
			if (Root != null)
			{
				Root.SetActive(false);
				Gone(Root);
			}
			Root = null;
			Template = null;
			edges.Clear();
			props.Clear();
		}

		private static void Gone(UnityEngine.Object thing)
		{
			if (thing == null)
			{
				return;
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
