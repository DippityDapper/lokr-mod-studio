using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's own loudness for the sounds it plays here: its name on a line, then On or Muted and the loudness as a stepper, kept for the next time (StudioSettings).</summary>
	public static class VolumeControl
	{
		/// <summary>Lays the control out in a parent.</summary>
		public static void Build(Transform parent)
		{
			Ui.Text(parent, StudioText.Get("sounds.volume.here"), WordsUi.NoteSize, true, "muted");
			FlowLayout row = WordsUi.Chips(parent, "Program volume");
			ThemedButton mute = null;
			TextMeshProUGUI shown = null;
			mute = WordsUi.Choice(row.transform, SoundPlayer.Muted ? StudioText.Get("sounds.volume.muted") : StudioText.Get("sounds.volume.on"), !SoundPlayer.Muted, () =>
			{
				SoundPlayer.Muted = !SoundPlayer.Muted;
				mute.label.text = SoundPlayer.Muted ? StudioText.Get("sounds.volume.muted") : StudioText.Get("sounds.volume.on");
				WorkbenchPage.Face(mute, SoundPlayer.Muted ? ButtonKind.Plain : ButtonKind.Primary);
			});
			mute.name = "Mute";
			float wide = Mathf.Max(mute.label.GetPreferredValues(StudioText.Get("sounds.volume.muted")).x, mute.label.GetPreferredValues(StudioText.Get("sounds.volume.on")).x) + 26f;
			Ui.Size(mute, wide, SentenceView.HeightFor(18f)).minWidth = wide;
			shown = WordsUi.Stepper(row.transform, Percent(), step =>
			{
				SoundPlayer.Volume = Mathf.Clamp01(SoundPlayer.Volume + step * 0.1f);
				shown.text = Percent();
			});
		}

		private static string Percent()
		{
			return StudioText.Get("sounds.percent", ("percent", Mathf.RoundToInt(SoundPlayer.Volume * 100f)));
		}
	}
}
