namespace Ironhide.Legends.Model.Content
{
	/// <summary>Which effect names are FXMegas. The game tells its own by "Mega" in the name (AttachEffectAction plays any other name as a simple Resources effect), but a mod's effect can be named anything: a sprite effect's fx.json folder, a particle file, a variant, or an effect in a mod's scenario bundle.</summary>
	public static class ModEffectNames
	{
		/// <summary>Whether the game plays this effect name as an FXMega: "Mega" in it, as the game's own, or one of the mods' effects.</summary>
		public static bool IsMega(string name)
		{
			return !string.IsNullOrEmpty(name) && (name.Contains("Mega") || IsModEffect(name));
		}

		/// <summary>Whether a loaded mod has an effect of this name: a sprite effect (fx.json), a particle file, a variant, or a prefab in its scenario bundle.</summary>
		public static bool IsModEffect(string name)
		{
			return ModNamedFiles.Particles.Has(name) || ModVariants.Has(name) || ModAssets.TryGetFolder("scenario", name, ModAssets.FxFile, out ModAssets.FolderAsset _) || ModBundles.Has("scenario", name);
		}
	}
}
