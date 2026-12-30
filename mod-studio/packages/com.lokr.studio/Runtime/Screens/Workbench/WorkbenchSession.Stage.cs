using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench character's stage setup (StageSetup): the character against one enemy to start (the opponent for its kind, or the one picked with Against), then whatever the modder sets up (units moved, added, taken off, sides changed, rocks), kept for the character in Mod Studio's own stage-setups.json (StageSetups, by the mod folder and the character's id; never in the mod) at each change and when it is saved, and given back when it is opened again; Reset the stage puts the start back.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>The stage as the modder sets it up: the character (its stage unit) first.</summary>
		public StageSetup Setup { get; private set; }

		/// <summary>The opponent a character of a kind is tried against first: a game hero for an enemy, the game's orc for a hero.</summary>
		public static string DefaultOpponent(CharacterKind kind)
		{
			return kind == CharacterKind.Enemy ? Gerald : Orc;
		}

		/// <summary>The stage as it starts: the character on CharacterHex against its opponent next to it (OpponentStart), or as far beyond that as a big body's room (OpponentRoom).</summary>
		public StageSetup StartSetup()
		{
			return StartSetup(OpponentRoom);
		}

		private StageSetup StartSetup(int room)
		{
			StageSetup setup = new StageSetup(StageUnit, CharacterHex);
			setup.Add(DefaultOpponent(Draft.Kind), false, out string _, StartHex(room));
			return setup;
		}

		/// <summary>The most room (hexes beyond the one next to the character) a big body's opponent starts away.</summary>
		public const int MostRoom = 2;

		/// <summary>How many hexes beyond the one next to the character its opponent starts (StartSetup): room for a big body, whose standing figure would cover a unit on the hex beside it (the stage measures the figures: WorkbenchStageView.RoomFor); 0 for one that fits its hex. Next to the character is where the game's melee attacks reach; a cast at the opponent standing in that room steps the character in first (StepHex), as a fight's move and attack would.</summary>
		public int OpponentRoom { get; private set; }

		/// <summary>Where the opponent starts: next to the character, OpponentRoom hexes further for a big body.</summary>
		public BoardHex OpponentStartHex => StartHex(OpponentRoom);

		private static BoardHex StartHex(int room)
		{
			return new BoardHex(Math.Min(RulesBoard.Width - 1, OpponentStart.column + Math.Max(0, room)), OpponentStart.row);
		}

		/// <summary>Where the character steps to for a cast at its opponent while that stands where the start puts it for a big body (OpponentRoom): the hex next to it, on the character's side.</summary>
		public BoardHex StepHex => new BoardHex(OpponentStartHex.column - 1, OpponentStartHex.row);

		/// <summary>Gives the character's body room (hexes beyond the one next to it, at most MostRoom) for its opponent to start in: a stage still as it starts (only the character on CharacterHex and one enemy where the start with the room before put it) has that enemy moved there and is kept so (true); a stage the modder set up keeps everyone where they were put, the room then used by Reset the stage.</summary>
		public bool GiveRoom(int room)
		{
			room = Math.Max(0, Math.Min(MostRoom, room));
			if (room == OpponentRoom)
			{
				return false;
			}
			BoardHex was = OpponentStartHex;
			OpponentRoom = room;
			SetupUnit first = Setup.Enemies.FirstOrDefault();
			bool asStarted = first != null && Setup.Caster.hex == CharacterHex && first.hex == was && Setup.Others.Count() == 1 && !Setup.Rocks.Any();
			if (!asStarted || Setup.Move(first, OpponentStartHex) != null)
			{
				return false;
			}
			SaveStage();
			return true;
		}

		/// <summary>Whether a cast at a unit is worked out with the character stepped in (on StepHex): the unit is the opponent standing in the room the start gives a big body, the character where it starts, and StepHex free.</summary>
		public bool StepsIn(SetupUnit target)
		{
			return OpponentRoom > 0 && target != null && target == Setup.Enemies.FirstOrDefault() && target.hex == OpponentStartHex && Setup.Caster.hex == CharacterHex && Setup.WhyNotStand(Setup.Caster, StepHex) == null;
		}

		/// <summary>The stage kept for the character (StageSetups), else its start.</summary>
		private void OpenStage()
		{
			StageSetup kept = StageSetups.Load(SetupOwners.Character, ModRoot, Draft.Id, StageUnit);
			Setup = kept ?? StartSetup();
			opponentChosen = kept != null && kept.Enemies.FirstOrDefault()?.unit != DefaultOpponent(Draft.Kind);
		}

		/// <summary>Keeps the stage's setup for the character (by its id now).</summary>
		public void SaveStage()
		{
			StageSetups.Save(SetupOwners.Character, ModRoot, Draft.Id, Setup);
		}

		/// <summary>Puts the stage back to its start and forgets the one kept and the hex aimed at; the start.</summary>
		public StageSetup ResetStage()
		{
			StageSetups.Forget(SetupOwners.Character, ModRoot, Draft.Id);
			opponentChosen = false;
			AimedHex = null;
			Setup = StartSetup();
			return Setup;
		}

		/// <summary>Takes off the stage the units the content no longer has (a mod's unit taken out); returns how many.</summary>
		public int TidyStage()
		{
			if (Content == null)
			{
				return 0;
			}
			int removed = Setup.RemoveWhere(u => !Content.HasUnit(u.unit));
			if (removed > 0)
			{
				SaveStage();
			}
			return removed;
		}

		/// <summary>The names of the stage's units as the workbench says them: the character's own name, the others the game's (or their mod's) names, numbered when more than one has it.</summary>
		public Dictionary<SetupUnit, string> StageNames()
		{
			return Setup.Names(UnitName, WorkbenchPage.NameOf(this));
		}

		/// <summary>A unit's name as the game or its mod writes it (its id made readable when it has none: "MinionBulldog" is "Minion Bulldog").</summary>
		public string UnitName(string unitId)
		{
			CatalogueUnit unit = Content?.Catalogue.Unit(unitId);
			string name = unit != null ? Content.Catalogue.Text(unit.nameKey) : null;
			return string.IsNullOrEmpty(name) ? WorkbenchOpponent.OfSource(Source, unitId)?.Name ?? EncounterWords.Readable(unitId) : name;
		}
	}
}
