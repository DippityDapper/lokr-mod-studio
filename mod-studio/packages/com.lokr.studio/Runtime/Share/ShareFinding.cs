using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Share
{
	/// <summary>How much a finding of Share this mod matters: an error stops the zip being made, a warning is likely a mistake that can be shared anyway, a note is a suggestion that never stops it.</summary>
	public enum ShareLevel
	{
		Error,
		Warning,
		Note
	}

	/// <summary>Where a finding is shown and fixed: the mod's settings (its mod.json), its needs (the mod page's needs card), its files, a character on the workbench, an ability on its screen, an effect or projectile, a sound, its C#, an adventure, an atlas or a map on their screens, or a quest.</summary>
	public enum ShareWhere
	{
		Settings,
		Needs,
		Files,
		Character,
		Ability,
		Effect,
		Sound,
		Script,
		Adventure,
		Atlas,
		Map,
		Quest,
		Encounter,
		Battlefield
	}

	/// <summary>One thing Share this mod's checks found: how much it matters, what it is in words (the language in use when checked), where it is (its screen, the thing's id and name, the part in words), a code for tests, and what a link to it needs (a character's problem for the workbench's fix, a file and line, a full path to show).</summary>
	public sealed class ShareFinding
	{
		/// <summary>How much it matters.</summary>
		public ShareLevel Level;

		/// <summary>Where it is shown and fixed.</summary>
		public ShareWhere Where;

		/// <summary>What it is, in words.</summary>
		public string Text;

		/// <summary>A code for what it is (the check's own code, or one of ShareChecks' codes).</summary>
		public string Code;

		/// <summary>The thing it is about: a character's or ability's id, a look's or sound's name, a file from the mod's folder; null for the mod itself.</summary>
		public string Id;

		/// <summary>The thing's name as the modder reads it (else its id), or null.</summary>
		public string Name;

		/// <summary>The part of its screen it is about, in words ("Body", "Stats"), or null.</summary>
		public string Part;

		/// <summary>A character's problem as the workbench has it (its fix carried out there), or null.</summary>
		public CharacterProblem Problem;

		/// <summary>A file from the mod's folder to open at Line (a C# file), or null.</summary>
		public string File;

		/// <summary>The line of File, from 1 (0: none).</summary>
		public int Line;

		/// <summary>A full path to show in the file browser (a file whose name's case clashes), or null.</summary>
		public string Path;

		/// <summary>The finding in the log's words (level, where, code and words), for developers and tests.</summary>
		public override string ToString()
		{
			return Level + " " + Where + (Id != null ? " " + Id : "") + " " + Code + ": " + Text;
		}
	}

	/// <summary>What Share this mod's checks found in a mod: its folder, id, name and version as checked, the findings (errors first), and whether the checks ran to the end.</summary>
	public sealed class ShareReport
	{
		/// <summary>The mod's folder, a full path.</summary>
		public string ModRoot;

		/// <summary>Its id (mod.json "id").</summary>
		public string ModId;

		/// <summary>Its name as players read it.</summary>
		public string ModName;

		/// <summary>Its version as checked.</summary>
		public string Version;

		/// <summary>What the checks found, errors first, then by where.</summary>
		public readonly List<ShareFinding> Findings = new List<ShareFinding>();

		/// <summary>Whether every check ran.</summary>
		public bool Done;

		/// <summary>How many errors.</summary>
		public int Errors => Findings.Count(f => f.Level == ShareLevel.Error);

		/// <summary>How many warnings.</summary>
		public int Warnings => Findings.Count(f => f.Level == ShareLevel.Warning);

		/// <summary>How many notes (suggestions that never stop the zip).</summary>
		public int Notes => Findings.Count(f => f.Level == ShareLevel.Note);

		/// <summary>Adds a finding unless one of the same place and words is there already.</summary>
		public void Add(ShareFinding finding)
		{
			if (finding == null || string.IsNullOrWhiteSpace(finding.Text) || Findings.Any(f => f.Where == finding.Where && f.Id == finding.Id && f.Text == finding.Text))
			{
				return;
			}
			Findings.Add(finding);
		}

		/// <summary>Puts the findings in order: errors first, then warnings, then notes, each by where (settings, needs, files, characters, abilities, effects, sounds, C#, adventures, atlases, maps, quests), each kept in the order found.</summary>
		public void Sort()
		{
			List<ShareFinding> sorted = Findings.Select((f, i) => (f, i)).OrderBy(p => p.f.Level).ThenBy(p => p.f.Where).ThenBy(p => p.i).Select(p => p.f).ToList();
			Findings.Clear();
			Findings.AddRange(sorted);
		}
	}
}
