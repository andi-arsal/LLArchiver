using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Panel berbingkai tipis 1 piksel sewarna tema (daftar, bar lokasi, kotak isian).</summary>
	public class BorderPanel : Panel
	{
		bool accent;

		public BorderPanel()
		{
			Padding = new Padding(1);
			SetStyle(ControlStyles.ResizeRedraw, true);
		}

		/// <summary>Bingkai berwarna aksen, mis. saat kotak isian di dalamnya sedang aktif.</summary>
		public bool Accented
		{
			get { return accent; }
			set { accent = value; Invalidate(); }
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			using (Pen p = new Pen(accent ? Theme.AccentLink : Theme.Border))
				e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
		}
	}

	/// <summary>Dasar tombol datar yang digambar sendiri: melacak keadaan disorot dan ditekan.</summary>
	public abstract class PickerButtonBase : Button
	{
		protected bool Hot, Down;

		protected PickerButtonBase()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
		protected override void OnMouseLeave(EventArgs e) { Hot = false; Invalidate(); base.OnMouseLeave(e); }
		protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } base.OnMouseDown(e); }
		protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }

		protected void FocusMark(Graphics g)
		{
			if (!Focused || !ShowFocusCues) return;
			using (Pen p = new Pen(Theme.AccentLink)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
		}
	}

	public enum PickerGlyph { Back, Up, Views }

	/// <summary>Tombol toolbar datar (Kembali / Naik / Tampilan) dengan ikon garis.</summary>
	public class PickerToolButton : PickerButtonBase
	{
		readonly PickerGlyph glyph;

		public PickerToolButton(PickerGlyph glyph)
		{
			this.glyph = glyph;
			TabStop = false;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Enabled && Down ? Theme.Pressed : (Enabled && Hot ? Theme.Hover : Parent.BackColor));
			Color ink = Enabled ? Theme.Text : Theme.Disabled;

			// ikon dirancang pada petak 16x16 lalu diskalakan sesuai DPI
			GraphicsState state = g.Save();
			float unit = Dpi.S(16) / 16f;
			int arrow = glyph == PickerGlyph.Views ? Dpi.S(8) : 0;
			g.TranslateTransform((Width - arrow - 16 * unit) / 2, (Height - 16 * unit) / 2);
			g.ScaleTransform(unit, unit);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen p = new Pen(ink, 1.5f))
			{
				if (glyph == PickerGlyph.Back)
				{
					g.DrawLine(p, 2, 8, 14, 8);
					g.DrawLines(p, new PointF[] { new PointF(7, 3), new PointF(2, 8), new PointF(7, 13) });
				}
				else if (glyph == PickerGlyph.Up)
				{
					g.DrawLine(p, 8, 2.5f, 8, 14);
					g.DrawLines(p, new PointF[] { new PointF(3, 7.5f), new PointF(8, 2.5f), new PointF(13, 7.5f) });
				}
				else
				{
					using (SolidBrush b = new SolidBrush(Enabled ? Theme.AccentLink : Theme.Disabled))
						for (int y = 3; y <= 11; y += 4) g.FillRectangle(b, 1, y, 3, 2);
					for (int y = 4; y <= 12; y += 4) g.DrawLine(p, 7, y, 15, y);
				}
			}
			g.Restore(state);

			if (glyph == PickerGlyph.Views)
			{
				int x = Width - Dpi.S(10), y = Height / 2 - 1;
				using (SolidBrush b = new SolidBrush(ink))
					g.FillPolygon(b, new Point[] { new Point(x, y), new Point(x + 7, y), new Point(x + 3, y + 4) });
			}
			FocusMark(g);
		}
	}

	/// <summary>Tombol bar lokasi: ikon besar dengan teks di bawahnya; lokasi aktif diberi garis aksen.</summary>
	public class PickerPlaceButton : PickerButtonBase
	{
		bool current;

		public bool Current
		{
			get { return current; }
			set { if (current != value) { current = value; Invalidate(); } }
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.Clear(Down ? Theme.Pressed : (Hot || current ? Theme.Hover : Parent.BackColor));
			if (current)
				using (SolidBrush b = new SolidBrush(Theme.IsDark ? Theme.Highlight : Theme.Accent))
					g.FillRectangle(b, 0, 0, Dpi.S(3), Height);
			if (Image != null) g.DrawImage(Image, (Width - Image.Width) / 2, Dpi.S(5), Image.Width, Image.Height);
			Rectangle t = new Rectangle(2, Dpi.S(40), Width - 4, Height - Dpi.S(40));
			TextRenderer.DrawText(g, Text, Font, t, Theme.Text,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			FocusMark(g);
		}
	}
}
