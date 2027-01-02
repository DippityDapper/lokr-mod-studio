using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Heroes;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;

namespace Lokr.Studio.MapBuffs
{
	/// <summary>A map buff of a mod being changed on its screen, held as the game's file holds it ({id: {category, level, icon, visible, events}}, read by the game's MapModifierParser): a buff of the mod's own (mapmodifiers/&lt;id&gt;.json, or the file of the mod's holding it, its other buffs kept) or one of the game's changed by the mod (its patch of the game's file, only what differs from the game's, made by GamePatch; the mod's changes to the game's other buffs in that patch kept); its name and description in each language (the mod's strings, the keys the game names them by: MapHeroModifierDefinition.Name and Description), its own icon picture read from the modder's file (written into art/mapbuffs/ as a PNG on Save); its events (C# hooks) kept as they are; every change one step of Undo, and whether it differs from what was last saved.</summary>
	public sealed class MapBuffDraft
	{
		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		/// <summary>The side of the game's map buff icons, in pixels (the game's four are 64).</summary>
		public const int IconSide = ArtIcon.StatusSize;

		private sealed class Kept
		{
			public string entry;

			public Dictionary<string, string> texts;

			public Dictionary<string, ArtImage> pictures;
		}

		private readonly ModTexts modTexts;

		private Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private Dictionary<string, ArtImage> pictures = new Dictionary<string, ArtImage>(StringComparer.Ordinal);

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private string typing;

		private string saved;

		private MapBuffDraft(string modRoot, string id, JSONObject entry, GameMapBuff game, bool isNew)
		{
			ModRoot = modRoot;
			Id = id;
			Entry = entry;
			Game = game;
			IsNew = isNew;
			modTexts = ModTexts.Read(modRoot);
			saved = isNew ? null : State();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The buff's id (the key of its entry).</summary>
		public string Id { get; }

		/// <summary>Its entry as the game's file holds it (changed in place by the draft's changes).</summary>
		public JSONObject Entry { get; private set; }

		/// <summary>The game's buff it changes, or null for one of the mod's own.</summary>
		public GameMapBuff Game { get; }

		/// <summary>Whether it is one of the game's changed by the mod (saved as a patch of the game's file).</summary>
		public bool ChangesGame => Game != null;

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>The file it is saved into: the mod's file holding it (else mapmodifiers/&lt;id&gt;.json), or the mod's patch of the game's file.</summary>
		public string FilePath => ChangesGame ? MapBuffFiles.PatchPath(ModRoot, Game.File) : MapBuffFiles.PathOf(ModRoot, Id);

		/// <summary>The name its file goes by in the game's folder load (DataJson.Files: the game's file's for a patch).</summary>
		public string FileName => ChangesGame ? Game.File : Path.GetFileNameWithoutExtension(FilePath);

		/// <summary>The text key of its name, as the game names it.</summary>
		public string NameKey => new MapHeroModifierDefinition { id = Id }.Name;

		/// <summary>The text key of its description, as the game names it.</summary>
		public string DescriptionKey => new MapHeroModifierDefinition { id = Id }.Description;

		/// <summary>What it changes (its category: energyMod, luckMod, or one of the mod's own), or null.</summary>
		public string Category => Text(Entry["category"]);

		/// <summary>Its level in its category (the game's are -1, worse, and 1, better).</summary>
		public int Level => Entry.HasKey("level") && Entry["level"].IsNumber ? Entry["level"].AsInt : 0;

		/// <summary>The image its icon is (one of the game's buff icons, or one of the mod's own by name), or null for the game's plain icon.</summary>
		public string Icon => Text(Entry["icon"]);

		/// <summary>Whether it is visible (the game reads it, true unless false).</summary>
		public bool Visible => !Entry.HasKey("visible") || !Entry["visible"].IsBoolean || Entry["visible"].AsBool;

		/// <summary>Its events as its file names them: each event's name and the C# hook it runs ({"hook": name}), or the JSON it has instead.</summary>
		public List<(string name, string hook)> Events
		{
			get
			{
				JSONNode events = Entry["events"];
				if (CharacterJson.Missing(events) || !events.IsObject)
				{
					return new List<(string, string)>();
				}
				return events.Linq.Select(e => (e.Key, e.Value.IsObject && e.Value["hook"].IsString ? e.Value["hook"].Value : e.Value.ToString())).ToList();
			}
		}

		/// <summary>The image name its own icon picture goes by.</summary>
		public string OwnIconName => MapBuffFiles.OwnIconName(Id);

		/// <summary>One of the mod's own buffs, or one of the game's as the mod changes it, read from its file; throws FormatException when its file can't be read as the game's shape, or the game has no such buff.</summary>
		public static MapBuffDraft Open(string modRoot, string id, bool changesGame)
		{
			if (changesGame)
			{
				GameMapBuff game = MapBuffFiles.GameBuff(id) ?? throw new FormatException("the game has no map buff " + id);
				string patch = MapBuffFiles.PatchPath(modRoot, game.File);
				string merged = File.Exists(patch) ? GamePatch.Apply(game.FileText, File.ReadAllText(patch)) : game.FileText;
				JSONNode entry = CharacterJson.Read(merged)?[id];
				if (CharacterJson.Missing(entry) || !entry.IsObject)
				{
					throw new FormatException(Path.GetFileName(patch) + " takes the game's " + id + " out");
				}
				return new MapBuffDraft(modRoot, id, (JSONObject)entry.Clone(), game, false);
			}
			string path = MapBuffFiles.PathOf(modRoot, id);
			JSONNode root = CharacterJson.Read(File.ReadAllText(path)) ?? throw new FormatException(Path.GetFileName(path) + " isn't JSON");
			JSONNode own = root[id];
			if (!root.IsObject || CharacterJson.Missing(own) || !own.IsObject)
			{
				throw new FormatException(Path.GetFileName(path) + " has no map buff " + id);
			}
			return new MapBuffDraft(modRoot, id, (JSONObject)own.Clone(), null, false);
		}

		/// <summary>A new buff of the mod's own (not written until saved): empty (the game's first category at level 1, the game's plain icon), or a copy of one of the game's (its category, level, icon, visible and events), its English name given.</summary>
		public static MapBuffDraft New(string modRoot, string id, string copyOf = null, string name = null)
		{
			JSONObject entry = MapBuffFiles.GameBuff(copyOf)?.Entry as JSONObject;
			if (entry == null)
			{
				entry = new JSONObject();
				entry["category"] = MapBuffChecks.Categories.FirstOrDefault() ?? "";
				entry["level"] = 1;
			}
			MapBuffDraft draft = new MapBuffDraft(modRoot, id, entry, null, true);
			if (!string.IsNullOrWhiteSpace(name))
			{
				draft.texts[TextKey(draft.NameKey, TextLanguages.English)] = name.Trim();
			}
			return draft;
		}

		/// <summary>What the file it is saved into would hold now: the mod's file with its entry in (the file's other buffs kept), or the patch of the game's file holding only what differs (null when nothing does).</summary>
		public string FileText()
		{
			if (ChangesGame)
			{
				JSONNode merged = MergedGameFile();
				merged[Id] = Entry.Clone();
				JSONObject patch = GamePatch.Diff(CharacterJson.Read(Game.FileText), merged);
				return GamePatch.Empty(patch) ? null : CharacterJson.Write(patch);
			}
			JSONNode root = File.Exists(FilePath) ? CharacterJson.Read(File.ReadAllText(FilePath)) : null;
			JSONObject file = root != null && root.IsObject ? (JSONObject)root.Clone() : new JSONObject();
			file[Id] = Entry.Clone();
			return CharacterJson.Write(file);
		}

		/// <summary>Its file as the game would read it once saved: its own file, or the game's file with the patch merged in.</summary>
		public string ReadText()
		{
			string text = FileText();
			return ChangesGame ? text == null ? Game.FileText : GamePatch.Apply(Game.FileText, text) : text;
		}

		/// <summary>The file as the program's content reads it while unsaved (full path to text; a patch that holds nothing as an empty one, so it changes nothing), for the game's whole read.</summary>
		public Dictionary<string, string> Edits()
		{
			return new Dictionary<string, string>(StringComparer.Ordinal) { [FilePath] = FileText() ?? "{}\n" };
		}

		/// <summary>Sets what it changes (a category; blank: none).</summary>
		public void SetCategory(string category)
		{
			string now = (category ?? "").Trim();
			if ((Category ?? "") == now)
			{
				return;
			}
			Remember();
			if (now.Length == 0)
			{
				Entry.Remove("category");
			}
			else
			{
				Entry["category"] = now;
			}
			Done();
		}

		/// <summary>Sets its level in its category.</summary>
		public void SetLevel(int level)
		{
			if (Entry.HasKey("level") && Level == level)
			{
				return;
			}
			Remember();
			Entry["level"] = level;
			Done();
		}

		/// <summary>Gives it one of the game's icons or an image of the mod's own by name (null: the game's plain icon); a picture read this session for its own icon is dropped when another is given.</summary>
		public void SetIcon(string icon)
		{
			string now = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
			if (Icon == now)
			{
				return;
			}
			Remember();
			if (now == null)
			{
				Entry.Remove("icon");
			}
			else
			{
				Entry["icon"] = now;
			}
			if (now != OwnIconName)
			{
				pictures.Remove(OwnIconName);
			}
			Done();
		}

		/// <summary>Gives it an icon of its own from a picture of the modder's (made the game's icon size; written into the mod on Save, named OwnIconName).</summary>
		public void SetPicture(ArtImage image)
		{
			if (image == null)
			{
				return;
			}
			Remember();
			pictures[OwnIconName] = ArtIcon.Square(image, IconSide);
			Entry["icon"] = OwnIconName;
			Done();
		}

		/// <summary>Sets whether it is visible (true leaves the key out, as the game's four have it).</summary>
		public void SetVisible(bool visible)
		{
			if (Visible == visible)
			{
				return;
			}
			Remember();
			if (visible)
			{
				Entry.Remove("visible");
			}
			else
			{
				Entry["visible"] = false;
			}
			Done();
		}

		/// <summary>A text of the buff (its name, its description) in a language: as changed here (null when emptied), else as the mod has it, else null.</summary>
		public string Text(string key, string language)
		{
			return texts.TryGetValue(TextKey(key, language), out string changed) ? changed.Length == 0 ? null : changed : modTexts.Get(key, language);
		}

		/// <summary>Sets a text in a language (blank: none), a run of typing into one text one step of Undo.</summary>
		public void SetText(string key, string language, string text)
		{
			string now = string.IsNullOrWhiteSpace(text) ? "" : text;
			if ((Text(key, language) ?? "") == now)
			{
				return;
			}
			string run = TextKey(key, language);
			if (typing != run)
			{
				Remember();
				typing = run;
			}
			texts[run] = now;
			Changed?.Invoke();
		}

		/// <summary>Its own icon picture read this session, not saved yet, or null.</summary>
		public ArtImage Pending => Icon != null && pictures.TryGetValue(Icon, out ArtImage image) ? image : null;

		/// <summary>The mod's own image file its icon names (a PNG or JPEG in its art/ or assets/images/, as the game finds them), or null.</summary>
		public string PictureFile => AtlasFiles.PictureFile(ModRoot, Icon);

		/// <summary>Goes back one change; whether there was one.</summary>
		public bool Undo()
		{
			return Step(undo, redo);
		}

		/// <summary>Does the last change undone again; whether there was one.</summary>
		public bool Redo()
		{
			return Step(redo, undo);
		}

		/// <summary>Writes the buff into the mod, whole or not at all (ModChange): its file (one of the game's changed: the patch, or no patch when nothing differs), its own icon picture read this session as a PNG, and its texts. The files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = FileText();
			Dictionary<string, string> textFiles = TextFiles();
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			ArtImage picture = Pending;
			if (picture != null)
			{
				string path = PictureFile ?? Path.Combine(ModRoot, ArtIcon.Folder, MapBuffFiles.PicturesFolder, Icon + ".png");
				files.Add((path, ArtPng.Encode(picture, System.IO.Compression.CompressionLevel.Optimal)));
			}
			List<string> writes = files.Select(f => f.path).Concat(textFiles.Keys).ToList();
			List<string> deletes = new List<string>();
			if (text != null)
			{
				writes.Add(file);
			}
			else if (File.Exists(file))
			{
				deletes.Add(file);
			}
			ModChange.Run(writes, deletes, ModRoot, change =>
			{
				if (text != null)
				{
					change.Write(file, text);
				}
				foreach (string gone in deletes)
				{
					change.Delete(gone);
				}
				foreach ((string path, byte[] bytes) in files)
				{
					change.WriteBytes(path, bytes);
				}
				foreach (KeyValuePair<string, string> table in textFiles)
				{
					change.Write(table.Key, table.Value);
				}
			});
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				modTexts.Set(parts[0], parts[1], changed.Value);
			}
			foreach (ModTextTable table in modTexts.Tables)
			{
				table.Changed = false;
			}
			texts.Clear();
			pictures.Clear();
			IsNew = false;
			saved = State();
			StudioEvents.Raise("mapbuff.saved", ("buff", Id));
			Changed?.Invoke();
			return writes.Concat(deletes).ToList();
		}

		private JSONNode MergedGameFile()
		{
			string patch = MapBuffFiles.PatchPath(ModRoot, Game.File);
			string merged = Game.FileText;
			if (File.Exists(patch))
			{
				try
				{
					merged = GamePatch.Apply(Game.FileText, File.ReadAllText(patch));
				}
				catch (FormatException)
				{
					merged = Game.FileText;
				}
			}
			JSONNode root = CharacterJson.Read(merged);
			return root != null && root.IsObject ? root : CharacterJson.Read(Game.FileText);
		}

		private Dictionary<string, string> TextFiles()
		{
			ModTexts now = ModTexts.Read(ModRoot);
			foreach (KeyValuePair<string, string> changed in texts)
			{
				string[] parts = changed.Key.Split('\n');
				now.Set(parts[0], parts[1], changed.Value);
			}
			return now.Changes().Where(change => !File.Exists(change.Key) || File.ReadAllText(change.Key) != change.Value).ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
		}

		private static string Text(JSONNode node)
		{
			return CharacterJson.Missing(node) || node.IsNull || !node.IsString || node.Value.Length == 0 ? null : node.Value;
		}

		private static string TextKey(string key, string language)
		{
			return key + "\n" + TextLanguages.Code(language);
		}

		private string State()
		{
			return CharacterJson.Write(Entry) + "\n" + string.Join("\n", texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value)) + "\n" + string.Join(",", pictures.Keys.OrderBy(k => k, StringComparer.Ordinal));
		}

		private Kept Keep()
		{
			return new Kept { entry = CharacterJson.Write(Entry), texts = new Dictionary<string, string>(texts, StringComparer.Ordinal), pictures = new Dictionary<string, ArtImage>(pictures, StringComparer.Ordinal) };
		}

		private void Remember()
		{
			typing = null;
			undo.Add(Keep());
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
		}

		private void Done()
		{
			typing = null;
			Changed?.Invoke();
		}

		private bool Step(List<Kept> from, List<Kept> to)
		{
			if (from.Count == 0)
			{
				return false;
			}
			Kept back = from[from.Count - 1];
			from.RemoveAt(from.Count - 1);
			to.Add(Keep());
			typing = null;
			Entry = CharacterJson.Read(back.entry) as JSONObject ?? Entry;
			texts = back.texts;
			pictures = back.pictures;
			Changed?.Invoke();
			return true;
		}
	}
}
