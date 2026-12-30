using System;
using System.Diagnostics;
using System.Linq;
using Ironhide.AssetBundles;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The game's asset bundles the program shows units with (the views and rigs, the hex tile, and the bundles they depend on), loaded from the program's StreamingAssets once a session, as the game loads them at its start.</summary>
	public static class GameBundles
	{
		/// <summary>The bundles: units (the views and rigs) and scenario (the hex tile), and images, stuff and sounds, which they depend on.</summary>
		public static readonly string[] Names = { "images", "stuff", "sounds", "scenario", "units" };

		private static readonly AssetBundle[] Held = new AssetBundle[Names.Length];

		/// <summary>Whether they are loaded: each one Ensure loaded still is (the Editor destroys the bundles a Play-mode session loaded when Play mode ends, so outside Play they count as gone until loaded again).</summary>
		public static bool Loaded => Held.All(bundle => bundle != null);

		/// <summary>Counts each time they were loaded while they weren't (what was taken from them before may be gone with them).</summary>
		public static int Opened { get; private set; }

		/// <summary>How long loading them first took, in milliseconds (0 before).</summary>
		public static double LoadMs { get; private set; }

		/// <summary>Loads them unless they are (a bundle still loaded is kept); throws InvalidOperationException naming a bundle that didn't load.</summary>
		public static void Ensure()
		{
			Stopwatch watch = Stopwatch.StartNew();
			bool was = Loaded;
			AssetBundleManager.SetSourceAssetBundleDirectory("AssetBundles");
			for (int i = 0; i < Names.Length; i++)
			{
				Held[i] = AssetBundleManager.LoadAssetBundle(Names[i]);
				if (Held[i] == null)
				{
					throw new InvalidOperationException("the game's bundle " + Names[i] + " didn't load (is it in StreamingAssets/AssetBundles?)");
				}
			}
			if (!was)
			{
				Opened++;
				if (LoadMs <= 0d)
				{
					LoadMs = watch.Elapsed.TotalMilliseconds;
				}
			}
		}
	}
}
