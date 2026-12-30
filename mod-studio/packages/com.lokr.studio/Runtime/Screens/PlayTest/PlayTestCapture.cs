using System;
using System.Collections;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The play test dialog's pictures in a capture run (StudioCapture, no game connected): set up with a mod's character and Gerald at level 3, the encounters' picker searched, a level's skills, two setups saved with the seed an answer says the game used (Keep it), renaming and deleting the setup loaded, a full party with the seed kept and the game's why.</summary>
	public static class PlayTestCapture
	{
		/// <summary>Shows and pictures the steps; failures counts each picture that couldn't be taken.</summary>
		public static IEnumerator Run(StudioApp app, string folder, Action<int> failures)
		{
			PlayTestDialog.Open(app);
			PlayTestDialog dialog = PlayTestDialog.Last;
			PlayTestSetup setup = dialog.Setup;
			PlayTestMember gerald = setup.Party.FirstOrDefault(m => m.Unit == PlayTestChoices.DefaultHero);
			if (gerald == null && setup.Party.Count < PlayTestChoices.MostInParty)
			{
				gerald = new PlayTestMember { Unit = PlayTestChoices.DefaultHero };
				setup.Party.Add(gerald);
			}
			if (gerald != null)
			{
				gerald.Level = 3;
				gerald.Pick(2, dialog.Choices.Unit(gerald.Unit)?.ChoicesAt(2).Skip(1).FirstOrDefault()?.Id);
			}
			PlayTestDialog.Show(app, dialog);
			yield return StudioCapture.Shot(folder, "p1-play-test", ok => failures(ok ? 0 : 1));
			dialog.ShowPicker("encounter", -1, 0, "wolf");
			yield return StudioCapture.Shot(folder, "p2-encounters", ok => failures(ok ? 0 : 1));
			dialog.ShowPicker("skill", gerald == null ? 0 : setup.Party.IndexOf(gerald), 2, "");
			yield return StudioCapture.Shot(folder, "p3-skills", ok => failures(ok ? 0 : 1));
			PlayTestDialog.Show(app, dialog);
			dialog.Type(name: "Wolves with Gerald");
			dialog.Save();
			setup.Encounter = dialog.Choices.Encounter("combat_swampInvaders")?.id ?? setup.Encounter;
			dialog.Type(name: "Swamp, level 3", seed: "");
			dialog.Save();
			dialog.Answered(Started(setup.Encounter, 1234567));
			yield return StudioCapture.Shot(folder, "p4-saved-started", ok => failures(ok ? 0 : 1));
			dialog.Ask(renamed: "Swamp, level 3");
			yield return StudioCapture.Shot(folder, "p5-renaming", ok => failures(ok ? 0 : 1));
			dialog.Ask(deleted: "Swamp, level 3");
			yield return StudioCapture.Shot(folder, "p6-deleting", ok => failures(ok ? 0 : 1));
			dialog.Ask();
			dialog.KeepSeed();
			foreach (PlayTestUnit unit in dialog.Choices.Units.Where(u => u.Mod == null && setup.Party.All(m => m.Unit != u.Id)).Take(PlayTestChoices.MostInParty - setup.Party.Count).ToList())
			{
				setup.Party.Add(new PlayTestMember { Unit = unit.Id, Level = unit.Levels });
			}
			dialog.Answered(Refused());
			yield return StudioCapture.Shot(folder, "p7-full-party", ok => failures(ok ? 0 : 1));
			app.CloseDialog();
		}

		/// <summary>An answer as the game gives one when it started a play test with a seed.</summary>
		private static PlayTestAnswer Started(string encounter, int seed)
		{
			JSONObject json = new JSONObject();
			json["type"] = GameLinkPlayTest.Type;
			json["id"] = 1;
			json["ok"] = true;
			json["encounter"] = encounter ?? "";
			json["seed"] = seed;
			return new PlayTestAnswer(new GameReply(json, true));
		}

		/// <summary>An answer as the game gives one when it refuses (busy changing scenes).</summary>
		private static PlayTestAnswer Refused()
		{
			JSONObject json = new JSONObject();
			json["type"] = GameLinkPlayTest.Type;
			json["id"] = 2;
			json["ok"] = false;
			json["why"] = "busy";
			return new PlayTestAnswer(new GameReply(json, true));
		}
	}
}
