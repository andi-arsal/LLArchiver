using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using LLArchiver.Archives;

namespace LLArchiver
{
	/// <summary>Alur kerja UI bersama (dipakai MainForm dan ArchiveView).</summary>
	public static class ArchiveUi
	{
		/// <summary>Item menu pilihan bahasa (Indonesia / English) dengan tanda centang.</summary>
		public static ToolStripMenuItem[] LanguageItems()
		{
			ToolStripMenuItem id = new ToolStripMenuItem("Indonesia");
			id.Checked = !Loc.IsEnglish;
			id.Click += delegate { Loc.SetLanguage(Loc.Id); };
			ToolStripMenuItem en = new ToolStripMenuItem("English");
			en.Checked = Loc.IsEnglish;
			en.Click += delegate { Loc.SetLanguage(Loc.En); };
			return new ToolStripMenuItem[] { id, en };
		}

		[DllImport("shell32.dll")]
		static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

		/// <summary>Daftarkan .llarchive agar dibuka dengan LLArchiver (HKCU, tidak butuh admin).</summary>
		public static void AssociateLlarchive(IWin32Window owner)
		{
			try
			{
				string exe = Application.ExecutablePath;
				using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.llarchive"))
					k.SetValue("", "LLArchiver.Archive");
				using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\LLArchiver.Archive"))
					k.SetValue("", "LLArchive Archive");
				using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\LLArchiver.Archive\DefaultIcon"))
					k.SetValue("", "\"" + exe + "\",0");
				using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\LLArchiver.Archive\shell\open\command"))
					k.SetValue("", "\"" + exe + "\" \"%1\"");
				SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
				MessageBox.Show(owner, Loc.T("File .llarchive sekarang dibuka dengan LLArchiver."), "LLArchiver",
					MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			catch (Exception ex) { ShowError(owner, Loc.T("Hubungkan file"), ex); }
		}

		public static void ShowError(IWin32Window owner, string title, Exception ex)
		{
			MessageBox.Show(owner, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
		}

		/// <summary>Buka arsip; minta password bila perlu. Mengembalikan null jika dibatalkan/gagal (pesan sudah ditampilkan).</summary>
		public static IArchiveProvider OpenProvider(IWin32Window owner, string path)
		{
			string pwd = null;
			bool wrong = false;
			while (true)
			{
				try
				{
					return ArchiveFormats.Open(path, pwd);
				}
				catch (PasswordRequiredException pe)
				{
					wrong = pe.WrongPassword;
					using (PasswordDialog pd = new PasswordDialog(Path.GetFileName(path), wrong))
					{
						if (pd.ShowDialog(owner) != DialogResult.OK) return null;
						pwd = pd.Password;
					}
				}
				catch (Exception ex)
				{
					MessageBox.Show(owner, Loc.F("Tidak dapat membuka arsip:\n{0}\n\n{1}", path, ex.Message),
						"LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Error);
					return null;
				}
			}
		}

		/// <summary>Jalankan pekerjaan dengan dialog progres. True jika sukses; pesan error ditampilkan di sini.</summary>
		/// <summary>Kembalikan memori besar (buffer kompresi/kamus LZMA) ke Windows setelah operasi berat selesai.</summary>
		public static void ReleaseMemory()
		{
			try
			{
				System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
			}
			catch (Exception) { }
		}

		public static bool RunWithProgress(IWin32Window owner, string title, long total, Action<OpContext> work)
		{
			Exception err = ProgressForm.Run(owner, title, total, work);
			ReleaseMemory();
			if (err == null) return true;
			if (err is OperationCanceledException) return false;
			ShowError(owner, title, err);
			return false;
		}

		/// <summary>Kembangkan daftar file/folder di disk menjadi daftar AddItem (folder diisi rekursif).</summary>
		public static List<AddItem> BuildAddItems(IEnumerable<string> diskPaths, string archivePrefix, out long totalBytes)
		{
			List<AddItem> items = new List<AddItem>();
			long total = 0;
			string prefix = string.IsNullOrEmpty(archivePrefix) ? "" : archivePrefix.TrimEnd('/') + "/";
			foreach (string p in diskPaths)
			{
				if (Directory.Exists(p))
				{
					string root = Path.GetFullPath(p).TrimEnd('\\', '/');
					string baseName = Path.GetFileName(root);
					if (baseName.Length == 0) continue; // drive root
					AddDirectory(items, root, prefix + baseName, ref total);
				}
				else if (File.Exists(p))
				{
					AddItem a = new AddItem();
					a.DiskPath = p;
					a.ArchivePath = prefix + Path.GetFileName(p);
					items.Add(a);
					try { total += new FileInfo(p).Length; } catch (Exception) { }
				}
			}
			totalBytes = total;
			return items;
		}

		static void AddDirectory(List<AddItem> items, string dir, string archivePath, ref long total)
		{
			AddItem d = new AddItem();
			d.DiskPath = dir; d.ArchivePath = archivePath; d.IsDirectory = true;
			items.Add(d);
			try
			{
				foreach (string f in Directory.GetFiles(dir))
				{
					AddItem a = new AddItem();
					a.DiskPath = f;
					a.ArchivePath = archivePath + "/" + Path.GetFileName(f);
					items.Add(a);
					try { total += new FileInfo(f).Length; } catch (Exception) { }
				}
				foreach (string sub in Directory.GetDirectories(dir))
					AddDirectory(items, sub, archivePath + "/" + Path.GetFileName(sub), ref total);
			}
			catch (UnauthorizedAccessException) { }
		}

		/// <summary>Tambahkan file ke arsip yang sudah terbuka (dengan dialog parameter + progres).</summary>
		public static bool AddToProvider(IWin32Window owner, IArchiveProvider prov, IEnumerable<string> diskPaths, string archiveFolder)
		{
			if (!prov.CanModify)
			{
				MessageBox.Show(owner, Loc.F("Arsip {0} bersifat read-only dan tidak dapat diubah.\nHanya arsip ZIP dan LLARCHIVE yang bisa ditambah atau dihapus isinya.", prov.FormatName), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return false;
			}

			long total;
			List<AddItem> items = BuildAddItems(diskPaths, archiveFolder, out total);
			if (items.Count == 0) return false;

			using (AddDialog dlg = new AddDialog(prov.FilePath, true,
				prov.FormatName == "ZIP" ? ArchiveFormat.Zip : ArchiveFormat.Llarchive, false))
			{
				if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
				int level = dlg.Level | (dlg.Solid ? ArchiveUtil.SolidFlag : 0) | (dlg.Llacc ? ArchiveUtil.LlaccFlag : 0);
				return RunWithProgress(owner, Loc.T("Menambahkan ke arsip"), total, delegate(OpContext ctx)
				{
					prov.Add(items, level, ctx);
				});
			}
		}

		/// <summary>Buat arsip baru (atau tambah ke yang ada) dari file/folder di disk. Mengembalikan path arsip, atau null.</summary>
		public static string CreateArchive(IWin32Window owner, IList<string> diskPaths, string initialDir)
		{
			string defName;
			if (diskPaths.Count == 1)
			{
				string only = diskPaths[0];
				defName = Directory.Exists(only) ? Path.GetFileName(only.TrimEnd('\\', '/')) : Path.GetFileNameWithoutExtension(only);
			}
			else if (diskPaths.Count > 1)
				defName = Path.GetFileName(initialDir.TrimEnd('\\', '/'));
			else
				defName = Loc.T("Arsip baru");
			if (string.IsNullOrEmpty(defName)) defName = Loc.T("Arsip");

			// nama bawaan tidak boleh menimpa salah satu file yang dipilih (mis. menambahkan data.llarchive itu sendiri)
			string baseName = defName;
			for (int i = 2; ContainsPath(diskPaths, Path.Combine(initialDir, defName) + ".llarchive"); i++)
				defName = baseName + " (" + i + ")";

			using (AddDialog dlg = new AddDialog(Path.Combine(initialDir, defName), false, ArchiveFormat.Llarchive, true))
			{
				if (owner == null) ShowStandalone(dlg);   // dipanggil dari menu klik kanan, tanpa jendela utama
				if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
				string target = dlg.ArchivePath;

				if (ContainsPath(diskPaths, target))
				{
					MessageBox.Show(owner, Loc.T("Nama arsip tidak boleh sama dengan file yang ditambahkan."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return null;
				}

				long total;
				List<AddItem> items = BuildAddItems(diskPaths, "", out total);
				// arsip tujuan bisa berada di dalam folder yang ditambahkan: jangan memasukkan arsip ke dirinya sendiri
				for (int i = items.Count - 1; i >= 0; i--)
					if (!items[i].IsDirectory && SamePath(items[i].DiskPath, target))
					{
						try { total -= new FileInfo(items[i].DiskPath).Length; } catch (Exception) { }
						items.RemoveAt(i);
					}

				bool created = false;
				IArchiveProvider prov = null;
				try
				{
					if (File.Exists(target))
					{
						if (MessageBox.Show(owner, Loc.F("{0} sudah ada.\nTambahkan file ke arsip tersebut?", Path.GetFileName(target)),
							"LLArchiver", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
							return null;
						prov = OpenProvider(owner, target);
						if (prov == null) return null;
						if (!prov.CanModify)
						{
							MessageBox.Show(owner, Loc.T("Arsip tersebut read-only."), "LLArchiver", MessageBoxButtons.OK, MessageBoxIcon.Warning);
							return null;
						}
					}
					else
					{
						ArchiveFormats.CreateEmpty(target, dlg.Format, dlg.Password);
						created = true;
						prov = ArchiveFormats.Open(target, dlg.Password);
					}

					if (items.Count > 0)
					{
						IArchiveProvider p = prov;
						int level = dlg.Level | (dlg.Solid ? ArchiveUtil.SolidFlag : 0) | (dlg.Llacc ? ArchiveUtil.LlaccFlag : 0);
						bool ok = RunWithProgress(owner, Loc.T("Membuat arsip"), total, delegate(OpContext ctx)
						{
							p.Add(items, level, ctx);
						});
						if (!ok)
						{
							prov.Dispose(); prov = null;
							if (created) { try { File.Delete(target); } catch (Exception) { } }
							return null;
						}
					}
					return target;
				}
				catch (Exception ex)
				{
					if (prov != null) { prov.Dispose(); prov = null; }
					if (created) { try { File.Delete(target); } catch (Exception) { } }
					ShowError(owner, Loc.T("Membuat arsip"), ex);
					return null;
				}
				finally
				{
					if (prov != null) prov.Dispose();
				}
			}
		}

		static bool SamePath(string a, string b)
		{
			try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
			catch (Exception) { return false; }
		}

		static bool ContainsPath(IList<string> paths, string target)
		{
			foreach (string p in paths) if (SamePath(p, target)) return true;
			return false;
		}

		/// <summary>Dialog tanpa jendela induk: tampil di tengah layar, punya tombol taskbar, dan maju ke depan.</summary>
		static void ShowStandalone(Form dlg)
		{
			dlg.StartPosition = FormStartPosition.CenterScreen;
			dlg.ShowInTaskbar = true;
			try { dlg.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
			dlg.Shown += delegate { dlg.Activate(); };
		}

		static string Relative(string path, string stripPrefix)
		{
			if (string.IsNullOrEmpty(stripPrefix)) return path;
			if (path.Length > stripPrefix.Length && ArchiveUtil.IsUnder(path, stripPrefix))
				return path.Substring(stripPrefix.Length + 1);
			// item di luar prefix: pakai nama saja
			int i = path.LastIndexOf('/');
			return i < 0 ? path : path.Substring(i + 1);
		}

		static string UniqueName(string target)
		{
			string dir = Path.GetDirectoryName(target);
			string name = Path.GetFileNameWithoutExtension(target);
			string ext = Path.GetExtension(target);
			for (int i = 1; i < 10000; i++)
			{
				string c = Path.Combine(dir, name + " (" + i + ")" + ext);
				if (!File.Exists(c)) return c;
			}
			return target;
		}

		/// <summary>Ekstrak entri ke disk (dengan progres). stripPrefix = folder arsip yang dijadikan akar hasil ekstraksi.</summary>
		public static bool ExtractToDisk(IWin32Window owner, IArchiveProvider prov, IList<ArchiveEntry> entries,
			string destDir, OverwriteMode mode, string stripPrefix)
		{
			List<ArchiveEntry> files = new List<ArchiveEntry>();
			List<ArchiveEntry> dirs = new List<ArchiveEntry>();
			long total = 0;
			foreach (ArchiveEntry e in entries)
			{
				if (e.IsDirectory) dirs.Add(e);
				else { files.Add(e); total += e.Size; }
			}

			List<KeyValuePair<string, DateTime>> written = new List<KeyValuePair<string, DateTime>>();
			bool ok = RunWithProgress(owner, Loc.T("Mengekstrak"), total, delegate(OpContext ctx)
			{
				Directory.CreateDirectory(destDir);
				foreach (ArchiveEntry d in dirs)
				{
					string rel = Relative(d.Path, stripPrefix);
					if (rel.Length > 0) Directory.CreateDirectory(ArchiveUtil.SafeCombine(destDir, rel));
				}
				prov.Extract(files, delegate(ArchiveEntry e)
				{
					string target = ArchiveUtil.SafeCombine(destDir, Relative(e.Path, stripPrefix));
					Directory.CreateDirectory(Path.GetDirectoryName(target));
					if (File.Exists(target))
					{
						if (mode == OverwriteMode.Skip) { ctx.Bytes(e.Size); return null; }
						if (mode == OverwriteMode.Rename) target = UniqueName(target);
					}
					lock (written) written.Add(new KeyValuePair<string, DateTime>(target, e.Modified));
					return new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
				}, ctx);
			});

			foreach (KeyValuePair<string, DateTime> w in written)
			{
				try
				{
					if (w.Value != DateTime.MinValue && File.Exists(w.Key)) File.SetLastWriteTime(w.Key, w.Value);
				}
				catch (Exception) { }
			}
			return ok;
		}
	}
}
