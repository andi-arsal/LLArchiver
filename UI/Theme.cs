using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Pengaturan sederhana "kunci=nilai" di %AppData%\LLArchiver\settings.txt (kunci lain dipertahankan).</summary>
	public static class AppSettings
	{
		static string FilePath
		{
			get
			{
				return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LLArchiver"), "settings.txt");
			}
		}

		public static string Get(string key)
		{
			try
			{
				if (!File.Exists(FilePath)) return null;
				foreach (string line in File.ReadAllLines(FilePath))
					if (line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
						return line.Substring(key.Length + 1).Trim();
			}
			catch (Exception) { }
			return null;
		}

		public static void Set(string key, string value)
		{
			try
			{
				List<string> lines = new List<string>();
				if (File.Exists(FilePath))
					foreach (string line in File.ReadAllLines(FilePath))
						if (!line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) lines.Add(line);
				lines.Add(key + "=" + value);
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllLines(FilePath, lines.ToArray());
			}
			catch (Exception) { }
		}
	}

	/// <summary>
	/// Animasi ringan dengan laju mengikuti refresh monitor (60, 120, 144 Hz, dst). Timer WinForms tidak dipakai
	/// karena jedanya kasar (sekitar 15 ms) dan tidak teratur. Satu thread latar mengatur tempo, lalu meminta
	/// thread antarmuka menggambar satu frame; thread itu tidur bila tidak ada animasi.
	/// </summary>
	public static class Animator
	{
		class Job
		{
			public float From, To;
			public int Ms;
			public bool Linear;
			public Stopwatch Watch;
			public Action<float> Step;
		}

		[DllImport("winmm.dll")]
		static extern uint timeBeginPeriod(uint ms);
		[DllImport("winmm.dll")]
		static extern uint timeEndPeriod(uint ms);
		[DllImport("gdi32.dll")]
		static extern int GetDeviceCaps(IntPtr dc, int index);

		static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();   // hanya disentuh thread antarmuka
		static readonly AutoResetEvent wake = new AutoResetEvent(false);
		static volatile bool running;
		static volatile SynchronizationContext ui;
		static Thread clock;

		/// <summary>Animasikan nilai dari from ke to. Animasi dengan key yang sama menggantikan yang lama.</summary>
		public static void Run(string key, float from, float to, int ms, Action<float> step)
		{
			Start(key, from, to, ms, false, step);
		}

		/// <summary>Seperti Run, tetapi memberikan waktu mentah 0..1 (pemanggil memakai kurva sendiri).</summary>
		public static void RunLinear(string key, int ms, Action<float> step)
		{
			Start(key, 0f, 1f, ms, true, step);
		}

		static void Start(string key, float from, float to, int ms, bool linear, Action<float> step)
		{
			Job j = new Job();
			j.From = from; j.To = to; j.Ms = Math.Max(1, ms); j.Linear = linear; j.Step = step;
			j.Watch = Stopwatch.StartNew();
			jobs[key] = j;
			ui = SynchronizationContext.Current;
			if (clock == null)
			{
				clock = new Thread(ClockLoop);
				clock.IsBackground = true;
				clock.Start();
			}
			running = true;
			wake.Set();
		}

		static void ClockLoop()
		{
			Stopwatch time = Stopwatch.StartNew();
			while (true)
			{
				wake.WaitOne();
				timeBeginPeriod(1);   // Sleep akurat 1 ms, hanya selama ada animasi
				double period = 1000.0 / RefreshRate();
				double next = time.Elapsed.TotalMilliseconds;
				while (running)
				{
					try { ui.Send(Tick, null); }   // menunggu selesai: frame tidak menumpuk
					catch (Exception) { running = false; }
					next += period;
					double now = time.Elapsed.TotalMilliseconds;
					if (next < now + 2) next = now + 2;   // tertinggal: beri waktu antarmuka menggambar, jangan mengejar
					while (time.Elapsed.TotalMilliseconds < next - 0.5) Thread.Sleep(1);
				}
				timeEndPeriod(1);
			}
		}

		static int RefreshRate()
		{
			try
			{
				using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
				{
					IntPtr dc = g.GetHdc();
					int hz = GetDeviceCaps(dc, 116);   // VREFRESH
					g.ReleaseHdc(dc);
					if (hz > 30) return Math.Min(hz, 240);
				}
			}
			catch (Exception) { }
			return 60;
		}

		static void Tick(object state)
		{
			foreach (KeyValuePair<string, Job> kv in new List<KeyValuePair<string, Job>>(jobs))
			{
				Job j = kv.Value;
				float t = Math.Min(1f, j.Watch.ElapsedMilliseconds / (float)j.Ms);
				float k = j.Linear ? t : 1f - (1f - t) * (1f - t) * (1f - t);   // ease-out cubic
				try { j.Step(j.From + (j.To - j.From) * k); }
				catch (ObjectDisposedException) { t = 1f; }
				Job current;
				if (t >= 1f && jobs.TryGetValue(kv.Key, out current) && current == j) jobs.Remove(kv.Key);
			}
			if (jobs.Count == 0) running = false;
		}
	}

	/// <summary>Tema Metro (datar) terang / gelap.</summary>
	public static class Theme
	{
		static bool dark = AppSettings.Get("theme") == "dark";

		public static event EventHandler Changed;
		public static bool IsDark { get { return dark; } }

		public static void SetDark(bool value)
		{
			if (value == dark) return;
			dark = value;
			AppSettings.Set("theme", dark ? "dark" : "light");
			if (Changed != null) Changed(null, EventArgs.Empty);
		}

		// ---------- palet ----------
		// aksen diambil dari ikon logo: merah buku teratas + oranye pita
		public static Color Accent { get { return Color.FromArgb(174, 34, 34); } }
		public static Color Highlight { get { return Color.FromArgb(255, 177, 82); } }
		public static Color AccentText { get { return Color.White; } }
		public static Color AccentLink { get { return dark ? Highlight : Accent; } }
		public static Color Window { get { return dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243); } }
		public static Color Surface { get { return dark ? Color.FromArgb(25, 25, 25) : Color.White; } }
		public static Color Side { get { return dark ? Color.FromArgb(43, 43, 43) : Color.White; } }
		public static Color SidePanel { get { return dark ? Color.FromArgb(37, 37, 37) : Color.FromArgb(249, 249, 249); } }
		public static Color Hover { get { return dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(255, 240, 222); } }
		public static Color Pressed { get { return dark ? Color.FromArgb(78, 78, 78) : Color.FromArgb(255, 224, 189); } }
		public static Color Border { get { return dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(214, 214, 214); } }
		public static Color Text { get { return dark ? Color.FromArgb(232, 232, 232) : Color.FromArgb(28, 28, 28); } }
		public static Color SubText { get { return dark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(96, 96, 96); } }
		public static Color Disabled { get { return dark ? Color.FromArgb(105, 105, 105) : Color.FromArgb(160, 160, 160); } }
		public static Color ErrorBack { get { return dark ? Color.FromArgb(100, 35, 35) : Color.MistyRose; } }

		// title bar: hitam OLED (gelap) atau emas (terang)
		public static Color TitleBar { get { return dark ? Color.Black : Highlight; } }
		public static Color TitleText { get { return dark ? Highlight : Color.Black; } }

		// ---------- font ----------
		public static readonly Font UiFont = new Font("Segoe UI", 9.5f);
		public static readonly Font LinkFont = new Font("Segoe UI", 10f);
		public static readonly Font HeaderFont = new Font(HasFamily("Segoe UI Semilight") ? "Segoe UI Semilight" : "Segoe UI", 12f);

		// ikon: Segoe Fluent Icons (Windows 11), cadangan Segoe MDL2 Assets (Windows 10)
		public static readonly Font IconFont = new Font(HasFamily("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets", 12f);

		static bool HasFamily(string name)
		{
			try { using (FontFamily f = new FontFamily(name)) return true; }
			catch (ArgumentException) { return false; }
		}

		public static Color Mix(Color a, Color b, float t)
		{
			t = Math.Max(0f, Math.Min(1f, t));
			return Color.FromArgb(
				(int)(a.R + (b.R - a.R) * t),
				(int)(a.G + (b.G - a.G) * t),
				(int)(a.B + (b.B - a.B) * t));
		}

		// ---------- Windows ----------
		[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
		static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);
		[DllImport("dwmapi.dll")]
		static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
		[DllImport("user32.dll")]
		static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
		[DllImport("user32.dll")]
		static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
		const int LVM_GETHEADER = 0x101F;

		/// <summary>Judul jendela ikut gelap/terang (Windows 10 1809 ke atas; versi lama mengabaikannya).</summary>
		public static void ApplyTitleBar(Form f)
		{
			try
			{
				int v = dark ? 1 : 0;
				if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
				// Dark memakai hitam OLED; light memakai latar emas dengan teks hitam.
				int caption = ColorTranslator.ToWin32(TitleBar);
				int captionText = ColorTranslator.ToWin32(TitleText);
				DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);
				DwmSetWindowAttribute(f.Handle, 36, ref captionText, 4);
				// paksa bingkai digambar ulang
				SetWindowPos(f.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);
			}
			catch (Exception) { }
		}

		static void ApplyNativeListTheme(ListView list)
		{
			try
			{
				SetWindowTheme(list.Handle, dark ? "DarkMode_Explorer" : "explorer", null);
				IntPtr header = SendMessage(list.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
				if (header != IntPtr.Zero) SetWindowTheme(header, dark ? "DarkMode_ItemsView" : "ItemsView", null);
			}
			catch (Exception) { }
		}

		/// <summary>Pasang sekali pada ListView: datar, warna mengikuti tema. Baris tetap digambar Windows.</summary>
		public static void HookList(ListView list)
		{
			list.BorderStyle = BorderStyle.None;
			// penggambaran ganda: daftar tidak berkedip saat ukurannya dianimasikan
			typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
				.SetValue(list, true, null);
			HeaderTextColor header = new HeaderTextColor();
			list.HandleCreated += delegate
			{
				header.AssignHandle(list.Handle);
				ApplyNativeListTheme(list);
			};
			list.HandleDestroyed += delegate { header.ReleaseHandle(); };
			if (list.IsHandleCreated) header.AssignHandle(list.Handle);
			RefreshList(list);
		}

		public static void RefreshList(ListView list)
		{
			list.BackColor = Surface;
			list.ForeColor = Text;
			if (list.IsHandleCreated) ApplyNativeListTheme(list);
			list.Invalidate(true);
		}

		// Header kolom: latar gelap berasal dari tema Windows, hanya warna teksnya yang perlu diatur
		class HeaderTextColor : NativeWindow
		{
			[StructLayout(LayoutKind.Sequential)]
			struct NMHDR { public IntPtr hwndFrom; public IntPtr idFrom; public int code; }
			[StructLayout(LayoutKind.Sequential)]
			struct NMCUSTOMDRAW { public NMHDR hdr; public int dwDrawStage; public IntPtr hdc; }

			[DllImport("gdi32.dll")]
			static extern int SetTextColor(IntPtr hdc, int color);

			protected override void WndProc(ref Message m)
			{
				const int WM_NOTIFY = 0x4E, NM_CUSTOMDRAW = -12, CDDS_PREPAINT = 1, CDDS_ITEMPREPAINT = 0x10001, CDRF_NOTIFYITEMDRAW = 0x20;
				if (dark && m.Msg == WM_NOTIFY && ((NMHDR)Marshal.PtrToStructure(m.LParam, typeof(NMHDR))).code == NM_CUSTOMDRAW)
				{
					NMCUSTOMDRAW cd = (NMCUSTOMDRAW)Marshal.PtrToStructure(m.LParam, typeof(NMCUSTOMDRAW));
					if (cd.dwDrawStage == CDDS_PREPAINT) { m.Result = (IntPtr)CDRF_NOTIFYITEMDRAW; return; }
					if (cd.dwDrawStage == CDDS_ITEMPREPAINT)
					{
						SetTextColor(cd.hdc, ColorTranslator.ToWin32(SubText));
						m.Result = IntPtr.Zero;
						return;
					}
				}
				base.WndProc(ref m);
			}
		}

		public static void StyleButton(Button b)
		{
			b.FlatStyle = FlatStyle.Flat;
			b.UseVisualStyleBackColor = false;
			b.BackColor = Side;
			b.ForeColor = Text;
			b.FlatAppearance.BorderSize = 1;
			b.FlatAppearance.BorderColor = Border;
			b.FlatAppearance.MouseOverBackColor = Hover;
			b.FlatAppearance.MouseDownBackColor = Pressed;
		}

		public static void StyleLink(LinkLabel l)
		{
			l.Font = LinkFont;
			l.BackColor = Color.Transparent;
			l.LinkBehavior = LinkBehavior.HoverUnderline;
			l.LinkColor = Text;
			l.VisitedLinkColor = Text;
			l.ActiveLinkColor = AccentLink;
		}

		static bool rendererHooked;
		/// <summary>Terapkan tampilan datar ke semua menu, toolbar, dan status bar.</summary>
		public static void ApplyToolStrips()
		{
			ToolStripManager.Renderer = new MetroRenderer();
			if (!rendererHooked)
			{
				rendererHooked = true;
				Changed += delegate { ToolStripManager.Renderer = new MetroRenderer(); };
			}
		}
	}

	class MetroColors : ProfessionalColorTable
	{
		public override Color ToolStripDropDownBackground { get { return Theme.Side; } }
		public override Color ImageMarginGradientBegin { get { return Theme.Side; } }
		public override Color ImageMarginGradientMiddle { get { return Theme.Side; } }
		public override Color ImageMarginGradientEnd { get { return Theme.Side; } }
		public override Color MenuBorder { get { return Theme.Border; } }
		public override Color MenuItemBorder { get { return Theme.Hover; } }
		public override Color MenuItemSelected { get { return Theme.Hover; } }
		public override Color SeparatorDark { get { return Theme.Border; } }
		public override Color SeparatorLight { get { return Theme.Side; } }
		public override Color CheckBackground { get { return Theme.Pressed; } }
		public override Color CheckSelectedBackground { get { return Theme.Pressed; } }
		public override Color CheckPressedBackground { get { return Theme.Pressed; } }
	}

	class MetroRenderer : ToolStripProfessionalRenderer
	{
		public MetroRenderer() : base(new MetroColors()) { RoundedEdges = false; }

		protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
		{
			Color c = e.ToolStrip is StatusStrip ? Theme.Window : Theme.Side;
			Rectangle area = e.ToolStrip is StatusStrip ? new Rectangle(Point.Empty, e.ToolStrip.Size) : e.AffectedBounds;
			using (SolidBrush b = new SolidBrush(c)) e.Graphics.FillRectangle(b, area);
		}

		protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
		{
			if (e.ToolStrip is ToolStripDropDown) { base.OnRenderToolStripBorder(e); return; }
			using (Pen p = new Pen(Theme.Border))
			{
				int y = e.ToolStrip is StatusStrip ? 0 : e.ToolStrip.Height - 1;
				e.Graphics.DrawLine(p, 0, y, e.ToolStrip.Width, y);
			}
		}

		// tombol "lainnya" saat toolbar tidak muat: gambar bawaan terlalu terang untuk tema gelap
		protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
		{
			Rectangle r = new Rectangle(Point.Empty, e.Item.Size);
			using (SolidBrush b = new SolidBrush(e.Item.Pressed ? Theme.Pressed : e.Item.Selected ? Theme.Hover : Theme.Side))
				e.Graphics.FillRectangle(b, r);
			TextRenderer.DrawText(e.Graphics, "»", Theme.UiFont, r, Theme.Text,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
		}

		protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
		{
			if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
			using (SolidBrush b = new SolidBrush(e.Item.Pressed ? Theme.Pressed : Theme.Hover))
				e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
		}

		protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
		{
			e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Disabled;
			base.OnRenderItemText(e);
		}

		protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
		{
			e.ArrowColor = Theme.Text;
			base.OnRenderArrow(e);
		}
	}

	/// <summary>Header sidebar datar: warna memudar saat disorot / dibuka, panah berputar.</summary>
	public static class MetroHeader
	{
		class State
		{
			public int Id;
			public string Icon;
			public float Hover, Open;
			public bool IsOpen;
		}

		static readonly Dictionary<Button, State> states = new Dictionary<Button, State>();
		static int nextId;

		/// <summary>Lebar header yang terlihat selama sidebar dianimasikan (0 = seluruh lebar tombol).</summary>
		public static int VisibleWidth;

		public static void Hook(Button b, string icon)
		{
			State s = new State();
			s.Icon = icon;
			s.Id = ++nextId;
			states[b] = s;
			b.FlatStyle = FlatStyle.Flat;
			b.FlatAppearance.BorderSize = 0;
			b.Cursor = Cursors.Hand;
			b.Height = Dpi.S(44);
			b.MouseEnter += delegate { AnimateHover(b, s, 1f); };
			b.MouseLeave += delegate { AnimateHover(b, s, 0f); };
			b.Paint += delegate(object o, PaintEventArgs e) { Draw(b, s, e.Graphics); };
		}

		static void AnimateHover(Button b, State s, float to)
		{
			Animator.Run("hdr-hover" + s.Id, s.Hover, to, 160, delegate(float v) { s.Hover = v; b.Invalidate(); });
		}

		public static void SetOpen(Button b, bool open)
		{
			State s;
			if (b == null || !states.TryGetValue(b, out s) || s.IsOpen == open) return;
			s.IsOpen = open;
			Animator.Run("hdr-open" + s.Id, s.Open, open ? 1f : 0f, 220, delegate(float v) { s.Open = v; b.Invalidate(); });
		}

		static void Draw(Button b, State s, Graphics g)
		{
			Rectangle r = b.ClientRectangle;
			Color back = Theme.Mix(Theme.Mix(Theme.Side, Theme.Hover, s.Hover),
				Theme.Mix(Theme.Accent, Color.White, s.Hover * 0.12f), s.Open);
			Color fore = Theme.Mix(Theme.Text, Theme.AccentText, s.Open);
			using (SolidBrush br = new SolidBrush(back)) g.FillRectangle(br, r);
			using (SolidBrush br = new SolidBrush(Theme.Highlight))
				g.FillRectangle(br, 0, 0, (int)Math.Round(Dpi.S(4) * Math.Max(s.Hover, s.Open)), r.Height);
			using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, r.Bottom - 1, r.Right, r.Bottom - 1);

			// saat diciutkan ikon bergeser halus ke tengah deretan
			int seen = VisibleWidth > 0 ? VisibleWidth : r.Width;
			float narrow = Math.Max(0f, Math.Min(1f, (Dpi.S(200) - seen) / (float)Dpi.S(124)));
			int iconX = (int)Math.Round(Dpi.S(4) + narrow * Dpi.S(14));
			TextRenderer.DrawText(g, s.Icon, Theme.IconFont, new Rectangle(iconX, 0, Dpi.S(40), r.Height), fore,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			if (r.Width < Dpi.S(100)) return;   // diciutkan: hanya ikon

			Rectangle tr = new Rectangle(iconX + Dpi.S(40), 0, r.Width - Dpi.S(72), r.Height);
			TextRenderer.DrawText(g, b.Text, Theme.HeaderFont, tr, fore,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

			// panah: menghadap kanan saat tertutup, ke bawah saat terbuka
			GraphicsState gs = g.Save();
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TranslateTransform(r.Right - Dpi.S(17), r.Height / 2f);
			g.RotateTransform(90f * s.Open);
			float a = Dpi.Factor * 4f;
			using (Pen p = new Pen(fore, Dpi.Factor * 1.6f))
				g.DrawLines(p, new PointF[] { new PointF(-a / 2, -a), new PointF(a / 2, 0), new PointF(-a / 2, a) });
			g.Restore(gs);
		}
	}

	/// <summary>Strip tab title bar bergaya Firefox. Tab pertama tidak bisa ditutup.</summary>
	public class MetroTabControl : TabControl
	{
		int hoverTab = -1;
		bool hoverClose;

		public MetroTabControl()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			SizeMode = TabSizeMode.Fixed;
			ItemSize = new Size(Dpi.S(176), Dpi.S(36));
		}

		int reservedRight;
		bool fitting;
		/// <summary>Lebar di ujung kanan strip yang tidak boleh ditempati tab (tombol jendela).</summary>
		public int ReservedRight
		{
			get { return reservedRight; }
			set { reservedRight = value; FitTabs(); }
		}

		// tab menyempit bila banyak, agar tidak menabrak tombol jendela
		void FitTabs()
		{
			// mengubah ItemSize membuat TabControl mengubah ukurannya sendiri sesaat -> cegah rekursi
			if (fitting || TabCount == 0) return;
			int w = Math.Max(Dpi.S(36), Math.Min(Dpi.S(176), (Width - reservedRight - Dpi.S(4)) / TabCount));
			if (ItemSize.Width == w) return;
			fitting = true;
			try { ItemSize = new Size(w, ItemSize.Height); }
			finally { fitting = false; }
			Invalidate();
		}

		protected override void OnControlAdded(ControlEventArgs e)
		{
			base.OnControlAdded(e);
			FitTabs();
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			FitTabs();
		}

		bool InEmptyStrip(Point p)
		{
			if (TabCount == 0 || p.Y >= GetTabRect(0).Bottom) return false;
			for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(p)) return false;
			return true;
		}

		bool InResizeZone(Point p)
		{
			Form f = FindForm();
			return f != null && f.WindowState == FormWindowState.Normal && p.Y < WindowChrome.ResizeZone;
		}

		// TabControl asli menangani klik mouse di strip-nya sendiri, sehingga OnMouseDown tidak andal
		// untuk area kosong di antara tab dan tombol jendela. Cegat langsung di WndProc.
		protected override void WndProc(ref Message m)
		{
			const int WM_LBUTTONDOWN = 0x201, WM_LBUTTONDBLCLK = 0x203, WM_NCHITTEST = 0x84, HTCLIENT = 1;
			if (m.Msg == WM_NCHITTEST)
			{
				// SysTabControl32 membalas HTTRANSPARENT di strip kosong, sehingga klik lari ke panel di bawahnya
				base.WndProc(ref m);
				if (m.Result == (IntPtr)(-1))
				{
					long h = m.LParam.ToInt64();
					Point sp = PointToClient(new Point((short)(h & 0xFFFF), (short)((h >> 16) & 0xFFFF)));
					if (InResizeZone(sp) || InEmptyStrip(sp)) m.Result = (IntPtr)HTCLIENT;
				}
				return;
			}
			if (m.Msg == 0x205)   // WM_RBUTTONUP: klik kanan di strip kosong -> menu sistem Windows
			{
				long r = m.LParam.ToInt64();
				if (InEmptyStrip(new Point((short)(r & 0xFFFF), (short)((r >> 16) & 0xFFFF))))
				{
					WindowChrome.ShowSystemMenu(FindForm());
					return;
				}
			}
			if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
			{
				long l = m.LParam.ToInt64();
				Point p = new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF));
				int hit = InResizeZone(p) ? WindowChrome.HTTOP : InEmptyStrip(p) ? WindowChrome.HTCAPTION : 0;
				if (hit != 0)
				{
					WindowChrome.NonClientMouseDown(FindForm(), hit, m.Msg == WM_LBUTTONDBLCLK ? 2 : 1);
					return;
				}
			}
			base.WndProc(ref m);
		}

		public Rectangle CloseRect(int index)
		{
			Rectangle r = GetTabRect(index);
			int sz = Dpi.S(18);
			return new Rectangle(r.Right - sz - Dpi.S(5), r.Top + (r.Height - sz) / 2, sz, sz);
		}

		protected override void OnSelectedIndexChanged(EventArgs e)
		{
			base.OnSelectedIndexChanged(e);
			Invalidate();
		}

		protected override void OnControlRemoved(ControlEventArgs e)
		{
			base.OnControlRemoved(e);
			hoverTab = -1;
			if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { FitTabs(); Invalidate(); });
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			int t = -1;
			for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) { t = i; break; }
			bool c = t > 0 && CloseRect(t).Contains(e.Location);
			Cursor = InResizeZone(e.Location) ? Cursors.SizeNS : Cursors.Default;
			if (t != hoverTab || c != hoverClose) { hoverTab = t; hoverClose = c; Invalidate(); }
			base.OnMouseMove(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			Cursor = Cursors.Default;
			if (hoverTab != -1) { hoverTab = -1; hoverClose = false; Invalidate(); }
			base.OnMouseLeave(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Theme.Surface);
			if (TabCount == 0) return;
			Rectangle first = GetTabRect(0);
			using (SolidBrush band = new SolidBrush(Theme.TitleBar)) g.FillRectangle(band, 0, 0, ClientSize.Width, first.Bottom);
			using (Pen separator = new Pen(Theme.Border)) g.DrawLine(separator, 0, first.Bottom - 1, ClientSize.Width, first.Bottom - 1);

			for (int pass = 0; pass < 2; pass++)
			{
				for (int i = 0; i < TabCount; i++)
				{
					bool selected = i == SelectedIndex;
					if (selected != (pass == 1)) continue;
					Rectangle r = GetTabRect(i);
					r.Inflate(-Dpi.S(2), 0);
					using (GraphicsPath shape = FirefoxTabShape(r, Dpi.S(8)))
					using (SolidBrush b = new SolidBrush(selected ? Theme.Surface : (i == hoverTab ? Theme.Hover : Theme.SidePanel)))
					using (Pen outline = new Pen(Theme.Border))
					{
						g.FillPath(b, shape);
						g.DrawPath(outline, shape);
					}

					bool closable = i > 0;
					Rectangle tr = new Rectangle(r.Left + Dpi.S(11), r.Top, r.Width - Dpi.S(20) - (closable ? Dpi.S(24) : 0), r.Height);
					TextRenderer.DrawText(g, TabPages[i].Text, Font, tr, selected ? Theme.Text : Theme.SubText,
						TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

					if (!closable) continue;
					Rectangle c = CloseRect(i);
					bool hot = i == hoverTab && hoverClose;
					if (hot) using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 17, 35))) g.FillEllipse(b, c);
					g.SmoothingMode = SmoothingMode.AntiAlias;
					using (Pen p = new Pen(hot ? Color.White : Theme.SubText, Math.Max(1.4f, Dpi.Factor * 1.2f)))
					{
						int m = Dpi.S(5);
						g.DrawLine(p, c.Left + m, c.Top + m, c.Right - m, c.Bottom - m);
						g.DrawLine(p, c.Right - m, c.Top + m, c.Left + m, c.Bottom - m);
					}
					g.SmoothingMode = SmoothingMode.Default;
				}
			}
		}

		static GraphicsPath FirefoxTabShape(Rectangle r, int radius)
		{
			GraphicsPath p = new GraphicsPath();
			if (r.Width <= radius * 2 || r.Height <= radius) { p.AddRectangle(r); return p; }
			p.StartFigure();
			p.AddLine(r.Left, r.Bottom, r.Left, r.Top + radius);
			p.AddArc(r.Left, r.Top, radius * 2, radius * 2, 180, 90);
			p.AddLine(r.Left + radius, r.Top, r.Right - radius, r.Top);
			p.AddArc(r.Right - radius * 2, r.Top, radius * 2, radius * 2, 270, 90);
			p.AddLine(r.Right, r.Top + radius, r.Right, r.Bottom);
			p.CloseFigure();
			return p;
		}
	}
}
