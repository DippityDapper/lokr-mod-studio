using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A mod script's compile results as a card (a C# action's in Advanced, each script's on the mod page): its file, whether the mod's C# compiles as the game compiles it (compiling now, compiles, with warnings, or doesn't with the game leaving all of the mod's C# out), each error and warning with its place and Open at this line, Open in my code editor (ScriptEditors), Show the script (read-only in a code box, each message on its line, kept shown while the program runs) and Show the folder.</summary>
	public static class ScriptCard
	{
		/// <summary>How many messages a card lists before saying how many more.</summary>
		public const int MostMessages = 8;

		/// <summary>The most height of the script's code box, in canvas units.</summary>
		public const float ScriptHeight = 320f;

		/// <summary>How many lines after the first mistake the script is scrolled to show, so the mistake sits above the box's bottom with what follows it.</summary>
		public const int ScrollPast = 5;

		private static readonly HashSet<string> Shown = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Whether a script is shown in its card (by its full path).</summary>
		public static bool IsShown(string file)
		{
			return Shown.Contains(file ?? "");
		}

		/// <summary>Shows a script in its card, or hides it.</summary>
		public static void Show(string file, bool shown)
		{
			if (shown)
			{
				Shown.Add(file);
			}
			else
			{
				Shown.Remove(file);
			}
		}

		/// <summary>Lays a script's card out in parent: the mod's folder and id, the script (from the mod's folder), what it is (heading: "Your C# action", or the file's name), the action it declares (or null), the mod's C# as last compiled (null: not yet), whether a compile runs now; relaid is called after Show or Hide.</summary>
		public static VerticalLayoutGroup Build(Transform parent, string modRoot, string modId, string relative, string heading, ScriptResult result, bool compiling, Action relaid)
		{
			string file = Path.Combine(modRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 10, 12), 6f, "input");
			card.name = "Script " + relative;
			HorizontalLayoutGroup top = Ui.Row(card.transform, 8f, null, "Script heading");
			top.childAlignment = TextAnchor.LowerLeft;
			TextMeshProUGUI title = Ui.Text(top.transform, heading, 18f, true, "text");
			title.richText = false;
			TextMeshProUGUI where = Ui.Text(top.transform, relative, 14f, false, "muted");
			where.richText = false;
			Ui.Size(where, flexibleWidth: 1f);
			ScriptAction action = result?.Actions.FirstOrDefault(a => a.File == relative);
			Status(card.transform, result, relative, compiling);
			List<ScriptMessage> messages = result == null ? new List<ScriptMessage>() : result.Messages.OrderBy(m => m.File == relative ? 0 : 1).ToList();
			foreach (ScriptMessage message in messages.Take(MostMessages))
			{
				Message(card.transform, modRoot, modId, relative, message);
			}
			if (messages.Count > MostMessages)
			{
				AdvancedFields.Note(card.transform, StudioText.Get("csharp.card.more", ("count", messages.Count - MostMessages)), 15f);
			}
			TextMeshProUGUI said = null;
			FlowLayout buttons = SentenceView.Flow(card.transform, "Script buttons");
			buttons.wordGap = 6f;
			ThemedButton open = AdvancedFields.Small(buttons.transform, StudioText.Get("csharp.card.open"), () => Open(modRoot, modId, file, action?.BodyLine ?? 1, said), "slotNumber");
			open.name = "Open script";
			bool shown = IsShown(file);
			ThemedButton show = AdvancedFields.Small(buttons.transform, shown ? StudioText.Get("csharp.card.hide") : StudioText.Get("csharp.card.show"), () =>
			{
				Show(file, !IsShown(file));
				relaid?.Invoke();
			});
			show.name = shown ? "Hide script" : "Show script";
			ThemedButton folder = AdvancedFields.Small(buttons.transform, StudioText.Get("csharp.card.folder"), () =>
			{
				string why = Art.ArtPrograms.Reveal(file);
				if (said != null)
				{
					said.text = why == null ? "" : StudioText.Sentence(why);
				}
			});
			folder.name = "Show script folder";
			said = Ui.Text(card.transform, "", 15f, false, "muted");
			said.name = "Script said";
			said.richText = false;
			if (shown && File.Exists(file))
			{
				CodeBox box = CodeBox.Make(card.transform, new CodeBoxOptions
				{
					Language = CodeLanguage.CSharp,
					Text = Read(file),
					ReadOnly = true,
					Title = relative,
					MostHeight = ScriptHeight,
					LeastLines = 6,
					Tools = true,
					Bigger = true
				});
				box.name = "Script code";
				List<CodeMark> marks = Marks(result, relative);
				box.SetMarks(marks);
				if (marks.Count > 0)
				{
					int place = PlaceOfLine(box.Text, marks.Min(m => m.Line) + ScrollPast);
					box.Later(() => box.ScrollTo(place));
				}
			}
			return card;
		}

		/// <summary>The action of a name an ability's mod's C# declares (as last compiled, compiled now when its files changed), or null (none, or the mod has no C#).</summary>
		public static ScriptAction Own(string modRoot, string name)
		{
			return string.IsNullOrEmpty(modRoot) || ScriptCompile.Sources(modRoot).Count == 0 ? null : ScriptCompile.Of(modRoot)?.Action(name);
		}

		/// <summary>A C# action's card in Advanced (Build, headed "Your C# action"), for the ability's mod as last compiled; refresh lays the view out again.</summary>
		public static void ForAction(Transform content, AdvancedSession session, ScriptAction action, Action refresh)
		{
			string modRoot = session.Editor.ModRoot;
			string modId = StudioMods.Read(modRoot)?.Id;
			Build(content, modRoot, modId, action.File, StudioText.Get("csharp.card.action"), ScriptCompile.Of(modRoot), ScriptWatch.For(modRoot).Busy, refresh);
		}

		/// <summary>The marks of a script's messages in its code box: each at its line and column with its code and words.</summary>
		public static List<CodeMark> Marks(ScriptResult result, string relative)
		{
			if (result == null)
			{
				return new List<CodeMark>();
			}
			return result.In(relative).Where(m => m.Line > 0).Select(m => CodeMark.At(m.Line, m.Column, m.Length, m.Code + ": " + m.Text, m.Level == ScriptLevel.Error ? CodeMarkLevel.Error : CodeMarkLevel.Warning)).ToList();
		}

		/// <summary>Where a line (from 1) starts in a text.</summary>
		public static int PlaceOfLine(string text, int line)
		{
			int place = 0;
			for (int at = 1; at < line && place < text.Length; at++)
			{
				int next = text.IndexOf('\n', place);
				if (next < 0)
				{
					return text.Length;
				}
				place = next + 1;
			}
			return place;
		}

		/// <summary>The status line: compiling, compiles (when, how long), with warnings, or doesn't compile (the game leaving the mod's C# out).</summary>
		private static void Status(Transform card, ScriptResult result, string relative, bool compiling)
		{
			string text;
			string color;
			if (compiling || result == null)
			{
				text = StudioText.Get("csharp.card.compiling");
				color = "muted";
			}
			else if (result.Failed != null)
			{
				text = StudioText.Get("csharp.card.failed", ("why", result.Failed));
				color = "error";
			}
			else if (result.Errors > 0)
			{
				text = StudioText.Plural("csharp.card.errors", result.Errors);
				color = "error";
			}
			else if (result.Warnings > 0)
			{
				text = StudioText.Plural("csharp.card.warnings", result.Warnings, ("time", result.At.ToLocalTime().ToString("HH:mm:ss")));
				color = "slotStatus";
			}
			else
			{
				text = StudioText.Get("csharp.card.compiles", ("time", result.At.ToLocalTime().ToString("HH:mm:ss")));
				color = "ok";
			}
			TextMeshProUGUI status = Ui.Text(card, StudioText.Sentence(text), 16f, true, color);
			status.name = "Script status";
			status.richText = false;
		}

		/// <summary>A message's row: its mark, where it is (the line and column, or another file's) and its words, and Open at this line.</summary>
		private static void Message(Transform card, string modRoot, string modId, string relative, ScriptMessage message)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 8f, null, "Script message");
			row.childAlignment = TextAnchor.UpperLeft;
			bool error = message.Level == ScriptLevel.Error;
			Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(error ? "error" : "slotStatus"));
			Ui.Size(mark, 16f, 16f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			string where = message.File == null ? StudioText.Get("csharp.card.no_place") : message.File == relative ? StudioText.Get("csharp.card.at", ("line", message.Line), ("column", message.Column)) : StudioText.Get("csharp.card.at_file", ("file", message.File), ("line", message.Line));
			TextMeshProUGUI text = Ui.Text(words.transform, StudioText.Get("csharp.card.message", ("where", where), ("text", message.Text), ("code", message.Code)), 15f, false, error ? "error" : "slotStatus");
			text.richText = false;
			if (message.File != null)
			{
				string file = Path.Combine(modRoot, message.File.Replace('/', Path.DirectorySeparatorChar));
				int line = message.Line;
				FlowLayout chips = SentenceView.Flow(words.transform, "Open line");
				ThemedButton open = AdvancedFields.Small(chips.transform, StudioText.Get("csharp.card.open_line"), () => Open(modRoot, modId, file, line, null), "slotNumber", 15f);
				open.name = "Open at line " + line;
			}
		}

		/// <summary>Opens a script at a line in the code editor, saying where under the card (or why not).</summary>
		public static void Open(string modRoot, string modId, string file, int line, TextMeshProUGUI said)
		{
			string why = ScriptEditors.Open(modRoot, modId, file, line, out string used);
			if (said != null)
			{
				said.text = why != null ? StudioText.Sentence(StudioText.Get("csharp.card.open_failed", ("why", why))) : used != null ? StudioText.Sentence(StudioText.Get("csharp.card.opened", ("editor", used))) : StudioText.Sentence(StudioText.Get("csharp.card.opened_default"));
			}
		}

		private static string Read(string file)
		{
			try
			{
				return File.ReadAllText(file).Replace("\r\n", "\n");
			}
			catch (IOException)
			{
				return "";
			}
		}
	}
}
