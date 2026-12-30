using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Ai
{
	/// <summary>One of a mod's named brains: its name and its brain.</summary>
	public sealed class ModBrain
	{
		public string Name;

		public AiBrain Brain;
	}

	/// <summary>A mod's named and shared brains (the kit's KitAIBrain and "Share it as"): kept in the game's AIBrain&lt;name&gt; form in one file of the mod's sources (source/studio/ai/brains.json, which the game never reads), an ability using one by name noting it in its notes (source/studio/abilities/&lt;id&gt;.json, "aiBrain") with a copy of it as its AIConfigB, which is what the game reads (its brains are each ability's own); saving a brain writes it and every ability using it again, whole or not at all.</summary>
	public static class ModBrains
	{
		/// <summary>The file of a mod's named brains, from its root.</summary>
		public const string FileName = ModFolders.Source + "/studio/ai/brains.json";

		/// <summary>The key of an ability's notes naming the brain its AI is a copy of.</summary>
		public const string NoteKey = "aiBrain";

		/// <summary>The longest name a brain takes.</summary>
		public const int MostName = 40;

		/// <summary>The file of a mod's named brains.</summary>
		public static string PathOf(string modRoot)
		{
			return Path.Combine(Path.GetFullPath(modRoot ?? ""), FileName.Replace('/', Path.DirectorySeparatorChar));
		}

		/// <summary>The mod's named brains in their order (each "AIBrain&lt;name&gt;" holding an object); none when it has no file or it can't be read.</summary>
		public static List<ModBrain> All(string modRoot)
		{
			List<ModBrain> found = new List<ModBrain>();
			OrderedJson root = Read(modRoot);
			foreach (KeyValuePair<string, OrderedJson> member in root?.Members ?? new List<KeyValuePair<string, OrderedJson>>())
			{
				string name = AiAbility.NameOfField(member.Key);
				AiBrain brain = AiBrain.Read(member.Value);
				if (name != null && brain != null)
				{
					found.Add(new ModBrain { Name = name, Brain = brain });
				}
			}
			return found;
		}

		/// <summary>A named brain of the mod, or null when it has none of that name.</summary>
		public static AiBrain Of(string modRoot, string name)
		{
			return All(modRoot).FirstOrDefault(b => b.Name == name)?.Brain;
		}

		/// <summary>A brain's name made from what was typed: its words joined, each starting with a capital ("cautious fighter": CautiousFighter), letters and digits only, at most MostName long; "" when nothing is left.</summary>
		public static string NameFrom(string typed)
		{
			StringBuilder name = new StringBuilder();
			bool start = true;
			foreach (char c in (typed ?? "").Normalize(NormalizationForm.FormD))
			{
				if (c < 128 && char.IsLetterOrDigit(c))
				{
					name.Append(start ? char.ToUpperInvariant(c) : c);
					start = false;
				}
				else if (char.IsWhiteSpace(c) || c == '_' || c == '-')
				{
					start = true;
				}
			}
			string made = name.ToString();
			return made.Length > MostName ? made.Substring(0, MostName) : made;
		}

		/// <summary>Why a typed name can't be a new brain's, as a code (empty: no letter or digit; taken: the mod has one of that name), or null when it can.</summary>
		public static string Refusal(string modRoot, string typed)
		{
			string name = NameFrom(typed);
			if (name.Length == 0)
			{
				return Refusals.Empty;
			}
			return All(modRoot).Any(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)) ? Refusals.Taken : null;
		}

		/// <summary>Why a name can't be a brain's.</summary>
		public static class Refusals
		{
			public const string Empty = "empty";

			public const string Taken = "taken";
		}

		/// <summary>Shares a brain as a named brain of the mod ("Share it as"): written last into its brains file (its other brains kept), named from what was typed (NameFrom); returns the name. Throws ArgumentException when the name can't be one (Refusal), ModChangeBlocked when the file can't be written.</summary>
		public static string Share(string modRoot, string typed, AiBrain brain)
		{
			if (brain == null)
			{
				throw new ArgumentNullException(nameof(brain));
			}
			string refused = Refusal(modRoot, typed);
			if (refused != null)
			{
				throw new ArgumentException(refused, nameof(typed));
			}
			string name = NameFrom(typed);
			OrderedJson root = Read(modRoot) ?? OrderedJson.Object();
			root.Set(AbilityJson.BrainPrefix + name, brain.Json.Clone());
			string path = PathOf(modRoot);
			ModChange.Run(new[] { path }, null, modRoot, change => change.Write(path, root.ToString() + "\n"));
			return name;
		}

		/// <summary>The mod's abilities using a named brain (their notes name it), by id with their file, in the mod's order.</summary>
		public static List<(string id, string file)> UsedBy(string modRoot, string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return new List<(string, string)>();
			}
			return AbilityFiles.List(modRoot).Where(a => NoteOf(modRoot, a.id) == name).ToList();
		}

		/// <summary>The named brain an ability's notes say its AI is a copy of, or null.</summary>
		public static string NoteOf(string modRoot, string abilityId)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(abilityId))
			{
				return null;
			}
			string path = AbilityEditor.NotesPath(modRoot, abilityId);
			if (!File.Exists(path))
			{
				return null;
			}
			JSONNode notes;
			try
			{
				notes = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
			}
			catch (IOException)
			{
				return null;
			}
			return !CharacterJson.Missing(notes) && notes.IsObject && notes.HasKey(NoteKey) && !string.IsNullOrEmpty(notes[NoteKey].Value) ? notes[NoteKey].Value : null;
		}

		/// <summary>The text an ability's notes file has with its named brain set (null: taken out), everything else it holds kept; null when the file is then empty (to be taken away), and the file's own text when nothing changes.</summary>
		public static string NoteText(string modRoot, string abilityId, string name)
		{
			string path = AbilityEditor.NotesPath(modRoot, abilityId);
			JSONNode read = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8)) : null;
			JSONObject notes = !CharacterJson.Missing(read) && read.IsObject ? (JSONObject)read : new JSONObject();
			if (string.IsNullOrEmpty(name))
			{
				if (notes.HasKey(NoteKey))
				{
					notes.Remove(NoteKey);
				}
			}
			else
			{
				notes[NoteKey] = name;
			}
			return notes.Count == 0 ? null : CharacterJson.Write(notes);
		}

		/// <summary>Notes which named brain an ability's AI is a copy of (null: its own), leaving what else its notes hold; the file taken away when nothing is left in it, written only when it changes.</summary>
		public static void WriteNote(string modRoot, string abilityId, string name)
		{
			string path = AbilityEditor.NotesPath(modRoot, abilityId);
			string text = NoteText(modRoot, abilityId, name);
			if (text == null)
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				return;
			}
			if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != text)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, text, new UTF8Encoding(false));
			}
		}

		/// <summary>Saves a named brain ("Edit (all users)"): written into the mod's brains file, and a copy of it as the AIConfigB of every ability using it (UsedBy), each ability's file rewritten with the rest of it as it is on disk; whole or not at all (ModChange: ModChangeBlocked before anything changes, ModChangeFailed put back). Returns the ability ids changed.</summary>
		public static List<string> Save(string modRoot, string name, AiBrain brain)
		{
			if (brain == null)
			{
				throw new ArgumentNullException(nameof(brain));
			}
			OrderedJson root = Read(modRoot) ?? OrderedJson.Object();
			root.Set(AbilityJson.BrainPrefix + name, brain.Json.Clone());
			string path = PathOf(modRoot);
			List<string> changed = new List<string>();
			ModChange.Run(modRoot, change =>
			{
				changed.Clear();
				change.Write(path, root.ToString() + "\n");
				foreach (string id in UsedBy(modRoot, name).Select(u => u.id))
				{
					AbilityDraft user = AbilityFiles.Load(modRoot, id);
					if (user == null || brain.SameAs(AiAbility.Of(user)))
					{
						continue;
					}
					(string file, string text) = AbilityFiles.Saved(modRoot, AiAbility.With(user, brain));
					change.Write(file, text);
					changed.Add(id);
				}
			});
			return changed;
		}

		/// <summary>Takes a named brain out of the mod: the abilities using it keep their copy as their own AI (their notes no longer name it); whole or not at all. Returns the ability ids that used it.</summary>
		public static List<string> Remove(string modRoot, string name)
		{
			OrderedJson root = Read(modRoot);
			if (root == null || root[AbilityJson.BrainPrefix + name] == null)
			{
				return new List<string>();
			}
			OrderedJson rest = root.Clone();
			rest.Remove(AbilityJson.BrainPrefix + name);
			string path = PathOf(modRoot);
			List<string> users = UsedBy(modRoot, name).Select(u => u.id).ToList();
			ModChange.Run(modRoot, change =>
			{
				if (rest.Members.Count == 0)
				{
					change.Delete(path);
				}
				else
				{
					change.Write(path, rest.ToString() + "\n");
				}
				foreach (string id in users)
				{
					string note = AbilityEditor.NotesPath(modRoot, id);
					string text = NoteText(modRoot, id, null);
					if (text == null)
					{
						change.Delete(note);
					}
					else
					{
						change.Write(note, text);
					}
				}
			});
			return users;
		}

		private static OrderedJson Read(string modRoot)
		{
			string path = PathOf(modRoot);
			if (!File.Exists(path))
			{
				return null;
			}
			try
			{
				OrderedJson root = OrderedJson.Parse(File.ReadAllText(path, Encoding.UTF8));
				return root != null && root.IsObject ? root : null;
			}
			catch (FormatException)
			{
				return null;
			}
			catch (IOException)
			{
				return null;
			}
		}
	}
}
