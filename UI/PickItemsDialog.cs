using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using LLArchiver.Archives;

namespace LLArchiver
{
	/// <summary>
	/// Dialog pilih file DAN folder sekaligus. Susunannya mengikuti dialog "Open" klasik ("Lihat di", bar lokasi
	/// di kiri, daftar berkolom, "Nama file"/"Jenis file"), tampilannya gaya Metro mengikuti tema aplikasi.
	/// Folder yang dipilih ikut beserta isinya.
	/// </summary>
	public class PickItemsDialog : Form
	{
		/// <summary>Isi kotak "Lihat di".</summary>
		class Location_
		{
			public string Text, Path, Icon;
			public int Indent;
			public override string ToString() { return Text; }
		}

		ComboBox cboLookIn = new ComboBox();
		ListView lv = new ListView();
		Panel places = new Panel();
		TextBox txtNames = new TextBox();
		ComboBox cboType = new ComboBox();
		List<Button> placeButtons = new List<Button>();
		ImageList icons = new ImageList();
		ToolTip tips = new ToolTip();
		PickerToolButton btnBack, btnUp, btnViews;
		ToolStripMenuItem miList, miDetails;
		ContextMenuStrip viewMenu = new ContextMenuStrip();
		string current = "";
		List<string> history = new List<string>();
		int histPos = -1;
		bool navigating;
		bool typed;          // pengguna mengetik sendiri di kotak "Nama file"
		bool settingNames;

		public List<string> SelectedPaths = new List<string>();

		public PickItemsDialog(string title, string startDir)
		{
			SuspendLayout();
			Font = Theme.UiFont;
			AutoScaleMode = AutoScaleMode.None;   // ukuran sudah dihitung dengan Dpi.S
			Text = title;
			ClientSize = Dpi.S(680, 450);
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;
			try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

			icons.ColorDepth = ColorDepth.Depth32Bit;
			icons.ImageSize = Dpi.S(16, 16);
			AddIcon("dir", ShellBitmaps.ForPath(Environment.GetFolderPath(Environment.SpecialFolder.System), Dpi.S(32)));
			AddIcon("pc", ShellBitmaps.ForMyComputer(Dpi.S(32)));
			string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			AddIcon("desktop", ShellBitmaps.ForPath(desktop, Dpi.S(32)));
			AddIcon("documents", ShellBitmaps.ForPath(documents, Dpi.S(32)));

			int cw = ClientSize.Width, ch = ClientSize.Height;
			const AnchorStyles TopLeft = AnchorStyles.Top | AnchorStyles.Left;
			const AnchorStyles BottomLeft = AnchorStyles.Bottom | AnchorStyles.Left;
			const AnchorStyles BottomRight = AnchorStyles.Bottom | AnchorStyles.Right;

			// ---- baris atas: "Lihat di" + tombol Kembali / Naik / Tampilan ----
			Label lblLook = MakeLabel(Loc.T("Lihat di:"), 8, 12);
			cboLookIn.DropDownStyle = ComboBoxStyle.DropDownList;
			cboLookIn.DrawMode = DrawMode.OwnerDrawFixed;
			cboLookIn.ItemHeight = Dpi.S(19);
			cboLookIn.MaxDropDownItems = 16;
			cboLookIn.SetBounds(Dpi.S(108), Dpi.S(9), cw - Dpi.S(108) - Dpi.S(116), Dpi.S(25));
			cboLookIn.Anchor = TopLeft | AnchorStyles.Right;
			cboLookIn.DrawItem += LookInDrawItem;
			cboLookIn.SelectionChangeCommitted += delegate
			{
				Location_ l = cboLookIn.SelectedItem as Location_;
				if (l != null) Navigate(l.Path, true);
			};

			btnBack = ToolButton(PickerGlyph.Back, cw - Dpi.S(108), Loc.T("Kembali (Back)"));
			btnBack.Click += delegate { GoBack(); };
			btnUp = ToolButton(PickerGlyph.Up, cw - Dpi.S(76), Loc.T("Naik satu tingkat"));
			btnUp.Click += delegate { GoUp(); };
			btnViews = ToolButton(PickerGlyph.Views, cw - Dpi.S(44), Loc.T("Tampilan"));
			btnViews.Width = Dpi.S(36);
			miList = new ToolStripMenuItem(Loc.T("Daftar"), null, delegate { SetView(View.List); });
			miDetails = new ToolStripMenuItem(Loc.T("Rincian"), null, delegate { SetView(View.Details); });
			miList.Checked = true;
			viewMenu.Items.Add(miList);
			viewMenu.Items.Add(miDetails);
			btnViews.Click += delegate { viewMenu.Show(btnViews, new Point(btnViews.Width, btnViews.Height), ToolStripDropDownDirection.BelowLeft); };

			// ---- bar lokasi di kiri ----
			BorderPanel placesFrame = new BorderPanel();
			placesFrame.SetBounds(Dpi.S(10), Dpi.S(44), Dpi.S(90), ch - Dpi.S(44) - Dpi.S(12));
			placesFrame.Anchor = TopLeft | AnchorStyles.Bottom;
			places.Dock = DockStyle.Fill;
			places.AutoScroll = true;
			placesFrame.Controls.Add(places);

			string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			AddPlace(Loc.T("Desktop"), desktop);
			AddPlace(Loc.T("Dokumen"), documents);
			AddPlace(Loc.T("Unduhan"), Path.Combine(profile, "Downloads"));
			AddPlace(Loc.T("Gambar"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
			AddPlaceButton(Loc.T("PC Ini"), "", ShellBitmaps.ForMyComputer(Dpi.S(32)));
			foreach (string fav in Favorites.Load())
				if (Directory.Exists(fav)) AddPlace(Favorites.DisplayName(fav), fav);
			places.Resize += delegate { LayoutPlaces(); };

			// ---- daftar isi folder ----
			BorderPanel listFrame = new BorderPanel();
			listFrame.SetBounds(Dpi.S(108), Dpi.S(44), cw - Dpi.S(108) - Dpi.S(10), ch - Dpi.S(44) - Dpi.S(86));
			listFrame.Anchor = TopLeft | AnchorStyles.Right | AnchorStyles.Bottom;
			lv.Dock = DockStyle.Fill;
			lv.View = View.List;
			lv.FullRowSelect = true;
			lv.MultiSelect = true;
			lv.HideSelection = false;
			lv.SmallImageList = icons;
			lv.Columns.Add(Loc.T("Nama"), Dpi.S(220));
			lv.Columns.Add(Loc.T("Ukuran"), Dpi.S(80), HorizontalAlignment.Right);
			lv.Columns.Add(Loc.T("Tipe"), Dpi.S(80));
			lv.Columns.Add(Loc.T("Diubah"), Dpi.S(120));
			lv.ItemActivate += delegate { OpenFocused(); };
			lv.SelectedIndexChanged += delegate { ShowSelectedNames(); };
			lv.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.Control && e.KeyCode == Keys.A) { foreach (ListViewItem it in lv.Items) it.Selected = true; e.SuppressKeyPress = true; }
				else if (e.KeyCode == Keys.Back) { GoUp(); e.SuppressKeyPress = true; }
			};
			listFrame.Controls.Add(lv);

			// ---- bagian bawah: "Nama file", "Jenis file", Buka, Batal ----
			Label lblName = MakeLabel(Loc.T("Nama file:"), 108, 0);
			lblName.Top = ch - Dpi.S(70);
			lblName.Anchor = BottomLeft;
			BorderPanel nameFrame = new BorderPanel();
			nameFrame.SetBounds(Dpi.S(194), ch - Dpi.S(74), cw - Dpi.S(194) - Dpi.S(104), Dpi.S(26));
			nameFrame.Anchor = BottomLeft | AnchorStyles.Right;
			nameFrame.Padding = new Padding(Dpi.S(5), Dpi.S(4), Dpi.S(4), 1);
			txtNames.Dock = DockStyle.Fill;
			txtNames.TextChanged += delegate { if (!settingNames) typed = true; };
			txtNames.GotFocus += delegate { nameFrame.Accented = true; };
			txtNames.LostFocus += delegate { nameFrame.Accented = false; };
			nameFrame.Controls.Add(txtNames);

			Label lblType = MakeLabel(Loc.T("Jenis file:"), 108, 0);
			lblType.Top = ch - Dpi.S(34);
			lblType.Anchor = BottomLeft;
			cboType.DropDownStyle = ComboBoxStyle.DropDownList;
			cboType.Items.Add(Loc.T("Semua file (*.*)"));
			cboType.SelectedIndex = 0;
			cboType.SetBounds(Dpi.S(194), ch - Dpi.S(38), cw - Dpi.S(194) - Dpi.S(104), Dpi.S(25));
			cboType.Anchor = BottomLeft | AnchorStyles.Right;

			Button ok = new Button();
			ok.Text = Loc.T("Buka");
			ok.SetBounds(cw - Dpi.S(94), ch - Dpi.S(76), Dpi.S(84), Dpi.S(30));
			ok.Anchor = BottomRight;
			ok.Click += delegate { Accept(); };
			Button cancel = new Button();
			cancel.Text = Loc.T("Batal");
			cancel.SetBounds(cw - Dpi.S(94), ch - Dpi.S(40), Dpi.S(84), Dpi.S(30));
			cancel.Anchor = BottomRight;
			cancel.DialogResult = DialogResult.Cancel;
			AcceptButton = ok; CancelButton = cancel;

			// urutan tambah = urutan Tab
			Controls.AddRange(new Control[] { lblLook, cboLookIn, btnBack, btnUp, btnViews, placesFrame, listFrame,
				lblName, nameFrame, lblType, cboType, ok, cancel });

			// gaya Metro: dipasang sebelum Navigate agar baris dan bar lokasi ikut tema
			MetroDialog.Apply(this);
			Theme.HookList(lv);
			placesFrame.BackColor = places.BackColor = Theme.SidePanel;
			MetroDialog.ScrollTheme(places);
			listFrame.BackColor = nameFrame.BackColor = Theme.Surface;
			txtNames.BorderStyle = BorderStyle.None;   // bingkainya digambar oleh nameFrame

			MinimumSize = new Size(Dpi.S(540), Dpi.S(390));
			ResumeLayout(false);
			LayoutPlaces();
			ActiveControl = txtNames;

			Navigate(Directory.Exists(startDir) ? startDir : documents, true);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				icons.Dispose();
				tips.Dispose();
				viewMenu.Dispose();
				foreach (Button b in placeButtons) if (b.Image != null) b.Image.Dispose();
			}
			base.Dispose(disposing);
		}

		void AddIcon(string key, Bitmap bmp)
		{
			if (bmp != null) icons.Images.Add(key, bmp);
		}

		Label MakeLabel(string text, int x, int y)
		{
			Label l = new Label();
			l.Text = text; l.AutoSize = true; l.Location = new Point(Dpi.S(x), Dpi.S(y));
			return l;
		}

		PickerToolButton ToolButton(PickerGlyph glyph, int x, string tip)
		{
			PickerToolButton b = new PickerToolButton(glyph);
			b.SetBounds(x, Dpi.S(8), Dpi.S(28), Dpi.S(27));
			b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			b.AccessibleName = tip;
			tips.SetToolTip(b, tip);
			return b;
		}

		void AddPlace(string name, string path)
		{
			if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
			AddPlaceButton(name, path, ShellBitmaps.ForPath(path, Dpi.S(32)));
		}

		void AddPlaceButton(string name, string path, Bitmap image)
		{
			PickerPlaceButton b = new PickerPlaceButton();
			b.Text = name; b.Image = image; b.Tag = path;
			string target = path;
			b.Click += delegate { Navigate(target, true); };
			tips.SetToolTip(b, path.Length == 0 ? name : path);
			placeButtons.Add(b);
			places.Controls.Add(b);
		}

		void LayoutPlaces()
		{
			places.SuspendLayout();
			places.AutoScroll = false;   // buang keadaan scrollbar lama sebelum menyusun ulang
			int y = 0;
			// sisakan tempat untuk scrollbar tegak sejak awal, agar tidak muncul scrollbar mendatar
			int width = places.Width;
			if (placeButtons.Count * Dpi.S(66) > places.Height) width -= SystemInformation.VerticalScrollBarWidth;
			foreach (Button b in placeButtons)
			{
				b.SetBounds(0, y, width, Dpi.S(66));
				y += Dpi.S(66);
			}
			places.AutoScroll = true;
			places.ResumeLayout(true);
		}

		void SetView(View view)
		{
			lv.View = view;
			Theme.RefreshList(lv);   // header kolom baru dibuat saat beralih ke Rincian, jadi temanya dipasang lagi
			miList.Checked = view == View.List;
			miDetails.Checked = view == View.Details;
		}

		void GoBack()
		{
			if (histPos <= 0) return;
			histPos--;
			Navigate(history[histPos], false);
		}

		void GoUp()
		{
			if (current.Length == 0) return;
			DirectoryInfo p = null;
			try { p = Directory.GetParent(current.TrimEnd('\\')); } catch (Exception) { }
			Navigate(p == null ? "" : p.FullName, true);
		}

		bool IsFolderItem(ListViewItem it)
		{
			return it.ImageKey == "dir" || it.ImageKey == "pc";
		}

		void OpenFocused()
		{
			if (lv.SelectedItems.Count != 1) return;
			ListViewItem it = lv.SelectedItems[0];
			if (IsFolderItem(it)) Navigate((string)it.Tag, true);
			else Accept();
		}

		void SetNames(string text)
		{
			settingNames = true;
			txtNames.Text = text;
			settingNames = false;
			typed = false;
		}

		void ShowSelectedNames()
		{
			if (navigating) return;
			List<string> names = new List<string>();
			foreach (ListViewItem it in lv.SelectedItems) names.Add(it.Text);
			SetNames(names.Count == 1 ? names[0] : (names.Count == 0 ? "" : "\"" + string.Join("\" \"", names.ToArray()) + "\""));
		}

		void Accept()
		{
			if (typed && txtNames.Text.Trim().Length > 0) { AcceptTyped(); return; }
			SelectedPaths.Clear();
			foreach (ListViewItem it in lv.SelectedItems) SelectedPaths.Add((string)it.Tag);
			if (SelectedPaths.Count == 0) return;
			DialogResult = DialogResult.OK;
			Close();
		}

		/// <summary>Nama atau path yang diketik: satu folder = dibuka; selain itu dipilih (beberapa nama diapit tanda kutip).</summary>
		void AcceptTyped()
		{
			string text = txtNames.Text.Trim();
			List<string> names = new List<string>();
			if (text.IndexOf('"') >= 0)
			{
				string[] parts = text.Split('"');
				for (int i = 0; i < parts.Length; i++)
					if (parts[i].Trim().Length > 0) names.Add(parts[i].Trim());
			}
			else names.Add(text);

			List<string> found = new List<string>();
			foreach (string name in names)
			{
				string full = null;
				try
				{
					if (name.Length == 2 && name[1] == ':') full = name + "\\";
					else if (Path.IsPathRooted(name)) full = Path.GetFullPath(name);
					else if (current.Length > 0) full = Path.GetFullPath(Path.Combine(current, name));
				}
				catch (Exception) { full = null; }
				if (full == null || !(File.Exists(full) || Directory.Exists(full)))
				{
					MessageBox.Show(this, Loc.F("File tidak ditemukan: {0}", name), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
				found.Add(full);
			}
			if (found.Count == 0) return;
			if (found.Count == 1 && Directory.Exists(found[0])) { Navigate(found[0], true); return; }
			SelectedPaths.Clear();
			SelectedPaths.AddRange(found);
			DialogResult = DialogResult.OK;
			Close();
		}

		void Navigate(string path, bool record)
		{
			if (path.Length > 0 && !Directory.Exists(path))
			{
				MessageBox.Show(this, Loc.T("Folder tujuan tidak valid."), "LLArchiver");
				BuildLookIn();
				return;
			}
			navigating = true;
			lv.BeginUpdate();
			try
			{
				List<ListViewItem> rows = new List<ListViewItem>();
				string next = "";
				if (path.Length == 0)
				{
					foreach (DriveInfo d in DriveInfo.GetDrives())
						rows.Add(Row(d.Name, "pc", d.Name, "", Loc.T("Folder"), ""));
				}
				else
				{
					string[] dirs = Directory.GetDirectories(path);
					string[] files = Directory.GetFiles(path);
					Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
					Array.Sort(files, StringComparer.OrdinalIgnoreCase);
					foreach (string d in dirs)
						rows.Add(Row(Path.GetFileName(d), "dir", d, "", Loc.T("Folder"), Stamp(Directory.GetLastWriteTime(d))));
					foreach (string f in files)
					{
						string ext = Path.GetExtension(f).ToLowerInvariant();
						string key = "x" + ext;
						if (!icons.Images.ContainsKey(key))
							AddIcon(key, ShellBitmaps.ForExtension(ext.Length == 0 ? ".txt" : ext, Dpi.S(32)));
						long len = 0; DateTime mt = DateTime.Now;
						try { FileInfo fi = new FileInfo(f); len = fi.Length; mt = fi.LastWriteTime; } catch (Exception) { }
						rows.Add(Row(Path.GetFileName(f), key, f, ArchiveUtil.FormatSize(len),
							ext.Length > 1 ? ext.Substring(1).ToUpperInvariant() : "", Stamp(mt)));
					}
					next = Path.GetFullPath(path);
				}
				current = next;
				lv.Items.Clear();
				lv.Items.AddRange(rows.ToArray());
				SetNames("");
				if (record)
				{
					if (histPos < history.Count - 1) history.RemoveRange(histPos + 1, history.Count - histPos - 1);
					history.Add(current);
					histPos = history.Count - 1;
				}
				btnBack.Enabled = histPos > 0;
				btnUp.Enabled = current.Length > 0;
			}
			catch (Exception ex) { MessageBox.Show(this, ex.Message, "LLArchiver"); }
			finally
			{
				BuildLookIn();
				foreach (PickerPlaceButton b in placeButtons)
				{
					string target = (string)b.Tag;
					b.Current = target.Length == 0 ? current.Length == 0 : current.Length > 0 && Same(target, current);
				}
				lv.EndUpdate();
				navigating = false;
			}
		}

		static ListViewItem Row(string name, string icon, string path, string size, string type, string modified)
		{
			ListViewItem r = new ListViewItem(name);
			r.ImageKey = icon; r.Tag = path;
			r.SubItems.Add(size); r.SubItems.Add(type); r.SubItems.Add(modified);
			return r;
		}

		static Location_ Entry(string text, string path, string icon, int indent)
		{
			Location_ l = new Location_();
			l.Text = text; l.Path = path; l.Icon = icon; l.Indent = indent;
			return l;
		}

		// "Lihat di": Desktop > Dokumen, PC Ini > drive > rantai folder yang sedang dibuka
		void BuildLookIn()
		{
			string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			List<Location_> list = new List<Location_>();
			list.Add(Entry(Loc.T("Desktop"), desktop, "desktop", 0));
			list.Add(Entry(Loc.T("Dokumen"), documents, "documents", 1));
			list.Add(Entry(Loc.T("PC Ini"), "", "pc", 1));
			Location_ selected = null;
			if (current.Length == 0) selected = list[2];
			else if (Same(current, desktop)) selected = list[0];
			else if (Same(current, documents)) selected = list[1];

			string root = current.Length == 0 ? "" : Path.GetPathRoot(current);
			bool rootListed = false;
			foreach (DriveInfo d in DriveInfo.GetDrives())
			{
				Location_ drive = Entry(d.Name, d.Name, "pc", 2);
				list.Add(drive);
				if (selected == null && Same(root, d.Name)) { rootListed = true; AddChain(list, drive, root, ref selected); }
			}
			// path jaringan (\\server\share) tidak ada di daftar drive
			if (selected == null && !rootListed && current.Length > 0)
			{
				Location_ net = Entry(root, root, "dir", 2);
				list.Add(net);
				AddChain(list, net, root, ref selected);
			}

			cboLookIn.BeginUpdate();
			cboLookIn.Items.Clear();
			cboLookIn.Items.AddRange(list.ToArray());
			cboLookIn.SelectedItem = selected;
			cboLookIn.EndUpdate();
		}

		void AddChain(List<Location_> list, Location_ drive, string root, ref Location_ selected)
		{
			selected = drive;
			string rest = current.Substring(Math.Min(root.Length, current.Length)).Trim('\\');
			if (rest.Length == 0) return;
			string acc = root;
			int indent = drive.Indent;
			foreach (string part in rest.Split('\\'))
			{
				acc = Path.Combine(acc, part);
				selected = Entry(part, acc, "dir", ++indent);
				list.Add(selected);
			}
		}

		static bool Same(string a, string b)
		{
			return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
		}

		void LookInDrawItem(object sender, DrawItemEventArgs e)
		{
			bool closed = (e.State & DrawItemState.ComboBoxEdit) != 0;
			bool hot = !closed && (e.State & DrawItemState.Selected) != 0;
			using (SolidBrush back = new SolidBrush(hot ? Theme.Hover : Theme.Surface)) e.Graphics.FillRectangle(back, e.Bounds);
			if (e.Index < 0) return;
			Location_ l = (Location_)cboLookIn.Items[e.Index];
			// kotak tertutup tidak diberi indentasi
			int indent = closed ? 0 : l.Indent * Dpi.S(10);
			int x = e.Bounds.X + Dpi.S(2) + indent;
			int side = Dpi.S(16);
			if (icons.Images.ContainsKey(l.Icon))
				icons.Draw(e.Graphics, x, e.Bounds.Y + (e.Bounds.Height - side) / 2, icons.Images.IndexOfKey(l.Icon));
			Rectangle r = new Rectangle(x + side + Dpi.S(4), e.Bounds.Y, Math.Max(0, e.Bounds.Right - x - side - Dpi.S(4)), e.Bounds.Height);
			TextRenderer.DrawText(e.Graphics, l.Text, e.Font, r, Theme.Text,
				TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		}

		static string Stamp(DateTime t)
		{
			return t.ToString("dd/MM/yyyy HH:mm");
		}
	}
}
