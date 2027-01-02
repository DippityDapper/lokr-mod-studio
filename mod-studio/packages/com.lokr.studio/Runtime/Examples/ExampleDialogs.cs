using System;
using System.Linq;

namespace Lokr.Studio.Examples
{
	/// <summary>An Example made from a New… dialog (An Example): the making started (unless one is still being made), the dialog shown again while it runs (Making…), then what it made opened on its screen with the dialog's made event (from: example), or the dialog shown again with why it couldn't be made.</summary>
	public static class ExampleDialogs
	{
		/// <summary>Starts an Example from a dialog and opens what it made once made; why it can't (or couldn't, when it ran at once), or null.</summary>
		public static string Make(StudioApp app, StudioPage dialog, ref ExampleMaking making, Func<ExampleMaking> start, Action open, string made, params (string name, object value)[] details)
		{
			if (making != null && !making.Done)
			{
				return StudioText.Get("examples.making");
			}
			ExampleMaking now = start();
			making = now;
			app?.ShowDialog(dialog);
			ExampleAdventures.Run(app, now, done =>
			{
				if (done.Problem != null)
				{
					app?.ShowDialog(dialog);
					return;
				}
				app?.CloseDialog();
				open();
				StudioEvents.Raise(made, details.Concat(new[] { ("from", (object)"example") }).ToArray());
			});
			return now.Done ? now.Problem : null;
		}
	}
}
