namespace Lokr.Studio
{
	/// <summary>The seam between the Game panel and the Play test dialog: the panel's Play test calls Open with the app; the dialog sets Open when it is built. While Open is null the panel says Play test is coming.</summary>
	public static class PlayTestOpening
	{
		/// <summary>Opens the Play test dialog over the program, or null while there is none.</summary>
		public static System.Action<StudioApp> Open;
	}
}
