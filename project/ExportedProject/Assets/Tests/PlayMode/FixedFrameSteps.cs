using UnityEngine;

/// <summary>Scene tests' frame stepping: every frame advances exactly 1/60 s of game time and frames aren't capped, so a scene plays as fast as it renders with the same step each frame (workstream X); Restore puts the game's settings back.</summary>
public static class FixedFrameSteps
{
	private static bool on;

	private static int previousCaptureFramerate;

	private static int previousTargetFrameRate;

	public static void Use()
	{
		if (on)
		{
			return;
		}
		previousCaptureFramerate = Time.captureFramerate;
		previousTargetFrameRate = Application.targetFrameRate;
		Time.captureFramerate = 60;
		Application.targetFrameRate = -1;
		on = true;
	}

	public static void Restore()
	{
		if (!on)
		{
			return;
		}
		Time.captureFramerate = previousCaptureFramerate;
		Application.targetFrameRate = previousTargetFrameRate;
		on = false;
	}
}
