using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;
using Lokr.Studio.Markers;
using UnityEngine;

namespace Lokr.Studio.Comics
{
	/// <summary>One of a mod's comics being changed (assets/scenario/&lt;Name&gt;/comic.json, shown by a quest's {"comic": "&lt;Name&gt;"} step or its ShowComic helper): its pages in order, each a picture and the panels drawn over it one tap at a time, moved by dragging; the game's comic music on or off; its pictures in its folder. Checked by the game's ModComics.Check and built by the game's ModComics.Build (the pictures it lacks said as the builder says them), played by the game's ModComicController. Empty means empty: a new comic has no pages until a picture is given.</summary>
	public sealed class ComicDraft : JsonDraft
	{
		private ComicDraft(string modRoot, string id, string folder, JSONNode json, bool isNew) : base(modRoot, id, json, new OwnPictures(modRoot, folder), isNew)
		{
			Folder = folder;
			Pictures.Sharp = MarkerDraft.SharpOf(modRoot, json);
			Opened();
		}

		/// <summary>The comic's folder.</summary>
		public string Folder { get; }

		/// <summary>Its comic.json.</summary>
		public override string FilePath => Path.Combine(Folder, ModComics.File);

		/// <summary>Its pages as the game reads them (ModComics.Pages).</summary>
		public List<ModComics.Page> Pages => ModComics.Pages(Json);

		/// <summary>Whether the game's comic music plays while it shows (ModComics.Music).</summary>
		public bool Music => ModComics.Music(Json);

		/// <summary>How many taps it takes in all (each page's picture and its panels).</summary>
		public int Steps => Pages.Sum(p => p.Steps);

		/// <summary>One of the mod's comics read from its comic.json; throws FormatException when it isn't a JSON object.</summary>
		public static ComicDraft Open(string modRoot, string id)
		{
			string folder = ScenarioFiles.FolderOf(modRoot, ModComics.File, id);
			JSONNode read = CharacterJson.Read(File.ReadAllText(Path.Combine(folder, ModComics.File)));
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				throw new FormatException(ModComics.File + " is a JSON object: {\"pages\": [...]}");
			}
			return new ComicDraft(modRoot, id, folder, read, false);
		}

		/// <summary>A new comic of the mod's own (not written until saved): no pages until a picture is given.</summary>
		public static ComicDraft New(string modRoot, string id)
		{
			JSONObject json = new JSONObject();
			json["pages"] = new JSONArray();
			return new ComicDraft(modRoot, id, ScenarioFiles.FolderOf(modRoot, ModComics.File, id), json, true);
		}

		/// <summary>What the game's rules find in it (ModComics.Check, then the pictures the game's builder can't find), each in the game's words; errors first.</summary>
		public List<(bool error, string text)> Problems()
		{
			List<(bool, string)> found = ModComics.Check(Json).Select(p => (true, p)).ToList();
			if (found.Count > 0)
			{
				return found;
			}
			List<string> warnings = new List<string>();
			GameObject holder = new GameObject("Comic check") { hideFlags = HideFlags.HideAndDontSave };
			holder.SetActive(false);
			try
			{
				ModComics.Build(Json, Id, Pictures.Frames, warnings, holder.transform);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(holder);
			}
			found.AddRange(warnings.Select(w => (false, w)));
			return found;
		}

		/// <summary>The comic built by the game's own builder under parent (ModComics.Build: a ModComicController with its pages' pictures); what the builder said of missing pictures in warnings.</summary>
		public ModComicController Build(Transform parent, List<string> warnings)
		{
			GameObject built = ModComics.Build(Json, Id, Pictures.Frames, warnings, parent);
			return built.GetComponent<ModComicController>();
		}

		/// <summary>Adds a page showing a picture read from the modder's art (written into the comic's folder on Save), at the end or at a place, one step of Undo; its picture's name, or null.</summary>
		public string AddPage(Adventures.AtlasArt art, string stem, int at = -1)
		{
			return UsePicture(art, Id + "_" + Stem(stem, "page"), (json, name) =>
			{
				JSONObject page = new JSONObject();
				page["picture"] = name;
				Insert(PageList(json), page, at);
				return true;
			});
		}

		/// <summary>Gives a page its picture from the modder's art, one step of Undo; its name, or null.</summary>
		public string SetPagePicture(int page, Adventures.AtlasArt art, string stem)
		{
			return page < 0 || page >= Pages.Count ? null : UsePicture(art, Id + "_" + Stem(stem, "page"), (json, name) =>
			{
				PageList(json)[page]["picture"] = name;
				return true;
			});
		}

		/// <summary>Adds a panel over a page from the modder's art (drawn over it one tap at a time), at the end or at a place, one step of Undo; its name, or null.</summary>
		public string AddPanel(int page, Adventures.AtlasArt art, string stem, int at = -1)
		{
			return page < 0 || page >= Pages.Count ? null : UsePicture(art, Id + "_" + Stem(stem, "panel"), (json, name) =>
			{
				JSONNode held = PageList(json)[page];
				if (!held.HasKey("panels") || !held["panels"].IsArray)
				{
					held["panels"] = new JSONArray();
				}
				Insert((JSONArray)held["panels"], new JSONString(name), at);
				return true;
			});
		}

		/// <summary>Takes a page off, one step of Undo.</summary>
		public bool RemovePage(int page)
		{
			return page >= 0 && page < Pages.Count && Change(json =>
			{
				PageList(json).Remove(page);
				return true;
			});
		}

		/// <summary>Takes a panel off a page, one step of Undo.</summary>
		public bool RemovePanel(int page, int panel)
		{
			JSONArray panels = PanelsOf(Json, page);
			return panels != null && panel >= 0 && panel < panels.Count && Change(json =>
			{
				PanelsOf(json, page).Remove(panel);
				if (PanelsOf(json, page).Count == 0 && PageList(json)[page].HasKey("picture"))
				{
					PageList(json)[page].Remove("panels");
				}
				return true;
			});
		}

		/// <summary>Moves a page to another place (counted as it is before the move), one step of Undo; false when it stays where it is.</summary>
		public bool MovePage(int from, int to)
		{
			int count = Pages.Count;
			to = Mathf.Clamp(to, 0, count - 1);
			return from >= 0 && from < count && from != to && Change(json =>
			{
				Move(PageList(json), from, to);
				return true;
			});
		}

		/// <summary>Moves a panel to another place among its page's panels, one step of Undo.</summary>
		public bool MovePanel(int page, int from, int to)
		{
			JSONArray panels = PanelsOf(Json, page);
			if (panels == null)
			{
				return false;
			}
			to = Mathf.Clamp(to, 0, panels.Count - 1);
			return from >= 0 && from < panels.Count && from != to && Change(json =>
			{
				Move(PanelsOf(json, page), from, to);
				return true;
			});
		}

		/// <summary>Switches the game's comic music on (true) or off (false, the file's default, left out), one step of Undo.</summary>
		public bool SetMusic(bool on)
		{
			return Music != on && Change(json =>
			{
				if (on)
				{
					json["music"] = new JSONBool(true);
				}
				else
				{
					json.Remove("music");
				}
				return true;
			});
		}

		/// <summary>The picture names its pages and panels use.</summary>
		public override HashSet<string> PicturesUsed()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			foreach (ModComics.Page page in Pages)
			{
				if (!string.IsNullOrEmpty(page.picture))
				{
					used.Add(page.picture);
				}
				used.UnionWith(page.panels.Where(p => !string.IsNullOrEmpty(p)));
			}
			return used;
		}

		/// <summary>Raises the mod's gameApi to 3.31 (a comic of its own needs it) and says it was saved.</summary>
		protected override void AfterSave()
		{
			NeedsApi31(ModRoot);
			StudioEvents.Raise("comic.saved", ("comic", Id));
		}

		private static JSONArray PageList(JSONNode json)
		{
			if (!json.HasKey("pages") || !json["pages"].IsArray)
			{
				json["pages"] = new JSONArray();
			}
			return (JSONArray)json["pages"];
		}

		private static JSONArray PanelsOf(JSONNode json, int page)
		{
			if (!json.HasKey("pages") || !json["pages"].IsArray || page < 0 || page >= json["pages"].Count)
			{
				return null;
			}
			JSONNode held = json["pages"][page];
			return held.IsObject && held.HasKey("panels") && held["panels"].IsArray ? (JSONArray)held["panels"] : null;
		}

		private static void Insert(JSONArray list, JSONNode item, int at)
		{
			List<JSONNode> items = list.Children.ToList();
			items.Insert(at < 0 || at > items.Count ? items.Count : at, item);
			while (list.Count > 0)
			{
				list.Remove(0);
			}
			foreach (JSONNode each in items)
			{
				list.Add(each);
			}
		}

		private static void Move(JSONArray list, int from, int to)
		{
			List<JSONNode> items = list.Children.ToList();
			JSONNode moved = items[from];
			items.RemoveAt(from);
			items.Insert(to, moved);
			while (list.Count > 0)
			{
				list.Remove(0);
			}
			foreach (JSONNode each in items)
			{
				list.Add(each);
			}
		}

		private static string Stem(string stem, string kind)
		{
			string bare = Path.GetFileNameWithoutExtension((stem ?? "").TrimEnd(Path.DirectorySeparatorChar, '/'));
			return string.IsNullOrWhiteSpace(bare) ? kind : bare;
		}
	}
}
