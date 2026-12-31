using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A system's drag and drop of files onto the program's window (X11Drop, WinDrop).</summary>
	public interface ISystemDrop : IDisposable
	{
		/// <summary>Whether the program's window is found and takes drops.</summary>
		bool Ready { get; }

		/// <summary>The paths of drops read since it last looked (full paths), or null.</summary>
		List<string> Poll();
	}

	/// <summary>Files and folders dropped on the program's window from the system's file manager, handed to the page that takes them (the import page sets Taker while shown): on Linux through the X server's drag and drop (X11Drop: the window made a drop target on a connection of the program's own), on Windows through Explorer's (WinDrop: the window takes dropped files, their message read by a hook on its thread's messages); on other systems not yet (Supported false, so no page offers it).</summary>
	public sealed class FileDrop : MonoBehaviour
	{
		/// <summary>The X server's drag and drop (SystemOn).</summary>
		public const string X11 = "x11";

		/// <summary>Windows' drag and drop of files (SystemOn).</summary>
		public const string Windows = "windows";

		private static FileDrop instance;

		private ISystemDrop drop;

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

		/// <summary>The system's drag and drop a player takes drops through on a platform (X11 on Linux, Windows on Windows), or null where it has none yet (the editor, macOS).</summary>
		public static string SystemOn(RuntimePlatform platform)
		{
			return platform == RuntimePlatform.LinuxPlayer ? X11 : platform == RuntimePlatform.WindowsPlayer ? Windows : null;
		}

		private void Awake()
		{
			string system = SystemOn(Application.platform);
			drop = system == X11 ? X11Drop.Open() : system == Windows ? (ISystemDrop)WinDrop.Open() : null;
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
