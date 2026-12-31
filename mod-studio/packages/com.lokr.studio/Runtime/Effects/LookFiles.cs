using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>Where a look's art comes from, as only the program keeps it (source/studio/looks/&lt;name&gt;.json, which the game never reads, beside the name the modder gave it in their own words): the art file or folder (inside the mod relative to it, else a full path) and the Aseprite tag, Krita storyboard scene or PNG folder picked in it (null: its first).</summary>
	public sealed class LookSource
	{
		/// <summary>The art file or folder.</summary>
		public string Path;

		/// <summary>The animation picked in it by the artist's name for it, or null for the first.</summary>
		public string Animation;

		/// <summary>The detail its frames are written with (LookArt.Detail: the most pixels on their longer side, 0 as drawn), or null for the standard.</summary>
		public int? Detail;
	}

	/// <summary>A mod's sprite effects and projectiles as files, exactly as the moddable game reads them (docs/modding/mod-assets.md, "Sprite effects and projectiles"): a folder assets/scenario/&lt;name&gt;/ (or the game's short folders effects/&lt;name&gt;/ and projectiles/&lt;name&gt;/, read as the same bundle) holding fx.json or projectile.json (only the settings the game knows: ModAssets.FxKeys, ProjectileKeys) and the frames, in file name order (frame_000.png ...); the art they come from noted in source/studio/looks/. A look is edited where it is; a new one goes in assets/scenario. Files are written only when their text changed.</summary>
	public static class LookFiles
	{
		/// <summary>The folder of looks in a mod (the game's scenario bundle's), where a new one goes.</summary>
		public const string Folder = "assets/scenario";

		/// <summary>Every folder of a mod the game reads looks from, in the game's order (ModFolders: assets/scenario, then the folders named for what they hold, effects/ and projectiles/); a name in two of them is the first's, as the game takes it.</summary>
		public static readonly IReadOnlyList<string> Folders = new[] { Folder, "effects", "projectiles" };

		/// <summary>The folder of what only the program keeps about each look.</summary>
		public const string NotesFolder = ModFolders.Source + "/studio/looks";

		/// <summary>The settings an fx.json may hold (the game refuses any other).</summary>
		public static IReadOnlyList<string> EffectKeys => ModAssets.FxKeys;

		/// <summary>The settings a projectile.json may hold (the game refuses any other).</summary>
		public static IReadOnlyList<string> ProjectileKeys => ModAssets.ProjectileKeys;

		private static readonly Regex NameRule = new Regex("^[A-Za-z][A-Za-z0-9_]*$");

		/// <summary>A look's folder in a mod: where the mod has it (the first of Folders holding its settings file), else in assets/scenario, where a new one goes.</summary>
		public static string FolderOf(string modRoot, string name)
		{
			string root = Path.GetFullPath(modRoot);
			foreach (string folder in Folders)
			{
				string there = Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar), name);
				if (HasSettings(there))
				{
					return there;
				}
			}
			return Path.Combine(root, Folder.Replace('/', Path.DirectorySeparatorChar), name);
		}

		/// <summary>Whether a folder holds a look's settings file (fx.json or projectile.json).</summary>
		private static bool HasSettings(string folder)
		{
			return File.Exists(Path.Combine(folder, LookDraft.SettingsFileOf(LookKind.Projectile))) || File.Exists(Path.Combine(folder, LookDraft.SettingsFileOf(LookKind.Effect)));
		}

		/// <summary>A look's settings file in a mod.</summary>
		public static string SettingsPath(string modRoot, LookKind kind, string name)
		{
			return Path.Combine(FolderOf(modRoot, name), LookDraft.SettingsFileOf(kind));
		}

		/// <summary>The note of where a look's art comes from.</summary>
		public static string NotePath(string modRoot, string name)
		{
			return Path.Combine(Path.GetFullPath(modRoot), NotesFolder.Replace('/', Path.DirectorySeparatorChar), name + ".json");
		}

		/// <summary>Whether a name can be a look's (a letter, then letters, digits and _; the game finds looks by it).</summary>
		public static bool ValidName(string name)
		{
			return !string.IsNullOrEmpty(name) && NameRule.IsMatch(name);
		}

		/// <summary>A look's name made from words ("Spark bolt" to SparkBolt; an effect's ends in FXMega, as the game's do, since only a name holding Mega is played as an FXMega by every action), not one taken.</summary>
		public static string NameFrom(string words, LookKind kind, Func<string, bool> taken = null)
		{
			StringBuilder name = new StringBuilder();
			foreach (string word in Regex.Split(Ascii(words ?? ""), "[^A-Za-z0-9]+").Where(w => w.Length > 0))
			{
				name.Append(char.ToUpperInvariant(word[0])).Append(word.Substring(1));
			}
			string made = name.Length == 0 ? (kind == LookKind.Projectile ? "My" : "MyEffect") : name.ToString();
			if (!char.IsLetter(made[0]))
			{
				made = (kind == LookKind.Projectile ? "Shot" : "Effect") + made;
			}
			if (kind == LookKind.Projectile && !made.EndsWith("Projectile", StringComparison.Ordinal))
			{
				made += "Projectile";
			}
			if (kind == LookKind.Effect && made.IndexOf("Mega", StringComparison.Ordinal) < 0)
			{
				made += "FXMega";
			}
			string chosen = made;
			for (int n = 2; taken != null && taken(chosen); n++)
			{
				chosen = made + n.ToString(CultureInfo.InvariantCulture);
			}
			return chosen;
		}

		private static string Ascii(string text)
		{
			string decomposed = text.Normalize(NormalizationForm.FormD);
			return new string(decomposed.Where(c => c < 128).ToArray());
		}

		/// <summary>A mod's looks: every folder of assets/scenario, effects/ and projectiles/ holding fx.json or projectile.json, by name (a name once, the first folder's, as the game takes it).</summary>
		public static List<(string name, LookKind kind)> List(string modRoot)
		{
			List<(string name, LookKind kind)> looks = new List<(string, LookKind)>();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string root = Path.GetFullPath(modRoot);
			foreach (string kept in Folders)
			{
				string folder = Path.Combine(root, kept.Replace('/', Path.DirectorySeparatorChar));
				if (!Directory.Exists(folder))
				{
					continue;
				}
				foreach (string dir in Directory.GetDirectories(folder).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
				{
					string name = Path.GetFileName(dir);
					LookKind? kind = File.Exists(Path.Combine(dir, LookDraft.SettingsFileOf(LookKind.Projectile))) ? LookKind.Projectile : File.Exists(Path.Combine(dir, LookDraft.SettingsFileOf(LookKind.Effect))) ? LookKind.Effect : (LookKind?)null;
					if (kind.HasValue && seen.Add(name))
					{
						looks.Add((name, kind.Value));
					}
				}
			}
			return looks.OrderBy(l => l.name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Whether a mod has a look of this name (either kind).</summary>
		public static bool Has(string modRoot, string name)
		{
			return List(modRoot).Any(l => string.Equals(l.name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>A mod's look read from its settings file (null when it has none of that name), its size read with the scale the game draws it at (scaleOf: a projectile's template's; null: 1); a setting it can't read keeps its default and is kept as it is.</summary>
		public static LookDraft Load(string modRoot, string name, Func<LookDraft, double> scaleOf = null)
		{
			(string name, LookKind kind) found = List(modRoot).FirstOrDefault(l => string.Equals(l.name, name, StringComparison.OrdinalIgnoreCase));
			if (found.name == null)
			{
				return null;
			}
			LookDraft draft = LookDraft.New(found.kind, found.name);
			string path = SettingsPath(modRoot, found.kind, found.name);
			ArtJsonObject settings;
			try
			{
				settings = ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject ?? new ArtJsonObject();
			}
			catch (Exception exception) when (exception is IOException || exception is FormatException)
			{
				settings = new ArtJsonObject();
			}
			Read(draft, settings, LongestSide(FramesOf(modRoot, found.name)), scaleOf, stage => LongestSide(StageFrames(modRoot, found.name, stage)));
			return draft;
		}

		/// <summary>Fills a draft from its file's settings (the frames' longer side in pixels, drawn at the scale scaleOf gives, gives its size from pixelsPerUnit; a stage's, by its name, stageLongest gives), its stages, shake and the fight waiting for it too.</summary>
		public static void Read(LookDraft draft, ArtJsonObject settings, int longest, Func<LookDraft, double> scaleOf = null, Func<string, int> stageLongest = null)
		{
			double? pixelsPerUnit = null;
			string castCreate = null;
			string remove = null;
			foreach (string key in settings.Keys)
			{
				object value = settings.Values[key];
				switch (key)
				{
					case "fps" when value is double fps && fps > 0:
						draft.Fps = Math.Round(fps, 3);
						continue;
					case "pixelsPerUnit" when value is double ppu && ppu > 0:
						pixelsPerUnit = ppu;
						continue;
					case "shader" when value is ArtJsonObject shader && (shader.Get(ShaderPresetSpec.PresetKey) is string || shader.Get(ShaderPresetSpec.BundleKey) is string || shader.Get(ShaderPresetSpec.BlocksKey) is List<object>):
						draft.Shader = LookShader.Read(shader);
						continue;
					case "template" when draft.Kind == LookKind.Projectile && value is string template && template.Length > 0:
						draft.Template = template;
						continue;
					case "trail" when draft.Kind == LookKind.Projectile && value is string trail && ModAssets.ProjectileTrails.Contains(trail):
						draft.Trail = trail;
						continue;
					case SharpPixels.Key when SharpPixels.Read(value).HasValue:
						draft.Sharp = SharpPixels.Read(value);
						continue;
					case "attachPoint" when draft.Kind == LookKind.Effect && value is string point:
						draft.AttachPoint = point.TrimStart('#').Length == 0 ? LookDraft.DefaultAttachPoint : point.TrimStart('#');
						continue;
					case "detached" when draft.Kind == LookKind.Effect && value is bool detached:
						draft.Detached = detached;
						continue;
					case "loops" when draft.Kind == LookKind.Effect && value is bool loops:
						draft.Loops = loops;
						continue;
					case "duration" when draft.Kind == LookKind.Effect && value is double duration && duration > 0:
						draft.Duration = duration;
						continue;
					case "soundId" when draft.Kind == LookKind.Effect && value is string sound:
						draft.Sound = sound.Length == 0 ? null : sound;
						continue;
					case "castCreateEvent" when draft.Kind == LookKind.Effect && value is string cast && (cast == "AbilityStart" || cast == "AbilityAction"):
						castCreate = cast;
						continue;
					case "removeEvent" when draft.Kind == LookKind.Effect && value is string removed && removed == "AbilityEnd":
						remove = removed;
						continue;
					case "shake" when LookStages.ReadShake(value) != null || value is bool:
						draft.Shake = LookStages.ReadShake(value);
						continue;
					case "holdsTurn" when draft.Kind == LookKind.Effect && value is bool waits:
						draft.Waits = waits;
						continue;
					case "holdsTurn" when draft.Kind == LookKind.Effect && value is double most && most > 0:
						draft.Waits = true;
						draft.WaitsFor = most;
						continue;
					case "finishEvent" when draft.Kind == LookKind.Effect && value is string finish && finish.Length > 0:
						draft.FinishEvent = finish;
						continue;
					case string shot when draft.Kind == LookKind.Projectile && LookShots.Modelled.Contains(shot) && LookShots.Read(draft, shot, value):
						continue;
					case "stages" when draft.Kind == LookKind.Effect && value is List<object> stages && stages.Count > 0 && stages.All(e => e is ArtJsonObject):
						draft.Stages = stages.Cast<ArtJsonObject>().Select((e, i) => LookStages.Read(e, settings, i + 1, stageLongest)).ToList();
						continue;
				}
				draft.Kept.Add(new KeyValuePair<string, string>(key, ArtJson.Write(value).TrimEnd('\n')));
			}
			draft.Timing = castCreate == "AbilityStart" ? LookTiming.AtStart : LookTiming.AtAction;
			draft.ParticlesAlone = draft.Kind == LookKind.Projectile && draft.Particles.Count > 0 && longest <= 0;
			draft.DrawScale = scaleOf?.Invoke(draft) ?? 1;
			if (pixelsPerUnit.HasValue)
			{
				draft.SizePercent = LookDraft.SizeOf(pixelsPerUnit.Value, longest, draft.DrawScale);
			}
		}

		/// <summary>A setting's value as text: a number as the file has it, else its string.</summary>
		private static string Text(object value)
		{
			return value is double number ? number.ToString("R", CultureInfo.InvariantCulture) : value as string ?? ArtJson.Write(value).TrimEnd('\n');
		}

		/// <summary>A look's settings file text: only what differs from the game's defaults, in the order the game's docs list them (the frames' longer side in pixels gives pixelsPerUnit from its size; a stage's, by its name, stageLongest gives); an effect in stages its stages, the fight waiting for it, the settings it keeps and its shader.</summary>
		public static string Text(LookDraft draft, int longest, Func<string, int> stageLongest = null)
		{
			ArtJsonObject root = new ArtJsonObject();
			if (draft.Staged)
			{
				root.Set("stages", draft.Stages.Select(st => (object)LookStages.Write(st, stageLongest?.Invoke(st.Name) ?? 0)).ToList());
				if (draft.Waits)
				{
					root.Set("holdsTurn", WaitsJson(draft));
				}
				if (draft.FinishEvent != LookDraft.DefaultFinishEvent && !string.IsNullOrEmpty(draft.FinishEvent))
				{
					root.Set("finishEvent", draft.FinishEvent);
				}
				return Finish(draft, root);
			}
			if (draft.Kind == LookKind.Projectile)
			{
				root.Set("template", string.IsNullOrEmpty(draft.Template) ? LookDraft.DefaultTemplate : draft.Template);
			}
			else
			{
				root.Set("attachPoint", string.IsNullOrEmpty(draft.AttachPoint) ? LookDraft.DefaultAttachPoint : draft.AttachPoint);
				if (draft.Detached)
				{
					root.Set("detached", true);
				}
				if (draft.Duration.HasValue)
				{
					root.Set("duration", Math.Round(draft.Duration.Value, 3));
				}
				if (draft.Loops)
				{
					root.Set("loops", true);
				}
			}
			ShotKind shot = draft.Shot;
			if (shot == ShotKind.Frames || shot == ShotKind.Ray)
			{
				root.Set("fps", Math.Round(Math.Max(0.1, draft.Fps), 3));
			}
			if (shot == ShotKind.Frames)
			{
				root.Set("pixelsPerUnit", draft.PixelsPerUnit(longest));
			}
			if ((shot == ShotKind.Frames || shot == ShotKind.Ray) && draft.Sharp.HasValue)
			{
				root.Set(SharpPixels.Key, SharpPixels.Word(draft.Sharp.Value));
			}
			if (draft.Kind == LookKind.Projectile && !string.IsNullOrEmpty(draft.Trail) && draft.Trail != ModAssets.OwnTrail)
			{
				root.Set("trail", draft.Trail);
			}
			if (draft.Kind == LookKind.Projectile)
			{
				LookShots.Write(draft, root);
			}
			if (draft.Kind == LookKind.Effect)
			{
				if (draft.Timing == LookTiming.AtStart)
				{
					root.Set("castCreateEvent", "AbilityStart");
				}
				if (draft.Loops)
				{
					root.Set("removeEvent", "AbilityEnd");
				}
				if (!string.IsNullOrEmpty(draft.Sound))
				{
					root.Set("soundId", draft.Sound);
				}
				if (draft.Waits)
				{
					root.Set("holdsTurn", WaitsJson(draft));
				}
				if (draft.FinishEvent != LookDraft.DefaultFinishEvent && !string.IsNullOrEmpty(draft.FinishEvent))
				{
					root.Set("finishEvent", draft.FinishEvent);
				}
			}
			if (draft.Shake != null)
			{
				root.Set("shake", LookStages.ShakeJson(draft.Shake));
			}
			return Finish(draft, root);
		}

		/// <summary>The fight waiting for an effect as its file writes it: true for the game's most (10 s), else its most in seconds.</summary>
		private static object WaitsJson(LookDraft draft)
		{
			return draft.WaitsFor.HasValue ? (object)Math.Round(draft.WaitsFor.Value, 3) : true;
		}

		/// <summary>A settings file's end: the settings kept that the game knows (not over one written), then the shader preset.</summary>
		private static string Finish(LookDraft draft, ArtJsonObject root)
		{
			IReadOnlyList<string> known = draft.Kind == LookKind.Projectile ? ProjectileKeys : EffectKeys;
			foreach (KeyValuePair<string, string> kept in draft.Kept)
			{
				if (known.Contains(kept.Key) && !root.Keys.Contains(kept.Key))
				{
					try
					{
						root.Set(kept.Key, ArtJson.Parse(kept.Value));
					}
					catch (ArtJsonException)
					{
					}
				}
			}
			if (draft.Shader != null && draft.Shader.Written)
			{
				root.Set("shader", LookStages.ShaderJson(draft.Shader));
			}
			return ArtJson.Write(root);
		}

		/// <summary>Writes a look's settings into its folder (made when missing; the other kind's file taken out), only when the text changed, its mod's gameApi raised when it says Sharp pixels (SharpPixels.NeedsApi), draws a shader of its bundles (BundleShaders.NeedsApi) or the building-block shader (BlockShaders.NeedsApi); the file's full path, and whether it was written.</summary>
		public static (string path, bool written) Save(string modRoot, LookDraft draft)
		{
			if (!ValidName(draft.Name))
			{
				throw new ArgumentException("a look's name is a letter, then letters, digits and _: \"" + draft.Name + "\"");
			}
			string folder = FolderOf(modRoot, draft.Name);
			Directory.CreateDirectory(folder);
			string other = Path.Combine(folder, LookDraft.SettingsFileOf(draft.Kind == LookKind.Effect ? LookKind.Projectile : LookKind.Effect));
			if (File.Exists(other))
			{
				File.Delete(other);
			}
			string path = Path.Combine(folder, draft.SettingsFile);
			string text = Text(draft, LongestSide(FramesOf(modRoot, draft.Name)), stage => LongestSide(StageFrames(modRoot, draft.Name, stage)));
			bool written = FlipbookWriter.WriteIfChanged(path, Encoding.UTF8.GetBytes(text));
			if (SharpPixels.In(text))
			{
				SharpPixels.NeedsApi(modRoot);
			}
			if (BundleShaders.In(text))
			{
				BundleShaders.NeedsApi(modRoot);
			}
			if (BlockShaders.In(text))
			{
				BlockShaders.NeedsApi(modRoot);
			}
			return (path, written);
		}

		/// <summary>A staged effect's stage's folder of frames in the mod (assets/scenario/&lt;look&gt;/&lt;stage&gt;).</summary>
		public static string StageFolder(string modRoot, string name, string stage)
		{
			return Path.Combine(FolderOf(modRoot, name), stage);
		}

		/// <summary>A stage's frames in the order the game plays them (every PNG or JPEG in its folder, by file name).</summary>
		public static List<string> StageFrames(string modRoot, string name, string stage)
		{
			string folder = StageFolder(modRoot, name, stage);
			if (string.IsNullOrEmpty(stage) || !Directory.Exists(folder))
			{
				return new List<string>();
			}
			return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(IsFrame).OrderBy(p => p, StringComparer.Ordinal).ToList();
		}

		/// <summary>Where a stage's art comes from (noted in the look's note under "stages"), or null when none is noted.</summary>
		public static LookSource ReadStageSource(string modRoot, string name, string stage)
		{
			ArtJsonObject noted = Note(modRoot, name)?.Child("stages")?.Child(stage);
			string art = noted?.Get("art") as string;
			if (string.IsNullOrEmpty(art))
			{
				return null;
			}
			string full = System.IO.Path.IsPathRooted(art) ? art : System.IO.Path.Combine(System.IO.Path.GetFullPath(modRoot), art.Replace('/', System.IO.Path.DirectorySeparatorChar));
			return new LookSource { Path = full, Animation = noted.Get("animation") as string, Detail = DetailIn(noted) };
		}

		/// <summary>Notes where a stage's art comes from (null: none), keeping the rest of the look's note; the note's full path.</summary>
		public static string WriteStageSource(string modRoot, string name, string stage, LookSource source)
		{
			ArtJsonObject note = Note(modRoot, name) ?? new ArtJsonObject();
			ArtJsonObject stages = note.Child("stages") ?? new ArtJsonObject();
			if (source == null)
			{
				stages.Remove(stage);
			}
			else
			{
				ArtJsonObject noted = new ArtJsonObject();
				string root = System.IO.Path.GetFullPath(modRoot).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
				string full = System.IO.Path.GetFullPath(source.Path);
				noted.Set("art", full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace(System.IO.Path.DirectorySeparatorChar, '/') : full);
				if (!string.IsNullOrEmpty(source.Animation))
				{
					noted.Set("animation", source.Animation);
				}
				if (source.Detail.HasValue)
				{
					noted.Set("detail", (double)Math.Max(0, source.Detail.Value));
				}
				stages.Set(stage, noted);
			}
			if (stages.Keys.Count > 0)
			{
				note.Set("stages", stages);
			}
			else
			{
				note.Remove("stages");
			}
			return WriteNote(modRoot, name, note);
		}

		/// <summary>Takes the note of where a look's own art comes from away (its art moved into a stage), keeping the rest of its note; the note's full path.</summary>
		public static string ForgetSource(string modRoot, string name)
		{
			ArtJsonObject note = Note(modRoot, name) ?? new ArtJsonObject();
			note.Remove("art");
			note.Remove("animation");
			note.Remove("detail");
			return WriteNote(modRoot, name, note);
		}

		/// <summary>Takes a look out of a mod: its folder and its note.</summary>
		public static void Delete(string modRoot, string name)
		{
			string folder = FolderOf(modRoot, name);
			if (Directory.Exists(folder))
			{
				Directory.Delete(folder, true);
			}
			string note = NotePath(modRoot, name);
			if (File.Exists(note))
			{
				File.Delete(note);
			}
		}

		/// <summary>A look's frames in the order the game plays them (every PNG or JPEG in its folder, by file name as the game sorts them).</summary>
		public static List<string> FramesOf(string modRoot, string name)
		{
			string folder = FolderOf(modRoot, name);
			if (!Directory.Exists(folder))
			{
				return new List<string>();
			}
			return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(IsFrame).OrderBy(p => p, StringComparer.Ordinal).ToList();
		}

		/// <summary>Whether a file is one of a look's frames (a PNG or JPEG).</summary>
		public static bool IsFrame(string path)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();
			return ext == ".png" || ext == ".jpg" || ext == ".jpeg";
		}

		/// <summary>The longer side of a look's first frame, in pixels (0 without frames or when it can't be read).</summary>
		public static int LongestSide(IReadOnlyList<string> frames)
		{
			if (frames == null || frames.Count == 0)
			{
				return 0;
			}
			try
			{
				ArtImage first = ArtPng.Decode(File.ReadAllBytes(frames[0]));
				return Math.Max(first.Width, first.Height);
			}
			catch (Exception exception) when (exception is IOException || exception is ArtReadException || exception is FormatException || exception is ArgumentException)
			{
				return 0;
			}
		}

		/// <summary>Where a mod's look's art comes from, or null when none is noted.</summary>
		public static LookSource ReadSource(string modRoot, string name)
		{
			string path = NotePath(modRoot, name);
			if (!File.Exists(path))
			{
				return null;
			}
			try
			{
				ArtJsonObject note = ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject;
				string art = note?.Get("art") as string;
				if (string.IsNullOrEmpty(art))
				{
					return null;
				}
				string full = System.IO.Path.IsPathRooted(art) ? art : System.IO.Path.Combine(System.IO.Path.GetFullPath(modRoot), art.Replace('/', System.IO.Path.DirectorySeparatorChar));
				return new LookSource { Path = full, Animation = note.Get("animation") as string, Detail = DetailIn(note) };
			}
			catch (Exception exception) when (exception is IOException || exception is FormatException)
			{
				return null;
			}
		}

		/// <summary>The name a modder gave a look, in their own words and language, as the screens show it (noted when it was made), else its name as words (LookNames).</summary>
		public static string Shown(string modRoot, string name)
		{
			if (!string.IsNullOrEmpty(modRoot) && !string.IsNullOrEmpty(name))
			{
				string words = Note(modRoot, name)?.Get("words") as string;
				if (!string.IsNullOrWhiteSpace(words))
				{
					return words.Trim();
				}
			}
			return LookNames.Words(name);
		}

		/// <summary>Notes the name a modder gave a look in their own words (kept beside where its art comes from); the note's full path.</summary>
		public static string WriteWords(string modRoot, string name, string words)
		{
			ArtJsonObject note = Note(modRoot, name) ?? new ArtJsonObject();
			note.Set("words", (words ?? "").Trim());
			return WriteNote(modRoot, name, note);
		}

		/// <summary>A look's note as an object, or null when it has none or it can't be read.</summary>
		private static ArtJsonObject Note(string modRoot, string name)
		{
			string path = NotePath(modRoot, name);
			if (!File.Exists(path))
			{
				return null;
			}
			try
			{
				return ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject;
			}
			catch (Exception exception) when (exception is IOException || exception is FormatException)
			{
				return null;
			}
		}

		private static string WriteNote(string modRoot, string name, ArtJsonObject note)
		{
			string path = NotePath(modRoot, name);
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
			FlipbookWriter.WriteIfChanged(path, Encoding.UTF8.GetBytes(ArtJson.Write(note)));
			return path;
		}

		/// <summary>The detail a note keeps for a look's or stage's frames ("detail": the most pixels on their longer side, 0 as drawn), or null for the standard.</summary>
		private static int? DetailIn(ArtJsonObject noted)
		{
			return noted?.Get("detail") is double detail ? Math.Max(0, (int)Math.Round(detail)) : (int?)null;
		}

		/// <summary>Notes where a look's art comes from (a path inside the mod kept relative to it) and the detail its frames are written with, keeping the rest of its note; the note's full path.</summary>
		public static string WriteSource(string modRoot, string name, LookSource source)
		{
			ArtJsonObject note = Note(modRoot, name) ?? new ArtJsonObject();
			note.Remove("animation");
			note.Remove("detail");
			if (source.Detail.HasValue)
			{
				note.Set("detail", (double)Math.Max(0, source.Detail.Value));
			}
			string root = System.IO.Path.GetFullPath(modRoot).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
			string full = System.IO.Path.GetFullPath(source.Path);
			note.Set("art", full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace(System.IO.Path.DirectorySeparatorChar, '/') : full);
			if (!string.IsNullOrEmpty(source.Animation))
			{
				note.Set("animation", source.Animation);
			}
			return WriteNote(modRoot, name, note);
		}
	}
}
