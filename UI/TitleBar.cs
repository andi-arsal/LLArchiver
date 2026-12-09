using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Bantuan Windows untuk title bar buatan sendiri.</summary>
	static class WindowChrome
	{
		public const int HTCAPTION = 2, HTTOP = 12, HTTOPLEFT = 13;
		const int WM_NCLBUTTONDOWN = 0xA1, WM_NCLBUTTONDBLCLK = 0xA3;

		[DllImport("user32.dll")]
		static extern bool ReleaseCapture();
		[DllImport("user32.dll")]
		static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

		public static int ResizeZone { get { return Dpi.S(5); } }

		[DllImport("user32.dll")]
		static extern IntPtr GetSystemMenu(IntPtr hwnd, bool revert);
		[DllImport("user32.dll")]
		static extern int TrackPopupMenu(IntPtr menu, int flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);
		[DllImport("user32.dll")]
		static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

		/// <summary>Tampilkan menu sistem bawaan Windows (Restore, Move, Size, Minimize, Maximize, Close) di posisi kursor.</summary>
		public static void ShowSystemMenu(Form f)
		{
			if (f == null) return;
			const int TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 0x2, WM_SYSCOMMAND = 0x112;
			IntPtr menu = GetSystemMenu(f.Handle, false);
			if (menu == IntPtr.Zero) return;
			Point p = Cursor.Position;
			int cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, p.X, p.Y, 0, f.Handle, IntPtr.Zero);
			if (cmd != 0) PostMessage(f.Handle, WM_SYSCOMMAND, (IntPtr)cmd, IntPtr.Zero);
		}

		/// <summary>Teruskan klik pada area kosong ke Windows: geser, snap, klik ganda = maximize, atau ubah ukuran.</summary>
		public static void NonClientMouseDown(Form f, int hit, int clicks)
		{
			if (f == null) return;
			ReleaseCapture();
			int msg = (clicks == 2 && hit == HTCAPTION) ? WM_NCLBUTTONDBLCLK : WM_NCLBUTTONDOWN;
			Point p = Cursor.Position;
			SendMessage(f.Handle, msg, (IntPtr)hit, (IntPtr)((p.Y << 16) | (p.X & 0xFFFF)));
		}
	}

	/// <summary>Tombol minimize / maximize / tutup di ujung kanan strip tab.</summary>
	class CaptionButtons : Control
	{
		int hover = -1, down = -1;
		static readonly Font glyphFont = new Font(Theme.IconFont.FontFamily, 7.5f);

		public CaptionButtons()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			SetStyle(ControlStyles.Selectable, false);
			TabStop = false;
		}

		public static int ButtonWidth { get { return Dpi.S(46); } }

		int IndexAt(Point p)
		{
			return ClientRectangle.Contains(p) ? Math.Min(2, p.X / ButtonWidth) : -1;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			int i = IndexAt(e.Location);
			if (i != hover) { hover = i; Invalidate(); }
			base.OnMouseMove(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			// pindah ke tombol maximize (area "non-client") juga memicu ini -> sorotannya jangan dihapus
			if (IndexAt(PointToClient(Cursor.Position)) != 1) { hover = -1; Invalidate(); }
			base.OnMouseLeave(e);
		}

		// ----- Snap Layouts Windows 11 -----
		// Menu snap hanya muncul bila tombol maximize mengaku sebagai HTMAXBUTTON. Akibatnya Windows
		// memperlakukannya sebagai area "non-client", jadi sorot dan kliknya ditangani di sini.
		[StructLayout(LayoutKind.Sequential)]
		struct TrackMouse { public int Size; public int Flags; public IntPtr Hwnd; public int HoverTime; }
		[DllImport("user32.dll")]
		static extern bool TrackMouseEvent(ref TrackMouse t);

		protected override void WndProc(ref Message m)
		{
			const int WM_NCHITTEST = 0x84, WM_NCMOUSEMOVE = 0xA0, WM_NCLBUTTONDOWN = 0xA1, WM_NCLBUTTONUP = 0xA2,
				WM_NCLBUTTONDBLCLK = 0xA3, WM_NCMOUSELEAVE = 0x2A2, HTMAXBUTTON = 9, TME_LEAVE = 0x2, TME_NONCLIENT = 0x10;
			bool onMax = m.WParam == (IntPtr)HTMAXBUTTON;
			switch (m.Msg)
			{
				case WM_NCHITTEST:
					long l = m.LParam.ToInt64();
					Point p = PointToClient(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
					if (IndexAt(p) == 1) { m.Result = (IntPtr)HTMAXBUTTON; return; }
					break;
				case WM_NCMOUSEMOVE:
					if (!onMax) break;
					if (hover != 1) { hover = 1; Invalidate(); }
					TrackMouse t = new TrackMouse();
					t.Size = Marshal.SizeOf(typeof(TrackMouse));
					t.Flags = TME_LEAVE | TME_NONCLIENT;
					t.Hwnd = Handle;
					TrackMouseEvent(ref t);
					break;
				case WM_NCMOUSELEAVE:
					if (hover == 1) hover = -1;
					if (down == 1) down = -1;
					Invalidate();
					break;
				case WM_NCLBUTTONDOWN:
				case WM_NCLBUTTONDBLCLK:
					if (!onMax) break;
					down = 1; Invalidate();
					m.Result = IntPtr.Zero;   // jangan diteruskan: Windows akan menggambar tombol gaya lama
					return;
				case WM_NCLBUTTONUP:
					if (!onMax) break;
					bool clicked = down == 1;
					down = -1; Invalidate();
					m.Result = IntPtr.Zero;
					if (clicked) { hover = -1; ToggleMaximize(); }
					return;
			}
			base.WndProc(ref m);
		}

		void ToggleMaximize()
		{
			Form f = FindForm();
			if (f != null) f.WindowState = f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left) { down = IndexAt(e.Location); Invalidate(); }
			base.OnMouseDown(e);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			int i = down;
			down = -1; Invalidate();
			base.OnMouseUp(e);
			Form f = FindForm();
			if (f == null || e.Button != MouseButtons.Left || i < 0 || i != IndexAt(e.Location)) return;
			hover = -1;
			if (i == 0) f.WindowState = FormWindowState.Minimized;
			else if (i == 1) ToggleMaximize();
			else f.Close();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Theme.TitleBar);
			Form f = FindForm();
			bool maximized = f != null && f.WindowState == FormWindowState.Maximized;
			for (int i = 0; i < 3; i++)
			{
				Rectangle r = new Rectangle(i * ButtonWidth, 0, ButtonWidth, Height);
				Color fore = Theme.TitleText;
				if (i == hover)
				{
					Color back = i == 2 ? Color.FromArgb(232, 17, 35) : Theme.Mix(Theme.TitleBar, Theme.TitleText, i == down ? 0.28f : 0.16f);
					if (i == 2) fore = Color.White;
					using (SolidBrush b = new SolidBrush(back)) g.FillRectangle(b, r);
				}
				string glyph = i == 0 ? "" : i == 1 ? (maximized ? "" : "") : "";
				TextRenderer.DrawText(g, glyph, glyphFont, r, fore,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			}
		}
	}

	// Title bar bawaan Windows dibuang; strip tab menempati tempatnya.
	public partial class MainForm
	{
		CaptionButtons captionButtons;
		Icon titleIcon;

		[DllImport("user32.dll")]
		static extern int GetSystemMetrics(int index);

		[StructLayout(LayoutKind.Sequential)]
		struct NcRect { public int Left, Top, Right, Bottom; }

		int TitleHeight { get { return tabs.ItemSize.Height + 2; } }

		protected override void WndProc(ref Message m)
		{
			const int WM_NCCALCSIZE = 0x83, SM_CYSIZEFRAME = 33, SM_CXPADDEDBORDER = 92;
			if (m.Msg != WM_NCCALCSIZE || m.WParam == IntPtr.Zero)
			{
				base.WndProc(ref m);
				return;
			}
			// bingkai kiri/kanan/bawah tetap milik Windows (bayangan, snap, ubah ukuran); hanya bagian atas diambil alih
			int top = ((NcRect)Marshal.PtrToStructure(m.LParam, typeof(NcRect))).Top;
			base.WndProc(ref m);
			NcRect r = (NcRect)Marshal.PtrToStructure(m.LParam, typeof(NcRect));
			r.Top = top;
			// saat maximize, jendela melewati tepi layar sebesar tebal bingkai
			if (WindowState == FormWindowState.Maximized || IsZoomed(Handle))
				r.Top += GetSystemMetrics(SM_CYSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
			Marshal.StructureToPtr(r, m.LParam, false);
		}

		[DllImport("user32.dll")]
		static extern bool IsZoomed(IntPtr hwnd);

		void BuildTitleBar()
		{
			int h = TitleHeight;
			int side = SidebarFullWidth;
			panelKiri.SetBounds(0, h, side, ClientSize.Height - h);
			panelKanan.SetBounds(side, 0, ClientSize.Width - side, ClientSize.Height);

			captionButtons = new CaptionButtons();
			captionButtons.SetBounds(ClientSize.Width - 3 * CaptionButtons.ButtonWidth, 0, 3 * CaptionButtons.ButtonWidth, h - 1);
			captionButtons.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			Controls.Add(captionButtons);
			captionButtons.BringToFront();
			tabs.ReservedRight = captionButtons.Width + Dpi.S(48);   // sisakan ruang kosong untuk menggeser jendela

			SizeChanged += delegate { Invalidate(); captionButtons.Invalidate(); };
		}

		int TitleHit(Point p)
		{
			if (tabs == null || p.Y >= TitleHeight || ToggleRect.Contains(p)) return 0;
			if (WindowState == FormWindowState.Normal && p.Y < WindowChrome.ResizeZone)
				return p.X < WindowChrome.ResizeZone * 2 ? WindowChrome.HTTOPLEFT : WindowChrome.HTTOP;
			return WindowChrome.HTCAPTION;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left && tabs != null && ToggleRect.Contains(e.Location)) { SetToggleHover(false); ToggleSidebar(); return; }
			int hit = TitleHit(e.Location);
			if (hit != 0 && e.Button == MouseButtons.Left) WindowChrome.NonClientMouseDown(this, hit, e.Clicks);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if (e.Button == MouseButtons.Right && tabs != null && TitleHit(e.Location) != 0) WindowChrome.ShowSystemMenu(this);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			SetToggleHover(tabs != null && ToggleRect.Contains(e.Location));
			int hit = TitleHit(e.Location);
			Cursor = hit == WindowChrome.HTTOP ? Cursors.SizeNS : hit == WindowChrome.HTTOPLEFT ? Cursors.SizeNWSE : Cursors.Default;
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			Cursor = Cursors.Default;
			SetToggleHover(false);
		}

		// tombol ciutkan/lebarkan, ikon, dan nama aplikasi di atas sidebar
		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (tabs == null) return;
			Graphics g = e.Graphics;
			Rectangle band = new Rectangle(0, 0, panelKiri.Width, TitleHeight);
			using (SolidBrush b = new SolidBrush(Theme.TitleBar)) g.FillRectangle(b, band);
			if (toggleHover)
				using (SolidBrush b = new SolidBrush(Theme.Mix(Theme.TitleBar, Theme.TitleText, 0.16f))) g.FillRectangle(b, ToggleRect);
			TextRenderer.DrawText(g, Glyph.Menu, Theme.IconFont, new Rectangle(0, 0, ToggleRect.Width, band.Height), Theme.TitleText,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			int icon = Dpi.S(20);
			if (titleIcon == null && Icon != null) titleIcon = new Icon(Icon, icon, icon);
			if (titleIcon != null) g.DrawIcon(titleIcon, new Rectangle(ToggleRect.Right + Dpi.S(4), (band.Height - icon) / 2, icon, icon));
			if (band.Width < Dpi.S(120)) return;   // diciutkan: tanpa nama
			Rectangle text = new Rectangle(Dpi.S(72), 0, band.Width - Dpi.S(76), band.Height);
			TextRenderer.DrawText(g, Text, Theme.UiFont, text, Theme.TitleText,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
		}
	}
}
