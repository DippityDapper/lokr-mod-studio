using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Metagame;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>What a finding of the game's adventure checks is about: an adventure, an atlas, a map, a quest, an encounter or a battlefield of the mod's.</summary>
	public enum AdventureThing
	{
		Adventure,
		Atlas,
		Map,
		Quest,
		Encounter,
		Battlefield
	}

	/// <summary>One thing the game's own checks found in a mod's adventure, atlas, map, quest, encounter or battlefield: what it is about (its kind and id), whether it is an error (else a warning), and the game's words.</summary>
	public sealed class ModAdventureFinding
	{
		public AdventureThing Kind;

		public string Id;

		public bool Error;

		public string Text;

		/// <summary>The finding in the log's words, for developers and tests.</summary>
		public override string ToString()
		{
			return (Error ? "Error " : "Warning ") + Kind + " " + Id + ": " + Text;
		}
	}

	/// <summary>The game's own whole checks of a mod's adventures, atlases, maps and quests as saved (AdventureContentCheck's CheckAdventure, CheckAtlas, CheckMap and CheckQuest, never a copy of their rules), and its quick checks of its encounters and battlefields (what the encounter screen's loader check and the battlefield screen's checks find: EncounterJsonLoader.Check of the file as the game reads it, ModBoards.Check), run on a content read with the mods folder, in a metagame of its own on a fresh profile (nothing saved): what Share this mod and the import's report list. The game's notes are left out.</summary>
	public static class ModAdventureChecks
	{
		/// <summary>The things of a mod the checks look at, in order: its adventures (its own and the game's it changes), its atlases (its own, then the game's when it changes it), its maps, its own quests (not its patches of the game's), its encounters (its own and the game's it changes) and its battlefields, by id.</summary>
		public static List<(AdventureThing kind, string id)> Things(string modRoot)
		{
			List<(AdventureThing, string)> things = new List<(AdventureThing, string)>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return things;
			}
			things.AddRange(AdventureFiles.Of(modRoot).Select(a => a.Id).Distinct().Select(id => (AdventureThing.Adventure, id)));
			things.AddRange(AtlasFiles.Of(modRoot).Select(a => a.Id).Distinct().Select(id => (AdventureThing.Atlas, id)));
			things.AddRange(AtlasFiles.Maps(modRoot).Select(m => (AdventureThing.Map, m.Id)));
			things.AddRange(Quests(modRoot).Select(id => (AdventureThing.Quest, id)));
			things.AddRange(Encounters.EncounterFiles.Of(modRoot).Select(e => e.Id).Distinct().Select(id => (AdventureThing.Encounter, id)));
			things.AddRange(Battlefields.BattlefieldFiles.Of(modRoot).Select(b => b.Id).Distinct().Select(id => (AdventureThing.Battlefield, id)));
			return things;
		}

		/// <summary>The ids of a mod's own quests (its quest files, as the game reads them; patches of the game's left out).</summary>
		public static List<string> Quests(string modRoot)
		{
			List<string> ids = new List<string>();
			foreach (string folder in ContentPackages.ModFoldersOnDisk(QuestJsonLoader.Folder, modRoot).Where(Directory.Exists).Distinct())
			{
				foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).Where(f => !f.EndsWith(ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal))
				{
					JSONNode root;
					try
					{
						root = CharacterJson.Read(File.ReadAllText(file));
					}
					catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
					{
						continue;
					}
					if (CharacterJson.Missing(root))
					{
						continue;
					}
					foreach (JSONNode quest in root.IsArray ? root.Children : new[] { root })
					{
						string id = quest.IsObject ? quest["id"].Value : null;
						if (!string.IsNullOrEmpty(id) && !ids.Contains(id))
						{
							ids.Add(id);
						}
					}
				}
			}
			return ids;
		}

		/// <summary>What the game's checks find in each of a mod's things (Things; only those given, when a test of them is given) on a content read with its mods folder as saved: errors and warnings, each thing's in turn, or one error saying why they couldn't run.</summary>
		public static List<ModAdventureFinding> Of(StudioContent content, string modRoot, Func<AdventureThing, string, bool> only = null)
		{
			List<ModAdventureFinding> found = new List<ModAdventureFinding>();
			List<(AdventureThing kind, string id)> things = Things(modRoot).Where(t => only == null || only(t.kind, t.id)).ToList();
			if (things.Count == 0)
			{
				return found;
			}
			bool fileAccess = SaveGameManager.disableFileAccess;
			try
			{
				GameBundles.Ensure();
				using (content.Use())
				{
					SaveGameManager.disableFileAccess = true;
					using (MetagameManager.Use(AdventureRuns.FreshMetagame()))
					{
						foreach ((AdventureThing kind, string id) in things)
						{
							if (kind == AdventureThing.Encounter || kind == AdventureThing.Battlefield)
							{
								foreach (string problem in kind == AdventureThing.Encounter ? EncounterProblems(modRoot, id) : BattlefieldProblems(modRoot, id))
								{
									if (!found.Any(f => f.Kind == kind && f.Id == id && f.Text == problem))
									{
										found.Add(new ModAdventureFinding { Kind = kind, Id = id, Error = true, Text = problem });
									}
								}
								continue;
							}
							CheckReport report = kind == AdventureThing.Adventure ? AdventureContentCheck.CheckAdventure(id) : kind == AdventureThing.Atlas ? AdventureContentCheck.CheckAtlas(id) : kind == AdventureThing.Map ? AdventureContentCheck.CheckMap(id) : AdventureContentCheck.CheckQuest(id);
							foreach (CheckFinding finding in report.findings.Where(f => f.severity != CheckSeverity.Info).OrderBy(f => f.severity == CheckSeverity.Error ? 0 : 1))
							{
								if (!found.Any(f => f.Kind == kind && f.Id == id && f.Text == finding.message))
								{
									found.Add(new ModAdventureFinding { Kind = kind, Id = id, Error = finding.severity == CheckSeverity.Error, Text = finding.message });
								}
							}
						}
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVENTURE the game's checks of " + modRoot + " stopped: " + exception);
				found.Add(new ModAdventureFinding { Kind = things[0].kind, Id = things[0].id, Error = true, Text = StudioText.Get("adventure.checks.stopped", ("why", exception.Message)) });
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
			}
			return found;
		}

		/// <summary>What the game's loader finds in one of the mod's encounters as saved (the encounter screen's quick check: EncounterJsonLoader.Check of its file as the game reads it, a patch merged into the game's), in the content in use (Of's, read with the mods folder as saved, so the mod's own tracks are found), or why it can't be read.</summary>
		public static List<string> EncounterProblems(string modRoot, string id)
		{
			Encounters.ModEncounter file = Encounters.EncounterFiles.Of(modRoot).FirstOrDefault(e => e.Id == id);
			if (file == null)
			{
				return new List<string>();
			}
			try
			{
				return Ironhide.Legends.Model.Content.Encounters.EncounterJsonLoader.Check(Encounters.EncounterDraft.Open(modRoot, id, file.ChangesGame).AsGameReads());
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return new List<string> { exception.Message };
			}
		}

		/// <summary>What the game's checks find in one of the mod's battlefields as saved (the battlefield screen's: ModBoards.Check), or why it can't be read.</summary>
		public static List<string> BattlefieldProblems(string modRoot, string id)
		{
			Battlefields.BattlefieldDraft draft;
			try
			{
				draft = Battlefields.BattlefieldDraft.Open(modRoot, id);
			}
			catch (FormatException exception)
			{
				return new List<string> { exception.Message };
			}
			try
			{
				return draft.Problems();
			}
			finally
			{
				draft.Forget();
			}
		}
	}
}
