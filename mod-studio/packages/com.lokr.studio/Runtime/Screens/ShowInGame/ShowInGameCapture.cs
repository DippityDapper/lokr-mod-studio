using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Ironhide.IronJSON;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Show in game's and Try in game's pictures in the program's capture (-capture DIR, after the other screens), linked to a stand-in game on a free port of this computer (CaptureGame: it answers hello and every request, ok or with the reason code it is given, a quick test fight's start sent before its answer and an aim's chance to hit, as the game does, and sends the places the steps ask for; never the user's game): the workbench's Show in game with no game, at the title, on the atlas and its answer, Close it and show while the atlas's unlock reveal waits for a click, on the map with the hero not in the party, Swap into this fight and its refusal; the ability screen's Try in game at the title and its answer, aiming on the player's turn in a fight, Cast and its refusal, and with no game. Each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class ShowInGameCapture
	{
		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 20f;

		/// <summary>A fight on Gerald's turn (runtime id 1) against a fallen orc warrior (2) and a standing one (3), as the link's context event tells it.</summary>
		public const string GeraldsTurn = "{\"place\":\"fight\",\"select\":{\"turn\":{\"unit\":1},\"input\":true},\"fight\":{\"testFight\":true,\"fighting\":true,\"round\":2,\"units\":[{\"unit\":1,\"def\":\"" + AbilityCaster.Gerald + "\",\"side\":\"player\",\"control\":\"player\",\"health\":12},{\"unit\":2,\"def\":\"OrcWarrior\",\"side\":\"enemy\",\"control\":\"ai\",\"health\":0,\"dead\":true},{\"unit\":3,\"def\":\"OrcWarrior\",\"side\":\"enemy\",\"control\":\"ai\",\"health\":9}]}}";

		/// <summary>The atlas with its unlock reveal waiting for a click on a throwaway test profile, as the game's context event tells it.</summary>
		public const string UnlockWaiting = "{\"type\":\"context\",\"place\":\"atlas\",\"scene\":\"atlas\",\"layers\":[{\"kind\":\"window\",\"class\":\"UIUnlockReward\",\"unlocks\":true,\"waitsForClick\":true,\"adventures\":[\"forest\"]}],\"profile\":{\"kind\":\"throwaway\"}}";

		/// <summary>Shows and pictures the steps in a mod of their own in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "show-in-game", "Show in game");
			GameLink before = app.Link;
			CaptureGame game = new CaptureGame(modsFolder);
			GameLink link = new GameLink(game.Port, 150);
			app.Link = link;
			StudioText.Use(StudioText.Current.Code);
			WorkbenchSession blade = WorkbenchSession.New(mod.Root, TutorialCapture.BladeName, CharacterKind.Hero, ContentCharacterSource.Game);
			string saved = blade.Save();
			Step(saved == null, "Proto Blade saved, as Show in game needs" + (saved != null ? ": " + saved : ""), failures);
			string bladeId = blade.Draft.Id;
			app.Show(new WorkbenchPage(blade));
			yield return Settle(1.2f);
			ShowInGameButton show = app.GetComponentInChildren<ShowInGameButton>();
			Step(show != null && !show.Button.interactable, "Show in game is off with no game", failures);
			yield return Shot(folder, "s01-show-no-game", failures);
			link.Start();
			yield return Until(() => link.Connected && link.State.Place == GameState.Title);
			Step(link.Connected, "linked to the stand-in game", failures);
			show = app.GetComponentInChildren<ShowInGameButton>();
			yield return Shot(folder, "s02-show-title", failures);
			yield return Place(game, link, "{\"type\":\"state\",\"place\":\"atlas\",\"scene\":\"atlas\"}", GameState.Atlas);
			Step(show.Button.interactable, "Show in game works on the atlas", failures);
			yield return Shot(folder, "s03-show-atlas", failures);
			show.Click();
			yield return Until(() => show.Button.interactable);
			yield return Shot(folder, "s04-show-shown", failures);
			yield return Settle(ShowInGameButton.HoldSeconds + 0.3f);
			yield return Place(game, link, "{\"type\":\"state\",\"place\":\"map\",\"scene\":\"krlegendsmap_roguelike\",\"adventure\":\"forest\",\"waiting\":true,\"party\":[\"" + AbilityCaster.Gerald + "\"]}", GameState.Map);
			Step(!show.Button.interactable, "Show in game is off on the map without the hero in the party", failures);
			yield return Shot(folder, "s05-show-map-not-in-party", failures);
			yield return Place(game, link, "{\"type\":\"state\",\"place\":\"fight\",\"scene\":\"krlegendsfightgameplay02\",\"encounter\":\"combat_caveWolves\",\"room\":1,\"rooms\":1,\"fighting\":true,\"round\":1,\"result\":\"none\",\"testFight\":true,\"party\":[\"" + AbilityCaster.Gerald + "\"]}", GameState.Fight);
			Step(show.Offer.Kind == ShowOfferKind.SwapIn, "Swap into this fight offered", failures);
			yield return Shot(folder, "s06-show-swap", failures);
			game.Refuse = "unknown";
			show.Click();
			yield return Until(() => show.Button.interactable);
			yield return Shot(folder, "s07-show-swap-refused", failures);
			blade.Forget();
			yield return Place(game, link, "{\"type\":\"state\",\"place\":\"title\",\"scene\":\"mainscreen\"}", GameState.Title);
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => { });
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog);
			app.CloseDialog();
			screen.Editor.SetName("Ember Cut");
			app.Show(screen);
			yield return Settle(1f);
			ShowInGameButton tryIt = app.GetComponentInChildren<ShowInGameButton>();
			Step(tryIt != null && tryIt.Offer.Kind == ShowOfferKind.QuickFight, "Try in game offers a quick test fight at the title", failures);
			yield return Shot(folder, "s08-try-title", failures);
			tryIt.Click();
			yield return Until(() => tryIt.Button.interactable);
			yield return Shot(folder, "s09-try-started", failures);
			yield return Settle(ShowInGameButton.HoldSeconds + 0.3f);
			tryIt.Context = () => ShowContext.Parse(JSONNode.Parse(GeraldsTurn.Replace("\"turn\":{\"unit\":1}", "\"turn\":{\"unit\":3}")));
			tryIt.Refresh();
			Step(!tryIt.Button.interactable && tryIt.Hint != null, "Try in game waits for Gerald's turn, saying whose turn it is", failures);
			yield return Shot(folder, "s09b-try-waiting-turn", failures);
			string encounterBefore = TryInGameFight.Encounter;
			TryInGameFight.Encounter = "combat_swampInvaders";
			tryIt.ToggleHurt();
			yield return Settle(0.2f);
			yield return Shot(folder, "s09c-try-fight-row", failures);
			app.ShowDialog(new TryInGameFightDialog(null));
			yield return Settle(0.3f);
			yield return Shot(folder, "s09d-try-fight-dialog", failures);
			app.CloseDialog();
			TryInGameFight.Encounter = encounterBefore;
			tryIt.ToggleHurt();
			tryIt.Context = () => ShowContext.Parse(JSONNode.Parse(GeraldsTurn));
			yield return Place(game, link, "{\"type\":\"state\",\"place\":\"fight\",\"scene\":\"krlegendsfightgameplay02\",\"encounter\":\"combat_caveWolves\",\"room\":1,\"rooms\":1,\"fighting\":true,\"round\":2,\"result\":\"none\",\"testFight\":true,\"party\":[\"" + AbilityCaster.Gerald + "\"]}", GameState.Fight);
			tryIt.Refresh();
			Step(tryIt.Offer.Kind == ShowOfferKind.Aim, "Try in game aims on Gerald's turn", failures);
			yield return Shot(folder, "s10-try-aim", failures);
			tryIt.Click();
			yield return Until(() => tryIt.Button.interactable);
			Step(tryIt.Offer.Kind == ShowOfferKind.Cast, "Cast offered once aimed", failures);
			yield return Shot(folder, "s11-try-cast", failures);
			game.Refuse = "cantReach";
			tryIt.Click();
			yield return Until(() => tryIt.Button.interactable);
			yield return Shot(folder, "s12-try-cast-refused", failures);
			link.Stop();
			app.LinkBar?.Refresh();
			tryIt.Refresh();
			yield return Shot(folder, "s13-try-no-game", failures);
			game.Dispose();
			yield return CloseItAndShow(app, folder, modsFolder, mod, bladeId, failures);
			app.Link = before;
			StudioText.Use(StudioText.Current.Code);
		}

		/// <summary>Close it and show, pictured on a link of its own (a stand-in game whose context event says the atlas's unlock reveal waits for a click, so the Game button says so too, as the game's would), with Proto Blade (saved: the status line's saved state short, so the line saying what it does fits whole) opened again.</summary>
		private static IEnumerator CloseItAndShow(StudioApp app, string folder, string modsFolder, StudioMod mod, string bladeId, Action<int> failures)
		{
			CaptureGame game = new CaptureGame(modsFolder);
			GameLink link = new GameLink(game.Port, 150);
			app.Link = link;
			StudioText.Use(StudioText.Current.Code);
			WorkbenchSession blade = WorkbenchSession.Of(mod.Root, bladeId, ContentCharacterSource.Game);
			if (blade == null)
			{
				Step(false, "Proto Blade opened again for Close it and show", failures);
				game.Dispose();
				yield break;
			}
			app.Show(new WorkbenchPage(blade));
			yield return Settle(1.2f);
			link.Start();
			yield return Until(() => link.Connected && link.State.Place == GameState.Title);
			game.Send(UnlockWaiting);
			yield return Until(() => link.Context.Waiting != null);
			ShowInGameButton show = app.GetComponentInChildren<ShowInGameButton>();
			show?.Refresh();
			app.LinkBar?.Refresh();
			yield return Settle(0.5f);
			Step(show != null && show.Offer.CloseFirst && show.Button.interactable, "Close it and show offered while the atlas's unlock reveal waits for a click", failures);
			Step(GameWords.Button(link, false, null, null).Contains(StudioText.Plural("game.wait.unlock", 1)), "the Game button says the unlock waits for a click: " + GameWords.Button(link, false, null, null), failures);
			yield return Shot(folder, "s04b-show-close-it", failures);
			blade.Forget();
			link.Stop();
			game.Dispose();
		}

		/// <summary>Has the stand-in game send a state event and waits for the link to take its place.</summary>
		private static IEnumerator Place(CaptureGame game, GameLink link, string state, string place)
		{
			game.Send(state);
			yield return Until(() => link.State.Place == place);
			yield return null;
		}

		private static void Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
		}

		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		private static IEnumerator Until(Func<bool> condition)
		{
			float until = Time.realtimeSinceStartup + StepSeconds;
			while (!condition() && Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		/// <summary>A stand-in game for the pictures, on a free port of 127.0.0.1: it takes one connection, answers hello (the moddable game at its title, reading a mods folder) and every other request ok (a swap naming Gerald as the one swapped out), or refused with the code in Refuse once; Send writes a line to the program.</summary>
		private sealed class CaptureGame : IDisposable
		{
			private readonly TcpListener listener;

			private readonly string modsFolder;

			private readonly object gate = new object();

			private TcpClient client;

			private StreamWriter writer;

			private string refuse;

			/// <summary>Listens on a free port.</summary>
			public CaptureGame(string modsFolder)
			{
				this.modsFolder = modsFolder;
				listener = new TcpListener(IPAddress.Loopback, 0);
				listener.Start();
				Port = ((IPEndPoint)listener.LocalEndpoint).Port;
				new Thread(Serve) { IsBackground = true, Name = "Capture game" }.Start();
			}

			/// <summary>The state a quick test fight starting sends before its answer, as the game's does.</summary>
			public const string StartedFight = "{\"type\":\"state\",\"place\":\"fight\",\"scene\":\"krlegendsfightgameplay02\",\"encounter\":\"combat_caveWolves\",\"room\":1,\"rooms\":1,\"fighting\":false,\"result\":\"none\",\"testFight\":true,\"party\":[\"" + AbilityCaster.Gerald + "\"]}";

			/// <summary>The port it listens on.</summary>
			public int Port { get; }

			/// <summary>The reason code the next request (hello aside) is refused with, then forgotten.</summary>
			public string Refuse
			{
				set => Interlocked.Exchange(ref refuse, value);
			}

			/// <summary>Writes a line to the program.</summary>
			public void Send(string line)
			{
				lock (gate)
				{
					writer?.WriteLine(line);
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

			/// <summary>Takes the program's connection and answers its requests until it goes.</summary>
			private void Serve()
			{
				try
				{
					TcpClient taken = listener.AcceptTcpClient();
					NetworkStream stream = taken.GetStream();
					StreamReader reader = new StreamReader(stream, new UTF8Encoding(false));
					lock (gate)
					{
						client = taken;
						writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
					}
					string line;
					while ((line = reader.ReadLine()) != null)
					{
						JSONNode request = JSONNode.Parse(line);
						JSONObject answer = new JSONObject();
						answer["type"] = request["type"].Value;
						answer["id"] = request["id"].AsInt;
						string why = request["type"].Value == "hello" ? null : Interlocked.Exchange(ref refuse, null);
						answer["ok"] = why == null;
						if (why != null)
						{
							answer["why"] = why;
						}
						if (request["type"].Value == "hello")
						{
							answer["game"] = "moddable";
							answer["version"] = Application.version;
							answer["modsFolder"] = modsFolder;
							JSONObject state = new JSONObject();
							state["place"] = GameState.Title;
							state["scene"] = "mainscreen";
							answer["state"] = state;
						}
						if (request["type"].Value == "swap")
						{
							answer["out"] = AbilityCaster.Gerald;
						}
						if (request["type"].Value == "aim" && why == null)
						{
							answer["chance"] = 0.75;
						}
						if (request["type"].Value == "playtest" && why == null)
						{
							Send(StartedFight);
						}
						Send(answer.ToString());
					}
				}
				catch (Exception exception) when (exception is IOException || exception is SocketException || exception is ObjectDisposedException || exception is InvalidOperationException)
				{
				}
			}
		}
	}
}
