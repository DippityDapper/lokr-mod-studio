using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio
{
	/// <summary>What a new content set can take from the game's own (StudioContent.Game) instead of making again, when its mods carry no C#: the content registry (the extension points found by attribute, ContentRegistry), whose first use in a set scans every type of every loaded assembly (most of a full ability parse, about 0.8 s in the editor) and finds only the game's own when no mod brings code. The registry's state is put into the new set by reflection (ContentSet keeps each class's state in a private table); a set whose mods carry C# scans its own.</summary>
	public static class ContentShares
	{
		private static readonly Type RegistryState = typeof(ContentRegistry).GetNestedType("ContentState", BindingFlags.NonPublic);

		private static readonly FieldInfo States = typeof(ContentSet).GetField("states", BindingFlags.NonPublic | BindingFlags.Instance);

		private static readonly MethodInfo Of = typeof(ContentSet).GetMethod("Of");

		/// <summary>Whether a loaded mod of the content set in use carries C# (scripts or assemblies, at its root or in a package).</summary>
		public static bool ModsCarryCode()
		{
			foreach (ModPack mod in ContentFileSystem.Mods.Where(m => m.Loaded))
			{
				foreach (string folder in ModFolders.In(mod.root, ModFolders.Scripts).Concat(ModFolders.In(mod.root, ModFolders.Assemblies)))
				{
					if (Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any())
					{
						return true;
					}
				}
			}
			return false;
		}

		/// <summary>Gives a new set the game's content registry, scanned once a session, unless its mods carry C# or it has a registry of its own already; whether it did.</summary>
		public static bool Registry(ContentSet set)
		{
			if (RegistryState == null || States == null || Of == null || set == StudioContent.Game)
			{
				return false;
			}
			IDictionary states = (IDictionary)States.GetValue(set);
			using (ContentSet.Use(set))
			{
				if (states.Contains(RegistryState) || ModsCarryCode())
				{
					return false;
				}
			}
			object scanned;
			using (ContentSet.Use(StudioContent.Game))
			{
				_ = ContentRegistry.AbilityActionTypes;
				scanned = Of.MakeGenericMethod(RegistryState).Invoke(StudioContent.Game, null);
			}
			lock (states)
			{
				states[RegistryState] = scanned;
			}
			return true;
		}
	}
}
