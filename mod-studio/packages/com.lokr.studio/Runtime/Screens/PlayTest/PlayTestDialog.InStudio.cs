using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>Play it in Mod Studio (L5): the setup being made played in the fight box on its fight's battlefield by the game's own fight code (the same encounter, party at their levels with their picks, and seed as Play sends the game), no game needed.</summary>
	public sealed partial class PlayTestDialog
	{
		private ThemedButton here;

		/// <summary>Play it in Mod Studio, while setting up (null in a picker).</summary>
		public ThemedButton HereButton => here;

		/// <summary>The party of a setup as the fight box takes it: each member at its level (LevelOf) with the skill it plays at each level (PickAt).</summary>
		public List<QuickFightPick> PartyOf(PlayTestSetup played)
		{
			List<QuickFightPick> party = new List<QuickFightPick>();
			foreach (PlayTestMember member in played.Party.Where(m => !string.IsNullOrEmpty(m.Unit)))
			{
				QuickFightPick pick = new QuickFightPick { Unit = member.Unit, Level = choices.LevelOf(member) };
				for (int level = 1; level <= pick.Level; level++)
				{
					string skill = choices.PickAt(member, level);
					if (!string.IsNullOrEmpty(skill))
					{
						pick.Picks[level] = skill;
					}
				}
				party.Add(pick);
			}
			return party;
		}

		/// <summary>Plays the setup shown in the fight box on its battlefield (the program's mods folder, with what is open unsaved), the dialog closed; the page, or null when it can't be played (no encounter, no one in the party, a seed that isn't a number).</summary>
		public QuickFightPage PlayHere()
		{
			if (!CanPlay(setup) || app == null)
			{
				return null;
			}
			string folder = StudioSettings.ModsFolder;
			QuickFightSession session = QuickFightSession.ForEncounter(folder != null && Directory.Exists(folder) ? folder : null, setup.Encounter.Trim(), PartyOf(setup), setup.Seed);
			app.CloseDialog();
			return QuickFightPage.OpenOnBattlefield(app, session);
		}
	}
}
