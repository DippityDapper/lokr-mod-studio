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
	/// <summary>The test controls' steps in the program's pictures of itself (StudioCapture), against a stand-in game of their own (RunSetupCaptureGame, answering as the protocol says, the base game's adventures, items and heroes for the pickers): the profiles on the player's own profile, Go to off there, the fresh throwaway's confirm; Run on a saved test profile with no run going on (its amounts greyed); then on a saved test profile with a run on a map: the profiles, a delete's confirm, a copy and one from the player's own save, Go to's adventure and map node, and each of Run's sections; the Game panel's More, where they are opened; a test fight's notice and the profiles leaving it first. Each a picture, a step that fails logged STUDIO_CAPTURE_FAILED; the program's own link put back after.</summary>
	public static class RunSetupCapture
	{
		/// <summary>Shows and pictures the steps; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, Action<int> failures)
		{
			GameLink own = app.Link;
			RunSetupCaptureGame game = new RunSetupCaptureGame();
			GameLink link = new GameLink(game.Port, 150);
			app.Link = link;
			StudioText.Use(StudioText.Current.Code);
			link.Start();
			float deadline = Time.realtimeSinceStartup + 20f;
			while (!link.Connected && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			if (!Step(link.Connected, "the stand-in game connected", failures))
			{
				Restore(app, own, link, game);
				yield break;
			}
			RunChoices choices = null;
			try
			{
				choices = RunChoices.For(StudioSettings.ModsFolder);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			Step(choices != null && choices.Adventures.Count > 0 && choices.Items.Count > 0 && choices.Heroes.Count > 0, "the game's adventures, items and heroes for the pickers", failures);
			choices = choices ?? new RunChoices();
			game.Own(choices);
			yield return Settle();
			ProfilesDialog.Open(app);
			yield return Settle();
			yield return StudioCapture.Shot(folder, "r01-profiles-own", ok => failures(ok ? 0 : 1));
			app.ShowDialog(new GoToDialog(GoToDialog.AdventureSection, choices));
			yield return StudioCapture.Shot(folder, "r02-goto-own-profile", ok => failures(ok ? 0 : 1));
			ProfilesDialog profiles = new ProfilesDialog();
			app.ShowDialog(profiles);
			yield return Settle();
			profiles.UseFresh(false);
			Step(app.Dialog is ConfirmDialog, "a fresh throwaway asks first", failures);
			yield return StudioCapture.Shot(folder, "r03-throwaway-confirm", ok => failures(ok ? 0 : 1));
			game.NoRun(choices);
			yield return Settle();
			app.ShowDialog(new RunDialog(RunDialog.AmountsSection, choices));
			yield return Settle();
			Step(link.RunSetup.NoRun && app.DialogLayer.GetComponentsInChildren<TMPro.TMP_InputField>().All(f => !f.interactable), "no run on the test profile: the run's amounts greyed", failures);
			yield return StudioCapture.Shot(folder, "r03b-run-no-run", ok => failures(ok ? 0 : 1));
			game.OnSaved(choices);
			yield return Settle();
			Step(link.RunSetup.Profile.IsSaved(RunSetupCaptureGame.Saved), "the saved test profile in use", failures);
			ProfilesDialog.Open(app);
			yield return Settle();
			yield return StudioCapture.Shot(folder, "r04-profiles-saved", ok => failures(ok ? 0 : 1));
			profiles = (ProfilesDialog)app.Dialog;
			profiles.Delete(RunSetupCaptureGame.Other, false);
			yield return StudioCapture.Shot(folder, "r05-delete-confirm", ok => failures(ok ? 0 : 1));
			app.ShowDialog(new ProfileCopyDialog(RunSetupCaptureGame.Saved, new[] { RunSetupCaptureGame.Saved, RunSetupCaptureGame.Other }));
			yield return StudioCapture.Shot(folder, "r06-copy", ok => failures(ok ? 0 : 1));
			app.ShowDialog(new ProfileCopyDialog(ProfileKinds.Game, new[] { RunSetupCaptureGame.Saved, RunSetupCaptureGame.Other }));
			yield return StudioCapture.Shot(folder, "r06b-copy-own-save", ok => failures(ok ? 0 : 1));
			GoToDialog adventure = new GoToDialog(GoToDialog.AdventureSection, choices);
			app.ShowDialog(adventure);
			adventure.PickAdventure(choices.Adventures.Select(a => a.Id).FirstOrDefault(a => a == "forest") ?? choices.Adventures.First().Id);
			yield return StudioCapture.Shot(folder, "r07-goto-adventure", ok => failures(ok ? 0 : 1));
			app.ShowDialog(new GoToDialog(GoToDialog.NodeSection, choices));
			yield return StudioCapture.Shot(folder, "r08-goto-node", ok => failures(ok ? 0 : 1));
			string[] sections = { RunDialog.AmountsSection, RunDialog.ItemsSection, RunDialog.HeroesSection, RunDialog.PartySection, RunDialog.UnlocksSection, RunDialog.SnapshotsSection };
			int shot = 9;
			foreach (string section in sections)
			{
				RunDialog run = new RunDialog(section, choices);
				app.ShowDialog(run);
				if (section == RunDialog.AmountsSection)
				{
					run.TypeAmount(RunChanges.SetGold, "500");
					run.SetAmount(RunChanges.SetGold);
				}
				yield return Settle();
				yield return StudioCapture.Shot(folder, "r" + shot.ToString("00") + "-run-" + section, ok => failures(ok ? 0 : 1));
				shot++;
			}
			game.Cutscene(true);
			yield return Settle();
			app.ShowDialog(new RunDialog(RunDialog.CutscenesSection, choices));
			yield return StudioCapture.Shot(folder, "r15-run-cutscenes", ok => failures(ok ? 0 : 1));
			game.Cutscene(false);
			game.WritePicture();
			RunDialog picture = new RunDialog(RunDialog.ScreenshotSection, choices);
			app.ShowDialog(picture);
			picture.TakeScreenshot();
			deadline = Time.realtimeSinceStartup + 10f;
			while (!picture.Answer.Contains(".png") && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			Step(picture.Answer.Contains(".png"), "the screenshot's file said", failures);
			yield return StudioCapture.Shot(folder, "r16-run-screenshot", ok => failures(ok ? 0 : 1));
			app.CloseDialog();
			StudioMod mod = StudioMods.In(StudioSettings.ModsFolder).FirstOrDefault();
			if (mod != null)
			{
				app.Show(new ModPage(StudioMods.Read(mod.Root)));
				GamePanel panel = GamePanel.Of(app);
				panel.Open();
				ThemedButton more = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "More");
				if (more != null && more.label.text == StudioText.Get("game.more.open"))
				{
					more.onClick.Invoke();
				}
				yield return null;
				yield return StudioCapture.Shot(folder, "r17-game-panel-more", ok => failures(ok ? 0 : 1));
				panel.Close();
			}
			game.TestFight(choices);
			deadline = Time.realtimeSinceStartup + 10f;
			while (!link.InTestFight && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			Step(link.InTestFight, "a test fight on the saved test profile", failures);
			ProfilesDialog.Open(app);
			yield return Settle();
			yield return StudioCapture.Shot(folder, "r18-profiles-test-fight", ok => failures(ok ? 0 : 1));
			app.ShowDialog(new RunDialog(RunDialog.AmountsSection, choices));
			yield return Settle();
			yield return StudioCapture.Shot(folder, "r19-run-test-fight", ok => failures(ok ? 0 : 1));
			app.CloseDialog();
			Restore(app, own, link, game);
			yield return Settle();
		}

		/// <summary>The program's own link back in the bar, the stand-in game and its link stopped.</summary>
		private static void Restore(StudioApp app, GameLink own, GameLink link, RunSetupCaptureGame game)
		{
			app.CloseDialog();
			link.Stop();
			game.Dispose();
			app.Link = own;
			StudioText.Use(StudioText.Current.Code);
		}

		/// <summary>Lets the link's answers and events come in for a moment.</summary>
		private static IEnumerator Settle()
		{
			float until = Time.realtimeSinceStartup + 0.6f;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		/// <summary>Logs a step done, or failed (counted); whether it was done.</summary>
		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}
	}

	/// <summary>A stand-in game for the capture's test controls: it listens on 127.0.0.1 at a free port, answers hello (at the title), profile (two saved test profiles and a throwaway, the one in use as set), snapshot list, run (saved false, as when a window is open), screenshot (a small picture it writes) and every other request with ok, and sends the context of the profile in use (on a saved one, a run on the forest's map with gold, items and a party of the base game's heroes).</summary>
	public sealed class RunSetupCaptureGame : IDisposable
	{
		/// <summary>The saved test profile the capture switches to.</summary>
		public const string Saved = "boss tests";

		/// <summary>Another saved test profile.</summary>
		public const string Other = "forest run";

		private readonly TcpListener listener;

		private readonly object gate = new object();

		private TcpClient client;

		private string profile = ProfileKinds.Game;

		private JSONObject context;

		private string picture;

		/// <summary>Listens on a free port.</summary>
		public RunSetupCaptureGame()
		{
			listener = new TcpListener(IPAddress.Loopback, 0);
			listener.Start();
			Port = ((IPEndPoint)listener.LocalEndpoint).Port;
			new Thread(Accept) { IsBackground = true, Name = "Capture game" }.Start();
		}

		/// <summary>The port it listens on.</summary>
		public int Port { get; }

		/// <summary>On the player's own profile at the title: its context sent.</summary>
		public void Own(RunChoices choices)
		{
			JSONObject made = Context("title", ProfileKinds.Game, null, choices);
			lock (gate)
			{
				profile = ProfileKinds.Game;
				context = made;
			}
			SendLine(made.ToString());
		}

		/// <summary>On the saved test profile Saved at the title, no run going on: its context sent.</summary>
		public void NoRun(RunChoices choices)
		{
			JSONObject made = Context("title", ProfileKinds.Saved, Saved, choices);
			lock (gate)
			{
				profile = ProfileKinds.Saved;
				context = made;
			}
			SendLine(made.ToString());
		}

		/// <summary>On the saved test profile Saved, a run on the map waiting for the player: its state and context sent.</summary>
		public void OnSaved(RunChoices choices)
		{
			JSONObject made = Context("map", ProfileKinds.Saved, Saved, choices);
			JSONObject run = new JSONObject();
			run["adventure"] = choices.Adventures.Select(a => a.Id).FirstOrDefault(a => a == "forest") ?? choices.Adventures.FirstOrDefault()?.Id ?? "forest";
			run["seed"] = 48213;
			run["node"] = "woods2";
			run["ways"] = GameLink.List(new[] { "woods3", "woods4", "woods12" });
			run["gold"] = 120;
			run["gems"] = 4;
			run["food"] = 6;
			run["fame"] = 30;
			run["difficulty"] = "normal";
			JSONArray party = new JSONArray();
			int level = 1;
			foreach (PickerItem hero in choices.Heroes.Take(3))
			{
				JSONObject member = new JSONObject();
				member["hero"] = hero.Id;
				member["level"] = level;
				member["xp"] = 150 * level;
				party.Add(member);
				level = Math.Min(3, level + 1);
			}
			run["party"] = party;
			run["items"] = GameLink.List(choices.Items.Take(2).Select(i => i.Id).Concat(choices.Items.Take(1).Select(i => i.Id)));
			made["run"] = run;
			JSONObject select = new JSONObject();
			select["node"] = "woods2";
			select["ways"] = GameLink.List(new[] { "woods3", "woods4", "woods12" });
			made["select"] = select;
			lock (gate)
			{
				profile = ProfileKinds.Saved;
				context = made;
			}
			SendLine("{\"type\":\"state\",\"place\":\"map\",\"scene\":\"krlegendsmap_roguelike\",\"adventure\":\"" + run["adventure"].Value + "\",\"node\":\"woods2\",\"waiting\":true}");
			SendLine(made.ToString());
		}

		/// <summary>A test fight on the saved test profile Saved, won and over (its result shown): its state and context sent.</summary>
		public void TestFight(RunChoices choices)
		{
			JSONObject made = Context("fight", ProfileKinds.Saved, Saved, choices);
			made["fight"] = JSONNode.Parse("{\"encounter\":\"combat_caveWolves\",\"room\":1,\"rooms\":1,\"round\":3,\"testFight\":true,\"result\":\"victory\",\"units\":[]}");
			lock (gate)
			{
				profile = ProfileKinds.Saved;
				context = made;
			}
			SendLine("{\"type\":\"state\",\"place\":\"fight\",\"scene\":\"krlegendsfightgameplay02\",\"encounter\":\"combat_caveWolves\",\"room\":1,\"rooms\":1,\"fighting\":true,\"round\":3,\"result\":\"victory\",\"testFight\":true}");
			SendLine(made.ToString());
		}

		/// <summary>A cutscene playing on the map (or none): the context sent again.</summary>
		public void Cutscene(bool on)
		{
			JSONObject made;
			lock (gate)
			{
				made = (JSONObject)JSONNode.Parse(context.ToString());
			}
			JSONArray layers = new JSONArray();
			if (on)
			{
				JSONObject layer = new JSONObject();
				layer["kind"] = "cinematic";
				layer["class"] = "CinematicManagerComponent";
				layer["name"] = "forest_intro";
				layer["skippable"] = true;
				layers.Add(layer);
			}
			made["layers"] = layers;
			lock (gate)
			{
				context = made;
			}
			SendLine(made.ToString());
		}

		/// <summary>Stops listening, closes the connection and deletes the picture it wrote.</summary>
		public void Dispose()
		{
			listener.Stop();
			lock (gate)
			{
				client?.Close();
				client = null;
			}
			if (picture != null && File.Exists(picture))
			{
				File.Delete(picture);
			}
		}

		/// <summary>A context at a place on a profile, its roster the choices' heroes (the first five unlocked).</summary>
		private static JSONObject Context(string place, string kind, string name, RunChoices choices)
		{
			JSONObject made = new JSONObject();
			made["type"] = "context";
			made["place"] = place;
			made["scene"] = place == "map" ? "krlegendsmap_roguelike" : "mainscreen";
			JSONObject said = new JSONObject();
			said["kind"] = kind;
			if (name != null)
			{
				said["name"] = name;
			}
			JSONArray roster = new JSONArray();
			int index = 0;
			foreach (PickerItem hero in choices.Heroes)
			{
				JSONObject entry = new JSONObject();
				entry["hero"] = hero.Id;
				entry["unlocked"] = index < 5;
				entry["level"] = index < 5 ? 2 : 1;
				roster.Add(entry);
				index++;
			}
			said["roster"] = roster;
			made["profile"] = said;
			made["layers"] = new JSONArray();
			return made;
		}

		/// <summary>The answer to a request.</summary>
		private JSONObject Answer(JSONNode request)
		{
			JSONObject answer = new JSONObject();
			answer["type"] = request["type"].Value;
			answer["id"] = request["id"].AsInt;
			answer["ok"] = true;
			switch (request["type"].Value)
			{
				case "hello":
					answer["game"] = "moddable";
					answer["version"] = Application.version;
					answer["contentApi"] = Ironhide.Legends.Model.Content.ContentApiVersion.Current;
					answer["modsFolder"] = StudioSettings.ModsFolder ?? "";
					answer["port"] = Port;
					JSONObject state = new JSONObject();
					state["place"] = "title";
					state["scene"] = "mainscreen";
					answer["state"] = state;
					break;
				case "profile":
					JSONArray profiles = new JSONArray();
					foreach ((string name, string kind, string used) in new[] { ("throwaway", ProfileKinds.Throwaway, "2026-12-23 21:40"), (Saved, ProfileKinds.Saved, "2026-12-23 22:05"), (Other, ProfileKinds.Saved, "2026-12-22 18:12") })
					{
						JSONObject entry = new JSONObject();
						entry["name"] = name;
						entry["kind"] = kind;
						entry["lastUsed"] = used;
						profiles.Add(entry);
					}
					answer["profiles"] = profiles;
					JSONObject active = new JSONObject();
					lock (gate)
					{
						active["kind"] = profile;
						if (profile == ProfileKinds.Saved)
						{
							active["name"] = Saved;
						}
					}
					answer["active"] = active;
					break;
				case "snapshot":
					if (request["do"].Value == "list")
					{
						JSONArray snapshots = new JSONArray();
						foreach ((string name, string taken) in new[] { ("before the boss", "2026-12-23 22:10"), ("full party", "2026-12-23 21:58") })
						{
							JSONObject entry = new JSONObject();
							entry["name"] = name;
							entry["taken"] = taken;
							snapshots.Add(entry);
						}
						answer["snapshots"] = snapshots;
					}
					break;
				case "run":
					answer["saved"] = false;
					lock (gate)
					{
						if (context != null && context["run"].IsObject)
						{
							JSONObject run = (JSONObject)JSONNode.Parse(context["run"].ToString());
							string amount = request["do"].Value.StartsWith("set", StringComparison.Ordinal) ? request["do"].Value.Substring(3).ToLowerInvariant() : null;
							if (amount != null && run.HasKey(amount))
							{
								run[amount] = request["value"].AsInt;
							}
							answer["run"] = run;
						}
					}
					break;
				case "screenshot":
					lock (gate)
					{
						answer["file"] = picture ?? "";
					}
					break;
			}
			return answer;
		}

		/// <summary>Takes connections until the listener stops, each replacing the one before.</summary>
		private void Accept()
		{
			while (true)
			{
				TcpClient next;
				try
				{
					next = listener.AcceptTcpClient();
				}
				catch (Exception exception) when (exception is SocketException || exception is ObjectDisposedException || exception is InvalidOperationException)
				{
					return;
				}
				next.NoDelay = true;
				lock (gate)
				{
					client?.Close();
					client = next;
				}
				new Thread(() => Read(next)) { IsBackground = true, Name = "Capture game reader" }.Start();
			}
		}

		/// <summary>Reads a program's requests and answers each, sending the context after hello.</summary>
		private void Read(TcpClient from)
		{
			try
			{
				StreamReader lines = new StreamReader(from.GetStream(), new UTF8Encoding(false));
				string line;
				while ((line = lines.ReadLine()) != null)
				{
					if (line.Trim().Length == 0)
					{
						continue;
					}
					JSONNode request = JSONNode.Parse(line);
					SendLine(Answer(request).ToString());
					if (request["type"].Value == "hello")
					{
						JSONObject now;
						lock (gate)
						{
							now = context;
						}
						if (now != null)
						{
							SendLine(now.ToString());
						}
					}
				}
			}
			catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException || exception is SocketException || exception is InvalidOperationException)
			{
			}
		}

		/// <summary>Sends a line to the program connected, if any.</summary>
		private void SendLine(string line)
		{
			lock (gate)
			{
				if (client == null)
				{
					return;
				}
				try
				{
					byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
					client.GetStream().Write(bytes, 0, bytes.Length);
				}
				catch (Exception exception) when (exception is IOException || exception is ObjectDisposedException || exception is InvalidOperationException)
				{
				}
			}
		}

		/// <summary>Writes the picture a screenshot answers with: a small gradient, in the temporary folder.</summary>
		public void WritePicture()
		{
			Texture2D image = new Texture2D(320, 180, TextureFormat.RGB24, false);
			Color top = StudioTheme.Current.ColorOf("background");
			Color bottom = StudioTheme.Current.ColorOf("shade");
			for (int y = 0; y < image.height; y++)
			{
				Color row = Color.Lerp(bottom, top, y / (float)image.height);
				for (int x = 0; x < image.width; x++)
				{
					image.SetPixel(x, y, row);
				}
			}
			image.Apply();
			string path = Path.Combine(Path.GetTempPath(), "lokr-studio-capture-screenshot-" + Guid.NewGuid().ToString("N") + ".png");
			File.WriteAllBytes(path, image.EncodeToPNG());
			UnityEngine.Object.Destroy(image);
			lock (gate)
			{
				picture = path;
			}
		}
	}
}
