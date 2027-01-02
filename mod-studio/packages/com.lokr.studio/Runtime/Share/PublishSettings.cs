using System;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Services.ModServers;

namespace Lokr.Studio.Share
{
	/// <summary>The settings for publishing to a mod server, in the program's settings file: the server's address (the game's own server until another is typed), the modder's invite key, kept with the address it was typed for and only ever used there, and the name the server took an upload of it under. The key is never shown or logged, and bug reports write it hidden.</summary>
	public static class PublishSettings
	{
		private const string ServerKey = "publishServer";

		private const string InviteKey = "publishInviteKey";

		private const string InviteForKey = "publishAddressOfInvite";

		private const string NameKey = "publishName";

		/// <summary>The longest invite key taken.</summary>
		public const int LongestKey = 200;

		/// <summary>The server's address, ending in "/".</summary>
		public static string Server => Text(ServerKey) ?? ModServerList.Preset;

		/// <summary>The invite key typed for the server in use, or null.</summary>
		public static string Key => Text(InviteForKey) == Server ? Text(InviteKey) : null;

		/// <summary>The modder's name the server in use knows the key by, as far as an upload taken has said, or null.</summary>
		public static string KnownName => Key == null ? null : Text(NameKey);

		/// <summary>Takes a typed server address (blank: the game's own server); returns why not, or null.</summary>
		public static string SetServer(string typed)
		{
			if (string.IsNullOrWhiteSpace(typed))
			{
				Keep(ServerKey, null);
				return null;
			}
			string address = ModServerList.Normalize(typed, out string problem);
			if (address == null)
			{
				return PublishWords.Address(problem);
			}
			Keep(ServerKey, address == ModServerList.Preset ? null : address);
			return null;
		}

		/// <summary>Takes a typed invite key for the server in use (blank: forgets it); returns why not, or null.</summary>
		public static string SetKey(string typed)
		{
			string key = (typed ?? "").Trim();
			if (key.Length > LongestKey || key.Any(c => c <= ' ' || c > '~'))
			{
				return StudioText.Get("publish.problem.key_form");
			}
			Keep(NameKey, null);
			Keep(InviteKey, key.Length == 0 ? null : key);
			Keep(InviteForKey, key.Length == 0 ? null : Server);
			return null;
		}

		/// <summary>Remembers the name the server took an upload under.</summary>
		public static void SetKnownName(string name)
		{
			Keep(NameKey, string.IsNullOrWhiteSpace(name) ? null : name.Trim());
		}

		private static string Text(string key)
		{
			JSONNode value = StudioSettings.Get(key);
			return value == null || string.IsNullOrWhiteSpace(value.Value) ? null : value.Value.Trim();
		}

		private static void Keep(string key, string value)
		{
			StudioSettings.Set(key, value == null ? null : new JSONString(value));
		}
	}
}
