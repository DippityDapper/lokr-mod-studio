using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Import
{
	/// <summary>The prototype Lab's atlas projects (the archived kit's importer, ported: LokrAtlasLab/&lt;id&gt;/ with atlas.json, its background, nodes/&lt;node&gt;/ pictures, music/ and localizations/), which the Lab's own patches drew on the atlas, as the game's atlases, in the files the atlas screen opens: an Owner atlas an atlas of its own (atlases/&lt;id&gt;.json as the game writes one, AtlasConfig.Write: its art at the size the Lab fitted it into its camera's box, the box, order, music and name); an Extension its polaroids added to the game's atlas (atlases/main.patch.json, what differs from the game's, as the atlas screen writes it) or to the Owner atlas it names (that atlas's own file when it comes in the same import, else atlases/&lt;that id&gt;.patch.json); each node with an adventure a polaroid of that adventure (as its import names it) where the Lab stood it, in the forest's look when it has no picture (LabLook), its pictures (unlocked, locked, beaten) its art as PNGs in art/atlases/&lt;atlas&gt;/, its required node the adventure it's unlocked by, its brief text and pictures its adventure's (ADVENTURE_BRIEF_&lt;adventure&gt;_TITLE, _DESCRIPTION, Asst_MapPreview_&lt;adventure&gt;, Asst_SlotAdventure_&lt;adventure&gt;).</summary>
	public static class LabAtlases
	{
		/// <summary>The Lab's id for the game's own atlas, which an Extension adds to unless it names another.</summary>
		public const string Vanilla = "vanilla";

		/// <summary>The look a Lab polaroid without a picture of its own is drawn in, as it was on the Lab's atlas (the game's old default, the forest's); one with a picture names none (only its picture, with the game's shared parts).</summary>
		public const string LabLook = "forest";

		/// <summary>The middle of the game's atlas table (the origin of the atlas data's units) in the atlas scene's units, where the Lab stood polaroids on the game's atlas from: the scene's camera box less the game's main atlas's box (measured for the kit, 2026-11-16).</summary>
		public static readonly Vector2 TableMiddle = new Vector2(-8.4792f, -3.1231f);

		/// <summary>The Lab's camera bounds of an atlas whose file has none (its new atlases').</summary>
		private static readonly float[] DefaultBounds = { -10f, -6f, 10f, 6f };

		/// <summary>The id an atlas project's import gives its atlas (another project's Extension names it by its folder): its folder's id made a legal one (lab_ before one that doesn't start with a letter), with _lab after the game atlas's own id.</summary>
		public static string IdOf(string folderId)
		{
			string id = ImportScan.ModId(LabProjects.Ids(folderId)).Replace('-', '_').Replace('.', '_');
			id = id.Length > 0 && id[0] >= 'a' && id[0] <= 'z' ? id : "lab_" + id;
			return id == AtlasConfig.MainId ? id + "_lab" : id;
		}

		/// <summary>What an atlas project becomes: the file its polaroids go in (relative to the mod), the atlas they go on (null: one of its own; main: the game's; else a Lab Owner atlas's id), an atlas of its own's settings, the polaroids, the pictures and music written, the texts and the notes said.</summary>
		private sealed class Conversion
		{
			public string file;

			public string target;

			public AtlasConfig.Atlas atlas;

			public readonly List<AtlasConfig.Polaroid> polaroids = new List<AtlasConfig.Polaroid>();

			public readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);

			public readonly List<(string language, string key, string text)> texts = new List<(string, string, string)>();

			public readonly List<string> notes = new List<string>();
		}

		/// <summary>Adds an atlas project's piece to a pack: what it becomes, or why it can't be taken.</summary>
		internal static void Add(ImportPack pack, string folder)
		{
			string id = IdOf(Path.GetFileName(folder));
			ImportItem item = OldPacks.Add(pack, ImportKind.Atlas, id, folder, OldPacks.Files(folder, true).ToArray());
			item.Stem = id;
			JSONNode lab = Read(folder);
			if (lab == null)
			{
				item.Problem = File.Exists(Path.Combine(folder, "atlas.json")) ? StudioText.Get("import.why.lab_atlas_unreadable") : StudioText.Get("import.why.lab_no_atlas");
				item.Ticked = false;
				return;
			}
			Conversion made;
			try
			{
				made = Convert(lab, id, folder);
			}
			catch (FormatException exception)
			{
				item.Problem = exception.Message;
				item.Ticked = false;
				return;
			}
			item.Atlases.Add(made.target ?? id);
			item.Owns.Add(made.file);
			item.Notes.AddRange(made.notes);
			item.Say = (into, notes) =>
			{
				string polaroids = StudioText.Plural("import.polaroids", made.polaroids.Count);
				string file = FileOf(into, made);
				return made.target == null ? StudioText.Get("import.becomes.atlas_own", ("id", id), ("file", file), ("polaroids", polaroids)) : made.target == AtlasConfig.MainId ? StudioText.Get("import.becomes.atlas_game", ("file", file), ("polaroids", polaroids)) : StudioText.Get("import.becomes.atlas_other", ("atlas", made.target), ("file", file), ("polaroids", polaroids));
			};
			item.Fill = output =>
			{
				string file = FileOf(pack, made);
				if (made.target == null || made.polaroids.Count > 0)
				{
					output.Files.TryGetValue(file, out (byte[] bytes, ImportItem item) had);
					string text = made.target == null ? Own(made, had.bytes) : made.target == AtlasConfig.MainId ? GameAtlas(pack, made, had.bytes) : file == made.file ? Addition(made, had.bytes) : Added(made, had.bytes);
					output.Files[file] = (Encoding.UTF8.GetBytes(text), had.item ?? item);
				}
				foreach (KeyValuePair<string, byte[]> picture in made.files)
				{
					output.Files[picture.Key] = (picture.Value, item);
				}
				foreach ((string language, string key, string line) in made.texts)
				{
					output.AddText(language, key, line, item);
				}
			};
		}

		/// <summary>The file an atlas project's polaroids go in for the mod its pack goes into: an addition to a Lab Owner atlas coming in the same pack goes into that atlas's own file.</summary>
		private static string FileOf(ImportPack pack, Conversion made)
		{
			if (made.target == null || made.target == AtlasConfig.MainId)
			{
				return made.file;
			}
			bool together = pack.Items.Any(i => i.Kind == ImportKind.Atlas && i.Taken && i.Stem == made.target && i.Owns.Contains(AtlasDraft.Folder + "/" + made.target + ".json"));
			return together ? AtlasDraft.Folder + "/" + made.target + ".json" : made.file;
		}

		private static JSONNode Read(string folder)
		{
			string file = Path.Combine(folder, "atlas.json");
			try
			{
				JSONNode lab = File.Exists(file) ? CharacterJson.Read(OldPacks.ReadText(file)) : null;
				return !CharacterJson.Missing(lab) && lab.IsObject ? lab : null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		private static bool IsExtension(JSONNode lab)
		{
			return string.Equals(lab["mode"].Value, "extension", StringComparison.OrdinalIgnoreCase);
		}

		private static string TargetOf(JSONNode lab)
		{
			return string.IsNullOrEmpty(lab["targetAtlasId"].Value) ? Vanilla : lab["targetAtlasId"].Value;
		}

		/// <summary>An atlas's camera bounds in the Lab's units (minX, minY, maxX, maxY; inverted sides swapped), the Lab's default box when its file has none.</summary>
		private static float[] BoundsOf(JSONNode lab)
		{
			JSONNode box = lab["bounds"];
			if (!box.IsObject || !new[] { "minX", "minY", "maxX", "maxY" }.All(k => box.HasKey(k) && box[k].IsNumber))
			{
				return DefaultBounds;
			}
			return new[] { Math.Min(box["minX"].AsFloat, box["maxX"].AsFloat), Math.Min(box["minY"].AsFloat, box["maxY"].AsFloat), Math.Max(box["minX"].AsFloat, box["maxX"].AsFloat), Math.Max(box["minY"].AsFloat, box["maxY"].AsFloat) };
		}

		private static Vector2 MiddleOf(float[] bounds)
		{
			return new Vector2((bounds[0] + bounds[2]) / 2f, (bounds[1] + bounds[3]) / 2f);
		}

		/// <summary>The Lab's atlas projects beside this one, by folder id: the other projects of its folder and of every mod's LokrAtlasLab/ (the Lab read them all), with their files.</summary>
		private static Dictionary<string, JSONNode> Others(string folder)
		{
			Dictionary<string, JSONNode> others = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			string parent = Path.GetDirectoryName(folder);
			List<string> roots = new List<string> { parent };
			string mods = string.Equals(Path.GetFileName(parent), "LokrAtlasLab", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(Path.GetDirectoryName(parent)) : null;
			if (mods != null && Directory.Exists(mods))
			{
				roots.AddRange(OldPacks.SafeFolders(mods).Select(m => Path.Combine(m, "LokrAtlasLab")).Where(Directory.Exists));
			}
			foreach (string project in roots.Distinct().SelectMany(OldPacks.SafeFolders).OrderBy(d => d, StringComparer.Ordinal))
			{
				JSONNode file = Path.GetFullPath(project) == Path.GetFullPath(folder) ? null : Read(project);
				if (file != null && !others.ContainsKey(Path.GetFileName(project)))
				{
					others[Path.GetFileName(project)] = file;
				}
			}
			return others;
		}

		private static Conversion Convert(JSONNode lab, string id, string folder)
		{
			Conversion made = new Conversion();
			Dictionary<string, JSONNode> others = Others(folder);
			Vector2 origin;
			List<JSONNode> reference;
			string pictures;
			if (IsExtension(lab))
			{
				string target = TargetOf(lab);
				if (target == Vanilla)
				{
					made.target = AtlasConfig.MainId;
					origin = TableMiddle;
					made.file = AtlasDraft.Folder + "/" + AtlasDraft.PatchFile;
				}
				else if (others.TryGetValue(target, out JSONNode owner) && !IsExtension(owner))
				{
					made.target = IdOf(target);
					origin = MiddleOf(BoundsOf(owner));
					made.file = AtlasDraft.Folder + "/" + made.target + Ironhide.Legends.Model.Content.ContentFileSystem.PatchSuffix + ".json";
				}
				else
				{
					throw new FormatException(StudioText.Get("import.why.lab_atlas_target", ("target", target)));
				}
				pictures = made.target;
				reference = others.Where(o => o.Key == target || (IsExtension(o.Value) && TargetOf(o.Value) == target)).SelectMany(o => o.Value["nodes"].Children).ToList();
			}
			else
			{
				float[] bounds = BoundsOf(lab);
				origin = MiddleOf(bounds);
				made.file = AtlasDraft.Folder + "/" + id + ".json";
				made.atlas = new AtlasConfig.Atlas { id = id, order = lab["displayOrder"].IsNumber ? lab["displayOrder"].AsInt : 0 };
				made.atlas.bounds = new[] { LabAdventures.Rounded(bounds[0] - origin.x), LabAdventures.Rounded(bounds[1] - origin.y), LabAdventures.Rounded(bounds[2] - origin.x), LabAdventures.Rounded(bounds[3] - origin.y) };
				Background(lab, folder, bounds, made);
				made.atlas.music = Music(lab["music"].Value, id, folder, made);
				string name = DisplayName(folder);
				made.texts.Add((TextLanguages.English, AtlasConfig.NameKeyOf(id), string.IsNullOrWhiteSpace(name) ? Path.GetFileName(folder) : name.Trim()));
				string folderId = Path.GetFileName(folder);
				pictures = id;
				reference = others.Where(o => IsExtension(o.Value) && TargetOf(o.Value) == folderId).SelectMany(o => o.Value["nodes"].Children).ToList();
			}
			List<JSONNode> nodes = lab["nodes"].Children.Where(n => n.IsObject && !string.IsNullOrEmpty(n["nodeId"].Value)).ToList();
			Dictionary<string, JSONNode> byNode = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			foreach (JSONNode node in nodes.Concat(reference).Where(n => n.IsObject && !string.IsNullOrEmpty(n["nodeId"].Value)))
			{
				if (!byNode.ContainsKey(node["nodeId"].Value))
				{
					byNode[node["nodeId"].Value] = node;
				}
			}
			Dictionary<string, Dictionary<string, string>> tables = LabAdventures.Tables(folder);
			foreach (JSONNode node in nodes)
			{
				string nodeId = node["nodeId"].Value;
				string labAdventure = node["adventureId"].Value;
				if (string.IsNullOrEmpty(labAdventure))
				{
					made.notes.Add(StudioText.Get("import.note.lab_node_no_adventure", ("node", nodeId)));
					continue;
				}
				string adventure = LabAdventures.NameOf(labAdventure);
				if (made.polaroids.Any(p => p.id == adventure))
				{
					made.notes.Add(StudioText.Get("import.note.lab_node_again", ("node", nodeId), ("adventure", adventure)));
					continue;
				}
				string Name(string kind) => AtlasDraft.Safe(pictures + "_" + adventure + "_" + kind);
				AtlasConfig.Polaroid polaroid = new AtlasConfig.Polaroid
				{
					id = adventure,
					position = new Vector2(LabAdventures.Rounded(node["x"].AsFloat - origin.x), LabAdventures.Rounded(node["y"].AsFloat - origin.y)),
					art = Picture(folder, node, "mapSprite", "map", pictures, Name("art"), made),
					lockedArt = Picture(folder, node, "mapSpriteLocked", "map_locked", pictures, Name("locked"), made),
					beatenArt = Picture(folder, node, "mapSpriteBeaten", "map_beaten", pictures, Name("won"), made)
				};
				if (polaroid.art == null && (polaroid.lockedArt != null || polaroid.beatenArt != null))
				{
					made.notes.Add(StudioText.Get("import.note.lab_node_no_art", ("node", nodeId)));
					foreach (string gone in new[] { polaroid.lockedArt, polaroid.beatenArt }.Where(n => n != null))
					{
						made.files.Remove(PicturePath(pictures, gone));
					}
					polaroid.lockedArt = polaroid.beatenArt = null;
				}
				polaroid.look = polaroid.art == null ? LabLook : null;
				string required = node["requiredNodeId"].Value;
				if (!string.IsNullOrEmpty(required))
				{
					if (!byNode.TryGetValue(required, out JSONNode gate))
					{
						made.notes.Add(StudioText.Get("import.note.lab_node_waits_missing", ("node", nodeId), ("required", required)));
					}
					else if (string.IsNullOrEmpty(gate["adventureId"].Value))
					{
						made.notes.Add(StudioText.Get("import.note.lab_node_waits_empty", ("node", nodeId), ("required", required)));
					}
					else
					{
						polaroid.unlockedBy = LabAdventures.NameOf(gate["adventureId"].Value);
					}
				}
				Brief(node, labAdventure, adventure, tables, made);
				Picture(folder, node, "sprite", "brief", pictures, AdventurePictures.BriefPrefix + adventure, made);
				if (Picture(folder, node, "slotSprite", "slot", pictures, AdventurePictures.SlotPrefix + adventure, made) == null && polaroid.art == null && Picture(folder, node, "sprite", "brief", pictures, AdventurePictures.SlotPrefix + adventure, made) != null)
				{
					made.notes.Add(StudioText.Get("import.note.lab_slot_brief", ("adventure", adventure)));
				}
				made.polaroids.Add(polaroid);
			}
			if (made.polaroids.Count == 0)
			{
				made.notes.Add(StudioText.Get("import.note.lab_no_polaroids"));
			}
			if (made.atlas != null)
			{
				made.atlas.polaroids.AddRange(made.polaroids);
			}
			return made;
		}

		/// <summary>An atlas of its own's file as the game writes one: its settings and polaroids, then the polaroids additions in the same import put in it earlier (none of the same adventure).</summary>
		private static string Own(Conversion made, byte[] had)
		{
			AtlasConfig.Atlas atlas = AtlasDraft.Read(made.atlas.id, AtlasConfig.Write(made.atlas), out List<string> _) ?? made.atlas;
			AtlasConfig.Atlas before = had == null ? null : AtlasDraft.Read(made.atlas.id, Encoding.UTF8.GetString(had), out List<string> _);
			foreach (AtlasConfig.Polaroid other in before?.polaroids.Where(p => atlas.polaroids.All(o => o.id != p.id)) ?? Enumerable.Empty<AtlasConfig.Polaroid>())
			{
				atlas.polaroids.Add(other);
			}
			return AtlasConfig.Write(atlas);
		}

		/// <summary>An addition to a Lab Owner atlas coming in the same import, put in that atlas's own file (its polaroids replacing those of the same adventure); an atlas of only them when the Owner's file isn't made yet.</summary>
		private static string Added(Conversion made, byte[] had)
		{
			AtlasConfig.Atlas atlas = (had == null ? null : AtlasDraft.Read(made.target, Encoding.UTF8.GetString(had), out List<string> _)) ?? new AtlasConfig.Atlas { id = made.target };
			Merge(atlas, made.polaroids);
			return AtlasConfig.Write(atlas);
		}

		/// <summary>An addition to a Lab Owner atlas of another mod's: a patch of that atlas holding its polaroids (the game merges them by adventure), with those another piece put in it earlier.</summary>
		private static string Addition(Conversion made, byte[] had)
		{
			AtlasConfig.Atlas atlas = new AtlasConfig.Atlas { id = made.target };
			JSONNode before = had == null ? null : CharacterJson.Read(Encoding.UTF8.GetString(had));
			if (!CharacterJson.Missing(before) && before.IsObject)
			{
				JSONObject whole = new JSONObject();
				whole["id"] = made.target;
				whole["polaroids"] = before["polaroids"];
				atlas = AtlasDraft.Read(made.target, CharacterJson.Write(whole), out List<string> _) ?? atlas;
			}
			Merge(atlas, made.polaroids);
			JSONObject patch = new JSONObject();
			patch["polaroids"] = CharacterJson.Read(AtlasConfig.Write(atlas))["polaroids"];
			return CharacterJson.Write(patch);
		}

		/// <summary>The game's atlas as the mod changes it, with the polaroids added (those of the same adventure replaced): the mod's patch as it is (another piece's of this import, else the mod's file), merged into the game's file, the polaroids added, and what differs from the game's written as the atlas screen writes it (GamePatch).</summary>
		private static string GameAtlas(ImportPack pack, Conversion made, byte[] had)
		{
			string game = AtlasDraft.GameAtlasText() ?? throw new InvalidOperationException(StudioText.Get("import.problem.no_game_atlas"));
			string patch = had != null ? Encoding.UTF8.GetString(had) : null;
			string onDisk = string.IsNullOrEmpty(pack.Target) ? null : AtlasFiles.PatchPath(pack.Target);
			if (patch == null && onDisk != null && File.Exists(onDisk))
			{
				patch = File.ReadAllText(onDisk);
			}
			string merged = patch == null ? game : GamePatch.Apply(game, patch);
			AtlasConfig.Atlas atlas = AtlasDraft.Read(AtlasConfig.MainId, merged, out List<string> problems) ?? throw new InvalidOperationException(string.Join("; ", problems));
			Merge(atlas, made.polaroids);
			return CharacterJson.Write(GamePatch.Diff(CharacterJson.Read(game), CharacterJson.Read(AtlasConfig.Write(atlas))));
		}

		/// <summary>Puts polaroids on an atlas: one of an adventure it has replaced in its place, the others added at the end.</summary>
		private static void Merge(AtlasConfig.Atlas atlas, List<AtlasConfig.Polaroid> polaroids)
		{
			foreach (AtlasConfig.Polaroid polaroid in polaroids)
			{
				int at = atlas.polaroids.FindIndex(p => p.id == polaroid.id);
				if (at >= 0)
				{
					atlas.polaroids[at] = polaroid;
				}
				else
				{
					atlas.polaroids.Add(polaroid);
				}
			}
		}

		/// <summary>An Owner atlas's art: its background image as a PNG (its name the atlas screen gives an atlas's art), at the pixels per unit the Lab drew it at (fitted whole inside its bounds); without one, said (the game draws a copy of its table there).</summary>
		private static void Background(JSONNode lab, string folder, float[] bounds, Conversion made)
		{
			string background = lab["background"].Value;
			string file = LabAdventures.Inside(folder, background);
			if (file == null)
			{
				made.notes.Add(string.IsNullOrEmpty(background) ? StudioText.Get("import.note.lab_atlas_no_art") : StudioText.Get("import.note.lab_atlas_art_gone", ("file", background)));
				return;
			}
			Vector2Int size = OldPacks.IsImage(file) ? LabAdventures.Size(file) : Vector2Int.zero;
			if (size.x < 1 || size.y < 1)
			{
				made.notes.Add(StudioText.Get("import.note.lab_atlas_art_gone", ("file", background)));
				return;
			}
			float width = Math.Min(bounds[2] - bounds[0], (bounds[3] - bounds[1]) * size.x / size.y);
			made.atlas.background = AtlasDraft.Safe(made.atlas.id + "_atlas");
			made.atlas.pixelsPerUnit = width > 0f ? LabAdventures.Rounded(size.x / width) : 0f;
			made.files[PicturePath(made.atlas.id, made.atlas.background)] = OldPacks.Png(file);
		}

		/// <summary>Where a picture of an atlas goes in the mod (art/atlases/&lt;atlas&gt;/&lt;name&gt;.png, where the atlas screen writes them).</summary>
		public static string PicturePath(string atlas, string name)
		{
			return ArtIcon.Folder + "/" + AtlasDraft.PicturesFolder + "/" + atlas + "/" + name + ".png";
		}

		/// <summary>A Lab music cue as an atlas's track: a WAV or OGG of the project's a track of the mod's own (music/&lt;atlas&gt;_&lt;file&gt;, where the atlas screen copies one), any other name one of the game's songs by name; null for none, and "stop" and a music group said (an atlas plays one track, else its own song).</summary>
		private static string Music(string cue, string id, string folder, Conversion made)
		{
			if (string.IsNullOrEmpty(cue))
			{
				return null;
			}
			if (string.Equals(cue, "stop", StringComparison.OrdinalIgnoreCase) || cue.StartsWith("DynamicSoundGroup", StringComparison.Ordinal))
			{
				made.notes.Add(StudioText.Get("import.note.lab_music_not_kept", ("music", cue)));
				return null;
			}
			string extension = Path.GetExtension(cue).ToLowerInvariant();
			if (!AtlasDraft.MusicExtensions.Contains(extension))
			{
				return cue;
			}
			string file = LabAdventures.Inside(folder, cue);
			if (file == null)
			{
				made.notes.Add(StudioText.Get("import.note.lab_music_gone", ("music", cue)));
				return null;
			}
			string track = AtlasDraft.Safe(id + "_" + Path.GetFileNameWithoutExtension(file));
			made.files[AtlasDraft.MusicFolder + "/" + track + extension] = File.ReadAllBytes(file);
			return track;
		}

		/// <summary>A node's picture (its field's file, else the Lab's own nodes/&lt;node&gt;/&lt;name&gt;.png when the field names one that moved) written as a PNG of the atlas's pictures; the image's name, or null when it has none.</summary>
		private static string Picture(string folder, JSONNode node, string field, string canonical, string atlas, string image, Conversion made)
		{
			string stored = node[field].Value;
			if (string.IsNullOrEmpty(stored))
			{
				return null;
			}
			string file = LabAdventures.Inside(folder, stored) ?? LabAdventures.Inside(folder, "nodes/" + node["nodeId"].Value + "/" + canonical + ".png");
			if (file == null || !OldPacks.IsImage(file))
			{
				made.notes.Add(StudioText.Get("import.note.lab_picture_gone", ("node", node["nodeId"].Value), ("file", stored)));
				return null;
			}
			made.files[PicturePath(atlas, image)] = OldPacks.Png(file);
			return image;
		}

		/// <summary>A node's brief as its adventure's: its English title and description (when it has them, they take the adventure's place, as the Lab merged them after the adventure's), and the Lab's translations of them, keyed by the Lab's adventure id.</summary>
		private static void Brief(JSONNode node, string labAdventure, string adventure, Dictionary<string, Dictionary<string, string>> tables, Conversion made)
		{
			foreach ((string part, string field, string key) in new[] { ("TITLE", "briefTitle", AtlasDraft.BriefTitleKey(adventure)), ("DESCRIPTION", "briefDescription", AtlasDraft.BriefTextKey(adventure)) })
			{
				if (!string.IsNullOrEmpty(node[field].Value))
				{
					made.texts.Add((TextLanguages.English, key, node[field].Value));
				}
				foreach (KeyValuePair<string, Dictionary<string, string>> table in tables.Where(t => t.Key != TextLanguages.English))
				{
					if (table.Value.TryGetValue("ADVENTURE_BRIEF_" + labAdventure + "_" + part, out string text) && text.Length > 0)
					{
						made.texts.Add((table.Key, key, text));
					}
				}
			}
		}

		/// <summary>The project's name in the Lab (its project.json's displayName), or null.</summary>
		private static string DisplayName(string folder)
		{
			string file = Path.Combine(folder, "project.json");
			try
			{
				JSONNode project = File.Exists(file) ? CharacterJson.Read(OldPacks.ReadText(file)) : null;
				return CharacterJson.Missing(project) ? null : project["displayName"].Value;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
