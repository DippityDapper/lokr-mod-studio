namespace Lokr.Studio
{
	/// <summary>The program's setting for the ability screen's view picked last (its Sentence, Advanced and Flow chips).</summary>
	public static partial class StudioSettings
	{
		/// <summary>The sentence view's name in the setting.</summary>
		public const string ViewSentence = "sentence";

		/// <summary>The advanced view's name in the setting.</summary>
		public const string ViewAdvanced = "advanced";

		/// <summary>The flow view's name in the setting.</summary>
		public const string ViewFlow = "flow";

		/// <summary>The key of the view picked last.</summary>
		private const string AbilityViewKey = "abilityView";

		/// <summary>The ability screen's view picked last by its chip (ViewSentence, ViewAdvanced or ViewFlow), or null when none was: the screen opened on one of the mod's abilities shows it (an ability beyond the sentence still opens in Advanced, a new one in the sentence); kept in the file only when it isn't the sentence; setting it saves the file.</summary>
		public static string AbilityView
		{
			get
			{
				string view = Settings.HasKey(AbilityViewKey) ? Settings[AbilityViewKey].Value : null;
				return view == ViewAdvanced || view == ViewFlow ? view : null;
			}
			set
			{
				if (value == ViewAdvanced || value == ViewFlow)
				{
					Settings[AbilityViewKey] = value;
				}
				else
				{
					Settings.Remove(AbilityViewKey);
				}
				Save();
			}
		}
	}
}
