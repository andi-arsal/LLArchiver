using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Gaya Metro untuk jendela dialog: warna tema, kontrol datar, dan muncul memudar.</summary>
	public static class MetroDialog
	{
		[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
		static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

		static int nextFade;

		/// <summary>Panggil di akhir konstruktor dialog (setelah AcceptButton ditetapkan).</summary>
		public static void Apply(Form f)
		{
			Colors(f);
			FadeOnShow(f);
		}

		/// <summary>Hanya warna dan gaya kontrol (tanpa animasi muncul).</summary>
		public static void Colors(Form f)
		{
			f.BackColor = Theme.Window;
			f.ForeColor = Theme.Text;
			StyleChildren(f, f.AcceptButton as Button);
			f.HandleCreated += delegate { Theme.ApplyTitleBar(f); };
			if (f.IsHandleCreated) Theme.ApplyTitleBar(f);
		}

		public static void FadeOnShow(Form f)
		{
			string key = "dlgfade" + (++nextFade);
			f.Opacity = 0;
			f.Shown += delegate { FadeIn(f, key); };
		}

		public static void FadeIn(Form f, string key)
		{
			Animator.Run(key, 0f, 1f, 160, delegate(float v) { if (!f.IsDisposed) f.Opacity = v; });
		}

		static void StyleChildren(Control parent, Button primary)
		{
			foreach (Control c in parent.Controls)
			{
				if (c is Button) StyleButton((Button)c, c == primary);
				else if (c is TextBox) StyleTextBox((TextBox)c);
				else if (c is ComboBox) StyleCombo((ComboBox)c);
				else if (c is CheckBox) HookToggle((ButtonBase)c, false);
				else if (c is RadioButton) HookToggle((ButtonBase)c, true);
				else if (c is Label) StyleLabel((Label)c);
				else if (c is GroupBox)
				{
					HookGroup((GroupBox)c);
					StyleChildren(c, primary);
				}
				else StyleChildren(c, primary);
			}
		}

		static void StyleButton(Button b, bool primary)
		{
			Theme.StyleButton(b);
			b.Cursor = Cursors.Hand;
			if (!primary) return;
			b.BackColor = Theme.Accent;
			b.ForeColor = Theme.AccentText;
			b.FlatAppearance.BorderColor = Theme.Accent;
			b.FlatAppearance.MouseOverBackColor = Theme.Mix(Theme.Accent, Color.White, 0.15f);
			b.FlatAppearance.MouseDownBackColor = Theme.Mix(Theme.Accent, Color.Black, 0.2f);
		}

		static void StyleTextBox(TextBox t)
		{
			t.BorderStyle = BorderStyle.FixedSingle;
			t.BackColor = Theme.Surface;
			t.ForeColor = Theme.Text;
			if (t.Multiline) ScrollTheme(t);
		}

		/// <summary>Scrollbar bawaan kontrol mengikuti tema gelap.</summary>
		public static void ScrollTheme(Control c)
		{
			c.HandleCreated += delegate
			{
				try { if (Theme.IsDark) SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }
				catch (Exception) { }
			};
		}

		static void StyleCombo(ComboBox c)
		{
			c.FlatStyle = FlatStyle.Flat;
			Control host = c.Parent;
			host.Paint += delegate(object s, PaintEventArgs e)
			{
				using (Pen p = new Pen(Theme.Border))
					e.Graphics.DrawRectangle(p, c.Left - 1, c.Top - 1, c.Width + 1, c.Height + 1);
			};
			c.LocationChanged += delegate { host.Invalidate(); };
			c.BackColor = Theme.Surface;
			c.ForeColor = Theme.Text;
			c.HandleCreated += delegate
			{
				try { if (Theme.IsDark) SetWindowTheme(c.Handle, "DarkMode_CFD", null); }
				catch (Exception) { }
			};
		}

		static void StyleLabel(Label l)
		{
			if (l.ForeColor == Color.Firebrick) { if (Theme.IsDark) l.ForeColor = Color.FromArgb(255, 128, 112); }
			else if (l.ForeColor == SystemColors.GrayText) l.ForeColor = Theme.SubText;
			else l.ForeColor = Theme.Text;
		}

		static Color BackOf(Control c)
		{
			return c.Parent != null ? c.Parent.BackColor : Theme.Window;
		}

		// ---------- kotak centang & tombol radio datar ----------
		static void HookToggle(ButtonBase b, bool radio)
		{
			bool hover = false;
			b.MouseEnter += delegate { hover = true; b.Invalidate(); };
			b.MouseLeave += delegate { hover = false; b.Invalidate(); };
			b.GotFocus += delegate { b.Invalidate(); };
			b.LostFocus += delegate { b.Invalidate(); };
			b.Paint += delegate(object s, PaintEventArgs e) { DrawToggle(b, radio, hover, e.Graphics); };
		}

		static void DrawToggle(ButtonBase b, bool radio, bool hover, Graphics g)
		{
			bool on = radio ? ((RadioButton)b).Checked : ((CheckBox)b).Checked;
			g.Clear(BackOf(b));

			int size = Math.Max(12, (int)Math.Round(b.Font.GetHeight(g) * 0.85f));
			Rectangle box = new Rectangle(1, (b.ClientSize.Height - size) / 2, size, size);
			Color edge = !b.Enabled ? Theme.Disabled : (on || hover || b.Focused ? Theme.Accent : Theme.SubText);
			if (Theme.IsDark && b.Enabled && (hover || b.Focused)) edge = Theme.Highlight;
			Color fill = on ? (b.Enabled ? Theme.Accent : Theme.Disabled) : Theme.Surface;

			g.SmoothingMode = SmoothingMode.AntiAlias;
			float pen = Math.Max(1f, size / 12f);
			if (radio)
			{
				using (SolidBrush br = new SolidBrush(Theme.Surface)) g.FillEllipse(br, box);
				using (Pen p = new Pen(edge, pen)) g.DrawEllipse(p, box);
				if (on)
					using (SolidBrush br = new SolidBrush(b.Enabled ? Theme.Accent : Theme.Disabled))
						g.FillEllipse(br, Rectangle.Inflate(box, -size / 4, -size / 4));
			}
			else
			{
				g.SmoothingMode = SmoothingMode.None;
				using (SolidBrush br = new SolidBrush(fill)) g.FillRectangle(br, box);
				using (Pen p = new Pen(edge, pen)) g.DrawRectangle(p, box);
				if (on)
				{
					g.SmoothingMode = SmoothingMode.AntiAlias;
					using (Pen p = new Pen(Color.White, size / 7f))
						g.DrawLines(p, new PointF[] {
							new PointF(box.X + size * 0.2f, box.Y + size * 0.52f),
							new PointF(box.X + size * 0.42f, box.Y + size * 0.74f),
							new PointF(box.X + size * 0.82f, box.Y + size * 0.28f) });
				}
			}
			g.SmoothingMode = SmoothingMode.None;

			int x = box.Right + size / 2;
			TextRenderer.DrawText(g, b.Text, b.Font, new Rectangle(x, 0, b.ClientSize.Width - x, b.ClientSize.Height),
				b.Enabled ? Theme.Text : Theme.Disabled,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
		}

		// ---------- kotak grup datar ----------
		static void HookGroup(GroupBox box)
		{
			box.ForeColor = Theme.Text;
			box.Paint += delegate(object s, PaintEventArgs e)
			{
				Graphics g = e.Graphics;
				g.Clear(BackOf(box));
				Size ts = TextRenderer.MeasureText(g, box.Text, box.Font);
				int top = ts.Height / 2;
				using (Pen p = new Pen(Theme.Border)) g.DrawRectangle(p, 0, top, box.Width - 1, box.Height - top - 1);
				Rectangle tr = new Rectangle(Dpi.S(8), 0, Math.Min(ts.Width, box.Width - Dpi.S(12)), ts.Height);
				using (SolidBrush br = new SolidBrush(BackOf(box))) g.FillRectangle(br, tr);
				TextRenderer.DrawText(g, box.Text, box.Font, tr, Theme.AccentLink,
					TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
			};
		}
	}

	/// <summary>Progress bar datar: nilai bergerak halus; mode marquee bila ukuran total tidak diketahui.</summary>
	public class MetroProgressBar : Control
	{
		float shown;
		int target;
		Timer marqueeTimer;
		Stopwatch marqueeWatch;

		public MetroProgressBar()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		/// <summary>0 sampai 1000.</summary>
		public int Value
		{
			get { return target; }
			set
			{
				int v = Math.Max(0, Math.Min(1000, value));
				if (v == target) return;
				target = v;
				Animator.Run("progress" + GetHashCode(), shown, v, 120, delegate(float x)
				{
					if (!IsDisposed) { shown = x; Invalidate(); }
				});
			}
		}

		public void StartMarquee()
		{
			if (marqueeTimer != null) return;
			marqueeWatch = Stopwatch.StartNew();
			marqueeTimer = new Timer();
			marqueeTimer.Interval = 20;
			marqueeTimer.Tick += delegate { Invalidate(); };
			marqueeTimer.Start();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing && marqueeTimer != null) { marqueeTimer.Dispose(); marqueeTimer = null; }
			base.Dispose(disposing);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Theme.IsDark ? Color.FromArgb(60, 60, 60) : Color.FromArgb(222, 222, 222));
			RectangleF r;
			if (marqueeTimer != null)
			{
				float w = Width * 0.28f;
				float t = (marqueeWatch.ElapsedMilliseconds % 1400) / 1400f;
				r = new RectangleF(-w + (Width + w) * t, 0, w, Height);
			}
			else r = new RectangleF(0, 0, Width * shown / 1000f, Height);
			if (r.Width <= 0) return;
			using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, 0, r.Width + 1, Height + 1), Theme.Accent, Theme.Highlight, 0f))
				g.FillRectangle(b, r);
		}
	}
}
