using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>Patches of the game's own content as the game merges them (name.patch.json, ContentPatch): the patch making a block of the game's what the mod has, holding only what differs (Diff: keys changed or added, objects patched key by key, lists of entries with ids patched entry by entry, "$remove" for what was taken out, a list whose order changed stated again whole; with DiffAppending, values only added at a plain list's end said under "$append") or every key of it (Whole: the same id replaced as a whole, keys only the game's has taken out), and the game's own merge to read one back.</summary>
	public static class GamePatch
	{
		/// <summary>The directive listing what a patch takes out.</summary>
		public const string Remove = ContentPatch.RemoveDirective;

		/// <summary>The patch making the game's object the mod's, with only what differs: empty when they hold the same.</summary>
		public static JSONObject Diff(JSONNode game, JSONNode mod)
		{
			return Patch(game, mod, false, false);
		}

		/// <summary>As Diff, but a list of plain values that only gained values at its end (the game's kept in order, the new ones neither repeated nor the game's) says just those under "$append" (ContentPatch: added to the game's list as it is then), so the patch keeps adding them when the game's list changes.</summary>
		public static JSONObject DiffAppending(JSONNode game, JSONNode mod)
		{
			return Patch(game, mod, false, true);
		}

		/// <summary>The patch making the game's object the mod's, stating every key the mod's has (objects the two share patched so in turn) and taking out every key only the game's has: the same id replaced as a whole.</summary>
		public static JSONObject Whole(JSONNode game, JSONNode mod)
		{
			return Patch(game, mod, true, false);
		}

		/// <summary>A JSON text with a patch merged in as the game merges it (ContentPatch.Apply); throws FormatException when either can't be read.</summary>
		public static string Apply(string game, string patch)
		{
			return ContentPatch.Apply(game, patch);
		}

		/// <summary>A tree with a patch merged in as the game merges it (a copy; the game's tree is left as it is).</summary>
		public static JSONNode Apply(JSONNode game, JSONNode patch)
		{
			return CharacterJson.Read(ContentPatch.Apply(CharacterJson.Write(game), CharacterJson.Write(patch)));
		}

		/// <summary>Whether two trees hold the same JSON: objects key by key in any order, lists in their order, numbers by value.</summary>
		public static bool Same(JSONNode a, JSONNode b)
		{
			if (CharacterJson.Missing(a) || CharacterJson.Missing(b))
			{
				return CharacterJson.Missing(a) && CharacterJson.Missing(b);
			}
			if (a.IsObject || b.IsObject)
			{
				return a.IsObject && b.IsObject && a.Count == b.Count && a.Linq.All(pair => b.HasKey(pair.Key) && Same(pair.Value, b[pair.Key]));
			}
			if (a.IsArray || b.IsArray)
			{
				if (!a.IsArray || !b.IsArray || a.Count != b.Count)
				{
					return false;
				}
				List<JSONNode> left = a.Children.ToList();
				List<JSONNode> right = b.Children.ToList();
				return left.Zip(right, Same).All(same => same);
			}
			if (a.IsNumber && b.IsNumber)
			{
				return Math.Abs(a.AsDouble - b.AsDouble) < 1e-9;
			}
			if (a.IsBoolean && b.IsBoolean)
			{
				return a.AsBool == b.AsBool;
			}
			if (a.IsNull || b.IsNull)
			{
				return a.IsNull && b.IsNull;
			}
			return a.IsString == b.IsString && a.Value == b.Value;
		}

		/// <summary>Whether a patch holds nothing but empty objects (it changes nothing).</summary>
		public static bool Empty(JSONNode patch)
		{
			return CharacterJson.Missing(patch) || patch.IsObject && patch.Linq.All(pair => pair.Value.IsObject && Empty(pair.Value));
		}

		/// <summary>The key every entry of both lists is known by, as the game looks for it (ContentPatch.IdKeys: entries merged by it), or null when they aren't lists of entries with one.</summary>
		public static string IdKey(JSONNode game, JSONNode mod)
		{
			List<JSONNode> entries = game.Children.Concat(mod.Children).ToList();
			if (entries.Count == 0 || entries.Any(e => !e.IsObject))
			{
				return null;
			}
			return ContentPatch.IdKeys.FirstOrDefault(key => entries.All(e => e.HasKey(key)));
		}

		private static JSONObject Patch(JSONNode game, JSONNode mod, bool whole, bool appending)
		{
			JSONObject patch = new JSONObject();
			JSONObject removed = new JSONObject();
			JSONObject appended = new JSONObject();
			bool gameObject = !CharacterJson.Missing(game) && game.IsObject;
			if (gameObject)
			{
				foreach (KeyValuePair<string, JSONNode> pair in game.Linq.Where(p => !mod.HasKey(p.Key)))
				{
					removed[pair.Key] = true;
				}
			}
			foreach (KeyValuePair<string, JSONNode> pair in mod.Linq)
			{
				if (pair.Key == ContentPatch.RemoveDirective || pair.Key == ContentPatch.AppendDirective)
				{
					continue;
				}
				JSONNode had = gameObject && game.HasKey(pair.Key) ? game[pair.Key] : null;
				if (CharacterJson.Missing(had))
				{
					patch[pair.Key] = pair.Value.Clone();
					continue;
				}
				if (!whole && Same(had, pair.Value))
				{
					continue;
				}
				if (had.IsObject && pair.Value.IsObject)
				{
					JSONObject inner = Patch(had, pair.Value, whole, appending);
					if (whole || inner.Count > 0)
					{
						patch[pair.Key] = inner;
					}
					continue;
				}
				if (had.IsArray && pair.Value.IsArray && IdKey(had, pair.Value) is string idKey)
				{
					List(had, pair.Value, idKey, pair.Key, patch, removed, whole, appending);
					continue;
				}
				if (appending && !whole && Added(had, pair.Value) is JSONArray added)
				{
					appended[pair.Key] = added;
					continue;
				}
				patch[pair.Key] = pair.Value.Clone();
			}
			if (appended.Count > 0)
			{
				patch[ContentPatch.AppendDirective] = appended;
			}
			if (removed.Count > 0)
			{
				JSONObject ordered = new JSONObject();
				ordered[Remove] = removed;
				foreach (KeyValuePair<string, JSONNode> pair in patch.Linq.ToList())
				{
					ordered[pair.Key] = pair.Value;
				}
				return ordered;
			}
			return patch;
		}

		/// <summary>A list of entries with ids, as the game merges one by id: each entry that differs patched by its id (new ones added at the end), those taken out removed by id; a list whose order changed, or that holds an id twice, has every entry the game's had removed and is stated again whole.</summary>
		/// <summary>The values a list of plain values gained at its end (the game's all kept, in order, before them; none of them repeated or the game's), or null when it changed otherwise.</summary>
		private static JSONArray Added(JSONNode game, JSONNode mod)
		{
			if (!game.IsArray || !mod.IsArray || mod.Count <= game.Count || game.Children.Concat(mod.Children).Any(v => v.IsObject || v.IsArray))
			{
				return null;
			}
			List<JSONNode> had = game.Children.ToList();
			List<JSONNode> now = mod.Children.ToList();
			if (!had.Zip(now, Same).All(same => same))
			{
				return null;
			}
			List<JSONNode> extra = now.Skip(had.Count).ToList();
			HashSet<string> seen = new HashSet<string>(had.Select(v => v.ToString()), StringComparer.Ordinal);
			JSONArray added = new JSONArray();
			foreach (JSONNode value in extra)
			{
				if (!seen.Add(value.ToString()))
				{
					return null;
				}
				added.Add(value.Clone());
			}
			return added;
		}

		private static void List(JSONNode game, JSONNode mod, string idKey, string key, JSONObject patch, JSONObject removed, bool whole, bool appending)
		{
			List<string> had = game.Children.Select(e => e[idKey].Value).ToList();
			List<string> now = mod.Children.Select(e => e[idKey].Value).ToList();
			List<string> kept = had.Where(now.Contains).ToList();
			List<string> gone = had.Where(id => !now.Contains(id)).ToList();
			bool unique = had.Distinct().Count() == had.Count && now.Distinct().Count() == now.Count;
			int lastKept = now.FindLastIndex(kept.Contains);
			bool inOrder = unique && now.Where(kept.Contains).SequenceEqual(kept) && now.Select((id, at) => (id, at)).Where(p => !kept.Contains(p.id)).All(p => p.at > lastKept);
			JSONArray changed = new JSONArray();
			if (!inOrder || whole)
			{
				JSONArray all = new JSONArray();
				foreach (string id in had.Distinct())
				{
					all.Add(id);
				}
				if (all.Count > 0)
				{
					removed[key] = all;
				}
				if (mod.Count > 0)
				{
					patch[key] = mod.Clone();
				}
				return;
			}
			foreach (JSONNode entry in mod.Children)
			{
				string id = entry[idKey].Value;
				JSONNode was = game.Children.FirstOrDefault(e => e[idKey].Value == id);
				if (CharacterJson.Missing(was))
				{
					changed.Add(entry.Clone());
					continue;
				}
				JSONObject inner = Patch(was, entry, false, appending);
				if (inner.Count == 0)
				{
					continue;
				}
				JSONObject keyed = new JSONObject();
				keyed[idKey] = id;
				foreach (KeyValuePair<string, JSONNode> pair in inner.Linq)
				{
					keyed[pair.Key] = pair.Value;
				}
				changed.Add(keyed);
			}
			if (changed.Count > 0)
			{
				patch[key] = changed;
			}
			if (gone.Count > 0)
			{
				JSONArray ids = new JSONArray();
				foreach (string id in gone)
				{
					ids.Add(id);
				}
				removed[key] = ids;
			}
		}
	}
}
