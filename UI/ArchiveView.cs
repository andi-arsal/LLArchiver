using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using LLArchiver.Archives;

namespace LLArchiver
{
	/// <summary>Tampilan isi arsip bergaya WinRAR (ZIP, LLARCHIVE, dan RAR/7z/dll read-only) yang ditanam sebagai tab di MainForm.</summary>
	public class ArchiveView : UserControl
	{

		class Node
		{
			public bool Up;
			public bool Folder;
			public string Path;      // path penuh di dalam arsip
			public string Name;
			public long Size;
			public long Packed;
			public string Type = "";
			public DateTime Modified = DateTime.MinValue;
			public bool HasCrc;
			public uint Crc;
		}

		readonly IArchiveProvider prov;
		readonly string archivePath;
		string currentFolder = "";
		bool dragging;
		int sortCol = 0;
		bool sortAsc = true;
		readonly List<string> tempDirs = new List<string>();

		ListView list = new ListView();
		ImageList images = new ImageList();
		TextBox txtPath = new TextBox();
		Button btnUp = new Button();
		ToolStripStatusLabel lblStatus = new ToolStripStatusLabel();
		ToolStripStatusLabel lblRight = new ToolStripStatusLabel();
		ToolStripButton tbAdd, tbExtract, tbTest, tbView, tbDelete, tbInfo;
		ToolStripMenuItem cmOpen, cmView, cmExtract, cmDelete;

		/// <summary>Dipicu saat seleksi / status arsip berubah (sidebar MainForm memperbarui menunya).</summary>
		public event EventHandler StateChanged;

		public string ArchivePath { get { return archivePath; } }
		public string DisplayName { get { return Path.GetFileName(archivePath); } }
		public string FormatName { get { return prov.FormatName; } }
		public bool CanModify { get { return prov.CanModify; } }
		public bool CanDelete { get { return prov.CanModify && SelectedNodes().Count > 0; } }
		public bool CanView { get { List<Node> sel = SelectedNodes(); return sel.Count == 1 && !sel[0].Folder; } }

		public ArchiveView(IArchiveProvider provider)
		{
			prov = provider;
			archivePath = provider.FilePath;
			Font = Theme.UiFont;
			BuildUi();
			Loc.Changed += OnLanguageChanged;
			Theme.Changed += OnLanguageChanged;
			ShowFolder("");
		}

		// =============================================================
		// UI
		// =============================================================
		void BuildUi()
		{
			list = new ListView();
			txtPath = new TextBox();
			btnUp = new Button();
			lblStatus = new ToolStripStatusLabel();
			lblRight = new ToolStripStatusLabel();

			images.ColorDepth = ColorDepth.Depth32Bit;
			images.ImageSize = Dpi.S(16, 16);
			ShellIcons.EnsureIcon(images, "folder");

			// ---- list ----
			list.Dock = DockStyle.Fill;
			list.View = View.Details;
			list.FullRowSelect = true;
			list.HideSelection = false;
			list.MultiSelect = true;
			list.AllowDrop = true;
			list.SmallImageList = images;
			Theme.HookList(list);
			BackColor = Theme.Window;
			list.Columns.Add(Loc.T("Nama"), Dpi.S(300));
			list.Columns.Add(Loc.T("Ukuran"), Dpi.S(95), HorizontalAlignment.Right);
			list.Columns.Add(Loc.T("Terkompresi"), Dpi.S(95), HorizontalAlignment.Right);
			list.Columns.Add(Loc.T("Tipe"), Dpi.S(130));
			list.Columns.Add(Loc.T("Diubah"), Dpi.S(130));
			list.Columns.Add(Loc.T("CRC32"), Dpi.S(80));
			list.ColumnClick += ListColumnClick;
			list.DoubleClick += delegate { OpenFocused(); };
			list.KeyDown += ListKeyDown;
			list.SelectedIndexChanged += delegate { UpdateStatus(); UpdateButtons(); };
			list.ItemDrag += ListItemDrag;
			list.DragEnter += ListDragEnter;
			list.DragOver += ListDragEnter;
			list.DragDrop += ListDragDrop;
			list.MouseUp += ListMouseUp;

			// ---- context menu ----
			ContextMenuStrip cm = new ContextMenuStrip();
			cmOpen = (ToolStripMenuItem)cm.Items.Add(Loc.T("Buka"), null, delegate { OpenFocused(); });
			cmView = (ToolStripMenuItem)cm.Items.Add(Loc.T("Lihat"), null, delegate { ViewSelected(); });
			cmExtract = (ToolStripMenuItem)cm.Items.Add(Loc.T("Ekstrak ke..."), null, delegate { ExtractCommand(); });
			cm.Items.Add(new ToolStripSeparator());
			cm.Items.Add(Loc.T("Tambah file..."), null, delegate { AddFilesCommand(); });
			cmDelete = (ToolStripMenuItem)cm.Items.Add(Loc.T("Hapus dari arsip"), null, delegate { DeleteCommand(); });
			cm.Items.Add(new ToolStripSeparator());
			cm.Items.Add(Loc.T("Pilih semua"), null, delegate { SelectAll(); });
			cm.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
			{
				List<Node> sel = SelectedNodes();
				cmOpen.Enabled = sel.Count == 1;
				cmView.Enabled = sel.Count == 1 && !sel[0].Folder;
				cmExtract.Enabled = true;
				cmDelete.Enabled = sel.Count > 0 && prov.CanModify;
				cm.Items[4].Enabled = prov.CanModify;
			};
			list.ContextMenuStrip = cm;

			// ---- status ----
			StatusStrip status = new StatusStrip();
			status.RenderMode = ToolStripRenderMode.ManagerRenderMode;
			lblStatus.Spring = true;
			lblStatus.TextAlign = ContentAlignment.MiddleLeft;
			lblRight.Text = prov.FormatName + (prov.CanModify ? "" : " (read-only)") + (prov.IsEncrypted ? Loc.T(" | terenkripsi") : "");
			status.Items.Add(lblStatus);
			status.Items.Add(lblRight);

			// ---- path bar ----
			Panel pathPanel = new Panel();
			pathPanel.Dock = DockStyle.Top;
			pathPanel.Height = Dpi.S(30);
			pathPanel.Padding = new Padding(Dpi.S(4), Dpi.S(4), Dpi.S(4), Dpi.S(2));
			btnUp.Text = "↑";
			btnUp.Dock = DockStyle.Left;
			btnUp.Width = Dpi.S(32);
			btnUp.Click += delegate { GoUp(); };
			txtPath.Dock = DockStyle.Fill;
			txtPath.ReadOnly = true;
			txtPath.BackColor = Theme.Surface;
			txtPath.ForeColor = Theme.Text;
			txtPath.BorderStyle = BorderStyle.FixedSingle;
			pathPanel.BackColor = Theme.Window;
			Theme.StyleButton(btnUp);
			pathPanel.Controls.Add(txtPath);
			pathPanel.Controls.Add(btnUp);

			// ---- toolbar ----
			ToolStrip tb = new ToolStrip();
			tb.ImageScalingSize = Dpi.S(32, 32);
			tb.GripStyle = ToolStripGripStyle.Hidden;
			tb.Padding = new Padding(Dpi.S(4), Dpi.S(2), Dpi.S(4), Dpi.S(2));
			tbAdd = ToolButton(tb, Loc.T("Tambah"), ToolIcons.Add(Dpi.S(32)), delegate { AddFilesCommand(); });
			tbExtract = ToolButton(tb, Loc.T("Ekstrak ke"), ToolIcons.Extract(Dpi.S(32)), delegate { ExtractCommand(); });
			tbTest = ToolButton(tb, Loc.T("Uji"), ToolIcons.Test(Dpi.S(32)), delegate { TestCommand(); });
			tbView = ToolButton(tb, Loc.T("Lihat"), ToolIcons.View(Dpi.S(32)), delegate { ViewSelected(); });
			tbDelete = ToolButton(tb, Loc.T("Hapus"), ToolIcons.Delete(Dpi.S(32)), delegate { DeleteCommand(); });
			tb.Items.Add(new ToolStripSeparator());
			tbInfo = ToolButton(tb, Loc.T("Info"), ToolIcons.Info(Dpi.S(32)), delegate { InfoCommand(); });

			// urutan penambahan menentukan dock: Fill dulu, toolbar terakhir (paling atas)
			Controls.Add(list);
			Controls.Add(status);
			Controls.Add(pathPanel);
			Controls.Add(tb);

			UpdateButtons();
		}

		/// <summary>Ganti bahasa / tema saat jendela terbuka: bangun ulang seluruh UI.</summary>
		void OnLanguageChanged(object sender, EventArgs e)
		{
			if (IsDisposed) return;
			SuspendLayout();
			List<Control> old = new List<Control>();
			foreach (Control c in Controls) old.Add(c);
			Controls.Clear();
			foreach (Control c in old) c.Dispose();
			BuildUi();
			ShowFolder(currentFolder);
			ResumeLayout(true);
		}

		static ToolStripButton ToolButton(ToolStrip tb, string text, Image img, EventHandler h)
		{
			ToolStripButton b = new ToolStripButton(text, img, h);
			b.TextImageRelation = TextImageRelation.ImageAboveText;
			b.ImageScaling = ToolStripItemImageScaling.None;
			b.AutoSize = false;
			b.Size = Dpi.S(70, 62);
			tb.Items.Add(b);
			return b;
		}

		// =============================================================
		// Tampilan folder
		// =============================================================
		bool FolderExists(string folder)
		{
			if (folder.Length == 0) return true;
			foreach (ArchiveEntry e in prov.Entries)
			{
				if (e.Path.Length > folder.Length && ArchiveUtil.IsUnder(e.Path, folder)) return true;
				if (e.IsDirectory && string.Equals(e.Path, folder, StringComparison.OrdinalIgnoreCase)) return true;
			}
			return false;
		}

		void ShowFolder(string folder)
		{
			currentFolder = folder;
			string pre = folder.Length == 0 ? "" : folder + "/";

			Dictionary<string, DateTime> folders = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
			List<ArchiveEntry> files = new List<ArchiveEntry>();
			foreach (ArchiveEntry e in prov.Entries)
			{
				if (e.Path.Length <= pre.Length) continue;
				if (pre.Length > 0 && !e.Path.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) continue;
				string rest = e.Path.Substring(pre.Length);
				int i = rest.IndexOf('/');
				if (i >= 0)
				{
					string n = rest.Substring(0, i);
					if (!folders.ContainsKey(n)) folders[n] = DateTime.MinValue;
				}
				else if (e.IsDirectory)
				{
					folders[rest] = e.Modified;
				}
				else files.Add(e);
			}

			list.BeginUpdate();
			list.Items.Clear();

			if (folder.Length > 0)
			{
				Node up = new Node();
				up.Up = true; up.Folder = true; up.Name = ".."; up.Type = Loc.T("Folder induk");
				ListViewItem ui = new ListViewItem("..");
				ui.ImageKey = "folder";
				ui.SubItems.AddRange(new string[] { "", "", Loc.T("Folder induk"), "", "" });
				ui.Tag = up;
				list.Items.Add(ui);
			}

			foreach (KeyValuePair<string, DateTime> f in folders)
			{
				Node n = new Node();
				n.Folder = true; n.Name = f.Key; n.Path = pre + f.Key; n.Modified = f.Value;
				n.Type = ShellIcons.TypeName("", true);
				ListViewItem li = new ListViewItem(n.Name);
				li.ImageKey = "folder";
				li.SubItems.AddRange(new string[] { "", "", n.Type,
					n.Modified == DateTime.MinValue ? "" : n.Modified.ToString("g"), "" });
				li.Tag = n;
				list.Items.Add(li);
			}

			foreach (ArchiveEntry e in files)
			{
				Node n = new Node();
				n.Name = e.Name; n.Path = e.Path; n.Size = e.Size; n.Packed = e.PackedSize;
				n.Modified = e.Modified; n.HasCrc = e.HasCrc; n.Crc = e.Crc;
				string ext = Path.GetExtension(n.Name);
				n.Type = ShellIcons.TypeName(ext, false);
				ListViewItem li = new ListViewItem(n.Name);
				li.ImageKey = ShellIcons.EnsureIcon(images, ext);
				li.SubItems.AddRange(new string[] {
					n.Size.ToString("N0"),
					n.Packed.ToString("N0"),
					n.Type,
					n.Modified == DateTime.MinValue ? "" : n.Modified.ToString("g"),
					n.HasCrc ? n.Crc.ToString("X8") : "" });
				if (e.Encrypted) li.Text = "* " + n.Name;
				li.Tag = n;
				list.Items.Add(li);
			}

			list.ListViewItemSorter = new NodeComparer(sortCol, sortAsc);
			list.EndUpdate();

			txtPath.Text = Path.GetFileName(archivePath) + (folder.Length == 0 ? "" : "\\" + folder.Replace('/', '\\'));
			UpdateStatus();
			UpdateButtons();
		}

		public void RefreshView() { ReloadView(); }

		void ReloadView()
		{
			string f = currentFolder;
			while (f.Length > 0 && !FolderExists(f))
			{
				int i = f.LastIndexOf('/');
				f = i < 0 ? "" : f.Substring(0, i);
			}
			ShowFolder(f);
		}

		void GoUp()
		{
			if (currentFolder.Length == 0) return;
			int i = currentFolder.LastIndexOf('/');
			ShowFolder(i < 0 ? "" : currentFolder.Substring(0, i));
		}

		void UpdateStatus()
		{
			List<Node> sel = SelectedNodes();
			if (sel.Count > 0)
			{
				int fo = 0, fi = 0; long bytes = 0;
				foreach (Node n in sel) { if (n.Folder) fo++; else { fi++; bytes += n.Size; } }
				lblStatus.Text = Loc.F("Dipilih: {0} file ({1}) dan {2} folder", fi, ArchiveUtil.FormatSize(bytes), fo);
			}
			else
			{
				int fo = 0, fi = 0; long bytes = 0;
				foreach (ListViewItem it in list.Items)
				{
					Node n = (Node)it.Tag;
					if (n.Up) continue;
					if (n.Folder) fo++; else { fi++; bytes += n.Size; }
				}
				lblStatus.Text = Loc.F("Total {0} folder dan {1} file, {2} byte", fo, fi, bytes.ToString("N0"));
			}
		}

		void UpdateButtons()
		{
			List<Node> sel = SelectedNodes();
			bool mod = prov.CanModify;
			tbAdd.Enabled = mod;
			tbDelete.Enabled = mod && sel.Count > 0;
			tbView.Enabled = sel.Count == 1 && !sel[0].Folder;
			if (StateChanged != null) StateChanged(this, EventArgs.Empty);
		}

		List<Node> SelectedNodes()
		{
			List<Node> l = new List<Node>();
			foreach (ListViewItem it in list.SelectedItems)
			{
				Node n = (Node)it.Tag;
				if (!n.Up) l.Add(n);
			}
			return l;
		}

		public void SelectAll()
		{
			foreach (ListViewItem it in list.Items)
				if (!((Node)it.Tag).Up) it.Selected = true;
		}

		// =============================================================
		// Interaksi list
		// =============================================================
		void ListColumnClick(object sender, ColumnClickEventArgs e)
		{
			if (e.Column == sortCol) sortAsc = !sortAsc;
			else { sortCol = e.Column; sortAsc = true; }
			list.ListViewItemSorter = new NodeComparer(sortCol, sortAsc);
		}

		void ListKeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Enter) { OpenFocused(); e.Handled = true; }
			else if (e.KeyCode == Keys.Back) { GoUp(); e.Handled = true; }
		}

		void ListMouseUp(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				ListViewItem it = list.GetItemAt(e.X, e.Y);
				if (it == null) list.SelectedItems.Clear();
			}
		}

		void OpenFocused()
		{
			if (list.SelectedItems.Count == 0) return;
			Node n = (Node)list.SelectedItems[0].Tag;
			if (n.Up) { GoUp(); return; }
			if (n.Folder) { ShowFolder(n.Path); return; }
			ArchiveEntry e = FindEntry(n.Path);
			if (e == null) return;
			string tmp = ExtractToTemp(e);
			if (tmp == null) return;
			try { Process.Start(new ProcessStartInfo { FileName = tmp, UseShellExecute = true }); }
			catch (Exception ex) { ArchiveUi.ShowError(this, Loc.T("Buka file"), ex); }
		}

		ArchiveEntry FindEntry(string path)
		{
			foreach (ArchiveEntry e in prov.Entries)
				if (!e.IsDirectory && string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) return e;
			return null;
		}

		/// <summary>Semua entri yang tercakup oleh node terpilih (folder dikembangkan beserta isinya).</summary>
		List<ArchiveEntry> EntriesFor(IEnumerable<Node> nodes)
		{
			HashSet<string> exact = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (Node n in nodes) { if (n.Folder) folders.Add(n.Path); else exact.Add(n.Path); }

			List<ArchiveEntry> result = new List<ArchiveEntry>();
			foreach (ArchiveEntry e in prov.Entries)
			{
				if (exact.Contains(e.Path) || folders.Contains(e.Path)) { result.Add(e); continue; }
				int i = e.Path.IndexOf('/');
				while (i >= 0)
				{
					if (folders.Contains(e.Path.Substring(0, i))) { result.Add(e); break; }
					i = e.Path.IndexOf('/', i + 1);
				}
			}
			return result;
		}

		string NewTempDir()
		{
			string dir = Path.Combine(Path.GetTempPath(), "LLArchiver", Guid.NewGuid().ToString("N"));
			tempDirs.Add(dir);
			return dir;
		}

		string ExtractToTemp(ArchiveEntry e)
		{
			string dir = NewTempDir();
			int i = e.Path.LastIndexOf('/');
			string parent = i < 0 ? "" : e.Path.Substring(0, i);
			if (!ArchiveUi.ExtractToDisk(this, prov, new ArchiveEntry[] { e }, dir, OverwriteMode.Overwrite, parent)) return null;
			string result = Path.Combine(dir, e.Name);
			return File.Exists(result) ? result : null;
		}

		public void Cleanup()
		{
			Loc.Changed -= OnLanguageChanged;
			Theme.Changed -= OnLanguageChanged;
			try { prov.Dispose(); } catch (Exception) { }
			foreach (string d in tempDirs)
			{
				try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception) { }
			}
		}

		// ---- pintasan keyboard ----
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Alt | Keys.A)) { AddFilesCommand(); return true; }
			if (keyData == (Keys.Alt | Keys.E)) { ExtractCommand(); return true; }
			if (keyData == (Keys.Alt | Keys.T)) { TestCommand(); return true; }
			if (keyData == (Keys.Alt | Keys.V)) { ViewSelected(); return true; }
			if (keyData == (Keys.Alt | Keys.I)) { InfoCommand(); return true; }
			if (keyData == Keys.Delete && list.Focused) { DeleteCommand(); return true; }
			if (keyData == (Keys.Control | Keys.A) && list.Focused) { SelectAll(); return true; }
			return base.ProcessCmdKey(ref msg, keyData);
		}

		// ---- drag & drop ----
		void ListItemDrag(object sender, ItemDragEventArgs e)
		{
			List<Node> sel = SelectedNodes();
			if (sel.Count == 0) return;
			string root = NewTempDir();
			if (!ArchiveUi.ExtractToDisk(this, prov, EntriesFor(sel), root, OverwriteMode.Overwrite, currentFolder)) return;

			List<string> paths = new List<string>();
			foreach (Node n in sel)
			{
				string p = Path.Combine(root, n.Name);
				if (File.Exists(p) || Directory.Exists(p)) paths.Add(p);
			}
			if (paths.Count == 0) return;
			dragging = true;
			try { DoDragDrop(new DataObject(DataFormats.FileDrop, paths.ToArray()), DragDropEffects.Copy); }
			finally { dragging = false; }
		}

		void ListDragEnter(object sender, DragEventArgs e)
		{
			e.Effect = (!dragging && prov.CanModify && e.Data.GetDataPresent(DataFormats.FileDrop))
				? DragDropEffects.Copy : DragDropEffects.None;
		}

		void ListDragDrop(object sender, DragEventArgs e)
		{
			if (dragging || !prov.CanModify) return;
			string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
			if (files == null || files.Length == 0) return;
			BeginInvoke((MethodInvoker)delegate { DoAdd(files); });
		}

		// =============================================================
		// Perintah
		// =============================================================
		void DoAdd(IEnumerable<string> paths)
		{
			ArchiveUi.AddToProvider(this, prov, paths, currentFolder);
			ReloadView();
		}

		bool EnsureModifiable()
		{
			if (prov.CanModify) return true;
			MessageBox.Show(this, Loc.F("Arsip {0} bersifat read-only dan tidak dapat diubah.\nHanya arsip ZIP dan LLARCHIVE yang bisa ditambah atau dihapus isinya.", prov.FormatName),
				"LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return false;
		}

		string lastAddDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

		// Dialog pilih file + folder sekaligus; folder yang dipilih ikut beserta seluruh isinya
		public void AddFilesCommand()
		{
			if (!EnsureModifiable()) return;
			using (PickItemsDialog dlg = new PickItemsDialog(Loc.T("Pilih file dan folder untuk ditambahkan"), lastAddDir))
			{
				if (dlg.ShowDialog(this) != DialogResult.OK) return;
				try { lastAddDir = Path.GetDirectoryName(dlg.SelectedPaths[0].TrimEnd('\\')); } catch (Exception) { }
				DoAdd(dlg.SelectedPaths);
			}
		}

		public void AddFolderCommand()
		{
			if (!EnsureModifiable()) return;
			using (FolderBrowserDialog fbd = new FolderBrowserDialog())
			{
				fbd.Description = Loc.T("Pilih folder untuk ditambahkan");
				if (fbd.ShowDialog(this) != DialogResult.OK) return;
				DoAdd(new string[] { fbd.SelectedPath });
			}
		}

		public void ExtractCommand()
		{
			List<Node> sel = SelectedNodes();
			string def = Path.Combine(Path.GetDirectoryName(archivePath), Path.GetFileNameWithoutExtension(archivePath));
			using (ExtractDialog dlg = new ExtractDialog(def, sel.Count > 0))
			{
				if (dlg.ShowDialog(this) != DialogResult.OK) return;
				List<ArchiveEntry> entries;
				string strip;
				if (dlg.SelectedOnly && sel.Count > 0) { entries = EntriesFor(sel); strip = currentFolder; }
				else { entries = new List<ArchiveEntry>(prov.Entries); strip = ""; }

				if (ArchiveUi.ExtractToDisk(this, prov, entries, dlg.DestPath, dlg.Mode, strip) && dlg.OpenAfter)
				{
					try { Process.Start("explorer.exe", "\"" + dlg.DestPath + "\""); } catch (Exception) { }
				}
			}
		}

		public void TestCommand()
		{
			List<ArchiveEntry> files = new List<ArchiveEntry>();
			long total = 0;
			foreach (ArchiveEntry e in prov.Entries)
				if (!e.IsDirectory) { files.Add(e); total += e.Size; }

			bool ok = ArchiveUi.RunWithProgress(this, Loc.T("Menguji arsip"), total, delegate(OpContext ctx)
			{
				prov.Extract(files, delegate(ArchiveEntry e) { return Stream.Null; }, ctx);
			});
			if (ok)
				MessageBox.Show(this, Loc.F("Tidak ditemukan kesalahan pada {0} file.", files.Count), Loc.T("Uji arsip"),
					MessageBoxButtons.OK, MessageBoxIcon.Information);
		}

		public void ViewSelected()
		{
			List<Node> sel = SelectedNodes();
			if (sel.Count != 1 || sel[0].Folder) return;
			ArchiveEntry e = FindEntry(sel[0].Path);
			if (e == null) return;
			string tmp = ExtractToTemp(e);
			if (tmp == null) return;

			try
			{
				byte[] head = new byte[8000];
				int got;
				using (FileStream fs = new FileStream(tmp, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
					got = fs.Read(head, 0, head.Length);
				bool binary = false;
				for (int i = 0; i < got; i++) if (head[i] == 0) { binary = true; break; }

				if (binary)
				{
					Process.Start(new ProcessStartInfo { FileName = tmp, UseShellExecute = true });
					return;
				}

				char[] buf = new char[1024 * 1024];
				int n;
				using (StreamReader sr = new StreamReader(tmp, Encoding.UTF8, true))
					n = sr.Read(buf, 0, buf.Length);
				string text = new string(buf, 0, n);
				if (e.Size > buf.Length) text += Loc.T("\r\n\r\n[... file dipotong, hanya 1 juta karakter pertama yang ditampilkan ...]");
				using (TextViewerForm tv = new TextViewerForm(e.Name + " - " + Path.GetFileName(archivePath), text))
					tv.ShowDialog(this);
			}
			catch (Exception ex) { ArchiveUi.ShowError(this, Loc.T("Lihat file"), ex); }
		}

		public void DeleteCommand()
		{
			if (!EnsureModifiable()) return;
			List<Node> sel = SelectedNodes();
			if (sel.Count == 0) return;

			string msg = sel.Count == 1
				? Loc.F("Hapus \"{0}\" dari arsip?", sel[0].Name)
				: Loc.F("Hapus {0} item terpilih dari arsip?", sel.Count);
			if (MessageBox.Show(this, msg, Loc.T("Hapus file"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

			List<string> paths = new List<string>();
			foreach (Node n in sel) paths.Add(n.Path);
			ArchiveUi.RunWithProgress(this, Loc.T("Menghapus dari arsip"), 0, delegate(OpContext ctx) { prov.Delete(paths, ctx); });
			ReloadView();
		}

		public void InfoCommand()
		{
			int files = 0, dirs = 0;
			long size = 0, packed = 0;
			foreach (ArchiveEntry e in prov.Entries)
			{
				if (e.IsDirectory) dirs++;
				else { files++; size += e.Size; packed += e.PackedSize; }
			}
			long disk = 0;
			try { disk = new FileInfo(archivePath).Length; } catch (Exception) { }
			string ratio = size > 0 ? ((double)disk / size * 100).ToString("0.#") + "%" : "-";

			StringBuilder sb = new StringBuilder();
			sb.AppendLine(Loc.F("Nama: {0}", Path.GetFileName(archivePath)));
			sb.AppendLine(Loc.F("Lokasi: {0}", Path.GetDirectoryName(archivePath)));
			sb.AppendLine(Loc.F("Format: {0}", prov.FormatName));
			sb.AppendLine(Loc.F("Akses: {0}", prov.CanModify ? Loc.T("Dapat diubah") : Loc.T("Read-only")));
			sb.AppendLine(Loc.F("Enkripsi: {0}", prov.IsEncrypted ? Loc.T("Ya") : Loc.T("Tidak")));
			sb.AppendLine();
			sb.AppendLine(Loc.F("File: {0}", files));
			sb.AppendLine(Loc.F("Folder: {0} (eksplisit)", dirs));
			sb.AppendLine(Loc.F("Ukuran asli: {0} ({1} byte)", ArchiveUtil.FormatSize(size), size.ToString("N0")));
			sb.AppendLine(Loc.F("Ukuran arsip: {0} ({1} byte)", ArchiveUtil.FormatSize(disk), disk.ToString("N0")));
			sb.AppendLine(Loc.F("Rasio kompresi: {0}", ratio));
			MessageBox.Show(this, sb.ToString(), Loc.T("Informasi arsip"), MessageBoxButtons.OK, MessageBoxIcon.Information);
		}

		// =============================================================
		class NodeComparer : IComparer
		{
			readonly int col;
			readonly bool asc;
			public NodeComparer(int col, bool asc) { this.col = col; this.asc = asc; }

			public int Compare(object x, object y)
			{
				Node a = (Node)((ListViewItem)x).Tag;
				Node b = (Node)((ListViewItem)y).Tag;
				if (a.Up) return -1;
				if (b.Up) return 1;
				if (a.Folder != b.Folder) return a.Folder ? -1 : 1;

				int r;
				switch (col)
				{
					case 1: r = a.Size.CompareTo(b.Size); break;
					case 2: r = a.Packed.CompareTo(b.Packed); break;
					case 3: r = string.Compare(a.Type, b.Type, StringComparison.OrdinalIgnoreCase); break;
					case 4: r = a.Modified.CompareTo(b.Modified); break;
					case 5: r = a.Crc.CompareTo(b.Crc); break;
					default: r = 0; break;
				}
				if (r == 0)
				{
					r = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
					return (col == 0 && !asc) ? -r : r;
				}
				return asc ? r : -r;
			}
		}
	}
}
