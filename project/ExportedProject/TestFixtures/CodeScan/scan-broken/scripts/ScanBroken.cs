namespace Mods.ScanBroken
{
	public static class ScanBroken
	{
		public static object Answer()
		{
			return missingName + System.IO.File.Exists("x");
		}
	}
}
