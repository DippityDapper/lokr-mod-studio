using System.IO;

namespace Mods.ScanHidden
{
	public static class ScanHiddenFiles
	{
		public static FileStream OpenIt()
		{
			return new FileStream("a.txt", FileMode.Open);
		}

#line 1 "Elsewhere.cs"
		public static int Moved()
		{
			return System.IO.Directory.Exists("b") ? 1 : 0;
		}
	}
}
