using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Comics;
using Lokr.Studio.Drafts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quick fight page on a fight's battlefield (L5): what its cutscenes showed as the stage plays them, each also said on the status line (What happened says them all): a balloon over the unit that says something (a comment, a dialog's line) for as long as the game shows it, at the fight's speed; a comic of a mod's played over the window by the game's own comic player (ModComicController), the fight waiting until it is read (a game's comic said only); the title saying where it is fought.</summary>
	public sealed partial class QuickFightPage
	{
		/// <summary>The widest a balloon gets before its words wrap, in canvas units.</summary>
		public const float BalloonWidth = 360f;

		private RectTransform balloons;

		private ModComicController comic;

		/// <summary>The balloons showing now, by the unit they are over (QuickFightBalloon), for tests and pictures.</summary>
		public IReadOnlyList<QuickFightBalloon> Balloons => balloons == null ? new List<QuickFightBalloon>() : balloons.GetComponentsInChildren<QuickFightBalloon>().ToList();

		/// <summary>The comic of the fight's playing over the window now, or null.</summary>
		public ModComicController Comic => comic != null && !comic.Completed ? comic : null;

		/// <summary>The cues said on the status line so far since the page was laid out, for tests.</summary>
		public List<string> CuesSaid { get; } = new List<string>();

		/// <summary>Opens the fight box on a session's fight on its battlefield, Back coming back to the page shown now.</summary>
		public static QuickFightPage OpenOnBattlefield(StudioApp app, QuickFightSession session)
		{
			StudioPage from = app.Page;
			QuickFightPage page = new QuickFightPage(session, () => app.Show(from));
			app.Show(page);
			return page;
		}

		/// <summary>Walk around it (L3's battlefield screen): the fight box with one hero (Gerald) alone on a mod's place, its board.json as the screen holds it (unsaved, at its path) laid over the mod, nothing ending it; Back comes back to the screen.</summary>
		public static QuickFightPage WalkAround(StudioApp app, string modRoot, string battlefield, string boardPath, string boardText)
		{
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			return OpenOnBattlefield(app, QuickFightSession.ForWalk(modsRoot, battlefield, null, boardPath, boardText));
		}

		/// <summary>Try it in Mod Studio (L4's encounter screen): the fight box on a mod's fight as the screen holds it (its unsaved files laid over the mod, its file as the game reads it played in place of the content's), with this party (the legend first, played by hand); Back comes back to the screen.</summary>
		public static QuickFightPage TryFight(StudioApp app, string modRoot, string encounter, IReadOnlyList<string> party, IReadOnlyDictionary<string, string> unsaved, string fileText)
		{
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			List<string> members = (party ?? new List<string>()).Where(m => !string.IsNullOrEmpty(m)).ToList();
			if (members.Count == 0)
			{
				members.Add(FightContentCheck.EncounterParty[0]);
			}
			QuickFightSession session = QuickFightSession.ForEncounter(modsRoot, encounter, members.Select(m => QuickFightPick.Of(m)).ToList());
			foreach (KeyValuePair<string, string> file in unsaved ?? new Dictionary<string, string>())
			{
				session.Unsaved[file.Key] = file.Value;
			}
			if (!string.IsNullOrEmpty(fileText))
			{
				session.Scripts[encounter] = fileText;
			}
			return OpenOnBattlefield(app, session);
		}

		/// <summary>A cue of the beat playing came: its balloon, its comic, and its words on the status line.</summary>
		private void Cued(FightCue cue, FightBeat beat)
		{
			string words = QuickFightWords.CueSaid(cue, index => names.Unit(index, beat.units));
			switch (cue.kind)
			{
				case FightCueKinds.Comment:
					Balloon(cue.unit, cue.text, QuickFightPlayer.Lasts(cue));
					break;
				case FightCueKinds.Dialog:
					if (!string.IsNullOrEmpty(cue.text))
					{
						Balloon(cue.unit, cue.text, QuickFightPlayer.Lasts(cue));
					}
					break;
				case FightCueKinds.Comic:
					PlayComic(cue.name);
					break;
			}
			if (!string.IsNullOrEmpty(words))
			{
				CuesSaid.Add(words);
				Say(words, false);
			}
		}

		/// <summary>Puts a balloon with these words over a unit for this long (game seconds, at the fight's speed); one over the same unit before goes.</summary>
		public void Balloon(int unit, string text, float seconds)
		{
			StudioStage stage = player?.Stage;
			StageActor actor = player?.ActorOf(unit);
			if (balloons == null || stage == null || actor == null || string.IsNullOrWhiteSpace(text))
			{
				return;
			}
			foreach (QuickFightBalloon before in balloons.GetComponentsInChildren<QuickFightBalloon>().Where(b => b.Unit == unit))
			{
				before.Gone();
			}
			Image card = Ui.Fill(balloons, "card", 0.96f, "Balloon " + unit);
			card.raycastTarget = false;
			Outline edge = card.gameObject.AddComponent<Outline>();
			edge.effectColor = StudioTheme.Current.ColorOf("muted");
			edge.effectDistance = new Vector2(2f, -2f);
			TextMeshProUGUI said = Ui.Text(card.rectTransform, text.Trim(), 20f, false, "text", TextAlignmentOptions.Center);
			said.enableWordWrapping = true;
			said.raycastTarget = false;
			Vector2 size = said.GetPreferredValues(text.Trim(), BalloonWidth, 0f);
			size.x = Mathf.Min(size.x, BalloonWidth);
			size.y = said.GetPreferredValues(text.Trim(), size.x, 0f).y;
			Ui.Stretch(said.rectTransform, 12f, 8f, 12f, 8f);
			card.rectTransform.sizeDelta = new Vector2(size.x + 26f, size.y + 18f);
			card.gameObject.AddComponent<QuickFightChip>().Follow(stage, actor, player.BarOf(unit), actor.Hex);
			card.gameObject.AddComponent<QuickFightBalloon>().Show(unit, text.Trim(), Time.unscaledTime + Mathf.Max(0.8f, seconds) / Mathf.Max(0.05f, player.PlaysAt));
		}

		/// <summary>Plays a mod's comic of this name over the window by the game's own comic player, the fight waiting until it is read; false (said only) when no mod of the fight's has one (a game's comic).</summary>
		public bool PlayComic(string name)
		{
			if (comic != null || string.IsNullOrEmpty(name) || session.ModsRoot == null || !Application.isPlaying)
			{
				return false;
			}
			foreach (StudioMod mod in StudioMods.In(session.ModsRoot))
			{
				string folder = ScenarioFiles.FolderOf(mod.Root, ModComics.File, name);
				if (!File.Exists(Path.Combine(folder, ModComics.File)))
				{
					continue;
				}
				try
				{
					ComicDraft draft = ComicDraft.Open(mod.Root, name);
					GameObject holder = new GameObject("Fight comic holder");
					holder.SetActive(false);
					ModComicController made = draft.Build(holder.transform, new List<string>());
					made.playMusic = false;
					made.gameObject.AddComponent<ComicWords>().ModRoot = mod.Root;
					made.transform.SetParent(null, false);
					Object.DestroyImmediate(holder);
					comic = made;
					made.SetOnComicCompletedCallback(() => comic = null);
					return true;
				}
				catch (System.Exception exception) when (!(exception is System.OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_QUICKFIGHT the comic " + name + " couldn't be played: " + exception.Message);
					return false;
				}
			}
			return false;
		}

		/// <summary>Takes a comic playing away (the page left, the fight started again).</summary>
		private void StopComic()
		{
			if (comic != null)
			{
				Object.Destroy(comic.gameObject);
			}
			comic = null;
		}

		/// <summary>The title of a fight on its battlefield: the party, and where.</summary>
		private string BattlefieldTitle(string side)
		{
			return StudioText.Get("quick_fight.heading_battlefield", ("side", side), ("fight", GameNames.Encounter(session.OnEncounter)));
		}
	}

	/// <summary>A balloon over a unit on the quick fight's stage: its unit and words, taken away once its time is up.</summary>
	public sealed class QuickFightBalloon : MonoBehaviour
	{
		private float until;

		/// <summary>The unit it is over.</summary>
		public int Unit { get; private set; }

		/// <summary>Its words.</summary>
		public string Text { get; private set; }

		/// <summary>Shows it over a unit until a time (Time.unscaledTime).</summary>
		public void Show(int unit, string text, float until)
		{
			Unit = unit;
			Text = text;
			this.until = until;
		}

		/// <summary>Takes it away now.</summary>
		public void Gone()
		{
			gameObject.SetActive(false);
			Destroy(gameObject);
		}

		private void Update()
		{
			if (Time.unscaledTime >= until)
			{
				Gone();
			}
		}
	}
}
