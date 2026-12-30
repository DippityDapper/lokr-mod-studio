using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Checks;

namespace Lokr.Studio
{
	/// <summary>The character's checks that run in the background: the game's own (GameChecks over a GameCheckRun of its levels as saving would write them and the mod's abilities it uses, with every unsaved file open in the program) and its body's feet (a flipbook's standing frames measured an animation at a time, or its art's last import), each after a pause in editing; their problems joined to the workbench's (GameCheckProblems, FeetOff) and GameChecked raised when a run ends.</summary>
	public sealed partial class WorkbenchSession
	{
		private GameChecks gameChecks;

		private int gameRevision;

		private List<FeetOff> feetOff = new List<FeetOff>();

		/// <summary>Raised when the background checks of it ended (its problems then include their findings).</summary>
		public event Action GameChecked;

		/// <summary>The game's own checks of it (made when first asked for).</summary>
		public GameChecks GameChecks
		{
			get
			{
				if (gameChecks == null)
				{
					gameChecks = new GameChecks(NewGameCheckRun);
					gameChecks.Done += GameChecksDone;
				}
				return gameChecks;
			}
		}

		/// <summary>The standing frames its body's feet are off the ground line in, as the last checks measured them.</summary>
		public IReadOnlyList<FeetOff> FeetOff => feetOff;

		/// <summary>Has the background checks run again after the next pause (it changed, or came back into view).</summary>
		public void RecheckGame()
		{
			gameRevision++;
			GameChecks.Want(gameRevision);
		}

		private void GameChecksDone()
		{
			problemsRevision = -1;
			GameChecked?.Invoke();
		}

		/// <summary>Stops its background checks (it is put away).</summary>
		private void StopGameChecks()
		{
			gameChecks?.Stop();
			gameChecks = null;
		}

		/// <summary>A run of its background checks as it is now: the game's unit check of each of its levels, its ability check of each of the mod's own abilities it uses, with every unsaved file open in the program for its mods folder; then its feet.</summary>
		public GameCheckRun NewGameCheckRun()
		{
			Dictionary<string, string> modAbilities = CharacterFiles.ModAbilities(ModRoot);
			IEnumerable<string> uses = new[] { Draft.BasicAttack }.Concat(Draft.Traits).Concat(Draft.Picks.SelectMany(p => p)).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal);
			List<(string, string)> own = uses.Where(id => modAbilities.ContainsKey(id) || Source?.AbilityBehavior(id) == null).Select(id => (ModRoot, id)).ToList();
			GameCheckRun run = new GameCheckRun(ModsRoot, () => GameCheckRun.ProgramEdits(ModsRoot), Draft.LevelIds.ToList(), own);
			run.Add("feet", FeetStep());
			return run;
		}

		/// <summary>The feet check as a step of the background run: its art's last import's when that wrote its frames, else its flipbook's standing frames measured an animation at a time (FlipbookFeet keeps each frame's measure until it changes), the result kept at the end.</summary>
		private Func<double, bool> FeetStep()
		{
			AnimationDetailsEditing editing = new AnimationDetailsEditing(this);
			FlipbookDetails flipbook = null;
			Queue<FlipbookAnimation> left = null;
			return budget =>
			{
				if (editing.Kind != AnimationBodyKind.Flipbook)
				{
					feetOff = new List<FeetOff>();
					return true;
				}
				if (editing.HasArtSource && ArtReport != null && ArtReport.Wrote)
				{
					feetOff = ArtReport.FeetOff.ToList();
					return true;
				}
				if (flipbook == null)
				{
					flipbook = editing.Flipbook();
					left = new Queue<FlipbookAnimation>(flipbook?.Animations.Where(a => FlipbookGround.IsStanding(a.Name)) ?? Enumerable.Empty<FlipbookAnimation>());
				}
				System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
				while (left.Count > 0 && watch.Elapsed.TotalMilliseconds < budget)
				{
					FlipbookDetails one = new FlipbookDetails { Folder = flipbook.Folder, Width = flipbook.Width, Height = flipbook.Height, PivotX = flipbook.PivotX, PivotY = flipbook.PivotY };
					one.Animations.Add(left.Dequeue());
					FlipbookFeet.Check(one);
				}
				if (left.Count > 0)
				{
					return false;
				}
				feetOff = flipbook == null ? new List<FeetOff>() : FlipbookFeet.Check(flipbook);
				return true;
			};
		}

		/// <summary>The problems of its background checks beside its own (own: to leave out what they say already), the checks asked for as it is now: the game's findings (GameCheckProblems; a speed's fix gives the game hero's speed) and its feet off the ground line (a warning with the first run of frames in words, its fix lining them up when it is drawn from art, else opening the Timing page).</summary>
		private List<CharacterProblem> BackgroundProblems(List<CharacterProblem> own)
		{
			GameChecks.Want(gameRevision);
			CharacterChain chain = new CharacterChain(null, Source);
			List<CharacterProblem> made = GameCheckProblems.Of(Draft, GameChecks.Findings, own, (stat, level) => chain.Stat(GameCheckProblems.SpeedsLike, stat));
			if (feetOff.Count > 0)
			{
				CharacterProblem feet = new CharacterProblem { Code = CharacterProblems.FeetOff, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Body };
				feet.Values["count"] = FlipbookFeet.Count(feetOff).ToString(CultureInfo.InvariantCulture);
				feet.Values["first"] = AnimationDetailsPage.FeetWords(feetOff[0]);
				feet.Fix = new AnimationDetailsEditing(this).HasArtSource ? CharacterProblems.FixFeet : CharacterProblems.FixTiming;
				made.Add(feet);
			}
			return made;
		}

		/// <summary>Lines its body's standing frames' feet up on the ground line (its art written again with it on), then has the checks measure them again.</summary>
		private void LineUpFeet()
		{
			AnimationDetailsEditing editing = new AnimationDetailsEditing(this);
			editing.SetFeetOnGround(true);
			editing.FlushNow();
			feetOff = new List<FeetOff>();
			RecheckGame();
		}
	}
}
