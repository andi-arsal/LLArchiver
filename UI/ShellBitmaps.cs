using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LLArchiver
{
	/// <summary>Pengambil ikon shell (folder khusus, My Computer, ekstensi file) sebagai bitmap beresolusi tinggi.</summary>
	public static class ShellBitmaps
	{
		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
		struct SHFILEINFO
		{
			public IntPtr hIcon;
			public int iIcon;
			public uint dwAttributes;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
		}

		[DllImport("shell32.dll", EntryPoint = "SHGetFileInfo", CharSet = CharSet.Auto)]
		static extern IntPtr SHGetFileInfoPath(string path, uint attr, out SHFILEINFO psfi, uint cb, uint flags);
		[DllImport("shell32.dll", EntryPoint = "SHGetFileInfo", CharSet = CharSet.Auto)]
		static extern IntPtr SHGetFileInfoPidl(IntPtr pidl, uint attr, out SHFILEINFO psfi, uint cb, uint flags);
		[DllImport("shell32.dll")]
		static extern int SHGetSpecialFolderLocation(IntPtr hwnd, int csidl, out IntPtr pidl);
		[DllImport("ole32.dll")]
		static extern void CoTaskMemFree(IntPtr pv);
		[DllImport("user32.dll")]
		static extern bool DestroyIcon(IntPtr h);

		const uint SHGFI_ICON = 0x100, SHGFI_PIDL = 0x8, SHGFI_USEFILEATTRIBUTES = 0x10;
		const int CSIDL_DRIVES = 0x11;
		const uint ATTR_NORMAL = 0x80;

		static Bitmap FromHandle(IntPtr hIcon, int px)
		{
			if (hIcon == IntPtr.Zero) return null;
			try
			{
				using (Icon ic = Icon.FromHandle(hIcon))
				using (Bitmap src = ic.ToBitmap())
				{
					Bitmap bmp = new Bitmap(px, px);
					using (Graphics g = Graphics.FromImage(bmp))
					{
						g.InterpolationMode = InterpolationMode.HighQualityBicubic;
						g.PixelOffsetMode = PixelOffsetMode.HighQuality;
						g.DrawImage(src, new Rectangle(0, 0, px, px));
					}
					return bmp;
				}
			}
			finally { DestroyIcon(hIcon); }
		}

		/// <summary>Ikon folder/file nyata (folder khusus seperti Downloads, Pictures punya ikonnya sendiri).</summary>
		public static Bitmap ForPath(string path, int px)
		{
			SHFILEINFO info;
			SHGetFileInfoPath(path, 0, out info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON);
			return FromHandle(info.hIcon, px);
		}

		/// <summary>Ikon berdasarkan ekstensi, mis. ".zip" (tanpa file nyata).</summary>
		public static Bitmap ForExtension(string ext, int px)
		{
			SHFILEINFO info;
			SHGetFileInfoPath("file" + ext, ATTR_NORMAL, out info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)),
				SHGFI_ICON | SHGFI_USEFILEATTRIBUTES);
			return FromHandle(info.hIcon, px);
		}

		/// <summary>Ikon "Komputer/This PC".</summary>
		public static Bitmap ForMyComputer(int px)
		{
			IntPtr pidl;
			if (SHGetSpecialFolderLocation(IntPtr.Zero, CSIDL_DRIVES, out pidl) != 0 || pidl == IntPtr.Zero) return null;
			try
			{
				SHFILEINFO info;
				SHGetFileInfoPidl(pidl, 0, out info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_PIDL);
				return FromHandle(info.hIcon, px);
			}
			finally { CoTaskMemFree(pidl); }
		}

		/// <summary>Bintang emas untuk Favorites.</summary>
		public static Bitmap Star(int px)
		{
			Bitmap bmp = new Bitmap(px, px);
			using (Graphics g = Graphics.FromImage(bmp))
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				float cx = px / 2f, cy = px / 2f + px * 0.03f, ro = px * 0.47f, ri = px * 0.19f;
				PointF[] pts = new PointF[10];
				for (int i = 0; i < 10; i++)
				{
					double a = -Math.PI / 2 + i * Math.PI / 5;
					float r = (i % 2 == 0) ? ro : ri;
					pts[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
				}
				using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 196, 30))) g.FillPolygon(b, pts);
				using (Pen p = new Pen(Color.FromArgb(200, 140, 0), Math.Max(1f, px / 16f)) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, pts);
			}
			return bmp;
		}
	}
}
