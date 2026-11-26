using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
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

	/// <summary>Animasi ringan: satu timer bersama yang hanya berjalan selama ada animasi.</summary>
	public static class Animator
	{
		class Job
		{
			public float From, To;
			public int Ms;
			public Stopwatch Watch;
			public Action<float> Step;
		}

		static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();
		static Timer timer;

		/// <summary>Animasikan nilai dari from ke to. Animasi dengan key yang sama menggantikan yang lama.</summary>
		public static void Run(string key, float from, float to, int ms, Action<float> step)
		{
			Job j = new Job();
			j.From = from; j.To = to; j.Ms = Math.Max(1, ms); j.Step = step;
			j.Watch = Stopwatch.StartNew();
			jobs[key] = j;
			if (timer == null)
			{
				timer = new Timer();
				timer.Interval = 15;
				timer.Tick += Tick;
			}
			timer.Start();
		}

		static void Tick(object sender, EventArgs e)
		{
			foreach (KeyValuePair<string, Job> kv in new List<KeyValuePair<string, Job>>(jobs))
			{
				Job j = kv.Value;
				float t = Math.Min(1f, j.Watch.ElapsedMilliseconds / (float)j.Ms);
				float k = 1f - (1f - t) * (1f - t) * (1f - t);   // ease-out cubic
				try { j.Step(j.From + (j.To - j.From) * k); }
				catch (ObjectDisposedException) { t = 1f; }
				Job current;
				if (t >= 1f && jobs.TryGetValue(kv.Key, out current) && current == j) jobs.Remove(kv.Key);
			}
			if (jobs.Count == 0) timer.Stop();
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

		// ---------- font ----------
		public static readonly Font UiFont = new Font("Segoe UI", 9.5f);
		public static readonly Font LinkFont = new Font("Segoe UI", 10f);
		public static readonly Font HeaderFont = new Font(HasFamily("Segoe UI Semilight") ? "Segoe UI Semilight" : "Segoe UI", 12f);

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
				// Windows 11: warna judul disamakan dengan tema (menggantikan warna aksen sistem)
				int caption = ColorTranslator.ToWin32(Side);
				int captionText = ColorTranslator.ToWin32(Text);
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
			public float Hover, Open;
			public bool IsOpen;
		}

		static readonly Dictionary<Button, State> states = new Dictionary<Button, State>();
		static int nextId;

		public static void Hook(Button b)
		{
			State s = new State();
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

			Rectangle tr = new Rectangle(Dpi.S(11), 0, r.Width - Dpi.S(40), r.Height);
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

	/// <summary>TabControl datar bergaya Metro: garis aksen bergeser halus ke tab aktif. Tab pertama tidak bisa ditutup.</summary>
	public class MetroTabControl : TabControl
	{
		float lineX, lineW;
		bool lineReady;
		int hoverTab = -1;
		bool hoverClose;

		public MetroTabControl()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
			SizeMode = TabSizeMode.Fixed;
			ItemSize = new Size(Dpi.S(160), Dpi.S(32));
		}

		public Rectangle CloseRect(int index)
		{
			Rectangle r = GetTabRect(index);
			int sz = Dpi.S(18);
			return new Rectangle(r.Right - sz - Dpi.S(5), r.Top + (r.Height - sz) / 2, sz, sz);
		}

		void MoveLine(bool animate)
		{
			if (SelectedIndex < 0 || SelectedIndex >= TabCount || !IsHandleCreated) return;
			Rectangle r = GetTabRect(SelectedIndex);
			if (!animate || !lineReady) { lineX = r.X; lineW = r.Width; lineReady = true; Invalidate(); return; }
			float x0 = lineX, w0 = lineW;
			Animator.Run("tabline" + Handle, 0f, 1f, 200, delegate(float t)
			{
				if (IsDisposed) return;
				lineX = x0 + (r.X - x0) * t;
				lineW = w0 + (r.Width - w0) * t;
				Invalidate();
			});
		}

		protected override void OnSelectedIndexChanged(EventArgs e)
		{
			MoveLine(true);
			base.OnSelectedIndexChanged(e);
		}

		protected override void OnControlRemoved(ControlEventArgs e)
		{
			base.OnControlRemoved(e);
			hoverTab = -1;
			if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { MoveLine(true); });
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			int t = -1;
			for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) { t = i; break; }
			bool c = t > 0 && CloseRect(t).Contains(e.Location);
			if (t != hoverTab || c != hoverClose) { hoverTab = t; hoverClose = c; Invalidate(); }
			base.OnMouseMove(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			if (hoverTab != -1) { hoverTab = -1; hoverClose = false; Invalidate(); }
			base.OnMouseLeave(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Theme.Window);
			if (TabCount == 0) return;
			if (!lineReady) MoveLine(false);

			for (int i = 0; i < TabCount; i++)
			{
				Rectangle r = GetTabRect(i);
				bool selected = i == SelectedIndex;
				Color back = selected ? Theme.Surface : (i == hoverTab ? Theme.Hover : Theme.Window);
				using (SolidBrush b = new SolidBrush(back)) g.FillRectangle(b, r);

				bool closable = i > 0;
				Rectangle tr = new Rectangle(r.Left + Dpi.S(10), r.Top, r.Width - Dpi.S(18) - (closable ? Dpi.S(22) : 0), r.Height);
				TextRenderer.DrawText(g, TabPages[i].Text, Font, tr, selected ? Theme.Text : Theme.SubText,
					TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

				if (!closable) continue;
				Rectangle c = CloseRect(i);
				bool hot = i == hoverTab && hoverClose;
				if (hot) using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 17, 35))) g.FillRectangle(b, c);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (Pen p = new Pen(hot ? Color.White : Theme.SubText, Math.Max(1.4f, Dpi.Factor * 1.2f)))
				{
					int m = Dpi.S(5);
					g.DrawLine(p, c.Left + m, c.Top + m, c.Right - m, c.Bottom - m);
					g.DrawLine(p, c.Right - m, c.Top + m, c.Left + m, c.Bottom - m);
				}
				g.SmoothingMode = SmoothingMode.Default;
			}

			using (SolidBrush b = new SolidBrush(Theme.IsDark ? Theme.Highlight : Theme.Accent))
				g.FillRectangle(b, lineX, GetTabRect(0).Bottom - Dpi.S(3), lineW, Dpi.S(3));
		}
	}
}
