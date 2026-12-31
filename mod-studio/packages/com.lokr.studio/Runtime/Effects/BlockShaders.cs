using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Effects
{
	/// <summary>One block of the game's building-block shader as Mod Studio edits it ("shader": {"blocks": [{"block": "rim", "color": "#7FD3FF"}]}, ShaderBlocks): its name, whether it is switched on ("on": false keeps it in the file, not drawn) and the settings set, each as text; the rest are the block's defaults.</summary>
	public sealed class LookBlock
	{
		/// <summary>The block's name ("dissolve").</summary>
		public string Name = "";

		/// <summary>Whether it is drawn; switched off it stays in the file with its settings.</summary>
		public bool On = true;

		/// <summary>The settings set, by the block's names for them ("amount", "edgeColor"), each a number, a colour, a word or a picture's name as text.</summary>
		public SortedDictionary<string, string> Values = new SortedDictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A copy.</summary>
		public LookBlock Clone()
		{
			return new LookBlock { Name = Name, On = On, Values = new SortedDictionary<string, string>(Values, StringComparer.Ordinal) };
		}

		/// <summary>A setting now: the one set, else the block's default as text (null for a key it doesn't take).</summary>
		public string Get(string key)
		{
			return Values.TryGetValue(key, out string value) ? value : ShaderBlocks.Knows(Name) ? ShaderBlocks.SettingsOf(Name).FirstOrDefault(s => s.key == key)?.fallback : null;
		}

		/// <summary>Its settings as the game's ShaderBlocks.Read reads them: "block", "on" when switched off, then the values.</summary>
		public IEnumerable<KeyValuePair<string, string>> Settings()
		{
			List<KeyValuePair<string, string>> settings = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(ShaderBlocks.BlockKey, Name) };
			if (!On)
			{
				settings.Add(new KeyValuePair<string, string>(ShaderBlocks.OnKey, "false"));
			}
			settings.AddRange(Values);
			return settings;
		}

		/// <summary>The name, off when switched off, and the values, for comparing and logs.</summary>
		public override string ToString()
		{
			return Name + (On ? "" : " off") + string.Concat(Values.Select(v => " " + v.Key + "=" + v.Value));
		}
	}

	/// <summary>The game's building-block shader in Mod Studio (its docs/modding/shader-presets.md "Building blocks", content API 3.28): blocks read from and written to a look's, a stage's, a particle layer's or a body's "shader" as the game reads them, the blocks a place may add (ShaderBlocks: two layers and one of the rest; units no warp, smooth frames or mask, particle layers no warp), ready stacks to start from (Presets, in words), each block and setting in plain words, the mod's pictures a block can name (its art/) and a picture of the modder's own copied there; writing one raises the mod's gameApi to 3.28.</summary>
	public static class BlockShaders
	{
		/// <summary>The content API version that reads "shader": {"blocks": ...}: a mod with one needs a game of 3.28 or newer.</summary>
		public const int SinceMajor = 3;

		/// <summary>The minor number of that version.</summary>
		public const int SinceMinor = 28;

		/// <summary>The mod folder a block's picture of the modder's own is copied into (the game's art/: pictures found by file name).</summary>
		public const string ArtFolder = "art";

		/// <summary>A ready stack of blocks to start from: its id (its words in StudioText "blocks.preset.&lt;id&gt;"), the places it goes on, and its blocks.</summary>
		public sealed class Preset
		{
			/// <summary>Its id ("burning").</summary>
			public string Id;

			/// <summary>Its blocks, in order.</summary>
			public List<LookBlock> Blocks = new List<LookBlock>();

			/// <summary>Whether all its blocks go on a place.</summary>
			public bool GoesOn(ShaderBlockTarget target)
			{
				return Blocks.All(b => ShaderBlocks.GoesOn(b.Name, target));
			}
		}

		/// <summary>The ready stacks, in the order Mod Studio offers them.</summary>
		public static readonly IReadOnlyList<Preset> Presets = new[]
		{
			Make("burning", ("dissolve", new[] { ("amount", "0.55"), ("speed", "0.4"), ("edgeColor", "#FF7A1A"), ("edgeWidth", "0.12"), ("scale", "5") }), ("ramp", new[] { ("dark", "#2A0800"), ("middle", "#E2541B"), ("light", "#FFE08A"), ("amount", "0.45") }), ("brightness", new[] { ("amount", "1.15") })),
			Make("frozen", ("ramp", new[] { ("dark", "#0B1E3A"), ("middle", "#4FA3D9"), ("light", "#EAFBFF"), ("amount", "0.75") }), ("rim", new[] { ("color", "#C8F6FF"), ("width", "5"), ("intensity", "1.6") }), ("brightness", new[] { ("amount", "1.1"), ("saturation", "0.85") })),
			Make("ghostly", ("ramp", new[] { ("dark", "#0E2A2A"), ("middle", "#5FC9B0"), ("light", "#EFFFF9"), ("amount", "0.8") }), ("rim", new[] { ("color", "#C9FFF0"), ("width", "6"), ("intensity", "1.2"), ("speed", "0.6") }), ("blend", new[] { ("mode", "screen") })),
			Make("energy", ("layer", new[] { ("image", "fx-spark"), ("mix", "add"), ("amount", "0.8"), ("color", "#7FD3FF"), ("scale", "0.5"), ("scrollY", "0.6") }), ("rim", new[] { ("color", "#7FD3FF"), ("width", "4"), ("intensity", "1.4") })),
			Make("shadow", ("brightness", new[] { ("amount", "0.35"), ("saturation", "0.2") }), ("rim", new[] { ("color", "#8A5CFF"), ("width", "3"), ("intensity", "1.2") })),
			Make("haze", ("warp", new[] { ("pinch", "0.1"), ("ripple", "0.9"), ("wavelength", "0.3"), ("speed", "3"), ("show", "0.3") }), ("mask", new[] { ("shape", "circle"), ("softness", "0.6") }))
		};

		private static Preset Make(string id, params (string block, (string key, string value)[] values)[] blocks)
		{
			Preset preset = new Preset { Id = id };
			foreach ((string block, (string key, string value)[] values) in blocks)
			{
				LookBlock made = new LookBlock { Name = block };
				foreach ((string key, string value) in values)
				{
					made.Values[key] = value;
				}
				preset.Blocks.Add(made);
			}
			return preset;
		}

		/// <summary>A copy of a ready stack's blocks by its id, or null.</summary>
		public static List<LookBlock> PresetBlocks(string id)
		{
			return Presets.FirstOrDefault(p => p.Id == id)?.Blocks.Select(b => b.Clone()).ToList();
		}

		/// <summary>The blocks of a file's "shader" object when it is the building-block shader ("blocks" a list: each object a block, "block" its name, "on": false switched off, the rest its values as text), or null when it isn't; items that aren't objects are left out.</summary>
		public static List<LookBlock> Read(ArtJsonObject shader)
		{
			if (!(shader?.Get(ShaderPresetSpec.BlocksKey) is List<object> list))
			{
				return null;
			}
			List<LookBlock> blocks = new List<LookBlock>();
			foreach (ArtJsonObject item in list.OfType<ArtJsonObject>())
			{
				LookBlock block = new LookBlock { Name = item.Get(ShaderBlocks.BlockKey) as string ?? "" };
				object on = item.Get(ShaderBlocks.OnKey);
				block.On = !(on is bool b && !b || on is double d && d == 0 || on is string s && ShaderBlocks.ReadSwitch(s, out bool parsed) && !parsed);
				foreach (string key in item.Keys.Where(k => k != ShaderBlocks.BlockKey && k != ShaderBlocks.OnKey))
				{
					object value = item.Values[key];
					block.Values[key] = value is double number ? number.ToString("R", CultureInfo.InvariantCulture) : value is bool flag ? (flag ? "true" : "false") : value as string ?? ArtJson.Write(value).TrimEnd('\n');
				}
				blocks.Add(block);
			}
			return blocks;
		}

		/// <summary>The blocks as a file's "shader" object: {"blocks": [{"block", "on": false when off, then its values: numbers as numbers, switches as true or false}]}.</summary>
		public static ArtJsonObject Json(IEnumerable<LookBlock> blocks)
		{
			List<object> list = new List<object>();
			foreach (LookBlock block in blocks)
			{
				ArtJsonObject item = new ArtJsonObject();
				item.Set(ShaderBlocks.BlockKey, block.Name);
				if (!block.On)
				{
					item.Set(ShaderBlocks.OnKey, false);
				}
				foreach (KeyValuePair<string, string> value in block.Values)
				{
					item.Set(value.Key, Value(block.Name, value.Key, value.Value));
				}
				list.Add(item);
			}
			ArtJsonObject made = new ArtJsonObject();
			made.Set(ShaderPresetSpec.BlocksKey, list);
			return made;
		}

		/// <summary>A value as a file writes it: a number setting's as a number, a switch's as true or false, the rest as text.</summary>
		private static object Value(string block, string key, string text)
		{
			ShaderBlocks.Setting setting = ShaderBlocks.Knows(block) ? ShaderBlocks.SettingsOf(block).FirstOrDefault(s => s.key == key) : null;
			if (setting?.kind == ShaderBlocks.Switch && ShaderBlocks.ReadSwitch(text, out bool on))
			{
				return on;
			}
			if (setting?.kind != ShaderBlocks.Colour && setting?.kind != ShaderBlocks.Choice && setting?.kind != ShaderBlocks.Image && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
			{
				return number;
			}
			return text;
		}

		/// <summary>The blocks of a body's "shader" (the game's JSON node), or null when it isn't the building-block shader.</summary>
		public static List<LookBlock> FromNode(JSONNode shader)
		{
			if (shader == null || !shader.IsObject || !shader.HasKey(ShaderPresetSpec.BlocksKey))
			{
				return null;
			}
			return ArtJson.Parse(shader.ToString()) is ArtJsonObject json ? Read(json) : null;
		}

		/// <summary>The blocks as a body's "shader" node.</summary>
		public static JSONNode ToNode(IEnumerable<LookBlock> blocks)
		{
			return JSONNode.Parse(ArtJson.Write(Json(blocks)));
		}

		/// <summary>The blocks as the game reads them (its problems in Problems: what it would leave out and why).</summary>
		public static ShaderPresetSpec Spec(IEnumerable<LookBlock> blocks)
		{
			return ShaderPresetSpec.ParseBlocks(blocks.Select(b => b.Settings()));
		}

		/// <summary>What the game would leave out of these blocks on a place, in its words, one line each (none when it draws them all).</summary>
		public static List<string> Problems(IEnumerable<LookBlock> blocks, ShaderBlockTarget target)
		{
			return Spec(blocks).For(target).Problems.ToList();
		}

		/// <summary>The pictures switched-on blocks name that neither the mod's art nor our bundle has (the game would draw without that block), each once.</summary>
		public static List<string> MissingPictures(IEnumerable<LookBlock> blocks, string modRoot)
		{
			List<string> have = Pictures(modRoot);
			return blocks.Where(b => b.On && (b.Name == "layer" || b.Name == "mask" && b.Get("shape") == "image")).Select(b => b.Get("image")).Where(p => !string.IsNullOrWhiteSpace(p) && !ShaderBlocks.OurPictures.Contains(p.Trim()) && !have.Contains(p.Trim(), StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>The blocks a place may have, in the order Mod Studio offers them.</summary>
		public static IReadOnlyList<string> For(ShaderBlockTarget target)
		{
			return ShaderBlocks.Names.Where(n => ShaderBlocks.GoesOn(n, target)).ToList();
		}

		/// <summary>Whether one more block of a name fits beside these (two layers, one of the rest; switched off ones count, as they would be drawn once switched on).</summary>
		public static bool Fits(IEnumerable<LookBlock> blocks, string name)
		{
			return blocks.Count(b => b.Name == name) < ShaderBlocks.MostOf(name);
		}

		/// <summary>Why a value can't be a block's setting, in the game's words, or null when it can.</summary>
		public static string Check(string block, string key, string value)
		{
			ShaderBlocks.Setting setting = ShaderBlocks.Knows(block) ? ShaderBlocks.SettingsOf(block).FirstOrDefault(s => s.key == key) : null;
			return setting == null ? "\"" + block + "\" takes no \"" + key + "\"" : ShaderBlocks.Check(setting, value);
		}

		/// <summary>Whether a file's text names the building-block shader anywhere ("shader": {"blocks": ...} on any of its objects); false when it isn't JSON.</summary>
		public static bool In(string text)
		{
			if (string.IsNullOrEmpty(text) || text.IndexOf("\"" + ShaderPresetSpec.BlocksKey + "\"", StringComparison.Ordinal) < 0)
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
				if (inShader && json.Get(ShaderPresetSpec.BlocksKey) is List<object>)
				{
					return true;
				}
				return json.Keys.Any(key => Says(json.Get(key), key == "shader"));
			}
			return value is List<object> list && list.Any(item => Says(item, false));
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.28 when it names an older version or none, as the building-block shader was just written into one of its files; whether it was raised.</summary>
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
				Debug.LogWarning("STUDIO_BLOCK_SHADERS couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			Debug.Log("STUDIO_BLOCK_SHADERS " + modRoot + " gameApi raised to " + SinceMajor + "." + SinceMinor + " (the building-block shader)");
			return true;
		}

		/// <summary>The pictures of a mod a block can name: every PNG or JPEG under its art/ folders and assets/images/ (at its root or in its packages), by name as the game finds them (the file's name, no extension), each once, in name order.</summary>
		public static List<string> Pictures(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return new List<string>();
			}
			IEnumerable<string> folders = ModFolders.In(modRoot, ArtFolder).Concat(ModFolders.In(modRoot, ModFolders.Assets).Select(a => Path.Combine(a, "images")).Where(Directory.Exists));
			return folders.SelectMany(f => Directory.GetFiles(f, "*", SearchOption.AllDirectories)).Where(LookFiles.IsFrame).Select(Path.GetFileNameWithoutExtension)
				.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Copies a picture of the modder's own into the mod's art/ folder (its name the file's in lower case, letters, digits and dashes; a number added when the mod has another picture of that name) and gives the name a block names it by; null with why when it isn't a PNG or JPEG or can't be copied.</summary>
		public static string CopyPicture(string modRoot, string path, out string problem)
		{
			problem = null;
			if (string.IsNullOrEmpty(path) || !File.Exists(path) || !LookFiles.IsFrame(path))
			{
				problem = StudioText.Get("blocks.picture.missing", ("path", path ?? ""));
				return null;
			}
			string stem = new string(Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
			stem = stem.Length == 0 ? "picture" : stem;
			string folder = Path.Combine(modRoot, ArtFolder);
			string full = Path.GetFullPath(path);
			List<string> taken = Pictures(modRoot);
			string name = stem;
			for (int i = 2; taken.Contains(name, StringComparer.OrdinalIgnoreCase) && !SameFile(Path.Combine(folder, name + Path.GetExtension(path).ToLowerInvariant()), full); i++)
			{
				name = stem + "-" + i;
			}
			string to = Path.Combine(folder, name + Path.GetExtension(path).ToLowerInvariant());
			try
			{
				if (!SameFile(to, full))
				{
					ModChange.Check(new[] { to }, null, modRoot);
					Directory.CreateDirectory(folder);
					File.Copy(full, to, true);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ModChangeBlocked)
			{
				problem = StudioText.Get("blocks.picture.cant_copy", ("why", exception.Message));
				return null;
			}
			return name;
		}

		private static bool SameFile(string a, string b)
		{
			return File.Exists(a) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.Ordinal);
		}

		/// <summary>A block's name in words ("Rim glow"); its own name for one the game hasn't.</summary>
		public static string Words(string block)
		{
			switch (block)
			{
				case "layer":
					return StudioText.Get("blocks.block.layer");
				case "dissolve":
					return StudioText.Get("blocks.block.dissolve");
				case "ramp":
					return StudioText.Get("blocks.block.ramp");
				case "rim":
					return StudioText.Get("blocks.block.rim");
				case "brightness":
					return StudioText.Get("blocks.block.brightness");
				case "mask":
					return StudioText.Get("blocks.block.mask");
				case "frames":
					return StudioText.Get("blocks.block.frames");
				case "blend":
					return StudioText.Get("blocks.block.blend");
				case "warp":
					return StudioText.Get("blocks.block.warp");
				default:
					return block;
			}
		}

		/// <summary>What a block does, in words; empty for one the game hasn't.</summary>
		public static string About(string block)
		{
			switch (block)
			{
				case "layer":
					return StudioText.Get("blocks.about.layer");
				case "dissolve":
					return StudioText.Get("blocks.about.dissolve");
				case "ramp":
					return StudioText.Get("blocks.about.ramp");
				case "rim":
					return StudioText.Get("blocks.about.rim");
				case "brightness":
					return StudioText.Get("blocks.about.brightness");
				case "mask":
					return StudioText.Get("blocks.about.mask");
				case "frames":
					return StudioText.Get("blocks.about.frames");
				case "blend":
					return StudioText.Get("blocks.about.blend");
				case "warp":
					return StudioText.Get("blocks.about.warp");
				default:
					return "";
			}
		}

		/// <summary>A block's setting in words ("Edge colour"); its key for one there is none for.</summary>
		public static string SettingWords(string block, string key)
		{
			switch (block + "." + key)
			{
				case "layer.image":
					return StudioText.Get("blocks.setting.layer.image");
				case "layer.mix":
					return StudioText.Get("blocks.setting.layer.mix");
				case "layer.amount":
					return StudioText.Get("blocks.setting.layer.amount");
				case "layer.color":
					return StudioText.Get("blocks.setting.layer.color");
				case "layer.scale":
					return StudioText.Get("blocks.setting.layer.scale");
				case "layer.scrollX":
					return StudioText.Get("blocks.setting.layer.scroll_x");
				case "layer.scrollY":
					return StudioText.Get("blocks.setting.layer.scroll_y");
				case "dissolve.amount":
					return StudioText.Get("blocks.setting.dissolve.amount");
				case "dissolve.speed":
					return StudioText.Get("blocks.setting.dissolve.speed");
				case "dissolve.edgeColor":
					return StudioText.Get("blocks.setting.dissolve.edge_color");
				case "dissolve.edgeWidth":
					return StudioText.Get("blocks.setting.dissolve.edge_width");
				case "dissolve.scale":
					return StudioText.Get("blocks.setting.dissolve.scale");
				case "ramp.dark":
					return StudioText.Get("blocks.setting.ramp.dark");
				case "ramp.middle":
					return StudioText.Get("blocks.setting.ramp.middle");
				case "ramp.light":
					return StudioText.Get("blocks.setting.ramp.light");
				case "ramp.amount":
					return StudioText.Get("blocks.setting.ramp.amount");
				case "rim.color":
					return StudioText.Get("blocks.setting.rim.color");
				case "rim.width":
					return StudioText.Get("blocks.setting.rim.width");
				case "rim.intensity":
					return StudioText.Get("blocks.setting.rim.intensity");
				case "rim.speed":
					return StudioText.Get("blocks.setting.rim.speed");
				case "brightness.amount":
					return StudioText.Get("blocks.setting.brightness.amount");
				case "brightness.contrast":
					return StudioText.Get("blocks.setting.brightness.contrast");
				case "brightness.saturation":
					return StudioText.Get("blocks.setting.brightness.saturation");
				case "brightness.speed":
					return StudioText.Get("blocks.setting.brightness.speed");
				case "mask.shape":
					return StudioText.Get("blocks.setting.mask.shape");
				case "mask.image":
					return StudioText.Get("blocks.setting.mask.image");
				case "mask.softness":
					return StudioText.Get("blocks.setting.mask.softness");
				case "mask.size":
					return StudioText.Get("blocks.setting.mask.size");
				case "mask.angle":
					return StudioText.Get("blocks.setting.mask.angle");
				case "mask.invert":
					return StudioText.Get("blocks.setting.mask.invert");
				case "blend.mode":
					return StudioText.Get("blocks.setting.blend.mode");
				case "warp.pinch":
					return StudioText.Get("blocks.setting.warp.pinch");
				case "warp.swirl":
					return StudioText.Get("blocks.setting.warp.swirl");
				case "warp.ripple":
					return StudioText.Get("blocks.setting.warp.ripple");
				case "warp.wavelength":
					return StudioText.Get("blocks.setting.warp.wavelength");
				case "warp.speed":
					return StudioText.Get("blocks.setting.warp.speed");
				case "warp.show":
					return StudioText.Get("blocks.setting.warp.show");
				default:
					return key;
			}
		}

		/// <summary>One of a choice setting's words in words ("Adding light" for a mix's add); the word itself for one there is none for.</summary>
		public static string ChoiceWords(string key, string choice)
		{
			switch (key + "." + choice)
			{
				case "mix.over":
					return StudioText.Get("blocks.choice.mix.over");
				case "mix.add":
					return StudioText.Get("blocks.choice.mix.add");
				case "mix.multiply":
					return StudioText.Get("blocks.choice.mix.multiply");
				case "shape.circle":
					return StudioText.Get("blocks.choice.shape.circle");
				case "shape.linear":
					return StudioText.Get("blocks.choice.shape.linear");
				case "shape.image":
					return StudioText.Get("blocks.choice.shape.image");
				case "mode.normal":
					return StudioText.Get("blocks.choice.mode.normal");
				case "mode.add":
					return StudioText.Get("blocks.choice.mode.add");
				case "mode.multiply":
					return StudioText.Get("blocks.choice.mode.multiply");
				case "mode.screen":
					return StudioText.Get("blocks.choice.mode.screen");
				default:
					return choice;
			}
		}

		/// <summary>A ready stack's name in words ("Burning away").</summary>
		public static string PresetWords(string id)
		{
			switch (id)
			{
				case "burning":
					return StudioText.Get("blocks.preset.burning");
				case "frozen":
					return StudioText.Get("blocks.preset.frozen");
				case "ghostly":
					return StudioText.Get("blocks.preset.ghostly");
				case "energy":
					return StudioText.Get("blocks.preset.energy");
				case "shadow":
					return StudioText.Get("blocks.preset.shadow");
				case "haze":
					return StudioText.Get("blocks.preset.haze");
				default:
					return id;
			}
		}

		/// <summary>What a ready stack looks like, in words.</summary>
		public static string PresetAbout(string id)
		{
			switch (id)
			{
				case "burning":
					return StudioText.Get("blocks.preset_about.burning");
				case "frozen":
					return StudioText.Get("blocks.preset_about.frozen");
				case "ghostly":
					return StudioText.Get("blocks.preset_about.ghostly");
				case "energy":
					return StudioText.Get("blocks.preset_about.energy");
				case "shadow":
					return StudioText.Get("blocks.preset_about.shadow");
				case "haze":
					return StudioText.Get("blocks.preset_about.haze");
				default:
					return "";
			}
		}

		/// <summary>A picture a block names, in words: one of our bundle's by what it is, the mod's by its name.</summary>
		public static string PictureWords(string picture)
		{
			return ShaderBlocks.OurPictures.Contains(picture) ? ParticleWords.BundlePicture(picture) : picture;
		}

		/// <summary>The blocks in a few words, for the look's line ("Dissolve, Colour ramp and Rim glow"; switched off ones left out).</summary>
		public static string Line(IEnumerable<LookBlock> blocks)
		{
			List<string> on = blocks.Where(b => b.On && ShaderBlocks.Knows(b.Name)).Select(b => Words(b.Name)).ToList();
			return on.Count == 0 ? StudioText.Get("blocks.line.none") : StudioText.List(on);
		}
	}
}
