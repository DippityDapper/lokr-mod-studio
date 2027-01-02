using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>Where a copied ability came from: the ability's id and the mod it is in (null: the game's).</summary>
	public sealed class AbilityOrigin
	{
		public string Id;

		public string Mod;
	}

	/// <summary>Making a mod ability as a copy of a game or mod ability ("Copy a game ability", design C): written into the mod at once (its JSON under a new id made from its name, its own name and description texts) with a note of where it came from (source/studio/abilities/&lt;id&gt;.json, which the game never reads), so the sentence screen can say what changed since; and reading that note and the original back.</summary>
	public static class AbilityCopy
	{
		/// <summary>The folder of what only the program keeps about a mod's abilities.</summary>
		public const string NotesFolder = ModFolders.Source + "/studio/abilities";

		/// <summary>Opens a copy beyond what the sentence says in the advanced view, where it is edited (AdvancedView.OpenAdvanced; null opens it on the sentence screen): the app, the mod's folder, the copy's id, the caster that tries it and what to call with the saved id when done.</summary>
		public static Action<StudioApp, string, string, string, Action<string>> OpenAdvanced = AdvancedView.OpenAdvanced;

		/// <summary>The note file of a mod's ability.</summary>
		public static string NoteOf(string modRoot, string id)
		{
			return Path.Combine(Path.GetFullPath(modRoot), NotesFolder.Replace('/', Path.DirectorySeparatorChar), id + ".json");
		}

		/// <summary>Copies an ability into a mod and returns the copy's id: named "&lt;its name&gt; copy" in the language given (an id made from that name, not one of the mod's or the game's), its values as the original's (beyond the sentence: its JSON as it is, without the original's text id), its description (the sentence's for the copy, else the original's own words), saved with its texts, and a note of where it came from. Whole or not at all (ModChange: refused first, ModChangeBlocked, when the computer won't let Mod Studio write one of its files; put back, ModChangeFailed, when a step fails on the way).</summary>
		public static string Make(string modRoot, AbilityDraft original, string originalName, string originalMod, string originalDescription, AbilityCaster caster, Func<string, bool> gameHas, string language)
		{
			if (original == null)
			{
				throw new ArgumentNullException(nameof(original));
			}
			modRoot = Path.GetFullPath(modRoot);
			string name = StudioText.Get("copy_ability.copy_name", ("name", string.IsNullOrWhiteSpace(originalName) ? original.Id : originalName));
			HashSet<string> mods = new HashSet<string>(AbilityFiles.List(modRoot).Select(f => f.id).Concat(OtherMods.AbilityIds(modRoot)), StringComparer.Ordinal);
			string id = AbilityFiles.IdFrom(name, made => mods.Contains(made) || (gameHas?.Invoke(made) ?? false));
			AbilityDraft copy = AbilityChanges.Copied(original, id);
			AbilityEditor editor = new AbilityEditor(modRoot, copy, name, caster, false, gameHas);
			Dictionary<string, string> description = copy.IsAdvanced && !string.IsNullOrWhiteSpace(originalDescription) ? new Dictionary<string, string> { [copy.DescriptionKey] = originalDescription.Trim() } : null;
			List<string> files = editor.Unsaved(language).Keys.Concat(new[] { NoteOf(modRoot, id), AbilityEditor.NotesPath(modRoot, id) }).ToList();
			string root = modRoot;
			ModChange.Run(files, null, modRoot, change =>
			{
				foreach (string file in files)
				{
					change.Keep(file);
				}
				editor.Save(language);
				if (description != null)
				{
					foreach (string table in AbilityFiles.Texts(root, language, description).Keys)
					{
						change.Keep(table);
					}
					AbilityFiles.WriteTexts(root, language, description);
				}
				WriteNote(root, id, new AbilityOrigin { Id = original.Id, Mod = originalMod });
			});
			return id;
		}

		/// <summary>Makes a variant of an ability in a mod and returns its id: a mod ability inheriting it (InheritsFrom, the game's inheritance, kept as a link: what the variant doesn't set comes from the original, now and after the original changes), named "&lt;its name&gt; variant" in the language given (an id made from that name, not one of the mod's or the game's), its description the original's words; saved with its texts, and a note of what it is a variant of. Whole or not at all (ModChange).</summary>
		public static string Variant(string modRoot, string parentId, string parentName, string parentDescription, AbilityCaster caster, Func<string, bool> gameHas, string language)
		{
			modRoot = Path.GetFullPath(modRoot);
			string name = StudioText.Get("copy_ability.variant_name", ("name", string.IsNullOrWhiteSpace(parentName) ? parentId : parentName));
			HashSet<string> mods = new HashSet<string>(AbilityFiles.List(modRoot).Select(f => f.id).Concat(OtherMods.AbilityIds(modRoot)), StringComparer.Ordinal);
			string id = AbilityFiles.IdFrom(name, made => mods.Contains(made) || (gameHas?.Invoke(made) ?? false));
			AbilityDraft variant = AbilityJson.Read(id, OrderedJson.Parse("{\n\t\"" + Lokr.Studio.Abilities.Advanced.AdvancedFormat.ParentField + "\": " + Ironhide.Legends.Model.Content.JsonText.Quote(parentId) + "\n}"));
			AbilityEditor editor = new AbilityEditor(modRoot, variant, name, caster, false, gameHas);
			Dictionary<string, string> description = !string.IsNullOrWhiteSpace(parentDescription) ? new Dictionary<string, string> { [variant.DescriptionKey] = parentDescription.Trim() } : null;
			List<string> files = editor.Unsaved(language).Keys.Concat(new[] { NoteOf(modRoot, id), AbilityEditor.NotesPath(modRoot, id) }).ToList();
			string root = modRoot;
			ModChange.Run(files, null, modRoot, change =>
			{
				foreach (string file in files)
				{
					change.Keep(file);
				}
				editor.Save(language);
				if (description != null)
				{
					foreach (string table in AbilityFiles.Texts(root, language, description).Keys)
					{
						change.Keep(table);
					}
					AbilityFiles.WriteTexts(root, language, description);
				}
				string path = NoteOf(root, id);
				JSONNode read = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path)) : null;
				JSONObject note = !CharacterJson.Missing(read) && read.IsObject ? (JSONObject)read : new JSONObject();
				note["variantOf"] = parentId;
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, CharacterJson.Write(note));
			});
			return id;
		}

		/// <summary>What a mod's ability is a variant of (the ability it inherits from: its InheritsFrom), or null.</summary>
		public static string VariantOf(string modRoot, string id)
		{
			return AbilityFiles.Load(modRoot, id)?.Original?[Lokr.Studio.Abilities.Advanced.AdvancedFormat.ParentField]?.Text;
		}

		/// <summary>Copies one of the game's own abilities into a mod as the library's Make a copy does (its library entry: its draft, its name and, beyond the sentence, the game's description), tried by a caster (a unit id; unknown: Gerald), a running game told of the new file; the copy's id, or null when the content has no such ability of the game's.</summary>
		public static string OfGame(string modRoot, StudioContent content, string id, string casterUnit)
		{
			LibraryEntry entry = content == null ? null : AbilityLibrary.Of(content, modRoot).FirstOrDefault(e => e.Id == id && !e.Own);
			if (entry?.Draft == null)
			{
				return null;
			}
			AbilityCaster caster = AbilityCaster.Of(content, casterUnit) ?? AbilityCaster.Of(content, AbilityCaster.Gerald);
			HashSet<string> game = new HashSet<string>(content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id));
			string copy = Make(modRoot, entry.Draft, entry.Name, null, entry.Advanced ? entry.GameDescription : null, caster, game.Contains, StudioText.Current.Code);
			LiveSources.Touch(modRoot, new[] { AbilityFiles.FileOf(modRoot, copy) });
			return copy;
		}

		/// <summary>Copies another mod's ability into a mod (Make: "&lt;its name&gt; copy", its values, its description beyond the sentence, a note of the mod it came from), with its icon's picture when that mod has its own and this mod hasn't (so the copy draws it without the other mod), tried by a caster (a unit id; unknown: Gerald), a running game told of the new files; the copy's id, or null when the other mod has no such ability. What the copy still uses of the other mod (its looks, sounds, statuses) keeps that mod a need until the copy's own take their place (ModNeeds).</summary>
		public static string OfMod(string modRoot, StudioContent content, string otherRoot, string id, string casterUnit)
		{
			AbilityDraft original = string.IsNullOrEmpty(otherRoot) ? null : AbilityFiles.Load(otherRoot, id);
			StudioMod other = original == null ? null : StudioMods.Read(otherRoot);
			if (original == null || other == null)
			{
				return null;
			}
			string language = StudioText.Current.Code;
			string name = AbilityFiles.NameOf(otherRoot, id, language);
			string description = AbilityFiles.Text(otherRoot, original.DescriptionKey, language) ?? AbilityFiles.Text(otherRoot, original.DescriptionKey, StudioText.English);
			AbilityCaster caster = (content == null ? null : AbilityCaster.Of(content, casterUnit) ?? AbilityCaster.Of(content, AbilityCaster.Gerald));
			HashSet<string> game = new HashSet<string>(content?.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id) ?? Enumerable.Empty<string>());
			string picture = string.IsNullOrEmpty(original.Icon) || Lokr.Studio.Art.ArtIcon.PathOf(modRoot, original.Icon) != null ? null : Lokr.Studio.Art.ArtIcon.PathOf(otherRoot, original.Icon);
			string pictureCopy = picture == null ? null : Path.Combine(Path.GetFullPath(modRoot), Lokr.Studio.Art.ArtIcon.Folder, Path.GetFileName(picture));
			if (pictureCopy != null)
			{
				ModChange.Run(new[] { pictureCopy }, null, modRoot, change => change.WriteBytes(pictureCopy, File.ReadAllBytes(picture)));
			}
			string copy = Make(modRoot, original, name, other.Id, original.IsAdvanced ? description : null, caster, game.Contains, language);
			LiveSources.Touch(modRoot, new[] { AbilityFiles.FileOf(modRoot, copy), pictureCopy }.Where(p => p != null));
			return copy;
		}

		/// <summary>Where a mod's ability was copied from, by its note, or null when it wasn't copied (or the note can't be read).</summary>
		public static AbilityOrigin OriginOf(string modRoot, string id)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(id))
			{
				return null;
			}
			string path = NoteOf(modRoot, id);
			if (!File.Exists(path))
			{
				return null;
			}
			JSONNode note = CharacterJson.Read(File.ReadAllText(path));
			if (CharacterJson.Missing(note) || !note.IsObject || !note.HasKey("copiedFrom") || string.IsNullOrEmpty(note["copiedFrom"].Value))
			{
				return null;
			}
			return new AbilityOrigin { Id = note["copiedFrom"].Value, Mod = note.HasKey("fromMod") && !string.IsNullOrEmpty(note["fromMod"].Value) ? note["fromMod"].Value : null };
		}

		/// <summary>The original a copy is compared with, as the copy started (CopyOf: its id, no text id of its own): the game's ability, or the mod's (the mod's own, or another mod's of its folder, read from its folder now); null when it is gone.</summary>
		public static AbilityDraft OriginalOf(string modRoot, string copyId, AbilityOrigin origin)
		{
			if (origin == null)
			{
				return null;
			}
			AbilityDraft found = null;
			if (origin.Mod == null)
			{
				AbilityLibrary.GameDrafts().TryGetValue(origin.Id, out found);
			}
			else
			{
				StudioMod own = StudioMods.Read(modRoot);
				string root = own == null || own.Id == origin.Mod ? modRoot : OtherMods.Of(modRoot).FirstOrDefault(m => m.Id == origin.Mod)?.Root;
				found = root == null ? null : AbilityFiles.Load(root, origin.Id);
			}
			return found == null ? null : AbilityChanges.Copied(found, copyId);
		}

		/// <summary>The name of a copy's original as the program shows it: the game's text (through the content) or the mod's, else its id.</summary>
		public static string OriginalName(string modRoot, AbilityOrigin origin, StudioContent content)
		{
			if (origin == null)
			{
				return null;
			}
			if (origin.Mod != null)
			{
				return AbilityFiles.NameOf(modRoot, origin.Id, StudioText.Current.Code);
			}
			return WorkbenchAbilities.Name(content, origin.Id) ?? origin.Id;
		}

		/// <summary>Notes where a copy came from in its notes file, leaving what else it holds (its own words: AbilityEditor's notes) as it is.</summary>
		private static void WriteNote(string modRoot, string id, AbilityOrigin origin)
		{
			string path = NoteOf(modRoot, id);
			JSONNode read = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path)) : null;
			JSONObject note = !CharacterJson.Missing(read) && read.IsObject ? (JSONObject)read : new JSONObject();
			note["copiedFrom"] = origin.Id;
			if (origin.Mod != null)
			{
				note["fromMod"] = origin.Mod;
			}
			else if (note.HasKey("fromMod"))
			{
				note.Remove("fromMod");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, CharacterJson.Write(note));
		}
	}
}
