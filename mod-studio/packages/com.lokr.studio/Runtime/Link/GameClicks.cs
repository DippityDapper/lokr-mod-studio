using System;
using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>A book's reply as its button in the Game panel offers it: the answer request's choice, the button's label (the reply's words in the game's language, else "Reply 1"... for an older game that tells only how many), whether its words were told, whether it can be picked now, and what is said once it was picked.</summary>
	public sealed class BookReply
	{
		/// <summary>The answer request's choice.</summary>
		public int Index;

		/// <summary>The button's label.</summary>
		public string Label;

		/// <summary>Whether the label is the reply's own words.</summary>
		public bool Told;

		/// <summary>Whether it can be picked now.</summary>
		public bool Available = true;

		/// <summary>What is said once it was picked.</summary>
		public string Answered => Told ? StudioText.Get("game.wait.answered_words", ("reply", Label)) : StudioText.Get("game.wait.answered", ("number", Index + 1));

		/// <summary>A dialog layer's replies, top first: as the game tells them (their words, whether each can be picked), else by number for as many as it offers (at most GameClicks.MostReplies).</summary>
		public static IReadOnlyList<BookReply> Of(GameLayer layer)
		{
			List<BookReply> replies = new List<BookReply>();
			if (layer == null)
			{
				return replies;
			}
			if (layer.Replies.Count > 0)
			{
				foreach (GameDialogReply reply in layer.Replies)
				{
					string words = string.IsNullOrWhiteSpace(reply.Text) ? null : reply.Text.Trim();
					replies.Add(new BookReply { Index = reply.Index, Label = words ?? StudioText.Get("game.wait.reply", ("number", reply.Index + 1)), Told = words != null, Available = reply.Available });
				}
				return replies;
			}
			for (int choice = 0; choice < Math.Min(layer.Answers, GameClicks.MostReplies); choice++)
			{
				replies.Add(new BookReply { Index = choice, Label = StudioText.Get("game.wait.reply", ("number", choice + 1)) });
			}
			return replies;
		}
	}

	/// <summary>What the game shows and waits for the player's click on before it goes on (docs/link.md, "Waiting for a click"): the atlas's unlock reveal, a book on the map, a comic, the map's battle results (its rewards panel), a fight's continue arrow (the victory or defeat sign); its kind as the game's waitsForClick refusals name it, whether Click through (cinematic skip, the click the player would give) closes it or a book asks to choose a reply (answer), and its words.</summary>
	public static class GameClicks
	{
		/// <summary>The atlas's unlock reveal.</summary>
		public const string Unlock = "unlock";

		/// <summary>A message waiting for its answer (Click through doesn't close it).</summary>
		public const string Modal = "modal";

		/// <summary>A book (a map quest's dialog).</summary>
		public const string Dialog = "dialog";

		/// <summary>A comic.</summary>
		public const string Comic = "comic";

		/// <summary>The map's battle results (its rewards panel, a window waiting for its button).</summary>
		public const string Rewards = "rewards";

		/// <summary>A fight's cinematic waiting on its continue arrow.</summary>
		public const string Cinematic = "cinematic";

		/// <summary>The most replies a book's reply buttons offer.</summary>
		public const int MostReplies = 6;

		/// <summary>What a layer is, as the game's waitsForClick refusals name it (unlock, modal, dialog, comic, rewards, cinematic), or its kind for anything else; null for none.</summary>
		public static string KindOf(GameLayer layer)
		{
			if (layer == null)
			{
				return null;
			}
			if (layer.Unlocks || layer.Class == ShowContext.UnlockReveal)
			{
				return Unlock;
			}
			return GameWords.Results(layer) ? Rewards : layer.Kind;
		}

		/// <summary>Whether a layer is a book asking to choose among several replies (no continue), which Click through can't answer.</summary>
		public static bool NeedsReply(GameLayer layer)
		{
			return layer != null && layer.Kind == GameLayerKinds.Dialog && !layer.Continue && layer.Answers > 1;
		}

		/// <summary>Whether Click through gives the click a layer waits for: the unlock reveal, a comic, a book with a continue or one reply, the battle results while the game says they wait for a click, a fight's continue.</summary>
		public static bool CanClickThrough(GameLayer layer)
		{
			return layer != null && !NeedsReply(layer) && Closable(KindOf(layer)) && (KindOf(layer) != Rewards || layer.WaitsForClick);
		}

		/// <summary>Whether Mod Studio may give the game's clicks for the player (cinematic skip): on a test profile, or while the game hasn't said which profile it is on; never on the player's own profile, where the game takes only the player's own clicks.</summary>
		public static bool MayClickFor(GameLink link)
		{
			return link == null || link.RunSetup.Profile.Kind != ProfileKinds.Game;
		}

		/// <summary>Whether Click through closes what a waitsForClick refusal names (its layer): all but a message.</summary>
		public static bool Closable(string kind)
		{
			return kind == Unlock || kind == Dialog || kind == Comic || kind == Rewards || kind == Cinematic;
		}

		/// <summary>The same layer waiting again tells by this (its kind, dialog, node and name), so a click that didn't close it isn't offered again as though it might.</summary>
		public static string Key(GameLayer layer)
		{
			return layer == null ? null : string.Join("|", KindOf(layer), layer.Dialog ?? "", layer.Node ?? "", layer.Name ?? "");
		}

		/// <summary>What waits for a click in a context, in words ("a new unlock is waiting for a click", "the victory sign is waiting for a click"), or null when nothing does.</summary>
		public static string Words(GameContext context, GameLayer layer)
		{
			switch (KindOf(layer))
			{
				case null:
					return null;
				case Unlock:
					return StudioText.Plural("game.wait.unlock", Math.Max(1, layer.Revealed));
				case Dialog:
					return NeedsReply(layer) ? StudioText.Get("game.wait.book_reply") : StudioText.Get("game.wait.book");
				case Comic:
					return StudioText.Get("game.wait.comic");
				case Rewards:
					return StudioText.Get("game.wait.rewards");
				case Cinematic:
					string result = context?.Fight?.Result;
					return result == "victory" ? StudioText.Get("game.wait.victory") : result == "defeat" ? StudioText.Get("game.wait.defeat") : StudioText.Get("game.wait.cutscene");
				case Modal:
					return StudioText.Get("game.wait.message");
				default:
					return StudioText.Get("game.wait.other");
			}
		}

		/// <summary>What a waitsForClick refusal's layer names, in words, when the context doesn't say more.</summary>
		public static string Words(string kind)
		{
			switch (kind)
			{
				case Unlock:
					return StudioText.Plural("game.wait.unlock", 1);
				case Dialog:
					return StudioText.Get("game.wait.book");
				case Comic:
					return StudioText.Get("game.wait.comic");
				case Rewards:
					return StudioText.Get("game.wait.rewards");
				case Cinematic:
					return StudioText.Get("game.wait.cutscene");
				case Modal:
					return StudioText.Get("game.wait.message");
				default:
					return StudioText.Get("game.wait.other");
			}
		}

		/// <summary>The layer a waitsForClick refusal names (unlock, modal, dialog, comic, rewards), or null for another refusal or none.</summary>
		public static string RefusedFor(GameReply reply)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			return refusal != null && refusal.FromGame && refusal.Code == GameReasons.WaitsForClick ? refusal.Value("layer") ?? "" : null;
		}

		/// <summary>Click through: the click the game waits for given as the player would (cinematic skip); answered (may be null) with the game's answer.</summary>
		public static int ClickThrough(this GameLink link, Action<GameReply> answered)
		{
			return link.SkipCutscene(answered);
		}

		/// <summary>Picks a book's reply (counted from 0, as the game shows them, top first) as its button does (answer).</summary>
		public static int Reply(this GameLink link, int choice, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["choice"] = choice;
			return link.Send("answer", fields, answered);
		}

		/// <summary>What Click through's answer did, in words, the fight's result when it was pressed given (a fight's sign is the victory or the defeat sign, not its cutscene).</summary>
		public static string Clicked(GameReply reply, string result)
		{
			if (reply != null && reply.Ok && GameState.Text(reply["skipped"]) == "fight" && (result == "victory" || result == "defeat"))
			{
				return result == "victory" ? StudioText.Get("game.wait.clicked_victory") : StudioText.Get("game.wait.clicked_defeat");
			}
			return Clicked(reply);
		}

		/// <summary>What Click through's answer did, in words: what it clicked through, or why not.</summary>
		public static string Clicked(GameReply reply)
		{
			if (reply == null)
			{
				return "";
			}
			if (!reply.Ok)
			{
				return StudioText.Get("game.wait.cant", ("why", reply.Why));
			}
			switch (GameState.Text(reply["skipped"]))
			{
				case Unlock:
					return StudioText.Get("game.wait.clicked_unlock");
				case Dialog:
					return StudioText.Get("game.wait.clicked_book");
				case Comic:
					return StudioText.Get("game.wait.clicked_comic");
				case Rewards:
					return StudioText.Get("game.wait.clicked_rewards");
				case "fight":
					return StudioText.Get("game.wait.clicked_fight");
				default:
					return StudioText.Get("game.wait.clicked");
			}
		}
	}
}
