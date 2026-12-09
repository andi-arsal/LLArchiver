using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;
using LLArchiver.Archives;

namespace LLArchiver
{
	public partial class MainForm : Form
	{
		string currentPath;
		int sortColumn = -1;
		SortOrder sortOrder = SortOrder.Ascending;
		
		Dictionary<Panel, int> panelHeights = new Dictionary<Panel, int>();

		// ===== Navigation: riwayat Back/Forward/Up =====
		const string MyComputerKey = "MY_COMPUTER";
		string location = null;                       // lokasi saat ini (path atau MY_COMPUTER)
		List<string> backStack = new List<string>();
		List<string> forwardStack = new List<string>();
		bool suppressHistory = false;
		ListView navView;            // daftar navigasi gaya Explorer
		ImageList navImages;
		ListViewItem itemRecentArch, itemFavorites;
		ToolTip navTip = new ToolTip();
		TextBox txtAddress;
		Panel addressRow;
		Button btnBack, btnForward;


		int GetIconIndex(string key, string path, bool isFolder)
		{
			if (!iconCache.ContainsKey(key))
			{
				Icon icon = GetShellIcon(path, isFolder);
				imageList1.Images.Add(key, icon);
				iconCache[key] = imageList1.Images.Count - 1;
			}
			return iconCache[key];
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct SHFILEINFO
		{
			public IntPtr hIcon;
			public int iIcon;
			public uint dwAttributes;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
			public string szDisplayName;

			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
			public string szTypeName;
		}

		[DllImport("shell32.dll")]
		static extern IntPtr SHGetFileInfo(
			string pszPath,
			uint dwFileAttributes,
			out SHFILEINFO psfi,
			uint cbFileInfo,
			uint uFlags);

		[DllImport("user32.dll")]
		static extern bool DestroyIcon(IntPtr hIcon);

		const uint SHGFI_ICON = 0x100;
		const uint SHGFI_SMALLICON = 0x1;
		const uint SHGFI_USEFILEATTRIBUTES = 0x10;
		const uint SHGFI_TYPENAME = 0x400;

		const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
		const uint FILE_ATTRIBUTE_NORMAL = 0x80;
		const uint FILE_ATTRIBUTE_DRIVE = 0x20;
		
		// Mengambil Icon logo file
		Icon GetShellIcon(string path, bool small)
		{
		    SHFILEINFO shinfo;
		    uint flags = SHGFI_ICON;
		
		    flags |= small ? SHGFI_SMALLICON : 0;
		    // PENTING: JANGAN pakai SHGFI_USEFILEATTRIBUTES
		
		    SHGetFileInfo(
		        path,      // path ASLI .lnk
		        0,         // biarkan shell resolve
		        out shinfo,
		        (uint)Marshal.SizeOf(typeof(SHFILEINFO)),
		        flags
		    );
		
		    if (shinfo.hIcon == IntPtr.Zero)
		        return null;
		
		    Icon icon = (Icon)Icon.FromHandle(shinfo.hIcon).Clone();
		    DestroyIcon(shinfo.hIcon);
		    return icon;
		}

		// Mengambil Icon Drive atau Partisi
		Icon GetDriveIcon(string drivePath)
		{
			SHFILEINFO shinfo;

			uint flags = SHGFI_ICON | SHGFI_SMALLICON;

			SHGetFileInfo(
				drivePath, // "C:\", "D:\", dst
				0,
				out shinfo,
				(uint)Marshal.SizeOf(typeof(SHFILEINFO)),
				flags
			);
			
			Icon icon = (Icon)Icon.FromHandle(shinfo.hIcon).Clone();
			DestroyIcon(shinfo.hIcon);
			return icon;
		}

		bool IsWindowsDrive(DriveInfo drive)
		{
			try
			{
				return Directory.Exists(Path.Combine(drive.RootDirectory.FullName, "Windows"));
			}
			catch { return false;}
		}

		Dictionary<string, int> iconCache = new Dictionary<string, int>();

		public MainForm()
		{
			// Sembunyikan form sebelum kontrol bawaan sempat tampil saat startup.
			Opacity = 0;
			FormBorderStyle = FormBorderStyle.Sizable;
			InitializeComponent();
			string baseDir = Application.StartupPath;
		}

		void MainFormFormClosed(object sender, FormClosedEventArgs e)
		{
			Application.Exit();
		}

		string GetShellTypeName(string path, bool isFolder)
		{
		    SHFILEINFO shinfo;
			uint flags = SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES;
		    uint attr = isFolder ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
			SHGetFileInfo(path,attr,out shinfo,(uint)Marshal.SizeOf(typeof(SHFILEINFO)),flags);
			return shinfo.szTypeName;
		}
		
		// ICON UP ATAU KEMBALI LOMPAT KE FOLDER SEBELUMNYA
		Image LoadEmbeddedImage(string name)
		{
		    var asm = Assembly.GetExecutingAssembly();
		    using (var stream = asm.GetManifestResourceStream("LLArchiver." + name))
		    {
		        return Image.FromStream(stream);
		    }
		}
		
		// ===== Memuat isi folder (ringan): ikon di-cache per jenis file, ikon unik dimuat bertahap di latar =====
		// Jenis file yang ikonnya berbeda untuk tiap file (harus dibaca dari file itu sendiri)
		static readonly HashSet<string> PerFileIconExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
			{ ".exe", ".lnk", ".ico", ".url", ".scr", ".cur", ".ani", ".appref-ms" };

		Dictionary<string, string> typeNameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		// Ikon unik (exe, lnk, ...) dibaca di thread latar (STA) agar shortcut yang lambat tidak membekukan antarmuka
		sealed class IconJob { public ListViewItem Item; public string Path; public int Gen; public Icon Icon; }
		System.Collections.Concurrent.BlockingCollection<IconJob> iconJobs = new System.Collections.Concurrent.BlockingCollection<IconJob>();
		System.Collections.Concurrent.ConcurrentQueue<IconJob> iconDone = new System.Collections.Concurrent.ConcurrentQueue<IconJob>();
		int iconGen = 0;          // naik setiap pindah folder -> hasil lama diabaikan
		int iconOutstanding = 0;  // pekerjaan yang belum selesai diproses
		System.Threading.Thread iconThread;
		Timer iconTimer;

		// Ikon generik berdasarkan ekstensi saja (tanpa menyentuh file / disk) -> sangat cepat
		Icon GetAttrIcon(string pseudoPath, bool folder)
		{
			SHFILEINFO shinfo;
			SHGetFileInfo(pseudoPath, folder ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL, out shinfo,
				(uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_USEFILEATTRIBUTES);
			if (shinfo.hIcon == IntPtr.Zero) return null;
			Icon icon = (Icon)Icon.FromHandle(shinfo.hIcon).Clone();
			DestroyIcon(shinfo.hIcon);
			return icon;
		}

		int GenericIconIndex(string ext, bool folder)
		{
			string key = folder ? "generic:folder" : "ext:" + ext;
			int idx;
			if (iconCache.TryGetValue(key, out idx)) return idx;
			Icon ic = GetAttrIcon(folder ? "folder" : "file" + ext, folder);
			if (ic == null) { iconCache[key] = 0; return 0; }
			imageList1.Images.Add(key, ic);
			idx = imageList1.Images.Count - 1;
			iconCache[key] = idx;
			return idx;
		}

		string CachedTypeName(string ext, bool folder)
		{
			if (folder) return Loc.T("Directory");
			string t;
			if (!typeNameCache.TryGetValue(ext, out t))
			{
				t = GetShellTypeName("file" + ext, false);
				typeNameCache[ext] = t;
			}
			return t;
		}

		void StopIconLoading()
		{
			System.Threading.Interlocked.Increment(ref iconGen);   // pekerjaan lama akan dibuang
		}

		void QueueIcon(ListViewItem item, string path)
		{
			if (iconThread == null)
			{
				iconThread = new System.Threading.Thread(IconWorker);
				iconThread.SetApartmentState(System.Threading.ApartmentState.STA);
				iconThread.IsBackground = true;
				iconThread.Start();
			}
			if (iconTimer == null)
			{
				iconTimer = new Timer();
				iconTimer.Interval = 30;
				iconTimer.Tick += IconTimerTick;
			}
			IconJob j = new IconJob();
			j.Item = item; j.Path = path; j.Gen = iconGen;
			System.Threading.Interlocked.Increment(ref iconOutstanding);
			iconJobs.Add(j);
			if (!iconTimer.Enabled) iconTimer.Start();
		}

		void IconWorker()
		{
			foreach (IconJob j in iconJobs.GetConsumingEnumerable())
			{
				if (j.Gen != iconGen) { System.Threading.Interlocked.Decrement(ref iconOutstanding); continue; }
				try { j.Icon = GetShellIcon(j.Path, false); } catch (Exception) { }
				iconDone.Enqueue(j);
			}
		}

		// Terapkan ikon yang sudah siap (ringan, dibatasi waktu per putaran)
		void IconTimerTick(object sender, EventArgs e)
		{
			Stopwatch sw = Stopwatch.StartNew();
			IconJob j;
			while (sw.ElapsedMilliseconds < 10 && iconDone.TryDequeue(out j))
			{
				System.Threading.Interlocked.Decrement(ref iconOutstanding);
				if (j.Gen != iconGen || j.Item.ListView == null || j.Icon == null) continue;
				try
				{
					if (!iconCache.ContainsKey(j.Path))
					{
						imageList1.Images.Add(j.Path, j.Icon);
						iconCache[j.Path] = imageList1.Images.Count - 1;
					}
					j.Item.ImageKey = j.Path;
				}
				catch (Exception) { }
			}
			if (System.Threading.Interlocked.CompareExchange(ref iconOutstanding, 0, 0) <= 0) iconTimer.Stop();
		}

		void LoadDirectory(string path)
		{
			Navigated(path);
			StopIconLoading();
			currentPath = path;
			List<ListViewItem> rows = new List<ListViewItem>();
			List<KeyValuePair<ListViewItem, string>> iconCandidates = new List<KeyValuePair<ListViewItem, string>>();
			try
			{
				DirectoryInfo dir = new DirectoryInfo(path);

				// Up atau Parent Folder
				ListViewItem backItem = new ListViewItem("..");
				backItem.SubItems.Add("");
				backItem.SubItems.Add(dir.Parent != null ? Loc.T("Parent Directory") : Loc.T("Root"));
				backItem.SubItems.Add("");
				backItem.Tag = dir.Parent != null ? dir.Parent.FullName : "MY_COMPUTER";
				backItem.ImageKey = "up";
				rows.Add(backItem);

				// FOLDER (EnumerateDirectories sudah membawa atribut & waktu: tanpa panggilan disk tambahan)
				GenericIconIndex("", true);
				string dirType = Loc.T("Directory");
				foreach (DirectoryInfo di in dir.EnumerateDirectories())
				{
					ListViewItem item = new ListViewItem(di.Name);
					item.SubItems.Add("");
					item.SubItems.Add(dirType);
					item.SubItems.Add(di.LastWriteTime.ToString());
					item.Tag = di.FullName;
					if ((di.Attributes & FileAttributes.Hidden) != 0) item.ForeColor = Color.Gray;
					item.ImageKey = "generic:folder";
					rows.Add(item);
				}

				// FILE
				foreach (FileInfo fi in dir.EnumerateFiles())
				{
					string ext = fi.Extension.ToLowerInvariant();
					GenericIconIndex(ext, false);
					ListViewItem item = new ListViewItem(fi.Name);
					item.SubItems.Add((fi.Length / 1024) + " KB");
					item.SubItems.Add(CachedTypeName(ext, false));
					item.SubItems.Add(fi.LastWriteTime.ToString());
					item.Tag = fi.FullName;
					if ((fi.Attributes & FileAttributes.Hidden) != 0) item.ForeColor = Color.Gray;
					item.ImageKey = "ext:" + ext;
					rows.Add(item);
					if (PerFileIconExt.Contains(ext))
						iconCandidates.Add(new KeyValuePair<ListViewItem, string>(item, fi.FullName));
				}
			}
			catch (UnauthorizedAccessException) { }
			catch (Exception) { }

			listView1.BeginUpdate();
			try
			{
				listView1.Items.Clear();
				listView1.Items.AddRange(rows.ToArray());
			}
			finally { listView1.EndUpdate(); }
			foreach (KeyValuePair<ListViewItem, string> kv in iconCandidates) QueueIcon(kv.Key, kv.Value);
		}

		// Tinggi panel; panel Navigation dibatasi agar muat di panel kiri (sisanya bisa di-scroll)
		int GetPanelHeight(Panel panel)
		{
			if (panel == panelNav && navView != null) RecalcNavHeight();
			if (panel == panelArcCmd && arcCmdView != null) RecalcArcHeight();
			int h = panelHeights[panel];
			h = panelHeights[panel];
			if (panel != panelNav && panel != panelArcCmd) return h;
			int headers = 0;
			foreach (Control c in panelKiri.Controls)
				if (c is Button && c.Visible) headers += c.Height;
			int available = panelKiri.ClientSize.Height - headers;
			return Math.Max(60, Math.Min(h, available));
		}

		// ===== Daftar navigasi gaya Explorer (ListView dengan ikon kecil) =====
		class NavInfo
		{
			public string Path;          // folder yang diwakili (null jika bukan folder)
			public Action Click;
		}

		bool syncingNav = false;

		void BuildNavigation()
		{
			panelNav.AutoScroll = false;
			panelNav.SuspendLayout();

			// --- kotak daftar: ListView ikon kecil seperti panel Explorer ---
			navImages = new ImageList();
			navImages.ColorDepth = ColorDepth.Depth32Bit;
			navImages.ImageSize = Dpi.S(16, 16);

			navView = new ListView();
			navView.View = View.Details;
			navView.HeaderStyle = ColumnHeaderStyle.None;
			navView.FullRowSelect = true;
			navView.MultiSelect = false;
			navView.HideSelection = false;
			navView.ShowItemToolTips = true;
			navView.Activation = ItemActivation.OneClick;
			navView.Font = Theme.UiFont;
			Theme.HookList(navView);
			navView.SmallImageList = navImages;
			navView.Columns.Add("", 100);
			navView.ItemActivate += NavItemActivate;
			navView.SizeChanged += delegate { FitNavColumn(); };
			panelNav.Controls.Add(navView);
			panelNav.SizeChanged += delegate { PlaceNavList(); };

			// --- isi daftar; ikon diambil besar lalu diperkecil agar tajam ---
			string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			int px = Dpi.S(32);

			AddNavItem("My Computer", ShellBitmaps.ForMyComputer(px), MyComputerKey, delegate { LoadDrives(); });
			AddNavFolder("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), px);
			AddNavFolder("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), px);
			AddNavFolder("Downloads", Path.Combine(profile, "Downloads"), px);
			AddNavFolder("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), px);
			AddNavFolder("Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), px);
			AddNavFolder("Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), px);
			AddNavFolder("Recent", Environment.GetFolderPath(Environment.SpecialFolder.Recent), px);
			itemRecentArch = AddNavItem("Recent Archives", ToolIcons.Archive(px), null, delegate { ShowRecentArchives(); });
			itemFavorites = AddNavItem("Favorites", ShellBitmaps.Star(px), null, delegate { ShowFavorites(); });

			// tombol/link lama dari designer disembunyikan (digantikan daftar di atas)
			linkMyComputer.Visible = false;
			linkDesktop.Visible = false;
			linkMyDocs.Visible = false;
			linkRecent.Visible = false;

			LayoutNav();
			panelNav.ResumeLayout(true);
		}

		ListViewItem AddNavItem(string text, Image icon, string targetPath, Action click)
		{
			string key = "nav" + navView.Items.Count;
			navImages.Images.Add(key, icon != null ? icon : new Bitmap(16, 16));
			ListViewItem it = new ListViewItem(Loc.T(text));
			it.ImageKey = key;
			NavInfo info = new NavInfo();
			info.Path = targetPath;
			info.Click = click;
			it.Tag = info;
			if (targetPath != null && targetPath != MyComputerKey) it.ToolTipText = targetPath;
			navView.Items.Add(it);
			return it;
		}

		void AddNavFolder(string text, string path, int px)
		{
			if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;   // folder tidak ada -> tidak ditampilkan
			string p = path;
			AddNavItem(text, ShellBitmaps.ForPath(p, px), p, delegate { GoToFolder(p); });
		}

		void NavItemActivate(object sender, EventArgs e)
		{
			if (syncingNav || navView.SelectedItems.Count == 0) return;
			NavInfo info = navView.SelectedItems[0].Tag as NavInfo;
			if (info != null && info.Click != null) info.Click();
			UpdateActiveItem();   // kembalikan sorotan ke folder yang sedang dibuka
		}

		void FitNavColumn()
		{
			if (navView != null && navView.Columns.Count > 0 && navView.ClientSize.Width > 0)
				navView.Columns[0].Width = navView.ClientSize.Width;
		}

		// Hitung ulang tinggi panel Navigation dari tinggi baris ListView yang sebenarnya
		void RecalcNavHeight()
		{
			int rowH = Dpi.S(14);   // batas bawah; nilai sebenarnya diukur dari ListView
			if (navView.Items.Count > 0)
			{
				IntPtr h = navView.Handle;   // pastikan handle ada agar tinggi baris bisa diukur
				rowH = Math.Max(rowH, navView.GetItemRect(0).Height);
			}
			int content = navView.Items.Count * rowH + Dpi.S(6);
			panelHeights[panelNav] = Dpi.S(4) + content + Dpi.S(6);   // daftar + margin
		}

		void LayoutNav()
		{
			RecalcNavHeight();
			PlaceNavList();
			FitNavColumn();
			UpdateActiveItem();
		}

		// Daftar mengisi panel Navigation
		void PlaceNavList()
		{
			if (navView == null) return;
			int m = Dpi.S(4);
			int full = panelHeights.ContainsKey(panelNav) ? GetPanelHeight(panelNav) : 0;
			navView.SetBounds(m, m, Math.Max(0, panelNav.ClientSize.Width - 2 * m),
				Math.Max(0, Math.Max(panelNav.ClientSize.Height, full) - m - Dpi.S(6)));
		}

		// Sorot item yang sesuai dengan lokasi saat ini (tanpa memicu navigasi)
		void UpdateActiveItem()
		{
			if (navView == null) return;
			syncingNav = true;
			try
			{
				foreach (ListViewItem it in navView.Items)
				{
					NavInfo info = (NavInfo)it.Tag;
					bool act = info.Path != null && location != null &&
						string.Equals(info.Path.TrimEnd('\\'), location.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
					if (it.Selected != act) it.Selected = act;
				}
			}
			finally { syncingNav = false; }
		}

		LinkLabel NavLink(string text, EventHandler click)
		{
			LinkLabel l = new LinkLabel();
			l.Text = text;
			l.Font = linkMyDocs.Font;
			l.Margin = linkMyDocs.Margin;
			l.TabStop = true;
			l.Click += click;
			panelNav.Controls.Add(l);
			return l;
		}

		// ===== riwayat navigasi =====
		void Navigated(string newLoc)
		{
			if (!suppressHistory && location != null && !string.Equals(location, newLoc, StringComparison.OrdinalIgnoreCase))
			{
				backStack.Add(location);
				forwardStack.Clear();
			}
			location = newLoc;
			UpdateActiveItem();
			if (txtAddress != null) txtAddress.Text = AddressText(newLoc);
			UpdateNavButtons();
		}

		void GoToLocation(string loc)
		{
			if (loc == MyComputerKey) LoadDrives();
			else if (Directory.Exists(loc)) LoadDirectory(loc);
		}

		void GoBack()
		{
			if (backStack.Count == 0) return;
			string target = backStack[backStack.Count - 1];
			backStack.RemoveAt(backStack.Count - 1);
			if (location != null) forwardStack.Add(location);
			suppressHistory = true;
			try { GoToLocation(target); } finally { suppressHistory = false; }
			UpdateNavButtons();
		}

		void GoForward()
		{
			if (forwardStack.Count == 0) return;
			string target = forwardStack[forwardStack.Count - 1];
			forwardStack.RemoveAt(forwardStack.Count - 1);
			if (location != null) backStack.Add(location);
			suppressHistory = true;
			try { GoToLocation(target); } finally { suppressHistory = false; }
			UpdateNavButtons();
		}

		void GoUpOneLevel()
		{
			if (string.IsNullOrEmpty(currentPath)) return;
			DirectoryInfo parent = new DirectoryInfo(currentPath).Parent;
			if (parent == null) LoadDrives();
			else LoadDirectory(parent.FullName);
		}

		void GoToFolder(string path)
		{
			if (Directory.Exists(path)) LoadDirectory(path);
		}

		// ===== Address bar =====
		void BuildAddressBar()
		{
			txtAddress = new TextBox();
			txtAddress.Font = listView1.Font;
			txtAddress.BorderStyle = BorderStyle.FixedSingle;
			txtAddress.Dock = DockStyle.Fill;

			// baris alamat: [kembali][maju][kolom alamat]
			addressRow = new Panel();
			addressRow.Dock = DockStyle.Top;
			addressRow.Height = txtAddress.PreferredHeight;
			btnBack = AddressButton("\uE72B", delegate { GoBack(); });
			btnForward = AddressButton("\uE72A", delegate { GoForward(); });
			// urutan dock: yang ditambahkan terakhir menempel paling kiri
			addressRow.Controls.Add(txtAddress);
			addressRow.Controls.Add(btnForward);
			addressRow.Controls.Add(btnBack);
			pageFiles.Controls.Add(addressRow);
			UpdateAddressTips();
			UpdateNavButtons();

			txtAddress.Text = AddressText(location);
			txtAddress.GotFocus += delegate { txtAddress.SelectAll(); };
			txtAddress.TextChanged += delegate { txtAddress.BackColor = Theme.Surface; };
			txtAddress.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.KeyCode == Keys.Enter)
				{
					e.SuppressKeyPress = true;
					NavigateToText(txtAddress.Text);
				}
				else if (e.KeyCode == Keys.Escape)
				{
					e.SuppressKeyPress = true;
					txtAddress.Text = AddressText(location);
					listView1.Focus();
				}
			};

			KeyPreview = true;
			KeyDown += MainFormShortcutKeys;
		}

		Button AddressButton(string glyph, EventHandler click)
		{
			Button b = new Button();
			b.Text = glyph;
			b.Font = new Font(Theme.IconFont.FontFamily, 9f);
			b.Dock = DockStyle.Left;
			b.Width = Dpi.S(34);
			b.TabStop = false;
			Theme.StyleButton(b);
			b.Click += delegate(object s, EventArgs e) { click(s, e); listView1.Focus(); };
			return b;
		}

		void UpdateAddressTips()
		{
			if (btnBack == null) return;
			navTip.SetToolTip(btnBack, Loc.T("Kembali (Back)") + " - Alt+\u2190");
			navTip.SetToolTip(btnForward, Loc.T("Maju (Forward)") + " - Alt+\u2192");
		}

		void UpdateNavButtons()
		{
			if (btnBack == null) return;
			btnBack.Enabled = backStack.Count > 0;
			btnForward.Enabled = forwardStack.Count > 0;
		}

		static string AddressText(string loc)
		{
			if (string.IsNullOrEmpty(loc) || loc == MyComputerKey) return Loc.T("My Computer");
			return loc;
		}

		void NavigateToText(string text)
		{
			text = Environment.ExpandEnvironmentVariables((text ?? "").Trim().Trim('"'));
			if (text.Length == 0 || text.Equals(Loc.T("My Computer"), StringComparison.OrdinalIgnoreCase) || text.Equals(Loc.T("Komputer Saya"), StringComparison.OrdinalIgnoreCase))
			{
				LoadDrives();
				listView1.Focus();
				return;
			}
			if (text.Length == 2 && text[1] == ':') text += "\\";   // "D:" -> "D:\"

			try
			{
				if (Directory.Exists(text))
				{
					LoadDirectory(Path.GetFullPath(text));
					listView1.Focus();
					return;
				}
				if (File.Exists(text))
				{
					string full = Path.GetFullPath(text);
					if (ArchiveFormats.IsArchiveFile(full)) OpenArchive(full);
					else LoadDirectory(Path.GetDirectoryName(full));
					txtAddress.Text = AddressText(location);
					return;
				}
			}
			catch (Exception) { }

			txtAddress.BackColor = Theme.ErrorBack;
			navTip.Show(Loc.T("Path tidak ditemukan"), txtAddress, 0, txtAddress.Height + 2, 1800);
		}

		void MainFormShortcutKeys(object sender, KeyEventArgs e)
		{
			if (e.Control && e.KeyCode == Keys.L || e.KeyCode == Keys.F4 && !e.Alt)
			{
				txtAddress.Focus();
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
			else if (e.Control && e.KeyCode == Keys.B) { ToggleSidebar(); e.Handled = true; e.SuppressKeyPress = true; }
			else if (e.Control && e.KeyCode == Keys.W) { CloseActiveArchive(); e.Handled = true; e.SuppressKeyPress = true; }
			else if (e.Alt && e.KeyCode == Keys.Left)  { GoBack(); e.Handled = true; e.SuppressKeyPress = true; }
			else if (e.Alt && e.KeyCode == Keys.Right) { GoForward(); e.Handled = true; e.SuppressKeyPress = true; }
			else if (e.Alt && e.KeyCode == Keys.Up)    { GoUpOneLevel(); e.Handled = true; e.SuppressKeyPress = true; }
		}

		// ===== Bahasa =====
		LinkLabel linkLanguage;

		void BuildLanguageLink()
		{
			linkLanguage = new LinkLabel();
			linkLanguage.Text = "Bahasa / Language";
			linkLanguage.Font = linkReload.Font;
			linkLanguage.Margin = linkReload.Margin;
			linkLanguage.TabStop = true;
			linkLanguage.SetBounds(linkReload.Left, linkReload.Top + Dpi.S(22), linkReload.Width, linkReload.Height);
			linkLanguage.Click += delegate
			{
				ContextMenuStrip m = new ContextMenuStrip();
				m.Items.AddRange(ArchiveUi.LanguageItems());
				m.Show(linkLanguage, new Point(0, linkLanguage.Height));
			};
			panelTools.Controls.Add(linkLanguage);

			LinkLabel linkAssoc = new LinkLabel();
			linkAssoc.Text = Loc.T("Hubungkan .llarchive");
			linkAssoc.Font = linkReload.Font;
			linkAssoc.Margin = linkReload.Margin;
			linkAssoc.TabStop = true;
			linkAssoc.SetBounds(linkReload.Left, linkReload.Top + Dpi.S(44), linkReload.Width, linkReload.Height);
			linkAssoc.Click += delegate { ArchiveUi.AssociateLlarchive(this); };
			panelTools.Controls.Add(linkAssoc);

			LinkLabel linkTheme = new LinkLabel();
			linkTheme.Text = Loc.T("Tema");
			linkTheme.TabStop = true;
			linkTheme.Click += delegate
			{
				ContextMenuStrip m = new ContextMenuStrip();
				ToolStripMenuItem light = new ToolStripMenuItem(Loc.T("Terang"), null, delegate { Theme.SetDark(false); });
				ToolStripMenuItem darkItem = new ToolStripMenuItem(Loc.T("Gelap"), null, delegate { Theme.SetDark(true); });
				light.Checked = !Theme.IsDark;
				darkItem.Checked = Theme.IsDark;
				m.Items.Add(light);
				m.Items.Add(darkItem);
				m.Show(linkTheme, new Point(0, linkTheme.Height));
			};
			panelTools.Controls.Add(linkTheme);
			StackLinks(linkReload, linkLanguage, linkTheme, linkAssoc);
		}

		// Terapkan bahasa terpilih ke semua teks di jendela utama
		void ApplyLanguage()
		{
			foreach (Control c in panelKiri.Controls)
				if (c is Button) c.Text = Loc.T(c.Text);
			foreach (Panel p in new Panel[] { panelNav, panelArchive, panelFile, panelTools, panelAbout })
				foreach (Control c in p.Controls)
					if (c is LinkLabel) c.Text = Loc.T(c.Text);

			if (navView != null) foreach (ListViewItem it in navView.Items) it.Text = Loc.T(it.Text);
			if (arcCmdView != null) foreach (ListViewItem it in arcCmdView.Items) it.Text = Loc.T(it.Text);
			if (pageFiles != null) { pageFiles.Text = Loc.T(pageFiles.Text); tabs.Invalidate(); }
			foreach (ColumnHeader h in listView1.Columns) h.Text = Loc.T(h.Text);
			// isi daftar mengandung teks terlokalisasi -> muat ulang
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath)) LoadDirectory(currentPath);
			else if (location == MyComputerKey) LoadDrives();
			if (txtAddress != null) txtAddress.Text = AddressText(location);
			UpdateSidebarTips();
			UpdateAddressTips();
		}

		// ===== Favorites =====
		void ShowFavorites()
		{
			ContextMenuStrip menu = new ContextMenuStrip();
			List<string> favs = Favorites.Load();

			if (favs.Count == 0)
			{
				ToolStripMenuItem empty = new ToolStripMenuItem(Loc.T("(belum ada favorit)"));
				empty.Enabled = false;
				menu.Items.Add(empty);
			}
			foreach (string f in favs)
			{
				string path = f;
				ToolStripMenuItem it = new ToolStripMenuItem(Favorites.DisplayName(path));
				it.ToolTipText = path;
				if (string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase))
					it.Font = new Font(it.Font, FontStyle.Bold);
				it.Click += delegate
				{
					if (Directory.Exists(path)) LoadDirectory(path);
					else if (MessageBox.Show(this, Loc.F("Folder tidak ditemukan:\n{0}\n\nHapus dari Favorit?", path),
						"LLArchiver", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
						Favorites.Remove(path);
				};
				menu.Items.Add(it);
			}

			menu.Items.Add(new ToolStripSeparator());

			bool canAdd = !string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath) && !Favorites.Contains(currentPath);
			ToolStripMenuItem add = new ToolStripMenuItem(Loc.T("Tambahkan folder ini"));
			add.Enabled = canAdd;
			if (!string.IsNullOrEmpty(currentPath))
				add.ToolTipText = currentPath;
			add.Click += delegate
			{
				if (!Favorites.Add(currentPath))
					MessageBox.Show(this, Loc.T("Daftar favorit penuh (maksimal 30 folder)."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Information);
			};
			menu.Items.Add(add);

			if (favs.Count > 0)
			{
				ToolStripMenuItem rm = new ToolStripMenuItem(Loc.T("Hapus dari Favorit"));
				foreach (string f in favs)
				{
					string path = f;
					ToolStripMenuItem ri = new ToolStripMenuItem(Favorites.DisplayName(path));
					ri.ToolTipText = path;
					ri.Click += delegate { Favorites.Remove(path); };
					rm.DropDownItems.Add(ri);
				}
				menu.Items.Add(rm);
			}

			menu.Show(navView, new Point(itemFavorites.Bounds.Left, itemFavorites.Bounds.Bottom));
		}

		// ===== Recent Archives =====
		void ShowRecentArchives()
		{
			ContextMenuStrip menu = new ContextMenuStrip();
			List<string> recent = RecentArchives.Load();
			if (recent.Count == 0)
			{
				ToolStripMenuItem empty = new ToolStripMenuItem(Loc.T("(belum ada arsip)"));
				empty.Enabled = false;
				menu.Items.Add(empty);
			}
			else
			{
				foreach (string p in recent)
				{
					string path = p;
					ToolStripMenuItem it = new ToolStripMenuItem(Path.GetFileName(path));
					it.ToolTipText = path;
					it.Click += delegate
					{
						if (File.Exists(path)) OpenArchive(path);
						else
						{
							RecentArchives.Remove(path);
							MessageBox.Show(this, Loc.F("File tidak ditemukan:\n{0}", path), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
						}
					};
					menu.Items.Add(it);
				}
				menu.Items.Add(new ToolStripSeparator());
				menu.Items.Add(Loc.T("Hapus daftar"), null, delegate { RecentArchives.Clear(); });
			}
			menu.Show(navView, new Point(itemRecentArch.Bounds.Left, itemRecentArch.Bounds.Bottom));
		}

		// =====================================================================
		// Tab: Pengelola File + satu tab per arsip yang dibuka
		// =====================================================================
		MetroTabControl tabs;
		TabPage pageFiles;
		Button btnArcHeader;
		Panel panelArcCmd;
		ListView arcCmdView;
		ImageList arcCmdImages;

		ArchiveView ActiveArchiveView
		{
			get { return (tabs != null && tabs.SelectedTab != null) ? tabs.SelectedTab.Tag as ArchiveView : null; }
		}

		void BuildTabs()
		{
			tabs = new MetroTabControl();
			tabs.Dock = DockStyle.Fill;
			tabs.Font = Theme.UiFont;
			tabs.ShowToolTips = true;
			tabs.MouseDown += TabsMouseDown;
			tabs.SelectedIndexChanged += delegate { OnTabChanged(); };

			pageFiles = new TabPage(Loc.T("Pengelola File"));
			pageFiles.Padding = new Padding(0);

			panelKanan.SuspendLayout();
			panelKanan.Controls.Remove(listView1);
			listView1.Dock = DockStyle.Fill;
			pageFiles.Controls.Add(listView1);
			tabs.TabPages.Add(pageFiles);
			panelKanan.Controls.Add(tabs);
			panelKanan.ResumeLayout(true);

			// drag & drop: seret arsip -> buka sebagai tab; seret file/folder biasa -> buat arsip baru
			HookDrop(this);
			HookDrop(tabs);
			HookDrop(pageFiles);
			HookDrop(listView1);

			FormClosing += delegate
			{
				foreach (TabPage p in tabs.TabPages)
				{
					ArchiveView v = p.Tag as ArchiveView;
					if (v != null) v.Cleanup();
				}
			};
		}

		void TabsMouseDown(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				for (int i = 0; i < tabs.TabPages.Count; i++)
					if (tabs.GetTabRect(i).Contains(e.Location)) { ShowTabMenu(tabs.TabPages[i], e.Location); return; }
				return;
			}
			for (int i = 1; i < tabs.TabPages.Count; i++)
			{
				if (!tabs.GetTabRect(i).Contains(e.Location)) continue;
				if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && tabs.CloseRect(i).Contains(e.Location)))
					CloseArchiveTab(tabs.TabPages[i]);
				return;
			}
		}

		// ===== Drag & drop dari Explorer =====
		void HookDrop(Control c)
		{
			c.AllowDrop = true;
			c.DragEnter += AppDragOver;
			c.DragOver += AppDragOver;
			c.DragDrop += AppDragDrop;
		}

		void AppDragOver(object sender, DragEventArgs e)
		{
			e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
		}

		void AppDragDrop(object sender, DragEventArgs e)
		{
			string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
			if (dropped == null || dropped.Length == 0) return;
			// jangan memproses file sementara hasil seret-keluar dari tab arsip sendiri
			string tempRoot = Path.Combine(Path.GetTempPath(), "LLArchiver") + Path.DirectorySeparatorChar;
			if (dropped[0].StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)) return;
			BeginInvoke((MethodInvoker)delegate { HandleDroppedPaths(dropped); });
		}

		// Semua yang dijatuhkan adalah arsip -> buka masing-masing sebagai tab.
		// Selain itu (file/folder biasa, atau campuran) -> buka dialog "Arsip baru" untuk semuanya.
		void HandleDroppedPaths(string[] paths)
		{
			List<string> list = new List<string>();
			bool allArchives = true;
			foreach (string p in paths)
			{
				if (!File.Exists(p) && !Directory.Exists(p)) continue;
				list.Add(p);
				if (!(File.Exists(p) && ArchiveFormats.IsArchiveFile(p))) allArchives = false;
			}
			if (list.Count == 0) return;

			Activate();
			if (allArchives)
			{
				foreach (string a in list) OpenArchive(a);
				return;
			}

			string dir = null;
			try { dir = Path.GetDirectoryName(list[0].TrimEnd('\\', '/')); } catch (Exception) { }
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
				dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

			string created = ArchiveUi.CreateArchive(this, list, dir);
			if (created == null) return;
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath)) LoadDirectory(currentPath);
			OpenArchive(created);
		}

		public void OpenArchive(string path)
		{
			string full;
			try { full = Path.GetFullPath(path); } catch (Exception) { full = path; }

			// sudah terbuka? -> pindah ke tabnya
			foreach (TabPage p in tabs.TabPages)
			{
				ArchiveView existing = p.Tag as ArchiveView;
				if (existing != null && string.Equals(existing.ArchivePath, full, StringComparison.OrdinalIgnoreCase))
				{
					tabs.SelectedTab = p;
					return;
				}
			}

			IArchiveProvider prov = ArchiveUi.OpenProvider(this, full);
			if (prov == null) return;
			RecentArchives.Add(full);

			ArchiveView view = new ArchiveView(prov);
			view.Dock = DockStyle.Fill;
			HookDrop(view);
			view.StateChanged += delegate { UpdateArchiveSidebar(); };

			TabPage page = new TabPage(view.DisplayName);
			page.Padding = new Padding(0);
			page.ToolTipText = full;
			page.Tag = view;
			page.Controls.Add(view);
			tabs.TabPages.Add(page);
			tabs.SelectedTab = page;
		}

		// Menu klik kanan pada tab: tab arsip = Segarkan + Tutup Tab; tab Pengelola File = Segarkan saja.
		void ShowTabMenu(TabPage page, Point where)
		{
			ContextMenuStrip m = new ContextMenuStrip();
			ArchiveView v = page.Tag as ArchiveView;
			if (v != null)
			{
				m.Items.Add(new ToolStripMenuItem(Loc.T("Segarkan"), null, delegate { v.RefreshView(); }));
				m.Items.Add(new ToolStripMenuItem(Loc.T("Tutup Tab"), null, delegate { CloseArchiveTab(page); }));
			}
			else
			{
				m.Items.Add(new ToolStripMenuItem(Loc.T("Segarkan"), null, delegate { RefreshFileManager(); }));
			}
			m.Show(tabs, where);
		}

		void RefreshFileManager()
		{
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath)) LoadDirectory(currentPath);
			else if (location == MyComputerKey) LoadDrives();
		}

		void CloseArchiveTab(TabPage page)
		{
			ArchiveView v = page.Tag as ArchiveView;
			bool wasActive = tabs.SelectedTab == page;
			if (wasActive) tabs.SelectedIndex = 0;
			tabs.TabPages.Remove(page);
			if (v != null) { v.Cleanup(); v.Dispose(); }
			// isi arsip mungkin berubah -> segarkan daftar file
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath)) LoadDirectory(currentPath);
		}

		void CloseActiveArchive()
		{
			if (tabs.SelectedIndex > 0) CloseArchiveTab(tabs.SelectedTab);
		}

		// ---------- sidebar "Arsip Aktif" (muncul hanya saat tab arsip aktif) ----------
		void BuildArchiveSidebar()
		{
			btnArcHeader = new Button();
			btnArcHeader.Text = Loc.T("Arsip Aktif");
			btnArcHeader.Dock = DockStyle.Top;
			btnArcHeader.Height = btnArchiveHeader.Height;
			MetroHeader.Hook(btnArcHeader, Glyph.ActiveArchive);
			btnArcHeader.Click += delegate { HeaderClick(panelArcCmd); };

			panelArcCmd = new Panel();
			panelArcCmd.Dock = DockStyle.Top;
			panelArcCmd.Height = 0;
			panelArcCmd.BackColor = Theme.SidePanel;
			panelArcCmd.Padding = new Padding(Dpi.S(4));

			arcCmdImages = new ImageList();
			arcCmdImages.ColorDepth = ColorDepth.Depth32Bit;
			arcCmdImages.ImageSize = Dpi.S(16, 16);
			int px = Dpi.S(16);
			arcCmdImages.Images.Add("add", ToolIcons.Add(px));
			arcCmdImages.Images.Add("extract", ToolIcons.Extract(px));
			arcCmdImages.Images.Add("test", ToolIcons.Test(px));
			arcCmdImages.Images.Add("view", ToolIcons.View(px));
			arcCmdImages.Images.Add("delete", ToolIcons.Delete(px));
			arcCmdImages.Images.Add("info", ToolIcons.Info(px));
			arcCmdImages.Images.Add("close", ToolIcons.Close(px));

			arcCmdView = new ListView();
			arcCmdView.Dock = DockStyle.Fill;
			arcCmdView.View = View.Details;
			arcCmdView.HeaderStyle = ColumnHeaderStyle.None;
			arcCmdView.FullRowSelect = true;
			arcCmdView.MultiSelect = false;
			arcCmdView.HideSelection = true;
			arcCmdView.ShowItemToolTips = true;
			arcCmdView.Activation = ItemActivation.OneClick;
			arcCmdView.Font = Theme.UiFont;
			Theme.HookList(arcCmdView);
			arcCmdView.SmallImageList = arcCmdImages;
			arcCmdView.Columns.Add("", 100);
			arcCmdView.ItemActivate += ArcCmdActivate;
			arcCmdView.SizeChanged += delegate
			{
				if (arcCmdView.ClientSize.Width > 0) arcCmdView.Columns[0].Width = arcCmdView.ClientSize.Width;
			};
			panelArcCmd.Controls.Add(arcCmdView);

			AddArcCmd("Tambah file...", "add", "add");
			AddArcCmd("Tambah folder...", "add", "addfolder");
			AddArcCmd("Ekstrak ke...", "extract", "extract");
			AddArcCmd("Uji arsip", "test", "test");
			AddArcCmd("Lihat file", "view", "view");
			AddArcCmd("Hapus dari arsip", "delete", "delete");
			AddArcCmd("Informasi arsip", "info", "info");
			AddArcCmd("Tutup arsip", "close", "close");

			// sisipkan tepat di bawah panel Navigation (urutan dock: indeks lebih tinggi = lebih atas)
			panelKiri.Controls.Add(panelArcCmd);
			panelKiri.Controls.Add(btnArcHeader);
			int idx = panelKiri.Controls.GetChildIndex(btnArchiveHeader) + 1;
			panelKiri.Controls.SetChildIndex(panelArcCmd, idx);
			panelKiri.Controls.SetChildIndex(btnArcHeader, idx + 1);

			btnArcHeader.Visible = false;
			panelArcCmd.Visible = false;
			panelHeights[panelArcCmd] = Dpi.S(240);
		}

		void AddArcCmd(string text, string imageKey, string cmd)
		{
			ListViewItem it = new ListViewItem(Loc.T(text));
			it.ImageKey = imageKey;
			it.Tag = cmd;
			arcCmdView.Items.Add(it);
		}

		void RecalcArcHeight()
		{
			int rowH = Dpi.S(14);
			if (arcCmdView.Items.Count > 0)
			{
				IntPtr h = arcCmdView.Handle;
				rowH = Math.Max(rowH, arcCmdView.GetItemRect(0).Height);
			}
			panelHeights[panelArcCmd] = arcCmdView.Items.Count * rowH + Dpi.S(6) + 2 * Dpi.S(4);
		}

		void ArcCmdActivate(object sender, EventArgs e)
		{
			if (arcCmdView.SelectedItems.Count == 0) return;
			string cmd = arcCmdView.SelectedItems[0].Tag as string;
			arcCmdView.SelectedItems[0].Selected = false;
			ArchiveView v = ActiveArchiveView;
			if (v == null) return;
			switch (cmd)
			{
				case "add": v.AddFilesCommand(); break;
				case "addfolder": v.AddFolderCommand(); break;
				case "extract": v.ExtractCommand(); break;
				case "test": v.TestCommand(); break;
				case "view": if (v.CanView) v.ViewSelected(); break;
				case "delete": if (v.CanDelete) v.DeleteCommand(); break;
				case "info": v.InfoCommand(); break;
				case "close": CloseActiveArchive(); break;
			}
		}

		// Warna abu-abu untuk perintah yang tidak tersedia (arsip read-only / tidak ada seleksi)
		void UpdateArchiveSidebar()
		{
			ArchiveView v = ActiveArchiveView;
			if (v == null || arcCmdView == null) return;
			foreach (ListViewItem it in arcCmdView.Items)
			{
				string cmd = (string)it.Tag;
				bool ok = true;
				string tip = "";
				if (cmd == "add" || cmd == "addfolder") { ok = v.CanModify; if (!ok) tip = Loc.F("Arsip {0} bersifat read-only.", v.FormatName); }
				else if (cmd == "delete") { ok = v.CanDelete; if (!v.CanModify) tip = Loc.F("Arsip {0} bersifat read-only.", v.FormatName); }
				else if (cmd == "view") ok = v.CanView;
				it.ForeColor = ok ? Theme.Text : Theme.Disabled;
				it.ToolTipText = tip;
			}
		}

		// Tab berganti: tampilkan/sembunyikan sidebar arsip dengan animasi akordeon
		void OnTabChanged()
		{
			ArchiveView v = ActiveArchiveView;
			if (v != null)
			{
				btnArcHeader.Visible = true;
				panelArcCmd.Visible = true;
				UpdateArchiveSidebar();
				int t;
				bool open = accTarget.TryGetValue(panelArcCmd, out t) ? t > 0 : panelArcCmd.Height > 0;
				if (!open)
				{
					ToggleAccordion(panelArcCmd);
				}
			}
			else if (btnArcHeader != null && panelArcCmd.Visible)
			{
				// kembali ke Pengelola File: buka Navigation (panel arsip ikut menciut lalu disembunyikan)
				ToggleAccordion(panelNav);
			}
		}

		void HideArcSidebarIfNoArchive()
		{
			if (btnArcHeader == null || ActiveArchiveView != null) return;
			if (panelArcCmd.Height == 0)
			{
				panelArcCmd.Visible = false;
				btnArcHeader.Visible = false;
			}
		}

		// ===== Akordeon: semua panel beranimasi bersamaan (yang dibuka melebar, yang lain menciut) =====
		const int AccordionMs = 180;
		Dictionary<Panel, int> accStart = new Dictionary<Panel, int>();
		Dictionary<Panel, int> accTarget = new Dictionary<Panel, int>();

		Panel PanelOfHeader(Button b)
		{
			if (b == btnNavHeader) return panelNav;
			if (b == btnArchiveHeader) return panelArchive;
			if (b == btnFileHeader) return panelFile;
			if (b == btnToolsHeader) return panelTools;
			if (b == btnAboutHeader) return panelAbout;
			if (b == btnArcHeader) return panelArcCmd;
			return null;
		}

		void ToggleAccordion(Panel panel)
		{
			// sidebar diciutkan: tidak ada yang dibuka, cukup diingat untuk nanti
			if (sidebarCollapsed)
			{
				rememberedPanel = panel;
				HideArcSidebarIfNoArchive();
				return;
			}

			// panel yang sedang terbuka (atau sedang membuka) -> tutup; selain itu -> buka
			int curTarget;
			bool openOrOpening = accTarget.TryGetValue(panel, out curTarget) ? curTarget > 0 : panel.Height > 0;
			bool expand = !openOrOpening;

			// animasi mulai dari tinggi saat ini, jadi klik di tengah animasi tetap mulus
			accStart.Clear();
			accTarget.Clear();
			foreach (Panel p in new List<Panel>(panelHeights.Keys))
			{
				accStart[p] = p.Height;
				accTarget[p] = (p == panel && expand) ? GetPanelHeight(p) : 0;
			}
			foreach (Button hb in new Button[] { btnNavHeader, btnArchiveHeader, btnFileHeader, btnToolsHeader, btnAboutHeader, btnArcHeader })
			{
				Panel hp = hb == null ? null : PanelOfHeader(hb);
				int to;
				if (hp != null) MetroHeader.SetOpen(hb, accTarget.TryGetValue(hp, out to) && to > 0);
			}
			Animator.RunLinear("accordion", AccordionMs, AccordionStep);
		}

		void AccordionStep(float time)
		{
			double t = time;
			// ease-in-out cubic: mulai pelan, cepat di tengah, melambat di akhir
			double k = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;

			panelKiri.SuspendLayout();
			foreach (Panel p in new List<Panel>(accTarget.Keys))
			{
				int h = (t >= 1.0) ? accTarget[p] : (int)Math.Round(accStart[p] + (accTarget[p] - accStart[p]) * k);
				if (h < 0) h = 0;
				if (p.Height != h) p.Height = h;
			}
			panelKiri.ResumeLayout(true);
			panelKiri.Update();   // gambar sekarang juga, dalam frame yang sama

			if (t >= 1.0)
			{
				HideArcSidebarIfNoArchive();
				if (panelNav.Height > 0 && navView != null && navView.Items.Count > 0)
					navView.EnsureVisible(0);   // daftar mulai dari atas
			}
		}

		void MainFormLoad(object sender, EventArgs e)
		{
			// jendela lebih lega karena sekarang memuat tab arsip
			Size = Dpi.S(976, 640);   // Size, bukan ClientSize: title bar bawaan sudah dibuang
			MinimumSize = Dpi.S(620, 600);
			CenterToScreen();
			typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
				.SetValue(panelKiri, true, null);
			string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			imageList1.ColorDepth = ColorDepth.Depth32Bit;
			imageList1.ImageSize = Dpi.S(16, 16);
			
			if (!iconCache.ContainsKey("drive"))
			{
				iconCache["drive"] = imageList1.Images.Count - 1;
			}
			
			if (!iconCache.ContainsKey("up"))
			{
			    imageList1.Images.Add("up", LoadEmbeddedImage("UP.png"));
			    iconCache["up"] = imageList1.Images.Count - 1;
			}

			listView1.View = View.Details;
			listView1.FullRowSelect = true;
			listView1.GridLines = false;
			listView1.HideSelection = false;

			listView1.Font = Theme.UiFont;
			Theme.ApplyToolStrips();
			Theme.HookList(listView1);
			MetroHeader.Hook(btnNavHeader, Glyph.Navigation);
			MetroHeader.Hook(btnArchiveHeader, Glyph.Archive);
			MetroHeader.Hook(btnFileHeader, Glyph.File);
			MetroHeader.Hook(btnToolsHeader, Glyph.Tools);
			MetroHeader.Hook(btnAboutHeader, Glyph.About);
			listView1.Columns.Add(Loc.T("Name"), Dpi.S(250));
			listView1.Columns.Add(Loc.T("Size"), Dpi.S(80));
			listView1.Columns.Add(Loc.T("Type"), Dpi.S(150));
			listView1.Columns.Add(Loc.T("Modified"), Dpi.S(150));

			imageList1.ImageSize = Dpi.S(16, 16);
			listView1.SmallImageList = imageList1;
			listView1.LargeImageList = imageList1;
			listView1.UseCompatibleStateImageBehavior = false;
			LoadDirectory(documentsPath);
			linkNewArch.Click += LinkNewArchClick;
			linkOpFile.Click += LinkOpFileClick;
			
			// simpan tinggi asli panel
			BuildNavigation();
			BuildTabs();
			BuildTitleBar();
			BuildArchiveSidebar();
			BuildAddressBar();
			panelHeights[panelArchive] = Dpi.S(72);
			panelHeights[panelFile] = Dpi.S(98);
			panelHeights[panelTools] = Dpi.S(124);
			BuildLanguageLink();
			Loc.Changed += delegate { ApplyLanguage(); };
			ApplyLanguage();
			panelHeights[panelAbout] = Dpi.S(48);

			StackLinks(linkNewArch, linkOpArch);
			StackLinks(linkOpFile, linkDelete, linkProperties);
			StackLinks(linkAbout);
			ApplyTheme();
			Theme.Changed += delegate { ApplyTheme(); };
			if (AppSettings.Get("sidebar") == "collapsed") SetSidebarCollapsed(true, false);
			FadeIn();
		}

		// susun link di panel akordeon dengan jarak yang seragam
		void StackLinks(params LinkLabel[] links)
		{
			for (int i = 0; i < links.Length; i++)
			{
				links[i].AutoSize = false;
				links[i].TextAlign = ContentAlignment.MiddleLeft;
				links[i].SetBounds(Dpi.S(14), Dpi.S(10 + 26 * i), Dpi.S(200), Dpi.S(26));
			}
		}

		void ApplyTheme()
		{
			SuspendLayout();
			BackColor = Theme.Window;
			ForeColor = Theme.Text;
			panelKiri.BackColor = Theme.Side;
			panelKanan.BackColor = Theme.Window;
			foreach (Panel p in new Panel[] { panelNav, panelArchive, panelFile, panelTools, panelAbout, panelArcCmd })
			{
				p.BackColor = Theme.SidePanel;
				foreach (Control c in p.Controls)
				{
					LinkLabel l = c as LinkLabel;
					if (l != null) Theme.StyleLink(l);
				}
			}
			foreach (ListView lv in new ListView[] { listView1, navView, arcCmdView }) Theme.RefreshList(lv);
			foreach (ListViewItem it in navView.Items) it.ForeColor = Theme.Text;
			txtAddress.BackColor = Theme.Surface;
			txtAddress.ForeColor = Theme.Text;
			addressRow.BackColor = Theme.Surface;
			Theme.StyleButton(btnBack);
			Theme.StyleButton(btnForward);
			pageFiles.BackColor = Theme.Surface;
			UpdateArchiveSidebar();
			// isi daftar file dimuat ulang agar warna baris mengikuti tema
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath))
			{
				suppressHistory = true;
				try { LoadDirectory(currentPath); } finally { suppressHistory = false; }
			}
			else if (location == MyComputerKey) LoadDrives();
			foreach (Control c in panelKiri.Controls) c.Invalidate(true);
			tabs.Invalidate(true);
			captionButtons.Invalidate();
			Invalidate();
			Theme.ApplyTitleBar(this);
			ResumeLayout(true);
		}

		// jendela utama muncul memudar masuk
		void FadeIn()
		{
			Shown += delegate { Animator.Run("mainfade", 0f, 1f, 220, delegate(float v) { if (!IsDisposed) Opacity = v; }); };
		}
		void ListView1DoubleClick(object sender, EventArgs e)
		{
			if (listView1.SelectedItems.Count == 0) return;
		    var item = listView1.SelectedItems[0];
		    string tag = item.Tag as string;
		    if (string.IsNullOrEmpty(tag)) return;
		
		    // =========================
		    // NORMAL FILE SYSTEM
		    // =========================
		
		    // My Computer
		    if (tag == "MY_COMPUTER")
		    {
		        LoadDrives();
		        return;
		    }
		
		    // Folder
		    if (Directory.Exists(tag))
		    {
		        LoadDirectory(tag);
		        return;
		    }
		
		    // File
		    if (File.Exists(tag))
		    {
		        string ext = Path.GetExtension(tag).ToLower();
			    // Arsip (zip, llarchive, rar, 7z, dll) -> buka di jendela arsip
			    if (ArchiveFormats.IsArchiveFile(tag))
			    {
			        OpenArchive(tag);
			        return;
			    }
			
			    // File biasa → shell Windows
			    try
			    {
			        Process.Start(new ProcessStartInfo
			        {
			            FileName = tag,
			            UseShellExecute = true
			        });
			    }
			    catch (Exception ex)
			    {
			        MessageBox.Show(ex.Message);
			    }
		    }
		}
		
		// MENAMPILKAN UKURAN FILE PADA KOLOM SIZE
		string FormatSize(long bytes)
		{
		    double size = bytes;
		    string[] units = { "B", "KB", "MB", "GB", "TB" };
		    int unit = 0;
		    while (size >= 1024 && unit < units.Length - 1)
		    {
		        size /= 1024;
		        unit++;
		    }
		   	return size.ToString("0.#") + " " + units[unit];
		}
		
		// MENAMPILKAN NAMA DAN LABEL DRIVE
		void LoadDrives()
		{
			Navigated(MyComputerKey);
			listView1.Items.Clear();
			currentPath = null;
			foreach (DriveInfo drive in DriveInfo.GetDrives())
			{
				if (!drive.IsReady) continue;
				bool isWindows = IsWindowsDrive(drive);
				string key = drive.RootDirectory.FullName;
				long total = drive.TotalSize;
				long free = drive.AvailableFreeSpace;
				long used = total - free;
				string sizeText = FormatSize(used) + "/" + FormatSize(total) +" Total";
				if (!iconCache.ContainsKey(key))
				{
					imageList1.Images.Add(key, GetDriveIcon(drive.RootDirectory.FullName));
					iconCache[key] = imageList1.Images.Count - 1;
				}
				ListViewItem item = new ListViewItem(GetDriveDisplayName(drive));
				item.SubItems.Add(sizeText);
				item.SubItems.Add(GetDriveTypeName(drive));
				item.SubItems.Add("null");
				item.Tag = drive.RootDirectory.FullName;
				item.ImageKey = key;
				listView1.Items.Add(item);
			}
		}
		
		// MENAMBAHKAN NAMA LABEL PADA PARTISI DRIVE
		string GetDriveDisplayName(DriveInfo drive)
		{
		    string letter = drive.Name.Replace("\\", ""); // C:
		    string label = "";
		    try {	label = drive.VolumeLabel; }
		    catch {  label = ""; }
		    if (!string.IsNullOrEmpty(label))
		        return label + " (" + letter + ")";
		
		    return GetDriveTypeName(drive) + " (" + letter + ")";
		}

		// MENGGANTI NAMA TIPE DRIVE ATAU PARTISI DRIVE
		string GetDriveTypeName(DriveInfo drive)
		{
		    switch (drive.DriveType)
		    {
		        case DriveType.Fixed: return "Local Disk";
				case DriveType.Removable: return "Removable Disk";
				case DriveType.CDRom: return "CD/DVD Drive";
				case DriveType.Network: return "Network Drive";
				case DriveType.Ram: return "RAM Disk";
				default: return Loc.T("Disk");
		    }
		}
		void BtnNavHeaderClick(object sender, EventArgs e)
		{
			HeaderClick(panelNav);
		}
		void BtnArchiveHeaderClick(object sender, EventArgs e)
		{
			HeaderClick(panelArchive);
		}
		void BtnFileHeaderClick(object sender, EventArgs e)
		{
			HeaderClick(panelFile);
		}
		void BtnToolsHeaderClick(object sender, EventArgs e)
		{
			HeaderClick(panelTools);
		}
		void BtnAboutHeaderClick(object sender, EventArgs e)
		{
			HeaderClick(panelAbout);
		}
		void LinkMyDocsClick(object sender, EventArgs e)
		{
			string docPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		    if (Directory.Exists(docPath)) LoadDirectory(docPath);
		}
		void LinkMyComputerClick(object sender, EventArgs e)
		{
			LoadDrives();
		}
		void LinkDesktopClick(object sender, EventArgs e)
		{
			string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			if (Directory.Exists(desktopPath)) LoadDirectory(desktopPath);
		}
		void LinkRecentClick(object sender, EventArgs e)
		{
			string RecentPath = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
			if (Directory.Exists(RecentPath)) LoadDirectory(RecentPath);
		}
		// Buka arsip yang sudah ada (zip, llarchive, rar, 7z, ...)
		void LinkOpArchClick(object sender, EventArgs e)
		{
			using (OpenFileDialog ofd = new OpenFileDialog())
			{
				ofd.Title = Loc.T("Buka arsip");
				ofd.Filter = ArchiveFormats.OpenFilter;
				if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath))
					ofd.InitialDirectory = currentPath;
				if (ofd.ShowDialog(this) == DialogResult.OK) OpenArchive(ofd.FileName);
			}
		}

		// Buat arsip baru dari file/folder yang sedang dipilih
		void LinkNewArchClick(object sender, EventArgs e)
		{
			List<string> paths = new List<string>();
			foreach (ListViewItem it in listView1.SelectedItems)
			{
				string tag = it.Tag as string;
				if (it.Text == ".." || string.IsNullOrEmpty(tag) || tag == "MY_COMPUTER") continue;
				if (File.Exists(tag) || Directory.Exists(tag)) paths.Add(tag);
			}
			string dir = (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath))
				? currentPath : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

			string created = ArchiveUi.CreateArchive(this, paths, dir);
			if (created == null) return;
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath)) LoadDirectory(currentPath);
			OpenArchive(created);
		}

		void LinkOpFileClick(object sender, EventArgs e)
		{
			ListView1DoubleClick(sender, e);
		}

	
		void ListView1ItemActivate(object sender, EventArgs e)
		{
			if (listView1.SelectedItems.Count == 0){
				return;
			}
		    var item = listView1.SelectedItems[0];
		    string fullPath = item.Tag.ToString();
		    if (Directory.Exists(fullPath))
		    {
		        LoadDirectory(fullPath);
		        return;
		    }
		}
		void LinkReloadLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		{
			if (!string.IsNullOrEmpty(currentPath) && Directory.Exists(currentPath))
		    {
		        LoadDirectory(currentPath);
		    }
		    else
		    {
		        // fallback: My Computer
		        LoadDrives();
		    }
		}
		void ListView1ColumnClick(object sender, ColumnClickEventArgs e)
		{
			if (e.Column == sortColumn)
		    {
		        if (sortOrder == SortOrder.Ascending)
		            sortOrder = SortOrder.Descending;
		        else
		            sortOrder = SortOrder.Ascending;
		    }
		    else
		    {
		        sortColumn = e.Column;
		        sortOrder = SortOrder.Ascending;
		    }
		
		    listView1.ListViewItemSorter =
		        new ListViewItemComparer(sortColumn, sortOrder);
		
		    listView1.Sort();
		}
		void LinkAboutLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		{
			About about = new About();
			about.ShowDialog();
		}
		void ListView1SelectedIndexChanged(object sender, EventArgs e)
		{
			btnFileHeader.Visible = listView1.SelectedItems.Count > 0;
			panelFile.Visible = listView1.SelectedItems.Count > 0;
		}
		void MainFormMouseDown(object sender, MouseEventArgs e)
		{
			// posisi klik relatif ke layar
		    Point screenPoint = this.PointToScreen(e.Location);
		
		    // posisi relatif ke ListView
		    Point listViewPoint = listView1.PointToClient(screenPoint);
		
		    // jika klik DI LUAR area ListView
		    if (!listView1.ClientRectangle.Contains(listViewPoint))
		    {
		        listView1.SelectedItems.Clear();
		        btnFileHeader.Visible = false;
		        panelFile.Visible = false;
		    }
		}
		void MainFormClick(object sender, EventArgs e)
		{
			listView1.SelectedItems.Clear();
			btnFileHeader.Visible = false;
			panelFile.Visible = false;
		}
		void PanelKiriClick(object sender, EventArgs e)
		{
			listView1.SelectedItems.Clear();
			btnFileHeader.Visible = false;
			panelFile.Visible = false;
		}

	}
	class ListViewItemComparer : IComparer
	{
	    int col;
	    SortOrder order;
	
	    public ListViewItemComparer(int column, SortOrder order)
	    {
	        this.col = column;
	        this.order = order;
	    }
	
	    public int Compare(object x, object y)
	    {
	        ListViewItem a = (ListViewItem)x;
	        ListViewItem b = (ListViewItem)y;
	
	        // ===== 1. PIN ".." SELALU PALING ATAS =====
	        if (a.Text == "..") return -1;
	        if (b.Text == "..") return 1;
	
	        // ===== 2. FOLDER DULU, FILE BELAKANG =====
	        bool aIsDir = a.SubItems[2].Text == Loc.T("Directory");
	        bool bIsDir = b.SubItems[2].Text == Loc.T("Directory");
	
	        if (aIsDir && !bIsDir) return -1;
	        if (!aIsDir && bIsDir) return 1;
	
	        int result;
	
	        // ===== 3. SORT SESUAI KOLOM =====
	        switch (col)
	        {
	            case 0: // Name
	                result = string.Compare(a.Text, b.Text, true);
	                break;
	
	            case 1: // Size
	                long sa = ParseSize(a.SubItems[1].Text);
	                long sb = ParseSize(b.SubItems[1].Text);
	                result = sa.CompareTo(sb);
	                break;
	
	            case 2: // Type
	                result = string.Compare(a.SubItems[2].Text, b.SubItems[2].Text, true);
	                break;
	
	            case 3: // Modified
	                DateTime da, db;
	                DateTime.TryParse(a.SubItems[3].Text, out da);
	                DateTime.TryParse(b.SubItems[3].Text, out db);
	                result = da.CompareTo(db);
	                break;
	
	            default:
	                result = 0;
	                break;
	        }
	
	        return order == SortOrder.Ascending ? result : -result;
	    }
	
	    long ParseSize(string text)
	    {
	        if (string.IsNullOrEmpty(text)) return 0;
	
	        text = text.ToUpper().Trim();
	        double value;
	
	        if (text.EndsWith("KB") && double.TryParse(text.Replace("KB", ""), out value))
	            return (long)(value * 1024);
	
	        if (text.EndsWith("MB") && double.TryParse(text.Replace("MB", ""), out value))
	            return (long)(value * 1024 * 1024);
	
	        if (text.EndsWith("GB") && double.TryParse(text.Replace("GB", ""), out value))
	            return (long)(value * 1024 * 1024 * 1024);
	
	        long bytes;
	        long.TryParse(text, out bytes);
	        return bytes;
	    }
	}
}
