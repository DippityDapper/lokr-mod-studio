using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Drafts
{
	/// <summary>One of a mod's files being changed on its screen (a marker, a comic, an item, a loot table, an achievement), held as the JSON the game reads with the pictures it names (OwnPictures) and its texts in each language (the mod's strings, changed here until saved): every change one step of Undo (a run of typing into one text one step), Redo, and whether it differs from what was last saved. Its kind says what its file is and writes it.</summary>
	public abstract class JsonDraft
	{
		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		private sealed class Kept
		{
			public string json;

			public Dictionary<string, string> texts;

			public Dictionary<string, AtlasArt> pictures;
		}

		private readonly ModTexts modTexts;

		private Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private string typing;

		private string saved;

		/// <summary>A draft of a mod's file: its JSON, its pictures, whether it was made here and never saved.</summary>
		protected JsonDraft(string modRoot, string id, JSONNode json, OwnPictures pictures, bool isNew)
		{
			ModRoot = modRoot;
			Id = id;
			Json = json ?? new JSONObject();
			Pictures = pictures ?? new OwnPictures(modRoot, null);
			IsNew = isNew;
			modTexts = ModTexts.Read(modRoot);
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>Its id (its folder's or file's name, or its entry's key).</summary>
		public string Id { get; }

		/// <summary>Its JSON as the game reads it (changed in place by Change).</summary>
		public JSONNode Json { get; private set; }

		/// <summary>The pictures it names.</summary>
		public OwnPictures Pictures { get; }

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Called after every change, Undo, Redo and Save.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>The file it is saved as.</summary>
		public abstract string FilePath { get; }

		/// <summary>Its file's text as Save would write it.</summary>
		public virtual string FileText()
		{
			return CharacterJson.Write(Json);
		}

		/// <summary>Takes what it is now as saved (a draft read from its file).</summary>
		protected void Opened()
		{
			saved = IsNew ? null : State();
		}

		/// <summary>Changes its JSON as one step of Undo (change says whether it changed anything; nothing changed, nothing is kept).</summary>
		public bool Change(Func<JSONNode, bool> change)
		{
			Kept before = Keep();
			if (change == null || !change(Json))
			{
				return false;
			}
			if (before.json == Json.ToString() && PicturesSame(before.pictures))
			{
				return false;
			}
			Push(before);
			Changed?.Invoke();
			return true;
		}

		/// <summary>Gives it a picture read from the modder's art under a free name made from a stem, and names it in its JSON (set), one step of Undo; the name, or null when nothing changed.</summary>
		public string UsePicture(AtlasArt art, string stem, Func<JSONNode, string, bool> set)
		{
			return UsePicture(art, stem, set, false);
		}

		/// <summary>Gives it a picture read from the modder's art under exactly this name (replacing what the name had on Save, as an icon's own picture does), named in its JSON (set), one step of Undo; the name, or null when nothing changed.</summary>
		public string UsePictureNamed(AtlasArt art, string name, Func<JSONNode, string, bool> set)
		{
			return UsePicture(art, name, set, true);
		}

		private string UsePicture(AtlasArt art, string stem, Func<JSONNode, string, bool> set, bool exact)
		{
			if (art == null || art.Frames.Count == 0 || set == null || exact && string.IsNullOrEmpty(stem))
			{
				return null;
			}
			Kept before = Keep();
			string name = exact ? stem : Pictures.FreeName(stem, PicturesUsed());
			Pictures.Set(name, art);
			if (!set(Json, name))
			{
				Pictures.Restore(before.pictures);
				return null;
			}
			Push(before);
			Changed?.Invoke();
			return name;
		}

		/// <summary>The picture names its JSON uses (written on Save when read this session).</summary>
		public abstract HashSet<string> PicturesUsed();

		/// <summary>A text of it in a language: as changed here (null when emptied), else as the mod has it, else null.</summary>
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
				Push(Keep());
				typing = run;
			}
			texts[run] = now;
			Changed?.Invoke();
		}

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

		/// <summary>Writes it into the mod, whole or not at all (ModChange): its file, the pictures read this session it names (in its pictures' folder, as the game reads them, what they replace taken away) and its texts; then takes it as saved. The files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = FileText();
			Dictionary<string, string> textFiles = TextFiles();
			List<string> stale = new List<string>();
			List<(string path, byte[] bytes)> pictures = Pictures.Files(PicturesUsed(), stale);
			List<string> writes = pictures.Select(p => p.path).Concat(textFiles.Keys).Concat(new[] { Path.GetFullPath(file) }).Distinct().ToList();
			stale = stale.Where(s => !writes.Contains(s)).Distinct().ToList();
			ModChange.Run(writes, stale, ModRoot, change =>
			{
				foreach (string gone in stale)
				{
					change.Delete(gone);
				}
				change.Write(file, text);
				foreach ((string path, byte[] bytes) in pictures)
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
			Pictures.Clear();
			Pictures.Forget();
			IsNew = false;
			saved = State();
			AfterSave();
			Changed?.Invoke();
			return writes.Concat(stale).ToList();
		}

		/// <summary>What a kind does once saved (raising the mod's gameApi, an event).</summary>
		protected virtual void AfterSave()
		{
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.31 (never past the game's) when it names an older one, as the game's own content of 3.31 needs (markers, comics, animated icons, achievements); whether it was raised.</summary>
		public static bool NeedsApi31(string modRoot)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			int minor = Math.Min(Maps.MapDraft.SceneryMinor, Ironhide.Legends.Model.Content.ContentApiVersion.Minor);
			if (manifest == null || !manifest.NeedApi(Ironhide.Legends.Model.Content.ContentApiVersion.Major, minor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				UnityEngine.Debug.LogWarning("STUDIO_DRAFT couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			return true;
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

		private static string TextKey(string key, string language)
		{
			return key + "\n" + TextLanguages.Code(language);
		}

		private string State()
		{
			return Json.ToString() + "\n" + string.Join("\n", texts.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value)) + "\n" + Pictures.Key;
		}

		private bool PicturesSame(Dictionary<string, AtlasArt> kept)
		{
			Dictionary<string, AtlasArt> now = Pictures.Copy();
			return kept.Count == now.Count && kept.All(p => now.TryGetValue(p.Key, out AtlasArt art) && ReferenceEquals(art, p.Value));
		}

		private Kept Keep()
		{
			return new Kept { json = Json.ToString(), texts = new Dictionary<string, string>(texts, StringComparer.Ordinal), pictures = Pictures.Copy() };
		}

		private void Push(Kept kept)
		{
			typing = null;
			undo.Add(kept);
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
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
			Json = JSONNode.Parse(back.json) ?? Json;
			texts = back.texts;
			Pictures.Restore(back.pictures);
			Changed?.Invoke();
			return true;
		}
	}
}
