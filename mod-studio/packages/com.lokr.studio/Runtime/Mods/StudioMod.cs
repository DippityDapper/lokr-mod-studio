using System.Collections.Generic;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio
{
	/// <summary>A mod folder as the program shows it: what its mod.json says (read by the game's own ContentFileSystem.ReadManifest), the characters its files define, what else it holds, and why the game wouldn't load it.</summary>
	public sealed class StudioMod
	{
		/// <summary>Its mod.json as the game reads it; when unreadable or naming no id, an empty one with the folder's name as its id, as the game calls such a mod.</summary>
		internal readonly ModManifest manifest;

		/// <summary>Whether its mod.json could be read and names an id.</summary>
		internal readonly bool readable;

		/// <summary>What its files hold, once read.</summary>
		private StudioMods.Contents contents;

		/// <summary>A mod read from its folder (StudioMods.Read).</summary>
		internal StudioMod(string root, ModManifest manifest, bool readable, string problem)
		{
			Root = root;
			this.manifest = manifest;
			this.readable = readable;
			Problem = problem;
		}

		/// <summary>The mod's folder, a full path.</summary>
		public string Root { get; }

		/// <summary>Its id (mod.json "id"), or its folder's name when mod.json names none, as the game calls it then.</summary>
		public string Id => manifest.id;

		/// <summary>Its name (mod.json "name"), or its id when it names none.</summary>
		public string Name => string.IsNullOrEmpty(manifest.name) ? Id : manifest.name;

		/// <summary>Its version (mod.json "version"), empty when it names none.</summary>
		public string Version => manifest.version ?? "";

		/// <summary>The content API version it was made for (mod.json "gameApi"), empty when it names none.</summary>
		public string GameApi => manifest.gameApi ?? "";

		/// <summary>Whether its mod.json leaves it on ("enabled", true unless it says false); no game loads a mod switched off, but that is the modder's choice, not a Problem.</summary>
		public bool Enabled => manifest.enabled;

		/// <summary>The ids of the mods it needs, in mod.json's order ("dependencies": each an id, or {"id": ..., "version": a range}).</summary>
		public IReadOnlyList<string> Dependencies => manifest.dependencies;

		/// <summary>The ids of the characters (units) its unit files define, sorted: each "characters" entry (its levels one character), and each "units" entry that isn't a later level of another (named as another unit's next level, nextLevelArchetype, or named as one, &lt;id&gt;Lvl2 beside &lt;id&gt; or &lt;id&gt;Lvl1); patches of the game's units left out. Read from its files when first asked.</summary>
		public IReadOnlyList<string> Characters => Scanned().characters;

		/// <summary>How many files of each kind it holds, kinds it has none of left out, in this order: its content files by the game's kind folders (units, abilities, quests, encounters, items, ...), other (content of no kind), patches (of the game's content), scripts (its C# files) and strings (its text tables). Read from its files when first asked.</summary>
		public IReadOnlyDictionary<string, int> Holds => Scanned().holds;

		/// <summary>Why the game wouldn't load it, in plain words, or null: its mod.json unreadable or naming no id, its id the base game's, a content API version this game can't load; and when listed with its folder (StudioMods.In), an id another mod there has, a dependency missing, off or of the wrong version, or a dependency cycle.</summary>
		public string Problem { get; internal set; }

		/// <summary>Its characters and file counts, read from its files the first time either is asked for.</summary>
		private StudioMods.Contents Scanned()
		{
			return contents ?? (contents = StudioMods.ContentsOf(Root));
		}
	}
}
