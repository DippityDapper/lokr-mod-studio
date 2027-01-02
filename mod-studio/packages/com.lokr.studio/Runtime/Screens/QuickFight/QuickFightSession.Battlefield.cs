using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;

namespace Lokr.Studio
{
	/// <summary>A quick fight on an encounter's battlefield (L5): the session plays a game's or a mod's fight itself (OnBattlefield), the character (or the unit chosen) as the party's legend at its level with its picks and the ability being made, the allies as the rest of the party, the fight's own enemies, rules, events and cutscenes; a walk round a place (WalkAround: one hero, nothing ending it); unsaved files of a place or fight open in its screen laid over the content (Unsaved).</summary>
	public sealed partial class QuickFightSession
	{
		/// <summary>The encounter played on its battlefield (null: the quick fight's board with the enemies).</summary>
		public string OnEncounter { get; set; }

		/// <summary>The rooms played after it, in order.</summary>
		public List<string> Rooms { get; } = new List<string>();

		/// <summary>Encounter files played instead of the content's, by encounter (an unsaved fight open in its screen).</summary>
		public Dictionary<string, string> Scripts { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A walk round the battlefield: the player's unit alone on it, nothing ending it by itself.</summary>
		public bool WalkAround { get; set; }

		/// <summary>Unsaved files laid over the content besides those open in the program's screens (full path to text): a place or fight open in its screen, as saving would write it.</summary>
		public Dictionary<string, string> Unsaved { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>Whether the fight is played on an encounter's battlefield.</summary>
		public bool OnBattlefield => !string.IsNullOrEmpty(OnEncounter);

		/// <summary>The session for a fight on its battlefield in a mods folder (null: the game's content): the party's first member played by hand, at its level with its picks, the rest of the party beside it (the game's and the mods' characters), a seed (null: a new one); the one kept is put away.</summary>
		public static QuickFightSession ForEncounter(string modsRoot, string encounter, IReadOnlyList<QuickFightPick> party, int? seed = null)
		{
			if (party == null || party.Count == 0 || string.IsNullOrEmpty(party[0].Unit))
			{
				throw new ArgumentException("a fight on its battlefield needs a party");
			}
			string root = string.IsNullOrEmpty(modsRoot) ? null : Path.GetFullPath(modsRoot).TrimEnd(Path.DirectorySeparatorChar);
			QuickFightSession session = new QuickFightSession(root) { CharacterUnit = party[0].Unit, Level = Math.Max(1, party[0].Level), OnEncounter = encounter };
			foreach (KeyValuePair<int, string> pick in party[0].Picks)
			{
				session.Picks[pick.Key] = pick.Value;
			}
			session.Allies.AddRange(party.Skip(1).Where(p => !string.IsNullOrEmpty(p.Unit)).Select(p => new QuickFightPick { Unit = p.Unit, Level = Math.Max(1, p.Level), Picks = new Dictionary<int, string>(p.Picks) }));
			if (seed.HasValue)
			{
				session.Seed = seed.Value;
			}
			Keep(session);
			return session;
		}

		/// <summary>The session for a walk round a battlefield: one hero (Gerald, or the unit given) alone on it, nothing ending it, the place's unsaved board.json (when given, by its path) laid over the content; the one kept is put away.</summary>
		public static QuickFightSession ForWalk(string modsRoot, string battlefield, string hero = null, string boardPath = null, string boardText = null)
		{
			QuickFightSession session = ForEncounter(modsRoot, battlefield, new[] { QuickFightPick.Of(string.IsNullOrEmpty(hero) ? Gerald : hero) });
			session.WalkAround = true;
			if (!string.IsNullOrEmpty(boardPath) && boardText != null)
			{
				session.Unsaved[boardPath] = boardText;
			}
			return session;
		}

		/// <summary>The most party members the encounter's battlefield seats (the game's EncounterSession.Seats), in the content as read now; 0 when it isn't known.</summary>
		public int Seats(string encounter = null)
		{
			encounter = encounter ?? OnEncounter;
			if (string.IsNullOrEmpty(encounter))
			{
				return 0;
			}
			try
			{
				using (Ready().Use())
				{
					GameBundles.Ensure();
					AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
					return EncounterSession.Seats(encounter);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_QUICKFIGHT the seats of " + encounter + " can't be read: " + exception.Message);
				return 0;
			}
		}

		/// <summary>The battlefield an encounter is fought on (its file's, else the one of its name), in the content as read now.</summary>
		public string BattlefieldOf(string encounter = null)
		{
			encounter = encounter ?? OnEncounter;
			if (string.IsNullOrEmpty(encounter))
			{
				return null;
			}
			using (Ready().Use())
			{
				return EncounterFile.Battlefield(encounter);
			}
		}

		/// <summary>The fight's setup on its battlefield: the party (the player's unit, the first level of its chain, at its level with its picks and the ability being made, played by hand; each ally at its level with its picks, played by the AI), the encounter, its rooms and unsaved files, the seed and whether the AI plays the party.</summary>
		private FightSetup BattlefieldSetup()
		{
			FightSetup setup = new FightSetup { seed = Seed, aiPlaysPlayer = AiPlaysPlayer, encounter = OnEncounter, walkAround = WalkAround, rooms = Rooms.ToList(), scripts = new Dictionary<string, string>(Scripts) };
			using (Content.Use())
			{
				setup.party.Add(new FightPartyMember { unit = PartyLevels.FirstOf(PlayerUnit) ?? PlayerUnit, level = Level, picks = new Dictionary<int, string>(Picks), given = GivenAbility, player = true });
				if (!WalkAround)
				{
					foreach (QuickFightPick ally in Allies)
					{
						setup.party.Add(new FightPartyMember { unit = PartyLevels.FirstOf(ally.Unit) ?? ally.Unit, level = Math.Max(1, ally.Level), picks = new Dictionary<int, string>(ally.Picks) });
					}
				}
			}
			return setup;
		}
	}
}
