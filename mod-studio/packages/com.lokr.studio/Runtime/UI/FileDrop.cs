using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Files and folders dropped on the program's window from the system's file manager, handed to the page that takes them (the import page sets Taker while shown): on Linux through the X server's drag and drop (X11Drop: the window made a drop target on a connection of the program's own), where the system has one; elsewhere not yet (Supported false, so no page offers it).</summary>
	public sealed class FileDrop : MonoBehaviour
	{
		private static FileDrop instance;

		private X11Drop drop;

		/// <summary>What takes dropped paths now (full paths), or null: nothing takes them.</summary>
		public static Action<IEnumerable<string>> Taker;

		/// <summary>Whether this program's window takes drops (the system's drag and drop is there and the window was made a drop target).</summary>
		public static bool Supported => instance != null && instance.drop != null && instance.drop.Ready;

		/// <summary>Starts taking drops on the program's window, once (the player only: the editor's window has its own).</summary>
		public static void Start(GameObject host)
		{
			if (instance != null || Application.isEditor || Application.isBatchMode)
			{
				return;
			}
			instance = host.AddComponent<FileDrop>();
		}

		private void Awake()
		{
			if (Application.platform == RuntimePlatform.LinuxPlayer)
			{
				drop = X11Drop.Open();
			}
		}

		private void Update()
		{
			if (drop == null)
			{
				return;
			}
			List<string> dropped = drop.Poll();
			if (dropped != null && dropped.Count > 0)
			{
				Debug.Log("STUDIO_DROP " + dropped.Count + " path(s) dropped" + (Taker == null ? ", nothing takes them here" : ""));
				Taker?.Invoke(dropped);
			}
		}

		private void OnDestroy()
		{
			drop?.Dispose();
			drop = null;
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
