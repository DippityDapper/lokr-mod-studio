using System.Collections.Generic;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>A look's settings Mod Studio keeps as their JSON text rather than modelling them (LookDraft.Kept, ParticleDraft.Kept: a draw order, an event of the modder's own), read and set in place by key, so what is kept is written back where it was in the file.</summary>
	public static class KeptSettings
	{
		/// <summary>A kept setting's value as the file has it (a number as a double, a text as a string, ...), or null when it isn't kept or can't be read.</summary>
		public static object Get(List<KeyValuePair<string, string>> kept, string key)
		{
			foreach (KeyValuePair<string, string> setting in kept)
			{
				if (setting.Key == key)
				{
					try
					{
						return ArtJson.Parse(setting.Value);
					}
					catch (ArtJsonException)
					{
						return null;
					}
				}
			}
			return null;
		}

		/// <summary>Sets a kept setting to a value (a double, string or bool), in its place when it is kept already, else at the end; null takes it out.</summary>
		public static void Set(List<KeyValuePair<string, string>> kept, string key, object value)
		{
			int at = kept.FindIndex(k => k.Key == key);
			if (value == null)
			{
				if (at >= 0)
				{
					kept.RemoveAt(at);
				}
				return;
			}
			KeyValuePair<string, string> made = new KeyValuePair<string, string>(key, ArtJson.Write(value).TrimEnd('\n'));
			if (at >= 0)
			{
				kept[at] = made;
			}
			else
			{
				kept.Add(made);
			}
		}
	}
}
