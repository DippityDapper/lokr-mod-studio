namespace Ironhide.Legends.Model.RandomProviders
{
	/// <summary>The random provider factory the game makes its unseeded and seeded sources with (the platform's, PlatformManager.RandomProviderFactory, forwards here).</summary>
	public static class RandomProviderFactories
	{
		public static IRandomProviderFactory Game { get; set; } = new SystemRandomProviderFactory();
	}
}
