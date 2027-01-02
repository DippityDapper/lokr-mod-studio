using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Share
{
	/// <summary>A mod's tags as Share this mod shows and writes them: what it holds, worked out from the files its zip carries by the game's own rule (ModTags.WorkedOut, the same the game and the server's catalog tool use, so a mod can't be mislabelled), the tags the modder chooses from the game's fixed list (mod.json "tags") and their answer to the mature question (mod.json "mature": gore, nudity or strong language); written into mod.json whole or not at all (ModChange), its other fields kept in their order.</summary>
	public static class ShareTags
	{
		/// <summary>mod.json's key for the chosen tags.</summary>
		public const string TagsKey = "tags";

		/// <summary>mod.json's key for the mature answer.</summary>
		public const string MatureKey = "mature";

		/// <summary>The tags a mod's shared files give (ShareZip.Files, worked out by ModTags.WorkedOut), in the game's order.</summary>
		public static List<string> WorkedOut(string modRoot)
		{
			return ModTags.WorkedOut(ShareZip.Files(modRoot).kept);
		}

		/// <summary>The tags its mod.json chose that the game knows, in the game's order (none when mod.json can't be read).</summary>
		public static List<string> Chosen(string modRoot)
		{
			JSONNode json = Read(modRoot);
			return json != null && json.HasKey(TagsKey) && json[TagsKey].IsArray ? ModTags.ChosenOf(json[TagsKey].Children.Where(t => t.IsString).Select(t => t.Value)) : new List<string>();
		}

		/// <summary>Its answer to the mature question: true, false, or null while mod.json doesn't say.</summary>
		public static bool? Mature(string modRoot)
		{
			JSONNode json = Read(modRoot);
			return json != null && json.HasKey(MatureKey) && json[MatureKey].IsBoolean ? json[MatureKey].AsBool : (bool?)null;
		}

		/// <summary>Chooses a tag or takes it back (one of ModTags.Chosen), written into mod.json at once; null when written, else why not as a sentence.</summary>
		public static string Choose(string modRoot, string tag, bool chosen)
		{
			if (!ModTags.Chosen.Contains(tag))
			{
				return StudioText.Get("share.tags.unknown", ("tag", tag ?? ""));
			}
			List<string> tags = Chosen(modRoot);
			tags.Remove(tag);
			if (chosen)
			{
				tags.Add(tag);
			}
			return Write(modRoot, ModTags.ChosenOf(tags), Mature(modRoot));
		}

		/// <summary>Answers the mature question, written into mod.json at once; null when written, else why not.</summary>
		public static string Answer(string modRoot, bool mature)
		{
			return Write(modRoot, Chosen(modRoot), mature);
		}

		/// <summary>Writes the chosen tags (the key left out when none) and the mature answer (left out when not answered) into mod.json, its other fields as they were; null when written, else why not.</summary>
		public static string Write(string modRoot, IEnumerable<string> chosen, bool? mature)
		{
			string path = Path.Combine(modRoot ?? "", StudioMods.ManifestFile);
			JSONNode json = Read(modRoot);
			if (json == null)
			{
				return StudioText.Get("mods.problem.unreadable", ("file", StudioMods.ManifestFile), ("why", StudioText.Get("mod.settings.not_object")));
			}
			List<string> tags = ModTags.ChosenOf(chosen);
			if (tags.Count == 0)
			{
				json.Remove(TagsKey);
			}
			else
			{
				JSONArray list = new JSONArray();
				foreach (string tag in tags)
				{
					list.Add(tag);
				}
				json[TagsKey] = list;
			}
			if (mature.HasValue)
			{
				json[MatureKey] = new JSONBool(mature.Value);
			}
			else
			{
				json.Remove(MatureKey);
			}
			try
			{
				ModChange.Run(new[] { path }, new string[0], modRoot, change => change.Write(path, json.ToString(2) + "\n"));
				return null;
			}
			catch (Exception exception) when (exception is ModChangeBlocked || exception is ModChangeFailed || ModChange.IsFileProblem(exception))
			{
				return ModChange.Said(exception, modRoot);
			}
		}

		/// <summary>A mod's mod.json as JSON, or null when it is missing or isn't an object.</summary>
		private static JSONNode Read(string modRoot)
		{
			try
			{
				JSONNode json = JSONNode.Parse(File.ReadAllText(Path.Combine(modRoot ?? "", StudioMods.ManifestFile)));
				return json is JSONObject ? json : null;
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
