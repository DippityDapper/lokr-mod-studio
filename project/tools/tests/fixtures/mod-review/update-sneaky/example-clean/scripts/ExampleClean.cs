using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;

namespace Mods.ExampleClean
{
	[ContentHooks]
	public static class ExampleClean
	{
		[ModInit]
		public static void Init()
		{
			ModLog.Info("example-clean ready");
		}

		public static object Answer()
		{
			return 42 + Helpers.Count();
		}
	}
}
