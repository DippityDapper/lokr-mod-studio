using Lokr.Kit;

namespace Example.KitTools
{
	/// <summary>A kit module a mod carries for the modders building on it: in the tools project it loads with the kit's own.</summary>
	public sealed class KitToolsExampleModule : KitModule
	{
		public override string Id => "example.kittools";

		public override void Initialize(KitContext context)
		{
		}
	}
}
