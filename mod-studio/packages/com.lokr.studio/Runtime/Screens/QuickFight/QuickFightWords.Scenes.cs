using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>A fight on its battlefield in words (L5): its cutscenes' beats headed by the cutscene (the opening, the win's, the loss's, an event's), and every cue said as a line: balloons and dialog lines with who says them, the camera's looks, zooms and shakes, comics and notices, music, effects, the battlefield's scenery and pieces spawned, the Fight! sign and the end screens, the handlers its script played, the steps skipped for a role no one holds and the rooms gone on to.</summary>
	public static partial class QuickFightWords
	{
		/// <summary>A cutscene's beat's heading: the opening, the win's, the loss's, else the cutscene by its name (an event's steps as the game names them).</summary>
		public static string SceneHeading(string scene)
		{
			switch (scene)
			{
				case "OnStart":
					return StudioText.Get("quick_fight.scene.opening");
				case "OnEnd":
					return StudioText.Get("quick_fight.scene.won");
				case "OnLose":
					return StudioText.Get("quick_fight.scene.lost");
				default:
					return StudioText.Get("quick_fight.scene.named", ("scene", scene ?? ""));
			}
		}

		/// <summary>The lines saying a beat's cues, in order (none said twice in a row).</summary>
		public static List<string> CueLines(FightBeat beat, Func<int, string> name)
		{
			List<string> lines = new List<string>();
			foreach (FightCue cue in beat.cues ?? new List<FightCue>())
			{
				string line = CueSaid(cue, name);
				if (!string.IsNullOrEmpty(line) && (lines.Count == 0 || lines[lines.Count - 1] != line))
				{
					lines.Add(line);
				}
			}
			return lines;
		}

		/// <summary>A cue in words, or null for one with nothing to say.</summary>
		public static string CueSaid(FightCue cue, Func<int, string> name)
		{
			string who = cue.unit >= 0 ? name(cue.unit) : StudioText.Get("quick_fight.cue.someone");
			string seconds = cue.seconds.ToString("0.#", CultureInfo.InvariantCulture);
			switch (cue.kind)
			{
				case FightCueKinds.Comment:
					return StudioText.Get("quick_fight.cue.comment", ("who", who), ("text", OneLine(cue.text)), ("seconds", seconds));
				case FightCueKinds.Dialog:
					string line = string.IsNullOrEmpty(cue.text) ? StudioText.Get("quick_fight.cue.dialog", ("dialog", cue.name ?? "")) : StudioText.Get("quick_fight.cue.dialog_line", ("dialog", cue.name ?? ""), ("who", who), ("text", OneLine(cue.text)));
					return string.IsNullOrEmpty(cue.state) ? line : StudioText.Get("quick_fight.cue.dialog_replies", ("said", line), ("replies", cue.state));
				case FightCueKinds.Camera:
					return cue.seconds > 0f ? StudioText.Plural("quick_fight.cue.camera_looks", cue.points.Count, ("seconds", seconds)) : StudioText.Get("quick_fight.cue.camera_starts");
				case FightCueKinds.Zoom:
					return StudioText.Get("quick_fight.cue.zoom", ("zoom", cue.name ?? ""));
				case FightCueKinds.Shake:
					return StudioText.Get("quick_fight.cue.shake", ("seconds", seconds));
				case FightCueKinds.Comic:
					return StudioText.Get("quick_fight.cue.comic", ("comic", cue.name ?? ""));
				case FightCueKinds.Notification:
					return StudioText.Get("quick_fight.cue.notification", ("notice", cue.name ?? ""));
				case FightCueKinds.Music:
					return string.IsNullOrEmpty(cue.name) ? StudioText.Get("quick_fight.cue.music_stops") : cue.name == "none" ? StudioText.Get("quick_fight.cue.music_none") : StudioText.Get("quick_fight.cue.music", ("track", cue.name));
				case FightCueKinds.Effect:
					return cue.unit >= 0 ? StudioText.Get("quick_fight.cue.effect_on", ("effect", cue.name ?? ""), ("who", who)) : StudioText.Get("quick_fight.cue.effect_at", ("effect", cue.name ?? ""));
				case FightCueKinds.Scenery:
					return SceneryWords(cue);
				case FightCueKinds.Piece:
					return string.IsNullOrEmpty(cue.state) ? StudioText.Get("quick_fight.cue.piece", ("piece", cue.name ?? "")) : StudioText.Get("quick_fight.cue.piece_as", ("piece", cue.name ?? ""), ("id", cue.state));
				case FightCueKinds.FightSign:
					return StudioText.Get("quick_fight.cue.fight_sign");
				case FightCueKinds.Screen:
					return cue.name == "defeat" ? StudioText.Get("quick_fight.cue.defeat_screen") : StudioText.Get("quick_fight.cue.victory_screen");
				case FightCueKinds.Handler:
					return StudioText.Get("quick_fight.cue.handler", ("handler", cue.name ?? ""));
				case FightCueKinds.Absent:
					return StudioText.Get("quick_fight.cue.absent", ("step", cue.name ?? ""));
				case FightCueKinds.Room:
					return cue.amount <= 1 ? StudioText.Get("quick_fight.cue.place", ("place", PlaceName(cue.name))) : StudioText.Get("quick_fight.cue.room", ("room", cue.amount), ("place", PlaceName(cue.name)));
				default:
					return null;
			}
		}

		/// <summary>A battlefield by its name in words: a shipped one's own name where the game gives it one, else its name.</summary>
		public static string PlaceName(string battlefield)
		{
			if (string.IsNullOrEmpty(battlefield))
			{
				return StudioText.Get("quick_fight.cue.no_place");
			}
			string named = GameNames.Encounter(battlefield);
			return string.IsNullOrEmpty(named) ? battlefield : named;
		}

		private static string SceneryWords(FightCue cue)
		{
			string piece = cue.name ?? "";
			switch (cue.state)
			{
				case "show":
					return StudioText.Get("quick_fight.cue.scenery_show", ("piece", piece));
				case "hide":
					return StudioText.Get("quick_fight.cue.scenery_hide", ("piece", piece));
				case "play":
					return StudioText.Get("quick_fight.cue.scenery_play", ("piece", piece));
				default:
					return StudioText.Get("quick_fight.cue.scenery_state", ("piece", piece), ("look", cue.text ?? ""));
			}
		}

		private static string OneLine(string text)
		{
			return string.Join(" ", (text ?? "").Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim())).Trim();
		}
	}
}
