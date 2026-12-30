using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Lokr.Studio
{
	/// <summary>Windows' own open dialog (comdlg32's GetOpenFileNameW, with the use's filter) and folder dialog (shell32's SHBrowseForFolderW in its newer style, opening at the start folder), called on the thread they are shown from; Wine and Proton have both.</summary>
	public static class WindowsFileDialogs
	{
		private const int OfnReadOnlyHidden = 0x00000004;

		private const int OfnNoChangeDir = 0x00000008;

		private const int OfnPathMustExist = 0x00000800;

		private const int OfnFileMustExist = 0x00001000;

		private const int OfnExplorer = 0x00080000;

		private const uint BifReturnOnlyFileSystemFolders = 0x00000001;

		private const uint BifEditBox = 0x00000010;

		private const uint BifNewDialogStyle = 0x00000040;

		private const uint BffmInitialized = 1;

		private const uint BffmSetSelectionW = 0x0400 + 103;

		private const uint CoinitApartmentThreaded = 0x2;

		private const int PathChars = 4096;

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct OpenFileName
		{
			public int lStructSize;
			public IntPtr hwndOwner;
			public IntPtr hInstance;
			public IntPtr lpstrFilter;
			public IntPtr lpstrCustomFilter;
			public int nMaxCustFilter;
			public int nFilterIndex;
			public IntPtr lpstrFile;
			public int nMaxFile;
			public IntPtr lpstrFileTitle;
			public int nMaxFileTitle;
			public IntPtr lpstrInitialDir;
			public IntPtr lpstrTitle;
			public int Flags;
			public short nFileOffset;
			public short nFileExtension;
			public IntPtr lpstrDefExt;
			public IntPtr lCustData;
			public IntPtr lpfnHook;
			public IntPtr lpTemplateName;
			public IntPtr pvReserved;
			public int dwReserved;
			public int FlagsEx;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		private struct BrowseInfo
		{
			public IntPtr hwndOwner;
			public IntPtr pidlRoot;
			public IntPtr pszDisplayName;
			public IntPtr lpszTitle;
			public uint ulFlags;
			public BrowseCallback lpfn;
			public IntPtr lParam;
			public int iImage;
		}

		[UnmanagedFunctionPointer(CallingConvention.StdCall)]
		private delegate int BrowseCallback(IntPtr window, uint message, IntPtr parameter, IntPtr data);

		[DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
		private static extern bool GetOpenFileName(ref OpenFileName ofn);

		[DllImport("comdlg32.dll")]
		private static extern int CommDlgExtendedError();

		[DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHBrowseForFolderW")]
		private static extern IntPtr BrowseForFolder(ref BrowseInfo info);

		[DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetPathFromIDListW")]
		private static extern bool PathFromIdList(IntPtr idList, IntPtr path);

		[DllImport("ole32.dll")]
		private static extern void CoTaskMemFree(IntPtr memory);

		[DllImport("ole32.dll")]
		private static extern int CoInitializeEx(IntPtr reserved, uint flags);

		[DllImport("ole32.dll")]
		private static extern void CoUninitialize();

		[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
		private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll")]
		private static extern IntPtr GetActiveWindow();

		/// <summary>The program's window, to own the dialogs (asked on the main thread), or none.</summary>
		public static IntPtr ProgramWindow()
		{
			try
			{
				return GetActiveWindow();
			}
			catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
			{
				return IntPtr.Zero;
			}
		}

		/// <summary>Shows the dialog a use needs and returns the path chosen, or null when cancelled or failed (failed then says so, why says why).</summary>
		public static string Show(FileUse use, string startFolder, string startFile, IntPtr owner, out bool failed, out string why)
		{
			failed = false;
			why = null;
			int com = CoInitializeEx(IntPtr.Zero, CoinitApartmentThreaded);
			try
			{
				return use.Kind == FilePickKind.Folder ? Folder(use, startFolder, owner) : File(use, startFolder, startFile, owner, out failed, out why);
			}
			finally
			{
				if (com >= 0)
				{
					CoUninitialize();
				}
			}
		}

		private static string File(FileUse use, string startFolder, string startFile, IntPtr owner, out bool failed, out string why)
		{
			failed = false;
			why = null;
			IntPtr buffer = Marshal.AllocHGlobal(PathChars * 2);
			IntPtr filter = IntPtr.Zero;
			IntPtr folder = IntPtr.Zero;
			IntPtr title = IntPtr.Zero;
			try
			{
				byte[] zeros = new byte[PathChars * 2];
				Marshal.Copy(zeros, 0, buffer, zeros.Length);
				if (startFile != null)
				{
					char[] name = Path.GetFileName(startFile).ToCharArray();
					Marshal.Copy(name, 0, buffer, Math.Min(name.Length, PathChars - 1));
				}
				string patterns = NativeFilePicker.WindowsFilter(use);
				filter = patterns == null ? IntPtr.Zero : Marshal.StringToHGlobalUni(patterns);
				folder = string.IsNullOrEmpty(startFolder) ? IntPtr.Zero : Marshal.StringToHGlobalUni(startFolder);
				title = Marshal.StringToHGlobalUni(use.Title ?? "");
				OpenFileName dialog = new OpenFileName
				{
					lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
					hwndOwner = owner,
					lpstrFilter = filter,
					nFilterIndex = 1,
					lpstrFile = buffer,
					nMaxFile = PathChars,
					lpstrInitialDir = folder,
					lpstrTitle = title,
					Flags = OfnExplorer | OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir | OfnReadOnlyHidden
				};
				if (GetOpenFileName(ref dialog))
				{
					return Marshal.PtrToStringUni(buffer);
				}
				int error = CommDlgExtendedError();
				if (error != 0)
				{
					failed = true;
					why = "GetOpenFileNameW error " + error;
				}
				return null;
			}
			finally
			{
				Marshal.FreeHGlobal(buffer);
				Free(filter);
				Free(folder);
				Free(title);
			}
		}

		private static string Folder(FileUse use, string startFolder, IntPtr owner)
		{
			IntPtr display = Marshal.AllocHGlobal(PathChars * 2);
			IntPtr chosen = Marshal.AllocHGlobal(PathChars * 2);
			IntPtr start = string.IsNullOrEmpty(startFolder) ? IntPtr.Zero : Marshal.StringToHGlobalUni(startFolder);
			IntPtr title = Marshal.StringToHGlobalUni(use.Title ?? "");
			BrowseCallback opened = (window, message, parameter, data) =>
			{
				if (message == BffmInitialized && data != IntPtr.Zero)
				{
					SendMessage(window, BffmSetSelectionW, new IntPtr(1), data);
				}
				return 0;
			};
			try
			{
				BrowseInfo info = new BrowseInfo
				{
					hwndOwner = owner,
					pszDisplayName = display,
					lpszTitle = title,
					ulFlags = BifReturnOnlyFileSystemFolders | BifNewDialogStyle | BifEditBox,
					lpfn = opened,
					lParam = start
				};
				IntPtr list = BrowseForFolder(ref info);
				if (list == IntPtr.Zero)
				{
					return null;
				}
				try
				{
					return PathFromIdList(list, chosen) ? Marshal.PtrToStringUni(chosen) : null;
				}
				finally
				{
					CoTaskMemFree(list);
				}
			}
			finally
			{
				GC.KeepAlive(opened);
				Marshal.FreeHGlobal(display);
				Marshal.FreeHGlobal(chosen);
				Free(start);
				Free(title);
			}
		}

		private static void Free(IntPtr memory)
		{
			if (memory != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(memory);
			}
		}
	}
}
