using Ironhide.Legends.Model.Content;

/// <summary>Writes to the game's log through ModLog when it loads, a line and a debug detail (GameLogTests).</summary>
public static class FixtureLog
{
	/// <summary>Logs once per mod configuration.</summary>
	[ModInit]
	public static void Init()
	{
		ModLog.Info("hello from the fixture");
		ModLog.Debug("detail from the fixture");
	}

	/// <summary>Fails on purpose: an exception from a mod's C# while the game runs (ModErrorsTests).</summary>
	public static void Fail()
	{
		throw new System.InvalidOperationException("the fixture failed on purpose");
	}
}
