using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Ikon toolbar 32x32 yang digambar lewat kode (tanpa file gambar tambahan).</summary>
	public static class ToolIcons
	{
		// Semua gambar memakai koordinat 32x32; kanvas diskalakan ke ukuran piksel yang diminta
		static Bitmap NewCanvas(int px, out Graphics g)
		{
			if (px < 16) px = 16;
			Bitmap bmp = new Bitmap(px, px);
			g = Graphics.FromImage(bmp);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.HighQuality;
			g.Clear(Color.Transparent);
			g.ScaleTransform(px / 32f, px / 32f);
			return bmp;
		}

		// buku cokelat beresleting (senada dengan logo aplikasi), pada kanvas 32x32
		static void Book(Graphics g)
		{
			using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 38, 18)))
				g.FillRectangle(b, 6, 10, 19, 21);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(246, 234, 208)))
				g.FillRectangle(b, 7, 11, 17, 19);
			using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(3, 7, 19, 21), Color.FromArgb(178, 110, 58), Color.FromArgb(112, 62, 30), 62f))
				g.FillRectangle(b, 3, 7, 19, 21);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(80, 30, 12, 0)))
				g.FillRectangle(b, 3, 7, 4, 21);
			// resleting: terbuka di atas, kepala di tengah
			using (SolidBrush b = new SolidBrush(Color.FromArgb(44, 22, 10)))
				g.FillPolygon(b, new PointF[] { new PointF(9.5f, 7), new PointF(18.5f, 7), new PointF(14, 17) });
			using (Pen p = new Pen(Color.FromArgb(255, 206, 96), 1.8f))
			{
				p.LineJoin = LineJoin.Round;
				g.DrawLines(p, new PointF[] { new PointF(9.5f, 7), new PointF(14, 17), new PointF(18.5f, 7) });
				g.DrawLine(p, 14, 17, 14, 28);
			}
			using (SolidBrush b = new SolidBrush(Color.FromArgb(240, 184, 64)))
			{
				g.FillRectangle(b, 11.5f, 15, 5, 4.5f);
				g.FillRectangle(b, 12.2f, 19, 3.6f, 6);
			}
		}

		/// <summary>Ikon arsip (buku beresleting) tanpa lencana.</summary>
		public static Bitmap Archive(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			g.TranslateTransform(2, -3);
			Book(g);
			g.Dispose();
			return bmp;
		}

		public static Bitmap Add(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			Book(g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 160, 60)))
				g.FillEllipse(b, 14, 1, 17, 17);
			using (Pen p = new Pen(Color.White, 3f))
			{
				g.DrawLine(p, 22.5f, 5, 22.5f, 14);
				g.DrawLine(p, 18, 9.5f, 27, 9.5f);
			}
			g.Dispose();
			return bmp;
		}

		public static Bitmap Extract(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			Book(g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 120, 200)))
				g.FillPolygon(b, new PointF[] { new PointF(15, 10), new PointF(24, 10), new PointF(24, 4), new PointF(31, 14), new PointF(24, 24), new PointF(24, 18), new PointF(15, 18) });
			g.Dispose();
			return bmp;
		}

		public static Bitmap Test(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			Book(g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 160, 60)))
				g.FillEllipse(b, 14, 1, 17, 17);
			using (Pen p = new Pen(Color.White, 3f))
			{
				p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
				g.DrawLines(p, new PointF[] { new PointF(18, 9.5f), new PointF(21.5f, 13), new PointF(27.5f, 5.5f) });
			}
			g.Dispose();
			return bmp;
		}

		public static Bitmap View(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(235, 245, 255)))
				g.FillEllipse(b, 3, 3, 18, 18);
			using (Pen p = new Pen(Color.FromArgb(60, 90, 140), 3f))
			{
				g.DrawEllipse(p, 3, 3, 18, 18);
				p.Width = 4.5f; p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
				g.DrawLine(p, 19, 19, 28, 28);
			}
			g.Dispose();
			return bmp;
		}

		public static Bitmap Delete(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			using (Pen p = new Pen(Color.FromArgb(200, 30, 30), 5f))
			{
				p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
				g.DrawLine(p, 6, 6, 26, 26);
				g.DrawLine(p, 26, 6, 6, 26);
			}
			g.Dispose();
			return bmp;
		}

		public static Bitmap Close(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(110, 120, 135)))
				g.FillEllipse(b, 3, 3, 26, 26);
			using (Pen p = new Pen(Color.White, 3.4f))
			{
				p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
				g.DrawLine(p, 11, 11, 21, 21);
				g.DrawLine(p, 21, 11, 11, 21);
			}
			g.Dispose();
			return bmp;
		}

		public static Bitmap Info(int px)
		{
			Graphics g; Bitmap bmp = NewCanvas(px, out g);
			using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 110, 200)))
				g.FillEllipse(b, 2, 2, 28, 28);
			using (Font f = new Font("Georgia", 17f, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
			using (StringFormat sf = new StringFormat())
			{
				sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
				g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
				g.DrawString("i", f, Brushes.White, new RectangleF(2, 3, 28, 28), sf);
			}
			g.Dispose();
			return bmp;
		}
	}

	/// <summary>Ikon & nama tipe file dari shell Windows berdasarkan ekstensi (tanpa file nyata).</summary>
	public static class ShellIcons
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

		[DllImport("shell32.dll", CharSet = CharSet.Auto)]
		static extern IntPtr SHGetFileInfo(string path, uint attr, out SHFILEINFO psfi, uint cb, uint flags);
		[DllImport("user32.dll")]
		static extern bool DestroyIcon(IntPtr h);

		const uint SHGFI_ICON = 0x100, SHGFI_SMALLICON = 0x1, SHGFI_USEFILEATTRIBUTES = 0x10, SHGFI_TYPENAME = 0x400;
		const uint ATTR_DIR = 0x10, ATTR_NORMAL = 0x80;

		static readonly Dictionary<string, string> typeCache = new Dictionary<string, string>();

		/// <summary>Daftarkan ikon untuk ekstensi (atau "folder") ke ImageList dan kembalikan key-nya.</summary>
		public static string EnsureIcon(ImageList list, string extOrFolder)
		{
			string key = extOrFolder.ToLowerInvariant();
			if (list.Images.ContainsKey(key)) return key;

			bool folder = key == "folder";
			SHFILEINFO info;
			SHGetFileInfo(folder ? "folder" : (key.Length == 0 ? "file" : "file" + key),
				folder ? ATTR_DIR : ATTR_NORMAL, out info, (uint)Marshal.SizeOf(typeof(SHFILEINFO)),
				SHGFI_ICON | SHGFI_SMALLICON | SHGFI_USEFILEATTRIBUTES);

			if (info.hIcon != IntPtr.Zero)
			{
				using (Icon ic = Icon.FromHandle(info.hIcon))
					list.Images.Add(key, (Icon)ic.Clone());
				DestroyIcon(info.hIcon);
			}
			else
			{
				list.Images.Add(key, new Bitmap(16, 16));
			}
			return key;
		}

		public static string TypeName(string ext, bool folder)
		{
			if (folder) return "File folder";
			string key = ext.ToLowerInvariant();
			string t;
			if (typeCache.TryGetValue(key, out t)) return t;

			SHFILEINFO info;
			SHGetFileInfo(key.Length == 0 ? "file" : "file" + key, ATTR_NORMAL, out info,
				(uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES);
			t = string.IsNullOrEmpty(info.szTypeName)
				? (key.Length == 0 ? "File" : key.Substring(1).ToUpperInvariant() + " File")
				: info.szTypeName;
			typeCache[key] = t;
			return t;
		}
	}
}
