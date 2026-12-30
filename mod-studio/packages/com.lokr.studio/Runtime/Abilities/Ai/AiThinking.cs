using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Ai
{
	/// <summary>What one thing the AI could do is: use an ability (on a unit or a hex), a move a move skill offers, the plain walk toward an enemy, passing the turn, or something else.</summary>
	public enum AiOptionKind
	{
		Use,
		Move,
		Walk,
		Pass,
		Other
	}

	/// <summary>Which of the game's move AIs offered a move: stepping away (keepDistance), into range, closer to a unit, away when hurt (the trolls' retreat), or another.</summary>
	public enum AiMoveKind
	{
		None,
		StepAway,
		IntoRange,
		Closer,
		Retreat,
		Other
	}

	/// <summary>Why the AI didn't weigh one of its unit's abilities: no AI (it scores 0), it decides itself (a move skill: its moves are weighed), on cooldown, too few actions left, it can't be used now, no target in its reach, no enemy left.</summary>
	public enum AiSkipReason
	{
		NoAi,
		DecidesItself,
		Cooldown,
		Actions,
		CantNow,
		NoTarget,
		NoEnemies
	}

	/// <summary>Why the AI weighed no walk: its move skills walk it instead, no enemy is left, it can use an ability from where it stands, or no path leads toward an enemy this turn.</summary>
	public enum AiNoWalk
	{
		MoveSkills,
		NoEnemies,
		CanUse,
		NoPath
	}

	/// <summary>One consideration's part of an option's score: its name and type, what it measured (0 to 1), what its curve made of it (0 to 1) and the curve as the game writes it.</summary>
	[Serializable]
	public sealed class AiPart
	{
		public string name;

		public string type;

		public float input;

		public float output;

		public string curve;

		/// <summary>What it measured before scaling to 0..1, when the game notes it (hexes away, units counted, a stat's value), else NaN.</summary>
		public float raw = float.NaN;
	}

	/// <summary>One thing the AI could do and how it scored: what (an ability on a unit or hex, a move to a hex, a walk toward a unit, passing), its rank (using 20, walking 10, passing 0: a higher rank goes first whatever the score), its score and how it was made (the parts multiplied, raw; evened out for how many parts there are; times the weight), whether its ability has no AI, whether it was picked, and each part.</summary>
	[Serializable]
	public sealed class AiOption
	{
		public AiOptionKind kind;

		public AiMoveKind move;

		public string ability;

		public string target;

		public bool atHex;

		public BoardHex hex;

		public float rank;

		public float score;

		public float weight;

		public float evened;

		public float raw;

		public bool noAi;

		public bool picked;

		public List<AiPart> parts = new List<AiPart>();
	}

	/// <summary>An ability of the deciding unit the AI didn't weigh, why, and its cooldown's turns or its cost when that is why.</summary>
	[Serializable]
	public sealed class AiSkipped
	{
		public string ability;

		public AiSkipReason reason;

		public int turns;

		public int cost;
	}

	/// <summary>A unit on the board as it stood when a decision was made (or after the fight): its label (its unit id, #2 for a second of the same), its unit id, hex, side (the thinker's or its enemies'), health and whether it is down.</summary>
	[Serializable]
	public sealed class AiUnitAt
	{
		public string label;

		public string unit;

		public BoardHex hex;

		public bool thinkerSide;

		public bool thinker;

		public float health;

		public float healthMax;

		public bool dead;
	}

	/// <summary>One decision of the game's AI as it made it (AIExperiment.Decided): who, in which round and which of its actions, where everyone stood, every option as the game sorted them with the picked one marked, the abilities it didn't weigh and why, and why it weighed no walk.</summary>
	[Serializable]
	public sealed class AiDecision
	{
		public int number;

		public int round;

		public int action;

		public string unit;

		public BoardHex at;

		public bool thinker;

		public List<AiUnitAt> board = new List<AiUnitAt>();

		public List<AiOption> options = new List<AiOption>();

		public List<AiSkipped> skipped = new List<AiSkipped>();

		public bool walkWeighed = true;

		public AiNoWalk noWalk;

		/// <summary>The option picked, or null.</summary>
		public AiOption Picked => options.FirstOrDefault(o => o.picked);

		/// <summary>The unit standing with a label on the board then, or null.</summary>
		public AiUnitAt Unit(string label)
		{
			return board.FirstOrDefault(u => u.label == label);
		}
	}

	/// <summary>The answers a think gives: done, a unit or the ability the content hasn't, the thinker's turn never came, or it failed (an exception).</summary>
	public static class AiAnswers
	{
		public const string Done = "done";

		public const string UnknownUnit = "unknown_unit";

		public const string UnknownAbility = "unknown_ability";

		public const string NoTurn = "no_turn";

		public const string Failed = "failed";
	}

	/// <summary>What the AI weighed in a headless fight (AiFight): the answer, where everyone stood first and at the end, each decision (the thinker's alone for one turn; everyone's for a fight played), the rounds played, whether the fight ended, the game's errors and how long it took.</summary>
	[Serializable]
	public sealed class AiThinking
	{
		public string answer = AiAnswers.Done;

		public string thinker;

		public string ability;

		public List<AiUnitAt> start = new List<AiUnitAt>();

		public List<AiUnitAt> end = new List<AiUnitAt>();

		public List<AiDecision> decisions = new List<AiDecision>();

		public int rounds;

		public bool ended;

		public List<string> errors = new List<string>();

		/// <summary>The consideration type (its game name, without "Consideration") whose code threw while the AI weighed, or null.</summary>
		public string brokeIn;

		public double ms;

		/// <summary>The thinker's decisions, in order.</summary>
		public List<AiDecision> Thinkers => decisions.Where(d => d.thinker).ToList();

		/// <summary>The whole record as text, every option and part (for logs, tests and bug reports).</summary>
		public string Text()
		{
			System.Text.StringBuilder text = new System.Text.StringBuilder();
			text.AppendLine("think " + thinker + " " + ability + ": " + answer + " in " + ms.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms, " + decisions.Count + " decisions");
			foreach (AiDecision decision in decisions)
			{
				text.AppendLine("#" + decision.number + " round " + decision.round + " action " + (decision.action + 1) + " " + decision.unit + " at " + decision.at);
				foreach (AiOption option in decision.options)
				{
					text.AppendLine((option.picked ? " * " : "   ") + option.kind + " " + (option.ability ?? option.move.ToString()) + " " + (option.atHex ? "hex " + option.hex : option.target) + " rank " + option.rank + " score " + option.score.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + (option.noAi ? " no AI" : ""));
					foreach (AiPart part in option.parts)
					{
						text.AppendLine("       " + part.name + " (" + part.type + ") " + part.input.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " -> " + part.output.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + part.curve);
					}
				}
				foreach (AiSkipped skipped in decision.skipped)
				{
					text.AppendLine("   not weighed " + skipped.ability + ": " + skipped.reason);
				}
			}
			return text.ToString();
		}
	}
}
