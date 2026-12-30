namespace Ironhide.Legends.Model.Content
{
	/// <summary>What mods' content code reads of the game that only the reconstruction's own classes have (whether the definitions are read yet, a bundle's asset found without an error logged, a game view's animation controllers), as ModFlipbooks, ModAssets and ModVariantLooks read it: on the classes here, beside them in the Steam game's mod loader (its own GameParts).</summary>
	public static class GameParts
	{
		/// <summary>Whether the unit and ability definitions are read already (UnityDefinitionsParser.Loaded, AbilitiesDefinitions.Loaded).</summary>
		public static bool DefinitionsLoaded => Ironhide.Legends.Model.Game.Units.UnityDefinitionsParser.Loaded && Ironhide.Legends.Model.Game.Units.Abilities.AbilitiesDefinitions.Loaded;

		/// <summary>A game unit view's animation controllers by name (a unit kind's; a mod's variant of one, the view it is made from), each with the rig animation it plays (null: an effect or a wait, not the rig's), as its exported timelines give them; null for a view the game hasn't or a mod's bundle replaces.</summary>
		public static System.Collections.Generic.IReadOnlyDictionary<string, string> ViewAnimations(string kind)
		{
			string root = ModVariants.Root(kind);
			if (string.IsNullOrEmpty(root) || ModBundles.Has("units", root))
			{
				return null;
			}
			Ironhide.Legends.Model.Game.Simulation.UnitAnimationTimelines timelines = Ironhide.Legends.Model.Game.Simulation.UnitAnimationTimelines.Load(root);
			if (timelines == null)
			{
				return null;
			}
			System.Collections.Generic.Dictionary<string, string> controllers = new System.Collections.Generic.Dictionary<string, string>();
			foreach (Ironhide.Legends.Model.Game.Simulation.AnimationControllerTimeline controller in timelines.controllers)
			{
				if (!string.IsNullOrEmpty(controller.name))
				{
					controllers[controller.name] = controller.controllerType == Ironhide.Legends.Model.Game.Simulation.AnimationControllerTimeline.ExoType ? controller.sequenceName : null;
				}
			}
			return controllers;
		}

		/// <summary>An asset by bundle and name from where the game loads one, mods' first (AssetBundleManager.FindAsset), or null, logging nothing.</summary>
		public static T FindAsset<T>(string bundle, string name) where T : UnityEngine.Object
		{
			return Ironhide.AssetBundles.AssetBundleManager.FindAsset<T>(bundle, name, out string _);
		}
	}
}
