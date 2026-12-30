using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Starting a test fight in the running game (the link's fight): an encounter (the game's or a mod's) and a party of unit ids, comma-separated; Start sends it, waits for the game (which can hold it about 20 seconds while it changes scenes) and closes when the game starts it, else shows the game's why; it works only while a game is connected.</summary>
	public sealed class FightDialog : StudioPage
	{
		/// <summary>The encounter the dialog suggests.</summary>
		public const string DefaultEncounter = "combat_caveWolves";

		/// <summary>What the dialog says while no game is connected, in the language in use: that another program has the game while it does (GameLink.TakenBy), else start it with the bar's Start the game when the program found the game, else with Steam's Play (installed with the installer) or -dev (built by hand).</summary>
		public static string NoGame(StudioApp app)
		{
			if (app?.Link?.TakenBy != null)
			{
				return StudioText.Get("fight.no_game_taken", ("program", app.Link.TakenBy));
			}
			return app != null && app.LinkBar != null && app.LinkBar.GameToStartFolder != null ? StudioText.Get("fight.no_game_start", ("start", StudioText.Get("link.start_game"))) : StudioText.Get("fight.no_game");
		}

		/// <summary>About how long the game can take to start a fight, in seconds, as the dialog says while it waits.</summary>
		public const int WaitSeconds = 20;

		private readonly string encounter;

		private readonly IReadOnlyList<string> party;

		/// <summary>The dialog for a test fight with this party (unit ids), of an encounter (DefaultEncounter unless given).</summary>
		public FightDialog(IEnumerable<string> party, string encounter = DefaultEncounter)
		{
			this.party = (party ?? Enumerable.Empty<string>()).ToList();
			this.encounter = string.IsNullOrWhiteSpace(encounter) ? DefaultEncounter : encounter;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("fight.title");

		/// <summary>Lays out the encounter and party fields with their hints, a line for the game's answer, and Cancel and Start (Start off while no game is connected or a field is empty, and while the game is asked).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			GameLink link = app.Link;
			Ui.Text(panel, StudioText.Get("fight.title"), 36f, true);
			Ui.Text(panel, StudioText.Get("fight.intro"), 20f, false, "muted");
			Ui.Text(panel, StudioText.Get("fight.encounter"), 22f, true, "text");
			TMP_InputField encounterField = Ui.TextField(panel, DefaultEncounter, encounter, null);
			Ui.Text(panel, StudioText.Get("fight.encounter_text"), 20f, false, "muted");
			Ui.Text(panel, StudioText.Get("fight.party"), 22f, true, "text");
			TMP_InputField partyField = Ui.TextField(panel, StudioText.Get("fight.party_hint"), string.Join(", ", party), null);
			Ui.Text(panel, StudioText.Get("fight.party_text"), 20f, false, "muted");
			TextMeshProUGUI answer = Ui.Text(panel, "", 20f, false, "error");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			bool asking = false;
			ThemedButton start = null;
			start = Ui.Button(buttons.transform, StudioText.Get("fight.start"), () =>
			{
				if (link == null || !link.Connected)
				{
					return;
				}
				string typed = encounterField.text.Trim();
				List<string> members = Party(partyField.text);
				asking = true;
				answer.text = StudioText.Get("fight.waiting", ("seconds", WaitSeconds));
				answer.color = StudioTheme.Current.ColorOf("muted");
				Check();
				link.Fight(typed, members, reply =>
				{
					if (start == null)
					{
						return;
					}
					asking = false;
					if (reply.Ok)
					{
						app.CloseDialog();
						return;
					}
					answer.text = StudioText.Sentence(reply.Why);
					answer.color = StudioTheme.Current.ColorOf("error");
					Check();
				});
			}, ButtonKind.Go, 200f);
			Action connection = null;
			connection = () =>
			{
				if (start == null)
				{
					link.ConnectionChanged -= connection;
					return;
				}
				Check();
			};
			if (link != null)
			{
				link.ConnectionChanged += connection;
			}
			encounterField.onValueChanged.AddListener(text => Check());
			partyField.onValueChanged.AddListener(text => Check());
			Check();
			void Check()
			{
				bool connected = link != null && link.Connected;
				start.interactable = connected && !asking && encounterField.text.Trim().Length > 0 && Party(partyField.text).Count > 0;
				if (!connected && !asking)
				{
					answer.text = NoGame(app);
					answer.color = StudioTheme.Current.ColorOf("text");
				}
				else if (connected && answer.text == NoGame(app))
				{
					answer.text = "";
				}
			}
		}

		/// <summary>The unit ids a typed party names: separated by commas, each trimmed, empty ones left out.</summary>
		public static List<string> Party(string typed)
		{
			return (typed ?? "").Split(',').Select(id => id.Trim()).Where(id => id.Length > 0).ToList();
		}
	}
}
