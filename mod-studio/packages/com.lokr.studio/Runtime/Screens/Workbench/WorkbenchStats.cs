using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The unit the character is tried against, as the meaning lines need it: its name (the game's own words, else its id), its health and armor, and its basic attack's hit.</summary>
	public sealed class WorkbenchOpponent
	{
		public string Unit;

		public string Name;

		public Fighter Fighter;

		public Hit Hit;

		/// <summary>A unit read from the content (its stats as the game builds them), named by the game's text, else (a mod's unit) by the content's, else by its id made readable; null when the content hasn't it.</summary>
		public static WorkbenchOpponent Of(StudioContent content, ICharacterSource source, string unitId)
		{
			Ironhide.Legends.Model.Game.Units.UnitDefinition unit = content?.Unit(unitId);
			if (unit == null || unit.stats == null)
			{
				return OfSource(source, unitId);
			}
			Func<string, double, double> stat = (name, otherwise) => unit.stats.TryGetValue(name, out float value) ? value : otherwise;
			double damage = CharacterMeaning.AttackDamage(stat(CharacterStats.Damage, 0), stat("bonusDamageMultiplier", 1), stat("extraDamage", 0));
			string name = string.IsNullOrEmpty(unit.name) ? null : source?.Text(CharacterIds.NameText(unit.name), CharacterText.English);
			if (string.IsNullOrEmpty(name))
			{
				CatalogueUnit known = content.Catalogue.Unit(unitId);
				name = known != null ? content.Catalogue.Text(known.nameKey) : null;
			}
			return new WorkbenchOpponent
			{
				Unit = unitId,
				Name = string.IsNullOrEmpty(name) ? EncounterWords.Readable(unitId) : name,
				Fighter = Fighter.Fresh(stat(CharacterStats.Health, 0), stat(CharacterStats.Armor, 0), stat("armor_regen_per_turn", 0)),
				Hit = Hit.Between(damage - 1, damage + 1)
			};
		}

		/// <summary>A game unit read from the game's files (no content needed), or null when the game hasn't it.</summary>
		public static WorkbenchOpponent OfSource(ICharacterSource source, string unitId)
		{
			if (source?.Unit(unitId) == null)
			{
				return null;
			}
			CharacterChain chain = new CharacterChain(null, source);
			Func<string, double, double> stat = (name, otherwise) => chain.Stat(unitId, name) ?? otherwise;
			double damage = CharacterMeaning.AttackDamage(stat(CharacterStats.Damage, 0), stat("bonusDamageMultiplier", 1), stat("extraDamage", 0));
			string key = chain.FieldText(unitId, "Name");
			string name = key == null ? null : source.Text(CharacterIds.NameText(key), CharacterText.English);
			return new WorkbenchOpponent
			{
				Unit = unitId,
				Name = name ?? EncounterWords.Readable(unitId),
				Fighter = Fighter.Fresh(stat(CharacterStats.Health, 0), stat(CharacterStats.Armor, 0), stat("armor_regen_per_turn", 0)),
				Hit = Hit.Between(damage - 1, damage + 1)
			};
		}
	}

	/// <summary>One stat as the workbench shows it at a level: its name, value and step, where Gerald and an average game hero stand on its bar, how long the bar is, and what the value means in a fight (a line in words, or null).</summary>
	public sealed class WorkbenchStatRow
	{
		public string Stat;

		public string Name;

		public double Value;

		public double Step;

		public double? Gerald;

		public double? Average;

		public double Most;

		public string Meaning;

		/// <summary>The value as the workbench writes it (a whole number when it is one).</summary>
		public string Shown => Number(Value);

		/// <summary>A number as the workbench writes it: whole when it is one, else with up to two decimals.</summary>
		public static string Number(double value)
		{
			return CharacterStats.Round(value).ToString("0.##", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>The stats panel's rows: the main stats for the level shown (Range only for a ranged basic attack), each with Gerald's and an average game hero's value at that level as markers and its meaning against the opponent (CharacterMeaning, worded by CharacterWords); the rest under "more".</summary>
	public static class WorkbenchStats
	{
		private static ICharacterSource known;

		private static Dictionary<(string, int), double> gerald = new Dictionary<(string, int), double>();

		private static Dictionary<(string, int), double> average = new Dictionary<(string, int), double>();

		private static Dictionary<string, double> most = new Dictionary<string, double>();

		/// <summary>The main stats the panel shows, in order.</summary>
		public static List<string> Main(bool ranged)
		{
			return CharacterStats.Main.Where(s => ranged || s != CharacterStats.Range).ToList();
		}

		/// <summary>The rows for the level shown, against the opponent (null: no meaning lines).</summary>
		public static List<WorkbenchStatRow> Rows(WorkbenchSession session, WorkbenchOpponent opponent)
		{
			Learn(session.Source);
			int level = session.Level + 1;
			CharacterLevel shown = session.Shown;
			bool ranged = session.Ranged;
			List<MeaningLine> lines = new List<MeaningLine>();
			if (opponent != null)
			{
				double damage = CharacterMeaning.AttackDamage(shown);
				double reach = ranged ? Math.Max(1, shown.Get(CharacterStats.Range) ?? 1) : 1;
				lines = CharacterMeaning.Lines(shown, Hit.Between(damage - 1, damage + 1), reach, opponent.Fighter, opponent.Hit, Together(opponent.Name));
			}
			List<WorkbenchStatRow> rows = new List<WorkbenchStatRow>();
			foreach (string stat in Main(ranged))
			{
				double value = shown.Get(stat) ?? 0;
				WorkbenchStatRow row = new WorkbenchStatRow
				{
					Stat = stat,
					Name = CharacterWords.Stat(stat),
					Value = value,
					Step = WorkbenchSession.StepOf(stat),
					Gerald = gerald.TryGetValue((stat, level), out double g) ? g : (double?)null,
					Average = average.TryGetValue((stat, level), out double a) ? a : (double?)null,
				};
				row.Most = Math.Max(1, Math.Max(value, Math.Max(row.Gerald ?? 0, Math.Max(row.Average ?? 0, most.TryGetValue(stat, out double m) ? m : 0))) * 1.15);
				row.Meaning = Meaning(stat, value, lines);
				rows.Add(row);
			}
			return rows;
		}

		/// <summary>The rows of the stats kept under "more" for the level shown.</summary>
		public static List<WorkbenchStatRow> More(WorkbenchSession session)
		{
			return CharacterStats.More.Select(stat => new WorkbenchStatRow { Stat = stat, Name = CharacterWords.Stat(stat), Value = session.Shown.Get(stat) ?? 0, Step = WorkbenchSession.StepOf(stat) }).ToList();
		}

		/// <summary>A name kept on one line when a sentence holding it wraps (its spaces made no-break spaces), so "Orc Warrior" never splits across lines.</summary>
		public static string Together(string name)
		{
			return name?.Replace(' ', '\u00A0');
		}

		/// <summary>What a stat's value means in a fight, as a sentence: health how many of the opponent's hits it survives, armor the damage it takes before health, damage the hits it needs, move and range how far it walks and strikes.</summary>
		public static string Meaning(string stat, double value, List<MeaningLine> lines)
		{
			MeaningLine line = null;
			switch (stat)
			{
				case CharacterStats.Health:
					line = lines.FirstOrDefault(l => l.Code == MeaningLines.Survives || l.Code == MeaningLines.SurvivesRange);
					break;
				case CharacterStats.Armor:
					return StudioText.Sentence(StudioText.Plural("workbench.meaning.armor", (int)Math.Round(value)));
				case CharacterStats.Damage:
					line = lines.FirstOrDefault(l => l.Code == MeaningLines.Defeats || l.Code == MeaningLines.DefeatsRange || l.Code == MeaningLines.CantHurt);
					break;
				case CharacterStats.Move:
					line = lines.FirstOrDefault(l => l.Code == MeaningLines.Walks);
					break;
				case CharacterStats.Range:
					line = lines.FirstOrDefault(l => l.Code == MeaningLines.Reaches);
					break;
			}
			return line == null ? null : StudioText.Sentence(CharacterWords.Meaning(line));
		}

		/// <summary>Reads Gerald's stats, the average of the game's heroes and each stat's largest among them, once per source.</summary>
		private static void Learn(ICharacterSource source)
		{
			if (source == null || ReferenceEquals(source, known))
			{
				return;
			}
			known = source;
			gerald = new Dictionary<(string, int), double>();
			average = new Dictionary<(string, int), double>();
			most = new Dictionary<string, double>();
			CharacterChain chain = new CharacterChain(null, source);
			List<string> geraldLevels = chain.Levels(WorkbenchSession.Gerald);
			Dictionary<(string, int), List<double>> all = new Dictionary<(string, int), List<double>>();
			foreach (string hero in source.Heroes)
			{
				List<string> levels = chain.Levels(hero);
				for (int i = 0; i < levels.Count && i < CharacterIds.MaxLevels; i++)
				{
					foreach (string stat in CharacterStats.Main)
					{
						double? value = chain.Stat(levels[i], stat);
						if (!value.HasValue)
						{
							continue;
						}
						if (!all.TryGetValue((stat, i + 1), out List<double> values))
						{
							all[(stat, i + 1)] = values = new List<double>();
						}
						values.Add(value.Value);
						most[stat] = Math.Max(most.TryGetValue(stat, out double before) ? before : 0, value.Value);
					}
				}
			}
			foreach (KeyValuePair<(string, int), List<double>> values in all)
			{
				average[values.Key] = Math.Round(values.Value.Average() * 10) / 10;
			}
			for (int i = 0; i < geraldLevels.Count && i < CharacterIds.MaxLevels; i++)
			{
				foreach (string stat in CharacterStats.Main)
				{
					double? value = chain.Stat(geraldLevels[i], stat);
					if (value.HasValue)
					{
						gerald[(stat, i + 1)] = value.Value;
					}
				}
			}
		}
	}
}
