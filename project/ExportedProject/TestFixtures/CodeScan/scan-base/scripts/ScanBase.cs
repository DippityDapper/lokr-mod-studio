namespace Mods.ScanBase
{
	public static class ScanBaseHelpers
	{
		public static string Read(string path)
		{
			return System.IO.File.ReadAllText(path);
		}
	}
}
