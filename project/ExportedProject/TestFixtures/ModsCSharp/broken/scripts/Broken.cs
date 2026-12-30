namespace FixtureMods
{
	/// <summary>Doesn't compile: the method returns a name that doesn't exist.</summary>
	public static class Broken
	{
		public static int Value()
		{
			return notDeclared;
		}
	}
}
