using System;
using System.Collections;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Quests;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>The Example quest, offered where New quest… starts one, made and saved by the quest screen's own code and put at the mod's Example adventure's camp (the adventure and its map made when the mod has none): the Example marker on its node (a camp that burns once the fight is won), a fight of the game's, a dialog (the narrator's line over a camp inked on parchment, a reply that starts the fight and one that leaves), gold and experience at the game's tiers, and map steps (the camera moved closer to the camp, the Example cart put beside the node and hidden after the fight, a puff of the game's smoke there), then the marker's solved state, the rewards and a store selling from the Example store's shelves (the item and the shelves made when the mod has none).</summary>
	public static class ExampleQuests
	{
		/// <summary>The Example quest's key.</summary>
		public const string QuestKey = "quest";

		/// <summary>The Example quest, as an Example.</summary>
		public static readonly StudioExample QuestExample = new StudioExample { Key = QuestKey, Kind = ExampleKind.Quest };

		/// <summary>The game's fight the Example quest starts.</summary>
		public const string Fight = "combat_goblinPillagers";

		/// <summary>The id the cart the Example quest puts on the map goes by (its scenery step hides it).</summary>
		public const string CartId = "cart";

		/// <summary>Where the cart stands from the quest's node, in map units.</summary>
		public static readonly Vector2 CartOffset = new Vector2(0.9f, 0.1f);

		/// <summary>The game's effect the Example quest plays on its node once the fight is won (a puff of smoke, as the game's own quests play it on the map).</summary>
		public const string Smoke = "SummonCultistSmokeFXMega";

		/// <summary>Starts making the Example quest under an English name and an id; run its Steps (ExampleAdventures.Run).</summary>
		public static ExampleMaking Quest(string modRoot, string name, string id)
		{
			ExampleMaking making = ExampleThings.Making(modRoot, QuestExample);
			making.Steps = StudioExamples.Guarded(making, Steps(making, name, (id ?? "").Trim()));
			return making;
		}

		/// <summary>The first free name and id of a new quest from a usual name (numbered 2, 3, ... when taken).</summary>
		public static (string name, string id) FreeQuest(string modRoot, string usual)
		{
			string name = usual;
			for (int n = 2; n < 1000; n++)
			{
				string id = QuestFiles.IdFrom(name);
				if (QuestFiles.IdProblem(modRoot, id) == null && QuestScreen.Kept(modRoot, id, false) == null)
				{
					return (name, id);
				}
				name = usual + " " + n;
			}
			return (name, QuestFiles.IdFrom(name));
		}

		private static IEnumerator Steps(ExampleMaking making, string name, string id)
		{
			string root = making.ModRoot;
			if (QuestFiles.IdProblem(root, id) != null || QuestScreen.Kept(root, id, false) != null)
			{
				throw new ArgumentException(StudioText.Sentence(StudioText.Get("examples.problem.taken", ("name", id))));
			}
			string adventure = null;
			IEnumerator ensure = ExampleAdventures.EnsureAdventure(making, made => adventure = made);
			while (ensure.MoveNext())
			{
				yield return null;
			}
			string marker = ExampleThings.EnsureMarker(root);
			string store = ExampleThings.EnsureLoot(root);
			string cart = ExampleThings.EnsureCart(root);
			yield return null;
			making.Made = MakeQuest(root, id, marker, store, cart);
			AdventureDraft camp = AdventureDraft.Open(root, adventure);
			camp.SetNodeForced(ExampleAdventures.CampNode, id);
			WorkbenchSession.FilesWritten(root, camp.Save());
			making.Adventure = adventure;
			ExampleRecords.Add(root, QuestKey, (ExampleKind.Quest, id));
		}

		/// <summary>The Example quest made and saved by the quest screen's code; its id.</summary>
		private static string MakeQuest(string root, string id, string marker, string store, string cart)
		{
			QuestDraft draft = QuestDraft.New(root, id);
			QuestScreen screen = new QuestScreen(draft);
			draft.Set("visual", new JSONString(marker));
			ExampleThings.Need(screen.AddFight(Fight));
			string key = screen.AddDialog();
			ExampleThings.Need(key != null);
			NodePlace line = new NodePlace(key, 0);
			draft.SetLine(line, "narrator", TextLanguages.English, StudioText.Get("examples.quest.narrator"));
			draft.SetLine(line, "text", TextLanguages.English, StudioText.Get("examples.quest.line"));
			ExampleThings.Need(draft.SetPicture(line, AtlasArt.Still(ExamplePainting.CampCard())));
			NodePlace fight = screen.AddNode(key, line, QuestLines.Reply);
			ExampleThings.Need(fight != null);
			draft.SetLine(fight, "text", TextLanguages.English, StudioText.Get("examples.quest.fight"));
			screen.SetFight(fight, true);
			NodePlace leave = screen.AddNode(key, line, QuestLines.Reply);
			ExampleThings.Need(leave != null);
			draft.SetLine(leave, "text", TextLanguages.English, StudioText.Get("examples.quest.leave"));
			string results = draft.AddResults();
			ExampleThings.Need(screen.AddReward(results, QuestRewards.Gold) && screen.AddReward(results, QuestRewards.Xp));
			ExampleThings.Need(draft.AddStep("onReach", QuestMapSteps.Camera(ExampleAdventures.CampNode, new JSONString("in"), null), 0));
			ExampleThings.Need(draft.AddStep("onReach", QuestMapSteps.Spawn(cart, null, CartOffset, CartId), 1));
			ExampleThings.Need(draft.AddStep("onWinCombat", QuestMapSteps.Effect(Smoke, null, CartOffset)));
			ExampleThings.Need(draft.AddStep("onWinCombat", QuestMapSteps.Scenery(CartId, "hide", null)));
			ExampleThings.Need(screen.AddStep("onWinCombat", "marker") && screen.AddStep("onWinCombat", "rewards") && screen.AddStep("onWinCombat", "store"));
			ExampleThings.Need(screen.SetStepName("onWinCombat", draft.Steps("onWinCombat").Count - 1, store));
			ExampleThings.Saved(screen.Save());
			new QuestScreen(QuestDraft.Open(root, id, false));
			return id;
		}
	}
}
