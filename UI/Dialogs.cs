using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using LLArchiver.Archives;

namespace LLArchiver
{
	public enum OverwriteMode { Overwrite, Skip, Rename }

	static class DialogHelper
	{
		public static Form NewDialog(string title, int w, int h)
		{
			Form f = new Form();
			f.Text = title;
			f.ClientSize = new Size(w, h);
			f.FormBorderStyle = FormBorderStyle.FixedDialog;
			f.MaximizeBox = false;
			f.MinimizeBox = false;
			f.ShowInTaskbar = false;
			f.StartPosition = FormStartPosition.CenterParent;
			f.Font = new Font("Segoe UI", 9f);
			return f;
		}

		/// <summary>Skala otomatis mengikuti DPI layar (nilai desain = 96 DPI).</summary>
		public static void ApplyDpi(Form f)
		{
			f.AutoScaleDimensions = new SizeF(96F, 96F);
			f.AutoScaleMode = AutoScaleMode.Dpi;
		}

		public static Label Lbl(string text, int x, int y, int w)
		{
			Label l = new Label();
			l.Text = text; l.Left = x; l.Top = y; l.Width = w; l.AutoSize = false; l.Height = 18;
			return l;
		}

		public static Button Btn(string text, int x, int y, int w, DialogResult r)
		{
			Button b = new Button();
			b.Text = text; b.Left = x; b.Top = y; b.Width = w; b.Height = 26; b.DialogResult = r;
			return b;
		}
	}

	/// <summary>"Archive name and parameters" ala WinRAR.</summary>
	public class AddDialog : Form
	{
		TextBox txtName = new TextBox();
		Button btnBrowse = new Button();
		RadioButton radLla = new RadioButton();
		RadioButton radZip = new RadioButton();
		ComboBox cmbLevel = new ComboBox();
		TextBox txtPwd = new TextBox();
		CheckBox chkShow = new CheckBox();
		Label lblPwdNote = new Label();
		CheckBox chkSolid = new CheckBox();
		CheckBox chkLlacc = new CheckBox();
		bool wantLlacc = AppSettings.Get("llacc") == "on";   // pilihan pengguna, diingat; awalnya mati
		bool updatingLlacc;
		Label lblPwd, lblWarn;
		Button okBtn, cancelBtn;
		bool warnVisible;
		bool existing;
		bool solidLocked;
		ComboBox cmbDict = new ComboBox();
		Label lblDictNote = new Label();
		// pilihan ukuran kamus (byte); 0 = otomatis. Proses 32-bit tidak cukup ruang alamat di atas 128 MB
		readonly int[] dictSizes = Environment.Is64BitProcess
			? new int[] { 0, 64 << 10, 1 << 20, 4 << 20, 8 << 20, 16 << 20, 32 << 20, 64 << 20, 128 << 20, 256 << 20, 512 << 20 }
			: new int[] { 0, 64 << 10, 1 << 20, 4 << 20, 8 << 20, 16 << 20, 32 << 20, 64 << 20, 128 << 20 };

		public string ArchivePath;
		public ArchiveFormat Format;
		public int Level;
		public bool Solid;
		public bool Llacc;
		public int Dictionary;   // byte; 0 = otomatis
		public string Password;

		/// <summary>Parameter level untuk IArchiveProvider.Add: metode + bit solid, LLACC, dan kamus.</summary>
		public int LevelFlags
		{
			get
			{
				return Level | (Solid ? ArchiveUtil.SolidFlag : 0) | (Llacc ? ArchiveUtil.LlaccFlag : 0)
					| ArchiveUtil.DictionaryFlag(Dictionary);
			}
		}

		/// <summary>Arsip ZIP yang sudah solid tetap solid: centang dan kunci kotaknya.</summary>
		public void LockSolid()
		{
			solidLocked = true;
			UpdateOptions();
		}

		/// <param name="defaultPathNoExt">Path lengkap tanpa ekstensi (arsip baru) atau path arsip yang sudah ada.</param>
		public AddDialog(string defaultPath, bool existingArchive, ArchiveFormat format, bool allowPassword)
		{
			existing = existingArchive;
			Form f = this;
			f.Text = existingArchive ? Loc.T("Tambah ke arsip") : Loc.T("Nama dan parameter arsip");
			// baris tambahan untuk kotak LLACC hanya bila llacc.dll tersedia
			int extra = LlaccPlugin.Available ? 26 : 0;
			f.ClientSize = new Size(480, 388 + extra);
			f.FormBorderStyle = FormBorderStyle.FixedDialog;
			f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
			f.StartPosition = FormStartPosition.CenterParent;
			f.Font = new Font("Segoe UI", 9f);

			f.Controls.Add(DialogHelper.Lbl(Loc.T("Nama arsip:"), 12, 12, 200));
			txtName.SetBounds(12, 32, 370, 24);
			btnBrowse.SetBounds(390, 31, 78, 26);
			btnBrowse.Text = Loc.T("Telusuri...");
			btnBrowse.Click += BrowseClick;
			f.Controls.Add(txtName);
			f.Controls.Add(btnBrowse);

			GroupBox grp = new GroupBox();
			grp.Text = Loc.T("Format arsip");
			grp.SetBounds(12, 66, 230, 80);
			radLla.Text = "LLARCHIVE (.llarchive)"; radLla.SetBounds(12, 22, 200, 22);
			radZip.Text = "ZIP (.zip)"; radZip.SetBounds(12, 48, 200, 22);
			grp.Controls.Add(radLla); grp.Controls.Add(radZip);
			f.Controls.Add(grp);

			f.Controls.Add(DialogHelper.Lbl(Loc.T("Metode kompresi:"), 256, 72, 200));
			cmbLevel.DropDownStyle = ComboBoxStyle.DropDownList;
			cmbLevel.Items.AddRange(new object[] { Loc.T("Simpan (tanpa kompresi)"), Loc.T("Cepat"), Loc.T("Normal"), Loc.T("Terbaik") });
			cmbLevel.SelectedIndexChanged += delegate { UpdateWarning(); UpdateOptions(); };
			cmbLevel.SelectedIndex = 2;
			cmbLevel.SetBounds(256, 92, 212, 24);
			f.Controls.Add(cmbLevel);

			// mode solid: semua file jadi satu aliran kompresi
			chkSolid.Text = Loc.T("Arsip solid (rasio lebih baik)");
			chkSolid.SetBounds(256, 122, 220, 22);
			chkSolid.CheckedChanged += delegate { UpdateDictionaryNote(); };
			f.Controls.Add(chkSolid);
			new ToolTip().SetToolTip(chkSolid, Loc.T("Semua file dikompres sebagai satu aliran sehingga kemiripan antar file dimanfaatkan. Rasio lebih baik untuk banyak file mirip, tetapi mengekstrak satu file lebih lambat."));

			// ukuran kamus (berlaku untuk ZIP dan LLARCHIVE)
			f.Controls.Add(DialogHelper.Lbl(Loc.T("Ukuran kamus:"), 12, 154, 116));
			cmbDict.DropDownStyle = ComboBoxStyle.DropDownList;
			foreach (int size in dictSizes)
				cmbDict.Items.Add(size == 0 ? Loc.T("Otomatis") : ArchiveUtil.FormatSize(size));
			cmbDict.SelectedIndex = 0;
			cmbDict.SetBounds(130, 150, 112, 24);
			cmbDict.SelectedIndexChanged += delegate { UpdateDictionaryNote(); };
			f.Controls.Add(cmbDict);
			lblDictNote.SetBounds(12, 180, 456, 52);
			lblDictNote.ForeColor = SystemColors.GrayText;
			f.Controls.Add(lblDictNote);

			// LLACC: kompresi khusus gambar BMP 24-bit (khusus LLARCHIVE)
			chkLlacc.Text = Loc.T("Kompresi LLACC untuk gambar BMP 24-bit");
			chkLlacc.SetBounds(12, 238, 456, 22);
			chkLlacc.Visible = LlaccPlugin.Available;
			chkLlacc.CheckedChanged += delegate { if (!updatingLlacc) wantLlacc = chkLlacc.Checked; };
			f.Controls.Add(chkLlacc);
			ToolTip llaccTip = new ToolTip();
			llaccTip.AutoPopDelay = 20000;
			llaccTip.SetToolTip(chkLlacc, Loc.T("Gambar BMP 24-bit dikompres dengan LLACC sehingga biasanya lebih kecil.\nCepat dan Normal memakai satu cara; Terbaik dan Ekstrem mencoba beberapa cara (lebih lama).\nPerhatian: LLArchiver versi lama tidak bisa mengekstrak gambar tersebut."));

			// peringatan metode Ekstrem (muncul hanya saat Ekstrem dipilih)
			lblWarn = new Label();
			lblWarn.SetBounds(12, 238 + extra, 456, 68);
			lblWarn.ForeColor = Color.Firebrick;
			lblWarn.Visible = false;
			lblWarn.Text = "\u26A0 " + Loc.T("PERINGATAN: Metode Ekstrem memakai kompresi LZMA dengan kamus besar. Penggunaan CPU akan penuh dan RAM naik tajam (ratusan MB hingga beberapa GB pada kamus 256 MB ke atas), dan proses jauh lebih lambat. Rasio ekstrem hanya tercapai pada data yang sangat berulang.");
			f.Controls.Add(lblWarn);

			lblPwd = DialogHelper.Lbl(Loc.T("Password (opsional):"), 12, 246 + extra, 200);
			f.Controls.Add(lblPwd);
			txtPwd.UseSystemPasswordChar = true;
			txtPwd.SetBounds(12, 266 + extra, 250, 24);
			chkShow.Text = Loc.T("Tampilkan password");
			chkShow.SetBounds(272, 266 + extra, 190, 24);
			chkShow.CheckedChanged += delegate { txtPwd.UseSystemPasswordChar = !chkShow.Checked; };
			lblPwdNote.SetBounds(12, 296 + extra, 456, 34);
			lblPwdNote.ForeColor = SystemColors.GrayText;
			f.Controls.Add(txtPwd); f.Controls.Add(chkShow); f.Controls.Add(lblPwdNote);

			Button ok = DialogHelper.Btn("OK", 300, 346 + extra, 80, DialogResult.None);
			Button cancel = DialogHelper.Btn(Loc.T("Batal"), 388, 346 + extra, 80, DialogResult.Cancel);
			okBtn = ok; cancelBtn = cancel;
			ok.Click += OkClick;
			f.Controls.Add(ok); f.Controls.Add(cancel);
			f.AcceptButton = ok; f.CancelButton = cancel;

			radLla.Checked = format == ArchiveFormat.Llarchive;
			radZip.Checked = format == ArchiveFormat.Zip;
			radLla.CheckedChanged += FormatChanged;
			radZip.CheckedChanged += FormatChanged;

			txtName.Text = existingArchive ? defaultPath : defaultPath + ArchiveFormats.ExtensionFor(format);

			if (existingArchive)
			{
				txtName.ReadOnly = true; btnBrowse.Enabled = false;
				radLla.Enabled = false; radZip.Enabled = false;
			}
			if (existingArchive || !allowPassword)
			{
				txtPwd.Enabled = false; chkShow.Enabled = false;
			}
			else
			{
				txtPwd.Enabled = format == ArchiveFormat.Llarchive;
				chkShow.Enabled = txtPwd.Enabled;
			}
			UpdatePwdNote();
			RefreshLevelItems();
			DialogHelper.ApplyDpi(this);
			MetroDialog.Apply(this);
		}

		ArchiveFormat CurrentFormat { get { return radZip.Checked ? ArchiveFormat.Zip : ArchiveFormat.Llarchive; } }

		// "Ekstrem" (LZMA) hanya untuk .llarchive
		void RefreshLevelItems()
		{
			bool lla = CurrentFormat == ArchiveFormat.Llarchive;
			bool has = cmbLevel.Items.Count == 5;
			bool offer = lla && ExtremePlugin.Available;   // Ekstrem hanya jika plugin LLArchiver.Extreme.dll ada
			if (offer && !has) cmbLevel.Items.Add(Loc.T("Ekstrem"));
			else if (!offer && has)
			{
				bool wasExtreme = cmbLevel.SelectedIndex == 4;
				cmbLevel.Items.RemoveAt(4);
				if (wasExtreme) cmbLevel.SelectedIndex = 3;
			}
			UpdateWarning();
			UpdateOptions();
		}

		// solid dan kamus berlaku bila kompresi aktif; LLACC hanya untuk LLARCHIVE
		void UpdateOptions()
		{
			bool compress = cmbLevel.SelectedIndex > 0;
			chkSolid.Enabled = compress && !solidLocked;
			if (solidLocked) chkSolid.Checked = true;
			else if (!compress) chkSolid.Checked = false;
			cmbDict.Enabled = compress;
			bool llacc = compress && CurrentFormat == ArchiveFormat.Llarchive;
			updatingLlacc = true;   // menonaktifkan sementara tidak boleh menghapus pilihan pengguna
			chkLlacc.Enabled = llacc;
			chkLlacc.Checked = llacc && wantLlacc;
			updatingLlacc = false;
			UpdateDictionaryNote();
		}

		int SelectedDictionary { get { return cmbDict.Enabled ? dictSizes[Math.Max(0, cmbDict.SelectedIndex)] : 0; } }

		// jelaskan akibat pilihan: kompatibilitas ZIP dan kebutuhan RAM
		void UpdateDictionaryNote()
		{
			if (!cmbDict.Enabled && !solidLocked) { lblDictNote.Text = ""; return; }
			bool zip = CurrentFormat == ArchiveFormat.Zip;
			int size = SelectedDictionary;
			string note = "";
			if (zip && chkSolid.Checked)
				note = Loc.F("ZIP solid: aplikasi lain hanya melihat satu file {0} yang harus diekstrak lagi (pakai 7-Zip/WinRAR).", ZipProvider.SolidName);
			else if (zip && size > 0)
				note = Loc.T("ZIP dengan kamus memakai LZMA: bisa dibuka 7-Zip/WinRAR, tetapi tidak oleh Windows Explorer.");
			else if (zip)
				note = Loc.T("Otomatis: ZIP memakai Deflate (kamus 32 KB), bisa dibuka di mana saja.");
			if (size > 0)
				note += (note.Length > 0 ? " " : "") + Loc.F("RAM saat kompresi bisa sampai sekitar {0}.", ArchiveUtil.FormatSize(size * 11L));
			lblDictNote.Text = note;
		}

		void UpdateWarning()
		{
			ShowWarning(cmbLevel.Items.Count == 5 && cmbLevel.SelectedIndex == 4);
		}

		// tampilkan/sembunyikan label peringatan; kontrol di bawahnya turun & dialog ikut memanjang
		void ShowWarning(bool show)
		{
			if (show == warnVisible) return;
			warnVisible = show;
			int d = Dpi.S(74) * (show ? 1 : -1);
			lblWarn.Visible = show;
			foreach (Control c in new Control[] { lblPwd, txtPwd, chkShow, lblPwdNote, okBtn, cancelBtn })
				c.Top += d;
			ClientSize = new Size(ClientSize.Width, ClientSize.Height + d);
		}

		void UpdatePwdNote()
		{
			if (existing) lblPwdNote.Text = Loc.T("Password ditentukan saat arsip dibuat dan tidak bisa diubah di sini.");
			else if (CurrentFormat == ArchiveFormat.Zip) lblPwdNote.Text = Loc.T("Password hanya tersedia untuk format LLARCHIVE (AES-256, nama file ikut terenkripsi).");
			else lblPwdNote.Text = Loc.T("Jika diisi, isi arsip dan nama file dienkripsi dengan AES-256.");
		}

		void FormatChanged(object sender, EventArgs e)
		{
			RadioButton rb = (RadioButton)sender;
			if (!rb.Checked) return;
			if (!existing)
			{
				string n = txtName.Text;
				string ext = Path.GetExtension(n).ToLowerInvariant();
				if (ext == ".zip" || ext == ".llarchive") n = n.Substring(0, n.Length - ext.Length);
				txtName.Text = n + ArchiveFormats.ExtensionFor(CurrentFormat);
				txtPwd.Enabled = CurrentFormat == ArchiveFormat.Llarchive;
				chkShow.Enabled = txtPwd.Enabled;
			}
			RefreshLevelItems();
			UpdatePwdNote();
		}

		void BrowseClick(object sender, EventArgs e)
		{
			using (SaveFileDialog sfd = new SaveFileDialog())
			{
				sfd.Filter = Loc.T("LLArchive (*.llarchive)|*.llarchive|ZIP (*.zip)|*.zip");
				sfd.FilterIndex = CurrentFormat == ArchiveFormat.Zip ? 2 : 1;
				sfd.OverwritePrompt = false;
				sfd.FileName = txtName.Text;
				if (sfd.ShowDialog(this) != DialogResult.OK) return;
				txtName.Text = sfd.FileName;
				string ext = Path.GetExtension(sfd.FileName).ToLowerInvariant();
				if (ext == ".zip") radZip.Checked = true;
				else if (ext == ".llarchive") radLla.Checked = true;
			}
		}

		void OkClick(object sender, EventArgs e)
		{
			string name = txtName.Text.Trim();
			if (name.Length == 0)
			{
				MessageBox.Show(this, Loc.T("Isi nama arsip terlebih dahulu."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}
			if (!existing)
			{
				string ext = Path.GetExtension(name).ToLowerInvariant();
				string want = ArchiveFormats.ExtensionFor(CurrentFormat);
				if (ext != want) name += want;
				try { name = Path.GetFullPath(name); }
				catch (Exception)
				{
					MessageBox.Show(this, Loc.T("Nama arsip tidak valid."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
			}
			ArchivePath = name;
			Format = CurrentFormat;
			Level = cmbLevel.SelectedIndex;
			Solid = chkSolid.Checked && (chkSolid.Enabled || solidLocked);
			Dictionary = SelectedDictionary;
			Llacc = LlaccPlugin.Available && chkLlacc.Enabled && chkLlacc.Checked;
			if (LlaccPlugin.Available && chkLlacc.Enabled) AppSettings.Set("llacc", chkLlacc.Checked ? "on" : "off");
			Password = (txtPwd.Enabled && txtPwd.Text.Length > 0) ? txtPwd.Text : null;
			DialogResult = DialogResult.OK;
			Close();
		}
	}

	/// <summary>"Extraction path and options" ala WinRAR.</summary>
	public class ExtractDialog : Form
	{
		TextBox txtDest = new TextBox();
		RadioButton radAll = new RadioButton();
		RadioButton radSel = new RadioButton();
		RadioButton radOver = new RadioButton();
		RadioButton radSkip = new RadioButton();
		RadioButton radRename = new RadioButton();
		CheckBox chkOpen = new CheckBox();

		public string DestPath;
		public OverwriteMode Mode;
		public bool SelectedOnly;
		public bool OpenAfter;

		public ExtractDialog(string defaultDest, bool hasSelection)
		{
			Form f = this;
			f.Text = Loc.T("Path dan opsi ekstraksi");
			f.ClientSize = new Size(480, 290);
			f.FormBorderStyle = FormBorderStyle.FixedDialog;
			f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
			f.StartPosition = FormStartPosition.CenterParent;
			f.Font = new Font("Segoe UI", 9f);

			f.Controls.Add(DialogHelper.Lbl(Loc.T("Ekstrak ke folder:"), 12, 12, 300));
			txtDest.SetBounds(12, 32, 370, 24);
			txtDest.Text = defaultDest;
			Button browse = new Button();
			browse.Text = Loc.T("Telusuri..."); browse.SetBounds(390, 31, 78, 26);
			browse.Click += delegate
			{
				using (FolderBrowserDialog fbd = new FolderBrowserDialog())
				{
					string cur = txtDest.Text;
					if (Directory.Exists(cur)) fbd.SelectedPath = cur;
					if (fbd.ShowDialog(this) == DialogResult.OK) txtDest.Text = fbd.SelectedPath;
				}
			};
			f.Controls.Add(txtDest); f.Controls.Add(browse);

			GroupBox g1 = new GroupBox();
			g1.Text = Loc.T("File yang diekstrak"); g1.SetBounds(12, 66, 225, 80);
			radAll.Text = Loc.T("Semua file"); radAll.SetBounds(12, 22, 200, 22);
			radSel.Text = Loc.T("Hanya file terpilih"); radSel.SetBounds(12, 48, 200, 22);
			g1.Controls.Add(radAll); g1.Controls.Add(radSel);
			f.Controls.Add(g1);
			radSel.Enabled = hasSelection;
			radSel.Checked = hasSelection;
			radAll.Checked = !hasSelection;

			GroupBox g2 = new GroupBox();
			g2.Text = Loc.T("Jika file sudah ada"); g2.SetBounds(245, 66, 223, 106);
			radOver.Text = Loc.T("Timpa"); radOver.SetBounds(12, 22, 200, 22); radOver.Checked = true;
			radSkip.Text = Loc.T("Lewati file yang sudah ada"); radSkip.SetBounds(12, 48, 200, 22);
			radRename.Text = Loc.T("Simpan keduanya (ganti nama)"); radRename.SetBounds(12, 74, 205, 22);
			g2.Controls.Add(radOver); g2.Controls.Add(radSkip); g2.Controls.Add(radRename);
			f.Controls.Add(g2);

			chkOpen.Text = Loc.T("Buka folder tujuan setelah selesai");
			chkOpen.SetBounds(12, 160, 225, 24);
			f.Controls.Add(chkOpen);

			Button ok = DialogHelper.Btn("OK", 300, 248, 80, DialogResult.None);
			Button cancel = DialogHelper.Btn(Loc.T("Batal"), 388, 248, 80, DialogResult.Cancel);
			ok.Click += delegate
			{
				string d = txtDest.Text.Trim();
				if (d.Length == 0) return;
				try { DestPath = Path.GetFullPath(d); }
				catch (Exception)
				{
					MessageBox.Show(this, Loc.T("Folder tujuan tidak valid."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
				Mode = radSkip.Checked ? OverwriteMode.Skip : (radRename.Checked ? OverwriteMode.Rename : OverwriteMode.Overwrite);
				SelectedOnly = radSel.Checked;
				OpenAfter = chkOpen.Checked;
				DialogResult = DialogResult.OK;
				Close();
			};
			f.Controls.Add(ok); f.Controls.Add(cancel);
			f.AcceptButton = ok; f.CancelButton = cancel;
			DialogHelper.ApplyDpi(this);
			MetroDialog.Apply(this);
		}
	}

	public class PasswordDialog : Form
	{
		TextBox txt = new TextBox();
		public string Password;

		public PasswordDialog(string archiveName, bool wrong)
		{
			Form f = this;
			f.Text = Loc.T("Masukkan password");
			f.ClientSize = new Size(380, 130);
			f.FormBorderStyle = FormBorderStyle.FixedDialog;
			f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
			f.StartPosition = FormStartPosition.CenterParent;
			f.Font = new Font("Segoe UI", 9f);

			Label l = DialogHelper.Lbl((wrong ? Loc.T("Password salah. ") : "") + Loc.F("Password untuk {0}:", archiveName), 12, 12, 356);
			if (wrong) l.ForeColor = Color.Firebrick;
			f.Controls.Add(l);
			txt.UseSystemPasswordChar = true;
			txt.SetBounds(12, 34, 356, 24);
			f.Controls.Add(txt);
			CheckBox show = new CheckBox();
			show.Text = Loc.T("Tampilkan password"); show.SetBounds(12, 62, 200, 22);
			show.CheckedChanged += delegate { txt.UseSystemPasswordChar = !show.Checked; };
			f.Controls.Add(show);

			Button ok = DialogHelper.Btn("OK", 200, 92, 80, DialogResult.None);
			Button cancel = DialogHelper.Btn(Loc.T("Batal"), 288, 92, 80, DialogResult.Cancel);
			ok.Click += delegate
			{
				if (txt.Text.Length == 0) return;
				Password = txt.Text;
				DialogResult = DialogResult.OK;
				Close();
			};
			f.Controls.Add(ok); f.Controls.Add(cancel);
			f.AcceptButton = ok; f.CancelButton = cancel;
			DialogHelper.ApplyDpi(this);
			MetroDialog.Apply(this);
		}
	}

	/// <summary>Dialog progres modal; operasi berjalan di thread terpisah dan bisa dibatalkan.</summary>
	public class ProgressForm : Form
	{
		Label lblFile = new Label();
		Label lblPct = new Label();
		MetroProgressBar bar = new MetroProgressBar();
		bool revealed;
		System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
		Stopwatch sw = Stopwatch.StartNew();

		readonly OpContext ctx = new OpContext();
		readonly long total;
		readonly Action<OpContext> work;
		long done;
		volatile string current = "";
		volatile bool finished;
		Exception error;

		ProgressForm(string title, long total, Action<OpContext> work)
		{
			this.total = total;
			this.work = work;

			Text = title;
			ClientSize = new Size(440, 112);
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
			ControlBox = false;
			StartPosition = FormStartPosition.CenterParent;
			Font = new Font("Segoe UI", 9f);
			Opacity = 0; // muncul hanya jika operasi cukup lama

			lblFile.SetBounds(12, 12, 416, 18);
			lblFile.AutoEllipsis = true;
			bar.SetBounds(12, 36, 416, 20);
			if (total <= 0) bar.StartMarquee();
			lblPct.SetBounds(12, 64, 200, 18);

			Button cancel = DialogHelper.Btn(Loc.T("Batal"), 348, 76, 80, DialogResult.None);
			cancel.Click += delegate { ctx.Cancel = true; lblFile.Text = Loc.T("Membatalkan..."); };
			Controls.Add(lblFile); Controls.Add(bar); Controls.Add(lblPct); Controls.Add(cancel);

			ctx.OnBytes = delegate(long n) { Interlocked.Add(ref done, n); };
			ctx.OnFile = delegate(string s) { current = s; };

			timer.Interval = 60;
			timer.Tick += TimerTick;
			Shown += delegate
			{
				Thread t = new Thread(Worker);
				t.IsBackground = true;
				t.Start();
				timer.Start();
			};
			DialogHelper.ApplyDpi(this);
			MetroDialog.Colors(this);
		}

		void Worker()
		{
			try { work(ctx); }
			catch (Exception ex) { error = ex; }
			finished = true;
		}

		void TimerTick(object sender, EventArgs e)
		{
			if (finished)
			{
				timer.Stop();
				Close();
				return;
			}
			if (!revealed && sw.ElapsedMilliseconds > 400) { revealed = true; MetroDialog.FadeIn(this, "progressfade"); }
			if (!ctx.Cancel) lblFile.Text = current;
			long d = Interlocked.Read(ref done);
			if (total > 0)
			{
				int v = (int)Math.Min(1000, d * 1000 / total);
				bar.Value = v;
				lblPct.Text = (v / 10) + "%  (" + ArchiveUtil.FormatSize(d) + " / " + ArchiveUtil.FormatSize(total) + ")";
			}
		}

		/// <summary>Jalankan operasi; mengembalikan null jika sukses, OperationCanceledException jika dibatalkan.</summary>
		public static Exception Run(IWin32Window owner, string title, long total, Action<OpContext> work)
		{
			using (ProgressForm pf = new ProgressForm(title, total, work))
			{
				if (owner == null)
				{
					// proses dari menu klik kanan: tampilkan di tengah layar dan di taskbar
					pf.StartPosition = FormStartPosition.CenterScreen;
					pf.ShowInTaskbar = true;
				}
				pf.ShowDialog(owner);
				return pf.error;
			}
		}
	}

	/// <summary>Penampil teks sederhana (fitur "View").</summary>
	public class TextViewerForm : Form
	{
		public TextViewerForm(string title, string text)
		{
			Text = title;
			ClientSize = new Size(720, 480);
			StartPosition = FormStartPosition.CenterParent;
			TextBox tb = new TextBox();
			tb.Multiline = true; tb.ReadOnly = true; tb.ScrollBars = ScrollBars.Both;
			tb.WordWrap = false; tb.Dock = DockStyle.Fill;
			tb.Font = new Font("Consolas", 10f);
			tb.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");   // file berakhiran LF saja tetap tampil per baris
			tb.Select(0, 0);
			Controls.Add(tb);
			KeyPreview = true;
			KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
			DialogHelper.ApplyDpi(this);
			MetroDialog.Apply(this);
		}
	}
}
