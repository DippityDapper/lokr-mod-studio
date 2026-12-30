using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The X server's drag and drop (XDND, version 5) for the Linux player's window, on an X connection of the program's own (Unity's own never takes drops): the program's window is marked a drop target (XdndAware) whose messages go to a hidden window of this connection (XdndProxy), so a file manager's drag of files and folders reaches the program; each drop's text/uri-list is read and handed over as full paths. It talks XCB, whose errors come back with each answer, never Xlib, as X11Pointer.</summary>
	public sealed class X11Drop : IDisposable
	{
		private const string Xcb = "libxcb.so.1";

		private const byte ClientMessage = 33;

		private const byte SelectionNotify = 31;

		private const uint AtomType = 4;

		private const uint WindowType = 33;

		private const uint Cardinal = 6;

		private const int Version = 5;

		[StructLayout(LayoutKind.Sequential)]
		private struct ScreenIterator
		{
			public IntPtr Data;

			public int Rem;

			public int Index;
		}

		private IntPtr connection;

		private readonly uint root;

		private readonly uint proxy;

		private readonly Dictionary<string, uint> atoms = new Dictionary<string, uint>(StringComparer.Ordinal);

		private readonly int pid;

		private uint window;

		private uint source;

		private uint target;

		private float nextLook;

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
		private static extern uint xcb_generate_id(IntPtr connection);

		[DllImport(Xcb)]
		private static extern uint xcb_create_window(IntPtr connection, byte depth, uint wid, uint parent, short x, short y, ushort width, ushort height, ushort border, ushort windowClass, uint visual, uint valueMask, IntPtr values);

		[DllImport(Xcb)]
		private static extern uint xcb_destroy_window(IntPtr connection, uint window);

		[DllImport(Xcb)]
		private static extern uint xcb_change_property(IntPtr connection, byte mode, uint window, uint property, uint type, byte format, uint length, uint[] data);

		[DllImport(Xcb)]
		private static extern uint xcb_delete_property(IntPtr connection, uint window, uint property);

		[DllImport(Xcb)]
		private static extern uint xcb_get_property(IntPtr connection, byte delete, uint window, uint property, uint type, uint offset, uint length);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_get_property_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_get_property_value(IntPtr reply);

		[DllImport(Xcb)]
		private static extern int xcb_get_property_value_length(IntPtr reply);

		[DllImport(Xcb)]
		private static extern uint xcb_query_tree(IntPtr connection, uint window);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_query_tree_reply(IntPtr connection, uint cookie, out IntPtr error);

		[DllImport(Xcb)]
		private static extern uint xcb_convert_selection(IntPtr connection, uint requestor, uint selection, uint target, uint property, uint time);

		[DllImport(Xcb)]
		private static extern uint xcb_send_event(IntPtr connection, byte propagate, uint destination, uint eventMask, byte[] evt);

		[DllImport(Xcb)]
		private static extern IntPtr xcb_poll_for_event(IntPtr connection);

		[DllImport(Xcb)]
		private static extern int xcb_flush(IntPtr connection);

		[DllImport("libc.so.6")]
		private static extern void free(IntPtr memory);

		private X11Drop(IntPtr connection, uint root)
		{
			this.connection = connection;
			this.root = root;
			pid = Process.GetCurrentProcess().Id;
			foreach (string name in new[] { "XdndAware", "XdndProxy", "XdndEnter", "XdndPosition", "XdndStatus", "XdndLeave", "XdndDrop", "XdndFinished", "XdndSelection", "XdndActionCopy", "text/uri-list", "_NET_WM_PID", "LOKR_DROP" })
			{
				atoms[name] = Atom(name);
			}
			proxy = xcb_generate_id(connection);
			xcb_create_window(connection, 0, proxy, root, -10, -10, 1, 1, 0, 2, 0, 0, IntPtr.Zero);
			xcb_change_property(connection, 0, proxy, atoms["XdndProxy"], WindowType, 32, 1, new[] { proxy });
			xcb_change_property(connection, 0, proxy, atoms["XdndAware"], AtomType, 32, 1, new[] { (uint)Version });
			xcb_flush(connection);
		}

		/// <summary>Whether the program's window is found and marked a drop target.</summary>
		public bool Ready => connection != IntPtr.Zero && window != 0;

		/// <summary>A connection to the X display the program runs on (DISPLAY), or null where there is none: not the Linux player, no X display, or no XCB.</summary>
		public static X11Drop Open()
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
				X11Drop drop = new X11Drop(opened, (uint)Marshal.ReadInt32(screens.Data, 0));
				drop.Mark();
				return drop;
			}
			catch (Exception problem) when (problem is DllNotFoundException || problem is EntryPointNotFoundException)
			{
				return null;
			}
		}

		/// <summary>Reads the drag's messages waiting: answers where the pointer is with "copy" (any place on the window takes a drop), reads a drop's paths and says it is finished; the paths of a drop read now (full paths), or null. Looks for the program's window again every two seconds until it is found (its top-level window, marked a drop target).</summary>
		public List<string> Poll()
		{
			if (connection == IntPtr.Zero || xcb_connection_has_error(connection) != 0)
			{
				return null;
			}
			if (window == 0 && Time.realtimeSinceStartup >= nextLook)
			{
				Mark();
			}
			List<string> dropped = null;
			IntPtr waiting;
			while ((waiting = xcb_poll_for_event(connection)) != IntPtr.Zero)
			{
				byte[] evt = new byte[32];
				Marshal.Copy(waiting, evt, 0, 32);
				free(waiting);
				byte kind = (byte)(evt[0] & 0x7f);
				if (kind == ClientMessage)
				{
					Message(evt);
				}
				else if (kind == SelectionNotify)
				{
					List<string> read = Selection(evt);
					if (read != null)
					{
						dropped = (dropped ?? new List<string>()).Concat(read).ToList();
					}
				}
			}
			xcb_flush(connection);
			return dropped;
		}

		/// <summary>The paths a text/uri-list names: each file:// line unescaped (comments and other schemes left out).</summary>
		public static List<string> Paths(string uriList)
		{
			List<string> paths = new List<string>();
			foreach (string raw in (uriList ?? "").Split('\n').Select(l => l.Trim('\r', ' ', '\0')))
			{
				if (raw.Length == 0 || raw.StartsWith("#", StringComparison.Ordinal))
				{
					continue;
				}
				string line = raw;
				if (line.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
				{
					line = line.Substring(7);
					int slash = line.IndexOf('/');
					line = slash > 0 ? line.Substring(slash) : line;
				}
				else if (!line.StartsWith("/", StringComparison.Ordinal))
				{
					continue;
				}
				paths.Add(Uri.UnescapeDataString(line));
			}
			return paths;
		}

		private void Message(byte[] evt)
		{
			uint type = BitConverter.ToUInt32(evt, 8);
			uint first = BitConverter.ToUInt32(evt, 12);
			if (type == atoms["XdndEnter"])
			{
				source = first;
				target = BitConverter.ToUInt32(evt, 4);
			}
			else if (type == atoms["XdndPosition"])
			{
				source = first;
				target = BitConverter.ToUInt32(evt, 4);
				Send(source, atoms["XdndStatus"], target, 1, 0, 0, atoms["XdndActionCopy"]);
			}
			else if (type == atoms["XdndLeave"])
			{
				source = 0;
			}
			else if (type == atoms["XdndDrop"])
			{
				source = first;
				target = BitConverter.ToUInt32(evt, 4);
				uint time = BitConverter.ToUInt32(evt, 20);
				xcb_convert_selection(connection, proxy, atoms["XdndSelection"], atoms["text/uri-list"], atoms["LOKR_DROP"], time);
			}
		}

		/// <summary>The paths of a drop whose selection arrived (its property read and taken away), the source told the drop is finished; null when it isn't the drop's.</summary>
		private List<string> Selection(byte[] evt)
		{
			uint requestor = BitConverter.ToUInt32(evt, 8);
			uint property = BitConverter.ToUInt32(evt, 20);
			if (requestor != proxy)
			{
				return null;
			}
			List<string> paths = new List<string>();
			if (property != 0)
			{
				IntPtr reply = xcb_get_property_reply(connection, xcb_get_property(connection, 1, proxy, property, 0, 0, 1 << 20), out IntPtr error);
				if (error != IntPtr.Zero)
				{
					free(error);
				}
				if (reply != IntPtr.Zero)
				{
					int length = xcb_get_property_value_length(reply);
					byte[] bytes = new byte[Math.Max(0, length)];
					if (length > 0)
					{
						Marshal.Copy(xcb_get_property_value(reply), bytes, 0, length);
					}
					free(reply);
					paths = Paths(Encoding.UTF8.GetString(bytes));
				}
			}
			if (source != 0)
			{
				Send(source, atoms["XdndFinished"], target, paths.Count > 0 ? 1u : 0u, paths.Count > 0 ? atoms["XdndActionCopy"] : 0, 0, 0);
				source = 0;
			}
			return paths;
		}

		/// <summary>Sends a client message of a type to a window, its five numbers given.</summary>
		private void Send(uint to, uint type, uint d0, uint d1, uint d2, uint d3, uint d4)
		{
			byte[] evt = new byte[32];
			evt[0] = ClientMessage;
			evt[1] = 32;
			Array.Copy(BitConverter.GetBytes(to), 0, evt, 4, 4);
			Array.Copy(BitConverter.GetBytes(type), 0, evt, 8, 4);
			uint[] data = { d0, d1, d2, d3, d4 };
			for (int i = 0; i < 5; i++)
			{
				Array.Copy(BitConverter.GetBytes(data[i]), 0, evt, 12 + i * 4, 4);
			}
			xcb_send_event(connection, 0, to, 0, evt);
		}

		/// <summary>Finds the program's top-level window (of this process, _NET_WM_PID, a child of the root or of a window manager's frame) and marks it a drop target sending its messages to the hidden window.</summary>
		private void Mark()
		{
			nextLook = Time.realtimeSinceStartup + 2f;
			foreach (uint child in Children(root))
			{
				foreach (uint candidate in new[] { child }.Concat(Children(child)))
				{
					if (Mine(candidate))
					{
						window = candidate;
						foreach (uint marked in new[] { candidate, child }.Distinct())
						{
							xcb_change_property(connection, 0, marked, atoms["XdndAware"], AtomType, 32, 1, new[] { (uint)Version });
							xcb_change_property(connection, 0, marked, atoms["XdndProxy"], WindowType, 32, 1, new[] { proxy });
						}
						xcb_flush(connection);
						return;
					}
				}
			}
		}

		private uint Atom(string name)
		{
			IntPtr reply = xcb_intern_atom_reply(connection, xcb_intern_atom(connection, 0, (ushort)Encoding.UTF8.GetByteCount(name), name), out IntPtr error);
			if (error != IntPtr.Zero)
			{
				free(error);
			}
			if (reply == IntPtr.Zero)
			{
				return 0;
			}
			uint atom = (uint)Marshal.ReadInt32(reply, 8);
			free(reply);
			return atom;
		}

		private uint[] Children(uint parent)
		{
			IntPtr tree = xcb_query_tree_reply(connection, xcb_query_tree(connection, parent), out IntPtr error);
			if (error != IntPtr.Zero)
			{
				free(error);
				if (tree != IntPtr.Zero)
				{
					free(tree);
				}
				return new uint[0];
			}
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

		private bool Mine(uint candidate)
		{
			IntPtr reply = xcb_get_property_reply(connection, xcb_get_property(connection, 0, candidate, atoms["_NET_WM_PID"], Cardinal, 0, 1), out IntPtr error);
			if (error != IntPtr.Zero)
			{
				free(error);
				if (reply != IntPtr.Zero)
				{
					free(reply);
				}
				return false;
			}
			if (reply == IntPtr.Zero)
			{
				return false;
			}
			bool mine = xcb_get_property_value_length(reply) >= 4 && Marshal.ReadInt32(xcb_get_property_value(reply)) == pid;
			free(reply);
			return mine;
		}

		/// <summary>Unmarks the program's window, takes the hidden window away and closes the connection.</summary>
		public void Dispose()
		{
			if (connection == IntPtr.Zero)
			{
				return;
			}
			if (window != 0)
			{
				xcb_delete_property(connection, window, atoms["XdndAware"]);
				xcb_delete_property(connection, window, atoms["XdndProxy"]);
			}
			xcb_destroy_window(connection, proxy);
			xcb_flush(connection);
			xcb_disconnect(connection);
			connection = IntPtr.Zero;
		}
	}
}
