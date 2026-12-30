using System;
using System.Collections.Generic;
using System.IO;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>Sharp pixels as the game reads them (content API 3.26, ModPictureFilter): a look's, a stage's or a particle layer's "filter" ("point": each picture pixel a sharp square, for pixel art; "smooth": blended), else its mod's mod.json "filter", else smooth. A picture's own choice is written only where it differs from what it would follow.</summary>
	public static class SharpPixels
	{
		/// <summary>The setting's name in every file that has it.</summary>
		public const string Key = ModPictureFilter.Key;

		/// <summary>A "filter" value as a choice: true for "point", false for "smooth", null for none or another word.</summary>
		public static bool? Read(object value)
		{
			return value is string word && (word == ModPictureFilter.Point || word == ModPictureFilter.Smooth) ? word == ModPictureFilter.Point : (bool?)null;
		}

		/// <summary>A choice as the file writes it.</summary>
		public static string Word(bool sharp)
		{
			return sharp ? ModPictureFilter.Point : ModPictureFilter.Smooth;
		}

		/// <summary>Whether a mod's mod.json asks for all its pictures drawn sharp ("filter": "point"); false when it says otherwise, nothing, or can't be read.</summary>
		public static bool ModDefault(string modRoot)
		{
			try
			{
				string path = Path.Combine(modRoot ?? "", StudioMods.ManifestFile);
				return File.Exists(path) && JSONNode.Parse(File.ReadAllText(path))[Key]?.Value == ModPictureFilter.Point;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is FormatException || exception is ArgumentException)
			{
				return false;
			}
		}

		/// <summary>The content API version that reads "filter" on looks, stages, particle files, images and mod.json: a mod with any of them needs a game of 3.26 or newer (an older game refuses the key).</summary>
		public const int SinceMajor = 3;

		/// <summary>The minor number of that version.</summary>
		public const int SinceMinor = 26;

		/// <summary>Whether a file's text says Sharp pixels anywhere ("filter": "point" or "smooth" on any of its objects: a look, its stages, a particle file's systems); false when it isn't JSON.</summary>
		public static bool In(string text)
		{
			try
			{
				return Says(ArtJson.Parse(text ?? ""));
			}
			catch (ArtJsonException)
			{
				return false;
			}
		}

		private static bool Says(object value)
		{
			if (value is ArtJsonObject json)
			{
				foreach (string key in json.Keys)
				{
					if (key == Key && Read(json.Get(key)).HasValue || Says(json.Get(key)))
					{
						return true;
					}
				}
			}
			else if (value is List<object> list)
			{
				foreach (object item in list)
				{
					if (Says(item))
					{
						return true;
					}
				}
			}
			return false;
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.26 when it names an older version or none, as Sharp pixels were just written into one of its files (an older game would refuse that file; it now says the mod needs a newer game); whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsApi(string modRoot)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string problem);
			if (manifest == null || !manifest.NeedApi(SinceMajor, SinceMinor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARP couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			UnityEngine.Debug.Log("STUDIO_SHARP " + modRoot + " gameApi raised to " + SinceMajor + "." + SinceMinor + " (Sharp pixels)");
			return true;
		}

		/// <summary>A picture's own choice after it is turned to shown: none when that is what it follows anyway (its file's or its mod's), else shown.</summary>
		public static bool? Own(bool shown, bool follows)
		{
			return shown == follows ? (bool?)null : shown;
		}
	}
}
