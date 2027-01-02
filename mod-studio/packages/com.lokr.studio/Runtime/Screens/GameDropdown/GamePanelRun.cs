using System.Linq;
using TMPro;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Game panel's run, followed (protocol 5): under where the game is, outside a fight, the run's last events the game told (a run started with its seed, each node or stop reached with its quest, the run won or lost), the newest last.</summary>
	public sealed partial class GamePanel
	{
		/// <summary>How many of the run's events the panel shows.</summary>
		public const int RunShown = 5;

		/// <summary>The run's events the panel shows for a frame (the last RunShown, outside a fight), in words, the oldest first.</summary>
		private static string[] RunLines(Frame frame)
		{
			if (!frame.Connected || ShowsFight(frame) || frame.RunEvents.Count == 0)
			{
				return new string[0];
			}
			return frame.RunEvents.Skip(System.Math.Max(0, frame.RunEvents.Count - RunShown)).Select(GameWords.RunEvent).ToArray();
		}

		/// <summary>What the run's part of the panel shows, for its shape: how many lines.</summary>
		private static string RunShape(Frame frame)
		{
			return RunLines(frame).Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>The run's part: a heading and its events' lines, each kept in step with the link (nothing when the game told none, or in a fight).</summary>
		private void BuildRun(Frame frame)
		{
			string[] lines = RunLines(frame);
			if (lines.Length == 0)
			{
				return;
			}
			Divider();
			TextMeshProUGUI heading = Ui.Text(content, StudioText.Get("game.run.title"), HeadingSize, true, "text", TextAlignmentOptions.MidlineLeft);
			heading.name = "Run heading";
			for (int i = 0; i < lines.Length; i++)
			{
				int index = i;
				TextMeshProUGUI words = Ui.Text(content, lines[i], NoteSize, false, i == lines.Length - 1 ? "text" : "muted");
				words.name = "Run line";
				LayoutElement size = Ui.Size(words);
				size.minHeight = LineHeight(words);
				binders.Add(f =>
				{
					string[] now = RunLines(f);
					if (index < now.Length)
					{
						words.text = now[index];
					}
				});
			}
		}

		/// <summary>One of the run's events: the panel shown again.</summary>
		private void RunHappened(RunEvent happened)
		{
			if (this == null)
			{
				return;
			}
			Refresh();
		}
	}
}
