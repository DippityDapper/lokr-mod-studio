using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;
using UnityEngine;

namespace Lokr.Studio.Markers
{
	/// <summary>One of a mod's node markers being changed (assets/scenario/&lt;Name&gt;/marker.json, which a quest shows with "visual": "&lt;Name&gt;"): its states, each "Plays first…" (into) and "Then shows…" (picture) and a sound, the game's three (default, solved, escaped) and its own; its offset and size; its pictures in its folder. Checked by the game's ModMarkers.Check and Warnings and built by the game's ModMarkers.Build (the pictures it lacks said as the builder says them). Empty means empty: a new marker's states name no picture until one is given.</summary>
	public sealed class MarkerDraft : JsonDraft
	{
		private MarkerDraft(string modRoot, string id, string folder, JSONNode json, bool isNew) : base(modRoot, id, json, new OwnPictures(modRoot, folder), isNew)
		{
			Folder = folder;
			Pictures.Sharp = SharpOf(modRoot, json);
			Opened();
		}

		/// <summary>The marker's folder.</summary>
		public string Folder { get; }

		/// <summary>Its marker.json.</summary>
		public override string FilePath => Path.Combine(Folder, ModMarkers.File);

		/// <summary>Its states in file order (the game's reading, ModMarkers.States).</summary>
		public List<ModMarkers.State> States => ModMarkers.States(Json);

		/// <summary>Its offset from the node in map units ([0, 0] when it has none).</summary>
		public Vector2 Offset => Json.HasKey("offset") && Json["offset"].IsArray && Json["offset"].Count == 2 ? new Vector2(Json["offset"][0].AsFloat, Json["offset"][1].AsFloat) : Vector2.zero;

		/// <summary>Its size (1 when it has none).</summary>
		public float Scale => Json.HasKey("scale") && Json["scale"].IsNumber ? Json["scale"].AsFloat : 1f;

		/// <summary>One of the mod's markers read from its marker.json; throws FormatException when it isn't a JSON object.</summary>
		public static MarkerDraft Open(string modRoot, string id)
		{
			string folder = ScenarioFiles.FolderOf(modRoot, ModMarkers.File, id);
			JSONNode read = CharacterJson.Read(File.ReadAllText(Path.Combine(folder, ModMarkers.File)));
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				throw new FormatException(ModMarkers.File + " is a JSON object: {\"states\": {...}}");
			}
			return new MarkerDraft(modRoot, id, folder, read, false);
		}

		/// <summary>A new marker of the mod's own (not written until saved): the game's default state showing nothing until a picture is given.</summary>
		public static MarkerDraft New(string modRoot, string id)
		{
			JSONObject json = new JSONObject();
			JSONObject states = new JSONObject();
			states["default"] = new JSONObject();
			json["states"] = states;
			return new MarkerDraft(modRoot, id, ScenarioFiles.FolderOf(modRoot, ModMarkers.File, id), json, true);
		}

		/// <summary>What the game's rules find in it (ModMarkers.Check, then Warnings, then the pictures the game's builder can't find), each in the game's words; errors first.</summary>
		public List<(bool error, string text)> Problems()
		{
			List<(bool, string)> found = ModMarkers.Check(Json).Select(p => (true, p)).ToList();
			if (found.Count > 0)
			{
				return found;
			}
			found.AddRange(ModMarkers.Warnings(Json).Select(w => (false, w)));
			found.AddRange(PictureWarnings().Select(w => (false, w)));
			return found;
		}

		/// <summary>What the game's builder says of its pictures (a state's picture or into that isn't there), built here without keeping what it made.</summary>
		public List<string> PictureWarnings()
		{
			List<string> warnings = new List<string>();
			if (ModMarkers.Check(Json).Count > 0)
			{
				return warnings;
			}
			GameObject holder = new GameObject("Marker check") { hideFlags = HideFlags.HideAndDontSave };
			holder.SetActive(false);
			try
			{
				ModMarkers.Build(Shown(), Id, Pictures.Frames, warnings, holder.transform);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(holder);
			}
			return warnings;
		}

		/// <summary>Its marker.json as the preview builds it: its own, each state's sound left to Mod Studio's player (none of the game's sound system runs here).</summary>
		public JSONNode Shown()
		{
			JSONNode shown = Json.Clone();
			if (shown.HasKey("states") && shown["states"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> state in shown["states"].Linq.ToList())
				{
					if (state.Value.IsObject)
					{
						state.Value.Remove("sound");
					}
				}
			}
			return shown;
		}

		/// <summary>The state's settings by name, or null when it has none.</summary>
		public JSONNode State(string name)
		{
			return name != null && Json.HasKey("states") && Json["states"].IsObject && Json["states"].HasKey(name) ? Json["states"][name] : null;
		}

		/// <summary>Adds a state of this name (showing nothing until a picture is given), one step of Undo; false when it has one.</summary>
		public bool AddState(string name)
		{
			string typed = (name ?? "").Trim();
			if (typed.Length == 0 || State(typed) != null)
			{
				return false;
			}
			return Change(json =>
			{
				if (!json.HasKey("states") || !json["states"].IsObject)
				{
					json["states"] = new JSONObject();
				}
				json["states"][typed] = new JSONObject();
				return true;
			});
		}

		/// <summary>Takes a state off, one step of Undo.</summary>
		public bool RemoveState(string name)
		{
			return State(name) != null && Change(json =>
			{
				json["states"].Remove(name);
				return true;
			});
		}

		/// <summary>Sets one of a state's settings (picture, into, sound; null or blank takes it off), one step of Undo.</summary>
		public bool SetStateValue(string state, string key, string value)
		{
			if (State(state) == null)
			{
				return false;
			}
			string now = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
			return Change(json => SetName(json["states"][state], key, now));
		}

		/// <summary>Gives a state's picture or into a picture read from the modder's art (written into the marker's folder on Save), one step of Undo; its name, or null.</summary>
		public string UseStatePicture(string state, string key, Adventures.AtlasArt art, string stem)
		{
			return State(state) == null ? null : UsePicture(art, Id + "_" + state + (key == "into" ? "_into" : ""), (json, name) => SetName(json["states"][state], key, name));
		}

		/// <summary>Sets its offset from the node ([0, 0] takes it off), one step of Undo.</summary>
		public bool SetOffset(Vector2 offset)
		{
			return Change(json =>
			{
				if (Mathf.Approximately(offset.x, 0f) && Mathf.Approximately(offset.y, 0f))
				{
					bool had = json.HasKey("offset");
					json.Remove("offset");
					return had;
				}
				json["offset"] = Maps.MapDraft.Point(offset);
				return true;
			});
		}

		/// <summary>Sets its size (1 takes it off), one step of Undo.</summary>
		public bool SetScale(float scale)
		{
			return Change(json =>
			{
				if (Mathf.Approximately(scale, 1f))
				{
					bool had = json.HasKey("scale");
					json.Remove("scale");
					return had;
				}
				json["scale"] = Maps.MapDraft.Value(Mathf.Max(0.05f, scale));
				return true;
			});
		}

		/// <summary>The picture names its states use.</summary>
		public override HashSet<string> PicturesUsed()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			foreach (ModMarkers.State state in States)
			{
				if (!string.IsNullOrEmpty(state.picture))
				{
					used.Add(state.picture);
				}
				if (!string.IsNullOrEmpty(state.into))
				{
					used.Add(state.into);
				}
			}
			return used;
		}

		/// <summary>Raises the mod's gameApi to 3.31 (a marker of its own needs it) and says it was saved.</summary>
		protected override void AfterSave()
		{
			NeedsApi31(ModRoot);
			StudioEvents.Raise("marker.saved", ("marker", Id));
		}

		/// <summary>Whether a spec's pictures are drawn sharp: its "filter", else the mod's default.</summary>
		public static bool SharpOf(string modRoot, JSONNode spec)
		{
			if (spec != null && spec.IsObject && spec.HasKey(ModPictureFilter.Key) && spec[ModPictureFilter.Key].IsString)
			{
				return spec[ModPictureFilter.Key].Value == "point";
			}
			return Effects.SharpPixels.ModDefault(modRoot);
		}

		private static bool SetName(JSONNode node, string key, string name)
		{
			if (name == null)
			{
				if (!node.HasKey(key))
				{
					return false;
				}
				node.Remove(key);
				return true;
			}
			if (node.HasKey(key) && node[key].IsString && node[key].Value == name)
			{
				return false;
			}
			node[key] = name;
			return true;
		}
	}
}
