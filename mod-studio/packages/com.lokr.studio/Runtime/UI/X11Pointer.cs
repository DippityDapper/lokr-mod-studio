using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The mouse as the X server has it, for the Linux player: where the pointer is over the program's window (in Unity's screen pixels), whether the left button is down and whether the program's window is the one under it, asked on an X connection of the program's own (Unity's input never sees the click that brings its window forward, FocusClick); and, where the X server has XInput 2, the left button's raw presses and releases, so a click quicker than the time between two reads isn't missed (QuickClick). It talks XCB, whose errors come back with each answer (a window gone is skipped), never Xlib, whose default error handler ends the program and which Unity leaves in place. The program's window is the one of this process (_NET_WM_PID) with the window's size, found once.</summary>
	public sealed class X11Pointer : IDisposable
	{
		private const string Xcb = "libxcb.so.1";

		private const ushort Button1Mask = 1 << 8;

		private const uint Cardinal = 6;

		private const string XcbInput = "libxcb-xinput.so.0";

		private const byte GenericEvent = 35;

		private const ushort RawButtonPress = 15;

		private const ushort RawButtonRelease = 16;

		[StructLayout(LayoutKind.Sequential)]
		private struct ScreenIterator
		{
			public IntPtr Data;

			public int Rem;

			public int Index;
		}

		private IntPtr connection;

		private readonly uint root;

		private readonly uint pidAtom;

		private readonly int pid;

		private uint window;

		private uint top;

		private int windowWidth;

		private int windowHeight;

		private float nextLook;

		private byte inputOpcode;

		private bool lastDown;

		private bool rawPressed;

		private int rawPressedRead;

		private int reads;

		[DllImport(Xcb)]
		private static extern IntPtr xcb_connect(IntPtr displayName, out int screen);

		[DllImport(Xcb)]
		private static extern int xcb_connection_has_error(IntPtr connection);

		[DllImport(Xcb)]
		private static extern void xcb_disconnect(IntPtr connection);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_get_setup(IntPtr connection);

		[DllImport(Xcb)]
		private static extern ScreenIterator xcb_setup_roots_iterator(IntPtr setup);

		[DllImport(Xcb)]
		private static extern void xcb_screen_next(ref ScreenIterator iterator);

		[DllImport(Xcb)]
		private static extern uint xcb_intern_atom(IntPtr connection, byte onlyIfExists, ushort length, string name);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_intern_atom_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_query_pointer(IntPtr connection, uint window);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_query_pointer_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_query_tree(IntPtr connection, uint window);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_query_tree_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_get_property(IntPtr connection, byte delete, uint window, uint property, uint type, uint offset, uint length);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_get_property_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_get_geometry(IntPtr connection, uint drawable);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_get_geometry_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_query_extension(IntPtr connection, ushort length, string name);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_query_extension_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_poll_for_event(IntPtr connection);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_request_check(IntPtr connection, uint cookie);

		[DllImport(XcbInput)]
		private static extern uint xcb_input_xi_query_version(IntPtr connection, ushort major, ushort minor);

		[DllImport(XcbInput)]
		private static extern IntPtr xcb_input_xi_query_version_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(XcbInput)]
		private static extern uint xcb_input_xi_select_events_checked(IntPtr connection, uint window, ushort count, IntPtr masks);

		[DllImport("libc.so.6")]
		private static extern void free(IntPtr memory);

		private X11Pointer(IntPtr connection, uint root)
		{
			this.connection = connection;
			this.root = root;
			pid = Process.GetCurrentProcess().Id;
			const string name = "_NET_WM_PID";
			IntPtr atom = Answer(xcb_intern_atom_reply(connection, xcb_intern_atom(connection, 1, (ushort)name.Length, name), out IntPtr error), error);
			if (atom != IntPtr.Zero)
			{
				pidAtom = (uint)Marshal.ReadInt32(atom, 8);
				free(atom);
			}
			inputOpcode = RawButtons();
		}

		/// <summary>Asks for the left button's raw presses and releases (XInput 2, on the root, from every master device); returns XInput's opcode, or 0 where the X server or this computer hasn't it (the pointer is then only read).</summary>
		private byte RawButtons()
		{
			const string name = "XInputExtension";
			IntPtr extension = Answer(xcb_query_extension_reply(connection, xcb_query_extension(connection, (ushort)name.Length, name), out IntPtr error), error);
			if (extension == IntPtr.Zero)
			{
				return 0;
			}
			bool present = Marshal.ReadByte(extension, 8) != 0;
			byte opcode = Marshal.ReadByte(extension, 9);
			free(extension);
			if (!present)
			{
				return 0;
			}
			IntPtr masks = Marshal.AllocHGlobal(8);
			try
			{
				IntPtr version = Answer(xcb_input_xi_query_version_reply(connection, xcb_input_xi_query_version(connection, 2, 0), out IntPtr versionError), versionError);
				if (version == IntPtr.Zero)
				{
					return 0;
				}
				int major = (ushort)Marshal.ReadInt16(version, 8);
				free(version);
				if (major < 2)
				{
					return 0;
				}
				Marshal.WriteInt16(masks, 0, 1);
				Marshal.WriteInt16(masks, 2, 1);
				Marshal.WriteInt32(masks, 4, (1 << RawButtonPress) | (1 << RawButtonRelease));
				IntPtr refused = xcb_request_check(connection, xcb_input_xi_select_events_checked(connection, root, 1, masks));
				if (refused != IntPtr.Zero)
				{
					free(refused);
					return 0;
				}
				return opcode;
			}
			catch (Exception problem) when (problem is DllNotFoundException || problem is EntryPointNotFoundException)
			{
				return 0;
			}
			finally
			{
				Marshal.FreeHGlobal(masks);
			}
		}

		/// <summary>Whether a whole click fell between two reads: the left button was pressed and then released in the raw events since the last read, and both reads found it up.</summary>
		public static bool QuickClick(bool pressedThenReleased, bool downBefore, bool downNow)
		{
			return pressedThenReleased && !downBefore && !downNow;
		}

		/// <summary>Reads the raw events waiting (every one the X server sent before the last answer, and any after): whether the left button was released after a raw press (this time or the time before, as a press can come just after one answer and its release before the next). A raw press whose release never comes (a release while a window manager's click-to-focus grab holds the pointer isn't sent raw) counts as released once a later read finds the button up (Read).</summary>
		private bool Drain()
		{
			bool clicked = false;
			IntPtr waiting;
			while (connection != IntPtr.Zero && (waiting = xcb_poll_for_event(connection)) != IntPtr.Zero)
			{
				if (inputOpcode != 0 && (Marshal.ReadByte(waiting, 0) & 0x7f) == GenericEvent && Marshal.ReadByte(waiting, 1) == inputOpcode && Marshal.ReadInt32(waiting, 16) == 1)
				{
					ushort type = (ushort)Marshal.ReadInt16(waiting, 8);
					if (type == RawButtonPress)
					{
						rawPressed = true;
						rawPressedRead = reads;
					}
					else if (type == RawButtonRelease && rawPressed)
					{
						rawPressed = false;
						clicked = true;
					}
				}
				free(waiting);
			}
			return clicked;
		}

		/// <summary>Throws away the raw events waiting, while the pointer isn't read (so they never pile up), and forgets the button.</summary>
		public void Skip()
		{
			if (connection != IntPtr.Zero && xcb_connection_has_error(connection) == 0)
			{
				Drain();
			}
			lastDown = false;
			rawPressed = false;
		}

		/// <summary>A connection to the X display the program runs on (DISPLAY), or null where there is none: not the Linux player, no X display, or no XCB.</summary>
		public static X11Pointer Open()
		{
			if (Application.platform != RuntimePlatform.LinuxPlayer || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
			{
				return null;
			}
			try
			{
				IntPtr opened = xcb_connect(IntPtr.Zero, out int screen);
				if (opened == IntPtr.Zero || xcb_connection_has_error(opened) != 0)
				{
					if (opened != IntPtr.Zero)
					{
						xcb_disconnect(opened);
					}
					return null;
				}
				ScreenIterator screens = xcb_setup_roots_iterator(xcb_get_setup(opened));
				for (int i = 0; i < screen && screens.Rem > 0; i++)
				{
					xcb_screen_next(ref screens);
				}
				if (screens.Data == IntPtr.Zero)
				{
					xcb_disconnect(opened);
					return null;
				}
				return new X11Pointer(opened, (uint)Marshal.ReadInt32(screens.Data, 0));
			}
			catch (Exception problem) when (problem is DllNotFoundException || problem is EntryPointNotFoundException)
			{
				return null;
			}
		}

		/// <summary>How many reads before a quick click was found its raw press came: 0 when the press and its release came in the same read, more when the release came reads later or was never sent (a window manager's click-to-focus grab swallows it, so it is only known once a later read finds the button up).</summary>
		public static int PressedReadsAgo(int reads, int rawPressedRead)
		{
			return Mathf.Max(0, reads - rawPressedRead);
		}

		/// <summary>Reads the pointer: where it is in Unity's screen pixels (from the bottom left), whether the left button is down, whether the program's window is the one under it, whether a whole click fell since the last read (QuickClick), and for one, how many reads ago its press came (PressedReadsAgo); false when the program's window isn't found yet (looked for again every two seconds) or the X server didn't answer.</summary>
		public bool Read(out Vector2 at, out bool down, out bool over, out bool quick, out int quickPressedReadsAgo)
		{
			at = Vector2.zero;
			down = false;
			over = false;
			quick = false;
			quickPressedReadsAgo = 0;
			if (connection == IntPtr.Zero || xcb_connection_has_error(connection) != 0)
			{
				return false;
			}
			if (!HasWindow())
			{
				Skip();
				return false;
			}
			uint onRoot = xcb_query_pointer(connection, root);
			uint onWindow = xcb_query_pointer(connection, window);
			IntPtr rootAnswer = Answer(xcb_query_pointer_reply(connection, onRoot, out IntPtr rootError), rootError);
			IntPtr windowAnswer = Answer(xcb_query_pointer_reply(connection, onWindow, out IntPtr windowError), windowError);
			if (rootAnswer == IntPtr.Zero || windowAnswer == IntPtr.Zero)
			{
				free(rootAnswer);
				free(windowAnswer);
				if (windowAnswer == IntPtr.Zero)
				{
					window = 0;
				}
				Skip();
				return false;
			}
			uint under = (uint)Marshal.ReadInt32(rootAnswer, 12);
			int x = Marshal.ReadInt16(windowAnswer, 20);
			int y = Marshal.ReadInt16(windowAnswer, 22);
			ushort mask = (ushort)Marshal.ReadInt16(windowAnswer, 24);
			free(rootAnswer);
			free(windowAnswer);
			down = (mask & Button1Mask) != 0;
			reads++;
			bool drained = Drain();
			bool lostRelease = rawPressed && rawPressedRead < reads && !down && !lastDown;
			if (down || lostRelease)
			{
				rawPressed = false;
			}
			quick = QuickClick(drained || lostRelease, lastDown, down);
			quickPressedReadsAgo = quick ? PressedReadsAgo(reads, rawPressedRead) : 0;
			lastDown = down;
			over = under == top && x >= 0 && y >= 0 && x < windowWidth && y < windowHeight;
			at = new Vector2(x, windowHeight - 1 - y);
			return true;
		}

		/// <summary>An answer, or zero when the X server answered with an error (freed).</summary>
		private static IntPtr Answer(IntPtr reply, IntPtr error)
		{
			if (error != IntPtr.Zero)
			{
				free(error);
				if (reply != IntPtr.Zero)
				{
					free(reply);
				}
				return IntPtr.Zero;
			}
			return reply;
		}

		/// <summary>Whether the program's window is known, looking for it when it isn't (or when the program's screen size changed since).</summary>
		private bool HasWindow()
		{
			if (window != 0 && windowWidth == Screen.width && windowHeight == Screen.height)
			{
				return true;
			}
			if (Time.realtimeSinceStartup < nextLook)
			{
				return false;
			}
			nextLook = Time.realtimeSinceStartup + 2f;
			window = 0;
			foreach (uint child in Children(root))
			{
				if (Mine(child))
				{
					Use(child, child);
					break;
				}
				foreach (uint grandchild in Children(child))
				{
					if (Mine(grandchild))
					{
						Use(grandchild, child);
						break;
					}
				}
				if (window != 0)
				{
					break;
				}
			}
			return window != 0;
		}

		/// <summary>A window's children (none when it is gone).</summary>
		private uint[] Children(uint parent)
		{
			IntPtr tree = Answer(xcb_query_tree_reply(connection, xcb_query_tree(connection, parent), out IntPtr error), error);
			if (tree == IntPtr.Zero)
			{
				return new uint[0];
			}
			int count = (ushort)Marshal.ReadInt16(tree, 16);
			uint[] children = new uint[count];
			for (int i = 0; i < count; i++)
			{
				children[i] = (uint)Marshal.ReadInt32(tree, 32 + i * 4);
			}
			free(tree);
			return children;
		}

		/// <summary>Takes a window as the program's, under the given child of the root (itself, or a window manager's frame round it).</summary>
		private void Use(uint found, uint topLevel)
		{
			window = found;
			top = topLevel;
			windowWidth = Screen.width;
			windowHeight = Screen.height;
		}

		/// <summary>Whether a window is this process's (_NET_WM_PID) and has the program's screen size.</summary>
		private bool Mine(uint candidate)
		{
			if (pidAtom == 0)
			{
				return false;
			}
			IntPtr property = Answer(xcb_get_property_reply(connection, xcb_get_property(connection, 0, candidate, pidAtom, Cardinal, 0, 1), out IntPtr error), error);
			if (property == IntPtr.Zero)
			{
				return false;
			}
			bool ours = Marshal.ReadByte(property, 1) == 32 && Marshal.ReadInt32(property, 16) == 1 && Marshal.ReadInt32(property, 32) == pid;
			free(property);
			if (!ours)
			{
				return false;
			}
			IntPtr geometry = Answer(xcb_get_geometry_reply(connection, xcb_get_geometry(connection, candidate), out IntPtr geometryError), geometryError);
			if (geometry == IntPtr.Zero)
			{
				return false;
			}
			int width = (ushort)Marshal.ReadInt16(geometry, 16);
			int height = (ushort)Marshal.ReadInt16(geometry, 18);
			free(geometry);
			return width == Screen.width && height == Screen.height;
		}

		/// <summary>Closes the program's own X connection.</summary>
		public void Dispose()
		{
			if (connection != IntPtr.Zero)
			{
				xcb_disconnect(connection);
				connection = IntPtr.Zero;
			}
		}
	}
}
