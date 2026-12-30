using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>What a character's animation was set to play as in the program (FlipbookChoices keeps it by the artist's name): one or more of the game's animations (Roles), its own name (Own), or nothing (neither: left out).</summary>
	public sealed class ArtRole
	{
		/// <summary>The game's animations it plays as, by the game's names (Stand, Attack, SpellCastB), in the order chosen.</summary>
		public readonly List<string> Roles = new List<string>();

		/// <summary>Whether it keeps its own name, for abilities that name it.</summary>
		public bool Own;

		/// <summary>Whether it is left out of the game's frames.</summary>
		public bool NotUsed => !Own && Roles.Count == 0;

		/// <summary>Plays as these of the game's animations.</summary>
		public static ArtRole As(params string[] roles)
		{
			ArtRole role = new ArtRole();
			foreach (string r in roles)
				if (!string.IsNullOrEmpty(r) && !role.Roles.Contains(r))
					role.Roles.Add(r);
			return role;
		}

		/// <summary>Keeps its own name.</summary>
		public static ArtRole OwnName() { return new ArtRole { Own = true }; }

		/// <summary>Left out.</summary>
		public static ArtRole Unused() { return new ArtRole(); }

		/// <summary>The same choice.</summary>
		public bool Same(ArtRole other)
		{
			return other != null && other.Own == Own && other.Roles.SequenceEqual(Roles);
		}
	}

	/// <summary>One animation the art holds, as the roles see it: its artist's name, where it came from, what its name suggests (the starting choice), and its own name.</summary>
	public sealed class ArtRoleSource
	{
		/// <summary>The name the artist gave it (a file, folder, scene, tag or group's).</summary>
		public string ArtistName = "";
		/// <summary>The file or folder name it came from.</summary>
		public string File = "";
		/// <summary>How many frames it has.</summary>
		public int Frames;
		/// <summary>The game's animation its name suggests (ArtAnimationNames), or its own name when it suggests none.</summary>
		public string Guess = "";
		/// <summary>Whether its name suggests one of the game's animations.</summary>
		public bool GuessPlayed;
		/// <summary>Whether its name is an everyday one (idle, hurt) read as the game's.</summary>
		public bool GuessAlias;
		/// <summary>Whether it is left out unless chosen (a Photoshop group not named after an animation, beside groups that are).</summary>
		public bool UnusedUnlessChosen;

		/// <summary>Its own name as the game would play it: the artist's name tidied (ArtAnimationNames.Tidy).</summary>
		public string OwnName { get { return ArtAnimationNames.Tidy(ArtistName); } }

		/// <summary>Whether its own name is one of the game's animations, so keeping its own name is the same as playing as that.</summary>
		public bool OwnIsRole { get { return ArtAnimationNames.PlayedName(OwnName) != null; } }

		/// <summary>The choice its name makes when none was made.</summary>
		public ArtRole Guessed
		{
			get
			{
				if (UnusedUnlessChosen)
					return ArtRole.Unused();
				return GuessPlayed ? ArtRole.As(Guess) : ArtRole.OwnName();
			}
		}
	}

	/// <summary>What one animation of the art plays as now: its choice (made, or its name's guess), the game names it is written under, and the ones another animation took.</summary>
	public sealed class ArtRolePlan
	{
		/// <summary>The animation.</summary>
		public ArtRoleSource Source;
		/// <summary>The choice made in the program, or null (its name's guess is used).</summary>
		public ArtRole Chosen;
		/// <summary>The name the choice is kept under (its artist's name, or one differing only in case, spaces and marks), or null.</summary>
		public string ChosenAs;
		/// <summary>The choice in use: Chosen, else its name's guess.</summary>
		public ArtRole Role;
		/// <summary>The game names it is set to be written under (empty: left out).</summary>
		public readonly List<string> Names = new List<string>();
		/// <summary>Of Names, those another animation set to the same name took (the later of two is written).</summary>
		public readonly List<string> Lost = new List<string>();

		/// <summary>Whether its role is its name's guess (nothing chosen).</summary>
		public bool Guessed { get { return Chosen == null; } }

		/// <summary>The game names it is written under: Names but Lost.</summary>
		public IEnumerable<string> Written { get { return Names.Where(n => !Lost.Contains(n)); } }
	}

	/// <summary>A choice kept for an animation the art no longer has by that name (renamed or taken out): its name and what it played as.</summary>
	public sealed class ArtRoleGone
	{
		/// <summary>The artist's name it was kept under.</summary>
		public string ArtistName = "";
		/// <summary>What it played as.</summary>
		public ArtRole Role;
	}

	/// <summary>Any of a character's animations, whatever its artist named it, set to play as one or more of the game's special animations (Stand, Attack, ...), as its own name (for abilities that name it) or not at all; kept per character in its art settings by the artist's name (FlipbookChoices.Roles), so a re-save in the art program keeps them, with the name-based guess (ArtAnimationNames) as the starting choice. Plan works out what each animation is written as; Apply makes the animations the flipbook writer writes (one copy per game name, so an animation in two roles is written under both).</summary>
	public static class ArtAnimationRoles
	{
		/// <summary>The game's special animations offered first, in this order: standing, the fidget, moving, attacks, casts, reactions, appearing and the portrait poses.</summary>
		public static readonly string[] Main = { "Stand", "Idle", "Walk", "Run", "Attack", "SpecialAttack", "SpellCastA", "SpellCastB", "SpellCastC", "SpellCastD", "TakeDamage", "Death", "Dodge", "Speak", "Victory", "Spawn", "Portrait", "PortraitMap", "PortraitInitiative", "PortraitTurn" };

		/// <summary>The rest of the game's special animations, offered under More: the facing variants, a still pose, special states and moments.</summary>
		public static IEnumerable<string> More { get { return ArtAnimationNames.Played.Where(p => Array.IndexOf(Main, p) < 0); } }

		/// <summary>Every role offered: Main, then More.</summary>
		public static IEnumerable<string> All { get { return Main.Concat(More); } }

		/// <summary>The animation the roles see for one read.</summary>
		public static ArtRoleSource SourceOf(ArtAnimation a)
		{
			bool played, alias;
			string guess = ArtAnimationNames.GameName(a.ArtistName, out played, out alias);
			return new ArtRoleSource { ArtistName = a.ArtistName ?? "", File = a.SourceName, Frames = a.Frames.Count, Guess = guess, GuessPlayed = played, GuessAlias = alias, UnusedUnlessChosen = a.UnusedUnlessChosen };
		}

		/// <summary>What each animation plays as with the choices kept (null: none, every animation as its name suggests): its game names, and those taken by a later animation set to the same name; with the choices whose animations are gone.</summary>
		public static List<ArtRolePlan> Plan(IList<ArtRoleSource> sources, FlipbookChoices choices, List<ArtRoleGone> gone = null)
		{
			List<ArtRolePlan> plans = new List<ArtRolePlan>();
			HashSet<string> kept = new HashSet<string>(StringComparer.Ordinal);
			Dictionary<string, ArtRole> all = choices != null ? choices.Roles() : new Dictionary<string, ArtRole>(StringComparer.Ordinal);
			foreach (ArtRoleSource s in sources)
			{
				ArtRolePlan p = new ArtRolePlan { Source = s };
				string at = Match(all, s.ArtistName, kept);
				if (at != null)
				{
					p.Chosen = all[at];
					p.ChosenAs = at;
					kept.Add(at);
				}
				p.Role = p.Chosen ?? s.Guessed;
				if (p.Role.Own)
					p.Names.Add(s.OwnName);
				else
					p.Names.AddRange(p.Role.Roles);
				plans.Add(p);
			}
			Dictionary<string, ArtRolePlan> winner = new Dictionary<string, ArtRolePlan>(StringComparer.Ordinal);
			foreach (ArtRolePlan p in plans)
				foreach (string n in p.Names)
					winner[n] = p;
			foreach (ArtRolePlan p in plans)
				foreach (string n in p.Names)
					if (winner[n] != p && !p.Lost.Contains(n))
						p.Lost.Add(n);
			if (gone != null)
				foreach (KeyValuePair<string, ArtRole> kv in all)
					if (!kept.Contains(kv.Key))
						gone.Add(new ArtRoleGone { ArtistName = kv.Key, Role = kv.Value });
			return plans;
		}

		/// <summary>The animations to write: each read animation once under each game name it plays as (a copy sharing its frames for each name after the first), in the order read, those left out dropped; plans gets what each plays as and gone the choices whose animations are gone.</summary>
		public static List<ArtAnimation> Apply(IList<ArtAnimation> read, FlipbookChoices choices, List<ArtRolePlan> plans, List<ArtRoleGone> gone)
		{
			List<ArtRoleSource> sources = read.Select(SourceOf).ToList();
			List<ArtRolePlan> made = Plan(sources, choices, gone);
			plans?.AddRange(made);
			List<ArtAnimation> written = new List<ArtAnimation>();
			for (int i = 0; i < read.Count; i++)
			{
				ArtAnimation a = read[i];
				ArtRolePlan p = made[i];
				foreach (string name in p.Names)
				{
					ArtAnimation copy = As(a, name);
					copy.Alias = p.Guessed && a.Alias && name == a.Name;
					copy.Chosen = !p.Guessed;
					written.Add(copy);
				}
			}
			return written;
		}

		/// <summary>An animation under another game name, sharing its frames, points and timing.</summary>
		public static ArtAnimation As(ArtAnimation a, string name)
		{
			ArtAnimation copy = new ArtAnimation { Name = name, ArtistName = a.ArtistName, Played = ArtAnimationNames.PlayedName(name) == name, Alias = a.Alias, Source = a.Source, Scene = a.Scene, Tag = a.Tag, Feet = a.Feet, Fps = a.Fps, CanvasWidth = a.CanvasWidth, CanvasHeight = a.CanvasHeight, Bounds = a.Bounds, DistinctFrames = a.DistinctFrames, UnusedUnlessChosen = a.UnusedUnlessChosen, Chosen = a.Chosen };
			copy.Frames.AddRange(a.Frames);
			copy.Times.AddRange(a.Times);
			foreach (KeyValuePair<string, ArtPoint> p in a.Points)
				copy.Points[p.Key] = p.Value;
			return copy;
		}

		/// <summary>The key a choice is kept under for an artist's name: the name itself, else one that differs only in case, spaces and marks (a rename that keeps the name), not taken by another animation; null when none.</summary>
		public static string Match(IDictionary<string, ArtRole> choices, string artistName, ICollection<string> taken = null)
		{
			if (choices == null || artistName == null)
				return null;
			if (choices.ContainsKey(artistName) && (taken == null || !taken.Contains(artistName)))
				return artistName;
			string key = ArtAnimationNames.Key(artistName);
			if (key.Length == 0)
				return null;
			foreach (string k in choices.Keys)
				if (ArtAnimationNames.Key(k) == key && (taken == null || !taken.Contains(k)) && k != artistName)
					return k;
			return null;
		}

		/// <summary>The choices after one animation (by its artist's name) is set to fill a role alone: added to its roles (its own name or left out becoming that role), taken from every other animation holding it (by choice or by its name's guess: one left with none is left out); a null artist leaves the role to nobody (it then plays the game's stand-in).</summary>
		public static void Fill(FlipbookChoices choices, IList<ArtRoleSource> sources, string role, string artistName)
		{
			List<ArtRolePlan> plans = Plan(sources, choices);
			foreach (ArtRolePlan p in plans)
			{
				bool mine = artistName != null && p.Source.ArtistName == artistName;
				bool holds = !p.Role.Own && p.Role.Roles.Contains(role);
				if (mine && !holds)
				{
					ArtRole now = p.Role.Own ? ArtRole.As(role) : ArtRole.As(p.Role.Roles.Concat(new[] { role }).ToArray());
					choices.SetRole(p.ChosenAs ?? p.Source.ArtistName, now);
				}
				else if (!mine && holds)
				{
					ArtRole now = ArtRole.As(p.Role.Roles.Where(r => r != role).ToArray());
					choices.SetRole(p.ChosenAs ?? p.Source.ArtistName, now);
				}
			}
		}

		/// <summary>The animation (its plan) that fills a game name, or null: the one written under it.</summary>
		public static ArtRolePlan Filling(IEnumerable<ArtRolePlan> plans, string gameName)
		{
			return plans?.FirstOrDefault(p => p.Written.Contains(gameName));
		}
	}
}
