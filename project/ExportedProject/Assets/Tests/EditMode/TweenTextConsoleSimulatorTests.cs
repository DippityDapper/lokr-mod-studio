using NUnit.Framework;
using UnityEngine;

/// <summary>The map book's text reveal (TweenTextConsoleSimulator) with no text to reveal: one that never woke (Awake never runs on an object never active, as on the book's template) on an object with no text counts its text as all shown and starts without throwing, so a reply or continue clicked goes on (MapDialogPlayTests plays the book in the map scene).</summary>
public class TweenTextConsoleSimulatorTests
{
	/// <summary>On an object without a text, Init does nothing and ShowAlltext says all of it is shown.</summary>
	[Test]
	public void WithoutATextAllOfItIsShown()
	{
		GameObject holder = new GameObject("no text");
		holder.SetActive(false);
		try
		{
			TweenTextConsoleSimulator simulator = holder.AddComponent<TweenTextConsoleSimulator>();
			Assert.DoesNotThrow(simulator.Init);
			Assert.IsTrue(simulator.ShowAlltext());
		}
		finally
		{
			Object.DestroyImmediate(holder);
		}
	}
}
