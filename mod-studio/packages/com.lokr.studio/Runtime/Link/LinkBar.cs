using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Services.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The game link's status, in the language in use, on its own strip under the window's bar (so a long status or a longer translation has the window's width): the Game button (a dot in the theme's ok colour while a game is connected, "Game", where the game is with context in a few words, GameWords.Button, and an arrow; clicking it drops the Game panel, GamePanel), beside it while the game waits for the player's click Click through (or Choose a reply for a book), after it an answer said for a moment and a warning when the game reads another mods folder than the program's; and in the bar, while a game is connected Reload (the game reads every mod again; its answer shown for a moment), and while none runs, Start the game (one of the two at a time, so the bar has room for longer translations) (the moddable game found on this machine, started in developer mode reading the program's mods folder).</summary>
	public sealed class LinkBar : MonoBehaviour
	{
		/// <summary>The width the words keep when the strip is short of room (longer ones end in "…"; the panel says it all), in canvas units.</summary>
		public const float KeptWordsWidth = 420f;

		/// <summary>The width an answer said keeps when the strip is short of room (the words give way to it first), in canvas units.</summary>
		public const float KeptSaidWidth = 640f;

		/// <summary>The strip's height, in canvas units.</summary>
		public const float StripHeight = 40f;

		/// <summary>How long an answer (Say) shows in place of the words, in seconds.</summary>
		public const float SaySeconds = 5f;

		/// <summary>How long the bar says the game is starting after Start the game, unless it connects first, in seconds.</summary>
		public const float StartingSeconds = 30f;

		/// <summary>The words' text size.</summary>
		public const float WordsSize = 20f;

		/// <summary>The text size of the answer said and the warning.</summary>
		public const float WarningSize = 18f;

		/// <summary>The bar's buttons' height, in canvas units.</summary>
		public const float ButtonHeight = 52f;

		/// <summary>The Game button's height, in canvas units.</summary>
		public const float GameButtonHeight = 34f;

		private GameLink link;

		private StudioApp app;

		private ThemedButton gameButton;

		private ThemedButton clickThrough;

		private bool clicking;

		private ThemedButton leave;

		private bool leaving;

		private LayoutElement noteSize;

		private Image arrow;

		private Image dot;

		private TextMeshProUGUI words;

		private LayoutElement wordsSize;

		private TextMeshProUGUI warning;

		private ThemedButton reload;

		private ThemedButton start;

		private string said;

		private TextMeshProUGUI note;

		private bool saidProblem;

		private float sayUntil;

		private bool reloading;

		private float startingUntil;

		private string game;

		private string endedEncounter;

		private string endedResult;

		/// <summary>The words shown now.</summary>
		public string Shown => words == null ? "" : words.text;

		/// <summary>The answer said under the words now, or "" when none is.</summary>
		public string Said => note == null || !note.gameObject.activeSelf ? "" : note.text;

		/// <summary>Whether the warning shows (the game reads another mods folder, or is older than the mod open needs).</summary>
		public bool Warns => warning != null && warning.gameObject.activeSelf;

		/// <summary>The game folder Start the game starts, or null when none was found.</summary>
		public string GameToStartFolder => game;

		/// <summary>Whether the bar says the game is starting (Start the game was clicked and it hasn't connected yet).</summary>
		public bool Starting => startingUntil > 0f && (link == null || !link.Connected);

		/// <summary>The Game button, dropping the Game panel.</summary>
		public ThemedButton GameButton => gameButton;

		/// <summary>Leave the test fight beside the Game button once a test fight is over (won or lost, its result shown) and nothing waits for a click Click through gives; hidden otherwise, and while the panel (which has its own) is dropped.</summary>
		public ThemedButton LeaveButton => leave;

		/// <summary>The button beside the Game button while the game waits for the player's click: Click through (cinematic skip), or for a book asking to choose, Choose a reply (dropping the Game panel, which has its replies); hidden otherwise, and while the panel (which has its own) is dropped.</summary>
		public ThemedButton ClickThroughButton => clickThrough;

		/// <summary>Builds the link's status into a strip's row (the Game button, the answer said, the warning, from its left end) and its buttons into the bar's row (after a Ui.Space, so they sit at its right end), showing the app's Link, and keeps them current from the link's events.</summary>
		public static LinkBar Build(Transform bar, Transform strip, StudioApp app)
		{
			HorizontalLayoutGroup row = Ui.Row(strip, 12f, null, "Game link");
			Ui.Stretch((RectTransform)row.transform);
			LinkBar made = row.gameObject.AddComponent<LinkBar>();
			made.link = app.Link;
			made.app = app;
			made.BuildGameButton(row.transform);
			made.clickThrough = WorkbenchUi.Small(row.transform, StudioText.Get("game.wait.click_through"), made.ClickThrough, ButtonKind.Go, 120f, GameButtonHeight);
			made.clickThrough.name = "Click through";
			made.clickThrough.gameObject.SetActive(false);
			made.leave = WorkbenchUi.Small(row.transform, StudioText.Get("game.leave.button"), made.LeaveFight, ButtonKind.Go, 120f, GameButtonHeight);
			made.leave.name = "Leave the test fight";
			made.leave.gameObject.SetActive(false);
			UiAnchors.Register("bar.leave", made.leave);
			made.note = Ui.Text(row.transform, "", WarningSize, false, "onBackground", TextAlignmentOptions.MidlineLeft);
			made.note.enableWordWrapping = false;
			made.note.overflowMode = TextOverflowModes.Ellipsis;
			made.noteSize = Ui.Size(made.note);
			made.note.gameObject.SetActive(false);
			made.warning = Ui.Text(row.transform, StudioText.Get("link.another_folder"), WarningSize, false, "error", TextAlignmentOptions.MidlineLeft);
			made.warning.enableWordWrapping = false;
			Ui.Space(row.transform);
			made.reload = Fixed(Ui.Button(bar, StudioText.Get("link.reload"), made.Reload, ButtonKind.Plain));
			made.start = Fixed(Ui.Button(bar, StudioText.Get("link.start_game"), made.StartGame, ButtonKind.Go));
			UiAnchors.Register("bar.reload", made.reload);
			UiAnchors.Register("bar.start_game", made.start);
			UiAnchors.Register("bar.game", row);
			UiAnchors.Register("bar.game_menu", made.gameButton);
			made.game = GameToStart(StudioSettings.ModsFolder);
			if (made.link != null)
			{
				made.link.ConnectionChanged += made.Connection;
				made.link.StateChanged += made.Changed;
				made.link.ContextChanged += made.Changed;
				made.link.RunSetupChanged += made.Changed;
				made.link.FightEnded += made.FightOver;
			}
			made.Refresh();
			return made;
		}

		/// <summary>Shows an answer for SaySeconds after the words, which go on saying where the game is; in bold when it is a problem (the theme's error colour can't be read on the strip's blue).</summary>
		public void Say(string text, bool problem)
		{
			if (this == null)
			{
				return;
			}
			said = text;
			saidProblem = problem;
			sayUntil = Time.realtimeSinceStartup + SaySeconds;
			Refresh();
		}

		/// <summary>Shows the link as it is now: the dot, the words (an answer said, the game starting, else Words), the warning (WarningWords), and which buttons work.</summary>
		public void Refresh()
		{
			if (this == null || words == null)
			{
				return;
			}
			StudioTheme theme = StudioTheme.Current;
			bool connected = link != null && link.Connected;
			bool starting = !connected && startingUntil > 0f;
			string text = GameWords.Button(link, starting, endedEncounter, endedResult);
			words.text = text;
			words.color = theme.ColorOf("onBackground");
			bool open = GamePanel.IsOpenIn(app);
			arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, open ? 90f : -90f);
			note.text = said ?? "";
			note.color = theme.ColorOf("onBackground");
			note.fontStyle = saidProblem ? FontStyles.Bold : FontStyles.Normal;
			note.gameObject.SetActive(!string.IsNullOrEmpty(said));
			noteSize.preferredWidth = note.text.Length == 0 ? 0f : note.GetPreferredValues(note.text).x + 4f;
			noteSize.minWidth = Mathf.Min(KeptSaidWidth, noteSize.preferredWidth);
			wordsSize.preferredWidth = words.GetPreferredValues(text).x + 4f;
			wordsSize.minWidth = Mathf.Min(KeptWordsWidth, wordsSize.preferredWidth);
			dot.color = theme.ColorOf(connected ? "ok" : "onBackgroundMuted");
			string warns = WarningWords(connected);
			warning.text = warns ?? "";
			warning.gameObject.SetActive(warns != null);
			reload.gameObject.SetActive(connected);
			reload.interactable = !reloading;
			start.gameObject.SetActive(!connected && game != null && (link == null || link.TakenBy == null));
			start.interactable = !starting;
			GameLayer waiting = connected ? link.Context.Waiting : null;
			bool reply = GameClicks.NeedsReply(waiting);
			bool through = !open && (reply || (GameClicks.CanClickThrough(waiting) && GameClicks.MayClickFor(link)));
			clickThrough.gameObject.SetActive(through);
			clickThrough.interactable = !clicking;
			leave.gameObject.SetActive(!open && !through && connected && link.TestFightOver);
			leave.interactable = !leaving;
			string label = reply ? StudioText.Get("game.wait.choose") : StudioText.Get("game.wait.click_through");
			if (clickThrough.label.text != label)
			{
				clickThrough.label.text = label;
				LayoutElement size = clickThrough.GetComponent<LayoutElement>();
				size.preferredWidth = Mathf.Max(120f, clickThrough.label.preferredWidth + 26f);
				size.minWidth = size.preferredWidth;
			}
		}

		/// <summary>What the strip warns of, or null: the connected game reading another mods folder, else a game older than the mod open needs (GameApiCheck: the game would skip it, saying so only in its log).</summary>
		private string WarningWords(bool connected)
		{
			if (!connected)
			{
				return null;
			}
			if (ReadsAnotherFolder(link.State.ModsFolder, StudioSettings.ModsFolder))
			{
				return StudioText.Get("link.another_folder");
			}
			return GameApiCheck.ForMod(link, (app?.Page as IModPage)?.ModRoot);
		}

		/// <summary>Click through beside the Game button: the click the game waits for given as the player would (cinematic skip), its answer said for a moment; for a book asking to choose, the Game panel dropped on its replies.</summary>
		private void ClickThrough()
		{
			if (link == null || !link.Connected)
			{
				return;
			}
			if (GameClicks.NeedsReply(link.Context.Waiting))
			{
				if (!GamePanel.IsOpenIn(app))
				{
					GamePanel.Toggle(app);
				}
				return;
			}
			clicking = true;
			Say(StudioText.Get("game.wait.clicking"), false);
			link.ClickThrough(reply =>
			{
				if (this == null)
				{
					return;
				}
				clicking = false;
				Say(GameClicks.Clicked(reply), !reply.Ok);
			});
		}

		/// <summary>Leave the test fight beside the Game button: the game asked to leave it (back to its title screen), its answer said for a moment.</summary>
		private void LeaveFight()
		{
			if (link == null || !link.Connected || leaving)
			{
				return;
			}
			leaving = true;
			Say(StudioText.Get("game.leave.asking"), false);
			link.Leave(reply =>
			{
				if (this == null)
				{
					return;
				}
				leaving = false;
				Say(GameLink.LeftWords(reply), !reply.Ok);
			});
		}

		/// <summary>Where the game is, in the Game button's words (in the language in use): not running, connecting, or where it is with context (GameWords.Button).</summary>
		public static string Words(GameLink link, string endedEncounter = null, string endedResult = null)
		{
			return GameWords.Button(link, false, endedEncounter, endedResult);
		}

		/// <summary>Where an old game's state says it is, in the Game button's words (GameWords.Where of the context it implies); after a fight, how the last one ended (its fightEnded event's encounter and result).</summary>
		public static string Where(GameState state, string endedEncounter = null, string endedResult = null)
		{
			return GameWords.Where(GameContext.FromState(state), endedEncounter, endedResult);
		}

		/// <summary>Whether the folder the game reads mods from (as it wrote it: a Windows game run through Proton writes Z:\...) is another than the program's; false when either is unknown or can't be compared.</summary>
		public static bool ReadsAnotherFolder(string gameFolder, string programFolder)
		{
			if (string.IsNullOrWhiteSpace(gameFolder) || string.IsNullOrWhiteSpace(programFolder))
			{
				return false;
			}
			string here = OnThisMachine(gameFolder);
			return here != null && !SameFolder(here, programFolder);
		}

		/// <summary>The moddable game on this machine Start the game starts: the one whose mods folder is the program's, else the first found (ModsFolders.Games), its player there; null when none is found.</summary>
		public static string GameToStart(string modsFolder)
		{
			try
			{
				return GameToStart(ModsFolders.Games(ModsFolders.Here()), modsFolder);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
			{
				Debug.LogWarning("Studio: couldn't look for the game: " + exception.Message);
				return null;
			}
		}

		/// <summary>GameToStart among these games' mods folders.</summary>
		public static string GameToStart(IEnumerable<ModsFolderChoice> games, string modsFolder)
		{
			List<ModsFolderChoice> moddable = games.Where(g => g.Game != null && ModdableGame.MarkerOf(g.Game) != null && PlayerOf(g.Game) != null && File.Exists(PlayerOf(g.Game))).ToList();
			ModsFolderChoice same = string.IsNullOrWhiteSpace(modsFolder) ? null : moddable.FirstOrDefault(g => SameFolder(g.Folder, modsFolder));
			return (same ?? moddable.FirstOrDefault())?.Game;
		}

		/// <summary>The player of the game in a folder, for this system (its data folder's name without _Data, then .x86_64 on Linux, .exe on Windows), or null when the folder holds no game or this system has no such player.</summary>
		public static string PlayerOf(string game)
		{
			string data = ModdableGame.DataFolderOf(game);
			if (data == null)
			{
				return null;
			}
			string name = Path.GetFileName(data);
			name = name.Substring(0, name.Length - "_Data".Length);
			if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
			{
				return Path.Combine(game, name + ".exe");
			}
			if (Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor)
			{
				return Path.Combine(game, name + ".x86_64");
			}
			return null;
		}

		/// <summary>How the game's player is started: in developer mode (-dev, so it listens for the program), reading the program's mods folder (-mods, when there is one), on the link's port (-studio-port, when not the default), from the game's folder.</summary>
		public static System.Diagnostics.ProcessStartInfo StartInfo(string player, string game, string modsFolder, int port)
		{
			List<string> args = new List<string> { DeveloperMode.Argument };
			if (!string.IsNullOrWhiteSpace(modsFolder))
			{
				args.Add(ModsFolder.Argument);
				args.Add(Quoted(modsFolder));
			}
			if (port != GameLink.DefaultPort)
			{
				args.Add(GameLink.PortOption);
				args.Add(port.ToString(CultureInfo.InvariantCulture));
			}
			return new System.Diagnostics.ProcessStartInfo(player, string.Join(" ", args))
			{
				WorkingDirectory = game,
				UseShellExecute = false
			};
		}

		/// <summary>How long after a game connects the game's own content is read for its names (NamesWanted), in seconds, so the strip shows the connection first.</summary>
		public const float NamesAfter = 0.3f;

		private float namesAt;

		private void Update()
		{
			float now = Time.realtimeSinceStartup;
			if (namesAt > 0f && now >= namesAt)
			{
				namesAt = 0f;
				ReadNames();
			}
			if (said != null && now >= sayUntil)
			{
				said = null;
				Refresh();
			}
			if (startingUntil > 0f && now >= startingUntil)
			{
				startingUntil = 0f;
				Refresh();
			}
		}

		private void OnDestroy()
		{
			Unwatch();
		}

		/// <summary>The link connected or lost: an answer said and the game starting are over.</summary>
		private void Connection()
		{
			if (this == null)
			{
				Unwatch();
				return;
			}
			said = null;
			startingUntil = 0f;
			reloading = false;
			if (link == null || !link.Connected)
			{
				endedEncounter = null;
				endedResult = null;
			}
			else if (!ContentGameNames.Ready)
			{
				namesAt = Time.realtimeSinceStartup + NamesAfter;
			}
			Refresh();
		}

		/// <summary>Reads the base game's content (once a session) so the strip and the Game panel name the game's heroes, units and adventures from the start instead of by their ids until a mod is opened; then shows them again.</summary>
		private void ReadNames()
		{
			if (ContentGameNames.Ready)
			{
				return;
			}
			try
			{
				float started = Time.realtimeSinceStartup;
				if (StudioContent.Game != null)
				{
					Debug.Log("STUDIO_LINK read the game's content for its names in " + (Time.realtimeSinceStartup - started).ToString("0.0", CultureInfo.InvariantCulture) + " s");
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_LINK couldn't read the game's content for its names: " + exception.Message);
				return;
			}
			Refresh();
			GamePanel.Of(app)?.Refresh();
		}

		/// <summary>The game's state changed.</summary>
		private void Changed()
		{
			if (this == null)
			{
				Unwatch();
				return;
			}
			Refresh();
		}

		/// <summary>A fight ended: kept to say how on the screen after it.</summary>
		private void FightOver(JSONNode message)
		{
			if (this == null)
			{
				Unwatch();
				return;
			}
			endedEncounter = GameState.Text(message["encounter"]);
			endedResult = GameState.Text(message["result"]);
			Refresh();
		}

		/// <summary>Stops following the link's events.</summary>
		private void Unwatch()
		{
			if (link == null)
			{
				return;
			}
			link.ConnectionChanged -= Connection;
			link.StateChanged -= Changed;
			link.ContextChanged -= Changed;
			link.RunSetupChanged -= Changed;
			link.FightEnded -= FightOver;
		}

		/// <summary>Reload: the game reads every mod again where it is; its answer is said.</summary>
		private void Reload()
		{
			if (link == null || !link.Connected)
			{
				return;
			}
			reloading = true;
			Say(StudioText.Get("link.reloading"), false);
			link.Reload(reply =>
			{
				if (this == null)
				{
					return;
				}
				reloading = false;
				Say(reply.Ok ? Reloaded(reply) : StudioText.Get("link.cant_reload", ("why", reply.Why)), !reply.Ok);
			});
		}

		/// <summary>Start the game: the game found (looked for again, as the mods folder may have changed) started in developer mode reading the program's mods folder; the bar says it is starting until it connects.</summary>
		private void StartGame()
		{
			string folder = StudioSettings.ModsFolder;
			string chosen = GameToStart(folder) ?? game;
			string player = chosen == null ? null : PlayerOf(chosen);
			if (player == null || !File.Exists(player))
			{
				game = chosen;
				Say(StudioText.Get("link.no_game_to_start"), true);
				return;
			}
			game = chosen;
			System.Diagnostics.ProcessStartInfo how = StartInfo(player, chosen, folder, link?.Port ?? GameLink.DefaultPort);
			try
			{
				using (System.Diagnostics.Process.Start(how))
				{
				}
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException || exception is IOException || exception is PlatformNotSupportedException)
			{
				Say(StudioText.Get("link.cant_start", ("why", exception.Message)), true);
				return;
			}
			Debug.Log("Studio: started " + player + " " + how.Arguments);
			startingUntil = Time.realtimeSinceStartup + StartingSeconds;
			said = null;
			Refresh();
		}

		/// <summary>What a reload's answer says, in words.</summary>
		private static string Reloaded(GameReply reply)
		{
			IReadOnlyList<string> notLoaded = GameState.Strings(reply["notLoaded"]);
			string words = reply["fightAgain"].AsBool ? StudioText.Get("link.reloaded_again") : StudioText.Get("link.reloaded");
			return notLoaded.Count > 0 ? StudioText.Get("link.reloaded_not_loaded", ("reloaded", words), ("mods", StudioText.List(notLoaded))) : words;
		}

		/// <summary>Keeps this many canvas units at the strip's right end clear (0: none), for the hidden tutorial card's small button there, so the Game button's words end in "…" before it rather than running under it (A8-01: in qps at 1080 a test fight's status ran under the pill).</summary>
		public void KeepRightClear(float units)
		{
			HorizontalLayoutGroup row = GetComponent<HorizontalLayoutGroup>();
			int right = Mathf.CeilToInt(Mathf.Max(0f, units));
			if (row == null || row.padding.right == right)
			{
				return;
			}
			row.padding.right = right;
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
		}

		/// <summary>The Game button into the strip's row: a dark pill (the theme's card tinted with its shade) holding the dot, "Game", the words and an arrow (down while the panel is folded, up while dropped); clicking it drops or folds the Game panel.</summary>
		private void BuildGameButton(Transform row)
		{
			Color shade = StudioTheme.Current.ColorOf("shade");
			shade.a = 0.55f;
			Image face = Ui.Image(row, "card", shade, "Game button");
			gameButton = face.gameObject.AddComponent<ThemedButton>();
			gameButton.targetGraphic = face;
			gameButton.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = gameButton.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1.45f);
			colors.pressedColor = new Color(1.1f, 1.1f, 1.1f, 1.6f);
			colors.selectedColor = Color.white;
			colors.fadeDuration = 0.05f;
			gameButton.colors = colors;
			gameButton.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				GamePanel.Toggle(app);
			});
			HorizontalLayoutGroup inside = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			inside.padding = Ui.Pad(14, 14, 2, 2);
			inside.spacing = 10f;
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = false;
			inside.childForceExpandHeight = false;
			inside.childAlignment = TextAnchor.MiddleLeft;
			Ui.Size(face, height: GameButtonHeight).minHeight = GameButtonHeight;
			dot = Ui.Fill(face.transform, "onBackgroundMuted", 1f, "Dot");
			LayoutElement dotSize = Ui.Size(dot, 14f, 14f);
			dotSize.minWidth = 14f;
			dotSize.minHeight = 14f;
			TextMeshProUGUI label = Ui.Text(face.transform, StudioText.Get("game.button.label"), WordsSize, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			LayoutElement labelSize = Ui.Size(label, label.preferredWidth + 2f);
			labelSize.minWidth = labelSize.preferredWidth;
			words = Ui.Text(face.transform, "", WordsSize, false, "onBackground", TextAlignmentOptions.MidlineLeft);
			words.enableWordWrapping = false;
			words.overflowMode = TextOverflowModes.Ellipsis;
			wordsSize = Ui.Size(words);
			arrow = Ui.Image(face.transform, "arrow_right", StudioTheme.Current.ColorOf("onBackground"), "Arrow");
			LayoutElement arrowSize = Ui.Size(arrow, 16f, 16f);
			arrowSize.minWidth = 16f;
			arrowSize.minHeight = 16f;
			arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
		}

		/// <summary>A button of the bar's height (the bar's row leaves heights to its pieces), kept as wide as its label needs when the bar is short of room.</summary>
		private static ThemedButton Fixed(ThemedButton button)
		{
			LayoutElement size = button.GetComponent<LayoutElement>();
			size.preferredHeight = ButtonHeight;
			size.minWidth = size.preferredWidth;
			RectTransform rect = (RectTransform)button.transform;
			rect.sizeDelta = new Vector2(rect.sizeDelta.x, ButtonHeight);
			return button;
		}

		/// <summary>A path a game wrote, on this machine: as written, or on Linux and macOS a Windows path on Proton's Z: drive (the root); null for another Windows drive, which can't be told here.</summary>
		private static string OnThisMachine(string written)
		{
			bool windows = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
			if (windows || written.Length < 2 || written[1] != ':')
			{
				return written;
			}
			return char.ToLowerInvariant(written[0]) == 'z' ? ModsFolders.FromGame(written, "") : null;
		}

		/// <summary>Whether two paths are the same folder (ignoring case on Windows); true when either can't be read as a path, so no warning is made of it.</summary>
		private static bool SameFolder(string a, string b)
		{
			try
			{
				bool windows = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
				return string.Equals(ModsFolders.Full(a), ModsFolders.Full(b), windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return true;
			}
		}

		/// <summary>A command-line argument in quotes, its own quotes escaped.</summary>
		private static string Quoted(string argument)
		{
			return "\"" + argument.Replace("\"", "\\\"") + "\"";
		}
	}
}
