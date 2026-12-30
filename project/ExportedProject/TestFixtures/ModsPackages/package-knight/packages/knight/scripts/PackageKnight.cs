using Ironhide.Legends.Model.Content;

/// <summary>The packaged fixture mod's C#, in its package (packages/knight/scripts/): says it loaded (ModPackagesTests, the smoke step "mod package").</summary>
public static class PackageKnight
{
	/// <summary>Logs once per mod configuration.</summary>
	[ModInit]
	public static void Init()
	{
		ModLog.Info("the package knight's C# loaded");
	}
}
