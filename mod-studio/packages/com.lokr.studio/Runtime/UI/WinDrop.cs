using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Windows' drag and drop of files for the Windows player's window (Unity's own never takes drops): the window is marked as taking dropped files (shell32's DragAcceptFiles), and the WM_DROPFILES each drop from Explorer posts to it is read by a hook on the messages of the program's main thread, which pumps the window's (WH_GETMESSAGE): its paths read (DragQueryFileW), the drop let go (DragFinish) and the message emptied (WM_NULL) before the window's own procedure gets it; Poll hands each drop's paths over. Plain P/Invoke into user32, shell32 and kernel32, no plugin.</summary>
	public sealed class WinDrop : ISystemDrop
	{
		/// <summary>The hook on the messages a thread takes from its queue (WH_GETMESSAGE).</summary>
		private const int GetMessageHook = 3;

		/// <summary>The message a drop of files posts to its window (WM_DROPFILES).</summary>
		public const uint DropFiles = 0x0233;

		/// <summary>The message that does nothing (WM_NULL), put in place of a drop read.</summary>
		public const uint NoMessage = 0;

		/// <summary>A hook's wParam when the message is taken off the queue (PM_REMOVE), not only looked at.</summary>
		public const int TakenOff = 1;

		/// <summary>DragQueryFileW's index asking how many files a drop holds.</summary>
		private const uint HowMany = 0xFFFFFFFF;

		/// <summary>The class of the Unity player's window.</summary>
		private const string PlayerWindowClass = "UnityWndClass";

		/// <summary>A hook procedure, as user32 calls it.</summary>
		private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

		/// <summary>A window enumeration callback, as user32 calls it.</summary>
		private delegate bool WindowProc(IntPtr window, IntPtr lParam);

		/// <summary>A message as the hook gets it (MSG).</summary>
		[StructLayout(LayoutKind.Sequential)]
		public struct Message
		{
			public IntPtr Window;

			public uint Id;

			public IntPtr WParam;

			public IntPtr LParam;

			public uint Time;

			public int X;

			public int Y;
		}

		private static readonly HookProc Hook = OnMessage;

		private static readonly WindowProc EachWindow = OnWindow;

		private static readonly int IdOffset = Marshal.OffsetOf(typeof(Message), nameof(Message.Id)).ToInt32();

		private static readonly List<List<string>> waiting = new List<List<string>>();

		private static IntPtr hook;

		private static IntPtr found;

		/// <summary>Reads a drop's paths and lets it go (DragQueryFileW, DragFinish); a test puts its own in place.</summary>
		public static Func<IntPtr, List<string>> Reader = ReadDrop;

		private IntPtr window;

		private float nextLook;

		[DllImport("user32.dll", SetLastError = true)]
		private static extern IntPtr SetWindowsHookExW(int idHook, HookProc proc, IntPtr module, uint threadId);

		[DllImport("user32.dll")]
		private static extern bool UnhookWindowsHookEx(IntPtr hook);

		[DllImport("user32.dll")]
		private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll")]
		private static extern bool EnumThreadWindows(uint threadId, WindowProc proc, IntPtr lParam);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetClassNameW(IntPtr window, StringBuilder name, int most);

		[DllImport("user32.dll")]
		private static extern IntPtr GetActiveWindow();

		[DllImport("kernel32.dll")]
		private static extern uint GetCurrentThreadId();

		[DllImport("shell32.dll")]
		private static extern void DragAcceptFiles(IntPtr window, bool accept);

		[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
		private static extern uint DragQueryFileW(IntPtr drop, uint index, StringBuilder file, uint size);

		[DllImport("shell32.dll")]
		private static extern void DragFinish(IntPtr drop);

		private WinDrop()
		{
		}

		/// <summary>Whether the program's window is found and takes dropped files.</summary>
		public bool Ready => hook != IntPtr.Zero && window != IntPtr.Zero;

		/// <summary>Drops on the program's window, from its main thread, or null where there are none: not the Windows player, or the hook not set.</summary>
		public static WinDrop Open()
		{
			if (Application.platform != RuntimePlatform.WindowsPlayer)
			{
				return null;
			}
			try
			{
				if (hook == IntPtr.Zero)
				{
					hook = SetWindowsHookExW(GetMessageHook, Hook, IntPtr.Zero, GetCurrentThreadId());
				}
				if (hook == IntPtr.Zero)
				{
					Debug.LogWarning("STUDIO_DROP no hook on the window's messages (error " + Marshal.GetLastWin32Error() + "): dropped files aren't taken");
					return null;
				}
				WinDrop drop = new WinDrop();
				drop.Mark();
				return drop;
			}
			catch (Exception problem) when (problem is DllNotFoundException || problem is EntryPointNotFoundException)
			{
				return null;
			}
		}

		/// <summary>Finds the program's window (the player's own, of this thread) and marks it as taking dropped files; looked for again every two seconds until found.</summary>
		private void Mark()
		{
			nextLook = Time.realtimeSinceStartup + 2f;
			found = IntPtr.Zero;
			EnumThreadWindows(GetCurrentThreadId(), EachWindow, IntPtr.Zero);
			window = found != IntPtr.Zero ? found : GetActiveWindow();
			if (window != IntPtr.Zero)
			{
				DragAcceptFiles(window, true);
				Debug.Log("STUDIO_DROP the window takes dropped files (Windows)");
			}
		}

		[AOT.MonoPInvokeCallback(typeof(WindowProc))]
		private static bool OnWindow(IntPtr candidate, IntPtr lParam)
		{
			StringBuilder name = new StringBuilder(64);
			GetClassNameW(candidate, name, name.Capacity);
			if (name.ToString() != PlayerWindowClass)
			{
				return true;
			}
			found = candidate;
			return false;
		}

		[AOT.MonoPInvokeCallback(typeof(HookProc))]
		private static IntPtr OnMessage(int code, IntPtr wParam, IntPtr lParam)
		{
			try
			{
				Take(code, wParam, lParam);
			}
			catch (Exception problem)
			{
				Debug.LogWarning("STUDIO_DROP a drop couldn't be read: " + problem.Message);
			}
			return CallNextHookEx(hook, code, wParam, lParam);
		}

		/// <summary>Takes a drop's message as the hook gets it (code, wParam, a pointer to the message): a drop taken off the queue has its paths read (Reader) and kept for Poll, and is emptied so the window's procedure gets nothing; returns whether it was a drop.</summary>
		public static bool Take(int code, IntPtr wParam, IntPtr lParam)
		{
			if (code < 0 || wParam.ToInt64() != TakenOff || lParam == IntPtr.Zero)
			{
				return false;
			}
			Message message = (Message)Marshal.PtrToStructure(lParam, typeof(Message));
			if (message.Id != DropFiles)
			{
				return false;
			}
			List<string> paths = Kept(Reader(message.WParam));
			Marshal.WriteInt32(lParam, IdOffset, (int)NoMessage);
			lock (waiting)
			{
				waiting.Add(paths);
			}
			return true;
		}

		/// <summary>The paths of the drops taken since it was last asked, in order, each once (null when none).</summary>
		public static List<string> TakeWaiting()
		{
			lock (waiting)
			{
				if (waiting.Count == 0)
				{
					return null;
				}
				List<string> all = Kept(waiting.SelectMany(p => p));
				waiting.Clear();
				return all;
			}
		}

		/// <summary>A drop's paths as they are handed over: blank ones left out, each once (Windows' paths match whatever their case), in order.</summary>
		public static List<string> Kept(IEnumerable<string> paths)
		{
			List<string> kept = new List<string>();
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string path in paths ?? Enumerable.Empty<string>())
			{
				string trimmed = (path ?? "").Trim('\0', ' ');
				if (trimmed.Length > 0 && seen.Add(trimmed))
				{
					kept.Add(trimmed);
				}
			}
			return kept;
		}

		private static List<string> ReadDrop(IntPtr drop)
		{
			List<string> paths = new List<string>();
			uint count = DragQueryFileW(drop, HowMany, null, 0);
			for (uint i = 0; i < count; i++)
			{
				uint length = DragQueryFileW(drop, i, null, 0);
				StringBuilder name = new StringBuilder((int)length + 1);
				DragQueryFileW(drop, i, name, (uint)name.Capacity);
				paths.Add(name.ToString());
			}
			DragFinish(drop);
			return paths;
		}

		/// <summary>The paths of drops on the window since it last looked (full paths, as Explorer gives them), or null; looks for the window again until it is found.</summary>
		public List<string> Poll()
		{
			if (hook == IntPtr.Zero)
			{
				return null;
			}
			if (window == IntPtr.Zero && Time.realtimeSinceStartup >= nextLook)
			{
				Mark();
			}
			return TakeWaiting();
		}

		/// <summary>Stops the window taking dropped files and takes the hook away.</summary>
		public void Dispose()
		{
			if (window != IntPtr.Zero)
			{
				DragAcceptFiles(window, false);
				window = IntPtr.Zero;
			}
			if (hook != IntPtr.Zero)
			{
				UnhookWindowsHookEx(hook);
				hook = IntPtr.Zero;
			}
			lock (waiting)
			{
				waiting.Clear();
			}
		}
	}
}
