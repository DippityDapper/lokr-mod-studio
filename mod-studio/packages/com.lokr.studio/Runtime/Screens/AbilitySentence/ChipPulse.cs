using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Makes a sentence's chip that just changed pulse once: it swells and shrinks back while its face fades from the theme's pulse colour to its own, then the pulse takes itself away.</summary>
	public sealed class ChipPulse : MonoBehaviour
	{
		/// <summary>How long a pulse lasts, in seconds.</summary>
		public const float Seconds = 0.7f;

		/// <summary>How much a chip swells at the pulse's height.</summary>
		public const float Swell = 0.12f;

		private Graphic face;

		private Color own;

		private Color flash;

		private float started;

		/// <summary>Starts a pulse on a chip's face.</summary>
		public static ChipPulse Begin(Graphic face)
		{
			ChipPulse pulse = face.gameObject.AddComponent<ChipPulse>();
			pulse.face = face;
			pulse.own = face.color;
			pulse.flash = StudioTheme.Current.ColorOf("pulse");
			pulse.started = Time.unscaledTime;
			pulse.Apply(0f);
			return pulse;
		}

		private void Update()
		{
			StudioFrames.Wake(0.5f);
			float t = (Time.unscaledTime - started) / Seconds;
			if (t >= 1f)
			{
				Apply(1f);
				Destroy(this);
				return;
			}
			Apply(t);
		}

		private void Apply(float t)
		{
			float swell = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * Swell;
			transform.localScale = Vector3.one * (1f + swell);
			if (face != null)
			{
				face.color = Color.Lerp(flash, own, Mathf.SmoothStep(0f, 1f, t));
			}
		}
	}
}
