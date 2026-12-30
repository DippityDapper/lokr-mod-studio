using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One of the program's screens (or a dialog over one): it lays itself out in the rectangle it is given, from the theme's pieces (Ui).</summary>
	public abstract class StudioPage
	{
		/// <summary>What the window's bar says it is.</summary>
		public abstract string Title { get; }

		/// <summary>Lays the page out in its rectangle (the window below the bar, or the dialog's panel), with the app to go to other pages.</summary>
		public abstract void Build(RectTransform page, StudioApp app);

		/// <summary>The widest a page's rectangle gets, in canvas units, centred in a wider window (StudioApp.Show, WidthCap): a page of lines to read sets it (StudioApp.ReadingWidth) so they don't run too wide in a large canvas; 0, the default, gives the whole width under the bar (a page laying out columns of its own, which take the room).</summary>
		public virtual float MostWidth => 0f;

		/// <summary>The part across the page's top that keeps the page's whole width while a tutorial's card is docked beside it (the card's column starting under it), or null for none: the column then runs from the page's top.</summary>
		public virtual RectTransform DockHead => null;

		/// <summary>Whether a tutorial's card docks in its column beside this page as soon as it shows on it, even where a floating card would find a free place (a page several steps follow one another on, with a stage or columns a floating card would wander over), so the card stays in one place.</summary>
		public virtual bool DocksCard => false;

		/// <summary>A tutorial's card docked in a column this many canvas units wide at the window's right edge (0: no longer), its step pointing at the part of an anchor id (null: none): a page short of room beside the column may fold a column of its own the step doesn't point into, so what it shows keeps the width it reads at. Returns whether the page keeps the column clear itself under its DockHead; else the page's area ends before the column (StudioApp.KeepRightClear).</summary>
		public virtual bool Docked(float units, string pointed)
		{
			return false;
		}
	}

	/// <summary>A page of one mod (its page, the workbench, the ability screen, the effects screen), so what isn't on the page (a tutorial's card) knows the mod open.</summary>
	public interface IModPage
	{
		/// <summary>The mod's folder (full path).</summary>
		string ModRoot { get; }
	}
}
