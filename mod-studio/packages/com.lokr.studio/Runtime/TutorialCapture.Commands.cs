using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	public static partial class TutorialCapture
	{
		/// <summary>The command tutorial 54 makes, by its words.</summary>
		public const string SummonWords = "Summon the swamp";

		/// <summary>Tutorial 54's pictures: Bog Raiders' Adds to the game page with + Add to the game open (a section in the developer menu its first offer), then a section in the developer menu with the command made for it, that command as Summon the swamp (a note, then the party's heal: two steps; it changes the save and counts as a cheat) and a key running it, each card in turn; then, with a stand-in game of its own on a free port (protocol 4, on the map, the developer menu's sections and Bog Raiders' own), Press it's answer on the command's card and the Game panel's Commands with Put a quest on a node's two pickers picked and run; ui/hooks.json taken away and the program's own link put back after.</summary>
		private static IEnumerator DevMenuPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			HooksPage page = new HooksPage(StudioMods.Read(raiders.Root));
			app.Show(page);
			yield return Settle(0.6f);
			UnityEngine.UI.Button add = app.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == "Add to the game");
			if (Step(add != null, "+ Add to the game", failures))
			{
				add.onClick.Invoke();
				yield return Settle(0.4f);
				yield return Shot(folder, "t54-add", failures);
				Lokr.Studio.Popover.CloseTop();
			}
			string why = page.Add(HookKinds.Panel, HookKinds.DevMenu);
			HookFiles files = HookFiles.Read(raiders.Root);
			HookEntry command = files.Entries.FirstOrDefault(e => e.Kind == HookKinds.Command);
			why = why ?? (command == null ? "no command made" : files.Change(command, n =>
			{
				n["id"] = "summon";
				n["text"] = SummonWords;
				n["description"] = "A note, then the party back to full health";
				n["changesSave"] = true;
				n["cheat"] = true;
				JSONObject note = new JSONObject();
				note["toast"] = "The swamp rises!";
				JSONObject heal = new JSONObject();
				heal["command"] = "game.healParty";
				JSONArray steps = new JSONArray();
				steps.Add(note);
				steps.Add(heal);
				n["run"] = steps;
				n["result"] = "The swamp rises and the party is healed";
			}));
			HookEntry section = files.Entries.FirstOrDefault(e => e.Kind == HookKinds.Panel);
			why = why ?? (section == null ? "no section made" : files.Change(section, n =>
			{
				n["sections"][0]["id"] = "swamp";
				n["sections"][0]["rows"][0]["command"] = "summon";
				n["sections"][0]["rows"][0]["button"] = "Summon";
			}));
			why = why ?? files.Add(files.Template(HookKinds.Key), out HookEntry _);
			Step(why == null, "the section in the developer menu, Summon the swamp and its key written" + (why != null ? ": " + why : ""), failures);
			app.Show(new HooksPage(StudioMods.Read(raiders.Root)));
			yield return Settle(1.0f);
			foreach ((string field, string name) in new[] { (HookKinds.FieldOf(HookKinds.Panel), "t54-section"), (HookKinds.FieldOf(HookKinds.Command), "t54-command"), (HookKinds.FieldOf(HookKinds.Key), "t54-key") })
			{
				ShowAtTop(Under(app, "Hook " + HookFiles.DefaultFile + " " + field + "[0]") as RectTransform, 8f);
				yield return Settle(0.4f);
				yield return Shot(folder, name, failures);
			}
			GameLink own = app.Link;
			using (CommandsGame game = new CommandsGame(StudioSettings.ModsFolder))
			{
				GameLink link = new GameLink(game.Port, 150);
				app.UseLink(link);
				link.Start();
				yield return Until(() => link.Connected, 20f);
				if (Step(link.Connected, "the stand-in game of the commands connected", failures))
				{
					HooksPage live = new HooksPage(StudioMods.Read(raiders.Root));
					app.Show(live);
					yield return Settle(0.8f);
					live.Press(live.Files.Entries.First(e => e.Kind == HookKinds.Command));
					yield return Until(() => Under(app, "Game answer")?.GetComponent<TMPro.TMP_Text>()?.text.Contains("Done in the game") == true, 20f);
					Step(Under(app, "Game answer") != null, "Press it said the game's answer on the card", failures);
					ShowAtTop(Under(app, "Hook " + HookFiles.DefaultFile + " " + HookKinds.FieldOf(HookKinds.Command) + "[0]") as RectTransform, 8f);
					yield return Settle(0.4f);
					yield return Shot(folder, "t54-press", failures);
					CommandsDialog dialog = new CommandsDialog();
					app.ShowDialog(dialog);
					yield return Until(() => dialog.Listing != null, 20f);
					if (Step(dialog.Listing != null, "the game's commands listed", failures))
					{
						dialog.Choose("game.dev/game.dev.screen|game.putQuest");
						dialog.Pick("node", "4");
						dialog.Pick("quest", "bog_ambush");
						dialog.Run();
						yield return Until(() => dialog.Said != null && dialog.Said.Contains("Done in the game"), 20f);
						Step(dialog.Said != null && dialog.Said.Contains("Done in the game"), "Put a quest on a node run from the Game panel", failures);
						yield return Settle(0.6f);
						yield return Shot(folder, "t54-commands", failures);
					}
					app.CloseDialog();
				}
				link.Stop();
				app.UseLink(own);
			}
			string written = Path.Combine(raiders.Root, HookFiles.DefaultFile.Replace('/', Path.DirectorySeparatorChar));
			if (File.Exists(written))
			{
				File.Delete(written);
			}
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>The commands tutorial's stand-in game: listens on a free port of 127.0.0.1 for the program (one connection) and answers as a moddable game of protocol 4 on the map would, on its own thread: hello, the context, commands (the developer menu's This screen, The party, The run and the map, The game, and Bog Raiders' section, with the map's nodes and quests made up for the pictures), runCommand (each its words), show, pressKey and hooks.</summary>
		private sealed class CommandsGame : IDisposable
		{
			private readonly TcpListener listener;

			private readonly string mods;

			private readonly object gate = new object();

			private TcpClient client;

			/// <summary>Listens on a free port.</summary>
			public CommandsGame(string mods)
			{
				this.mods = mods ?? "";
				listener = new TcpListener(IPAddress.Loopback, 0);
				listener.Start();
				Port = ((IPEndPoint)listener.LocalEndpoint).Port;
				new Thread(Serve) { IsBackground = true, Name = "Commands capture game" }.Start();
			}

			/// <summary>Its port.</summary>
			public int Port { get; }

			/// <summary>Stops listening and closes the connection.</summary>
			public void Dispose()
			{
				listener.Stop();
				lock (gate)
				{
					client?.Close();
				}
			}

			private void Serve()
			{
				try
				{
					TcpClient taken = listener.AcceptTcpClient();
					lock (gate)
					{
						client = taken;
					}
					NetworkStream stream = taken.GetStream();
					StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
					StreamReader lines = new StreamReader(stream, new UTF8Encoding(false));
					string line;
					while ((line = lines.ReadLine()) != null)
					{
						if (line.Trim().Length == 0)
						{
							continue;
						}
						JSONNode request = JSONNode.Parse(line);
						foreach (string said in Answer(request))
						{
							writer.Write(said + "\n");
						}
					}
				}
				catch (Exception exception) when (exception is IOException || exception is SocketException || exception is ObjectDisposedException || exception is InvalidOperationException)
				{
				}
			}

			/// <summary>The lines a request is answered with (the context first, for hello).</summary>
			private string[] Answer(JSONNode request)
			{
				JSONObject answer = new JSONObject();
				answer["type"] = request["type"].Value;
				answer["id"] = request["id"].AsInt;
				answer["ok"] = true;
				switch (request["type"].Value)
				{
					case "hello":
					{
						answer["game"] = "moddable";
						answer["protocol"] = 4;
						answer["version"] = "1.0";
						answer["contentApi"] = Ironhide.Legends.Model.Content.ContentApiVersion.Current;
						answer["modsFolder"] = mods;
						answer["port"] = Port;
						JSONObject state = new JSONObject();
						state["place"] = "map";
						state["scene"] = "krlegendsmap_roguelike";
						answer["state"] = state;
						return new[] { Context, answer.ToString() };
					}
					case "commands":
						foreach (System.Collections.Generic.KeyValuePair<string, JSONNode> field in ((JSONObject)JSONNode.Parse(Listing)).Linq)
						{
							answer[field.Key] = field.Value;
						}
						break;
					case "runCommand":
						answer["command"] = request["command"].Value;
						answer["result"] = request["command"].Value == "game.putQuest" ? request["args"]["quest"].Value + " is on node " + request["args"]["node"].Value + " now" : request["command"].Value.EndsWith(".summon", StringComparison.Ordinal) ? "The swamp rises and the party is healed" : "Done";
						answer["cheat"] = true;
						answer["cheated"] = true;
						break;
					case "show":
						answer["what"] = request["what"].Value;
						answer["rows"] = GameLink.List(new[] { SummonWords });
						break;
					case "hooks":
					{
						JSONObject hooks = new JSONObject();
						hooks["buttons"] = new JSONObject();
						hooks["widgets"] = new JSONObject();
						hooks["heroPanels"] = new JSONArray();
						hooks["tooltipLines"] = new JSONArray();
						hooks["options"] = new JSONArray();
						answer["hooks"] = hooks;
						break;
					}
				}
				return new[] { answer.ToString() };
			}

			/// <summary>The context on the map, a test profile's run.</summary>
			private const string Context = "{\"type\":\"context\",\"place\":\"map\",\"scene\":\"krlegendsmap_roguelike\",\"select\":{\"node\":\"3\",\"waiting\":true},\"run\":{\"adventure\":\"bog\",\"seed\":54,\"node\":\"3\",\"gold\":120,\"party\":[]},\"profile\":{\"kind\":\"throwaway\"}}";

			/// <summary>The commands answer's fields: the developer menu's sections with a few of the game's rows each and Bog Raiders' section, the commands, the menu's key and the sources the rows name.</summary>
			private static string Listing => "{\"place\": \"map\", \"context\": \"Map: Bog, 120 gold, 2 heroes\", \"cheated\": true, \"cheats\": [\"bog-raiders.summon\"], \"panels\": [{\"panel\": \"game.dev\", \"mod\": \"game\", \"title\": \"Developer menu\", \"sections\": ["
				+ Section("game.dev.screen", "This screen", Row("game.revealMap", "button", "Reveal the map", "Every node of the map shown, with its quest", true, "map") + "," + Row("game.putQuest", "twoPickers", "Put a quest on a node", "Any quest in place of a node's own, played when the party gets there", true, "map", "\"parameter\": \"node\", \"secondParameter\": \"quest\",") + "," + Row("game.startQuest", "picker", "Start a quest here", "Any quest, played on the node you're on", true, "map", "\"parameter\": \"quest\",") + "," + Row("game.winFight", "button", "Win the fight", "Ends the fight (in several rooms, this room) won", true, "fight")) + ","
				+ Section("game.dev.party", "The party", Row("game.healParty", "button", "Heal the party", "Every hero back to full health (in a fight, your side)", true, "fight\", \"map\", \"tavern")) + ","
				+ Section("game.dev.run", "The run and the map", Row("game.addGold", "number", "Add gold", "Gold for the run (below 0 takes it away)", true, "map\", \"tavern", "\"parameter\": \"amount\",")) + ","
				+ Section("game.dev.game", "The game", Row("game.speed", "slider", "Game speed", "How fast everything plays (1 is normal)", false, "any", "\"parameter\": \"speed\",")) + ","
				+ "{\"section\": \"bog-raiders.swamp\", \"mod\": \"bog-raiders\", \"title\": \"Bog Raiders\", \"rows\": [" + Row("bog-raiders.summon", "button", SummonWords, "A note, then the party back to full health", true, "any") + "]}]}],"
				+ " \"commands\": ["
				+ Command("game.revealMap", "Reveal the map", "Every node of the map shown, with its quest", "map", "") + ","
				+ Command("game.putQuest", "Put a quest on a node", "Any quest in place of a node's own, played when the party gets there", "map", "{\"name\": \"node\", \"kind\": \"choice\", \"text\": \"Node\", \"source\": \"nodes\"}, {\"name\": \"quest\", \"kind\": \"choice\", \"text\": \"Quest\", \"source\": \"quests\"}") + ","
				+ Command("game.startQuest", "Start a quest here", "Any quest, played on the node you're on", "map", "{\"name\": \"quest\", \"kind\": \"choice\", \"text\": \"Quest\", \"source\": \"quests\"}") + ","
				+ Command("game.winFight", "Win the fight", "Ends the fight (in several rooms, this room) won", "fight", "") + ","
				+ Command("game.healParty", "Heal the party", "Every hero back to full health (in a fight, your side)", "fight\", \"map\", \"tavern", "") + ","
				+ Command("game.addGold", "Add gold", "Gold for the run (below 0 takes it away)", "map\", \"tavern", "{\"name\": \"amount\", \"kind\": \"number\", \"text\": \"Gold\", \"default\": 100, \"min\": -100000, \"max\": 100000, \"step\": 1}") + ","
				+ Command("game.speed", "Game speed", "How fast everything plays (1 is normal)", "any", "{\"name\": \"speed\", \"kind\": \"number\", \"text\": \"Speed\", \"default\": 1, \"min\": 0.25, \"max\": 4, \"step\": 0.25}").Replace("\"cheat\": true", "\"cheat\": false").Replace("\"changesSave\": true", "\"changesSave\": false") + ","
				+ Command("bog-raiders.summon", SummonWords, "A note, then the party back to full health", "any", "")
				+ "], \"keys\": [{\"key\": \"game.devMenu\", \"mod\": \"game\", \"text\": \"Developer menu\", \"keys\": \"BackQuote\", \"default\": \"BackQuote\", \"panel\": \"game.dev\", \"where\": [\"any\"], \"here\": true}, {\"key\": \"bog-raiders.key1\", \"mod\": \"bog-raiders\", \"text\": \"" + SummonWords + "\", \"keys\": \"Ctrl+Shift+F10\", \"default\": \"Ctrl+Shift+F10\", \"command\": \"bog-raiders.summon\", \"args\": {}, \"where\": [\"any\"], \"here\": true}],"
				+ " \"sources\": {\"nodes\": [{\"value\": \"3\", \"text\": \"3 (the camp)\"}, {\"value\": \"4\", \"text\": \"4 (the bridge)\"}, {\"value\": \"5\", \"text\": \"5 (the ford)\"}], \"quests\": [{\"value\": \"bog_ambush\", \"text\": \"bog_ambush\"}, {\"value\": \"bog_tavern\", \"text\": \"bog_tavern\"}, {\"value\": \"bog_shrine\", \"text\": \"bog_shrine\"}]}}";

			private static string Section(string id, string title, string rows)
			{
				return "{\"section\": \"" + id + "\", \"mod\": \"game\", \"title\": \"" + title + "\", \"rows\": [" + rows + "]}";
			}

			private static string Row(string command, string control, string text, string description, bool save, string where, string more = "")
			{
				bool here = where.Contains("map") || where == "any";
				return "{\"row\": \"" + command + "\", \"command\": \"" + command + "\", \"control\": \"" + control + "\", \"text\": \"" + text + "\", \"description\": \"" + description + "\", \"changesSave\": " + (save ? "true" : "false") + ", \"where\": [\"" + where + "\"], \"here\": " + (here ? "true" : "false") + ", " + more + " \"args\": {}}";
			}

			private static string Command(string id, string text, string description, string where, string parameters)
			{
				bool here = where.Contains("map") || where == "any";
				return "{\"command\": \"" + id + "\", \"mod\": \"" + (id.StartsWith("game.", StringComparison.Ordinal) ? "game" : "bog-raiders") + "\", \"text\": \"" + text + "\", \"description\": \"" + description + "\", \"where\": [\"" + where + "\"], \"here\": " + (here ? "true" : "false") + ", \"changesSave\": true, \"cheat\": true, \"parameters\": [" + parameters + "]}";
			}
		}
	}
}
