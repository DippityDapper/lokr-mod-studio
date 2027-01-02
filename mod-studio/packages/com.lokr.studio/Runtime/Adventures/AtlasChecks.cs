using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;

namespace Lokr.Studio.Adventures
{
	/// <summary>One thing a check found in an atlas, in the game's own words: an error (the game leaves it out or it can never work) or a warning.</summary>
	public sealed class AtlasProblem
	{
		public bool Error;

		public string Text;

		/// <summary>The polaroid it is about (its adventure), or null for the atlas.</summary>
		public string Polaroid;
	}

	/// <summary>An atlas checked in Mod Studio by the game's own code, never a copy of its rules: the atlases as the game would read them with this one saved (the game's file and the mod's, read by AtlasConfig.Parse), what its reader leaves out (AtlasConfig's problems) and the polaroids whose unlocks lead back to themselves (AtlasConfig.Cycles); then the game's whole atlas check on the atlas as data (AdventureContentCheck.CheckAtlas: adventures that don't exist, images and music, polaroids off the camera's box or on each other), with no metagame, through Game when set, else GameCheck.</summary>
	public static class AtlasChecks
	{
		/// <summary>Another atlas check in place of the game's (tests), called with the atlases as the game would read them and the atlas's id, giving what it found (error, text, polaroid or null); null: the game's own (GameCheck).</summary>
		public static Func<AtlasConfig, string, IEnumerable<(bool error, string text, string polaroid)>> Game;

		/// <summary>What the checks find in an atlas as it is now, errors first.</summary>
		public static List<AtlasProblem> Of(AtlasDraft draft)
		{
			List<AtlasProblem> found = new List<AtlasProblem>();
			AtlasConfig config = Atlases(draft);
			string where = "atlases/" + draft.Id + ":";
			foreach (string problem in config.problems.Where(p => p.StartsWith(where, StringComparison.Ordinal)))
			{
				found.Add(new AtlasProblem { Error = true, Text = problem.Substring(where.Length).Trim(), Polaroid = PolaroidNamed(draft, problem) });
			}
			AtlasConfig.Atlas atlas = config.Find(draft.Id);
			if (draft.ChangesGame && config.replacedBy != null)
			{
				found.Add(new AtlasProblem { Error = false, Text = StudioText.Get("atlas.check.replaced", ("atlas", config.replacedBy.id)) });
			}
			if (atlas != null)
			{
				foreach (string looping in AtlasConfig.Cycles(config.atlases.SelectMany(a => a.polaroids)).Where(id => atlas.polaroids.Any(p => p.id == id)))
				{
					found.Add(new AtlasProblem { Error = true, Text = Looping(looping), Polaroid = looping });
				}
			}
			if (atlas != null)
			{
				foreach ((bool error, string text, string polaroid) in (Game != null ? Game(config, draft.Id) : GameCheck(draft, config)) ?? Enumerable.Empty<(bool, string, string)>())
				{
					if (!found.Any(f => f.Text == text))
					{
						found.Add(new AtlasProblem { Error = error, Text = text, Polaroid = polaroid });
					}
				}
			}
			return found.OrderBy(f => f.Error ? 0 : 1).ToList();
		}

		/// <summary>The atlases as the game would read them with the draft saved: the game's own file (with the draft's patch, for the game's atlas, else the mod's patch as saved) and every atlas of the mod (the draft in place of its file), through AtlasConfig.Parse.</summary>
		public static AtlasConfig Atlases(AtlasDraft draft)
		{
			List<(string name, string text)> files = new List<(string, string)>();
			string game = draft.ChangesGame ? draft.GameText : AtlasDraft.GameAtlasText();
			if (draft.ChangesGame)
			{
				files.Add((AtlasConfig.MainId, draft.ReadText()));
			}
			else if (game != null)
			{
				string patch = AtlasFiles.PatchPath(draft.ModRoot);
				files.Add((AtlasConfig.MainId, File.Exists(patch) ? Merged(game, File.ReadAllText(patch)) : game));
			}
			foreach (ModAtlasFile file in AtlasFiles.Of(draft.ModRoot).Where(f => !f.ChangesGame && f.Id != draft.Id))
			{
				files.Add((file.Id, File.ReadAllText(file.Path)));
			}
			if (!draft.ChangesGame)
			{
				files.Add((draft.Id, draft.ReadText()));
			}
			return AtlasConfig.Parse(files);
		}

		/// <summary>The game's whole atlas check (AdventureContentCheck.CheckAtlas) of the draft's atlas among the atlases as the game would read them: the adventures the game and the mods have (the content Mod Studio read, and the mod's own adventure files), the draft's pictures (read this session or in the mod, still or animated, an animated one's frames read by the game's reader: ModPictureFrames.Problem) and the game's images, its music (the mod's own track; the game's check takes its own songs by their names); its findings but those Of finds itself (what the reader left out, the unlocks leading back), each with the polaroid it names.</summary>
		public static IEnumerable<(bool error, string text, string polaroid)> GameCheck(AtlasDraft draft, AtlasConfig config)
		{
			HashSet<string> adventures = KnownAdventures(draft.ModRoot);
			Func<string, bool> exists = adventures == null ? (Func<string, bool>)(id => true) : adventures.Contains;
			HashSet<string> looping = new HashSet<string>(AtlasConfig.Cycles(config.atlases.SelectMany(a => a.polaroids)), StringComparer.Ordinal);
			CheckReport report = Ironhide.Legends.Model.Metagame.AdventureContentCheck.CheckAtlas(draft.Id, config, exists, name => draft.PendingArt(name) != null || draft.PictureFile(name) != null || draft.SavedPicture(name) != null || ModPictureFrames.Problem(draft.ModRoot, name) != null || !GameBundles.Loaded || AdventurePictures.ImageExists(name), track => draft.MusicFile(track) != null, name => draft.PendingArt(name) != null ? null : ModPictureFrames.Problem(draft.ModRoot, name));
			List<(bool, string, string)> found = new List<(bool, string, string)>();
			foreach (CheckFinding finding in report.findings.Where(f => f.severity != CheckSeverity.Info && f.check != "file"))
			{
				string polaroid = PolaroidIn(draft, finding.message);
				if (finding.check == "unlocks" && polaroid != null && looping.Contains(polaroid) && finding.message.Contains("lead back to itself"))
				{
					continue;
				}
				found.Add((finding.severity == CheckSeverity.Error, finding.message, polaroid));
			}
			return found;
		}

		/// <summary>The adventures a check counts as existing: the game's and the mods' as Mod Studio read the content of the mods folder, and the mod's own adventure files (saved since); null when the content couldn't be read (every adventure then counts).</summary>
		public static HashSet<string> KnownAdventures(string modRoot)
		{
			HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(mods, null);
			if (content == null)
			{
				return null;
			}
			foreach (string id in content.Catalogue.Adventures.Select(a => a.id))
			{
				known.Add(id);
			}
			foreach (ModContentFile file in AtlasFiles.Adventures(modRoot))
			{
				known.Add(file.Id);
			}
			return known;
		}

		/// <summary>The polaroid a finding of the game's names (the polaroid X:, the polaroid X is, the polaroids X and Y), or null.</summary>
		public static string PolaroidIn(AtlasDraft draft, string message)
		{
			return draft.Atlas.polaroids.Select(p => p.id).Where(id => message.Contains("the polaroid " + id + ":") || message.Contains("the polaroid " + id + " ") || message.Contains("the polaroids " + id + " ")).OrderByDescending(id => id.Length).FirstOrDefault();
		}

		/// <summary>The words of a polaroid whose unlocks lead back to itself: the game's check's words, with its polaroid's id.</summary>
		public static string Looping(string polaroid)
		{
			return StudioText.Get("atlas.check.looping", ("polaroid", polaroid));
		}

		private static string Merged(string game, string patch)
		{
			try
			{
				return GamePatch.Apply(game, patch);
			}
			catch (FormatException)
			{
				return game;
			}
		}

		private static string PolaroidNamed(AtlasDraft draft, string problem)
		{
			return draft.Atlas.polaroids.Select(p => p.id).FirstOrDefault(id => problem.Contains("the polaroid " + id + ":") || problem.Contains("start " + id + " "));
		}
	}
}
