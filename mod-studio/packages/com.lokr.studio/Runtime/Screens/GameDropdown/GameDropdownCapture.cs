using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Localization;
using TMPro;
using UnityEngine;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>The capture's pictures of the Game button and its panel: with no game, then (when the link has a port of its own, -studio-port, so no real game or program is reached) against a game the capture plays itself on that port, sending what a game in developer mode sends: the title, the atlas with the roster on Gerald and a mod's character in the party, an adventure's map (in the shapes the game's context has), a test fight (Gerald and the mod's Bog Troll against orcs, a neutral villager no one plays beside them, the fight's actions, Bog Troll's controls opened, the statuses' list, a status picked by name put on and the game's answer in the card, the units' list to add one), the button folded in the fight; what waits for a click (the atlas's unlock reveal with Click through, a map's book asking to choose among its replies by their words, an older game's by number, the won fight's victory sign with its result from fightEnded and the feed's moves, Click through greyed on the player's own profile); the won fight once its sign was clicked, with Leave the test fight beside the button and in the panel. Names come from the base game's content, read first.</summary>
	public static class GameDropdownCapture
	{
		/// <summary>The command-line option that takes only these pictures (after making the mod they need).</summary>
		public const string Option = "-capture-game-panel";

		/// <summary>The game's Gerald, the base game unit the pictures show.</summary>
		public const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		/// <summary>The status the capture's units have and the one it puts on (the game's Stunned).</summary>
		public const string Stunned = "modifier_stunned";

		/// <summary>How long a step with the capture's own game may take, in seconds.</summary>
		public const float StepSeconds = 20f;

		/// <summary>Takes the pictures into a folder, the mods folder holding the mod whose character shows (made when missing); failures counted.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioMod raiders = StudioMods.In(mods).FirstOrDefault(m => m.Characters.Contains("BogTroll"));
			if (raiders == null)
			{
				raiders = StudioMods.Create(mods, "bog-raiders-panel", "Bog Raiders");
				Directory.CreateDirectory(Path.Combine(raiders.Root, "units"));
				File.WriteAllText(Path.Combine(raiders.Root, "units", "BogTroll.json"), "{\n  \"units\" : {\n    \"BogTroll\" : {\n      \"InheritsFrom\" : \"OrcWarrior\",\n      \"Name\" : \"Bog Troll\"\n    }\n  }\n}\n");
			}
			System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
			bool before = ContentGameNames.Ready;
			ContentSet read = StudioContent.Game;
			Debug.Log("STUDIO_CAPTURE_STEP the base game's content for names " + (before ? "was read already" : "read in " + clock.ElapsedMilliseconds + " ms"));
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			GamePanel panel = GamePanel.Of(app);
			panel.Open();
			yield return StudioCapture.Shot(folder, "g1-game-panel-no-game", ok => failures(ok ? 0 : 1));
			panel.Close();
			GameLink link = app.Link;
			if (link == null || link.Port == GameLink.DefaultPort)
			{
				Debug.Log("STUDIO_CAPTURE_STEP the Game panel with a game skipped: give the capture a port of its own (-studio-port N)");
				yield break;
			}
			using (CaptureGame game = new CaptureGame(link.Port))
			{
				link.Start();
				JSONNode hello = null;
				yield return Until(() => hello != null || game.Next("hello", out hello), ok => { });
				if (!Step(hello != null, "the capture's game said hello to", failures))
				{
					link.Stop();
					yield break;
				}
				game.Send(Hello(hello, mods));
				yield return Until(() => link.Connected, ok => { });
				if (!Step(link.Connected, "the capture's game connected", failures))
				{
					link.Stop();
					yield break;
				}
				string hero = HeroIdOf(Gerald) ?? "Gerald";
				yield return Show(app, game, "{\"type\":\"context\",\"place\":\"title\",\"scene\":\"mainscreen\",\"select\":{\"slot\":1,\"modsMenu\":false},\"profile\":{\"kind\":\"throwaway\"}}", true, folder, "g2-game-panel-title", failures);
				yield return Show(app, game, "{\"type\":\"context\",\"place\":\"atlas\",\"scene\":\"atlas\",\"layers\":[{\"kind\":\"window\",\"class\":\"UIHeroRoom\"}],\"select\":{\"roster\":true,\"rosterHero\":\"" + hero + "\",\"slotFor\":\"legend\",\"choosingSlot\":false,\"party\":[\"" + hero + "\",\"BogTroll\"],\"arena\":false,\"achievements\":false},\"profile\":{\"kind\":\"saved\",\"name\":\"Bog tests\"}}", true, folder, "g3-game-panel-atlas", failures);
				string reveal = "{\"type\":\"context\",\"place\":\"atlas\",\"scene\":\"atlas\",\"layers\":[{\"kind\":\"window\",\"class\":\"UIMainMenu\"},{\"kind\":\"window\",\"class\":\"UIUnlockReward\",\"id\":\"unlockReward\",\"unlocks\":true,\"waitsForClick\":true,\"adventures\":[\"forest\"],\"heroes\":[]}],\"select\":{\"party\":[\"" + hero + "\"]},\"profile\":{\"kind\":\"throwaway\"}}";
				yield return Show(app, game, reveal, false, folder, "g3b-game-button-unlock-waiting", failures);
				yield return Show(app, game, reveal, true, folder, "g3c-game-panel-unlock-waiting", failures);
				string book = "{\"type\":\"context\",\"place\":\"map\",\"scene\":\"krlegendsmap_roguelike\",\"layers\":[{\"kind\":\"window\",\"class\":\"UIMapHUD\"},{\"kind\":\"dialog\",\"class\":\"DialogViewManagerMap\",\"dialog\":\"forest_intro\",\"node\":\"start\",\"answers\":3,\"continue\":false,\"waitsForClick\":true}],\"select\":{\"node\":\"woods1-woods2\",\"waiting\":false},\"run\":{\"adventure\":\"forest\",\"seed\":20261223,\"node\":\"woods1-woods2\",\"party\":[{\"hero\":\"" + hero + "\",\"unit\":\"" + Gerald + "\",\"level\":1,\"picks\":[]}]},\"profile\":{\"kind\":\"throwaway\"}}";
				yield return Show(app, game, book.Replace("\"waitsForClick\":true}]", "\"waitsForClick\":true,\"replies\":[{\"index\":0,\"text\":\"Cut through the thorns\",\"available\":true},{\"index\":1,\"text\":\"Burn them away (needs a torch)\",\"available\":false},{\"index\":2,\"text\":\"Find a way around!\",\"available\":true}]}]"), true, folder, "g4b-game-panel-book-replies", failures);
				yield return Show(app, game, book, true, folder, "g4c-game-panel-book-replies-older-game", failures);
				yield return Show(app, game, book, false, folder, "g4d-game-button-book", failures);
				yield return Show(app, game, "{\"type\":\"context\",\"place\":\"map\",\"scene\":\"krlegendsmap_roguelike\",\"layers\":[{\"kind\":\"window\",\"class\":\"UIMapHUD\"}],\"select\":{\"node\":\"4\",\"waiting\":true,\"ways\":[\"5\",\"6\"],\"heroDetails\":\"" + hero + "\",\"skillPicker\":false},\"run\":{\"adventure\":\"forest\",\"seed\":20261223,\"choices\":9,\"node\":\"4\",\"ways\":[\"5\",\"6\"],\"gold\":140,\"gems\":2,\"food\":6,\"difficulty\":\"normal\",\"party\":[{\"hero\":\"" + hero + "\",\"unit\":\"" + Gerald + "\",\"level\":2,\"picks\":[]},{\"hero\":\"BogTroll\",\"unit\":\"BogTroll\",\"level\":1,\"picks\":[]}],\"items\":[\"potion\"]}}", true, folder, "g4-game-panel-map", failures);
				game.Send("{\"type\":\"fightStarted\",\"encounter\":\"combat_caveWolves\",\"party\":[\"" + Gerald + "\",\"BogTroll\"],\"testFight\":true}");
				foreach (string action in Actions())
				{
					game.Send(action);
				}
				yield return Show(app, game, Fight(false), true, folder, "g5-game-panel-fight", failures);
				panel = GamePanel.Of(app);
				panel.Expand("12");
				panel.Pick("status");
				TMP_InputField search = panel.Panel.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.placeholder != null && f.placeholder.GetComponent<TMP_Text>()?.text == StudioText.Get("game.pick.status_search"));
				Step(search != null, "the statuses' list opened under the unit's Status", failures);
				yield return null;
				yield return null;
				panel.ScrollTo(0.6f);
				yield return StudioCapture.Shot(folder, "g6a-game-panel-status-picker", ok => failures(ok ? 0 : 1));
				if (search != null)
				{
					search.text = GameNames.Status(Stunned);
				}
				UnityEngine.UI.Button card = panel.Panel.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => !(b is ThemedButton) && b.GetComponentsInChildren<TMP_Text>().Any(t => t.text == GameNames.Status(Stunned)));
				card?.onClick.Invoke();
				yield return null;
				ThemedButton put = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("game.unit.add_status"));
				put?.onClick.Invoke();
				JSONNode asked = null;
				yield return Until(() => asked != null || game.Next("unit", out asked), ok => { });
				if (Step(asked != null && asked["status"].Value == Stunned, "the panel's Put on asked the game for the status picked by name", failures))
				{
					JSONObject done = new JSONObject();
					done["type"] = "unit";
					done["id"] = asked["id"].AsInt;
					done["ok"] = true;
					done["unit"] = asked["unit"];
					game.Send(done.ToString());
					yield return Until(() => !panel.AnswerProblem && panel.Answer.Length > 0 && !panel.Answer.EndsWith("…", StringComparison.Ordinal), ok => { });
					Step(!panel.AnswerProblem, "the game's answer said in the unit's card: " + panel.Answer, failures);
				}
				yield return null;
				yield return null;
				panel.ScrollTo(0.55f);
				yield return StudioCapture.Shot(folder, "g6-game-panel-unit", ok => failures(ok ? 0 : 1));
				panel.Pick("unit");
				yield return null;
				yield return null;
				panel.ScrollTo(1f);
				yield return StudioCapture.Shot(folder, "g6b-game-panel-unit-picker", ok => failures(ok ? 0 : 1));
				panel.Pick(null);
				panel.Close();
				yield return StudioCapture.Shot(folder, "g7-game-button-fight", ok => failures(ok ? 0 : 1));
				panel.Open();
				game.Send("{\"type\":\"fightEnded\",\"encounter\":\"combat_caveWolves\",\"result\":\"victory\",\"testFight\":true}");
				yield return Until(() => panel.Answer == StudioText.Get("game.controls.ended_won"), ok => { });
				Step(panel.Answer == StudioText.Get("game.controls.ended_won"), "the fight's result said under its controls from fightEnded: " + panel.Answer, failures);
				yield return Show(app, game, Won(), true, folder, "g8-game-panel-won-waiting", failures);
				panel = GamePanel.Of(app);
				panel.ScrollTo(0.3f);
				yield return StudioCapture.Shot(folder, "g8b-game-panel-won-controls", ok => failures(ok ? 0 : 1));
				panel.Close();
				yield return StudioCapture.Shot(folder, "g9-game-button-won-waiting", ok => failures(ok ? 0 : 1));
				yield return Show(app, game, OnProfile(Won(), "{\"kind\":\"game\",\"slot\":1}"), true, folder, "g8c-game-panel-won-own-profile", failures);
				string clicked = Won().Replace(",{\"kind\":\"cinematic\",\"class\":\"CinematicManagerComponent\",\"name\":\"victory\",\"skippable\":false,\"continue\":true,\"waitsForClick\":true}", "").Replace("[{\"kind\":\"cinematic\",\"class\":\"CinematicManagerComponent\",\"name\":\"victory\",\"skippable\":false,\"continue\":true,\"waitsForClick\":true}]", "[]");
				clicked = OnProfile(clicked, "{\"kind\":\"throwaway\"}");
				yield return Show(app, game, clicked, false, folder, "g10-game-button-won-leave", failures);
				Step(app.LinkBar.LeaveButton.gameObject.activeSelf, "Leave the test fight beside the Game button once the won fight's sign was clicked", failures);
				yield return Show(app, game, clicked, true, folder, "g10b-game-panel-won-leave", failures);
				GamePanel.Of(app).Close();
				app.Show(new ModPage(StudioMods.Read(raiders.Root)));
				yield return null;
				ThemedButton swap = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("mod.swap"));
				swap?.onClick.Invoke();
				yield return null;
				TextMeshProUGUI swapSaid = app.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.name == "Swap answer");
				Step(swapSaid != null && swapSaid.text.Length > 0, "Swap in on the mod page says why it can't swap into a fight that is over: " + swapSaid?.text, failures);
				yield return StudioCapture.Shot(folder, "g11-mod-page-swap-over", ok => failures(ok ? 0 : 1));
				game.Send("{\"type\":\"fightStarted\",\"encounter\":\"combat_caveWolves\",\"party\":[\"" + Gerald + "\",\"BogTroll\"],\"testFight\":true}");
				yield return Show(app, game, OnProfile(Fight(false), "{\"kind\":\"throwaway\"}"), false, folder, null, failures);
				swap = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("mod.swap"));
				swap?.onClick.Invoke();
				JSONNode swapped = null;
				yield return Until(() => swapped != null || game.Next("swap", out swapped), ok => { });
				if (Step(swapped != null, "Swap in asked the game during the test fight", failures))
				{
					JSONObject done = new JSONObject();
					done["type"] = "swap";
					done["id"] = swapped["id"].AsInt;
					done["ok"] = true;
					done["in"] = swapped["in"];
					done["out"] = Gerald;
					done["was"] = 11;
					TextMeshProUGUI line = app.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.name == "Swap answer");
					string asking = line?.text;
					game.Send(done.ToString());
					yield return Until(() => line == null || line.text != asking, ok => { });
				}
				yield return StudioCapture.Shot(folder, "g12-mod-page-swapped", ok => failures(ok ? 0 : 1));
				foreach (string action in SwapActions())
				{
					game.Send(action);
				}
				string after = OnProfile(Fight(false).Replace("\"turn\":{\"unit\":11,", "\"turn\":{\"unit\":21,").Replace("{\"unit\":11,\"def\":\"" + Gerald + "\",\"name\":\"" + NameKeyOf(Gerald) + "\",", "{\"unit\":13,\"def\":\"BogTroll\",\"name\":\"UNIT_Bog Troll_NAME_\","), "{\"kind\":\"throwaway\"}");
				yield return Show(app, game, after, true, folder, null, failures);
				yield return Until(() => link.SwapEndedTurnOf("11") && link.Actions.Any(a => a.Kind == GameActionKinds.Replaced), ok => { });
				GamePanel.Of(app).Close();
				GamePanel.Of(app).Open();
				yield return null;
				yield return null;
				Step(link.SwapEndedTurnOf("11"), "the swap that ended Gerald's turn kept for the feed", failures);
				yield return StudioCapture.Shot(folder, "g12b-game-panel-swap-feed", ok => failures(ok ? 0 : 1));
				link.Stop();
			}
		}

		/// <summary>Sends a context, waits until the link has it, drops the panel (or folds it) and takes its picture (named; none when the name is null).</summary>
		private static IEnumerator Show(StudioApp app, CaptureGame game, string context, bool open, string folder, string name, Action<int> failures)
		{
			GameLink link = app.Link;
			string text = GameContext.From(JSONNode.Parse(context)).Text;
			game.Send(context);
			yield return Until(() => link.SendsContext && link.Context.Text == text, ok => { });
			Step(link.SendsContext && link.Context.Text == text, "the context for " + name + " reached the program", failures);
			GamePanel panel = GamePanel.Of(app);
			if (open && !panel.IsOpen)
			{
				panel.Open();
			}
			else if (!open && panel.IsOpen)
			{
				panel.Close();
			}
			if (name != null)
			{
				yield return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
			}
		}

		/// <summary>The test fight's context: combat_caveWolves room 2 of 3, round 3, Gerald's turn (aiming his basic attack at the first orc), the mod's Bog Troll stunned beside him, two orc warriors (one defeated), a neutral villager no one plays, speed 1.</summary>
		private static string Fight(bool paused)
		{
			string gerald = NameKeyOf(Gerald);
			string orc = NameKeyOf("OrcWarrior");
			string attack = DefaultAbilityOf(Gerald) ?? "attack";
			return "{\"type\":\"context\",\"place\":\"fight\",\"scene\":\"krlegendsfightgameplay02\",\"top\":\"HUD\",\"layers\":[],"
				+ "\"select\":{\"turn\":{\"unit\":11,\"def\":\"" + Gerald + "\"},\"aiming\":{\"ability\":\"" + attack + "\",\"unit\":21,\"wouldHit\":[21],\"chance\":0.85},\"input\":true},"
				+ "\"fight\":{\"encounter\":\"combat_caveWolves\",\"room\":2,\"rooms\":3,\"round\":3,\"fighting\":true,\"order\":[11,12,21,22,31],\"testFight\":true,\"seed\":4471,\"result\":\"none\",\"aiPlaysPlayer\":false,\"unlimited\":false,\"paused\":" + (paused ? "true" : "false") + ",\"speed\":1,"
				+ "\"units\":[{\"unit\":11,\"def\":\"" + Gerald + "\",\"name\":\"" + gerald + "\",\"side\":\"player\",\"control\":\"player\",\"health\":34,\"healthMax\":50,\"armor\":4,\"armorMax\":8,\"ap\":2,\"apMax\":3},"
				+ "{\"unit\":12,\"def\":\"BogTroll\",\"name\":\"UNIT_Bog Troll_NAME_\",\"side\":\"player\",\"control\":\"player\",\"health\":61,\"healthMax\":70,\"ap\":0,\"apMax\":2,\"statuses\":[{\"id\":\"" + Stunned + "\",\"turns\":1}]},"
				+ "{\"unit\":21,\"def\":\"OrcWarrior\",\"name\":\"" + orc + "\",\"side\":\"enemy\",\"control\":\"ai\",\"health\":18,\"healthMax\":40,\"ap\":2,\"apMax\":2},"
				+ "{\"unit\":22,\"def\":\"OrcWarrior\",\"name\":\"" + orc + "\",\"side\":\"enemy\",\"control\":\"ai\",\"health\":0,\"healthMax\":40},"
				+ "{\"unit\":31,\"def\":\"" + Villager + "\",\"name\":\"" + NameKeyOf(Villager) + "\",\"side\":\"neutral\",\"control\":\"neutral\",\"health\":4,\"healthMax\":4,\"ap\":1,\"apMax\":1}]}}";
		}

		/// <summary>The neutral villager standing in the test fight, a unit no one plays.</summary>
		private const string Villager = "HumanMaleVillagerA";

		/// <summary>A context (a JSON object without a profile) on a profile (its JSON).</summary>
		private static string OnProfile(string context, string profile)
		{
			return context.Substring(0, context.LastIndexOf('}')) + ",\"profile\":" + profile + "}";
		}

		/// <summary>The test fight won: the result decided, the victory sign waiting for its continue to be clicked.</summary>
		private static string Won()
		{
			return Fight(false).Replace("\"result\":\"none\"", "\"result\":\"victory\"").Replace("\"fighting\":true", "\"fighting\":false").Replace("\"layers\":[]", "\"layers\":[{\"kind\":\"cinematic\",\"class\":\"CinematicManagerComponent\",\"name\":\"victory\",\"skippable\":false,\"continue\":true,\"waitsForClick\":true}]");
		}

		/// <summary>A swap asked on Gerald's turn, as the game reports it: his turn started, then ended first for the swap, the next unit's turn started, then Gerald left, the troll joined and took his place.</summary>
		private static string[] SwapActions()
		{
			return new[]
			{
				"{\"type\":\"action\",\"kind\":\"roundStarted\",\"round\":3}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":11}",
				"{\"type\":\"action\",\"kind\":\"turnEnded\",\"round\":3,\"unit\":11}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":21}",
				"{\"type\":\"action\",\"kind\":\"removed\",\"round\":3,\"unit\":11,\"def\":\"" + Gerald + "\"}",
				"{\"type\":\"action\",\"kind\":\"added\",\"round\":3,\"unit\":13,\"def\":\"BogTroll\"}",
				"{\"type\":\"action\",\"kind\":\"replaced\",\"round\":3,\"unit\":13,\"def\":\"BogTroll\",\"was\":11}",
				"{\"type\":\"action\",\"kind\":\"moved\",\"round\":3,\"unit\":21,\"def\":\"OrcWarrior\",\"from\":[3,0],\"to\":[2,1]}",
				"{\"type\":\"action\",\"kind\":\"abilityUsed\",\"round\":3,\"unit\":21,\"ability\":\"" + (DefaultAbilityOf("OrcWarrior") ?? "attack") + "\",\"target\":13}",
				"{\"type\":\"action\",\"kind\":\"damage\",\"round\":3,\"unit\":21,\"target\":13,\"amount\":7,\"damageType\":\"physical\"}"
			};
		}

		/// <summary>The fight's actions so far, as the game would have sent them.</summary>
		private static string[] Actions()
		{
			string attack = DefaultAbilityOf(Gerald) ?? "attack";
			return new[]
			{
				"{\"type\":\"action\",\"kind\":\"roundStarted\",\"round\":3}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":21}",
				"{\"type\":\"action\",\"kind\":\"moved\",\"round\":3,\"unit\":21,\"def\":\"OrcWarrior\",\"from\":[4,-1],\"to\":[2,0]}",
				"{\"type\":\"action\",\"kind\":\"abilityUsed\",\"round\":3,\"unit\":21,\"ability\":\"" + (DefaultAbilityOf("OrcWarrior") ?? "attack") + "\",\"target\":12}",
				"{\"type\":\"action\",\"kind\":\"damage\",\"round\":3,\"unit\":21,\"target\":12,\"amount\":9,\"damageType\":\"physical\"}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":12}",
				"{\"type\":\"action\",\"kind\":\"statusOn\",\"round\":3,\"target\":12,\"status\":\"" + Stunned + "\",\"turns\":1}",
				"{\"type\":\"action\",\"kind\":\"statusOff\",\"round\":3,\"target\":21,\"status\":\"modifier_dodge_trait\"}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":22}",
				"{\"type\":\"action\",\"kind\":\"died\",\"round\":3,\"unit\":22}",
				"{\"type\":\"action\",\"kind\":\"turnStarted\",\"round\":3,\"unit\":11}",
				"{\"type\":\"action\",\"kind\":\"abilityUsed\",\"round\":3,\"unit\":11,\"ability\":\"" + attack + "\",\"target\":21}",
				"{\"type\":\"action\",\"kind\":\"damage\",\"round\":3,\"unit\":11,\"target\":21,\"amount\":22,\"damageType\":\"physical\"}",
				"{\"type\":\"action\",\"kind\":\"moved\",\"round\":3,\"unit\":21,\"def\":\"OrcWarrior\",\"from\":[2,0],\"to\":[3,0]}"
			};
		}

		/// <summary>The hello answer of the moddable game reading the capture's mods folder, at its title.</summary>
		private static string Hello(JSONNode hello, string mods)
		{
			JSONObject answer = new JSONObject();
			answer["type"] = "hello";
			answer["id"] = hello["id"].AsInt;
			answer["ok"] = true;
			answer["game"] = "moddable";
			answer["version"] = Application.version;
			answer["modsFolder"] = mods;
			JSONObject state = new JSONObject();
			state["place"] = GameState.Title;
			state["scene"] = "mainscreen";
			answer["state"] = state;
			return answer.ToString();
		}

		/// <summary>A base game unit's name key, as the game sends it (its unit's NameKey; "" when unknown).</summary>
		private static string NameKeyOf(string def)
		{
			using (ContentSet.Use(StudioContent.Game))
			{
				return UnityDefinitionsParser.instance.Definitions.TryGetValue(def, out UnitDefinition definition) && !string.IsNullOrEmpty(definition.name) ? TextKeys.UnitName(definition.name) : "";
			}
		}

		/// <summary>A base game unit's hero id (its unique id), or null.</summary>
		private static string HeroIdOf(string def)
		{
			using (ContentSet.Use(StudioContent.Game))
			{
				return UnityDefinitionsParser.instance.Definitions.TryGetValue(def, out UnitDefinition definition) && !string.IsNullOrEmpty(definition.uniqueId) ? definition.uniqueId : null;
			}
		}

		/// <summary>A base game unit's basic attack, or null.</summary>
		private static string DefaultAbilityOf(string def)
		{
			using (ContentSet.Use(StudioContent.Game))
			{
				return UnityDefinitionsParser.instance.Definitions.TryGetValue(def, out UnitDefinition definition) && !string.IsNullOrEmpty(definition.defaultSkill) ? definition.defaultSkill : null;
			}
		}

		/// <summary>Logs a step done, or failed (counted); whether it was done.</summary>
		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		/// <summary>Waits until a condition holds, at most StepSeconds.</summary>
		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(condition());
		}

		/// <summary>The capture's own game: listens on 127.0.0.1 at a port for the program (one connection), queues the requests it reads, and sends lines as a game would.</summary>
		private sealed class CaptureGame : IDisposable
		{
			private readonly TcpListener listener;

			private readonly object gate = new object();

			private readonly ConcurrentQueue<JSONNode> received = new ConcurrentQueue<JSONNode>();

			private TcpClient client;

			private StreamWriter writer;

			/// <summary>Listens on the port.</summary>
			public CaptureGame(int port)
			{
				listener = new TcpListener(IPAddress.Loopback, port);
				listener.Start();
				new Thread(Serve) { IsBackground = true, Name = "Capture game" }.Start();
			}

			/// <summary>The next request received, when it is of this type (others passed over).</summary>
			public bool Next(string type, out JSONNode request)
			{
				while (received.TryDequeue(out request))
				{
					if (request["type"].Value == type)
					{
						return true;
					}
				}
				request = null;
				return false;
			}

			/// <summary>Sends a line to the program.</summary>
			public void Send(string line)
			{
				lock (gate)
				{
					writer?.Write(line + "\n");
				}
			}

			/// <summary>Stops listening and closes the connection.</summary>
			public void Dispose()
			{
				listener.Stop();
				lock (gate)
				{
					client?.Close();
					writer = null;
				}
			}

			/// <summary>Takes the program's connection and reads its lines until it ends.</summary>
			private void Serve()
			{
				try
				{
					TcpClient taken = listener.AcceptTcpClient();
					NetworkStream stream = taken.GetStream();
					lock (gate)
					{
						client = taken;
						writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
					}
					StreamReader lines = new StreamReader(stream, new UTF8Encoding(false));
					string line;
					while ((line = lines.ReadLine()) != null)
					{
						if (line.Trim().Length > 0)
						{
							received.Enqueue(JSONNode.Parse(line));
						}
					}
				}
				catch (Exception exception) when (exception is IOException || exception is SocketException || exception is ObjectDisposedException || exception is InvalidOperationException)
				{
				}
			}
		}
	}
}
