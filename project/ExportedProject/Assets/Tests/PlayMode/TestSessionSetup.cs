using NUnit.Framework;

/// <summary>Runs once before any test in this assembly: the player's own mod choices (mod-settings.json) are never read or written by tests.</summary>
[SetUpFixture]
public class TestSessionSetup
{
	[OneTimeSetUp]
	public void IsolateModSettings()
	{
		GameDiagnostics.IsolateModSettings();
	}
}
