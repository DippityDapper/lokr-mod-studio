using UnityEditor;
using UnityEngine;

namespace Lokr.Studio.Editor
{
	/// <summary>Imports the default theme's pictures (Resources/StudioTheme) as the theme draws them: at their own size (not scaled to a power of two), uncompressed, without mipmaps and clamped, so the sprites StudioTheme makes from them stay sharp.</summary>
	internal sealed class StudioThemeImport : AssetPostprocessor
	{
		/// <summary>The folder whose pictures this imports.</summary>
		public const string Folder = "/Resources/StudioTheme/";

		private void OnPreprocessTexture()
		{
			if (!assetPath.Replace('\\', '/').Contains(Folder))
			{
				return;
			}
			TextureImporter importer = (TextureImporter)assetImporter;
			importer.textureType = TextureImporterType.Default;
			importer.npotScale = TextureImporterNPOTScale.None;
			importer.mipmapEnabled = false;
			importer.textureCompression = TextureImporterCompression.Uncompressed;
			importer.alphaIsTransparency = true;
			importer.wrapMode = TextureWrapMode.Clamp;
			importer.filterMode = FilterMode.Bilinear;
		}
	}
}
