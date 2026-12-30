using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Characters;
using Lokr.Studio.Checks;

namespace Lokr.Studio
{
	/// <summary>The ability's own checks by the game, in the background (GameChecks over a GameCheckRun of the ability as the program holds it, with every unsaved file open in the program for its mods folder), after each pause in editing: its findings as the screen's checks (worded, with a fix where one is obvious: picking an icon the game has, taking out a value nothing uses), a value nothing uses also as Advanced's problem on its line, and the units that have it (Used by), each a mod's character to open or a game unit by name.</summary>
	public sealed partial class AbilityEditor
	{
		private GameChecks gameChecks;

		private int gameRevision;

		private (object findings, OrderedJson json, List<AdvancedProblem> made) advancedMade;

		private (OrderedJson json, string missing, List<AdvancedProblem> made) statusTextsMade;

		/// <summary>Raised when the game's checks of it ended (its problems then include their findings).</summary>
		public event Action GameChecked;

		/// <summary>The game's own checks of it (made, and asked for, when first asked for; asked for again after every change).</summary>
		public GameChecks GameChecks
		{
			get
			{
				if (gameChecks == null)
				{
					gameChecks = new GameChecks(NewGameCheckRun);
					gameChecks.Done += () => GameChecked?.Invoke();
					Changed += () => gameChecks?.Want(++gameRevision);
					gameChecks.Want(gameRevision);
				}
				return gameChecks;
			}
		}

		/// <summary>Has the game's checks of it run again after the next pause (it came into view, or the mod's files changed).</summary>
		public void RecheckGame()
		{
			GameChecks.Want(++gameRevision);
		}

		/// <summary>Stops its background checks (the screen is left).</summary>
		public void StopGameChecks()
		{
			gameChecks?.Stop();
		}

		/// <summary>A run of the game's ability check of it as it is now, under the id the game knows it by (GameId), with every unsaved file open in the program for its mods folder and, for a new one not saved yet, its own files as saving would write them (Unsaved), as the stage and Try in game send it.</summary>
		public GameCheckRun NewGameCheckRun()
		{
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(ModRoot).TrimEnd(Path.DirectorySeparatorChar));
			bool unsaved = IsNew;
			return new GameCheckRun(modsRoot, () =>
			{
				Dictionary<string, string> files = GameCheckRun.ProgramEdits(modsRoot);
				if (unsaved)
				{
					foreach (KeyValuePair<string, string> file in Unsaved())
					{
						files[file.Key] = file.Value;
					}
				}
				return files;
			}, null, new[] { (ModRoot, GameId) });
		}

		/// <summary>The game's findings about it from the last run (none before, or when the run was of an ability since renamed).</summary>
		public List<GameFinding> GameFound
		{
			get
			{
				string id = GameId;
				return (gameChecks?.Findings ?? new List<GameFinding>()).Where(f => !f.Unit && f.Subject == id).ToList();
			}
		}

		/// <summary>The units that have it as the last run found them (null before a run of it ended).</summary>
		public IReadOnlyList<string> UsedBy => gameChecks?.Last != null && gameChecks.Last.Users.TryGetValue(GameId, out List<string> users) ? users : null;

		/// <summary>Its game findings as the screen's checks: each worded with the game's words after it, a missing icon's fix picking one, no unit having it its fix giving it to one (Give it to…), a value nothing uses (of an ability beyond the sentence) its fix taking it out; while its mod's C# doesn't compile and the game stopped reading it at an action that C# declares, the game's lines about not reading it are left out (ScriptChecks says why once, at the action).</summary>
		public List<ScreenProblem> GameProblems()
		{
			List<ScreenProblem> made = new List<ScreenProblem>();
			List<GameFinding> found = GameFound;
			bool scriptsLeftOut = ScriptsLeftItOut(found);
			foreach (GameFinding finding in found.Where(f => f.Severity != ProblemSeverity.Note))
			{
				if (finding.Code == GameFindings.UnusedValue && !Advanced)
				{
					continue;
				}
				if (scriptsLeftOut && UnreadByScripts(finding))
				{
					continue;
				}
				ScreenProblem problem = new ScreenProblem { Text = StudioText.Sentence(GameCheckWords.WithGameWords(finding)), Error = finding.Severity == ProblemSeverity.Error };
				if (finding.Code == GameFindings.IconMissing)
				{
					problem.Fix = StudioText.Get("ability_screen.fix.icon");
					problem.PicksIcon = true;
				}
				else if (finding.Code == GameFindings.NoUnitHasIt)
				{
					problem.Fix = StudioText.Get("ability_screen.fix.give_to");
					problem.GivesTo = true;
				}
				else if (finding.Code == GameFindings.UnusedValue && finding.Path != null && finding.Path.Count >= 2)
				{
					JsonPath entry = JsonPath.Of(finding.Path[0], finding.Path[1]);
					problem.Fix = StudioText.Get("game_checks.fix.take_out_value", ("name", finding["name"]));
					problem.Fixed = d => d.IsAdvanced ? AbilityJson.Read(d.Id, AdvancedEdits.Remove(d.Original, entry)) : d;
				}
				made.Add(problem);
			}
			return made;
		}

		/// <summary>Whether its mod's C# doesn't compile and the game stopped reading it at an action that C# declares (the game leaves the mod's C# out, so the action isn't there).</summary>
		private bool ScriptsLeftItOut(List<GameFinding> found)
		{
			if (string.IsNullOrEmpty(ModRoot) || !found.Any(f => f.Code == GameFindings.AbilityUnread) || Scripts.ScriptCompile.Sources(ModRoot).Count == 0)
			{
				return false;
			}
			Scripts.ScriptResult scripts = Scripts.ScriptCompile.Of(ModRoot);
			return scripts != null && scripts.HasScripts && !scripts.Ok && found.Any(f => f.Code == GameFindings.AbilityUnread && scripts.Action(f["action"]) != null);
		}

		/// <summary>Whether a game finding is one of the game's lines about not reading the ability: where its parser stopped, the parser's own "Could not load ability" line, or the game not having it once read.</summary>
		private static bool UnreadByScripts(GameFinding finding)
		{
			return finding.Code == GameFindings.AbilityUnread || finding.Code == GameFindings.AbilityMissing || (finding.Code == GameFindings.Logged && (finding.Text ?? "").Contains("ERROR PARSING"));
		}

		/// <summary>Its game findings that are about a line as Advanced's problems there (codes GameCheckWords.Prefix and the finding's): a value nothing uses, at its entry, Take it out its fix (where the game's parser stopped is said by Advanced's own "the game's own words" and its checks; the rest is about the whole ability, in the screen's checks); kept until the findings or the JSON change.</summary>
		public List<AdvancedProblem> GameAdvancedProblems(OrderedJson json)
		{
			object findings = gameChecks?.Findings;
			if (advancedMade.made != null && ReferenceEquals(advancedMade.findings, findings) && ReferenceEquals(advancedMade.json, json))
			{
				return advancedMade.made;
			}
			List<AdvancedProblem> made = new List<AdvancedProblem>();
			foreach (GameFinding finding in GameFound.Where(f => f.Code == GameFindings.UnusedValue))
			{
				AdvancedProblem problem = new AdvancedProblem { Code = GameCheckWords.Prefix + finding.Code, Level = finding.Severity == ProblemSeverity.Error ? ProblemLevel.Error : ProblemLevel.Warning, Path = JsonPath.Root };
				problem.Values.AddRange(finding.Values.Select(v => (v.Key, v.Value)));
				problem.Values.Add(("subject", finding.Subject));
				string said = finding.GameWordsTell ? finding.Text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) : null;
				if (said != null)
				{
					problem.Values.Add(("said", said));
				}
				if (finding.Path != null && finding.Path.Count >= 2)
				{
					JsonPath entry = JsonPath.Of(finding.Path[0], finding.Path[1]);
					problem.Path = entry;
					problem.Fix = "remove";
					problem.Fixed = j => AdvancedEdits.Remove(j, entry);
				}
				made.Add(problem);
			}
			advancedMade = (findings, json, made);
			return made;
		}

		/// <summary>Its statuses the fight shows (an icon) with no name or no description (StatusTexts.Missing: the texts as set here, else its mod's, else the game's English) as Advanced's problems at each status's part, where its Name players read and Description players read are written (warnings: the fight shows the icon with no words; a sentence ability's save gives them words, an advanced one's doesn't); kept while the JSON and what is missing stay the same.</summary>
		public List<AdvancedProblem> StatusTextProblems(OrderedJson json)
		{
			List<string> missing = StatusTexts.Missing(json, key => TextOf(key) is string set && !string.IsNullOrWhiteSpace(set) ? set : ContentCharacterSource.Game.Text(key, StudioText.English));
			string said = string.Join("\n", missing);
			if (statusTextsMade.made != null && ReferenceEquals(statusTextsMade.json, json) && statusTextsMade.missing == said)
			{
				return statusTextsMade.made;
			}
			List<AdvancedProblem> made = new List<AdvancedProblem>();
			foreach (string status in missing)
			{
				AdvancedProblem problem = new AdvancedProblem { Code = StatusTexts.NoText, Level = ProblemLevel.Warning, Path = JsonPath.Root.Key("Modifiers").Key(status) };
				problem.Values.Add(("status", status));
				made.Add(problem);
			}
			statusTextsMade = (json, said, made);
			return made;
		}

		/// <summary>Where in an ability's JSON the game's parser stopped (an AbilityUnread finding's event, action and parameter): the parameter of the first action of that name under the event (any depth), else the action, else the event, else the whole ability.</summary>
		public static JsonPath UnreadAt(OrderedJson json, string ev, string action, string param)
		{
			if (json == null || !json.IsObject || string.IsNullOrEmpty(ev) || json[ev] == null)
			{
				return JsonPath.Root;
			}
			JsonPath found = string.IsNullOrEmpty(action) ? null : Find(json[ev], JsonPath.Root.Key(ev), action, param);
			return found ?? JsonPath.Root.Key(ev);
		}

		private static JsonPath Find(OrderedJson node, JsonPath at, string action, string param)
		{
			if (node == null)
			{
				return null;
			}
			if (node.IsArray)
			{
				for (int i = 0; i < node.Items.Count; i++)
				{
					JsonPath found = Find(node.Items[i], at.Index(i), action, param);
					if (found != null)
					{
						return found;
					}
				}
				return null;
			}
			if (!node.IsObject)
			{
				return null;
			}
			foreach (KeyValuePair<string, OrderedJson> member in node.Members)
			{
				if (member.Key == action && member.Value.IsObject)
				{
					JsonPath there = at.Key(action);
					return !string.IsNullOrEmpty(param) && member.Value[param] != null ? there.Key(param) : there;
				}
				JsonPath deeper = Find(member.Value, at.Key(member.Key), action, param);
				if (deeper != null)
				{
					return deeper;
				}
			}
			return null;
		}

		/// <summary>Who has it, for the screen: each unit the last run found (a character once, whichever of its levels), as a mod's character (its id, to open on the workbench) or a game unit, with its name.</summary>
		public List<(string unit, string character, string name)> Users(Func<string, string> nameOf)
		{
			List<(string, string, string)> found = new List<(string, string, string)>();
			IReadOnlyList<string> users = UsedBy;
			if (users == null)
			{
				return found;
			}
			IReadOnlyList<string> characters = CharacterFiles.In(ModRoot);
			Func<string, string> characterOf = null;
			HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
			foreach (string unit in users)
			{
				WorkbenchSession open = WorkbenchSession.Having(ModRoot, unit);
				string character = open != null ? open.Draft.Id : characters.Contains(unit) ? unit : (characterOf ?? (characterOf = TriedBy.CharacterOfUnits(ModRoot)))(unit);
				string name = open != null ? WorkbenchPage.NameOf(open) : nameOf?.Invoke(unit) ?? unit;
				if (named.Add(character ?? name))
				{
					found.Add((unit, character, name));
				}
			}
			return found;
		}
	}
}
