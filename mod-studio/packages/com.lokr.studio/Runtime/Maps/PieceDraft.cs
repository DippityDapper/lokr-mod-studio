using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Adventures;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>Where a mod's spawnable pieces are, as the game finds them: a folder assets/scenario/&lt;Name&gt;/ with a piece.json (ScenePieces.File), at the mod's root or in a package.</summary>
	public static class PieceFiles
	{
		/// <summary>The mod's spawnable pieces, by name (their folder's), in name order.</summary>
		public static List<ModContentFile> Of(string modRoot)
		{
			List<ModContentFile> found = new List<ModContentFile>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ModFolders.In(modRoot, Path.Combine(ModFolders.Assets, MapDraft.Folder)))
			{
				foreach (string file in Directory.GetFiles(folder, ScenePieces.File, SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					string id = Path.GetFileName(Path.GetDirectoryName(file));
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModContentFile { Id = id, Path = Path.GetFullPath(file) });
					}
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The folder of one of the mod's pieces: the one it has, else assets/scenario/&lt;name&gt;/ at its root.</summary>
		public static string FolderOf(string modRoot, string id)
		{
			string file = Of(modRoot).FirstOrDefault(f => f.Id == id)?.Path;
			return file != null ? Path.GetDirectoryName(file) : Path.Combine(modRoot, ModFolders.Assets, MapDraft.Folder, id);
		}

		/// <summary>Whether a name is taken by a folder of the mod's scenario (a map's, a piece's, a marker's or any other spec file's): one folder is one thing.</summary>
		public static bool Taken(string modRoot, string id)
		{
			return !string.IsNullOrEmpty(modRoot) && ModFolders.In(modRoot, Path.Combine(ModFolders.Assets, MapDraft.Folder)).Any(folder => Directory.GetDirectories(folder).Any(d => string.Equals(Path.GetFileName(d), id, StringComparison.OrdinalIgnoreCase)));
		}
	}

	/// <summary>One of a mod's spawnable pieces being changed (assets/scenario/&lt;Name&gt;/piece.json: a map's piece's settings without its id, place or group, ScenePieces.FileKeys), held as the one piece of a map in memory (Host: drawn on the map board's stage by the game's builder at the origin, changed by the same steps, one step of Undo each); checked by the game's pieces' rules for a piece.json (ScenePieces.Check); Save writes piece.json and the pictures read this session into its folder, whole or not at all.</summary>
	public sealed class PieceDraft
	{
		/// <summary>The map the piece is held on (its folder the piece's, so its pictures are found there first, as the game finds a piece.json's).</summary>
		public MapDraft Host { get; }

		/// <summary>Its name: its folder's, which quests and fights spawn it by.</summary>
		public string Id { get; }

		/// <summary>The mod's folder.</summary>
		public string ModRoot => Host.ModRoot;

		/// <summary>Its file.</summary>
		public string FilePath => Path.Combine(Host.FolderPath, ScenePieces.File);

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew => Host.IsNew;

		/// <summary>Whether it differs from what was last saved.</summary>
		public bool Unsaved => Host.Unsaved;

		private PieceDraft(MapDraft host, string id)
		{
			Host = host;
			Id = id;
		}

		/// <summary>The piece's settings as they are now (the host map's one piece).</summary>
		public JSONNode Piece => Host.Map.PieceOf(Id);

		/// <summary>One of the mod's pieces read from its piece.json; throws FormatException when it isn't a JSON object.</summary>
		public static PieceDraft Open(string modRoot, string id)
		{
			string folder = PieceFiles.FolderOf(modRoot, id);
			JSONNode read = JSONNode.Parse(JsonText.StripComments(File.ReadAllText(Path.Combine(folder, ScenePieces.File))));
			if (read == null || !read.IsObject)
			{
				throw new FormatException(ScenePieces.File + " is a JSON object of a piece's settings");
			}
			return new PieceDraft(MapDraft.InFolder(modRoot, id, folder, Held(id, read), false), id);
		}

		/// <summary>A new piece of the mod's own (not written until saved): empty, showing nothing until a picture, an effect or a sound is given.</summary>
		public static PieceDraft New(string modRoot, string id)
		{
			return new PieceDraft(MapDraft.InFolder(modRoot, id, PieceFiles.FolderOf(modRoot, id), Held(id, new JSONObject()), true), id);
		}

		/// <summary>The piece's settings as piece.json holds them: its own, without the id and place the host map gives it.</summary>
		public JSONNode FileJson()
		{
			JSONNode piece = Piece?.Clone() ?? new JSONObject();
			piece.Remove("id");
			piece.Remove("position");
			return piece;
		}

		/// <summary>The piece.json text: its settings, one to a line.</summary>
		public string FileText()
		{
			List<KeyValuePair<string, JSONNode>> pairs = FileJson().Linq.ToList();
			return pairs.Count == 0 ? "{}\n" : "{\n" + string.Join(",\n", pairs.Select(p => "\t" + JsonText.Quote(p.Key) + ": " + MapSpec.Inline(p.Value))) + "\n}\n";
		}

		/// <summary>What the game's pieces' rules find in it as a piece.json (ScenePieces.Check, its click's by the map's rules), a picture found as the game finds one.</summary>
		public List<string> Problems()
		{
			ModScenery.Register();
			return ScenePieces.Check(JSONNode.Parse(FileText()), true, null, new MapPictures(Host).PieceProblem);
		}

		/// <summary>Writes piece.json and the pictures read this session into its folder, whole or not at all (ModChange), and raises the mod's gameApi to 3.31; the files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = FileText();
			List<string> stale = new List<string>();
			List<(string path, byte[] bytes)> files = Host.PictureFiles(stale);
			List<string> writes = files.Select(f => f.path).Concat(new[] { file }).ToList();
			ModChange.Run(writes, stale, ModRoot, change =>
			{
				foreach (string gone in stale)
				{
					change.Delete(gone);
				}
				change.Write(file, text);
				foreach ((string path, byte[] bytes) in files)
				{
					change.WriteBytes(path, bytes);
				}
			});
			Host.MarkSaved();
			MapSpec format = new MapSpec { scenery = new JSONArray() };
			MapDraft.NeedsFormatApi(ModRoot, format);
			StudioEvents.Raise("piece.saved", ("piece", Id));
			return writes.Concat(stale).ToList();
		}

		private static MapSpec Held(string id, JSONNode piece)
		{
			JSONNode held = piece.Clone();
			held["id"] = id;
			held["position"] = MapDraft.Point(Vector2.zero);
			JSONArray scenery = new JSONArray();
			scenery.Add(held);
			return new MapSpec { plain = new JSONBool(true), bounds = new Rect(-2.5f, -1f, 5f, 3.5f), scenery = scenery };
		}
	}
}
