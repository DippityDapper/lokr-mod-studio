using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Actions copied in the advanced view, to paste into another list or another ability: the copied action's JSON (an item of an action list, as the file writes it), kept by the program and put on the system's clipboard, so it pastes into another ability, another Mod Studio or a text editor, and an action's JSON copied from a file pastes back.</summary>
	public static class AdvancedClipboard
	{
		private static string kept;

		/// <summary>Copies an action's item (or a list of them) to the clipboard.</summary>
		public static void Copy(OrderedJson item)
		{
			if (item == null)
			{
				return;
			}
			kept = item.ToString();
			try
			{
				GUIUtility.systemCopyBuffer = kept;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVANCED the system's clipboard couldn't be written: " + exception.Message);
			}
		}

		/// <summary>The actions on the clipboard, read by a format's actions (the content set in use's when null): the system's when it holds an action's JSON (one item, or a list of them), else the program's last copy; empty when neither does.</summary>
		public static List<OrderedJson> Actions(AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			string system = null;
			try
			{
				system = GUIUtility.systemCopyBuffer;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVANCED the system's clipboard couldn't be read: " + exception.Message);
			}
			foreach (string text in new[] { system, kept })
			{
				List<OrderedJson> read = Read(text, format);
				if (read.Count > 0)
				{
					return read;
				}
			}
			return new List<OrderedJson>();
		}

		/// <summary>The actions a text holds as JSON: an item of an action list ({"Name": {...}} of an action the format has, switched off or not) or a list of only such items; empty otherwise.</summary>
		public static List<OrderedJson> Read(string text, AdvancedFormat format)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return new List<OrderedJson>();
			}
			OrderedJson json;
			try
			{
				json = OrderedJson.Parse(text);
			}
			catch (FormatException)
			{
				return new List<OrderedJson>();
			}
			List<OrderedJson> items = json.IsArray ? json.Items.ToList() : new List<OrderedJson> { json };
			bool actions = items.Count > 0 && items.All(i => i.IsObject && i.Members.Count == 1 && format.Action(i.Members[0].Key) != null);
			return actions ? items.Select(i => i.Detached()).ToList() : new List<OrderedJson>();
		}
	}
}
