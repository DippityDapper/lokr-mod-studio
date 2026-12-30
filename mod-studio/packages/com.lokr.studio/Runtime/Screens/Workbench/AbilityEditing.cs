using System;

namespace Lokr.Studio
{
	/// <summary>What the workbench asks the ability editor for: an ability of a mod to edit (its id), or a new one (null), tried by a caster (a unit id the stage and the rules know), and what to do with the saved ability's id when the editor is done (null when it was left without saving).</summary>
	public sealed class AbilityEditRequest
	{
		/// <summary>The mod folder the ability is saved in (full path).</summary>
		public string ModFolder;

		/// <summary>The ability's id, or null for a new one.</summary>
		public string AbilityId;

		/// <summary>The unit that tries it on the editor's stage (the workbench's character at the level shown).</summary>
		public string CasterUnit;

		/// <summary>Called with the saved ability's id when the editor is done, or null when nothing was saved.</summary>
		public Action<string> Done;
	}

	/// <summary>The seam between the character workbench and the ability editor: the workbench calls Open with a request for "+ New ability" and a card's Edit; the ability editor sets Open when it is built. While Open is null the workbench says the editor is coming.</summary>
	public static class AbilityEditing
	{
		/// <summary>Opens the ability editor for a request, or null while there is none.</summary>
		public static Action<AbilityEditRequest> Open;

		/// <summary>Whether an ability editor is there to open.</summary>
		public static bool Available => Open != null;
	}
}
