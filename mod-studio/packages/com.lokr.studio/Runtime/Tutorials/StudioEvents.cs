using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Something the modder did, as the program tells it: its id ("character.created") and its details by name ({"kind": "Hero"}), never words.</summary>
	public sealed class StudioEvent
	{
		/// <summary>An event of an id with these details.</summary>
		public StudioEvent(string id, IReadOnlyDictionary<string, string> details)
		{
			Id = id ?? "";
			Details = details ?? new Dictionary<string, string>();
		}

		/// <summary>What happened: a literal id raised where it happens (StudioEvents).</summary>
		public string Id { get; }

		/// <summary>Its details, name to value.</summary>
		public IReadOnlyDictionary<string, string> Details { get; }

		/// <summary>A detail's value, or null.</summary>
		public string Detail(string name)
		{
			return name != null && Details.TryGetValue(name, out string value) ? value : null;
		}

		/// <summary>The event as the log writes it: its id and details.</summary>
		public override string ToString()
		{
			return Id + (Details.Count == 0 ? "" : " " + string.Join(" ", Details.Select(d => d.Key + "=" + d.Value)));
		}
	}

	/// <summary>The program's events: each place where an action of the modder's is done raises one by a literal id (the tests read the ids and their details' names from the code, so a tutorial names only events there are), and whoever listens (the tutorials, which tick their steps off by them) hears it at once; a listener's failure is logged and never stops the action. Docs: docs/tutorials/README.md.</summary>
	public static class StudioEvents
	{
		/// <summary>The art formats an art.imported or art.updated event's format names.</summary>
		public static readonly IReadOnlyList<string> ArtFormats = new[] { "krita", "aseprite", "photoshop", "png" };

		/// <summary>Raised for each event, as it happens.</summary>
		public static event Action<StudioEvent> Raised;

		/// <summary>The last events raised, newest last (at most Kept), for the log of a capture or a test.</summary>
		public static IReadOnlyList<StudioEvent> Recent => recent;

		/// <summary>How many events Recent keeps.</summary>
		public const int Kept = 50;

		private static readonly List<StudioEvent> recent = new List<StudioEvent>();

		/// <summary>Raises an event of a literal id with these named details (values written as the program writes them everywhere).</summary>
		public static void Raise(string id, params (string name, object value)[] details)
		{
			Dictionary<string, string> named = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((string name, object value) in details ?? new (string, object)[0])
			{
				if (name != null)
				{
					named[name] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
				}
			}
			StudioEvent raised = new StudioEvent(id, named);
			recent.Add(raised);
			if (recent.Count > Kept)
			{
				recent.RemoveAt(0);
			}
			if (Raised == null)
			{
				return;
			}
			foreach (Action<StudioEvent> listener in Raised.GetInvocationList().Cast<Action<StudioEvent>>())
			{
				try
				{
					listener(raised);
				}
				catch (Exception exception)
				{
					Debug.LogError("STUDIO_EVENT a listener failed on " + raised + ": " + exception);
				}
			}
		}

		private static readonly HashSet<string> unusable = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The modder's own art was read from a source (an update with no files: the first reading; with files: read again after they saved it in their art program): art.imported or art.updated, once for each format the source holds; art.unusable instead (its why: the first error, in words) when it was read but can't be used as it is (no idle animation), and art.imported again once a save makes it usable; nothing when it couldn't be read yet.</summary>
		public static void ArtRead(string source, ArtUpdate update)
		{
			if (update == null || update.Report == null)
			{
				return;
			}
			bool saved = update.Files.Count > 0;
			string key = source ?? "";
			ArtNote error = update.Report.Notes.All.FirstOrDefault(n => n.Severity == ArtSeverity.Error);
			if (error != null)
			{
				unusable.Add(key);
				foreach (string format in FormatsOf(source))
				{
					StudioEvents.Raise("art.unusable", ("format", format), ("why", ArtWords.Text(error)));
				}
				return;
			}
			bool usableNow = unusable.Remove(key);
			foreach (string format in FormatsOf(source))
			{
				if (saved)
				{
					StudioEvents.Raise("art.updated", ("format", format));
				}
				if (!saved || usableNow)
				{
					StudioEvents.Raise("art.imported", ("format", format));
				}
			}
		}

		/// <summary>The art formats a source (a file, or a folder of them) holds, of ArtFormats: krita for .kra files, aseprite for Aseprite files, photoshop for Photoshop files, png for PNG frames.</summary>
		public static List<string> FormatsOf(string source)
		{
			List<string> formats = new List<string>();
			if (string.IsNullOrEmpty(source))
			{
				return formats;
			}
			foreach (string file in ArtSources.Files(source))
			{
				string ext = Path.GetExtension(file).ToLowerInvariant();
				string format = ext == ".kra" ? "krita" : ArtSources.AsepriteExtensions.Contains(ext) ? "aseprite" : ArtSources.PhotoshopExtensions.Contains(ext) ? "photoshop" : "png";
				if (!formats.Contains(format))
				{
					formats.Add(format);
				}
			}
			return formats;
		}

		/// <summary>Forgets the recent events (tests).</summary>
		public static void ForgetRecent()
		{
			recent.Clear();
		}
	}
}
