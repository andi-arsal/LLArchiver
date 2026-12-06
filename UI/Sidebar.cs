using System;
using System.Drawing;
using System.Windows.Forms;

namespace LLArchiver
{
	/// <summary>Kode karakter ikon dari font Segoe Fluent Icons / Segoe MDL2 Assets.</summary>
	static class Glyph
	{
		public const string Menu = "\uE700";
		public const string Navigation = "\uE8B7";
		public const string ActiveArchive = "\uE8E5";
		public const string Archive = "\uE7B8";
		public const string File = "\uE7C3";
		public const string Tools = "\uE90F";
		public const string About = "\uE946";
	}

	// Sidebar bisa diciutkan menjadi deretan ikon, atau dilebarkan dengan ikon + teks.
	public partial class MainForm
	{
		bool sidebarCollapsed;
		Panel rememberedPanel;      // panel akordeon yang dibuka kembali saat sidebar dilebarkan
		Panel pendingPanel;         // menunggu geseran selesai sebelum dibuka
		bool toggleHover;

		static int SidebarFullWidth { get { return Dpi.S(200); } }
		static int SidebarRailWidth { get { return Dpi.S(76); } }   // cukup untuk tombol menu + ikon aplikasi

		Rectangle ToggleRect { get { return new Rectangle(0, 0, Dpi.S(40), TitleHeight); } }

		Button[] SidebarHeaders
		{
			get { return new Button[] { btnNavHeader, btnArchiveHeader, btnFileHeader, btnToolsHeader, btnAboutHeader, btnArcHeader }; }
		}

		void SetSidebarWidth(int w)
		{
			SuspendLayout();
			panelKiri.Width = w;
			panelKanan.SetBounds(w, 0, ClientSize.Width - w, ClientSize.Height);
			ResumeLayout(true);
			Invalidate();
			foreach (Control c in panelKiri.Controls) if (c is Button) c.Invalidate();
		}

		// Agar mulus, tidak ada tata letak ulang di tiap frame: sidebar dibiarkan selebar penuh dan panel kanan
		// (yang berada di atasnya) hanya digeser menutupi atau membukanya. Ukuran pas diterapkan di akhir.
		void AnimateSidebar(int to, MethodInvoker done)
		{
			int from = panelKanan.Left;
			int full = SidebarFullWidth;
			SuspendLayout();
			panelKiri.Width = full;
			panelKanan.SetBounds(from, 0, ClientSize.Width - Math.Min(from, to), ClientSize.Height);
			panelKanan.BringToFront();
			captionButtons.BringToFront();
			ResumeLayout(false);
			MetroHeader.VisibleWidth = from;
			Invalidate(new Rectangle(0, 0, full, TitleHeight));
			panelKanan.Refresh();   // gambar ulang karena ukuran baru diselesaikan dulu, sebelum waktu animasi berjalan

			Animator.RunLinear("sidebar", 200, delegate(float t)
			{
				if (IsDisposed) return;
				if (t >= 1f)
				{
					MetroHeader.VisibleWidth = 0;
					SetSidebarWidth(to);
					if (done != null) done();
					return;
				}
				double k = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;   // ease-in-out cubic
				int w = (int)Math.Round(from + (to - from) * k);
				if (w == panelKanan.Left) return;
				MetroHeader.VisibleWidth = w;
				panelKanan.Left = w;
				foreach (Control c in panelKiri.Controls)
					if (c is Button && c.Visible) { c.Invalidate(); c.Update(); }
			});
		}

		Panel OpenPanel()
		{
			foreach (Panel p in panelHeights.Keys)
			{
				int t;
				if (accTarget.TryGetValue(p, out t) ? t > 0 : p.Height > 0) return p;
			}
			return null;
		}

		void ToggleSidebar()
		{
			SetSidebarCollapsed(!sidebarCollapsed, true);
			AppSettings.Set("sidebar", sidebarCollapsed ? "collapsed" : "expanded");
		}

		void SetSidebarCollapsed(bool value, bool animate)
		{
			if (value == sidebarCollapsed) return;
			int to = value ? SidebarRailWidth : SidebarFullWidth;
			// akordeon dan geseran dijalankan bergantian, tidak bersamaan, agar tiap frame tetap ringan
			if (value)
			{
				Panel open = OpenPanel();
				if (open != null) ToggleAccordion(open);   // tutup dulu, selagi sidebar masih dianggap lebar
				rememberedPanel = open ?? pendingPanel;
				pendingPanel = null;
				sidebarCollapsed = true;
				if (!animate) SetSidebarWidth(to);
				else if (open == null) AnimateSidebar(to, null);
				else Animator.RunLinear("sidebar", AccordionMs, delegate(float t) { if (t >= 1f && !IsDisposed) AnimateSidebar(to, null); });
			}
			else
			{
				sidebarCollapsed = false;
				pendingPanel = rememberedPanel;
				if (animate) AnimateSidebar(to, OpenPendingPanel);
				else { SetSidebarWidth(to); OpenPendingPanel(); }
			}
			UpdateSidebarTips();
		}

		void OpenPendingPanel()
		{
			Panel p = pendingPanel;
			pendingPanel = null;
			// panel yang sudah tidak berlaku (arsip ditutup / tidak ada file terpilih) diganti Navigation
			if (p == panelArcCmd && ActiveArchiveView == null) p = panelNav;
			if (p == panelFile && listView1.SelectedItems.Count == 0) p = panelNav;
			if (p != null && OpenPanel() != p) ToggleAccordion(p);
		}

		// klik header: saat diciutkan, lebarkan sidebar lalu buka bagian tersebut
		void HeaderClick(Panel panel)
		{
			if (!sidebarCollapsed) { ToggleAccordion(panel); return; }
			rememberedPanel = panel;
			ToggleSidebar();
		}

		// nama bagian muncul sebagai tooltip ketika hanya ikonnya yang terlihat
		void UpdateSidebarTips()
		{
			foreach (Button b in SidebarHeaders)
				if (b != null) navTip.SetToolTip(b, sidebarCollapsed ? b.Text : null);
		}

		void SetToggleHover(bool value)
		{
			if (value == toggleHover) return;
			toggleHover = value;
			navTip.SetToolTip(this, value ? Loc.T(sidebarCollapsed ? "Lebarkan sidebar (Ctrl+B)" : "Ciutkan sidebar (Ctrl+B)") : null);
			Invalidate(ToggleRect);
		}
	}
}
