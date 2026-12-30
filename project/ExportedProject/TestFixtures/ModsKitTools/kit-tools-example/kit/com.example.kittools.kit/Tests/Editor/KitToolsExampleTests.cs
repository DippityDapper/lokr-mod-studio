using System.Linq;
using Lokr.Kit;
using NUnit.Framework;

/// <summary>A mod's kit tools in the tools project (Mods/&lt;mod&gt;/kit/&lt;package&gt;/): its module loads with the kit's, and its tests run with them.</summary>
public class KitToolsExampleTests
{
	[Test]
	public void TheModsKitModuleLoads()
	{
		Kit.Reload();
		Assert.IsTrue(Kit.Registry.Modules.Any(m => m.id == "example.kittools" && m.Loaded), string.Join(", ", Kit.Registry.Modules.Select(m => m.id)));
	}
}
