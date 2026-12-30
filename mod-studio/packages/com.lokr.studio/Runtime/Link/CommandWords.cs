using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The game's commands' words in the language in use (docs/link.md, protocol 4): where one applies (the title screen, the atlas, the map, a tavern, a fight, any screen), a list of places, and a command's tags (changes your save, a cheat).</summary>
	public static class CommandWords
	{
		/// <summary>The places a command's where is written with, in order.</summary>
		public static readonly string[] PlaceWords = { "title", "atlas", "map", "tavern", "fight" };

		/// <summary>A place's word in words ("the map"); between screens for none, any screen for any.</summary>
		public static string Place(string word)
		{
			switch (word)
			{
				case "title":
					return StudioText.Get("commands.place.title");
				case "atlas":
					return StudioText.Get("commands.place.atlas");
				case "map":
					return StudioText.Get("commands.place.map");
				case "tavern":
					return StudioText.Get("commands.place.tavern");
				case "fight":
					return StudioText.Get("commands.place.fight");
				case "any":
				case null:
				case "":
					return StudioText.Get("commands.place.any");
				case "none":
					return StudioText.Get("commands.place.none");
				default:
					return word;
			}
		}

		/// <summary>A list of places in words ("a fight, the map"), any screen when it names none.</summary>
		public static string Where(IEnumerable<string> words)
		{
			List<string> list = (words ?? Enumerable.Empty<string>()).Where(w => !string.IsNullOrEmpty(w)).ToList();
			return list.Count == 0 || list.Contains("any") ? Place("any") : StudioText.List(list.Select(Place));
		}

		/// <summary>A refusal's list of places (a JSON list or one word) in words.</summary>
		public static string Places(JSONNode list)
		{
			if (list == null || list.IsNull)
			{
				return Place("any");
			}
			return Where(list.IsArray ? list.Children.Select(w => w.Value) : new[] { list.Value });
		}

		/// <summary>A command's tags in words, with a dot between: changes your save (its row's tag, or the command's), a cheat; empty when none.</summary>
		public static string Tags(CommandInfo command, bool rowSaveTag)
		{
			List<string> tags = new List<string>();
			if (rowSaveTag || command != null && command.ChangesSave)
			{
				tags.Add(StudioText.Get("commands.tag.save"));
			}
			if (command != null && command.Cheat)
			{
				tags.Add(StudioText.Get("commands.tag.cheat"));
			}
			return string.Join(StudioText.Get("commands.tag.between"), tags);
		}
	}
}
