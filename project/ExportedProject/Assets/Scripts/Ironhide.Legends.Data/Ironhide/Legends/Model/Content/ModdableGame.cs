using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Ironhide.Legends.Model.Content
{
	/// <summary>What tells the moddable game from the original game, which can't load these mods: a small file the player build writes into the game's data folder (&lt;name&gt;_Data/moddable-game.json, naming the content API version and the platform), which the mod tools look for before they send mods to a game.</summary>
	public static class ModdableGame
	{
		/// <summary>The marker's name in a game's data folder.</summary>
		public const string MarkerFile = "moddable-game.json";

		/// <summary>The file in a game's data folder naming its company and product (Unity writes it into every player), from which its settings folder is known.</summary>
		public const string AppInfoFile = "app.info";

		/// <summary>Writes the marker into a player's data folder, for the platform it was built for (Linux, Windows, OSX, Android).</summary>
		public static void WriteMarker(string dataFolder, string platform)
		{
			JSONObject marker = new JSONObject();
			marker["game"] = "Legends of Kingdom Rush, moddable";
			marker["gameApi"] = ContentApiVersion.Current;
			marker["platform"] = platform;
			Directory.CreateDirectory(dataFolder);
			File.WriteAllText(Path.Combine(dataFolder, MarkerFile), marker.ToString(2) + "\n");
		}

		/// <summary>A game folder's data folder (the folder ending in _Data that holds Unity's app.info), or null when the folder holds no Unity game (or can't be read).</summary>
		public static string DataFolderOf(string gameFolder)
		{
			if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
			{
				return null;
			}
			try
			{
				return Directory.GetDirectories(gameFolder, "*_Data").OrderBy(d => d, System.StringComparer.Ordinal).FirstOrDefault(d => File.Exists(Path.Combine(d, AppInfoFile)));
			}
			catch (System.Exception exception) when (exception is IOException || exception is System.UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>The marker of the game in this folder (an empty object when it can't be read: the file being there is the mark), or null when the folder holds no game or the original one.</summary>
		public static JSONNode MarkerOf(string gameFolder)
		{
			string data = DataFolderOf(gameFolder);
			string marker = data == null ? null : Path.Combine(data, MarkerFile);
			if (marker == null || !File.Exists(marker))
			{
				return null;
			}
			try
			{
				JSONNode read = JSONNode.Parse(File.ReadAllText(marker));
				return read != null && read.IsObject ? read : new JSONObject();
			}
			catch (System.Exception)
			{
				return new JSONObject();
			}
		}
	}
}
