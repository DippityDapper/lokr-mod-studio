using System;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Share
{
	/// <summary>A mod's latest upload to a server, as the server last told it (source/studio/publish.json, which the zip leaves out): the server, the upload's id, the version, its state (waiting, approved, rejected, taken down, revoked) with the reviewer's reason, and when it was received and last changed.</summary>
	public sealed class PublishRecord
	{
		/// <summary>The server it was sent to.</summary>
		public string Server;

		/// <summary>The upload's id on that server.</summary>
		public string Id;

		/// <summary>The version sent.</summary>
		public string Version;

		/// <summary>The state the server last told.</summary>
		public string State;

		/// <summary>The reviewer's reason, or "".</summary>
		public string Reason = "";

		/// <summary>When the server received it (UTC).</summary>
		public string Received = "";

		/// <summary>When its state last changed (UTC).</summary>
		public string Time = "";

		/// <summary>A mod's record's file.</summary>
		public static string PathOf(string modRoot)
		{
			return Path.Combine(modRoot, "source", "studio", "publish.json");
		}

		/// <summary>Whether text has the form of an upload's id.</summary>
		public static bool IsId(string id)
		{
			return !string.IsNullOrEmpty(id) && id.Length <= 64 && id.All(c => c == '-' || c < 128 && char.IsLetterOrDigit(c));
		}

		/// <summary>A server's answer about an upload, or null when it isn't one.</summary>
		public static PublishRecord From(JSONNode node, string server)
		{
			if (node == null || !node.IsObject || !node.HasKey("id") || !node.HasKey("state") || !IsId(node["id"].Value))
			{
				return null;
			}
			return new PublishRecord
			{
				Server = server,
				Id = node["id"].Value,
				Version = Word(node, "version"),
				State = Word(node, "state"),
				Reason = Word(node, "reason"),
				Received = Word(node, "received"),
				Time = Word(node, "time")
			};
		}

		/// <summary>A mod's latest upload, or null.</summary>
		public static PublishRecord Read(string modRoot)
		{
			string path = PathOf(modRoot);
			try
			{
				if (!File.Exists(path))
				{
					return null;
				}
				JSONNode node = JSONNode.Parse(File.ReadAllText(path));
				return From(node, node == null ? null : Word(node, "server"));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE " + path + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>Keeps it for a mod (a note only: a failure to write it is logged).</summary>
		public void Save(string modRoot)
		{
			string path = PathOf(modRoot);
			try
			{
				JSONObject node = new JSONObject();
				node["server"] = Server ?? "";
				node["id"] = Id;
				node["version"] = Version ?? "";
				node["state"] = State ?? "";
				node["reason"] = Reason ?? "";
				node["received"] = Received ?? "";
				node["time"] = Time ?? "";
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, node.ToString(2) + "\n");
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE " + path + " couldn't be written: " + exception.Message);
			}
		}

		private static string Word(JSONNode node, string key)
		{
			return node.HasKey(key) && !node[key].IsNull ? PublishWords.Plain(node[key].Value) : "";
		}
	}
}
