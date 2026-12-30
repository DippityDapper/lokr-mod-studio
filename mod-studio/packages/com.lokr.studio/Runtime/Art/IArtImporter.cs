using System.Collections.Generic;

namespace Lokr.Studio.Art
{
	/// <summary>Something that reads an art source into a mod and can read it again after its files change (ArtImporter for a unit's flipbook, LookArt for an effect's or projectile's frames, Repaint.RepaintImporter for a repaint of a game body), so one ArtWatcher keeps any of them live.</summary>
	public interface IArtImporter
	{
		/// <summary>The source read (a file or a folder), as a full path.</summary>
		string Source { get; }

		/// <summary>Reads the whole source again and writes what it makes.</summary>
		ArtImportReport Import();

		/// <summary>Reads again what holds a changed file (everything when changed is null) and writes; null when a file can't be read yet and this isn't the last try.</summary>
		ArtImportReport Import(ICollection<string> changed, bool lastTry);
	}
}
