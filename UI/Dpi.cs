using System;
using System.Drawing;

namespace LLArchiver
{
	/// <summary>
	/// Bantuan skala DPI untuk nilai piksel yang ditulis lewat kode.
	/// Aplikasi memakai manifest "DPI aware", jadi 1 unit desain = 1 piksel pada 96 DPI (100%).
	/// </summary>
	public static class Dpi
	{
		static readonly float scale = Detect();

		static float Detect()
		{
			try
			{
				using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
					return Math.Max(1f, g.DpiX / 96f);
			}
			catch (Exception) { return 1f; }
		}

		public static float Factor { get { return scale; } }

		public static int S(int v)
		{
			return (int)Math.Round(v * scale);
		}

		public static Size S(int w, int h)
		{
			return new Size(S(w), S(h));
		}
	}
}
