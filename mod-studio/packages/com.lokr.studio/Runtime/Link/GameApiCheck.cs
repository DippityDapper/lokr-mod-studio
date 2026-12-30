using Ironhide.Legends.Model.Content;

namespace Lokr.Studio
{
	/// <summary>Whether the running game reads a mod, by its content API against the mod's mod.json "gameApi" (as the game decides: ContentApiVersion.Incompatibility, the game's version from the link's hello): a game skips a mod made for a newer minor or another major version and says so only in its own log, so Mod Studio says it where the modder looks (the link's strip, Send to game, Show in game and Try in game).</summary>
	public static class GameApiCheck
	{
		/// <summary>Why a game of this content API doesn't read a mod naming this gameApi, as a sentence (the game older than the mod needs: update or rebuild it; the mod made for an older major version: update the mod), or null when it reads it or either isn't known.</summary>
		public static string Problem(string gameApi, string modApi)
		{
			if (!ContentApiVersion.TryParse(gameApi ?? "", out int gameMajor, out int gameMinor) || !ContentApiVersion.TryParse(modApi ?? "", out int modMajor, out int modMinor))
			{
				return null;
			}
			if (modMajor > gameMajor || modMajor == gameMajor && modMinor > gameMinor)
			{
				return StudioText.Get("link.game_too_old", ("game", gameMajor + "." + gameMinor), ("mod", modMajor + "." + modMinor));
			}
			if (modMajor < gameMajor)
			{
				return StudioText.Get("link.mod_too_old", ("game", gameMajor + "." + gameMinor), ("mod", modMajor + "." + modMinor));
			}
			return null;
		}

		/// <summary>Problem for the game on the link and a mod's folder (its mod.json read now), or null: no game connected, no mod, or the game reads it.</summary>
		public static string ForMod(GameLink link, string modRoot)
		{
			if (link == null || !link.Connected || string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			return manifest == null ? null : Problem(link.State.ContentApi, manifest.GameApi);
		}
	}
}
