using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Repaint;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Import
{
	/// <summary>What one mod got from an import: its folder and name, whether it was made by it, the files written, those already so, those kept because they changed in the mod since an earlier import (or are the mod's own), and the characters, abilities, adventures, atlases and maps it now holds from the import.</summary>
	public sealed class ImportModResult
	{
		/// <summary>The mod's folder.</summary>
		public string Root;

		/// <summary>The mod's name.</summary>
		public string Name;

		/// <summary>Whether the import made it.</summary>
		public bool Made;

		/// <summary>The files written (relative to the mod).</summary>
		public readonly List<string> Written = new List<string>();

		/// <summary>The files that already held what the import would write.</summary>
		public readonly List<string> Unchanged = new List<string>();

		/// <summary>The files kept as they are: changed in the mod since they were imported, or the mod's own.</summary>
		public readonly List<string> Kept = new List<string>();

		/// <summary>The text keys kept as they are (changed in the mod since they were imported), by language.</summary>
		public int KeptText;

		/// <summary>The characters (their ids, as Mod Studio lists them) the imported unit files define.</summary>
		public readonly List<string> Characters = new List<string>();

		/// <summary>The ability ids the imported ability files define.</summary>
		public readonly List<string> Abilities = new List<string>();

		/// <summary>The game's units and abilities it replaces whole (patches).</summary>
		public readonly List<string> Replaces = new List<string>();

		/// <summary>The adventures it got from the import (a Lab adventure project's), by id.</summary>
		public readonly List<string> Adventures = new List<string>();

		/// <summary>The atlases it got or added polaroids to (a Lab atlas project's), by id (main for the game's).</summary>
		public readonly List<string> Atlases = new List<string>();

		/// <summary>The maps it got (drawn in the Lab), by name.</summary>
		public readonly List<string> Maps = new List<string>();

		/// <summary>The quests it got (a Lab adventure's combat quests), by id.</summary>
		public readonly List<string> Quests = new List<string>();

		/// <summary>The encounters it got (a Lab encounter project's), each with its battlefield of the same name, by id.</summary>
		public readonly List<string> Encounters = new List<string>();

		/// <summary>What the game's checks found in the adventures, atlases, maps, quests, encounters and battlefields it got (ImportChecks).</summary>
		public readonly List<Lokr.Studio.Adventures.ModAdventureFinding> AdventureFindings = new List<Lokr.Studio.Adventures.ModAdventureFinding>();

		/// <summary>Whether it got an adventure, atlas, map or encounter.</summary>
		public bool GotAdventures => Adventures.Count + Atlases.Count + Maps.Count + Encounters.Count > 0;
	}

	/// <summary>What an import did: each mod with its files, what went wrong on the way (in words), the pieces not taken (unticked, or that can't be), and what the game said reading the mods.</summary>
	public sealed class ImportReport
	{
		/// <summary>The mods imported into.</summary>
		public readonly List<ImportModResult> Mods = new List<ImportModResult>();

		/// <summary>What went wrong on the way, in words.</summary>
		public readonly List<string> Problems = new List<string>();

		/// <summary>The pieces not taken.</summary>
		public readonly List<ImportItem> NotTaken = new List<ImportItem>();

		/// <summary>What the game said reading the imported mods (its errors naming them), once checked (ImportChecks).</summary>
		public readonly List<string> GameErrors = new List<string>();

		/// <summary>How many pieces were imported.</summary>
		public int Imported;
	}

	/// <summary>Imports what a plan found, as decided (ImportDecide), a step at a time so the window keeps drawing (Steps, each frame's work kept short) or all at once (All): for each pack its mod (made when new: StudioMods.Create), its ticked pieces put into an output, reskins cut into repaints of the characters' bodies (the game's rig from their view, each part the reskin changed a picture), sounds and repainted bodies given to their units, then every file written through the mod's import record (a file the import wrote and nobody changed since is written again when its piece changed; one changed in the mod since, or the mod's own, is kept and said), text merged into the mod's tables the same way, what each of the pack's ids became noted (an import of it again keeps them), the mod's gameApi raised when it got adventures or atlases (AtlasDraft.NeedsApi, as their screens raise it; atlases to their format's, NeedsFormatApi) or a fight that needs it, the screens' content told of what was written (WorkbenchSession.FilesWritten), and the record saved.</summary>
	public sealed class ImportRun
	{
		/// <summary>How long one step works before the window draws again, in milliseconds.</summary>
		public const double StepMs = 25;

		private readonly ImportPlan plan;

		private readonly ImportOptions options;

		private int done;

		private int total = 1;

		/// <summary>An import of a plan as decided with these options.</summary>
		public ImportRun(ImportPlan plan, ImportOptions options)
		{
			this.plan = plan;
			this.options = options;
		}

		/// <summary>What it did so far (whole once Done).</summary>
		public ImportReport Report { get; } = new ImportReport();

		/// <summary>How far it is, 0 to 1.</summary>
		public float Progress => Math.Min(1f, done / (float)Math.Max(1, total));

		/// <summary>What it is doing now, in words.</summary>
		public string Doing { get; private set; } = "";

		/// <summary>Whether it has finished.</summary>
		public bool Done { get; private set; }

		/// <summary>Imports the whole plan at once; its report.</summary>
		public static ImportReport All(ImportPlan plan, ImportOptions options)
		{
			ImportRun run = new ImportRun(plan, options);
			IEnumerator steps = run.Steps(double.MaxValue);
			while (steps.MoveNext())
			{
			}
			return run.Report;
		}

		/// <summary>The import as steps: each yields once it has worked StepMs (or the time given).</summary>
		public IEnumerator Steps(double stepMs = StepMs)
		{
			List<ImportPack> packs = plan.Packs.Where(p => p.Items.Any(i => i.Taken)).ToList();
			total = Math.Max(1, packs.Sum(p => p.Items.Count(i => i.Taken) * 2 + 2));
			Report.NotTaken.AddRange(plan.Items.Where(i => !i.Taken));
			Stopwatch clock = Stopwatch.StartNew();
			Dictionary<string, (ImportModResult result, ImportRecord record, HashSet<string> written)> mods = new Dictionary<string, (ImportModResult, ImportRecord, HashSet<string>)>(StringComparer.Ordinal);
			foreach (ImportPack pack in packs)
			{
				Doing = StudioText.Get("import.doing.pack", ("pack", Path.GetFileName(pack.Folder)));
				if (!mods.TryGetValue(pack.Target, out (ImportModResult result, ImportRecord record, HashSet<string> written) mod))
				{
					ImportModResult result = new ImportModResult { Root = pack.Target };
					try
					{
						if (pack.NewMod && !File.Exists(Path.Combine(pack.Target, StudioMods.ManifestFile)))
						{
							string name = options.OneMod && string.IsNullOrEmpty(options.Into) ? (string.IsNullOrWhiteSpace(options.OneModName) ? StudioText.Get("import.one_mod_default") : options.OneModName.Trim()) : pack.ModName;
							StudioMods.Create(Path.GetDirectoryName(pack.Target), Path.GetFileName(pack.Target), name);
							result.Made = true;
						}
					}
					catch (Exception exception) when (exception is ArgumentException || ModChange.IsFileProblem(exception))
					{
						Report.Problems.Add(StudioText.Get("import.problem.no_mod", ("mod", Path.GetFileName(pack.Target)), ("why", exception is ArgumentException ? exception.Message : ModChange.Why(exception, null))));
						done += pack.Items.Count(i => i.Taken) * 2 + 2;
						continue;
					}
					result.Name = StudioMods.Read(pack.Target)?.Name ?? Path.GetFileName(pack.Target);
					mod = (result, ImportRecord.Of(pack.Target), new HashSet<string>(StringComparer.Ordinal));
					mods[pack.Target] = mod;
					Report.Mods.Add(result);
				}
				mod.record.From(pack.Folder);
				ImportOutput output = new ImportOutput();
				foreach (ImportItem item in pack.Items.Where(i => i.Taken))
				{
					Doing = StudioText.Get("import.doing.piece", ("piece", item.Name));
					try
					{
						item.Fill?.Invoke(output);
						Report.Imported++;
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Report.Problems.Add(StudioText.Get("import.problem.piece", ("piece", item.Name), ("source", item.Source), ("why", exception.Message)));
					}
					done++;
					if (clock.Elapsed.TotalMilliseconds > stepMs)
					{
						yield return null;
						clock.Restart();
					}
				}
				foreach (ImportItem reskin in pack.Items.Where(i => i.Taken && i.Kind == ImportKind.Reskin))
				{
					Doing = StudioText.Get("import.doing.reskin", ("piece", reskin.Name));
					Reskin(pack, reskin, output);
					yield return null;
					clock.Restart();
				}
				foreach (KeyValuePair<string, (JSONNode json, ImportItem item)> file in output.Units)
				{
					GiveSounds(file.Value.json, output);
					GiveBodies(file.Value.json, output);
				}
				List<(string path, byte[] bytes, ImportItem item)> files = output.Files.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, f.Value.bytes, f.Value.item)).ToList();
				files.AddRange(output.Units.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, Encoding.UTF8.GetBytes(CharacterJson.Write(f.Value.json)), f.Value.item)));
				files.AddRange(output.Abilities.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, Encoding.UTF8.GetBytes(AbilityText(f.Key, f.Value.json)), f.Value.item)));
				int perPiece = Math.Max(1, files.Count / Math.Max(1, pack.Items.Count(i => i.Taken)));
				int counted = 0;
				foreach ((string path, byte[] bytes, ImportItem item) in files)
				{
					Doing = StudioText.Get("import.doing.file", ("file", path));
					Put(mod.result, mod.record, path, bytes, item, mod.result.Made, mod.written);
					if (++counted % perPiece == 0)
					{
						done++;
					}
					if (clock.Elapsed.TotalMilliseconds > stepMs)
					{
						yield return null;
						clock.Restart();
					}
				}
				Doing = StudioText.Get("import.doing.text", ("mod", mod.result.Name));
				Texts(mod.result, mod.record, output);
				foreach (ImportItem item in pack.Items.Where(i => i.Taken && i.Kind == ImportKind.Units))
				{
					mod.result.Replaces.AddRange(item.UnitIds.Where(pack.ReplacesUnits.Contains));
				}
				List<ImportItem> takenItems = pack.Items.Where(i => i.Taken).ToList();
				mod.record.SetIds(pack.Folder, takenItems.SelectMany(i => i.UnitIds).Concat(takenItems.Where(i => i.Kind == ImportKind.Units).SelectMany(i => i.Heroes)).Concat(takenItems.SelectMany(i => i.AbilityIds)).Distinct().Select(id => new KeyValuePair<string, string>(id, ImportDecide.Renamed(pack, id))));
				foreach (ImportItem item in pack.Items.Where(i => i.Taken && i.Kind == ImportKind.Abilities))
				{
					mod.result.Abilities.AddRange(item.AbilityIds.Where(a => !pack.ReplacesAbilities.Contains(a)).Select(a => ImportDecide.Renamed(pack, a)));
					mod.result.Replaces.AddRange(item.AbilityIds.Where(pack.ReplacesAbilities.Contains));
				}
				foreach (ImportItem item in pack.Items.Where(i => i.Taken && (i.Kind == ImportKind.Adventure || i.Kind == ImportKind.Atlas)))
				{
					mod.result.Adventures.AddRange(item.Adventures.Where(a => !mod.result.Adventures.Contains(a)));
					mod.result.Atlases.AddRange(item.Atlases.Where(a => !mod.result.Atlases.Contains(a)));
					mod.result.Maps.AddRange(item.Maps.Where(m => !mod.result.Maps.Contains(m)));
					mod.result.Quests.AddRange(item.Quests.Where(q => !mod.result.Quests.Contains(q)));
				}
				if (pack.Items.Any(i => i.Taken && (i.Kind == ImportKind.Adventure || i.Kind == ImportKind.Atlas)))
				{
					Lokr.Studio.Adventures.AtlasDraft.NeedsApi(pack.Target);
				}
				if (pack.Items.Any(i => i.Taken && i.Kind == ImportKind.Atlas))
				{
					Lokr.Studio.Adventures.AtlasDraft.NeedsFormatApi(pack.Target);
				}
				foreach (ImportItem item in pack.Items.Where(i => i.Taken && i.Kind == ImportKind.Encounter))
				{
					mod.result.Encounters.AddRange(item.Encounters.Where(e => !mod.result.Encounters.Contains(e)));
				}
				if (output.Files.Any(f => f.Value.item.Kind == ImportKind.Encounter && f.Key.StartsWith(Lokr.Studio.Encounters.EncounterFiles.Folder + "/", StringComparison.Ordinal) && Lokr.Studio.Encounters.EncounterDraft.NeedsApi32(CharacterJson.Read(Encoding.UTF8.GetString(f.Value.bytes)))))
				{
					Lokr.Studio.Encounters.EncounterDraft.RaiseApi(pack.Target, Lokr.Studio.Encounters.EncounterDraft.FightMinor);
				}
				WorkbenchSession.FilesWritten(pack.Target, mod.result.Written.Select(f => Path.Combine(pack.Target, f.Replace('/', Path.DirectorySeparatorChar))).ToList());
				try
				{
					mod.record.Save();
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					Report.Problems.Add(StudioText.Get("import.problem.record", ("mod", mod.result.Name), ("why", ModChange.Why(exception, pack.Target))));
				}
				done = Math.Min(total, done + 2);
				yield return null;
				clock.Restart();
			}
			foreach (ImportModResult result in Report.Mods)
			{
				HashSet<string> imported = new HashSet<string>(ImportRecord.Of(result.Root).Files, StringComparer.Ordinal);
				foreach (CharacterUnitFile file in CharacterUnits.InMod(result.Root).Where(f => imported.Contains(CharacterFiles.Relative(result.Root, f.Path) ?? "")))
				{
					foreach (string character in StudioMods.Read(result.Root)?.Characters ?? new List<string>())
					{
						if (file.Units.Any(u => u.Id == character) && !result.Characters.Contains(character))
						{
							result.Characters.Add(character);
						}
					}
				}
			}
			done = total;
			Doing = "";
			Done = true;
		}

		/// <summary>An ability file's text: a mod's own as the ability screen writes it (AbilityJson, so saving one there changes only it), a patch as a content file.</summary>
		private static string AbilityText(string path, JSONNode json)
		{
			string text = CharacterJson.Write(json);
			if (path.EndsWith(Ironhide.Legends.Model.Content.ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase))
			{
				return text;
			}
			try
			{
				return Lokr.Studio.Abilities.AbilityJson.File(Lokr.Studio.Abilities.AbilityJson.Read(text));
			}
			catch (FormatException)
			{
				return text;
			}
		}

		/// <summary>Writes one file through the record: new, written again (the import's own, unchanged since), already so, or kept (changed in the mod since, or the mod's own).</summary>
		private void Put(ImportModResult result, ImportRecord record, string path, byte[] bytes, ImportItem item, bool fresh, HashSet<string> written)
		{
			string full = Path.Combine(result.Root, path.Replace('/', Path.DirectorySeparatorChar));
			byte[] disk;
			try
			{
				disk = File.Exists(full) ? File.ReadAllBytes(full) : null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				disk = null;
			}
			if (disk != null && disk.SequenceEqual(bytes))
			{
				record.Note(path, bytes);
				result.Unchanged.Add(path);
				return;
			}
			if (disk != null && !fresh && !written.Contains(path) && !record.Left(path, disk))
			{
				result.Kept.Add(path);
				return;
			}
			try
			{
				ModChange.Run(new[] { full }, null, result.Root, change => change.WriteBytes(full, bytes));
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				Report.Problems.Add(StudioText.Get("import.problem.file", ("file", path), ("mod", result.Name), ("why", ModChange.Why(exception, result.Root))));
				return;
			}
			record.Note(path, bytes);
			written.Add(path);
			result.Written.Add(path);
		}

		/// <summary>Sets each language's imported keys in the mod's tables: a key the mod lacks, or whose text is still what an import set, takes the imported text; one changed in the mod since is kept and counted.</summary>
		private void Texts(ImportModResult result, ImportRecord record, ImportOutput output)
		{
			if (output.Text.Count == 0)
			{
				return;
			}
			ModTexts texts = ModTexts.Read(result.Root);
			foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> table in output.Text)
			{
				foreach (KeyValuePair<string, string> pair in table.Value)
				{
					string had = texts.Get(pair.Key, table.Key);
					if (had != null && had != pair.Value && had != record.Text(table.Key, pair.Key))
					{
						result.KeptText++;
						continue;
					}
					texts.Set(pair.Key, table.Key, pair.Value);
					record.SetText(table.Key, pair.Key, pair.Value);
				}
			}
			try
			{
				foreach (string file in texts.Save())
				{
					result.Written.Add(CharacterFiles.Relative(result.Root, file) ?? file);
				}
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				Report.Problems.Add(StudioText.Get("import.problem.text", ("mod", result.Name), ("why", ModChange.Why(exception, result.Root))));
			}
		}

		/// <summary>Cuts a reskin into a repaint of each character drawn with it (assets/units/&lt;id&gt;Rig/: repaint.json naming the game rig of the character's view, and a picture of each part the reskin changed), noting the body for its units; what can't be (the game has no rig for the view, a picture that can't be read) said in the report.</summary>
		private void Reskin(ImportPack pack, ImportItem item, ImportOutput output)
		{
			string image = item.Read[0];
			Texture2D picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			try
			{
				if (!ImageConversion.LoadImage(picture, File.ReadAllBytes(image)))
				{
					Report.Problems.Add(StudioText.Get("import.problem.reskin_picture", ("file", item.Source)));
					return;
				}
				Color32[] texels = picture.GetPixels32();
				foreach (string owner in item.Heroes)
				{
					string model = ImportDecide.ReskinModel(pack, owner, item.Stem);
					string rig = RepaintSheet.RigOf(model, null);
					if (rig == null)
					{
						Report.Problems.Add(StudioText.Get("import.problem.reskin_rig", ("file", item.Source), ("model", model ?? item.Stem)));
						continue;
					}
					string folder = ImportDecide.ReskinFolder(pack, owner);
					JSONObject spec = new JSONObject();
					spec["rig"] = rig;
					int painted = 0;
					foreach ((RepaintSourcePart mine, RepaintSourcePart game) in RepaintSheet.Reskin(rig, texels, picture.width, picture.height))
					{
						if (mine.Picture == null || mine.Picture.Rgba.All(b => b == 0) || (game.Picture != null && game.Picture.Rgba.SequenceEqual(mine.Picture.Rgba)))
						{
							continue;
						}
						output.Files[folder + mine.Name + ".png"] = (ArtPng.Encode(mine.Picture, System.IO.Compression.CompressionLevel.Optimal), item);
						painted++;
					}
					output.Files[folder + Ironhide.Legends.Model.Content.ModRepaints.File] = (Encoding.UTF8.GetBytes(CharacterJson.Write(spec)), item);
					ImportReskin reskin = new ImportReskin { GameRig = rig, Image = image, Name = ImportDecide.Renamed(pack, owner) + "Rig", Item = item };
					reskin.Units.Add(ImportDecide.Renamed(pack, owner));
					output.Reskins.Add(reskin);
					string atlas = RepaintSheet.AtlasOf(rig);
					if (atlas != null && !string.Equals(atlas, item.Stem, StringComparison.OrdinalIgnoreCase))
					{
						Report.Problems.Add(StudioText.Get("import.problem.reskin_atlas", ("file", item.Source), ("rig", rig), ("atlas", atlas)));
					}
					if (painted == 0)
					{
						Report.Problems.Add(StudioText.Get("import.problem.reskin_same", ("file", item.Source), ("rig", rig)));
					}
				}
			}
			catch (ArgumentException exception)
			{
				Report.Problems.Add(StudioText.Get("import.problem.piece", ("piece", item.Name), ("source", item.Source), ("why", exception.Message)));
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(picture);
			}
		}

		/// <summary>Gives each unit of a units file (or patch) whose unique id (or unit id) has imported sounds those sound groups at their moments (its soundConfig's sounds).</summary>
		private static void GiveSounds(JSONNode file, ImportOutput output)
		{
			foreach ((string id, JSONNode unit) in Blocks(file))
			{
				string owner = unit.HasKey("UniqueId") ? unit["UniqueId"].Value : id;
				if (!output.Sounds.TryGetValue(owner, out SortedDictionary<string, string> moments) && !output.Sounds.TryGetValue(id, out moments))
				{
					continue;
				}
				if (!unit["soundConfig"].IsObject)
				{
					unit["soundConfig"] = new JSONObject();
				}
				if (!unit["soundConfig"]["sounds"].IsObject)
				{
					unit["soundConfig"]["sounds"] = new JSONObject();
				}
				foreach (KeyValuePair<string, string> moment in moments)
				{
					unit["soundConfig"]["sounds"][moment.Key] = moment.Value;
				}
			}
		}

		/// <summary>Names a repainted body as the MetaExo of the units drawn with it (the unit stating the unique id, or of that id).</summary>
		private static void GiveBodies(JSONNode file, ImportOutput output)
		{
			foreach ((string id, JSONNode unit) in Blocks(file))
			{
				string unique = unit.HasKey("UniqueId") ? unit["UniqueId"].Value : null;
				ImportReskin reskin = output.Reskins.FirstOrDefault(r => (unique != null && r.Units.Contains(unique)) || r.Units.Contains(id));
				if (reskin != null)
				{
					unit["MetaExo"] = reskin.Name;
				}
			}
		}

		/// <summary>The unit blocks of a units file or patch (under "units", or a character's "levels"), each with its id.</summary>
		private static IEnumerable<(string id, JSONNode unit)> Blocks(JSONNode file)
		{
			foreach (KeyValuePair<string, JSONNode> unit in file["units"].Linq.ToList())
			{
				yield return (unit.Key, unit.Value);
			}
			foreach (KeyValuePair<string, JSONNode> character in file["characters"].Linq.ToList())
			{
				foreach (KeyValuePair<string, JSONNode> level in character.Value["levels"].Linq.ToList())
				{
					yield return (level.Key, level.Value);
				}
			}
		}
	}
}
