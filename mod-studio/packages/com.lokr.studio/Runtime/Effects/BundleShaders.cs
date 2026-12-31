using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Game;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Effects
{
	/// <summary>The shaders and materials of the mods' own asset bundles a look, a particle layer or a body may draw with (the game's "shader": {"bundle": ...}, its docs/modding/shader-presets.md "Shaders from your own bundle"), read as the game reads them: Mod Studio is a Unity player of the game's version, so the game's ModBundles opens the bundles of the platform it runs on in the content in use, and the shader says what it may set (ShaderPresets.PropertiesOf). The other platform's bundles can't be opened here, so only whether they are there is said.</summary>
	public static class BundleShaders
	{
		/// <summary>One shader or material of a mod's bundles, as Mod Studio offers it: a material by its name, a shader by its own name.</summary>
		public sealed class Entry
		{
			/// <summary>The name a "shader": {"bundle": ...} gives it.</summary>
			public string Name;

			/// <summary>Whether it is a material (with values of its own), not a shader on its own.</summary>
			public bool IsMaterial;

			/// <summary>The shader's own name ("My Mod/Glow").</summary>
			public string ShaderName;

			/// <summary>The mod whose bundle holds it.</summary>
			public string Mod;

			/// <summary>That mod's name.</summary>
			public string ModName;

			/// <summary>The bundle file, as the mod's folder has it.</summary>
			public string File;

			/// <summary>What a look may set on it, in the shader's order.</summary>
			public List<ShaderPresets.Property> Properties = new List<ShaderPresets.Property>();

			/// <summary>Each property's value before a look sets it (the material's, else the shader's default): a colour as "#RRGGBBAA", a number as text.</summary>
			public Dictionary<string, string> Defaults = new Dictionary<string, string>(StringComparer.Ordinal);

			/// <summary>Whether the shader draws on this computer's graphics.</summary>
			public bool Draws;
		}

		/// <summary>The content API version that reads "shader": {"bundle": ...}: a mod with one needs a game of 3.27 or newer (an older game refuses it).</summary>
		public const int SinceMajor = 3;

		/// <summary>The minor number of that version.</summary>
		public const int SinceMinor = 27;

		/// <summary>The platforms a mod's bundles should be built for: the native Linux game and the moddable copy of the Steam game (Windows).</summary>
		public static readonly string[] Platforms = { "Linux", "Windows" };

		/// <summary>The shaders and materials of the loaded mods' bundles in a content, as the game finds them (ModBundles.Shadings): the materials by name, then the shaders by their own names, those of the mod at modRoot first; empty without a content.</summary>
		public static List<Entry> List(StudioContent content, string modRoot = null)
		{
			List<Entry> found = new List<Entry>();
			if (content == null)
			{
				return found;
			}
			using (content.Use())
			{
				List<ModBundles.Shading> all;
				try
				{
					all = ModBundles.Shadings();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_BUNDLE_SHADERS the mods' bundles couldn't be read: " + exception.Message);
					return found;
				}
				foreach (ModBundles.Shading shading in all.Where(s => s.material != null || s.shader != null && s.name == s.shader.name))
				{
					found.RemoveAll(e => string.Equals(e.Name, shading.name, StringComparison.OrdinalIgnoreCase) && e.IsMaterial == (shading.material != null));
					found.Add(Made(shading));
				}
			}
			string own = ModId(modRoot);
			return found.OrderBy(e => e.Mod == own ? 0 : 1).ThenBy(e => e.IsMaterial ? 0 : 1).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>The one a look names, as the game finds it (ModBundles.FindShading: a material by its name, else a shader by its file name or own name, any case), or null, problem then the game's words for why.</summary>
		public static Entry Find(StudioContent content, string name, out string problem)
		{
			problem = null;
			if (content == null)
			{
				return null;
			}
			using (content.Use())
			{
				try
				{
					ModBundles.Shading found = ModBundles.FindShading(name, out problem);
					return found == null ? null : Made(found);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					problem = exception.Message;
					return null;
				}
			}
		}

		private static Entry Made(ModBundles.Shading shading)
		{
			ModPack pack = ContentFileSystem.Mods.FirstOrDefault(m => m.Id == shading.modId);
			Entry entry = new Entry { Name = shading.name, IsMaterial = shading.material != null, ShaderName = shading.shader.name, Mod = shading.modId, ModName = pack?.manifest?.name ?? shading.modId, File = shading.file, Draws = shading.shader.isSupported };
			entry.Properties = ShaderPresets.PropertiesOf(shading.shader);
			Material probe = shading.material != null ? shading.material : new Material(shading.shader);
			try
			{
				foreach (ShaderPresets.Property property in entry.Properties)
				{
					entry.Defaults[property.name] = property.IsColor ? ShaderPresetSpec.Hex(probe.GetColor(property.name)) : probe.GetFloat(property.name).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
				}
			}
			finally
			{
				if (shading.material == null)
				{
					UnityEngine.Object.DestroyImmediate(probe);
				}
			}
			return entry;
		}

		/// <summary>What to say about a mod's bundles beside the list, in plain words: that it has none yet (and where they go), the platforms it has none for (players there see the plain look), and when Mod Studio's own platform is one of them, that it can't list them here; empty when both platforms are there.</summary>
		public static List<string> Notes(string modRoot)
		{
			List<string> notes = new List<string>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return notes;
			}
			List<string> roots = ModFolders.In(modRoot, ModBundles.Folder).ToList();
			List<string> have = Platforms.Where(p => roots.Any(r => Directory.Exists(Path.Combine(r, p)) && Directory.GetFiles(Path.Combine(r, p)).Any(f => !f.EndsWith(".manifest", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(f) != p))).ToList();
			if (have.Count == 0)
			{
				notes.Add(StudioText.Get("effects.bundle_shader.no_bundles"));
				return notes;
			}
			foreach (string missing in Platforms.Except(have))
			{
				notes.Add(missing == ModBundles.Platform ? StudioText.Get("effects.bundle_shader.missing_here", ("platform", missing), ("have", StudioText.List(have))) : StudioText.Get("effects.bundle_shader.missing_platform", ("platform", missing), ("have", StudioText.List(have))));
			}
			return notes;
		}

		/// <summary>A property's words: the shader's own description, with its name when they differ ("Glow colour (_GlowColor)").</summary>
		public static string Words(ShaderPresets.Property property)
		{
			return string.IsNullOrEmpty(property.description) || property.description == property.name ? property.name : property.description + " (" + property.name + ")";
		}

		/// <summary>Whether a file's text names a shader of a mod's bundles anywhere ("shader": {"bundle": ...} on any of its objects: a look, its stages, a particle layer's renderer, a unit); false when it isn't JSON.</summary>
		public static bool In(string text)
		{
			if (string.IsNullOrEmpty(text) || text.IndexOf("\"" + ShaderPresetSpec.BundleKey + "\"", StringComparison.Ordinal) < 0)
			{
				return false;
			}
			try
			{
				return Says(ArtJson.Parse(text), false);
			}
			catch (ArtJsonException)
			{
				return false;
			}
		}

		private static bool Says(object value, bool inShader)
		{
			if (value is ArtJsonObject json)
			{
				if (inShader && json.Get(ShaderPresetSpec.BundleKey) is string)
				{
					return true;
				}
				return json.Keys.Any(key => Says(json.Get(key), key == "shader"));
			}
			return value is List<object> list && list.Any(item => Says(item, false));
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.27 when it names an older version or none, as a shader of its bundles was just written into one of its files (an older game would refuse it); whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsApi(string modRoot)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			if (manifest == null || !manifest.NeedApi(SinceMajor, SinceMinor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_BUNDLE_SHADERS couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			Debug.Log("STUDIO_BUNDLE_SHADERS " + modRoot + " gameApi raised to " + SinceMajor + "." + SinceMinor + " (a shader of its bundles)");
			return true;
		}

		private static string ModId(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			return ModManifestDraft.Read(modRoot, out string _)?.Id;
		}
	}
}
